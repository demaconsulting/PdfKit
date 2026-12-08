# Introduction

The following diagram shows how an application uses the `DemaConsulting.PdfKit.Core` library and how a user or CI
pipeline runs the `pdfkit` tool. Capabilities drawn dashed are planned and not yet available.

![PdfKit architecture: an application calls the DemaConsulting.PdfKit.Core library, which reads PDF files (pages, document information, objects, and streams, with repair and decryption), writes PDF files (creating documents, editing pages, merging, saving, and incremental updates), and is built on the .NET Base Class Library; content building, text, and signing are drawn dashed as planned. A user or CI pipeline runs the pdfkit tool (Program, Cli, SelfTest, and Utilities, using the HelpCards and TestResults libraries), which bundles the library and outputs help, usage, and TRX or JUnit validation results; PDF and text output is planned](architecture.svg)

## Purpose

This document is the user guide for PdfKit, a foundational .NET library for reading, building, modifying, extracting
content from, and digitally signing PDF files without relying on heavy layout engines or restrictive licenses, and for
its companion `pdfkit` dotnet tool for command-line PDF manipulation.

## Status

Today the packages provide:

- `DemaConsulting.PdfKit.Core`: the library package, which reads, creates, edits, merges, and saves PDF documents.
  - **Reading**: it opens a file from a path, a stream, or memory, decrypts documents protected by the Standard
    security handler, repairs damaged files, and presents the version, pages (geometry, resources, and decoded
    content), document information, revisions, and every object of the file.
  - **Writing**: it creates new documents, inserts, removes, and moves pages, sets their geometry and raw content,
    imports pages from other documents, edits any object, and saves the result as a complete new file or as an
    incremental update appended to the original file.
- `DemaConsulting.PdfKit.Tool`: the `pdfkit` command with the standard options, built-in help, and self-validation.

Content building with fonts and images, TrueType font embedding, text extraction, tagged PDF and layout, digital
signing, and the PDF commands of the tool are planned and are not available yet. Until content building arrives,
page content is written as raw content-stream operators (see *Writing Page Content*).

## Scope

This user guide covers:

- Installation of the library and the tool
- Reading PDF documents with the library
- Creating, editing, merging, and saving PDF documents with the library, including incremental updates
- The API reference of the library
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

The library reads, creates, edits, and saves PDF documents. Its consumer-facing types (`PdfDocument`, `PdfPage`,
`PdfRectangle`, `PdfPageSize`, `PdfDocumentInfo`, `PdfDate`, `PdfRevision`, `PdfSaveOptions`, `PdfSaveResult`, and the
exceptions) are in the `DemaConsulting.PdfKit` namespace, and the PDF object model (`PdfDictionary`, `PdfStream`, and
the other object types) is in `DemaConsulting.PdfKit.Objects`. The first sections below read documents; *Creating a
Document* and the sections after it write them.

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
a string, or is not a valid date reads as `null`. The properties can also be set (see *Creating a Document*):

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

The objects the document returns are its own cached instances. Arrays and dictionaries are mutable, and changing
them edits the document: a save writes the changed objects (see *Editing Objects*).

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

## Creating a Document

`PdfDocument.Create` starts a new, empty document: PDF version 1.7, a catalog, and a page tree without pages. Add
pages with `AddPage`, which takes the page's media box in points; `PdfPageSize` has the common sizes, and any other
size is a `PdfRectangle`:

```csharp
using DemaConsulting.PdfKit;

using var document = PdfDocument.Create();
document.Version = new Version(2, 0);
document.Info.Title = "Inspection Report";
document.Info.Author = "Quality Team";
document.Info.CreationDate = DateTimeOffset.Now;

document.AddPage(PdfPageSize.A4);                    // 595.28 x 841.89 points, portrait
document.AddPage(new PdfRectangle(0, 0, 792, 612));  // US Letter, landscape
Console.WriteLine(document.PageCount);               // 2

document.Save("inspection.pdf");
```

`PdfPageSize` provides `Letter` (612 x 792), `Legal` (612 x 1008), `A3` (841.89 x 1190.55), `A4` (595.28 x 841.89),
and `A5` (419.53 x 595.28), all portrait; a landscape page swaps the width and height, or keeps them and sets
`Rotation` to 90 (see *Editing Pages*). A new page has its own media box, an empty resource dictionary, and no content;
add content with `SetContent` (see *Writing Page Content*).

