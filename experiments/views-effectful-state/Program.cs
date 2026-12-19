using LanguageExt;
using static LanguageExt.Prelude;

foreach (var mode in new[] { "Task", "IO", "Fork" })
{
    int calls = 0;
    var gate = new TaskCompletionSource<int>(TaskCreationOptions.RunContinuationsAsynchronously);
    async Task<int> Feature()
    {
        Interlocked.Increment(ref calls);
        return await gate.Task;
    }
    var io = IO.liftAsync<int>(async _ => await Feature());
    var initial = new State(0, new Pending(io), new object());
    Check(calls == 0, "E01 deferred");
    using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(10));
    Task<int> running = mode switch
    {
        "Task" => Feature(),
        "IO" => RunIO(),
        _ => RunFork()
    };
    async Task<int> RunIO() => await io.RunAsync();
    async Task<int> RunFork()
    {
        var fork = await io.Fork().RunAsync();
        return await fork.Await.RunAsync();
    }
    var current = initial;
    for (int i = 0; i < 100; i++)
        current = Update(current, new Tick());
    Check(current.Count == 100 && !running.IsCompleted, "E03 messages while pending");
    Check(ReferenceEquals(current.Value, initial.Value), "E07 preserve pending child");
    Check(ReferenceEquals(current, Update(current, new Observe(null))), "E06 no-op identity");
    gate.SetResult(42);
    var result = await running.WaitAsync(timeout.Token);
    current = Update(current, new Observe(result));
    Check(current.Value is Available { Value: 42 }, "E05 incorporate result");
    Check(await running == 42 && calls == 1, "E02 one execution");
    Check(ReferenceEquals(initial.Sibling, current.Sibling), "E07 preserve sibling");
    Check(initial.Value is Pending, "E06 prior snapshot unchanged");
    Console.WriteLine($"{mode}: PASS");
}
// Direct ForkIO.Await replay and failure probes.
int forkCalls = 0;
var forkEffect = IO.liftAsync<int>(async _ =>
{
    Interlocked.Increment(ref forkCalls);
    await Task.Yield();
    return 73;
});
var handle = await forkEffect.Fork().RunAsync();
Check(await handle.Await.RunAsync() == 73, "F01 first await");
Check(await handle.Await.RunAsync() == 73 && forkCalls == 1, "F02 repeated direct await");
var failure = IO.liftAsync<int>(async _ =>
{
    await Task.Yield();
    throw new InvalidOperationException("probe failure");
});
try
{
    await failure.RunAsync();
    throw new Exception("Expected failure was not observed");
}
catch (InvalidOperationException ex) when (ex.Message == "probe failure")
{
    Console.WriteLine("F03 failure observable");
}
var cancelGate = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
var cancellable = IO.liftAsync<int>(async env =>
{
    cancelGate.TrySetResult(true);
    await Task.Delay(Timeout.InfiniteTimeSpan, env.Token);
    return 0;
});
var cancellation = await cancellable.Fork().RunAsync();
await cancelGate.Task.WaitAsync(TimeSpan.FromSeconds(5));
await cancellation.Cancel.RunAsync();
try
{
    await cancellation.Await.RunAsync().AsTask().WaitAsync(TimeSpan.FromSeconds(5));
    throw new Exception("Expected cancellation was not observed");
}
catch (OperationCanceledException)
{
    Console.WriteLine("F04 cancellation observable");
}

static State Update(State state, Message message) => message switch
{
    Tick => state with { Count = state.Count + 1 },
    Observe { Result: int value } when state.Value is Pending => state with { Value = new Available(value) },
    _ => state
};
static void Check(bool condition, string name)
{
    if (!condition) throw new Exception(name);
    Console.WriteLine(name);
}
abstract record Slot;
record Pending(IO<int> Effect) : Slot;
record Available(int Value) : Slot;
record State(int Count, Slot Value, object Sibling);
abstract record Message;
record Tick : Message;
record Observe(int? Result) : Message;
