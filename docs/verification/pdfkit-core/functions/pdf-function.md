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
- Damaged, hostile, and oversized functions give null and never throw; a function is usable after the document is
  disposed and from several threads.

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
and malformed type 2 entries give null, a stream-borne type 2 and type 4 function load, and null arguments are rejected.
This scenario is tested by `PdfFunction_Load_NotAFunction_NullAndArgumentsChecked`.

**PdfFunction_LoadAll_SingleAndArray_ListInOrder**: an array of three functions loads in order, a single function as a
list of one, and an array with a missing function, an empty array, and 33 functions are not loaded. This scenario is
tested by `PdfFunction_LoadAll_SingleAndArray_ListInOrder`.

**PdfFunction_Evaluate_AfterDisposalAndConcurrently_Works**: a function loaded from a document that is then disposed
evaluates the same ramp from eight tasks. This scenario is tested by
`PdfFunction_Evaluate_AfterDisposalAndConcurrently_Works`.