`Version` can be set to 1.0 to 1.7 or 2.0; other values throw `ArgumentOutOfRangeException`. A full save writes the
version in the file header. For an opened document, a version later than `HeaderVersion` is also written to the
catalog's `/Version` entry, so that an incremental update, which cannot change the header, raises the version too.
PdfKit does not check that the document's features fit the version, so choose one that covers them.

The properties of `Info` can be set on any document. Text is written in PDFDocEncoding when every character fits and
as UTF-16 otherwise; dates are written in the PDF date format, to whole seconds, with their offset. Setting `null`
removes the entry. A document without document information gets a new information dictionary on the first change,
so merely reading `Info` never changes a document. Some files hold the dictionary directly in the trailer instead of
as an object; the first change then makes it an object, with its existing entries, so that full saves and incremental
updates both keep them and the change. Nothing is stamped automatically: set `Producer` and `ModificationDate`
yourself when you want them. Custom entries can be added to `Info.Dictionary`; like a property set, the first change
made there adds the dictionary to the document, while reading it or a change that changes nothing (such as removing an
absent entry) does not. After the document is disposed, setting a property of an `Info` obtained earlier throws
`ObjectDisposedException`.
`PdfDate.Format` writes a date in the PDF format for use elsewhere, for example `D:20240131154500+01'00'`.

A created document has no original file, so it can only be saved in full (see *Saving*).

## Editing Pages

`InsertPage` adds a blank page at a given position, `RemovePage` removes a page, and `MovePage` moves a page so that
it ends up at the given position. Positions are zero-based, and the page tree's counts are kept up to date:

```csharp
using DemaConsulting.PdfKit;

using var document = PdfDocument.Open("report.pdf"); // pages A, B, C
document.InsertPage(0, PdfPageSize.Letter);          // new, A, B, C
document.MovePage(3, 1);                             // new, C, A, B
document.RemovePage(2);                              // new, C, B

// Re-read the pages after a structural edit
var page = document.Pages[1];
page.Rotation = 90;
page.CropBox = new PdfRectangle(36, 36, 576, 756);
document.Save("edited.pdf");
```

`PdfPage` instances obtained before an insertion, removal, move, or import describe the old page list: read `Pages`
again afterwards. The pages that `AddPage`, `InsertPage`, and `ImportPages` return are current. Other things to know:

- A moved page keeps its appearance: when it changes page tree node, the resources, media box, crop box, and rotation
  it inherited become entries of its own.
- A removed page leaves the page tree, and page tree nodes left without pages are removed with it. The page object
  stays in the document until a full save leaves it out, and links or bookmarks of other pages that point to it are
  not changed.
- Editing needs page tree nodes that are indirect objects, as ISO 32000-2 requires; a file whose receiving node is a
  direct dictionary throws `PdfUnsupportedFeatureException`. Indexes outside the page list throw
  `ArgumentOutOfRangeException`.

The geometry of a page is settable. Setting `MediaBox`, `CropBox`, or `Rotation` writes the page's own entry, which
then takes precedence over an inherited value. `CropBox` keeps reporting the crop box limited to the media box, as when
reading. `Rotation` must be a multiple of 90, otherwise `ArgumentOutOfRangeException` is thrown, and it is normalized
into 0 to 270, so -90 becomes 270.

## Writing Page Content

`SetContent` replaces a page's content, and `AppendContent` adds content after the existing content. Both take the
raw bytes of a content stream: page-description operators as defined by ISO 32000-2, which PdfKit stores without
checking them. Content building with fonts, text layout, and images is planned; until then the caller writes the
operators and adds the resources they use to the page's `Resources`:

```csharp
using DemaConsulting.PdfKit;
using DemaConsulting.PdfKit.Objects;

using var document = PdfDocument.Create();
var page = document.AddPage(PdfPageSize.Letter);

// A standard Type 1 font, added as an indirect object and named F1 in the page's resources
var font = document.AddObject(new PdfDictionary
{
    ["Type"] = new PdfName("Font"),
    ["Subtype"] = new PdfName("Type1"),
    ["BaseFont"] = new PdfName("Helvetica"),
});
page.Resources["Font"] = new PdfDictionary { ["F1"] = font };

page.SetContent("BT /F1 24 Tf 72 700 Td (Hello, PDF) Tj ET"u8);
page.AppendContent("q 0 0 1 RG 2 w 72 690 m 540 690 l S Q"u8);
document.Save("hello.pdf");
```

