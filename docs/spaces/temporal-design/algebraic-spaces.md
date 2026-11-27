# Algebraic spaces — capability atoms and semantic compositions

Status: proposal. See [index](README.md) and [decision record](validation-and-decisions.md).

## 1. Current contract and pressure

AffineSpace<SELF,DISTANCE,DISTANCE_SCALAR> currently extends DiscreteSpace<SELF>, addition of point and vector, and subtraction of two points. It constrains DISTANCE to VectorSpace<DISTANCE,DISTANCE_SCALAR>. VectorSpace currently requires equality, zero, addition, subtraction, negation, multiplication and division by a scalar. QuantitySpace adds IComparable, comparison operators, and CanonValue.

Moment realizes this with DateTimeOffset and Duration<double>. Temperature<C,T> realizes it with TemperatureDifference<C,T>. Both concrete point types also subtract a displacement. Their contracts express available operators; their finite numeric representations cannot guarantee every mathematical law for every possible operand.

A point can be translated without a scalar action. If Moment is a grid of integer nanoseconds, translation by 1 ns is exact, but translation by half a nanosecond is not defined on that grid. Increasing the fixed resolution only postpones the counterexample. Likewise BigInteger division is integer division, not a field action: 1/2 = 0. Having multiply/divide operators is not sufficient evidence of a vector space.

## 2. Candidate decomposition

~~~csharp
public interface AdditiveGroup<SELF> :
    DiscreteSpace<SELF>,
    IAdditiveIdentity<SELF, SELF>,
    IAdditionOperators<SELF, SELF, SELF>,
    ISubtractionOperators<SELF, SELF, SELF>,
    IUnaryNegationOperators<SELF, SELF>
    where SELF : AdditiveGroup<SELF>;

public interface AdditiveTorsor<SELF, DISPLACEMENT> :
    DiscreteSpace<SELF>,
    IAdditionOperators<SELF, DISPLACEMENT, SELF>,
    ISubtractionOperators<SELF, SELF, DISPLACEMENT>
    where SELF : AdditiveTorsor<SELF, DISPLACEMENT>
    where DISPLACEMENT : AdditiveGroup<DISPLACEMENT>;

public interface VectorSpace<SELF, SCALAR> :
    AdditiveGroup<SELF>,
    IMultiplyOperators<SELF, SCALAR, SELF>,
    IDivisionOperators<SELF, SCALAR, SELF>
    where SELF : VectorSpace<SELF, SCALAR>
    where SCALAR : notnull
{
    public static virtual SELF Origin => SELF.AdditiveIdentity;
}

public interface AffineSpace<SELF, DISPLACEMENT, SCALAR> :
    AdditiveTorsor<SELF, DISPLACEMENT>
    where SELF : AffineSpace<SELF, DISPLACEMENT, SCALAR>
    where DISPLACEMENT : VectorSpace<DISPLACEMENT, SCALAR>
    where SCALAR : notnull;
~~~

Illustrative interfaces; not compiled. AdditiveGroup is intended to mean an abelian additive group, not a group that happens to use + syntax. Consider AdditiveAbelianGroup if the shorter name obscures the law. A torsor is a nonempty space with a free and transitive group action: for every p,q there is a unique v such that p+v=q. There is no distinguished origin. An affine space in the strict sense is a torsor under the additive group of a vector space over a field. Modules over a ring are another possible structure, not a requirement for this change.

DISTANCE should be renamed DISPLACEMENT: a distance is typically nonnegative; displacement is signed or directed. The rename affects named generic consumers in documentation and may have source/API compatibility implications.

The scalar constraint above is deliberately compatible with the baseline, not sufficient to prove a field. Study whether explicit field/ring capabilities or a narrower vector contract are justified by real cases. Scalar zero/one, scalar addition/multiplication, nonzero inversion and distributivity are semantic prerequisites for a strict vector space. Do not silently describe integer or approximate carriers as exact fields.

### Point minus displacement

p-v = p+(-v) is derived, not an independent semantic obligation. Provide a generic helper or named operation and let concrete types expose subtraction syntax. Adding both ISubtractionOperators<SELF,SELF,DISPLACEMENT> and ISubtractionOperators<SELF,DISPLACEMENT,SELF> to a generic interface may trigger C# unification error CS0695; compile the proposed interface before choosing a solution. Do not require independent implementations of a derived law merely for operator symmetry.

### Not every capability belongs to affine geometry

| Operation | Required structure |
| --- | --- |
| Translation, inverse translation, difference | Additive torsor |
| Interpolation, affine combinations | Affine space with suitable scalar action |
| Comparing points | Independent order |
| Absolute distance | Metric or norm; not implied by affine structure |
| Relative position as a scalar ratio | One-dimensional proportional displacement, nonzero denominator |
| Alignment to a grid | Anchor, quantization and suitable coordinate/ratio |
| Calendar boundaries | Calendar rules |
| Current time | Effectful Clock observation |

