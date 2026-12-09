### PdfContentOperation

#### Verification Approach

The `PdfContentOperation` unit is verified with unit tests in `Content/PdfContentOperationTests.cs`. The content
writer and the object model are documented dependencies used as they are; nothing is mocked. The expected bytes of
serialized operations are written out in the tests, and operations are compared with the `ContentOperationText` test
helper, which describes each operand with its type.

#### Test Environment

N/A - standard test environment; all inputs are created in memory.

#### Acceptance Criteria

- All unit tests pass with zero failures on every target framework.
- An operation keeps a read-only copy of its operands; an array operand is one operand; extension operators and the
  braces are accepted.
- Operators that would not read back the same, null and indirect operands, and more than 4,096 operands are refused.
- An inline image keeps its parameters as given and a copy of its data; null and indirect parameters are refused.
- Every abbreviated key, color space name, and filter name is expanded into a new dictionary without changing the
  written parameters; expanding a plain operation is refused.
- Operations are written in the builder's syntax with integers and reals kept apart and inline images with `EI` on a
  line of its own; null lists, null operations, and unwritable operands are refused.
- The text of an operation is its content syntax, with inline image data summarized and unwritable operands described.

#### Test Scenarios

**PdfContentOperation_Constructor_ValidOperands_ExposesCopy**: an operation created from a list that is cleared
afterwards keeps its integer and real operands, refuses changes through its operand list, has offset -1, and is not an
inline image; an operation without operands, an extension operator `x:Custom-op_1`, and the brace `{` are accepted.
This scenario is tested by `PdfContentOperation_Constructor_ValidOperands_ExposesCopy`.

**PdfContentOperation_Constructor_InvalidOperator_ThrowsArgumentException** (boundary, error path): the empty
operator, white space, delimiters, a leading digit, sign, or point, `true`, `null`, a non-ASCII character, `BI`, `ID`,
`EI`, and 65 characters are refused. This scenario is tested by
`PdfContentOperation_Constructor_InvalidOperator_ThrowsArgumentException`.

**PdfContentOperation_Constructor_InvalidOperands_ThrowsArgumentException** (boundary, error path): a null operator,
a null operand, a reference, a reference inside an array of dictionaries, a stream, and 4,097 operands are refused;
4,096 operands are accepted and a `PdfArray` argument is one operand. This scenario is tested by
`PdfContentOperation_Constructor_InvalidOperands_ThrowsArgumentException`.

**PdfContentOperation_CreateInlineImage_Values_ExposedAndDataCopied**: an inline image keeps its abbreviated parameter
dictionary (the same instance), its `BI` operator, no operands, and its data unchanged after the caller changes the
buffer. This scenario is tested by `PdfContentOperation_CreateInlineImage_Values_ExposedAndDataCopied`.

**PdfContentOperation_CreateInlineImage_InvalidParameters_Throws** (error path): null parameters and parameters holding
a reference are refused. This scenario is tested by `PdfContentOperation_CreateInlineImage_InvalidParameters_Throws`.

**PdfContentOperation_GetExpandedInlineImageParameters_Abbreviations_Expanded**: all ten abbreviated keys become their
full names in order, `/I /RGB` in a color space array become `Indexed` and `DeviceRGB`, the seven filter
abbreviations become their full names, decode parameters and unknown keys are shared unchanged, the written array is
not changed, and a single `CMYK` color space and `Fl` filter are expanded too. This scenario is tested by
`PdfContentOperation_GetExpandedInlineImageParameters_Abbreviations_Expanded`.

**PdfContentOperation_GetExpandedInlineImageParameters_NotInlineImage_ThrowsInvalidOperationException** (error path):
expanding the parameters of `q` is refused. This scenario is tested by
`PdfContentOperation_GetExpandedInlineImageParameters_NotInlineImage_ThrowsInvalidOperationException`.

**PdfContentOperation_Serialize_Operations_BuilderSyntax**: `q`, a `cm` of integers and reals (0.0, 72.0, and
0.3333333333), a `TJ` array with literal and hexadecimal strings, a `BDC` with an escaped property list, operand
keywords, an inline image whose data is `EI`, and `Q` are written as the exact bytes; an empty list writes nothing.
This scenario is tested by `PdfContentOperation_Serialize_Operations_BuilderSyntax`.

**PdfContentOperation_Serialize_InvalidOperations_Throws** (error path): a null list, a list holding null, and an
operation whose name operand holds a NUL byte are refused. This scenario is tested by
`PdfContentOperation_Serialize_InvalidOperations_Throws`.

**PdfContentOperation_ToString_Operations_ContentSyntax**: a rectangle is `0 0 10.5 20 re`, an inline image is
`BI /W 2 /H 2 ID (4 bytes) EI`, and an operation with an unwritable name is described without an exception. This
scenario is tested by `PdfContentOperation_ToString_Operations_ContentSyntax`.
