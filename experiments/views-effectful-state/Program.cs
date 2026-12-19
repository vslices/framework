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

// Explicit environment cancellation and Eff integration.
using (var parent = new CancellationTokenSource())
using (var env = EnvIO.New(token: parent.Token))
{
    var started = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
    var child = IO.liftAsync<int>(async e =>
    {
        started.TrySetResult(true);
        await Task.Delay(Timeout.InfiniteTimeSpan, e.Token);
        return 1;
    });
    var active = await child.Fork().RunAsync(env);
    await started.Task.WaitAsync(TimeSpan.FromSeconds(5));
    parent.Cancel();
    try
    {
        await active.Await.RunAsync().AsTask().WaitAsync(TimeSpan.FromSeconds(5));
        throw new Exception("Expected parent cancellation");
    }
    catch (OperationCanceledException)
    {
        Console.WriteLine("F05 parent cancellation propagated");
    }
}
int effCalls = 0;
var effIO = IO.liftAsync<int>(async _ =>
{
    Interlocked.Increment(ref effCalls);
    await Task.Yield();
    return 91;
});
var eff = Eff<int>.LiftIO(effIO);
Check(effCalls == 0, "F06 Eff deferred");
var effHandle = await effIO.Fork().RunAsync();
Check(await effHandle.Await.RunAsync() == 91 && effCalls == 1, "F07 IO control");
// Request identity belongs to state, not the execution mechanism.
var request1 = new RequestState(1, null);
var request2 = new RequestState(2, null);
Check(ReferenceEquals(request2, Incorporate(request2, 1, 10)), "S01 stale completion ignored");
var accepted = Incorporate(request2, 2, 20);
Check(accepted.Result == 20 && request2.Result is null && request1.Result is null, "S02 current completion incorporated immutably");
static RequestState Incorporate(RequestState state, int request, int result) =>
    state.Request == request ? state with { Result = result } : state;

// Two real overlapping computations, completion notifications, and batch incorporation.
var notifications = System.Threading.Channels.Channel.CreateUnbounded<(int Id, int Value)>();
var firstGate = new TaskCompletionSource<int>(TaskCreationOptions.RunContinuationsAsynchronously);
var secondGate = new TaskCompletionSource<int>(TaskCreationOptions.RunContinuationsAsynchronously);
async Task Notify(int id, Task<int> gate)
{
    var computation = IO.liftAsync<int>(async _ => await gate);
    var execution = await computation.Fork().RunAsync();
    var value = await execution.Await.RunAsync();
    await notifications.Writer.WriteAsync((id, value));
}
var firstRun = Notify(1, firstGate.Task);
var secondRun = Notify(2, secondGate.Task);
var latest = new RequestState(2, null);
secondGate.SetResult(200);
using (var deadline = new CancellationTokenSource(TimeSpan.FromSeconds(5)))
{
    var newer = await notifications.Reader.ReadAsync(deadline.Token);
    Check(newer.Id == 2 && !firstRun.IsCompleted, "S03 newer completes independently");
    latest = Incorporate(latest, newer.Id, newer.Value);
    firstGate.SetResult(100);
    var older = await notifications.Reader.ReadAsync(deadline.Token);
    Check(older.Id == 1 && ReferenceEquals(latest, Incorporate(latest, older.Id, older.Value)), "S04 actual stale completion ignored");
    await Task.WhenAll(firstRun, secondRun).WaitAsync(deadline.Token);
    Check(latest.Result == 200, "S05 latest result preserved");
    // Queue two completed notifications before one processing pass.
    await Notify(3, Task.FromResult(300));
    await Notify(4, Task.FromResult(400));
    var batch = new List<(int Id, int Value)>();
    while (notifications.Reader.TryRead(out var item)) batch.Add(item);
    var beforeBatch = new RequestState(4, null);
    var afterBatch = batch.Aggregate(beforeBatch, (s, item) => Incorporate(s, item.Id, item.Value));
    Check(batch.Count == 2 && afterBatch.Result == 400 && beforeBatch.Result is null, "S06 batched notifications");
}