Each call stores the bytes unfiltered in a new stream object; a save compresses them unless
`PdfSaveOptions.CompressStreams` is turned off. The streams a page used before `SetContent` stay in the document until
a full save leaves them out. `Resources` is the page's own resource dictionary when the page defines one, which every
new, imported, or moved page does; for a page that inherits its resources, changing `Resources` changes them for every
page that inherits them.

Appended content runs in the graphics state the existing content leaves behind, for example a changed transformation
or color. PdfKit does not add `q` and `Q` operators to isolate the parts: the caller does, for example by rebuilding the
content with the existing content enclosed in `q` and `Q`:

```csharp
// F1 must be a font in the page's resources
var page = document.Pages[0];
var stamp = "BT /F1 10 Tf 72 36 Td (Approved) Tj ET"u8;
page.SetContent([.. "q\n"u8, .. page.GetContentData(), .. "\nQ\n"u8, .. stamp]);
```

`SetContent` and `AppendContent` throw `InvalidOperationException` for a page that does not belong to a document.

## Editing Objects

Every object of the document can be edited. Changes made in place to the dictionaries and arrays the document returns
need no further call: a save finds them. New objects and replacements go through the document:

- `AddObject` adds a new indirect object, with the next free object number, and returns a reference to it. Store the
  reference somewhere in the document: a full save writes only the objects reachable from the catalog and the document
  information.
- `SetObject` defines or replaces the indirect object with a given number, for example to replace a stream. Setting
  `PdfNull.Instance` effectively deletes the object.

Streams must be indirect objects. Stream data cannot be changed, so a new stream is created with `PdfStream.Create`,
which takes the decoded data, the filters to encode it with (`FlateDecode`, `ASCIIHexDecode`, or `ASCII85Decode`), and
an optional dictionary; then it is added with `AddObject` and referenced. A stream stored directly in a dictionary or
array cannot be written, and the save throws `InvalidOperationException`. `PdfString.FromText` makes a text string,
in PDFDocEncoding when possible and UTF-16 otherwise:

```csharp
using DemaConsulting.PdfKit;
using DemaConsulting.PdfKit.Objects;

using var document = PdfDocument.Open("report.pdf");

// Edit a loaded object in place
document.Catalog["Lang"] = PdfString.FromText("en-US");

// Add a stream: create it, add it as an indirect object, and refer to it
var metadata = PdfStream.Create(File.ReadAllBytes("metadata.xmp"), dictionary: new PdfDictionary
{
    ["Type"] = new PdfName("Metadata"),
    ["Subtype"] = new PdfName("XML"),
});
document.Catalog["Metadata"] = document.AddObject(metadata);

document.Save("report-tagged.pdf");
```

## Merging Documents

`AppendDocument` copies every page of another document to the end of this one, and `ImportPages` copies chosen pages,
at the end or at a given position. Each page is copied with everything it uses (content, resources, fonts, images, and
annotations), renumbered into this document:

```csharp
using DemaConsulting.PdfKit;

using var merged = PdfDocument.Create();
using (var cover = PdfDocument.Open("cover.pdf"))
using (var report = PdfDocument.Open("report.pdf"))
{
    merged.AppendDocument(report);           // every page of the report
    merged.ImportPages(cover, [0], 0);       // the first page of the cover, inserted first
    merged.ImportPages(report, [0]);         // the report's first page again, at the end
}

merged.Save("merged.pdf");
```

The copy follows these rules:

- **Shared objects are copied once.** A font or image used by several imported pages is copied once, also across
  calls that import from the same source document instance. Annotations belong to one page, so they are copied for
  every import of their page.
- **Pages become self-contained.** The attributes a page inherits in the source (resources, media box, crop box, and
  rotation) become entries of its own copy.
- **Links stay inside the copy.** A link annotation whose destination is a page that was not imported is removed,
  and other references to such pages become null. Named destinations are kept as they are, so they work only when this
  document defines the same names.
- **Document-level structures are not merged.** The source's page tree, structure tree (tagged PDF), bookmarks
  (outlines), interactive form fields, and article threads are not copied, and the page entries that refer to them
  are dropped.
- **The source is not changed.** It is only read, and it may be disposed after the import. An encrypted source is
  allowed; the copies are not encrypted, and their streams name no crypt filter, so the saved document is valid for
  every PDF reader.

A source index outside the source's pages throws `ArgumentOutOfRangeException` before anything is copied, and a page
may be listed more than once. Importing from the document itself throws `ArgumentException`: use `MovePage` instead.

## Saving

