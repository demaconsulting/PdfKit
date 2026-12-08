# Introduction

The following diagram shows how an application uses the `DemaConsulting.PdfKit.Core` library and how a user or CI
pipeline runs the `pdfkit` tool. Capabilities drawn dashed are planned and not yet available.

![PdfKit architecture: an application calls the DemaConsulting.PdfKit.Core library, which reads PDF files (pages, document information, objects, and streams, with repair and decryption) and is built on the .NET Base Class Library; writing, text, and signing are drawn dashed as planned. A user or CI pipeline runs the pdfkit tool (Program, Cli, SelfTest, and Utilities, using the HelpCards and TestResults libraries), which bundles the library and outputs help, usage, and TRX or JUnit validation results; PDF and text output is planned](architecture.svg)

## Purpose

This document is the user guide for PdfKit, a foundational .NET library for reading, building, modifying, extracting
content from, and digitally signing PDF files without relying on heavy layout engines or restrictive licenses, and for
its companion `pdfkit` dotnet tool for command-line PDF manipulation.

## Status

Today the packages provide:

- `DemaConsulting.PdfKit.Core`: the library package, which reads PDF documents. It opens a file from a path, a
  stream, or memory, decrypts documents protected by the Standard security handler, repairs damaged files, and
  presents the version, pages (geometry, resources, and decoded content), document information, revisions, and
  every object of the file.
- `DemaConsulting.PdfKit.Tool`: the `pdfkit` command with the standard options, built-in help, and self-validation.

Writing and page manipulation, content building with fonts and images, TrueType font embedding, text extraction,
tagged PDF and layout, digital signing, and the PDF commands of the tool are planned and are not available yet.

## Scope

This user guide covers:

- Installation of the library and the tool
- Reading PDF documents with the library, and the API reference
- The `pdfkit` command, its built-in `pdfkit help` command, and its options
- Practical examples for various scenarios

# Continuous Compliance

