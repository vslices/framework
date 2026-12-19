# Views effectful state — initial probe

Pinned to .NET 10 and LanguageExt.Core 5.0.0-beta-78, matching VSlices.
Run: dotnet run --project experiments/views-effectful-state

This first probe compares Task, IO.RunAsync and Fork/Await using a controlled completion gate, not timing assumptions. The immutable state retains a deferred IO; the runner owns the active execution and supplies an observation to Update. This is an experimental mechanism, not a selected architecture. The Task control deliberately shares the state shape for comparison.

Checks: deferred construction, single execution, messages while pending, no-op reference identity, sibling sharing, result incorporation, previous snapshot conservation. Re-awaiting the outer Task does not prove repeated ForkIO.Await semantics; a separate probe is needed.

Pending: direct repeated Await, EnvIO lifetime and cancellation, errors, stale results, notification batching, Eff, hierarchy, WASM, performance. No performance claims. Compilation and execution must be verified by CI.

## Evidence — 2026-12-19
Native run [50495735666](https://github.com/vslices/framework/actions/runs/50495735666), commit 9a9a3f77436272b9b3b712571033902920408a93: success, including O01–O08 and 60 bounded-load configurations. Retained Task projection of ForkIO.Await supports nonblocking observation and identity-only wakeups; fault/cancel observation uses synthetic completed tasks. No visual framework or new monad.

Sequential 1000 Task.Yield operations, median ms: Task 2.0712, ValueTask 2.2435, IO 6.8514, Eff 7.1628, Fork 159.5280. Bounded async delay workload (1000, max 32 in flight): Task 37.1151 ms / 502984 bytes; ValueTask 37.5381 / 502424; IO 41.2094 / 1622424; Eff 43.4629 / 1782424; Fork 230.1842 / 4606936. Exploratory single runner, process-wide allocations, unequal wrapper overhead, no peak memory/thread measurement or statistical inference. CPU workload not guaranteed parallel. Fork cost warrants direct IO execution comparison with equivalent lifecycle semantics.

Browser run 50495578945 failed locating AppBundle after publish in both configurations, before browser execution. Asset discovery corrected in 54b1534ae315761242fd6c63a21f7854343dec74; browser compatibility remains unknown. Browser runner currently gates IO and Eff only; other capability results are diagnostic.

## Direct execution and browser evidence
Native [50496913234](https://github.com/vslices/framework/actions/runs/50496913234), commit 5c7fe6aaabc2a1cfa203db6c291dc87306f24298: all 15 N checks passed. RunAsync(linkedToken).AsTask() supports deferred start, pending observation, terminal success/failure/cancellation, one execution and one resource disposal, stable repeated observation. No Fork involved in N probes.

Browser [50496170648](https://github.com/vslices/framework/actions/runs/50496170648): IO, Eff, Cancel, Post and Resources passed in both configurations; Fork passed with threads enabled and failed without threads (PlatformNotSupportedException: Cannot wait on monitors on this runtime). Workflow success gates only IO/Eff, so individual logs are authoritative for the other probes. These are minimal probes, not full lifecycle parity or browser responsiveness evidence. Retain Fork as reference; direct execution is a candidate, not a final architecture. Equivalent lifecycle benchmarks and integrated browser tests remain pending. Minimal upstream reproduction deferred until PoC completion.

## Responsiveness matrix
[Run 50499438706](https://github.com/vslices/framework/actions/runs/50499438706), commit 3f8570ab67a1f327f639ea321150f0f5bfbb573e: 36 cases, 22 responsive, 6 temporary CPU blocks, 8 timeouts. Columns immediate/async/cpu/mixed: Run and RunEnv = responsive/timeout/blocked/timeout; RunAsync and RunAsyncEnv = responsive/responsive/blocked/responsive; PostRun and PostAsync = responsive/timeout/blocked/timeout; WorkerRun, WorkerAsync and Fork = responsive in all four. PostRun invoked from worker, PostAsync from UI. Worker modes use Task.Run. Single synthetic UI queue, one heartbeat within 50ms before releasing gate, CPU spin 150ms, ConfigureAwait(false) inside lifted work. Mixed result does not prove responsiveness throughout CPU continuation. Timeout contexts abandoned until process exit; not production cleanup or isolated process evidence. No real HTTP, sustained heartbeat, equivalent resource-cost benchmark, Run-specific performance or integrated WASM matrix yet. Results distinguish caller placement from interpreter semantics; no final architecture commitment.

## Final exploratory verification
Native run [50501516752](https://github.com/vslices/framework/actions/runs/50501516752), commit fee82b860ff44815241a2614611b1721c241b89c: matched 1000-operation benchmark, five measured repetitions after warmup. Sync Run 0.1349 ms / 576040 bytes; RunAsync 0.1884 ms / 576096 bytes. Yield Run 0.9564 ms / 1103992 bytes; RunAsync 0.8916 ms / 1102760 bytes. Process-wide allocations, sequential worker context, one runner, not universal performance estimates.
Sustained native heartbeat (600 ms work, 20 ms interval, 50 ms threshold): async 30/30 timely, max 0.45 ms; worker CPU 30/30, max 1.97 ms; UI CPU 2/30, max 600.01 ms. Synthetic UI queue, not renderer or HTTP.
Browser run [50501516744](https://github.com/vslices/framework/actions/runs/50501516744): SustainedAsync and RunImmediate passed in both thread configurations, 29 cooperative progress beats each; Fork again failed without threads and passed with threads. Browser beats are .NET timer progress, not measured DOM interaction latency. No claim of arbitrary CPU offloading in single-thread WASM.
Exploratory closure candidate: retain IO/Eff descriptions, separate execution placement, retained observation and visual incorporation. Run for suitable synchronous work, RunAsync for cooperative async work, explicit worker policy for CPU where supported. No new monad or final framework contract established. Production lifecycle, real renderer integration, equivalent scoped Fork costs and upstream reproduction remain follow-up work.