`Save` writes the document to a `Stream` or a file, and `ToArray` returns it as a byte array. The document in memory
is not changed by saving. `Save(string path)` writes to memory first and then to the file, so a failed save leaves an
existing file untouched, and the file the document was opened from can be overwritten. `Save(Stream)` does not need
a seekable stream and leaves it open. A seekable stream must be at its start (position 0), otherwise `Save` throws
`ArgumentException` before writing anything, because the offsets the file records, and those `PdfSaveResult` reports,
count from the first byte written; a non-seekable stream is written as it is, and the offsets count from the first
byte written to it.

By default a save is a full save: a complete new file with the objects reachable from the catalog and the document
information, renumbered from 1 without gaps, so removed pages and replaced streams are left out. The header carries
`Version`. A full save also repairs a damaged document, and the output is the same for the same document on the same
.NET runtime. The first part of the file identifier `/ID` is kept when the document has one, and the second part is
new. `PdfSaveOptions` selects the form of the output:

- `Mode`: `PdfSaveMode.Full` (the default) writes a complete new file; `PdfSaveMode.Incremental` appends an update
  (see *Incremental Updates*).
- `CrossReferenceFormat`: `PdfCrossReferenceFormat.Table` (the default) writes a classic cross-reference table, which
  every PDF reader understands; `PdfCrossReferenceFormat.Stream` writes a smaller cross-reference stream and raises the
  header version to at least 1.5.
- `UseObjectStreams`: packs the objects other than streams into compressed object streams; `false` by default, and
  needs the `Stream` format.
- `CompressStreams`: Flate-compresses the streams that have no filter, except XMP metadata, which stays readable;
  `true` by default. Streams that already have a filter are never re-encoded, and the document in memory is not
  changed.
- `RemoveEncryption`: writes a decrypted copy of an encrypted document; `false` by default, and saving an encrypted
  document is then refused. The copy has no encryption at all: streams that named a crypt filter are written without
  it. No saved file, full or incremental, ever names a crypt filter.
- `TrackedObjects`: values whose written positions the result reports (see *Incremental Updates*); empty by default.

```csharp
using DemaConsulting.PdfKit;

using var document = PdfDocument.Open("report.pdf");

// The defaults: a classic cross-reference table and compressed streams, readable by every PDF reader
document.Save("report-copy.pdf");

// The compact form: a cross-reference stream and object streams
var compact = new PdfSaveOptions
{
    CrossReferenceFormat = PdfCrossReferenceFormat.Stream,
    UseObjectStreams = true,
};
var result = document.Save("report-compact.pdf", compact);
Console.WriteLine($"{result.Length} bytes");

// A decrypted copy of an encrypted document
using var secret = PdfDocument.Open("protected.pdf", "owner-password");
File.WriteAllBytes("unprotected.pdf", secret.ToArray(new PdfSaveOptions { RemoveEncryption = true }));
```

The `Stream` format needs PDF 1.5, so the header version is raised for it. Invalid combinations of options throw
`ArgumentException` before anything is written: object streams with a `Table`, or `CrossReferenceFormat`,
`UseObjectStreams`, or `RemoveEncryption` changed for an incremental save. Writing encryption is not supported, so an
encrypted document is saved in full only as a decrypted copy, and only when `RemoveEncryption` asks for it; otherwise
the save throws `PdfUnsupportedFeatureException`.

## Incremental Updates

An incremental update (`Mode = PdfSaveMode.Incremental`) writes the original file bytes unchanged, followed by the new
and changed objects with their original numbers and a new cross-reference section. Because the original bytes stay
intact, existing digital signatures remain valid. The new section is of the same kind as the newest section of the
original (a table for a hybrid-reference file), and object streams are never used in an update:

```csharp
using DemaConsulting.PdfKit;

using var document = PdfDocument.Open("contract.pdf");
document.Info.Subject = "Reviewed";

using var output = new MemoryStream();
var result = document.Save(output, new PdfSaveOptions { Mode = PdfSaveMode.Incremental });
Console.WriteLine($"{result.StartOffset} original bytes kept, new revision: {result.HasNewRevision}");

// Opened again, the output has one more revision than the original
using var updated = PdfDocument.Open(output.ToArray());
Console.WriteLine($"{updated.Revisions.Count} revisions");
```

An incremental update has these rules:

- **Refusals.** It needs the original file and trustworthy cross-reference data. A created document and a repaired
  document (`IsRepaired`, which can also become `true` while objects load) throw `InvalidOperationException`: save
  them in full. An encrypted document throws `PdfUnsupportedFeatureException`, because writing encryption is not
  supported. A file that already uses the largest object number (`int.MaxValue`, 2,147,483,647) leaves no number for
  new objects: `AddObject` and an update that would need an object number or a `/Size` past it throw
  `InvalidOperationException`; save such a document in full, which renumbers the objects.