// Independent child scopes linked to one parent.
using (var parentScope = new CancellationTokenSource())
using (var profileScope = CancellationTokenSource.CreateLinkedTokenSource(parentScope.Token))
using (var trajectoryScope = CancellationTokenSource.CreateLinkedTokenSource(parentScope.Token))
using (var photoScope = CancellationTokenSource.CreateLinkedTokenSource(parentScope.Token))
using (var profileEnv = EnvIO.New(token: profileScope.Token))
using (var trajectoryEnv = EnvIO.New(token: trajectoryScope.Token))
using (var photoEnv = EnvIO.New(token: photoScope.Token))
{
    var profileGate = new TaskCompletionSource<int>(TaskCreationOptions.RunContinuationsAsynchronously);
    var trajectoryGate = new TaskCompletionSource<int>(TaskCreationOptions.RunContinuationsAsynchronously);
    var photoGate = new TaskCompletionSource<int>(TaskCreationOptions.RunContinuationsAsynchronously);
    IO<int> Child(Task<int> gate) => IO.liftAsync<int>(async e => await gate.WaitAsync(e.Token));
    var profile = await Child(profileGate.Task).Fork().RunAsync(profileEnv);
    var trajectory = await Child(trajectoryGate.Task).Fork().RunAsync(trajectoryEnv);
    var photo = await Child(photoGate.Task).Fork().RunAsync(photoEnv);
    var p = profile.Await.RunAsync().AsTask();
    var t = trajectory.Await.RunAsync().AsTask();
    var ph = photo.Await.RunAsync().AsTask();
    photoScope.Cancel();
    await ExpectCancelled(ph);
    Check(!p.IsCompleted && !t.IsCompleted, "H01 sibling cancellation isolated");
    profileGate.SetResult(11);
    Check(await p.WaitAsync(TimeSpan.FromSeconds(5)) == 11, "H02 sibling remains functional");
    parentScope.Cancel();
    await ExpectCancelled(t);
    Check(true, "H03 parent cancellation reaches remaining child");
}
static async Task ExpectCancelled(Task<int> task)
{
    try
    {
        await task.WaitAsync(TimeSpan.FromSeconds(5));
        throw new Exception("Expected cancellation");
    }
    catch (OperationCanceledException) { }
}

// Semantic propagation is independent of execution scopes.
var page = new PageModel(ChildCondition.Pending, ChildCondition.Pending, ChildCondition.Pending);
Check(Interpret(page, false) == PageCondition.Loading, "H04 required children pending");
page = page with { Profile = ChildCondition.Available, Trajectory = ChildCondition.Available };
Check(Interpret(page, false) == PageCondition.Ready, "H05 optional pending does not block");
var degraded = page with { Photo = ChildCondition.Failed };
Check(Interpret(degraded, false) == PageCondition.Degraded, "H06 optional failure degrades");
Check(Interpret(degraded, true) == PageCondition.Unavailable, "H07 alternate policy requires photo");
Check(Interpret(degraded with { Profile = ChildCondition.Failed }, false) == PageCondition.Unavailable, "H08 required failure");
Check(Interpret(degraded with { Photo = ChildCondition.Available }, false) == PageCondition.Ready, "H09 optional recovery");
Check(page.Photo == ChildCondition.Pending && degraded.Photo == ChildCondition.Failed, "H10 prior snapshots unchanged");
static PageCondition Interpret(PageModel page, bool requirePhoto)
{
    var required = requirePhoto ? new[] { page.Profile, page.Trajectory, page.Photo } : new[] { page.Profile, page.Trajectory };
    if (required.Contains(ChildCondition.Failed)) return PageCondition.Unavailable;
    if (required.Contains(ChildCondition.Pending)) return PageCondition.Loading;
    return page.Photo == ChildCondition.Failed ? PageCondition.Degraded : PageCondition.Ready;
}

