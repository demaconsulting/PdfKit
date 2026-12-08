### PdfObject

![Objects Structure](ObjectsView.svg)

#### Purpose

The `PdfObject` unit is the foundation of the object model. It defines the abstract root of the hierarchy, the
scalar object types, the identity of indirect objects, indirect references, and the resolver interface together
with the one shared algorithm for following reference chains. Its single responsibility is to give every PDF value
a type and every indirect object an address.

Source files: `PdfObject.cs`, `PdfNull.cs`, `PdfBoolean.cs`, `PdfNumber.cs`, `PdfInteger.cs`, `PdfReal.cs`,
`PdfObjectId.cs`, `PdfReference.cs`, and `IPdfObjectResolver.cs` in `src/DemaConsulting.PdfKit.Core/Objects/`.

#### Data Model

**PdfObject**: abstract class with a `private protected` constructor; no state. The closed hierarchy lets consumers
switch over the concrete types exhaustively.

**PdfNull.Instance**: the single shared PDF null object (private constructor).

**PdfBoolean.True** / **PdfBoolean.False**: the only two boolean instances; **Value** is the `bool` they hold.

**PdfNumber**: abstract base of the numeric types with the abstract method `ToDouble()`.

**PdfInteger.Value**: `long` — any 64-bit value, so large byte offsets are exact.

**PdfReal.Value**: `double` — invariant: finite (never not-a-number or an infinity).

**PdfObjectId**: `readonly record struct` with **Number** (`int`, invariant ≥ 0) and **Generation** (`int`,
invariant 0 to `MaxGeneration` = 65535). Value equality and hashing come from the record. The default value `0 0`
denotes the head of the free list.

**PdfReference.Id**: the `PdfObjectId` the reference points to. References are equal when their identities are equal.

**IPdfObjectResolver**: interface with `GetObject(PdfObjectId)` and `Resolve(PdfObject?)`.

All types in the unit are immutable and thread-safe.

#### Key Methods

**PdfBoolean.FromValue(bool)**: returns `True` or `False`, so booleans never allocate.

**PdfNumber.ToDouble()**: returns the magnitude; `PdfInteger` converts with standard rounding beyond 2^53.

**PdfReal(double)**: stores a finite value.

- *Preconditions*: `value` is finite.
- *Postconditions*: `Value` equals `value`.

**PdfObjectId(int number, int generation)**: validates and stores the identity.

- *Preconditions*: `number ≥ 0`; `0 ≤ generation ≤ 65535`.
- *Postconditions*: `Number` and `Generation` hold the arguments.

**PdfReference.ResolveChain(IPdfObjectResolver resolver, PdfObject? value)** (internal): the shared implementation of
`IPdfObjectResolver.Resolve`.

- *Algorithm*: Start from `value`, or `PdfNull.Instance` when `value` is `null`. While the current object is a
  `PdfReference`, add its identity to a visited set and replace the current object with `resolver.GetObject(id)`.
  When an identity is already in the set, the chain is a cycle. Return the first non-reference object.
- *Preconditions*: `resolver` is not null.
- *Postconditions*: The result is never `null` and never a `PdfReference`.
- The visited set bounds the loop by the number of distinct objects, so hostile input cannot make it spin.

**ToString()** on every type returns PDF-like syntax for diagnostics (`null`, `true`, `612`, `-0.5`, `12 0 R`); reals
use the invariant culture and the round-trip format.

#### Error Handling

- `PdfReal` throws `ArgumentOutOfRangeException` for a value that is not finite, because PDF cannot express it.
- `PdfObjectId` (and the `PdfReference(int, int)` constructor) throws `ArgumentOutOfRangeException` for a negative
  number or a generation outside 0 to 65535.
- `ResolveChain` throws `ArgumentNullException` for a null resolver and `PdfFormatException` (see *PdfException*)
  for a reference cycle. Exceptions thrown by the resolver propagate unchanged.

A reference to a missing object is not an error: the resolver returns `PdfNull.Instance`, as ISO 32000-2 §7.3.10
requires.

#### Dependencies

- **PdfException** — `PdfFormatException` reports a reference cycle.
- **.NET BCL** — `HashSet<T>` and `CultureInfo`.

#### Callers

- **PdfName**, **PdfString**, **PdfArray**, **PdfDictionary**, and **PdfStream** derive from `PdfObject`.
- **PdfArray** and **PdfDictionary** call `IPdfObjectResolver.Resolve` in their typed accessors.
- **Consumers** use the scalar types and references directly, and implement `IPdfObjectResolver` for in-memory
  object tables.
