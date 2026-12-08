### ContentWriter

#### Verification Approach

The `ContentWriter` unit is verified with unit tests in `Content/ContentWriterTests.cs`. The object serializer is a
documented dependency used as it is; the expected text of each number and token sequence is written out in the tests.

#### Test Environment

One test sets the current culture of its thread to German (decimal comma) and restores it afterwards; otherwise N/A -
standard test environment.

#### Acceptance Criteria

- All unit tests pass with zero failures on every target framework.
- Numbers are plain invariant decimal, whole values within the 32-bit range as integers and beyond it as reals,
  rounded to ten places; non-finite numbers are refused.
- Operands are separated by single spaces, operators end the line, arrays have no inner padding, and names, strings,
  and dictionaries use object syntax with its escapes.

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
