# Temporal semantic model and API

Status: candidate design, no implementation yet. See [algebraic foundations](algebraic-spaces.md) and [numerical realization](numerical-realization.md).

## 1. Concept boundaries

| Concept | Meaning |
| --- | --- |
| Moment | Absolute instant on a declared timeline; no intrinsic civil date, zone, offset or epoch origin |
| Duration | Signed elapsed quantity, not a calendar period |
| LocalDate | Civil date interpreted in a calendar |
| LocalTime | Position within the civil clock cycle |
| LocalDateTime | Civil date and time not yet resolved to an instant |
| Calendar | Rules for civil date interpretation |
| CalendarPeriod | Structured displacement in civil units; not assumed to satisfy vector or torsor laws |
| TimeZone / Offset | Zone identity and rules versus a fixed offset |
| ZonedMoment | Instant together with zone and, where applicable, calendar context |
| TemporalInterval / DateRange | Regions of instant or civil time |
| IntervalSet | Possibly disconnected regions |
| Recurrence | Declarative pattern generating occurrences |
| Schedule / BusinessCalendar | Availability, working hours, holidays, fiscal/operational rules |

These are candidate names, not a declaration that all require new interfaces or separate packages. Calendar arithmetic needs context. LocalTime wraps around a clock; a cyclic space does not automatically give a linear elapsed duration. LocalDate has calendar-dependent rules and should not inherit affine structure merely because it supports adding days. An offset alone does not supply zone transitions.

## 2. Moment and elapsed arithmetic

Keep point translation and difference distinct:
- Moment + Duration -> Moment
- Moment - Duration -> Moment
- Moment - Moment -> Duration
- No point addition, point scaling or intrinsic zero.

Candidate core for the rational experiment:

~~~csharp
public sealed record Moment :
    AffineSpace<Moment, Duration<Rational>, Rational>,
    OrderedSpace<Moment>
{
    // Exact internal coordinate, not a public semantic scalar origin.
}
~~~

If a discrete integer implementation wins, use the truthful additive structure rather than falsely requiring rational vector closure. Preserve equality of instants independent of presentation offset; ordering, equality and hash must agree. Keep internal representation encapsulated. Interop epoch is a coordinate convention, not the semantic origin of Moment.

Start with an explicitly documented Unix/POSIX-like timeline without explicit leap-second representation; this is a proposal, not a claim that POSIX measures all physical elapsed time across leap seconds. Scientific pressure could justify separate UTC-with-leaps, TAI or GPS scales and conversions with evidence. Distinguish timestamp resolution from clock accuracy and distinguish wall-clock observation from monotonic elapsed measurement.

Candidate API (illustrative):

~~~csharp
var m = Moment.FromUnixSeconds(1_800_000_000);
var later = m + Duration.Minutes(30m);
var elapsed = later - m;
var third = m + (later - m) / 3;

m.AddSeconds(30);
m.AddHours(2);
m.IsBefore(later);
m.IsBetween(start, end);
m.FloorTo(Duration.Minutes(15m), anchor);
m.CeilingTo(Duration.Minutes(15m), anchor);
m.RoundTo(Duration.Minutes(15m), anchor, RoundingMode.HalfEven);
Moment.Lerp(start, end, factor);
m.RelativePosition(start, end);
~~~

Define signs of Since/Until, inclusion of IsBetween boundaries, interpolation vs extrapolation, zero-length relative-position failure, and default alignment anchor (candidate Unix Epoch). Helpers without explicit anchor must document the convention. A single unit of rounding is a duration, not necessarily a civil minute or day.

Construction/projection: Unix seconds, milliseconds, microseconds, nanoseconds; DateTimeOffset; UTC DateTime only when evidence establishes an instant; text parse with explicit accepted formats, culture and offset policy. DateTimeKind.Unspecified is not an instant. DateTimeKind.Local may require explicit zone evidence, not ambient interpretation. Exact and rounded projections to DateTimeOffset (100 ns ticks) and Unix integer coordinates should be distinguishable. Review JSON, database mappings, EF adapters, RFC 3339 / ISO 8601 and RFC 9557, and the compatibility of non-integral or out-of-range rational instants with conventional formats.

Provide safe named operations for expected failures such as unsupported resolution or range; if operators are retained they must not silently lose information. Avoid proliferating aliases without a use case.

## 3. Civil/calendar operations

Example surface:

~~~csharp
date.AddDays(10);
date.AddWeeks(2);
date.AddMonths(3);
date.AddYears(1);
date.StartOfMonth();
date.EndOfMonth();
date.StartOfQuarter();
date.EndOfYear();
date.Next(DayOfWeek.Monday);
date.Previous(DayOfWeek.Friday);
date.AddMonths(1, OverflowPolicy.Clamp);
date.TryAddMonths(1, OverflowPolicy.Reject);
~~~

Define calendar periods, component order, calendar differences, week/year boundary and week rules, leap years, eras, day-of-year, quarter/fiscal policies and locale-specific calendars. A calendar date range ending at EndOfMonth differs from an instant interval; prefer next-boundary-exclusive for instant ranges over subtracting an arbitrary tick.

