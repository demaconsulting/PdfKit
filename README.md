# ![PdfKit: PDF reading, writing, and signing for .NET][hero]

[![GitHub forks][badge-forks]][link-forks]
[![GitHub stars][badge-stars]][link-stars]
[![GitHub contributors][badge-contributors]][link-contributors]
[![License][badge-license]][link-license]
[![Build][badge-build]][link-build]
[![Quality Gate][badge-quality]][link-quality]
[![Security][badge-security]][link-security]
[![NuGet Core][badge-nuget-core]][link-nuget-core]
[![NuGet Layout][badge-nuget-layout]][link-nuget-layout]
[![NuGet Signing][badge-nuget-signing]][link-nuget-signing]
[![NuGet Tool][badge-nuget-tool]][link-nuget-tool]

<!-- IMPORTANT: All links in this file must be absolute URLs.
     This file is distributed in packages and relative links will not resolve. -->

DemaConsulting.PdfKit is a foundational .NET library for reading, building, modifying, extracting content from, and
digitally signing PDF files without relying on heavy layout engines or restrictive licenses. It is the shared PDF
engine for CanvasNet, DocDown, ReviewCenter, and MarkPrint. A companion `pdfkit` dotnet tool provides command-line PDF
manipulation.

> **Status**: The library reads, creates, edits, merges, and saves PDF documents: pages, document information, XMP
> metadata, and every object. It reads encrypted and damaged files, and saves complete files and incremental updates;
> encrypted files are saved only as decrypted complete copies, and damaged files only as complete files. It draws page
> content with a checked content builder: shapes, colors, text in the 14 standard fonts and in embedded TrueType and
> OpenType fonts (subset to the glyphs used), shaped glyph runs, text measurement, JPEG and PNG images, form XObjects,
> transparency, and marked content. It reads existing content back as editable operations, interprets it with the
> document's fonts decoded and reports what it draws to devices you write, extracts the text of a page as positioned
> letters and as plain text in content order, lists the images a page draws, reads annotations and links, and reads the
> logical structure of tagged documents in reading order. It also writes tagged PDF: you describe the structure (the
> application decides what each piece of content is, where a table continues, and which repeated rows are artifacts),
> and PdfKit records it with valid bookkeeping (structure tree, marked-content identifiers, parent tree, role map, ID
> tree, links), marks headers and footers as artifacts, and can identify the document as PDF/UA and check it for
> common structural problems. The companion layout library groups the letters of a page into
> words, lines, and blocks, finds columns, figures, running headers, footers, and page numbers, and orders blocks and
> figures for reading, using the tagged structure where it is usable. The companion signing library signs documents
> by incremental update (PAdES with optional timestamps, certification, and field locks, using local certificates or
> external key stores), adds document timestamps, and verifies every signature and what later revisions changed.
> PdfKit does not lay out text or pages or infer structure. The `pdfkit` tool brings the libraries to the command line
> (inspect, extract text, merge, edit pages and metadata, decrypt, verify signatures, and check PDF/UA) with built-in
> help and self-validation.

The diagram below shows how an application calls the library and how a user or CI pipeline runs the `pdfkit` tool.

