# Numerical realization — carriers, coordinates and conservation

Status: proposal. See [algebraic spaces](algebraic-spaces.md).

## 1. Preserve the existing dimensions

The Duration<SELF,C,T> family separates nominal closure, measurement coordinate, and numeric carrier. Increasing precision should use that architecture, not create a new semantic concept merely because a backing changes. Duration<T> is currently seconds-based. The concrete Duration<C,T> spelling previously suggested collides with the existing Duration<SELF,T> (same generic arity in C#). Resolve naming/realization with a small compile experiment before exposing it. Preserve nominal closure for domain-specialized durations; do not force unrelated specialized types to become interchangeable.

Coordinate.ReferenceScale is currently decimal, oriented as 1 coordinate unit = scale * canonical reference unit. Seconds remain the canonical reference of duration; candidate fixed coordinates include weeks (604800), days (86400), hours (3600), minutes (60), seconds (1), milliseconds (1/1000), microseconds (1/1000000), nanoseconds (1/10^9), picoseconds, femtoseconds and attoseconds (1/10^12, 1/10^15, 1/10^18). Fixed days/weeks are elapsed quantities, never civil calendar steps. Months and years have no constant duration scale. Duration may represent finer displacements than a particular Moment realization can consume.

Consumer API candidates (not compilable promises):

~~~csharp
var timeout = Duration.Minutes(5m);
var precise = timeout.As<Rational>();
var ns = precise.In<Nanoseconds>();
var converted = precise.ConvertExact<Nanoseconds, Int128>();
~~~

Keep generic carrier inference and avoid defaulting all construction to double. Specify whether conversion retains or changes the nominal type; never silently erase a domain specialization.

## 2. Concrete bug pressure

Current Duration.ConvertToLeft converts the incoming value and both reference scales to the destination carrier before multiplication/division:

~~~csharp
var rightValue = T.CreateChecked(right.Value);
var rightScale = T.CreateChecked(RIGHT_C.ReferenceScale);
var leftScale = T.CreateChecked(C.ReferenceScale);
return rightValue * rightScale / leftScale;
~~~

For a long destination in seconds, 1,000,000 microseconds should become 1 second, but converting the scale 0.000001 to long first yields zero. A fractional target scale may become zero, causing division by zero. Intermediates may also overflow even when the final result fits. Do not treat CreateChecked as an exact-conversion guarantee.

Correct conceptual evaluation: source value * source scale / destination scale, then establish the target carrier. Preserve exact information through the transformation when possible and only materialize at the boundary.

Temperature supplies independent evidence: Fahrenheit.ReferenceScale is currently 5m/9m, rounded before any conversion happens. Temperature tests already use tolerances for some Fahrenheit conversions. Representing the scale as exact 5/9 removes that premature loss, but conversion to decimal can still be inexact. Temperature point conversion includes origin offset; a thermal displacement conversion includes scale only. Review both.

## 3. Rational as a reusable numerical atom

A rational number is n/d, n and d integers, d nonzero. Candidate exact implementation: BigInteger numerator and denominator, canonical normalization (positive denominator, gcd reduction, unique zero), exact arithmetic, equality/hash/order, comparison and conversion. Division by zero remains undefined. The rational field does not represent every real value; no claim about the physical continuity of time follows from using it.

Potential reuse: duration, thermal differences, length and scale factors, speed ratios, monetary exchange evidence, probabilities and affine interpolation. It is not necessary for every quantity to store a Rational; exact intermediate calculations may be sufficient. An external library or existing implementation could be preferable to building our own. Evaluate licensing, maintenance, API, interoperability with INumber<T>/INumberBase<T>, normalization, default-value invariants, finite input handling and allocations. A mathematically correct rational cannot promise exact conversion to decimal or floating point in general.

Example: one second divided by three is 1/3 s. Adding three such durations is exactly 1 s in rational arithmetic. Integer division truncates; decimal division may round. Exact arithmetic and materialization are distinct stages:

~~~text
semantic operation -> exact calculation -> explicit carrier establishment
~~~

Choose an optimized fast path only if it preserves the result of the general exact path. Potential compact representations for small integers/fractions and promotion on overflow should be investigated, not assumed necessary or faster. Benchmark allocation, gcd cost, comparison, arithmetic and common workloads; test fast and general paths differentially. Do not make a new dependency decision before this evidence.

## 4. Conversion contract candidates

| Mode | Semantics |
| --- | --- |
| ConvertExact | Succeeds only if the semantic value is preserved exactly; otherwise explicit failure |
| ConvertChecked | If retained, document target numeric conversion semantics and overflow behavior; it may round/truncate and must not be mistaken for exact |
| ConvertRounded | Explicit rounding policy and target resolution, with range checks |

Prefer Fin<T> for expected failure, consistent with repository guidelines; exact names and throwing adapters remain open. Distinguish value of a binary floating-point number (exact dyadic rational) from its shortest decimal rendering. Example: double 0.1 is not exactly 1/10; parsing text "0.1" into a rational is exact 1/10. State which input semantics each conversion offers. Reject nonfinite values where the target concept requires finite quantities. Investigate cross-coordinate comparison, overflow, signed zero, NaN and hash/equality coherence; do not introduce tolerance into semantic equality.

A general conversion facility may be shared by quantities, but first implement and validate concrete Duration and Temperature cases. Coordinate scale type migration touches all quantity families and may be a public breaking change. Preserve exact rational scale metadata and review whether existing decimal ReferenceScale can coexist as an explicit projection.

## 5. Quantization and alignment

Quantization maps a value to a representable grid using a specified resolution, anchor and policy. For affine points, the anchor is a point, not an intrinsic zero. For a line with signed coordinate x, positive step h and anchor a, form (x-a)/h, select an integer by a rounding policy, then reconstruct a+k*h. Floor, ceiling, toward zero and nearest (with explicit tie policy such as half-even) are different. Negative coordinates and ties require tests; truncation toward zero is not floor.

Exact projection must fail if the value lies between grid points or outside the target range. Rounded projection may expose the error or residual when useful, but this is not required of every convenience API. Requantization to the same grid should be idempotent; floor and ceiling bracket the input, nearest error is at most half a step, subject to supported range. A zero or negative step is invalid.

Candidate reuse: ticks/nanoseconds for time, currency minor units, sensor resolution, pixels, audio sample intervals. Rules for financial rounding, sensor resolution or a calendar are domain evidence, not universal numeric defaults. Do not introduce a common interface just because these examples share a formula; use pure functions where enough.

## 6. Competing temporal carriers

| Candidate | Geometry | Benefits | Constraints |
| --- | --- | --- | --- |
| decimal seconds | Approximate finite affine realization | Simple and familiar, high decimal precision | Fixed range, variable resolution, rounding and overflow |
| integer nanoseconds | Exact additive geometry if unbounded; bounded representation has partial action | Fast interop, clear resolution, mature precedent | Cannot represent fractional nanoseconds; Int128 finite, BigInteger unbounded numerical range |
| rational seconds | Exact affine geometry over Q if unbounded | Exact division, interpolation and coordinate conversions | Cost, representation growth, generic math integration, interop quantization |

Earlier candidate Int128 nanoseconds + Duration<decimal> is not a total exact affine action: decimal admits sub-nanosecond values. A finite supported range of +/-100 million days (Temporal precedent) permits exact nanosecond differences in decimal but does not fix the mismatch for arbitrary decimal shifts or overflow at boundaries.

Current research preference: prototype rational seconds as a canonical Moment/Duration realization because it creates reusable numerical atoms, and compare against a discrete nanosecond representation and a decimal baseline. This is not a settled carrier decision. A nanosecond grid may be a better product tradeoff; exact arithmetic may still be used internally before materializing into that grid. Prefer user-facing simplicity; never mandate consumers learn Rational merely to add 30 minutes.
