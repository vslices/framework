# Validation, migration and decision record

Status: research plan. No code changes or compiled experiments are implied by these documents.

## 1. Decision status

| Topic | Status | Rationale |
| --- | --- | --- |
| Preserve point/displacement distinction and no intrinsic Moment origin | Established design direction | Existing affine model; no point addition |
| Preserve generic Duration and allow more precise carriers | Explicit user direction | Precision is not a distinct semantic magnitude |
| Easy consumer API, rich internal atomic composition | Explicit user direction | Reusable laws/capabilities, low consumer complexity |
| Separate elapsed and civil/calendar operations; preserve explicit evidence | Design direction | Different semantics and ownership |
| Extract AdditiveGroup, AdditiveTorsor and OrderedSpace | Proposed | Discrete translation and order do not require scalar action |
| Retain QuantitySpace as composition with coherence laws | Proposed | Existing order/vector/coordinate relationship has independent value |
| ThermalDifference naming | Preferred candidate, not adopted | Shorter; definition must exclude heat/energy; migration required |
| Rational arithmetic as reusable atom | Research preference | Exact scales and calculations across temporal and non-temporal cases |
| Canonical Moment carrier: Rational vs integer grid vs decimal | Open | Validate algebra, performance, range, interoperability |
| Exact coordinate scale and conversion machinery | Proposed | Concrete Duration conversion bug and Fahrenheit pressure |
| Scalar field/ring contracts, partial actions | Open | Need truthful laws and concrete generic consumer pressure |
| OrderedSpace law set, QuantitySpace coordinate coherence | Proposed | Test exact and approximate realizations independently |
| ScalarCoordinate, metric/quantization interfaces | Deferred | Pure functions may be sufficient; no speculative generalization |
| Timeline scale, leap seconds, epoch/range, resolution | Open | POSIX-like first model is a candidate; science/interop may change scope |
| Civil/zone/interval/recurrence/business APIs | Proposed | Names and semantics need individual design |
| Third-party dependencies, performance strategy | Open | Evaluate licensing, target compatibility and benchmarks |
| Compatibility strategy | Open | Public types, operators, serializers and dependent packages affected |

These statuses distinguish explicit user direction from inferred proposals. No speculative interface is accepted just by being written here.

## 2. Law verification

Existing DiscreteSpaceSemanticLaws checks witness-based equality properties. Extend the same pattern only when the new contracts are promoted. IDs below are candidates, not allocated authoritative IDs.

| ID | Law |
| --- | --- |
| AG001 | a+0=a=0+a |
| AG002 | a+(-a)=0 |
| AG003 | (a+b)+c=a+(b+c) |
| AG004 | a+b=b+a |
| AG005 | a-b=a+(-b) |
| AT001 | p+0=p |
| AT002 | (p+u)+v=p+(u+v) |
| AT003 | p+(q-p)=q |
| AT004 | (p+v)-p=v |
| AT005 | p-q=-(q-p) |
| AT006 | (p+v)-(q+v)=p-q |
| VS001 | 1*v=v; 0*v=0 |
| VS002 | (s*t)*v=s*(t*v) |
| VS003 | s*(u+v)=s*u+s*v |
| VS004 | (s+t)*v=s*v+t*v |
| VS005 | (v/s)*s=v for nonzero scalar s, if exact field action |
| OS candidate | Totality, antisymmetry, transitivity, equality/CompareTo/operator coherence |
| QS candidate | Order/translation compatibility; coordinate preserves additive and scalar structure and reflects order |

Add tests for nonempty torsor witnesses; reconstruction plus recovery imply uniqueness of translation under the intended laws. Affine combination reference independence and endpoint interpolation are useful derived checks. Quantization has separate laws; do not assert round-trip equality after intentional rounding. Test nonfinite inputs, overflow, representability, and invalid operations explicitly.

Mathematical laws on exact models are different from observed behavior of finite carriers. For partial operations, specify admissible inputs and intermediate representability and verify both successful and failing cases; do not vacuously declare laws true by skipping all hard cases. Approximate error bounds must be separate from semantic equality, which remains coherent with hash. A finite/approximate implementation does not become a strict vector space merely by passing ordinary examples. Property tests are evidence, not formal universal proofs.

## 3. Experiments and sequencing