Generic interpolation: Lerp(p,q,t) = p + (q-p)*t. Midpoint requires a valid half scalar. Affine combinations with coefficients summing to 1 can be computed as p0 + sum(alpha_i*(p_i-p0)); the result must be independent of p0 under exact laws. No addition of points or multiplication of a point by a scalar is required. A 2D position is a counterexample to a universal total order or division of vectors. A grid may not have a representable midpoint, so interpolation on a grid needs a different result space or explicit quantization.

## 3. OrderedSpace versus QuantitySpace

~~~csharp
public interface OrderedSpace<SELF> :
    DiscreteSpace<SELF>,
    IComparable<SELF>,
    IComparisonOperators<SELF, SELF, bool>
    where SELF : OrderedSpace<SELF>;

public interface QuantitySpace<SELF, SCALAR> :
    VectorSpace<SELF, SCALAR>,
    OrderedSpace<SELF>
    where SELF : QuantitySpace<SELF, SCALAR>
    where SCALAR : notnull
{
    SCALAR CanonValue { get; }
}
~~~

This is an extraction of order already present in QuantitySpace, not parallel vocabulary for the same thing. OrderedSpace introduces a total order only; it does not imply zero, addition, negation, scalar action, a coordinate or a metric. Priority and versions (where a total ordering is actually defined) are useful counterexamples. An instant or temperature point can be ordered without permitting addition of two points.

QuantitySpace, under the current contract, is an ordered vector-like quantity with a canonical scalar coordinate. It is a composition rather than a minimal atom. Its independent value is the laws relating components, not just a list of inherited members.

Candidate coherence laws for an exact ordered one-dimensional realization:
- CompareTo(p,q)=0 iff semantic equality; comparison operators and CompareTo agree.
- CanonValue(a+b) = CanonValue(a)+CanonValue(b); CanonValue(0)=0.
- CanonValue(s*a) = s*CanonValue(a) when scalar action is defined.
- a < b iff CanonValue(a) < CanonValue(b) for an order-reflecting canonical coordinate.
- a < b implies a+c < b+c for order-compatible translations.

Do not impose these laws on all Q<F,C,T> values. Q is quantity membership in the current single-basis realization and does not establish vector structure (Temperature is the existing counterexample). A positive-only quantity may need a derived subset, not unconditional group closure. A multidimensional quantity need not have a single scalar coordinate. CanonValue is documented as semantic; an arbitrary backing coordinate is not automatically canonical semantic evidence.

Moment can expose Unix coordinates for interoperability without acquiring a scalar origin in its meaning. Temperature may have a reference coordinate in Kelvin without acquiring point addition. A standalone ScalarCoordinate capability is a research possibility only; no concrete generic consumer yet justifies promoting it. Compare local dates only under a specified calendar/order relation.

## 4. Candidate compositions and naming

| Concept | Candidate capabilities |
| --- | --- |
| Moment | AdditiveTorsor or strict AffineSpace, plus OrderedSpace |
| Duration | AdditiveGroup or VectorSpace; QuantitySpace when its full laws hold |
| Temperature | AffineSpace when carrier supports it, plus OrderedSpace where valid |
| ThermalDifference | Additive/vector quantity; ordered when meaningful |
| LocalDate | OrderedSpace under calendar semantics |
| Priority | OrderedSpace only |
| Position in a plane | AffineSpace; no intrinsic total order required |

ThermalDifference is a preferred shorter naming candidate for TemperatureDifference<C,T>. Define it specifically as a signed temperature displacement, not heat, thermal energy or heat flux. TemperatureDelta is a more literal alternative. Review public API migration; this is not yet a rename.

## 5. Semantics, representation, and failure

Distinguish domain admissibility, representational precision/range, and operational failure. PhysicalTemperature uses DerivedSpace because below-zero physical temperatures are excluded by the domain; a nanosecond lost in DateTimeOffset is an interop limitation, not a new temporal domain rule. Do not introduce DerivedSpace solely to disguise backing limitations.

An exact unbounded integer grid is a torsor over integer displacements. A bounded interval of integer coordinates is not a total torsor over all integer displacements. Likewise an affine action of rational durations on a nanosecond grid is not total. A finite/approximate implementation should not claim strict total laws merely because its interface returns a point. Overflow, nonfinite values, and loss of resolution must be explicitly addressed. A checked or fallible operation is appropriate for expected representational failure (Fin<T> in VSlices); an operator cannot silently round or return an invalid point. Retain existing operator ergonomics where truthful, and settle the exact/partial contract before promoting new implementations. Do not universally change AffineSpace to Fin-returning operations to accommodate one backing. A generic partial-action contract is deferred until independently justified.

Use precise terms: mathematical totality, computational representability, and observed test evidence are different. Even arbitrary precision is constrained by resources, but it need not have a fixed numerical maximum.