- **No changes, no update.** When nothing changed, the output is the original file unchanged and
  `HasNewRevision` is `false`. Changes to the trailer alone, without a changed object, are not written.
- **One update per opened document.** Saving does not turn the document in memory into the saved file. A second
  incremental save of the same instance writes another update of the original file, holding every change since it was
  opened. To add update after update, open the saved output and edit that.
- **Objects stay in place.** Removed pages and replaced objects remain in the earlier revisions of the file.

`PdfSaveResult` reports what was written, for any save. Its offsets count from the first byte the save wrote, so for
an incremental update to an empty stream or a file they are positions in the complete updated file:

- `Length`: the bytes written, including the original bytes of an update.
- `StartOffset`: the first new byte, which is the original file length for an update and 0 for a full save.
- `CrossReferenceOffset`: the new cross-reference section, or 0 when no revision was written.
- `ObjectOffsets`: the offset of every object written directly, by its written identity.
- `ObjectIds`: the written identity of every written object, by its identity in memory; for an update the two are
  equal.
- `GetPositions(value)`: the byte ranges at which a value listed in `PdfSaveOptions.TrackedObjects` was written.

Tracked positions let a caller reserve a placeholder of fixed length, save, and then overwrite it with a value of the
same length without breaking the file. Digital signatures, which are planned, work this way. Track distinct
instances, compared by reference, rather than shared values such as `PdfNull.Instance`:

```csharp
using System.Security.Cryptography;
using System.Text;
using DemaConsulting.PdfKit;
using DemaConsulting.PdfKit.Objects;

using var document = PdfDocument.Open("contract.pdf");

// A placeholder of fixed length: 16 zero bytes, written as 32 hexadecimal digits between < and >
var placeholder = new PdfString(new byte[16], PdfStringFormat.Hexadecimal);
document.Catalog["Fingerprint"] = document.AddObject(new PdfDictionary { ["Value"] = placeholder });

using var output = new MemoryStream();
var result = document.Save(output, new PdfSaveOptions
{
    Mode = PdfSaveMode.Incremental,
    TrackedObjects = [placeholder],
});

// Overwrite the placeholder with a hash of every byte before it; the length stays the same
var bytes = output.ToArray();
var range = result.GetPositions(placeholder)[0];
var hash = SHA256.HashData(bytes.AsSpan(0, (int)range.Offset))[..16];
Encoding.ASCII.GetBytes($"<{Convert.ToHexString(hash)}>").CopyTo(bytes, range.Offset);
File.WriteAllBytes("contract-fingerprinted.pdf", bytes);
```

## Handling Errors

All PDF errors derive from `PdfException`:

- `PdfFormatException`: the data is not a readable PDF document, or an object cannot be read. `Offset` is the byte
  position of the problem when it is known.
- `PdfPasswordException`: the document is encrypted and the password is wrong or missing.
- `PdfUnsupportedFeatureException`: the document uses a feature PdfKit does not support, such as public-key
  encryption, an unknown filter, or an image filter in `GetDecodedData`, or an operation needs something PdfKit does
  not support, such as writing encryption or editing a page tree with direct nodes.

`Open` throws for problems found while opening the document. Because objects are loaded on demand, a problem in a
later object is thrown by the member that needs it, for example `Pages` for a damaged page tree or
`GetContentData()` for a damaged content stream. Damage is tolerated where the intent is clear: a page tree that
loops or repeats a page is read once through, and invalid attributes fall back to their inherited or default values.
Arguments are checked with the standard `ArgumentNullException`, `ArgumentException`, and
`ArgumentOutOfRangeException` (for example a page index outside the page list, a rotation that is not a multiple of
90, or a version that PDF does not define), and file errors of the path overloads are the usual `IOException` and
`UnauthorizedAccessException`.

Saving throws `InvalidOperationException` when an incremental update is not possible (a created or repaired document, or
an update that would need an object number past `int.MaxValue`) or when an object cannot be written: a cycle of direct
values, nesting deeper than 64 levels, a name holding a NUL byte, or a stream stored as a direct value. A save writes
every reachable object, so an object that cannot be read from the original file makes it throw `PdfFormatException`
rather than silently leave the object out.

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