// Execute a runtime-dependent Eff through its IO projection.
int runtimeCalls = 0;
var runtimeGate = new TaskCompletionSource<int>(TaskCreationOptions.RunContinuationsAsynchronously);
var runtime = new ProbeRuntime(7);
var feature = Eff<ProbeRuntime, int>.LiftIO(rt => IO.liftAsync<int>(async e =>
{
    Interlocked.Increment(ref runtimeCalls);
    return rt.Offset + await runtimeGate.Task.WaitAsync(e.Token);
}));
var projected = feature.RunIO(runtime);
Check(runtimeCalls == 0, "R01 Eff projection deferred");
var runtimeHandle = await projected.Fork().RunAsync();
var runtimeResult = runtimeHandle.Await.RunAsync().AsTask();
Check(!runtimeResult.IsCompleted, "R02 Eff pending independently");
runtimeGate.SetResult(35);
Check(await runtimeResult.WaitAsync(TimeSpan.FromSeconds(5)) == 42, "R03 Eff runtime supplied");
Check(await runtimeHandle.Await.RunAsync() == 42 && runtimeCalls == 1, "R04 Eff result replay");
var failingFeature = Eff<ProbeRuntime, int>.LiftIO(IO.liftAsync<int>(async _ =>
{
    await Task.Yield();
    throw new InvalidOperationException("runtime failure");
}));
var failed = await failingFeature.RunAsync(runtime);
Check(failed.IsFail, "R05 Eff failure represented as Fin");

// Explicit dispatch to a synthetic single-thread UI context.
using (var ui = new ProbeSyncContext())
using (var uiEnv = EnvIO.New(syncContext: ui))
{
    var inspect = IO.liftAsync<int>(async e =>
    {
        await Task.Yield();
        return ReferenceEquals(e.SyncContext, ui) ? 1 : 0;
    });
    Check(await inspect.RunAsync(uiEnv) == 1, "U01 explicit context visible");
    var thread = IO.lift(() => Environment.CurrentManagedThreadId);
    var dispatched = await thread.Post().RunAsync(uiEnv).AsTask().WaitAsync(TimeSpan.FromSeconds(5));
    Check(dispatched == ui.ThreadId, "U02 explicit Post reaches UI thread");
    var gate = new TaskCompletionSource<int>(TaskCreationOptions.RunContinuationsAsynchronously);
    var pending = IO.liftAsync<int>(async e => await gate.Task.WaitAsync(e.Token));
    var active = await pending.Fork().RunAsync(uiEnv);
    var waiting = active.Await.RunAsync().AsTask();
    var responsive = await thread.Post().RunAsync(uiEnv).AsTask().WaitAsync(TimeSpan.FromSeconds(5));
    Check(responsive == ui.ThreadId && !waiting.IsCompleted, "U03 UI responsive while fork pending");
    gate.SetResult(42);
    Check(await waiting.WaitAsync(TimeSpan.FromSeconds(5)) == 42, "U04 fork result available");
}

// Track resources in the actual fork environment.
foreach (var outcome in new[] { "success", "failure", "cancel" })
{
    var resource = new ProbeResource();
    var parentResource = new ProbeResource();
    using (var resourceEnv = EnvIO.New())
    {
        resourceEnv.Resources.Acquire(parentResource);
        var entered = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
        var work = IO.liftAsync<int>(async e =>
        {
            e.Resources.Acquire(resource);
            entered.SetResult(true);
            if (outcome == "cancel") await Task.Delay(Timeout.InfiniteTimeSpan, e.Token);
            if (outcome == "failure") throw new InvalidOperationException("resource probe");
            return 42;
        });
        var execution = await work.Fork().RunAsync(resourceEnv);
        await entered.Task.WaitAsync(TimeSpan.FromSeconds(5));
        if (outcome == "cancel") await execution.Cancel.RunAsync();
        try
        {
            var value = await execution.Await.RunAsync().AsTask().WaitAsync(TimeSpan.FromSeconds(5));
            Check(outcome == "success" && value == 42, "D outcome success");
        }
        catch (InvalidOperationException ex) when (outcome == "failure" && ex.Message == "resource probe") { }
        catch (OperationCanceledException) when (outcome == "cancel") { }
        await resource.Released.Task.WaitAsync(TimeSpan.FromSeconds(5));
        Check(resource.Disposals == 1 && parentResource.Disposals == 0, "D child released, parent retained: " + outcome);
    }
    Check(parentResource.Disposals == 1, "D parent released: " + outcome);
}

