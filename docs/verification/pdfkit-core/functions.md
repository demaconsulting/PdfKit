## Functions

### Verification Approach

The `Functions` subsystem is verified with integration tests in `Functions/FunctionsSubsystemTests.cs`. Each test writes
the function objects of a small document with the independent `PdfTestFileBuilder` (through `ExtractionTestFile`), opens
it with the Document subsystem, and loads and evaluates the functions through `PdfFunction.Load`, `LoadAll`, and
`TryLoad`, so the functions are read through references, compressed streams, and arrays as a color space or a shading
holds them. The two units are real; nothing is mocked. The operators and each function type are verified in detail by
the unit tests of the `PdfFunction` and `PostScriptFunction` units.

### Test Environment

N/A - standard test environment.

### Acceptance Criteria

- All subsystem tests pass with zero failures on every target framework.
- A stitching function of an exponential piece and a compressed sampled piece, and a compressed PostScript calculator
  function, load from references and evaluate to the expected components, clipped to their domain.
- A shading-style array of functions loads as a list.
- A function that contains itself, a sampled function with a short table, and a program with an unclosed block are not
  loaded (`TryLoad` returns false without an exception), and a program that divides by zero fails its evaluation with
  outputs of 0.

### Test Scenarios

**FunctionsSubsystem_AllFunctionTypes_LoadedFromDocumentAndEvaluated**: a stitching function (exponential and compressed
sampled pieces) and a compressed calculator function load by reference; the stitching function evaluates in both pieces
and beyond its domain, and the calculator function inverts its input. This scenario is tested by
`FunctionsSubsystem_AllFunctionTypes_LoadedFromDocumentAndEvaluated`.

**FunctionsSubsystem_ArraysAndHostileFunctions_NullOrFailedWithoutThrowing**: an array of three functions loads as a
list; a function that is its own piece, a sampled function whose table is too short, and a program with an unclosed
block are not loaded by `TryLoad`, which returns false without an exception; a program that divides by zero loads and
fails its evaluation with an output of 0. This scenario is
tested by `FunctionsSubsystem_ArraysAndHostileFunctions_NullOrFailedWithoutThrowing`.
