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
