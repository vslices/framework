# Architecture

VSlices is split by responsibility rather than by a Domain/Application/Infrastructure layering.

## Two directions of domain modeling

A domain is understood from the outside in, but developed and deepened from the inside out.

| Activity | Direction |
| --- | --- |
| Understanding the domain | People and their responsibilities → what they do and why → Features → Spaces required by those Features. |
| Developing and deepening the domain | Spaces, Points and their admissibility → transformations and required capabilities → Features → composition of behavior that serves the original purpose. |

The first direction determines **why the model is needed**. The second determines **how its meaning and behavior are established**. A Space should not be introduced merely because it can be modeled; its relevance is discovered through the work and purpose it supports.

These directions complement each other: examining Spaces may expose an ambiguity in a Feature, and realizing a Feature may reveal missing or incorrect semantics. Return to the original purpose when that happens.

This is a modeling orientation, not a mandatory waterfall, architectural dependency rule or requirement to finish all Spaces before implementing any Feature. Grounding remains responsible for realizing the capabilities required by Work.

**Provenance:** observation formulated by Hernán on 2026-11-29 while studying SERVIU SP2-72 and distinguishing domain understanding from its semantic determination. The table and iterative qualification are Limen's synthesis.

## VSlices

Core language and reusable mechanisms shared by the rest of the Framework.

Current examples include:

- LanguageExt effects and explicit failures;
- `Flow`;
- category/arrow traits;
- literals and small cross-cutting primitives.

## VSlices.Spaces

Owns semantic meaning.

Space contains semantic values, structure, admissibility, identity where meaningful, pure transformations, quantities, temporal values, finance, and other semantic spaces.

A Space does not acquire external facts merely because a realization can do so.

## VSlices.Work

Algebra contracts are grouped under `VSlices.Work.Algebra`; `VSlices.Work` retains the Feature contract and Laws remain in `VSlices.Work.Laws`. Import `VSlices.Work.Algebra` to use point and temporal atoms, `HasPoint*` projections or `AlgebraMix`.

Owns executable behavior.

The current Feature contract is:

```text
Feature
    -> Eff<ALG, Response> Get(Request)
```

For capability-backed Work, `ALG` is an executable algebra: a simple value that composes the smallest executable capability atoms the module exposes.

Example:

```csharp
public sealed record TodoAlgebra(
    PointReader<Todo, TodoId> Reader,
    PointWriter<Todo> Writer,
    PointRemover<Todo, TodoId> Remover,
    TodoIdSource Ids);
```

The algebra is the runtime required by the Feature's Eff. It is not a Free program, interpreter vocabulary, DI service bag, Repository, or Infrastructure layer.

## Work observability (investigation)

An opt-in, first-party mechanism for logs, distributed traces and metrics is under investigation. It must observe actual Feature execution, not merely the construction of an `Eff`, and must keep Work meaning separate from .NET instrumentation and Hosting export policy. No API has been adopted yet; see [Work observability research](work/observability-research.md).

## VSlices.Grounding

Owns concrete contact with the external world.

Grounding implements the executable atoms declared by Work and may expose the resulting algebra as an ordinary concrete property.

No generic Grounding-to-algebra provider contract is currently required. The former `AlgebraIO<ALG>` marker was retired because no generic behavior consumed it.

For example, one grounding may implement point reading/writing/removal against memory while another realizes the same atoms through Entity Framework Core.

Grounding chooses mechanism. It does not acquire authority to redefine Work semantics.

## Composition

Independent Work algebras compose structurally through:

```text
AlgebraMix<A, B>
AlgebraMix<A, B, C>
...
```

`AlgebraMix` means only that independently owned executable algebras are available together to a composing Feature. The name deliberately avoids claiming product/coproduct semantics beyond the projections actually used.

A composing Feature constructs the child's public Request and passes the projected child algebra when running the returned Eff:

```csharp
Child.Get(new Child.Request(...)).RunIO(mix.A)
```

The `Flow` abstraction continues to exist independently, but is no longer the Feature execution contract.

This preserves the distinction:

```text
runtime composition
!= request adaptation
!= result mapping
!= Grounding realization
```

## Current boundary

The validated direction is therefore:

```text
Space
    semantic meaning

Work
    Feature -> Eff<Algebra, Response> Get(Request)
    Algebra -> executable capability atoms

Grounding
    realizes capability atoms
    exposes executable Algebra
```

Historical Domain/Application/Infrastructure and Free-WorkFlow models are evidence of the path that led here, not the current architecture.
