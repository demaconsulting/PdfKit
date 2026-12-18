### PdfFunction

#### Verification Approach

The `PdfFunction` unit is verified with unit tests in `Functions/PdfFunctionTests.cs`. Each test opens a hand-written
document with the function objects of its case from object 10 on (`ExtractionTestFile`, which uses the independent
`PdfTestFileBuilder`), written in PDF syntax so the expected result of every entry is visible in the test. The
documented dependencies (the object model, the filters through `PdfStream`, and the document as the resolver) are real;
the type 4 function is verified separately in `PostScriptFunctionTests.cs`. The expected values are computed by hand
from the formulas of ISO 32000-2 §7.10 (for example a three-sample table interpolated at one quarter is the mean of its
first two samples).

#### Test Environment

N/A - standard test environment.

#### Acceptance Criteria

- All unit tests pass with zero failures on every target framework.
- Exponential, sampled (every sample width, one and two inputs, Encode, Decode, filters), and stitching functions
  (bounds, encoding, nesting, sharing) give the hand-computed results, clipped to domain and range.
- A NaN input counts as the lower bound, infinite inputs clip, a non-finite result fails with outputs of 0, and short
  buffers are rejected with `ArgumentException`.
- Damaged, hostile, and oversized functions are not loaded: `Load` and `LoadAll` throw a `PdfException` and `TryLoad`
  and `TryLoadAll` return false with a reason, never an exception; a function is usable after the document is disposed
  and from several threads.
- `Breakpoints`, `EstimatedCost`, and the failure reasons of `TryLoad`, `TryLoadAll`, and `TryEvaluate` have the
  documented values, and `TryEvaluate` agrees with `Evaluate`.

#### Test Scenarios

**PdfFunction_Evaluate_Exponential_BlendsClipsAndDefaults**: a four-output blend, an exponent of 2 with the default
ends, and a range that clips are evaluated in the middle, beyond, and below the domain. This scenario is tested by
`PdfFunction_Evaluate_Exponential_BlendsClipsAndDefaults`.

**PdfFunction_Evaluate_NonFiniteResult_FailsWithZeroOutputs** (error path): the square root of a negative input fails
with a zero output, and the next evaluation is not affected. This scenario is tested by
`PdfFunction_Evaluate_NonFiniteResult_FailsWithZeroOutputs`.

**PdfFunction_Evaluate_NanInfinityAndShortBuffers_ClippedOrRejected** (boundary): NaN and infinite inputs clip to the
domain, and empty input and output buffers throw. This scenario is tested by
`PdfFunction_Evaluate_NanInfinityAndShortBuffers_ClippedOrRejected`.

**PdfFunction_Evaluate_SampledOneInput_InterpolatesBetweenSamples**: a three-sample, two-output table is exact at the
samples, linear between them, and clipped beyond the domain. This scenario is tested by
`PdfFunction_Evaluate_SampledOneInput_InterpolatesBetweenSamples`.

**PdfFunction_Evaluate_SampledBitsPerSample_ReadsTheStoredValue**: tables of 0 and the largest value at each of the
eight widths decode to 0 and 1, and the middle to one half. This scenario is tested by
`PdfFunction_Evaluate_SampledBitsPerSample_ReadsTheStoredValue`.

**PdfFunction_Evaluate_SampledTwoInputs_MultilinearInterpolation**: a 2 by 2 table is read with the first input varying
fastest, and the middle is the mean of the four samples. This scenario is tested by
`PdfFunction_Evaluate_SampledTwoInputs_MultilinearInterpolation`.

**PdfFunction_Evaluate_SampledEncodeDecodeAndFilters_Applied**: a reversed Encode, a Decode that overshoots the range,
and a Flate-compressed table. This scenario is tested by `PdfFunction_Evaluate_SampledEncodeDecodeAndFilters_Applied`.

