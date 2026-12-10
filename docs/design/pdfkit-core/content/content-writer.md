### ContentWriter

![Content Structure](ContentView.svg)

#### Purpose

The `ContentWriter` unit writes content-stream tokens as PDF syntax into a growing buffer. Its single responsibility is
the deterministic syntax of operands and operators, so that every builder produces identical output and escaping rules
live in one place (shared with object syntax). It also writes whole content operations and inline images, so content
that applications edit as operations is written in the same syntax as built content.

Source file: `src/DemaConsulting.PdfKit.Core/Content/ContentWriter.cs`.

#### Data Model

`ContentWriter` is an internal sealed class holding an `ArrayBufferWriter<byte>` with the written bytes and a flag
`_needsSpace` that is false at the start of a line and after `[`, and true after any other token. `Length` reports
the number of bytes written.

#### Key Methods

**FormatNumber(value)** (static): `ObjectSerializer.FormatReal(value)` (invariant, plain decimal, rounded to ten
decimal places, `0.0` for zero of either sign) with a trailing `.0` removed when the remaining text parses as an `int`,
so whole values from -2,147,483,648 to 2,147,483,647 are integers (`72`, `-3`, `0`) and fractions keep their digits
(`0.5`, `0.3333333333`). Whole values outside that range keep the `.0` and are written as reals (`3000000000.0`),
because PDF 1.7 Annex C lists 32-bit integers as a reader limit while reals have no such limit. The check uses the
formatted (rounded) text, so it always matches what is written.

**GetColorSpaceName(space)** (static): `/DeviceGray`, `/DeviceRGB`, or `/DeviceCMYK`.

**Number**, **Numbers**, **Integer**, **Matrix**: write numbers (a matrix as its six elements).

**Name**, **String**, **Value**: serialize a name, a literal string holding the given bytes, or any direct object with
`ObjectSerializer.ToBytes(value, SerializerSettings.Plain)`, so names get `#XX` escapes and strings escape `\`, `(`,
`)`, CR, and LF.

**Raw(bytes)**: writes an operand serialized beforehand.

**BeginArray** / **EndArray**: `[` without a following space and `]` directly after the last element.

**Operator(name)**: writes the operator and a line feed. Text tokens are written as ISO 8859-1 bytes, which equals
ASCII for the builder's operators and numbers and writes operators read from existing content (the ISO 8859-1 text of
their bytes) back unchanged.

**Operation(operation)**: for an inline image, `InlineImage(parameters, data)`; otherwise serializes every operand with
`ObjectSerializer.ToBytes(operand, SerializerSettings.Plain)` first (integers as integers, reals through `FormatReal`
with their decimal point, so they read back as reals), then writes them as tokens and `Operator(operator)`.

**InlineImage(parameters, data)**: serializes every key and value first, then writes `BI` and a line feed, each key and
value on a line of its own, `ID`, one space (the single white-space byte ISO 32000-2 §8.9.7 requires), the data
unchanged, and `\nEI\n`. The line feed before `EI` is the end of line a reader strips when it scans for the end of the
data. When the data ends in a carriage return, a space replaces the line feed (` EI\n`): a reader would take a carriage
return and line feed as one end of line and drop the data's last byte.

**ToArray()**: a copy of the written bytes.

Every token is preceded by a single space when `_needsSpace` is set.

#### Error Handling

`FormatNumber` (and so every number method) throws `ArgumentOutOfRangeException` for a value that is not finite;
`Value` and `Name` throw `InvalidOperationException` for values the serializer cannot write (a cycle, nesting deeper
than 64, a NUL byte in a name), before anything is written; `Operation` and `InlineImage` serialize all operands or
parameters before writing, so they throw the same exception with the output unchanged, and `ArgumentNullException` for
a null operation or dictionary. Order is not checked; the builder does that. Not
thread-safe.

#### Dependencies

- **ObjectSerializer** (Writing subsystem) — `FormatReal` and `ToBytes`.
- **PdfName**, **PdfString**, and **PdfObject** (Objects subsystem) — the serialized operands.
- **PdfMatrix** — the matrix operand.
- **PdfContentOperation** — the operation whose operator, operands, or inline image `Operation` writes.

#### Callers

- **PdfContentBuilder** — writes every operator through it.
- **PdfTransparencyGroup** (PdfFormXObject unit) — the color space name of `/CS`.
- **PdfContentOperation** — `Serialize` writes operation lists through `Operation`, and `ToString` writes single
  values through `Value`.