`Dispose` releases the file data and the cached objects. Afterwards every member of the document, the content
methods of its pages, and the property setters of its `PdfDocumentInfo` throw `ObjectDisposedException`; the page
geometry, the `PdfDocumentInfo` values, and `PdfRevision` values stay readable. Dispose of a source document only
after importing from it; the imported pages do not need it.

A `PdfDocument` is not thread-safe, because loading objects updates its caches and editing changes it. Use one
instance per thread, or synchronize all access to a shared instance; its `PdfPage` and `PdfDocumentInfo` instances
belong to it in the same way. Several documents may read the same data concurrently, for example several documents
opened from the same `byte[]`. `PdfRectangle`, `PdfPageSize`, `PdfRevision`, `PdfDate`, `PdfSaveResult`, and
`PdfSaveOptions` (as long as its tracked collection is not changed) are immutable and thread-safe; the dictionaries
and arrays of the object model are not synchronized.

## API Reference

The XML documentation in the package gives the full contract of every member in IntelliSense. This section lists the
public API.

### PdfDocument

`public sealed class PdfDocument : IPdfObjectResolver, IDisposable`: a PDF document opened from a file or created
new.

- `static PdfDocument Create()`: creates an empty document, version 1.7, without pages.
- `static PdfDocument Open(string path, string? password = null)`: opens a file.
- `static PdfDocument Open(Stream stream, string? password = null)`: opens a readable stream from its current
  position; the stream is not closed.
- `static PdfDocument Open(byte[] data, string? password = null)` and
  `static PdfDocument Open(ReadOnlyMemory<byte> data, string? password = null)`: open file data without copying it.
- `Version HeaderVersion`: the version in the `%PDF-` header; for a created document, the version a save writes.
- `Version Version { get; set; }`: the effective version, the later of the header and catalog versions; settable to
  1.0 to 1.7 or 2.0.
- `PdfDictionary Trailer`: the trailer of the newest revision.
- `PdfDictionary Catalog`: the document catalog.
- `PdfDocumentInfo Info`: the document information.
- `IReadOnlyList<PdfPage> Pages` and `int PageCount`: the pages in document order.
- `IReadOnlyList<PdfRevision> Revisions`: the revisions, oldest first; empty for a repaired or created document.
- `bool IsEncrypted`: whether the document is encrypted.
- `bool IsRepaired`: whether the cross-reference data was rebuilt or an object was found by scanning.
- `PdfObject GetObject(PdfObjectId id)`: loads an indirect object; `PdfNull.Instance` when it is free or missing.
- `PdfObject Resolve(PdfObject? value)` and `T? Resolve<T>(PdfObject? value)`: follow references to a direct object.
- `PdfReference AddObject(PdfObject value)`: adds a new indirect object and returns a reference to it.
- `void SetObject(PdfObjectId id, PdfObject value)`: defines or replaces an indirect object.
- `PdfPage AddPage(PdfRectangle mediaBox)` and `PdfPage InsertPage(int index, PdfRectangle mediaBox)`: add a blank
  page at the end or at a position.
- `void RemovePage(int index)`: removes a page.
- `void MovePage(int fromIndex, int toIndex)`: moves a page so that it ends up at `toIndex`.
- `IReadOnlyList<PdfPage> ImportPages(PdfDocument source, IEnumerable<int> sourcePageIndexes)` and
  `ImportPages(PdfDocument source, IEnumerable<int> sourcePageIndexes, int insertIndex)`: copy pages of another
  document to the end or to a position.
- `IReadOnlyList<PdfPage> AppendDocument(PdfDocument source)`: copies every page of another document to the end.
- `PdfSaveResult Save(Stream output, PdfSaveOptions? options = null)` and
  `PdfSaveResult Save(string path, PdfSaveOptions? options = null)`: save to a stream or a file.
- `byte[] ToArray(PdfSaveOptions? options = null)`: saves to a new byte array.
- `void Dispose()`: releases the file data and the cached objects.

### PdfPage

`public sealed class PdfPage`: one page with its effective attributes.

- `int Index`: the zero-based position of the page.
- `PdfObjectId? ObjectId`: the identifier of the page object, or `null` for a direct page dictionary.
- `PdfDictionary Dictionary`: the page dictionary as stored, without inherited entries.
- `PdfRectangle MediaBox { get; set; }` and `PdfRectangle CropBox { get; set; }`: the effective page boundaries;
  setting writes the page's own entry.