**PdfFunction_Load_SampledOrder_ThreeEvaluatedLinearlyOtherRejected**: order 3 loads and evaluates linearly, order 2 is
not loaded. This scenario is tested by `PdfFunction_Load_SampledOrder_ThreeEvaluatedLinearlyOtherRejected`.

**PdfFunction_Load_DamagedSampledFunctions_Null** (error path): nine damaged sampled functions (no range, bad width,
size that does not match the domain, 9 million samples, nine inputs, short table, size zero, size that is not a number,
a dictionary instead of a stream) are not loaded. This scenario is tested by
`PdfFunction_Load_DamagedSampledFunctions_Null`.

**PdfFunction_Load_MalformedOptionalEntries_NullWhileAbsentEntriesDefault** (error path): a malformed `/C0`, `/C1`,
`/Encode`, `/Decode`, or single-piece `/Bounds` (not numbers, not an array, or the wrong length) is not loaded, while
the same functions without those entries load with their defaults. This scenario is tested by
`PdfFunction_Load_MalformedOptionalEntries_NullWhileAbsentEntriesDefault`.

**PdfFunction_Load_DanglingOptionalEntries_NullWhileExplicitNullDefaults** (error path): an optional `/Range`, `/C0`,
`/C1`, `/Encode`, `/Decode`, `/Order`, or single-piece `/Bounds` that is a reference to a missing object is not loaded
(the output is not silently left unclipped), while a null object written in place is an absent entry and takes the
default. This scenario is tested by `PdfFunction_Load_DanglingOptionalEntries_NullWhileExplicitNullDefaults`.

**PdfFunction_Evaluate_Stitching_PiecesBoundsAndEncode**: two pieces, the second encoded backwards, evaluated in both,
at the bound, and at the ends. This scenario is tested by `PdfFunction_Evaluate_Stitching_PiecesBoundsAndEncode`.

**PdfFunction_Load_StitchingNestedAndShared_Evaluates**: a single piece without `/Bounds`, nested stitching, and 256
pieces that are one shared object. This scenario is tested by `PdfFunction_Load_StitchingNestedAndShared_Evaluates`.

**PdfFunction_Load_DamagedStitching_Null** (error path): nine stitching functions with a bound beyond the domain,
decreasing bounds, a piece with two inputs, a piece with another number of outputs, a short encoding, no pieces, a
missing piece, a range for two outputs, and two inputs are not loaded. This scenario is tested by
`PdfFunction_Load_DamagedStitching_Null`.

**PdfFunction_Load_CyclicAndTooDeepStitching_NullWithoutRecursionFailure** (boundary): a function that is its own piece
and two that contain each other are not loaded; a chain of 16 levels is, and chains of 17 and 18 are not. This scenario
is tested by `PdfFunction_Load_CyclicAndTooDeepStitching_NullWithoutRecursionFailure`.

**PdfFunction_Load_MoreFunctionsThanTheLimit_Null** (boundary): a stitching function of 1,100 pieces is not loaded. This
scenario is tested by `PdfFunction_Load_MoreFunctionsThanTheLimit_Null`.

**PdfFunction_Load_NotAFunction_NullAndArgumentsChecked** (error path): objects that are not functions, unknown types,
and malformed type 2 entries are not loaded (`TryLoad` returns false), a stream-borne type 2 and type 4 function load,
and null arguments are rejected. This scenario is tested by `PdfFunction_Load_NotAFunction_NullAndArgumentsChecked`.

**PdfFunction_Load_Damage_ThrowsPdfExceptionWithCodeOfTheFailure** (error path): `Load` throws a `PdfFormatException`
with `format.malformed` for a function without `/Domain` and for a missing object, a `PdfUnsupportedFeatureException`
with `feature.unsupported` for an unknown function type, and a `PdfFormatException` with `limit.exceeded` for a program
nested beyond the limit; `LoadAll` throws for an empty array (`format.malformed`) and for an array with an unsupported
function; `TryLoad` and `TryLoadAll` return false with `Unsupported` and `Malformed` and never throw. This scenario is
tested by `PdfFunction_Load_Damage_ThrowsPdfExceptionWithCodeOfTheFailure`.

