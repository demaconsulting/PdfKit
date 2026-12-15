## Functions

![Functions Structure](FunctionsView.svg)

### Overview

The `Functions` subsystem reads PDF functions (ISO 32000-2 §7.10) into a typed model and evaluates them. A function maps
`m` numbers to `n` numbers; documents use functions for the tint transforms of separation and DeviceN color spaces, for
the color gradients of shadings, for transfer functions, and for halftones. Every consumer that turns a Separation
sample into a color or samples a shading needs the same evaluator, with the same hardening against hostile documents, so
the subsystem provides one, next to the typed color space model of the `Extraction` subsystem. It works on component
values only: it decodes no pixels and does no color management.

The subsystem lives in the `Functions/` source folder and the public `DemaConsulting.PdfKit` namespace (one public
type, `PdfFunction`, the rest internal). It contains two units:

- **PdfFunction** — the public, abstract model with its loader (`Load`, `LoadAll`) and the sampled (type 0),
  exponential (type 2), and stitching (type 3) functions.
- **PostScriptFunction** — the PostScript calculator function (type 4) with its compiler and interpreter.

### Interfaces

**PdfFunction.Load** and **PdfFunction.LoadAll**: read functions from document objects.

- *Type*: Public static methods, `Load(IPdfObjectResolver resolver, PdfObject? function)` returning `PdfFunction` and
  `LoadAll(IPdfObjectResolver resolver, PdfObject? functions)` returning `IReadOnlyList<PdfFunction>`; and the
  non-throwing `TryLoad` and `TryLoadAll`, which return `bool` with the function and a `PdfFunctionFailure`.
- *Role*: Provider, consumed by applications (shadings, transfer functions) and by `PdfSeparationColorSpace` of the
  `Extraction` subsystem for tint transforms.
- *Contract*: A function dictionary or stream, direct or by reference, gives the function of its `/FunctionType`;
  `LoadAll` also accepts an array of functions (a shading's `/Function` entry) and gives them as a list. A missing,
  unsupported, or damaged function, and any function beyond a limit, throws a `PdfException`: a `PdfFormatException`
  with `format.malformed` or `limit.exceeded`, or a `PdfUnsupportedFeatureException` with `feature.unsupported`, by the
  `PdfFunctionFailure` that `TryLoad` reports. `TryLoad` and `TryLoadAll` never throw for damage.
- *Constraints*: Throws `ArgumentNullException` for a null resolver and passes on `ObjectDisposedException` when the
  document is disposed; never throws for damage.

**PdfFunction.Evaluate**: evaluates a function.

- *Type*: Public instance method, `bool Evaluate(ReadOnlySpan<double> input, Span<double> output)`, with the properties
  `FunctionType`, `Domain`, `Range`, `InputCount`, and `OutputCount`.
- *Role*: Provider, consumed by decoders and shading samplers, once per sample.
- *Contract*: Clips each input to the domain and each output to the range, computes, and returns true; a function that
  fails at run time returns false with outputs of 0 clipped to the range.
- *Constraints*: Throws `ArgumentException` for buffers that are too short; allocates nothing; thread-safe (functions
  are immutable).

**Object model and filters** (consumed): `PdfObject`, `PdfDictionary`, `PdfArray`, `PdfStream` (decoded with
`GetDecodedData(resolver, limit)`), `PdfName`, `PdfInteger`, `PdfReal`, `PdfNumber`, `PdfReference`, `PdfObjectId`, and
`IPdfObjectResolver`.

### Design

Loading is separate from evaluation. `FunctionLoader` (internal, one instance per `Load` call) reads the entries with
tolerance and bounds, builds an immutable function, and remembers every function it loaded through a reference, so a
piece shared by many stitching functions costs once; a reference reached again while it is being loaded is a cycle and
gives null, and the nesting depth (16) and the number of functions in one load (1,024) are bounded. The stream data of a
sampled function is decoded once with an output limit of 16 MiB and must hold every sample the `/Size` array declares;
the program of a type 4 function is decoded with a limit of 256 KiB and compiled once.

`PdfFunction.Evaluate` is the single public evaluator and applies the clipping of the standard around each type's
`EvaluateCore`: inputs are clipped to the domain (a NaN input counts as the lower bound), the core computes, a result
that is not finite makes the evaluation fail, and the outputs are clipped to the range. Failures are results, not
exceptions, because a decoder calls the evaluator for every pixel of an image.

The shapes of the types: exponential interpolation computes `C0 + x^N (C1 − C0)` for each output; the sampled function
maps each input through `Encode` into the grid and blends the `2^m` samples around the position (multilinear
interpolation; `/Order 3`, cubic splines, is evaluated linearly and documented as such), then maps the blended values
through `Decode`; the stitching function picks the piece of the subdomain holding the input, rescales the input to the
piece's `Encode` pair, and evaluates the piece; the PostScript function compiles its program into forward jumps and
runs it on a fixed operand stack.

```mermaid
flowchart LR
    A[Function object] --> B[FunctionLoader]
    B --> C{FunctionType}
    C -- 0 --> D[Sampled: decode stream, check size]
    C -- 2 --> E[Exponential]
    C -- 3 --> F[Stitching: load pieces, cycle and depth checks]
    C -- 4 --> G[PostScriptFunction: compile once]
    D --> H[PdfFunction]
    E --> H
    F --> H
    G --> H
    H --> I[Evaluate: clip inputs, compute, clip outputs]
```

### Error Handling

`Load` and `LoadAll` throw a `PdfException` for damage, `TryLoad` and `TryLoadAll` return false with a reason, and
`Evaluate` returns false. Caller defects throw
(`ArgumentNullException`, `ArgumentException` for short buffers), and `ObjectDisposedException` passes on from a
disposed document. The limits are listed in the design of the units and in the user guide; they are fixed, not options.

### Provenance

The algorithms (multilinear sampling, bit-packed sample reading, the stack machine and its operators) are ported from
the function evaluator of the CanvasNet reader (same owner, MIT) and adapted to the PdfKit object model, with run-time
failures turned into results, the compiler separated from the interpreter, and the loader hardened with cycle detection,
a shared-function cache, and the limits above.