- `int Rotation { get; set; }`: the effective clockwise rotation, 0, 90, 180, or 270; settable to any multiple of 90.
- `PdfDictionary Resources`: the effective resource dictionary.
- `IReadOnlyList<PdfStream> GetContentStreams()`: the content streams in order.
- `byte[] GetContentData()`: the decoded content streams, joined.
- `void SetContent(ReadOnlySpan<byte> content)`: replaces the content with raw content-stream bytes.
- `void AppendContent(ReadOnlySpan<byte> content)`: adds raw content-stream bytes after the existing content.

### PdfRectangle and PdfPageSize

`public readonly record struct PdfRectangle`: a normalized rectangle in points.

- `PdfRectangle(double left, double bottom, double right, double top)`: creates a rectangle from two opposite
  corners; throws `ArgumentOutOfRangeException` for a coordinate that is not finite.
- `double Left`, `Bottom`, `Right`, `Top`, `Width`, and `Height`.

`public static class PdfPageSize`: common page sizes as media boxes at the origin, in portrait orientation.

- `PdfRectangle Letter`, `Legal`, `A3`, `A4`, and `A5`.

### PdfDocumentInfo and PdfDate

`public sealed class PdfDocumentInfo`: the document information dictionary.

- `string? Title`, `Author`, `Subject`, `Keywords`, `Creator`, and `Producer { get; set; }`: the decoded text
  entries; `null` removes an entry.
- `DateTimeOffset? CreationDate` and `ModificationDate { get; set; }`: the parsed dates; `null` removes an entry.
- `PdfDictionary Dictionary`: the underlying dictionary, for custom entries.

`public static class PdfDate`:

- `static bool TryParse(string? text, out DateTimeOffset value)`: parses a PDF date string.
- `static string Format(DateTimeOffset value)`: formats a date as a PDF date string.

### PdfRevision

`public sealed class PdfRevision`: the original file or one incremental update.

- `int Index`: 0 for the original file, 1 for the first update.
- `long CrossReferenceOffset`: the byte offset of the revision's cross-reference section.
- `bool IsCrossReferenceStream`: whether that section is a cross-reference stream.
- `long? HybridStreamOffset`: the offset of the `/XRefStm` stream of a hybrid-reference file, or `null`.
- `long EndOffset`: the offset just past the revision's `%%EOF` marker, or -1.
- `PdfDictionary Trailer`: the revision's trailer dictionary.

### PdfSaveOptions and PdfSaveResult

`public sealed class PdfSaveOptions`: the choices that control a save; set with object initializers.

- `PdfSaveMode Mode`: `Full` (default) or `Incremental`.
- `PdfCrossReferenceFormat CrossReferenceFormat`: `Table` (default) or `Stream`; full saves only.
- `bool UseObjectStreams`: packs objects into object streams; needs `Stream`; full saves only.
- `bool CompressStreams`: Flate-compresses unfiltered streams; `true` by default.
- `bool RemoveEncryption`: allows a decrypted copy of an encrypted document; full saves only.
- `IReadOnlyCollection<PdfObject> TrackedObjects`: values whose written positions are reported.

`public sealed class PdfSaveResult`: what a save wrote.

- `long Length`, `long StartOffset`, and `long CrossReferenceOffset`: the size of the output, its first new byte, and
  its new cross-reference section.
- `bool HasNewRevision`: whether a revision was written; `false` for an incremental save without changes.
- `IReadOnlyDictionary<PdfObjectId, long> ObjectOffsets`: the offset of each object written directly.
- `IReadOnlyDictionary<PdfObjectId, PdfObjectId> ObjectIds`: the written identity of each in-memory object.
- `IReadOnlyList<PdfByteRange> GetPositions(PdfObject trackedObject)`: where a tracked value was written.

`public readonly record struct PdfByteRange(long Offset, long Length)`: a range of bytes in the output.

### Object Model

The `DemaConsulting.PdfKit.Objects` namespace holds the PDF object types:

- `PdfObject`: the abstract base of all object types.
- `PdfNull` (`Instance`), `PdfBoolean` (`Value`, `True`, `False`), `PdfInteger` (`long Value`), and `PdfReal`
  (`double Value`); `PdfNumber.ToDouble()` reads either number type.
- `PdfString`: `Bytes`, `Format` (literal or hexadecimal), and `ToText()`, which decodes a text string;
  `PdfString(ReadOnlyMemory<byte> bytes, PdfStringFormat format)` and `static PdfString FromText(string text)` create
  one.
- `PdfName`: `Value` (the name without its slash), `Bytes`, `PdfName(string value)`, and common names such as
  `PdfName.Type`.