![PdfKit architecture: an application calls the DemaConsulting.PdfKit.Layout library (words, lines, blocks, columns, figures, headers and footers, and reading order, using the tagged structure first), which is built on the DemaConsulting.PdfKit.Core library, or calls the Core library directly; the Core library reads PDF files (pages, document information, XMP metadata, annotations, objects, and streams, with repair and decryption), writes PDF files (creating documents, editing pages, merging, XMP metadata, saving, and incremental updates), builds page content (shapes, text, fonts, and images) and parses existing content into editable operations, interprets content (running it with decoded fonts and reporting what it draws to the application's own devices), extracts content (positioned letters, plain text, and images with their placement), reads tagged structure (the structure tree linked to the content, in logical reading order), writes tagged PDF (the structure tree, tagged content, artifacts, links, and PDF/UA identification), and is built on the .NET Base Class Library; an application also calls the DemaConsulting.PdfKit.Signing library (sign, certify, and timestamp documents; verify signatures and later changes; using System.Security.Cryptography.Pkcs), which is built on the Core library. A user or CI pipeline runs the pdfkit tool (Program, Cli, Commands, and SelfTest, using the HelpCards, TestResults, and FileScope libraries), whose commands (info, text, structure, merge, pages, metadata, decrypt, verify, and check-ua) call the libraries to read and write PDF files and print text and reports, and which also outputs help, usage, and TRX or JUnit validation results][architecture]

## Features

Available today:

- 📖 **PDF Reading**: Open a PDF file from a path, a stream, or memory, and read its version, pages, and document
  information
- 📐 **Pages**: The effective media box, crop box, rotation, and resources of each page (inherited attributes
  applied), and its decoded content
- 🏷️ **Document Information**: Title, author, subject, keywords, creator, producer, and the creation and
  modification dates parsed to `DateTimeOffset`
- 🧱 **Object Model**: Low-level access to every object (dictionaries, arrays, strings, names, numbers, streams, and
  references), with typed lookups that follow references
- 🔗 **File Structure**: Classic cross-reference tables, cross-reference streams, hybrid-reference files, object
  streams, and incremental updates, with each revision's offsets and trailer
- 🩹 **Repair**: Files with missing or damaged cross-reference data are rebuilt by scanning, and resource limits stop
  hostile files from hanging the reader or exhausting memory
- 🗜️ **Decode Filters**: `FlateDecode` (with PNG and TIFF predictors), `LZWDecode`, `ASCIIHexDecode`,
  `ASCII85Decode`, and `RunLengthDecode`; JPEG and other image data is handed back undecoded with its filter
- 🔐 **Decryption**: The Standard security handler, revisions 2 to 6 (RC4 40-bit to 128-bit, AES-128, and AES-256),
  with the user or the owner password
- 🗂️ **XMP Metadata**: Read the document's XMP metadata as text or as an `XDocument` (document type definitions are
  refused), and set or remove it; the metadata is written uncompressed so that tools scanning for XMP packets find it
- 📌 **Annotations and Links**: Read the annotations of a page as typed objects (links, text markup such as
  highlights with their quad points, popups, and any other subtype) with their rectangles in page and display space;
  link actions (URI, go-to, remote go-to, launch, and named) and destinations, explicit or named, resolved to page
  indexes
- 🆕 **Creating Documents**: Create a document, add pages in standard or custom sizes, and set its version and
  document information
- 📑 **Page Editing**: Insert, remove, and move pages, set their media box, crop box, and rotation, and set or append
  raw page content; a removed page takes its bookmarks, form fields, and tag structure with it
- 🔀 **Merging**: Import chosen pages or whole documents from other PDF files; fonts and images shared by the pages are
  copied once, and the bookmarks, form fields (renamed when a name collides; signature fields are imported empty),
  and tag structure that belong to the pages come with them, as the `PdfImportOptions` choose; links on other pages,
  named destinations, form calculation order, XFA, and marked content inside form XObjects are not carried
- 💾 **Saving**: Write a complete new file with a classic cross-reference table, or a compact one with
  cross-reference and object streams; unfiltered streams are compressed, new streams can be encoded with
  `FlateDecode`, `ASCIIHexDecode`, or `ASCII85Decode`, and an encrypted document can be saved as a decrypted copy
  (writing encryption is not supported); the encryption details of an opened document (algorithm, key length, crypt
  filters, permissions, and which password opened it) are public, and the permissions are reported, not enforced
- 🧾 **Incremental Updates**: Append changes after the original bytes, which keeps existing signatures valid, and
  report where chosen values were written so that fixed-length placeholders can be filled in afterwards
- 🎨 **Content Building**: Draw page content with a fluent builder: rectangles, rounded rectangles, ellipses, lines,
  and curves, gray, RGB, and CMYK colors, line styles, transformations, and clipping; every operator is checked, and
  the fonts, images, and graphics states it uses are added to the document once and named in the page's resources
- 🔤 **Standard Fonts and Text Measurement**: Show text in the 14 standard fonts (Helvetica, Times, Courier, Symbol,
  and ZapfDingbats), with WinAnsi encoding for the text fonts and optional kerning, and measure text widths and line
  heights with Adobe's font metrics so that your code can wrap and align text
- 🔠 **Embedded Fonts**: Load TrueType and OpenType fonts (TrueType or CFF outlines, and faces of `.ttc`/`.otc`
  collections) from files, streams, or bytes; show and measure any Unicode text the font covers, mapped through the
  font's character map and kerned by its `kern` table (`GPOS` kerning is not applied). Each document embeds one
  shared composite font per font, with a ToUnicode map so the text can be searched and copied. TrueType outlines are
  subset to the glyphs used when the document is saved; CFF outlines are embedded whole (no CFF subsetting). Fonts
  whose license forbids embedding are refused, and fonts already embedded in opened PDF files cannot be reused for new
  text
- ✍️ **Glyph Runs**: Draw text you have shaped yourself (ligatures, marks, complex scripts) as glyph IDs with
  advances, offsets, and Unicode clusters. PdfKit does not shape text: it applies no `GSUB` substitutions or `GPOS`
  positioning and no bidirectional reordering, so shape with a shaping engine first and pass the result
- 🖼️ **Images**: Draw JPEG images (embedded unchanged), gray, RGB, and palette PNG images (embedded without
  decoding, with key-color transparency), and raw gray, RGB, or RGBA pixel buffers with optional separate alpha
  (alpha becomes a soft mask). PdfKit embeds images; it does not decode pixels — decode with an imaging library such
  as CanvasNet and pass raw pixels (for example, PNGs with an alpha channel or interlacing)
- 🧩 **Form XObjects and Transparency**: Draw reusable content such as a logo or a stamp once and paint it on any
  page, with fill and stroke opacity, blend modes, and isolated or knockout transparency groups
- 🔖 **Marked Content**: Mark content as artifacts or with marked-content identifiers for tagged PDF
- ✂️ **Content Operations**: Parse the content of a page or form into a list of operations with their operands
  (inline images included), edit the list, and write it back; malformed content is parsed as far as it goes and its
  problems are reported, never thrown
- ⚙️ **Content Interpretation**: Run content through an interpreter that tracks the graphics and text state and
  follows form XObjects and Type 3 glyphs within fixed limits, and receive every glyph, path, clip, image, shading,
  and marked-content sequence in a device of your own that overrides only the events it needs
- 🔡 **Font Decoding**: Decode the fonts of existing documents (Type 1, TrueType, Type 3, and composite fonts) to
  Unicode text, glyph IDs, glyph names, and widths, through ToUnicode maps, encodings, glyph names, embedded CMaps,
  and the embedded Type 1, CFF, TrueType, and OpenType programs
- 📝 **Text Extraction**: Extract the text of a page as positioned letters (text, font, size, and glyph box in page
  space and in display space, where the origin is the top-left corner of the page as a viewer shows it, plus
  rotation, colors, marked content, and the operation that shows each letter) and as plain text in content order,
  with `/ActualText` replacement text applied
- 🏞️ **Image Listing**: List the images a page draws, image XObjects and inline images, with their placement, size,
  color space, filters, and masks; their data is decoded through the general-purpose filters, and JPEG and other
  image data is handed back undecoded with its filter
- ♿ **Tagged PDF Structure**: Read the structure tree of tagged documents (headings, paragraphs, lists, tables,
  figures, links) with role maps, attributes, and inherited languages; link each element to its letters, images, and
  annotations and back; report artifacts such as headers and page numbers; read the logical reading order with each
  element's text; and tell, page by page, whether the tags are good enough to use
- 🏷️ **Tagged PDF Writing**: Write the structure of a tagged document from what your application says: elements of
  the standard types (or types of your own mapped through the role map) with titles, languages, descriptions,
  identifiers, attributes, and classes; tag drawing on pages and form XObjects with `Tag`, so one element, such as a
  table, can continue across pages; mark running headers, footers, watermarks, and repeated table headers as artifacts;
  link annotations with their structure; and let saving write the parent tree, ID tree, and catalog entries, also as
  an incremental update that appends to an existing structure tree. The PDF/UA helpers write the identification and
  title into the XMP metadata and check a document for common structural problems (untagged content, fonts that are
  not embedded, figures and links without descriptions, missing language or title, table, list, and heading structure);
  documents built as the user guide describes, with embedded fonts, pass the PDF/UA-1 profile of veraPDF, and the
  checker is not a validator
- 🧱 **Layout Analysis**: Group the letters of a page into words, lines, and paragraph blocks with their font
  statistics; detect columns, figures, and running headers, footers, and page numbers; and read blocks and images in one
  reading order, column by column, using the tagged structure first where it is usable (the
  `DemaConsulting.PdfKit.Layout` package)
- 🔏 **Digital Signatures**: Sign documents by incremental update without touching earlier bytes, so several signers can
  sign one after another and every signature stays valid; PAdES (`ETSI.CAdES.detached`) or `adbe.pkcs7.detached` with
  SHA-256, SHA-384, or SHA-512, RSA (PKCS#1 v1.5 and PSS) and ECDSA keys, invisible or visible signatures with a default
  or custom appearance, empty signature fields for later signers, certification (DocMDP), and field locks; sign with an
  `X509Certificate2` or through your own asynchronous signer for external key stores such as Azure Key Vault or hardware
  tokens (the `DemaConsulting.PdfKit.Signing` package)
- ⏱️ **Timestamps**: Add RFC 3161 signature timestamps (PAdES B-T) and document timestamps from a time-stamping
  authority over HTTP or through your own client
- ✔️ **Signature Verification**: Check every signature and document timestamp, including encrypted documents: the
  byte range, digest, CMS signature, signing certificate, timestamp, and optionally the certificate chain against the
  trust roots you supply; report the revision each signature covers and what later revisions changed, and whether the
  certification and field locks permit those changes
- 📦 **Four Packages**: `DemaConsulting.PdfKit.Core` (library),
  `DemaConsulting.PdfKit.Layout` (layout analysis library), `DemaConsulting.PdfKit.Signing` (signing and verification
  library), and `DemaConsulting.PdfKit.Tool` (`pdfkit` command)
- 🧰 **PDF Commands**: `pdfkit` inspects (`info`, `text`, `structure`), changes (`merge`, `pages`, `metadata`,
  `decrypt`), and checks (`verify`, `check-ua`) PDF files, with a shared page-range syntax and documented exit codes;
  `merge` and `pages` carry bookmarks, form fields, and tag structure with the pages (`--no-outlines`, `--no-forms`,
  `--no-structure`, and `--no-info` for `merge` leave them out)
- 🧭 **Standard Options**: `pdfkit` handles `--version`, `--help`, `--silent`, `--log`, and `--depth`
- 💡 **Built-in Help**: `pdfkit help` serves help topics with runnable examples, searchable and as JSON
- ✅ **Self-Validation**: `pdfkit --validate` proves the installed tool works and saves TRX or JUnit results
- 💬 **IntelliSense Docs**: XML documentation for every public member ships in the library package
- 📖 **API Reference Included**: Each library package ships a Markdown API reference in `api/`
- 🐞 **Debuggable**: Symbol packages and Source Link let you step into the source
- 📋 **SBOM Included**: Each package carries a software bill of materials
- 🔄 **Modern .NET**: The library targets .NET 8, 9, 10, and 11; the tool runs on .NET 10 or later
- 🖥️ **Cross-Platform**: Runs on Windows, Linux, and macOS
- 🛡️ **Continuous Compliance**: CI generates evidence using [Continuous Compliance][link-continuous-compliance]

Planned (not available yet):

- 🗺️ **Automatic Layout**: Automatic text and page layout (today the application decides where content goes and what
  structure it has, and the tagged writing records it)
- 🔗 **Long-Term Validation**: Embedding revocation data (a document security store) for PAdES B-LT and B-LTA
- ✍️ **Tool Signing**: Signing documents and extracting images with `pdfkit`

Out of scope: PdfKit does not decode image pixels or render pages (use an imaging library such as CanvasNet), and it
does not include the predefined CJK character maps, so text in fonts that use them is decoded only through their
ToUnicode maps.

## Installation

The library targets .NET 8 or later and is tested on .NET 8, 9, 10, and 11. Install it using the .NET CLI:

```bash
dotnet add package DemaConsulting.PdfKit.Core
```

For layout analysis (words, lines, blocks, columns, figures, headers and footers, and reading order), also install the
layout library, which depends on the Core package of the same version:

```bash
dotnet add package DemaConsulting.PdfKit.Layout
```

To sign documents and verify their signatures, also install the signing library, which depends on the Core package of
the same version and on `System.Security.Cryptography.Pkcs`:

```bash
dotnet add package DemaConsulting.PdfKit.Signing
```

The tool requires the .NET 10 SDK or later. Install it globally using the .NET CLI:

```bash
dotnet tool install -g DemaConsulting.PdfKit.Tool --prerelease
```

The tool is a prerelease version for now, because it depends on the prerelease package DemaConsulting.FileScope; a
stable tool version needs a stable FileScope version. Until then, `dotnet tool install` needs `--prerelease` (or an
explicit `--version`), and a local tool manifest pins the exact version that was installed.

## Tool Usage

The `pdfkit` tool reads and writes PDF files from the command line. A command is the first argument that is not an
option; `pdfkit help commands` lists them, and `pdfkit help <command>` shows the options and runnable examples of one:

```bash
pdfkit info report.pdf                                  # version, pages and sizes, tags, signatures
pdfkit text report.pdf --pages 1-3                      # text in reading order, after "--- Page N ---" lines
pdfkit structure report.pdf                             # the tag tree and the artifacts
pdfkit merge -o all.pdf a.pdf b.pdf:2-4                 # pages of several files, with their bookmarks, form fields, tags
pdfkit pages all.pdf -o short.pdf --delete 2,5-6        # or --select 3,1-2, or --rotate 90:2-5,180:7
pdfkit metadata all.pdf -o titled.pdf --set Title=Report --set CreationDate=2026-12-10T10:46:49Z
pdfkit decrypt secret.pdf --password pw -o plain.pdf    # an unencrypted copy
pdfkit verify signed.pdf --trust root.cer               # signatures, timestamps, and later changes
pdfkit check-ua report.pdf                              # PDF/UA accessibility issues
```

Page ranges are numbered from 1 (`N`, `N-M`, `N-`, and comma lists). A command that writes a PDF file needs `-o <file>`
and never overwrites its input. Exit code 0 means success; 1 means an error (printed as `Error: ...`) or a check that
did not pass (`verify` finds no signature, one that is not intact, or, with `--trust`, one that is not trusted;
`check-ua` finds issues). The global options `--silent` and `--log <file>` work with every command.

## Getting Started

Open a PDF file and read its version, title, and pages. The file is read into memory, so it is not locked while the
document is open; dispose of the document when done:

```csharp
using DemaConsulting.PdfKit;

using var document = PdfDocument.Open("report.pdf");
Console.WriteLine($"PDF {document.Version}, {document.PageCount} pages");
Console.WriteLine($"Title: {document.Info.Title ?? "(none)"}");

foreach (var page in document.Pages)
{
    var box = page.MediaBox;
    Console.WriteLine($"Page {page.Index + 1}: {box.Width} x {box.Height} points, rotated {page.Rotation}");
}
```

For a two-page US Letter document with the second page in landscape orientation, the output is:

```text
PDF 1.7, 2 pages
Title: Quarterly Report
Page 1: 612 x 792 points, rotated 0
Page 2: 612 x 792 points, rotated 90
```

`PdfDocument.Open` also accepts a `Stream`, a `byte[]`, or `ReadOnlyMemory<byte>`, and a password for an encrypted
document. The [User Guide][link-guide-usage] shows how to read page content, streams, and low-level objects.

Create a document with a cover page drawn by the content builder, append every page of an existing report, and save
the result:

```csharp
using DemaConsulting.PdfKit;

using var document = PdfDocument.Create();
document.Info.Title = "Quarterly Report";

// A cover page: a colored band, a centered heading in a standard font, and a photo
var cover = document.AddPage(PdfPageSize.A4);
var font = PdfStandardFont.HelveticaBold;
var titleWidth = font.MeasureWidth("Quarterly Report", 28); // 222.488 points
cover.BeginContent()
    .SetFillColor(PdfColor.FromRgb(0.1, 0.3, 0.6))
    .Rectangle(0, 742, 595.28, 100).Fill()
    .BeginText()
    .SetFont(font, 28)
    .SetFillColor(PdfColor.White)
    .MoveText((595.28 - titleWidth) / 2, 782)
    .ShowText("Quarterly Report")
    .EndText()
    .DrawImage(PdfImage.FromJpeg(File.ReadAllBytes("photo.jpg")), 72, 72, 120, 90)
    .Finish();

// Fonts and images the report's pages share are copied once; its bookmarks, form fields, and tags come along
using (var report = PdfDocument.Open("report.pdf"))
{
    document.AppendDocument(report, new PdfImportOptions { OutlineTitle = "Report" });
}

document.Save("report-with-cover.pdf");
Console.WriteLine($"{document.PageCount} pages"); // 3 pages with the two-page report above
```

The builder checks every call (for example, text can only be shown between `BeginText` and `EndText`, after a font
is set), adds the font and the image to the document once, and names them in the page's resources; `Finish` stores
the content.

Draw any character your font covers, beyond the WinAnsi set of the standard fonts, by embedding a TrueType or OpenType
font. Only the glyphs the document shows are embedded, when the document is saved:

```csharp
using DemaConsulting.PdfKit;

var noto = PdfEmbeddedFont.Load("NotoSans-Regular.ttf");
var greeting = "R = 4.7 kΩ ± 5 %, π ≈ 3.14159";
Console.WriteLine($"{noto.MeasureWidth(greeting, 14):F1} points wide");

using var document = PdfDocument.Create();
document.AddPage(PdfPageSize.A4).BeginContent()
    .BeginText().SetFont(noto, 14).MoveText(72, 760).ShowText(greeting).EndText()
    .Finish();
document.Save("greeting.pdf"); // embeds a subset of Noto Sans with a ToUnicode map
```

Text is mapped one character to one glyph through the font's character map, so scripts that need shaping (Arabic,
Indic scripts, or ligatures) must be shaped first and drawn with `ShowGlyphs` and a `PdfGlyphRun`; see
[Embedded Fonts][link-guide-fonts] in the User Guide.

To change a signed document without invalidating its signature, save an incremental update, which keeps every
original byte and appends the changes:

```csharp
using var signed = PdfDocument.Open("contract.pdf");
signed.Info.Subject = "Reviewed";
signed.Save("contract-reviewed.pdf", new PdfSaveOptions { Mode = PdfSaveMode.Incremental });
```

The [User Guide][link-guide-writing] covers creating documents, editing pages, merging, saving, and incremental
updates, and [writing page content][link-guide-content]: shapes, text and fonts, images, form XObjects, transparency,
and marked content.

Extract the text of a page, with the position of every letter. Display space has its origin at the top-left corner of
the page as a viewer shows it, after the crop box and rotation, with y downward:

```csharp
using DemaConsulting.PdfKit;

using var document = PdfDocument.Open("letter.pdf");
var text = PdfTextExtractor.Extract(document.Pages[0]);
Console.WriteLine(text.Text);

var first = text.Letters[0];
var box = first.DisplayBounds;
Console.WriteLine($"'{first.Text}' {first.FontName} {first.FontSize} pt at ({box.X:0.##}, {box.Y:0.##})");
```

For a US Letter page that shows "Hello" in 12-point Helvetica at (72, 700) and then "World" below it, the output is:

```text
HelloWorld
'H' Helvetica 12 pt at (72, 83.38)
```

The plain text follows the order of the content and inserts no spaces or line breaks. To get words, lines, paragraphs,
and the reading order, analyze the layout with the `DemaConsulting.PdfKit.Layout` package:

```csharp
using DemaConsulting.PdfKit;
using DemaConsulting.PdfKit.Layout;

using var document = PdfDocument.Open("article.pdf");
var layout = PdfLayoutAnalyzer.Analyze(document);
foreach (var page in layout.Pages)
{
    Console.WriteLine($"Page {page.PageIndex + 1} ({page.Source}):");
    foreach (var item in page.Items)
    {
        if (item is PdfLayoutBlock block)
        {
            Console.WriteLine($"  {block.GetText(new PdfBlockTextOptions { LineBreaks = false })}");
        }
        else if (item is PdfLayoutFigure figure)
        {
            Console.WriteLine($"  [figure {figure.DisplayBounds.Width:0} x {figure.DisplayBounds.Height:0}]");
        }
    }

    foreach (var decoration in page.Decorations)
    {
        Console.WriteLine($"  ({decoration.Kind}: {decoration.Text})");
    }
}
```

For a two-page untagged article with a running header and page numbers, a title, two columns, and an image in the
second column, the output is below. With only two pages the repeated running header is ambiguous, so it stays in the
body; the page numbers are still found. From three pages on, a running header, footer, or page number in the top or
bottom margin band is reported as a decoration.

```text
Page 1 (Geometry):
  Field Notes on PDF Layout
  Reading Order
  Columns are read top to bottom before the next column starts.
  Headers and page numbers are kept apart.
  Figures are placed where they appear.
  [figure 200 x 120]
  Tagged pages use their structure.
  (PageNumber: 1)
Page 2 (Geometry):
  Field Notes on PDF Layout
  Every letter lands in exactly one block or decoration.
  (PageNumber: 2)
```

A tagged page whose structure is usable is laid out from its tags instead (`Source` is `Structure`), and each item
carries its structure type, such as `H1`, `P`, or `Figure`. See [Layout Analysis][link-guide-layout] in the User Guide.
The User Guide also shows how to [list images, edit content operations, write your own content device, and read XMP
metadata and annotations][link-guide-extraction].

To sign a document, add a signature in a new incremental revision with the `DemaConsulting.PdfKit.Signing` package, then
verify it:

```csharp
using System.Security.Cryptography.X509Certificates;
using DemaConsulting.PdfKit;
using DemaConsulting.PdfKit.Signing;

using var certificate = X509CertificateLoader.LoadPkcs12FromFile("signer.pfx", password);
var signer = new PdfCertificateSigner(certificate);

using (var document = PdfDocument.Open("report.pdf"))
using (var output = File.Create("report-signed.pdf"))
{
    await PdfDocumentSigner.SignAsync(document, output, signer, new PdfSignatureOptions
    {
        Reason = "Approved",
        Location = "Ottawa",
        Appearance = new PdfSignatureAppearance { Rectangle = new PdfRectangle(72, 72, 272, 132) },
    });
}

var verification = PdfSignatureVerifier.Verify(File.ReadAllBytes("report-signed.pdf"));
foreach (var signature in verification.Signatures)
{
    Console.WriteLine($"{signature.FieldName}: {signature.Name}, intact {signature.IsIntact}");
}
```

The output is:

```text
Signature1: Jane Doe, intact True
```

Each further signer signs the signed file the same way, and the earlier signatures stay valid. See
[Digital Signatures][link-guide-signing] in the User Guide for timestamps, certification, external key stores, and
trust checks.

Run the tool:

```bash
# Display the version or the usage
pdfkit --version
pdfkit --help

# List the built-in help topics, then read one
pdfkit help
pdfkit help getting-started
```

## API Reference

Each library NuGet package (`DemaConsulting.PdfKit.Core`, `DemaConsulting.PdfKit.Layout`, and
`DemaConsulting.PdfKit.Signing`) includes a Markdown API reference, generated by [ApiMark][link-apimark] from the XML
documentation comments. It is in the `api/` folder at the root of the package: start at `api/api.md` (the index), open
a namespace page for an overview and a usage example, then follow the links to the type and member pages you need.
After a restore, the files are in the NuGet global-packages folder, for example
`~/.nuget/packages/<package-id>/<version>/api/api.md` (the package id in lowercase; run
`dotnet nuget locals global-packages --list` to find the folder), so an IDE or a coding agent can read them without
network access.

## Self-Validation

Run the built-in validation tests of the tool, and optionally save the results as TRX (`.trx`) or JUnit (`.xml`).
The tests check the `--version` and `--help` output, so a passing run is evidence that the installed tool works:

```bash
pdfkit --validate
pdfkit --validate --results results.trx
```

## Learn More

The [User Guide][link-guide] covers everything else:

- [Library usage][link-guide-usage], [extracting text and images][link-guide-extraction],
  [reading tagged structure][link-guide-structure], [layout analysis][link-guide-layout],
  [digital signatures][link-guide-signing],
  [creating, editing, and saving documents][link-guide-writing], [writing page content][link-guide-content],
  [embedded fonts and glyph runs][link-guide-fonts], and the [API reference][link-guide-api]
- [Command-line options][link-guide-options] and [built-in help][link-guide-help]
- [Self-validation and the validation report][link-guide-validation]
- [Examples][link-guide-examples]

## Documentation

Generated documentation includes:

- **Build Notes**: Release information and changes
- **User Guide**: Comprehensive usage documentation
- **Code Quality Report**: CodeQL and SonarCloud analysis results
- **Requirements**: Functional and non-functional requirements
- **Requirements Justifications**: Detailed requirement rationale
- **Trace Matrix**: Requirements to test traceability

## Contributing

Contributions are welcome. See [CONTRIBUTING.md][link-contributing] for development setup, coding
standards, and the pull request process.

## License

Copyright (c) DEMA Consulting. Licensed under the MIT License. See [LICENSE][link-license] for details.

By contributing to this project, you agree that your contributions will be licensed under the MIT License.

### Third-Party Data

The library embeds two sets of third-party data, unmodified, to provide the 14 standard fonts. The data is stored
gzip-compressed and decompressed to the original bytes when a font is first used:

- **Adobe Core14 AFM files**: the font metrics of the 14 standard fonts, Copyright Adobe Systems. Adobe's terms allow
  them to be used, copied, and distributed for any purpose and without charge, provided that the copyright notices
  are kept and that the files are distributed with Adobe's notice, `MustRead.html`, which is embedded with them and
  packed in the package.
- **Adobe Glyph List and ITC Zapf Dingbats Glyph List**: glyph names mapped to Unicode, from
  [Adobe's glyph list repository][link-agl], under the BSD-3-Clause license.

The notices, the glyph lists, and a [provenance README][link-thirdparty] with the sources and checksums are in the
package under `licenses/thirdparty/`.

The packages bundle no TrueType or OpenType font: embedded fonts are the ones your application loads, and you remain
responsible for their licenses (PdfKit refuses fonts whose embedding permissions forbid embedding). The tests use the
Open Sans and Source Sans 3 fonts under the SIL Open Font License 1.1; they are test data only and are not packed.

<!-- Image References -->
[hero]: https://raw.githubusercontent.com/demaconsulting/PdfKit/main/docs/images/hero.png
[architecture]: https://raw.githubusercontent.com/demaconsulting/PdfKit/main/docs/images/architecture.png

<!-- Badge References -->
[badge-forks]: https://img.shields.io/github/forks/demaconsulting/PdfKit?style=plastic
[badge-stars]: https://img.shields.io/github/stars/demaconsulting/PdfKit?style=plastic
[badge-contributors]: https://img.shields.io/github/contributors/demaconsulting/PdfKit?style=plastic
[badge-license]: https://img.shields.io/github/license/demaconsulting/PdfKit?style=plastic
[badge-build]: https://img.shields.io/github/actions/workflow/status/demaconsulting/PdfKit/build_on_push.yaml?style=plastic
[badge-quality]: https://sonarcloud.io/api/project_badges/measure?project=demaconsulting_PdfKit&metric=alert_status
[badge-security]: https://sonarcloud.io/api/project_badges/measure?project=demaconsulting_PdfKit&metric=security_rating
[badge-nuget-core]: https://img.shields.io/nuget/v/DemaConsulting.PdfKit.Core?style=plastic&label=PdfKit.Core
[badge-nuget-layout]: https://img.shields.io/nuget/v/DemaConsulting.PdfKit.Layout?style=plastic&label=PdfKit.Layout
[badge-nuget-signing]: https://img.shields.io/nuget/v/DemaConsulting.PdfKit.Signing?style=plastic&label=PdfKit.Signing
[badge-nuget-tool]: https://img.shields.io/nuget/v/DemaConsulting.PdfKit.Tool?style=plastic&label=PdfKit.Tool

<!-- Link References -->
[link-forks]: https://github.com/demaconsulting/PdfKit/network/members
[link-stars]: https://github.com/demaconsulting/PdfKit/stargazers
[link-contributors]: https://github.com/demaconsulting/PdfKit/graphs/contributors
[link-license]: https://github.com/demaconsulting/PdfKit/blob/main/LICENSE
[link-build]: https://github.com/demaconsulting/PdfKit/actions/workflows/build_on_push.yaml
[link-quality]: https://sonarcloud.io/dashboard?id=demaconsulting_PdfKit
[link-security]: https://sonarcloud.io/dashboard?id=demaconsulting_PdfKit
[link-nuget-core]: https://www.nuget.org/packages/DemaConsulting.PdfKit.Core
[link-nuget-layout]: https://www.nuget.org/packages/DemaConsulting.PdfKit.Layout
[link-nuget-signing]: https://www.nuget.org/packages/DemaConsulting.PdfKit.Signing
[link-nuget-tool]: https://www.nuget.org/packages/DemaConsulting.PdfKit.Tool
[link-apimark]: https://github.com/demaconsulting/ApiMark
[link-continuous-compliance]: https://github.com/demaconsulting/ContinuousCompliance
[link-contributing]: https://github.com/demaconsulting/PdfKit/blob/main/CONTRIBUTING.md
[link-guide]: https://github.com/demaconsulting/PdfKit/blob/main/docs/user_guide/introduction.md
[link-guide-usage]: https://github.com/demaconsulting/PdfKit/blob/main/docs/user_guide/introduction.md#library-usage
[link-guide-api]: https://github.com/demaconsulting/PdfKit/blob/main/docs/user_guide/introduction.md#api-reference
[link-guide-writing]: https://github.com/demaconsulting/PdfKit/blob/main/docs/user_guide/introduction.md#creating-a-document
[link-guide-content]: https://github.com/demaconsulting/PdfKit/blob/main/docs/user_guide/introduction.md#writing-page-content
[link-guide-fonts]: https://github.com/demaconsulting/PdfKit/blob/main/docs/user_guide/introduction.md#embedded-fonts
[link-guide-extraction]: https://github.com/demaconsulting/PdfKit/blob/main/docs/user_guide/introduction.md#extracting-text
[link-guide-structure]: https://github.com/demaconsulting/PdfKit/blob/main/docs/user_guide/introduction.md#reading-tagged-structure
[link-guide-layout]: https://github.com/demaconsulting/PdfKit/blob/main/docs/user_guide/introduction.md#layout-analysis
[link-guide-signing]: https://github.com/demaconsulting/PdfKit/blob/main/docs/user_guide/introduction.md#digital-signatures
[link-agl]: https://github.com/adobe-type-tools/agl-aglfn
[link-thirdparty]: https://github.com/demaconsulting/PdfKit/blob/main/src/DemaConsulting.PdfKit.Core/Fonts/thirdparty/README.md
[link-guide-options]: https://github.com/demaconsulting/PdfKit/blob/main/docs/user_guide/introduction.md#command-line-options
[link-guide-help]: https://github.com/demaconsulting/PdfKit/blob/main/docs/user_guide/introduction.md#built-in-help
[link-guide-validation]: https://github.com/demaconsulting/PdfKit/blob/main/docs/user_guide/introduction.md#self-validation
[link-guide-examples]: https://github.com/demaconsulting/PdfKit/blob/main/docs/user_guide/introduction.md#examples
