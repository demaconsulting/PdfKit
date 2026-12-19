# PdfKit Fuzzing Harness

`DemaConsulting.PdfKit.Fuzz` is a coverage-guided fuzzing harness for the parsers of PdfKit that read untrusted
input. It uses only the public API of the libraries, the way a consumer would, is built with the solution, and is
never packed, shipped, or run by `build.ps1`.

It looks for exactly the failures that the robustness contract of the user guide rules out:

- an exception outside the contract: bad or hostile data must throw a `PdfException` whose `Code` is one of the
  `PdfErrorCodes`; the tolerant readers (content parser, interpreter, extractors, decoded fonts, annotation, outline,
  form, structure readers, the checkers) and the `Try*` methods must not throw for damage at all;
- a hang: an input that does not finish within the time limit (5 seconds by default);
- memory growth: a managed heap above the limit, or an input that allocates far more than the documented limits allow.

## How it works

SharpFuzz instruments the library assemblies (the SharpFuzz tool rewrites every branch to record an edge in a 64 KiB
map). The native fuzzers that SharpFuzz supports need a toolchain that this repository does not require, so the harness
supplies the
map itself and runs the targets in process: it clears the map, runs a mutated input, keeps the input in the corpus when
it reached an edge (or a hit-count bucket) that no earlier input did, and mutates the corpus further. Without
instrumented assemblies the harness still runs, blind, mutating the seeds only.

- **Seeds** are generated at run time: the test fixtures of the repository (PDF files, fonts, the signed PDF files)
  and documents the harness builds with the public API (uncompressed, with object streams, encrypted, incrementally
  updated, tagged). No corpus is stored in the repository.
- **Mutations** are byte flips and fills, integer overwrites and additions (big and little endian), deleting,
  duplicating, swapping, splicing, and truncating ranges, inserting tokens, decimal number tweaks (huge, negative,
  not-a-number-like), and, for PDF inputs, tweaks of `startxref` and cross-reference entry offsets, `/Length`, `/Filter`
  chains, object references (`/Kids` cycles and self references), and deep nesting of arrays and dictionaries.
- **Supervisor and workers**: `run` starts worker processes and restarts them. A worker enforces the time limit of
  one input and a heap watchdog, saves the input, and exits; the supervisor reads the input a worker was running
  from a memory-mapped file after a fatal crash that no handler can catch (a stack overflow), together with the
  standard error text (which holds the stack trace of the overflow).
