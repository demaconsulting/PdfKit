### ContentWriter

#### Verification Approach

The `ContentWriter` unit is verified with unit tests in `Content/ContentWriterTests.cs`. The object serializer and
the content operation are documented dependencies used as they are; the expected text of each number and token
sequence is written out in the tests.

#### Test Environment

One test sets the current culture of its thread to German (decimal comma) and restores it afterwards; otherwise N/A -
standard test environment.

#### Acceptance Criteria

- All unit tests pass with zero failures on every target framework.
- Numbers are plain invariant decimal, whole values within the 32-bit range as integers and beyond it as reals,
  rounded to ten places; non-finite numbers are refused.
- Operands are separated by single spaces, operators end the line, arrays have no inner padding, and names, strings,
  and dictionaries use object syntax with its escapes.
- Operations are written on one line each with reals keeping their decimal point and operators written byte for byte;
  inline images are written with one parameter per line, `ID`, one space, the data, and `EI` after a line feed (after a
  space when the data ends in a carriage return); an
  operation that cannot be written leaves the output unchanged.

#### Test Scenarios

**ContentWriter_FormatNumber_Values_PlainInvariantDecimal**: 72, 0.5, −3, −0, 1/3, 1E−7, 1E−11, 1E+20, and 612.5 are
written as `72`, `0.5`, `-3`, `0`, `0.3333333333`, `0.0000001`, `0`, `100000000000000000000.0`, and `612.5`. This
scenario is tested by `ContentWriter_FormatNumber_Values_PlainInvariantDecimal`.

**ContentWriter_FormatNumber_WholeValuesBeyondIntegerRange_WrittenAsReals** (boundary): 2,147,483,647 and
-2,147,483,648 are integers, 2,147,483,648 and -2,147,483,649 are `2147483648.0` and `-2147483649.0`, and the writer
writes 3E+9 and 7 as `3000000000.0 7`. This scenario is tested by
`ContentWriter_FormatNumber_WholeValuesBeyondIntegerRange_WrittenAsReals`.

**ContentWriter_FormatNumber_NonFinite_ThrowsArgumentOutOfRangeException** (error path): NaN and infinity are refused.
This scenario is tested by `ContentWriter_FormatNumber_NonFinite_ThrowsArgumentOutOfRangeException`.

**ContentWriter_FormatNumber_GermanCulture_UsesDecimalPoint** (boundary): 1.5 is `1.5` under a culture with a decimal
comma. This scenario is tested by `ContentWriter_FormatNumber_GermanCulture_UsesDecimalPoint`.

**ContentWriter_Tokens_OperandsArraysAndOperators_WrittenDeterministically**: a name, an integer, and an operator; an
array of an escaped string, a number, and a string with a high byte and a line feed; a matrix; a dictionary; and a raw
operand are written as one exact byte sequence whose length is reported. This scenario is tested by
`ContentWriter_Tokens_OperandsArraysAndOperators_WrittenDeterministically`.

**ContentWriter_NamesAndColorSpaces_UseObjectSyntax**: a name with a space and a slash gets `#20` and `#2F`, the three
device color space names are returned, and an undefined space is refused. This scenario is tested by
`ContentWriter_NamesAndColorSpaces_UseObjectSyntax`.

**ContentWriter_Operation_OperandsAndOperator_WrittenOnOneLine**: after `q`, an operation with the integer 72 and the
real 700 and a parsed operation whose operator holds the byte E9 are written as `72 700.0 Td` and `1 o\xE9` on their
own lines. This scenario is tested by `ContentWriter_Operation_OperandsAndOperator_WrittenOnOneLine`.

**ContentWriter_InlineImage_ParametersAndData_WrittenWithEi** (boundary): an image whose data begins with a space and
holds NUL and FF bytes, followed by `Q` and an image without parameters or data, is written as the exact bytes. This
scenario is tested by `ContentWriter_InlineImage_ParametersAndData_WrittenWithEi`.

**ContentWriter_InlineImage_DataEndingInEndOfLineByte_RoundTrips** (boundary): inline image data ending in CR, a lone
CR, CR LF CR, LF, and data ending in a plain byte are each written, followed by `Q`, and parsed back with no issue,
the data unchanged, and `Q` as the next operation. This scenario is tested by
`ContentWriter_InlineImage_DataEndingInEndOfLineByte_RoundTrips`.

**ContentWriter_Operation_UnwritableOperand_WritesNothing** (error path): an operation and inline image parameters
holding a name with a NUL byte, and a null operation, are refused, and only the earlier `q` was written. This scenario
is tested by `ContentWriter_Operation_UnwritableOperand_WritesNothing`.