- `PdfArray`: a list of objects, with `Get<T>(int index, IPdfObjectResolver? resolver)`.
- `PdfDictionary`: a map from names to objects in insertion order, with `Get(key)` for the stored value and
  `Get<T>(key, IPdfObjectResolver? resolver)` for a typed value that follows references. Keys may be given as
  `PdfName` or as text.
- `PdfStream`: `Dictionary`, `EncodedData`, `Decode(resolver)`, and `GetDecodedData(resolver)`;
  `static PdfStream Create(data, filters, dictionary)` creates one from decoded data, encoding it with `FlateDecode`,
  `ASCIIHexDecode`, or `ASCII85Decode` when filters are given.
- `PdfStreamDecodeResult`: `Data`, `IsComplete`, `RemainingFilters`, and `RemainingDecodeParms`.
- `PdfReference` (`Id`) and `PdfObjectId` (`Number`, `Generation`): indirect references and object identifiers.
- `IPdfObjectResolver`: `GetObject` and `Resolve`, implemented by `PdfDocument`.

New values are created with constructors, for example `new PdfInteger(5)`, `new PdfReal(0.5)`, `new PdfArray(items)`,
`new PdfDictionary()`, and `new PdfReference(12, 0)`; arrays and dictionaries are mutable, and every change to one that
belongs to a document is saved with it.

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

## Example 5: Creating a Report

Create a three-page report with a heading and a page number on every page, using a standard font:

```csharp
using System.Text;
using DemaConsulting.PdfKit;
using DemaConsulting.PdfKit.Objects;

using var document = PdfDocument.Create();
document.Info.Title = "Weekly Status";
document.Info.Creator = "Status Reporter";
var font = document.AddObject(new PdfDictionary
{
    ["Type"] = new PdfName("Font"),
    ["Subtype"] = new PdfName("Type1"),
    ["BaseFont"] = new PdfName("Helvetica"),
});

string[] headings = ["Summary", "Progress", "Risks"];
for (var index = 0; index < headings.Length; index++)
{
    var page = document.AddPage(PdfPageSize.Letter);
    page.Resources["Font"] = new PdfDictionary { ["F1"] = font };
    var content = $"""
        BT /F1 20 Tf 72 720 Td ({headings[index]}) Tj ET
        BT /F1 10 Tf 288 36 Td (Page {index + 1} of {headings.Length}) Tj ET
        """;
    page.SetContent(Encoding.ASCII.GetBytes(content));
}

document.Save("weekly-status.pdf");
```

Text in a content stream is a PDF string: escape `\`, `(`, and `)` with a backslash, and keep to the characters of the
font's encoding.

## Example 6: Merging PDF Files

Merge the files named on the command line into one, keeping their order:

```csharp
using DemaConsulting.PdfKit;

using var merged = PdfDocument.Create();
foreach (var path in args[1..])
{
    using var source = PdfDocument.Open(path);
    merged.AppendDocument(source);
}

merged.Save(args[0]);
Console.WriteLine($"{args[0]}: {merged.PageCount} pages");
```

## Example 7: Appending an Attestation Page

Add a page to a signed document without invalidating its signature: an incremental update keeps every original byte:

```csharp
using DemaConsulting.PdfKit;
using DemaConsulting.PdfKit.Objects;

using var document = PdfDocument.Open("signed.pdf");
var page = document.AddPage(PdfPageSize.Letter);
page.Resources["Font"] = new PdfDictionary
{
    ["F1"] = document.AddObject(new PdfDictionary
    {
        ["Type"] = new PdfName("Font"),
        ["Subtype"] = new PdfName("Type1"),
        ["BaseFont"] = new PdfName("Helvetica"),
    }),
};
page.SetContent("BT /F1 14 Tf 72 720 Td (Reviewed and accepted, 2026-12-08) Tj ET"u8);

var result = document.Save("signed-attested.pdf", new PdfSaveOptions { Mode = PdfSaveMode.Incremental });
Console.WriteLine($"Original {result.StartOffset} bytes kept; update ends at {result.Length}");
```

Whether a signature permits the added page depends on the permissions it was signed with; the update itself never
changes a signed byte.

## Example 8: Tool Self-Validation in CI

```bash
pdfkit --validate --results validation-results.trx
```

## Example 9: Silent Mode with Logging

```bash
pdfkit --silent --log tool-output.log
```

# References

- [REF-1] Continuous Compliance Methodology (<https://github.com/demaconsulting/ContinuousCompliance>)
