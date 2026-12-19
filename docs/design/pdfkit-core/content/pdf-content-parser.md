### PdfContentParser

![Content Structure](ContentView.svg)

#### Purpose

The `PdfContentParser` unit reads content-stream bytes into content operations. Its single responsibility is the
tolerant syntax of content (ISO 32000-2 §7.8.2 and §8.9.7): it turns tokens into operations without knowing operator
signatures, so unknown operators pass through, and it recovers from malformed content by recording issues instead of
throwing, while bounding the memory and time it spends. The unit also contains `PdfContentIssue` and
`PdfContentIssueKind`, the record of a defect and its kinds.

The unit also has an internal scan mode (`TryReadScan`, see *Scan mode* below): a lean streaming reader for callers that
need only a few operators and the names they use, which builds no operands or operation objects. The public contract of
`ReadOperations`, `Parse`, and the other methods does not depend on it.

Source files: `src/DemaConsulting.PdfKit.Core/Content/PdfContentParser.cs`,
`Content/PdfContentParser.InlineImages.cs`, `Content/PdfContentParser.Scan.cs`, `Content/PdfContentIssue.cs`, and
`Content/PdfContentIssueKind.cs`.

#### Data Model

`PdfContentParser` is a public sealed partial class. One instance reads one content once and holds:

- `_content` (`ReadOnlyMemory<byte>`): the content, not copied.
- `_lexer` (`Lexer`) over the content, and `_objects` (`ObjectParser`) over the same lexer, sharing `_budget`.
- `_budget` (`ObjectParser.ValueBudget`): `ObjectParser.MaxParsedValues` (16 Mi units of about 50 bytes) for the
  public constructor, any limit for the internal constructor (used by tests, and by the content interpreter with what is
  left of a run's parsed content limit). The internal `ValuesUsed` and `IsValueLimitExceeded` report the units charged
  and whether reading stopped at the budget.
- `_operands` (`Queue<PendingOperand>`): the operands since the last operator, each with its value, offset, and budget
  cost (a private readonly record struct).
- `_issues` (`List<PdfContentIssue>`), exposed read-only as `Issues`, at most `MaxIssues` (1,000).
- The scan state (`PdfContentParser.Scan.cs`): the position of the scan, the number of operands since the last operator
  (at most 4,096), the number of numbers at the end of them and before the latest name, the kinds of the last eight
  operands (four bits each), the offset (and the built `PdfName`, once an operator uses it) of the latest name operand,
  the number of operands after it, the offset of the first operand, and the budget units of the pending operands.
- `_requested` and `_enumerated` flags (the operations are read once), `_operationCount` (the index of the next
  operation), and `_operandsDropped` (whether `TooManyOperands` was reported for the pending operation).

`PdfContentIssue` is a public sealed positional record (`Kind`, `Message`, `Offset` with -1 for none, `OperationIndex`
with -1 for none) with the init-only `Location` (`PdfContentLocation?` of the Interpretation subsystem's
PdfContentDevice unit), which the parser leaves null and content interpretation sets when it reports the issue. It also
has optional init-only context members that only the interpreter sets (parser issues leave them null): `Font` (the
`PdfDocumentFont` of the interpreter's one-line "font has defects" issue, whose `Warnings` list every defect),
`FontResourceName` (the font's resource name, a `PdfName`), `ResourceCategory` and `ResourceName` (the key of the
resource dictionary and the `PdfName` of a missing or invalid named resource), `LimitName` (the name of the option that
configures the limit an issue reports), and `LimitValue` (its configured value). `Code` is the stable machine-readable
code (a `PdfErrorCodes` constant): an init property over a private field, whose getter returns the code that was set,
else the general code of the kind from a private `GetDefaultCode` switch; the parser's issues therefore have their
kind's code, and the interpreter sets finer ones (`resource.missing`, `resource.invalid`, `text.no-font`,
`content.no-current-point`, `content.color-operator-space`, `font.defect`, `limit.exceeded` for font limits and a spent
parsed-value budget, `limit.decoded-size` for a spent decoded-size limit). `PdfContentIssueKind` is a public enumeration
of 18 kinds; the parser reports `SyntaxError`, `UnexpectedToken`, `OperandsWithoutOperator`, `TooManyOperands`,
`OperatorTooLong`, and `InlineImageEndNotFound`, and the others (`UnknownOperator`, `OperandMismatch`,
`OperatorOutOfContext`, `UnbalancedRestore`, `StateDepthExceeded`, `UnbalancedMarkedContent`, `MissingResource`,
`FontError`, `RecursiveForm`, `RecursionDepthExceeded`, `OperationLimitReached`, and `UnreadableContent`) describe
defects found when content is interpreted.

The private `InlineImageEnd` record struct holds where inline image data starts and ends, where reading continues,
and whether `EI` was found; the private `EndScanMode` enumeration (`Plain`, `Ascii`, `JpegEnd`) selects how the byte
before a candidate `EI` is judged.

#### Key Methods

**ReadOperations()**: refuses a second request (`InvalidOperationException`) and returns the lazy enumeration with
`retain: false`: after each operation is handed out, the budget is refunded completely, because the caller decides
what to keep, so a lazy reader holds one operation's worth of budget. A second enumeration of the returned sequence is
refused when it starts.

**ReadAll()** (internal) and the static **Parse** overloads: enumerate with `retain: true` into a new list, so the
budget bounds the whole list. `Parse(PdfStream, resolver)` first decodes the stream with
`PdfStream.DecodeCompletely(resolver, PdfStream.DefaultMaxDecodedBytes)` (64 MiB; it was 512 MiB in 0.1.0-beta.2), and
`Parse(PdfStream, resolver, maxBytes)` does the same with a limit the caller chooses, refused with
`ArgumentOutOfRangeException` when negative or larger than `Array.MaxLength`.

**ReadOperation()**: the loop of the single pass. For each token: the end of input drops pending operands with
`OperandsWithoutOperator` and ends; a stray `]` or `>>` is `UnexpectedToken`; a keyword other than `true`, `false`,
and `null` goes to `ReadOperator`; anything else is read as a value (`TryReadValue`) and added to the pending operands
(`AddOperand`).

**ReadOperator(token)**: a keyword longer than 64 bytes is `OperatorTooLong` and dropped with its operands; `BI` drops
pending operands (`OperandsWithoutOperator`) and reads an inline image; any other operator charges two budget units
(the operation, its array, and its read-only view) and becomes an operation with the pending operands, at the offset
of its first operand or of the operator.

**TryReadValue(token)**: scalars are built directly (`PdfInteger`, `PdfReal`, `PdfString` keeping its literal or
hexadecimal form, `PdfName`, `PdfBoolean`, `PdfNull`) and charged `ObjectParser.CostOf(token)`, exactly what the object
parser would charge. Arrays and dictionaries are parsed by `ObjectParser.ParseObject` from their opening delimiter
(nesting at most 64 levels). When that throws a `PdfFormatException` that is neither a refusal (stack) nor a budget
refusal (`ValueBudget.IsExceeded`), the units it charged are refunded, a `SyntaxError` is recorded, and reading resumes
after the opening delimiter, so the container's contents are read as plain tokens. A failure that the nesting limit did
not cause is final for every container that was open where it happened: such a container holds the same content up to
the failure and nests less deeply, so read on its own it fails with the same message at the same offset. The parser
records those containers (the object parser lists the containers it has open, which stay listed when it throws) and,
when the retry reaches one of them, repeats the issue and moves on without reading it again. Without this, each of up to
64 nested unclosed openers read all the content that follows, which made 60 openers and 3 million numbers take about 40
seconds; now every byte is read by a failed container once, and a closed container once more. A failed read throws an
exception through up to 64 levels (about 20 KiB of allocation), and content made of openers (`[[[[…`) fails once per
opener, so after `MaxMalformedContainers` (512) failed containers a `SyntaxError` is recorded once and the containers
that follow are not parsed at all: the delimiter is skipped and the contents are read as plain tokens, as for a failed
container.

**TryNextToken()**: wraps `Lexer.NextToken`. A `PdfFormatException` whose offset is the token start at `(` or `<` is
an unterminated string: `SyntaxError`, and the lexer moves to the end of the content. A malformed number skips its
whole run of regular bytes (so a number of a million digits is not re-read for every byte); any other defect (a stray
`)` or `>`, or a hexadecimal string holding another character) skips one byte. Pending operands are kept.

**AddOperand(operand)**: at 4,096 pending operands the oldest is dequeued and its budget refunded; the first drop of an
operation records `TooManyOperands` with the index of the operation that receives the operands.

**ReadInlineImage(offset)** (through `TryReadInlineImage`, which the scan mode shares): reads the parameters
(`ReadInlineImageParameters`): name keys and values up to `ID`; a value where a key belongs is `UnexpectedToken` and
skipped whole; a stray `]` or `>>` as a value is `UnexpectedToken`; the end of the content, or a keyword other than
`ID`, `true`, `false`, or `null`, drops the image with `SyntaxError` (and resumes at that keyword, which is then read as
an operator); the budget charged by a dropped image's parameters is refunded. After `ID` one white-space byte is skipped
and `FindInlineImageEnd` locates the data:

1. `/L` or `/Length` (after expansion) when `TryEndAtLength` finds optional white space, `EI`, and a token boundary
   after that many bytes.
2. For unfiltered data, the computed length (`ComputeDataLength`): an image mask is one bit per pixel; otherwise
   `DeviceGray`, `DeviceRGB`, `DeviceCMYK`, or an `Indexed` array give 1, 3, 4, or 1 components with 1, 2, 4, 8, or
   16 bits per component; rows are padded to whole bytes; checked the same way. `TryEndAtLength` also tries the length
   once more one byte later when `ID` was followed by CR LF.
3. A scan (`TryScanForEnd`) for each `EI` (vectorized `IndexOf`) that is a token of its own and is preceded by white
   space, or by `>` for `ASCIIHexDecode`/`ASCII85Decode` data, or by `D9` for `DCTDecode` data; for `DCTDecode`, a
   first pass also requires the data to end with the JPEG end marker `FF D9`, and the plain rule applies only when no
   candidate does. The candidate must be followed by content (`LooksLikeContent`): up to 64 bytes that are printable
   ASCII or white space other than NUL and lex as tokens, token by token, stopping successfully at an `ID` keyword
   (the binary data of a following inline image) or accepting a string cut off by the window. One end of line (CR LF,
   LF, or CR) or one other white-space byte before `EI` is not data.
4. Otherwise `InlineImageEndNotFound` and the rest of the content is the data.

The data is copied into the operation and charged like a string; reading resumes after `EI`. Each byte is scanned by
at most two passes of one inline image, plus 64 bytes of look-ahead per candidate, so the work stays linear.

**Report(kind, message, offset, index)**: records an issue while fewer than 1,000 are recorded.

##### Scan mode

**TryReadScan(out operation)** (internal; the device color scan of `PdfAChecker` is its caller) reads the same syntax as
`ReadOperations` into a `ScanOperation` per operator (a record struct of the `ScanOperator`, the name operand the
operator uses, and the expanded parameters of an inline image) without building operands or operations and without
keeping anything. The two modes exclude each other for one parser (the second request throws
`InvalidOperationException`). The scan reports the operators `rg RG` (`FlatRgb`), `k K` (`FlatCmyk`), `cs CS`
(`ColorSpace`), `scn SCN` (`PatternColor`), `sh` (`Shading`), `Do` (`XObject`), `BI` (`InlineImage`), `Tf`
(`SelectFont`), `q` (`Save`), `Q` (`Restore`), and `Tj TJ ' "` (`ShowText`); every other operator, and each of the color
operators whose operands do not match, is `Other`. The operand rules of the color operators are those of the interpreter
(`OperatorTable.Check`): the last three or four operands of `rg` and `k` are numbers, `cs`, `sh`, and `Do` end with a
name, `scn` ends with a name preceded by numbers (up to 32; extra leading operands are ignored), and a name of more than
255 characters makes the operation `Other`. `Tf` and the text showing operators follow veraPDF instead of the
interpreter, because the scan serves the device color check, and veraPDF examines the glyph procedures of a Type 3 font
for any text showing operator whatever its operands, and takes the font from the first operand of `Tf` whatever follows
it: `Tj TJ ' "` are `ShowText` with any operands or none, and `Tf` is `SelectFont` whose `Name` is the first operand
when that is a name (of at most 255 characters), and null for any other first operand or none, which clears the font.
The reader keeps, for the pending operands, only their kinds, the kind and position of the first, and the position of
the latest name, and builds the `PdfName` (through the lexer, which decodes `#` escapes) when an operator uses it.

The common tokens are recognized in place, with byte classes built from the lexer's definitions: names, numbers (a run
of signs, digits, and one decimal point, as the lexer reads them), literal strings (with a vectorized search for the
next parenthesis or backslash), hexadecimal strings, and keywords (an operand keyword, or an operator classified from
its bytes without building a string). Anything rare goes through the shared lexer and the recovery of the other mode
(`ScanWithLexer`): a stray `]`, `>>`, `)`, `>`, `{`, or `}`, an unterminated or malformed string, an operator longer
than 64 bytes, and a number of more than 300 digits, so those defects are recorded and skipped identically. An array or
dictionary is skipped token by token when it is simple (numbers, names, strings, `true`, `false`, `null`, and simple
containers, with names as the keys of a dictionary, nested at most 64 levels); every other container (a reference, an
operator, a stray delimiter, a key that is not a name, nesting beyond 64 levels) is read by the object parser through
`TryReadValue`, exactly as the other mode reads it, including its recovery and `MaxMalformedContainers`. A simple skip
that failed for a reason other than the nesting limit is final in the same way for the containers that were open where
it failed (the skip records them), so the nested openers of such a failure are not skipped again. An inline image is
read by the same code as in the other mode (`TryReadInlineImage`, which both modes call), without copying its data; its
parameters are returned expanded.

