# Temporal design — research and decision record

Status: **design candidate; not an adopted specification**.
Date: 2026-11-27.
Baseline: framework commit 5431c91d77ce42d46b4d96c539972fa0c1a755d3.

## Purpose

The original pressure is to make Moment and date/time handling exceptionally convenient, at least comparable in useful capability to mature temporal libraries, without abandoning VSlices' semantic-first architecture. The investigation expanded into reusable algebraic and numerical atoms. The objective is not to reproduce Moment.js or to make Moment a universal date utility.

> Semantic richness through atomic composition. Operational simplicity through semantic realization.

> Make temporal complexity a property of the library, not a responsibility of the developer.

A consumer should be able to express ordinary intent without knowing how to implement rational arithmetic, resolve a zone transition, or derive a temporal adjustment. Internally, each operation should be factored into the smallest truthful capabilities, with independently testable laws and visible policy boundaries. Not every atom is an interface: a pure function, a numeric realization or explicit evidence may be sufficient.

## Reading path

1. [Algebraic spaces](algebraic-spaces.md): equality, additive structure, torsors, affine and vector geometry, order and quantities.
2. [Numerical realization and quantities](numerical-realization.md): exact rationals, coordinates, conversion, quantization, and performance.
3. [Temporal semantic model and API](temporal-model.md): Moment, civil time, calendars, zones, regions, patterns, business calendars, interoperability.
4. [Validation and decision record](validation-and-decisions.md): law checks, migration, experiments, decision status and unresolved questions.

## Existing evidence

- [Spaces overview](../../../src/VSlices.Spaces/README.md)
- [AffineSpace](../../../src/VSlices.Spaces/AffineSpace.cs), [VectorSpace](../../../src/VSlices.Spaces/VectorSpace.cs), [QuantitySpace](../../../src/VSlices.Spaces/QuantitySpace.cs), [DiscreteSpace](../../../src/VSlices.Spaces/DiscreteSpace.cs)
- [Quantity model](../../../src/VSlices.Spaces/Quantities/README.md), [Duration](../../../src/VSlices.Spaces/Quantities/Duration.cs), [Temperature](../../../src/VSlices.Spaces/Quantities/Temperature.cs), [Coordinate](../../../src/VSlices.Spaces/Quantities/Abstract/Coordinate.cs)
- [Moment](../../../src/VSlices.Spaces/Temporal/Moment.cs), [Moment tests](../../../tests/VSlices.Spaces.Tests/MomentTests.cs), [Temperature tests](../../../tests/VSlices.Spaces.Tests/TemperatureTests.cs)
- [Space modeling laws](../modeling.md)

The baseline Moment uses DateTimeOffset and Duration<double>; the current Duration family separates nominal closure (SELF), coordinate (C), and numeric carrier (T). Temperature is an affine point, TemperatureDifference is its vector, and PhysicalTemperature establishes a separate admissible subset. QuantitySpace currently combines vector operations, ordering and CanonValue. These are existing implementations, not proofs of the mathematical laws suggested by their names.

## Comparison targets

These are research and differential-testing references, not dependencies or claims of completed parity. Inspect the relevant versions before selecting implementation mechanisms.

| Reference | Capability pressure |
| --- | --- |
| [Noda Time](https://nodatime.org/) (.NET) | Semantic separation of instants, dates, durations, periods, calendars, zones and interval boundaries |
| [Temporal](https://tc39.es/proposal-temporal/docs/) (JavaScript) | Rich immutable API, explicit overflow/disambiguation/rounding, civil and zoned representations |
| [Jiff](https://docs.rs/jiff/latest/jiff/) (Rust) | Checked arithmetic, timestamp versus calendar span, zone transitions, ergonomics |
| [java.time](https://docs.oracle.com/en/java/javase/21/docs/api/java.base/java/time/package-summary.html) (JVM) | Temporal adjusters, clocks and composable civil operations |
| [Moment.js](https://momentjs.com/docs/) | Fluent everyday operations; do not copy mutation or implicit context |
| [dateutil](https://dateutil.readthedocs.io/) (Python) | Recurrence generation and calendrical displacement |
| [Carbon](https://carbon.nesbot.com/) (PHP) | Everyday business-date ergonomics |
| [ICU](https://unicode-org.github.io/icu/) and [CLDR](https://cldr.unicode.org/) | Internationalization, cultural calendars and formatting |
| [RFC 5545](https://www.rfc-editor.org/rfc/rfc5545), [RFC 3339](https://www.rfc-editor.org/rfc/rfc3339), [RFC 9557](https://www.rfc-editor.org/rfc/rfc9557) | Recurrence and exchange standards |

No single comparison establishes superiority. Define a capability matrix and test explicit edge cases before claiming parity or improvement. The current documents are a research baseline, not an implementation authorization or a decision to create new physical packages.

## Ownership

Space establishes meaning; Grounding establishes contact. Pure transformation can consume explicitly supplied evidence (zone rules, holidays, calendar rules, clock observation). Acquisition of that evidence belongs to Grounding; executable orchestration belongs to Work. Do not turn a pure operation into an effect just because its evidence can be acquired externally.
