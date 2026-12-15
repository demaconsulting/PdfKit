### PdfContentOperation

![Content Structure](ContentView.svg)

#### Purpose

The `PdfContentOperation` unit is one operation of a content stream: an operator with its operands, or an inline
image. Its single responsibility is the editable content model: applications load a page's content as a list of
operations, edit the list, and write it back through `Serialize`, which uses the content builder's syntax. Creating an
operation checks that it reads back as the same operation.

Source file: `src/DemaConsulting.PdfKit.Core/Content/PdfContentOperation.cs`.

#### Data Model

`PdfContentOperation` is a public sealed class with the read-only properties:

- `Operator` (`string`): the operator; `BI` for an inline image. Operators read from content are the ISO 8859-1 text
  of their bytes.
- `Operands` (`IReadOnlyList<PdfObject>`): a read-only view of a private array copied when the operation is created;
  empty for an inline image.
- `InlineImageParameters` (`PdfDictionary?`): the image parameters as written (abbreviations kept); null for other
  operations. `IsInlineImage` is true exactly when it is not null.
- `InlineImageData` (`ReadOnlyMemory<byte>`): a private copy of the image data; empty for other operations.
- `Offset` (`int`): the byte offset of the operation's first token in the parsed content, or -1 for an operation the
  application created.

The internal constants are `MaxOperatorLength` (64 bytes), `MaxOperands` (4,096), and `InlineImageOperator` (`BI`).
Three private tables hold the inline image abbreviations of ISO 32000-2 Tables 91 and 92: keys (`BPC`, `CS`, `D`,
`DP`, `F`, `H`, `IM`, `I`, `W`, `L`), color space names (`G`, `RGB`, `CMYK`, `I`), and filter names (`AHx`, `A85`,
`LZW`, `Fl`, `RL`, `CCF`, `DCT`).

Invariant: the operation never changes after creation. The operand objects and the parameter dictionary are shared,
not copied, so a caller that changes them changes the operation; this is documented on the class.

#### Key Methods

**PdfContentOperation(operator, params ReadOnlySpan\<PdfObject\> operands)**: checks the operator (1 to 64 printable
ASCII characters that are regular PDF bytes, not starting with a digit, sign, or point, not `true`, `false`, or
`null`, and not `BI`, `ID`, or `EI`; the braces `{` and `}` alone are accepted), at most 4,096 operands, and that
each operand is non-null and direct (no `PdfStream` or `PdfReference`, also inside arrays and dictionaries up to the
serializer's nesting limit of 64). The operands are a span rather than a list so that a single `PdfArray` argument (a
list of objects itself) is always one operand.

**PdfContentOperation(operator, operands, offset)** (internal): the parser's constructor, without checks, taking
ownership of the operand array.

**CreateInlineImage(parameters, data)** (static): checks that the parameters are given and direct, keeps the
dictionary, and copies the data. **CreateParsedInlineImage** (internal) is the parser's unchecked counterpart.

**GetExpandedInlineImageParameters()**: refuses operations that are not inline images and returns
`ExpandInlineImageParameters(InlineImageParameters)`.

**ExpandInlineImageParameters(parameters)** (internal static): a new dictionary in which each key is replaced by its
full name, and the value of `ColorSpace` and `Filter` has its abbreviated names expanded (the name itself, or each
name directly inside an array, in a new array). Other values are shared. The parser uses it to compute data lengths.

**Serialize(operations)** (static; experimental, diagnostic `PDFKIT0001`): writes each operation with one
`ContentWriter` (`ContentWriter.Operation`) and returns the bytes. The result parses back to the same operations
(operators, operand types and values, reals after rounding to ten decimal places, inline image parameters and data).

**ToString()**: the serialized text without the final line feed; for inline images the parameters and
`ID (n bytes) EI` instead of the data; an operation whose operands cannot be written gives
`{operator} (operands cannot be written)` rather than throwing.

#### Error Handling

The constructor throws `ArgumentNullException` for a null operator and `ArgumentException` for an invalid operator, a
null or indirect operand, or more than 4,096 operands. `CreateInlineImage` throws `ArgumentNullException` and
`ArgumentException` alike. `GetExpandedInlineImageParameters` throws `InvalidOperationException` for an operation that
is not an inline image. `Serialize` throws `ArgumentNullException` for a null list, `ArgumentException` for a null
operation, and `InvalidOperationException` when an operand cannot be written (a name with a NUL byte, a container that
contains itself, nesting deeper than 64). Nothing is handled locally. The class is thread-safe while nobody changes the
shared operand objects.

#### Dependencies

- **ContentWriter** — writes operations for `Serialize` and values for `ToString`.
- **Lexer** (Parsing subsystem) — `IsRegular`, the byte classes operators are checked against.
- **ObjectParser** (Parsing subsystem) — `MaxNestingDepth`, the depth the operand check walks.
- **PdfObject**, **PdfName**, **PdfArray**, **PdfDictionary**, **PdfReference**, and **PdfStream** (Objects
  subsystem) — the operands and parameters.

#### Callers

- **PdfContentParser** — creates the operations it reads and expands inline image parameters.
- **ContentWriter** — writes operations in `Operation`.
- **PdfPage** (Document subsystem) — `SetContent(IEnumerable<PdfContentOperation>)` serializes edited lists.
- **PdfContentInterpreter** (Interpretation subsystem) — executes operations and expands inline image parameters for
  image events.
- Applications — create and edit operations.
