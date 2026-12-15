### PostScriptFunction

#### Verification Approach

The `PostScriptFunction` unit is verified with unit tests in `Functions/PostScriptFunctionTests.cs`. Each test builds a
type 4 function in memory from a `PdfStream` (a dictionary with the domain and range, and the program as the stream
data) and loads it through `PdfFunction.TryLoad` with the in-memory `TestObjectResolver`, so only the unit and its
documented dependency (the base `PdfFunction` with the object model) take part. Most tests are theories: a program, its
inputs, and the expected outputs, each computed by hand from ISO 32000-2 §7.10.5 (for example `-2.5 round` is `-2` and
`3 1 roll` of `1 2 3` is `3 1 2`). The domain and range of the test functions are wide (−1,000 to 1,000) unless a test
is about the clipping.

#### Test Environment

N/A - standard test environment.

#### Acceptance Criteria

- All unit tests pass with zero failures on every target framework.
- Every operator of the standard gives its documented result, including the integer and real type rules, `round` of a
  half, the sign of `mod`, the 360-degree range of `atan`, and `roll` in both directions.
- Programs with defects that show only at run time fail the evaluation with outputs of 0 clipped to the range and do not
  throw; a stack of exactly 100 values works and 101 fails.
- Programs outside the language, and programs beyond the limits (16 blocks deep, 8,192 instructions, 256 KiB), are not
  loaded; the limits are inclusive.

#### Test Scenarios

**PostScriptFunction_Evaluate_ArithmeticAndAnalysisOperators_ComputeTheStandardResult**: 38 programs of the arithmetic,
rounding, conversion, and analysis operators, of number tokens, and of the 32-bit integer minimum (a literal, a
`bitshift` result, `abs` and `neg`, and `idiv` by −1, which give a real beyond the integer range). This scenario is
tested by `PostScriptFunction_Evaluate_ArithmeticAndAnalysisOperators_ComputeTheStandardResult`.

**PostScriptFunction_Evaluate_BitwiseRelationalAndConditionalOperators_ChooseTheStandardResult**: 36 programs of the
bitwise, relational, boolean, and conditional operators, nested `ifelse`, and the integer operators `and or xor not
bitshift` on a real without a fraction (the form of every function input). This scenario is tested by
`PostScriptFunction_Evaluate_BitwiseRelationalAndConditionalOperators_ChooseTheStandardResult`.

**PostScriptFunction_Evaluate_StackOperators_ArrangeTheStack**: 14 programs of `copy dup exch index pop roll` with
several outputs. This scenario is tested by `PostScriptFunction_Evaluate_StackOperators_ArrangeTheStack`.

**PostScriptFunction_Evaluate_CommentsDomainAndRange_ClippedAndSkipped** (boundary): comments and odd white space are
skipped, an empty program passes its input through, and the input and output are clipped. This scenario is tested by
`PostScriptFunction_Evaluate_CommentsDomainAndRange_ClippedAndSkipped`.

**PostScriptFunction_Evaluate_SeveralInputsAndOutputs_InOrder**: two inputs and three outputs are taken in order. This
scenario is tested by `PostScriptFunction_Evaluate_SeveralInputsAndOutputs_InOrder`.

**PostScriptFunction_Evaluate_RuntimeDefects_FailWithZeroOutputs** (error path): 37 programs with a stack underflow, a
division by zero, a number outside the domain of an operator, a non-finite result, a wrong type (including a real
with a fraction or beyond 32 bits, such as the `idiv` result 2,147,483,648, for an integer operator), a count or index
out of range, too few values, or a boolean output fail with
the zero clipped to the range. This scenario is tested by
`PostScriptFunction_Evaluate_RuntimeDefects_FailWithZeroOutputs`.

**PostScriptFunction_Evaluate_StackOfOneHundred_OverflowFails** (boundary): 99 duplications fill the stack and work, 100
overflow it. This scenario is tested by `PostScriptFunction_Evaluate_StackOfOneHundred_OverflowFails`.

**PostScriptFunction_Load_MalformedPrograms_Null** (error path): 18 programs outside the language (no braces, text
after the program, an unknown name, a string, a name, a radix number, a block without `if` or `ifelse`, the wrong number
of blocks, an unclosed block, a number that overflows, an empty program) are not loaded. This scenario is tested by
`PostScriptFunction_Load_MalformedPrograms_Null`.

**PostScriptFunction_Load_BeyondTheLimits_Null** (boundary): blocks nested 16 deep and 8,192 instructions load, 17 deep,
8,193 instructions, and a program over 256 KiB do not. This scenario is tested by
`PostScriptFunction_Load_BeyondTheLimits_Null`.

**PostScriptFunction_Load_DictionaryWithoutRangeOrManyInputs_Null** (error path): a dictionary instead of a stream, a
stream without a range, 33 inputs, and 33 outputs are not loaded, while 32 inputs and 32 outputs are. This scenario is
tested by `PostScriptFunction_Load_DictionaryWithoutRangeOrManyInputs_Null`.