The value budget is charged as the other mode charges it (an estimate of the units of the values read), but nothing is
refunded for operands that are dropped or replaced, because nothing is retained, and the units of the operands are
charged with their operator (operands that are dropped are not charged). Exceeding the budget throws
`PdfFormatException` with `IsValueLimitExceeded`, as the other mode does. Nothing is recursive, so the stack is not a
limit (only the object parser that reads an inline image's parameters or a container that is not simple nests, to 64
levels).

#### Error Handling

Lexical defects are handled locally as described and never propagate. Propagated: `PdfFormatException` when the value
budget is exceeded (from `ValueBudget.Charge`, also inside `ObjectParser`) or, as a refusal, when the calling thread
runs out of stack space; `InvalidOperationException` when the operations are requested or enumerated a second time;
`ArgumentNullException` for a null stream; and, for `Parse(PdfStream, …)`, the decoding exceptions of `PdfStream`
(`InvalidOperationException` without a resolver for indirect filter entries, `PdfFormatException`, and
`PdfUnsupportedFeatureException`). The parser is not thread-safe; the static methods are safe to call concurrently on
unchanging content.

#### Dependencies

- **Lexer** and **Token** (Parsing subsystem) — tokens and byte classes.
- **ObjectParser** (Parsing subsystem) — array and dictionary operands, `CostOf`, `MaxParsedValues`, and
  `ValueBudget` (with `IsExceeded`, which tells a budget refusal from a syntax error).
- **PdfContentOperation** — the operations it creates and `ExpandInlineImageParameters`.
- **PdfObject** and its subtypes, and **PdfStream** decoding (Objects subsystem).
- **PdfException** — `PdfFormatException`.

#### Callers

- **PdfPage** (Document subsystem) — `GetContentOperations` parses the joined content.
- Applications — parse page content, form XObjects, and other content streams.
- **PdfContentInterpreter** (Interpretation subsystem) — parses form XObjects and Type 3 glyph procedures, and reports
  the issues of every parsed content with their `Location`.
- **PdfADeviceColors** (Document subsystem) — reads the content of every page, form, pattern cell, glyph procedure, and
  appearance stream with the scan mode (`TryReadScan`) to find the device colors the content uses.
