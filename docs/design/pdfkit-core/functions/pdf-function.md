### PdfFunction

![Functions Structure](FunctionsView.svg)

#### Purpose

The `PdfFunction` unit is the public model of a PDF function and the loader that builds it from document objects. It
exists so that every consumer of Separation and DeviceN tint transforms, shadings, and transfer functions evaluates the
same semantics (ISO 32000-2 §7.10) with the same hardening, instead of a private copy. The unit also holds the three
functions that need no program: sampled (type 0), exponential interpolation (type 2), and stitching (type 3). The type 4
function is the *PostScriptFunction* unit.

Source files: `src/DemaConsulting.PdfKit.Core/Functions/PdfFunction.cs`, `FunctionLoader.cs`, `PdfSampledFunction.cs`,
`PdfExponentialFunction.cs`, and `PdfStitchingFunction.cs`.

#### Data Model

`PdfFunction` is a public abstract class with a `private protected` constructor (the set of types is closed). It holds
the domain (`2m` finite numbers), the optional range (`2n`), and `OutputCount`, and exposes them as read-only lists;
`FunctionType` is 0, 2, 3, or 4. Constants: `MaxInputs` and `MaxOutputs` (32).

- `PdfExponentialFunction` holds `C0`, `C1`, and `N`.
- `PdfStitchingFunction` holds its pieces (`PdfFunction[]`, one input each, equal output counts), the bounds, and the
  encoding pairs.
- `PdfSampledFunction` holds the sizes, the strides (`1`, `Size0`, `Size0 × Size1`, …), the encode and decode pairs, the
  bits per sample, the largest raw value, and the decoded sample bytes (at least the table's size). Constants:
  `MaxSampledInputs` (8), `MaxSamples` (4,194,304 = `product(Size) × outputs`), and `MaxSampleBytes` (16 MiB, the
  decoding limit).
- `FunctionLoader` (internal) holds the resolver, a cache of functions loaded through references (by object identity, a
  failure cached too), the set of references being loaded, and the count of functions read. Constants: `MaxDepth` (16),
  `MaxFunctions` (1,024), and `MaxArrayFunctions` (32).

#### Key Methods

**PdfFunction.Evaluate(input, output)**: the public evaluator.

- *Algorithm*: (1) check the spans (`ArgumentException`); (2) clip each input to its domain pair, in either order, a NaN
  to the lower bound; (3) call `EvaluateCore` on exactly `m` clipped inputs and `n` outputs; (4) when the core fails or
  any output is NaN or infinite, clear the outputs and return false; (5) clip each output to its range pair when there
  is a range.
- *Postconditions*: The first `n` outputs are always written; returns true only for a valid result. No allocation (the
  clipped inputs are on the stack).

**FunctionLoader.Load / LoadAll**: reads function objects.

- *Algorithm*: A value that is a reference is looked up in the cache, then marked open (a second visit while open is a
  cycle: null), resolved, loaded, and cached. A dictionary or stream (a stream's dictionary is read for every type; type
  0 and 4 need the stream's data) must have an integer `/FunctionType` and a `/Domain` of 1 to 32 finite pairs. Type 2
  needs one input, `/N`, and equal `/C0` and `/C1` lengths (defaults `[0]` and `[1]` when absent; a `/C0`, `/C1`,
  `/Encode`, `/Decode`, `/Range`, `/Order`, or single-piece `/Bounds` that is present but malformed or unreadable (a
  reference to a missing object included) is an error, never replaced by the default; only a missing entry or the null
  object written in place takes the default, and an absent `/Range` leaves the output unclipped). Type 3 needs one
  input, a non-empty `/Functions` array of one-input pieces with equal output counts (loaded recursively at depth + 1),
  `/Bounds` (one fewer than the pieces, not decreasing, within the domain; an empty array may be left out for one
  piece), and `/Encode` (two numbers per piece). Type 0 needs the stream, a `/Range`, `/Size` (one positive integer per
  input), `/BitsPerSample` (1, 2, 4, 8, 12, 16, 24, or 32), `/Order` 1 or 3 when present, the default `/Encode` (`0` to
  `Size − 1`) and `/Decode` (the range), at most 8 inputs, and at most `MaxSamples` samples (computed without overflow);
  the data is decoded with `GetDecodedData(resolver, MaxSampleBytes)` and must hold `ceil(samples × bits / 8)` bytes.
  For types 2 and 3 an optional `/Range` must have a pair for each output. Type 4 is compiled by the
  *PostScriptFunction* unit. `LoadAll` accepts an array of 1 to 32 functions, each loaded in turn, or a single function;
  one that fails makes the whole result null.
- *Preconditions*: A non-null resolver.
- *Postconditions*: A function or null; the functions are immutable and independent of the document except for their
  decoded data being copied.

**PdfSampledFunction.EvaluateCore**: multilinear interpolation.

- *Algorithm*: For each input, map the clipped value to the grid with `Encode`, clip it to `[0, Size − 1]`, and take the
  lower and upper neighbors and the fraction; for each of the `2^m` corners compute the weight (the product, over
  inputs, of the fraction or its complement) and the sample number (the sum of the neighbor times the stride), skip zero
  weights, and add `weight × sample` for each output; map each output from `[0, 2^bits − 1]` to its decode pair. Samples
  of whole bytes are read directly, other widths bit by bit, most significant bit first, with no padding between
  samples.
- *Notes*: `/Order 3` (cubic spline) is evaluated as order 1; results differ slightly between samples, never at them.

**PdfStitchingFunction.EvaluateCore**: the first piece whose upper bound is above the input (the last piece takes the
rest, including the end of the domain), the input rescaled from the subdomain to the piece's encode pair (the first
encode value when the subdomain is empty), and the piece's own `Evaluate`; a piece that fails fails the whole.

**PdfExponentialFunction.EvaluateCore**: `Math.Pow(x, N)` once, then `C0[j] + weight × (C1[j] − C0[j])` for each output.

#### Error Handling

Damage gives null from `Load`/`LoadAll` (a stream that cannot be decoded, a table that is too short or too large, an
unsupported type, a cycle, a depth beyond 16, or more than 1,024 functions) and false from `Evaluate`. Only caller
defects throw: `ArgumentNullException` for a null resolver, `ArgumentException` for short buffers; an
`ObjectDisposedException` from the resolver passes through. A reference chain that cycles (`PdfFormatException` from the
resolver) is treated as absent.

#### Dependencies

- **PostScriptFunction** — compiles and runs type 4 programs (`PostScriptCompiler.Compile`, `PostScriptFunction`).
- **Objects** (`PdfObject`, `PdfDictionary`, `PdfArray`, `PdfStream`, numbers, `PdfReference`, `IPdfObjectResolver`) and
  the `Filters` subsystem through `PdfStream.GetDecodedData`.

#### Callers

- **PdfSeparationColorSpace** (the *PdfImageExtractor* unit) — `TintTransformFunction` and
  `PdfColorSpaceInfo.TryToAlternate`.
- Applications — shadings, transfer functions, and any other function.