// Integrated synthetic page: effects notify, the UI context incorporates immutable snapshots.
using (var dispatcher = new ProbeSyncContext())
using (var environment = EnvIO.New(syncContext: dispatcher))
{
    var gates = Enumerable.Range(0, 3).Select(_ => new TaskCompletionSource<int>(TaskCreationOptions.RunContinuationsAsynchronously)).ToArray();
    var messages = System.Threading.Channels.Channel.CreateUnbounded<(int Child, ChildCondition Condition)>();
    var model = new PageModel(ChildCondition.Pending, ChildCondition.Pending, ChildCondition.Pending);
    var original = model;
    async Task ExecuteChild(int index)
    {
        var computation = Eff<ProbeRuntime, int>.LiftIO(rt => IO.liftAsync<int>(async e => rt.Offset + await gates[index].Task.WaitAsync(e.Token)));
        var execution = await computation.RunIO(new ProbeRuntime(1)).Fork().RunAsync(environment);
        try { await execution.Await.RunAsync(); await messages.Writer.WriteAsync((index, ChildCondition.Available)); }
        catch (InvalidOperationException) { await messages.Writer.WriteAsync((index, ChildCondition.Failed)); }
    }
    var executions = Enumerable.Range(0, 3).Select(ExecuteChild).ToArray();
    async Task ApplyNext()
    {
        using var deadline = new CancellationTokenSource(TimeSpan.FromSeconds(5));
        var message = await messages.Reader.ReadAsync(deadline.Token);
        model = await IO.lift(() =>
        {
            Check(Environment.CurrentManagedThreadId == dispatcher.ThreadId, "I update affinity");
            return message.Child switch
            {
                0 => model with { Profile = message.Condition },
                1 => model with { Trajectory = message.Condition },
                _ => model with { Photo = message.Condition }
            };
        }).Post().RunAsync(environment);
    }
    gates[0].SetResult(10);
    await ApplyNext();
    Check(Interpret(model, false) == PageCondition.Loading, "I01 partial required result");
    gates[1].SetResult(20);
    await ApplyNext();
    Check(Interpret(model, false) == PageCondition.Ready, "I02 ready while optional pending");
    gates[2].SetException(new InvalidOperationException("photo failed"));
    await ApplyNext();
    Check(Interpret(model, false) == PageCondition.Degraded, "I03 optional failure incorporated");
    await Task.WhenAll(executions).WaitAsync(TimeSpan.FromSeconds(5));
    Check(original.Profile == ChildCondition.Pending && original.Trajectory == ChildCondition.Pending, "I04 original immutable");
}