- Findings and the corpus are written to `%TEMP%\pdfkit-fuzz-findings\<target>` (`--findings` changes it), outside the
  repository: `findings\*.bin` with a `.txt` file of the same name that holds the signature (kind, call, exception
  type, and top frames) and the full exception; `corpus\` and `work\` hold the corpus and the transient files.
  Findings are de-duplicated by signature (at most three inputs per signature are kept), and inputs slower than
  `--slow-ms` or allocating more than `--alloc-mb` are saved as `slow-*` and `alloc-*`.

## Targets

- `open`: `PdfDocument.Open` with no, an empty, a user, and a wrong password: cross-reference tables and streams,
  repair, object streams, the trailer, encryption dictionaries, incremental updates; then every object, the decoded
  streams, and saving.
- `trees`: page tree and page properties, annotations, the outline, page labels, name and number trees (through
  destinations), forms, optional content, embedded files, the structure tree and the logical structure.
- `filters`: Flate, LZW, ASCII85, ASCIIHex, and RunLength with predictors and chains of them; the image filters
  (DCT, JPX, CCITT, JBIG2) must pass through undecoded.
- `fonts`: `PdfEmbeddedFont` (TrueType, OpenType, kerning, GPOS, subsetting) and `PdfDocumentFont` over TrueType, CFF,
  and Type 1 programs, ToUnicode and encoding CMaps.
- `images`: `PdfImage.FromJpeg`, `FromJpeg2000`, `FromTiff`, `FromPng`; image XObjects through `PdfImageExtractor` and
  `TryExportFile`.
- `interpret`: the content parser and interpreter (default and small budgets), text and image extraction with the
  three hidden-text handlings (the paint tracker and backdrop, blend modes, `Tz`, soft masks, the definite and
  undetermined classification), Layout analysis (heading inference, hidden text), the PDF/A and PDF/UA checkers; the
  input is a whole file or a content stream that replaces the content of a page of a host document drawn with soft
  masks, gradients, tiling patterns, blend-mode states (also `/BM` arrays), and hidden text.
- `signing`: `PdfSignatureVerifier` over fuzzed signed files and fuzzed CMS signatures.
- `scan`: the lean scan mode of `PdfContentParser` (reached by reflection, because it is internal) on fuzzed
  content bytes with several value budgets, and the device color scan of `PdfAChecker` over a PDF/A document whose
  page content is the same bytes, or over a whole fuzzed file (fuzzed resources).
- `pdfa`: `PdfAChecker.Check` for the claimed level and every `PdfAConformance` level, with the embedded-file
  paths (attachments opened as nested PDF files, the aggregate decode budget, fail-closed truncation) and the device
  color scan, and `PdfUaChecker.Check`.
- `inspect`: `PdfFontInventory.Read` and `PdfJavaScriptInventory.Read` (name trees, `/Next` chains, annotation
  and field actions) with the default and small budgets, `Linearization`, `ViewerPreferences` (every property and
  `GetPrintPageRanges`), `PageLayout`, `PageMode`, and the other reads of `pdfkit info`.
- `functions`: `PdfFunction.Load`, `TryLoad`, and `TryEvaluate` for sampled, exponential, stitching, and PostScript
  functions.

The seeds of `scan`, `pdfa`, and `inspect` include the PDF/A and PDF/UA samples of the Samples tool, which is
read from `%TEMP%\pdfkit-fuzz-samples` (or the folder of the environment variable `PDFKIT_FUZZ_SAMPLES`); write them
with `dotnet run --project tools/DemaConsulting.PdfKit.Samples -- "$env:TEMP\pdfkit-fuzz-samples"` before the run.
Without the folder only the other seeds are used.

Inputs of the binary targets start with a few bytes that choose the variant and its parameters (see the
remarks of the target classes), so that the mutations of those bytes reach the other variants.

## Running

Build the harness and make an instrumented copy of it, outside the repository (the instrumented assemblies must
never be committed):

```powershell
dotnet build tools/DemaConsulting.PdfKit.Fuzz -c Release
dotnet tool install SharpFuzz.CommandLine --tool-path $env:TEMP\SharpFuzz
$out = 'tools/DemaConsulting.PdfKit.Fuzz/bin/Release/net10.0'
$instr = "$env:TEMP\pdfkit-fuzz-instr"
Copy-Item $out $instr -Recurse
foreach ($name in 'Core', 'Layout', 'Signing') { & $env:TEMP\SharpFuzz\SharpFuzz.exe "$instr\DemaConsulting.PdfKit.$name.dll" }
Copy-Item (Get-ChildItem $env:TEMP\SharpFuzz -Recurse -Filter SharpFuzz.Common.dll | Select-Object -First 1).FullName $instr
```

Then fuzz a target for a number of minutes (every run has a hard end: the worker stops at the deadline, and a stuck
worker is killed; `--workers` runs several workers that share one corpus):

```powershell
& "$instr\DemaConsulting.PdfKit.Fuzz.exe" run open --minutes 15
& "$instr\DemaConsulting.PdfKit.Fuzz.exe" run interpret --minutes 15 --timeout-ms 15000
& "$instr\DemaConsulting.PdfKit.Fuzz.exe" list
```

`--repo <dir>` (also accepted by `repro` and `minimize`) names the repository root when the harness is not run from
inside the repository tree. Fuzzing keeps the machine busy, so run one target at a time and start the process with a
lower priority (its worker processes inherit it):

```powershell
$p = Start-Process "$instr\DemaConsulting.PdfKit.Fuzz.exe" -ArgumentList 'run', 'open', '--minutes', '15' -PassThru -NoNewWindow
$p.PriorityClass = 'BelowNormal'
$p | Wait-Process
```

The supervisor stops a target after three hangs or crashes (`--stop-after-fatal`), because each one needs a fix before
the target is useful again, and exits with 1 when finding files were written. A hang reported while other work keeps the
machine busy can be a slow input: reproduce it with `repro` on an idle machine before treating it as a finding.

## Reproducing and minimizing a finding

```powershell
& "$instr\DemaConsulting.PdfKit.Fuzz.exe" repro open "$env:TEMP\pdfkit-fuzz-findings\open\findings\exception-1a2b3c4d.bin"
& "$instr\DemaConsulting.PdfKit.Fuzz.exe" minimize open "$env:TEMP\pdfkit-fuzz-findings\open\findings\exception-1a2b3c4d.bin"
& "$instr\DemaConsulting.PdfKit.Fuzz.exe" minimize interpret slow.bin --slow-ms 1500
& "$instr\DemaConsulting.PdfKit.Fuzz.exe" seeds fonts "$env:TEMP\seeds"   # use the uninstrumented build for `seeds`
```

`repro` runs one input and prints the outcome, the time, the allocation, the calls that took more than 100 ms
(`SLOW`), and every violation with its stack; the exit code is 0 for a clean input. `repro --hold` keeps a hung
process alive for ten minutes so that `dotnet-stack report -p <pid>` can take its stack. `minimize` removes chunks of
the input while the same outcome (a hang stays a hang), the same violation (call, exception type, and throw site), or,
with `--slow-ms`, the same slowness remains and writes `<file>.min`; a
regression test then holds the minimized bytes inline or builds them in code.

## What is not a finding

The harness reports what could break the contract; some reports are by design and are not defects. A chain of 16
filters may allocate 16 times the 64 MiB decode limit (see `FilterPipeline.MaxFilters`), so tiny inputs that expand
to a gigabyte in transit are listed as `slow` or `alloc` and are bounded by the documented limits. A heap near the
default document limit (about 0.9 GiB of objects) is also within the contract.