**PdfFunction_LoadAll_SingleAndArray_ListInOrder**: an array of three functions loads in order, a single function as a
list of one, and an array with a missing function, an empty array, and 33 functions are not loaded (`TryLoadAll` returns
false). This scenario is tested by `PdfFunction_LoadAll_SingleAndArray_ListInOrder`.

**PdfFunction_Breakpoints_StitchingNestedAndOthers_MappedSortedAndDistinct**: a stitching function of three pieces, each
a stitching function with one bound (one piece encoded backwards, one whose mapped bound falls outside its subdomain),
lists its two bounds and the mapped nested bounds in ascending order (0.2, 0.4, 0.7, 0.8); bounds at the ends of the
domain are not listed, repeated bounds are listed once, a constant encoding contributes no nested bounds, and sampled,
exponential, and calculator functions have none. This scenario is tested by
`PdfFunction_Breakpoints_StitchingNestedAndOthers_MappedSortedAndDistinct`.

**PdfFunction_EstimatedCost_EachType_RelativeUnits**: a two-input three-output sampled function costs 12, a three-output
exponential function 4, a stitching function of an exponential and a sampled piece 3 (4 when nested once more), and a
two-instruction calculator 2. This scenario is tested by `PdfFunction_EstimatedCost_EachType_RelativeUnits`.

**PdfFunction_TryLoad_DamagedAndUnsupported_ReasonIsClassified** (error path): an unknown type, an unsupported width, a
program word that is not an operator, and a sampled stream in an image filter are unsupported; a missing type, a size
that does not match, a program that does not close, an entry that is not numbers, a cycle, and a missing object are
malformed; a table of 9 million samples, nine inputs, a program nested too deeply, 20 MiB of sample data, and a chain
nested too deep are limit exceeded; a stitching function over an unsupported piece reports the piece's reason; a null
resolver is rejected. This scenario is tested by `PdfFunction_TryLoad_DamagedAndUnsupported_ReasonIsClassified`.

**PdfFunction_TryLoad_OversizedArrays_LimitExceededNotMalformed** (error path): a `/Range` of 33 pairs in a calculator,
a sampled, and an exponential function, 33-entry `/C0` and `/C1` arrays, and a `/Domain` of 33 pairs are limit exceeded,
while a `/Range` with an odd count, a `/Range` with a non-number, a `/Size` that does not match the inputs, and a
`/Range` that does not match the outputs are malformed. This scenario is tested by
`PdfFunction_TryLoad_OversizedArrays_LimitExceededNotMalformed`.

**PdfFunction_TryLoadAll_SuccessAndFailures_ReasonAndList** (error path): an array and a single function load with no
failure, an array with a missing function and an empty array are malformed, an array of 33 functions is limit exceeded,
and a null resolver is rejected. This scenario is tested by `PdfFunction_TryLoadAll_SuccessAndFailures_ReasonAndList`.

**PdfFunction_TryEvaluate_RuntimeFailures_ReasonIsClassified** (error path): a doubling program succeeds; a division by
zero, a stack underflow, a stitching piece that divides by zero, and a negative base with a fractional exponent are
malformed; a program that duplicates its operand 120 times is limit exceeded; `Evaluate` agrees with `TryEvaluate` in
every case, and an empty input is rejected. This scenario is tested by
`PdfFunction_TryEvaluate_RuntimeFailures_ReasonIsClassified`.
**PdfFunction_Evaluate_AfterDisposalAndConcurrently_Works**: a function loaded from a document that is then disposed
evaluates the same ramp from eight tasks. This scenario is tested by
`PdfFunction_Evaluate_AfterDisposalAndConcurrently_Works`.