// Exploratory wall-clock benchmark, not a statistical performance guarantee.
foreach (var count in new[] { 1, 10, 100, 1000 })
foreach (var mode in new[] { "Task", "ValueTask", "IO", "Eff", "Fork" })
{
    async Task<int> Sample() { await Task.Yield(); return 1; }
    async ValueTask<int> ValueSample() { await Task.Yield(); return 1; }
    var computation = IO.liftAsync<int>(async _ => await Sample());
    var effect = Eff<ProbeRuntime, int>.LiftIO(computation);
    async Task<int> RunOne() => mode switch
    {
        "Task" => await Sample(),
        "ValueTask" => await ValueSample(),
        "IO" => await computation.RunAsync(),
        "Eff" => await effect.RunIO(new ProbeRuntime(0)).RunAsync(),
        _ => await (await computation.Fork().RunAsync()).Await.RunAsync()
    };
    await RunOne();
    var samples = new List<double>();
    for (var repetition = 0; repetition < 5; repetition++)
    {
        var timer = System.Diagnostics.Stopwatch.StartNew();
        var sum = 0;
        for (var i = 0; i < count; i++) sum += await RunOne();
        timer.Stop();
        if (sum != count) throw new Exception("Benchmark result mismatch");
        samples.Add(timer.Elapsed.TotalMilliseconds);
    }
    samples.Sort();
    Console.WriteLine($"BENCH {mode} n={count} median_ms={samples[2]:F4}");
}

// Observe a retained execution without transporting its result in a notification.
var wakeups = System.Threading.Channels.Channel.CreateUnbounded<int>();
var observationGate = new TaskCompletionSource<int>(TaskCreationOptions.RunContinuationsAsynchronously);
int observationCalls = 0;
var observationIO = IO.liftAsync<int>(async e => { Interlocked.Increment(ref observationCalls); return await observationGate.Task.WaitAsync(e.Token); });
var observationFork = await observationIO.Fork().RunAsync();
var observationTask = observationFork.Await.RunAsync().AsTask();
var observed = new Observation(1, observationTask, null, "Pending");
var notifier = observationTask.ContinueWith(_ => wakeups.Writer.TryWrite(1), TaskScheduler.Default);
Check(ReferenceEquals(observed, ObserveExecution(observed, 1)), "O01 pending observation nonblocking");
observationGate.SetResult(42);
using (var deadline = new CancellationTokenSource(TimeSpan.FromSeconds(5)))
{
    var wake = await wakeups.Reader.ReadAsync(deadline.Token);
    Check(wake == 1, "O02 identity-only notification");
    var completed = ObserveExecution(observed, wake);
    Check(completed.Value == 42, "O03 observe retained result");
    Check(ObserveExecution(completed, wake).Value == 42 && observationCalls == 1, "O04 no repeated execution");
    var replacement = new Observation(2, Task.FromResult(99), null, "Pending");
    Check(ReferenceEquals(replacement, ObserveExecution(replacement, wake)), "O05 stale wake ignored");
    wakeups.Writer.TryWrite(2);
    wakeups.Writer.TryWrite(2);
    var batch = new System.Collections.Generic.HashSet<int>();
    while (wakeups.Reader.TryRead(out var id)) batch.Add(id);
    Check(batch.Count == 1 && batch.Aggregate(replacement, ObserveExecution).Value == 99, "O06 coalesced wakeups");
    Check(ObserveExecution(new Observation(3, Task.FromException<int>(new Exception("probe")), null, "Pending"), 3).Status == "Failed", "O07 failure observed");
    Check(ObserveExecution(new Observation(4, Task.FromCanceled<int>(new CancellationToken(true)), null, "Pending"), 4).Status == "Cancelled", "O08 cancellation observed");
}
await notifier;
static Observation ObserveExecution(Observation state, int id)
{
    if (state.Id != id || state.Status != "Pending" || !state.Execution.IsCompleted) return state;
    if (state.Execution.IsCanceled) return state with { Status = "Cancelled" };
    if (state.Execution.IsFaulted) { _ = state.Execution.Exception; return state with { Status = "Failed" }; }
    return state with { Value = state.Execution.GetAwaiter().GetResult(), Status = "Available" };
}