1. Establish baseline test/build results; locate all uses of AffineSpace, VectorSpace, QuantitySpace, Duration and Moment.
2. Prototype AdditiveGroup/Torsor with exact BigInteger grid, strict rational affine line and 2D affine geometry. Verify temperature semantics and the discrete-versus-rational distinction. Compile interface inheritance and generic helpers.
3. Evaluate rational implementations and exact coordinate scales. Test conversion of 1,000,000 microseconds to one integral second, fractional target scales, Fahrenheit 5/9, large intermediates and float exact-vs-text interpretations. Resolve generic Duration arity collision and nominal closure.
4. Compare rational/decimal/integer Moment prototypes using correctness, supported range, performance, allocation and interop evidence. Include far-from-epoch small deltas, half-nanoseconds, negative epochs, division by 3, reconstruction and exact/rounded DateTimeOffset conversion.
5. Promote minimal truthful atoms and implement laws alongside them. Decide whether any current vector contracts must be narrowed or documented as approximate realizations; audit Money, Duration, ThermalDifference and all other implementers.
6. Realize temporal geometry and the ergonomic facade; then civil calendars, zones, temporal regions, adjusters/recurrences and business calendars. Each layer must supply evidence before expanding the next.
7. Run interoperability and differential checks throughout. Compare Noda Time/Temporal/Jiff/other reference behaviors only where timeline scale, calendar and rounding policies match. Use explicit expected divergences for stronger guarantees or deliberate policy differences.

Benchmark common instant construction, translation, subtraction, comparison, conversion, formatting and bulk operations; measure allocations and runtime against baseline under realistic workloads. Include fraction-heavy adversarial cases and denominator growth; define resource limits where necessary without silently rounding. No performance claims before measurement.

## 4. Temporal edge-case suite

- Before/after epoch, equal instants expressed with different offsets, zero/negative displacement, min/max supported range, exact nanosecond and finer fractional operations, overflow and invalid input.
- Floor/ceil/round around negative coordinates, ties, anchors, zero step, idempotence and error bounds; midpoint and relative-position zero denominator.
- Leap years including century exceptions; Jan 31 + month under all policies; non-invertible clamp; ISO week/year boundaries and fiscal rules.
- DST overlaps/gaps, fixed offsets vs zone identity, 23/25-hour civil days, historical non-hour transitions, skipped dates and midnight gaps. Pin rule data version and calendar.
- Empty, adjacent, overlapping and disjoint intervals, unions with gaps, differences splitting regions, membership at endpoints and optional unboundedness.
- Recurrences on the 29th/30th/31st, exclusions, counts, end constraints, leap days, zone policies and bounded generation.
- Business days under different weekends, holidays, exceptional shifts, negative/zero offsets, working duration over transitions and endpoints.
- Formatting, parsing, round-trips, JSON/database precision and out-of-range values; explicit errors instead of silent loss. Clock tests with injected TimeProvider or equivalent; distinguish wall and monotonic clocks.

## 5. Migration checklist

Inspect public constructors, Moment.Value (DateTimeOffset), ToDateTimeOffset, arithmetic returning Duration<double>, all Clock/Delay/SystemTimeIO surfaces, Work consumers and Grounding adapters. Evaluate time-provider precision, negative delays and delay range/cancellation. Review serializers, database mappings, generated code, package versioning and external consumers. Do not remove a public contract without an explicit compatibility decision; a compatibility adapter that rounds must document or expose the loss.

Renaming TemperatureDifference to ThermalDifference, changing generic constraints, and changing Coordinate.ReferenceScale or CanonValue semantics may be breaking changes. Prefer staged migration with documented compatibility where truthful. Do not create an ambiguous implicit conversion between approximate and exact carriers. Test compilation for existing consumers and ensure namespace/arity conventions remain sound.

## 6. Completion criteria

A design phase closes when the semantic boundaries, law set, failure policies, canonical carrier and compatibility decisions are justified by concrete cases. A realization phase closes only after relevant tests, compilation, interop and measured performance evidence are available. A claim of parity or improvement over other libraries requires an explicit capability comparison and validated examples, not simply a larger API count.

Preserve contradictions discovered during implementation and revise the design rather than forcing implementation into an attractive but false abstraction.