January 31 + one month may clamp to February 28, reject the invalid day, or roll excess into March 3 (non-leap year). These policies are different transformations. Clamping is not invertible, repeated addition may differ from adding a combined period, and period components may not commute. A month or year is not a constant duration. A civil day in a zone is not necessarily 24 elapsed hours. Avoid ambiguous Moment.AddDays convenience: an unzoned instant may add a fixed 86400-second duration only if the naming/documentation makes that meaning clear; civil addition belongs to a calendar/context.

## 4. Zones and local mapping

Moment projected through explicit zone rules yields a contextualized ZonedMoment. Civil-to-instant mapping can be unique, ambiguous (overlap) or nonexistent (gap). Model the mapping evidence before choosing a resolution, and distinguish mapping failure from invalid input and unsupported range.

~~~csharp
var zoned = moment.InZone(santiago);
var tomorrow = zoned.AddDays(1); // civil
var elapsed = zoned.Add(Duration.Hours(24m)); // elapsed
var mapping = localDateTime.MapTo(santiago);
var strict = mapping.ResolveStrict();
var earlier = mapping.ResolveEarlier();
var later = mapping.ResolveLater();
~~~

Names are illustrative; earlier/later in a gap must explicitly define shift/selection semantics, and strict should reject non-unique mapping. Study explicit earlier/later, reject, forward/backward adjustment, compatible policies, and preservation of original offset when relevant. Include day-start gaps and skipped dates. IANA identity, historical rules, zone data version, fixed offsets, and provider acquisition are distinct. Use existing zone datasets/providers rather than inventing a database. Grounding acquires current zone data; pure Space transformations consume a specified rule set. Reproducibility requires versioned evidence where the result matters.

## 5. Temporal regions

Candidate default instant interval: [start,end), with validated ordering and explicitly defined empty semantics. Contains, Overlaps, Intersection, Union, Difference, Adjacent, SplitAt, Duration, complement relative to a bounded region, and enumeration/splitting by explicit granularity. General union or subtraction can produce disconnected sets; don't return a bounding hull as though it were the true union. Decide how empty intervals and adjacent intervals normalize, whether unbounded endpoints are needed, and how exact versus rounded projections interact with boundaries. Separate civil DateRange from elapsed intervals.

## 6. Adjusters and recurrence

Adjusters need not be a new universal abstraction; pure functions such as Func<LocalDate,LocalDate> or Func<LocalDate,Fin<LocalDate>> can compose start of next month, next-or-same weekday and add days. Make strict versus inclusive next/previous clear. Reuse the existing pure transformation vocabulary where it adds authority.

Recurrence is not repeated calendar addition. A rule anchored on the 31st may skip February while repeated clamping drifts to the 28th. Consider RFC 5545 semantics, anchored rules, counts, until, inclusions/exclusions, recurrence identity, frequencies, weekdays and ordinal weekdays, zone gap/overlap policies, lazy bounded enumeration and finite queries.

~~~csharp
var pattern = Recurrence.Monthly()
    .OnLast(DayOfWeek.Friday)
    .At(LocalTime.Of(17, 30))
    .InZone(santiago);

pattern.NextAfter(moment);
pattern.PreviousBefore(moment);
pattern.OccurrencesWithin(interval);
pattern.Take(10, from: moment);
~~~

Generation and scheduling are distinct: a rule describes occurrences; invocation/delay is effectful Work/Grounding. Avoid accidental unbounded search for unsatisfiable rules; define termination and resource policies.

## 7. Business and cultural temporal semantics

Business calendars may combine working weekdays, holidays, exceptions, shifts, partial days, working hours, region and zone, fiscal periods and effective rule changes. Do not assume weekends, public holidays or statutory deadline rules are universal. Holiday acquisition is evidence, not an ambient pure method.

~~~csharp
calendar.IsBusinessDay(date);
calendar.NextBusinessDay(date);
calendar.AddBusinessDays(requestDate, 10);
calendar.BusinessDaysBetween(start, end);
calendar.WorkingDurationBetween(start, end);
~~~

Define inclusion/exclusion of endpoints, zero/negative business-day offsets, start on a nonworking date, and how DST affects scheduled working duration. For statutory deadlines use explicitly supplied jurisdiction and rule evidence rather than pretending general weekdays are sufficient.

Use ICU/CLDR or platform adapters for localization, culture-specific formatting, calendar labels and relative presentation. Do not conflate display strings with semantic equality. Parsing should be explicit about locale, format and ambiguity.

## 8. Capability inventory and boundaries

Target coverage: construction and parsing; exact elapsed arithmetic; ordering; conversion; quantization and interpolation; civil date/time extraction and arithmetic; ISO/locale week rules, quarters, years and eras; time zones, offsets and historical transitions; interval algebra; composable adjusters; recurrence and schedules; business days and working duration; interoperable formats; human-readable formatting; test clocks, monotonic elapsed measurement and cancellation-aware delays.

Not all capabilities belong to Moment, or even to Spaces. Clock observation and delay belong to executable capabilities; the pure temporal definitions should not use ambient Now, local timezone, culture or mutable global state. Check existing Clock/Delay interfaces and SystemTimeIO before implementation. Use explicit evidence for calendars and zones. Do not reimplement TZDB, CLDR or mature algorithms without justification.