// Concurrent workload with process-wide allocation and GC counters.
foreach (var workload in new[] { "immediate", "async", "cpu" })
foreach (var count in new[] { 1, 10, 100, 1000 })
foreach (var mode in new[] { "Task", "ValueTask", "IO", "Eff", "Fork" })
{
    async ValueTask<int> Work()
    {
        if (workload == "async") await Task.Delay(1);
        if (workload == "cpu") { int sum = 0; for (int i = 0; i < 10000; i++) sum = unchecked(sum + i); return sum == 49995000 ? 1 : 0; }
        return 1;
    }
    async Task<int> Run()
    {
        var io = IO.liftAsync<int>(async _ => await Work());
        return mode switch
        {
            "Task" => await Work().AsTask(),
            "ValueTask" => await Work(),
            "IO" => await io.RunAsync(),
            "Eff" => await Eff<ProbeRuntime,int>.LiftIO(io).RunIO(new ProbeRuntime(0)).RunAsync(),
            _ => await (await io.Fork().RunAsync()).Await.RunAsync()
        };
    }
    await Run();
    var allocation = GC.GetTotalAllocatedBytes(true);
    var gc = Enumerable.Range(0,3).Select(GC.CollectionCount).ToArray();
    var timer = System.Diagnostics.Stopwatch.StartNew();
    // Bound in-flight operations to avoid exhausting runner threads.
    int total = 0;
    for (int offset = 0; offset < count; offset += 32)
        total += (await Task.WhenAll(Enumerable.Range(0, Math.Min(32,count-offset)).Select(_ => Run()))).Sum();
    timer.Stop();
    if (total != count) throw new Exception("Concurrent benchmark mismatch");
    Console.WriteLine($"LOAD {workload} {mode} n={count} ms={timer.Elapsed.TotalMilliseconds:F4} allocated={GC.GetTotalAllocatedBytes(true)-allocation} gc={string.Join(",",Enumerable.Range(0,3).Select(i=>GC.CollectionCount(i)-gc[i]))} threads={System.Diagnostics.Process.GetCurrentProcess().Threads.Count}");
}

// Direct IO execution with owned environment and linked cancellation, no Fork.
foreach (var outcome in new[] { "success", "failure", "cancel" })
{
    using var owner = new CancellationTokenSource();
    using var child = CancellationTokenSource.CreateLinkedTokenSource(owner.Token);
    var gate = new TaskCompletionSource<int>(TaskCreationOptions.RunContinuationsAsynchronously);
    var resource = new ProbeResource();
    int calls = 0;
    var io = IO.liftAsync<int>(async e =>
    {
        Interlocked.Increment(ref calls);
        e.Resources.Acquire(resource);
        return await gate.Task.WaitAsync(e.Token);
    });
    Check(calls == 0, "N deferred " + outcome);
    var running = io.RunAsync(child.Token).AsTask();
    var snapshot = new Observation(1, running, null, "Pending");
    Check(ReferenceEquals(snapshot, ObserveExecution(snapshot, 1)), "N pending " + outcome);
    if (outcome == "success") gate.SetResult(42);
    else if (outcome == "failure") gate.SetException(new InvalidOperationException("direct failure"));
    else owner.Cancel();
    try { await running.WaitAsync(TimeSpan.FromSeconds(5)); }
    catch (InvalidOperationException) when (outcome == "failure") {}
    catch (OperationCanceledException) when (outcome == "cancel") {}
    var next = ObserveExecution(snapshot, 1);
    Check(next.Status == (outcome == "success" ? "Available" : outcome == "failure" ? "Failed" : "Cancelled"), "N terminal " + outcome);
    Check(calls == 1 && resource.Disposals == 1, "N once and cleanup " + outcome);
    Check(ReferenceEquals(next, ObserveExecution(next, 1)), "N stable observation " + outcome);
}