PdfKit follows the
[Continuous Compliance](https://github.com/demaconsulting/ContinuousCompliance) methodology, which ensures
compliance evidence is generated automatically on every CI run.

## Key Practices

- **Requirements Traceability**: Every requirement is linked to passing tests, and a trace matrix is
  auto-generated on each release
- **Linting Enforcement**: LintMark, TextLint, and YamlLint are enforced before any build proceeds
- **Automated Audit Documentation**: Each release ships with generated requirements, justifications,
  trace matrix, and quality reports
- **CodeQL and SonarCloud**: Security and quality analysis runs on every build
- **Continuous Integration**: GitHub Actions workflows run the quality checks, builds, and xUnit v3 tests on
  Windows, Linux, and macOS, and the tool integration tests and self-validation on each operating system with
  .NET 10 and 11

# Installation

## Library

Install the library using the .NET CLI:

```bash
dotnet add package DemaConsulting.PdfKit.Core
```

The package targets .NET 8, 9, 10, and 11, so it runs on .NET 8 or later. It is tested on .NET 8 to 11 on Windows,
Linux, and macOS.

## Tool

The tool needs the .NET 10 SDK or later. Install it globally using the .NET CLI:

```bash
dotnet tool install -g DemaConsulting.PdfKit.Tool
```

For a repository or CI pipeline, install it as a local tool instead:

```bash
dotnet new tool-manifest
dotnet tool install --local DemaConsulting.PdfKit.Tool
```

# Library Usage

The library reads PDF documents. Its consumer-facing types (`PdfDocument`, `PdfPage`, `PdfRectangle`,
`PdfDocumentInfo`, `PdfDate`, `PdfRevision`, and the exceptions) are in the `DemaConsulting.PdfKit` namespace, and the
PDF object model (`PdfDictionary`, `PdfStream`, and the other object types) is in `DemaConsulting.PdfKit.Objects`.

## Opening a Document

`PdfDocument.Open` reads a PDF file from a path, a `Stream`, a `byte[]`, or a `ReadOnlyMemory<byte>`. The whole file
is held in memory, so the document never locks a file or keeps a stream open. Dispose of the document when it is no
longer needed:

```csharp
using DemaConsulting.PdfKit;

// From a file: the file is read and closed before Open returns
using var fromFile = PdfDocument.Open("report.pdf");

// From a stream: read from its current position to its end; the caller still owns the stream
using (var stream = File.OpenRead("report.pdf"))
{
    using var fromStream = PdfDocument.Open(stream);
    Console.WriteLine(fromStream.PageCount);
}

// From memory: the bytes are used without copying, so do not change them while the document is in use
var bytes = File.ReadAllBytes("report.pdf");
using var fromBytes = PdfDocument.Open(bytes);
```

Every overload takes an optional password for an encrypted document (see *Encrypted Documents*). The document reports
its versions and its state:

```csharp
using var document = PdfDocument.Open("report.pdf");
Console.WriteLine(document.HeaderVersion); // 1.4, the version in the %PDF-1.4 header
Console.WriteLine(document.Version);       // 1.7 when an update raised the catalog's /Version
Console.WriteLine(document.PageCount);     // 2
Console.WriteLine(document.IsEncrypted);   // False
Console.WriteLine(document.IsRepaired);    // False
```

`Version` is the later of the header version and the catalog's `/Version` entry, which an incremental update may
use to raise the version. Objects are loaded when they are first needed and then cached; the page list and the
document information are built on first access.

## Pages

`Pages` lists the pages in document order, and `PageCount` is its length. The page tree is walked once, on first
access, and each page carries the effective values of the inheritable attributes: a page that does not define
`/MediaBox`, `/CropBox`, `/Rotate`, or `/Resources` takes it from the nearest ancestor that does.

### Page Geometry

`MediaBox` and `CropBox` are `PdfRectangle` values in points (1/72 inch). The crop box defaults to the media box and
is limited to it; a page without any media box gets the US Letter size, 612 by 792 points. `Rotation` is the
clockwise rotation for display: 0, 90, 180, or 270. Swap the width and height of a page that is rotated by 90 or 270
degrees to get its displayed size:

```csharp
using var document = PdfDocument.Open("report.pdf");
foreach (var page in document.Pages)
{
    var box = page.CropBox;
    var (width, height) = page.Rotation % 180 == 0 ? (box.Width, box.Height) : (box.Height, box.Width);
    Console.WriteLine($"Page {page.Index + 1}: {width / 72:0.##} x {height / 72:0.##} in, rotated {page.Rotation}");
}

// Page 1: 8.5 x 11 in, rotated 0
// Page 2: 11 x 8.5 in, rotated 90
```

A `PdfRectangle` is normalized, so `Left` and `Bottom` are always the smaller coordinates and `Width` and `Height`
are never negative, whichever corners the file wrote.

### Page Content and Resources

`GetContentData()` decodes the page's content streams and joins them in order, with a line feed between consecutive
streams. The result is the page description in the PDF content syntax; turning it into text is planned. The joined
content is limited to 512 MiB, the same limit as one decoded stream, so a page that names a decompression bomb many
times is reported as a `PdfFormatException` instead of exhausting memory.
`GetContentStreams()` returns the streams themselves, and `Resources` is the effective resource dictionary, with the
fonts, images, and other named resources the content uses:

```csharp
using System.Text;
using DemaConsulting.PdfKit;
using DemaConsulting.PdfKit.Objects;

using var document = PdfDocument.Open("report.pdf");
var page = document.Pages[0];

// The decoded content, for example "BT /F1 12 Tf 72 720 Td (Hello) Tj ET"
var content = page.GetContentData();
Console.WriteLine(Encoding.Latin1.GetString(content));
Console.WriteLine($"{page.GetContentStreams().Count} content stream(s)");

// The names of the fonts the page uses, for example "F1: Helvetica"
var fonts = page.Resources.Get<PdfDictionary>("Font", document);
if (fonts is not null)
{
    foreach (var (name, value) in fonts)
    {
        var font = document.Resolve<PdfDictionary>(value);
        Console.WriteLine($"{name.Value}: {font?.Get<PdfName>("BaseFont", document)?.Value}");
    }
}
```

A page without `/Contents` is blank: it has no content streams and its content data is empty. The geometry and
`Resources` of a page stay readable after the document is disposed; the content methods need the document.

## Document Information

`Info` presents the document information dictionary (the trailer's `/Info` entry). The text entries are decoded
from UTF-16, UTF-8, or PDFDocEncoding, and the dates are parsed to `DateTimeOffset`. An entry that is missing, is not
a string, or is not a valid date reads as `null`:

```csharp
using DemaConsulting.PdfKit;
using DemaConsulting.PdfKit.Objects;

using var document = PdfDocument.Open("report.pdf");
var info = document.Info;
Console.WriteLine($"Title:    {info.Title ?? "(none)"}");
Console.WriteLine($"Author:   {info.Author ?? "(none)"}");
Console.WriteLine($"Producer: {info.Producer ?? "(none)"}");
if (info.CreationDate is { } created)
{
    Console.WriteLine($"Created:  {created:yyyy-MM-dd HH:mm:ss zzz}"); // Created:  2024-01-31 15:45:00 +01:00
}

// A custom entry, read from the underlying dictionary
var department = info.Dictionary.Get<PdfString>("Department", document)?.ToText();
```

`PdfDate.TryParse` parses a PDF date found elsewhere, for example in an annotation. It accepts the common variants
writers produce: a missing `D:` prefix, missing trailing fields, and the PDF 1.7 offset form with a trailing
apostrophe. A date without an offset is taken as universal time:

```csharp
if (PdfDate.TryParse("D:20240131154500+01'00'", out var date))
{
    Console.WriteLine(date.ToString("O")); // 2024-01-31T15:45:00.0000000+01:00
}
```

## Low-Level Objects

Everything else in the file is available through the object model. `Catalog` is the root of the document's object
hierarchy and `Trailer` the trailer dictionary of the newest revision. A dictionary value may be stored directly or
as an indirect reference, so pass the document to the typed accessor `Get<T>`: it follows references and returns
`null` when the entry is missing or has another type. `Resolve` and `Resolve<T>` follow a reference you already have,
and `GetObject` loads an indirect object by its number and generation:

```csharp
using DemaConsulting.PdfKit;
using DemaConsulting.PdfKit.Objects;

using var document = PdfDocument.Open("report.pdf");

// Typed lookups that follow references
var language = document.Catalog.Get<PdfString>("Lang", document)?.ToText();   // "en-US", or null
var pageMode = document.Catalog.Get<PdfName>("PageMode", document)?.Value;    // "UseOutlines", or null
var outlines = document.Catalog.Get<PdfDictionary>("Outlines", document);

// The stored value itself, without following the reference
var root = document.Trailer.Get("Root"); // a PdfReference, for example "1 0 R"

// Follow a reference, or load an object by its identifier
var catalog = document.Resolve<PdfDictionary>(root);
var first = document.GetObject(new PdfObjectId(1, 0));
```

A reference to a free or missing object resolves to `PdfNull.Instance`, as ISO 32000-2 specifies. The object types
form a closed hierarchy, so a `switch` over the concrete types covers every value:

```csharp
static string Describe(PdfObject value) => value switch
{
    PdfNull => "null",
    PdfBoolean boolean => boolean.Value ? "true" : "false",
    PdfInteger integer => $"integer {integer.Value}",
    PdfReal real => $"real {real.Value}",
    PdfString text => $"string \"{text.ToText()}\"",
    PdfName name => $"name /{name.Value}",
    PdfArray array => $"array of {array.Count}",
    PdfStream stream => $"stream of {stream.EncodedData.Length} bytes",
    PdfDictionary dictionary => $"dictionary of {dictionary.Count}",
    PdfReference reference => $"reference to {reference.Id}",
    _ => value.GetType().Name,
};
```

The objects the document returns are its own cached instances. Arrays and dictionaries are mutable so that a later
version can edit documents; changing them now only changes what this document instance returns.

## Streams and Filters

A `PdfStream` holds its dictionary and its encoded data. `EncodedData` is the data as stored (already decrypted in an
encrypted document); `GetDecodedData(document)` applies every filter and returns a new array. `FlateDecode` (with PNG
and TIFF predictors), `LZWDecode`, `ASCIIHexDecode`, `ASCII85Decode`, and `RunLengthDecode` are supported,
abbreviated names included. Pass the document as the resolver, because `/Filter` and `/DecodeParms` may be indirect
references.

The image compression filters `DCTDecode` (JPEG), `JPXDecode` (JPEG 2000), `CCITTFaxDecode`, and `JBIG2Decode`
produce pixels, which PdfKit does not interpret. `Decode(document)` stops before the first of them and reports the
data that filter expects, together with the filters still to be applied and their parameters, so the data can be
passed to an image library. `GetDecodedData` throws `PdfUnsupportedFeatureException` for such a stream:

```csharp
using DemaConsulting.PdfKit;
using DemaConsulting.PdfKit.Objects;

using var document = PdfDocument.Open("report.pdf");
var images = document.Pages[0].Resources.Get<PdfDictionary>("XObject", document);
foreach (var (name, value) in images ?? new PdfDictionary())
{
    if (document.Resolve(value) is not PdfStream image)
    {
        continue;
    }

    var result = image.Decode(document);
    if (result.IsComplete)
    {
        Console.WriteLine($"{name.Value}: {result.Data.Length} decoded bytes");
    }
    else
    {
        // For example "Im1: /DCTDecode data of 48213 bytes"
        Console.WriteLine($"{name.Value}: {result.RemainingFilters[0]} data of {result.Data.Length} bytes");
    }
}
```

Damaged compressed data is decoded as far as it goes, and the output of each filter is limited in size, so a
decompression bomb is reported as a `PdfFormatException` instead of exhausting memory. Every call decodes afresh.

## Encrypted Documents

A document encrypted with the Standard security handler opens with its user password or its owner password. Without
a password, `Open` tries the empty password, which opens the many documents that restrict only permissions:

```csharp
using var document = PdfDocument.Open("protected.pdf", "secret");
Console.WriteLine(document.IsEncrypted); // True
```

Revisions 2 to 6 are supported: RC4 with 40-bit to 128-bit keys, AES-128, and AES-256, including named crypt filters
and unencrypted metadata. Strings and streams are decrypted as they are loaded, so the rest of the API works as for
an unencrypted document. A wrong or missing password throws `PdfPasswordException`; other security handlers, such as
the public-key handlers, throw `PdfUnsupportedFeatureException`. PdfKit does not enforce the permissions in `/P`;
an application that must honor them can read them from the encryption dictionary,
`document.Trailer.Get<PdfDictionary>("Encrypt", document)`.

## Revisions and Repair

A PDF file is changed by appending incremental updates. `Revisions` lists the original file and each update, oldest
first, with the byte offset of its cross-reference section, the offset just past its `%%EOF` marker (`EndOffset`, or
-1 when there is none), and its trailer. Classic cross-reference tables, cross-reference streams, hybrid-reference
files, and object streams are all read:

```csharp
using var document = PdfDocument.Open("report.pdf");
foreach (var revision in document.Revisions)
{
    Console.WriteLine(revision); // revision 0 (xref at 1234, ends at 1500)
}
```

When the cross-reference data is missing or damaged, the document is repaired by scanning the file for its objects,
and `IsRepaired` is `true`. A repaired document has no revisions. An object whose cross-reference entry is wrong is
also found by scanning when it is loaded, so `IsRepaired` can change from `false` to `true` after `Open`.

## Handling Errors

All PDF errors derive from `PdfException`:

- `PdfFormatException`: the data is not a readable PDF document, or an object cannot be read. `Offset` is the byte
  position of the problem when it is known.
- `PdfPasswordException`: the document is encrypted and the password is wrong or missing.
- `PdfUnsupportedFeatureException`: the document uses a feature PdfKit does not support, such as public-key
  encryption, an unknown filter, or an image filter in `GetDecodedData`.

`Open` throws for problems found while opening the document. Because objects are loaded on demand, a problem in a
later object is thrown by the member that needs it, for example `Pages` for a damaged page tree or
`GetContentData()` for a damaged content stream. Damage is tolerated where the intent is clear: a page tree that
loops or repeats a page is read once through, and invalid attributes fall back to their inherited or default values.
Arguments are checked with the standard `ArgumentNullException` and `ArgumentException`, and file errors of the path
overload are the usual `IOException` and `UnauthorizedAccessException`.

Hostile files are reported as `PdfFormatException` rather than allowed to exhaust resources or time. The objects
parsed for one document are limited to roughly 0.8 to 0.9 GiB of memory, so a small compressed file cannot expand
into gigabytes of objects. That is room for about 300,000 typical objects, such as page and annotation dictionaries:
a 12,000-page document with ten links on every page uses about half of it. Decoded object streams are cached up to
512 MiB, keeping the most recently used ones, and the object stream decoding for one document is limited to 4 GiB
in total, so a file cannot make the reader decode the same large streams again and again. A document that needs more
than these limits allow fails with a `PdfFormatException` whose message names the library's resource limit; this
can happen to a very large valid document as well as to a hostile one. The limits are fixed in this release and cannot
be changed. Deeply nested structures and long chains of objects are cut off at fixed limits, and are also refused when
the stack of the calling thread runs low, so they never overflow the stack, whatever the thread's stack size. On a
thread with a very small stack (128 KB or less on 64-bit platforms), even ordinary nesting is refused, so read
documents on threads with at least 256 KB of stack.

## Disposal and Thread Safety

`Dispose` releases the file data and the cached objects. Afterwards every member of the document, and the content
methods of its pages, throw `ObjectDisposedException`; the page geometry, `PdfDocumentInfo`, and `PdfRevision`
values stay readable.

A `PdfDocument` is not thread-safe, because loading objects updates its caches. Use one instance per thread, or
synchronize all access to a shared instance. Several documents may read the same data concurrently, for example
several documents opened from the same `byte[]`. `PdfRectangle`, `PdfDocumentInfo`, `PdfRevision`, and `PdfDate`
are immutable and thread-safe; the dictionaries and arrays of the object model are not synchronized.

## API Reference

The XML documentation in the package gives the full contract of every member in IntelliSense. This section lists the
public API.

### PdfDocument

`public sealed class PdfDocument : IPdfObjectResolver, IDisposable`: a PDF document opened for reading.

- `static PdfDocument Open(string path, string? password = null)`: opens a file.
- `static PdfDocument Open(Stream stream, string? password = null)`: opens a readable stream from its current
  position; the stream is not closed.
- `static PdfDocument Open(byte[] data, string? password = null)` and
  `static PdfDocument Open(ReadOnlyMemory<byte> data, string? password = null)`: open file data without copying it.
- `Version HeaderVersion`: the version in the `%PDF-` header.
- `Version Version`: the effective version, the later of the header and catalog versions.
- `PdfDictionary Trailer`: the trailer of the newest revision.
- `PdfDictionary Catalog`: the document catalog.
- `PdfDocumentInfo Info`: the document information.
- `IReadOnlyList<PdfPage> Pages` and `int PageCount`: the pages in document order.
- `IReadOnlyList<PdfRevision> Revisions`: the revisions, oldest first; empty for a repaired document.
- `bool IsEncrypted`: whether the document is encrypted.
- `bool IsRepaired`: whether the cross-reference data was rebuilt or an object was found by scanning.
- `PdfObject GetObject(PdfObjectId id)`: loads an indirect object; `PdfNull.Instance` when it is free or missing.
- `PdfObject Resolve(PdfObject? value)` and `T? Resolve<T>(PdfObject? value)`: follow references to a direct object.
- `void Dispose()`: releases the file data and the cached objects.

### PdfPage

`public sealed class PdfPage`: one page with its effective attributes.

- `int Index`: the zero-based position of the page.
- `PdfObjectId? ObjectId`: the identifier of the page object, or `null` for a direct page dictionary.
- `PdfDictionary Dictionary`: the page dictionary as stored, without inherited entries.
- `PdfRectangle MediaBox` and `PdfRectangle CropBox`: the effective page boundaries.
- `int Rotation`: the effective clockwise rotation, 0, 90, 180, or 270.
- `PdfDictionary Resources`: the effective resource dictionary.
- `IReadOnlyList<PdfStream> GetContentStreams()`: the content streams in order.
- `byte[] GetContentData()`: the decoded content streams, joined.

### PdfRectangle

`public readonly record struct PdfRectangle`: a normalized rectangle in points.

- `PdfRectangle(double left, double bottom, double right, double top)`: creates a rectangle from two opposite
  corners; throws `ArgumentOutOfRangeException` for a coordinate that is not finite.
- `double Left`, `Bottom`, `Right`, `Top`, `Width`, and `Height`.

### PdfDocumentInfo and PdfDate

`public sealed class PdfDocumentInfo`: the document information dictionary.

- `string? Title`, `Author`, `Subject`, `Keywords`, `Creator`, and `Producer`: the decoded text entries.
- `DateTimeOffset? CreationDate` and `ModificationDate`: the parsed dates.
- `PdfDictionary Dictionary`: the underlying dictionary, for custom entries.

`public static class PdfDate`:

- `static bool TryParse(string? text, out DateTimeOffset value)`: parses a PDF date string.

### PdfRevision

`public sealed class PdfRevision`: the original file or one incremental update.

- `int Index`: 0 for the original file, 1 for the first update.
- `long CrossReferenceOffset`: the byte offset of the revision's cross-reference section.
- `bool IsCrossReferenceStream`: whether that section is a cross-reference stream.
- `long? HybridStreamOffset`: the offset of the `/XRefStm` stream of a hybrid-reference file, or `null`.
- `long EndOffset`: the offset just past the revision's `%%EOF` marker, or -1.
- `PdfDictionary Trailer`: the revision's trailer dictionary.

### Object Model

The `DemaConsulting.PdfKit.Objects` namespace holds the PDF object types:

- `PdfObject`: the abstract base of all object types.
- `PdfNull` (`Instance`), `PdfBoolean` (`Value`, `True`, `False`), `PdfInteger` (`long Value`), and `PdfReal`
  (`double Value`); `PdfNumber.ToDouble()` reads either number type.
- `PdfString`: `Bytes`, `Format` (literal or hexadecimal), and `ToText()`, which decodes a text string.
- `PdfName`: `Value` (the name without its slash), `Bytes`, and common names such as `PdfName.Type`.
- `PdfArray`: a list of objects, with `Get<T>(int index, IPdfObjectResolver? resolver)`.
- `PdfDictionary`: a map from names to objects in insertion order, with `Get(key)` for the stored value and
  `Get<T>(key, IPdfObjectResolver? resolver)` for a typed value that follows references. Keys may be given as
  `PdfName` or as text.
- `PdfStream`: `Dictionary`, `EncodedData`, `Decode(resolver)`, and `GetDecodedData(resolver)`.
- `PdfStreamDecodeResult`: `Data`, `IsComplete`, `RemainingFilters`, and `RemainingDecodeParms`.
- `PdfReference` (`Id`) and `PdfObjectId` (`Number`, `Generation`): indirect references and object identifiers.
- `IPdfObjectResolver`: `GetObject` and `Resolve`, implemented by `PdfDocument`.

### Exceptions

- `PdfException`: the base of all PDF errors.
- `PdfFormatException`: malformed input; `long? Offset` is the byte position when known.
- `PdfPasswordException`: a wrong or missing password.
- `PdfUnsupportedFeatureException`: a feature PdfKit does not support.

# Command-Line Tool

## Display Version

Display the tool version:

```bash
pdfkit --version
```

## Default Behavior

When invoked with no arguments, the tool displays the banner and copyright notice, then reports that the PDF
commands are not available yet and points to `--help`:

```bash
pdfkit
```

## Display Help

Display usage information:

```bash
pdfkit --help
```

The usage information ends with a pointer to the built-in help.

## Built-in Help

The `help` command prints help topics that explain each task with worked examples, for people and
for AI agents that have only the installed tool. List the topics, then print one with its examples:

```bash
pdfkit help
pdfkit help getting-started
```

Add `--search <words>` to find a topic, `--example <name>` to print one example of a topic, and
`--json` to get any help answer as JSON. `help` is a command, not an option: it must be the first
argument, and `--silent` and `--log` do not apply to it. It exits with code 0 on success, and with
code 2 after printing a hint for an unknown topic or a wrong help argument.

## Self-Validation

Self-validation produces a report demonstrating that the `pdfkit` tool is functioning
correctly. This is useful in regulated industries where tool validation evidence is required.

### Running Validation

To perform self-validation:

```bash
pdfkit --validate
```

To save validation results to a file:

```bash
pdfkit --validate --results results.trx
```

The `--result` option is an accepted alias for `--results`.

When a validation test fails, the tool exits with a non-zero exit code, so a CI step that runs the
validation fails with it.

The results file format is determined by the file extension: `.trx` for TRX (MSTest) format,
or `.xml` for JUnit format. The folder of the results file is created when it does not exist.

### Heading Depth

Use `--depth <#>` to control the heading level of the validation output (default: `1`).
This is useful when embedding the validation report into a larger markdown document:

```bash
# Embed validation at heading level 2
pdfkit --validate --depth 2
```

### Validation Report

The validation report contains the tool version, machine name, operating system version,
.NET runtime version, timestamp, and test results.

Example validation report:

```text
# DEMA Consulting PdfKit Tool

| Information         | Value                                              |
| :------------------ | :------------------------------------------------- |
| Tool Version        | 1.0.0                                              |
| Machine Name        | BUILD-SERVER                                       |
| OS Version          | Ubuntu 22.04.3 LTS                                 |
| DotNet Runtime      | .NET 10.0.0                                        |
| Time Stamp          | 2024-01-15 10:30:00 UTC                            |

✓ PdfKitTool_VersionDisplay - Passed
✓ PdfKitTool_HelpDisplay - Passed

Total Tests: 2
Passed: 2
Failed: 0
```

### Validation Tests

Each test proves specific functionality works correctly:

- **`PdfKitTool_VersionDisplay`** - `--version` outputs a valid version string.
- **`PdfKitTool_HelpDisplay`** - `--help` outputs usage and options information.

## Silent Mode

Suppress console output:

```bash
pdfkit --silent
```

## Logging

Write output to a log file:

```bash
pdfkit --log output.log
```

The folder of the log file is created when it does not exist, for example with
`--log artifacts/logs/tool.log`.

## Error Handling

Unrecognized arguments cause the tool to print an error message to standard error and exit
with a non-zero exit code. For example:

```text
Error: Unsupported argument '--unknown'
```

This behavior enables automated scripts and CI/CD pipelines to detect and surface
misconfiguration failures automatically. Argument errors are found before `--silent` and `--log`
take effect, so they are always printed and never logged. Errors found later, such as a results
file that cannot be written, follow `--silent` and `--log`: they are hidden from the console by
`--silent`, written to the log file by `--log`, and still give exit code 1.

## Command-Line Options

The following command-line options are supported:

| Option | Description |
| --- | --- |
| `-v`, `--version` | Display version information |
| `-?`, `-h`, `--help` | Display help message |
| `--silent` | Suppress console output |
| `--validate` | Run self-validation |
| `--results <file>`, `--result <file>` | Write validation results to file (TRX or JUnit format) |
| `--depth <#>` | Set heading depth for markdown output (default: 1) |
| `--log <file>` | Write output to log file |

# Examples

## Example 1: Page Summary

Print the version, the title, and the displayed size of every page:

```csharp
using DemaConsulting.PdfKit;

using var document = PdfDocument.Open("report.pdf");
Console.WriteLine($"{document.Info.Title ?? "Untitled"}: PDF {document.Version}, {document.PageCount} pages");
foreach (var page in document.Pages)
{
    var box = page.CropBox;
    var landscape = page.Rotation % 180 == 0 ? box.Width > box.Height : box.Height > box.Width;
    Console.WriteLine($"  page {page.Index + 1}: {(landscape ? "landscape" : "portrait")}");
}

// Quarterly Report: PDF 1.7, 2 pages
//   page 1: portrait
//   page 2: landscape
```

## Example 2: Encrypted Document

Ask for a password only when the empty password does not open the document:

```csharp
using DemaConsulting.PdfKit;

static PdfDocument OpenWithPrompt(string path)
{
    try
    {
        return PdfDocument.Open(path);
    }
    catch (PdfPasswordException)
    {
        Console.Write("Password: ");
        return PdfDocument.Open(path, Console.ReadLine());
    }
}

using var document = OpenWithPrompt("protected.pdf");
Console.WriteLine($"Encrypted: {document.IsEncrypted}, pages: {document.PageCount}");
```

## Example 3: Saving JPEG Images

Write the JPEG images of every page to files. PdfKit stops decoding before `DCTDecode`, so the data it returns is
the JPEG file:

```csharp
using DemaConsulting.PdfKit;
using DemaConsulting.PdfKit.Objects;

using var document = PdfDocument.Open("report.pdf");
foreach (var page in document.Pages)
{
    var xObjects = page.Resources.Get<PdfDictionary>("XObject", document) ?? new PdfDictionary();
    foreach (var (name, value) in xObjects)
    {
        if (document.Resolve(value) is not PdfStream image ||
            image.Dictionary.Get<PdfName>("Subtype", document)?.Value != "Image")
        {
            continue;
        }

        var result = image.Decode(document);
        if (result.RemainingFilters.Count == 1 && result.RemainingFilters[0].Value == "DCTDecode")
        {
            File.WriteAllBytes($"page{page.Index + 1}-{name.Value}.jpg", result.Data.ToArray());
        }
    }
}
```

## Example 4: Error Handling

Report why a file cannot be read:

```csharp
using DemaConsulting.PdfKit;

try
{
    using var document = PdfDocument.Open("input.pdf");
    Console.WriteLine($"{document.PageCount} pages{(document.IsRepaired ? " (repaired)" : "")}");
}
catch (PdfPasswordException)
{
    Console.WriteLine("The document needs a password.");
}
catch (PdfUnsupportedFeatureException ex)
{
    Console.WriteLine($"Not supported: {ex.Message}");
}
catch (PdfFormatException ex)
{
    Console.WriteLine($"Not a readable PDF file (offset {ex.Offset?.ToString() ?? "unknown"}): {ex.Message}");
}
catch (IOException ex)
{
    Console.WriteLine($"Cannot read the file: {ex.Message}");
}
```

## Example 5: Tool Self-Validation in CI

```bash
pdfkit --validate --results validation-results.trx
```

## Example 6: Silent Mode with Logging

```bash
pdfkit --silent --log tool-output.log
```

# References

- [REF-1] Continuous Compliance Methodology (<https://github.com/demaconsulting/ContinuousCompliance>)
