# Views effectful state — initial probe

Pinned to .NET 10 and LanguageExt.Core 5.0.0-beta-78, matching VSlices.
Run: dotnet run --project experiments/views-effectful-state

This first probe compares Task, IO.RunAsync and Fork/Await using a controlled completion gate, not timing assumptions. The immutable state retains a deferred IO; the runner owns the active execution and supplies an observation to Update. This is an experimental mechanism, not a selected architecture. The Task control deliberately shares the state shape for comparison.

Checks: deferred construction, single execution, messages while pending, no-op reference identity, sibling sharing, result incorporation, previous snapshot conservation. Re-awaiting the outer Task does not prove repeated ForkIO.Await semantics; a separate probe is needed.

Pending: direct repeated Await, EnvIO lifetime and cancellation, errors, stale results, notification batching, Eff, hierarchy, WASM, performance. No performance claims. Compilation and execution must be verified by CI.