// Responsiveness matrix: real single-thread message queue, independent gate/watchdog.
foreach (var mode in new[] { "Run", "RunAsync", "RunEnv", "RunAsyncEnv", "PostRun", "PostAsync", "WorkerRun", "WorkerAsync", "Fork" })
foreach (var workload in new[] { "immediate", "async", "cpu", "mixed" })
{
    var ui = new ProbeSyncContext();
    var env = EnvIO.New(syncContext: ui);
    var entered = new TaskCompletionSource<int>(TaskCreationOptions.RunContinuationsAsynchronously);
    var gate = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
    var finished = new TaskCompletionSource<int>(TaskCreationOptions.RunContinuationsAsynchronously);
    var heartbeat = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
    var resource = new ProbeResource();
    var io = IO.liftAsync<int>(async e =>
    {
        e.Resources.Acquire(resource);
        entered.TrySetResult(Environment.CurrentManagedThreadId);
        if (workload == "async" || workload == "mixed")
            await gate.Task.WaitAsync(e.Token).ConfigureAwait(false);
        if (workload == "cpu" || workload == "mixed")
        {
            var sw = System.Diagnostics.Stopwatch.StartNew();
            while (sw.ElapsedMilliseconds < 150) Thread.SpinWait(100);
        }
        return 42;
    });
    async Task Execute()
    {
        try
        {
            int value = mode switch
            {
                "Run" => io.Run(),
                "RunAsync" => await io.RunAsync(),
                "RunEnv" or "WorkerRun" => io.Run(env),
                "RunAsyncEnv" or "WorkerAsync" => await io.RunAsync(env),
                "PostRun" => io.Post().Run(env),
                "PostAsync" => await io.Post().RunAsync(env),
                _ => await (await io.Fork().RunAsync(env)).Await.RunAsync()
            };
            finished.TrySetResult(value);
        }
        catch (Exception ex) { finished.TrySetException(ex); }
    }
    // PostRun from UI can deadlock by posting to itself. Run it on a worker,
    // and separately test self-post in an isolated process in future.
    if (mode.StartsWith("Worker") || mode == "PostRun") _ = Task.Run(Execute);
    else ui.Post(async _ => await Execute(), null);
    var thread = await entered.Task.WaitAsync(TimeSpan.FromSeconds(5));
    var timer = System.Diagnostics.Stopwatch.StartNew();
    ui.Post(_ => heartbeat.TrySetResult(true), null);
    var responsive = await Task.WhenAny(heartbeat.Task, Task.Delay(50)) == heartbeat.Task;
    gate.TrySetResult(true);
    if (await Task.WhenAny(finished.Task, Task.Delay(1000)) != finished.Task)
    {
        Console.WriteLine($"AR {mode} {workload} TIMEOUT responsive50={responsive} workOnUI={thread == ui.ThreadId}");
        // Deliberately abandon this isolated background context; process exit reclaims it.
        continue;
    }
    Check(await finished.Task == 42, "AR result " + mode + " " + workload);
    await heartbeat.Task.WaitAsync(TimeSpan.FromSeconds(5));
    Console.WriteLine($"AR {mode} {workload} responsive50={responsive} workOnUI={thread == ui.ThreadId} elapsed_ms={timer.Elapsed.TotalMilliseconds:F2}");
    env.Dispose();
    ui.Dispose();
}

