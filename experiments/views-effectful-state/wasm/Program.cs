using LanguageExt;
using System.Runtime.InteropServices.JavaScript;
partial class Probe
{
    static void Main() { }
    [JSExport]
    public static async Task<string> Run()
    {
        var results = new List<string>();
        async Task Test(string name, Func<Task> test)
        {
            try { await test().WaitAsync(TimeSpan.FromSeconds(5)); results.Add(name + ": PASS"); }
            catch (Exception e) { results.Add(name + ": " + e.GetType().Name + " " + e.Message); }
        }
        void Check(bool condition) { if (!condition) throw new Exception("Assertion failed"); }
        await Test("IO", async () => { int calls = 0; var io = IO.liftAsync<int>(async _ => { await Task.Yield(); return ++calls; }); Check(calls == 0); Check(await io.RunAsync() == 1); });
        await Test("Eff", async () => { var eff = Eff<int,int>.LiftIO(rt => IO.lift(() => rt + 1)); Check(await eff.RunIO(41).RunAsync() == 42); });
        await Test("Cancel", async () => { using var c = new CancellationTokenSource(); using var env = EnvIO.New(token:c.Token); var io = IO.liftAsync<int>(async e => { await Task.Delay(1000,e.Token); return 1; }); var t = io.RunAsync(env).AsTask(); c.Cancel(); try { await t; throw new Exception("Not cancelled"); } catch(OperationCanceledException) {} });
        await Test("Post", async () => { using var env = EnvIO.New(); Check(await IO.lift(() => 42).Post().RunAsync(env) == 42); });
        await Test("Resources", async () => { var resource = new Resource(); using(var env = EnvIO.New()) { await IO.liftAsync<int>(async e => { e.Resources.Acquire(resource); await Task.Yield(); return 1; }).RunAsync(env); } Check(resource.Count == 1); });
        await Test("SustainedAsync", async () =>
        {
            using var c = new CancellationTokenSource();
            var resource = new Resource();
            var io = IO.liftAsync<int>(async e => { e.Resources.Acquire(resource); await Task.Delay(600,e.Token); return 42; });
            var running = io.RunAsync(c.Token).AsTask();
            int beats = 0;
            while (!running.IsCompleted) { await Task.Delay(20); if (!running.IsCompleted) beats++; }
            Check(await running == 42 && resource.Count == 1 && beats >= 10);
            results.Add("SustainedAsync beats=" + beats);
        });
        await Test("RunImmediate", () => { Check(IO.lift(() => 42).Run() == 42); return Task.CompletedTask; });
        await Test("Fork", async () => { var fork = await IO.liftAsync<int>(async _ => { await Task.Yield(); return 42; }).Fork().RunAsync(); Check(await fork.Await.RunAsync() == 42); Check(await fork.Await.RunAsync() == 42); });
        return string.Join("\n",results);
    }
    sealed class Resource : IDisposable { public int Count; public void Dispose() => Count++; }
}