// Matched interpreter benchmark, worker context (no UI capture).
await Task.Run(async () =>
{
    foreach (var workload in new[] { "sync", "yield" })
    foreach (var mode in new[] { "Run", "RunAsync" })
    {
        var io = workload == "sync" ? IO.lift(() => 42) : IO.liftAsync<int>(async _ => { await Task.Yield(); return 42; });
        var times = new List<double>();
        var allocations = new List<long>();
        for (int rep = -1; rep < 5; rep++)
        {
            var before = GC.GetTotalAllocatedBytes(true);
            var sw = System.Diagnostics.Stopwatch.StartNew();
            int sum = 0;
            for (int i = 0; i < 1000; i++)
                sum += mode == "Run" ? io.Run() : await io.RunAsync();
            sw.Stop();
            Check(sum == 42000, "RB result");
            if (rep >= 0) { times.Add(sw.Elapsed.TotalMilliseconds); allocations.Add(GC.GetTotalAllocatedBytes(true)-before); }
        }
        times.Sort(); allocations.Sort();
        Console.WriteLine($"RB {workload} {mode} median_ms={times[2]:F4} median_bytes={allocations[2]}");
    }
});
// Sustained heartbeat while direct asynchronous work or offloaded CPU runs.
foreach (var mode in new[] { "async", "worker-cpu", "ui-cpu" })
{
    using var ui = new ProbeSyncContext();
    using var env = EnvIO.New(syncContext: ui);
    var started = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
    var done = new TaskCompletionSource<int>(TaskCreationOptions.RunContinuationsAsynchronously);
    var io = IO.liftAsync<int>(async e =>
    {
        started.TrySetResult(true);
        if (mode == "async") await Task.Delay(600,e.Token);
        else { var clock = System.Diagnostics.Stopwatch.StartNew(); while(clock.ElapsedMilliseconds < 600) Thread.SpinWait(100); }
        return 42;
    });
    ui.Post(async _ =>
    {
        try { done.TrySetResult(mode == "worker-cpu" ? await Task.Run(async () => await io.RunAsync(env)) : await io.RunAsync(env)); }
        catch(Exception ex) { done.TrySetException(ex); }
    },null);
    await started.Task.WaitAsync(TimeSpan.FromSeconds(5));
    int sent = 0, timely = 0;
    var beats = new List<Task<double>>();
    while (!done.Task.IsCompleted)
    {
        var beat = new TaskCompletionSource<double>(TaskCreationOptions.RunContinuationsAsynchronously);
        var clock = System.Diagnostics.Stopwatch.StartNew();
        ui.Post(_ => beat.TrySetResult(clock.Elapsed.TotalMilliseconds),null);
        beats.Add(beat.Task); sent++;
        await Task.Delay(20);
    }
    Check(await done.Task == 42, "HB result");
    var delays = await Task.WhenAll(beats).WaitAsync(TimeSpan.FromSeconds(5));
    timely = delays.Count(x => x <= 50);
    Console.WriteLine($"HB {mode} sent={sent} timely={timely} max_ms={delays.DefaultIfEmpty(0).Max():F2}");
    Check(sent > 0 && (mode == "ui-cpu" ? timely < sent : timely >= sent * 0.9), "HB responsiveness " + mode);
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

record RequestState(int Request, int? Result);

enum ChildCondition { Pending, Available, Failed }
enum PageCondition { Loading, Ready, Degraded, Unavailable }
record PageModel(ChildCondition Profile, ChildCondition Trajectory, ChildCondition Photo);

record ProbeRuntime(int Offset);

sealed class ProbeSyncContext : SynchronizationContext, IDisposable
{
    readonly System.Collections.Concurrent.BlockingCollection<(SendOrPostCallback Callback, object? State)> queue = new();
    readonly Thread worker;
    readonly TaskCompletionSource<int> ready = new(TaskCreationOptions.RunContinuationsAsynchronously);
    public int ThreadId { get; }
    public ProbeSyncContext()
    {
        worker = new Thread(() =>
        {
            SetSynchronizationContext(this);
            ready.SetResult(Environment.CurrentManagedThreadId);
            foreach (var item in queue.GetConsumingEnumerable()) item.Callback(item.State);
        }) { IsBackground = true };
        worker.Start();
        ThreadId = ready.Task.WaitAsync(TimeSpan.FromSeconds(5)).GetAwaiter().GetResult();
    }
    public override void Post(SendOrPostCallback d, object? state) => queue.Add((d, state));
    public void Dispose()
    {
        queue.CompleteAdding();
        if (!worker.Join(TimeSpan.FromSeconds(5))) throw new TimeoutException("UI thread did not stop");
        queue.Dispose();
    }
}

sealed class ProbeResource : IDisposable
{
    public int Disposals;
    public TaskCompletionSource<bool> Released { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);
    public void Dispose() { Interlocked.Increment(ref Disposals); Released.TrySetResult(true); }
}

record Observation(int Id, Task<int> Execution, int? Value, string Status);
