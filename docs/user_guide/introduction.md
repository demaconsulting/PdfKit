# Introduction

The following diagram shows how an application uses the `DemaConsulting.PdfKit.Core` library and how a user or CI
pipeline runs the `pdfkit` tool.

![PdfKit architecture: an application calls the DemaConsulting.PdfKit.Layout library (words, lines, blocks, columns, figures, headers and footers, and reading order, using the tagged structure first), which is built on the DemaConsulting.PdfKit.Core library, or calls the Core library directly; the Core library reads PDF files (pages, document information, XMP metadata, annotations, objects, and streams, with repair and decryption), writes PDF files (creating documents, editing pages, merging, XMP metadata, saving, and incremental updates), builds page content (shapes, text, fonts, and images) and parses existing content into editable operations, interprets content (running it with decoded fonts and reporting what it draws to the application's own devices), extracts content (positioned letters, plain text, and images with their placement), reads tagged structure (the structure tree linked to the content, in logical reading order), writes tagged PDF (the structure tree, tagged content, artifacts, links, and PDF/UA identification), and is built on the .NET Base Class Library; an application also calls the DemaConsulting.PdfKit.Signing library (sign, certify, and timestamp documents; verify signatures and later changes; using System.Security.Cryptography.Pkcs), which is built on the Core library. A user or CI pipeline runs the pdfkit tool (Program, Cli, Commands, and SelfTest, using the HelpCards, TestResults, and FileScope libraries), whose commands (info, text, structure, merge, pages, metadata, decrypt, verify, check-ua, and check-pdfa) call the libraries to read and write PDF files and print text and reports, and which also outputs help, usage, and TRX or JUnit validation results](architecture.svg)

## Purpose

This document is the user guide for PdfKit, a foundational .NET library for reading, building, modifying, extracting
content from, and digitally signing PDF files without relying on heavy layout engines or restrictive licenses, and for
its companion `pdfkit` dotnet tool for command-line PDF manipulation.

## Status

Today the packages provide:

- `DemaConsulting.PdfKit.Core`: the library package, which reads, creates, edits, merges, and saves PDF documents,
  draws page content, and extracts the content of existing pages.
  - **Reading**: it opens a file from a path, a stream, or memory, decrypts documents protected by the Standard
    security handler, repairs damaged files, and presents the version, pages (geometry, resources, and decoded
    content), document information, XMP metadata, annotations and links, revisions, and every object of the file.
  - **Writing**: it creates new documents, inserts, removes, and moves pages, sets their geometry and raw content,
    imports pages from other documents, edits any object, sets the XMP metadata, and saves the result as a complete
    new file or as an incremental update appended to the original file.
  - **Content**: it draws page and form XObject content with a checked, fluent builder: shapes, colors, line styles,
    transformations, clipping, text in the 14 standard fonts and in embedded TrueType and OpenType fonts (subset to the
    glyphs used) with text measurement and kerning, shaped glyph runs, JPEG, PNG, and raw pixel images, reusable form
    XObjects, opacity, blend modes, transparency groups, and marked content. It parses existing content into editable
    operations and writes them back.
  - **Interpretation and extraction**: it runs existing content with the document's fonts decoded and reports every
    glyph, path, clip, image, shading, and marked-content sequence to a device the application writes; its own devices
    extract the text of a page (positioned letters and plain text in content order, with replacement text applied) and
    list the images a page draws.
  - **Tagged structure**: it reads the logical structure of tagged documents (the structure tree with its roles,
    attributes, and languages), links it to the letters, images, and annotations of each page, reports artifacts,
    gives the logical reading order with each element's text, and judges page by page whether the tags are usable.
  - **Tagged writing**: it writes the logical structure of tagged documents from what the application says (elements,
    tagged content on pages and form XObjects, artifacts, links, and the bookkeeping that makes the tags valid), also as
    an incremental update, writes the PDF/UA identification, and checks a document for common structural problems.
- `DemaConsulting.PdfKit.Layout`: the layout analysis library, built on the Core package. It groups the letters of a
  page into words, lines, and paragraph blocks, detects columns, figures, and running headers, footers, and page
  numbers, and orders blocks and figures together for reading, laying out each page from its tags where they are usable
  and by geometry elsewhere.
- `DemaConsulting.PdfKit.Signing`: the signing library, built on the Core package and on
  `System.Security.Cryptography.Pkcs`. It signs documents by incremental update, leaving the earlier bytes untouched
  so that several signers can sign in turn: PAdES or `adbe.pkcs7.detached` signatures, invisible or visible, with
  optional RFC 3161 timestamps, certification, and field locks, made with a local certificate or through an
  asynchronous signer of the application's own for external key stores. It adds document timestamps and verifies every
  signature: byte range, digest, CMS signature, timestamp, the certificate chain against trust roots the application
  supplies, and what later revisions changed.
- `DemaConsulting.PdfKit.CJK`: the optional CJK data package, built on the Core package. It carries Adobe's predefined
  CMaps of the Japanese, Simplified Chinese, Traditional Chinese, and Korean character collections, so that the text of
  CJK fonts that name a predefined CMap or have no ToUnicode map is extracted (see *CJK Text*).
- `DemaConsulting.PdfKit.Tool`: the `pdfkit` command with PDF commands to inspect, extract text from, merge, edit,
  decrypt, verify, and check PDF files (see *Tool Usage*), the standard options, built-in help, and self-validation.

Long-term validation data for signatures, and signing and image extraction with the tool, are planned and are not
available yet. PdfKit does not lay out text or pages and does not infer structure (the application says what each piece
of content is, see *Writing Tagged PDF*). PdfKit does
not shape text: it embeds fonts and draws the glyphs it is given, and scripts that need shaping are shaped by the
application (see *Embedded Fonts*). When writing, the application decides where text goes: the library measures text,
and the application breaks it into lines (see *Text and Fonts*). PdfKit does not decode image pixels or render pages,
and the Core package does not include the data of the predefined CJK character maps, which the optional CJK package
carries (see *CJK Text*).

## Scope

This user guide covers:

- Installation of the library and the tool
- Reading PDF documents with the library, including XMP metadata, annotations, and links
- Extracting the text and images of pages, editing the content operations of a page, and interpreting content with
  devices of the application's own
- Reading the logical structure and reading order of tagged documents
- Writing tagged documents: the structure tree, tagged content, artifacts, links, and the PDF/UA helpers
- Adding review annotations: notes, free text, and text markups with replies, review states, and popups
- Analyzing the layout of pages: words, lines, blocks, columns, figures, headers and footers, and reading order
- Creating, editing, merging, and saving PDF documents with the library, including incremental updates
- Signing documents, adding timestamps, and verifying signatures with the signing library
- Drawing page content with the library: shapes, text and fonts, embedded TrueType and OpenType fonts and glyph runs,
  images, form XObjects, transparency, gradients, tiling patterns, soft masks, and marked content
- The API reference of the library
- The `pdfkit` command, its PDF commands, its built-in `pdfkit help` command, and its options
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

The package targets .NET 10 and 11, so it runs on .NET 10 or later. It is tested on .NET 10 and 11 on Windows,
Linux, and macOS.

For layout analysis (see *Layout Analysis*), also install the layout library. It has the same targets and depends on
the Core package of the same version:

```bash
dotnet add package DemaConsulting.PdfKit.Layout
```

To sign documents and verify signatures (see *Digital Signatures*), also install the signing library. It has the same
targets and depends on the Core package of the same version and on `System.Security.Cryptography.Pkcs`:

```bash
dotnet add package DemaConsulting.PdfKit.Signing
```

To extract the text of Japanese, Chinese, and Korean documents whose fonts name a predefined CMap or carry no ToUnicode
map (see *CJK Text*), also install the CJK data package. It has the same targets and depends on the Core package of the
same version, and adds about 1.3 MB of compressed data to your application:

```bash
dotnet add package DemaConsulting.PdfKit.CJK
```

## Tool

The tool needs the .NET 10 SDK or later. Install it globally using the .NET CLI:

```bash
dotnet tool install -g DemaConsulting.PdfKit.Tool --prerelease
```

The tool is a prerelease version for now, because it depends on the prerelease package DemaConsulting.FileScope; a
stable tool version needs a stable FileScope version. Until then, `dotnet tool install` needs `--prerelease` (or an
explicit `--version`).

The tool carries the CJK package, so it decodes CJK text without any setup.

For a repository or CI pipeline, install it as a local tool instead:

```bash
dotnet new tool-manifest
dotnet tool install --local DemaConsulting.PdfKit.Tool --prerelease
```

# Tool Usage

The `pdfkit` tool runs the PdfKit libraries from the command line. It is a thin layer: every command calls the public
API of the libraries described in the *Library Usage* chapter. `pdfkit help commands` lists the commands, and
`pdfkit help <command>` prints the options, the exit codes, and examples of one command that the tool tests against
itself.

## Commands in General

A command is the first argument that is not an option, followed by its arguments:

```bash
pdfkit <command> <file> [options]
```

- **Input.** Every command that reads a file takes its path. For an encrypted file, add `--password <text>`; the tool
  never asks for a password.
- **Output.** A command prints a report on the standard output, without a banner, so the output can be piped. A command
  that writes a PDF file takes `-o <file>` (or `--output <file>`), creates the folder of the file when it does not
  exist, and replaces an existing file. **A command never overwrites its input**: an output that names the input file,
  also through a link or a hard link, is an error, so write to a new name and replace the input yourself when you are
  satisfied.
- **Global options.** `--silent` hides the output, `--log <file>` also writes it to a file, and both may stand before or
  after the command.
- **Exit codes.** `0` means success. `1` means a failure: a bad argument, a missing or malformed file, a wrong password,
  a file that cannot be written, or a check that did not pass (`verify`, `check-ua`, and `check-pdfa`). Errors are
  printed on the standard error as `Error: <message>`, without a stack trace.

## Page Ranges

Commands that select pages share one syntax. Pages are numbered from 1, and a list is comma separated: `N` is one page,
`N-M` pages N to M, and `N-` page N to the last page, so `1-3,5,8-` is pages 1 to 3, 5, and 8 to the end. The pages keep
the order given (`3,1-2` is page 3, then pages 1 and 2). A malformed list, page 0, a range that runs backwards, and a
page that the file does not have are errors, and nothing is written.

## Inspecting Files

`pdfkit info <file>` prints a summary: the PDF version; the page count and, for each group of pages with the same size,
the MediaBox, CropBox, and rotation (for example
`pages 1-2,5: MediaBox 612 x 792 pt, CropBox 612 x 792 pt, rotation 0`); whether the file is encrypted and, if it is,
how (the security handler, algorithm and key length, crypt filters, permissions, and which password opened it); the
number of revisions; whether it is tagged and the structure usable; for a file with layers (optional content), the
number of layers and how many are off by default, then one line per layer (at most 50) with its default state, intent,
and print state, as `Hidden layer (off by default; intent View; print ON)`; for a file with an interactive form
(AcroForm), `Form: N fields (M filled, K signed), NeedAppearances yes|no` (the fields that hold values, how many have a
value, how many signature fields are signed, and whether the form asks viewers to regenerate the appearances of its
fields, so that the stored appearances may be out of date); the document language when the file declares one
(`Language: en-US`); for a file with page labels, a few examples of how the pages are numbered (the first page, the
first page of each later label range, and the last page, at most four, as
`Page labels: page 1 = "i", page 4 = "1", page 10 = "7"`); for a file with an outline (bookmarks), how many items it has
and how many are at the top level, as `Outline: 3 items (2 top-level)` (`, incomplete` is added when a limit cut the
reading short; use the library, see *Reading the Outline*, to read the titles); for a file with embedded files
(attachments) or a portfolio description, how many files and where they are, as
`Embedded files: 2 (1 attachment annotation, 1 in the name tree), portfolio no` (a file reached from several places
counts in each, and `, incomplete` is added when a limit cut the reading short; nothing is extracted, so use the
library, see *Reading Embedded Files*, to read the data); how a viewer opens the document when it is not the default, as
`Display: page layout OneColumn, page mode UseOutlines, display title yes` (see *Viewer Preferences, Page Layout and
Page Mode*); for a linearized file, `Linearized: yes (valid)` or `Linearized: yes (not valid)` (a file changed after it
was linearized is not valid; see *Linearization*); the fonts the pages use, as `Fonts: 3 (all embedded)` or
`Fonts: 3 (1 not embedded: Helvetica)` (at most five names are shown, then `and K more`, and `, incomplete` is added
when a limit cut the reading short; see *Fonts Used by a Document*); the number of scripts a viewer could run, as
`JavaScript: 2 scripts` (counted and never run, with `, incomplete` when a limit cut the reading short, which means the
count is not complete; see *JavaScript in a Document*); the PDF/A and PDF/UA identification the XMP metadata declares
(`PDF/A: PDF/A-2b`, `PDF/UA: PDF/UA-1`), which is the file's claim and not a check (use `pdfkit check-ua` for
accessibility problems); the number of signatures and how many are intact; and the document information, including
custom entries. A line for a feature appears only when the file has the feature (the `Display` line only when the
layout, the page mode, or the title display is not the default, and the `Fonts` and `JavaScript` lines only when there
is a font or a script), and metadata that cannot be read never fails the command.

`pdfkit text <file> [--pages <list>] [--raw] [--include-decorations] [--hidden include|mark|exclude] [--annotations <kinds>] [--show-issues]`
prints the text of the pages. Each page starts with a line `--- Page N ---`, so a script can split the output. By
default the text is in reading order: the tag tree is followed when the file has a usable one, and the page geometry is
analyzed otherwise (the Layout library); running headers, footers, and page numbers are left out. With
`--include-decorations` they are kept in their reading position (a header before the body, a footer or page number after
it). Decorations are found by comparing the analyzed pages, so `--pages` limits what can be compared. With `--raw` the
text is in content order, as the content stream draws it. With `--show-issues` the problems the extraction found are
written to stderr as warnings, one line each (`page N: [Severity] Kind: Message (code)`, and `document: ...` for
problems of the whole file), followed by `page N: K glyphs had no Unicode mapping` when glyphs have no text, for example
a CID font without a ToUnicode map, whose text shows as replacement characters. The warnings leave the text on stdout
and the exit code unchanged, `--silent` suppresses them, and `--log` records them; their format is for people, not for
scripts (see *Diagnostics and Unmapped Text* and *Diagnostics* under *Layout Analysis*). The output is UTF-8 text
without a byte order mark; the tool sets the console encoding itself, so non-ASCII text also shows correctly on a
Windows console.

`--hidden` chooses what happens to text a reader cannot see (the invisible text layer of a scan, text of zero opacity
or size, clipped away or outside the crop box, in a layer that is off, or of the color of its background): `include`
(the default) prints it as earlier
versions did, with nothing extra; `mark` prints it with the hidden parts of the reading-order text wrapped as
`[hidden: ...]` (with `--raw` only the warning is added); `exclude` leaves it out. For `mark` and `exclude` every page
with hidden glyphs also gets a warning on stderr, `page N: K hidden glyphs (invisible render mode: K)`, whether or not
`--show-issues` is given; `--silent` suppresses it. Text whose visibility PdfKit cannot decide from the content alone
(soft masked text, text under a blend mode it cannot evaluate, and white or black text over a picture or shape it cannot
see through) is not hidden: every value keeps it, `mark` does not wrap it, and for `mark` and `exclude` every page that
has some gets a second warning, `page N: K glyphs with undetermined visibility (soft masked: K); render the page to
check`. Undetermined means PdfKit cannot decide from the content alone; render the page to check. If the output goes to
a language model, use `exclude` (see the
security note under *Hidden Text and Optional Content*); no warning is not proof that all text is visible.

`--annotations` adds the text of annotations, which is not part of the page content: the answers of a filled-in form,
free text notes, and stamps. It takes a comma-separated list of `widgets` (form fields), `freetext`, `stamps`, `others`
(every other annotation except popups), or `all`, and is off by default, so the output stays what it was. After the text
of each page and a blank line, each annotation that has text gets one line: `[field Name] value` for a form field and
`[FreeText] text` or `[Stamp] text` for the others; line breaks and other control characters in the text are shown as
spaces, so a value cannot forge another line. The lines are never part of the reading order. A form field without a
usable appearance, or whose form asks viewers to regenerate the appearances, is shown with its value; the value of a
password field is never printed. With `--raw` the text of each annotation follows the page text as a plain line. The
issues of the annotation pass are listed with `--show-issues`. Use `info` first to see whether a file has a form.

`pdfkit structure <file>` prints the tag tree as an indented list: the structure type (`Type -> Standard` when a role
map changes it), the language, alternate description, and actual text where present, and a snippet of the text of the
element. It ends with the artifacts (headers, footers, and other decoration) counted by type. A file without tags gets a
message and exit code 0.

## Changing Files

`pdfkit merge -o <out> <file>[:ranges] ...` copies the pages of the inputs, in the order given, into a new file. A file
name followed by a colon and a page-range list takes only those pages, as in `a.pdf:1-3,5`. The new file keeps the pages
with their content and resources, and what belongs to them: the bookmarks that lead to the copied pages, the form fields
of their widgets, and the tag structure of their content. A form field whose name is already used gets a numeric suffix
(`Name_2`), a signature field is copied empty because a signature cannot survive a merge, and the document information
is taken from the first input. `--no-outlines`, `--no-forms`, `--no-structure`, and `--no-info` leave the matching
feature out. Named destinations and links on pages that were not copied are not adjusted, and tag structure inside form
XObjects is not carried.

`pdfkit pages <file> -o <out> (--select <list> | --delete <list> | --rotate <entries>)` changes the pages of one file.
Exactly one operation is given per run, so every page number refers to the input; to combine operations, run the command
again on its output. `--select` keeps the listed pages in the listed order and may repeat a page, `--delete` removes
pages (not all of them), and `--rotate` turns pages clockwise: the entries are `angle:pages` with the angle 90, 180, or
270, as in `90:2-5,180:7`, and the angle is added to the rotation the page has. Bookmarks, form fields, and tag
structure follow the pages: `--delete` takes those of the removed pages with them, and `--select` keeps those of the
selected pages unless `--no-outlines`, `--no-forms`, or `--no-structure` leaves a kind out.

`pdfkit metadata <file>` prints the document information and whether the file has XMP metadata. With `--set Key=Value`
(repeatable), `--remove Key` (repeatable, applied first), or `--xmp <file.xml>` it needs `-o <out>` and writes a new
file. `--xmp-out <file.xml>` writes the XMP metadata of the file to an XML file. The keys `Title`, `Author`, `Subject`,
`Keywords`, `Creator`, `Producer`, `CreationDate`, `ModDate`, and `Trapped` are matched without regard to case; other
keys are custom text entries. `Trapped` takes `True`, `False`, or `Unknown`, and `--remove Trapped` removes it. Dates
are in ISO 8601: `yyyy-MM-dd`, or `yyyy-MM-ddTHH:mm[:ss[.fraction]]` with an optional `Z` or offset such as `+01:00`
(read as UTC without one), as in `2026-12-10T10:46:49Z`; other formats are rejected. `--xmp-out` may not name the input
file, like any output.

`pdfkit decrypt <file> --password <text> -o <out>` writes a copy without encryption. Use it only on files that you are
allowed to open and change.

## Checking Files

`pdfkit verify <file> [--trust <root.cer>]...` prints one block for each signature and document timestamp: the field,
the signer, the time, the SubFilter, whether the signature is intact, whether it is trusted, the revision it covers, how
later changes are classified and whether they are permitted, the timestamp, and any issues; it ends with whether the
verification covered the whole document. With `--trust`, the certificate chain of each signer must lead to one of the
given certificates (DER files, or PEM files with one or more certificates; revocation is not checked); without it, trust
is not evaluated. The exit code is 0 only when the file has at least one signature, the verification was complete, every
signature is intact, and, with `--trust`, trusted.

`pdfkit check-ua <file>` runs the PDF/UA checks of the library and prints one line per issue, with the page where there
is one and the stable code of the issue (for example `pdfua.missing-title`). The exit code is 0 when there are no issues
and 1 otherwise; a clean result shows that the tested rules hold and is not a complete conformance certificate.

`pdfkit check-pdfa <file> [--level <level>] [--password <text>]` runs the PDF/A checks of the library (`PdfAChecker`)
and prints which level it checked (`Checked as PDF/A-2b (claimed by the XMP metadata)`), then one line per issue as
`{Kind}: {Message} ({code})` (for example `pdfa.missing-output-intent`). Without `--level` it checks the level the XMP
metadata claims; `--level` names one (`1a`, `1b`, `2a`, `2b`, `2u`, `3a`, `3b`, `3u`, `4`, `4e`, or `4f`, with or
without the `A` or `PDF/A-` prefix, in any case). This version checks PDF/A-1, PDF/A-2, PDF/A-3, and PDF/A-4 (with 4e
and 4f); a claim of another part is reported as `UnsupportedConformance` and nothing else is checked, so a file
that was not checked never looks clean. A file with no PDF/A claim is reported as `MissingIdentification` and also
checked as PDF/A-3b. The exit code is 0 when there are no issues and 1 otherwise. It checks common violations of the
level only and **is not a conformance validator**: the output says so on every run, and a clean result does not show
that the file conforms. Use veraPDF (<https://verapdf.org>) to validate or certify PDF/A conformance.

## Qualifying the Tool

`pdfkit --validate` runs a self-test for each command on small documents that it generates itself, and a self-test that
an output that is a hard link to its input is refused, and exits 0 when all pass; the hard-link self-test is reported as
skipped, with the reason, on a machine that cannot create a hard link. Add `--results <file>` to save the results as a
TRX or JUnit file. No fixture files, network access, or installed
certificates are needed.

# Library Usage

The library reads, creates, edits, draws, extracts, and saves PDF documents. Its consumer-facing types (`PdfDocument`,
`PdfPage`, `PdfRectangle`, `PdfPageSize`, `PdfDocumentInfo`, `PdfDate`, `PdfRevision`, `PdfSaveOptions`,
`PdfSaveResult`, the content types such as `PdfContentBuilder`, `PdfColor`, `PdfMatrix`, and `PdfContentOperation`, the
fonts `PdfFont`, `PdfStandardFont`, and `PdfDocumentFont`, `PdfImage`, the interpretation and extraction types such as
`PdfContentInterpreter`, `PdfTextExtractor`, and `PdfImageExtractor`, the annotation types, and the exceptions) are in
the `DemaConsulting.PdfKit` namespace, and the PDF object model (`PdfDictionary`, `PdfStream`, and the other object
types) is in `DemaConsulting.PdfKit.Objects`. The first sections below read documents and extract their content;
*Creating a Document* and the sections after it write them, and *Writing Page Content* and the sections after it draw
on their pages.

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

// From a MemoryStream, opting in to sharing its buffer: no copy is made (see below)
using var memory = new MemoryStream();
using (var file = File.OpenRead("report.pdf"))
{
    file.CopyTo(memory);
}

memory.Position = 0;
using var shared = PdfDocument.Open(memory, password: null, new PdfOpenOptions { ShareMemoryStreamBuffer = true });

// From memory: the bytes are used without copying, so do not change them while the document is in use
var bytes = File.ReadAllBytes("report.pdf");
using var fromBytes = PdfDocument.Open(bytes);
```

Every `Open` takes an optional password for an encrypted document (see *Encrypted Documents*). The stream method
`Open(Stream, string?, PdfOpenOptions?)` with `ShareMemoryStreamBuffer` set is an opt-in that avoids copying a large
file out of a `MemoryStream`. With the option set, and a `MemoryStream` whose buffer is visible (`TryGetBuffer`
succeeds: a stream created with `new MemoryStream()` or with `publiclyVisible: true`), the document reads the stream's
own buffer from its current position to its end in place, and leaves the stream's position unchanged. The ownership rule
is the one for `byte[]` and `ReadOnlyMemory<byte>`: do not write to the stream, change its length, or otherwise modify
its buffer while the document is in use. You may close the stream. Any other stream (and any `MemoryStream` with a
hidden buffer) is copied as before, so `Open` keeps its contract that the stream may be reused as soon as it returns.
The document reports its versions and its state:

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

Every `Open` takes a third, optional argument, a `PdfOpenOptions` (`Open(path, password, options)`, and the same for a
`byte[]`, a `ReadOnlyMemory<byte>`, and a `Stream`); `null` means `PdfOpenOptions.Default`. The options are
`ValidatePages`, which checks the pages right after opening so that `Issues` is complete at once (see *Document Issues
and Damaged Files*), and `ShareMemoryStreamBuffer`, described above, which only the `Stream` method uses. Both default
to `false`. The password stays a parameter of its own: pass `null` for none, or name the argument
(`Open(path, options: options)`). A `byte[]` is converted to `ReadOnlyMemory<byte>`, so there is no separate array
method. The options also choose the document's resource limits, described next.

### Choosing the Resource Limits of a Document

Opening and reading a document spends memory and time on its object model, and the library bounds that spend so that a
small hostile file cannot exhaust either. The bounds are the defaults of five limits in `PdfOpenOptions`; a host that
accepts large documents it trusts can raise them, and a host that reads untrusted files can lower them, instead of
rejecting files before it opens them:

```csharp
using DemaConsulting.PdfKit;

// A very large, trusted catalog: allow 64 Mi values and more than the default number of objects
var options = new PdfOpenOptions
{
    MaxParsedValues = 64L * 1024 * 1024,
    MaxCrossReferenceEntries = 16_000_000,
};
using var large = PdfDocument.Open("catalog.pdf", password: null, options);

// An untrusted upload: a smaller budget than the default
using var upload = PdfDocument.Open("upload.pdf", password: null, new PdfOpenOptions { MaxParsedValues = 1_000_000 });
```

- `MaxParsedValues` (default 16,777,216; range 1 to 1,073,741,824): the values the document's objects hold, in units of
  about 50 bytes; an object beyond the budget is refused.
- `MaxObjectStreamCacheBytes` (default 536,870,912, 512 MiB; range 0 to 17,179,869,184, 16 GiB): the decoded object
  streams kept in memory, least recently used evicted; 0 keeps none.
- `MaxDecodedObjectStreamBytes` (default 4,294,967,296, 4 GiB; range 0 to 274,877,906,944, 256 GiB): the total decoded
  size of all object stream decodes for the document; beyond it no further object stream is decoded.
- `MaxObjectStreamBytes` (default 536,870,912, 512 MiB; range 1 to 2,000,000,000): the decoded size of one object
  stream.
- `MaxCrossReferenceEntries` (default 8,388,608; range 1 to 67,108,864): the entries one cross-reference section may
  define; a larger section is unreadable, so the document is repaired by scanning.

Each limit is checked when you set it: a value outside its range throws `ArgumentOutOfRangeException` from the
initializer, and the maximums are the largest values the library supports. The defaults are the limits of earlier
releases, so a document opened without options, or with options that set none, behaves exactly as before. A document
that exceeds a limit fails with a `PdfFormatException` whose message names the library's resource limit, except an
entry limit, which makes the library rebuild the cross-reference table (`IsRepaired` is then `true`). Raising a limit
raises the memory a document can use: each parsed-value unit is about 50 bytes, so the default allows roughly 0.8 to
0.9 GiB of parsed objects. The limits cover the object model only; the content of a page is limited by the arguments
and options of the content methods (see *Content Operations*), and the depth of nesting is fixed.

## Pages

`Pages` lists the pages in document order, and `PageCount` is its length. The page tree is walked once, on first
access, and each page carries the effective values of the inheritable attributes: a page that does not define
`/MediaBox`, `/CropBox`, `/Rotate`, or `/Resources` takes it from the nearest ancestor that does. A damaged page tree
does not make `Pages` throw (the first release threw `PdfFormatException`): the pages that can be read are returned, a
document without a usable page tree has none, and `Issues` says what was skipped. Code that caught the exception to
detect an invalid document should check `Issues` (or call `ValidatePages`) instead. The signature library does so
for the revisions it analyzes (a damaged page tree makes the analysis of that revision truncated, as it was when
reading the pages threw). `PdfLayoutAnalyzer`, and the `pdfkit` commands that read pages (`text`, `info`, `merge`)
work with the pages that can be read and do not report the damage; check `Issues` first when that matters.

### Page Labels

Printed page numbers rarely equal the position of a page in the file: front matter is numbered with Roman numerals, the
body restarts at 1, an appendix has a prefix. `GetPageLabel(index)` gives the label of a page as a viewer shows it, and
`PdfPage.Label` gives the same for a page you hold; `TryGetPageIndex(label, out index)` finds the first page that has a
label. A document without page labels labels its pages with their decimal page numbers, so the calls work for every
document:

```csharp
using DemaConsulting.PdfKit;

using var document = PdfDocument.Open("book.pdf");
foreach (var page in document.Pages)
{
    Console.WriteLine($"page {page.Index + 1}: {page.Label}");
}

if (document.TryGetPageIndex("iv", out var index))
{
    Console.WriteLine($"label iv is page {index + 1}"); // label iv is page 4
}

// page 1: i
// page 2: ii
// ...
```

`PageLabels` is the snapshot (never null: `IsPresent` is `false` when the catalog has no `/PageLabels` number tree, and
the list is then empty): a read-only list of
`PdfPageLabelRange` records in order of start page, each with the `StartPageIndex`, the `Style`
(`PdfPageLabelStyle`: `DecimalArabic`, `UpperRoman`, `LowerRoman`, `UpperLetters`, `LowerLetters`, or `None`), the
`Prefix`, and the `FirstNumber`. The number of a page is the range's first number plus the page's distance from the
start of the range. Roman numerals use the subtractive notation; letters count A to Z, then AA to ZZ. A range without a
style labels each of its pages with its prefix alone, so labels can repeat, and the reverse lookup returns the first
page. A page before the first range (a file whose first range does not start at the first page) has its decimal page
number. Comparisons are ordinal.

Reading never throws for a damaged tree: a range that cannot be read is skipped or read with defaults and reported in
`PageLabels.Issues` (kind `MetadataDefect`), and the number tree, the number of ranges (100,000), the prefix length
(1,024 characters), and the length of a Roman or letter numeral (a larger number is written in decimal digits) are
bounded, with `IsTruncated` and a `LimitReached` issue when a limit cuts the reading short. The snapshot does not
follow later edits of the document, in particular not the insertion or removal of pages.

### Writing Page Labels

`document.SetPageLabels(ranges)` writes the page labels of a document, from the same `PdfPageLabelRange` records the
reader returns: the start page, the style, the prefix, and the first number of each range. For a book with Roman front
matter, a decimal body, and an appendix:

```csharp
using DemaConsulting.PdfKit;

using var document = PdfDocument.Create();
for (var index = 0; index < 8; index++)
{
    document.AddPage(PdfPageSize.A4);
}

document.SetPageLabels(
[
    new PdfPageLabelRange(0, PdfPageLabelStyle.LowerRoman, null, 1),         // i, ii
    new PdfPageLabelRange(2, PdfPageLabelStyle.DecimalArabic, null, 1),      // 1 to 5
    new PdfPageLabelRange(7, PdfPageLabelStyle.UpperLetters, "Appendix ", 1), // Appendix A
]);

Console.WriteLine(document.Pages[7].Label);    // Appendix A
document.Save("book.pdf");
```

The labels take effect at once: `PageLabels`, `GetPageLabel`, `TryGetPageIndex`, and `PdfPage.Label` show them before
the document is saved. The first range must start at page 0 (so that every page has a label), the start pages must be
strictly ascending, each first number must be at least 1, and a prefix may have at most 1,024 characters; an invalid
list throws (`ArgumentException` or `ArgumentOutOfRangeException`) and changes nothing. The ranges are not checked
against the page count, so labels can be set before the pages are added. The new labels replace the labels the document
has, in a full save and in an incremental update (`PdfSaveMode.Incremental`), which keeps the original bytes;
`document.RemovePageLabels()` removes them, which leaves the decimal page numbers. The number tree is one node for up to
32 ranges and a balanced tree beyond that.

### Reading the Outline

`PdfDocument.Outline` gives the outline (the bookmarks) of the document: the author's own table of contents. For an
untagged document it is the best evidence of its headings, with the title, the level, and the target page of each.
It is a read-only list of the top-level `PdfOutlineItem` objects; `Descendants()` walks every item depth first, an
item before its children, which is reading order:

```csharp
using DemaConsulting.PdfKit;

using var document = PdfDocument.Open("manual.pdf");
foreach (var item in document.Outline.Descendants())
{
    var page = item.PageIndex is { } index ? $"  (page {document.GetPageLabel(index)})" : string.Empty;
    var style = item.IsBold ? " [bold]" : string.Empty;
    Console.WriteLine($"{new string(' ', item.Level * 2)}{item.Title}{page}{style}");
}

// Introduction  (page 1)
//   Background  (page 2)
// Findings  (page 3)
```

Each item has its `Title` (decoded as a PDF text string), `Level` (0 for the top level), `Children`, `IsOpen` (the
bookmark is shown expanded), `Color` (red, green, and blue from 0 to 1, or `null`), `Style` (`PdfOutlineItemStyles`:
`Bold` and `Italic`, also as `IsBold` and `IsItalic`), and its `Dictionary`. `Destination` is the resolved
`PdfDestination` of the item: its `/Dest` (explicit or named) or, when it has none, the destination of a go-to action;
`PageIndex` is its page. `Action` is the item's `/A` action as for links (see *Annotations and Links*), so an item that
opens a web address has a `PdfUriAction` and no destination. A name that is not found gives an unresolved destination.

An outline without items is empty, never `null`. Reading never throws for a damaged outline: each item is read once, so
a cycle or a shared item ends its list, a link that leads to nothing ends its list, and every such defect is reported in
`Outline.Issues` (kind `MetadataDefect`). The items (100,000), the levels (64), and the length of a title (4,096
characters) are bounded, with `IsTruncated` and a `LimitReached` issue (`OutlineItems` or `OutlineDepth`) when a limit
cuts the reading short. The snapshot is read once, safely from several threads, and does not follow later edits of the
document.

### Writing an Outline

`PdfDocument.OutlineBuilder` writes the outline (bookmarks) of a document, for example from the headings of a generated
document. `Add(title, destination)` adds a top-level item and returns it; the item's own `Add` nests items under it. A
destination is a `PdfDestinationTarget`: a page with a view (`Fit`, `Position` with a point and magnification,
`FitWidth`, `FitHeight`, `FitRectangle`, and the bounding-box variants), or `Named(name)` for a named destination (see
*Named Destinations and Links to Them*). An item can be open (`isOpen`, which has an effect for an item with children),
and can have a bold or italic `Style` and an RGB `Color`:

```csharp
using DemaConsulting.PdfKit;

using var document = PdfDocument.Create();
var first = document.AddPage(PdfPageSize.A4);
var second = document.AddPage(PdfPageSize.A4);

var chapter = document.OutlineBuilder.Add("Chapter 1", PdfDestinationTarget.Fit(first), isOpen: true);
chapter.Add("Section 1.1", PdfDestinationTarget.Position(first, left: 72, top: 500));
var section = chapter.Add("Café", PdfDestinationTarget.FitWidth(second, top: 700));
section.Style = PdfOutlineItemStyles.Bold;
section.Color = PdfColor.FromRgb(0.8, 0, 0);
document.OutlineBuilder.Add("Appendix", PdfDestinationTarget.Fit(second));

document.Save("outlined.pdf");
```

Nothing is written until the document is saved or `document.Outline` is read, which then includes the written items.
Titles are written as PDF text strings (PDFDocEncoding when every character fits, UTF-16 otherwise), and each item with
children gets the `/Count` that tells a viewer how many items to show, positive for an open item and negative for a
closed one. By default the items are appended after the last top-level item of the outline a document already has, which
makes the builder safe for a file you open and modify, also in an incremental update (`PdfSaveMode.Incremental`), which
keeps the original bytes and any signature; call `OutlineBuilder.Replace()`, before the first save, to
replace the existing outline instead (a replacement without items removes it). The builder refuses nesting deeper than
64 levels and more than 100,000 items, the limits the reader applies, and a destination whose page belongs to another
document.

### Named Destinations and Links to Them

A named destination gives a place in the document a name, so that an outline item, a link, or an action can lead to it
without holding the page. `PdfDocument.NamedDestinationBuilder.Add(name, destination)` registers a name for a page with
a view (`PdfDestinationTarget`, as for the outline); `Set` registers it and replaces a name that is already registered,
and `Contains`, `Count`, and `Names` tell what is registered. `PdfDestinationTarget.Named(name)` leads an outline item
to a name, and `page.AddLinkAnnotation(rectangle, PdfDestinationTarget.Named(name), contents, quadPoints)` adds a link
annotation to it. A name does not have to be
registered before it is used:

```csharp
using DemaConsulting.PdfKit;

using var document = PdfDocument.Create();
var contents = document.AddPage(PdfPageSize.A4);
var chapter = document.AddPage(PdfPageSize.A4);

document.NamedDestinationBuilder.Add("chapter-1", PdfDestinationTarget.Position(chapter, left: 72, top: 760));
document.OutlineBuilder.Add("Chapter 1", PdfDestinationTarget.Named("chapter-1"));
contents.AddLinkAnnotation(new PdfRectangle(72, 700, 160, 714), PdfDestinationTarget.Named("chapter-1"), "Chapter 1");

document.Save("linked.pdf");

// Reading it back: the link's destination has the name and the page it leads to
using var reopened = PdfDocument.Open("linked.pdf");
var link = (PdfLinkAnnotation)reopened.Pages[0].GetAnnotations()[0];
var destination = ((PdfGoToAction)link.Action!).Destination!;
Console.WriteLine($"{destination.Name} -> page {destination.PageIndex + 1}");    // chapter-1 -> page 2
```

The names are written into the catalog's `/Names /Dests` name tree when the document is saved, and also when a named
destination is looked up, so a link or outline item read from the same document already finds them. The names are
written as text strings (PDFDocEncoding when every character fits, UTF-16 otherwise), in ascending byte order, as one
node for up to 32 names and otherwise as a balanced tree of nodes of at most 32 names with `/Kids` and `/Limits`. Names
the document already has are kept, and a name registered with `Set` replaces an existing one, in a full save and in an
incremental update (`PdfSaveMode.Incremental`), which keeps the original bytes. For a tagged document, tag the link like
any other (see *Links and Annotations*): the checker accepts it as it does a link to a URI or a page.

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
streams. The result is the page description in the PDF content syntax; `GetContentOperations()` parses it into
operations (see *Content Operations*), and `PdfTextExtractor` extracts its text (see *Extracting Text*). The joined
content is limited to 64 MiB by default (it was 512 MiB in 0.1.0-beta.2), the same as the default `MaxContentBytes` of
the content interpreter, so a page that names a decompression bomb many times is reported as a `PdfFormatException`
instead of exhausting memory. The limit is enforced while decoding, so a bomb is refused without being inflated. To
choose another limit, pass it: `GetContentData(maxBytes)` and `ReadContentOperations(maxBytes)` throw
`PdfFormatException` (code `limit.decoded-size`) when the joined content (separators included) would be larger, and
`ArgumentOutOfRangeException` for a negative limit. When you read files you do not trust, pass a limit that fits your
use, for example `page.GetContentData(8 * 1024 * 1024)`. `GetContentStreams()` returns the streams themselves, and
`Resources` is the effective resource dictionary, with the fonts, images, and other named resources the content uses:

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

// A custom entry, as text (null when absent or not a string)
var department = info.FindText("Department");

// All custom text entries, in file order, and a date as the text it is stored as
foreach (var (key, text) in info.GetCustomEntries())
{
    Console.WriteLine($"{key}: {text}");
}

var rawCreated = info.FindText("CreationDate"); // "D:20240131154500+01'00'"
```

`SetCustomEntry(key, value)` sets a custom entry as a text string and removes it when `value` is `null`; the nine
entries that have a property (including `Trapped`) are set through their properties, and `SetCustomEntry` refuses them
with `ArgumentException`. `Trapped` is a `PdfTrapped?` (`False`, `True`, or `Unknown`; `null` when absent or not
recognized). It is stored as the name the PDF specification defines, older boolean and text values still read, and
setting `null` removes it; when you write PDF/A, it is also written to the XMP metadata as `pdf:Trapped`:

```csharp
info.Trapped = PdfTrapped.False;
if (info.Trapped == PdfTrapped.True)
{
    Console.WriteLine("The document is trapped.");
}
```

For an
entry that is not text, edit `info.Dictionary`, the document's own dictionary, directly (see *Working with the Raw
Object Graph*):

```csharp
info.SetCustomEntry("Department", "Legal");
info.SetCustomEntry("Reviewed", null); // removes the entry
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

`Language` is the document language, the catalog's `/Lang` entry (for example `en-US`), or `null` when the entry is
absent, empty, or not a string; the value is not checked to be a valid language tag:

```csharp
Console.WriteLine(document.Language ?? "(no language)"); // en-US
```

## Low-Level Objects

Everything else in the file is available through the object model. `Catalog` is the root of the document's object
hierarchy and `Trailer` the trailer dictionary of the newest revision. A dictionary value may be stored directly or
as an indirect reference, so pass the document to the typed accessor `Get<T>`: it follows references and returns
`null` when the entry is missing or has another type. `Resolve` and `Resolve<T>` follow a reference you already have,
and `GetObject` loads an indirect object by its number and generation. These members (`Catalog`, `Trailer`,
`GetObject`, `AddObject`, `SetObject`, and the low-level types `PdfRevision`, `PdfSaveResult`, and `PdfByteRange`) are
the documented low-level access of the library; the chapter *Working with the Raw Object Graph* states their contract:

```csharp
using DemaConsulting.PdfKit;
using DemaConsulting.PdfKit.Objects;

using var document = PdfDocument.Open("report.pdf");

// Typed lookups that follow references
var language = document.Catalog.Get<PdfString>("Lang", document)?.ToText();   // "en-US", or null
var pageMode = document.Catalog.Get<PdfName>("PageMode", document)?.Value;    // "UseOutlines", or null (see also document.PageMode)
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
encrypted document); `GetDecodedData(document)` applies every filter and returns a new array. The output of each filter
is limited to 64 MiB by default (it was 512 MiB in 0.1.0-beta.2), and a larger stream is refused with a
`PdfFormatException` while it is being decoded, without being inflated; `GetDecodedData(document, maxBytes)` takes
the limit as an optional argument (for untrusted files, pass what your use needs). `FlateDecode` (with PNG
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

The buffers the decoders use are pooled in a private pool that keeps at most about 16 MiB between decodes (8 arrays of
each power-of-two size up to 1 MiB); the chunks of a larger decode are released to the garbage collector when the decode
ends, successfully or not, so a 256 MiB decode does not keep hundreds of megabytes resident (in 0.1.0-beta.4 the
shared array pool did until it trimmed). While a decode runs it holds what it has produced, up to the output limit.

## Encrypted Documents

A document encrypted with the Standard security handler opens with its user password or its owner password. Without
a password, `Open` tries the empty password, which opens the many documents that restrict only permissions:

```csharp
using var document = PdfDocument.Open("protected.pdf", "secret");
Console.WriteLine(document.IsEncrypted); // True
```

Revisions 2 to 6 are supported: RC4 with 40-bit to 128-bit keys, AES-128, and AES-256, including named crypt filters and
unencrypted metadata. Strings and streams are decrypted as they are loaded, so the rest of the API works as for an
unencrypted document. A wrong or missing password throws `PdfPasswordException`; other security handlers, such as the
public-key handlers, throw `PdfUnsupportedFeatureException`. An AES-256 document (revision 5 or 6) whose `/O` or `/OE`
entry is missing or too short still opens with its user password (the owner password is then refused, as the owner check
needs those entries); earlier versions rejected such a document as malformed. PdfKit does not enforce the permissions in
`/P`; `document.Encryption` reports them, with the rest of the encryption details, so that an application that must
honor them can decide what to allow (see *Encryption Details* below).

### Encryption Details

`PdfDocument.Encryption` is `null` for a document that is not encrypted and for a created document. For an opened,
encrypted document it is a `PdfEncryptionInfo`:

```csharp
using var document = PdfDocument.Open("protected.pdf", "secret");
var encryption = document.Encryption!;
Console.WriteLine($"{encryption.Algorithm} {encryption.KeyLengthBits}-bit, V{encryption.Version} R{encryption.Revision}");
Console.WriteLine($"Opened with: {encryption.Credential}");
if (!encryption.Permissions.HasFlag(PdfPermissions.Copy))
{
    Console.WriteLine("The owner does not allow copying text.");
}
```

- `Filter` and `SubFilter`: the security handler name (always `Standard` for a document PdfKit opens) and the optional
  sub-filter.
- `Version` and `Revision`: the `/V` and `/R` values; `KeyLengthBits`: 40 to 128 for RC4, 128 for AES-128, 256 for
  AES-256.
- `Algorithm` (`PdfEncryptionAlgorithm`: `None`, `Rc4`, `Aes128`, `Aes256`), summarized from the crypt filters; and
  `StringMethod`, `StreamMethod`, and `EmbeddedFileMethod` (`PdfCryptMethod`: `None`, `Rc4`, `AesV2`, `AesV3`).
- `EncryptMetadata`: false when the metadata stream is stored in the clear.
- `Permissions` (`PdfPermissions` flags: `Print`, `Modify`, `Copy`, `Annotate`, `FillForms`, `AccessibilityExtract`,
  `Assemble`, `HighQualityPrint`) decoded from `/P`, and `RawPermissions`, the `/P` value as a signed 32-bit integer.
  The flags tell what the owner allows a user who opened the document with the user password; PdfKit reports them and
  does not enforce them, and a document opened with the owner password is not restricted by them.
- `Credential` (`PdfEncryptionCredential`): `EmptyUserPassword`, `UserPassword`, or `OwnerPassword`, whichever
  authenticated. No keys or password data are exposed.

### Encrypting Documents

A full save writes an encrypted file when `PdfSaveOptions.Encryption` is set. The options type is
`PdfEncryptionOptions`, created with one factory per scheme and changed with `with`:

```csharp
using DemaConsulting.PdfKit;

using var document = PdfDocument.Open("report.pdf");

// AES-256: the user password opens the file; the owner password opens it without restrictions
var options = new PdfSaveOptions
{
    Encryption = PdfEncryptionOptions.Aes256(
        userPassword: "read-only-password",
        ownerPassword: "long-random-owner-password",
        permissions: PdfPermissions.Print | PdfPermissions.AccessibilityExtract),
};
document.Save("report-protected.pdf", options);

// The file opens with either password; PdfKit reports the permissions and does not enforce them
using var protectedCopy = PdfDocument.Open("report-protected.pdf", "read-only-password");
Console.WriteLine(protectedCopy.Encryption!.Algorithm);   // Aes256

// A file that anyone can open but whose metadata search tools can read without a password
var open = PdfEncryptionOptions.Aes256(userPassword: "", ownerPassword: "owner", encryptMetadata: false);
```

- **Defaults.** `PdfEncryptionOptions.Default` is AES-256 with empty passwords and every permission: the file is
  encrypted but anyone can open it, so set a password with `with` before relying on it. A `null`
  `PdfSaveOptions.Encryption` (the default of the save options) writes no encryption.
- **Schemes** (`PdfEncryptionScheme`, the `Scheme` property): `Aes256` (the default and the choice for new files:
  AES-256, `/V` 5, `/R` 6, with the SHA-256, SHA-384, and SHA-512 password hash of ISO 32000-2), `Aes128` (`/V` 4, `/R`
  4, for readers that predate AES-256), and the **legacy** schemes `LegacyRc4Key128` (`/V` 2, `/R` 3) and
  `LegacyRc4Key40` (`/V` 1, `/R` 2).
- **Security guidance.** Use `Aes256`. RC4 and the MD5-based key derivation of revisions 2 to 4 are cryptographically
  broken, and a 40-bit key can be searched exhaustively in seconds, so a file written with `LegacyRc4Key40` or
  `LegacyRc4Key128` gives no real protection; they exist for compatibility with very old readers and for building test
  fixtures. `Aes128` encrypts with AES but derives its keys from the passwords with MD5. Whatever the scheme, the
  protection is only as strong as the passwords: choose long, random passwords, give the owner password a value that is
  different from the user password (when it is `null` or empty, the user password is also the owner password, and an
  empty user password means that everyone can open the file), do not hard-code or log passwords (the `ToString` of the
  options shows whether a password is set, never its value), and remember that the permissions are advice that
  conforming readers follow, not enforcement.
- **Passwords.** `UserPassword` (empty by default) opens the file; `OwnerPassword` opens it without the restrictions of
  `Permissions`. For `Aes256` a password is any text (normalized and cut at 127 UTF-8 bytes). For the other schemes it
  is written in PDFDocEncoding and only its first 32 bytes count; a character PDFDocEncoding cannot represent makes the
  save throw `ArgumentException`.
- **Permissions.** `Permissions` (`PdfPermissions`, `All` by default) are the operations that the user password allows.
  PdfKit sets the reserved bits of `/P` as the standard requires: bits 1 and 2 clear, bits 7, 8, and 13 to 32 set.
- **Metadata.** `EncryptMetadata` (`true` by default) says whether the XMP metadata streams are encrypted. With `false`
  (AES schemes only; `ArgumentException` for RC4) they stay readable without a password and are marked with the
  `/Identity` crypt filter, as the standard requires.
- **What is encrypted.** Every string and stream, with a random 16-byte initialization vector for each AES string and
  stream (and a per-object key for the schemes before AES-256). The encryption dictionary, the trailer's `/ID`,
  cross-reference streams, and the `/Contents` of a signature dictionary stay in the clear. A document without `/ID`
  gets a random one (the keys of the schemes before AES-256 depend on it). The `AES256` file key and every salt are
  random, so two saves of the same document differ.
- **Object streams.** With `UseObjectStreams` the objects are not encrypted one by one; the object streams are
  encrypted, as the standard says.
- **Replacing protection.** Saving an already encrypted document with `Encryption` writes a copy protected anew (its
  objects are held decrypted); without `Encryption` and without `RemoveEncryption` the save is refused.
- **Refusals.** `Encryption` applies to full saves only and cannot be combined with `RemoveEncryption`
  (`ArgumentException`). An incremental save of an encrypted document is refused with
  `PdfUnsupportedFeatureException` (`encryption.unsupported-write`). A document for which `EnablePdfA` was called cannot
  be saved with `Encryption`, because PDF/A forbids encryption (`PdfUnsupportedFeatureException`,
  `encryption.pdfa-forbidden`).
- **Signing.** A signature covers exact bytes, so saving a signed document in full with `Encryption` changes the bytes
  and invalidates its signatures, and the signing library does not sign encrypted documents (see *Digital Signatures*).

The `pdfkit` tool has a `decrypt` command and no `encrypt` command; encrypt in code, where the passwords come from a
secret store rather than from a command line.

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

`Revisions.EndOffset` cuts a file at the end of a revision: the bytes before it are the document as it was then, which
for a signature is the document as the signer saw it (see *The Document as It Was Signed* in *Working with the Raw
Object Graph*).

The scan reads the file token by token between objects, so decoy text such as the name `/3` followed by `0 obj`, a
commented `% 3 0 obj`, or a string holding a header is never taken for an object, and a header whose parts are separated
by a comment (`3 0 % note` then `obj`) is found. When the file holds several trailers, `/Encrypt` and `/ID` are taken
only from the trailer that supplied `/Root`: a plain newest revision is no longer decrypted with the settings of an
older trailer (a behavior change from 0.1.0-beta.1, which could return garbage for such files). A later definition of an
object replaces an earlier one, as an incremental update would. When a stream's `/Length` is wrong, its data ends at the
first `endstream` that is followed by `endobj`, so the word `endstream` inside the data no longer cuts it short, and a
comment between the data and `endstream` no longer defeats a correct `/Length`. A real `endstream` glued to the data
(with no whitespace before it) after a false `endstream` also ends the stream when it is followed by `endobj` and the
next object has a stream of its own, so the stream does not swallow the next object.

### Document Issues and Damaged Files

Reading tolerates damage where the intent is clear, so a document that opens and reads is not necessarily intact.
`PdfDocument.Issues` lists what was tolerated as `PdfIssue` values, the same type that text and image
extraction use, so that a clean document can be told from one that lost pages, content, or objects:

```csharp
using var document = PdfDocument.Open("scan.pdf", password: null, new PdfOpenOptions { ValidatePages = true });
foreach (var issue in document.Issues)
{
    Console.WriteLine($"{issue.Kind} ({issue.Severity}): {issue.Message}");
}
```

The kinds, all in `PdfIssueKind` (which is not exhaustive: handle kinds you do not know):

- `PageTreeCycle`: a page tree node is reached a second time (a cycle, or a node listed twice) and is skipped. Typed
  members: `ObjectId`; context `parent`.
- `SkippedPageTreeNode`: kids of a node are not dictionaries (including references to missing objects) or cannot be
  loaded; one issue per parent node. Typed members: `ObjectId` of the parent and `Count` of kids; context
  `notDictionary`, `loadFailed`, and `firstKidIndex`.
- `LimitReached`: a branch deeper than 64 levels (or than the stack allows) is pruned. Typed members: `LimitName`
  `PageTreeDepth` and `LimitValue`.
- `PageAccessFailure`: the catalog has no page tree, or the tree or a node cannot be loaded; the pages read so far are
  kept.
- `PagesNotRecoverable` (code `pages.none-recoverable`, severity `Error`): no page could be recovered although the
  document is not empty on purpose: the page tree declared pages (`/Count` above zero) or listed kids, or the page
  access failed (the catalog or the `/Pages` root cannot be read, or the walk failed before it found a page), so the
  document lost every page it had. It is recorded next to the more specific issue (such as `PageAccessFailure`) and is
  never dropped by the issue limit. See *Telling a Lost Document from an Empty One* below.
- `InvalidPageContents`: a `/Contents` entry is a dangling reference, not a stream, or cannot be loaded; reported by
  `ValidatePages`. Typed members: `PageIndex` and `ObjectId`; context `entry`.
- `ReplacedObject`: a repaired file defines an object more than once, and the later definition replaces the earlier.
  Typed members: `ObjectId`; context `earlierOffset` and `laterOffset`; `Count` on the summary issue.
- `ConflictingTrailers`: the trailers of a repaired file that name the same root disagree on `/Encrypt` (for example a
  later trailer without it after a table whose trailer has it); the trailer that decides is the newest one naming the
  root, so the document is read as plain or encrypted accordingly. Context `encrypt` is `applied` or `ignored`.
- `IssueLimitReached`: the issues of a kind were capped (100 for the page tree, 1000 for page content). Typed members:
  `LimitName` `PageTreeIssues` or `PageContentIssues`.

The page tree issues are found when the page list is built, which `Issues` does first. The content check costs a walk of
every page's `/Contents` entries (no content is decoded) and so runs on request: call `ValidatePages()`, which returns
all the issues, or open with `PdfOpenOptions.ValidatePages`. Calling it again returns the same issues; replacing an
object (`SetObject`) or editing the pages discards the result. `PdfPage.ReadContentStreams()` gives the same information
for one page (its `Issues`), and `PdfContentInterpreter.Run(page)` reports each skipped `/Contents` entry as an
`UnreadableContent` issue. The `RepairNotes` of the object store stay internal; the `ReplacedObject` issues carry their
facts in typed form.

#### Telling a Lost Document from an Empty One

A document whose page tree had pages and lost all of them opens without an exception: `Pages.Count` is 0, the file is
usually `IsRepaired`, and the skipped kids are only `Warning` issues (a file cut to a few hundred bytes keeps its page
tree but not its pages). A file cut before its page tree object, or one whose catalog or `/Pages` root cannot be read,
has no pages either, with a `PageAccessFailure` issue. That differs from a document that is empty on purpose.
`PdfDocument` therefore tells the two apart in two ways:

- **The issue.** Whenever no page is recovered, `Issues` has an `Error` issue of kind `PagesNotRecoverable` with the
  code `pages.none-recoverable`, unless the document is empty on purpose (a readable root whose `/Count` is zero, absent
  or null, with no kids). That covers a root that declared a `/Count` above zero, a `/Count` that is present but invalid
  or unreadable, a root that listed a kid, and every page access failure (an unreadable catalog, a missing or unreadable
  `/Pages` root, or a walk that failed), so this one code identifies every document without a recoverable page and a
  consumer does not have to match `page.access-failure` as well. Its `Count` is the declared count (null when `/Count`
  is absent, invalid, or unreadable), `ObjectId` is the page tree root when it is known, and the context keys
  `declaredCount` (a number or `absent`) and `kidCount` give what the tree said. A readable empty tree (`/Kids []` and a
  count of zero or none, as `PdfDocument.Create` writes) has no such issue.
- **The declared count.** `PdfDocument.DeclaredPageCount` is the root's `/Count` as a non-negative `int`, or `null` when
  it is absent, not an integer, negative, or unreadable, which includes every case where the root itself cannot be read
  (the count is then unknown, not zero). `Pages` never trusts `/Count`, so a `DeclaredPageCount` above `Pages.Count`
  shows that pages were lost even when some remain.

```csharp
using var document = PdfDocument.Open(bytes);
if (document.Pages.Count == 0 && document.Issues.Any(issue => issue.Code == PdfErrorCodes.PagesNoneRecoverable))
{
    return Unreadable("no page could be recovered");   // a lost document, not an empty one
}
```

Opening never throws for this case, and there is no option that makes it throw: a caller that must refuse such a
document checks the issue, as shown.

## Inspecting a Document

Some questions about a file are not about its content but about how it was made: which fonts it uses and whether they
are embedded, whether it carries JavaScript, whether it is a linearized fast web view, and how a viewer opens it (the
viewer preferences, the page layout, and the page mode). The members that answer them read the
file as it is, never render it, and never decode the pixels or shape the text of anything; the viewer settings can also
be written.

### Fonts Used by a Document

**How do I check that every font is embedded?** Call `PdfFontInventory.Read` and test `AllEmbedded`:

```csharp
using DemaConsulting.PdfKit;

using var document = PdfDocument.Open("release.pdf");
var fonts = PdfFontInventory.Read(document);

if (!fonts.AllEmbedded || fonts.IsTruncated)
{
    foreach (var font in fonts.Where(font => !font.IsEmbedded))
    {
        var pages = string.Join(", ", font.PageIndexes.Select(index => index + 1));
        Console.WriteLine($"{font.Name} ({font.Kind}) is not embedded; used on pages {pages}");
    }
}
```

`PdfFontInventory` is a read-only list of `PdfFontInventoryItem`, one for each distinct font, in the order the walk
first finds it (page order, then the order of the resource dictionary). Each item has:

- `Name`, the font's `/BaseFont` as stored, including a subset tag (`ABCDEF+OpenSans`); it is empty for a font that has
  none, as most Type 3 fonts, and a composite font without its own name takes its descendant's.
- `Kind`, the `PdfDocumentFontKind` of the font (`Type1`, `MMType1`, `TrueType`, `Type3`, `Type0CidFontType0`,
  `Type0CidFontType2`, or `Unknown`): for a composite font the subtype of its descendant CIDFont.
- `IsEmbedded`, `IsSubset`, and `IsStandard14` (below), the `ObjectId` of the font object (`null` for a direct
  dictionary), the `Dictionary` itself (the document's own object, for anything the inventory does not report; for
  example `PdfDocumentFont.Load(item.Dictionary, document)`), and the ascending zero-based `PageIndexes` of the pages
  that use it.

**What counts as embedded.** A font is embedded when its font descriptor (for a composite font, the descriptor of its
descendant CIDFont) has a `/FontFile`, `/FontFile2`, or `/FontFile3` entry that is a stream. Only the presence of the
stream is tested; its data is never decoded or checked, so a corrupt font program still counts as embedded, and the
inventory is cheap: it never loads widths, encodings, or font programs. Two cases are decided by a documented rule:

- A **Type 3** font counts as embedded: its glyphs are content streams inside the font dictionary itself.
- A **standard 14** font without a font file is **not** embedded. This is the rule of PDF/A and PDF/UA (draw with
  `PdfEmbeddedFont`, not a standard font). `IsStandard14` says that the font is a simple Type 1, MMType1, or TrueType
  font whose name (without a subset tag) is one of the 14 standard names or a common alias such as `Arial,Bold`, so a
  caller that accepts the standard fonts filters them itself:
  `fonts.Where(font => !font.IsEmbedded && !font.IsStandard14)`. A standard font that does embed a font file is both.

`AllEmbedded` is true when every listed font is embedded, and for a document that uses no font at all. It speaks only
for the fonts listed: when `IsTruncated` is true (below) a font was not listed, so assert `AllEmbedded && !IsTruncated`.

**What is reached.** The walk is static: it reads dictionaries and never interprets a content stream. For each page it
follows the page's resources (including resources inherited from the page tree), the fonts of graphics states
(`/ExtGState`) and the group form of their soft masks, the resources of form XObjects (in any nesting; a form that uses
itself ends its branch), of tiling patterns, and of Type 3 fonts, and the appearance streams of the page's annotations
(normal, rollover, and down, including the state streams of a check box). A font used by a form that two pages share is
listed once and has both pages.

**What is not reached.** A font that a content stream names but that the resources do not list is a defect that the
content interpreter reports (`MissingResource`), not the inventory; a font that the resources list but no operator
selects is still listed. The default resources and default appearance of the interactive form (`/AcroForm` `/DR` and
`/DA`) for a field without an appearance stream, and fonts in objects that no page reaches, are not read. The inventory
and `PdfAChecker` can therefore legitimately differ: the checker scans every object reachable from the catalog, the
inventory only what pages use; where a font is page-reachable they agree on whether it is embedded.

**Bounds and issues.** `PdfFontInventoryOptions` limits the work on a hostile file: `MaxFonts` (10,000 by default)
bounds the fonts listed, and `MaxNodes` (1,048,576) bounds the work of the walk, which is counted in resource
dictionaries entered, entries read, annotations and appearance streams examined, and the page-to-font links that make up
`PageIndexes`; thousands of pages that share their resources cost one walk. A spent limit is a `LimitReached` issue
named `MaxFonts` or `MaxNodes`, and sets `IsTruncated`; the fonts found so far are kept. Damage never throws: a resource
entry that is not a font dictionary, an unknown subtype, a composite font without a descendant, and a font descriptor
that is not a dictionary are `FontDefect` warnings in `Issues` (a snapshot taken by `Read`; it never changes
afterwards). A cancelled `CancellationToken` throws `OperationCanceledException` and returns no partial inventory.

**When it is read.** `Read` is a method, not a property, because it walks the whole document, and its result is not
cached: call it again after an edit. For a document created or modified with PdfKit it completes the embedded fonts
first, as a save does, so a document that uses a `PdfEmbeddedFont` reports it as embedded before it is saved. The
snapshot is immutable; `Dictionary` is the document's live object.

### JavaScript in a Document

**How do I check that a document contains no JavaScript?** Call `PdfJavaScriptInventory.Read` and test `IsEmpty` and
`IsTruncated`:

```csharp
using DemaConsulting.PdfKit;

using var document = PdfDocument.Open("release.pdf");
var scripts = PdfJavaScriptInventory.Read(document);

foreach (var script in scripts)
{
    var page = script.PageIndex is { } index ? $" on page {index + 1}" : string.Empty;
    Console.WriteLine($"{script.Location} {script.Trigger}{page}: {script.Source}");
}

if (!scripts.IsEmpty || scripts.IsTruncated)
{
    throw new InvalidOperationException("The document contains JavaScript, or could not be checked completely.");
}
```

`PdfJavaScriptInventory` is a read-only list of `PdfJavaScript`, one for each JavaScript action at each place a viewer
can run it, in the order the read meets them. The read is static and never runs a script, parses its source, or follows
a link. Each item has:

- `Location`, a `PdfJavaScriptLocation`: `DocumentNameTree` (the catalog's `/Names` `/JavaScript` name tree),
  `DocumentOpenAction` (the catalog's `/OpenAction`, when it is an action and not a destination),
  `DocumentAdditionalAction` (the catalog's `/AA`), `PageAdditionalAction` (a page's `/AA`), `AnnotationAction` (an
  annotation's `/A`), `AnnotationAdditionalAction` (an annotation's `/AA`), and `FormFieldAdditionalAction` (a form
  field's `/AA`).
- `Trigger`, the key of the `/AA` dictionary as stored, without the slash (`O` and `C` of a page; `K`, `F`, `V`, and `C`
  of a field; `WC` of the catalog; and so on), and `null` for a script in the name tree, the open action, or an
  annotation's `/A`. The same key means different events on a page, a field, and the catalog, so read it with
  `Location`.
- `Name` (the key in the name tree), `PageIndex` (zero-based, for the actions of a page and of its annotations), and
  `FieldName` (the fully qualified name of the field of a widget annotation or of a field's action).
- `Source`, the script text, and `IsSourceTruncated`; `IsChained`, whether the script was reached through the `/Next`
  entry of another action; and `ObjectId`, the action object (`null` for a direct dictionary).

**What is read.** The catalog's name tree, open action, and `/AA`; the `/AA` of every page; the `/A` and `/AA` of every
annotation of every page, whatever its subtype, so link and widget annotations are covered; and the `/AA` of every form
field. A field that is also a widget on a page is listed once, as an annotation with its `PageIndex` and `FieldName`;
the `/AA` of a field that no page annotation represents (a parent field, or a field whose widget no page lists) is a
`FormFieldAdditionalAction`. Every action is followed along `/Next` (one action, or an array of them, to any depth): a
JavaScript action behind a URI or go-to action is found, `IsChained` is true for it, and a chain that returns to an
action it visited ends there and is reported. An action is JavaScript when its `/S` is `/JavaScript` or it has a `/JS`
entry; Launch, URI, go-to, named, and the other kinds of actions are never listed. An action shared by several
annotations is listed for each of them.

**What is not read.** XFA form scripts, JavaScript inside embedded files or rich media, the form's `/CO` calculation
order, a form field that no `/Fields` array reaches, and objects that nothing reaches. `PdfAChecker` reports a `/JS`
entry in any object it scans, so it can complement the inventory for a document that claims PDF/A.

**Reading `IsEmpty`.** A script that is listed is there whatever `IsTruncated` says, so `Count > 0` is conclusive. An
empty inventory is proof that the document has no JavaScript only when it was not truncated: a spent limit (below), or a
form that was itself read only in part, means the read stopped before it examined every place. The assertion is
`IsEmpty && !IsTruncated`, as in the example.

**The source.** `Source` is decoded as a PDF text string, whether the action stores it as a `/JS` string or as a stream
(after its filters): UTF-16 or UTF-8 with a byte order mark, otherwise PDFDocEncoding. It is cut at `MaxSourceLength`
characters (never inside a surrogate pair), and `IsSourceTruncated` says so; a stream that would decode to more than
four bytes for each character of the limit is not decoded at all, and the script is listed with an empty, truncated
source. `MaxSourceLength = 0` keeps no source and only finds the scripts.

**Bounds and issues.** `PdfJavaScriptInventoryOptions` limits the work on a hostile file: `MaxScripts` (1,000 by
default) bounds the scripts listed (the read ends at the first script beyond it), `MaxSourceLength` (32,768 characters)
the source kept for each, and `MaxNodes` (1,048,576) the work of the read, counted in annotation entries, action
dictionaries, additional-action entries, and form fields. A spent limit is a `LimitReached` issue named after the
option, and sets `IsTruncated`; the scripts found so far are kept. Damage never throws: an action that is not a
dictionary, a chain that cycles, an annotation entry that is not a dictionary, a JavaScript action without source, and a
`/JS` stream that cannot be decoded are `JavaScriptDefect` warnings (code `javascript.defect`) in `Issues`, a snapshot
taken by `Read`; a script without readable source is still listed, with an empty `Source`, because active content must
not disappear from an audit. A cancelled `CancellationToken` throws `OperationCanceledException` and returns no partial
inventory.

**When it is read.** `Read` is a method, not a property, because it visits every page, and its result is not cached:
call it again after an edit. The interactive form it uses is the document's cached `Form`, which does not follow an
edit; save and open the result to read a changed form.

### Linearization

**How do I check that a document is a valid fast web view?** Read `PdfDocument.Linearization`, which is `null` for a
file that is not linearized, and test `IsValid`:

```csharp
using DemaConsulting.PdfKit;

using var document = PdfDocument.Open("release.pdf");
var isFastWebView = document.Linearization is { IsValid: true };

if (document.Linearization is { IsValid: false } stale)
{
    // Say why: the file was changed after it was linearized
    Console.WriteLine(stale.HasLaterRevisions ? "an update follows the linearized revision" : "the file length changed");
}
```

A linearized file is organized so that a viewer can show its first page while the rest is still downloading. Its first
indirect object is the linearization parameter dictionary, and the file has two cross-reference sections: one near the
start for the first page and one at the end for everything else. `PdfLinearization` reports the values the producer
recorded:

- `Version` (`/Linearized`, 1.0), `FileLength` (`/L`), `FirstPageObjectNumber` (`/O`), `FirstPageIndex` (`/P`, the
  zero-based index of the page shown first; 0 when the entry is absent), and `PageCount` (`/N`).
- `HasHintStream`: whether `/H` records the primary hint stream (an array of two or four integers). The hint stream
  itself is not read.
- `HasMatchingFileLength` and `HasLaterRevisions`: the two reasons a linearization is lost, reported separately, and
  `IsValid`, the verdict.

**Detection.** A file is linearized when the first indirect object after the `%PDF-` header line (comment lines and
white space are skipped, and bytes before the header are tolerated) is a dictionary with a numeric `/Linearized` entry
and integer `/L`, `/O`, and `/N` entries. A `/Linearized` entry in any other object does not count, and a first object
without a usable `/L`, `/O`, or `/N` is read as not linearized, because such a file cannot give fast web view. A
document created with `PdfDocument.Create` is never linearized. The dictionary holds no strings, so an encrypted file is
read like any other.

**The validity rule.** `IsValid` is true only when all of these hold: the document was not repaired (`IsRepaired`);
`FileLength` equals the length of the whole file as it was opened (`HasMatchingFileLength`, so one byte added by a
transfer after the last end-of-file marker breaks it, as it does in viewers); the file has exactly two cross-reference
sections, which means no incremental update follows the linearized revision (`HasLaterRevisions` is `false`); and the
newest section, the one for the first page, starts before the oldest one in the file. This is the structural test the
library can make. It does not verify the hint tables or the offsets `/E` and `/T`, and it does not check `PageCount`
against the page tree, so a producer that wrote wrong hints is not detected.

**Saving.** The library never writes a linearized file. An incremental save of a linearized document appends a third
cross-reference section and changes the length, so the saved file reads with `HasLaterRevisions` true, a length that no
longer matches, and `IsValid` false (see *Incremental Updates*). A full save rewrites the file without a linearization
dictionary, so the saved file reads as not linearized (`Linearization` is `null`). To keep a fast web view, linearize
the file with a tool that does so as the last step, after every PdfKit save.

**When it is read.** `Linearization` is read on first access and cached, like `Revisions`, and describes the file as it
was opened: editing or saving the document in memory does not change it. Reading is cheap, never throws for malformed
data, and reports no issues, because "not linearized" is an answer about a file and not damage. A disposed document
throws `ObjectDisposedException`.

### Viewer Preferences, Page Layout and Page Mode

Three catalog entries tell a viewer how to open the document: the viewer preferences (`/ViewerPreferences`: whether to
show the title instead of the file name, hide the toolbar, fit the window, and how the print dialog starts), the page
layout (`/PageLayout`), and the page mode (`/PageMode`, which panel opens next to the pages). Unlike the other sections
of this chapter, these are read **and written**: the same properties that answer "does the document open with the
bookmarks?" set it.

**How do I check that the title is displayed instead of the file name?** Read `DisplayDocTitle` of
`PdfDocument.ViewerPreferences`. It is `null` when the file does not say, so compare with `true`:

```csharp
using DemaConsulting.PdfKit;

using var document = PdfDocument.Open("release.pdf");
var showsTitle = document.ViewerPreferences.DisplayDocTitle == true;
var opensWithBookmarks = document.PageMode == PdfPageMode.UseOutlines;
```

This reads the setting directly; it does not need a PDF/UA check (`PdfUaChecker` reads the same value and reports
`DisplayTitleNotSet` when it is not `true`).

**How do I check that the document opens with the bookmarks shown?** Compare `PdfDocument.PageMode` with
`PdfPageMode.UseOutlines`, as above. The other modes are `UseNone` (neither the bookmarks nor the thumbnails),
`UseThumbs`, `FullScreen`, `UseOptionalContent` (the layers panel), and `UseAttachments`. `PdfDocument.PageLayout`
(`SinglePage`, `OneColumn`, `TwoColumnLeft`, `TwoColumnRight`, `TwoPageLeft`, `TwoPageRight`) is read the same way. When
the mode is `FullScreen`, `ViewerPreferences.NonFullScreenPageMode` says what shows after the viewer leaves full screen.

**How do I set what a viewer shows when the document opens?** Set the properties. Each setter writes the entry, and a
full save and an incremental save both keep it:

```csharp
using DemaConsulting.PdfKit;

using var document = PdfDocument.Open("release.pdf");
document.ViewerPreferences.DisplayDocTitle = true;
document.ViewerPreferences.HideToolbar = false;
document.PageMode = PdfPageMode.UseOutlines;
document.PageLayout = PdfPageLayout.OneColumn;

// An update that keeps the original bytes (and so any digital signature) unchanged
document.Save("release-updated.pdf", new PdfSaveOptions { Mode = PdfSaveMode.Incremental });
```

**How do I set the print defaults?** `Duplex` (`PdfDuplexMode`), `NumCopies` (at least 1), `PrintScaling`
(`PdfPrintScaling`), `PickTrayByPdfSize`, `PrintArea` and `PrintClip` (`PdfPageBox`), and the page ranges, which are
zero-based inclusive `PdfPageRange` values (the file stores one-based pairs):

```csharp
using DemaConsulting.PdfKit;

document.ViewerPreferences.Duplex = PdfDuplexMode.DuplexFlipLongEdge;
document.ViewerPreferences.NumCopies = 2;
document.ViewerPreferences.PrintScaling = PdfPrintScaling.None;
document.ViewerPreferences.SetPrintPageRanges([new PdfPageRange(0, 2), new PdfPageRange(9, 9)]); // pages 1-3 and 10
IReadOnlyList<PdfPageRange>? ranges = document.ViewerPreferences.GetPrintPageRanges();
```

**What is the complete list?** The booleans `HideToolbar`, `HideMenubar`, `HideWindowUI`, `FitWindow`, `CenterWindow`,
`DisplayDocTitle`, and `PickTrayByPdfSize` (`/PickTrayByPDFSize`); the enumerations `NonFullScreenPageMode`, `Direction`
(`PdfReadingDirection`, `/Direction`), `ViewArea`, `ViewClip`, `PrintArea`, and `PrintClip` (`PdfPageBox`),
`PrintScaling`, and `Duplex`; `NumCopies`; the page ranges (`GetPrintPageRanges` and `SetPrintPageRanges`); and
`EnforcePrintScaling` (whether the `/Enforce` array, PDF 2.0, names `/PrintScaling`; other names in the array are kept).
Any other key is reached through `ViewerPreferences.Dictionary`, the live dictionary (`null` when the document has
none).

**Null, defaults, and why they differ.** Every viewer preference is nullable, and `null` means *the file does not say*:
the entry is missing, has the wrong type, or has a name or number this library does not know. Several defaults are
application-dependent (the print dialog starts from its own state for the duplex mode, the number of copies, the page
ranges, and the scaling), so a default would hide the difference between "the author chose `false`" and "nobody said".
`PdfDocument.PageLayout` and `PdfDocument.PageMode` are **not nullable**: the specification fixes their defaults (a
single page, no panel), every viewer applies them, and an absent entry carries nothing a caller acts on, so a missing,
unknown, or malformed entry reads as `SinglePage` and `UseNone` without an issue (the raw entry stays visible in
`Catalog`). Setting them writes the explicit name, even the default, so what you set is stored and reads back.

**How do I find out why a value reads as null?** `ViewerPreferences.Issues` is a snapshot with one `MetadataDefect`
warning for each entry that is present but not usable (the wrong type, an unknown name, a `NumCopies` below 1, page
ranges that are not ordered pairs of page numbers or that have more than 10,000 pairs, or a value that cannot be
loaded), and one when the catalog's `/ViewerPreferences` is not a dictionary. An absent entry is not a problem, and
nothing throws for damaged data.

```csharp
using DemaConsulting.PdfKit;

using var document = PdfDocument.Open("release.pdf");
foreach (var issue in document.ViewerPreferences.Issues)
{
    Console.WriteLine($"{issue.Code}: {issue.Message}");
}
```

**Writing.** `IsPresent` says whether the catalog has the dictionary. Setting a property creates a direct dictionary
when there is none (or when the catalog's entry is not a dictionary), and edits an existing direct or indirect
dictionary in place, so an incremental save writes the changed catalog or object. Setting `null` removes the entry,
removes `/ViewerPreferences` from the catalog when it becomes empty, and never creates the dictionary. A setter refuses
a value that is not a defined member of its enumeration, and `NumCopies` below 1, with `ArgumentOutOfRangeException`;
`SetPrintPageRanges` refuses an empty list, a negative index, and a range that ends before it starts with
`ArgumentException`. Nothing is changed when a setter throws. The library does not change `PdfDocument.Version` for an
entry that a later PDF version introduced (`/PrintScaling` is PDF 1.6, `/Duplex` and `/NumCopies` are PDF 1.7, and
`/Enforce` is PDF 2.0): you own the version, as for any other change you make to it.

**It is a live view.** `PdfDocument.ViewerPreferences` is the same object every time and keeps no values: each property
reads the dictionary when you call it, so a change made to `Catalog` or to `ViewerPreferences.Dictionary` is seen at
once (unlike `PageLabels` and `Form`, which are read once). Reading is a dictionary lookup, and a disposed document
throws `ObjectDisposedException` from every member.

**The PDF/UA builder.** `PdfStructureBuilder` writes `/DisplayDocTitle true` into the same dictionary when it
completes, which happens before every save, so after a save `DisplayDocTitle` reads `true`. If you set an explicit
`false` and also use the structure builder with its default `DisplayDocumentTitle` of `true`, the builder's `true`
replaces your `false` at completion; set `DisplayDocumentTitle` to `false` to keep a value you own (turning it off
later restores the value the entry had before, or removes the dictionary the builder created).

## Extracting Text

`PdfTextExtractor.Extract` runs the content of a page, including the form XObjects it draws, and returns a
`PdfPageText`: the `Letters` the page shows, in content order, and their plain `Text`:

```csharp
using DemaConsulting.PdfKit;

using var document = PdfDocument.Create();
document.AddPage(PdfPageSize.Letter).BeginContent()
    .BeginText().SetFont(PdfStandardFont.Helvetica, 12).MoveText(72, 700).ShowText("Hello").EndText()
    .BeginText().SetFont(PdfStandardFont.HelveticaBold, 12).MoveText(72, 680).ShowText("World").EndText()
    .Finish();

var text = PdfTextExtractor.Extract(document.Pages[0]);
Console.WriteLine(text.Text);          // HelloWorld
Console.WriteLine(text.Letters.Count); // 10

var first = text.Letters[0];
Console.WriteLine($"'{first.Text}' {first.FontName} {first.FontSize} pt");      // 'H' Helvetica 12 pt
Console.WriteLine($"page space: origin {first.Origin}, bounds {first.Bounds}");
// page space: origin (72, 700), bounds [72 697.516 80.664 708.616]
var box = first.DisplayBounds;
Console.WriteLine($"display space: ({box.X:0.##}, {box.Y:0.##}), {box.Width:0.##} x {box.Height:0.##}");
// display space: (72, 83.38), 8.66 x 11.1
```

The plain text joins the letters' text in the order the content shows them. Nothing is inserted or reordered: the two
lines above run together as `HelloWorld`, and text that the content shows out of reading order stays out of order.
To group the letters into words, lines, and paragraphs in reading order, use the layout analysis library (see *Layout
Analysis*); an application can also group the letters by their positions itself (see *Example 11: Finding Text on a
Page*). A glyph whose text the font does not give is
written as `PdfTextExtractionOptions.UnmappedCharacter`, U+FFFD by default.

A letter is one character code shown by a text-showing operator, usually one character; a ligature glyph can show
several, and a glyph the font maps to no text shows none. Each `PdfLetter` has:

- **Text and font**: `Text` (the decoded Unicode text, or `null` when the font does not give it), `Code`, `Cid` (for
  composite fonts), `GlyphId`, `GlyphName`, `Font` (the decoded font, see *Decoded Fonts*), `FontName` (with any subset
  tag, for example `ABCDEF+OpenSans-Regular`), `FontSize` (the size `Tf` sets), and `PointSize` (the size on the page
  after the text and graphics transformations).
- **Page-space position**: `Origin` and `EndPoint` (where this glyph and the next one start, text rise included), `Quad`
  (the glyph box with its corners in the glyph's own orientation, a `PdfQuadrilateral`), and `Bounds` (its
  axis-aligned bounds).
- **Display-space position**: `DisplayBounds` (a `PdfDisplayRectangle`) and `Rotation` (the direction of the baseline
  in degrees clockwise, 0 for upright text, 90 for text running downward).
- **Appearance**: `RenderingMode`, `IsInvisible` (rendering mode 3, used for the text layer of scanned pages),
  `IsVertical`, `FillColor`, and `StrokeColor` (the color space and components as the content states them).
- **Marked content**: `MarkedContent` (the innermost sequence), `MarkedContentTags` (from the outermost), `Mcid` (the
  marked-content identifier that links the letter to the structure tree), `ActualText`, and `ActualTextSpan`.
- **Origin in the content**: `Location` and `IndexInOperation`, which identify the operation that shows the letter (see
  *Content Operations*).

The glyph box is estimated from the font's metrics: horizontally from the origin over the glyph's width, vertically
from the font's descent to its ascent (from the font descriptor, else its bounding box, else the metrics of the
standard font, else -0.2 to 0.8 of the font size). A font without `/Widths` gives its letters no width, because widths
are not read from font programs. Glyphs shown inside the procedures of Type 3 glyphs are part of the glyph's drawing and
are not letters, and replacement text marked inside those procedures is ignored; the Type 3 glyph itself is a letter.

### Page Space and Display Space

Positions are given in two coordinate systems, both in points:

- **Page space** is the page's default user space: the coordinates the content uses and the content builder draws
  with, y upward, with the crop box and `/Rotate` not applied. `Origin`, `EndPoint`, `Quad`, and `Bounds` are in page
  space.
- **Display space** is the page as a viewer shows it: the origin at the top-left corner of the crop box after the page
  is rotated, x to the right, y downward. `DisplayBounds` and `Rotation` are in display space, as are the display
  rectangles of images and annotations, so the three can be compared directly. `/UserUnit` is not applied: display
  space is in default user space units (1/72 inch before the user unit), and `PdfPage.UserUnit` and
  `PdfPage.GetDisplayTransform(applyUserUnit: true)` give the scaled variant.

`PdfPage.DisplayTransform` is the matrix from page space to display space, `DisplayWidth` and `DisplayHeight` are the
size of the displayed page, and `ToDisplay` maps a point, a `PdfRectangle`, or a `PdfQuadrilateral` (rectangles become
the axis-aligned bounds of the mapped corners). With the crop box (llx, lly, urx, ury), of width w and height h:

| `/Rotate` | Display x | Display y | `DisplayTransform` | Displayed size |
| --- | --- | --- | --- | --- |
| 0 | x − llx | ury − y | `[1 0 0 −1 −llx ury]` | w × h |
| 90 | y − lly | x − llx | `[0 1 1 0 −lly −llx]` | h × w |
| 180 | urx − x | y − lly | `[−1 0 0 1 urx −lly]` | w × h |
| 270 | ury − y | urx − x | `[0 −1 −1 0 ury urx]` | h × w |

`/Rotate` turns the page clockwise for display, so on a page rotated by 90 degrees, horizontal text runs downward:

```csharp
using var document = PdfDocument.Create();
var page = document.AddPage(PdfPageSize.Letter);
page.Rotation = 90;
page.BeginContent()
    .BeginText().SetFont(PdfStandardFont.Helvetica, 12).MoveText(72, 700).ShowText("Up").EndText()
    .Finish();

Console.WriteLine($"{page.DisplayWidth} x {page.DisplayHeight}"); // 792 x 612
Console.WriteLine(page.ToDisplay(72, 700));                      // (700, 72)

var letter = PdfTextExtractor.Extract(page).Letters[0];
Console.WriteLine(letter.Rotation);                              // 90
Console.WriteLine($"{letter.DisplayBounds.X:0.##}, {letter.DisplayBounds.Y:0.##}"); // 697.52, 72
```

### Replacement Text

A marked-content sequence whose properties have an `/ActualText` entry gives the text that stands for everything it
encloses, for example a ligature, a word hyphenated at a line break, or a glyph run whose glyphs do not map back to
their text. The outermost such sequence applies. The plain text holds the replacement once, at the sequence's first
letter, instead of the letters' own text; a sequence that shows no letter gives its replacement where it ends. Each
letter inside keeps its own `Text` and position, and reports the replacement in `ActualText` and the number of the
sequence in `ActualTextSpan`:

```csharp
using DemaConsulting.PdfKit;
using DemaConsulting.PdfKit.Objects;

// "exam-" at the end of a line stands for "exam": the hyphen only breaks the word
using var document = PdfDocument.Create();
var span = new PdfDictionary { ["ActualText"] = PdfString.FromText("exam") };
document.AddPage(PdfPageSize.Letter).BeginContent()
    .BeginMarkedContent(new PdfName("Span"), span)
    .BeginText().SetFont(PdfStandardFont.Helvetica, 12).MoveText(72, 700).ShowText("exam-").EndText()
    .EndMarkedContent()
    .BeginText().SetFont(PdfStandardFont.Helvetica, 12).MoveText(72, 686).ShowText("ple").EndText()
    .Finish();

var page = document.Pages[0];
var text = PdfTextExtractor.Extract(page);
Console.WriteLine(text.Text);                // example
var hyphen = text.Letters[4];
Console.WriteLine($"'{hyphen.Text}' '{hyphen.ActualText}' {hyphen.ActualTextSpan}"); // '-' 'exam' 0

var raw = PdfTextExtractor.Extract(page, new PdfTextExtractionOptions { ApplyActualText = false });
Console.WriteLine(raw.Text);                 // exam-ple
```

Glyph runs drawn with `ShowGlyphs` carry their text as replacement text (see *Glyph Runs*), so they extract as the text
that was shaped. Replacement text given in the structure tree of a tagged document is not applied.

`PdfTextExtractionOptions` has these main settings: `IncludeInvisibleText` (`true` by default; `false` leaves out
rendering mode 3), `UnmappedCharacter`, `ApplyActualText` (`true` by default), `MaxTextLength` (16,000,000 by default),
and `MaxIssues` (1,000 by default; see *Diagnostics and Unmapped Text*), and the text cleaning options `ExpandLigatures`
and `UnicodeNormalization` (see *Ligatures, Normalization, and Private Use Characters*). Malformed content never makes
extraction fail: what can be read is extracted.

Extraction is bounded, so a small hostile file cannot exhaust memory by repeating text: a form drawn many times repeats
its text, and an empty span repeats its replacement text each time. `MaxTextLength` counts the text of every letter and
every replacement text read, in UTF-16 code units; when the next would exceed it, extraction records no further letters
or text and sets `PdfPageText.IsTruncated`. `IsTruncated` is also set when an interpreter limit stopped the run (see
[Interpreting Content with a Custom Device](#interpreting-content-with-a-custom-device)). The text a font maps one code
to is cut to 256 code units, and the letters are counted by the interpreter's `MaxGlyphs`. Once the text is truncated,
the extractor stops the run, since nothing more would be recorded. The defaults stay far above what real pages need:

```csharp
var text = PdfTextExtractor.Extract(page);
if (text.IsTruncated)
{
    Console.WriteLine("The page holds more text than the limits allow; the text is incomplete.");
}
```

### Diagnostics and Unmapped Text

Extraction tolerates damaged content, but it does not hide what it tolerated or could not read. A text that looks
complete can still be wrong: a font without a `ToUnicode` map shows replacement characters, a limit stops a page early,
a damaged stream is skipped. `PdfPageText.Issues` lists what the extraction found on the page, in the order found, and
`Statistics.UnmappedGlyphCount` counts the glyphs whose text is unknown:

```csharp
var text = PdfTextExtractor.Extract(page);
foreach (var issue in text.Issues)
{
    Console.WriteLine($"[{issue.Severity}] {issue.Kind}: {issue.Message}");
}

if (text.Statistics.UnmappedGlyphCount > 0)
{
    Console.WriteLine($"{text.Statistics.UnmappedGlyphCount} glyphs have no Unicode text; the page may need text recognition.");
}
// [Warning] ContentOperation: The operator foo is not defined by ISO 32000-2; it is passed through.
// [Warning] UnmappedGlyphs: font F2 (CidFont): 3 glyphs had no Unicode mapping (CID font without ToUnicode)
```

A `PdfIssue` has a `Kind`, a `Severity`, a stable `Code`, and an English `Message` that is meant for people (see
*Diagnostics*). Read the other members instead of parsing the message: `PageIndex` (zero-based; null for an issue of the
document), `Location` (the scope and operation index in the content, as for `PdfLetter.Location`), `FontResourceName`
and `FontName` (for font issues), `ObjectId` (the indirect object concerned), `LimitName` and `LimitValue` (which limit,
and its configured value), `Count`, and `Context` (a dictionary of further facts; the `source` entry holds the name of
the original `PdfContentIssueKind` or of a structure defect). Only `Kind`, `Severity`, `Message`, and `Code` are always
set. The kinds and severities are **not exhaustive**: later versions add members, so handle values you do not know (for
example in a `default` branch) and never assume the list is complete.

| `PdfIssueKind` | Meaning |
| --- | --- |
| `ContentSyntax` | A lexical defect the parser recovered from (stray delimiters, unterminated strings) |
| `ContentOperation` | An operation the interpreter could not apply (unknown operator, operands that do not fit) |
| `MissingResource` | A named resource the content uses is not defined |
| `FontDefect` | A defect of a font (`PdfDocumentFont.Issues`) or of the font inventory (`PdfFontInventory.Issues`) |
| `UnreadableStream` | A page, form, or glyph-procedure stream could not be decoded, or a font stream was refused |
| `RecursiveContent` | A form or Type 3 glyph that draws itself, or nests deeper than the limit |
| `LimitReached` | A limit cut work short; `LimitName` and `LimitValue` say which |
| `IssueLimitReached` | `MaxIssues` was spent; later issues are not reported |
| `UnmappedGlyphs` | Glyphs of one font have no Unicode text; `Count` says how many |
| `StructureDefect` | A defect of the tagged structure tree (see *Linking Structure to Content*); `Code` says which |
| `AnnotationDefect` | A damaged `/Annots` array or entry, reported by `PdfPage.ReadAnnotations()` |
| `FormDefect` | A defect of the interactive form, reported in `PdfForm.Issues` (see *Reading Forms*) |
| `EmbeddedFileDefect` | A defect of the embedded files, reported in `PdfEmbeddedFiles.Issues` |
| `JavaScriptDefect` | A defect of the JavaScript inventory, reported in `PdfJavaScriptInventory.Issues` |
| `MetadataDefect` | A defect of document-level metadata (page labels, the language, or XMP) |
| `ImageDefect` | A defect of an image's description that does not stop it from being listed |
| `ConflictingTrailers` | The trailers of a repaired file disagree on `/Encrypt`; reported in `PdfDocument.Issues` |
| `PrivateUseCharacters` | Glyphs of one font map to private use characters; `Count` says how many (information) |
| `Other` | Anything not covered above |

`PdfIssueSeverity` is `Information` (tolerated, nothing lost), `Warning` (tolerated, but content may be wrong
or missing), or `Error` (content is known to be lost or the result is incomplete, such as an unreadable stream or a
limit). Whenever `IsTruncated` is true, at least one `LimitReached` issue explains it, naming the limit
(`MaxTextLength`, `MaxOperations`, `MaxGlyphs`, `MaxImages`, and so on):

```csharp
var cut = text.Issues.FirstOrDefault(issue => issue.Kind == PdfIssueKind.LimitReached);
if (text.IsTruncated && cut is not null)
{
    Console.WriteLine($"Truncated by {cut.LimitName} = {cut.LimitValue}; raise the limit to read the rest.");
}
```

`PdfTextExtractionOptions.MaxIssues` bounds the list so that a hostile page cannot fill memory with issues. When it is
spent, one `IssueLimitReached` issue ends the list; this does not mean the text is incomplete, so `IsTruncated` is not
set. A negative value throws `ArgumentOutOfRangeException`.

**Unmapped text.** A glyph whose text the font does not give has `PdfLetter.Text` equal to `null`, and
`PdfLetter.HasUnicode` is `false`; the plain text shows `UnmappedCharacter` in its place. This differs from a glyph that
maps to no text at all, whose `Text` is the empty string and which is not unmapped. `Statistics.UnmappedGlyphCount`
counts the recorded letters that are not `HasUnicode`, except the letters whose text an applied `/ActualText` supplies
(see *Replacement Text*). For each font that has unmapped glyphs, one `UnmappedGlyphs` issue names the font and the
reason, which `PdfDocumentFont.GetUnmappedReason()` also gives for any font: for example a CID font without a
`ToUnicode` map, a font whose encoding and glyph names give no text for the codes, or a `ToUnicode` map without an entry
for them. A CJK font that names a predefined CMap (such as `UniJIS-UCS2-H`), or belongs to an Adobe CJK character
collection, without a `ToUnicode` map is unmapped too unless the CJK package is referenced (see *CJK Text*); the reason
then names the CMap and says `reference DemaConsulting.PdfKit.CJK`.

**Images and structure.** `PdfImageExtractor.Issues` lists the issues of an image pass run with your own interpreter
(`Extract` discards them); fonts are not reported there, because the image pass decodes no text. Image data is never
decoded by the extraction, so an undecodable image is not an issue: `PdfPageImage.Decode` reports it when you decode.
`PdfStructureContent.Issues` and `PdfLogicalPage.Issues` carry the extraction issues of the page (the text issues, plus
what only the image pass found, such as a defect after the text pass stopped at its text limit); the defects of the
structure tree itself stay in `PdfStructureTree.Issues`, which have no page. The layout analysis attributes them to the
pages they concern (see *Diagnostics* under *Layout Analysis*), and `pdfkit text --show-issues` prints them (see
*Inspecting Files*).

### Ligatures, Normalization, and Private Use Characters

Text as the fonts map it is not always the text a program wants to read. A ligature glyph maps to one character such as
U+FB01 (fi), symbol and icon fonts map bullets and pictograms to private use code points that mean nothing without the
font, and a letter with an accent can be one character or two. PdfKit never shapes or rewrites text on its own: with the
default options `PdfPageText.Text` is exactly what the fonts give, as in earlier releases. Two options clean it up, and
a count and an issue tell you where the text cannot be read:

```csharp
var options = new PdfTextExtractionOptions
{
    ExpandLigatures = true,                          // U+FB00..U+FB06 and U+FB13..U+FB17 become letters
    UnicodeNormalization = PdfUnicodeNormalization.NFKC, // None (default), NFC, or NFKC
};
var text = PdfTextExtractor.Extract(page, options);
Console.WriteLine(text.Text);
if (text.Statistics.PrivateUseCount > 0)
{
    Console.WriteLine($"{text.Statistics.PrivateUseCount} letters are private use characters (symbol fonts, icons).");
}
```

`ExpandLigatures` replaces the Latin ligatures U+FB00 to U+FB06 (`ff`, `fi`, `fl`, `ffi`, `ffl`, and `st` for both
st forms) and the Armenian ligatures U+FB13 to U+FB17 by their letters. `UnicodeNormalization` applies Unicode
normalization form C (composes a letter and its accent, keeps compatibility characters) or form KC (also turns
ligatures, presentation forms, full-width letters, superscripts, and fractions into ordinary characters; use it for
search and language models, not where the difference matters, such as a formula) after the ligatures are expanded; text
that is not valid Unicode (an unpaired surrogate) is kept as it is. Both options rewrite `PdfPageText.Text` only: the
letters keep the text of their glyphs (a ligature glyph is one letter whose `Text` can be several characters), the text
length limit counts the text as extracted, and an undefined `UnicodeNormalization` value is refused. The static
`PdfTextNormalizer` (`Normalize`, `ExpandLigatures`, and `ContainsPrivateUse`) does the same on any string.

A private use character is a code point of U+E000 to U+F8FF or of the supplementary private use planes.
`PdfLetter.IsPrivateUse` tells for a letter, `PdfPageText.Statistics.PrivateUseCount` counts the letters of a page (a
letter inside an applied `/ActualText` replacement is not counted, as for unmapped glyphs), and one
`PrivateUseCharacters` issue of severity information per font names the font and the number of its glyphs. The text
itself is not changed: PdfKit cannot know what the character stands for. The layout analysis reports the same count as
`PdfLayoutPage.Statistics.PrivateUseCount` and `PdfLayoutDocument.Statistics.PrivateUseCount`, and the layout's text is
cleaned when you read it (see *Block Text and Hyphenation*).

### CJK Text

Japanese, Chinese, and Korean PDF files often use CID-keyed fonts that name a **predefined CMap** (`/Encoding
/UniJIS-UCS2-H`, `/90ms-RKSJ-H`, `/GBK-EUC-H`, `/ETen-B5-H`, `/KSCms-UHC-H`, and so on) instead of embedding one, and
leave out the `/ToUnicode` map. A CID is not text, so the text comes from two Adobe resources: the predefined CMap maps
the codes of the string to CIDs, and the CID to Unicode map of the font's character collection (Adobe-Japan1,
Adobe-GB1, Adobe-CNS1, Adobe-Korea1, or Adobe-KR) maps the CIDs to text. The Core package carries neither, so that
applications without such documents carry no data; the optional `DemaConsulting.PdfKit.CJK` package carries both, as the
unmodified Adobe CMap resources (BSD-3-Clause; 59 predefined CMaps with their vertical variants and five CID to Unicode
maps, about 1.3 MB compressed).

Install the package (see *Installation*) and nothing else is needed: the first time Core meets a predefined CMap that no
registered provider has, it loads the assembly `DemaConsulting.PdfKit.CJK` and registers its provider, and does nothing
when the assembly is absent. The text extraction, the interpreter, the layout analysis, and the tool then decode the
text, with the CIDs and the vertical writing mode of the CMap, and report no unmapped glyphs:

```csharp
using DemaConsulting.PdfKit;

// With the DemaConsulting.PdfKit.CJK package referenced, a page whose Japanese text uses 90ms-RKSJ-H extracts as text
using var document = PdfDocument.Open("japanese.pdf");
var text = PdfTextExtractor.Extract(document.Pages[0]);
Console.WriteLine(text.Text);
```

A font of an Adobe CJK collection without `/ToUnicode` gets its text from the collection's map even when its encoding is
`Identity-H` or an embedded CMap, because its CIDs are the collection's CIDs. A font with a `/ToUnicode` map always
keeps that map's text.

**Trimmed and ahead-of-time compiled applications.** Nothing references the CJK assembly statically, so a trimmer or
native AOT can remove it and the automatic discovery finds nothing. Call the registration once at startup instead; it
works everywhere and registering twice is harmless:

```csharp
DemaConsulting.PdfKit.CJK.PdfKitCjk.Register();
```

**Without the package.** The glyphs of such a font are unmapped (`PdfLetter.HasUnicode` is `false`, the plain text shows
the unmapped placeholder) and one `UnmappedGlyphs` issue per font says why, for example
`predefined CMap UniJIS-UCS2-H (character collection Adobe-Japan1) is not available; reference DemaConsulting.PdfKit.CJK`.
A predefined CMap the package does not carry (the UTF-8, UTF-32, and JIS2004 variants are not predefined CMaps of PDF)
is reported as not available without the suggestion.

**Your own CMaps.** `PdfPredefinedCMaps.Register(IPdfPredefinedCMapProvider)` registers a provider of your own, which
returns the bytes of a CMap resource in Adobe's CMap syntax by name (`bool TryGetCMap(string name, out
ReadOnlyMemory<byte> data)`); providers are asked in registration order and the first with data wins. `Unregister`
removes one and `PdfPredefinedCMaps.IsAvailable(name)` asks whether a name can be had. Core parses each CMap once and
shares it between documents and threads, and the names come from documents, so a provider must use them only as keys.

### Annotation Text

The text of a filled-in form field, a free text note, or a stamp is not in the page's content: the annotation's
appearance stream draws it. By default `Extract` returns the page's own text, exactly as before. To include the text of
annotations, choose their kinds with `PdfTextExtractionOptions.AnnotationAppearances`, a flags enum
`PdfAnnotationAppearanceKinds` (`Widgets`, `FreeText`, `Stamps`, `Others` for every other subtype, and `All`; `None` is
the default; popups are never extracted):

```csharp
using DemaConsulting.PdfKit;

using var document = PdfDocument.Open("application.pdf");
var options = new PdfTextExtractionOptions { AnnotationAppearances = PdfAnnotationAppearanceKinds.Widgets };
var text = PdfTextExtractor.Extract(document.Pages[0], options);

foreach (var annotation in text.AnnotationTexts)
{
    Console.WriteLine($"{annotation.FieldName ?? annotation.Annotation.Subtype?.Value}: {annotation.Text} ({annotation.Source})");
}

// name: Ann Lee (Appearance)
// city: Oslo (FormValue)
```

After the page's content, the extractor runs the normal appearance of each selected annotation in `/Annots` order,
placed in the annotation's rectangle. Each letter it produces has `SourceAnnotation`, `SourceAnnotationIndex`, and, for
a widget, `SourceFieldName`, which are `null` for the page's own letters; `PdfPageText.AnnotationTexts` lists one
`PdfAnnotationText` for each annotation that gave text (the annotation, its index, the field name and `Field`, the
`Text`, the `Source`, and the rectangles), and `PdfPageText.Text` holds each annotation's text on a line of its own
after the page's text. The letters of the appearances come after the letters of the page, so a program that maps letters
to the page's structure (marked-content identifiers) should ignore letters that have a `SourceAnnotation`.

The extractor skips what a viewer does not show: annotations with the `Hidden` or `NoView` flag, and annotations in
optional content that is off in `PdfTextExtractionOptions.OptionalContent` (use `PdfOptionalContentContext.ForPrint` to
extract what prints). The hidden text handling applies to the letters of an appearance like any other. Annotations that
were skipped (and widgets with nothing to read) are counted in one issue of kind `AnnotationAppearance` and severity
`Information` per page, with the count of each reason in its `Context` (`hidden`, `optionalContentOff`, and
`noAppearance`); an appearance that cannot be used or run is a warning of the same kind that names the annotation.

**Form values.** A widget whose field is a text, combo box, or list box field with a value, and that has no usable
appearance or whose form sets `NeedAppearances` (the stored appearance may be out of date), gives the field's value
instead, with the source `FormValue` and no letters (there is no glyph geometry): the text of a text field, or the
display texts of the selected options joined by a comma and a space. The value of a password field is never extracted.
Check boxes, radio buttons, push buttons, and signature fields give no form value; read them with the form API (see
*Reading Forms*), because the symbol a check box draws says little.

The text length limit (`MaxTextLength`) and the issue limit (`MaxIssues`) are shared with the page, and at most 10,000
annotations of a page are examined, after which the page is `IsTruncated` and a `LimitReached` issue names
`MaxAnnotations`. An appearance that draws itself is reported and stopped. Appearance runs are bounded one by one by the
interpreter's limits, so pass a `CancellationToken` when the time must be bounded. As for all text extraction, strings
shown without spaces run together: use the layout analysis to group the letters into words, which also reports the
annotation text as separate items (see *Annotation Text Items* under *Layout Analysis*).

`PdfTextExtractor.ExtractAnnotationAppearances(page, options)` extracts only the annotations (the letters, the text, and
the issues of the annotation pass), for a caller that handles the page's content itself.

### Text Under a Region

To quote what a highlight marks or to label a link with the text it covers, ask the page text for the letters in a
region. The region may be a `PdfQuadrilateral` (the corners of one `QuadPoints` entry, rotated or not), a list of them,
a `PdfRectangle` in page space, or a `PdfDisplayRectangle` in the display space of the page as a viewer shows it (after
the crop box and `/Rotate`):

```csharp
using DemaConsulting.PdfKit;

using var document = PdfDocument.Open("reviewed.pdf");
var page = document.Pages[0];
var text = PdfTextExtractor.Extract(page);

foreach (var annotation in page.GetAnnotations())
{
    switch (annotation)
    {
        case PdfTextMarkupAnnotation highlight:
            Console.WriteLine($"{highlight.Title}: \"{highlight.GetMarkedText(text)}\" - {highlight.Contents}");
            break;
        case PdfLinkAnnotation { Action: PdfUriAction uri } link:
            Console.WriteLine($"[{link.GetLinkText(text)}]({uri.Uri})");
            break;
    }
}

var letters = text.GetLettersIn(new PdfRectangle(72, 690, 300, 710)); // any region, in page space
Console.WriteLine(text.GetTextIn(page.ToDisplay(new PdfRectangle(72, 690, 300, 710)))); // the same, in display space
```

`GetLettersIn` returns the letters in content order, each once, and `GetTextIn` their text: each letter's text, with a
space where the letters are apart (more than a fifth of the point size) or on another line and the text has none. It
does not remove hyphens or reorder; use the layout analysis (*Text Under a Region in a Layout* under *Layout
Analysis*) for text grouped into words and lines. `PdfTextMarkupAnnotation.GetMarkedLetters`/`GetMarkedText` and
`PdfLinkAnnotation.GetLinkLetters`/`GetLinkText` choose the annotation's quadrilaterals, or its rectangle when it has no
`QuadPoints`, and leave out the letters that annotation appearances drew (`SourceAnnotation` set), so the quote is the
page's own text. Hidden letters are not filtered (check `PdfLetter.IsHidden`; `IsVisibilityUndetermined` marks letters
whose visibility PdfKit cannot decide).

**The overlap rule.** A letter is a quadrilateral (its glyph box, which follows the letter's own rotation), and so is a
region, so rotated text and rotated highlights are handled exactly; the rule decides when a letter is "in" the region.
Pass a `PdfOverlapRule` as the last argument:

| Rule | A letter is in the region when |
| --- | --- |
| `Center` (default) | the center of its box is in the region (the boundary counts) |
| `HalfArea` | at least half of its box's area is in the region |
| `Any` | its box shares some area with the region (touching an edge does not count) |
| `Contained` | all of its box is in the region |

The center rule is the default because it needs no area computation and a letter cannot be in two regions that merely
share an edge (one highlight per line quotes each letter once). Comparisons tolerate a rounding error of about a
billionth, so exactly half, or exactly on the boundary, counts as in. A region whose corners are twisted or dented (a
bow tie) is replaced by its bounds, a region without area contains no letter, and a letter without area (a zero-width
glyph) is judged by its center. `PdfLetter.IsIn(region, rule)` tests one letter. A display-space region is mapped back
to page space with the inverse of `PdfPage.DisplayTransform` (`PdfMatrix.TryInvert`), so it is exact on rotated pages.

### Cancellation

Extraction of a hostile or very large page can take long even within its limits. The extraction and reading methods
take a `CancellationToken` as an optional last argument: `PdfTextExtractor.Extract` and `ExtractAnnotationAppearances`,
`PdfImageExtractor.Extract`, `PdfContentInterpreter.Run` and `RunForm`, `PdfStructureTree.Read`,
`PdfFontInventory.Read`, `PdfJavaScriptInventory.Read`, `PdfStructureContent.Link` and `LinkExtracted`, and
`PdfLogicalStructure.Read` and `ReadPage`. Leave it out for no cancellation.

```csharp
using var source = new CancellationTokenSource(TimeSpan.FromSeconds(5));
try
{
    var text = PdfTextExtractor.Extract(page, null, source.Token);
    Console.WriteLine(text.Text);
}
catch (OperationCanceledException)
{
    Console.WriteLine("Extraction took too long and was cancelled.");
}
```

A token that is already cancelled stops the call before it reads anything, and no event reaches a device. A token
cancelled during the call ends it with `OperationCanceledException` at the next check: the interpreter polls the token
at the start of every run, form, and Type 3 glyph, every 64 counted operations (a `TJ` array counts each element, so a
long array is covered), and before it loads a font; the structure reader polls every 256 nodes. A single stream decode
or font parse cannot be interrupted, so cancellation takes effect after it. The exception is never converted into an
issue or swallowed, no partial result is returned, and an interpreter that was cancelled can be run again. A device
that pairs `BeginContent` and `EndContent` (and the marked-content and state events) sees them balanced: before the
exception leaves `Run` or `RunForm`, the interpreter ends every content run that is open (the page, the forms and glyph
procedures being drawn, nested ones included), innermost first, closing the marked content and the saved graphics
states each left open exactly as it does when the device calls `RequestStop()`, so the device can unwind its scope
state; only a token that is already cancelled when the call starts delivers no event at all. In 0.1.0-beta.2 and
earlier the end-of-content events of a cancelled run were not delivered.

Tokens are thread-safe, so any thread can cancel. The documents, interpreters, and extractors are not (see *Disposal and
Thread Safety*): cancel from another thread, but do not use the document from two threads at once. The layout analysis
has the same overloads (see *Analysis Cancellation* under *Layout Analysis*).

## Hidden Text and Optional Content

A page can hold content that a reader never sees. Text extraction returns it anyway, so it needs a decision. PdfKit
reports, for every letter and image, why a reader cannot see it, counts those glyphs per page, and can leave them out.

> **Security: hidden text and prompt injection.** A PDF can carry text that a reader never sees but a text extractor
> returns: invisible render mode (the text layer of a scanned page, which can also hold any words an attacker chooses),
> text clipped away or placed outside the crop box, text in an optional content layer that is off by default, text with
> zero opacity or zero size, text of the same color as its background (white on white, also inside a hairline box or a
> ruled table cell, and in any color space), text of almost the same color, text that a blend mode makes invisible
> (white under Multiply, black under Screen), text covered by a later opaque rectangle or image,
> text smaller than a point or squeezed by a small horizontal scaling, and glyphs that draw nothing (an empty outline, a
> Type 3 glyph that paints nothing). If the extracted text is passed to a language model, such text is an injection
> vector. PdfKit's defaults keep all text included. Consumers that feed models should use
> `PdfHiddenTextHandling.Exclude` (or `Mark` and review the `HiddenText` issue), check `Statistics.HiddenGlyphCount`,
> and treat any page with hidden glyphs as untrusted. The first six reasons are exact (`GlyphDrawsNothing` is exact too,
> but rests on the structure of the font); the others are documented heuristics (see *Heuristic Reasons* below) that
> prefer a miss to a false alarm. Do not treat an empty hidden-glyph count as proof that all text is visible: text over
> a picture or a gradient, text that is faint but above the minimum contrast, and text hidden by shapes that are not
> axis-aligned opaque rectangles are not detected.
>
> **Definite and undetermined.** PdfKit tells two cases apart. *Definite* hidden text is text PdfKit evaluated and found
> not visible whatever a renderer does (invisible render mode, white on a known white, clipped away, covered, too small,
> and so on): `IsHidden`, `Statistics.HiddenGlyphCount`, `Exclude`, and `Mark` act on it. *Undetermined* text is text
> whose visibility PdfKit cannot decide: it is under a soft mask, under a blend mode PdfKit cannot evaluate, or white or
> black over a picture or shape PdfKit cannot see through. **Undetermined means PdfKit cannot decide from the content
> alone; render the page to check.** Undetermined text is not hidden: it is kept (also by `Exclude`), flagged with
> `PdfLetter.IsVisibilityUndetermined`, and counted in `Statistics.UndeterminedGlyphCount`. Consumers that feed models
> should also check `Statistics.UndeterminedGlyphCount` and render the pages where it is above zero. The reason for the
> split is that a consumer such as DocDown renders each PDF page and inspects it visually: when PdfKit cannot tell
> whether text is visible it says "undetermined", not "hidden", so the consumer can send the page to rendering instead
> of losing visible text (a shadow soft mask) or trusting text that a picture hides.

### Visibility Flags and Hidden Text Handling

Every `PdfLetter` and `PdfPageImage` has `HiddenReasons`, a `PdfHiddenReasons` set of flags. The reasons are of two
kinds, **definite** and **undetermined** (the last column of the table below), and two masks of the enum name them:
`PdfHiddenReasons.Definite` and `PdfHiddenReasons.Undetermined` (every single reason is in exactly one of them; `None`
is in neither). `IsHidden` is true when a letter or image has a **definite** reason. A letter also has
`IsVisibilityUndetermined`: true when it has an undetermined reason and no definite one, so `IsHidden` and
`IsVisibilityUndetermined` are never both true. A letter with a definite and an undetermined reason is hidden: all its
flags stay in `HiddenReasons`, it is counted once in the hidden counts (every flag in `HiddenGlyphReasonCounts`), and
never in the undetermined counts, because an unevaluated mask or backdrop cannot make glyphs that are clipped, tiny, or
covered visible (`BackdropUnknown` and `BlendModeUnevaluated` are not even reported next to a definite reason, also when
the definite reason, `Occluded`, is found after the page ran; `SoftMasked` is kept next to one).
`PdfLetter` also has `IsClippedOut`, `IsOutsideCropBox`, and `IsOptionalContentHidden` as shortcuts; `PdfPageImage` has
only definite reasons.

| `PdfHiddenReasons` | The glyph or image is flagged because | Kind |
| --- | --- | --- |
| `InvisibleRenderMode` | Text rendering mode 3 (invisible) or 7 (clip only), as the text layer of a scan | Definite |
| `Transparent` | Every painted channel has zero alpha | Definite |
| `ClippedOut` | Its bounds lie entirely outside the clip of the content | Definite |
| `OutsideCropBox` | Its bounds lie entirely outside the page's crop box | Definite |
| `OptionalContentHidden` | It is in optional content (a layer) that is off | Definite |
| `ZeroSize` | The font size is 0, or an image's quad has no area | Definite |
| `SameColorAsBackground` | (Text, heuristic) Shows its background color, blend mode and alpha applied | Definite |
| `Occluded` | (Heuristic) A later opaque rectangle or image covers its whole box | Definite |
| `SoftMasked` | (Text, heuristic) A soft mask is in effect; the mask is not evaluated | Undetermined |
| `BelowMinimumSize` | (Text, heuristic) Its smaller rendered em size is below `MinimumVisibleFontSize` | Definite |
| `LowContrast` | (Text, heuristic) Contrast with its known background below `MinimumContrast` (1.1) | Definite |
| `GlyphDrawsNothing` | (Text) The glyph draws nothing: an empty outline, or an empty Type 3 procedure | Definite |
| `BlendModeUnevaluated` | (Text, heuristic) A blend mode that cannot be evaluated | Undetermined |
| `BackdropUnknown` | (Text, heuristic) White or black text over a background PdfKit cannot see | Undetermined |

The masks are composite members of the enum: `(letter.HiddenReasons & PdfHiddenReasons.Undetermined) != 0` tests for an
undetermined reason. `ToString()` of a value that has all three undetermined reasons prints `Undetermined`, the name of
the mask.

The flags are always computed. `PdfTextExtractionOptions.HiddenText` decides what the extraction does with hidden
letters, that is, letters with a definite reason: `Include` (the default) records them as before, with their flags;
`Mark` records them and adds one `HiddenText`
issue to the page; `Exclude` leaves them out of `Letters` and `Text` (they are not charged to `MaxTextLength`, except
text found `Occluded` or `GlyphDrawsNothing` through a Type 3 procedure, which are known only after the later content
ran or the procedure ran and so are charged while the page is read) and adds the issue. Letters of undetermined
visibility are never dropped and never add the issue: they are kept by every handling. The page counts them whatever
the handling is:

```csharp
var text = PdfTextExtractor.Extract(page, new PdfTextExtractionOptions { HiddenText = PdfHiddenTextHandling.Exclude });
if (text.Statistics.HiddenGlyphCount > 0)
{
    // For example: "page 3 contains 412 invisible characters (likely an OCR text layer); they were excluded"
    var issue = text.Issues.First(issue => issue.Kind == PdfIssueKind.HiddenText);
    Console.WriteLine(issue.Message);
    foreach (var (reason, count) in text.Statistics.HiddenGlyphReasonCounts)
    {
        Console.WriteLine($"  {reason}: {count}");
    }
}

if (text.Statistics.UndeterminedGlyphCount > 0)
{
    // PdfKit cannot decide from the content alone; render the page to check.
    Console.WriteLine($"{text.Statistics.UndeterminedGlyphCount} glyphs of undetermined visibility; render the page");
    foreach (var (reason, count) in text.Statistics.UndeterminedGlyphReasonCounts)
    {
        Console.WriteLine($"  {reason}: {count}");
    }
}
```

`Statistics.HiddenGlyphCount` counts the hidden (definite) glyphs, and `HiddenGlyphReasonCounts` counts each single
reason of those glyphs (a glyph with two reasons counts once for each, undetermined flags that sit next to a definite
one included). `Statistics.UndeterminedGlyphCount` counts the glyphs with no definite reason and at least one
undetermined reason, and `UndeterminedGlyphReasonCounts` counts each single undetermined reason of those glyphs. A glyph
is in exactly one of the two counts or in neither, so the counts never overlap. Letters
dropped by `IncludeInvisibleText = false` are removed before counting, so they are not counted. With the default
`Include` no `HiddenText` issue is added, and no issue kind exists for undetermined text: it is not a defect of the
file, so the page-level signal is `Statistics.UndeterminedGlyphCount` (above zero: render the page). The message says
"(likely an OCR text layer)" when the invisible render mode
accounts for at least half of the glyphs of the page; this is a heuristic, not a proof. `PdfLogicalPage.Statistics` has
the same counts for the structure reading.

Clipping is judged by the axis-aligned bounds of the clip path (curve control points included, so a visible glyph is
never reported as clipped out because of a curve); text partly inside the clip is visible. Glyph boxes are the
interpreter's font-metric estimates, and a box that only touches the clip or the crop box counts as inside.
`IsOutsideCropBox` assumes the identity initial transform that `Extract` uses.

#### Heuristic Reasons

The reasons from `SameColorAsBackground` on are heuristics from the content and the structure of fonts alone: PdfKit
does not render the page, decode images, evaluate soft masks, or draw glyph outlines, so each rule is conservative and
documented here with its thresholds. They are computed for every letter. The definite ones add to the hidden counts and
to what `Mark` and `Exclude` do, in the text extraction and in the layout (`PdfLayoutOptions.Text.HiddenText`); the
undetermined ones (`SoftMasked`, `BlendModeUnevaluated`, and `BackdropUnknown`) only flag the letter and add to the
undetermined counts. The default `Include` keeps every letter. They also change `Statistics.HiddenGlyphCount`,
`Statistics.UndeterminedGlyphCount`, `IsHidden`, and `IsVisibilityUndetermined` for text that has them, even with the
default.

- **`SameColorAsBackground`** (text). The **background** of a glyph is the paint that covers the **largest share of its
  box**, looked up in the paint recorded before it: an opaque solid rectangle fill of a known color (a `re`, or four
  axis-aligned lines), or the white page where nothing was painted. Each fill counts only for the part of the box that
  later fills do not cover, and the background must cover **more than half** of the box (a tie is unknown). So text
  that is mostly on a dark rectangle is compared with the rectangle, and text with a third of its box on it is compared
  with the page. Paint of an unknown color (an image, a shading, a pattern, a curve or a rotated or half transparent
  shape) that covers **more than a tenth** of the box leaves the background unknown and the text is not flagged as
  `SameColorAsBackground` (white or black text may get `BackdropUnknown` instead, see below); a
  smaller sliver is ignored. **Strokes** have no recorded color, so they are never the background and never a cover:
  the area they paint in the box is added up, a stroke or strokes covering **more than half** of the box also make the
  background unknown (a thick rule under the text), and a thinner one is ignored, so white text that a black hairline
  crosses (`0 0 0 RG 0.5 w 50 75 m 300 75 l S`, then white 12-point text over it) is still the white of the page, and so
  is white text inside a hairline box (`1 1 1 RG 0 w 50 50 200 50 re S`) or a ruled table cell. The area of a stroke of
  axis-aligned lines and rectangles is exact; for curves and diagonal lines it is estimated from the line width and the
  length of the path inside the box, and for a path of more than 32 parts or 16 pieces from its density (a line wider
  than 2 points is taken to cover its bounds), so treat it as an estimate. A stroke under an opaque fill that covers the
  whole box does not count. Both colors are converted to **sRGB** before they are
  compared, and the text matches when every sRGB channel differs by at most 0.03 (about 8 of 255 levels). The
  conversions are:

  - DeviceGray and DeviceRGB are used as they are; DeviceCMYK is `(1 − c)(1 − k)` per channel.
  - CalGray, CalRGB, and Lab go through CIE XYZ with the space's gamma, matrix, white point, and `/Range`, adapted to
    the D65 white of sRGB, so a white of the space (Lab with L = 100) is white; the black point is ignored.
  - ICCBased goes through its `/Alternate` space when it has one with `/N` components, else by `/N` as gray, RGB, or
    CMYK. The profile is not evaluated, and a profile whose `/Range` is not 0 to 1 is unknown.
  - Indexed takes the palette entry and converts it through the base space.
  - Separation and DeviceN go through the tint transform to the alternate space. When the transform cannot be
    evaluated, **no ink** (all tints 0) is the white of the paper and any other tint is unknown. The `None` colorant (a
    separation of it, or DeviceN of only `None`) paints nothing, so it matches any known background.
  - A pattern, an undefined or damaged space, and any color that cannot be converted are unknown: they never match.

  The color compared is what the glyph **shows**: its color composited over the background under the **blend mode** in
  effect with its constant alpha (`ca` for fill, `CA` for stroke, by text rendering mode). All sixteen modes of ISO
  32000-2 §11.3.5 are evaluated with the formulas of the standard, on the sRGB channels: Multiply, Screen, Overlay,
  Darken, Lighten, ColorDodge, ColorBurn, HardLight, SoftLight, Difference, Exclusion, and the non-separable Hue,
  Saturation, Color, and Luminosity (through `Lum`, `Sat`, `SetLum`, `SetSat`, and `ClipColor`); the result is
  `(1 − α) × background + α × blended`. So white text under Multiply on white, and black text under Screen, Lighten,
  Difference, Exclusion, ColorDodge, and (on white) Overlay, ColorBurn, and SoftLight, show white and are
  `SameColorAsBackground`, while colored text under Multiply, or black text under Multiply, Darken, HardLight, or
  Luminosity, shows its color and is not. An array in `/BM` uses its first recognized name, and `Compatible` is Normal.
  Text that only strokes uses the stroke color; text that fills and strokes needs both to match. Glyphs that already
  have a definite reason are not checked. Soft masks and transparency groups drawn with a blend mode are not evaluated
  (a soft mask still gives `SoftMasked`).
- **`LowContrast`** (text). When the background is known (the same rules as `SameColorAsBackground`) and the text, as
  shown after the blend mode and alpha, is not
  within the 0.03 tolerance, the WCAG 2.x contrast ratio `(L1 + 0.05) / (L2 + 0.05)` of the relative luminances of the
  two sRGB colors (the lighter over the darker; 1 is equal, 21 is black on white) is compared with
  `PdfTextExtractionOptions.MinimumContrast`, **1.1 by default**: below it, the text is `LowContrast`. The option must
  be 1 to 21; 1 turns the check off. The two reasons are exclusive: a glyph within the tolerance is
  `SameColorAsBackground` only, and with fill and stroke the weakest channel decides (both must be low contrast). On the
  white page 0.97 and 0.99 gray are `SameColorAsBackground`, 0.96 gray (ratio 1.09) is `LowContrast`, and 0.95 gray
  (1.12) and 0.85 gray (1.42, light watermark text) are not hidden. A light gray text on a light gray fill (0.865 on
  0.9, ratio 1.09) is `LowContrast`. Raise the option to catch fainter text that is still visible: a ratio of 1.5 flags
  0.85 gray on white, and the WCAG minimum of 3 would flag most gray body text on white.
- **`Occluded`** (text and images). One later paint whose region contains the whole glyph box (or image bounds) hides
  it: a filled rectangle (a `re`, or four axis-aligned lines) or an image, painted after it, with constant alpha 1,
  Normal blend mode (a `/BM` array counts as Normal when its first recognized name is), no soft mask, outside a
  transparency group that was drawn translucent, soft masked, or blended, and inside only rectangular clips (a curved
  clip makes the region unknown); an image must also have no `/SMask`, `/Mask`, or `/SMaskInData`, must not be a stencil
  mask, and must have an axis-aligned outline (the image's bounds are used; pixels are never read). A rotated shape, a
  curve, several rectangles in one path, a half covering rectangle, a stroke, and a translucent one do not occlude. At
  most the first 4,096 paints of a page are tracked, and a glyph is checked against at most 64 records per lookup, so a
  page with more paint than that can miss occlusion late in its content (never the other way round). Paint of annotation
  appearances is not tracked, and their letters are never occluded. Occlusion is known only after the later content ran,
  so the reason is added when the result is read; with `Exclude` the occluded letters are then taken out of `Letters`
  and `Text`. A letter that was `BackdropUnknown` or `BlendModeUnevaluated` and is found occluded keeps only `Occluded`
  (and `SoftMasked`, if it has it), and moves from the undetermined counts to the hidden counts.
- **`SoftMasked`** (text, **undetermined**). A soft mask (`/SMask` of a graphics state) is in effect when the glyph is
  painted, directly or through the form that was drawn with one. The mask is not evaluated, and most soft masks
  (shadows, fades, vignettes) leave text readable, so the text is **not hidden**: it is kept by `Exclude`, never marked
  as hidden, and counted in `Statistics.UndeterminedGlyphCount`. Render the page to check. (Version 0.1.0-beta.11
  reported soft-masked text as hidden; see *Migrating from 0.1.0-beta.11*.)
- **`BelowMinimumSize`** (text). The measure is the glyph as rendered, from its full text rendering matrix (font size ×
  horizontal scaling `Tz` × text matrix × the current transformation matrix, in any rotation), and there is **one
  measure for both axes**: the smaller of the **vertical em size** (`PdfLetter.PointSize`, the font size times the
  vertical scale) and the **horizontal em size** (the font size times `Tz` ÷ 100 times the horizontal scale). The
  reason applies when the vertical size is above zero and the smaller of the two is below
  `PdfTextExtractionOptions.MinimumVisibleFontSize`, 1 point by default. The glyph's own advance width is **not** used,
  so a condensed font at an ordinary size is not flagged, and neither are `Tz` values from 80 to 100 at normal sizes.
  Character spacing `Tc` and word spacing `Tw` do not change the size and do not count. Worked examples for 12-point
  text with a minimum of 3 points (the horizontal size is 12 × `Tz` ÷ 100):

  | `Tz` | Horizontal size | `BelowMinimumSize` |
  | --- | --- | --- |
  | 10 | 1.2 points | yes |
  | 20 | 2.4 points | yes |
  | 25 | 3 points | no (not below) |
  | 30 | 3.6 points | no |
  | 80, 100 | 9.6, 12 points | no |

  With the default minimum of 1 point, 12-point text is flagged at `Tz` 8 or less (0.96 point) and not at 9 (1.08
  points). Text with a vertical scale of 0.2 in its text matrix is measured as 2.4 points high. Set the option to 0 to
  turn the check off or to a larger value to be stricter (`PdfLayoutOptions.Text` carries the option for the layout). A
  size of exactly zero is `ZeroSize`.
- **`BlendModeUnevaluated`** (text, **undetermined**). A blend mode other than Normal is in effect that PdfKit cannot
  evaluate: the name in `/BM` is not one of the sixteen modes (an array uses its first recognized name; one without any
  is unrecognized), or the mode is not Normal and the background is unknown (an image, a shading, a curve, or a paint of
  an unknown color lies behind the glyph), so the color it shows cannot be computed. The glyph may still be visible, so
  it is **not hidden**: it is kept by `Exclude`, is not marked as hidden, adds no `HiddenText` issue, and is counted in
  the undetermined counts. It is not given to a glyph that already has a definite reason, and a glyph that does not
  paint is not examined. Text drawn in a Type 3 procedure and under soft masks or blended groups is a documented limit.
- **`BackdropUnknown`** (text, **undetermined**, new). The glyph is painted with the Normal blend mode over a background
  that PdfKit cannot see, and its color could match what is behind it. A background is unknown when an image, a shading,
  a curve, a rotated shape, or a translucent fill covers more than a tenth of the glyph box (the guard of
  `SameColorAsBackground`, unchanged), when strokes cover more than half of it, when no paint covers more than half of
  it, when more than 16 fills overlap it, and when the page has more than 4,096 paints (the paint tracker is then full,
  and every later background is unknown, even where an earlier fill lies, because a dropped paint may cover it; without
  this a page could be flooded with paint so that white on white passed unreported). The reason is given only when all
  of these hold: the glyph has no definite reason, it paints (fill and/or stroke), the blend mode is Normal and
  recognized (other modes give `BlendModeUnevaluated`), the background is unknown for any cause above, and **every
  channel the glyph paints has an extreme color**: a known sRGB color whose three channels are all at least 0.9 (near
  white) or all at most 0.1 (near black). Text that fills and strokes needs both channels extreme; a pattern or a color
  that cannot be converted is not extreme; the `None` colorant is. The color of the paint is judged, not its composite
  with the alpha. So white or black text over a photo is `BackdropUnknown`, while **colored and mid-tone text is not
  flagged**: hiding text over a picture or shape that PdfKit cannot see through needs the white (or black) of a white
  (or dark) region, and colored or gray text matches a random backdrop only by luck. `BackdropUnknown` is not given next
  to a definite reason. It is an advisory: PdfKit does not know that the text is hidden, only that it cannot rule it out
  from the content. Known limits: mid-tone text on a mid-tone backdrop is not flagged, nor is text over a backdrop paint
  that covers less than a tenth of its box, and the band edges (0.9 and 0.1) are sharp: 0.89 gray is not near white.
  Expect false alarms on ordinary documents: black or white body text on a photo, on a rounded box or an ellipse
  (curve), on a translucent highlight, under a thick rule, and on any page with more than 4,096 paints. The cost of a
  false alarm is one rendered page.
- **`GlyphDrawsNothing`** (text). The glyph's text is not white space, a control character, a format character, or a
  combining mark, but the glyph draws nothing. For an **embedded TrueType or OpenType font with TrueType outlines**, its
  `glyf` entry has length 0 or states 0 contours (a composite glyph is never reported); for an **embedded CFF font**,
  the charstring has only numbers, stem hints, hint masks, moves, and the end operator (a line, a curve, a subroutine
  call, or an accent composition makes it not provably empty, so it is not reported). Only the structure is read;
  outlines are never drawn. For a **Type 3 font**, the glyph procedure is interpreted and the glyph is flagged when
  nothing it paints can show: no fill, stroke, image, shading, or text, or only paint that is fully transparent,
  entirely clipped out, in hidden optional content, or a fill without an area (a bounds of no area, or a path of
  collinear points such as a diagonal line). Text the procedure shows counts as painted whatever its Unicode value,
  unless its embedded font gives it no outline. A glyph shown where its paint cannot show (inside an empty clip, outside
  the clip, or in hidden optional content) is not judged, so the same glyph shown elsewhere is not wrongly flagged. The
  first occurrence of such a glyph is found when the result is read; the answer is remembered per font, glyph, and alpha
  context, so later occurrences are flagged as they are shown. A space, a no-break space, other white space, and
  combining marks are exempt, as are glyphs with no Unicode text, and glyphs of standard fonts, Type 1 programs, and
  fonts without a program are not examined.

`PdfLetter.VisibleFraction` is a number from 0 to 1 for text that is partly clipped or partly outside the crop box:
the area of the glyph's box inside the crop box and the clip bounds divided by the box's area. It does not make a
letter hidden (only text with nothing inside is `ClippedOut` or `OutsideCropBox`) and the clip is judged by its bounds,
so it is the most of the glyph that can be seen. `pdfkit text --hidden mark` names the reasons in its warnings, for
example `page 2: 31 hidden glyphs (same color as the background: 28, below the minimum size: 3)` and, for text of
undetermined visibility, `page 2: 12 glyphs with undetermined visibility (soft masked: 9, backdrop not known: 3); render
the page to check`; the newer reasons read
"low contrast with the background", "glyph draws nothing", "blend mode not evaluated", and "backdrop not known".

`PdfPageImage.VisibleFraction` is the same number for an image, less the part that later opaque paint covers: the area
of the image's axis-aligned page-space bounds inside the crop box and the clip bounds, minus the exact area covered by
the union of the later opaque rectangles and images (the covers that give `Occluded` when one contains the whole image:
alpha 1, Normal blend mode, no soft mask, axis-aligned; overlapping covers count once; translucent fills, strokes,
curves, shadings, and masked images cover nothing), divided by the area of the bounds, 1 for an image the content does
not draw. A cover is known only after the later content ran, so the fraction is final when the result is read. A rotated
or skewed image is judged by its bounding box and a non-rectangular clip by its bounds; a rotated image keeps its
fraction under a partial cover and is 0 (and `Occluded`) only when one cover contains its bounds. At most 512 paint
records are examined and 64 covers combined per image, among the first 4,096 paints of the page; past that, covers are
not seen, so the fraction is too large, never too small. Transparency, layers, and soft masks are not part of it (they
are the hidden reasons). Images are hidden as `ClippedOut` or `OutsideCropBox` only when the fraction is 0 by clipping,
and as `Occluded` only when fully covered. A scan whose image is half hidden under a later fill has a fraction of 0.5:

```csharp
foreach (var image in images.Where(image => image.IsDrawn && image.VisibleFraction < 0.5))
{
    Console.WriteLine($"Image {image.ResourceName} is only {image.VisibleFraction:P0} visible");
}
```

```csharp
foreach (var letter in text.Letters.Where(letter => (letter.HiddenReasons & PdfHiddenReasons.SameColorAsBackground) != 0))
{
    Console.WriteLine($"'{letter.Text}' has the color of its background (visible fraction {letter.VisibleFraction:F2})");
}
```

A consumer that wants every disguise reported, and the stricter limits of its own, sets the options once:

```csharp
var options = new PdfTextExtractionOptions
{
    HiddenText = PdfHiddenTextHandling.Mark,
    MinimumContrast = 1.2,        // flags 0.95 gray on white as well (ratio 1.12)
    MinimumVisibleFontSize = 3.0, // flags text under 3 points high, or a glyph narrower than 0.75 points
};
var text = PdfTextExtractor.Extract(page, options);
foreach (var letter in text.Letters.Where(letter => (letter.HiddenReasons & (PdfHiddenReasons.LowContrast | PdfHiddenReasons.GlyphDrawsNothing)) != 0))
{
    Console.WriteLine($"'{letter.Text}' is hidden: {letter.HiddenReasons}");
}
```

### Optional Content

Optional content groups (layers) can be switched on and off by the viewer. `PdfDocument.OptionalContent` is a snapshot
of the catalog's `/OCProperties`; it is never null, and `IsPresent` is `false` (no groups, everything visible) when the
document has none:

```csharp
if (document.OptionalContent is { IsPresent: true } content)
{
    foreach (var group in content.Groups)
    {
        var view = content.IsOn(group, PdfOptionalContentContext.Default);
        var print = content.IsOn(group, PdfOptionalContentContext.ForPrint);
        Console.WriteLine($"{group.Name}: view {(view ? "on" : "off")}, print {(print ? "on" : "off")}, intents {string.Join(", ", group.Intents)}");
    }

    foreach (var issue in content.Issues)
    {
        Console.WriteLine($"[{issue.Severity}] {issue.Message}"); // a malformed /OCProperties is reported, never thrown
    }
}
```

`Groups` holds `PdfOptionalContentGroup` values (`Name`, `Intents`, typed `Usage` with the raw dictionary, `ObjectId`,
and `IsOnByDefault`); `DefaultConfiguration` and `AlternateConfigurations` hold the configurations (`BaseState`, the on,
off, and locked groups, `/RBGroups`, `/Order`, and `/AS` auto states). `IsOn(group, context)` gives the state of a
group, and `IsVisible(oc, context)` evaluates the `/OC` entry of any object, a group or a membership dictionary (`/OCMD`
with `/OCGs`, `/P`, and a `/VE` visibility expression with `And`, `Or`, and `Not`); an entry that is null or unknown is
visible. `FindGroup` finds the group of a reference or dictionary. The evaluation never throws; a malformed or too deep
expression is visible and adds an issue of kind `OptionalContent` to `Issues`.

The parts in detail:

- `PdfOptionalContentGroup`: `Name`, `Intents`, `HasIntent(intent)` (true when the group's intents include `intent` or
  `All`; a null intent is read as `View`), `Usage`, `Dictionary`, `ObjectId`, and `IsOnByDefault`.
- `PdfOptionalContentConfiguration`: `Name`, `Creator`, `Intents`, `BaseState`, `OnGroups`, `OffGroups`, and
  `LockedGroups` (the groups the `/ON`, `/OFF`, and `/Locked` lists name), `RadioButtonGroups` (`/RBGroups`: each inner
  list is a set of groups of which at most one should be on), `ListMode` (`/ListMode`, `AllPages` or `VisiblePages`, or
  `null`), `Order` (the layer panel: a list of `PdfOptionalContentOrderItem`, each with a `Group`, a `Label`, and nested
  `Children`), and `AutoStates` (`/AS`: a list of `PdfOptionalContentAutoState`, each with the `Event` it applies to,
  its `Groups`, and the usage `Categories` it reads: `View`, `Print`, `Export`, `Zoom`, `Language`, or `User`; only the
  first three are applied). Locked and radio button groups, `Order`, and `ListMode` describe the user interface of a
  viewer and are reported, not enforced.
- `PdfOptionalContentBaseState` is the configuration's `/BaseState`, before its `/ON` and `/OFF` lists are applied:
  `On` (every group is on; the default), `Off` (every group is off), and `Unchanged` (the groups keep the state they
  have without the configuration, which is on in the default configuration).
- `PdfOptionalContentEvent` is the event a state is evaluated for: `View` (0), `Print` (1), and `Export` (2).
- `PdfOptionalContentUsage` (the `Usage` of a group) types the `/Usage` dictionary, and `Raw` is the dictionary itself.
  A member is `null` (or empty for `UserNames`) when its entry is absent or of the wrong type:
  - `ViewState`, `PrintState`, and `ExportState` are `true` for `/ON` and `false` for `/OFF`; they drive the auto
    states.
  - `PrintSubtype` is the kind of printed content, for example `Watermark`.
  - `ZoomMin` and `ZoomMax` are the magnifications the group is meant for (`/Zoom /min` and `/max`).
  - `LanguageCode` is `/Language /Lang`, and `LanguagePreferred` is `/Language /Preferred`.
  - `UserType` is `/User /Type` (`Ind`, `Ttl`, or `Org`), and `UserNames` is `/User /Name`.
  - `CreatorInfoCreator` and `CreatorInfoSubtype` are `/CreatorInfo /Creator` and `/Subtype`.
  - `PageElementSubtype` is `/PageElement /Subtype` (`HF`, `FG`, `BG`, or `L`).

  The zoom, language, user, and page element entries describe viewer state that PdfKit cannot know, so they are
  exposed but never applied.
`PdfOptionalContentContext` chooses how the state is evaluated: `Default` (the document's `/D` configuration, intent
`View`, event `View`) and `ForPrint` are ready-made; `Configuration` selects another configuration, `Intent` the intent
(a group whose intent matches neither it nor `All` is ignored), `Event` selects the `/AS` auto states and the usage
state (`View`, `Print`, or `Export`), and `ApplyAutoStates` switches the auto states off. The `/Zoom`, `/Language`, and
`/User` categories are exposed but depend on viewer state, so they are not applied, and `/RBGroups` and locked groups
are reported, not enforced. `PdfAnnotation.OptionalContent` is the `/OC` entry of an annotation, and
`IsOptionalContentVisible(context)` evaluates it with the owning document.

Pass a context to extraction with `PdfTextExtractionOptions.OptionalContent` and
`PdfImageExtractionOptions.OptionalContent`; without one, the default configuration decides:

```csharp
var all = new PdfOptionalContentContext { Configuration = document.OptionalContent.AlternateConfigurations[0] };
var text = PdfTextExtractor.Extract(page, new PdfTextExtractionOptions { OptionalContent = all });
```

### Interpreter: Hidden Content and Clips

`PdfContentInterpreter` evaluates `BDC /OC` marked content (nested, too), the `/OC` entry of forms and image
XObjects, and reports it on the events. `PdfMarkedContent.IsOptionalContentHidden` and
`PdfContentScope.IsOptionalContentHidden` say whether the node or any ancestor is hidden, and each of `PdfGlyphEvent`,
`PdfImageEvent`, `PdfPathEvent`, `PdfShadingEvent`, and `PdfClipEvent` has `IsOptionalContentHidden`. By default every
event is delivered, as before. A renderer sets `PdfInterpreterOptions.SkipHiddenOptionalContent` to stop receiving
the paint events (glyphs, path paints, images, shadings) of hidden content and the run of hidden forms; the marked
content, operation, and clip events and the effect of clips on the state are always delivered. The context comes from
`PdfInterpreterOptions.OptionalContent` (default: the document's default configuration), and the interpreter finds the
document through the resolver of the run, so a raw run with another resolver evaluates no optional content.

The graphics state now tracks the clip as bounds: `PdfGraphicsState.ClipBounds` is the page-space bounds of the
intersection of all clips so far (`null` when unclipped), `IsClipEmpty` says the intersection has no area, and
`IsOutsideClip(bounds)` tests a rectangle. `PdfGlyphEvent.IsClippedOut` and `PdfImageEvent.IsClippedOut` use it. The
exact clip path is not kept, so a rotated or non-rectangular clip can leave a glyph in the corner of its bounds
"inside".

## Listing Images

`PdfImageExtractor.Extract` lists the images a page draws, image XObjects and inline images, including those drawn by
its form XObjects, in content order. An image drawn twice is listed twice; the interpreter's `MaxImages` (100,000 by
default) bounds how many are listed. The parameters of an image drawn many times are read once and shared by all its
draws:

```csharp
using DemaConsulting.PdfKit;

using var document = PdfDocument.Open("report.pdf");
foreach (var image in PdfImageExtractor.Extract(document.Pages[0]))
{
    var box = image.DisplayBounds!.Value;
    var filters = string.Join(", ", image.Filters);
    Console.WriteLine($"{image.ResourceName?.Value ?? "inline image"}: {image.Width} x {image.Height}, " +
                      $"{image.ColorSpaceName?.Value}, {image.BitsPerComponent} bits, [{filters}], " +
                      $"drawn at ({box.X:0.##}, {box.Y:0.##}), {box.Width:0.##} x {box.Height:0.##}");

    var data = image.Decode();
    if (!data.IsComplete && data.RemainingFilters[0].Value == "DCTDecode")
    {
        File.WriteAllBytes($"{image.ResourceName?.Value ?? "inline"}.jpg", data.Data.ToArray());
    }
}

// Im1: 4 x 2, DeviceRGB, 8 bits, [/FlateDecode], drawn at (72, 120), 144 x 72
```

An image fills the unit square of the coordinate system in effect when it is drawn. `Placement` is that system's
transformation, which maps the unit square to page space, `Quad` is the image's outline in page space (its bottom-left
corner at `BottomLeft`, so rotation and mirroring stay visible), `Bounds` its axis-aligned bounds, and `DisplayBounds`
its bounds in display space. `Location` names the operation that draws it, and `MarkedContent` and `Mcid` the marked
content around it.

The image parameters are read from the image dictionary, references resolved: `Width`, `Height`, `BitsPerComponent`,
`RawColorSpace` and `ColorSpaceName`, `Filters` and `DecodeParms`, `IsImageMask`, `SoftMask`, `Mask`, and
`IsInterpolated`. `Source` tells an image XObject (with its `ResourceName`, `ObjectId`, and `Stream`) from an inline
image, whose `Dictionary` has the abbreviated keys and names of inline images expanded (`/W` becomes `/Width`, `/RGB`
becomes `/DeviceRGB`, and so on). Every abbreviation of the PDF standard is expanded, also inside arrays: the keys
`BPC`, `CS`, `D`, `DP`, `F`, `H`, `IM`, `I`, `W`, and `L`, the color spaces `G`, `RGB`, `CMYK`, and `I`, and the filters
`AHx`, `A85`, `LZW`, `Fl`, `RL`, `CCF`, and `DCT`; the `PdfImageEvent.Dictionary` of a custom device (see *Interpreting
Content with a Custom Device*) has the same expanded form.

`Resources` is the resource dictionary of the content stream the image came from: the page's resources for an image the
page draws, a form's own resources (else those of the content that draws it) for an image drawn by a form, and the
dictionary an undrawn image was listed from. A consumer that decodes an inline image reads the color spaces its
`/ColorSpace` name refers to from `Resources` (`ColorSpace` is already resolved through them).

`DecodeArray` is the image's `/Decode` array as numbers, exactly as stored (a CMYK JPEG that some producers invert has
`[1 0 1 0 1 0 1 0]`), or `null` when the image has none or the array cannot be used: it must have two finite numbers for
each color component. `ComponentCount` is the number of color components of the samples (1 for a stencil mask and for
gray, indexed, and separation spaces, 3 for RGB and Lab, 4 for CMYK, the profile's `/N` for ICC based spaces, the number
of colorants for DeviceN; `null` when it cannot be told, for example JPEG 2000 data without a color space), and `Intent`
is the rendering intent name (`/Perceptual`, `/Saturation`, `/RelativeColorimetric`, or `/AbsoluteColorimetric`), or
`null`. The raw entry stays in `Dictionary` (the property cannot be named `Decode`, which is the method that decodes the
data). An unusable `/Decode` array is not hidden silently: the image is still listed, and a `PdfImageExtractor` you ran
yourself has one `ImageDefect` warning in `Issues` for each such image dictionary, with the page and the image object;
the static `Extract` returns only the images.

`EncodedData` is the data as stored. `Decode()` undoes the general-purpose filters (Flate, LZW, ASCII hex, ASCII 85,
and run length, with predictors) and stops before an image compression filter, like `PdfStream.Decode` (see *Streams
and Filters*): JPEG data comes back as the bytes of a JPEG file, and JPEG 2000, CCITT fax, and JBIG2 data stay encoded
with the filters left to apply. PdfKit never decodes pixels or converts colors; pass the data to an imaging library
such as CanvasNet.

`new PdfImageExtractionOptions { IncludeUndrawnImages = true }` also lists, after the drawn images, the image XObjects
in the resources of the page (and of the forms it draws) that the content never draws, with `IsDrawn` `false` and no
placement.

### Color Spaces and Masks as Typed Values

A decoder needs more than the raw `ColorSpace` array and the raw `SoftMask` and `Mask` objects, so each image also has
typed members that describe what PDF object semantics define (the raw members stay). `ColorSpace` is a
`PdfColorSpace` with the `Family` and `ComponentCount` of the color space, and a subclass for each family that has
parameters. Names the resources define (an inline image's `/CS0`, or a base space written as a name) are resolved
through `Resources`, and the abbreviations of inline images are already expanded. It is `null` when the image has no
color space.

```csharp
using DemaConsulting.PdfKit;

using var document = PdfDocument.Open("report.pdf");
foreach (var image in PdfImageExtractor.Extract(document.Pages[0]))
{
    switch (image.ColorSpace)
    {
        case PdfIndexedColorSpace indexed:
            // The palette is HighValue + 1 entries of Base.ComponentCount bytes each
            Console.WriteLine($"Indexed over {indexed.Base.Family}, {indexed.HighValue + 1} entries, {indexed.Lookup.Length} bytes");
            break;
        case PdfIccBasedColorSpace icc:
            Console.WriteLine($"ICC profile of {icc.GetProfileBytes().Length} bytes, {icc.N} components");
            break;
        case PdfSeparationColorSpace spot:
            Console.WriteLine($"{spot.Family}: {string.Join(", ", spot.Colorants)} over {spot.Alternate.Family}");
            break;
        case PdfCalibratedColorSpace cie:
            Console.WriteLine($"{cie.Family}, white point {string.Join(' ', cie.WhitePoint)}");
            break;
    }

    if (image.SoftMaskImage is { } mask)
    {
        Console.WriteLine($"Soft mask {mask.Width} x {mask.Height}, {mask.BitsPerComponent} bits, matte: {mask.Matte is not null}");
    }
}
```

An `Indexed` space has its `Base`, its `HighValue` (0 to 255), and its `Lookup` palette as bytes, from a string or a
decoded stream. An `ICCBased` space has `N`, the optional `Alternate` and `Range`, and `GetProfileBytes()`, which
decodes the profile stream when you call it (limited to 64 MiB). `Separation` and `DeviceN` spaces are a
`PdfSeparationColorSpace` (check `Family`): the `Colorants`, the `Alternate` space, and the `TintTransform`, the
function object (a dictionary, or a stream for a sampled or PostScript function) exactly as stored, and
`TintTransform`, the same function as a `PdfFunction` you can evaluate (see *PDF Functions*; `null` when the
function is not supported or is damaged). `CalGray`, `CalRGB`, and `Lab` spaces are a `PdfCalibratedColorSpace` with
`WhitePoint`, `BlackPoint`, and, where the family has them, `Gamma`, `Matrix`, and `Range`, with the defaults of the
standard where the entry is absent.

A color space that is damaged (a missing required entry), contains itself, or nests more than 8 levels deep is reported
with the family `Unknown` and its `Definition` as found; reading it never throws. `ColorSpace` is read when you
first use it and needs the document to be open.

`SoftMaskImage` is the `/SMask` as a `PdfPageImage` of its own, with its `Width`, `Height`, `BitsPerComponent`,
`DecodeArray`, `Filters`, and data (`Decode()`), and its `Matte` (the `/Matte` colors the image was already blended
with), which is `null` unless the dictionary has one. `StencilMaskImage` is an explicit `/Mask` stream as a stencil mask
image (`IsImageMask` is `true`, one bit unless stated). `ColorKeyMask` is the integers of a `/Mask` array, a minimum and
a maximum for each color component; one that cannot be used is `null` with an `ImageDefect` warning in `Issues`. The
mask images are not drawn (`IsDrawn` is `false`) and have no masks of their own; every draw of an image shares them.

The inputs of the image decoders are typed too. `SMaskInData` is the `/SMaskInData` of a JPEG 2000 image as an `int`: 0
(the default, also for a missing or unusable entry) ignores the alpha channel of the data, 1 uses it as the soft mask,
and 2 uses it as a soft mask with the color premultiplied by it. `JBIG2Globals` is the stream of shared segments that
the parameters of the image's `JBIG2Decode` filter name (`null` when the image has no such filter or no globals), found
whether `/Filter` and `/DecodeParms` are single entries or arrays of equal length (a `null` entry for a filter without
parameters), and `GetJbig2GlobalsBytes()` returns its bytes decoded through the stream's own filters, with a default
limit of 64 MiB (`GetJbig2GlobalsBytes(maxBytes)` chooses another; a stream that exceeds it throws
`PdfFormatException`). Both are read on first use and kept, are safe to read from several threads, and are also on the
image `e.GetImage()` returns. The bytes are decoded afresh on each call.

A device that renders from interpreter events (see *Interpreting Content*) gets the same typed information at paint time
from the event: `e.GetImage()` on the `PdfImageEvent` returns the `PdfPageImage` of the image the event paints, so
`e.GetImage().ColorSpace`, `.SoftMaskImage` (with its `.Matte`), `.StencilMaskImage`, and `.ColorKeyMask` need no
matching of the event to the page-level list by `ObjectId` or `ResourceName`. The image is read when you call
`GetImage()` (an event that is never asked costs nothing), once for each image dictionary: every event of an image
returns the same instance, so the color space is read once however often the image is painted. The returned image is
undrawn (`IsDrawn` is `false`; its `Placement`, `Bounds`, `Location`, and `HiddenReasons` are not set), because the
event already has where and how the image is painted; `e.GetVisibleFraction(page.CropBox)` gives the `VisibleFraction`
of the painted image. Malformed entries are ignored as in the page-level list, without an issue.

```csharp
public override void PaintImage(in PdfImageEvent e)
{
    var info = e.GetImage();
    if (info.ColorSpace is { Family: PdfColorSpaceFamily.Indexed } && info.SoftMaskImage is not null)
    {
        // draw the image from info.EncodedData with its palette and soft mask at e.Placement
    }
}
```

### Converting Samples to the Alternate Space

`PdfColorSpace.TryToAlternate(components, alternate)` maps the components of one sample to the components of its
alternate space in one call, so a decoder does not repeat the tint transform and palette logic. It works on component
values only: no pixels are read and no colors are managed. `AlternateComponentCount` tells how large the `alternate`
span must be (`null` for a space that has no alternate).

- **Separation, DeviceN**: `components` are the tints, one for each colorant (0 to 1); `alternate` receives the
  components of `Alternate`, by the tint transform function.
- **Indexed**: `components` is the index (rounded, clipped to 0 to `HighValue`); `alternate` receives the palette entry
  in the `Base` space, each byte scaled to the component's range (0 to 1; Lab: `L` 0 to 100, `a` and `b` by its `Range`;
  an ICC `Range` when it has one).
- **ICCBased**: `components` are the `N` components; `alternate` receives the same `N` components (the profile is not
  read; they are those of `Alternate`, or of the device space with that many components).
- **Any other space**: nothing is converted and `TryToAlternate` is `false`.

The method returns `false` instead of throwing when the conversion cannot be done: a tint transform that does not load,
has a different number of inputs than colorants or outputs than the alternate space has components, or fails; a palette
that does not hold the entry; an index that is NaN; or a span that is too short. The `alternate` span then holds no
color.

```csharp
if (image.ColorSpace is { AlternateComponentCount: { } count } space)
{
    Span<double> alternate = stackalloc double[count];
    if (space.TryToAlternate([0.75], alternate))
    {
        Console.WriteLine($"A 75 % tint is {string.Join(' ', alternate.ToArray())} in the alternate space");
    }
}
```

## PDF Functions

PDF functions (ISO 32000-2 §7.10) map numbers to numbers. Documents use them for the tint transforms of separation and
DeviceN color spaces, the gradients of shadings, transfer functions, and halftones. `PdfFunction` reads and evaluates
them, so that no consumer needs a copy of the evaluator. It handles component values only: no pixels, no color
management.

```csharp
using DemaConsulting.PdfKit;
using DemaConsulting.PdfKit.Objects;

using var document = PdfDocument.Open("report.pdf");

// A tint transform of a color space
if (image.ColorSpace is PdfSeparationColorSpace { TintTransform: { } tint })
{
    Span<double> alternate = stackalloc double[tint.OutputCount];
    if (tint.Evaluate([0.75], alternate))                 // 75 % tint -> alternate-space components
    {
        Console.WriteLine(string.Join(' ', alternate.ToArray()));
    }
}

// Any function object: a shading's /Function entry may be one function or an array of one-output functions
IReadOnlyList<PdfFunction> functions = PdfFunction.LoadAll(document, shading.Get("Function"));
```

- **`PdfFunction.Load(resolver, object)`** loads a function dictionary or stream (direct or by reference). It never
  returns `null`: for anything that is not a function, or is damaged, unsupported, or beyond a limit, it throws a
  `PdfException` (`format.malformed`, `feature.unsupported`, or `limit.exceeded`, by the reason `TryLoad` reports). Pass
  the `PdfDocument` as the resolver. **`LoadAll`** also accepts an array of functions, as a shading holds them
  (`/Function [f1 f2 f3]`: evaluate each at the same input and take one output from each, in order); at most 32; one
  function that cannot be loaded makes the whole entry throw. Use `TryLoad` and `TryLoadAll`, which never throw for
  damage, when a damaged function is an ordinary result.
- Types **0** (sampled), **2** (exponential interpolation), **3** (stitching), and **4** (PostScript calculator) are
  supported; `FunctionType` tells which. A sampled function is evaluated by multilinear interpolation, which is exact
  for `/Order 1`; for `/Order 3` (cubic splines) it is also linear, so results between the samples can differ slightly
  from a viewer that uses splines. All operators of §7.10.5 are supported in type 4.
- **`Evaluate(input, output)`** needs at least `InputCount` inputs and room for `OutputCount` outputs (otherwise it
  throws `ArgumentException`), clips each input to `Domain` (a NaN input is the lower bound) and each output to `Range`
  (`null` for type 2 and 3 functions without one), and allocates nothing. It returns `false`, with outputs of 0 clipped
  to the range, when the function fails at run time: a PostScript program that underflows its stack, divides by zero, or
  leaves a boolean, a sample table shorter than it declares, or a result that is NaN or infinite. Check the result
  before using a color.
- A loaded function is immutable, safe for concurrent use, and stays usable after the document is disposed.
- **Why a function failed.** `Evaluate` returns `false`. To learn the reason without an exception, call
  **`PdfFunction.TryLoad(resolver, object, out function, out failure)`** (and **`TryLoadAll`** for an array) or
  **`function.TryEvaluate(input, output, out failure)`**, which does what `Evaluate` does and also reports a
  `PdfFunctionFailure`: `Unsupported` (a function type, a sample width, a program operator, or a stream filter PdfKit
  does not have), `Malformed` (a missing or wrong entry, a program that does not parse, a cycle, or at run time a
  division by zero, a stack underflow, a boolean result, or a result that is NaN or infinite), or `LimitExceeded` (one
  of the limits below, or at run time a program that overflows its operand stack or runs out of instructions). The
  reason is the first defect found, so for a stitching function it is the defect of the piece that failed. Nothing is
  stored on the function: `TryEvaluate` returns the reason, so concurrent calls do not interfere. The catalog codes that
  fit are `PdfErrorCodes.FeatureUnsupported`, `PdfErrorCodes.FormatMalformed`, and `PdfErrorCodes.LimitExceeded`.

  ```csharp
  if (!PdfFunction.TryLoad(document, shading.Get("Function"), out var function, out var failure))
  {
      Console.WriteLine($"No function: {failure}");   // for example Unsupported for /FunctionType 5
  }
  ```

- **`Breakpoints`** lists where a stitching function changes piece, for hard stops in a gradient: the `/Bounds` strictly
  inside `Domain`, ascending and without duplicates, together with the breakpoints of nested stitching pieces, which
  are mapped back into the outer domain through the inverse of the piece's `/Encode` map (so a nested bound at 0.25 in
  a piece that covers 0.4 to 0.8 and is encoded backwards (`1 0`) is listed at 0.7); points that fall outside their
  piece's subdomain are dropped. Types 0, 2, and 4 have none.
- **`EstimatedCost`** is a hint of what one evaluation costs, in relative units, not time: `2^m × n` for a sampled
  function (the samples blended), `1 + n` for an exponential one, `1 +` the largest piece for a stitching one, and the
  number of instructions for a PostScript calculator. Use it to compare functions or to budget evaluations, for example
  per pixel; multiply by the number of evaluations, never by a duration.
- **Limits** (not options): a function has at most 32 inputs and 32 outputs; a sampled function at most 8 inputs and
  4,194,304 samples (`product(Size) × outputs`; at most 16 MiB of decoded data); a stitching function nests at most 16
  deep with at most 1,024 pieces, and a function that contains itself is not loaded; a PostScript program is at most 256
  KiB and 8,192 instructions with blocks at most 16 deep, uses a stack of 100 values, and runs at most 65,536
  instructions. Anything beyond a limit is `null`.

The hidden-text check `SameColorAsBackground` uses the functions: a Separation or DeviceN color is converted through its
tint transform to its alternate space and then to sRGB before it is compared with the background (see *Hidden Text and
Optional Content*).

## Content Operations

`GetContentOperations()` parses the content of a page into a list of `PdfContentOperation` values in content order,
the page's content streams joined as `GetContentData()` joins them. Each operation has its `Operator`, for example `re`
or `Tj`, and its `Operands`, and `ToString()` writes it in the content syntax. An inline image is one operation with
the operator `BI`, its `InlineImageParameters` as written (`GetExpandedInlineImageParameters()` expands the abbreviated
keys and names), and its `InlineImageData`. `Offset` is the byte position of the operation in the parsed content.

The list can be edited and written back with `SetContent`, which replaces the page's content with the operations in
the content syntax. Combined with text extraction, this removes or changes the content a letter or image comes from:
the `Location` of a letter on the page itself is the index of its operation in the list. This removes a "DRAFT" note
and turns the red rectangles blue:

```csharp
using DemaConsulting.PdfKit;
using DemaConsulting.PdfKit.Objects;

using var document = PdfDocument.Open("draft.pdf");
var page = document.Pages[0];
var letter = PdfTextExtractor.Extract(page).Letters.First(found => found.Text == "D");

var operations = page.GetContentOperations();
if (letter.Location.Scope.Kind == PdfContentScopeKind.Page)
{
    Console.WriteLine(operations[letter.Location.OperationIndex]); // (DRAFT) Tj
    operations.RemoveAt(letter.Location.OperationIndex);
}

for (var index = 0; index < operations.Count; index++)
{
    if (operations[index].Operator == "rg")
    {
        operations[index] = new PdfContentOperation("rg", new PdfInteger(0), new PdfInteger(0), new PdfInteger(1));
    }
}

page.SetContent(operations);
document.Save("final.pdf");
```

Operation indexes refer to the list as parsed: parse the content again after storing changes before using the
locations of another extraction. Written back, the operations keep their operators and operand values; comments and the
original spacing are not kept, and real numbers are written with up to 10 decimal places. A new operation takes direct
objects as operands (no references or streams), and `PdfContentOperation.CreateInlineImage` creates an inline image.
`PdfContentOperation.Serialize` writes a list of operations to content bytes, for example for `AppendContent`.

Content shown by a form XObject has a `Location` whose `Scope` is the form: `Scope.Kind` is `PdfContentScopeKind.Form`,
`Scope.ResourceName` and `Scope.ObjectId` name it, `Scope.Stream` is its stream, and `OperationIndex` is the index in
the form's own operations. `Location.GetPath()` returns the operation indexes from the page down to the operation, one
per level. `PdfContentParser.Parse(stream, document)` parses the operations of a form, or of any other content stream.

The parser never throws for malformed content: it records each problem as a `PdfContentIssue` (`Kind`, `Code`,
`Severity`, `Message`, the byte `Offset`, and the `OperationIndex` it relates to), skips what it cannot read, and
continues. The parse methods
throw `PdfFormatException` only when the content exceeds the parsing limits (the number of values, or the stack of
the calling thread):

```csharp
var (operations, issues) = PdfContentParser.ParseWithIssues("BT /F1 12 Tf (Hi) Tj ] ET 1 2"u8.ToArray());
Console.WriteLine(string.Join(" | ", operations)); // BT | /F1 12 Tf | (Hi) Tj | ET
foreach (var issue in issues)
{
    Console.WriteLine($"{issue.Kind} at {issue.Offset}");
}

// UnexpectedToken at 21
// OperandsWithoutOperator at 26
```

`page.ReadContentOperations()` returns the operations of a page together with the issues the same way
(`var (operations, issues) = page.ReadContentOperations();`; the result is a `PdfReadResult` with `Value` and `Issues`).
`new PdfContentParser(content)` with `ReadOperations()` reads the operations one at a time, without building the list,
and its `Issues` property lists the defects found so far.

## Interpreting Content with a Custom Device

The extractors are devices: classes derived from `PdfContentDevice` that a `PdfContentInterpreter` calls as it runs
content. An application writes its own device to see anything else the content draws. Every event method is virtual
and does nothing, so a device overrides only the events it needs:

```csharp
using DemaConsulting.PdfKit;

using var document = PdfDocument.Open("report.pdf");
var device = new FilledAreaDevice();
var interpreter = new PdfContentInterpreter(device);
foreach (var page in document.Pages)
{
    interpreter.Run(page);
}

foreach (var area in device.FilledAreas)
{
    Console.WriteLine(area); // [72 600 172 650]
}

foreach (var (font, count) in device.GlyphsPerFont)
{
    Console.WriteLine($"{font}: {count} glyphs"); // Helvetica: 5 glyphs
}

sealed class FilledAreaDevice : PdfContentDevice
{
    public List<PdfRectangle> FilledAreas { get; } = [];

    public Dictionary<string, int> GlyphsPerFont { get; } = [];

    public override void PaintPath(in PdfPathEvent e)
    {
        if (e.Fill && e.Path.GetBounds() is { } bounds)
        {
            FilledAreas.Add(bounds);
        }
    }

    public override void ShowGlyph(in PdfGlyphEvent e) =>
        GlyphsPerFont[e.Font.BaseFontName] = GlyphsPerFont.GetValueOrDefault(e.Font.BaseFontName) + 1;

    public override void ReportIssue(PdfContentIssue issue) =>
        Console.Error.WriteLine($"{issue.Kind} at {issue.Location}: {issue.Message}");
}
```

The events are read-only structures passed by reference (`in`), so reporting a glyph allocates nothing; copy what you
need to keep. Each event has the `Location` of its operation, the graphics `State` in effect (a `PdfGraphicsState`
with the transformation, colors, line style, text state, font, and transparency parameters), and the innermost open
`MarkedContent` sequence:

- `BeginContent` and `EndContent`: the page, a form XObject (with its matrix, bounding box, and transparency group),
  or a Type 3 glyph procedure starts or ends.
- `ShowGlyph` (`PdfGlyphEvent`): one glyph, with its font, code, Unicode text, CID, glyph ID, glyph name, size, width,
  text rendering matrix, origin, advance, box, and rendering mode.
- `PaintPath` (`PdfPathEvent`): a path is filled or stroked, with its segments in page space (`PdfPath`) and the fill
  rule. `Clip` (`PdfClipEvent`): a clipping path, a form's bounding box, or the text clip at the end of a text object
  (see *Saving and restoring the state* and *Text clips* below).
- `SaveState` and `RestoreState` (`PdfStateEvent`): the graphics state is saved or restored, as the interpreter did it.
- `PaintImage` (`PdfImageEvent`): an image XObject or inline image with its placement, outline, and bounds in page
  space; the data is not decoded. `e.GetImage()` returns the typed `PdfPageImage` of the image (color space, soft mask
  with matte, stencil mask, color-key mask; see *Listing Images*), read when you ask, so a device that
  does not ask pays nothing. `PaintShading` (`PdfShadingEvent`): the `sh` operator.
- `BeginMarkedContent`, `EndMarkedContent`, and `MarkPoint` (`PdfMarkedContentEvent`): marked content, with the tag,
  the properties (named properties resolved), and the MCID.
- `Operation` (`PdfOperationEvent`): every operation before it is executed, including operators PdfKit does not know
  (`IsKnown` is `false`), unless `ReportOperations` is turned off. Its `State` is the state *before* the operation: at
  `cs` it still shows the previous color. `AfterOperation` (`PdfOperationEvent`): the same operation after it
  ran, with the state it produced; `IsExecuted` is `false` for an operation the interpreter skipped (an unknown
  operator, operands that do not match), whose state is unchanged. A `Do` is reported after the form's whole content
  run, so its state is again the invoking content's. An operation that ends in an exception is not reported. A device
  that does not override `AfterOperation` pays one flag test per operation.
- `ReportIssue`: a problem in the content.

`Run(page)` reports positions in page space. `Run(page, transform)` starts from another transformation: passing
`page.DisplayTransform` gives every event in display space. `Run(operations, resources, document, transform)` runs a
list of operations, for example an edited one, and `RunForm(form, document, transform)` runs a form XObject. A form that
has no `/Resources` of its own takes the resources it is given as `inheritedResources`, the way a form drawn by `Do`
takes those of the content that draws it: `RunForm(form, document, transform, page.Resources)`. The form's own resources
always win, and without either there are none.

A device that needs a font, color space, pattern, XObject, or other resource of the content it receives events for does
not have to work out which resource dictionary is active. The `Scope` of every event (and of `BeginContent` and
`EndContent`) holds the `Resources` the content runs with — the page's, the `resources` argument of an operation list,
a form's own `/Resources` else those of the content that draws it, a Type 3 font's `/Resources` else those of the
content that shows the glyph — and the `Resolver` of the document. `Scope.GetResource("Pattern", name)` reads one entry
with its reference resolved and returns `null`, without throwing or reporting an issue, when it is missing or cannot be
read.

A pattern color is resolved for you: after `scn` or `SCN` with a pattern name, `State.FillColor.Pattern` (or
`StrokeColor`) is the pattern object, a stream for a tiling pattern and a dictionary for a shading pattern, looked up in
the `/Pattern` resources active at that operator; `PatternName` is still the name. `Pattern` is `null` when the color
has no pattern or the pattern is not defined, which the interpreter reports as a `MissingResource` issue.

PdfKit does not yet type shadings and patterns, so a renderer reads the raw objects (`PdfShadingEvent.Shading`, and
`Pattern` of the color state) with the object model, passing the document as the resolver. For a shading, `/ShadingType`
(1 to 7) says the kind, and the entries a renderer reads are `/ColorSpace` (parse it with `PdfColorSpace` or read the
name), `/Function` (one function or an array of one-output functions:
`PdfFunction.LoadAll(document, shading.Get("Function"))`), `/Coords` (the two circles or points of an axial or radial
shading), `/Domain` and `/Extend`, `/BBox`, `/Background`, and, for the mesh types (4 to 7), the stream data with
`/BitsPerCoordinate`, `/BitsPerComponent`, `/BitsPerFlag`, `/Decode`, `/VerticesPerRow`, and `/Function`. For a tiling
pattern (the stream), `/PaintType` (1 colored, 2 uncolored), `/TilingType`, `/BBox`, `/XStep`, `/YStep`, `/Matrix`, and
`/Resources`, and its content runs with `RunForm(pattern, document, matrix, inheritedResources)`; for a shading pattern
(the dictionary), `/Shading` and `/Matrix`. A pattern's `/Matrix` maps pattern space to the default coordinate system of
the page, not to the CTM at the time the pattern is used. These entries stay raw until a typed model is added; use
`PdfDictionary.Get<T>` with the document so that references are followed.

`sc` and `SC` take as many numbers as the current color space has components, up to the 32 colorants of a DeviceN
space, so a five-colorant DeviceN color keeps all five components; operands beyond that are reported as an
`OperandMismatch` and the first ones are ignored. ISO 32000-2 defines `sc` and `SC` only for device, CIE-based, and
indexed spaces; used with a Separation, DeviceN, ICC-based, or Pattern space their operands are used all the same, and
one `OperatorOutOfContext` issue per run tells you so.

A soft mask is evaluated in the coordinate system that was current when `gs` set it, which later `cm` operators change.
`State.SoftMask` (a `PdfSoftMask`) keeps that matrix: `Transform` is the CTM at the `gs` operator, next to the mask
dictionary (`Dictionary`, the same instance `State.RawSoftMask` holds), its `Subtype` (`Alpha`, `Luminosity`, or
`Unknown`), the `/G` form XObject as `Group` (resolved; a mask without a usable group is reported as a
`MissingResource` issue), the `Backdrop` color (`/BC`, `null` when absent or malformed), and the `TransferFunction`
(`/TR` as written, `/Identity` included). To evaluate a mask, run its group with
`interpreter.RunForm(mask.Group, document, mask.Transform)` and use the result as the mask of what is painted while
`SoftMask` is set. `State.RawSoftMask` holds the raw dictionary next to the typed `State.SoftMask`; set both if you
copy a state with `with`.

A form whose `/Group` has the subtype `/Transparency` is composited as a whole with the fill alpha, blend mode, and
soft mask in effect when it is drawn, so its content starts with them reset (ISO 32000-2 §11.6.6): `FillAlpha` and
`StrokeAlpha` are 1, `BlendMode` is `/Normal`, and `SoftMask` and `SoftMask` are `null`; they are restored when the
form ends. The reset applies to the content of group forms only (not to other forms or Type 3 glyph procedures, and not
to the other state, including `AlphaIsShape` and `TextKnockout`, which §11.6.6 does not reset). The values before the
reset are `InvokingState` of the `BeginContent` and `EndContent` events, set for every form and Type 3 glyph the
content draws (`null` for the content a run starts with), so a renderer can composite the group with
`InvokingState.FillAlpha`, `BlendMode`, and `SoftMask`, while the content inside starts from `State`. The `Scope`
tells whether it is a group: `IsTransparencyGroup`, `IsIsolated` (`/I`), `IsKnockout` (`/K`), and `RawGroupColorSpace`
(`/CS`); the page scope reports the page's `/Group` the same way. In 0.1.0-beta.1 the content of a group form received
the invoking values unchanged; set `new PdfInterpreterOptions { ResetGroupTransparency = false }` to get that behavior
(the scope properties and `InvokingState` are still set).

The color operators of uncolored content are ignored, as ISO 32000-2 defines (§9.6.5, §8.7.3.3), without an issue: in a
Type 3 glyph procedure after `d1`, and in a form run directly with `RunForm` that is the cell of an uncolored tiling
pattern (`/PatternType 1`, `/PaintType 2`), which takes the color of its use. The ignoring covers the content stream
itself; a form it draws starts with its operators in effect.

**Saving and restoring the state.** A renderer keeps state of its own that follows the graphics state stack (the clip, a
canvas state). Deriving that stack from the `q` and `Q` operations goes wrong: the interpreter stores at most
`MaxStateDepth` saved states (a deeper `q` is counted but not stored, and its `Q` only cancels it), ignores a `Q` that
has no `q` in the same content (a form's `Q` never restores the state of the content that draws it), and restores the
states a content stream left saved when the stream ends. `SaveState` and `RestoreState` report what the interpreter
actually did, with a `PdfStateEvent`: `State` (the state in effect after the event; for a restore the state that was
restored), `Depth` (the number of saved states after the event), `IsStored` (a save pushed its state: `false` beyond
`MaxStateDepth`), `IsApplied` (a restore popped a stored state: `false` for an ignored or only canceling `Q`), and
`Cause` (`PdfStateEventCause.Operator` for `q` and `Q`, `FrameEnd` for the restores of the states a content stream left
saved, innermost first, before its `EndContent`). The events are raised also when `ReportOperations` is off. To mirror
the stack, push your state when a save is `IsStored` and pop it when a restore is `IsApplied`:

```csharp
sealed class ClipMirror : PdfContentDevice
{
    private readonly Stack<MyClip> _saved = new();
    private MyClip _clip = MyClip.Everything;

    public override void SaveState(in PdfStateEvent e)
    {
        if (e.IsStored)
        {
            _saved.Push(_clip);
        }
    }

    public override void RestoreState(in PdfStateEvent e)
    {
        if (e.IsApplied)
        {
            _clip = _saved.Pop();
        }
    }
}
```

Forms and Type 3 glyph procedures are not state events: their content starts from the state that draws them and ends
with `EndContent`, after which the state of the invoking content is back.

**Text clips.** Text shown in rendering mode 4 to 7 clips at the end of its text object. The `Clip` event of kind `Text`
has a `Path` of one estimated rectangle per glyph, as before, and now also `Glyphs` (`IReadOnlyList<PdfGlyphEvent>?`):
the glyph events of the text object in the order they were shown, so a renderer that has the glyph outlines clips with
those, placed by each glyph's `TextRenderingMatrix`. `Glyphs` is `null` for the other kinds of clips.

**Running nested content from a device.** A device that needs a fresh run while one is in progress (the cell of a
tiling pattern, the group of a soft mask, an annotation appearance) cannot call the interpreter that is running it
(`InvalidOperationException`), and a new interpreter would decode every font again (a megabyte-sized TrueType font costs
about a megabyte each time). Create a `PdfInterpreterCache` once and give it to every interpreter, including the ones a
device creates in its callbacks: they share the decoded fonts, while each keeps its own options and limits (a nested run
cannot change the font limit of the run it was started from):

```csharp
var cache = new PdfInterpreterCache();
var renderer = new Renderer(document, cache);
new PdfContentInterpreter(renderer, null, cache).Run(document.Pages[0]);

sealed class Renderer(PdfDocument document, PdfInterpreterCache cache) : PdfContentDevice
{
    public override void PaintPath(in PdfPathEvent e)
    {
        if (e.State.SoftMask is { Group: { } group } mask)
        {
            var maskDevice = new MaskDevice();
            new PdfContentInterpreter(maskDevice, null, cache).RunForm(group, document, mask.Transform);
        }
    }
}
```

The cache is not thread-safe: use one cache per thread, with interpreters that run one inside the other or one after the
other, never at the same time on different threads; it keeps the fonts of the documents it served, so create it for the
work on a document and drop it afterwards. `new PdfContentInterpreter(device)` and
`new PdfContentInterpreter(device, options)` keep working and use a cache of their own.

The interpreter is tolerant: it never throws for problems in the content. Operands that do not match an operator, an
operator outside its context, unbalanced `Q` or `EMC` operators, missing resources, unreadable fonts, and recursive
forms are reported to `ReportIssue`, and the run continues; an operator PdfKit does not know is passed to `Operation`
and otherwise ignored. A missing font is replaced by a fallback font with Helvetica metrics.

`PdfInterpreterOptions` bounds the work and the output hostile content can cause. A form that draws another form ten
times, which draws a third ten times, and so on, multiplies everything its last form does from a file of a few
kilobytes, so every limit counts each time a form or a Type 3 glyph procedure runs:

| Option | Default | Bounds |
| --- | --- | --- |
| `MaxStateDepth` | 256 | Nested `q` operators and marked-content sequences |
| `MaxFormDepth` | 32 | Nested forms |
| `MaxType3Depth` | 4 | Nested Type 3 glyphs |
| `MaxOperations` | 50,000,000 | Operations per run, counting `TJ` elements and dash and inline image entries read |
| `MaxGlyphs` | 1,000,000 | Glyphs shown per run |
| `MaxImages` | 100,000 | Image XObjects and inline images painted per run |
| `MaxShadings` | 100,000 | Shadings painted by `sh` per run |
| `MaxPathSegments` | 10,000,000 | Segments of the painted and clipping paths reported per run |
| `MaxIssues` | 10,000 | Issues reported per run |
| `MaxContentBytes` | 67,108,864 (64 MiB) | Bytes decoded per run from the content of the page, forms, and glyphs |
| `MaxContentValues` | 8,388,608 | Parsed operations and operands kept per run, in units of about 50 bytes |
| `MaxFontBytes` | 268,435,456 (256 MiB) | Bytes decoded per run from font programs, CMaps, and CIDToGIDMaps |

A run that reaches one of the five counting limits (`MaxOperations` to `MaxPathSegments`) stops and reports one
`OperationLimitReached` issue naming the limit. Past `MaxIssues`, one `IssueLimitReached` issue is reported and later
issues are not, but the run continues; the issue of a stopped run is always reported. The problems the parser finds in
a form are reported once per run, however often the form is drawn. A form or glyph procedure is decoded and parsed once
per run; a content stream that would exceed `MaxContentBytes` or `MaxContentValues`, or that cannot be read, is skipped
and reported as `UnreadableContent` each time it is drawn, and one that exceeds a limit uses up what is left of it.

The default `MaxContentBytes` is 64 MiB; it was 256 MiB in 0.1.0-beta.1. The lower default bounds the memory a
hostile, highly compressed content stream can cost (a Flate filter stops decoding as soon as the limit is reached, and
a run of junk bytes longer than an operator is skipped without being copied). A page whose content legitimately decodes
to more than 64 MiB is skipped and reported as `UnreadableContent` naming `MaxContentBytes`; set the option explicitly,
for example `new PdfInterpreterOptions { MaxContentBytes = 256L * 1024 * 1024 }`, to read such a page.

Fonts are bounded the same way. A font is loaded once per interpreter (or once per `PdfInterpreterCache` that
interpreters share), and a font program, ToUnicode or encoding
character map, or CIDToGIDMap that several fonts share is decoded once. Each font stream may decode to at most 64 MiB (a
program), 16 MiB (a character map), or 1 MiB (a CIDToGIDMap), and all the font streams a run decodes count against
`MaxFontBytes`. A font whose stream does not fit is loaded without it, so its text falls back to its encoding, and is
reported as a `FontError` naming the limit; it is loaded again in the next run.

The limits bound how often things happen, and the interpreter keeps the work and the payload of each event small: work
that grows with an operand (an inline image's parameters, a dash array, a graphics state dictionary, a resource lookup)
is done once per run and shared, a dash array of more than 1,024 elements or a name operand of more than 255 characters
makes the operation be skipped with an issue, and a stream's filter chain may name at most 16 filters. A device that has
what it needs can end a run early by calling the protected `RequestStop` method. `SkipInvisibleText` leaves out glyphs
in rendering mode 3, `InterpretType3Glyphs` (`true` by default) runs the procedures of Type 3 glyphs, and
`ReportOperations` (`true` by default) raises the `Operation` and `AfterOperation` events. `Run` throws only for null
arguments, a disposed document, and exceptions thrown by the device; a content stream that cannot be loaded or decoded
is skipped and reported as `UnreadableContent`, a font that cannot be read as a `FontError`, and hostile content and
fonts stay within the limits above.

The interpreter decodes each font once and keeps it, so use one interpreter for the pages of one document. An
interpreter is not thread-safe, and a device must not start another run on the interpreter that is calling it (see
*Running nested content from a device*). To
extract text or images with other options, run an extractor with your own interpreter from the identity
transformation:

```csharp
var extractor = new PdfTextExtractor(page);
new PdfContentInterpreter(extractor, new PdfInterpreterOptions { MaxOperations = 100_000, MaxGlyphs = 50_000 }).Run(page);
var text = extractor.GetResult();
```

### Render-wide Budgets

The limits above bound one run. A renderer that runs nested interpreters (the cells of tiling patterns, soft-mask
groups, Type 3 glyph procedures) from a device callback would multiply them: every nested run gets a full set. To bound
the whole render, create one `PdfInterpreterBudget` and give it to every interpreter of the render through
`PdfInterpreterOptions.SharedBudget`:

```csharp
var cache = new PdfInterpreterCache();
var budget = new PdfInterpreterBudget(new PdfInterpreterOptions { MaxOperations = 100_000_000 });
var options = new PdfInterpreterOptions { SharedBudget = budget };

new PdfContentInterpreter(device, options, cache).Run(page);   // and every nested interpreter the device starts
Console.WriteLine($"{budget.Consumed.Operations} of {budget.Limits.Operations} operations, {budget.Remaining.Glyphs} glyphs left");
```

The budget takes its totals from the limits of the options it is created from (every counted limit: content bytes,
parsed content values, font bytes, operations, glyphs, images, shadings, and path segments), or from explicit totals
(`new PdfInterpreterBudget(maxOperations: 1_000_000)`; a total that is not given is unlimited). Each interpreter
charges the budget for everything it charges its own run limits for, and the effective limit of a run is the smaller of
the run's limit and what is left of the budget, so the per-run limits still apply. A spent budget behaves as a spent
run limit: the same `OperationLimitReached`, `UnreadableContent`, and `FontError` issues with the same codes
(`limit.exceeded`, `limit.decoded-size`) and `LimitName` (`MaxOperations`, `MaxContentBytes`, and so on), and a
`LimitValue` that is the total of the budget. A run that a limit stops is charged only for the work it did.

A font is charged once, to the run that loads it into the `PdfInterpreterCache`, with the exact bytes its streams
decoded to; a font that is already in the cache costs nothing again, so interpreters that share a budget should share
the cache. A font stream that does not fit what is left of the budget is skipped, and is charged only what its decode
produced before it stopped (a failed Flate, LZW, or run-length decode is charged what was left, since it fails only when
its output does not fit).

A budget is thread-safe: interpreters on different threads may share one (each interpreter, and each cache, still
belongs to one thread at a time). Every counter is reserved with a compare-and-swap loop, so the budget never lets the
interpreters consume more than its totals, however their runs interleave; `Consumed` and `Remaining` are consistent for
each counter, but not across counters while runs are in progress. A budget is not reset: use a new one for the next
render.

`PdfContentInterpreter.Statistics` reports the same eight counts for the latest run of one interpreter as a
`PdfRunStatistics`, so a renderer that does its own accounting does not have to decode and parse the content a second
time to count it. The statistics are final when `Run` returns or throws, are zero before the first run, and start from
zero again with the next run of the same interpreter (add the values up, or share a budget, to total several runs).

## Decoded Fonts

`PdfDocumentFont` is a font of an existing document, decoded for reading: it turns the character codes of shown text
into Unicode text, glyphs, and widths. The interpreter loads the fonts the content uses (`PdfGlyphEvent.Font` and
`PdfLetter.Font`); `PdfDocumentFont.Load` loads one from its font dictionary:

```csharp
using DemaConsulting.PdfKit;
using DemaConsulting.PdfKit.Objects;

using var document = PdfDocument.Open("report.pdf");
var fonts = document.Pages[0].Resources.Get<PdfDictionary>("Font", document) ?? new PdfDictionary();
foreach (var (name, value) in fonts)
{
    var font = PdfDocumentFont.Load(document.Resolve<PdfDictionary>(value)!, document);
    Console.WriteLine($"{name.Value}: {font.Kind} {font.BaseFontName}"); // F1: Type1 Helvetica
    foreach (var code in font.ReadCodes("Hi"u8))
    {
        // code 72: 'H' H, width 0.722
        Console.WriteLine($"  code {code.Code}: '{font.GetUnicode(code.Code)}' {font.GetGlyphName(code.Code)}, " +
                          $"width {font.GetWidth(code.Code)}");
    }

    foreach (var issue in font.Issues)
    {
        Console.WriteLine($"  [{issue.Code}] {issue.Message}");
    }
}
```

`ReadCodes` splits the bytes of a string into character codes: one byte each for simple fonts, and by the codespace
ranges of the character map for composite fonts. For each code, `GetUnicode` gives the text, `GetCid` the CID of a
composite font, `GetGlyphId` the glyph in the embedded font program, `GetGlyphName` the glyph name, `GetWidth` the
horizontal advance (in text space units at a font size of 1), and `GetVerticalMetrics` the advance and origin of
vertical writing. The font also reports its `Kind` (`Type1`, `MMType1`, `TrueType`, `Type3`, `Type0CidFontType0`,
`Type0CidFontType2`, or `Unknown`), `IsComposite`, `BaseFontName`, `StandardFont` (when it is one of the 14 standard
fonts or a common alias such as `Arial,Bold`), its `Descriptor` (a `PdfFontDescriptor` with the flags and metrics),
`FontMatrix`, `IsVertical`, `IsSymbolic`, the embedded `Program` (a `PdfFontProgram`), `DetectedProgramKind` (the format
the program's data actually has), and for Type 3 fonts its glyph procedures.

Text is found in this order: the font's ToUnicode map (a code the map gives an empty destination has no text, and no
other source is consulted for it); for simple fonts, the encoding and its differences (over the
embedded program's built-in encoding when the font names no base encoding), through the glyph names of the Adobe Glyph
List (plus Unicode space names the list lacks, such as `thinspace` for U+2009) and common producer conventions; then the
character map of an embedded TrueType or OpenType program. A composite font without a ToUnicode map gives no text,
unless its CFF program names its glyphs. Embedded Type 1, CFF, TrueType, and OpenType programs are read for their
encodings, glyph names, glyph IDs, and font matrix. The reader of a program is chosen from the program's data, not from
its `/FontFile` entry or `/Subtype`, which producers often get wrong (an OpenType font with CFF outlines declared
`/Type1C`, or a bare CFF program declared `/OpenType`): the font reads the program as what it is and adds a warning when
the declaration disagrees, and `DetectedProgramKind` tells the real format (`PdfFontProgram.Kind` stays the declared
one). For a TrueType font, a code that its encoding gives a named character the font's character map lacks selects no
glyph (glyph 0), where the code's own Unicode value is no substitute: code `0xE0` is U+2021 in `/MacRomanEncoding`, not
U+00E0. A TrueType font without `/Widths` takes its widths from the advances of its embedded program's glyphs; other
fonts take their widths only from the font dictionary (or the standard font metrics).

Loading never throws for a damaged font: what cannot be read is skipped and described in `Issues` (`PdfIssue` values of
kind `FontDefect`, code `font.defect`). An embedded program that decodes to more than 64 MiB, a character map to more
than 16 MiB, or a CIDToGIDMap to more than 1 MiB is not read (`PdfFontProgram.GetData` throws `PdfFormatException`
beyond 64 MiB). Character maps other than Identity-H, Identity-V, and the ones embedded in the file (the predefined CJK
character maps) come from the CJK package when it is referenced (see *CJK Text*); without it, codes in such fonts are
read as two bytes, and their text comes only from the ToUnicode map. A decoded font reads text only; it cannot be used
to show new text (use `PdfStandardFont` or `PdfEmbeddedFont`).

## XMP Metadata

`GetXmpMetadata` returns the document's XMP metadata (the stream the catalog's `/Metadata` entry names) as text, and
`GetXmpMetadataDocument` parses it into an `XDocument`; both return `null` when the document has none. PdfKit does not
interpret the XMP schemas, so read the properties with LINQ to XML:

```csharp
using System.Xml.Linq;
using DemaConsulting.PdfKit;

using var document = PdfDocument.Open("report.pdf");
XNamespace dc = "http://purl.org/dc/elements/1.1/";
var title = document.GetXmpMetadataDocument()?.Descendants(dc + "title").FirstOrDefault()?.Value;
Console.WriteLine(title ?? "(no XMP title)"); // Quarterly Report

document.SetXmpMetadata("""
    <x:xmpmeta xmlns:x="adobe:ns:meta/">
      <rdf:RDF xmlns:rdf="http://www.w3.org/1999/02/22-rdf-syntax-ns#">
        <rdf:Description rdf:about="" xmlns:dc="http://purl.org/dc/elements/1.1/">
          <dc:title><rdf:Alt><rdf:li xml:lang="x-default">Quarterly Report, Final</rdf:li></rdf:Alt></dc:title>
        </rdf:Description>
      </rdf:RDF>
    </x:xmpmeta>
    """);
document.Save("report-final.pdf", new PdfSaveOptions { Mode = PdfSaveMode.Incremental });
```

The text is read as UTF-8, or as UTF-16 or UTF-32 when it starts with that encoding's byte order mark, and returned as
stored, including any `<?xpacket?>` wrapper. Parsing refuses document type definitions and never resolves external
resources; metadata that is not well-formed XML throws `PdfFormatException`. Writing refuses a document type too: an
`XDocument` that has one gives `ArgumentException`, like text that has one.

`SetXmpMetadata` takes XML text or an `XDocument`, checks that it is well-formed (`ArgumentException` otherwise), and
writes it as a new, uncompressed UTF-8 metadata stream named by the catalog; saving never compresses metadata, so tools
that scan files for XMP packets find it. `RemoveXmpMetadata` removes the catalog's entry. PdfKit does not keep the XMP
metadata and the document information (`Info`) in step: update both when both should change.

### Typed XMP Properties

`GetXmpInfo` reads the properties applications ask for most and gives them typed, so you do not have to walk the RDF
yourself, and unlike the two methods above it never throws for metadata it cannot read:

```csharp
using DemaConsulting.PdfKit;

using var document = PdfDocument.Open("archive.pdf");
if (document.GetXmpInfo() is { } info)
{
    Console.WriteLine(info.Title);                      // Quarterly Report
    Console.WriteLine(string.Join(", ", info.Creators)); // Ada Lovelace, Grace Hopper
    Console.WriteLine(info.CreationDate);                 // 3/5/2024 10:20:30 AM +02:00
    Console.WriteLine(info.PdfA?.ToString() ?? "not PDF/A"); // PDF/A-2b
    Console.WriteLine(info.PdfUaPart);                  // 1
    foreach (var issue in info.Issues)
    {
        Console.WriteLine($"{issue.Severity}: {issue.Message}");
    }
}
```

`GetXmpInfo` returns `null` only when the document has no metadata stream. The `PdfXmpInfo` has the Dublin Core
`Title`, `Description`, `Rights`, `Creators`, `Subjects`, `Languages`, and `Date`; the XMP Basic `CreatorTool`,
`CreationDate`, and `ModificationDate`; the PDF schema `Producer` and `Keywords`; and the identification `PdfA`
(`PdfAIdentification` with `Part`, `Conformance`, `Revision`, and `Amendment`, and a `ToString` such as `PDF/A-2b`),
`PdfUaPart`, and `PdfUaRevision`. A property the metadata does not have is `null` (a list is empty). The values are what
the metadata claims; PdfKit does not check that the file conforms to PDF/A or PDF/UA.

Each property is read from either form writers produce: an attribute of an `rdf:Description`, or a child element that is
simple text or an `rdf:Alt`, `rdf:Seq`, or `rdf:Bag` of `rdf:li` items. Every description of the packet is searched, and
the `x:xmpmeta` wrapper is not required. A language alternative (`Title`, `Description`, `Rights`) is its `x-default`
item, or its first item when there is none. A property that occurs more than once uses its first occurrence. Dates are
XMP dates (`2024`, `2024-03`, `2024-03-05`, or with a time, a fraction of a second, and `Z` or `+hh:mm`); an absent
field is the earliest value and an absent offset is UTC, as for `PdfDate`.

Metadata in real files is often damaged, so the object reports what it could not read instead of throwing: a stream that
cannot be decoded, text that is not XML, or a document type definition gives `IsWellFormed` `false`, no properties, and
one `MetadataDefect` issue; a value that is not a number or a date, a repeated property, and a cut value are issues too,
and the property is read as absent. The reading is bounded: 1,000 descriptions, 1,000 items of a property, and 65,536
characters of a value, with `IsTruncated` and a `LimitReached` issue when the description limit is reached. Each call
reads the metadata afresh; use `GetXmpMetadataDocument` for properties this view does not have.

## Annotations and Links

`GetAnnotations` reads the annotations of a page in the order of its `/Annots` array, as typed, read-only objects:
`PdfLinkAnnotation` for links, `PdfTextMarkupAnnotation` for highlights, underlines, squiggly underlines, and
strike-outs, `PdfPopupAnnotation` for popups, `PdfTextAnnotation` for sticky notes and state changes,
`PdfFreeTextAnnotation` for free text, and `PdfAnnotation` for every other subtype:

```csharp
using DemaConsulting.PdfKit;

using var document = PdfDocument.Open("manual.pdf");
foreach (var page in document.Pages)
{
    foreach (var annotation in page.GetAnnotations())
    {
        var area = annotation.DisplayRectangle;
        var where = $"page {page.Index + 1} at ({area.X:0.##}, {area.Y:0.##})";
        switch (annotation)
        {
            case PdfLinkAnnotation { Action: PdfUriAction uri }:
                Console.WriteLine($"{where}: link to {uri.Uri}");
                break;
            case PdfLinkAnnotation link
                when (link.Destination ?? (link.Action as PdfGoToAction)?.Destination) is { IsResolved: true } target:
                Console.WriteLine($"{where}: link to page {target.PageIndex + 1} ({target.Kind}, top {target.Top})");
                break;
            case PdfTextMarkupAnnotation markup:
                Console.WriteLine($"{where}: {markup.Subtype?.Value} by {markup.Title}: {markup.Contents}");
                break;
            default:
                Console.WriteLine($"{where}: {annotation.Subtype?.Value ?? "untyped"} annotation");
                break;
        }
    }
}

// page 1 at (72, 78): link to https://example.com/
// page 1 at (72, 98): link to page 2 (XYZ, top 792)
```

Every annotation has its `Subtype`, `Dictionary`, `ObjectId`, `Index` in `/Annots`, `Rectangle` (page space) and
`DisplayRectangle` (display space, as for letters and images), `Contents`, `Name`, `ModificationDate` (the parsed `/M`
date, with the text in `RawModificationDate`), `Flags` (`PdfAnnotationFlags`, for example `Hidden` or `Print`), and, for
markup annotations (`IsMarkup`), `Title` (the author), `Subject`, `CreationDate` (the parsed `/CreationDate`, with the
text in `RawCreationDate`), the linked `Popup`, the `InReplyTo` annotation with its `ReplyType`, and the `Replies` that
refer to the annotation. `QuadPoints` of links and text markup are the exact areas, one `PdfQuadrilateral` each,
oriented so that `BottomLeft` to `BottomRight` follows the text; map them with `page.ToDisplay(quad)`.

A link has an `Action` (`/A`) or a `Destination` (`/Dest`). The actions are `PdfUriAction` (`Uri`), `PdfGoToAction`
(`Destination`), `PdfRemoteGoToAction` and `PdfLaunchAction` (`FileName`, `FileSpecification`, and `NewWindow`; the
remote destination is left as written), `PdfNamedAction` (`Name`, for example `NextPage`), and `PdfAction` for the
others. A `PdfDestination` is resolved to the zero-based `PageIndex` of its page in the document (`IsResolved`), with
its `Kind` (`XYZ`, `Fit`, `FitH`, `FitV`, `FitR`, `FitB`, `FitBH`, `FitBV`, or `Unknown`) and its `Left`, `Top`,
`Right`, `Bottom`, and `Zoom` in the target page's space. Named destinations are looked up in the catalog's `/Dests`
dictionary and `/Names` name tree; a name that is not found gives an unresolved destination with its `Name`.

Reading never throws for malformed annotations: an `/Annots` entry that is not a dictionary or has no valid `/Rect` is
skipped, and `ReadAnnotations()` returns each skipped entry as a `PdfIssue` of kind `AnnotationDefect` (code
`annotation.defect`) with the page index, the `ObjectId` of an indirect entry, the entry's position in the context
key `annotationIndex`, and, when the entry is a dictionary with a `/Subtype` name, that name without the slash in the
context key `annotationSubtype` (so that a skipped comment can be told from a skipped link):
`var (annotations, issues) = page.ReadAnnotations();`. `GetAnnotations()` returns the annotations
alone. The annotations are a snapshot: read them again after changing the page's `/Annots`. To create review
annotations, see *Adding Review Annotations*; links are added with `AddLinkAnnotation` (see *Named Destinations and
Links to Them*), and any other annotation as an object added to the page's `/Annots` array (see *Editing Objects*).

### Review Comments and Their State

Reviewers write sticky notes (`PdfTextAnnotation`: `Contents`, `Title`, `CreationDate`, `IsOpen`, and `Icon`, `Note` by
default) and free text (`PdfFreeTextAnnotation`: `DefaultAppearance`, `RichText`, `Intent`, and `Justification`). What
they decided about a comment is not in the comment but in hidden replies: text annotations that name the comment in
`/IRT` and carry a `State` of a `StateModel` (`Review`: `None`, `Accepted`, `Rejected`, `Cancelled`, `Completed`;
`Marked`: `Marked`, `Unmarked`; the model is implied from the state when the file leaves it out).
`GetReviewState` resolves them:

```csharp
using DemaConsulting.PdfKit;

using var document = PdfDocument.Open("reviewed.pdf");
foreach (var page in document.Pages)
{
    // Comments are the annotations with text that do not reply to another annotation
    foreach (var comment in page.GetAnnotations().Where(a => a is PdfTextAnnotation { State: null } or PdfFreeTextAnnotation && a.InReplyTo is null))
    {
        var state = comment.GetReviewState();
        Console.WriteLine($"{comment.Title}: {comment.Contents}");
        Console.WriteLine($"  {state.ReviewState ?? "no decision"} by {state.ReviewAuthor} on {state.ReviewTime:d}, marked: {state.IsMarked}");
    }
}

// Reviewer: Please use the term "shall".
//   Accepted by Alice on 5/6/2024, marked: True
```

`ReviewState` is the state of the latest `Review` reply (compare with `PdfAnnotationReviewState.Accepted` and the other
constants; a producer's own state is returned as written), and `Marked` is true for `Marked` and false for `Unmarked`;
each is null when there is no such reply. The latest reply is the one with the later modification date (else creation
date), and, when dates are missing or equal, the later one in `/Annots`. `Author` and `Date` are those of the most
recent change of either model, and `HasState` is false for a comment nobody acted on. The replies of a page are indexed
once, so resolving every comment of a large page is cheap.

### Appearance Streams

An annotation is drawn by its appearance stream, a form XObject that its `/AP` dictionary names. `GetAppearance` selects
the stream a viewer shows and tells where it goes on the page (`ReadAppearance` also returns why a damaged appearance is
unusable, as an issue):

```csharp
using DemaConsulting.PdfKit;

using var document = PdfDocument.Open("application.pdf");
foreach (var annotation in document.Pages[0].GetAnnotations())
{
    var (appearance, issues) = annotation.ReadAppearance(PdfAppearanceKind.Normal);
    if (appearance is null)
    {
        // No issue for an annotation that simply has no appearance, one (with a reason) for one that is damaged
        foreach (var issue in issues)
        {
            Console.WriteLine($"{annotation.Subtype}: {issue.Message}");
        }

        continue;
    }

    // The stream, the state it was selected by, and the matrix that places it in the annotation's rectangle
    Console.WriteLine($"{annotation.Subtype}: {appearance.State ?? "-"} -> {appearance.FitMatrix}");
}
```

The kind is `Normal` (`/N`, what a viewer shows at rest), `Rollover` (`/R`), or `Down` (`/D`); a missing rollover or
down appearance is replaced by the normal one, and `IsFallback` says so. An entry that is a dictionary of states (check
boxes, radio buttons, and push buttons have one stream for each state) is indexed by the annotation's `/AS`; without
`/AS`, a widget takes the state its field's value names and then `Off`. An `Off` state without a stream means the
annotation is drawn as nothing and is not a problem.

The form is drawn in its own space. Following ISO 32000-2 §12.5.5, PdfKit transforms the corners of the form's `/BBox`
with its `/Matrix` (`TransformedBox`), fits the smallest upright box around them to the annotation's `/Rect` with a
translation and a scaling (`FitMatrix`), and `FormToPageMatrix` is the form's matrix followed by that fit. To draw or
read the form where a viewer shows it, run the stream with the fit matrix as the initial transformation; the interpreter
applies the form's own matrix itself:

```csharp
var extractor = new PdfTextExtractor(page);
new PdfContentInterpreter(extractor).RunForm(appearance.Stream, document, appearance.FitMatrix);
```

A bounding box or rectangle without area, a missing or invalid `/BBox`, and values that overflow make the appearance
unusable (`null` with a `problem`), never a division by zero. The `NoRotate` and `NoZoom` flags describe how a viewer
anchors an annotation and are not applied.

## Adding Review Annotations

A page adds the annotations of a review: sticky notes, free text, and the four text markups (highlight, underline,
strike-out, and squiggly underline). Each `Add...Annotation` method writes the annotation dictionary, its appearance
stream (so that every viewer shows it, and PDF/A is satisfied), the print flag, the creation and modification dates, a
unique name, and the page, and returns the same typed object that `GetAnnotations` reads back, so that nothing needs
the dictionary layout, `/QuadPoints`, or `/Popup` wiring. What the methods do not take as parameters goes in an options
record, `PdfTextAnnotationOptions`, `PdfFreeTextAnnotationOptions`, or, for the markups,
`PdfMarkupAnnotationOptions`, whose `Markup` property holds the entries every markup annotation has:

```csharp
using DemaConsulting.PdfKit;

using var document = PdfDocument.Open("draft.pdf");
var page = document.Pages[0];

// A comment, and the author's answer to it, as a thread
var comment = page.AddTextAnnotation(
    new PdfRectangle(72, 700, 92, 720),
    "Please use the term \"shall\".",
    new PdfTextAnnotationOptions { Markup = new PdfMarkupAnnotationOptions { Author = "Reviewer A", IncludePopup = true } });
var answer = page.AddTextAnnotation(
    new PdfRectangle(72, 700, 92, 720),
    "Done.",
    new PdfTextAnnotationOptions { Markup = new PdfMarkupAnnotationOptions { Author = "Author", InReplyTo = comment } });

// The decision about the comment: a hidden reply with a review state
page.AddTextAnnotation(
    comment.Rectangle,
    null,
    new PdfTextAnnotationOptions { State = "Accepted", Markup = new PdfMarkupAnnotationOptions { Author = "Lead", InReplyTo = comment } });

document.Save("reviewed.pdf");
```

After the page is read again, `comment.GetReviewState()` is `Accepted` by `Lead`, and `comment.Replies` lists the answer
and the state change (see *Review Comments and Their State*); the returned object is a snapshot, so the replies and
states added later are not in it. `Add...Annotation` returns the annotation to pass as `InReplyTo`; an annotation read
from the same page, with `GetAnnotations`, works as well, but one that has no object of its own (written directly in
`/Annots`), or of another page, is refused with an `ArgumentException`. `ReplyType = PdfAnnotationReplyType.Group`
groups the annotation with the one it refers to, instead of replying to it.

The options give `Author`, `Subject`, `CreationDate` (the time of the call by default), `ModificationDate`, `Name` (a
generated unique name by default), `Color`, and `Opacity`. The icon of a note is `Icon` (`Note`, the default, and every
name other than `Comment` draw a page with a folded corner; `Comment` draws a speech bubble), and `IsOpen` says whether
a viewer shows it open. `IncludePopup` adds a popup window at the default place (right of the annotation), or at the
`PopupRectangle` you give, linked both ways to the annotation. The states of a review (`State`) are `None`,
`Accepted`, `Rejected`, `Cancelled`, and `Completed` of the `Review` model (the default) and `Marked` and `Unmarked` of
the `Marked` model (which `StateModel` can name); a state needs the annotation it refers to, and is refused when it does
not belong to its model. A state change is hidden, as it is not a note that is drawn, and PDF/A forbids hidden
annotations: a PDF/A document does not record states.

Free text takes its font, size, and color as typed values, never as a default appearance string; PdfKit writes the
string (`/F1 12 Tf 0 g`) and the appearance stream, which draws the background (the `Markup.Color`, none by default),
the border (`BorderWidth`, 1 by default, 0 for none), and the text wrapped to the width of the box at spaces and line
feeds, aligned by `Justification`, and clipped to the box:

```csharp
var font = PdfEmbeddedFont.Load("fonts/OpenSans-Regular.ttf");
var remark = page.AddFreeTextAnnotation(
    PdfRectangle.FromSize(72, 560, 220, 60),
    "Moved to chapter 4.\nSee the new table.",
    new PdfFreeTextAnnotationOptions
    {
        Font = font,
        FontSize = 10,
        TextColor = PdfColor.FromRgb(0.7, 0, 0),
        Justification = PdfTextJustification.Center,
        Markup = new PdfMarkupAnnotationOptions { Author = "Reviewer A", Color = PdfColor.FromGray(0.95) },
    });
```

The default font is Helvetica. A document that must conform to PDF/A or PDF/UA needs an embedded font (the standards
require every font program to be embedded), and the standard fonts are reported by `PdfAChecker` as not embedded. The
wrapping is simple: no hyphenation, no shaping, and no rich text.

The text markups take the quadrilaterals of the marked text, one for each line or run, such as the `Quad` of the
extracted letters, and mark the text they cover when they are read back with `GetMarkedText`:

```csharp
var text = PdfTextExtractor.Extract(page);
var firstWord = text.Letters.Take("Reviewed".Length).Select(letter => letter.Quad).ToList();

var highlight = page.AddHighlightAnnotation(firstWord, "Check this word", new PdfMarkupAnnotationOptions { Author = "Reviewer A" });
page.AddStrikeOutAnnotation(firstWord, "Delete");

Console.WriteLine(highlight.GetMarkedText(text)); // Reviewed
```

The quadrilaterals are written in the order viewers use (`/QuadPoints`: top left, top right, bottom left, bottom right),
and their bounds are the rectangle of the annotation, so they must cover an area. The default colors are yellow for a
highlight, green for an underline, and red for a strike-out and a squiggly underline. A highlight is drawn with the
Multiply blend mode, so that the text below stays readable; it needs transparency, which PDF/A-1 does not have. The
lines of the other markups follow the quadrilaterals, so rotated text is marked correctly.

### Tagged and Archival Documents

For PDF/UA, every annotation but a popup must be part of the structure and have a description. Give the annotation a
`contents` text and add the returned annotation to an `Annot` structure element with
`AddAnnotation(page, annotation)`; the builder accepts the typed annotation as well as a reference:

```csharp
var note = page.AddTextAnnotation(new PdfRectangle(72, 650, 92, 670), "Please clarify");
using var holder = document.StructureBuilder.BeginElement(PdfStandardStructureType.Annot);
holder.AddAnnotation(page, note);
```

`PdfUaChecker` still reports an annotation that is not in the structure and a note without text, as it does for a link;
the builders write what the checker needs (the print flag, the appearance stream, and `/Contents`), not what only the
structure can say. PDF/A requires the print flag and an appearance stream for every annotation, which every method
writes, an embedded font for free text, and no hidden annotation.

### Saving the Annotations of an Opened Document

The annotations are new objects of the document, so they are written by both kinds of save. With
`PdfSaveMode.Incremental`, the original bytes stay unchanged and the annotations are added as a new revision, which is
how a review is appended to a document that was signed or distributed:

```csharp
using var document = PdfDocument.Open("distributed.pdf");
document.Pages[0].AddTextAnnotation(new PdfRectangle(72, 700, 92, 720), "A late remark");
document.Save("distributed-reviewed.pdf", new PdfSaveOptions { Mode = PdfSaveMode.Incremental });
```

The methods throw `ArgumentNullException` and `ArgumentException` before anything is added for a null text or list, no
quadrilaterals, an area that has no width or height, and an annotation to reply to that is not on the page, and
`InvalidOperationException` for a page that does not belong to a document; the values of an options record (an opacity
outside 0 to 1, a font size that is not above zero, an undefined `ReplyType`) are refused when the record is created.

## Reading Forms

A form (AcroForm) lets a person fill in a document. `PdfDocument.Form` is a snapshot of the catalog's `/AcroForm`; it is
never null, and for a document without a form `IsPresent` is `false` and the form has no fields. The fields form a
tree; `Fields` lists every node depth first, `RootFields` the
top-level ones, and `TerminalFields` the fields that hold values. Each field has its `FullName` (the partial names
joined with periods), its `FieldType`, and its `Value` as text:

```csharp
using DemaConsulting.PdfKit;

using var document = PdfDocument.Open("application.pdf");
if (document.Form is { } form)
{
    foreach (var field in form.TerminalFields)
    {
        var page = field.Widgets.FirstOrDefault()?.PageIndex + 1;
        Console.WriteLine($"{field.FullName} ({field.FieldType}, page {page}): {field.Value ?? "-"}");
    }

    Console.WriteLine($"{form.FilledFieldCount} filled, {form.SignedFieldCount} signed");
}

// name (Text, page 1): Ann Lee
// newsletter (CheckBox, page 1): Yes
// plan (RadioButton, page 2): Pro
// interests (ListBox, page 2): Art
// signature (Signature, page 2): -
```

`FindField("person.name")` finds a field by its full name (the first when a damaged form repeats a name) and
`FindWidget(objectId)` a widget by its object.

**Inherited attributes.** The type (`/FT`), flags (`/Ff`), value, default value, default appearance, quadding, options,
and maximum length are inherited down the tree, and the properties give the effective values: a field in a group of text
fields is a `Text` field. `DefaultAppearance` and `Quadding` fall back to the form's. `Flags` is a `PdfFormFieldFlags`
(the bits of ISO 32000-2 §12.7):

| Family | Values |
| --- | --- |
| Any field | `None`, `ReadOnly` (1), `Required` (2), and `NoExport` (4) |
| Text fields | `Multiline`, `Password`, `FileSelect`, `DoNotSpellCheck`, `DoNotScroll`, `Comb`, and `RichText` |
| Buttons | `NoToggleToOff`, `Radio`, `PushButton`, and `RadiosInUnison` |
| Choice fields | `Combo`, `Edit`, `Sort`, `MultiSelect`, and `CommitOnSelChange` |

The bit is chosen by the field type, so values of different families share a bit position: `RadiosInUnison` and
`RichText` are the same bit (bit 26, 33554432), as the standard defines them for buttons and for text fields. Test a
flag with `HasFlag` on a field of the type it belongs to: `field.Flags.HasFlag(PdfFormFieldFlags.Comb)` is meaningful
for a text field only. `Comb` divides the field into equal cells (it needs `MaxLength`), `DoNotScroll` stops entry when
the field is full, `FileSelect` makes the value a file path, `NoToggleToOff` keeps one radio button on, `Radio` marks
radio buttons (with `PushButton`, the button's kind), `Sort` asks a viewer to sort the options, `Edit` lets a combo box
take an entry of its own, and `CommitOnSelChange` commits a choice when it is made.

**Text.** `Value` is the text of a text field, decoded from a string, a UTF-16 string, or a rich text stream.
`DefaultValue`, `AlternateName` (the tooltip), `MappingName`, and `MaxLength` are read too. `RawValue` is the value as
stored.

**Choices.** A list box or combo box has `Options`, pairs of an `ExportValue` and a `DisplayValue` (a plain string is
both). `SelectedValues` holds the selected export values, one for a combo box and several for a list that allows
multiple selection (`PdfFormFieldFlags.MultiSelect`), and `SelectedDisplayValues` the texts a person sees; a value that
the options do not list (an edited combo box) is kept as it is. `Value` is the first selected export value.

**Check boxes and radio buttons.** A button's value is the name of a state, which means little by itself, so PdfKit
resolves it: `IsChecked` tells whether the button is on and `ExportValue` gives its value (the name of the on-state, or,
for a group whose states are numbers, the entry of `/Opt` that the number indexes), and `Value` is the export value of a
checked button. Each widget has its own `AppearanceState` (`/AS`), `OnState`, `IsChecked`, and `ExportValue`; a radio
group is one field whose widgets are the buttons. Push buttons and signature fields have no value (`HasValue` is false
for an unsigned signature field).

**Widgets.** `field.Widgets` are the annotations that show a field. A widget has its `PageIndex`, `Rectangle` in page
space, `DisplayRectangle` in display space (as for letters), `Flags` (`PdfAnnotationFlags`), the captions of its
appearance characteristics (`NormalCaption`, `RolloverCaption`, `AlternateCaption`), and `GetAnnotation()`, which gives
the `PdfAnnotation` of the page. The page comes from the widget's `/P` entry or, when it has none, from the page that
lists the widget.

**Form entries.** `NeedAppearances` says that the stored appearances may not show the current values (a viewer should
regenerate them), `DefaultResources` is `/DR`, and `SignatureFlags` is `/SigFlags`.

**Damaged and hostile forms.** Reading never throws for malformed data. The tree is walked iteratively and each node is
entered once, so a cycle or a kid listed under two parents ends at the second visit, and the depth (64 levels), the
number of fields (10,000), the widgets of a field (1,000), the number of entries examined (200,000), the options of a
list (10,000), the length of a value (1 MiB), and the length of a name (1,024 characters for a partial name, 4,096 for a
full name) are bounded. Each defect is an issue of kind `FormDefect` in
`form.Issues`, each limit an issue of kind `LimitReached` whose `LimitName` says which one (`FormFieldDepth`,
`FormFields`, `FormEntries`, `FormWidgets`, `FormOptions`, `FormValueLength`, `FormNameLength`, `FormFullNameLength`, or
`FormAnnotationScan`), and `IsTruncated` is then set. XFA data and the selection indexes (`/I`) are not read, and the
stored appearances of widgets are read only through `GetAppearance` and the opt-in annotation text (see *Appearance
Streams* and *Annotation Text*). The form is a snapshot, read when first requested: read `document.Form`
again from a reopened document after changing the catalog.

## Reading Embedded Files

A PDF can carry other files: the attachments a viewer lists, files attached at a place on a page, the source data of a
hybrid invoice, or the contents of a portfolio. `PdfDocument.EmbeddedFiles` lists them. It is never `null` (an empty
collection when the document embeds nothing), and each item is a `PdfEmbeddedFile`:

```csharp
using DemaConsulting.PdfKit;

using var document = PdfDocument.Open("invoice.pdf");
foreach (var file in document.EmbeddedFiles)
{
    Console.WriteLine($"{file.Name} ({file.MediaType}, {file.Size} bytes, {file.Source}): {file.Description}");
}

// invoice.xml (text/xml, 1432 bytes, Associated): Invoice data
// terms.pdf (application/pdf, 90213 bytes, NameTree): General terms
```

**Where files are found.** `Source` is a set of flags, because one file can be reached in several places:
`NameTree` (the catalog's `/Names /EmbeddedFiles`, the attachments a viewer lists), `Annotation` (a file attachment
annotation; `PageIndex` and `Annotation` say which), and `Associated` (the `/AF` array of the catalog, or of a page, in
which case `PageIndex` is that page). A file reached in more than one place is listed once, identified by its embedded
file stream. The order is: the name tree's files in tree order, the file attachment annotations in page order, the
catalog's associated files, then the pages' associated files.

**Names and properties.** `Name` is the Unicode name (`/UF`) when there is one, else the name (`/F`), else the key the
file has in the name tree (`TreeName`), decoded as a text string. `Description`, `MediaType` (the stream's `/Subtype`,
so `application/pdf`), `Relationship` (`Source`, `Data`, `Alternative`, `Supplement`, `EncryptedPayload`, `FormData`,
`Schema`, `Unspecified`, or another name), `Size` (what the document states in `/Params`; `EncodedSize` is the length of
the stored bytes), `CreationDate`, `ModificationDate`, and `CheckSum` (lowercase hexadecimal) are read when present. A
value that is present but not valid, such as a date that cannot be parsed, reads as `null` and is reported in `Issues`.
`CollectionItem` has the values of the file's columns in a portfolio, as text. `Find(name)` finds the first file whose
`Name` or `TreeName` equals a name (ordinal). `FileSpecification` and `Stream` give the underlying objects.

**The data.** Listing decodes nothing. `GetBytes()` decodes the stream through all of its filters, `OpenRead()` gives a
read-only `Stream` over the decoded bytes (dispose it), and every call decodes afresh. Each filter's output is limited
to 512 MiB; pass a limit of your own to refuse a hostile file early:

```csharp
var file = document.EmbeddedFiles.Find("terms.pdf")!;
try
{
    byte[] bytes = file.GetBytes(maxBytes: 20_000_000);
    Console.WriteLine($"{bytes.Length} bytes, checksum {(file.VerifyCheckSum() is true ? "matches" : "not verified")}");
}
catch (PdfFormatException ex)
{
    Console.WriteLine($"Refused: {ex.Message}");    // malformed data, or more than 20,000,000 bytes
}
```

`GetBytes(long)` throws `ArgumentOutOfRangeException` for a negative limit or one above `Array.MaxLength`,
`PdfFormatException` when the data is malformed or larger than the limit, and `PdfUnsupportedFeatureException` for a
filter PdfKit does not know. `VerifyCheckSum()` compares the MD5 digest of the data with the checksum the document
states (it answers `null` when there is none or it is not 16 bytes). In an encrypted document the data is already
decrypted; the bytes of a file whose relationship is `EncryptedPayload` are returned as stored, and it is the
application's business to decrypt them.

**Writing a file to disk.** The library never writes files, and `Name` is whatever the document's author wrote: it can
contain `..`, path separators, a drive letter, a device name, or control characters. Never use it as a path. Choose a
file name of your own (or reduce `Name` to a sanitized name with no directory part and no reserved names), and write
inside a directory you control.

**Portfolios.** `EmbeddedFiles.Portfolio` is not `null` when the catalog has a `/Collection` dictionary, that is,
when the document asks to be shown as a portfolio. It gives `InitialDocument`, `View` (`D` details, `T` tiles, `H`
hidden), the `Schema` (a `PdfPortfolioField` per column with `Key`, `Name`, `FieldType`, `Order`, `IsVisible`, and
`IsEditable`), and the `SortKeys`.

**Damaged and hostile files.** Reading never throws for malformed data and never loops: the name tree is read with the
limits of the name tree reader (32 levels, 1,048,576 entries, cycles and shared nodes end), at most 10,000 files are
listed, at most 1,000,000 page annotation entries are scanned, at most 1,000 entries of each `/AF` array are read, and
names are cut at 4,096 characters. A specification that names an external file, or has no embedded stream, is skipped
and reported. Each defect is an issue of kind `EmbeddedFileDefect` in `Issues`, each limit an issue of kind
`LimitReached` whose `LimitName` says which one (`EmbeddedFileEntries`, `EmbeddedFileTreeDepth`, `EmbeddedFiles`,
`EmbeddedFileAnnotationScan`, `EmbeddedFileAssociated`, or `PortfolioSchemaFields`), and `IsTruncated` is then set. The
list is a snapshot, read when first requested. A tree nested deeper than 32 levels is read down to that depth, and the
deeper entries are reported as the limit `EmbeddedFileTreeDepth` (limit value 32) with `IsTruncated` set; the limit
`EmbeddedFileEntries` (limit value 1,048,576) is reserved for a tree with too many entries.

## Embedding Files

`PdfDocument.EmbeddedFileBuilder.Add(fileName, data, options)` embeds a file in a document: for example the Markdown
sources a document was compiled from, or the data behind a table. The file name is also the key of the attachment in the
document's name tree, so it must be unique among the attachments, and the method returns the reference of the file
specification. `PdfEmbeddedFileOptions` gives the optional details; the ones that PDF/A-3 asks of an embedded file are
the `MediaType`, the `ModificationDate` date, and the `Relationship`:

```csharp
using System.Text;
using DemaConsulting.PdfKit;

using var document = PdfDocument.Create();
document.AddPage(PdfPageSize.A4);

var markdown = Encoding.UTF8.GetBytes("# Guide\n\nWritten in Markdown.\n");
document.EmbeddedFileBuilder.Add("guide.md", markdown, new PdfEmbeddedFileOptions
{
    MediaType = "text/markdown",
    Description = "Markdown source of this document",
    CreationDate = DateTimeOffset.UtcNow,
    ModificationDate = DateTimeOffset.UtcNow,
    Relationship = PdfAssociatedFileRelationship.Source,
});
document.EmbeddedFileBuilder.Add("notes.txt", Encoding.UTF8.GetBytes("Notes"));

document.Save("attached.pdf");

// Reading it back
using var reopened = PdfDocument.Open("attached.pdf");
var file = reopened.EmbeddedFiles.Find("guide.md")!;
Console.WriteLine($"{file.Name} ({file.MediaType}, {file.Size} bytes, {file.Relationship}, checksum ok: {file.VerifyCheckSum()})");
// guide.md (text/markdown, 31 bytes, Source, checksum ok: True)
```

**What is written.** The data is compressed with Flate into an embedded file stream (`/Type /EmbeddedFile`) whose
`/Params` give the size of the uncompressed data, the dates you gave, and the MD5 checksum of the uncompressed data; the
media type is the stream's `/Subtype`, written as a name with the slash escaped as `#2F`. The file
specification (`/Type /Filespec`) has the name as `/UF` (a Unicode text string) and as `/F` (in ASCII; a character
outside ASCII becomes an underscore), the description, and the stream in `/EF`. The file is listed in the catalog's
`/Names /EmbeddedFiles` name tree, which is written when the document is saved, or when `document.EmbeddedFiles` is read
(which then lists the files added so far): one node for up to 32 files, otherwise a balanced tree, with the attachments
the document already has kept.

**Associated files.** Setting `Relationship` (`Source`, `Data`, `Alternative`, `Supplement`, `EncryptedPayload`,
`FormData`, `Schema`, or `Unspecified`) makes the file an associated file: the specification gets `/AFRelationship` and
is added to the catalog's `/AF` array, or to the `/AF` array of the page you give as `AssociatedPage`. An existing `/AF`
array is extended. The builder does not change the PDF version and does not make a document PDF/A by itself; it only
writes the entries PDF/A-3 needs for the files.

The builder works for a document you opened and modify, also with an incremental update (`PdfSaveMode.Incremental`),
which keeps the original bytes and any signature. It refuses a name that is empty, has control characters, or is already
an attachment (`Contains(fileName)` asks), a media type that is not `type/subtype`, a relationship that is not defined,
a page association without a relationship, and a page of another document, with `ArgumentException`; and more than
10,000 files or 1,000 associated files in one array (the limits of the reader) with `InvalidOperationException`.

## Writing PDF/A-3

`PdfDocument.EnablePdfA(PdfAConformance)` marks a document as PDF/A-3 (ISO 19005-3), level `A3a`, `A3b`, or `A3u`, and
writes the document-level entries that PDF/A needs, at once and again whenever the document is saved. It can be combined
with PDF/UA-1 (call `structure.EnablePdfUa` before or after). This example writes a tagged report as PDF/A-3a and
PDF/UA-1 with its Markdown source embedded, and checks the saved file:

```csharp
using DemaConsulting.PdfKit;

var font = PdfEmbeddedFont.Load(File.ReadAllBytes("OpenSans-Regular.ttf"));
using var document = PdfDocument.Create();
var page = document.AddPage(PdfPageSize.A4);

var content = page.BeginContent();
var paragraph = document.StructureBuilder.BeginElement(PdfStandardStructureType.P);
using (content.Tag(paragraph))
{
    content.BeginText().SetFont(font, 12).MoveText(72, 700).ShowText("Archived report").EndText();
}

content.Finish();
paragraph.End();

document.Language = "en-US";            // level A needs a language and tags
document.Info.Author = "Jane Doe";
document.StructureBuilder.EnablePdfUa("Archived report"); // PDF/UA-1 identification and title
document.EnablePdfA(PdfAConformance.A3a);                 // PDF/A-3a identification and entries
document.EmbeddedFileBuilder.Add("report.md", "# Archived report\n"u8.ToArray(), new PdfEmbeddedFileOptions
{
    MediaType = "text/markdown",
    Relationship = PdfAssociatedFileRelationship.Source,
});
document.Save("report.pdf");

using var reopened = PdfDocument.Open("report.pdf");
foreach (var issue in PdfAChecker.Check(reopened))
{
    Console.WriteLine($"{issue.Kind}: {issue.Message}");
}
```

**What is written.** The XMP metadata gets `pdfaid:part` 3 and `pdfaid:conformance` (`A`, `B`, or `U`), and, when the
metadata uses the PDF/UA identification, the extension schema description for `pdfuaid` that PDF/A requires (an
incomplete description of it is replaced, and it uses the prefix the metadata binds). The XMP
properties are kept equal to the information dictionary (`Title`, `Author`, `Subject`, `Keywords`, `Creator`,
`Producer`, and both dates) at every save, also for values you set after calling `EnablePdfA`; a producer
(`DemaConsulting.PdfKit`) and the two dates are set when they are missing. The catalog gets a `GTS_PDFA1` output intent
with `sRGB IEC61966-2.1` and an embedded ICC profile. The profile is generated in code from the published sRGB
parameters (no profile file is shipped, so there is no license to carry); `PdfIccProfiles.SRgb` gives its bytes. Files
embedded without a relationship become associated files with the relationship `Unspecified`, a media type
(`application/octet-stream` when you gave none), and a modification date. Every full save writes the file identifier
(`/ID`) and the binary comment after the header, and a created document has PDF version 1.7.

**What you must take care of.** `EnablePdfA` writes the entries; it does not make a document conform. Embed every font
(`PdfEmbeddedFont`; the standard 14 fonts are not embedded and are not allowed), tag the content for level A, do not use
what PDF/A-3 forbids (encryption, JavaScript, LZW streams, external content, and others; transparency is allowed in
PDF/A-3), and let the checker find what you missed. An encrypted document cannot be saved as it is
(`PdfSaveOptions.RemoveEncryption` writes a decrypted copy), and saving with `PdfSaveOptions.Encryption` is refused
after `EnablePdfA` (`encryption.pdfa-forbidden`).

`PdfAChecker.Check(document)` returns a list of `PdfAIssue` (`Kind`, `Code`, `Severity`, and `Message`) for the level
the file claims; *Checking PDF/A Files* below lists what it checks per part. It is a checker, not a validator: an empty
result does not mean that the document conforms (glyph widths, other color rules, annotation appearances, and many other
requirements are not checked; device colors are checked against the output intent), so use a validator such as veraPDF
for conformance. Check the saved file, because saving writes entries such as the file identifier. The sample above,
saved with PdfKit, passes the PDF/A-3a, 3b, 3u, and PDF/UA-1 profiles of veraPDF 1.30.4.

## Checking PDF/A Files

`PdfAChecker.Check(document, conformance)` checks a document against the PDF/A level its XMP metadata claims
(`conformance` omitted or `null`), or against the level you name. PdfKit **writes** PDF/A-3 only
(`EnablePdfA` throws `ArgumentOutOfRangeException` for the other members of `PdfAConformance`); it **checks** the levels
below, so you can test files from other producers.

| Level | Based on | Checked by this version | Written |
| --- | --- | --- | --- |
| PDF/A-1a, PDF/A-1b (ISO 19005-1) | PDF 1.4 | Yes | No |
| PDF/A-2a, PDF/A-2b, PDF/A-2u (ISO 19005-2) | PDF 1.7 | Yes | No |
| PDF/A-3a, PDF/A-3b, PDF/A-3u (ISO 19005-3) | PDF 1.7 | Yes | Yes |
| PDF/A-4, PDF/A-4e, PDF/A-4f (ISO 19005-4) | PDF 2.0 | Yes | No |

"Based on" names the PDF version whose features a part allows (PDF/A-1 has no transparency, optional content, or
JPEG 2000 because PDF 1.4 has none); it is not a rule about the file header. The header ranges are in the table of the
rules per part below.

Every member of `PdfAConformance` can be requested. A claim of a part that has no member (a part other than 1 to 4, such
as PDF/A-5) gives one `PdfAIssue` of kind `UnsupportedConformance` and no other issue.

```csharp
using DemaConsulting.PdfKit;

using var document = PdfDocument.Open("report.pdf");

// The level the XMP metadata claims (PDF/A-3b, when it claims nothing, and then MissingIdentification is reported too)
var issues = PdfAChecker.Check(document);
if (issues.Any(issue => issue.Kind == PdfAIssueKind.UnsupportedConformance))
{
    Console.WriteLine("Not checked: " + issues[0].Message);
}
else if (issues.Count == 0)
{
    Console.WriteLine("No common violations found (this is not a conformance certificate).");
}

// A level you name; the claim must satisfy it (a PDF/A-2a file is also PDF/A-2u and PDF/A-2b)
foreach (var issue in PdfAChecker.Check(document, PdfAConformance.A2b))
{
    Console.WriteLine($"{issue.Code}: {issue.Message}");
}

// Which level a call without a level uses
if (document.GetXmpInfo()?.PdfA is { } claim && claim.TryGetConformance(out var level))
{
    Console.WriteLine($"The file claims {level}");
}
```

**How do I tell "not checked" from "valid"?** An empty list always means that no rule of the *resolved* level was found
broken. Every case in which no level could be resolved gives an issue: a file with no claim gives
`MissingIdentification` (and is also checked as PDF/A-3b, the level PdfKit writes); a claim of a part other than 1 to 4
gives `UnsupportedConformance` alone, because the rules of an unknown part cannot be applied; a claim that is not a
valid level of its part (for example PDF/A-2 with the conformance `X`, or PDF/A-4 without `pdfaid:rev` 2020) gives
`IdentificationMismatch` and the file is checked as the base level (B; for PDF/A-4 the base level without a letter) of
that part. With an explicit level, a file
without a claim gives `MissingIdentification`, and a claim that does not satisfy the level (another part, or a weaker
letter; in PDF/A-4 the letter must match exactly) gives `IdentificationMismatch` that names both.
`PdfAIdentification.TryGetConformance` maps a claim to a
`PdfAConformance` member (`false` for a claim that is not a valid level).

**How do I check a file against PDF/A-1?** Run `pdfkit check-pdfa file.pdf --level 1b`, or call `PdfAChecker.Check` with
`PdfAConformance.A1b`, or leave the level out for a file whose XMP metadata claims PDF/A-1. Level 1a also needs tags;
the claim `1a` satisfies a request for `1b`. A file that PdfKit rejects for a JPEG 2000 image or for object streams may
still pass veraPDF (see *Stricter than veraPDF*), and a file that PdfKit accepts may fail veraPDF for rules it does not
check, such as the `/CIDSet` of a subset CID font; run veraPDF for the verdict that counts.

**How do I check a file against PDF/A-4?** Run `pdfkit check-pdfa file.pdf --level 4` (or `4e`, `4f`), call
`PdfAChecker.Check` with `PdfAConformance.A4`, `A4e`, or `A4f`, or leave the level out for a file whose XMP metadata
claims PDF/A-4 (`pdfaid:part` 4, `pdfaid:rev` 2020, and for the engineering and file levels `pdfaid:conformance` `E` or
`F`). A PDF/A-4 file has a `%PDF-2.n` header, no information dictionary (the metadata lives in the XMP packet), and for
level F an `/EmbeddedFiles` entry in the name dictionary of the catalog (veraPDF rule 6.9-5; the name tree may be empty,
and a file that is only associated or attached by an annotation does not count); the checker reports each of these.
Unlike the earlier parts, a file of one level of PDF/A-4 does not satisfy a request for another level of the part.

**What differs per part.** The four parts share one rule set; a level only changes how it is applied:

| Rule | PDF/A-1 | PDF/A-2 | PDF/A-3 |
| --- | --- | --- | --- |
| Header version | 1.0 to 1.7 | 1.0 to 1.7 | 1.0 to 1.7 |
| Tags and Unicode | A: both | A: both; U: Unicode | the same |
| `/Lang` | not required | not required | level A (a PdfKit rule) |
| Output intent profile | ICC 2, `mntr` or `prtr` | ICC 2 or 4, `mntr` or `prtr` | the same |
| Transparency | forbidden | allowed | allowed |
| Optional content (`/OCProperties`) | forbidden | allowed | allowed |
| Cross-reference streams, object streams | forbidden | allowed | allowed |
| JPEG 2000 (`JPXDecode`) | forbidden | allowed | allowed |
| Information dictionary and XMP | must agree, one `dc:creator` | not required | not required |
| XMP extension schemas | required | required | required |
| Attachments | none | PDF/A-1 or PDF/A-2 files only | any format, associated |
| Names of attachments | n/a | `/F` and `/UF` | `/F` and `/UF` |
| Action types | GoTo, GoToR, Thread, URI, Named, SubmitForm | those and GoToE (allow-list) | the same |
| Additional actions (`/AA`) | catalog, widgets, and fields | catalog and pages | the same |
| Annotation types | those of PDF 1.4, no file attachment, sound, or movie | those of ISO 32000-1, no 3D | the same |

PDF/A-4, PDF/A-4e, and PDF/A-4f differ from these parts in the following rules:

| Rule | PDF/A-4 (4e, 4f) |
| --- | --- |
| Identification | part 4, `pdfaid:rev` 2020, and the letter `E` or `F` (none for the base level) |
| Header version | `%PDF-2.n` (2.0 to 2.9) |
| Tags, Unicode, and `/Lang` | not required |
| Information dictionary | absent unless the catalog has `/PieceInfo`; only `/ModDate` |
| XMP extension schemas | not required |
| Transparency, `/OCProperties`, streams, JPEG 2000 | allowed (the `/AS` entry stays forbidden) |
| Output intent profile | ICC 2 or 4, `mntr` or `prtr` |
| Attachments | base: PDF/A-1, 2, or 4 files; 4e and 4f: any format; 4f: an `/EmbeddedFiles` tree (may be empty) |
| Details of attachments | `/F`, `/UF`, a relationship, and a media type; no `/AF` listing |
| JavaScript | allowed |
| Action types | the PDF/A-2 types and JavaScript, RichMediaExecute, GoToDp; 4e: and SetOCGState, GoTo3DView |
| Additional actions (`/AA`) | keys E, X, D, U, Fo, and Bl only |
| Annotation types | those of ISO 32000-1 and projection; 4e adds 3D and rich media; 4f adds file attachment |

The action types are an **allow-list** in every part, as in veraPDF (rules 6.6.1-1 of PDF/A-1 and PDF/A-4, and 6.5.1-1
of PDF/A-2 and PDF/A-3): PDF/A-1 allows only go-to, go-to-remote, thread, URI, named, and submit-form actions; PDF/A-2
and PDF/A-3 also go-to-embedded (GoToE); PDF/A-4 and PDF/A-4f also JavaScript, rich-media-execute, and go-to-DPart
(GoToDp), and PDF/A-4e also set-OCG-state and 3D-view. Everything else is reported as `ForbiddenAction`: an action type
the part does not allow (launch, sound, movie, reset-form, import-data, hide, set-state, no-op, rendition, transition,
and, by part, JavaScript and the others above) by its name, an action type that ISO 32000 does not define by its name
and the list of allowed types, and an action dictionary without `/S`; so is a named action other than page navigation.
The checker looks for actions where a viewer does (the open action, the action of an annotation, an outline item, or a
form field, the entries of an additional-actions dictionary, and the `/Next` actions that follow an action) and in any
dictionary with `/Type /Action` or a known action type; a dictionary that only has an `/S` entry, such as a structure
element or a transparency group, is not an action. An associated file of PDF/A-3 has `/AFRelationship`, a media type,
and an `/AF` entry.

For PDF/A-1 (ISO 19005-1, based on PDF 1.4) the checker reports each kind of transparency by name (an image soft mask, a
graphics state soft mask, a blend mode other than Normal or Compatible, a constant alpha other than 1.0 of a graphics
state or an annotation, and a transparency group on a page or a form: veraPDF rules 6.4-1 to 6.4-6 and 6.5.3-1), the
catalog entry `/OCProperties` (6.1.13-1), embedded files however they are embedded (6.1.11-1 and 6.1.11-2, reported
once), a cross-reference stream (6.1.4-3), object streams, and JPEG 2000 images. **Object streams and JPEG 2000 are
rules of PdfKit only**: they follow from the PDF 1.4 basis of the part, but veraPDF 1.30 does not report them on their
own (a file with object streams also has a cross-reference stream, which veraPDF does report), so a file that PdfKit
rejects for them can still pass veraPDF. The header range is 1.0 to 1.7 as in the other parts: "based on PDF 1.4" says
which features PDF/A-1 allows, and is not a rule that the header must be `%PDF-1.4` (ISO 19005-1, 6.1.2 asks for the
form `%PDF-1.n`, and veraPDF accepts a PDF/A-1b file with `%PDF-1.3` or `%PDF-1.7`). The `/CIDSet` that PDF/A-1 needs in
the font descriptor of each subset CID font (6.3.5-3) is **not checked**, and PdfKit does not write it, so a PDF/A-1
file from a PdfKit-written PDF/A-3 file needs one added before veraPDF accepts it (the sample generator of the
repository does so).

Shared by the parts: an identification that matches, no encryption, a file identifier in an opened file, embedded fonts,
no LZW or Crypt filter, no external content or transfer functions, no `/NeedAppearances true`, no XFA, no automatic
optional content states, and, in PDF/A-1 to PDF/A-3, XMP extension schemas for the properties PDF/A does not predefine.
The information dictionary and the XMP metadata are required to be equal in PDF/A-1 only (title, author with exactly one
`dc:creator`, subject, keywords, creator, producer, and both dates, each when the information entry is present);
PDF/A-2 and PDF/A-3 do not require it, and PDF/A-4 forbids the information dictionary instead.

For PDF/A-4 (ISO 19005-4, based on PDF 2.0) the checker reports a header other than `%PDF-2.n` (6.1.2-1), a missing or
other `pdfaid:rev` than 2020 (6.7.3-5) and a conformance letter other than none, `E`, or `F` (6.7.3-3), a trailer with
an information dictionary unless the catalog has `/PieceInfo` (6.1.3-4) and an information dictionary with an entry
other than `/ModDate` (6.1.3-5; a dictionary that has only `/ModDate` is still reported without `/PieceInfo`), keys
other than E, X, D, U, Fo, and Bl in the additional actions of the catalog, a page, or an annotation that is not a
widget (6.6.3-1), annotation types and actions that the level does not allow (see the table above), attachments that are
not PDF/A-1, PDF/A-2, or PDF/A-4 files in the base level (6.9-3), and a PDF/A-4f file whose name dictionary has no
`/EmbeddedFiles` entry (6.9-5; an empty tree is enough, as it is for veraPDF).
It does not require extension schema descriptions, tags, Unicode mappings, or a language, and it allows transparency,
optional content, and JavaScript. A PDF/A-4 file keeps its metadata in the XMP packet only: a file that still has an
information dictionary is reported for the dictionary, and the fix is to remove it from the trailer. PdfKit does not
write PDF/A-4, so a PDF/A-4 file has to come from another producer (or, as in the sample generator of the repository,
from a PDF/A-3 file whose identification, header, and trailer were changed).

**A PDF/A-2 attachment must be PDF/A.** For every embedded file of a PDF/A-2 file, and of a PDF/A-4 file of the base
level, the checker reads the data (up to 64 MiB for one file), and the file must be a PDF that claims an allowed part
(PDF/A-1 or PDF/A-2; for PDF/A-4 also PDF/A-4) and passes the check of the level it claims (the attachments of
attachments are checked to a depth of 2). Otherwise the file gets an `EmbeddedFileNotPdfA` issue that says why: not a
PDF file, claims PDF/A-3b, no claim, cannot be opened, fails its own check, or is nested too deeply. One call also has a
budget for all attachments together, nested ones included: 256 MiB of decoded data and 1,000 attachments. An attachment
that is larger than what is left, or that comes after the budget is used up, is not verified and is reported (naming how
many were not), never passed; the limits are fixed, because they only guard against hostile files. The same holds for
the list of embedded files: when `PdfDocument.EmbeddedFiles` is cut short by one of its limits or had to skip a file
specification (an external file, a value that is not a dictionary, or no embedded stream), the checker reports that the
embedded files could not be checked completely instead of passing the files it did not see. `/F` and `/UF` of a file
specification must be strings; a null, a missing entry, and a value of another type are reported. veraPDF validates an
attachment completely; PdfKit checks only what it can see. PDF/A-3, PDF/A-4e, and PDF/A-4f allow attachments of any
format.

**Not checked.** What none of the parts has a check for: color space rules other than the device colors below (default
color spaces are only read to exempt a device color, `DeviceGray` is not examined, and the ICC profiles of `ICCBased`
spaces are not validated), image details (alternates, OPI, interpolation, JPEG 2000 boxes), halftones and rendering
intents, content stream operators and resources, fonts beyond "embedded, with a Unicode map for levels A and U" (glyph
widths, CID and TrueType encodings, `.notdef`), implementation limits, stream, cross-reference, and end-of-line syntax,
annotation flags and appearance dictionaries (except the device colors in their content), the actions of widget
annotations (PDF/A-2 to PDF/A-4), form fields, the syntax of the XMP packet, optional content configuration details,
digital signature rules, and the complete validation of embedded PDF files. Per part, in addition: for PDF/A-1 the
`/CIDSet` of subset CID fonts (6.3.5-3); for PDF/A-4 the names and order of optional content configurations (6.10), the
`Requirements`, `AlternatePresentations`, and `PresSteps` entries (6.11 and 6.12), the structure of 3D and rich media
content in level E, and the validity of page-level output intents. For all parts this table is what is checked, and the
rest is left to veraPDF:

| Area | PDF/A-1 | PDF/A-2 | PDF/A-3 | PDF/A-4 |
| --- | --- | --- | --- | --- |
| Identification, letter, revision | Checked | Checked | Checked | Checked |
| Header, file identifier, encryption | Checked | Checked | Checked | Checked |
| Output intent and ICC header | Checked | Checked | Checked | Checked |
| Device colors against the output intent | Checked | Checked | Checked | Checked, with page intent and blending space |
| XMP extension schemas | Checked | Checked | Checked | Not needed |
| Information dictionary | Matches XMP | Not checked | Not checked | Absence rules |
| Fonts embedded, Unicode (A, U) | Checked | Checked | Checked | Embedded only |
| Filters, external streams | Checked | Checked | Checked | Checked |
| Actions and named actions | Checked | Checked | Checked | Checked |
| Additional actions | Catalog, fields | Catalog, pages | Catalog, pages | Allowed keys |
| Annotation types | Checked | Checked | Checked | Checked |
| Transparency, PDF 1.5 features | Forbidden | Allowed | Allowed | Allowed |
| Embedded files | Forbidden | PDF/A files | Associated | By level |
| Other colors, glyphs, appearances | Not checked | Not checked | Not checked | Not checked |

**Device colors.** `DeviceRGB` and `DeviceCMYK` may be used only when the output intent has a color space of that kind
(`EnablePdfA` writes an sRGB intent, so DeviceRGB and DeviceGray are fine and DeviceCMYK is not) or the resources of the
content that uses the color have a device-independent `DefaultRGB` or `DefaultCMYK` color space (ISO 19005-1, 6.2.3.3;
ISO 19005-2 to 19005-4, 6.2.4.3). `PdfAChecker` reports a violation as one `DeviceColorSpace` issue
(`pdfa.device-color-space`) per space with the first places, for example "The document uses DeviceCMYK (a shading in the
page content (page 1), ...), but its output intent has an RGB color space". It follows use, as veraPDF does: flat colors
(`k`, `K`, `cs`), shadings (`sh` and as a pattern), tiling pattern cells, forms, the color space of a transparency
group, drawn and inline images (a CMYK JPEG from `PdfImage.FromJpeg` is the likely hit), annotation appearances (a free
text annotation with a CMYK `TextColor`), Type 3 glyphs (of a font that shows text with any `Tj`, `TJ`, `'`, or `"`,
whatever its operands, with the font taken from the first operand of `Tf`, as veraPDF does), and the base or alternate
of indexed, separation, and DeviceN spaces; a resource that nothing uses is not reported. The scan reads the content of
every page, form, pattern cell, glyph procedure, and appearance stream once, with a lean reader that does not interpret
it (a form that a page draws many times is scanned once), so it adds only the decoding and a quick read of the content
to the check: a fraction of a millisecond per page for pages of text or vector graphics. `PdfContentBuilder` has no
PDF/A color policy and writes CMYK without a complaint, so check the saved file. To use CMYK in a PDF/A document, give
the document a CMYK output intent (PdfKit writes only the sRGB profile; replace the intent in the catalog with your own)
or use a `DefaultCMYK` color space (which must have four components, and a `DefaultRGB` three: ISO 32000-1, 8.6.5.6
requires it, but, like veraPDF, `PdfAChecker` does not verify the component count of a default, so make sure of it
yourself). For PDF/A-4 the output intent of a page (`/OutputIntents` of the page dictionary)
replaces the one of the document for that page, also when the catalog has none, and the message names the intent that
applied (several, when the pages differ).

**Stricter than veraPDF.** The language of PDF/A-3a, an output intent that is always required (PDF/A asks for it only
when device colors are used; the catalog needs one even when every page of a PDF/A-4 document has an output intent of
its own, which veraPDF accepts, and the device colors of a page that has no intent of its own nor the document's are
left to that output intent issue, where veraPDF reports them too), the ban on the Crypt filter even with the Identity
filter, the profile classes of the output intent, the budget of the attachments that one check examines and an
incomplete list of embedded files (the checker does not pass what it did not see; the same holds for the device color
scan: when its budget of operations and parsed content, which the document and its attachments share, is spent, or more
than 100,000 content streams wait, a `DeviceColorSpace` issue says that the device colors could not be checked
completely), and, for PDF/A-1, JPEG 2000 images and object streams are PdfKit rules or readings that veraPDF does not
apply in the same way. A file that PdfKit reports can still pass veraPDF, and a file that PdfKit accepts can still fail
it: PdfKit checks a subset. As veraPDF, the device color scan does not examine the content or the `/CS` of soft-mask
groups, so a DeviceCMYK mask group under an RGB output intent passes both, although a strict reading of ISO 19005 would
flag it. The abbreviations `RGB`, `CMYK`, and `G` are no direct names for the color space operators `cs` and `CS` (ISO
32000-1, 8.6.3, as in veraPDF: `/CMYK cs` looks up a resource called `CMYK`), but the scan counts them inside inline
images, image and shading dictionaries, and the base of an indexed space (resource arrays and inline arrays alike),
where veraPDF ignores some of them: a document that uses them for DeviceCMYK or DeviceRGB under another output intent is
reported by PdfKit and can pass veraPDF.

## Reading Tagged Structure

A tagged PDF describes its logical content (headings, paragraphs, lists, tables, figures, links) as a structure tree
whose elements refer to the marked content of the pages. When the tags are good, they give the reading order and the
meaning of the content directly, which is far more reliable than guessing them from the layout. PdfKit reads the tags
in three layers:

- `PdfStructureTree.Read` reads the tree itself: elements, types, attributes, and properties.
- `PdfStructureContent.Link` links the tree to one page's extracted letters, images, and annotations, in both
  directions.
- `PdfLogicalStructure.Read` gives the whole document (or `ReadPage` one page) in logical reading order, with each
  element's content and text, and tells whether the tags are worth using.

```csharp
using DemaConsulting.PdfKit;

using var document = PdfDocument.Open("report.pdf");
var logical = PdfLogicalStructure.Read(document);
Console.WriteLine($"tagged {logical.IsTagged}, usable {logical.IsUsable}");
foreach (var element in logical.EnumerateElements())
{
    var indent = new string(' ', 2 * (element.Depth - 1));
    Console.WriteLine($"{indent}{element.StandardType?.Value ?? element.Type.Value}: {element.GetText()}");
}

// tagged True, usable True
// Document: Annual ReportSales grew.
//   H1: Annual Report
//   P: Sales grew.
```

Reading never throws for malformed or hostile structure: damaged parts are skipped and reported in
`PdfStructureTree.Issues`, each a `PdfIssue` of kind `StructureDefect` (or `LimitReached` for a depth or node limit)
with its `ObjectId`, `Message`, and a `Code` that names the defect (`structure.cyclic-element`, `structure.invalid-kid`,
and so on; the `source` context entry holds the reader's own name for it). Cycles are cut, elements listed under several
parents are read once, nesting deeper than 256 levels and trees of more than 1,048,576 nodes (kids, attribute objects,
class names, and table header identifiers) are cut (`IsTruncated`; see `PdfStructureReadOptions`), role-map chains stop
after 32 mappings, and content referenced many times is held once, so a hostile file costs bounded time and memory. In a
truncated tree, the `TableHeaders` of the cell being read when the limit ran out, and the `GetClassAttributes` of a
class first read then, may be cut short. The parent tree is read with the tree within the same node limit; when the
limit cuts it short, a `NodeLimitReached` issue is part of `Issues`, which does not change after `Read`.

### Structure Elements, Roles, and Attributes

`PdfStructureTree` gives the mark information (`MarkInfo`: `IsMarked`, `HasSuspects`, `HasUserProperties`), whether the
document has a tree (`IsPresent`) and claims to be tagged (`IsTagged`), the root's elements (`Children`, or all of
them depth first with `EnumerateElements`), the role map, the PDF 2.0 namespaces, and the counts of elements and
content references.

Each `PdfStructureElement` has its `Type` as written (often the producer's own name, such as `/Heading1`) and its
`StandardType`, resolved through the role map (and PDF 2.0 namespaces) to a standard type such as `/H1`;
`HeadingLevel` gives the level of numbered headings. Its `Kids` are, in logical order, child elements,
`PdfMarkedContentReference`s (an MCID of the page's content or, with `Stream`, of a form XObject) and
`PdfObjectReference`s (an annotation or XObject). Its properties are `Id`, `Title`, `Language` and `EffectiveLanguage`
(inherited from the ancestors and the document), `AlternateDescription` (`/Alt`, for example a figure's description),
`ActualText`, and `Expansion` (`/E`, of an abbreviation); `Page` is inherited from the ancestors too.

Attributes come from the element's own `/A` and from its classes (`/C` through the class map), own attributes first:
`Attributes` lists them, `GetAttribute(owner, key)` finds a value with that precedence, and the typed properties give
the standard ones with their defaults:

```csharp
using DemaConsulting.PdfKit;

var tree = PdfStructureTree.Read(document);
foreach (var cell in tree.EnumerateElements().Where(element => element.StandardType?.Value is "TH" or "TD"))
{
    var headers = string.Join(", ", cell.TableHeaders.Select(id => tree.FindById(id.Bytes.Span)?.Title ?? id.ToText()));
    Console.WriteLine($"{cell.StandardType}: spans {cell.RowSpan} by {cell.ColSpan}, scope {cell.TableScope}, headers {headers}");
}
```

The table properties are `RowSpan` and `ColSpan` (1 by default), `TableHeaders` (the identifiers of the header cells,
which `FindById` looks up in the ID tree), `TableScope`, and `TableSummary`; lists have `ListNumbering` (`/None` by
default); and the layout attributes give `Placement` (`/Inline` by default) and `BoundingBox`.

### Linking Structure to Content

`PdfStructureContent.Link(tree, page)` extracts the page's letters and images and reads its annotations, then matches
them with the tree's references to the page. Content belongs to the innermost enclosing marked-content sequence that is
an artifact or has an MCID; MCIDs are matched within their own content stream, so content of a form XObject is matched
by the form (`/Stm`), and a form drawn inside a tagged page sequence without MCIDs of its own belongs to that sequence:

```csharp
using DemaConsulting.PdfKit;

var tree = PdfStructureTree.Read(document);
var page = document.Pages[0];
var content = PdfStructureContent.Link(tree, page);
foreach (var element in tree.EnumerateElements())
{
    var images = content.GetImages(element).Count;
    Console.WriteLine($"{element.Type.Value}: \"{content.GetText(element)}\", {images} image(s)");
}

// The way back: the element of each letter, image, or annotation
var first = content.Text.Letters[0];
Console.WriteLine($"'{first.Text}' belongs to {content.FindElement(first)}");
```

`GetLetters` and `GetImages` give the content of a reference or of an element and its descendants in logical order;
`GetAnnotations` and `GetAnnotation` the annotations of object references; `FindElement` goes from a letter, image, or
annotation back to its element, through the tree's references and then the parent tree (`PdfStructureTree.FindElement`
does the latter alone). Content referenced several times belongs to the first reference in tree order. To reuse
extraction results you already have, pass them to the overload
`Link(tree, page, text, images, annotations)`. References into annotation appearance streams find no content, because
the page extraction does not run them (the opt-in annotation text of the extractor and of the layout analysis is read
by a separate pass whose letters have a `SourceAnnotation` and no marked-content identifier, so it is not linked to the
structure either, and never counts toward `Coverage`); they are listed in `EmptyReferences`.

### Artifacts

Content that is not part of the document's logical content, such as running headers, page numbers, and watermarks, is
marked as an artifact. `Artifacts` lists them in content order, each a `PdfArtifact` with its `Type` (for example
`/Pagination`), `Subtype` (`/Header`, `/Footer`, `/PageNum`, `/Watermark`, ...), `BoundingBox`, `Attached` edges,
`Letters`, `Images`, and `Text`. `Attached` holds each of `/Top`, `/Bottom`, `/Left`, and `/Right` at most once, as
found among the first 16 entries of the artifact's `/Attached` array; other entries are ignored. Content that is
neither linked nor an artifact is reported in `UnreferencedLetters`, `UnreferencedImages`, and
`UnreferencedAnnotations`.

### Logical Reading Order

`PdfLogicalStructure.Read(document)` extracts each page once and gives the root `Elements` (or all of them with
`EnumerateElements`) in the tree's order, whatever order the pages are in. Each `PdfLogicalElement` keeps the
element's types, `HeadingLevel`, `AlternateDescription`, `ActualText`, and `Language`, its `Children`, the pages its
content is on (`PageIndexes`), and its `Content` in logical order: `PdfLogicalContent` items of kind `Element`, `Text`
(the `Letters` and `Text` of one marked-content sequence), `Image`, and `Annotation`, each with its `PageIndex` and
`Source` reference. `ReadPage(page)` keeps only the elements with content on that page and their ancestors.

`GetText()` gives the text of an element and its descendants by these rules:

1. An element with `/ActualText` gives that text in place of its whole subtree.
2. Otherwise the text of its content in logical order, across pages: child elements' text and the letters' text, with
   each marked-content `/ActualText` span written once.
3. `/Alt` and `/E` are never substituted; use `AlternateDescription` and `Expansion` for figures and abbreviations.
4. No spaces or line breaks are inserted between elements and nothing is reordered: join by element type (for example
   a line break after each `P`).
5. Artifacts never contribute.

The text is cut at `PdfLogicalReadingOptions.MaxTextLength` (16,000,000 by default); `GetText(out var truncated)` tells
when it was.

### Deciding When to Fall Back to Layout Analysis

Many files claim tags that are missing, incomplete, or flagged by their producer as unreliable. PdfKit gives a
documented, deliberately simple verdict:

- `PdfStructureTree.IsUsable`: the tree is present, `/Suspects` is not true, it has elements and content references,
  and it was read completely. `IsTagged` (the document claims to be tagged) is reported separately and not required.
- `PdfLogicalPage.IsUsable`: the tree is usable, references at least `MinimumCoverage` (0.9 by default) of the
  page's non-artifact text (`Coverage.TextCoverage`), and, when it has references to the page, at least one of them
  found content. The last condition matters for pages without real text, such as image-only pages, whose text
  coverage is always 1.
- `PdfLogicalStructure.IsUsable`: the same over all pages read together.

```csharp
using DemaConsulting.PdfKit;

var logical = PdfLogicalStructure.Read(document, new PdfLogicalReadingOptions { MinimumCoverage = 0.95 });
foreach (var page in logical.Pages)
{
    var source = page.IsUsable ? "structure" : "layout analysis";
    Console.WriteLine($"page {page.PageIndex + 1}: {page.Coverage.TextCoverage:P0} of the text tagged, use {source}");
}
```

The coverage counts (`PdfStructureCoverage`: letters and images referenced, artifacts, and unreferenced, and the
references that found nothing) are exposed so you can apply your own rule. Set `IncludeArtifacts` to keep each page's
artifacts and unreferenced content in the result. The layout analyzer applies this verdict page by page on its own:
it lays out a page from its tags when `PdfLogicalPage.IsUsable` is true and by geometry otherwise (see *Layout
Analysis*).

## Layout Analysis

The text extractor gives letters in content order, which is the order the producer drew them, not the order a person
reads them. The `DemaConsulting.PdfKit.Layout` package turns a page into what a reader sees: words, lines, paragraph
blocks, columns, figures, running headers and footers, and one reading order for text and images together. Install it
next to the Core package (see *Installation*); its types are in the `DemaConsulting.PdfKit.Layout` namespace.

```csharp
using DemaConsulting.PdfKit;
using DemaConsulting.PdfKit.Layout;

using var document = PdfDocument.Open("article.pdf");
var layout = PdfLayoutAnalyzer.Analyze(document);
foreach (var page in layout.Pages)
{
    Console.WriteLine($"Page {page.PageIndex + 1}: {page.Source}, {page.Blocks.Count} blocks, {page.Figures.Count} figures");
    Console.WriteLine(page.GetText());
}
```

`PdfLayoutAnalyzer` has three entry points:

- `Analyze(document, options)` analyzes all pages, or the pages of `PdfLayoutOptions.PageIndexes` in that order, and
  finds headers and footers by comparing each page with its neighbors.
- `AnalyzePage(document, pageIndex, options)` analyzes one page on its own.
- `AnalyzeLetters(page, letters, images, options)` analyzes letters and images you extracted yourself (see *Analyzing
  Letters You Extracted*).

The results are immutable and safe to share between threads; the analysis itself loads document objects, so do not
analyze one document from several threads at once. Keep the document open while you use the images of the figures.

### Words, Lines, and Blocks

Each `PdfLayoutPage` lists its `Blocks`: paragraphs, headings, captions, and other groups of lines. A block has its
`Lines` (top to bottom), each line its `Words` (along the line), and each word its `Letters`, the `PdfLetter` instances
of the text extractor, so you can always go back to fonts, colors, and marked content. Every level has its `Text` and
its `DisplayBounds` in display space (origin at the top-left corner of the page as shown, y down; see *Page Space and
Display Space*).

Words are split at spaces and at gaps that are large compared with the font size, so words positioned without space
characters are found too, while loosely spaced letters, ligatures, accents drawn as separate marks, and letters drawn
twice for a bold effect stay in their words. Lines never cross a column gutter, and blocks never join text of different
sizes or directions, so a heading is its own block. A block's `Font` (`PdfFontStatistics`) gives the dominant
`FontName`, `FontSize`, `IsBold`, `IsItalic`, and `IsMonospace` of its letters, and `LineSpacing` the distance between
its baselines; compare `Font.FontSize` with `PdfLayoutPage.BodyFontSize` or `PdfLayoutDocument.BodyFontSize` to tell
headings from body text, or read the inferred `HeadingLevel` (see *Headings*). Rotated and vertical text is grouped by
its own direction (`Rotation`, in display degrees clockwise).

### Columns and Reading Order

`PdfLayoutPage.Items` is the page in reading order: blocks and figures in one sequence, told apart by
`PdfLayoutItem.Kind` (`Block` or `Figure`). Columns are read top to bottom before the next column starts, and a title,
a full-width paragraph, or a full-width figure between two bands of columns separates the bands, so the upper band is
read before it and the lower band after it. The order depends on the geometry; the content order only breaks ties, so
two files that draw the same page in different orders read the same. Each item's `ReadingIndex` is its position in
`Items` and its `ContentIndex` its position in content order.

`PdfLayoutPage.Columns` lists the columns found (`PdfLayoutColumn`: `Index` and `DisplayBounds`), and each block's
`Column` is the index of the column it lies in, or null when it spans several columns.

### Figures

Images are first-class parts of the reading order: an image between two paragraphs is read between them, an image in
the second column is read in that column, and a full-width image is read between the bands of columns it separates.
Each `PdfLayoutFigure` has its `Image` (`PdfPageImage`, with its placement and data) and `DisplayBounds`. Images that
are not content are left out: bullets, icons, and rules (smaller than twice the body font size), page backgrounds
(more than 80 % of the page), backgrounds behind text (more than half covered by text), images marked as artifacts,
and images outside the page. `PdfFigureOptions` changes these limits; `PdfLayoutOptions.IncludeImages = false` ignores
images altogether.

**Captions.** `PdfLayoutFigure.CaptionBlocks` (and `CaptionText`, `CaptionSource`) tie a figure to its caption, as
`PdfLayoutTable.CaptionBlocks` does for a table, and the caption blocks stay among the page's `Items`, so no text is
lost. On a tagged page the `/Caption` children of a `Figure`, `Formula`, or `Form` element are the caption
(`CaptionSource` is `Structure`); their text is a block of its own (a `Caption` block, read after the figure unless the
caption is the first content of the element) and is not part of the figure's `Text`. For every other figure, and on
geometric pages, the caption is found by position (`CaptionSource` is `Geometry`): the upright body block directly
below the figure (or directly above it) whose gap is at most 1.5 line sizes, whose width overlaps the figure's by at
least half of the narrower one, and whose text starts with a figure label and a number ("Figure 3: ...", "Fig. 3",
"Figure A-1", "Abbildung 3", "Abb. 3", and the labels *Figura*, *Figur*, *Figuur*, *Illustration*, and 图, 圖, 図) in at
most four lines; below the figure only, a block of at most three lines that is bold or italic and at most 92 % of the
body font size also counts. Each block is the caption of one figure, a label beating a style, then the smaller gap.
This is a heuristic: a paragraph that begins "Figure 3 shows" right below a figure is taken for its caption.

A table detected by geometry (see *Geometric Regions*) is captioned by the same rule: `PdfLayoutTable.CaptionBlocks`,
`CaptionText`, and `CaptionSource` (`Geometry`) give the upright body block directly above or below the table, with a
table label and a number ("Table 3: ...", "Tab. 3", "Table A-1", "Tabelle 3", and the labels *Tabla*, *Tableau*,
*Tabela*, *Tabella*, *Tabell*, *Tabel*, *Tabulka*, and 表) in at most four lines, or, below the table only, a short bold
or italic block of at most 92 % of the body font size. A block is the caption of one figure or table, never both, and
the table label of a block never makes it the caption of a figure; a table of a tagged page keeps its `/Caption`
(`CaptionSource` is `Structure`). A paragraph that begins "Table 3 shows" right below a table is taken for its caption.

```csharp
foreach (var figure in layout.Pages.SelectMany(page => page.Figures))
{
    Console.WriteLine(figure.CaptionText ?? figure.AlternateDescription ?? "(untitled image)");
}
```

### Headers, Footers, and Page Numbers

Running headers, footers, page numbers, and margin texts are kept out of `Items` and reported in
`PdfLayoutPage.Decorations` (`PdfLayoutDecoration`: `Kind`, `Text`, `Block`, `IsArtifact`, and `Score`). They are
found two ways:

- **Artifacts**: text the producer marked as an `/Artifact` (`IsArtifact` is true). Its kind is `Header` or `Footer`
  from the artifact's subtype, `PageNumber` when its text is a page number, and `Artifact` otherwise. Set
  `PdfLayoutOptions.HonorArtifacts = false` to keep artifacts in the body.
- **Repetition**: blocks near the page edges that repeat on the neighboring pages, at the same place with similar text
  (digits count as equal, so "Page 3" repeats "Page 2"), including headers that alternate between odd and even pages.
  Their kind is `PageNumber` for a page number ("3", "iv", "Page 3", "3 of 10", "- 3 -"), `Margin` beside the body,
  and `Header` or `Footer` by position. Repetition alone does not make a decoration, because a line repeated on every
  page can be body content. A repeating block is a decoration only when (1) at least three pages are analyzed (two
  pages are enough for a page number), (2) its center is in the top or bottom 15 percent of the page height and it lies
  above the first or below the last body block (or beside the body, for margin text), and (3) the page keeps at least
  one body block, so a page's only content is never dropped as decoration. `AnalyzePage` finds only artifacts;
  analyze consecutive pages for the best results.

The `pdfkit text` command omits decorations by default; `--include-decorations` keeps them in their reading position.

### Tagged Documents and Fallback

With `PdfLayoutMode.Automatic` (the default), a page whose tags are usable (see *Deciding When to Fall Back to Layout
Analysis*) is laid out from its structure: the items follow the logical order the producer declared, a paragraph,
heading, list label or body, or table cell becomes one block, a figure, formula, or form field becomes one figure with
its `AlternateDescription`, `Text`, and `Letters`, and every item carries its `StructureType` (the standard type, such
as `H1`, `P`, `TD`, or `Figure`), `HeadingLevel`, and `StructureElement`. Text the tags miss is grouped by geometry and
placed after the tagged items, and artifacts become decorations. Every other page is laid out by geometry, and its items
have no structure type. `PdfLayoutPage.Source` (`Structure` or `Geometry`) says which path laid out each page,
`PdfLayoutPage.Coverage` how much of its text the tags cover, and `PdfLayoutDocument.IsTagged` and `UsedStructure`
whether the document claims tags and whether any page used them.

```csharp
var layout = PdfLayoutAnalyzer.Analyze(document, new PdfLayoutOptions
{
    Reading = new PdfLogicalReadingOptions { MinimumCoverage = 0.95 }, // stricter tag verdict
});
foreach (var page in layout.Pages)
{
    Console.WriteLine($"page {page.PageIndex + 1}: {page.Source}");
    foreach (var block in page.Blocks.Where(block => block.HeadingLevel is not null))
    {
        Console.WriteLine($"  H{block.HeadingLevel}: {block.Text}");
    }
}
```

Set `Mode = PdfLayoutMode.Geometry` to lay out every page by geometry, for example to compare both paths.

### Headings

`PdfLayoutItem.HeadingLevel` (1 to 6, or null) is the level of a heading, and `HeadingSource` (`PdfLayoutHeadingSource`)
says where it comes from: `Structure` for a numbered heading element (`H1` to `H6`) of a tagged page, `FontStatistics`
for a level inferred on an untagged page, and `None` when `HeadingLevel` is null. The structure always wins: an item of
a tagged page is never given an inferred level, and a large paragraph element of a tagged page stays a paragraph. Only
blocks get an inferred level.

On a page laid out by geometry the level is read from the font size and weight against the body text,
conservatively (a missed heading is better than a false one):

- *Body.* The body size is the size most *visible* letters of the blocks of all analyzed pages have
  (`PdfLayoutDocument.BodyFontSize`), so one style has one level on every page of an analysis. Hidden letters
  (`PdfLetter.IsHidden`: white, tiny, clipped, or covered text) do not count, so many lines of hidden filler cannot pull
  the body size down and turn short visible body-sized lines into headings, and the same lines without the filler stay
  paragraphs; this holds for every `HiddenText` handling. Letters of undetermined visibility (soft masked text, for
  example) are not hidden and count as visible. Only when no analyzed page has a visible letter, for example a
  document that is nothing but an OCR text layer, is the body size computed from all letters, hidden ones included.
  `AnalyzePage` and `AnalyzeLetters` know their one page only.
- *Which blocks.* A block can be a heading when it is visible, horizontal, not monospace, and not part of a continued
  paragraph, a table or list (`PdfLayoutPage.GetRegionOf`), or a caption; is not in the outer 7 percent of the page
  height at the top or the bottom, where page numbers and running text are; has at most 2 lines and 20 words and at
  least 2 letters; does not end in a period, comma, semicolon, or colon and does not start with a bullet or dash; and
  has no other short block (at most 2 lines) beside it in the same row, as the cells of a table do. Headers, footers,
  and page numbers are decorations, never items.
- *Which style.* Its dominant size is at least 1.15 times the body size, whatever its weight; or it is one bold line
  (at least 90 percent bold letters, at most 12 words) of 0.95 times the body size or more, on a page whose body text is
  regular, followed by a regular text block that it introduces. A bold run at the start of a paragraph is part of the
  paragraph, and a document whose body text is bold has no bold headings.
- *Which level.* The distinct heading sizes of all analyzed pages are grouped (a size within 3 percent of the largest of
  its group joins it), and the styles (a size group, bold or regular) are ranked from the largest group down, bold
  before regular within a group: the first style is level 1, the next level 2, and so on, and every style beyond the
  sixth is level 6. A document with a 24 point title, 16 point section headings, and bold 11 point run-in headings gets
  1, 2, and 3. The levels are relative to what the document has, so a one-off large cover title pushes the real headings
  one level down.

Set `PdfLayoutOptions.InferHeadings = false` to infer nothing (the default is `true`); the results are then the same as
before the inference existed except for the new properties. The thresholds are fixed.

```csharp
var layout = PdfLayoutAnalyzer.Analyze(document);
foreach (var block in layout.Pages.SelectMany(page => page.Blocks))
{
    // "# Title", "## Section", then plain text; Structure or FontStatistics is in block.HeadingSource
    Console.WriteLine(block.HeadingLevel is { } level ? $"{new string('#', level)} {block.Text}" : block.Text);
}
```

### Block Text and Hyphenation

`PdfLayoutBlock.Text` joins the lines of a block with line feeds, as drawn. `GetText(new PdfBlockTextOptions {
LineBreaks = false })` joins them into one paragraph. At each line end:

- a soft hyphen is removed and the word joined;
- a hyphen or dash (U+002D, U+2010, U+2011, U+2012, or the en dash U+2013) with a letter or digit before it and a letter
  or digit at the start of the next line is joined without a space, so ranges, codes, and identifiers stay one token
  ("10-" and "20" give "10-20", "ISO-" and "9001" give "ISO-9001", "REQ-" and "042" give "REQ-042", "2026-" and "12-17"
  give "2026-12-17", "10–" and "20" give "10–20"); the minus sign (U+2212) and the em dash (U+2014) are not joined;
- with `Dehyphenate = true`, the hyphen of a word the typesetter broke is also removed ("under-" and "standing" give
  "understanding"), but the hyphen of a compound is kept ("well-known", "self-contained", "state-of-the-art"). A hyphen
  next to a digit is never removed, and a hyphen before an uppercase letter is kept ("well-" and "Known" give
  "well-Known");
- any other line end gets one space.

`Dehyphenate` decides in this order, without a dictionary or a language: first by the words of the analysis result, so
that the form the document itself writes unbroken elsewhere (all analyzed pages count) wins, "crossover" or
"cross-over", and a tie keeps the hyphen; then by `CompoundPrefixes`, the words before a hyphen that are taken for the
start of a compound when the document gives no evidence (default `self`, `well`, `non`, `all`, `half`, `cross`, `multi`,
`semi`, `anti`, `quasi`, `pseudo`, and `vice`; set it to an empty list to switch the rule off, or add your own words),
and a line end that already has a hyphen of its own or is followed by a hyphenated segment ("state-" and "of-the-art");
and otherwise the hyphen is removed. It cannot know every compound: "non-" and "sense" keep their hyphen, and a compound
such as "ex-" and "wife" (a prefix that is not in the list) loses it unless the document spells "ex-wife" elsewhere. The
evidence is that of the analysis result: `Analyze` gives the words of all the analyzed pages, `AnalyzePage` those of its
one page, and a block that belongs to no result uses the prefixes only. De-hyphenation is off by default.
`PdfLayoutPage.GetText` and `PdfLayoutDocument.GetText` join the block texts with blank lines and take the same options.

```csharp
var options = new PdfBlockTextOptions { LineBreaks = false, Dehyphenate = true };
var layout = PdfLayoutAnalyzer.Analyze(document);
Console.WriteLine(layout.GetText(options)); // "understanding", "well-known", "ISO-9001"
```

**Visible text only.** `ExcludeHiddenText = true` leaves out the text of letters a reader cannot see (white text on a
white page, text under a later opaque paint, an OCR layer in invisible mode; see *Hidden Text*), whatever hidden text
mode the layout used: a word of hidden letters gives nothing, a hidden letter inside a word is dropped, and a line
without visible text is skipped, in `GetText` of a block, page, and document and in `PdfLayoutWord.GetText`. With
`HiddenText = Exclude` the hidden letters are not in the layout and the option changes nothing; with `Mark` or the
default they are, and the option is how you get the visible text without rebuilding lines from the words.

**Cleaning the text.** `PdfBlockTextOptions` can also clean the text of a block, page, or document when you read it:
`ExpandLigatures = true` turns the ligature characters U+FB00 to U+FB06 (and the Armenian U+FB13 to U+FB17) into
letters, `UnicodeNormalization` (`None`, `NFC`, or `NFKC`) applies a Unicode normalization form after that (see
*Ligatures, Normalization, and Private Use Characters*), and `UnmappedCharacter` says what stands for a glyph that has
no Unicode text: `null` keeps what the layout wrote, an empty string drops the glyph, and any other string replaces it
(the same concept as `PdfTextExtractionOptions.UnmappedCharacter`). The three are `null` by default, which means *as the
layout says*: they take the value of the same name in `PdfLayoutOptions.Text` (`PdfTextExtractionOptions`), so a layout
analyzed with `ExpandLigatures`, `UnicodeNormalization`, and `UnmappedCharacter` set gives clean text from
`PdfLayoutBlock.Text`, `GetText`, and the page and document text with no options repeated. A value you set in the
`PdfBlockTextOptions` you pass wins over the layout's, per property. They apply to the joined text of the block and,
through `PdfLayoutWord.GetText(options)`, to the text of a word; `PdfLayoutWord.Text`, `PdfLayoutLine.Text`, and the
letters keep the text of their glyphs (an unmapped glyph written as the layout's `UnmappedCharacter`):

```csharp
var clean = new PdfBlockTextOptions { LineBreaks = false, ExpandLigatures = true, UnicodeNormalization = PdfUnicodeNormalization.NFC };
Console.WriteLine(layout.GetText(clean));

var visible = new PdfBlockTextOptions { ExcludeHiddenText = true, UnmappedCharacter = string.Empty };
foreach (var word in layout.Pages[0].Blocks.SelectMany(block => block.Lines).SelectMany(line => line.Words))
{
    Console.WriteLine(word.GetText(visible));
}
```

**Replacement text.** The `/ActualText` replacement of a marked-content span is part of the layout's text by default:
the words hold it once, at the span's first letter, so lines, blocks, and the page and document text do too. It is
applied only when both `PdfLayoutOptions.Words.ApplyActualText` and `PdfLayoutOptions.Text.ApplyActualText` are true
(both are by default); turn either off to get the letters' own text. `PdfLayoutPage.Statistics.PrivateUseCount` and
`PdfLayoutDocument.Statistics.PrivateUseCount` count the letters whose text is a private use character, with one
`PrivateUseCharacters` issue per font in `Issues`.

### Paragraphs Cut by Column and Page Breaks

A paragraph that a column break or a page break cuts is two blocks. Layout links them:
`PdfLayoutBlock.NextPart` is the block that continues this one (null when none), `PreviousPart` the block this one
continues, `ContinuesOnNext` and `ContinuesFromPrevious` say whether there is one, and `PdfLayoutItem.PageIndex` tells
the page of the partner. A paragraph cut twice is a chain of three blocks, and the texts of the blocks are unchanged,
so you join them: a part that ends in a hyphen joins the next one without a space.

```csharp
var layout = PdfLayoutAnalyzer.Analyze(document);
var paragraph = new PdfBlockTextOptions { LineBreaks = false };
foreach (var block in layout.Pages.SelectMany(page => page.Blocks).Where(block => !block.ContinuesFromPrevious))
{
    // A part that ends in a hyphen after a letter, or in a soft hyphen, joins the next one without a space
    var text = new StringBuilder(block.GetText(paragraph));
    for (var part = block.NextPart; part is not null; part = part.NextPart)
    {
        var last = text.Length > 0 ? text[^1] : ' ';
        var joinsWord = last == '\u00AD' || (last == '-' && text.Length > 1 && char.IsLetter(text[^2]));
        text.Append(joinsWord ? "" : " ").Append(part.GetText(paragraph));
    }

    Console.WriteLine(text);
}
```

The rule is conservative and documented. Where the tags are used, they decide: a `P`, `BlockQuote`, `Note`, or `FENote`
element that has content on two consecutive analyzed pages continues across them, and two different elements never
link. Otherwise (geometric pages, content the tags miss) two body blocks are linked when the first is the last body
block of its column or page in reading order (headers, footers, and page numbers are not body blocks), and the second is
the next block in the next column of the page or the first block of the next page, and: the first block does not end in
`. ! ? … : ;` (closing quotes and brackets are looked through) or ends in a hyphen after a letter or a soft hyphen; the
second starts with a lowercase letter (any letter after a hyphen); both are body text (a dominant size of 80 % to 125 %
of the page's body font size, not entirely hidden); and their dominant size (within 10 %), bold, italic, monospace, and
direction agree. A paragraph that starts with a capital after the break, and text without letter case such as Chinese,
is not linked. The pages must be analyzed together, with `Analyze` and consecutive page indexes: a page analyzed on its
own (`AnalyzePage`, `AnalyzeLetters`) is linked within its columns only.

### Analyzing Letters You Extracted

When you already extract a page, for example with your own text extraction options, pass the letters and images to
`AnalyzeLetters` instead of extracting the page twice. The letters must be in content order, as `PdfTextExtractor`
gives them; the result is the same as the geometry path of `Analyze` for that page, without repetition across pages:

```csharp
var page = document.Pages[0];
var text = PdfTextExtractor.Extract(page, new PdfTextExtractionOptions { IncludeInvisibleText = false });
var images = PdfImageExtractor.Extract(page);
var layoutPage = PdfLayoutAnalyzer.AnalyzeLetters(page, text.Letters, images);
```

### Hidden Text

By default the layout reads every letter, hidden or not, as 0.1.0-beta.1 did, so a page that holds invisible text (see
*Hidden Text and Optional Content* for the security note) lays it out like the visible text. `HiddenText` of the text
options of the layout (`PdfLayoutOptions.Text`, a `PdfTextExtractionOptions`; `PdfHiddenTextHandling`) changes that on
both analysis paths and for `AnalyzeLetters`, for definitely hidden text only (text of undetermined visibility is kept
and flagged, see below):

- `Include` (the default): nothing changes, and no issue is added. The flags and counts below are filled.
- `Mark`: the hidden letters stay, but a word never mixes hidden and visible letters, and the page gets a `HiddenText`
  issue, for example "page 1 contains 19 invisible characters (likely an OCR text layer)".
- `Exclude`: the hidden letters are left out of the layout, still counted, and the issue says they were excluded.

```csharp
var layout = PdfLayoutAnalyzer.Analyze(document, new PdfLayoutOptions { Text = new PdfTextExtractionOptions { HiddenText = PdfHiddenTextHandling.Mark } });
foreach (var page in layout.Pages.Where(page => page.Statistics.HiddenGlyphCount > 0))
{
    Console.WriteLine($"Page {page.PageIndex + 1}: {page.Statistics.HiddenGlyphCount} hidden glyphs");
    foreach (var (reason, count) in page.Statistics.HiddenGlyphReasonCounts)
    {
        Console.WriteLine($"  {reason}: {count}");
    }

    foreach (var block in page.Blocks.Where(block => block.IsEntirelyHidden))
    {
        Console.WriteLine($"  hidden block: {block.Text}");
    }
}

foreach (var page in layout.Pages.Where(page => page.Statistics.UndeterminedGlyphCount > 0))
{
    // PdfKit cannot decide from the content alone; render the page to check.
    Console.WriteLine($"Page {page.PageIndex + 1}: {page.Statistics.UndeterminedGlyphCount} glyphs of undetermined visibility");
    foreach (var block in page.Blocks.Where(block => block.IsVisibilityUndetermined))
    {
        Console.WriteLine($"  check: {block.Text}");
    }
}
```

`PdfLayoutPage.Statistics.HiddenGlyphCount` and `Statistics.HiddenGlyphReasonCounts` count the hidden glyphs of the page
(kept or excluded; for `AnalyzeLetters` from the letters you give), and `PdfLayoutDocument.Statistics.HiddenGlyphCount`
is the sum. `Statistics.UndeterminedGlyphCount` and `Statistics.UndeterminedGlyphReasonCounts` count the glyphs of
undetermined visibility the same way (for the page and, summed, for the document; for `AnalyzeLetters` over the letters
that are kept, after a `MaxLettersPerPage` limit), and are the signal to render the page. A `PdfLayoutBlock` has
`HiddenLetterCount`, `HiddenReasons`, `IsHidden` (some letter is hidden), `IsEntirelyHidden` (hidden letters and no
visible letter, explicit spaces ignored), and `IsVisibilityUndetermined` (some letter has undetermined visibility); a
`PdfLayoutWord` has `IsHidden`, `IsVisibilityUndetermined`, and `HiddenReasons`. `HiddenReasons` of a word or block is
the union of all reasons of its letters, undetermined ones included. A word or block of undetermined text is not hidden
because of it: it is kept by `Exclude` and `ExcludeHiddenText`, is not wrapped by `pdfkit text --hidden mark`, and
counts as visible text for the body size. Words are not split where only the undetermined state changes. Hidden and
visible words on one baseline can still share a line and a block, so check `IsHidden` of the
words, not only of the block, when you need exact text, or read the text with `PdfBlockTextOptions { ExcludeHiddenText =
true }`, which leaves out hidden words and hidden letters (definite ones) in `GetText` of a block, page, or document
and of a word (see
*Block Text and Hyphenation*). `PdfLayoutOptions.Text` is the only source of the handling and
of the optional content context (`PdfTextExtractionOptions.OptionalContent`, a `PdfOptionalContentContext`), which is
applied to the text and image extraction; the content options of `PdfLayoutOptions.Reading` use `Text` when they set
none of their own. Images are not removed by `HiddenText`: they carry `PdfPageImage.IsHidden`, so filter them yourself.
The detection has the limits stated under *Hidden Text and Optional Content*; an empty count is not proof that all text
is visible.

Hidden text does not change the visible structure the layout infers: `PdfLayoutPage.BodyFontSize`,
`PdfLayoutDocument.BodyFontSize`, and the body size behind the inferred headings (see *Headings*) count visible letters
only, with every handling, `Include` too. 40 lines of white 4 point text do not make 12 point lines headings. A page
with hidden letters only keeps the body size of all its letters. `PdfLayoutBlock.Font` still describes every letter of
the block, hidden ones included.

### Scanned Pages

`PdfLayoutPage.ContentKind` (`PdfLayoutContentKind`) says what the page holds, and `IsLikelyScanned` is true for the two
kinds that are probably the scan of a page, so you can send such pages to text recognition or trust their text less. The
kind is computed from what the analysis already knows, without decoding any pixel, and is the same on both analysis
paths and for `AnalyzeLetters`:

- `OcrLayer`: at least half of the letters seen are invisible (rendering mode 3), the text layer that text recognition
  puts under the image of a scan. This is the rule behind the "likely an OCR text layer" wording of the `HiddenText`
  issue, which is still reported as before; the kind does not depend on the hidden text handling. The letters seen
  are those of the layout plus the hidden letters it left out.
- `Text`: the page has letters and they are not mostly invisible.
- `ImageOnly`: no letters and a drawn, visible image that covers at least half of the page (clipped to the page; the
  page image is a background, not a `PdfLayoutFigure`). It needs `PdfLayoutOptions.IncludeImages`, and a poster that is
  one big picture is image only too. A page analyzed with `IncludeInvisibleText = false` loses the text layer before the
  layout sees it, so it is `ImageOnly` when it has the page image.
- `Empty`: no letters and no such image.

```csharp
foreach (var page in PdfLayoutAnalyzer.Analyze(document).Pages.Where(page => page.IsLikelyScanned))
{
    Console.WriteLine($"Page {page.PageIndex + 1} is probably scanned ({page.ContentKind}).");
}
```

A scan whose text layer is drawn visibly (for example in a transparent color) is `Text`: only the invisible rendering
mode is recognized.

### Annotation Text Items

The text of a filled-in form field, a free text note, or a stamp is drawn by the annotation's appearance stream, not by
the page content, so the layout of the page content alone does not contain it. By default the layout analysis does not
read annotations and the result is exactly what it was. Set `AnnotationAppearances` of the text options of the layout
(`PdfLayoutOptions.Text`; the flags enum `PdfAnnotationAppearanceKinds` of the extraction: `Widgets`, `FreeText`,
`Stamps`, `Others`, `All`) to have it report them:

```csharp
var options = new PdfLayoutOptions { Text = new PdfTextExtractionOptions { AnnotationAppearances = PdfAnnotationAppearanceKinds.Widgets } };
var layout = PdfLayoutAnalyzer.Analyze(document, options);
foreach (var page in layout.Pages)
{
    Console.WriteLine(page.GetText());          // the body only
    foreach (var item in page.AnnotationTexts)  // the form answers, apart from the body
    {
        Console.WriteLine($"  {item.FieldName ?? item.Annotation.Subtype?.Value}: {item.Text} at {item.DisplayRectangle.X:0}, {item.DisplayRectangle.Y:0}");
    }
}
```

`PdfLayoutPage.AnnotationTexts` has one `PdfLayoutAnnotationText` for each annotation that gave text, in the order of
the page's `/Annots` array: the `Annotation` and its `AnnotationIndex`, the `FieldName` of a widget, the `Source`
(`Appearance`, or `FormValue` for a widget whose value is read from its form field because its appearance is missing or
possibly stale), the `Text` (the lines of the appearance joined with line feeds), the `Words` (grouped by the same word
and line grouping as the body; none for a form value), and the `Rectangle` and `DisplayRectangle` of the annotation.

**Separate items, not reading order.** The items are not part of `Items`, `Blocks`, or `Decorations`, and have no
reading index. Where a form answer belongs in the reading order depends on the form (its label may be elsewhere on the
page), and mixing the answers into the body would change the structure coverage of a tagged page and could turn a page
that reads from its tags into one read by geometry. The analysis therefore reads the annotations in a pass of its own:
the body, `Coverage`, the decorations, and the glyph counts are the same with and without the option, on both analysis
paths. To read the items with the body, merge them by `DisplayRectangle` and `PdfLayoutItem.DisplayBounds`. The issues
of the annotation pass (skipped annotations, limits, a damaged appearance) are added to `PdfLayoutPage.Issues`, and a
limit that cut it short sets `IsTruncated`.

The hidden text handling, the optional content context, and the other text options of `Text` apply to the annotations
too. `AnalyzeLetters` takes the letters that have a `SourceAnnotation` out of the body whatever the options say and
reports them as items (it extracts nothing, so it has no form value items). An undefined flag throws
`ArgumentOutOfRangeException` when it is set on the text options. What the annotation text can and cannot do is
described under *Annotation Text* in *Extracting Text*.

### Scripts and Monospace Text

Two word properties describe how text is set, so a converter can mark it up. They add information only: `Text`,
`GetText`, and every other result are the same as before.

**Superscripts and subscripts.** `PdfLayoutWord.BaselineShift` is `PdfBaselineShift.Superscript` for a footnote
marker, an exponent, or an ordinal suffix, `Subscript` for a chemical index, and `None` for every other word. A word is
a script when it is both **smaller** than the dominant text of its line (at most `PdfLineOptions.ScriptMaxSizeRatio`,
default 0.85, times the line's dominant font size) and **clearly raised or lowered** from the baseline of the line's
main text (at least `PdfLineOptions.ScriptMinShiftRatio`, default 0.15, times that size). Same-size text that is only
raised (a table cell), small capitals, and a whole line of small text (a footnote line) are not scripts.
`PdfLineOptions.DetectBaselineShift` (default `true`) turns the classification off. The result is the same on tagged
and untagged pages, for rotated text, and for letters you extracted yourself.

```csharp
foreach (var line in page.Blocks.SelectMany(block => block.Lines))
{
    foreach (var word in line.Words)
    {
        var text = word.BaselineShift switch
        {
            PdfBaselineShift.Superscript => $"<sup>{word.Text}</sup>",
            PdfBaselineShift.Subscript => $"<sub>{word.Text}</sub>",
            _ => word.Text,
        };
        Console.Write(text + " ");
    }
}
```

The text of a line already joins a script that touches its base without a space ("E = mc2"), so the markup above is
yours to add. Limitations: a script that is shifted by less than the word grouping tolerance (about 0.2 of the font
size by default) stays inside the word of its base text, and that word reports `None`; and a line whose smaller glyphs
outnumber its larger ones takes the smaller size as its dominant size.

**Monospace text.** `PdfLayoutWord.IsMonospace` is true when most of the word's letters are in a monospace font, and
`Font.MonospaceRatio` of a word, line, or block (`PdfFontStatistics`) is the fraction of its letters that are
(`Font.IsMonospace` means more than half), so a block with a ratio near 1 is code or preformatted text and an inline
code word in a paragraph is a monospace word. A font is monospace, tested in this order, when its font descriptor has
the fixed-pitch flag; when it is one of the Courier standard fonts; when its name (without the subset tag, and ignoring
spaces) contains `Courier`, `Mono` (not as part of `Monotype`), `Consolas`, `Menlo`, `Typewriter`, `Inconsolata`,
`LucidaConsole`, `SourceCode`, `FiraCode`, `Cousine`, `Andale`, or `LetterGothic`; or, for a font that has none of these
marks (many producers leave the flag unset and use a generic name), when its letters on the page all advance by the same
width. That last test is deliberately cautious: the font must have at least 16 letters with at least 5 different
characters on the page, include a narrow character (`i l j I 1 . , : ; ' |` or `!`) and a wide one (`m w M W @`), and
its advances must differ by at most 2 percent. A font without that evidence is never guessed to be monospace (a run of
digits in a proportional font, or full-width text, stays unmarked).

```csharp
foreach (var block in page.Blocks.Where(block => block.Font.IsMonospace))
{
    // Print the block as an indented Markdown code block
    foreach (var line in block.Lines)
    {
        Console.WriteLine("    " + line.Text);
    }
}
```

### Tables and Lists

A page laid out from its tags reports the tables and lists the producer declared as `PdfLayoutPage.Regions`, next to
the items: the rows, cells, and list items that `Items` flattens into blocks (a `TH` or `TD` is one block; a `Lbl` and
an `LBody` are two blocks). **Tagged regions do not change `Items`, `Blocks`, or `GetText`** (the regions found from
geometry on untagged pages are the opt-in exception, described below), so code that reads blocks
works as before; a region only groups items that are already there. `PdfLayoutOptions.StructuredRegions` (default
`true`) can be set to `false` to skip building them. Pages laid out by geometry (untagged, or poorly tagged) have no
regions unless you ask for them: see *Tables and Lists on Untagged Pages* below.

```csharp
var layout = PdfLayoutAnalyzer.Analyze(document);
foreach (var page in layout.Pages)
{
    var emitted = new HashSet<PdfLayoutRegion>();
    foreach (var item in page.Items)
    {
        // The region that holds the item is written where its first item is read; its other items are skipped
        if (page.GetRegionOf(item) is { } region)
        {
            if (item.ReadingIndex == region.FirstItemIndex && emitted.Add(region))
            {
                Write(region);
            }
        }
        else if (item is PdfLayoutBlock block)
        {
            Console.WriteLine(block.Text);
        }
    }
}

static void Write(PdfLayoutRegion region)
{
    switch (region)
    {
        case PdfLayoutTable table:
            foreach (var row in table.Rows)
            {
                Console.WriteLine("| " + string.Join(" | ", row.Cells.Select(cell => cell.Text.Replace('\n', ' '))) + " |");
            }

            break;
        case PdfLayoutList list:
            foreach (var item in list.ListItems)
            {
                Console.WriteLine($"{item.LabelText ?? "-"} {item.BodyText}");
                foreach (var nested in item.Regions) { Write(nested); }
            }

            break;
    }
}
```

**Tables.** A `PdfLayoutTable` has `CaptionBlocks` and `CaptionText`, `Summary`, `Rows`, `RowCount` (all rows of the
table that have content, on every page; a row without any content is not counted), and `ColumnCount`. A
`PdfLayoutTableRow` has `Index` (among the rows of the whole table that have content), `Section` (`THead`,
`TBody`, `TFoot`, or null), `IsHeader`, `Cells`, and `DisplayBounds`. A `PdfLayoutTableCell` has `Column` (the grid
column of its left edge, which accounts for cells of earlier rows that span down), `RowSpan` and `ColSpan` (from the
element's table attributes, directly in `/A` or through its attribute classes `/C`, default 1), the header flags
`IsHeaderCell` (a `TH`), `IsInHead` (in a `THead`), and `IsHeader` (either), `Scope` (`/Row`, `/Column`, or `/Both`),
`Id` and `HeaderIds` (the `/ID` and `/Headers` that tie data cells to their headers; `PdfLayoutTable.FindCellById`
finds a cell), `Items`, `Blocks`, `Text`, `Regions` (a table or list inside the cell), and `DisplayBounds`. A row whose
cells are all empty has no page and is not reported.

**Lists.** A `PdfLayoutList` has `ListNumbering` (`/Decimal`, `/Disc`, and so on; `/None` when not stated), `ListItems`,
and `ItemCount`. A `PdfLayoutListItem` has `LabelBlocks` and `LabelText` (the bullet or number, null when the item has
no `Lbl`), `BodyItems`, `BodyBlocks`, and `BodyText` (the `LBody`, or the item's own content when it has none),
`Regions` (nested lists, which are not part of the body; tagged regions only, geometric regions are flat), `Index`, and
`DisplayBounds`.

**Where a region is read.** Every region has `FirstItemIndex`, the reading index of its first item, `DisplayBounds`, and
`ContentItems`, all its items (nested regions' included) in reading order. `PdfLayoutPage.GetRegionOf(item)` returns the
outermost region an item is in, or null; `PdfLayoutPage.Regions` holds the outermost regions only, in reading order.

**Tables that span pages.** Each page reports the part of the table on it: its rows, with the same `StructureElementId`
(the table element's object identifier, null for a direct object), the same `StructurePath` (the table element's
position in the tree, always set), the same `FirstPageIndex` and `LastPageIndex`, and each row's `Index` in the whole
table, so you can join the parts by element identity. This holds when the document's pages are analyzed together;
analyzing a page alone (`AnalyzePage`, or `PageIndexes`) reads only that page's part of the tags, so the counts and
indexes then describe that part, though the identifier and path are the same. A producer that starts a new `/Table` on
each page gives separate regions that the tags cannot join. Rows repeated on every page as artifacts are decorations,
not rows. The regions follow the tags as written: cells outside rows, and rows in wrappers other than `THead`, `TBody`,
and `TFoot`, are not placed in the table's grid, though their items stay in `ContentItems`. Nesting is read down to
eight levels and the grid is cut at 1,024 columns.

### Tables and Lists on Untagged Pages

Most real-world PDFs (data sheets, exported reports, OCR output) are untagged, so their tables flatten into words and
their lists into lines. Set `PdfLayoutOptions.RegionDetection` to find them from the geometry of the page. The detection
reports the same `PdfLayoutTable` and `PdfLayoutList` regions as the tagged structure, in `PdfLayoutPage.Regions`:

```csharp
var options = new PdfLayoutOptions { RegionDetection = PdfLayoutRegionDetection.TaggedThenGeometric };
var layout = PdfLayoutAnalyzer.Analyze(document, options);
foreach (var region in layout.Pages.SelectMany(page => page.Regions))
{
    // Source says where the region comes from; Confidence says how sure the detection is (1 for tagged regions)
    if (region.Source == PdfLayoutSource.Geometry && region.Confidence >= 0.6)
    {
        Console.WriteLine($"{region.Kind} on page {region.FirstPageIndex}, confidence {region.Confidence:0.00}");
    }
}
```

| `RegionDetection` | Tagged pages | Pages laid out by geometry |
| --- | --- | --- |
| `Tagged` (default) | Tagged regions | No regions; the result is exactly what it was without this option |
| `TaggedThenGeometric` | Tagged regions | Geometric regions |
| `Geometric` | No regions | Geometric regions (use `Mode = PdfLayoutMode.Geometry` to detect on tagged documents too) |

**The results are heuristic.** A geometric region has `Source` `Geometric` and a `Confidence` below 1 (tagged regions
have `Source` `Tagged` and confidence 1); the score is not a probability, so choose a threshold of your own. A page
laid out from the tags keeps its tagged regions and is never re-analyzed by geometry. A geometric region has no
`StructureElement` (null on the region, its rows, cells, and list items); its `StructurePath` is
`geometric/{page}/{n}`.

**Unlike tagged regions, geometric regions change the items.** The words of a table cell become a block of their own, a
list item's label and body become two blocks, and the blocks of a region are consecutive in `Items`, row by row and item
by item (a region is read where its first block was read). `GetRegionOf(item)` and `FirstItemIndex` work as for tagged
regions, and the shape is the same: a table has `Rows` of `Cells` with `Column`, `RowSpan`, `ColSpan`, `Blocks`, and
`Text`; a list has `ListItems` with `LabelText`, `BodyBlocks`, and `BodyText` and a `ListNumbering` read from the labels
(`/Decimal`, `/LowerAlpha`, `/UpperAlpha`, `/LowerRoman`, `/UpperRoman`, `/Disc`, `/Circle`, `/Square`, or
`/Unordered`). A bold first row above rows that are not bold is reported as the header row. A geometric table gets a
caption by position (`CaptionBlocks`, `CaptionText`, and `CaptionSource` of `Geometry`, as a figure does; see
*Captions*), and a figure never takes a block of a region as its caption.

**Geometric regions are flat.** A list inside a table cell is not detected as a list (its lines stay part of the cell's
blocks, and the cell's `Regions` is empty), and a table inside a list item is not reported as nested (if the detection
finds it at all, it is a region of its own beside the list). Every geometric region in `PdfLayoutPage.Regions` is
outermost; only tagged regions nest.

The detections run in this order, each on the text the earlier ones left, and each is switched on or off by
`PdfGeometricRegionOptions` (`PdfLayoutOptions.GeometricRegions`). Distances are ratios of the page's body font size
(the size most letters have; 10 points in the examples):

1. **Ruled tables** (`DetectRuledTables`). The horizontal and vertical lines the page draws are read with a second pass
   over its content: stroked line segments, the four edges of stroked rectangles, and filled rectangles that are at most
   `MaxRulingThicknessRatio` (0.3, 3 points at a 10-point body font) thick and at least twice as long as thick; curves,
   slanted lines, and large filled rectangles are ignored, and so are lines shorter than `MinRulingLengthRatio` (1.0, 10
   points). Lines whose positions differ by at most `RulingToleranceRatio` (0.2, 2 points) are one line, touching
   segments are one segment, and segments that cross form a grid. A grid is a table when it has at least
   `MinRuledRows` (2) rows and `MinRuledColumns` (2) columns, at least `MinRuledFraction` (0.5) of the edges between its
   cells are drawn, and at least two cells have text. Each word belongs to the cell that holds its center; words outside
   every grid are not in the table. A grid of at most four cells that spans at least 80 % of both the width and the
   height of the page is a page border with a cross, not a table, and a nested grid that is not a table gives its words
   to the larger table that holds them. A cell extends over its empty right and lower neighbors when the edge between
   them is not drawn (a header over columns), but never over a cell with text; rows without any text are not reported
   and empty cells are. The confidence is `0.5 + 0.3 x (part of the edges drawn) + 0.2 x (part of the cells with text)`,
   at most 0.95.
2. **Whitespace tables** (`DetectWhitespaceTables`). Lines that share a baseline are a row; the line grouping has
   already split a row at every gap wider than the font size, so each line is a candidate cell. A table is at least
   `WhitespaceMinRows` (3) consecutive rows of at least two lines each with at most `MaxCellWords` (6) words, at most
   `MaxRowSpacingRatio` (2.5) font sizes between baselines, and a spacing never more than `MaxRowSpacingVariation`
   (1.75) times the median (a larger jump ends the table). The columns are the horizontal extents of the lines united
   over all rows, separated by whitespace channels at least 0.75 font sizes wide that no line crosses; there must be at
   least `WhitespaceMinColumns` (3) columns, with no row having two lines in one column, a cell in at least half of the
   rows of every column, at most `MaxMeanCellWords` (3.0) words per cell on average, and in every column at least
   `MinAlignedFraction` (0.75) of the cells within `AlignmentToleranceRatio` (0.5, 5 points) of a common left, right, or
   center edge. These limits keep multi-column body text (five to eight words per line), justified paragraphs, and
   ragged columns out, and so are narrow columns of running text, whose cells of two or more words start with a
   lowercase letter in at least 30 % of the cases (the line continues a sentence). A first or last row that breaks the
   pattern is left out and the rest is tried again. The confidence is
   `0.3 + 0.25 x alignment + 0.15 x min(1, (rows - 3) / 5) + 0.1 x (part of the columns that are numbers aligned on the right) + 0.1 x (part of the grid with a cell)`,
   at most 0.8. Wrapped cells (a cell with a second line in the next row) end a table; two-column tables are not found
   unless `WhitespaceMinColumns` is 2.
3. **Lists** (`DetectLists`). A line starts an item when its first word is a bullet (`•`, `◦`, `▪`, `▫`, `■`, `□`, `●`,
   `○`, `‣`, `⁃`, `∙`, `·`, `†`, a private use glyph, or one of the ambiguous `-`, `–`, `—`, `*`) or an enumerator (one
   to three digits, one letter, or two to six roman numeral letters, with a trailing `.` or `)` and an optional leading
   `(`; `1.2` is a heading, not a label, and a number followed by a month name such as `12. March` is a date, not a
   label) and is followed by text, on the same line or, when a wide gap set the label
   apart, on the second line of its row. A list continues while the next row either starts an item of the same kind
   whose label is within `AlignmentToleranceRatio` of the first label and at most `MaxListItemSpacingRatio` (3.0) font
   sizes below the row before, or is a single line aligned with the item's text (the hanging indent, same tolerance) at
   most `MaxListLineSpacingRatio` (2.0) font sizes below it. Any other row, including a label at another indent, ends
   the list; nested lists are therefore not detected as nested: an indented sub-list is a list of its own (the reading
   order, not the detection, decides where it is read). A list needs `MinListItems` (2) items, and three when it is
   marked only by a hyphen, a dash, or an asterisk. The confidence is `0.5 + 0.2` (regular labels: the same bullet, or
   numbers counting up by one) `+ 0.15` (the texts start at one indent) `+ 0.1` (three or more items) `- 0.1` (ambiguous
   marker), at most 0.9.

**Tables across pages.** When the pages are analyzed together (`Analyze`, not `AnalyzePage` or a single page index), a
geometric table that ends a page (nothing of the body follows it) and a geometric table that starts the next page
(nothing precedes it) with the same number of columns, at least two of which share a left, right, or center edge within
`AlignmentToleranceRatio`, are parts of one table: both report the same `StructurePath`, `FirstPageIndex`,
`LastPageIndex`, `RowCount`, and `ColumnCount`, and the rows of the later page continue the numbering. A heading,
caption, or footer in the body between the table and the page edge keeps the parts apart, and a header row repeated on
the next page is a row of its own. `JoinTablesAcrossPages` (default `true`) switches this off.

**Bounded work.** At most `MaxRulings` (5 000) ruling candidates are read per page, at most 2 million pairs of lines are
tested for a crossing, at most 64 grids (the sets with the most lines first) are made, and a grid of more than
`MaxGridCells` (20 000) cells is skipped; the page then has a `LimitReached` issue that names the limit (`MaxRulings`,
`RulingIntersections`, `MaxTables`, or `MaxGridCells`). The work of the whitespace and list detections is linear in the
lines of the page. `AnalyzeLetters` reads the paths of the page you give it, though it reads no letters of its own.

### Text Under a Region in a Layout

`PdfLayoutPage.GetWordsIn(region, rule)` and `GetTextIn(region, rule)` give the words and the text of the page under a
region, the way PdfKitCore's `PdfPageText.GetLettersIn` gives letters (see *Text Under a Region* under *Extracting
Text*): the region is a `PdfQuadrilateral`, a list of them, or a `PdfRectangle` in page space, or a
`PdfDisplayRectangle` in the display space of `PdfLayoutItem.DisplayBounds`. A word is selected by the overlap rule
applied to its letters: with `Center` (the default) and `HalfArea` when at least half of its letters are selected, with
`Any` when one is, with `Contained` when all are, so a word that a highlight mostly covers is quoted whole. The words
are in reading order, the body first and then the decorations (links often lie on running headers and footers), and
hidden words are included (see `PdfLayoutWord.IsHidden`). `GetTextIn` joins the words of a block with spaces and
separates blocks with a line feed. The extensions in `PdfLayoutAnnotationExtensions` do the same for annotations:

```csharp
var page = PdfLayoutAnalyzer.AnalyzePage(document, 0);
foreach (var annotation in document.Pages[0].GetAnnotations())
{
    switch (annotation)
    {
        case PdfTextMarkupAnnotation highlight:
            Console.WriteLine($"\"{highlight.GetMarkedText(page)}\" - {highlight.Contents}");
            break;
        case PdfLinkAnnotation { Action: PdfUriAction uri } link:
            Console.WriteLine($"[{link.GetLinkText(page)}]({uri.Uri})");
            break;
    }
}
```

`GetMarkedWords` and `GetLinkWords` return the words. The annotation must belong to the page the layout was made from.

### Options and Limits

`PdfLayoutOptions` holds the options of the analysis; every value has a documented default, so `null` or
`PdfLayoutOptions.Default` works for most documents. Change a value with an object initializer or a `with` expression.
Distances are ratios of the font size, so the same values work at any scale. Invalid values throw
`ArgumentOutOfRangeException` naming the option. The hidden text handling (`HiddenText`), the optional content context
(`OptionalContent`), and the annotation kinds (`AnnotationAppearances`) are properties of `Text`, a
`PdfTextExtractionOptions`; they are not repeated on `PdfLayoutOptions`.

| Option | Default | Purpose |
| --- | --- | --- |
| `Mode` | `Automatic` | Tags where usable, or `Geometry` for every page |
| `PageIndexes` | null (all) | The pages to analyze, in result order |
| `Text`, `Reading` | null | PdfKitCore text extraction and logical reading options |
| `IncludeImages`, `HonorArtifacts` | true, true | Figures from images; artifacts as decorations |
| `InferHeadings` | true | Heading levels of untagged pages from the font statistics (see *Headings*) |
| `MaxLettersPerPage` | 250 000 | Letters analyzed per page |
| `StructuredRegions` | true | Report tagged tables and lists in `PdfLayoutPage.Regions` |
| `RegionDetection` | `Tagged` | Also detect tables and lists on untagged pages (`TaggedThenGeometric`, `Geometric`) |
| `GeometricRegions` | defaults | Thresholds of that detection (`PdfGeometricRegionOptions`) |
| `Words`, `Lines`, `Blocks` | defaults | Word gaps, line gutters, paragraph spacing, columns |
| `Figures`, `ReadingOrder`, `HeadersFooters` | defaults | Figure limits, reading-order tolerance, repetition |

The analysis is bounded on hostile or very large pages and reports when a limit cut it short:
`PdfLayoutPage.IsTruncated` when more than `MaxLettersPerPage` letters were found (the first ones in content order are
analyzed) or PdfKitCore's extraction limits stopped, and `IsReadingOrderApproximate` when a page has more items than
`PdfReadingOrderOptions.MaxGraphItems` (400), which are then read by rows. The same document and options always give the
same result.

### Diagnostics

Each `PdfLayoutPage` and the `PdfLayoutDocument` report what the analysis found wrong, tolerated, or left out, with the
same `PdfIssue` type as the extraction (see *Diagnostics and Unmapped Text* under *Extracting Text*):

```csharp
var layout = PdfLayoutAnalyzer.Analyze(document);
foreach (var page in layout.Pages)
{
    if (page.Statistics.UnmappedGlyphCount > 0)
    {
        Console.WriteLine($"Page {page.PageIndex + 1}: {page.Statistics.UnmappedGlyphCount} glyphs have no Unicode text.");
    }

    foreach (var issue in page.Issues)
    {
        Console.WriteLine($"Page {page.PageIndex + 1}: [{issue.Severity}] {issue.Kind}: {issue.Message}");
    }
}

// Issues that belong to no page (defects of the structure tree), listed once
foreach (var issue in layout.Issues.Where(issue => issue.PageIndex is null))
{
    Console.WriteLine($"Document: [{issue.Severity}] {issue.Kind}: {issue.Message}");
}
```

`PdfLayoutPage.Issues` holds the extraction issues of the page (content and font defects, unmapped glyphs, and the
extraction limits), then, for a page laid out from the tags, the defects of the structure tree whose element has content
on the page, and the layout's own limits: a `LimitReached` issue with `LimitName` `MaxLetters` when the page had more
letters than `MaxLettersPerPage`, and one of severity `Information` with `MaxGraphItems` when the reading order is
approximate. Whenever `IsTruncated` is true, at least one `LimitReached` issue explains it.
`Statistics.UnmappedGlyphCount` counts the letters without Unicode text that no applied replacement text supplies, so it
is not limited by `MaxLettersPerPage`.

`PdfLayoutDocument.Issues` lists the issues of the document first (`PageIndex` is null: the defects of the structure
tree that no analyzed page is laid out from, each listed once and never repeated on pages), then the issues of each page
in ascending page index order (even when you requested the pages in another order); its `Statistics.UnmappedGlyphCount`
is the sum over the pages. For letters you extracted yourself, `AnalyzeLetters` cannot see the content or the fonts of
the page: it counts the unmapped letters and reports one issue per font, and the letter limit, and nothing else. The
kinds and severities are not exhaustive; handle unknown values.

### Analysis Cancellation

`Analyze`, `AnalyzePage`, and `AnalyzeLetters` take a `CancellationToken` as an optional last argument, after the
options (pass `null` for the default options, or name the argument):

```csharp
using var source = new CancellationTokenSource();
source.CancelAfter(TimeSpan.FromSeconds(30));
try
{
    var layout = PdfLayoutAnalyzer.Analyze(document, null, source.Token);
    Console.WriteLine(layout.GetText());
}
catch (OperationCanceledException)
{
    Console.WriteLine("The analysis was cancelled.");
}
```

The token is polled between pages, between the stages of a page, and inside the long loops of every stage (the
projection of letters, the grouping into words, lines, and blocks, the search for columns, headers, footers, and
figures, and the reading order), and it is passed to the structure reading and the extraction of PdfKitCore. A token
that is already cancelled stops the call before any work. Cancellation throws `OperationCanceledException`, never
becomes an issue, and returns no partial result; the document stays usable. Tokens are thread-safe, but a document must
not be analyzed or used from several threads at once, with or without a token (see *Disposal and Thread Safety*).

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
draw its content with `BeginContent` (see *Writing Page Content*).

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
  stays in the document until a full save leaves it out. What belongs to the page goes with it: the bookmarks that lead
  to it are dropped (a bookmark with kept descendants stays as a plain bookmark without a destination), its widgets
  leave their form fields (a field left without widgets leaves the form), and the tag structure of its content is
  removed together with the elements that leaves empty. Named destinations and links of other pages that point to the
  page are not changed, and a structure tree that cannot be opened for editing is left as it is. `MovePage` needs no
  such change: the page keeps its identity, and the logical order of the structure does not depend on the page order.
- Editing needs page tree nodes that are indirect objects, as ISO 32000-2 requires; a file whose receiving node is a
  direct dictionary throws `PdfUnsupportedFeatureException`. Indexes outside the page list throw
  `ArgumentOutOfRangeException`.

The geometry of a page is settable. Setting `MediaBox`, `CropBox`, or `Rotation` writes the page's own entry, which
then takes precedence over an inherited value. `CropBox` keeps reporting the crop box limited to the media box, as when
reading. `Rotation` must be a multiple of 90, otherwise `ArgumentOutOfRangeException` is thrown, and it is normalized
into 0 to 270, so -90 becomes 270.

## Writing Page Content

`BeginContent` starts drawing on a page. It returns a `PdfContentBuilder`, whose methods each write one content-stream
operator (ISO 32000-2) and return the builder, so calls can be chained. `Finish` checks that the content is complete and
stores it; nothing is stored before. The fonts, images, form XObjects, graphics states, shadings, and patterns the
content uses are registered automatically: each is added to the document once, however many pages use it, and named in
the page's resources (`/F1`, `/Im1`, `/Fm1`, `/GS1`, `/Sh1`, `/P1`, and so on), never overwriting a name the page
already has.

Coordinates are in points (1/72 inch), with y increasing upward; on pages created with `PdfPageSize`, the origin is the
lower-left corner. This page has a filled and outlined rectangle, a rounded rectangle, an ellipse, a circle, and a
triangle:

```csharp
using DemaConsulting.PdfKit;

using var document = PdfDocument.Create();
var page = document.AddPage(PdfPageSize.Letter);

page.BeginContent()
    // A filled rectangle with an outline
    .SetFillColor(PdfColor.FromRgb(0.85, 0.9, 1.0))
    .SetStrokeColor(PdfColor.FromRgb(0.1, 0.3, 0.6))
    .SetLineWidth(2)
    .Rectangle(72, 600, 200, 100).FillAndStroke()
    // A rounded rectangle in CMYK, and an ellipse and a circle
    .SetFillColor(PdfColor.FromCmyk(0, 0.5, 1, 0))
    .RoundedRectangle(320, 600, 200, 100, 16).Fill()
    .Ellipse(172, 450, 100, 50).Stroke()
    .SetFillColor(PdfColor.FromRgbBytes(220, 38, 38))
    .Circle(420, 450, 50).Fill()
    // A triangle from lines
    .MoveTo(72, 250).LineTo(272, 250).LineTo(172, 350).ClosePath()
    .Stroke()
    .Finish();

document.Save("shapes.pdf");
```

`BeginContent()` appends the new content after the existing content. When the page already has content, that content is
wrapped in `q` and `Q`, so the new content starts from the default graphics state whatever the existing content changed;
the new content is wrapped as well. Stamping the same page many times therefore wraps its original content only once,
which keeps the `q` nesting within the limit some readers enforce. `BeginContent(PdfContentPlacement.Replace)` replaces
the content instead. Several builders can be used on the same page one after the other, and a resource keeps its name
across them. A builder that is never finished stores nothing.

### Shapes and Paths

A path is built from segments and then painted once, which ends it:

- **Segments**: `MoveTo` starts a subpath, `LineTo` adds a line, `CurveTo` adds a cubic Bézier curve (with
  `CurveToFromCurrent` and `CurveToEnd` for the shortened forms), and `ClosePath` closes the subpath.
- **Shapes**: `Rectangle`, `RoundedRectangle` (the radius is limited to half the shorter side), `Ellipse`, and
  `Circle` each add a complete subpath; several shapes can form one path.
- **Painting**: `Stroke`, `CloseAndStroke`, `Fill`, `FillAndStroke`, `CloseFillAndStroke`, and `EndPath` (no
  painting). The fill methods take a `PdfFillRule`: `NonZeroWinding` (the default) or `EvenOdd`, which leaves a hole
  where the subpaths of one path overlap, for example a ring made of two circles.

### Colors and Line Styles

`SetFillColor` sets the color of filled shapes and text, and `SetStrokeColor` the color of lines and outlines. A
`PdfColor` is a gray, RGB, or CMYK color with components from 0 to 1, checked when it is created:
`PdfColor.FromGray(0.5)`, `PdfColor.FromRgb(1, 0, 0)`, `PdfColor.FromRgbBytes(255, 0, 0)` for 8-bit components, and
`PdfColor.FromCmyk(0, 0, 0, 1)`; `PdfColor.Black` and `PdfColor.White` are gray.

The line style applies to the strokes that follow:

```csharp
page.BeginContent()
    .SetLineWidth(4)
    .SetLineCap(PdfLineCap.Round)
    .SetLineJoin(PdfLineJoin.Round)
    .SetDashPattern([12, 6], 0)          // 12 points on, 6 off; [] for a solid line
    .MoveTo(72, 500).LineTo(300, 500).LineTo(300, 300)
    .Stroke()
    .Finish();
```

`SetMiterLimit` limits the length of mitered joins. Line widths, dash lengths, and phases must not be negative.

### Transformations and Clipping

`Translate`, `Scale`, `Rotate` (in degrees, counterclockwise), and `Transform` (any `PdfMatrix`) change the coordinate
system for everything drawn after them. `SaveState` and `RestoreState` save and restore the graphics state (the
transformation, colors, line style, clipping path, font, and opacity), so wrap a temporary change in them. A clipping
path is a path followed by `Clip` and a painting method, usually `EndPath`; drawing is then limited to it until the
matching `RestoreState`:

```csharp
var photo = PdfImage.FromJpeg(File.ReadAllBytes("photo.jpg"));

page.BeginContent()
    // A square rotated by 30 degrees about its center
    .SaveState()
    .Translate(200, 600)
    .Rotate(30)
    .Rectangle(-50, -50, 100, 100).Stroke()
    .RestoreState()
    // A photo clipped to a circle
    .SaveState()
    .Circle(400, 400, 80).Clip().EndPath()
    .DrawImage(photo, 320, 320, 160, 160)
    .RestoreState()
    .Finish();
```

`PdfMatrix` has `Identity`, `Translation`, `Scaling`, and `Rotation`; `Multiply` combines two matrices, and
`Transform` computes where a point lands, for example a corner of a rotated label.

### Checks

The builder refuses a call that would make the content invalid, before anything is written, with
`InvalidOperationException`:

- `SaveState`, `RestoreState`, the transformations, `DrawImage`, and `DrawForm` only outside paths and text objects.
- A path starts outside a text object, and a painting method needs a path; after `Clip` a painting method must follow.
- Text is positioned and shown only between `BeginText` and `EndText`, and shown only after `SetFont`.
- `RestoreState` needs a matching `SaveState`, and `EndText` and `EndMarkedContent` need their begin calls.
- `Finish` refuses an open path or text object, a `SaveState` without its `RestoreState`, and an open marked-content
  sequence; after `Finish`, every method throws.

Operands are checked too: a number that is not finite, a negative line width or radius, or an undefined enumeration
value throws `ArgumentOutOfRangeException`, and a null argument throws `ArgumentNullException`. Numbers are written in
invariant culture, so the content is the same on every machine.

The first resource a builder registers gives the page a resource dictionary of its own: a page that inherits its
resources gets a copy of them, so the other pages that inherit them are not changed, and `Resources` then returns the
copy. `BeginContent` throws `InvalidOperationException` for a page that does not belong to a document, and registering
a resource or finishing after the document is disposed throws `ObjectDisposedException`.

### Raw Content

`SetContent` replaces a page's content, and `AppendContent` adds content after the existing content. Both take the
raw bytes of a content stream: page-description operators as defined by ISO 32000-2, which PdfKit stores without
checking them. Use them for content produced elsewhere; the caller writes the operators and adds the resources they use
to the page's `Resources`:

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

Content added with `AppendContent` runs in the graphics state the existing content leaves behind, for example a
changed transformation or color. Unlike `BeginContent`, `AppendContent` does not add `q` and `Q` operators to isolate
the parts: the caller does, for example by rebuilding the content with the existing content enclosed in `q` and `Q`:

```csharp
// F1 must be a font in the page's resources
var page = document.Pages[0];
var stamp = "BT /F1 10 Tf 72 36 Td (Approved) Tj ET"u8;
page.SetContent([.. "q\n"u8, .. page.GetContentData(), .. "\nQ\n"u8, .. stamp]);
```

`SetContent` and `AppendContent` throw `InvalidOperationException` for a page that does not belong to a document.

## Text and Fonts

`PdfStandardFont` provides the 14 standard fonts, which every PDF reader has, so they are used without embedding a
font program: `Helvetica`, `HelveticaBold`, `HelveticaOblique`, `HelveticaBoldOblique`, `TimesRoman`, `TimesBold`,
`TimesItalic`, `TimesBoldItalic`, `Courier`, `CourierBold`, `CourierOblique`, `CourierBoldOblique`, `Symbol`, and
`ZapfDingbats`, also available as `PdfStandardFont.Get(PdfStandardFontName.CourierBold)`. Each font has one instance,
which is immutable, thread-safe, and usable in any number of documents. Standard fonts are not embedded, so a document
that uses them cannot conform to PDF/UA (or PDF/A), whose rules require every font program in the file; use an embedded
font for such documents (see *Embedded Fonts*).

The 12 text fonts encode text with WinAnsiEncoding, the Windows code page 1252 character set: Latin-1 plus the euro
sign, curly quotes, dashes, and a few more. Text for Symbol and ZapfDingbats is written with the Unicode characters
their glyphs show, for example `α` (U+03B1) or `≤` (U+2264) for Symbol and `✈` (U+2708) for ZapfDingbats.

Text is drawn in a text object, between `BeginText` and `EndText`. `SetFont` selects the font and size, `MoveText`
moves to the start of the next line (the first call in a text object sets the first baseline), and `ShowText` shows
text in the fill color:

```csharp
using DemaConsulting.PdfKit;

using var document = PdfDocument.Create();
var page = document.AddPage(PdfPageSize.Letter);

page.BeginContent()
    .BeginText()
    .SetFont(PdfStandardFont.TimesBold, 18)
    .MoveText(72, 720)
    .ShowText("Inspection Report")
    .SetFont(PdfStandardFont.TimesRoman, 12)
    .SetTextLeading(16)
    .MoveText(0, -28)
    .ShowText("Café prices rose 5 % to €4.20 — “as expected”.")
    .NextLine()
    .SetFillColor(PdfColor.FromGray(0.4))
    .ShowText("Second line, in gray.")
    .EndText()
    .BeginText()
    .SetFont(PdfStandardFont.Symbol, 14)
    .MoveText(72, 640)
    .ShowText("α + β ≤ π")
    .EndText()
    .Finish();

document.Save("text.pdf");
```

`SetTextLeading` sets the distance between baselines that `NextLine` and `NextLineShowText` use, and
`MoveTextAndSetLeading` moves and sets it at once. `SetTextMatrix` places text with any `PdfMatrix`, for example
rotated. `SetCharacterSpacing`, `SetWordSpacing`, `SetHorizontalScaling`, `SetTextRise` (for superscripts and
subscripts), and `SetTextRenderingMode` (fill, stroke, clip, or invisible) complete the text state. The font is part of
the graphics state, so it stays in effect in later text objects until `RestoreState` restores an earlier one.

### Measuring Text

The fonts carry Adobe's metrics for every glyph, so an application can measure text before drawing it. `MeasureWidth`
returns the width of a text in points at a font size, `GetLineHeight` the distance from the font's ascent to its
descent at a size, and `Metrics` the font-wide values in units of 1/1000 of the font size (`Ascent`, `Descent`,
`CapHeight`, `XHeight`, `BoundingBox`, `ItalicAngle`, `IsFixedPitch`, `UnderlinePosition`, and `UnderlineThickness`):

```csharp
var font = PdfStandardFont.Helvetica;
Console.WriteLine(font.MeasureWidth("Hello", 12)); // 27.336
Console.WriteLine(font.GetLineHeight(12));         // 11.1
Console.WriteLine(font.Metrics.CapHeight);         // 718
```

The width is the sum of the glyph widths; the character spacing, word spacing, and horizontal scaling set in the
content are not included. PdfKit does not lay out text: the application decides where lines break. This example
breaks a paragraph into lines no wider than 300 points at the spaces, and draws them:

```csharp
using DemaConsulting.PdfKit;

using var document = PdfDocument.Create();
var page = document.AddPage(PdfPageSize.Letter);
var text = "PdfKit measures text with the metrics of the standard fonts, so an application can break a "
    + "paragraph into lines that fit a column. The library does not lay out text itself: the caller "
    + "chooses where each line breaks and where it is drawn.";

var font = PdfStandardFont.TimesRoman;
const double size = 12;
var content = page.BeginContent()
    .BeginText()
    .SetFont(font, size)
    .SetTextLeading(size * 1.2)
    .MoveText(72, 720);
foreach (var line in WrapText(font, size, text, 300))
{
    content.ShowText(line).NextLine();
}

content.EndText().Finish();
document.Save("wrapped.pdf");

// Breaks a text into lines no wider than maxWidth points, at spaces
static List<string> WrapText(PdfFont font, double size, string text, double maxWidth)
{
    var lines = new List<string>();
    var line = "";
    foreach (var word in text.Split(' ', StringSplitOptions.RemoveEmptyEntries))
    {
        var candidate = line.Length == 0 ? word : $"{line} {word}";
        if (line.Length > 0 && font.MeasureWidth(candidate, size) > maxWidth)
        {
            lines.Add(line);
            candidate = word;
        }

        line = candidate;
    }

    if (line.Length > 0)
    {
        lines.Add(line);
    }

    return lines;
}
```

The paragraph becomes four lines, the widest 298.968 points: "PdfKit measures text with the metrics of the standard
fonts, so", "an application can break a paragraph into lines that fit a", "column. The library does not lay out text
itself: the caller", and "chooses where each line breaks and where it is drawn.". A word wider than the column stays
on a line of its own; the same approach centers or right-aligns a line by subtracting its width from the space
available.

### Kerning

Kerning moves the glyphs of certain pairs, such as "AV", closer together. The Helvetica and Times fonts have kerning
pairs (Courier, Symbol, and ZapfDingbats have none). `ShowText(text, kerning: true)` applies them, writing the
adjustments in a `TJ` operator, and `MeasureWidth(text, size, kerning: true)` measures the kerned width:

```csharp
var font = PdfStandardFont.TimesRoman;
Console.WriteLine(font.MeasureWidth("AVATAR", 20));                // 83.32
Console.WriteLine(font.MeasureWidth("AVATAR", 20, kerning: true)); // 73.84

page.BeginContent()
    .BeginText()
    .SetFont(font, 20)
    .MoveText(72, 700)
    .ShowText("AVATAR", kerning: true)   // [(A) 135 (V) 135 (A) 111 (T) 93 (AR)] TJ
    .MoveText(0, -30)
    .ShowText("W", 80, "A", 80, "R")     // explicit adjustments: [(W) 80 (A) 80 (R)] TJ
    .EndText()
    .Finish();
```

The second `ShowText` takes `PdfTextItem` values, which strings and numbers convert to: a number is an adjustment in
thousandths of the font size, and a positive one moves the next glyph to the left.

#### Kerning Pairs and Per-Character Advances

A layout engine that places text itself does not need to duplicate the pair lookup. `GetKerning(left, right, size)`
returns the adjustment of two characters (Unicode scalar values; a `char` converts) in points at a font size, exactly
the value `MeasureWidth` adds for the pair: negative tightens the pair, zero means the pair is not kerned. For an
embedded font, `GetGlyphKerning(leftGlyphId, rightGlyphId, size)` looks the pair up by glyph ID. `GetAdvances(text,
size, kerning)` returns the advance of each character, one element per Unicode scalar value (a surrogate pair is one
element, as `Encode` and `ShowText` treat it), with the adjustment of the pair a character forms with the next one
added to its advance:

```csharp
var font = PdfStandardFont.TimesRoman;
Console.WriteLine(font.GetKerning('A', 'V', 20));                  // -2.7
double[] advances = font.GetAdvances("AVATAR", 20, kerning: true);
// 11.74, 11.74, 12.22, 10.36, 14.44, 13.34; their sum is MeasureWidth("AVATAR", 20, kerning: true)
```

The sum of the advances equals the measured width up to floating-point rounding, and `ShowText(text, kerning: true)`
draws each character exactly one such advance after the previous one: its `TJ` adjustment for a pair is
`-GetKerning(left, right, size) * 1000 / size` (a positive `TJ` number tightens). Kerning adds no space to the text a
reader extracts. The pairs come from the AFM `KPX` data of the standard fonts (the Courier fonts, Symbol, and
ZapfDingbats have none, so they return 0), and from the `GPOS` `kern` feature or the `kern` table of an embedded font.
A character the font cannot encode is looked up as the substitute glyph, as it is measured and drawn. PdfKit applies
pair kerning only; it does not shape text.

### Characters a Font Cannot Encode

A font encodes only the characters its encoding covers; text beyond the WinAnsi character set, such as Greek in
Helvetica or Chinese in any standard font, needs an embedded font (see *Embedded Fonts*). By default a character
the font cannot encode is replaced by a question mark (a space in ZapfDingbats, which has no question mark), and
`MeasureWidth` measures it the same way. `CanEncode` checks a text first, and `Encode` returns the character codes:

```csharp
var font = PdfStandardFont.Helvetica;
Console.WriteLine(font.CanEncode("Total: €12.50")); // True
Console.WriteLine(font.CanEncode("R = 10 kΩ"));     // False
var codes = font.Encode("R = 10 kΩ");               // the codes of "R = 10 k?"
```

To be told instead, set the builder's `UnmappableCharacters` to `PdfUnmappableCharacterHandling.Throw`: showing such a
text then throws `ArgumentException`, naming the character and its position, and writes nothing.

## Embedded Fonts

`PdfEmbeddedFont` draws text in a TrueType or OpenType font that the application supplies, so documents can use any
typeface and any script the font covers. The font is embedded in the documents that show text with it: a subset
holding only the glyphs shown for fonts with TrueType outlines, or the whole font otherwise. PdfKit ships no fonts;
the application loads the font files it is licensed to embed.

### Loading Fonts

`PdfEmbeddedFont.Load` reads a `.ttf`, `.otf`, `.ttc`, or `.otc` font from a path, a `Stream` (read to its end and left
open), or a `ReadOnlySpan<byte>` (a `byte[]` converts); the data is copied, so the caller's buffer can be reused. For a
collection, `GetFaceCount` tells how many faces it holds and the `faceIndex` argument selects one:

```csharp
using DemaConsulting.PdfKit;

var openSans = PdfEmbeddedFont.Load("OpenSans-Regular.ttf");
Console.WriteLine($"{openSans.BaseFontName}, {openSans.OutlineFormat}, {openSans.GlyphCount} glyphs, " +
    $"{openSans.UnitsPerEm} units per em, weight {openSans.Weight}, subset: {openSans.IsSubsettable}");
// OpenSans-Regular, TrueType, 1140 glyphs, 2048 units per em, weight 400, subset: True

var collection = File.ReadAllBytes("fonts.ttc");
for (var face = 0; face < PdfEmbeddedFont.GetFaceCount(collection); face++)
{
    Console.WriteLine(PdfEmbeddedFont.Load(collection, face).BaseFontName);
}
```

The font is checked completely when it is loaded, so drawing and saving never fail because of it. Malformed data
throws `PdfFormatException`; formats PdfKit cannot embed (CFF2 outlines, CID-keyed CFF fonts, fonts without
outlines such as bitmap-only or color-bitmap fonts, and WOFF or WOFF2 files, which must be decompressed first) throw
`PdfUnsupportedFeatureException`; and fonts whose license forbids embedding throw `PdfFontLicenseException` (see
*Font Licensing*). A loaded font is immutable and thread-safe, and can be used in any number of documents.

`Metrics` reports the font-wide values in 1/1000 of the font size, as for the standard fonts: the ascent and descent
come from the `OS/2` typographic values when the font asks for them (`USE_TYPO_METRICS`), and from the `hhea` table
otherwise. `BaseFontName` is the PostScript name, `OutlineFormat` is `TrueType` or `Cff`, `Weight` is the
`usWeightClass` (400 when absent), and `IsSubsettable` tells whether documents embed a subset (TrueType or CFF outlines,
unless the license forbids subsetting).

### Drawing and Measuring Text

An embedded font is used like a standard font: `SetFont` selects it, and `ShowText`, `MeasureWidth`,
`GetLineHeight`, `CanEncode`, and `Encode` work as described in *Text and Fonts*. Each character is mapped to one
glyph through the font's Unicode character map (`cmap`), including characters beyond the Basic Multilingual Plane such
as emoji, and each glyph is written as a two-byte glyph ID:

```csharp
var font = PdfEmbeddedFont.Load("OpenSans-Regular.ttf");
const string greeting = "R = 4.7 kΩ ± 5 %, π ≈ 3.14159";
Console.WriteLine(font.CanEncode(greeting));              // True
Console.WriteLine(font.MeasureWidth(greeting, 14));       // the width in points

page.BeginContent()
    .BeginText()
    .SetFont(font, 14)
    .MoveText(72, 720)
    .ShowText(greeting)
    .EndText()
    .Finish();
```

- **Widths.** Glyph widths are the font's advances converted to 1/1000 of the font size and rounded to whole units,
  the values the saved font states, so `MeasureWidth` matches what readers draw. `TryGetGlyphId(codePoint, out
  glyphId)` and `GetAdvanceWidth(glyphId)` give the glyph of a character and its width.
- **Kerning.** `ShowText(text, kerning: true)` and `MeasureWidth(text, size, kerning: true)` apply the font's pair
  kerning, and the measured width matches the drawn one. Many modern fonts keep their kerning only in the OpenType
  `GPOS` table, so PdfKit reads the pair adjustments of the `kern` feature there (pair adjustment lookups, formats 1
  and 2, also through Extension lookups, for the `DFLT` script, else `latn`; only the advance adjustment of the first
  glyph of a pair). A font with such a `GPOS` feature is kerned by it alone; a font without one falls back to its
  `kern` table (format 0); the two are never combined, and a damaged `GPOS` table is ignored. Without `kerning: true`
  nothing is kerned. Kerning is pair kerning only, not shaping: `GSUB`, mark positioning, and contextual lookups are
  not applied. `GetKerning`, `GetGlyphKerning`, and `GetAdvances` expose the same pair values (see *Kerning*).
- **Extraction.** Readers extract shown text through the font's ToUnicode map, which holds one text per glyph: the
  first text shown with that glyph in the document. When that map would not give a shown text back (two characters
  that share a glyph, such as the space and the no-break space in many fonts; a glyph an earlier glyph run mapped to
  other text; or a `.notdef` substitute), PdfKit wraps the operator in a `/Span` marked-content sequence with the shown
  text as its `/ActualText`. Readers that support replacement text extract exactly what was shown; readers that ignore
  it get each glyph's first text, or nothing for `.notdef`. Text in the standard fonts never needs the span.
- **Missing characters.** A character the font lacks is drawn as `.notdef` (glyph 0, often an empty box), or rejected
  when `UnmappableCharacters` is `Throw`. A substituted character stays extractable through the `/ActualText` of the
  span around its text (a lone surrogate appears there as U+FFFD).
- **Word spacing.** `SetWordSpacing` (`Tw`) applies only to one-byte codes, so it has no effect on embedded fonts; space
  words with `ShowText(params ReadOnlySpan<PdfTextItem>)` adjustments or `SetCharacterSpacing` instead. Adjustments add
  no text to a replacement-text span, so keep the space character in a text item when an adjustment widens a word gap.
- **No shaping.** Text is mapped one character to one glyph, with no ligatures, contextual forms, mark positioning,
  or reordering. Latin, Greek, Cyrillic, and similar scripts draw correctly this way; Arabic, Hebrew, Indic and other
  complex scripts, and typographic ligatures, need a shaping engine and *Glyph Runs*.

### Subsetting and Saving

The first `SetFont` with a font in a document adds a composite font to the document (`Type0` with `Identity-H`
encoding and a `CIDFontType2` or `CIDFontType0` descendant), shared by every page and form of that document. The
font's program, its widths (`/W`), and its ToUnicode map, which maps each glyph back to its text so that the text can be
searched and copied, are written when the document is saved, by `Save`, `ToArray`, complete and incremental saves
alike:

- Fonts with TrueType outlines are embedded as a subset holding the glyphs the document shows, the glyphs they are
  built from, and `.notdef`, under a tagged name such as `ABCDEF+OpenSans-Regular`. Glyph IDs are kept, so content
  written before saving stays valid.
- Fonts with CFF outlines (`.otf` files with `OutlineFormat` `Cff`) are embedded the same way, as a subset of the CFF
  program with the same tagged name: a bare CID-keyed CFF (`/FontFile3` of subtype `CIDFontType0C`) holding the
  charstrings of the glyphs the document shows (and of the base and accent glyphs of accented glyphs) and the
  subroutines they use, with glyph IDs kept. A one-line document with Source Sans 3 is about 6 KB instead of about
  200 KB. If a font's charstrings cannot be followed safely (a damaged font), the font is embedded whole instead, and
  saving does not fail. CFF2 fonts are not supported.
- Fonts whose license forbids subsetting (`fsType` bit 8) are embedded whole.
- A face of a collection is embedded as a standalone font.
- Saving again after more text was drawn writes a new, larger subset with a new tag in the same objects.
- `ImportPages` and `AppendDocument` complete the source document's fonts before copying them; text drawn in the
  source after its pages were imported does not reach the copies already made.
- Fonts already embedded in an opened document cannot be used to draw new text; load the font file instead.

The document version is not raised automatically. A created document is version 1.7, which covers embedded fonts, but
for an opened older document raise it yourself: composite TrueType fonts need PDF 1.3 and embedded OpenType (CFF)
font programs PDF 1.6:

```csharp
var needed = font.OutlineFormat == PdfFontOutlineFormat.Cff ? new Version(1, 6) : new Version(1, 3);
if (document.Version < needed)
{
    document.Version = needed;
}
```

### Glyph Runs

Applications that shape text with a shaping engine draw its output with `ShowGlyphs` and a `PdfGlyphRun`: the glyph
IDs the engine chose, optionally with an advance and an offset for each glyph, and the Unicode text each cluster of
glyphs stands for. PdfKit draws exactly these glyphs at exactly these positions and saves the text for extraction;
it never substitutes or moves glyphs itself. The font in effect must be a `PdfEmbeddedFont`.

- **Units.** Advances and offsets are in 1/1000 of the font size, like font metrics and `PdfTextItem` adjustments.
  Shaping engines report font units: multiply them by `1000.0 / font.UnitsPerEm`.
- **Advances.** Without advances, each glyph advances by its width in the font. With them, the next glyph starts at
  the sum of the previous advances, and the text position after the run is the sum of all advances, so text shown next
  follows the run.
- **Offsets.** A `PdfPoint(X, Y)` moves one glyph without moving the glyphs after it: positive `X` to the
  right and positive `Y` up, for example to place a mark over its base letter.
- **Clusters.** `clusters[i]` is the index in `text` (in UTF-16 code units, as most engines report with UTF-16 input)
  where the characters of glyph `i`'s cluster start. One character may become one glyph, several characters one glyph
  (a ligature), one character several glyphs, or several characters several glyphs; a cluster's text runs to the next
  greater cluster start. Clusters increase for left-to-right runs and decrease for right-to-left runs given in visual
  order, and must start at index 0 of the text. Without clusters, the text must have one character (Unicode scalar
  value) per glyph; without text, the glyphs carry no text and cannot be extracted. The text must be valid UTF-16:
  a text with an unpaired surrogate is refused with an `ArgumentException`.

```csharp
// "shaped" is the output of the application's shaping engine for text in this font, in font units
var scale = 1000.0 / font.UnitsPerEm;
var run = new PdfGlyphRun(
    glyphIds: shaped.Select(glyph => glyph.GlyphId).ToArray(),
    text: text,
    clusters: shaped.Select(glyph => glyph.Cluster).ToArray(),
    advances: shaped.Select(glyph => glyph.XAdvance * scale).ToArray(),
    offsets: shaped.Select(glyph => new PdfPoint(glyph.XOffset * scale, glyph.YOffset * scale)).ToArray());

page.BeginContent()
    .BeginText()
    .SetFont(font, 12)
    .MoveText(72, 700)
    .ShowGlyphs(run)
    .EndText()
    .Finish();
```

Without an engine, a run can also be built by hand. This draws "office Å" with the "fi" ligature of Open Sans and a
combining ring (U+030A) placed over the A, and the text maps back to "office A" followed by the combining ring:

```csharp
var font = PdfEmbeddedFont.Load("OpenSans-Regular.ttf");
int Glyph(int codePoint) => font.TryGetGlyphId(codePoint, out var id) ? id : 0;

var run = new PdfGlyphRun(
    [Glyph('o'), Glyph('f'), Glyph(0xFB01), Glyph('c'), Glyph('e'), Glyph(' '), Glyph('A'), Glyph(0x030A)],
    "office A\u030A",
    clusters: [0, 1, 2, 4, 5, 6, 7, 7],                  // "fi" is one cluster; A and the ring are another
    offsets: [default, default, default, default, default, default, default,
        new PdfPoint(-316, 180)]);                  // the ring (advance 0) moved back over the A and up
```

The run is written as its glyph IDs with `TJ` adjustments wherever a glyph's position differs from where the
previous glyph's width leaves it. Glyphs with a vertical offset are drawn at a text rise (`Ts`) raised by the offset,
and the rise in effect is restored after the run. Some notes:

- **Extraction.** Each cluster's text is saved in the ToUnicode map with the first glyph of the cluster. The map has
  one text per glyph ID, and the first text saved for a glyph in a document wins, so a glyph used for different texts
  (for example the same ligature glyph for "fi" in two spellings) maps back to the first. The other glyphs of a
  cluster have no text of their own, so the ToUnicode map maps them to no text, and readers extract nothing for them
  instead of a stray character. A run whose text the map would not give back is also wrapped in a `/Span` with the
  run's text as `/ActualText`, which readers that support replacement text (MuPDF, for example) extract instead of
  the glyphs. Such runs include runs with glyphs without text, right-to-left runs given in visual order (the map reads
  them backwards), and runs with a glyph that an earlier run mapped to another text. Both MuPDF and pypdf extract the
  characters of runs with glyphs without text exactly. Readers that ignore `/ActualText` extract the other wrapped
  runs from the map, so they get a visual-order run in the order shown and a reused glyph with its first text. Readers
  that guess word spaces from position adjustments (pypdf adds a space for any `TJ` adjustment of about a space width
  or more) may add a space after a glyph moved by a large offset.
- **Character spacing.** Readers add the character spacing (`SetCharacterSpacing`) after every glyph, which shifts
  the run; keep it at 0 while drawing glyph runs. Horizontal scaling scales the whole run evenly.
- **Text rise in forms.** The builder tracks the text rise set with `SetTextRise` and restored by `RestoreState`. In
  a form XObject the rise in effect where the form is drawn is unknown and taken as 0, so a form drawn at a non-zero
  rise shows its runs offset by that rise.
- **Horizontal text only.** Runs are laid out horizontally; vertical writing is not supported.

### Font Licensing

A font states in its `OS/2` table (`fsType`) whether it may be embedded. PdfKit follows it when the font is loaded:

| `fsType` | Meaning | PdfKit |
| --- | --- | --- |
| 0 | Installable embedding | Loads and subsets (TrueType and CFF outlines) |
| Bit 1 (0x0002) without bit 2 or 3 | Restricted License embedding | Throws `PdfFontLicenseException` |
| Bit 2 (0x0004) or bit 3 (0x0008) | Preview and Print, or Editable embedding | Loads and subsets |
| Bit 8 (0x0100) | No subsetting | Loads and embeds the whole font |
| Bit 9 (0x0200) | Bitmap embedding only | Throws `PdfFontLicenseException` |

`PdfFontLicenseException` is a `PdfException`, and its `EmbeddingPermissions` holds the font's `fsType` value, so an
application can catch it and fall back to another font. There is no way to override a refusal. The `fsType` value is
only what the font declares: the application remains responsible for licensing every font it embeds.

### Limitations

- No text shaping: no `GSUB` substitutions (ligatures, contextual and positional forms), no `GPOS` positioning other
  than pair kerning (no mark placement, contextual or cursive lookups), and no bidirectional reordering; shape with an
  engine and draw glyph runs.
- Kerning only from the `GPOS` `kern` feature (pair adjustment lookups, advance of the first glyph; lookup flags and
  device tables are ignored) or, for fonts without one, from the `kern` table (format 0).
- CFF2 and CID-keyed CFF fonts are refused; CFF outlines are subset (see *Subsetting and Saving*), or embedded whole
  when the font forbids subsetting or its charstrings cannot be subset.
- Variable fonts are embedded at their default instance.
- Horizontal writing only.
- Fonts embedded in opened documents cannot be reused for new text, and text drawn in a document after its pages were
  imported elsewhere does not reach the imported copies.

## Images

PdfKit embeds images; it does not decode pixels — decode with an imaging library (for example CanvasNet) and pass raw
pixels. JPEG data, JPEG 2000 data, CCITT-compressed TIFF files, and most PNG data are embedded in a form PDF readers
decode themselves; any other picture, and every PNG that would need its pixels decoded, is decoded by your imaging
library and passed to PdfKit as a raw pixel buffer.

`PdfImage` creates an image once from JPEG, JPEG 2000, PNG, or TIFF data, or a raw pixel buffer; `DrawImage` then draws
it. All
checking happens when the image is created, so a bad image is reported there and never when the document is saved. An
image is immutable and thread-safe, and can be drawn any number of times, on any page of any document: each document
stores it once.

- `PdfImage.FromJpeg` embeds the JPEG data unchanged, so there is no loss of quality; readers decode it themselves.
  Gray, RGB, and CMYK JPEGs, baseline or progressive, are supported. An Adobe CMYK JPEG gets the inverting `/Decode`
  array, and a JPEG with an Adobe marker states its color transform as `/ColorTransform`. EXIF orientation is not
  applied. A JPEG that is truncated (no entropy-coded data, or no end-of-image marker) is rejected with
  `format.image-invalid`; the data is walked to check this, never decoded.
- `PdfImage.FromJpeg2000` embeds a `.jp2` file or a raw `.j2k` codestream unchanged with the `JPXDecode` filter (PDF
  1.5). Only headers are read: the size, the depth of the first component, the color channels (gray, RGB or sYCC, or
  CMYK; a palette makes its columns the channels), and the alpha channel. `/BitsPerComponent` is left out because the
  data carries its own depth, and `/ColorSpace` is left out when the JP2 file has a color specification box, because
  readers then use the file's own color space (ISO 32000-2 §8.9.5.1: the entry is optional for `JPXDecode` and overrides
  the data's when present); for a JP2 file without one and for a raw codestream, which has none, it is `DeviceGray`,
  `DeviceRGB`, or `DeviceCMYK` by the number of color channels (a raw codestream of four components is CMYK, never RGB
  with alpha). An opacity channel that the channel definition box declares becomes `/SMaskInData 1` (2 for premultiplied
  opacity), and `HasAlpha` is true. More than one alpha channel, other channel counts, and a raw codestream of two or
  more than four components throw `PdfUnsupportedFeatureException` with `image.jpeg2000-unsupported`.
- `PdfImage.FromTiff` embeds a single-page TIFF with CCITT Group 3 or Group 4 compression as a bilevel `CCITTFaxDecode`
  image over its compressed strips, unchanged, with the decode parameters its tags give (see *Container Mapping*), in
  either byte order. Every strip of a TIFF is coded independently, so the strips of a Group 4 file cannot simply be
  joined (the first row of the second strip is coded against a white line, not against the row above it): a single strip
  is always accepted, and several strips only for one-dimensional Group 3 data whose strips each start with an
  end-of-line code, which are joined in order. Other compressions, several pages, BigTIFF, anything but one bit per
  pixel, a fill order other than 1, the uncompressed mode, and multi-strip files that cannot be joined throw
  `PdfUnsupportedFeatureException` with `image.tiff-unsupported` and a message that points to `PdfImage.FromPixels`.
- `PdfImage.FromPng` embeds the compressed image data of a PNG unchanged, with the PNG predictor parameters that let
  readers decode it. See *Accepted PNG Subset* below for exactly which PNGs are accepted.
- `PdfImage.FromPng` throws `PdfUnsupportedFeatureException` for a PNG that would need its pixels decoded: one with an
  alpha channel (gray or RGB with alpha), an interlaced one, or a palette PNG with partially transparent entries (or
  transparent entries that are not one range). Each variant has its own error code, and the message names the variant
  and points to `PdfImage.FromPixels`, which supports alpha.
- `PdfImage.FromPixels` takes a raw buffer in `PdfPixelFormat.Gray8`, `Rgb24`, or `Rgba32`: 8 bits per component,
  rows top to bottom without padding, and straight (not premultiplied) alpha, which becomes a soft mask. The buffer
  length must be the width times the height times the bytes per pixel. A second overload takes a `Gray8` or `Rgb24`
  buffer with a separate alpha buffer of one byte per pixel, for imaging libraries that keep alpha apart. PdfKit only
  arranges and compresses the bytes.

`FromJpeg`, `FromJpeg2000`, `FromTiff`, and `FromPng` take a `ReadOnlySpan<byte>` (a `byte[]` converts) or a `Stream`
(read from its current position to its end and left open). Alpha in which every pixel is opaque never produces a soft
mask.

```csharp
using DemaConsulting.PdfKit;

using var document = PdfDocument.Create();
var page = document.AddPage(PdfPageSize.Letter);

var photo = PdfImage.FromJpeg(File.ReadAllBytes("photo.jpg"));
var diagram = PdfImage.FromPng(File.ReadAllBytes("diagram.png")); // an RGB PNG without alpha

// A 64 x 64 RGBA gradient that fades from opaque to transparent
var pixels = new byte[64 * 64 * 4];
for (var y = 0; y < 64; y++)
{
    for (var x = 0; x < 64; x++)
    {
        var offset = ((y * 64) + x) * 4;
        pixels[offset] = (byte)(x * 4);             // red
        pixels[offset + 1] = 64;                    // green
        pixels[offset + 2] = (byte)(y * 4);         // blue
        pixels[offset + 3] = (byte)(255 - (x * 4)); // alpha
    }
}

var gradient = PdfImage.FromPixels(pixels, 64, 64, PdfPixelFormat.Rgba32);

// Keep the photo's aspect ratio at a width of 300 points
var height = 300.0 * photo.Height / photo.Width;
page.BeginContent()
    .DrawImage(photo, 72, 400, 300, height)
    .DrawImage(diagram, 400, 700, 120, 40)
    .DrawImage(gradient, 400, 400, 128, 128)
    .DrawImage(gradient, 400, 200, 64, 64)    // drawn twice, stored once
    .Finish();

document.Save("images.pdf");
```

A PNG logo with an alpha channel is decoded first, for example with an imaging library such as CanvasNet, and its
pixels passed with the alpha.
`DecodeWithYourImagingLibrary` stands for that library's call, returning the width, the height, the RGB bytes, and one
alpha byte per pixel:

```csharp
byte[] png = File.ReadAllBytes("logo.png");
PdfImage logo;
try
{
    logo = PdfImage.FromPng(png);
}
catch (PdfUnsupportedFeatureException error) when (error.Code is PdfErrorCodes.ImagePngAlpha
    or PdfErrorCodes.ImagePngInterlaced or PdfErrorCodes.ImagePngPaletteTransparency)
{
    // An alpha channel, interlacing, or palette alpha: decode the pixels and pass them with their alpha
    var (width, height, rgb, alpha) = DecodeWithYourImagingLibrary(png);
    logo = PdfImage.FromPixels(rgb, width, height, PdfPixelFormat.Rgb24, alpha);
}
```

### Accepted PNG Subset

`PdfImage.FromPng` accepts exactly the PNGs whose compressed image data a PDF reader can decode itself (`FlateDecode`
with the PNG predictors). Everything else is rejected when the image is created.

| PNG | Accepted | Becomes |
| --- | --- | --- |
| Color type 0 (gray) | Bit depth 1, 2, 4, 8, or 16 | `DeviceGray` |
| Color type 2 (RGB) | Bit depth 8 or 16 | `DeviceRGB` |
| Color type 3 (palette) | Bit depth 1, 2, 4, or 8 | Indexed `DeviceRGB` |
| Color type 4 or 6 (alpha) | Rejected | `image.png-alpha` |
| Interlace method 1 (Adam7) | Rejected | `image.png-interlaced` |

Only interlace method 0 is accepted. A gray or RGB image keeps its PNG bit depth; a palette is extended with black
entries to 2^depth entries so that every index a pixel can hold has a color.

Transparency (`tRNS`):

- A gray or RGB PNG's single transparent key color becomes a color key mask (`/Mask`), unless it lies beyond the bit
  depth and so matches no pixel.
- A palette PNG's `tRNS` is accepted only when every entry it lists is fully transparent (alpha 0) or fully opaque
  (alpha 255), entries beyond the chunk being opaque, and the fully transparent entries are consecutive. They become an
  index color key mask (`/Mask [first last]`); a chunk of only opaque entries adds no mask. A palette entry with partial
  alpha (1 to 254), or fully transparent entries that are not one consecutive range, is rejected with
  `image.png-palette-transparency`.

Other chunks: the signature, every chunk's length and CRC-32, and the order and content of `IHDR`, `PLTE`, `tRNS`,
`IDAT`, and `IEND` are checked; malformed data throws `PdfFormatException` (`format.image-invalid`). The ancillary
chunks are ignored and have no effect: gamma (`gAMA`), chromaticities (`cHRM`), the color profile (`iCCP`), the sRGB
rendering intent (`sRGB`), the suggested palette (`sPLT`), and the background, physical size, text, and time chunks. The
image is always `DeviceGray`, `DeviceRGB`, or an indexed `DeviceRGB`; no color management is applied. An unknown
critical chunk is rejected with `image.unsupported`.

The rejected variants throw `PdfUnsupportedFeatureException` with the code in the table above (see the error-code
catalog) and a message that names the variant and says to create the image with `PdfImage.FromPixels`, which supports
alpha (an `Rgba32` buffer, or a `Gray8` or `Rgb24` buffer with a separate alpha buffer). PdfKit does not decode pixels:
decode such a PNG with an imaging library, for example CanvasNet.

`DrawImage(image, x, y, width, height)` stretches the image to the rectangle; a negative width or height mirrors it.
`DrawImage(image)` draws it into the unit square of the current coordinate system, so `Translate`, `Scale`, and
`Rotate` place it. `Width`, `Height`, `BitsPerComponent`, `ColorSpace`, `HasAlpha`, and `HasColorKeyMask` describe the
image; only pixel images have alpha (a soft mask), and only PNG images have a color key mask.

Malformed image data throws `PdfFormatException`, whose `Offset` is the position in the image data; a lossless,
hierarchical, arithmetic-coded, or 12-bit JPEG, a PNG that would need its pixels decoded, or a PNG with an unknown
critical chunk throws `PdfUnsupportedFeatureException`. A PNG whose header implies more than 512 MiB of image data is
rejected as malformed. PdfKit checks the PNG chunks and the zlib header of the image data but does not inflate it, so
damage inside the compressed data is not detected when the image is created; readers show such an image damaged.

`FlateDecode` with predictors (every PNG and pixel image) needs PDF 1.2, color key masks PDF 1.3, soft masks PDF 1.4,
and 16-bit samples (from 16-bit PNG images) and JPEG 2000 (`FromJpeg2000`) PDF 1.5; CCITT data (`FromTiff`) needs only
PDF 1.0. The document version is not raised automatically: a created
document is version 1.7, which covers all of them, but for an opened older document, raise the version yourself:

```csharp
var needed = diagram.BitsPerComponent == 16 ? new Version(1, 5)
    : diagram.HasAlpha ? new Version(1, 4)
    : diagram.HasColorKeyMask ? new Version(1, 3)
    : new Version(1, 2);
if (document.Version < needed)
{
    document.Version = needed;
}
```

### Exporting Embedded Images to Files

`PdfPageImage.TryExportFile` (an image listed by `PdfImageExtractor`) writes an embedded image as a standard image file
**without decoding any pixel**: the image's compressed data goes into the file unchanged, and only the container
(headers, dictionaries, and chunks) is written. It succeeds only when the stream needs no decoding; otherwise it returns
`false` with a reason code, so you can fall back to an imaging library such as CanvasNet.

```csharp
void ExportImages(PdfPage page, CancellationToken cancellationToken)
{
    foreach (var image in PdfImageExtractor.Extract(page))
    {
        if (image.TryExportFile(out var file, out var reason, cancellationToken))
        {
            File.WriteAllBytes($"image{file.Extension}", file.Data.ToArray());   // file.MediaType: image/png, ...
        }
        else
        {
            // reason is a PdfErrorCodes.Export* constant, for example "export.soft-mask":
            // decode the image with your imaging library instead
        }
    }
}
```

The container mapping (the same one the import factories use; see *Container Mapping* below):

- **`DCTDecode`** becomes a `.jpg` file (`image/jpeg`) with the stream unchanged. The `/Decode` array must be the
  default, or `[1 0 1 0 1 0 1 0]` for a four-component JPEG with an Adobe APP14 marker (the file carries the same
  marker, so viewers invert it too). The color space must be a device space or ICC-based with the JPEG's component count
  (the ICC profile is not added to the file), and a `/ColorTransform` parameter must agree with the JPEG data.
- **`JPXDecode`** becomes a `.jp2` file (`image/jp2`) when the stream starts with the JP2 signature box, otherwise a
  `.j2k` codestream (`image/x-jp2-codestream`), with the stream unchanged. Always; an alpha channel of the data
  (`/SMaskInData`) stays in the file.
- **`FlateDecode` with `/Predictor` 10 to 15** becomes a `.png` file (`image/png`) of `IHDR`, `iCCP`, `PLTE`, `tRNS`,
  the stream as `IDAT`, and `IEND`. `/Colors`, `/BitsPerComponent`, and `/Columns` must match the image, `/Decode` must
  be the default, there is no `/SMask`, `/SMaskInData`, or stencil mask, and Flate is alone or after ASCII hex or ASCII
  85 filters. Supported are DeviceGray at 1, 2, 4, 8, or 16 bits; DeviceRGB at 8 or 16 bits; `Indexed` over an 8-bit
  DeviceGray or DeviceRGB base at 1, 2, 4, or 8 bits (the palette becomes `PLTE`, a gray palette written as RGB and
  extended with black to 2^depth entries); and `ICCBased` with one or three components (the profile is decoded and
  compressed again as `iCCP`).
- **A color key `/Mask` on the above** adds `tRNS`: a gray or RGB key with equal minimum and maximum for each
  component, or an index range for an indexed image.
- **`CCITTFaxDecode`** becomes a `.tif` file (`image/tiff`), a baseline little-endian TIFF with one strip holding the
  stream unchanged. `/K` below 0 is Compression 4; otherwise Compression 3 with `T4Options` bit 0 for `/K` above 0 and
  bit 2 for `/EncodedByteAlign`. The photometric interpretation is 0 (white is zero) when `/BlackIs1` equals the
  inversion of `/Decode` (`[1 0]`) and 1 otherwise. The width is `/Columns` (which must equal `/Width`), the length is
  `/Height` or `/Rows`, and the resolution is the displayed size of an image that is drawn (72 pixels per inch
  otherwise). Group 4 with byte-aligned rows and Group 3 without end-of-line codes cannot be described by a TIFF and are
  refused.

Everything else needs a decoder and returns `false`: Flate without a predictor, LZW, run length, JBIG2, CMYK (as PNG),
Lab, Separation, DeviceN, soft masks, and non-default `/Decode` arrays. The reason is a stable code of `PdfErrorCodes`:
`export.image-mask`, `export.soft-mask`, `export.mask`, `export.decode-array`, `export.unsupported-color-space`,
`export.unsupported-bit-depth`, `export.filter-chain`, `export.needs-decode`, `export.parameter-mismatch`,
`export.unknown-size`, `export.unsupported-ccitt`, `export.invalid-data`, `export.corrupt-data`, and
`export.length-mismatch` (see the error-code catalog). `TryExportFile` never throws for malformed data.

**Damaged Flate data is detected.** A file that `TryExportFile` returns for a Flate image is one a PNG decoder can read
to the end. Before it returns a PNG, the method inflates the Flate data once, in memory-bounded pieces and without
keeping the output (it is validation, not pixel processing, and it respects the decoded-size limit), and checks the
zlib header, that the deflate data ends with its final block, the Adler-32 checksum, that no bytes follow the
checksum, that the inflated length is exactly `Height × (1 + ceil(Width × Colors × BitsPerComponent / 8))`, and that
the filter-type byte of every row is 0 to 4. A stream that is truncated, invalid, or fails the checksum or a filter
type returns `export.corrupt-data`; a stream that inflates cleanly to another size returns `export.length-mismatch`.
Fall back to a decoder for both, which can still show the rows it can read. Validation costs one inflate of the data;
there is no switch to skip it. The data of JPEG, JPEG 2000, and CCITT images is not decoded, so damage inside it is not
detected there; viewers show such an image damaged.

**Cancellation.** `TryExportFile` takes a trailing optional `CancellationToken`. The inflation that validates Flate data
checks it for every megabyte of output, so a large image can be abandoned; the other containers are made without
reading the data and finish at once. Like the other methods that take a token, a `Try` method reports cancellation by
throwing `OperationCanceledException`, never by returning `false` (which only means that the image needs a decoder), so
catch it where you cancel. The token was added after `0.1.0-beta.9` to the same method (no overload pair): callers
recompile unchanged, but code compiled against the earlier signature has to be rebuilt.

The exported PNG has the producer's exact compressed data, with no decoder size limit, and is much faster than decoding
and encoding the picture again. How often real files take this path depends on their producers, because some write Flate
without predictors or split PNG alpha into soft masks.

### Container Mapping

The export above and the import factories describe the same correspondence between image files and PDF image
dictionaries, from one mapping:

- **JPEG**: `/Filter /DCTDecode`, `/ColorSpace` from the component count, `/Decode [1 0 1 0 1 0 1 0]` for an Adobe
  CMYK JPEG, and `/DecodeParms << /ColorTransform t >>` from the Adobe marker.
- **PNG** (gray, RGB, palette; no alpha, no interlacing): `/Filter /FlateDecode`,
  `/DecodeParms << /Predictor 15 /Colors c /BitsPerComponent d /Columns w >>`, `DeviceGray`, `DeviceRGB`, or
  `[/Indexed /DeviceRGB n <palette>]`; `tRNS` as `/Mask`.
- **CCITT-compressed TIFF**: `/Filter /CCITTFaxDecode`, 1 bit, `DeviceGray`, and
  `/DecodeParms << /K k /Columns w /Rows h /BlackIs1 b /EncodedByteAlign a /EndOfLine e /EndOfBlock false >>`.
  Compression 4 is `/K -1`; Compression 3 is `/K 0`, or `/K 4` when `T4Options` bit 0 says two-dimensional coding, with
  `/EndOfLine true` and `/EncodedByteAlign true` when bit 2 says fill bits; photometric interpretation 1 is
  `/BlackIs1 true` (the flags are written only when true).
- **JPEG 2000** (`.jp2` or `.j2k`): `/Filter /JPXDecode`, no `/BitsPerComponent`, `/ColorSpace` only when the data
  states none, and `/SMaskInData 1` or `2` for a declared alpha channel.

Round trips verify the table: exporting an image made with `PdfImage.FromPng`, `FromJpeg`, `FromJpeg2000`, or `FromTiff`
gives a file whose compressed data is identical to the original's (a PNG with an equivalent `IHDR`, `PLTE`, and `tRNS`;
a TIFF with one strip that holds the original strip, or the joined strips of a one-dimensional Group 3 file, and the
tags the original had).

## Form XObjects and Transparency

A form XObject is a piece of content drawn once and then painted any number of times, on any page or other form of its
document, such as a letterhead, a logo, or a stamp; the document stores it once. `CreateFormXObject` creates one with
its bounding box, to which its content is clipped. Draw its content with its own `BeginContent`; `Finish` adds it to the
document. `DrawForm` then paints it, in the current coordinate system or with its origin moved to a point:

```csharp
using DemaConsulting.PdfKit;

using var document = PdfDocument.Create();
document.AddPage(PdfPageSize.Letter);
document.AddPage(PdfPageSize.Letter);

// A stamp drawn once as a form XObject
var red = PdfColor.FromRgb(0.8, 0.1, 0.1);
var stamp = document.CreateFormXObject(new PdfRectangle(0, 0, 160, 50));
stamp.BeginContent()
    .SetStrokeColor(red)
    .SetLineWidth(3)
    .RoundedRectangle(2, 2, 156, 46, 8).Stroke()
    .BeginText()
    .SetFont(PdfStandardFont.HelveticaBold, 24)
    .SetFillColor(red)
    .MoveText(22, 17)
    .ShowText("APPROVED")
    .EndText()
    .Finish();

// Painted on every page at 60 % opacity; the form is stored once
var translucent = new PdfExtGState { FillAlpha = 0.6, StrokeAlpha = 0.6 };
foreach (var page in document.Pages)
{
    page.BeginContent()
        .SaveState()
        .SetGraphicsState(translucent)
        .DrawForm(stamp, 400, 40)
        .RestoreState()
        .Finish();
}

document.Save("stamped.pdf");
```

A form's content can be begun only once, and a form must be finished before it is painted, so it cannot paint itself.
It belongs to the document that created it: painting it in another document throws `ArgumentException`. The optional
`matrix` argument of `CreateFormXObject` maps the form's space into the space it is painted in, for example to scale
it.

Opacity and blend modes are set with `SetGraphicsState` and a `PdfExtGState`: `FillAlpha` for filled shapes, text, and
images, `StrokeAlpha` for lines, each from 0 (transparent) to 1 (opaque), and `BlendMode`, one of the 16 PDF blend
modes in `PdfBlendMode` (`Normal`, `Multiply`, `Screen`, `Overlay`, `Darken`, `Lighten`, and so on). A property left
`null` keeps the value in effect. The state lasts until `RestoreState`, and equal states share one object in the
document.

A form created with a `PdfTransparencyGroup` is composited as one unit: its contents are blended with each other first,
and the result is then blended with the page, so an opacity set around the form applies to the whole drawing rather than
to each overlapping shape. `IsIsolated` composites it against a transparent backdrop instead of the page, `IsKnockout`
makes each of its elements replace the ones drawn before it, and `ColorSpace` sets the blending color space:

```csharp
// An isolated group: the two circles are blended with each other, then the result with the page
var badge = document.CreateFormXObject(
    new PdfRectangle(0, 0, 140, 100),
    group: new PdfTransparencyGroup { IsIsolated = true });
badge.BeginContent()
    .SetFillColor(PdfColor.FromRgb(0.1, 0.5, 0.9)).Circle(50, 50, 45).Fill()
    .SetGraphicsState(new PdfExtGState { BlendMode = PdfBlendMode.Multiply })
    .SetFillColor(PdfColor.FromRgb(0.95, 0.75, 0.1)).Circle(90, 50, 45).Fill()
    .Finish();

// A highlighter: Multiply darkens the text below instead of covering it
page.BeginContent()
    .BeginText().SetFont(PdfStandardFont.Helvetica, 14).MoveText(72, 700).ShowText("Highlighted text").EndText()
    .SaveState()
    .SetGraphicsState(new PdfExtGState { BlendMode = PdfBlendMode.Multiply })
    .SetFillColor(PdfColor.FromRgb(1, 0.95, 0.3))
    .Rectangle(70, 695, 110, 18).Fill()
    .RestoreState()
    .DrawForm(badge, 72, 520)
    .Finish();
```

Transparency needs PDF 1.4; like images, the document version is not raised automatically.

## Gradients, Patterns, and Soft Masks

These are the vector forms of what SVG draws with `linearGradient`, `radialGradient`, `pattern`, and `mask`: a color
that blends along a line or between two circles (a gradient), a small drawing that repeats to fill a shape (a tiling
pattern), and a mask that fades what is painted after it (a soft mask). They are resources like fonts and images: each
is created without a document, can be shared, and is added to every document that uses it, once.

### Gradients

A gradient is a `PdfShading` made with `PdfShading.Axial` (along the line between two points) or `PdfShading.Radial`
(between two circles) and a list of color stops. A `PdfGradientStop` has an offset from 0 to 1, a color, and an optional
opacity. Between neighboring stops the color blends linearly; two stops at one offset make a hard edge. All stops of a
gradient must use one color space (`DeviceRgb`, `DeviceGray`, or `DeviceCmyk`). Paint the gradient over the current
clipping path with `PaintShading`, or use it as a fill or stroke color with `SetFillShading` and `SetStrokeShading`:

```csharp
using DemaConsulting.PdfKit;

using var document = PdfDocument.Create();
var content = document.AddPage(PdfPageSize.Letter).BeginContent();

// A horizontal gradient of three stops, from x = 72 to x = 272
var linear = PdfShading.Axial(
    (72, 0),
    (272, 0),
    [
        new PdfGradientStop(0, PdfColor.FromRgb(0.85, 0.1, 0.1)),
        new PdfGradientStop(0.5, PdfColor.FromRgb(0.95, 0.8, 0.1)),
        new PdfGradientStop(1, PdfColor.FromRgb(0.1, 0.2, 0.8)),
    ]);

// PaintShading fills the clipping path, so clip to the shape first
content.SaveState()
    .Rectangle(72, 600, 200, 100)
    .Clip()
    .EndPath()
    .PaintShading(linear)
    .RestoreState();

// A radial gradient with a focal point left of the center, as the fill color of a circle; the matrix places the
// gradient (its coordinates are given for a unit circle at the origin) on the page
var radial = PdfShading.Radial(
    (-0.3, 0),
    0,
    (0, 0),
    1,
    [new PdfGradientStop(0, PdfColor.White), new PdfGradientStop(1, PdfColor.FromRgb(0.1, 0.4, 0.2))]);
content.SaveState()
    .SetFillShading(radial, new PdfMatrix(50, 0, 0, 50, 380, 650))
    .Circle(380, 650, 50)
    .Fill()
    .RestoreState();
content.Finish();

document.Save("gradients.pdf");
```

**Where the gradient ends.** The gradient is defined between its first and last stop (the two points of an axial
gradient, the two circles of a radial one). By default the color of the first and last stop continues beyond them, as
the SVG spread method `pad` does. `PdfShadingOptions` with `ExtendStart` or `ExtendEnd` set to `false` leaves that side
unpainted instead. A first stop after offset 0 and a last stop before offset 1 also continue with their color. When
stops share the offset 0 or the offset 1, the part beyond that end uses the color of the stop nearest to the inside.

**The coordinate system.** With `PaintShading` the gradient's coordinates are the user space in effect, so `Transform`
moves, scales, and rotates the gradient together with what is drawn. With `SetFillShading` and `SetStrokeShading` the
gradient is a pattern color, and **the coordinates of a pattern are in the default coordinate system of the page or
form, not in the user space in effect**: `Transform` does not move it. The `matrix` argument maps the gradient's
coordinates into that default system (the identity when omitted), so pass the transformation of the element, as in the
example. The matrix is part of the identity of the pattern: the same shading with the same matrix is one object in the
document, and with another matrix it is another pattern over the same shading.

**Opacity of stops.** A stop with an opacity below 1 makes `HasTransparency` true. PDF has no alpha in a shading, so
PdfKit writes such a gradient as a luminosity soft mask built from the opacities, and `PaintShading` applies it for the
painting only (`q`, a graphics state, `sh`, `Q`; the mask replaces a soft mask that is in effect while the gradient
paints). A gradient with stop opacity cannot be a fill or stroke color, because the mask would also apply to everything
painted after it and is in the coordinate system of the content, not of the pattern; `SetFillShading` throws
`ArgumentException`. Paint it inside a clip instead. The opacity of the stops multiplies with the `FillAlpha` of a
`PdfExtGState` in effect.

**PDF/A, PDF/UA, and device colors.** Shadings are allowed in PDF/A-1, PDF/A-2, and PDF/A-3, and the check of the
library accepts them. A gradient with stop opacity is a soft mask, which PDF/A-1 forbids (`PdfAChecker` reports the soft
mask and its transparency group) and PDF/A-2 and PDF/A-3 allow. The color space of the stops is subject to the output
intent like every color: `DeviceRgb` and `DeviceGray` work with the sRGB intent that `EnablePdfA` adds, and `DeviceCmyk`
fails veraPDF rule 6.2.4.3 unless the document has a CMYK output intent, and `PdfAChecker` reports it as
`DeviceColorSpace` (`pdfa.device-color-space`), the same as a flat CMYK color; `PdfContentBuilder` itself writes it
without a complaint, so check the saved file. For PDF/UA, painting a shading counts as drawing like a path: in a tagged
document put it inside `Artifact()` (a decorative banner) or inside `Tag(element)` (a figure), or the untagged-content
handling of the document applies. Setting a shading color is not drawing by itself; the fill or stroke that uses it is.

**How do I paint a gradient inside a shape?** Clip to the shape, then paint:
`SaveState().Rectangle(...).Clip().EndPath() .PaintShading(shading).RestoreState()`. Any path can be the clip, so a
circle or a rounded rectangle works the same.

**How do I fill text or a stroke with a gradient?** `SetFillShading` inside or before the text object, or
`SetStrokeShading` before the stroke, with a `matrix` that places the gradient on the page. The stop opacities must
all be 1; use a clip and `PaintShading` for anything else.

**How do I fade a gradient out?** Give the last stop an opacity of 0, as in `new PdfGradientStop(1, color, opacity: 0)`,
and paint the gradient with `PaintShading` inside a clip. PdfKit adds the soft mask. The color of the last stop is the
color that fades, so use the same color as the first stop for a fade-out of one color.

**How do I use a gradient in PDF/A?** Use `DeviceRgb` or `DeviceGray` stops with the PDF/A output of `EnablePdfA`;
leave out stop opacity for PDF/A-1.

**How do I map an SVG gradient, pattern, or mask?** The table lists the attributes of SVG and what to call; the
sections on patterns and soft masks explain the rows for `pattern` and `mask`. Convert the colors of the `stop` elements
to `PdfColor` and clamp the offsets to be non-decreasing, as SVG does.

| SVG | PdfKit |
| --- | --- |
| `linearGradient x1 y1 x2 y2` | `PdfShading.Axial((x1, y1), (x2, y2), stops)` |
| `radialGradient cx cy r` | `PdfShading.Radial(center, 0, center, r, stops)` |
| `fx`, `fy` (focal point) | start circle of `Radial` |
| `fr` (focal radius) | `startRadius` of `Radial` |
| `gradientUnits="userSpaceOnUse"` | coordinates as given |
| `gradientUnits="objectBoundingBox"` | matrix of the box, below |
| `gradientTransform` | multiplied into the matrix |
| `spreadMethod="pad"` | the default (both ends extend) |
| `spreadMethod="reflect"`, `"repeat"` | not supported, see below |
| `stop offset`, `stop-color` | `new PdfGradientStop(offset, color)` |
| `stop-opacity` | the `opacity` of the stop |
| `fill-opacity`, `opacity` | `PdfExtGState.FillAlpha` |
| gradient as `stroke` | `SetStrokeShading` |
| `pattern width height` | `BoundingBox` of `PdfTilingPattern.Colored` |
| `pattern x y` | translation in the pattern `Matrix` |
| `patternTransform` | the pattern `Matrix`, after the translation |
| `patternUnits`, `patternContentUnits` | scale in the `Matrix` or the cell |
| `pattern` as `fill` or `stroke` | `SetFillPattern`, `SetStrokePattern` |
| `mask`, `mask-type="alpha"` | `PdfSoftMaskDefinition.Luminosity`, `.Alpha` |

*Units and transforms.* For `userSpaceOnUse` pass the coordinates unchanged. To place a gradient on a shape, either
paint it with `PaintShading` after `Transform(ctm)` inside a clip, or use `SetFillShading(shading, matrix)` where
`matrix` maps the user space of the SVG element to the default space of the page or form (the accumulated transformation
of the element). For `objectBoundingBox` the coordinates are fractions of the bounding box of the shape: use the
coordinates as given and the matrix `new PdfMatrix(width, 0, 0, height, x, y)` of the box, multiplied with the element's
transformation and `gradientTransform` using `PdfMatrix.Multiply`. The focal point of SVG 1.1 is clamped to the circle;
clamp it before the call, because PDF also paints a cone when the focal point is outside the end circle.

*Spread methods.* `reflect` and `repeat` are not supported, and PdfKit has no raster fallback: a converter that meets
them can emulate them with more stops, or draw the picture as pixels. To emulate `repeat` of an axial gradient over
`n` periods, extend the axis to `n` times its length and give the stops of period `k` (counting from 0) the offsets
`(k + offset) / n`, adding a hard edge (the last color and the first color at the same offset) between periods; for
`reflect`, reverse the stops of every odd period (offset `(k + 1 - offset) / n`). The same works for a radial gradient
whose circles share a center by scaling the end radius by `n`. Choose `n` so that the periods cover the painted area.

**What is not available.** Mesh shadings, a shading background or bounding box, function-based shadings, and transfer
functions (which PDF/A forbids) are not offered, and the number of periods of a repeating gradient is yours to choose.

### Patterns

A tiling pattern repeats a small drawing, the cell, to fill a shape or an outline: hatching, dots, and textures, the
`pattern` element of SVG. `PdfTilingPattern.Colored` takes the cell's rectangle and a callback that draws one cell with
a `PdfContentBuilder`, so everything the builder draws (paths, text, images, forms, gradients, soft masks, even another
pattern) can be in the cell. The pattern is the fill or stroke color from `SetFillPattern` or `SetStrokePattern` on, and
every shape filled or stroked meanwhile shows the part of the tiled plane that lies under it:

```csharp
using DemaConsulting.PdfKit;

using var document = PdfDocument.Create();
var content = document.AddPage(PdfPageSize.Letter).BeginContent();

// A hatch: a diagonal line in an 8 by 8 cell, used for the fill and, as a thick line, for the outline
var hatch = PdfTilingPattern.Colored(
    PdfRectangle.FromSize(0, 0, 8, 8),
    cell => cell.SetStrokeColor(PdfColor.FromRgb(0.1, 0.3, 0.6)).SetLineWidth(1).MoveTo(0, 0).LineTo(8, 8).Stroke());
content.SaveState()
    .SetFillPattern(hatch)
    .SetStrokePattern(hatch)
    .SetLineWidth(8)
    .Rectangle(80, 600, 160, 80)
    .FillAndStroke()
    .RestoreState();

// Dots with a gradient inside the cell: 14 units apart although the cell is 12 wide, turned by 15 degrees, and moved
// by a matrix that shifts the whole pattern
var sphere = PdfShading.Radial(
    (4, 8),
    0,
    (5, 7),
    5,
    [new PdfGradientStop(0, PdfColor.FromRgb(1, 1, 0.8)), new PdfGradientStop(1, PdfColor.FromRgb(0.7, 0.2, 0.1))]);
var dots = PdfTilingPattern.Colored(
    PdfRectangle.FromSize(0, 0, 12, 12),
    cell => cell.SaveState().Circle(6, 6, 5).Clip().EndPath().PaintShading(sphere).RestoreState(),
    new PdfTilingPatternOptions { XStep = 14, YStep = 14, Matrix = PdfMatrix.Rotation(15) });
content.SaveState()
    .SetFillPattern(dots, PdfMatrix.Translation(40, 0))
    .Rectangle(280, 600, 200, 80)
    .Fill()
    .RestoreState();
content.Finish();

document.Save("patterns.pdf");
```

**The cell and the steps.** The cell is the rectangle `boundingBox` in pattern space (what the callback paints outside
it is clipped), and the cells are repeated every `XStep` to the right and every `YStep` upward. Without options the
steps are the width and height of the cell, so the cells touch. Larger steps leave gaps, smaller steps overlap the
cells, and a step must be a finite number greater than zero.

**The coordinate system.** As for gradients as colors, **the coordinates of a pattern are in the default coordinate
system of the page or form, not in the user space in effect**: `Transform` does not move, scale, or rotate the tiles.
Two matrices place the pattern. `PdfTilingPatternOptions.Matrix` belongs to the pattern (the SVG `patternTransform`),
and the `matrix` argument of `SetFillPattern` and `SetStrokePattern` maps the result to the default system of the page
or form (pass the accumulated transformation of an SVG element); the first is applied first. The pattern with a matrix
is part of its identity: the same pattern with the same matrix is one object in the document, and with another matrix it
is another pattern object that shares the drawn cell.

**The callback.** PdfKit calls the callback at most once for each document, on your thread, when the pattern is first
used and before anything is written to the content; a pattern used on every page of a document is drawn once, and a
pattern used in two documents is drawn into each. The cell is a separate content stream with resources of its own, and
PdfKit finishes its builder when the callback does not. What you own: the callback must not tag content (the cell is
not part of the page's structure; `Tag` throws), must not use the pattern it is drawing, directly or through another
pattern (that throws `InvalidOperationException` instead of recursing), and must not use forms, images, or other objects
of another document. An exception of the callback, or a builder it leaves open, propagates from `SetFillPattern`, and
the page is unchanged. Create a pattern once and reuse the instance, because patterns are shared by instance.

**PDF/A and PDF/UA.** Tiling patterns are allowed in every part of PDF/A, also in PDF/A-1, and `PdfAChecker` accepts
them; the colors of the cell are subject to the output intent like every color (see the notes on gradients). For
PDF/UA, filling or stroking with a pattern counts as drawing like any path: in a tagged document do it inside
`Artifact()` or `Tag(element)`. Setting the pattern is not drawing by itself, and the cell needs neither a tag nor an
artifact.

**How do I tile a pattern over a shape?** `SetFillPattern(pattern)`, then fill the shape, as in the example. Use
`SaveState` and `RestoreState` around it so that the pattern color ends with the shape.

**How do I hatch or outline with a pattern?** Use `SetStrokePattern` for lines and outlines, `SetFillPattern` for areas,
and both with `FillAndStroke`. The cell paints with its own colors: a pattern has no color of its own to change at the
point of use, so make one pattern for each color.

**How do I put a gradient in a pattern?** Clip to a shape in the cell and call `PaintShading`, as the dots in the
example do. A gradient with stop opacity works as well, because the cell has its own resources.

**How do I keep a pattern from moving when I transform?** It does not move with `Transform`; that is how PDF defines
it. To scale a pattern together with a shape, put the scaling in `PdfTilingPatternOptions.Matrix` or in the `matrix`
argument.

**How do I map the SVG `pattern`?** Draw the cell with its origin at the tile's origin and use the tile's `width` and
`height` as the cell, `PdfTilingPattern.Colored(PdfRectangle.FromSize(0, 0, width, height), draw, options)` (the steps
are the cell's size, as in SVG). Put the tile's `x` and `y` and the `patternTransform` in the pattern matrix:
`Matrix = PdfMatrix.Translation(x, y).Multiply(patternTransform)`. For `patternUnits="objectBoundingBox"` multiply `x`,
`y`, `width`, and `height` by the shape's bounding box first (`x = box.X + fractionX * box.Width`, and so on), because
PDF knows no units; for `patternContentUnits="objectBoundingBox"` call `Scale(box.Width, box.Height)` first in the
callback. Then `SetFillPattern(pattern, matrix)` (or `SetStrokePattern`) with the accumulated transformation of the
element as `matrix`. The table in the section on gradients lists the attributes.

**What is not available.** Uncolored tiling patterns (`/PaintType 2`, whose cell takes its color from the painting
operator) and tiling patterns with another spacing type (`/TilingType 2` and `3`, which let the reader adjust the
spacing) are not offered; the cell is always clipped to its bounding box.

### Soft Masks

A soft mask fades what is painted after it: each painted pixel is multiplied by the mask value there, so a shape fades
out, a picture is cut to the outline of a drawing, or a shadow has soft edges. It is the vector form of the `mask`
element of SVG, and it is graphics state like opacity: `PdfExtGState.SoftMask` holds a `PdfSoftMaskDefinition`, and
`SetGraphicsState` applies it. The mask stays in effect until `RestoreState` or a state with
`PdfSoftMaskDefinition.None`.

A mask is drawn by a callback that receives a `PdfContentBuilder`, so everything the builder draws (paths, text, images,
forms, even another mask) can make the mask. There are two kinds. `PdfSoftMaskDefinition.Luminosity` uses the lightness
of what the group paints over a backdrop (white lets everything through, black masks it, and where the group paints
nothing the mask is the backdrop's lightness, black by default). `PdfSoftMaskDefinition.Alpha` uses the opacity of what
the group paints (where it paints nothing the mask is 0). Both take the bounding box of the group, which clips what the
callback draws:

```csharp
using DemaConsulting.PdfKit;

using var document = PdfDocument.Create();
var content = document.AddPage(PdfPageSize.Letter).BeginContent();

// A fade to the right: the mask group paints ten gray steps from white (opaque) to black (transparent)
var fade = PdfSoftMaskDefinition.Luminosity(
    PdfRectangle.FromSize(72, 600, 200, 100),
    group =>
    {
        for (var step = 0; step < 10; step++)
        {
            group.SetFillColor(PdfColor.FromGray(1 - step / 9.0))
                .Rectangle(72 + step * 20, 600, 20, 100)
                .Fill();
        }
    });

// Cut a fill to a circle: the alpha mask is the shape that its group paints
var circle = PdfSoftMaskDefinition.Alpha(
    PdfRectangle.FromSize(300, 600, 100, 100),
    group => group.SetFillColor(PdfColor.Black).Circle(350, 650, 45).Fill());

var blue = PdfColor.FromRgb(0, 0.4, 0.8);
content.SaveState()
    .SetGraphicsState(new PdfExtGState { SoftMask = fade })
    .SetFillColor(blue).Rectangle(72, 600, 200, 100).Fill()
    .RestoreState();
content.SaveState()
    .SetGraphicsState(new PdfExtGState { SoftMask = circle })
    .SetFillColor(blue).Rectangle(300, 600, 100, 100).Fill()
    .SetGraphicsState(new PdfExtGState { SoftMask = PdfSoftMaskDefinition.None })
    .SetFillColor(PdfColor.FromRgb(0.8, 0.1, 0.1)).Rectangle(420, 600, 60, 100).Fill()
    .RestoreState();
content.Finish();

document.Save("masks.pdf");
```

**The coordinate system.** The group is drawn in the user space that is in effect when the state is applied, so
`Transform` before `SetGraphicsState` moves the mask along with what it masks.

**Options.** `PdfSoftMaskOptions.ColorSpace` is the color space in which the group of a luminosity mask blends and in
which its lightness is computed (`DeviceGray` by default), and `Backdrop` is the color the group is composited over, in
that color space (`Luminosity` throws `ArgumentException` for a backdrop in another space).

**The callback.** PdfKit calls the callback at most once for each document, on your thread, when a state with the mask
is first applied and before anything is written to the content; a mask used on every page of a document is drawn once.
The mask group is a separate content stream with resources of its own, and PdfKit finishes its builder when the callback
does not. A mask that is used in two documents is drawn into each. What you own: the callback must not tag content (the
group is not part of the page's structure; `Tag` throws), must not use the mask it is drawing (that throws
`InvalidOperationException` instead of recursing), and must not use forms, images, or other objects of another document.
An exception of the callback, or a builder it leaves open (for example with a `SaveState` that is never restored),
propagates from `SetGraphicsState`, and the page is unchanged. Create a mask once and reuse the instance: states are
equal, and share one object in the document, only when they hold the same instance.

**How do I fade something out?** Apply a luminosity mask whose group paints a gray ramp (white where the shape stays
opaque, black where it disappears) before painting the shape, as in the example. For a smooth ramp, paint more steps.

**How do I cut a picture to a shape?** Apply an alpha mask whose group paints the shape, then `DrawImage`.

**How do I turn a mask off?** `RestoreState` to the state saved before the mask, or apply
`new PdfExtGState { SoftMask = PdfSoftMaskDefinition.None }`.

**Which colors can the mask use in PDF/A?** The colors a mask group paints, and its blending color space, are subject
to the output intent like every color: `DeviceGray` works with any intent, `DeviceRgb` with the sRGB intent that
`EnablePdfA` adds, and `DeviceCmyk` only with a CMYK intent. ISO 19005 applies the rule to the mask group, but
`PdfAChecker` does not examine the content or the `/CS` of soft-mask groups, as veraPDF 1.30 does not, so it reports
nothing for a mask group that breaks it (a strict reading of the standard would flag it; this is a documented limit
of the check). Keep mask groups in `DeviceGray` (it works with any intent) or in the color space of the intent.
PDF/A-2 and PDF/A-3
allow soft masks, and the page needs no transparency group of its own because of the output intent. PDF/A-1 forbids soft
masks: `PdfAChecker` reports a graphics state soft mask and the transparency group of the mask, while `/SMask /None`
(`PdfSoftMaskDefinition.None`) is allowed.

**How do I map the `mask` of SVG?** Use `PdfSoftMaskDefinition.Luminosity(bbox, draw)` for a default (luminance) mask:
PDF weights the color channels of the group color space (DeviceGray: 0.30 red, 0.59 green, 0.11 blue) while SVG uses the
linearRGB weights 0.2125, 0.7154, and 0.0721, so the results differ slightly. Use `PdfSoftMaskDefinition.Alpha(bbox,
draw)` for `mask-type="alpha"`, and `SetGraphicsState(new PdfExtGState { SoftMask = PdfSoftMaskDefinition.None })` or
`RestoreState()` to remove a mask.

A transfer function (`/TR`, which PDF/A forbids) and a mask group that is knockout are not available, and the
bounding box is not computed from what the callback draws: give a box that covers it.

## Marked Content

Marked content labels a part of the content for readers and accessibility tools. `BeginMarkedContent` begins a
sequence with a tag, optionally with an inline property list or a marked-content identifier (MCID), and
`EndMarkedContent` ends the innermost one:

```csharp
using DemaConsulting.PdfKit;
using DemaConsulting.PdfKit.Objects;

var font = PdfStandardFont.Helvetica;
page.BeginContent()
    // A running footer, marked as an artifact (not part of the document's real content)
    .BeginMarkedContent(new PdfName("Artifact"), new PdfDictionary { ["Type"] = new PdfName("Pagination") })
    .BeginText().SetFont(font, 9).MoveText(288, 36).ShowText("Page 1").EndText()
    .EndMarkedContent()
    // A paragraph with marked-content identifier 0, for a structure element of tagged PDF
    .BeginMarkedContent(new PdfName("P"), 0)
    .BeginText().SetFont(font, 12).MoveText(72, 720).ShowText("First paragraph.").EndText()
    .EndMarkedContent()
    .Finish();
```

This writes `/Artifact <</Type /Pagination>> BDC` … `EMC` and `/P <</MCID 0>> BDC` … `EMC`. Sequences nest; one begun
inside a text object must also end inside it, and `Finish` refuses a sequence left open. An inline property list may
hold only direct values (no references or streams), and an MCID must not be negative and should be unique on the page.
For tagged PDF, do not number the sequences yourself: `Tag` and `Artifact` write them, and the structure builder
builds the structure tree that refers to the identifiers (see *Writing Tagged PDF*). When reading,
the extractors report the marked content around each letter and image (`MarkedContent`, `MarkedContentTags`, and
`Mcid`; see *Extracting Text*).

## Writing Tagged PDF

A tagged PDF describes its logical content (headings, paragraphs, lists, tables, figures, links) as a structure tree
whose elements refer to the marked content of the pages, so that assistive technology and text extractors read the
document in its logical order, without headers and footers. PdfKit writes the structure tree and everything that makes
it valid, but it does **not** lay anything out or infer structure: your application decides what each piece of content
is, which element it belongs to, where a table continues on the next page, and which repeated rows are artifacts. This
division is what lets a compiler with its own layout engine (such as a markdown to PDF compiler) produce a document that
the reading side of PdfKit, and tools built on it, read back exactly as it was described.

The work is done by `PdfDocument.StructureBuilder`, which creates the structure tree root when the first element is
begun, and by two members of the content builder: `Tag(element)` tags the drawing in a `using` block as content of an
element, and `Artifact(...)` marks drawing as an artifact:

```csharp
using DemaConsulting.PdfKit;

using var document = PdfDocument.Create();
var structure = document.StructureBuilder;
document.Language = "en-US";
var page = document.AddPage(PdfPageSize.A4);
var content = page.BeginContent();

using (var root = structure.BeginElement(PdfStandardStructureType.Document))
{
    using var heading = root.BeginChild(PdfStandardStructureType.H1);
    using var paragraph = root.BeginChild(PdfStandardStructureType.P);

    // A running header is an artifact: it is not part of the document's content
    using (content.Artifact(PdfArtifactType.Pagination, PdfArtifactSubtype.Header))
    {
        content.BeginText().SetFont(PdfStandardFont.Helvetica, 9).MoveText(72, 810).ShowText("Annual Report").EndText();
    }

    using (content.Tag(heading))
    {
        content.BeginText().SetFont(PdfStandardFont.HelveticaBold, 18).MoveText(72, 760).ShowText("Results").EndText();
    }

    using (content.Tag(paragraph))
    {
        content.BeginText().SetFont(PdfStandardFont.Helvetica, 12).MoveText(72, 730).ShowText("Sales grew.").EndText();
    }
}

content.Finish();
document.Save("report.pdf");
```

The examples in this section draw with the standard fonts to stay short. A document that has to conform to PDF/UA must
draw with embedded fonts instead (`PdfEmbeddedFont`; see *PDF/UA Helpers*).

Elements are created with `BeginElement(type, parent)` on the builder, or `BeginChild(type)` on an element, and are
added to the document at once, as the next kid of their parent (or of the structure tree root when there is no parent).
An element stays *open* until `End()` (or `Dispose()`, which the `using` statements do), so you can keep a parent open
while its children are written on several pages. Ending an element with an open child, and saving a document with an
element still open, throw `InvalidOperationException`: the order of the calls is the logical reading order, and an
unfinished tree would be wrong.

### Element Types and Properties

`PdfStandardStructureType` has the standard types of PDF 1.7: `Document`, `Part`, `Art`, `Sect`, `Div`, `BlockQuote`,
`Caption`, `TOC`, `TOCI`, `Index`, `NonStruct`, `Private`, `P`, `H`, `H1` to `H6`, `L`, `LI`, `Lbl`, `LBody`, `Table`,
`TR`, `TH`, `TD`, `THead`, `TBody`, `TFoot`, `Span`, `Quote`, `Note`, `Reference`, `BibEntry`, `Code`, `Link`, `Annot`,
`Ruby`, `RB`, `RT`, `RP`, `Warichu`, `WT`, `WP`, `Figure`, `Formula`, and `Form`. A type of your own is begun with
`BeginElement("Callout", PdfStandardStructureType.Div, parent)`: the element is written with its own name, the role map
(`/RoleMap`) maps the name to `Div`, and a reader that knows only the standard types treats it as a `Div`. Mapping a
name to two different standard types, or using a standard name as a custom type, is refused. PDF 2.0 structure
namespaces are not written.

Each element has properties that are written as you set them (also after `End()`, until the document is saved): `Title`
(`/T`), `Language` (`/Lang`), `AlternateDescription` (`/Alt`, which stands in for content that has no text, such as a
figure), `ActualText` (`/ActualText`), `Expansion` (`/E`), and `Id` (`/ID`, unique in the document, listed in the ID
tree that saving writes). Attributes are set with `SetAttribute(owner, key, value)` or the typed helpers:

```csharp
// A table whose header cells have identifiers and scopes, and a cell that spans two columns
var header = row.BeginChild(PdfStandardStructureType.TH);
header.Id = "h-name";
header.TableScope = PdfStructureTableScope.Column;

var cell = row.BeginChild(PdfStandardStructureType.TD);
cell.SetCellSpan(rowSpan: 1, colSpan: 2);
cell.SetTableHeaders(["h-name"]);

list.ListNumbering = PdfStructureListNumbering.Decimal;
figure.BoundingBox = new PdfRectangle(72, 600, 172, 680);
figure.Placement = PdfStructurePlacement.Block;
```

`BoundingBox` and `Placement` write layout attributes, `TableScope`, `SetCellSpan`, `SetTableHeaders`, and
`TableSummary` write table attributes, and `ListNumbering` writes a list attribute (all `/A` entries with their
owner, `Layout`, `Table`, and `List`). Attributes you share between elements are defined once as a *class* with
`structure.DefineClass("Wide", new PdfName("Table"), attributes)` and used with `element.AddClass("Wide")`; a class that
is not defined is refused.

### Tagging Content Across Pages

`content.Tag(element)` writes `BDC` with the element's type and the next marked-content identifier (MCID) of the page or
form that the builder draws on, and disposing the returned scope writes `EMC`. PdfKit numbers the identifiers from 0 per
page (and per form), keeps for every identifier the element it belongs to, and registers the content as a kid of the
element, with the page when it is not the element's own. So one element can be tagged on several pages, and a table that
continues on the next page stays one `Table` element, whose rows you add as the pages are drawn:

```csharp
using var table = root.BeginChild(PdfStandardStructureType.Table);

// Page 1: the header row and the first data row
using (var headerRow = table.BeginChild(PdfStandardStructureType.TR))
using (var nameHeader = headerRow.BeginChild(PdfStandardStructureType.TH))
{
    using (first.Tag(nameHeader)) { Text(first, 72, 700, "Name"); }
}

// Page 2: the header row repeated on the continuation page is an artifact, and the next data row goes to the
// same table element, so the table reads as one table without its header twice
using (second.Artifact(PdfArtifactType.Layout)) { Text(second, 72, 760, "Name"); }
using (var row = table.BeginChild(PdfStandardStructureType.TR))
using (var cell = row.BeginChild(PdfStandardStructureType.TD))
{
    using (second.Tag(cell)) { Text(second, 72, 740, "Bob"); }
}
```

Scopes nest and must be disposed in reverse order (`using` does that); a scope begun inside a text object must end
inside it, like any marked-content sequence, and a scope must be disposed before `Finish`. The marked-content tag is the
element's type (a custom type keeps its own name).

### Marking Artifacts

`content.Artifact(type, subtype, boundingBox, attached)` marks the drawing in its scope as an artifact, content that is
not part of the logical document: it writes `/Artifact BMC` without arguments, or `/Artifact <<…>> BDC` with the
properties you give. `PdfArtifactType` is `Pagination`, `Layout`, `Page`, or `Background`; a subtype (`Header`,
`Footer`, or `Watermark`) is allowed for pagination artifacts only; `attached` is a combination of the page edges `Top`,
`Bottom`, `Left`, and `Right`. Readers that rebuild the logical text, such as `PdfLogicalStructure` and the layout
analyzer, leave artifacts out and report them separately (see *Artifacts* under *Reading Tagged Structure*).

### Form XObjects

Drawing inside a form XObject is tagged in the form's own content builder, with the same `Tag(element)`. The identifiers
count from 0 within the form, the element's kid is a marked-content reference that names the form (`/Stm`) and the page
it is painted on (`/Pg`), and the form gets its own `/StructParents` key, all completed when the document is saved. A
form with tagged content must be finished and painted exactly once, directly on a page (not inside another form);
otherwise saving or painting it throws `InvalidOperationException`. Painting such a form needs no tag on the page.

### Links and Annotations

`page.AddLinkAnnotation(rectangle, uri, contents, quadPoints)` adds a link annotation that opens a `Uri`, and
`page.AddLinkAnnotation(rectangle, destination, contents, quadPoints)` one that goes to a `PdfDestinationTarget` (a page
with a view, such as `PdfDestinationTarget.Fit(page)`, or a name, `PdfDestinationTarget.Named(name)`); both return the
reference of the new annotation, which is appended to the page's `/Annots`. Give links a `contents` description (PDF/UA
requires one) and, over wrapped text, the `quadPoints` of its lines. To make the annotation part of the structure, add
it to the `Link` element that holds the link text:

```csharp
using var link = paragraph.BeginChild(PdfStandardStructureType.Link);
var annotation = page.AddLinkAnnotation(new PdfRectangle(72, 560, 140, 574), new Uri("https://example.com/"), "Example site");
using (content.Tag(link)) { Text(content, 72, 562, "Example"); }
link.AddAnnotation(page, annotation);
```

`AddAnnotation` gives the element an object reference kid (`/OBJR`) and the annotation a `/StructParent` key that leads
back to the element through the parent tree; any annotation of a page works, not only links.

A link to a named destination (see *Named Destinations and Links to Them*) is tagged the same way:
`page.AddLinkAnnotation(rectangle, PdfDestinationTarget.Named(name), contents)` returns the annotation reference for
`link.AddAnnotation(page, annotation)`.

### What Saving Writes

Everything above is added to the document as you go; saving completes the bookkeeping, every time the document is saved
and reusing its objects: the parent tree (a balanced number tree) and `/ParentTreeNextKey`, `/StructParents` on the
pages and tagged forms, the ID tree, the role map and class map, `/MarkInfo` with `/Marked true`, the catalog's `/Lang`
(set with `document.Language`), `/ViewerPreferences` with `/DisplayDocTitle true` (read it with
`document.ViewerPreferences.DisplayDocTitle`; switch it off with
`structure.DisplayDocumentTitle = false`), and `/Tabs /S` on the pages that have tagged content or annotations (switch
it off with `structure.TabOrderFollowsStructure = false`). The PDF version is raised to 1.4 when it is lower, because
tagged PDF needs PDF 1.4; a created document is 1.7 and keeps it. Pages imported from another document do not bring
their structure.

### Adding Tagged Pages to an Existing Document

The builder also works for an opened document, and with `PdfSaveMode.Incremental` the original bytes stay untouched.
When the document already has a structure tree, the builder *appends* to it: new top-level elements become further kids
of the structure tree root, the existing parent tree entries are kept, new keys start after `/ParentTreeNextKey`, and
role map and class map entries are added to the existing maps. It refuses, with `InvalidOperationException`, what it
cannot merge safely: a structure tree root that is not an indirect object or not a dictionary, a parent tree that cannot
be read completely, more tagged content on a page that already has structure, a custom type that the existing role map
maps differently, and identifiers when the document already has an ID tree (name trees are not merged).

### Guarding Against Untagged Content

In a tagged document, content that is neither tagged nor an artifact cannot be read by assistive technology.
`structure.UntaggedContent` chooses what drawing outside any tag or artifact does on a page: `Allow` (the default),
`Report` (recorded in `structure.UntaggedContentIssues`, once per content builder), or `Throw` (an
`InvalidOperationException` before anything is written). Drawing means painting a path, showing text, and drawing an
image or form; a form with tagged content counts as its own tag, and the content builders of forms are not guarded.

### PDF/UA Helpers

`structure.EnablePdfUa("Title")` writes the PDF/UA-1 identification (`pdfuaid:part` 1) and the title (`dc:title`) into
the XMP metadata, keeping what the metadata already holds, sets the title of the document information to match, and
turns the title display preference on. `PdfUaChecker.Check(document)` looks for common structural problems and returns a
list of `PdfUaIssue` (`Kind`, `Message`, and `PageIndex`):

```csharp
using var reopened = PdfDocument.Open("report.pdf");
foreach (var issue in PdfUaChecker.Check(reopened))
{
    Console.WriteLine($"{issue.Kind}: {issue.Message}");
}
```

It reports a document that is not tagged or whose structure is unreliable, text and images that are neither tagged nor
artifacts, text in fonts that are not embedded, text that shows the `.notdef` glyph of an embedded font (a character the
font lacks), figures and formulas without an alternate description or replacement text, table cells outside rows, rows
outside tables, tables whose rows do not span the same number of columns, lists and list items with the wrong kinds of
children, headings that do not start at `H1`, skip a level, or mix `H` with `H1` to `H6`, annotations outside the
structure, annotations (such as links) without a description, pages with annotations that do not follow the structure
in tab order, and a missing language, title, title display preference, or PDF/UA identification. It is a checker, not a
validator: an empty result does not mean that the document conforms (contrast, reading order, and many other
requirements are not checked), so use a validator such as veraPDF for conformance.

#### Conforming to PDF/UA-1

PdfKit writes the bookkeeping PDF/UA-1 (ISO 14289-1) needs: the structure tree, parent tree, marked-content identifiers,
role map, `/MarkInfo`, `/StructParents` and `/StructParent` keys, `/Tabs /S`, `/Lang`, `/DisplayDocTitle`, and the XMP
identification and title, also for incremental updates. Documents built the way this guide describes pass the PDF/UA-1
profile of veraPDF (checked with veraPDF 1.30) provided that your application takes care of what only it can decide:

- **Embed every font.** Draw with `PdfEmbeddedFont`. The 14 standard fonts (`PdfStandardFont`, including Symbol and
  ZapfDingbats) are not embedded and fail the rule that every font program must be in the file.
- **Draw only characters the font has.** A character that the font lacks is drawn as `.notdef`, which PDF/UA forbids.
  Check with `CanEncode`, or set `UnmappableCharacters` to `Throw`, and pick another font for such text.
- **Tag or mark everything.** Every painted path, text, and image is either tagged with `Tag` or marked with `Artifact`
  (`structure.UntaggedContent = PdfUntaggedContentHandling.Throw` finds the places). Mark repeated table header rows,
  running headers and footers, and decoration as artifacts.
- **Describe what has no text.** Give every `Figure` and `Formula` an `AlternateDescription` (or `ActualText`), and
  every link annotation a `contents` description.
- **Structure the content properly.** Start with `H1` and do not skip levels in a descending sequence, do not mix `H`
  with `H1` to `H6`, give lists `LI` items with `Lbl` and `LBody`, give every row of a table the same number of columns
  (counting spans), and give header cells a scope or identifier (`TableScope`, `Id`).
- **Add the link to the structure.** A link annotation goes into a `Link` element with `AddAnnotation`.
- **Use PDF 1.7 structure.** PDF/UA-2 (ISO 14289-2), which needs PDF 2.0 and structure namespaces, is not supported.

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

See *Working with the Raw Object Graph* for the contract of these members, what a typed read model does when you edit
its dictionary directly, and more examples (replacing a stream, editing the catalog, and editing the operations of a
form XObject).

## Working with the Raw Object Graph

Most of what a PDF holds has a typed model: pages, annotations, forms, outlines, fonts, images, structure, and
signatures. The raw object graph is for everything else (the entries PdfKit does not type, such as
`/OutputIntents`, `/OpenAction`, or the security store `/DSS` of a signed file), for tools that
rewrite streams, and for code that needs the file layout (revisions and byte positions). It is ordinary public API, not
an experimental tier: the members below are stable, and this chapter states what the library guarantees and what you
own when you use them. Prefer a typed model when there is one; use the raw layer when there is none.

### What Each Member Is For

- `PdfDocument.Catalog`: read and edit the document catalog, the live dictionary the trailer's `/Root` leads to
- `PdfDocument.Trailer`: inspect `/ID`, `/Encrypt`, `/Info`, and `/Root` of the newest revision; read-mostly (see below)
- `PdfDocument.GetObject(id)`: load an indirect object by number and generation; it is the `IPdfObjectResolver` member
  of the document
- `PdfDocument.Resolve` and `Resolve<T>`: follow a reference you hold to the object it leads to
- `PdfDocument.AddObject(value)`: add a new indirect object (a stream, or a dictionary that several places share) and
  get its reference
- `PdfDocument.SetObject(id, value)`: replace the object with a given number, which is how a stream is replaced, or
  delete it with `PdfNull.Instance`
- `PdfContentOperation.Serialize`: write an edited list of content operations back to bytes, for the streams that
  `PdfPage.SetContent` does not cover
- `PdfSaveOptions.TrackedObjects`: ask a save where specific values were written, so that placeholders of fixed length
  can be patched afterwards
- `PdfSaveResult`: read `Length`, `StartOffset`, `CrossReferenceOffset`, `HasNewRevision`, and `GetPositions` after a
  save
- `PdfDocument.Revisions` (`PdfRevision`): list the original file and each incremental update, with the offset where
  each revision ends
- `PdfByteRange`: a range of bytes in a file, such as a tracked value or a range that a signature covers
- `IPdfObjectResolver`: the parameter of every typed accessor and decoder; implement it over a table of your own
  objects

### What the Library Guarantees

1. **Identity.** A document returns its own cached instance for an object number: `GetObject` returns the same object
   every time. A reference to a free or missing object, or to a stale generation, resolves to `PdfNull.Instance`; a
   reference cycle throws `PdfFormatException`. An encrypted document returns decrypted objects.
2. **Edits in place are saved.** Every change to a `PdfArray` or `PdfDictionary` the document returned is noticed, and
   loading never counts as a change. A full save writes the objects reachable from the catalog and the document
   information; an incremental save writes every changed or added object under its own number. A dictionary stored
   directly inside another object is covered too.
3. **Streams are immutable.** Create one with `PdfStream.Create`, add it with `AddObject`, replace it with `SetObject`.
   A stream stored directly in a dictionary or an array cannot be written: the save throws
   `InvalidOperationException`.
4. **`AddObject` and `SetObject`.** `AddObject` gives the next free object number with generation 0. An object nothing
   refers to is dropped by a full save and written by an incremental save. `SetObject` replaces by number whatever the
   generation, and the page list and the document information are built again on their next access.
5. **Saving never changes the document in memory.** A second incremental save of the same instance writes everything
   that changed since the file was opened.
6. **The trailer.** A save persists `/Root`, `/Info`, and the permanent part of `/ID`, and builds `/Size`, `/Prev`, and
   the other structural entries itself, so other trailer keys and edits to the structural ones are not written back.
   Change the document through `Catalog`, `Info`, and `SetObject`.
7. **Reserved values.** A value in `PdfSaveOptions.TrackedObjects` (compared by reference) has the byte ranges it was
   written at in `PdfSaveResult.GetPositions`, as positions in the output.

### What You Own

1. **Validity.** PdfKit does not check that what you write is valid ISO 32000, beyond refusing a null argument and the
   save of a stream stored directly. An edited dictionary that a viewer cannot read is your defect.
2. **Typed read models.** A model such as `PdfForm`, `PdfPageLabels`, `PdfOptionalContent`, or `PdfDocumentInfo`, and
   the annotations, outline items, and structure elements you read, is a snapshot: a direct edit of its `Dictionary` is
   saved, but the model does not refresh. The form, page labels, and optional content are read once per document
   instance, so save and open the result to read them again; read the annotations or the outline items again after an
   edit. The page list and the document information are the exceptions that `SetObject` refreshes.
3. **Builders own their area.** The document-feature builders (outline, named destinations, embedded files, structure)
   complete implicitly before a save. Once you used one, do not edit the catalog entries it owns (`/Outlines`, `/Names`,
   `/StructTreeRoot`, `/PageLabels`, `/Metadata`, and `/AF`) by hand: the result is undefined.
4. **One document owns its graph.** Do not put an object of document A into document B; the object model keeps no back
   pointers. To copy pages between documents use `ImportPages` or `AppendDocument`, which copy everything a page uses.
5. **Threads.** A document and the objects it returns are not thread-safe, and every member throws
   `ObjectDisposedException` after `Dispose`.
6. **Signed files.** Editing an object of a signed revision, then saving, invalidates the signature unless the
   certification level allows the change; `PdfSignatureVerifier` reports it. Use an incremental save to keep the signed
   bytes.
7. **Encryption.** An encrypted document is saved in full only as a decrypted copy (`RemoveEncryption`) or protected
   anew (`Encryption`), never as an incremental update.

### Replacing a Stream

Stream data is immutable, so a change is a replacement under the same object number. Here an image is recompressed: the
new JPEG data keeps the size and color space of the old image, so every page that draws it is unchanged:

```csharp
using DemaConsulting.PdfKit;
using DemaConsulting.PdfKit.Objects;

using var document = PdfDocument.Open("scan.pdf");
var images = document.Pages[0].Resources.Get<PdfDictionary>("XObject", document);
if (images?.Get("Im1") is PdfReference reference && document.Resolve(reference) is PdfStream old)
{
    // Keep what describes the image, and name the new encoding
    var dictionary = new PdfDictionary
    {
        ["Type"] = new PdfName("XObject"),
        ["Subtype"] = new PdfName("Image"),
        ["Filter"] = new PdfName("DCTDecode"),
    };
    foreach (var key in new[] { "Width", "Height", "ColorSpace", "BitsPerComponent" })
    {
        if (old.Dictionary.Get(key) is { } value)
        {
            dictionary[key] = value;
        }
    }

    document.SetObject(reference.Id, new PdfStream(dictionary, File.ReadAllBytes("im1-q60.jpg")));
}

document.Save("scan-small.pdf"); // a full save leaves the old stream out
```

For data that PdfKit can encode, `PdfStream.Create(data, [PdfName.Of("FlateDecode")], dictionary)` compresses it. Delete
an object with `document.SetObject(id, PdfNull.Instance)`.

### Editing the Catalog

`Catalog` is the live dictionary: change it in place, and use `Get<T>` with the document to follow references. This sets
the default appearance of the form fields and asks viewers to rebuild their appearances, as an incremental update that
leaves the original bytes (and any signature) intact:

```csharp
using DemaConsulting.PdfKit;
using DemaConsulting.PdfKit.Objects;

using var document = PdfDocument.Open("form.pdf");
var acroForm = document.Catalog.Get<PdfDictionary>("AcroForm", document);
if (acroForm is not null)
{
    acroForm["NeedAppearances"] = PdfBoolean.True;
    acroForm["DA"] = PdfString.FromText("/Helv 0 Tf 0 g");
}

document.Save("form-updated.pdf", new PdfSaveOptions { Mode = PdfSaveMode.Incremental });
```

`document.Form` still shows the settings read when it was first used: save and open the result to read the form again.

### Adding an Object

`AddObject` is for objects that must be indirect: streams, and values that several places share. Store the reference
where the document will find it; an object nothing refers to is not written by a full save. This adds the
certificates of a signed document to the security store `/DSS` (long-term validation data) as an incremental update,
which a certified document usually permits as a change to the document security:

```csharp
using System.Security.Cryptography.X509Certificates;
using DemaConsulting.PdfKit;
using DemaConsulting.PdfKit.Objects;

using var document = PdfDocument.Open("report-signed.pdf");
var certs = new PdfArray();
foreach (var certificate in certificates) // the X509Certificate2 values of the chain
{
    certs.Add(document.AddObject(PdfStream.Create(certificate.RawData)));
}

document.Catalog["DSS"] = new PdfDictionary { ["Certs"] = certs };
document.Save("report-signed-ltv.pdf", new PdfSaveOptions { Mode = PdfSaveMode.Incremental });
```

### Editing Content Operations in a Stream

`PdfPage.GetContentOperations`, `SetContent`, and `AppendContent` cover the content of a page. A form XObject, a tiling
pattern, or a Type 3 glyph procedure is a stream of its own: parse it with `PdfContentParser.Parse`, edit the list,
write it with `PdfContentOperation.Serialize`, and store the new stream with `SetObject`. The resources the operations
name must still exist in the owner of the stream. Here the text of a form is removed and the rest is kept:

```csharp
using DemaConsulting.PdfKit;
using DemaConsulting.PdfKit.Objects;

using var document = PdfDocument.Open("stamped.pdf");
var forms = document.Pages[0].Resources.Get<PdfDictionary>("XObject", document);
if (forms?.Get("Fm1") is PdfReference reference && document.Resolve(reference) is PdfStream form)
{
    var operations = PdfContentParser.Parse(form, document);
    var edited = operations.Where(operation => operation.Operator is not ("Tj" or "TJ" or "'" or "\"")).ToList();

    // The new stream keeps the dictionary (/BBox, /Matrix, /Resources); /Filter and /Length are set by Create
    document.SetObject(
        reference.Id,
        PdfStream.Create(PdfContentOperation.Serialize(edited), [PdfName.Of("FlateDecode")], form.Dictionary));
}

document.Save("stamped-clean.pdf");
```

### Your Own Resolver

Every typed accessor and decoder takes an `IPdfObjectResolver`, so code that builds objects itself can decode them
without a document: implement the two members over a table. `GetObject` returns `PdfNull.Instance` for an identity it
does not know, and `Resolve` follows references until a non-reference object and throws `PdfFormatException` for a loop:

```csharp
using DemaConsulting.PdfKit;
using DemaConsulting.PdfKit.Objects;

sealed class TableResolver : IPdfObjectResolver
{
    private readonly Dictionary<PdfObjectId, PdfObject> _objects = [];

    public PdfReference Add(int number, PdfObject value)
    {
        var id = new PdfObjectId(number, 0);
        _objects[id] = value;
        return new PdfReference(id);
    }

    public PdfObject GetObject(PdfObjectId id) => _objects.GetValueOrDefault(id) ?? PdfNull.Instance;

    public PdfObject Resolve(PdfObject? value)
    {
        for (var steps = 0; steps <= _objects.Count; steps++)
        {
            if (value is not PdfReference reference)
            {
                return value ?? PdfNull.Instance;
            }

            value = GetObject(reference.Id);
        }

        throw new PdfFormatException("Reference cycle.");
    }
}

var resolver = new TableResolver();
var filter = resolver.Add(1, new PdfName("ASCIIHexDecode"));
var stream = new PdfStream(new PdfDictionary { ["Filter"] = filter }, "48 65 6C 6C 6F>"u8.ToArray());
Console.WriteLine(System.Text.Encoding.ASCII.GetString(stream.GetDecodedData(resolver))); // Hello
```

### Full and Incremental Saves of Raw Edits

A full save writes the objects reachable from the catalog and the document information, renumbered, so a replaced or
unreferenced object disappears. An incremental update keeps the original bytes and appends every changed or added object
under its own number (see *Incremental Updates*); use it when the original bytes must stay, for example to keep a
signature valid. `PdfSaveResult` reports `Length`, `StartOffset` (the original length for an update),
`CrossReferenceOffset`, and `HasNewRevision`; its `GetPositions` gives the byte ranges of tracked values, delimiters
included.

Use `TrackedObjects` for a value PdfKit does not place for you, such as a stamped fingerprint (see *Incremental
Updates*). Do not use it to sign: `PdfDocumentSigner` in the `DemaConsulting.PdfKit.Signing` package reserves the
`/Contents` and `/ByteRange` of the signature with the same mechanism and handles the CMS, the field, and the
certification rules.

### The Document as It Was Signed

Every revision records where it ends (`PdfRevision.EndOffset`), so the bytes up to that offset are the document as it
was at the end of that revision. A signature reports the revision it covers (`PdfSignatureInfo.CoveredRevisionIndex`),
and the revision at that index is the document as the signer saw it: the record that a regulated workflow keeps linked
to the signature (for example under 21 CFR 11.70, which requires a signature to be linked to its electronic record). The
slice is a valid PDF file of its own:

```csharp
using DemaConsulting.PdfKit;
using DemaConsulting.PdfKit.Signing;

var file = File.ReadAllBytes("record-signed.pdf");
var verification = PdfSignatureVerifier.Verify(file);
using var document = PdfDocument.Open(file);

foreach (var signature in verification.Signatures)
{
    if (signature.CoveredRevisionIndex is not { } index || document.Revisions[index].EndOffset < 0)
    {
        continue; // the revision has no end marker, so it cannot be cut out
    }

    // What the signer saw: the bytes up to the end of the covered revision
    var asSigned = file.AsMemory(0, (int)document.Revisions[index].EndOffset);
    File.WriteAllBytes($"{signature.FieldName}-as-signed.pdf", asSigned.ToArray());

    // The bytes the signature digest covers are the two byte ranges of the signature
    var covered = signature.ByteRange.Select(range => file.AsMemory((int)range.Offset, (int)range.Length));
}
```

A repaired document and a created document have no revisions, and the offsets count from the first byte of the file
data, including any bytes before the `%PDF-` header.

## Merging Documents

`AppendDocument` copies every page of another document to the end of this one, and `ImportPages` copies chosen pages, at
the end or at the position of `PdfImportOptions.InsertIndex`. Each page is copied with everything it uses (content,
resources, fonts, images, and annotations), renumbered into this document:

```csharp
using DemaConsulting.PdfKit;

using var merged = PdfDocument.Create();
using (var cover = PdfDocument.Open("cover.pdf"))
using (var report = PdfDocument.Open("report.pdf"))
{
    merged.AppendDocument(report);           // every page of the report
    merged.ImportPages(cover, [0], new PdfImportOptions { InsertIndex = 0 });   // the first page of the cover, inserted first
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
- **Features of the pages come with them.** Unless you say otherwise (see *Importing Features With Pages* below), the
  bookmarks that lead to the copied pages, the form fields of their widgets, and the tag structure of their content
  are carried to this document. The source's page tree and article threads are not copied, and the page entries that
  refer to them are dropped.
- **The source is not changed.** It is only read, and it may be disposed after the import. An encrypted source is
  allowed; the copies are not encrypted, and their streams name no crypt filter, so the saved document is valid for
  every PDF reader.

A source index outside the source's pages throws `ArgumentOutOfRangeException` before anything is copied, and a page
may be listed more than once. Importing from the document itself throws `ArgumentException`: use `MovePage` instead.

### Importing Features With Pages

`ImportPages` and `AppendDocument` take an optional `PdfImportOptions` that chooses which document-level features
travel with the pages. The defaults import outlines, form fields, and structure, and leave the target's own document
information alone:

| Option | Default | Effect |
| --- | --- | --- |
| `ImportOutlines` | `true` | Carries the bookmarks that lead to imported pages. |
| `OutlineTitle` | `null` | Groups the imported bookmarks under one new bookmark with this title. |
| `ImportFormFields` | `true` | Carries the form fields whose widgets are on imported pages. |
| `ImportStructure` | `true` | Carries the tag structure of the imported pages' content. |
| `StructureWrapper` | `null` | Groups the imported structure under one new element of this standard type. |
| `CopyDocumentInfo` | `false` | Gives a target without document information the source's. |

```csharp
using DemaConsulting.PdfKit;

using var merged = PdfDocument.Create();
using var report = PdfDocument.Open("report.pdf");

// Pages 2 and 3 with their bookmarks, form fields, and tags; the bookmarks are grouped under "Report"
merged.ImportPages(report, [1, 2], new PdfImportOptions
{
    OutlineTitle = "Report",
    StructureWrapper = PdfStandardStructureType.Part,
    CopyDocumentInfo = true,
});

// The whole document as plain pages: no bookmarks, form fields, or tags
merged.AppendDocument(report, new PdfImportOptions { ImportOutlines = false, ImportFormFields = false, ImportStructure = false });
```

The features follow these rules:

- **Bookmarks.** A bookmark whose destination (a destination, a GoTo action, or a named destination of the source)
  is an imported page is kept, with a destination written for the copy of the page. A bookmark that leads to a page
  that was not imported is dropped, unless it has kept descendants: then it stays as a plain bookmark without a
  destination, so that the kept ones keep their place. A bookmark with no page destination of its own (for example a
  web link) is kept as it is. The imported bookmarks are appended after the target's own, and the links, counts, and
  closed state are kept right. Outlines nested deeper than 64 levels are cut at that depth.
- **Form fields.** A field comes with its parent fields and only the kids whose widgets were imported. When the
  target's form already has a top-level field of the same name, the imported field gets the suffix `_2`, `_3`, and so
  on, so that no two fields share a name. Fields that the source shares between separate imports are different
  fields in the target. The default resources of the source's form are merged into the target's (an entry the
  target already has wins), a field without its own default appearance or text alignment takes the source form's when it
  differs from the target's, and a source that asks readers to regenerate appearances makes the target ask too. With
  `ImportFormFields` off, the widgets stay on their pages but belong to no field.
- **Signature fields are imported empty.** A signature covers the exact bytes of the file it was made in, so it
  cannot survive a merge: the field stays on the page, without its signature value and appearance, so that the
  target never claims a signature it does not have. The import does not carry the calculation order of the form,
  JavaScript that names other fields, or XFA data.
- **Tag structure.** The structure elements that refer to the content or annotations of imported pages are copied,
  in the source's logical order (not the order of the import), as kids of the target's structure tree root, or of one
  new element of the `StructureWrapper` type. The tree is created, and the document marked as tagged, when the target
  has none. Subtrees that refer only to pages that were not imported, and elements left empty by that, are left out.
  The pages and annotations get new parent tree keys, and the language of the source is copied when the target has
  none. The role maps are merged: an entry the target lacks is added, and when the target maps a custom type
  differently, the imported element gets the standard type the source maps it to (the target wins). A class whose
  name the target already defines is renamed with a suffix (`Name_2`). Element identifiers (`/ID`) and element
  references (`/Ref`) are not carried, and neither is marked content inside form XObjects.
- **Document information.** With `CopyDocumentInfo`, a target that has none of the title, author, subject, and
  keywords takes the source's title, author, subject, keywords, creator, creation date, and (when it has none) XMP
  metadata, but never the producer or modification date. The first source imported into a new document supplies
  them, and later sources do not change them.

Limits to know:

- A page that is imported more than once has its own widgets in every copy, so its form fields are imported for
  each copy (renamed as described above). Bookmarks lead to the first copy, and only it is tagged.
- Named destinations and the link annotations of other pages are not adjusted: a link to a page that was not
  imported is removed, as described above, but a named destination is kept as it is.
- A target whose existing structure tree cannot be appended to (for example a tree root that is not an indirect
  object) makes an import with structure throw `InvalidOperationException`: import with `ImportStructure = false`
  instead. Null options throw `ArgumentNullException`.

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
  document is then refused (unless `Encryption` is set). The copy has no encryption at all: streams that named a crypt
  filter are written without it.
- `Encryption`: a `PdfEncryptionOptions` that encrypts the written file with the Standard security handler; `null` (no
  encryption) by default (see *Encrypting Documents*). A stored crypt filter is never written; the only crypt filter a
  saved file names is the `/Identity` filter of metadata that `EncryptMetadata = false` leaves in the clear.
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

The `Stream` format needs PDF 1.5, so the header version is raised for it; encryption raises it too, to the minimum
version of the scheme (1.1 for `LegacyRc4Key40`, 1.4 for `LegacyRc4Key128`, 1.6 for `Aes128`, and 2.0 for `Aes256`).
Invalid combinations of options throw `ArgumentException` before anything is written: object streams with a `Table`, or
`CrossReferenceFormat`, `UseObjectStreams`, `RemoveEncryption`, or `Encryption` changed for an incremental save, and
`RemoveEncryption` together with `Encryption`. An encrypted document is saved in full only as a decrypted copy
(`RemoveEncryption`) or protected anew (`Encryption`); otherwise the save throws `PdfUnsupportedFeatureException`.
A save never writes a linearized ("fast web view") file; see *Linearization*.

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
  document (`IsRepaired`, which can also become `true` while objects load) throw `InvalidOperationException`: save them
  in full. An encrypted document throws `PdfUnsupportedFeatureException`, because an update would have to encrypt its
  new objects, which is not supported; save in full with `Encryption` instead. A file that already uses the largest
  object number (`int.MaxValue`, 2,147,483,647) leaves no number for new objects: `AddObject` and an update that would
  need an object number or a `/Size` past it throw `InvalidOperationException`; save such a document in full, which
  renumbers the objects.
- **No changes, no update.** When nothing changed, the output is the original file unchanged and
  `HasNewRevision` is `false`. Changes to the trailer alone, without a changed object, are not written.
- **One update per opened document.** Saving does not turn the document in memory into the saved file. A second
  incremental save of the same instance writes another update of the original file, holding every change since it was
  opened. To add update after update, open the saved output and edit that.
- **Objects stay in place.** Removed pages and replaced objects remain in the earlier revisions of the file.
- **Linearization is lost.** The library never writes a linearized ("fast web view") file. An update appended to a
  linearized file adds a third cross-reference section and changes the file length, so the result is no longer a valid
  linearization, and a full save writes a file that is not linearized at all (see *Linearization*).

`PdfSaveResult` reports what was written, for any save. Its offsets count from the first byte the save wrote, so for
an incremental update to an empty stream or a file they are positions in the complete updated file:

- `Length`: the bytes written, including the original bytes of an update.
- `StartOffset`: the first new byte, which is the original file length for an update and 0 for a full save.
- `CrossReferenceOffset`: the new cross-reference section, or 0 when no revision was written.
- `GetPositions(value)`: the byte ranges at which a value listed in `PdfSaveOptions.TrackedObjects` was written.

Tracked positions let a caller reserve a placeholder of fixed length, save, and then overwrite it with a value of the
same length without breaking the file. Digital signatures work this way (see *Digital Signatures*). Track distinct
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

## Digital Signatures

The `DemaConsulting.PdfKit.Signing` package signs documents and verifies their signatures. Install it next to the Core
package (see *Installation*); its types are in the `DemaConsulting.PdfKit.Signing` namespace. A signature is added in a
new incremental update (see *Incremental Updates*): the bytes of the document are copied unchanged, and the update adds
the signature field, its signature dictionary, and the signature itself. Because earlier bytes never change, several
signers can sign one after another, each in a revision of its own, and every earlier signature stays valid.

### Signing with a Certificate

`PdfCertificateSigner` signs with an `X509Certificate2` that has a private key, such as one loaded from a PKCS #12
file or taken from a certificate store. RSA keys of at least 2048 bits (PKCS #1 v1.5 by default, or PSS) and ECDSA keys
on the P-256, P-384, or P-521 curves are supported. `PdfDocumentSigner.SignAsync` writes the signed file to a stream:

```csharp
using System.Security.Cryptography.X509Certificates;
using DemaConsulting.PdfKit;
using DemaConsulting.PdfKit.Signing;

using var certificate = X509CertificateLoader.LoadPkcs12FromFile("signer.pfx", password);
var signer = new PdfCertificateSigner(certificate);

using var document = PdfDocument.Open("report.pdf");
using var output = File.Create("report-signed.pdf");
var result = await PdfDocumentSigner.SignAsync(document, output, signer, new PdfSignatureOptions
{
    Reason = "Approved",
    Location = "Ottawa",
});
Console.WriteLine($"{result.FieldName} signed at {result.SigningTime:u}, {result.SignatureSize} bytes");
```

Give the intermediate certificates as the `chain` argument so that a verifier can build the path to its trust root;
they are embedded in the signature. `new PdfCertificateSigner(certificate, chain, PdfSignatureAlgorithm.RsaPss)` chooses
PSS padding for an RSA key, and the constructor that takes a separate `AsymmetricAlgorithm` private key signs with a key
held apart from the certificate. A second overload, `SignAsync(pdf, signer, options)`, takes the bytes of a document
and returns the bytes of the signed file.

The document passed in is never changed: the signer copies it first (pending edits of an opened document become an
update of their own, before the signature's), then signs the copy. A document created in memory is saved in full and
signed as revision 1. Encrypted documents cannot be signed, because signing appends an incremental update, which is not
supported for encrypted documents; they throw `PdfUnsupportedFeatureException`. A repaired document throws
`InvalidOperationException`, because its byte offsets are not reliable: save it in full, open the saved file, and sign
that.

### Signature Options

`PdfSignatureOptions` holds the choices of a signature; every one has a default:

- `FieldName`: the name of a new signature field (`Signature1`, `Signature2`, and so on by default), or the full name
  of an existing empty signature field to sign.
- `SubFilter`: `PdfSubFilter.CadesDetached` (the default, `/ETSI.CAdES.detached`, PAdES baseline B-B) or
  `Pkcs7Detached` (`/adbe.pkcs7.detached`, for older readers). A PAdES signature binds the signer certificate with a
  signing-certificate-v2 attribute and carries its signing time only in the signature dictionary's `/M`.
- `DigestAlgorithm`: `Sha256` (the default), `Sha384`, or `Sha512`.
- `SignerName`, `Reason`, `Location`, and `ContactInfo`: written as `/Name`, `/Reason`, `/Location`, and
  `/ContactInfo`. The name defaults to the common name of the certificate. For a 21 CFR Part 11 signature manifestation,
  put the meaning of the signature, such as "Approved", in `Reason`.
- `SigningTime`: the time written as `/M` and shown in the appearance; the current time by default. It is the claim of
  the signer; a timestamp proves the time.
- `PageIndex` and `Appearance`: where and how a visible signature is shown (see *Visible Signatures*).
- `Certification` and `FieldLock`: what later changes the signature permits (see *Certification and Field Locks*).
- `TimestampClient`: a time-stamping authority for a signature timestamp (see *Timestamps*).
- `ContentsSize`: the bytes reserved for the signature (see *Reserved Space*).
- `AllowNewSignatureFieldsUnderFormFillCertification` (`false`): allows creating a new signature field in a document
  certified with `FormFilling`; see *Certification and Field Locks*.

### Visible Signatures

Without `Appearance`, the signature is invisible: its widget has an empty rectangle. Set `Appearance` with a
`Rectangle` in default user space to show the signature on the page `PageIndex` (0 by default):

```csharp
var options = new PdfSignatureOptions
{
    Reason = "Approved",
    PageIndex = document.Pages.Count - 1,
    Appearance = new PdfSignatureAppearance { Rectangle = new PdfRectangle(72, 72, 300, 132) },
};
```

The default appearance draws a border and the lines "Signed by:", "Date:", "Meaning:" (the reason), and "Location:"
when they are given, in Helvetica at the largest size up to 12 points that fits. `Font` and `FontSize` change the font,
for example to an embedded font for names outside the Latin character set; text that the font cannot encode, or that
does not fit, throws `PdfSigningException`. `ShowBorder = false` drops the border. For a custom appearance, set `Draw`:
it receives a `PdfContentBuilder` for a form XObject of the rectangle's size and a `PdfSignatureAppearanceContext` with
the `Width`, `Height`, `SignerName`, `SigningTime`, `Reason`, `Location`, and `Certificate`:

```csharp
Appearance = new PdfSignatureAppearance
{
    Rectangle = new PdfRectangle(72, 72, 300, 132),
    Draw = (content, context) => content
        .SetFillColor(PdfColor.FromRgb(0, 0, 0.5))
        .BeginText()
        .SetFont(PdfStandardFont.HelveticaBold, 10)
        .MoveText(6, context.Height - 16)
        .ShowText($"{context.SignerName}: {context.Reason}")
        .EndText(),
},
```

To sign an empty signature field that is already in the document, name it in `FieldName`. Its widget and rectangle are
used as they are, so leave `Appearance.Rectangle` unset; an appearance without a rectangle draws the default or custom
content in the field's own rectangle. A field that is already signed, or that is not a signature field, throws
`PdfSigningException`.

#### Preparing Fields for Later Signers

`PdfDocumentSigner.AddEmptySignatureField(document, fieldName, pageIndex, rectangle, fieldLock)` adds an empty
signature field to a document, so that a later signer can sign it by naming it in `FieldName`. It edits the document in
memory and signs nothing: save the document as usual, or pass it to `SignAsync`, which saves the new fields as their own
revision before the signature. `fieldName` must be new and must not contain a period; `pageIndex` is 0 by default;
`rectangle` is the area of the field's widget in page space (at least one point wide and high), or `null` (the default)
for an invisible field; `fieldLock` optionally records a field lock that whoever signs the field applies. The field has
no value and no appearance, so viewers show it as a place to sign; the appearance is drawn when it is signed, in the
field's own rectangle. The method throws `PdfSigningException` when the name is in use or the document is already
certified at a level that does not permit new fields, `PdfUnsupportedFeatureException` for an encrypted document, and
`ArgumentException` for an invalid name, rectangle, or lock.

Create every field the later signers need before the certifying signature, because creating a field after a
`FormFilling` certification is a disallowed change (see *Certification and Field Locks*):

```csharp
using var document = PdfDocument.Open("attestation.pdf");

// Prepare a visible field for the reviewer and an invisible one for the approver, before certifying
PdfDocumentSigner.AddEmptySignatureField(document, "Reviewer", pageIndex: 0, rectangle: new PdfRectangle(72, 72, 272, 132));
PdfDocumentSigner.AddEmptySignatureField(document, "Approver");

// The author certifies, permitting form filling and signing the prepared fields; the new fields are saved first,
// as their own revision, and are part of what the certification covers
using (var output = File.Create("certified.pdf"))
{
    await PdfDocumentSigner.SignAsync(document, output, authorSigner, new PdfSignatureOptions
    {
        FieldName = "Author",
        Certification = PdfCertificationLevel.FormFilling,
        Reason = "Authored",
    });
}

// Later, the reviewer signs the prepared field in the certified file
var certified = await File.ReadAllBytesAsync("certified.pdf");
var reviewed = await PdfDocumentSigner.SignAsync(certified, reviewerSigner, new PdfSignatureOptions
{
    FieldName = "Reviewer",
    Reason = "Reviewed",
    Appearance = new PdfSignatureAppearance(),
});
```

Both signatures verify intact with the strict default of `PdfSignatureVerifier`: the certification reports the
reviewer's signature as a permitted later change, and no signature field was created after it.

### Certification and Field Locks

The first signature of a document can certify it with `Certification` (a DocMDP signature), which states what later
changes keep the certification valid:

- `PdfCertificationLevel.NoChanges` (`/P 1`): no later changes at all, not even further signatures. A later signature
  throws `PdfSigningException`.
- `FormFilling` (`/P 2`): filling in form fields, signing existing signature fields, and document timestamps. Use this
  level for a multi-step approval workflow in which later signers add their approvals, and create (pre-create) every
  signature field those signers will use before certifying (see *Preparing Fields for Later Signers*): like Acrobat and
  pyHanko, the verifier treats creating a new signature field (a new widget annotation) after a `/P 2` certification as
  a disallowed change, so the certification is then not intact. For the same reason `PdfDocumentSigner` refuses to
  create a new signature field in such a document (`PdfSigningException`, before your signer is called); signing an
  existing empty field is allowed. Set `PdfSignatureOptions.AllowNewSignatureFieldsUnderFormFillCertification` to create
  the field anyway, and `PdfVerificationOptions.AllowNewSignatureFieldsUnderFormFillCertification` to accept such
  documents when verifying. Level 3 permits new fields because it permits annotations.
- `FormFillingAndAnnotations` (`/P 3`): as `FormFilling`, plus adding, changing, and deleting annotations.

Certification is refused with `PdfSigningException` when the document already has a signature. `FieldLock`
(`PdfFieldLock`, a FieldMDP lock) locks form fields once the signature is made: `Action` is `All`, `Include` (the
`Fields` named), or `Exclude` (all but the `Fields` named). An existing signature field that carries its own `/Lock`
always applies it when signed: the form author's lock cannot be replaced, so a `FieldLock` that differs from it is
refused with `PdfSigningException` before your signer is called (the same lock, or none, is accepted).

### Timestamps

A signature timestamp proves that the signature existed at a given time (PAdES baseline B-T). Set `TimestampClient` to
an `IPdfTimestampClient`; `PdfHttpTimestampClient` asks an RFC 3161 time-stamping authority over HTTP with the
`HttpClient` you supply:

```csharp
using var http = new HttpClient();
var options = new PdfSignatureOptions
{
    Reason = "Approved",
    TimestampClient = new PdfHttpTimestampClient(new Uri("https://timestamp.example.com/tsa"), http),
};
```

The token is checked before it is embedded: it must decode, cover the signature value, and verify. Its time is reported
as `PdfSigningResult.TimestampTime`. `PdfHttpTimestampClient` limits the response to `MaxResponseSize` (1 MiB by
default; a larger response is refused while it is read, never buffered whole) and can ask for a `PolicyOid`;
`EstimatedTokenSize` (8,192 bytes by default) is the room reserved for the token.

A document timestamp (`/DocTimeStamp`, `/ETSI.RFC3161`) timestamps the whole document as it is, with no signer:
`PdfDocumentSigner.AddDocumentTimestampAsync(document, output, client, options)` adds one in a new revision, with
`PdfDocumentTimestampOptions` for its `FieldName`, `DigestAlgorithm`, and `ContentsSize`. Document timestamps are
invisible.

### External Signers and Key Stores

A key that never leaves its key store, such as an Azure Key Vault key or a hardware token, signs through an
`IPdfSigner` of the application's own. The signer gives its `Certificate`, its `CertificateChain` (without the signer
certificate), and its `SignatureAlgorithm`, and `SignHashAsync` signs a digest of the signed attributes with that
algorithm. It is awaited, so a remote call never blocks a thread. RSA PKCS #1 v1.5 and PSS signatures are returned as
is; an ECDSA signature may be returned in IEEE P1363 form (`r` followed by `s`, as most key stores and .NET return it)
or DER encoded. The value is verified against the certificate's public key before it is used:

```csharp
using System.Security.Cryptography.X509Certificates;
using Azure.Security.KeyVault.Keys.Cryptography;
using DemaConsulting.PdfKit.Signing;
using KeyVaultAlgorithm = Azure.Security.KeyVault.Keys.Cryptography.SignatureAlgorithm;

public sealed class KeyVaultSigner(CryptographyClient client, X509Certificate2 certificate) : IPdfSigner
{
    public X509Certificate2 Certificate => certificate;

    public IReadOnlyList<X509Certificate2> CertificateChain => [];

    public PdfSignatureAlgorithm SignatureAlgorithm => PdfSignatureAlgorithm.RsaPkcs1;

    public async Task<byte[]> SignHashAsync(
        ReadOnlyMemory<byte> hash,
        PdfDigestAlgorithm digestAlgorithm,
        CancellationToken cancellationToken)
    {
        var algorithm = digestAlgorithm switch
        {
            PdfDigestAlgorithm.Sha384 => KeyVaultAlgorithm.RS384,
            PdfDigestAlgorithm.Sha512 => KeyVaultAlgorithm.RS512,
            _ => KeyVaultAlgorithm.RS256,
        };
        var result = await client.SignAsync(algorithm, hash.ToArray(), cancellationToken);
        return result.Signature;
    }
}
```

Exceptions that the signer or the timestamp client throws, other than cancellation, are wrapped in
`PdfSigningException`.

For an EC key in the store, return `PdfSignatureAlgorithm.Ecdsa` from `SignatureAlgorithm` and map the digest to the
`ES256`, `ES384`, or `ES512` algorithm of the store; Key Vault returns the signature in IEEE P1363 form, which is
accepted as it is. `IPdfSigner` is one awaited call: a signature service that answers later (an approval queue, a person
in a browser) is reached by awaiting its answer in `SignHashAsync`. PdfKit has no separate prepare step and complete
step that spans two processes; if you need one, reserve the signature with `PdfSaveOptions.TrackedObjects` as described
in *Working with the Raw Object Graph* and write the CMS yourself.

### Reserved Space

The signature is written into space reserved before the file is saved, as the `/Contents` hexadecimal string. By
default the space is estimated from the certificates, the key size, and the timestamp client's `EstimatedTokenSize`.
When the signature turns out larger than the estimate, the file is built again with the measured size and the signer is
asked once more, so an external signer may be called twice. Set `ContentsSize` (1,024 bytes to 4 MiB) to reserve an
exact amount and sign once; if the signature does not fit, `PdfSigningException` says how many bytes to reserve.

### Multi-Step Approval Workflows

Each signer signs the output of the previous one. For example, an author certifies a report with `FormFilling`, and a
reviewer and an approver add their signatures in later revisions; see *Example 14: Three-Step Approval Workflow*. The
certification must allow the later signatures: `NoChanges` refuses them. Changes other than signatures between the
steps, such as an edited page, are reported by verification as changes the certification does not permit.

### Verifying Signatures

`PdfSignatureVerifier.Verify` checks every signature and document timestamp of a document, given as bytes or a
readable stream, and never throws for a bad signature: problems are reported. It also reads encrypted documents (give
the password in `PdfVerificationOptions.Password` when one is needed), because the signed bytes are read from the file
itself:

```csharp
using DemaConsulting.PdfKit.Signing;

var verification = PdfSignatureVerifier.Verify(File.ReadAllBytes("report-signed.pdf"));
Console.WriteLine($"{verification.Signatures.Count} signatures in {verification.RevisionCount} revisions");
foreach (var signature in verification.Signatures)
{
    Console.WriteLine($"{signature.FieldName} ({signature.Kind}): {signature.Name}, {signature.Reason}");
    Console.WriteLine($"  signed {signature.SigningTime:u} by {signature.SignerCertificate?.Subject}");
    Console.WriteLine($"  intact {signature.IsIntact}, covers revision {signature.CoveredRevisionIndex}");
    foreach (var issue in signature.Issues)
    {
        Console.WriteLine($"  {issue.Kind}: {issue.Message}");
    }
}
```

`PdfSignatureVerification` gives the `Signatures` in the order of their fields (the order they were signed when each
signer used a field of its own that was added after the earlier ones; sort by `CoveredRevisionIndex` for the signing
order), the `RevisionCount`, whether the
document `IsEncrypted`, `IsComplete` (false when a limit or an unreadable form left verification partial, which also
makes `AreAllIntact` false), document-level `Issues`, and `AreAllIntact`. Each `PdfSignatureInfo` reports:

- What was signed: `FieldName`, `Kind` (`Approval`, `Certification`, or `DocumentTimestamp`), `Filter`, `SubFilter`,
  `Name`, `Reason`, `Location`, `ContactInfo`, `SigningTime` (`/M`), and `CmsSigningTime` (the signing-time attribute,
  when present). The descriptive entries are read from the signature dictionary as it was in the revision the
  signature covers, so a later update cannot change what is shown; they are `null` when the dictionary is not part of
  that revision.
- The signer: `SignerCertificate` and the embedded `Certificates`, with their subject, issuer, serial number, and
  validity.
- The checks: `ByteRange` and `IsByteRangeValid` (the range starts at 0, leaves out exactly the `/Contents` string, and
  ends at the end of a revision), `IsDigestValid`, `IsSignatureValid`, `IsSigningCertificateBound` (the
  signing-certificate attribute names the signer certificate; `null` when there is none), `DigestAlgorithmOid`,
  `SignatureAlgorithmOid`, and `Timestamp` (`PdfTimestampInfo`: `Time`, `Authority`, `PolicyOid`, and `IsValid`).
- The revisions: `CoveredRevisionIndex`, `CoversWholeFile`, `LaterRevisions` (`PdfRevisionChanges` for each later
  revision: the `AddedObjects`, `ModifiedObjects`, and `FreedObjectNumbers`, the `AddedSignatureFields`,
  `CreatedSignatureFields`, and
  `ChangedFields`, and the `Level` of the change), and `Modifications`, the highest level of change after the
  signature: `None`, `DocumentSecurity`, `Signatures`, `FormFilling`, `Annotations`, or `Other`.
- The verdict: `CertificationLevel` and `FieldLock` of the signature, `AreChangesPermitted`, `Issues`
  (`PdfSignatureIssue`: `Kind`, `Code`, `Severity`, and `Message`), and `IsIntact`, which is true when the byte range,
  digest, and signature are valid, the signature is bound to the revision it signed, a PAdES signer certificate is
  bound, a timestamp, when present, is valid, and later changes are permitted.

A signature is bound to the revision it signed when its signature dictionary was written in or before that revision and
never rewritten afterwards, the byte range leaves out that dictionary's own `/Contents`, and the field already held the
signature in that revision. A later, unsigned update that copies a genuine signature into a new field with its own
reason, name, or time, points a new field at a genuine signature, or rewrites a signature's reason is therefore
reported with a `SignatureNotCovered` issue and is not intact, whether or not later changes are analyzed. A SHA-1
digest in a signature or a timestamp token is reported with a `WeakAlgorithm` issue.

A signature is reported as a `Certification`, with its `CertificationLevel`, only as it was signed. Three conditions
must hold. The catalog of the revision it signed names it in `/Perms /DocMDP`. Its signature dictionary declares a
DocMDP transform with level 1, 2, or 3. It is the first signature of the document. That level is the one later changes
are judged by. If the document names a signature as its certification without meeting these conditions, the signature
is reported as an `Approval` with an `InvalidCertification` issue, whether or not later changes are analyzed. An
example is permissions that a later, unsigned update added naming an approval signature. With change analysis, such an
update, like any update that removes or redirects a certification's permissions, is an `Other` change, so the earlier
signatures are not intact. A certification whose permissions were later removed is still reported as the certification
it was signed as.

A signature without certification permits later signatures, form filling, and annotations, but not other changes. With
certification, the level decides; a field lock also forbids changes to the locked fields, and the locks of every
earlier signature apply to the changes after a later signature too. Under `FormFilling` (`/P 2`), creating a new
signature field is a disallowed change (see the option in Interoperability and Limitations); signing a field that
already exists is permitted. An edited page after a
signature leaves the signature itself valid (`IsDigestValid` and `IsSignatureValid` stay true for the revision it
covers) but makes `AreChangesPermitted` and `IsIntact` false with a `DisallowedChanges` issue.

`ByteRange` is a list of `PdfByteRange` values (`Offset` and `Length`, the two ranges a signature covers: everything
before and everything after its `/Contents` string); concatenating the bytes of the ranges gives the data the digest was
computed over. To recover the whole document as the signer saw it, cut the file at the end of the covered revision
(`document.Revisions[signature.CoveredRevisionIndex.Value].EndOffset`); the recipe, with the 21 CFR 11.70 context, is
*The Document as It Was Signed* in *Working with the Raw Object Graph*.

### Trust

Verification never trusts a certificate on its own: `IsIntact` says that the signed revision, the signature, and the
changes made after it check out (a permitted later signature keeps it intact; `CoversWholeFile` and `Modifications` tell
what followed), not whose key it was. To check the signer, give an `X509ChainPolicy` with the trust roots of your
choice:

```csharp
using System.Security.Cryptography.X509Certificates;
using DemaConsulting.PdfKit.Signing;

var policy = new X509ChainPolicy
{
    TrustMode = X509ChainTrustMode.CustomRootTrust,
    RevocationMode = X509RevocationMode.NoCheck,
};
policy.CustomTrustStore.Add(X509CertificateLoader.LoadCertificateFromFile("company-root.cer"));

var verification = PdfSignatureVerifier.Verify(bytes, new PdfVerificationOptions { ChainPolicy = policy });
var trusted = verification.Signatures.All(signature => signature.IsTrusted);
```

`PdfSignatureInfo.Chain` (`PdfChainValidation`: `IsValid`, `Elements`, and `Status`) reports the result, and
`IsTrusted` is `IsIntact` with a valid chain. The chain is built as the policy says, at its `VerificationTime` (the
current time unless you set one, for example to the timestamp time); the certificates embedded in the signature are
added to its extra store. `TimestampChainPolicy` checks the chain of the time-stamping authority in the same way (and
is then used as given, with its own `VerificationTime`), and `ChainPolicy` is used for it when `TimestampChainPolicy`
is not set; the authority's chain is then evaluated at the time the token certifies rather than at the policy's time,
and an authority chain is always built for the time-stamping purpose (id-kp-timeStamping) unless the policy names
application policies of its own.

### Verification Limits

Verification is bounded so that a hostile file cannot exhaust memory or time: `MaxInputSize` (1 GiB; the most a stream
is read for, a longer one is refused with a `PdfFormatException`), `MaxSignatureContentsSize` (1 MiB),
`MaxSignatures` (1,000), `MaxRevisionsAnalyzed` (100), and `MaxChangedObjects` (10,000) in `PdfVerificationOptions`.
A signature over a limit is reported with an issue; a change analysis cut short is reported with a
`ChangeAnalysisIncomplete` issue and does not count as permitted. `AnalyzeChanges = false` skips the change analysis:
`LaterRevisions` is then empty and `IsIntact` says only that the signed revision is intact and the signature was not
rewritten; whether later updates changed the document in permitted ways is not judged, so keep the analysis on when
you rely on `IsIntact` for a document with later revisions.

### Interoperability and Limitations

Signatures, timestamps, and certifications made by PdfKit validate with pyHanko. Like pyHanko and Acrobat, the verifier
is strict about a `/P 2` (`FormFilling`) certification: creating a new signature field (a new widget) after it, visible
or not, is a disallowed change, so a multi-step workflow certified at that level must have its signature fields in the
document before certifying (create them with PdfDocumentSigner.AddEmptySignatureField). Set
`AllowNewSignatureFieldsUnderFormFillCertification` in `PdfVerificationOptions` to accept new fields under `/P 2`, or
certify with `FormFillingAndAnnotations`. Long-term validation (embedding revocation data in a document security store,
PAdES B-LT and B-LTA) is not supported yet, nor are revocation checks beyond what the chain policy asks for, or signing
encrypted documents.

## The Issue Model

PdfKit reports a problem it can carry on after as a value, not as an exception: a damaged page tree, a content stream
with a syntax error, a font that cannot be read, a document that does not conform to PDF/A, a signature that does not
verify. Every such value implements one interface, `IPdfIssue`, so that a program can log, count, filter, and map the
problems of every family without a case for each:

| Member | Meaning |
| --- | --- |
| `string Code` | The stable, machine-readable reason, one of the constants of `PdfErrorCodes` (see *Error Codes*). |
| `PdfIssueSeverity Severity` | `Information` (nothing lost), `Warning` (tolerated, content may be wrong), or `Error`. |
| `string Message` | English text for people; it changes between versions, so never parse it. |
| `int? PageIndex` | The zero-based page the issue belongs to; null for the document or a family without pages. |
| `PdfObjectId? ObjectId` | The indirect object the issue is about; null when there is none. |

Each family has its own type, because each has its own detail, and its own `Kind` enumeration, the coarse category a
program switches on. Every kind maps to exactly one code (a test enforces it), and `Code` is the finer, stable
identifier; kinds and severities are not exhaustive, so handle values you do not know.

| Type | Kind enumeration | Reported by |
| --- | --- | --- |
| `PdfIssue` | `PdfIssueKind` | Readers, extractors, and layout results |
| `PdfContentIssue` | `PdfContentIssueKind` | `PdfContentParser` and `PdfContentInterpreter` |
| `PdfUaIssue` | `PdfUaIssueKind` | `PdfUaChecker.Check` and the structure builder |
| `PdfAIssue` | `PdfAIssueKind` | `PdfAChecker.Check` |
| `PdfSignatureIssue` | `PdfSignatureIssueKind` | `PdfSignatureVerifier` (Signing library) |

`PdfIssue` is the issue of `PdfDocument.Issues`, `PdfPageText.Issues`, the form, outline, embedded files, optional
content, structure tree, annotation, and font readers, and the layout results; it adds the `Location` in the content,
the font, the limit (`LimitName`, `LimitValue`), `Count`, and `Context`. `PdfContentIssue` adds the byte `Offset`, the
`OperationIndex`, and the resource.

`PdfIssue.Context` is a read-only dictionary of text values that carries the detail a kind needs beyond the typed
members: the keys are stable, like the codes, and a number is written in the invariant culture. Keys that are absent do
not apply. A key can be added to a kind in a later version, so read the ones you know and ignore the others:

- `annotationIndex` (`AnnotationDefect`, `AnnotationAppearance`): the position of the entry in `/Annots`; absent for the
  array itself.
- `annotationSubtype` (`AnnotationDefect`): the entry's `/Subtype` without the slash; absent when it has none.
- `parent` (`PageTreeCycle`): the page tree node the repeated node was reached from.
- `notDictionary`, `loadFailed`, and `firstKidIndex` (`SkippedPageTreeNode`): how many kids are not dictionaries, how
  many cannot be loaded, and the position of the first skipped kid.
- `entry` (`InvalidPageContents`): the position of the `/Contents` entry.
- `earlierOffset` and `laterOffset` (`ReplacedObject`): the file offsets of the two definitions of the object.
- `encrypt` (`ConflictingTrailers`): `applied` or `ignored`, what the document was read with.
- `handling` (hidden text issues): `Exclude` or `Mark`, the `PdfHiddenTextHandling` that was applied.
- `source` (extraction issues made from a content issue): the kind of that content issue.
- `resourceCategory` and `resourceName` (issues made from a missing resource): the category and name of the resource.
- `hidden`, `optionalContentOff`, and `noAppearance` (the summary of skipped annotations in text extraction): the counts
  of the skipped ones.

```csharp
IEnumerable<IPdfIssue> all = document.Issues
    .Concat<IPdfIssue>(PdfUaChecker.Check(document))
    .Concat(PdfAChecker.Check(document));
foreach (var issue in all.Where(issue => issue.Severity >= PdfIssueSeverity.Warning))
{
    Console.WriteLine($"{issue.Code} (page {issue.PageIndex + 1}): {issue.Message}");
}
```

**Where the issues are.** There are no `out issues` parameters and no string warnings. A reader that always has issues
exposes them as `Issues`: `PdfDocument.Issues` (a snapshot that is built on the first call and kept until an edit
discards it), `PdfPageText.Issues`, `PdfStructureTree.Issues`, `PdfDocumentFont.Issues`, and so on. A method that
returns a value and the issues found while reading it is named `Read...` or `ParseWithIssues` and returns a
`PdfReadResult<TValue, TIssue>`, a record with `Value` and `Issues` that deconstructs:
`var (annotations, issues) = page.ReadAnnotations();`. The matching `Get...` method returns the value alone.

| Value alone | Value and issues |
| --- | --- |
| `page.GetAnnotations()` | `page.ReadAnnotations()` (kind `AnnotationDefect`) |
| `page.GetContentStreams()` | `page.ReadContentStreams()` (kind `InvalidPageContents`) |
| `page.GetContentOperations()` | `page.ReadContentOperations()` (`PdfContentIssue`) |
| `annotation.GetAppearance()` | `annotation.ReadAppearance()` (kind `AnnotationAppearance`) |
| `PdfContentParser.Parse(content)` | `PdfContentParser.ParseWithIssues(content)` (`PdfContentIssue`) |

**Throw, `Try`, or null.** Mistakes of the caller throw the standard exceptions (`ArgumentNullException`,
`ArgumentOutOfRangeException`, `InvalidOperationException`, `ObjectDisposedException`). Bad or hostile PDF data throws a
`PdfException` with a `Code`; the tolerant readers above never throw for damage and record an issue instead. A method
named `Load` throws a `PdfException` for bad data and never returns null (`PdfFunction.Load`, `PdfEmbeddedFont.Load`);
`TryLoad` returns `false` with an `out` result and never throws for data errors (`PdfFunction.TryLoad`);
`PdfDocumentFont.Load` is the one tolerant exception: it never throws and the defects are in its `Issues`.

## Handling Errors

All PDF errors derive from `PdfException`:

- `PdfFormatException`: the data is not a readable PDF document, an object cannot be read, or the data given to
  `PdfImage.FromJpeg` or `FromPng` is not a valid image. `Offset` is the byte position of the problem when it is known.
- `PdfPasswordException`: the document is encrypted and the password is wrong or missing.
- `PdfUnsupportedFeatureException`: the document uses a feature PdfKit does not support, such as public-key encryption,
  an unknown filter, or an image filter in `GetDecodedData`, an image uses one (see *Images*), or an operation needs
  something PdfKit does not support, such as an incremental update of an encrypted document or editing a page tree with
  direct nodes.

`Open` throws for problems found while opening the document. Because objects are loaded on demand, a problem in a
later object is thrown by the member that needs it, for example `Pages` for a damaged page tree or
`GetContentData()` for a damaged content stream. Damage is tolerated where the intent is clear: a page tree that
loops or repeats a page is read once through, and invalid attributes fall back to their inherited or default values.
Arguments are checked with the standard `ArgumentNullException`, `ArgumentException`, and
`ArgumentOutOfRangeException` (for example a page index outside the page list, a rotation that is not a multiple of
90, or a version that PDF does not define), and file errors of the path overloads are the usual `IOException` and
`UnauthorizedAccessException`.

A content builder throws `InvalidOperationException` for a call that is not allowed where the content is (see
*Writing Page Content*), and `ArgumentException` for text it cannot encode when substitution is turned off; such a
call writes nothing, so the content can still be completed.

Reading existing content is tolerant: the content parser, the interpreter, the extractors, the decoded fonts, and the
annotation readers do not throw for malformed content, fonts, or annotations. They read what they can and report the
rest as issues: `PdfContentIssue`, `PdfIssue`, and the other types that implement `IPdfIssue` (see *The Issue Model*,
*Content Operations*, *Interpreting Content with a Custom Device*, *Decoded Fonts*, and *Annotations and Links*); a
content stream the interpreter cannot load or decode is skipped and reported as `UnreadableContent`.
`GetContentOperations` throws `PdfFormatException` like `GetContentData` when the page's content streams cannot be
decoded, and the parser throws it when parsing exceeds its limits. `GetXmpMetadataDocument` throws `PdfFormatException`
for metadata that is not well-formed XML.

Saving throws `InvalidOperationException` when an incremental update is not possible (a created or repaired document, or
an update that would need an object number past `int.MaxValue`) or when an object cannot be written: a cycle of direct
values, nesting deeper than 64 levels, a name holding a NUL byte, or a stream stored as a direct value. A save writes
every reachable object, so an object that cannot be read from the original file makes it throw `PdfFormatException`
rather than silently leave the object out.

Hostile files are reported as `PdfFormatException` rather than allowed to exhaust resources or time. The objects parsed
for one document are limited to roughly 0.8 to 0.9 GiB of memory, so a small compressed file cannot expand into
gigabytes of objects. That is room for about 300,000 typical objects, such as page and annotation dictionaries: a
12,000-page document with ten links on every page uses about half of it. Decoded object streams are cached up to 512
MiB, keeping the most recently used ones, and the object stream decoding for one document is limited to 4 GiB in total,
so a file cannot make the reader decode the same large streams again and again. A document that needs more than these
limits allow fails with a `PdfFormatException` whose message names the library's resource limit; this can happen to a
very large valid document as well as to a hostile one. The host chooses these limits per document with `PdfOpenOptions`
(see *Choosing the Resource Limits of a Document*), and the numbers above are the defaults. Deeply nested structures and
long chains of objects are cut off at fixed limits, and are also refused when the stack of the calling thread runs low,
so they never overflow the stack, whatever the thread's stack size. On a thread with a very small stack (128 KB or less
on 64-bit platforms), even ordinary nesting is refused, so read documents on threads with at least 256 KB of stack.

### Error Codes

Messages are English text for people and change between versions. To act on a failure in a program, use its code: every
`PdfException` has a `Code`, and every issue (`IPdfIssue`: `PdfContentIssue`, `PdfIssue`, `PdfUaIssue`, `PdfAIssue`, and
`PdfSignatureIssue`) has a `Code`, always one of the constants of `PdfErrorCodes` (for example
`PdfErrorCodes.EncryptionPasswordRequired`, the text `"encryption.password-required"`). The kinds of issues stay as they
are; the code adds the finer reason.

```csharp
try
{
    using var document = PdfDocument.Open(path, password);
}
catch (PdfException ex) when (ex.Code == PdfErrorCodes.EncryptionUnsupportedHandler)
{
    var handler = ((PdfUnsupportedFeatureException)ex).Feature;   // for example "Adobe.PubSec"
}
catch (PdfPasswordException ex)
{
    // ex.Code is encryption.password-required or encryption.password-incorrect;
    // ex.Filter, ex.SubFilter, ex.Version (/V), and ex.Revision (/R) describe the scheme
}
catch (PdfException ex) when (ex.Code.StartsWith("format.", StringComparison.Ordinal))
{
    // any damage in the file, whatever its more specific code
}
```

**`limit.*` means a budget was exhausted.** Every code of the `limit` family says that a configured budget or a resource
limit was spent by real work (`limit.exceeded` for a count or size of parsed values, operations, glyphs, font data, and
the like; `limit.decoded-size` for the decoded size of a stream; `limit.nesting-depth`; `limit.issues-exceeded`). An
input whose own shape is unreasonable and that costs nothing to refuse, such as a predictor row size, is malformed data
and has a `format.*` code (`format.predictor-row-size`). A renderer can therefore skip a damaged object on a `format.*`
code and fail the whole job on a `limit.*` code, without reading any message. An issue that reports a spent limit also
names the option in `LimitName` (for example `MaxContentBytes`), and the unreadable content of a form XObject has
`ResourceCategory` `XObject`.

A code is a lowercase, dot-separated token: a family and a reason in kebab case. The text of a constant never changes
and is never reused for another meaning. Later versions add codes, and a place that reports a coarse code today (such as
`format.malformed`) may report a finer one later, so match the codes you know exactly, and treat the family (the text
before the first dot) or the exception type or issue kind as the fallback for the rest.
`PdfUnsupportedFeatureException.Feature` names the unsupported feature where the file names it (a filter, a security
handler, a crypt filter method); its text comes from the file and is not part of the catalog.
`PdfContentIssue.ResourceCategory` and `ResourceName` name the resource of a missing-resource issue, and an extraction
issue made from one carries them under the context keys `resourceCategory` and `resourceName`.

| Code | Reported as | Meaning |
| --- | --- | --- |
| `pdf.failure` | `PdfException` | A failure that no more specific code describes. |
| `format.malformed` | `PdfFormatException` | The default of a format exception: malformed data, no finer code. |
| `format.syntax` | `PdfFormatException` | A token or object cannot be parsed. |
| `format.xref-invalid` | `PdfFormatException` | The cross-reference data or file structure is invalid. |
| `format.object-stream-invalid` | `PdfFormatException` | An object stream is malformed. |
| `format.stream-invalid` | `PdfFormatException` | The data or dictionary of a stream is malformed for its filter. |
| `format.image-invalid` | `PdfFormatException` | JPEG, JPEG 2000, PNG, or TIFF data is malformed. |
| `format.page-tree-invalid` | `PdfFormatException` | The page tree is malformed in a way that stops the operation. |
| `format.conflicting-trailers` | `PdfIssue` | The trailers of a repaired file disagree on `/Encrypt`. |
| `format.replaced-object` | `PdfIssue` | A repaired file defines an object more than once. |
| `format.predictor-row-size` | `PdfFormatException` | A predictor row size beyond the maximum; not a budget. |
| `limit.exceeded` | exceptions, issues | A budget was spent; issues name it in `LimitName`. |
| `limit.decoded-size` | exceptions, issues | The decoded size limit or decoding budget was spent. |
| `limit.nesting-depth` | exceptions and issues | Nesting deeper than the limit or the stack allows. |
| `limit.issues-exceeded` | issues | More issues than the limit allows; later ones are not reported. |
| `encryption.password-required` | `PdfPasswordException` | The document is encrypted and no password was given. |
| `encryption.password-incorrect` | `PdfPasswordException` | The password is neither the owner nor the user password. |
| `encryption.invalid` | `PdfFormatException` | The encryption dictionary or the encrypted data is malformed. |
| `encryption.unsupported-handler` | `PdfUnsupportedFeatureException` | A handler other than Standard. |
| `encryption.unsupported-version` | `PdfUnsupportedFeatureException` | A `/V` and `/R` that are not supported. |
| `encryption.unsupported-method` | `PdfUnsupportedFeatureException` | A crypt filter method not supported. |
| `encryption.unsupported-write` | `PdfUnsupportedFeatureException` | Incremental or plain save of an encrypted file. |
| `encryption.pdfa-forbidden` | `PdfUnsupportedFeatureException` | A save with `Encryption` of a PDF/A document. |
| `feature.unsupported` | `PdfUnsupportedFeatureException` | The default for an unsupported feature. |
| `filter.unsupported` | `PdfUnsupportedFeatureException` | A stream filter PdfKit does not decode or encode. |
| `image.unsupported` | `PdfUnsupportedFeatureException` | Unsupported image coding, such as an unknown PNG chunk. |
| `image.png-alpha` | `PdfUnsupportedFeatureException` | A PNG with an alpha channel; use `PdfImage.FromPixels`. |
| `image.png-interlaced` | `PdfUnsupportedFeatureException` | An Adam7-interlaced PNG; use `PdfImage.FromPixels`. |
| `image.png-palette-transparency` | `PdfUnsupportedFeatureException` | Palette PNG alpha that is partial or split. |
| `image.tiff-unsupported` | `PdfUnsupportedFeatureException` | A TIFF other than single-page CCITT fax data. |
| `image.jpeg2000-unsupported` | `PdfUnsupportedFeatureException` | JPEG 2000 channels PdfKit cannot describe. |
| `export.image-mask` | `TryExportFile` reason | The image is a stencil mask. |
| `export.soft-mask` | `TryExportFile` reason | The image has a soft mask a file would lose. |
| `export.mask` | `TryExportFile` reason | A mask the file cannot carry. |
| `export.decode-array` | `TryExportFile` reason | A `/Decode` array other than the default. |
| `export.unsupported-color-space` | `TryExportFile` reason | A color space the file cannot hold. |
| `export.unsupported-bit-depth` | `TryExportFile` reason | A bit depth the file cannot hold. |
| `export.filter-chain` | `TryExportFile` reason | Other filters besides the image filter. |
| `export.needs-decode` | `TryExportFile` reason | The data needs decoding, not just a container. |
| `export.parameter-mismatch` | `TryExportFile` reason | Decode parameters that disagree with the image. |
| `export.unknown-size` | `TryExportFile` reason | The row count of a CCITT image is unknown. |
| `export.unsupported-ccitt` | `TryExportFile` reason | CCITT data a TIFF cannot describe. |
| `export.invalid-data` | `TryExportFile` reason | Malformed parameters or data. |
| `export.corrupt-data` | `TryExportFile` reason | Truncated or damaged Flate data, or an invalid row filter type. |
| `export.length-mismatch` | `TryExportFile` reason | Intact Flate data of the wrong size for the image. |
| `font.unsupported` | `PdfUnsupportedFeatureException` | A font format or outline type not supported. |
| `page-tree.unsupported` | `PdfUnsupportedFeatureException` | A page tree edit the tree's layout forbids. |
| `font.program-invalid` | `PdfFormatException` | A font program, AFM file, or encoding is malformed. |
| `font.invalid` | `PdfContentIssue`, `PdfIssue` | A font of the content cannot be used, or only in part. |
| `font.defect` | `PdfContentIssue`, `PdfIssue` | A defect of a decoded font (one of its `Issues`). |
| `font.license-restricted` | `PdfFontLicenseException` | The font's license does not permit embedding it. |
| `font.license-bitmap-only` | `PdfFontLicenseException` | The font's license permits only bitmap embedding. |
| `signing.failed` | `PdfSigningException` | A signature or document timestamp could not be created. |
| `resource.missing` | `PdfContentIssue`, `PdfIssue` | A named resource is not defined. |
| `resource.invalid` | `PdfContentIssue`, `PdfIssue` | A named resource has the wrong type for its use. |
| `resource.unreadable` | `PdfContentIssue`, `PdfIssue` | A named resource is defined but cannot be read. |
| `content.syntax-error` | `PdfContentIssue`, `PdfIssue` | Bytes that do not form a token or operand. |
| `content.unexpected-token` | `PdfContentIssue`, `PdfIssue` | A valid token out of place. |
| `content.operands-without-operator` | `PdfContentIssue`, `PdfIssue` | Operands that no operator follows. |
| `content.too-many-operands` | `PdfContentIssue`, `PdfIssue` | More operands than the parser keeps. |
| `content.operator-too-long` | `PdfContentIssue`, `PdfIssue` | An operator longer than the parser allows. |
| `content.inline-image-end-not-found` | `PdfContentIssue`, `PdfIssue` | An inline image without an end. |
| `content.unknown-operator` | `PdfContentIssue`, `PdfIssue` | An operator ISO 32000-2 does not define. |
| `content.operand-mismatch` | `PdfContentIssue`, `PdfIssue` | Operands that do not match the signature. |
| `content.operator-out-of-context` | `PdfContentIssue`, `PdfIssue` | An operator where it is not allowed. |
| `content.color-operator-space` | `PdfContentIssue`, `PdfIssue` | `sc`/`SC` in a space defined for `scn`. |
| `content.no-current-point` | `PdfContentIssue`, `PdfIssue` | A path segment without a current point. |
| `content.unbalanced-restore` | `PdfContentIssue`, `PdfIssue` | A `Q` without a `q`. |
| `content.unbalanced-marked-content` | `PdfContentIssue`, `PdfIssue` | Marked content not balanced. |
| `content.recursive-form` | `PdfContentIssue`, `PdfIssue` | A form or Type 3 glyph that draws itself. |
| `content.unreadable` | `PdfContentIssue`, `PdfIssue` | A content stream that cannot be loaded or decoded. |
| `text.no-font` | `PdfContentIssue`, `PdfIssue` | Text shown before a font is selected. |
| `text.unmapped-glyphs` | `PdfIssue` | Glyphs without Unicode text. |
| `text.hidden` | `PdfIssue` | Hidden text on a page. |
| `text.private-use` | `PdfIssue` | Glyphs that map to private use characters. |
| `issue.other` | `PdfIssue` | A problem no other code describes, and kinds this version does not know. |
| `page.invalid-contents` | `PdfIssue` | A page `/Contents` entry that is not a readable stream. |
| `page.access-failure` | `PdfIssue` | The pages cannot be accessed as they should be. |
| `page-tree.cycle` | `PdfIssue` | A page tree node reached a second time. |
| `page-tree.skipped-node` | `PdfIssue` | Page tree kids that are not readable dictionaries. |
| `pages.none-recoverable` | `PdfIssue` | No page was recovered from a document that is not empty (`Error`). |
| `structure.defect` | `PdfIssue` | A defect of the logical structure tree. |
| `optional-content.defect` | `PdfIssue` | A defect of the optional content. |
| `form.defect` | `PdfIssue` | A defect of the interactive form. |
| `annotation.appearance` | `PdfIssue` | A summary or defect of annotation appearance extraction. |
| `embedded-file.defect` | `PdfIssue` | A defect of the embedded files. |
| `javascript.defect` | `PdfIssue` | A defect found while reading the JavaScript inventory of a document. |
| `metadata.defect` | `PdfIssue` | A defect of document-level metadata. |
| `image.defect` | `PdfIssue` | A defect of an image's description. |
| `annotation.defect` | `PdfIssue` | A damaged `/Annots` array or entry. |
| `font.cmap-unavailable` | `PdfIssue` | A predefined CMap that no provider has. |
| `structure.cyclic-element` | `PdfIssue` | An element that is its own ancestor; cut. |
| `structure.shared-element` | `PdfIssue` | An element under several parents; read once. |
| `structure.invalid-kid` | `PdfIssue` | A kid that is not an element or a reference. |
| `structure.missing-type` | `PdfIssue` | An element without a type; read as NonStruct. |
| `structure.role-map-cycle` | `PdfIssue` | A role map that cycles or is too long. |
| `structure.missing-page` | `PdfIssue` | A `/Pg` that is not a page of the document. |
| `structure.invalid-attribute` | `PdfIssue` | A malformed attribute; skipped. |
| `structure.unresolved-object` | `PdfIssue` | An object that cannot be loaded. |
| `pdfua.not-tagged` | `PdfUaIssue` | The document has no structure tree or is not marked as tagged. |
| `pdfua.untagged-content` | `PdfUaIssue` | Text or images of a page are neither tagged nor marked as artifacts. |
| `pdfua.missing-alternate-description` | `PdfUaIssue` | A figure or formula element has no alternate description. |
| `pdfua.missing-language` | `PdfUaIssue` | The catalog has no `/Lang` entry. |
| `pdfua.missing-title` | `PdfUaIssue` | The document has no title. |
| `pdfua.display-title-not-set` | `PdfUaIssue` | The viewer preferences do not ask readers to display the title. |
| `pdfua.missing-identification` | `PdfUaIssue` | The XMP metadata does not identify the document as PDF/UA. |
| `pdfua.table-structure` | `PdfUaIssue` | A table cell or row is not nested as a table requires. |
| `pdfua.unreferenced-annotation` | `PdfUaIssue` | An annotation is not referenced by the structure tree. |
| `pdfua.tab-order-not-structure` | `PdfUaIssue` | A page whose tab order is not structure. |
| `pdfua.unreliable-structure` | `PdfUaIssue` | The structure tree is incomplete or unreliable. |
| `pdfua.list-structure` | `PdfUaIssue` | A list or list item holds elements it may not hold. |
| `pdfua.heading-structure` | `PdfUaIssue` | The headings skip a level or mix plain and numbered headings. |
| `pdfua.font-not-embedded` | `PdfUaIssue` | The text of a page uses a font whose font program is not embedded. |
| `pdfua.notdef-glyph` | `PdfUaIssue` | The text of a page shows the `.notdef` glyph of a font. |
| `pdfua.missing-annotation-description` | `PdfUaIssue` | A visible annotation has no description. |
| `pdfa.missing-identification` | `PdfAIssue` | The XMP metadata does not identify the document as PDF/A. |
| `pdfa.identification-mismatch` | `PdfAIssue` | The identification disagrees with the checked level or part. |
| `pdfa.not-tagged` | `PdfAIssue` | The document is not tagged, which the conformance level requires. |
| `pdfa.missing-language` | `PdfAIssue` | The catalog has no `/Lang` entry, which the conformance level requires. |
| `pdfa.missing-output-intent` | `PdfAIssue` | The document has no output intent. |
| `pdfa.invalid-output-intent` | `PdfAIssue` | An output intent is not valid. |
| `pdfa.missing-extension-schema` | `PdfAIssue` | A property the XMP metadata uses has no extension schema. |
| `pdfa.information-mismatch` | `PdfAIssue` | The information dictionary and the XMP metadata disagree. |
| `pdfa.missing-file-identifier` | `PdfAIssue` | The trailer has no file identifier. |
| `pdfa.version-not-supported` | `PdfAIssue` | The PDF version is not supported by the conformance level. |
| `pdfa.encrypted` | `PdfAIssue` | The document is encrypted, which PDF/A forbids. |
| `pdfa.font-not-embedded` | `PdfAIssue` | A font program is not embedded. |
| `pdfa.missing-unicode-mapping` | `PdfAIssue` | A font has no mapping to Unicode. |
| `pdfa.forbidden-filter` | `PdfAIssue` | A stream uses a filter that PDF/A forbids. |
| `pdfa.forbidden-action` | `PdfAIssue` | The document uses an action that PDF/A forbids. |
| `pdfa.external-content` | `PdfAIssue` | The document refers to external content. |
| `pdfa.forbidden-feature` | `PdfAIssue` | The document uses a feature that PDF/A forbids. |
| `pdfa.embedded-file-not-associated` | `PdfAIssue` | An embedded file lacks what the checked level requires. |
| `pdfa.unsupported-conformance` | `PdfAIssue` | The claimed PDF/A part is not checked (a part other than 1 to 4). |
| `pdfa.embedded-file-not-pdfa` | `PdfAIssue` | An embedded file that must be PDF/A is not. |
| `pdfa.device-color-space` | `PdfAIssue` | Content uses a device color space that the output intent does not allow. |
| `signature.malformed` | `PdfSignatureIssue` | The signature dictionary is malformed. |
| `signature.invalid-byte-range` | `PdfSignatureIssue` | The byte range of a signature is invalid. |
| `signature.contents-mismatch` | `PdfSignatureIssue` | The signature contents do not match the signed range. |
| `signature.malformed-cms` | `PdfSignatureIssue` | The CMS structure of a signature is malformed. |
| `signature.unsupported` | `PdfSignatureIssue` | The signature uses something this version cannot verify. |
| `signature.weak-algorithm` | `PdfSignatureIssue` | The signature uses a weak algorithm. |
| `signature.digest-mismatch` | `PdfSignatureIssue` | The digest of the signed data does not match the signature. |
| `signature.invalid` | `PdfSignatureIssue` | The signature value does not verify. |
| `signature.certificate-not-bound` | `PdfSignatureIssue` | The signing certificate is not bound to the signature. |
| `signature.invalid-timestamp` | `PdfSignatureIssue` | The time-stamp of a signature is not valid. |
| `signature.untrusted-certificate` | `PdfSignatureIssue` | The certificate chain of a signature is not trusted. |
| `signature.disallowed-changes` | `PdfSignatureIssue` | A change the certification level forbids. |
| `signature.change-analysis-incomplete` | `PdfSignatureIssue` | Later changes could not be fully analyzed. |
| `signature.not-covered` | `PdfSignatureIssue` | A signature does not cover the revision it should. |
| `signature.invalid-certification` | `PdfSignatureIssue` | A certification signature is not valid. |

#### Constants of PdfErrorCodes

Each code is a `const string` of `PdfErrorCodes`; compare with the constant, never with the text. Every constant is
named here, grouped by family as in the class. The constant is the code in Pascal case, with these exceptions:
`PdfFailure` (`pdf.failure`), `LimitIssues` (`limit.issues-exceeded`), the `Ua` constants (family `pdfua`), and the
`PdfA` constants (family `pdfa`):

| Constant | Code |
| --- | --- |
| `PdfFailure` | `pdf.failure` |
| `FormatMalformed` | `format.malformed` |
| `FormatSyntax` | `format.syntax` |
| `FormatXrefInvalid` | `format.xref-invalid` |
| `FormatObjectStreamInvalid` | `format.object-stream-invalid` |
| `FormatStreamInvalid` | `format.stream-invalid` |
| `FormatPredictorRowSize` | `format.predictor-row-size` |
| `FormatImageInvalid` | `format.image-invalid` |
| `FormatPageTreeInvalid` | `format.page-tree-invalid` |
| `FormatConflictingTrailers` | `format.conflicting-trailers` |
| `FormatReplacedObject` | `format.replaced-object` |
| `LimitExceeded` | `limit.exceeded` |
| `LimitDecodedSize` | `limit.decoded-size` |
| `LimitNestingDepth` | `limit.nesting-depth` |
| `LimitIssues` | `limit.issues-exceeded` |
| `EncryptionPasswordRequired` | `encryption.password-required` |
| `EncryptionPasswordIncorrect` | `encryption.password-incorrect` |
| `EncryptionInvalid` | `encryption.invalid` |
| `EncryptionUnsupportedHandler` | `encryption.unsupported-handler` |
| `EncryptionUnsupportedVersion` | `encryption.unsupported-version` |
| `EncryptionUnsupportedMethod` | `encryption.unsupported-method` |
| `EncryptionUnsupportedWrite` | `encryption.unsupported-write` |
| `EncryptionPdfAForbidden` | `encryption.pdfa-forbidden` |
| `FeatureUnsupported` | `feature.unsupported` |
| `FilterUnsupported` | `filter.unsupported` |
| `ImageUnsupported` | `image.unsupported` |
| `ImagePngAlpha` | `image.png-alpha` |
| `ImagePngInterlaced` | `image.png-interlaced` |
| `ImagePngPaletteTransparency` | `image.png-palette-transparency` |
| `ImageTiffUnsupported` | `image.tiff-unsupported` |
| `ImageJpeg2000Unsupported` | `image.jpeg2000-unsupported` |
| `ExportImageMask` | `export.image-mask` |
| `ExportSoftMask` | `export.soft-mask` |
| `ExportMask` | `export.mask` |
| `ExportDecodeArray` | `export.decode-array` |
| `ExportUnsupportedColorSpace` | `export.unsupported-color-space` |
| `ExportUnsupportedBitDepth` | `export.unsupported-bit-depth` |
| `ExportFilterChain` | `export.filter-chain` |
| `ExportNeedsDecode` | `export.needs-decode` |
| `ExportParameterMismatch` | `export.parameter-mismatch` |
| `ExportUnknownSize` | `export.unknown-size` |
| `ExportUnsupportedCcitt` | `export.unsupported-ccitt` |
| `ExportInvalidData` | `export.invalid-data` |
| `ExportCorruptData` | `export.corrupt-data` |
| `ExportLengthMismatch` | `export.length-mismatch` |
| `FontUnsupported` | `font.unsupported` |
| `PageTreeUnsupported` | `page-tree.unsupported` |
| `FontProgramInvalid` | `font.program-invalid` |
| `FontInvalid` | `font.invalid` |
| `FontDefect` | `font.defect` |
| `FontLicenseRestricted` | `font.license-restricted` |
| `FontLicenseBitmapOnly` | `font.license-bitmap-only` |
| `FontCMapUnavailable` | `font.cmap-unavailable` |
| `SigningFailed` | `signing.failed` |
| `ResourceMissing` | `resource.missing` |
| `ResourceInvalid` | `resource.invalid` |
| `ResourceUnreadable` | `resource.unreadable` |
| `ContentSyntaxError` | `content.syntax-error` |
| `ContentUnexpectedToken` | `content.unexpected-token` |
| `ContentOperandsWithoutOperator` | `content.operands-without-operator` |
| `ContentTooManyOperands` | `content.too-many-operands` |
| `ContentOperatorTooLong` | `content.operator-too-long` |
| `ContentInlineImageEndNotFound` | `content.inline-image-end-not-found` |
| `ContentUnknownOperator` | `content.unknown-operator` |
| `ContentOperandMismatch` | `content.operand-mismatch` |
| `ContentOperatorOutOfContext` | `content.operator-out-of-context` |
| `ContentColorOperatorSpace` | `content.color-operator-space` |
| `ContentNoCurrentPoint` | `content.no-current-point` |
| `ContentUnbalancedRestore` | `content.unbalanced-restore` |
| `ContentUnbalancedMarkedContent` | `content.unbalanced-marked-content` |
| `ContentRecursiveForm` | `content.recursive-form` |
| `ContentUnreadable` | `content.unreadable` |
| `TextNoFont` | `text.no-font` |
| `TextUnmappedGlyphs` | `text.unmapped-glyphs` |
| `TextHidden` | `text.hidden` |
| `TextPrivateUse` | `text.private-use` |
| `IssueOther` | `issue.other` |
| `PageInvalidContents` | `page.invalid-contents` |
| `PageAccessFailure` | `page.access-failure` |
| `PageTreeCycle` | `page-tree.cycle` |
| `PageTreeSkippedNode` | `page-tree.skipped-node` |
| `PagesNoneRecoverable` | `pages.none-recoverable` |
| `StructureDefect` | `structure.defect` |
| `StructureCyclicElement` | `structure.cyclic-element` |
| `StructureSharedElement` | `structure.shared-element` |
| `StructureInvalidKid` | `structure.invalid-kid` |
| `StructureMissingType` | `structure.missing-type` |
| `StructureRoleMapCycle` | `structure.role-map-cycle` |
| `StructureMissingPage` | `structure.missing-page` |
| `StructureInvalidAttribute` | `structure.invalid-attribute` |
| `StructureUnresolvedObject` | `structure.unresolved-object` |
| `OptionalContentDefect` | `optional-content.defect` |
| `FormDefect` | `form.defect` |
| `AnnotationAppearance` | `annotation.appearance` |
| `AnnotationDefect` | `annotation.defect` |
| `EmbeddedFileDefect` | `embedded-file.defect` |
| `JavaScriptDefect` | `javascript.defect` |
| `MetadataDefect` | `metadata.defect` |
| `ImageDefect` | `image.defect` |
| `UaNotTagged` | `pdfua.not-tagged` |
| `UaUntaggedContent` | `pdfua.untagged-content` |
| `UaMissingAlternateDescription` | `pdfua.missing-alternate-description` |
| `UaMissingLanguage` | `pdfua.missing-language` |
| `UaMissingTitle` | `pdfua.missing-title` |
| `UaDisplayTitleNotSet` | `pdfua.display-title-not-set` |
| `UaMissingIdentification` | `pdfua.missing-identification` |
| `UaTableStructure` | `pdfua.table-structure` |
| `UaUnreferencedAnnotation` | `pdfua.unreferenced-annotation` |
| `UaTabOrderNotStructure` | `pdfua.tab-order-not-structure` |
| `UaUnreliableStructure` | `pdfua.unreliable-structure` |
| `UaListStructure` | `pdfua.list-structure` |
| `UaHeadingStructure` | `pdfua.heading-structure` |
| `UaFontNotEmbedded` | `pdfua.font-not-embedded` |
| `UaNotdefGlyph` | `pdfua.notdef-glyph` |
| `UaMissingAnnotationDescription` | `pdfua.missing-annotation-description` |
| `PdfAMissingIdentification` | `pdfa.missing-identification` |
| `PdfAIdentificationMismatch` | `pdfa.identification-mismatch` |
| `PdfANotTagged` | `pdfa.not-tagged` |
| `PdfAMissingLanguage` | `pdfa.missing-language` |
| `PdfAMissingOutputIntent` | `pdfa.missing-output-intent` |
| `PdfAInvalidOutputIntent` | `pdfa.invalid-output-intent` |
| `PdfAMissingExtensionSchema` | `pdfa.missing-extension-schema` |
| `PdfAInformationMismatch` | `pdfa.information-mismatch` |
| `PdfAMissingFileIdentifier` | `pdfa.missing-file-identifier` |
| `PdfAVersionNotSupported` | `pdfa.version-not-supported` |
| `PdfAEncrypted` | `pdfa.encrypted` |
| `PdfAFontNotEmbedded` | `pdfa.font-not-embedded` |
| `PdfAMissingUnicodeMapping` | `pdfa.missing-unicode-mapping` |
| `PdfAForbiddenFilter` | `pdfa.forbidden-filter` |
| `PdfAForbiddenAction` | `pdfa.forbidden-action` |
| `PdfAExternalContent` | `pdfa.external-content` |
| `PdfAForbiddenFeature` | `pdfa.forbidden-feature` |
| `PdfAEmbeddedFileNotAssociated` | `pdfa.embedded-file-not-associated` |
| `PdfAUnsupportedConformance` | `pdfa.unsupported-conformance` |
| `PdfAEmbeddedFileNotPdfA` | `pdfa.embedded-file-not-pdfa` |
| `PdfADeviceColorSpace` | `pdfa.device-color-space` |
| `SignatureMalformed` | `signature.malformed` |
| `SignatureInvalidByteRange` | `signature.invalid-byte-range` |
| `SignatureContentsMismatch` | `signature.contents-mismatch` |
| `SignatureMalformedCms` | `signature.malformed-cms` |
| `SignatureUnsupported` | `signature.unsupported` |
| `SignatureWeakAlgorithm` | `signature.weak-algorithm` |
| `SignatureDigestMismatch` | `signature.digest-mismatch` |
| `SignatureInvalid` | `signature.invalid` |
| `SignatureCertificateNotBound` | `signature.certificate-not-bound` |
| `SignatureInvalidTimestamp` | `signature.invalid-timestamp` |
| `SignatureUntrustedCertificate` | `signature.untrusted-certificate` |
| `SignatureDisallowedChanges` | `signature.disallowed-changes` |
| `SignatureChangeAnalysisIncomplete` | `signature.change-analysis-incomplete` |
| `SignatureNotCovered` | `signature.not-covered` |
| `SignatureInvalidCertification` | `signature.invalid-certification` |

A new exception type of your own derives from `PdfException` (or a subtype) and overrides the protected `DefaultCode`
property with the code of its failure: it is what `Code` returns when no code was given. `PdfException` returns
`PdfFailure`, `PdfFormatException` `FormatMalformed`, `PdfPasswordException` `EncryptionPasswordRequired`,
`PdfUnsupportedFeatureException` `FeatureUnsupported`, and `PdfFontLicenseException` `FontLicenseRestricted`.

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

The fonts (`PdfStandardFont`), images (`PdfImage`), and the values `PdfColor`, `PdfMatrix`, `PdfTextItem`,
`PdfExtGState`, `PdfTransparencyGroup`, `PdfSoftMaskDefinition`, `PdfSoftMaskOptions`, `PdfShading`,
`PdfGradientStop`, `PdfShadingOptions`, `PdfTilingPattern`, and `PdfTilingPatternOptions` are immutable and
thread-safe (a soft mask and a tiling pattern as far as their callbacks are), and can be shared between documents and
threads. A `PdfContentBuilder` and a `PdfFormXObject` belong to their document like its pages: use them from one
thread.

A `PdfContentInterpreter` and the extractors are not thread-safe: use one per thread. A `CancellationToken` given to
them is thread-safe, so another thread can cancel the work (see *Cancellation*). Their results (`PdfPageText`,
`PdfLetter`, `PdfPageImage`), the events, `PdfGraphicsState`, the annotations, actions, and destinations are immutable
snapshots, but the dictionaries, streams, and decoded fonts they refer to belong to the document: read them while the
document is open and not being changed. `PdfPageImage.Decode` needs the document to be open.

## API Reference

The XML documentation in the package gives the full contract of every member in IntelliSense. This section lists the
public API.

Each library NuGet package (`DemaConsulting.PdfKit.Core`, `DemaConsulting.PdfKit.Layout`, and
`DemaConsulting.PdfKit.Signing`) also includes a Markdown API reference, generated by
[ApiMark](https://github.com/demaconsulting/ApiMark) from the XML documentation comments. It is in the `api/` folder at
the root of the package: start at `api/api.md` (the index), open the namespace page (the "Start here" link) for an
overview, a **How do I...?** task index, and complete examples, then follow the links to the type and member pages you
need. After a restore, the files are in the NuGet global-packages folder, for example
`~/.nuget/packages/<package-id>/<version>/api/api.md` (the package id in lowercase; run
`dotnet nuget locals global-packages --list` to find the folder), so an IDE or a coding agent can read them without
network access.

### PdfDocument

`public sealed class PdfDocument : IPdfObjectResolver, IDisposable`: a PDF document opened from a file or created
new.

- `static PdfDocument Create()`: creates an empty document, version 1.7, without pages.
- `static PdfDocument Open(string path, string? password = null, PdfOpenOptions? options = null)`: opens a file.
- `static PdfDocument Open(Stream stream, string? password = null, PdfOpenOptions? options = null)`: opens a readable
  stream from its current position; the stream is not closed. With `PdfOpenOptions.ShareMemoryStreamBuffer` a
  `MemoryStream` with a visible buffer is read in place without copying it (the caller must not modify the buffer while
  the document is in use; the stream's position is unchanged); any other stream is copied.
- `static PdfDocument Open(ReadOnlyMemory<byte> data, string? password = null, PdfOpenOptions? options = null)`: opens
  file data without copying it (a `byte[]` converts).
- `Version HeaderVersion`: the version in the `%PDF-` header; for a created document, the version a save writes.
- `Version Version { get; set; }`: the effective version, the later of the header and catalog versions; settable to
  1.0 to 1.7 or 2.0.
- `PdfDictionary Trailer`: the trailer of the newest revision.
- `PdfDictionary Catalog`: the document catalog.
- `PdfDocumentInfo Info`: the document information.
- `IReadOnlyList<PdfPage> Pages` and `int PageCount`: the pages in document order; `int? DeclaredPageCount` is the page
  count the root of the page tree declares in `/Count` (see *Telling a Lost Document from an Empty One*).
- `IReadOnlyList<PdfRevision> Revisions`: the revisions, oldest first; empty for a repaired or created document.
- `bool IsEncrypted`: whether the document is encrypted.
- `PdfEncryptionInfo? Encryption`: the encryption details and the credential that opened the document; `null` when the
  document is not encrypted (see *Encryption Details*).
- `PdfStructureBuilder StructureBuilder`: the builder that writes the logical structure of a tagged PDF for the
  document (see *Writing Tagged PDF*).
- `bool IsRepaired`: whether the cross-reference data was rebuilt or an object was found by scanning.
- `PdfObject GetObject(PdfObjectId id)`: loads an indirect object; `PdfNull.Instance` when it is free or missing.
- `PdfObject Resolve(PdfObject? value)` and `T? Resolve<T>(PdfObject? value)`: follow references to a direct object.
- `PdfReference AddObject(PdfObject value)`: adds a new indirect object and returns a reference to it.
- `void SetObject(PdfObjectId id, PdfObject value)`: defines or replaces an indirect object.
- `IReadOnlyList<PdfIssue> Issues` and `IReadOnlyList<PdfIssue> ValidatePages()`: the damage the
  document tolerated, and the same list after checking every page's `/Contents` (see *Document Issues and Damaged
  Files*); `PdfOpenOptions.Default` and the options passed to `Open` act with
  `PdfOpenOptions.ValidatePages` and `PdfOpenOptions.ShareMemoryStreamBuffer` (a `public sealed record`) and
  the resource limits `long MaxParsedValues`, `long MaxObjectStreamCacheBytes`, `long MaxDecodedObjectStreamBytes`,
  `long MaxObjectStreamBytes`, and `int MaxCrossReferenceEntries` (defaults and ranges in *Choosing the Resource Limits
  of a Document*; each throws `ArgumentOutOfRangeException` when set outside its range).
- `PdfPage AddPage(PdfRectangle mediaBox)` and `PdfPage InsertPage(int index, PdfRectangle mediaBox)`: add a blank
  page at the end or at a position.
- `void RemovePage(int index)`: removes a page.
- `void MovePage(int fromIndex, int toIndex)`: moves a page so that it ends up at `toIndex`.
- `IReadOnlyList<PdfPage> ImportPages(PdfDocument source, IEnumerable<int> sourcePageIndexes, PdfImportOptions? options
  = null)`: copies pages of another document to the end, or to `PdfImportOptions.InsertIndex`, with the features the
  options choose (the defaults for `null`).
- `IReadOnlyList<PdfPage> AppendDocument(PdfDocument source, PdfImportOptions? options = null)`: copies every page of
  another document to the end.
- `PdfFormXObject CreateFormXObject(PdfRectangle boundingBox, PdfMatrix? matrix = null, PdfTransparencyGroup? group =
  null)`: creates a form XObject of this document; it is added when its content is finished.
- `PdfSaveResult Save(Stream output, PdfSaveOptions? options = null)` and
  `PdfSaveResult Save(string path, PdfSaveOptions? options = null)`: save to a stream or a file.
- `byte[] ToArray(PdfSaveOptions? options = null)`: saves to a new byte array.
- `string? GetXmpMetadata()` and `XDocument? GetXmpMetadataDocument()`: the XMP metadata as text or parsed; `null`
  when there is none.
- `void SetXmpMetadata(string xml)` and `void SetXmpMetadata(XDocument document)`: write new, uncompressed metadata.
- `void RemoveXmpMetadata()`: removes the catalog's `/Metadata` entry.
- `PdfXmpInfo? GetXmpInfo()`: the typed view of the XMP metadata; `null` when there is none; never throws for metadata
  it cannot read (see *Typed XMP Properties*).
- `string? Language`: the catalog's `/Lang` text, or `null`.
- `PdfLinearization? Linearization`: the linearization (fast web view) of the file as it was opened, or `null` when the
  file is not linearized; cached (see *Linearization*).
- `PdfViewerPreferences ViewerPreferences`, `PdfPageLayout PageLayout { get; set; }`, and `PdfPageMode PageMode { get;
  set; }`: the live, typed view of the catalog's viewer preferences (never `null`; `IsPresent` is false without the
  dictionary; every value `null` when the file does not say), and the layout and the opening panel, not nullable, with
  the defaults `SinglePage` and `UseNone`; all are set by writing the catalog entry (see *Viewer Preferences, Page
  Layout and Page Mode*).
- `PdfPageLabels PageLabels`, `string GetPageLabel(int pageIndex)`, and `bool TryGetPageIndex(string label, out int
  pageIndex)`: the page label snapshot (never `null`; `IsPresent` is false without labels), the label of a page (the
  decimal page number without labels), and the first page that has a label (see *Page Labels*).
- `PdfOutline Outline`: the outline (bookmarks) snapshot, never `null` (see *Reading the Outline*).
- `void Dispose()`: releases the file data and the cached objects.

### PdfPage

`public sealed class PdfPage`: one page with its effective attributes.

- `int Index`: the zero-based position of the page.
- `string Label`: the label of the page as a viewer shows it (see *Page Labels*); the decimal page number without
  labels.
- `PdfObjectId? ObjectId`: the identifier of the page object, or `null` for a direct page dictionary.
- `PdfDictionary Dictionary`: the page dictionary as stored, without inherited entries.
- `PdfRectangle MediaBox { get; set; }` and `PdfRectangle CropBox { get; set; }`: the effective page boundaries;
  setting writes the page's own entry.
- `int Rotation { get; set; }`: the effective clockwise rotation, 0, 90, 180, or 270; settable to any multiple of 90.
- `PdfDictionary Resources`: the effective resource dictionary; once a content builder registers a resource, the
  page's own direct dictionary (an inherited or shared indirect one is copied first, so other pages are unchanged).
- `IReadOnlyList<PdfStream> GetContentStreams()`: the content streams in order.
- `PdfReadResult<IReadOnlyList<PdfStream>, PdfIssue> ReadContentStreams()`: the same, with an
  `InvalidPageContents` issue for each `/Contents` entry that is skipped (dangling, not a stream, or not loadable).
- `byte[] GetContentData(long? maxBytes = null)`: the decoded content streams, joined; the limit on the joined size
  is 64 MiB unless given (`PdfFormatException` beyond it).
- `List<PdfContentOperation> GetContentOperations(long? maxBytes = null)`: the content parsed into an editable list,
  with the size limit given or 64 MiB.
- `PdfReadResult<List<PdfContentOperation>, PdfContentIssue> ReadContentOperations(long? maxBytes = null)`: the same,
  with the issues the parser found.
- `PdfContentBuilder BeginContent(PdfContentPlacement placement = PdfContentPlacement.Append)`: begins building
  content that `Finish` appends after the existing content (isolated in `q` and `Q`) or uses to replace it.
- `void SetContent(ReadOnlySpan<byte> content)`: replaces the content with raw content-stream bytes.
- `void SetContent(IEnumerable<PdfContentOperation> operations)`: replaces the content with the operations.
- `void AppendContent(ReadOnlySpan<byte> content)`: adds raw content-stream bytes after the existing content.
- `PdfMatrix DisplayTransform`, `double DisplayWidth`, and `double DisplayHeight`: the transformation from page space
  to display space and the size of the displayed page, in default user space units (`/UserUnit` is not applied).
- `double UserUnit` and `PdfMatrix GetDisplayTransform(bool applyUserUnit)`: the page's `/UserUnit` (1.0 when missing
  or invalid; not inherited), and the display transformation, scaled by it when `applyUserUnit` is `true`; the physical
  size of the displayed page is `DisplayWidth * UserUnit / 72` inches wide.
- `PdfPoint ToDisplay(double x, double y)` and `PdfDisplayRectangle ToDisplay(PdfQuadrilateral
  quadrilateral)` (a `PdfRectangle` converts): map page-space positions to display space.
- `IReadOnlyList<PdfAnnotation> GetAnnotations()` and
  `PdfReadResult<IReadOnlyList<PdfAnnotation>, PdfIssue> ReadAnnotations()`: the annotations of the page, the second
  with a `PdfIssue` (kind `AnnotationDefect`) for each skipped entry.
- `PdfReference AddLinkAnnotation(PdfRectangle rectangle, Uri uri, string? contents = null,
  IReadOnlyList<PdfQuadrilateral>? quadPoints = null)` and `PdfReference AddLinkAnnotation(PdfRectangle rectangle,
  PdfDestinationTarget destination, string? contents = null, IReadOnlyList<PdfQuadrilateral>? quadPoints = null)`: add a
  link annotation that opens a URI or goes to a destination (a page with a view, or a named destination, see *Named
  Destinations and Links to Them*), and return its reference (see *Writing Tagged PDF*).
- `PdfTextAnnotation AddTextAnnotation(...)`, `PdfFreeTextAnnotation AddFreeTextAnnotation(...)`, and
  `PdfTextMarkupAnnotation AddHighlightAnnotation(...)`, `AddUnderlineAnnotation(...)`, `AddStrikeOutAnnotation(...)`,
  and `AddSquigglyAnnotation(...)`: add notes, free text, and text markups with replies, review states, and popups,
  and return them as typed annotations (see *Adding Review Annotations*).

`public enum PdfContentPlacement`: `Append` or `Replace`.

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
- `PdfTrapped? Trapped { get; set; }`: the `/Trapped` name (`PdfTrapped.False`, `True`, or `Unknown`); older boolean and
  text values read too, an unrecognized value reads as `null`, and `null` removes the entry.
- `PdfDictionary Dictionary`: the underlying dictionary, for entries that are not text.
- `string? FindText(string key)`: the decoded text of any text entry, a date as the text it is stored as; `null` when
  the entry is absent or not a string.
- `IReadOnlyDictionary<string, string> GetCustomEntries()`: the custom text entries (those without a property), in
  file order.
- `void SetCustomEntry(string key, string? value)`: sets a custom entry as text, or removes it with `null`; one of the
  nine entries with a property (including `Trapped`) is refused with `ArgumentException`.

`public enum PdfTrapped`: `False`, `True`, and `Unknown`, the values of the `/Trapped` entry.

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
- `IReadOnlyList<PdfObjectId> DefinedObjects`: the objects the revision's cross-reference section marks in use, by
  object number; for an update, the objects it added or changed.
- `IReadOnlyList<int> FreedObjectNumbers`: the object numbers the revision's cross-reference section marks free.

### PdfEncryptionInfo

`public sealed class PdfEncryptionInfo`: the encryption details of an opened document, from `PdfDocument.Encryption`
(see *Encryption Details*): `Filter`, `SubFilter`, `Version`, `Revision`, `KeyLengthBits`, `Algorithm`, `StringMethod`,
`StreamMethod`, `EmbeddedFileMethod`, `EncryptMetadata`, `Permissions`, `RawPermissions`, and `Credential`. The
enumerations are `PdfEncryptionAlgorithm` (`None`, `Rc4`, `Aes128`, `Aes256`), `PdfCryptMethod` (`None`, `Rc4`,
`AesV2`, `AesV3`), `PdfPermissions` (flags: `Print`, `Modify`, `Copy`, `Annotate`, `FillForms`, `AccessibilityExtract`,
`Assemble`, `HighQualityPrint`), and `PdfEncryptionCredential` (`EmptyUserPassword`, `UserPassword`, `OwnerPassword`).
Instances are immutable.

### PdfSaveOptions and PdfSaveResult

`public sealed record PdfSaveOptions`: the choices that control a save; set with object initializers
(`PdfSaveOptions.Default` is the default, and an undefined value or a null tracked collection throws when it is set).

- `PdfSaveMode Mode`: `Full` (default) or `Incremental`.
- `PdfCrossReferenceFormat CrossReferenceFormat`: `Table` (default) or `Stream`; full saves only.
- `bool UseObjectStreams`: packs objects into object streams; needs `Stream`; full saves only.
- `bool CompressStreams`: Flate-compresses unfiltered streams; `true` by default.
- `bool RemoveEncryption`: allows a decrypted copy of an encrypted document; full saves only.
- `PdfEncryptionOptions? Encryption`: encrypts the written file (see *Encrypting Documents*); `null` by default; full
  saves only.
- `IReadOnlyCollection<PdfObject> TrackedObjects`: values whose written positions are reported.

`public sealed class PdfSaveResult`: what a save wrote.

- `long Length`, `long StartOffset`, and `long CrossReferenceOffset`: the size of the output, its first new byte, and
  its new cross-reference section.
- `bool HasNewRevision`: whether a revision was written; `false` for an incremental save without changes.
- `IReadOnlyList<PdfByteRange> GetPositions(PdfObject trackedObject)`: where a tracked value was written.

`public readonly record struct PdfByteRange(long Offset, long Length)`: a range of bytes in the output.

### PdfContentBuilder

`public sealed class PdfContentBuilder`: a checked, fluent builder of the content of a page or form XObject, obtained
from `PdfPage.BeginContent` or `PdfFormXObject.BeginContent`. Every drawing method returns the builder.

- `bool IsFinished`, `int StateDepth` (the `SaveState` calls not yet restored), and `bool InTextObject`.
- `PdfUnmappableCharacterHandling UnmappableCharacters { get; set; }`: substitution (the default) or an exception
  for characters the font cannot encode.
- Graphics state: `SaveState()`, `RestoreState()`, `Transform(PdfMatrix)`, `Translate(tx, ty)`, `Scale(sx, sy)`,
  `Rotate(degrees)`, `SetLineWidth(width)`, `SetLineCap(PdfLineCap)`, `SetLineJoin(PdfLineJoin)`,
  `SetMiterLimit(limit)`, `SetDashPattern(IReadOnlyList<double> dashes, double phase)`,
  `SetGraphicsState(PdfExtGState)` (opacity, blend mode, and soft mask), `SetFillColor(PdfColor)`, and
  `SetStrokeColor(PdfColor)`.
- Gradients: `PaintShading(PdfShading)` (over the clipping path, page level only), and `SetFillShading(PdfShading,
  PdfMatrix? matrix = null)` and `SetStrokeShading(PdfShading, PdfMatrix? matrix = null)` (a shading as the fill or
  stroke color; `matrix` maps the shading to the default coordinate system of the page or form; refused for a shading
  with stop opacity).
- Patterns: `SetFillPattern(PdfTilingPattern, PdfMatrix? matrix = null)` and `SetStrokePattern(PdfTilingPattern,
  PdfMatrix? matrix = null)` (a tiling pattern as the fill or stroke color; `matrix` maps the pattern to the default
  coordinate system of the page or form, after the pattern's own matrix).
- Paths: `MoveTo(x, y)`, `LineTo(x, y)`, `CurveTo(x1, y1, x2, y2, x3, y3)`, `CurveToFromCurrent(x2, y2, x3, y3)`,
  `CurveToEnd(x1, y1, x3, y3)`, `ClosePath()`, `Rectangle(x, y, width, height)`,
  `RoundedRectangle(x, y, width, height, radius)`, `Ellipse(centerX, centerY, radiusX, radiusY)`, and
  `Circle(centerX, centerY, radius)`.
- Painting and clipping: `Stroke()`, `CloseAndStroke()`, `Fill(PdfFillRule rule = NonZeroWinding)`,
  `FillAndStroke(rule)`, `CloseFillAndStroke(rule)`, `EndPath()`, and `Clip(rule)`.
- Text: `BeginText()`, `EndText()`, `SetFont(PdfFont font, double size)`, `SetCharacterSpacing`, `SetWordSpacing`,
  `SetHorizontalScaling(percent)`, `SetTextLeading`, `SetTextRenderingMode(PdfTextRenderingMode)`, `SetTextRise`,
  `MoveText(tx, ty)`, `MoveTextAndSetLeading(tx, ty)`, `SetTextMatrix(PdfMatrix)`, `NextLine()`,
  `ShowText(string text, bool kerning = false)`, `ShowText(params ReadOnlySpan<PdfTextItem> items)`,
  `NextLineShowText(string)`, `NextLineShowText(double wordSpacing, double characterSpacing, string text)`, and
  `ShowGlyphs(PdfGlyphRun run)` (embedded fonts only).
- Images and forms: `DrawImage(PdfImage)`, `DrawImage(PdfImage, x, y, width, height)`, `DrawForm(PdfFormXObject)`,
  and `DrawForm(PdfFormXObject, x, y)`.
- Marked content: `BeginMarkedContent(PdfName tag)`, `BeginMarkedContent(PdfName tag, PdfDictionary properties)`,
  `BeginMarkedContent(PdfName tag, int mcid)`, and `EndMarkedContent()`.
- Tagged PDF: `PdfMarkedContentScope Tag(PdfStructureElementBuilder element)` (tags the drawing until the scope is
  disposed as content of the element, with the next marked-content identifier of the page or form) and
  `PdfMarkedContentScope Artifact(PdfArtifactType? type = null, PdfArtifactSubtype? subtype = null,
  PdfRectangle? boundingBox = null, PdfArtifactEdges attached = None)` (marks the drawing as an artifact); see
  *Writing Tagged PDF*. `PdfMarkedContentScope` is `IDisposable`: disposing it ends the sequence.
- `void Finish()`: checks that the content is complete and stores it; once only.

The enumerations: `PdfLineCap` (`Butt`, `Round`, `ProjectingSquare`), `PdfLineJoin` (`Miter`, `Round`, `Bevel`),
`PdfFillRule` (`NonZeroWinding`, `EvenOdd`), and `PdfTextRenderingMode` (`Fill`, `Stroke`, `FillStroke`, `Invisible`,
`FillClip`, `StrokeClip`, `FillStrokeClip`, `Clip`).

### PdfColor, PdfMatrix, and PdfTextItem

`public readonly record struct PdfColor`: a device color.

- `static PdfColor FromGray(double gray)`, `FromRgb(double r, double g, double b)`, `FromRgbBytes(byte r, byte g,
  byte b)`, and `FromCmyk(double c, double m, double y, double k)`: components from 0 to 1 (0 to 255 for bytes).
- `static PdfColor Black` and `White`; `PdfDeviceColorSpace Space` (`DeviceGray`, `DeviceRgb`, or `DeviceCmyk`) and
  `IReadOnlyList<double> Components`.

`public readonly record struct PdfMatrix`: a transformation matrix `[a b c d e f]`.

- `PdfMatrix(double a, double b, double c, double d, double e, double f)` and `double A` to `F`.
- `static PdfMatrix Identity`, `Translation(tx, ty)`, `Scaling(sx, sy)`, and `Rotation(degrees)`.
- `PdfMatrix Multiply(PdfMatrix other)`: this matrix, then the other; `PdfPoint Transform(x, y)`.

`public readonly record struct PdfTextItem`: a text or an adjustment of `ShowText(params ReadOnlySpan<PdfTextItem>)`,
converted implicitly from a `string` or a `double`, or made with `PdfTextItem.FromString(text)` and
`PdfTextItem.FromDouble(adjustment)`; `bool IsText`, `string? Text`, and `double Adjustment`.

### PdfFont and PdfStandardFont

`public abstract class PdfFont`: a font that content can show text with.

- `string BaseFontName`: the PostScript name, for example `Helvetica-Bold`.
- `PdfFontMetrics Metrics`: `Ascent`, `Descent`, `CapHeight`, `XHeight`, `BoundingBox`, `ItalicAngle`,
  `IsFixedPitch`, `UnderlinePosition`, and `UnderlineThickness`, in 1/1000 of the font size.
- `bool CanEncode(string text)`: whether every character can be encoded.
- `byte[] Encode(string text, PdfUnmappableCharacterHandling handling = Substitute)`: the character codes.
- `double MeasureWidth(string text, double fontSize, bool kerning = false)`: the width in points.
- `double GetKerning(int leftCodePoint, int rightCodePoint, double fontSize)`: the kerning adjustment of a pair of
  characters in points (negative tightens), the value `MeasureWidth` adds for the pair.
- `double[] GetAdvances(string text, double fontSize, bool kerning = false)`: the advance of each Unicode scalar value,
  including the kerning adjustment that follows it; the sum equals `MeasureWidth` up to rounding.
- `double GetLineHeight(double fontSize)`: the ascent-to-descent height in points.

`public sealed class PdfStandardFont : PdfFont`: one of the 14 standard fonts.

- `static PdfStandardFont Helvetica`, `HelveticaBold`, `HelveticaOblique`, `HelveticaBoldOblique`, `TimesRoman`,
  `TimesBold`, `TimesItalic`, `TimesBoldItalic`, `Courier`, `CourierBold`, `CourierOblique`, `CourierBoldOblique`,
  `Symbol`, and `ZapfDingbats`.
- `static PdfStandardFont Get(PdfStandardFontName name)` and `PdfStandardFontName Name`, and `static bool
  TryGetByName(string name, out PdfStandardFont? font)`, which finds the standard font that a font name refers to,
  directly or through a common alias (`Arial,Bold` and `Helvetica,Bold` are `HelveticaBold`); a subset tag such as
  `ABCDEF+` is not removed, so strip it first.

`public enum PdfUnmappableCharacterHandling`: `Substitute` or `Throw`.

### PdfEmbeddedFont

`public sealed class PdfEmbeddedFont : PdfFont`: a TrueType or OpenType font embedded in the documents that use it.

- `static PdfEmbeddedFont Load(string path, int faceIndex = 0)`, `Load(Stream stream, int faceIndex = 0)`,
  and `Load(ReadOnlySpan<byte> data, int faceIndex = 0)` (a `byte[]` converts): load and check a
  font, or a face of a collection; throw `PdfFormatException`, `PdfUnsupportedFeatureException`, or
  `PdfFontLicenseException`.
- `static int GetFaceCount(ReadOnlySpan<byte> data)`: 1 for a single font, the number of faces for a collection.
- `PdfFontOutlineFormat OutlineFormat` (`TrueType` or `Cff`), `int GlyphCount`, `int UnitsPerEm` (16 to 16384),
  `int Weight`, and `bool IsSubsettable`.
- `bool TryGetGlyphId(int codePoint, out int glyphId)`: the glyph of a character, `false` for `.notdef`.
- `double GetAdvanceWidth(int glyphId)`: the rounded width in 1/1000 of the font size.
- `double GetGlyphKerning(int leftGlyphId, int rightGlyphId, double fontSize)`: the kerning adjustment of a pair of
  glyphs in points (negative tightens), the value `GetKerning` gives for the characters that map to them.

### PdfGlyphRun and PdfPoint

`public sealed class PdfGlyphRun`: a shaped run of glyphs for `PdfContentBuilder.ShowGlyphs`, checked when created and
immutable.

- `PdfGlyphRun(IReadOnlyList<int> glyphIds, string? text = null, IReadOnlyList<int>? clusters = null,
  IReadOnlyList<double>? advances = null, IReadOnlyList<PdfPoint>? offsets = null)`: glyph IDs from 0 to 65535,
  and per glyph a cluster start (a UTF-16 index in `text`), an advance, and an offset in 1/1000 of the font size;
  invalid combinations throw argument exceptions.
- `IReadOnlyList<int> GlyphIds`, `string? Text`, `IReadOnlyList<int>? Clusters`, `IReadOnlyList<double>? Advances`,
  `IReadOnlyList<PdfPoint>? Offsets`, `int Count`, and `const int MaxClusterTextLength` (256).

`public readonly record struct PdfPoint(double X, double Y)`: a point or displacement: a position on a page, a corner of
a `PdfQuadrilateral`, the origin or advance of a glyph, or (as in `PdfGlyphRun.Offsets`) the displacement of one glyph,
right and up, in 1/1000 of the font size. It converts implicitly to and from the tuple `(double X, double Y)` and
deconstructs (`var (x, y) = point;`).

### PdfImage

`public sealed class PdfImage`: an image that content can draw.

- `static PdfImage FromJpeg(ReadOnlySpan<byte> data)` and `FromJpeg(Stream stream)` (a `byte[]` converts): a JPEG,
  embedded unchanged.
- `static PdfImage FromPng(ReadOnlySpan<byte> data)` and `FromPng(Stream stream)` (a `byte[]` converts): a gray, RGB,
  or palette PNG that is not interlaced, its image data embedded without decoding (see *Accepted PNG Subset*); a PNG
  that would need its pixels decoded throws `PdfUnsupportedFeatureException` with the code `image.png-alpha`,
  `image.png-interlaced`, or `image.png-palette-transparency`.
- `static PdfImage FromPixels(ReadOnlySpan<byte> pixels, int width, int height, PdfPixelFormat format)`: a raw
  buffer in `PdfPixelFormat.Gray8`, `Rgb24`, or `Rgba32`.
- `static PdfImage FromPixels(ReadOnlySpan<byte> pixels, int width, int height, PdfPixelFormat format,
  ReadOnlySpan<byte> alpha)`: a raw `Gray8` or `Rgb24` buffer with a separate buffer of one alpha byte per pixel.
- `int Width`, `int Height`, `int BitsPerComponent` (1, 2, 4, 8, or 16), `PdfImageColorSpace ColorSpace`
  (`DeviceGray`, `DeviceRgb`, `DeviceCmyk`, or `Indexed`), `bool HasAlpha` (a soft mask, pixel images only), and
  `bool HasColorKeyMask` (PNG images only).

### PdfFormXObject, PdfExtGState, and PdfTransparencyGroup

`public sealed class PdfFormXObject`: reusable content, created by `PdfDocument.CreateFormXObject`.

- `PdfRectangle BoundingBox`, `PdfMatrix Matrix`, and `PdfTransparencyGroup? Group`.
- `PdfContentBuilder BeginContent()`: begins its content; once only.
- `bool IsFinished` and `PdfReference? Reference`: whether, and where, the form was added to the document.

`public sealed record PdfExtGState`: opacity, blend mode, and soft mask, set with object initializers.

- `double? FillAlpha` and `double? StrokeAlpha`: from 0 to 1.
- `PdfBlendMode? BlendMode`: `Normal`, `Multiply`, `Screen`, `Overlay`, `Darken`, `Lighten`, `ColorDodge`,
  `ColorBurn`, `HardLight`, `SoftLight`, `Difference`, `Exclusion`, `Hue`, `Saturation`, `Color`, or `Luminosity`.
- `PdfSoftMaskDefinition? SoftMask`: a soft mask, or `PdfSoftMaskDefinition.None` to clear it; compared by instance.

`public sealed record PdfTransparencyGroup`: the transparency group of a form, set with object initializers.

- `PdfDeviceColorSpace? ColorSpace`, `bool IsIsolated`, and `bool IsKnockout`.

### PdfSoftMaskDefinition and PdfSoftMaskOptions

`public sealed class PdfSoftMaskDefinition`: a soft mask for the graphics state, immutable and thread-safe as far as its
callback is. It is set with `PdfExtGState.SoftMask` and applied with `PdfContentBuilder.SetGraphicsState`.

- `static PdfSoftMaskDefinition None`: clears the mask in effect (`/SMask /None`).
- `static PdfSoftMaskDefinition Alpha(PdfRectangle boundingBox, Action<PdfContentBuilder> draw)`: the mask is the
  opacity that the group paints. The callback follows the rules of the callback of a tiling pattern (at most once per
  document unless it throws, with a builder that PdfKit finishes; when it throws, the exception propagates from
  `SetGraphicsState` and what it added through its builder is discarded, except for the object numbers it used and
  glyphs shown with a font that was already in the document).
- `static PdfSoftMaskDefinition Luminosity(PdfRectangle boundingBox, Action<PdfContentBuilder> draw,
  PdfSoftMaskOptions? options = null)`: the mask is the luminosity of the group over its backdrop.
- `bool IsNone`, `PdfSoftMaskSubtype? Subtype` (`null` for `None`), `PdfRectangle BoundingBox`, and
  `PdfSoftMaskOptions Options`.

`public sealed record PdfSoftMaskOptions`: the options of a luminosity mask, with `static PdfSoftMaskOptions Default`,
`PdfDeviceColorSpace ColorSpace` (`DeviceGray` by default), and `PdfColor? Backdrop` (`null` for black).

### PdfShading, PdfGradientStop, and PdfShadingOptions

`public sealed class PdfShading`: an axial or radial gradient, immutable and thread-safe. It is painted with
`PdfContentBuilder.PaintShading` or used as a color with `SetFillShading` and `SetStrokeShading`.

- `static PdfShading Axial(PdfPoint start, PdfPoint end, IEnumerable<PdfGradientStop> stops, PdfShadingOptions? options
  = null)`: a gradient along the line between two points.
- `static PdfShading Radial(PdfPoint startCenter, double startRadius, PdfPoint endCenter, double endRadius,
  IEnumerable<PdfGradientStop> stops, PdfShadingOptions? options = null)`: a gradient between two circles (the start
  circle is the focal point of SVG).
- `PdfShadingKind Kind` (`Axial` or `Radial`), `PdfPoint Start`, `PdfPoint End`, `double StartRadius`,
  `double EndRadius` (0 for an axial shading), `IReadOnlyList<PdfGradientStop> Stops`,
  `PdfDeviceColorSpace ColorSpace` (the one space all stops share), `PdfShadingOptions Options`, and
  `bool HasTransparency` (a stop opacity is below 1, so the shading can only be painted with `PaintShading`).
- The factories throw `ArgumentNullException` for null stops, `ArgumentOutOfRangeException` for coordinates that are
  not finite and radii that are negative or not finite, and `ArgumentException` for fewer than two stops, a null
  stop, decreasing offsets, stops of different color spaces, coincident points, equal circles, and two radii of 0.

`public sealed record PdfGradientStop`: `PdfGradientStop(double offset, PdfColor color, double opacity = 1)` with
`double Offset`, `PdfColor Color`, and `double Opacity`; the offset and the opacity are checked to lie between 0 and 1
(`ArgumentOutOfRangeException`).

`public sealed record PdfShadingOptions`: `static PdfShadingOptions Default`, `bool ExtendStart`, and `bool ExtendEnd`
(both `true` by default, the SVG spread method `pad`).

`public enum PdfShadingKind`: `Axial` and `Radial`.

### PdfTilingPattern and PdfTilingPatternOptions

`public sealed class PdfTilingPattern`: a colored tiling pattern, immutable and thread-safe as far as its callback is.
It is used as a color with `PdfContentBuilder.SetFillPattern` and `SetStrokePattern`.

- `static PdfTilingPattern Colored(PdfRectangle boundingBox, Action<PdfContentBuilder> draw, PdfTilingPatternOptions?
  options = null)`: a pattern whose cell, the rectangle `boundingBox` in pattern space, is drawn by `draw`. The callback
  is called at most once per document (again at the next use when it throws), when the pattern is first used, with a
  builder that PdfKit finishes; the cell
  has resources of its own and cannot be tagged. When the callback throws, the exception propagates from the method
  that used the pattern, and the objects and cache entries the callback added through its builder (nested patterns and
  masks that succeeded included) are discarded, so an incremental save does not write them; the object numbers they
  used stay unused, and glyphs shown with a font that was already in the document stay in its subset. It throws
  `ArgumentNullException` for a null callback and
  `ArgumentException` for a cell with no area.
- `PdfRectangle BoundingBox`, `double XStep`, `double YStep` (the cell's width and height unless the options say
  otherwise), and `PdfMatrix Matrix`.

`public sealed record PdfTilingPatternOptions`: `static PdfTilingPatternOptions Default`, `double? XStep` and
`double? YStep` (a finite number greater than zero, or `null` for the size of the cell; `ArgumentOutOfRangeException`
otherwise), and `PdfMatrix Matrix` (the SVG `patternTransform`; the identity by default).

### PdfContentOperation, PdfContentParser, and PdfContentIssue

`public sealed class PdfContentOperation`: one operation of content, immutable.

- `PdfContentOperation(string @operator, params ReadOnlySpan<PdfObject> operands)`: an operator of 1 to 64 characters
  and up to 4,096 direct operands.
- `static PdfContentOperation CreateInlineImage(PdfDictionary parameters, ReadOnlyMemory<byte> data)`: an inline image.
- `string Operator`, `IReadOnlyList<PdfObject> Operands`, `bool IsInlineImage`, `PdfDictionary? InlineImageParameters`,
  `ReadOnlyMemory<byte> InlineImageData`, and `int Offset` (-1 for a created operation).
- `PdfDictionary GetExpandedInlineImageParameters()`: the inline image parameters with full keys and names.
- `static byte[] Serialize(IEnumerable<PdfContentOperation> operations)`: the operations in the content syntax.

`public sealed class PdfContentParser`: a tolerant parser of content.

- `static List<PdfContentOperation> Parse(ReadOnlyMemory<byte> content)`, `Parse(PdfStream stream, IPdfObjectResolver?
  resolver)`, and `static PdfReadResult<List<PdfContentOperation>, PdfContentIssue> ParseWithIssues(ReadOnlyMemory<byte>
  content)`.
- `PdfContentParser(ReadOnlyMemory<byte> content)`, `IEnumerable<PdfContentOperation> ReadOperations()` (once), and
  `IReadOnlyList<PdfContentIssue> Issues`.

`public sealed record PdfContentIssue(PdfContentIssueKind Kind, string Message, int Offset, int OperationIndex) :
IPdfIssue`: a problem found in content, with `PdfIssueSeverity Severity`, `int? PageIndex`, `PdfObjectId? ObjectId`
(from `Location`), and `string Code` (the stable code of the reason, finer than the kind where it is known; see
*Error Codes*), `string? ResourceCategory` and `PdfName? ResourceName` on the issues about a named resource,
`PdfContentLocation? Location` when the interpreter found it, `PdfDocumentFont? Font` and
`PdfName? FontResourceName` on the summary of a font's defects, and `string? LimitName` and `long? LimitValue` on the
issues that name a limit. `PdfContentIssueKind`:
`SyntaxError`, `UnexpectedToken`, `OperandsWithoutOperator`, `TooManyOperands`, `OperatorTooLong`,
`InlineImageEndNotFound`, `UnknownOperator`, `OperandMismatch`, `OperatorOutOfContext`, `UnbalancedRestore`,
`StateDepthExceeded`, `UnbalancedMarkedContent`, `MissingResource`, `FontError`, `RecursiveForm`,
`RecursionDepthExceeded`, `OperationLimitReached`, `UnreadableContent`, and `IssueLimitReached`.

### PdfContentInterpreter and PdfInterpreterOptions

`public sealed class PdfContentInterpreter`: runs content into a device.

- `PdfContentInterpreter(PdfContentDevice device, PdfInterpreterOptions? options = null, PdfInterpreterCache? cache =
  null)` (a cache shares the decoded fonts with other interpreters; `null` gives the interpreter its own) and
  `PdfInterpreterOptions Options`.
- `void Run(PdfPage page, PdfMatrix? initialTransform = null, CancellationToken cancellationToken = default)`: runs a
  page; a `null` transformation is the identity.
- `void Run(IReadOnlyList<PdfContentOperation> operations, PdfDictionary? resources, IPdfObjectResolver resolver,
  PdfMatrix? initialTransform = null, CancellationToken cancellationToken = default)`: runs a list of operations.
- `void RunForm(PdfStream form, IPdfObjectResolver resolver, PdfMatrix? initialTransform = null, PdfDictionary?
  inheritedResources = null, CancellationToken cancellationToken = default)`: runs a form XObject; a form without
  `/Resources` uses `inheritedResources`.

`PdfRunStatistics Statistics`: what the latest run charged to each counted limit (see *Render-wide Budgets*).

`public sealed class PdfInterpreterCache`: the decoded fonts that interpreters share; a parameterless constructor and
nothing else. Not thread-safe: one cache per thread.

`public sealed class PdfInterpreterBudget`: the limits of a whole render, shared by interpreters through
`PdfInterpreterOptions.SharedBudget`. Thread-safe. `PdfInterpreterBudget(PdfInterpreterOptions limits)` takes the
limits of the options as totals; `PdfInterpreterBudget(long maxContentBytes = long.MaxValue, long maxContentValues =
long.MaxValue, long maxFontBytes = long.MaxValue, long maxOperations = long.MaxValue, long maxGlyphs = long.MaxValue,
long maxImages = long.MaxValue, long maxShadings = long.MaxValue, long maxPathSegments = long.MaxValue)` takes explicit
totals. `PdfRunStatistics Limits`, `Consumed`, and `Remaining`.

`public readonly record struct PdfRunStatistics(long ContentBytes, long ContentValues, long FontBytes, long Operations,
long Glyphs, long Images, long Shadings, long PathSegments)`: exact counts of the work charged to the limit of the same
name.

`public sealed record PdfInterpreterOptions`: `static Default`, `bool SkipInvisibleText`, `bool InterpretType3Glyphs`
(`true`), `bool ReportOperations` (`true`), `int MaxStateDepth` (256), `int MaxFormDepth` (32), `int MaxType3Depth` (4),
`long MaxOperations` (50,000,000), `long MaxGlyphs` (1,000,000), `long MaxImages` (100,000), `long MaxShadings`
(100,000), `long MaxPathSegments` (10,000,000), `int MaxIssues` (10,000), `long MaxContentBytes` (67,108,864),
`long MaxContentValues` (8,388,608), `long MaxFontBytes` (268,435,456), `PdfInterpreterBudget? SharedBudget` (`null`),
and `bool ResetGroupTransparency` (`true`: the content of a transparency group form starts with alpha 1, blend mode
Normal, and no soft mask).

### PdfContentDevice and Its Events

`public abstract class PdfContentDevice`: the receiver of the interpreter's events; every event method is virtual and
does nothing. `protected void RequestStop()` asks the interpreter to stop the current run before its next operation or
glyph; every open content run still ends, no issue is reported, and the next run starts afresh.

- `BeginContent(in PdfContentScopeEvent e)` and `EndContent(in PdfContentScopeEvent e)`: `Scope`, `Matrix`,
  `BoundingBox`, `Group`, and `InvokingState` (the state at the invoking operator before a transparency group resets
  it; `null` for the content a run starts with).
- `ShowGlyph(in PdfGlyphEvent e)`: `Font`, `Bytes`, `Code`, `CodeLength`, `Unicode`, `Cid`, `GlyphId`, `GlyphName`,
  `FontSize`, `Width`, `TextRenderingMatrix`, `Origin`, `Advance`, `Quad`, `Bounds`, `RenderingMode`, `IsInvisible`,
  `IsVertical`, `IsType3`, and `IndexInOperation`.
- `PaintPath(in PdfPathEvent e)`: `Path`, `IsFilled`, `FillRule`, `IsStroked`, and `IsClosed`.
- `Clip(in PdfClipEvent e)`: `Path`, `FillRule`, `Kind` (`PdfClipKind`: `Path`, `FormBoundingBox`, or `Text`), and
  `Glyphs` (`IReadOnlyList<PdfGlyphEvent>?`: the glyphs of a text clip, `null` for other kinds).
- `PaintImage(in PdfImageEvent e)`: `Stream` (XObject) or `Operation` (inline), `Dictionary`, `ResourceName`,
  `ObjectId`, `EncodedData`, `Placement`, `Quad`, `Bounds` (the axis-aligned rectangle of `Quad` in page space), and
  `IsImageMask`; `PdfPageImage GetImage()` (the typed model of the image, read on demand: `ColorSpace`,
  `SoftMaskImage` with its `Matte`, `StencilMaskImage`, `ColorKeyMask`, and the other parameters of the page-level
  list, shared by every event of the same image dictionary; `IsDrawn` is `false`, so read where it is painted from the
  event) and `double GetVisibleFraction(PdfRectangle cropBox)` (`PdfPageImage.VisibleFraction` for this event's
  bounds and clip, with the crop box you give, normally `page.CropBox`).
- `PaintShading(in PdfShadingEvent e)`: `Shading` and `ResourceName`.
- `BeginMarkedContent`, `EndMarkedContent`, and `MarkPoint(in PdfMarkedContentEvent e)`: `Tag`, `Properties`,
  `PropertiesName`, and `Mcid`.
- `Operation(in PdfOperationEvent e)`: `Operation`, `IsKnown`, and the state before the operation.
- `AfterOperation(in PdfOperationEvent e)`: the same event after the operation ran, with the state after it and
  `IsExecuted`.
- `SaveState` and `RestoreState(in PdfStateEvent e)`: `State`, `Depth`, `IsStored`, `IsApplied`, and `Cause`
  (`PdfStateEventCause`: `Operator` or `FrameEnd`).
- `ReportIssue(PdfContentIssue issue)`: a problem in the content.

Every event also has `PdfContentLocation Location`, `PdfGraphicsState State`, and `PdfMarkedContent? MarkedContent`.

`public readonly record struct PdfContentLocation(PdfContentScope Scope, int OperationIndex)`: where an operation is;
`int[] GetPath()` gives the operation indexes from the root content. `public sealed class PdfContentScope`: `Kind`
(`PdfContentScopeKind`: `Page`, `Form`, `Type3Glyph`, or `Operations`), `Parent`, `InvokingOperationIndex`, `Depth`,
`ResourceName`, `ObjectId`, `Stream`, `Page`, `Font`, `IsTransparencyGroup`, `IsIsolated`, `IsKnockout`,
`RawGroupColorSpace` (the group's flags and color space), `Resources` (the effective resource dictionary of the content,
`PdfDictionary?`), `Resolver` (the `IPdfObjectResolver` of its document), `PdfObject? GetResource(string category,
PdfName name)` (a named resource with its reference resolved, or `null` when it is missing or unreadable; never throws
for damaged objects and reports no issue), and `GetPath()`. `public sealed class PdfMarkedContent`: an open
marked-content sequence: `Tag`, `Properties`, `PropertiesName`, `Mcid`, `NearestMcid`, `Parent`, `Depth`, and
`Location`.

### PdfGraphicsState, PdfColorState, and PdfPath

`public sealed record PdfGraphicsState`: the graphics state, immutable; `static Initial`, `Transform`, `LineWidth`,
`LineCap`, `LineJoin`, `MiterLimit`, `Dash` (`PdfDashPattern`: `Lengths`, `Phase`, `IsSolid`, and `static Solid`, the
pattern `[] 0` that is the initial value), `RenderingIntent`,
`Flatness`, `FillColor`, `StrokeColor`, `CharacterSpacing`, `WordSpacing`, `HorizontalScaling`, `Leading`, `Font`,
`FontSize`, `FontResourceName`, `TextRenderingMode`, `IsTextInvisible`, `TextRise`, `StrokeAlpha`, `FillAlpha`,
`BlendMode`, `SoftMask` (the raw soft-mask dictionary), `SoftMask` (`PdfSoftMask?`: the soft mask with its
`Transform` at `gs` time, `Dictionary`, `Subtype` (`PdfSoftMaskSubtype`: `Unknown`, `Alpha`, `Luminosity`), `Group`,
`Backdrop`, and `TransferFunction`), `AlphaIsShape`, `TextKnockout`, `StrokeAdjustment`, `StrokeOverprint`,
`FillOverprint`, `OverprintMode`, and `LastExtGState`.

`public sealed record PdfColorState`: a color as the content states it; `ColorSpaceName`, `ColorSpace` (resolved),
`Components`, `PatternName`, `PdfObject? Pattern` (the pattern object `scn`/`SCN` selected, from the `/Pattern`
resources: a stream for a tiling pattern, a dictionary for a shading pattern; `null` otherwise), and
`double[] GetValues()`.

`public sealed class PdfPath`: a path in page space; `Segments`, `IsEmpty`, and `PdfRectangle? GetBounds()`.
`public readonly record struct PdfPathSegment`: `Kind` (`PdfPathSegmentKind`: `MoveTo`, `LineTo`, `CurveTo`,
`ClosePath`, or `Rectangle`), `Point1` to `Point4` (for a `CurveTo`, `Point1` and `Point2` are the control points and
`Point3` is the end point; for a `Rectangle` they are its four corners; a `MoveTo` or `LineTo` has `Point1` only),
`PointCount`, and `GetPoint(int index)`.

### PdfDocumentFont

`public sealed class PdfDocumentFont`: a font of an existing document, decoded for reading.

- `static PdfDocumentFont Load(PdfDictionary fontDictionary, IPdfObjectResolver resolver)` and
  `static PdfDocumentFont Fallback`.
- `PdfDocumentFontKind Kind`, `bool IsComposite`, `string BaseFontName`, `PdfStandardFontName? StandardFont`,
  `PdfDictionary Dictionary`, `PdfFontDescriptor? Descriptor`, `PdfMatrix FontMatrix`, `PdfMatrix? ProgramFontMatrix`,
  `bool IsVertical`, `bool IsSymbolic`, `PdfFontProgram? Program`, `PdfFontProgramKind? DetectedProgramKind` (the format
  the program's data has, which can differ from `Program.Kind`, the declared one), and `IReadOnlyList<PdfIssue> Issues`
(the defects found while loading; see *The Issue Model*).
- `int ReadCode(ReadOnlySpan<byte> bytes, out int length)` and
  `IReadOnlyList<PdfCharacterCode> ReadCodes(ReadOnlySpan<byte> bytes)`: split string bytes into codes
  (`PdfCharacterCode(int Code, int Length)`).
- `string? GetUnicode(int code)`, `int? GetCid(int code)`, `int? GetGlyphId(int code)`, `string? GetGlyphName(int
  code)`, `string GetUnmappedReason()` (why codes of this font have no Unicode text; never null),
  `double GetWidth(int code)`, and `(double W1, double Vx, double Vy) GetVerticalMetrics(int code)`.
- Type 3 fonts: `PdfDictionary? Type3CharProcs`, `PdfDictionary? Type3Resources`, `PdfRectangle? Type3BoundingBox`, and
  `PdfStream? GetType3CharProc(int code)`.

`public sealed record PdfFontDescriptor`: `FontName`, `FontFamily`, `Flags`, `FontBoundingBox`, `ItalicAngle`, `Ascent`,
`Descent`, `CapHeight`, `XHeight`, `StemV`, `MissingWidth`, `FontWeight`, `Dictionary`, and the flags `IsFixedPitch`,
`IsSerif`, `IsSymbolic`, `IsNonsymbolic`, and `IsItalic`. `public sealed class PdfFontProgram`: `Kind`
(`PdfFontProgramKind`: `Type1`, `TrueType`, `Type1C`, `CidFontType0C`, `OpenType`, or `Unknown`), `Stream`, and
`byte[] GetData(IPdfObjectResolver? resolver = null)` (at most 64 MiB decoded).

### PdfTextExtractor, PdfPageText, and PdfLetter

`public sealed class PdfTextExtractor : PdfContentDevice`: extracts the text of a page.

- `static PdfPageText Extract(PdfPage page, PdfTextExtractionOptions? options = null, CancellationToken
  cancellationToken = default)`: throws `OperationCanceledException` when the token is cancelled (see *Cancellation*).
- `PdfTextExtractor(PdfPage page, PdfTextExtractionOptions? options = null)` and `PdfPageText GetResult()`: for a run
  with your own interpreter.

`public sealed record PdfTextExtractionOptions`: `static Default`, `bool IncludeInvisibleText` (`true`),
`string UnmappedCharacter` (U+FFFD), `bool ApplyActualText` (`true`), `int MaxTextLength` (16,000,000), and
`int MaxIssues` (1,000), `PdfHiddenTextHandling HiddenText` (`Include`), `double MinimumVisibleFontSize` (1),
`double MinimumContrast` (1.1), and
`PdfOptionalContentContext? OptionalContent` (null), and `PdfAnnotationAppearanceKinds AnnotationAppearances` (`None`),
`bool ExpandLigatures` (`false`), and `PdfUnicodeNormalization UnicodeNormalization` (`None`; the enum is `None`, `NFC`,
and `NFKC`).
`public static class PdfTextNormalizer`: `string Normalize(string text, bool expandLigatures, PdfUnicodeNormalization
normalization)`, `string ExpandLigatures(string text)`, and `bool ContainsPrivateUse(string text)`.
`PdfHiddenTextHandling` is `Include`, `Mark`, or `Exclude`;
`PdfHiddenReasons` is the flags enum `None`, `InvisibleRenderMode`, `Transparent`, `ClippedOut`, `OutsideCropBox`,
`OptionalContentHidden`, `ZeroSize`, `SameColorAsBackground`, `Occluded`, `SoftMasked`, `BelowMinimumSize`,
`LowContrast`, `GlyphDrawsNothing`, `BlendModeUnevaluated`, and `BackdropUnknown` (8192), with the two masks `Definite`
(every reason except `SoftMasked`, `BlendModeUnevaluated`, and `BackdropUnknown`) and `Undetermined` (those three).
`PdfAnnotationAppearanceKinds` is the flags enum `None`, `Widgets`, `FreeText`,
`Stamps`, `Others`, and `All`.

`public sealed class PdfPageText`: `IReadOnlyList<PdfLetter> Letters` and `string Text`, in content order,
`bool IsTruncated`, true when a limit cut the text short (a `LimitReached` issue explains it),
`IReadOnlyList<PdfIssue> Issues`, `PdfTextStatistics Statistics`, and
`IReadOnlyList<PdfAnnotationText> AnnotationTexts` (empty unless annotation text was requested). `PdfLetter` and
`PdfPageImage` have
`PdfHiddenReasons HiddenReasons`, `bool IsHidden` (a definite reason), `IsClippedOut`, `IsOutsideCropBox`, and
`IsOptionalContentHidden`; `PdfLetter` also has `bool IsVisibilityUndetermined` (an undetermined reason and no definite
one);
`PdfLetter` and `PdfPageImage` also have `double VisibleFraction`.
`PdfTextStatistics` has `UnmappedGlyphCount`, `PrivateUseCount`, `HiddenGlyphCount` (definitely hidden glyphs),
`HiddenGlyphReasonCounts`, `UndeterminedGlyphCount` (glyphs of undetermined visibility), and
`UndeterminedGlyphReasonCounts` (read-only dictionaries, never null).
`PdfIssueKind` has the added members `HiddenText`, `OptionalContent`, `FormDefect`, and
`AnnotationAppearance`.

`public sealed class PdfAnnotationText`: `Annotation`, `AnnotationIndex`, `FieldName`, `Field`, `Text`, `Source`
(`PdfAnnotationTextSource`: `Appearance` or `FormValue`), `Rectangle`, and `DisplayRectangle`.

`PdfTextExtractor` also has
`static PdfPageText ExtractAnnotationAppearances(PdfPage page, PdfTextExtractionOptions? options = null, CancellationToken cancellationToken = default)`,
which extracts only the annotations selected by the options (see *Annotation Text*).

`public enum PdfOverlapRule` (`Center`, `HalfArea`, `Any`, `Contained`) decides when a letter is in a region (see *Text
Under a Region*). `PdfPageText` has `IReadOnlyList<PdfLetter> GetLettersIn(region, PdfOverlapRule rule = Center)` and
`string GetTextIn(region, PdfOverlapRule rule = Center)` for a `PdfQuadrilateral`, an `IReadOnlyList<PdfQuadrilateral>`,
a `PdfRectangle` (page space), and a `PdfDisplayRectangle` (display space); `PdfLetter` has `bool IsIn(region,
PdfOverlapRule rule = Center)` for a quadrilateral, a rectangle, and a list; `PdfMatrix` has `bool TryInvert(out
PdfMatrix inverse)`. `PdfTextMarkupAnnotation` has `GetMarkedLetters(PdfPageText, rule)` and `GetMarkedText`, and
`PdfLinkAnnotation` has `GetLinkLetters(PdfPageText, rule)` and `GetLinkText`.

`public sealed record PdfIssue(PdfIssueKind Kind, PdfIssueSeverity Severity, string Message) : IPdfIssue`: a problem
found while reading or extracting, with `string Code` (the stable code of the reason; for an issue made from a content
issue, that issue's code; see *Error Codes*) and optional `int? PageIndex`, `PdfContentLocation? Location`,
`PdfName? FontResourceName`, `string? FontName`, `PdfObjectId? ObjectId`, `string? LimitName`, `long? LimitValue`,
`int? Count`, and `IReadOnlyDictionary<string, string> Context` (empty by default). `public enum PdfIssueKind` (not
exhaustive): `Other`, `ContentSyntax`, `ContentOperation`, `MissingResource`, `FontDefect`, `UnreadableStream`,
`RecursiveContent`, `LimitReached`, `IssueLimitReached`, `UnmappedGlyphs`, `StructureDefect`, and the document, form,
annotation, embedded file, metadata, image, and trailer kinds listed under *The Issue Model*.
`public interface IPdfIssue`: `string Code`, `PdfIssueSeverity Severity`, `string Message`, `int? PageIndex`, and
`PdfObjectId? ObjectId`.
`public sealed record PdfReadResult<TValue, TIssue>(TValue Value, IReadOnlyList<TIssue> Issues)`.
`public enum PdfIssueSeverity` (not exhaustive): `Information`, `Warning`, and `Error`.

`public sealed record PdfLetter`: one glyph; `Text` (`null` when the font gives none), `bool HasUnicode`, `Code`, `Cid`,
`GlyphId`, `GlyphName`, `Font`, `FontName`,
`FontSize`, `PointSize`, `Origin`, `EndPoint`, `Quad`, `Bounds`, `DisplayBounds`, `Rotation`, `RenderingMode`,
`IsInvisible`, `IsVertical`, `FillColor`, `StrokeColor`, `MarkedContent`, `Mcid`, `MarkedContentTags`, `ActualText`,
`ActualTextSpan`, `Location`, `IndexInOperation`, `SourceAnnotation`, `SourceAnnotationIndex`, and `SourceFieldName`
(the annotation and form field whose appearance drew the glyph; `null` for the page's own letters).

### PdfImageExtractor and PdfPageImage

`public sealed class PdfImageExtractor : PdfContentDevice`: lists the images of a page.

- `static IReadOnlyList<PdfPageImage> Extract(PdfPage page, PdfImageExtractionOptions? options = null,
  CancellationToken cancellationToken = default)`.
- `PdfImageExtractor(PdfPage page, PdfImageExtractionOptions? options = null)`,
  `IReadOnlyList<PdfPageImage> GetResult()`, and `IReadOnlyList<PdfIssue> Issues`: the defects and limits of
  a run with your own interpreter.

`public sealed record PdfImageExtractionOptions`: `static Default` and `bool IncludeUndrawnImages` (`false`).

`public sealed class PdfPageImage`: one image; `Source` (`PdfPageImageSource`: `XObject` or `Inline`), `ResourceName`,
`ObjectId`, `Stream`, `Dictionary`, `Resources` (the resources of the content stream the image came from, or `null`),
`Width`, `Height`, `BitsPerComponent`, `RawColorSpace`, `ColorSpace` (the typed model below), `ColorSpaceName`,
`Filters`, `DecodeParms`, `IsImageMask`, `SoftMask`, `Mask`, `IsInterpolated`, `DecodeArray` (`IReadOnlyList<double>?`,
the usable `/Decode` numbers as stored), `ComponentCount` (`int?`), `Intent` (`PdfName?`), `EncodedData`, `IsDrawn`,
`Placement`, `Quad`, `Bounds`, `DisplayBounds`, `Location`, `MarkedContent`, `Mcid`, and
`PdfStreamDecodeResult Decode()`.
`bool TryExportFile(out PdfExportedImage? file, out string? reason, CancellationToken cancellationToken = default)`
wraps the compressed data of an image in a standard file container without decoding the pixels (see *Images*): it never
throws for malformed data (it throws `OperationCanceledException` when the token is canceled), and `reason` is the
stable `export.*` code (a `PdfErrorCodes` constant) that says why no file was made.

`public sealed record PdfExportedImage(ReadOnlyMemory<byte> Data, string MediaType, string Extension)`: the file that
`TryExportFile` made. `Data` is the complete file (it may share memory with the document, so do not modify it),
`MediaType` is `image/jpeg`, `image/jp2`, `image/x-jp2-codestream`, `image/png`, or `image/tiff`, and `Extension` is the
suggested extension with its dot in lower case: `.jpg`, `.jp2`, `.j2k`, `.png`, or `.tif`.

`public class PdfColorSpace` (returned by `PdfPageImage.ColorSpace`; the constructor is internal): `Family`
(`PdfColorSpaceFamily`: `Unknown`, `DeviceGray`, `DeviceRgb`, `DeviceCmyk`, `CalGray`, `CalRgb`, `Lab`, `IccBased`,
`Indexed`, `Separation`, `DeviceN`, and `Pattern`), `ComponentCount` (`int?`), and `Definition` (`PdfObject`). Its
sealed subclasses are `PdfIndexedColorSpace` (`PdfColorSpace Base`, `int HighValue`, `ReadOnlyMemory<byte> Lookup`),
`PdfIccBasedColorSpace` (`int N`, `PdfStream Profile`, `PdfColorSpace? Alternate`, `IReadOnlyList<double>? Range`,
and `byte[] GetProfileBytes()`), `PdfSeparationColorSpace` (for separation and DeviceN:
`IReadOnlyList<PdfName> Colorants`, `PdfColorSpace Alternate`, and `PdfObject RawTintTransform`, the function object as
stored, and `PdfFunction? TintTransform`, the same function as a typed model, loaded on first use), and
`PdfCalibratedColorSpace` (for CalGray, CalRGB, and Lab: `IReadOnlyList<double> WhitePoint` and
`BlackPoint`, and `IReadOnlyList<double>? Gamma`, `Matrix`, and `Range`, null where the family has none).
`PdfColorSpace` also has `int? AlternateComponentCount` and
`bool TryToAlternate(ReadOnlySpan<double> components, Span<double> alternate)`. The members of
`PdfPageImage` that complete the typed model are `PdfColorSpace? ColorSpace`, `PdfPageImage? SoftMaskImage`,
`PdfPageImage? StencilMaskImage`, `IReadOnlyList<int>? ColorKeyMask`, and `IReadOnlyList<double>? Matte`, and the
decoder inputs `int SMaskInData`, `PdfStream? JBIG2Globals`, and `byte[]? GetJbig2GlobalsBytes(long? maxBytes = null)`.

`public abstract class PdfFunction` (the constructor is internal; the sampled, exponential, stitching, and PostScript
calculator functions are internal subclasses): `int FunctionType` (0, 2, 3, or 4), `IReadOnlyList<double> Domain`,
`IReadOnlyList<double>? Range`, `int InputCount`, `int OutputCount`, `int EstimatedCost`,
`IReadOnlyList<double> Breakpoints`,
`bool Evaluate(ReadOnlySpan<double> input, Span<double> output)`,
`bool TryEvaluate(ReadOnlySpan<double> input, Span<double> output, out PdfFunctionFailure failure)`,
`static PdfFunction Load(IPdfObjectResolver resolver, PdfObject? function)` (throws `PdfException` for a function that
cannot be loaded), `static IReadOnlyList<PdfFunction> LoadAll(IPdfObjectResolver resolver, PdfObject? functions)`,
`static bool TryLoad(IPdfObjectResolver resolver, PdfObject? source, out PdfFunction? function, out PdfFunctionFailure
failure)`, and `static bool TryLoadAll(IPdfObjectResolver resolver, PdfObject? source, out IReadOnlyList<PdfFunction>?
functions, out PdfFunctionFailure failure)` (see *PDF Functions*). `public enum PdfFunctionFailure`: `None`,
`Unsupported`, `Malformed`, and `LimitExceeded`.

### PdfDisplayRectangle and PdfQuadrilateral

`public readonly record struct PdfDisplayRectangle`: a rectangle in display space;
`PdfDisplayRectangle(double x, double y, double width, double height)`, `X` and `Y` (the top-left corner), `Width`,
`Height`, `Right`, and `Bottom`.

`public readonly record struct PdfQuadrilateral`: four corners in page space; `BottomLeft`, `BottomRight`, `TopRight`,
and `TopLeft`, `static PdfQuadrilateral FromRectangle(PdfRectangle rectangle, PdfMatrix transform)`, and
`PdfRectangle GetBounds()`. A `PdfRectangle` converts implicitly to a `PdfQuadrilateral` (the same as `FromRectangle`
with the identity matrix).

### PdfAnnotation and Its Subtypes

`public class PdfAnnotation`: an annotation of a page, read-only; `Subtype`, `Dictionary`, `ObjectId`, `Index`,
`Rectangle`, `DisplayRectangle`, `Contents`, `Name`, `RawModificationDate`, `ModificationDate`, `Flags`
(`PdfAnnotationFlags`: `Invisible`, `Hidden`, `Print`, `NoZoom`, `NoRotate`, `NoView`, `ReadOnly`, `Locked`,
`ToggleNoView`, and `LockedContents`), `IsMarkup`, `Title`, `Subject`, `PopupId`, `Popup`, `InReplyToId`, `InReplyTo`,
`ReplyType`, `OptionalContent`, and `IsOptionalContentVisible`, and the appearance helper
`PdfAppearance? GetAppearance(PdfAppearanceKind kind = PdfAppearanceKind.Normal)` and
`PdfReadResult<PdfAppearance?, PdfIssue> ReadAppearance(PdfAppearanceKind kind = PdfAppearanceKind.Normal)` (see
*Appearance Streams*).

`public sealed class PdfAppearance`: `Stream`, `StreamId`, `Kind`, `IsFallback`, `State`, `BBox`, `Matrix`, `Rectangle`,
`FitMatrix`, `FormToPageMatrix`, and `TransformedBox`. `public enum PdfAppearanceKind`: `Normal`, `Rollover`, and
`Down`.

- `public sealed class PdfLinkAnnotation : PdfAnnotation`: `Action`, `Destination`, and `QuadPoints`.
- `public sealed class PdfTextMarkupAnnotation : PdfAnnotation`: `QuadPoints`.
- `public sealed class PdfPopupAnnotation : PdfAnnotation`: `ParentId`, `Parent`, and `IsOpen`.
- `public sealed class PdfTextAnnotation : PdfAnnotation`: `IsOpen`, `Icon`, `State`, and `StateModel`.
- `public sealed class PdfFreeTextAnnotation : PdfAnnotation`: `DefaultAppearance`, `RichText`, `Intent`, and
  `Justification` (`PdfTextJustification`: `Left`, `Center`, `Right`).
- `PdfAnnotation` also has `CreationDate` and `RawCreationDate`, `Replies`, and `GetReviewState()`, which returns the
  `PdfAnnotationReviewState` (`ReviewState`, `ReviewAuthor`, `ReviewTime`, `IsMarked`, `MarkedAuthor`, `MarkedTime`,
  `Author`, `ChangeTime`, and `HasState`).

A skipped `/Annots` entry is a `PdfIssue` of kind `AnnotationDefect` (see *The Issue Model*).

`PdfPage` adds review annotations and returns them as these classes (see *Adding Review Annotations*):

- `PdfTextAnnotation AddTextAnnotation(PdfRectangle rectangle, string? contents = null, PdfTextAnnotationOptions?
  options = null)`, `PdfFreeTextAnnotation AddFreeTextAnnotation(PdfRectangle rectangle, string contents,
  PdfFreeTextAnnotationOptions? options = null)`, and `PdfTextMarkupAnnotation AddHighlightAnnotation`,
  `AddUnderlineAnnotation`, `AddStrikeOutAnnotation`, and `AddSquigglyAnnotation(IEnumerable<PdfQuadrilateral>
  quadPoints, string? contents = null, PdfMarkupAnnotationOptions? options = null)`.
- `public sealed record PdfMarkupAnnotationOptions`: `static Default`, `Author`, `Subject`, `CreationDate`,
  `ModificationDate`, `Name`, `Color` (`PdfColor?`), `Opacity` (0 to 1), `InReplyTo` (a `PdfAnnotation` of the page),
  `ReplyType` (`PdfAnnotationReplyType`: `Reply` or `Group`), `IncludePopup`, and `PopupRectangle`.
- `public sealed record PdfTextAnnotationOptions`: `static Default`, `Markup` (the options above), `Icon` (`Note` by
  default), `IsOpen`, `State`, and `StateModel`.
- `public sealed record PdfFreeTextAnnotationOptions`: `static Default`, `Markup`, `Font` (`PdfFont`, Helvetica by
  default), `FontSize` (12), `TextColor` (black), `Justification`, and `BorderWidth` (1).

### PdfForm, PdfFormField, and PdfFormWidget

`PdfDocument.Form` is the `PdfForm` of the document (never null; `IsPresent` is false without `/AcroForm`).

`public sealed class PdfForm`: `Dictionary`, `Fields`, `RootFields`, `TerminalFields`, `NeedAppearances`,
`DefaultAppearance`, `Quadding`, `DefaultResources`, `SignatureFlags`, `FilledFieldCount`, `SignedFieldCount`,
`IsTruncated`, `Issues`, `PdfFormField? FindField(string fullName)`, and `PdfFormWidget? FindWidget(PdfObjectId)`.

`public sealed class PdfFormField`: `FullName`, `PartialName`, `FieldType` (`PdfFormFieldType`: `Unknown`, `PushButton`,
`CheckBox`, `RadioButton`, `Text`, `ComboBox`, `ListBox`, `Signature`), `RawFieldType`, `Flags` (`PdfFormFieldFlags`),
`Parent`, `Children`, `IsTerminal`, `ObjectId`, `Dictionary`, `RawValue`, `Value`, `SelectedValues`,
`SelectedDisplayValues`, `Options` (`PdfFormChoiceOption(ExportValue, DisplayValue)`), `HasValue`, `IsChecked`,
`ExportValue`, `RawDefaultValue`, `DefaultValue`, `AlternateName`, `MappingName`, `MaxLength`, `DefaultAppearance`,
`Quadding`, and `Widgets`.

`public sealed class PdfFormWidget`: `Field`, `Dictionary`, `ObjectId`, `Rectangle` (null when invalid), `Flags`,
`AppearanceState`, `OnState`, `IsChecked`, `ExportValue`, `NormalCaption`, `RolloverCaption`, `AlternateCaption`,
`PageIndex`, `DisplayRectangle`, and `GetAnnotation()`.

### PdfEmbeddedFiles, PdfEmbeddedFile, and PdfPortfolio

`PdfDocument.EmbeddedFiles` is the `PdfEmbeddedFiles` of the document (never null).

`public sealed class PdfEmbeddedFiles : IReadOnlyList<PdfEmbeddedFile>`: `Count`, the indexer, `Portfolio`
(`PdfPortfolio?`), `IsTruncated`, `Issues`, and `PdfEmbeddedFile? Find(string name)`.

`public sealed class PdfEmbeddedFile`: `Source` (`PdfEmbeddedFileSources`, flags `None`, `NameTree`, `Annotation`,
`Associated`), `Name`, `TreeName`, `PageIndex`, `Annotation`, `ObjectId`, `FileSpecification`, `Stream`, `Description`,
`MediaType`, `Relationship`, `Size`, `EncodedSize`, `CreationDate`, `ModificationDate`, `CheckSum`, `CollectionItem`,
`byte[] GetBytes(long? maxBytes = null)`, `Stream OpenRead()`, `bool? VerifyCheckSum()`, and `ToString()`.

`public sealed class PdfPortfolio`: `Dictionary`, `InitialDocument`, `View`, `Schema`
(`IReadOnlyList<PdfPortfolioField>`), and `SortKeys`. `public sealed record PdfPortfolioField(string Key, string? Name,
string? FieldType, int? Order, bool IsVisible, bool IsEditable)`.

`public sealed class PdfEmbeddedFileBuilder` (`PdfDocument.EmbeddedFileBuilder`, never null; see *Embedding Files*):
`PdfReference Add(string fileName, ReadOnlyMemory<byte> data, PdfEmbeddedFileOptions? options = null)` embeds a file and
returns its file specification, `bool Contains(string fileName)`, `int Count`, and `IReadOnlyCollection<string> Names`.

`public sealed record PdfEmbeddedFileOptions`: `static Default`, `MediaType` (the stream's `/Subtype`, for example
`text/markdown`), `Description`, `CreationDate`, `ModificationDate`, `PdfAssociatedFileRelationship? Relationship`
(setting it makes the file an associated file, listed in `/AF`), and `PdfPage? AssociatedPage` (lists it in the page's
`/AF` instead of the catalog's).

`public enum PdfAssociatedFileRelationship` (`/AFRelationship`): `Source` (0), `Data` (1), `Alternative` (2),
`Supplement` (3), `EncryptedPayload` (4), `FormData` (5), `Schema` (6), and `Unspecified` (7).

### PdfOutline

`public sealed class PdfOutline : IReadOnlyList<PdfOutlineItem>`: `Count` (top-level items), the indexer, `TotalCount`,
`IEnumerable<PdfOutlineItem> Descendants()`, `IsTruncated`, and `Issues`.
`public sealed class PdfOutlineItem`: `Title`, `Level`, `Children`, `PdfDestination? Destination`, `PdfAction? Action`,
`IsOpen`, `IReadOnlyList<double>? Color`, `PdfOutlineItemStyles Style`, `IsBold`, `IsItalic`, `int? PageIndex`,
`PdfDictionary Dictionary`, and `IEnumerable<PdfOutlineItem> Descendants()`.
`[Flags] public enum PdfOutlineItemStyles`: `None`, `Italic`, and `Bold`.

`public sealed class PdfOutlineBuilder` (`PdfDocument.OutlineBuilder`, never null; see *Writing an Outline*):
`PdfOutlineItemBuilder Add(string title, PdfDestinationTarget destination, bool isOpen = false, PdfOutlineItemStyles style = None)`
adds a top-level item, `IReadOnlyList<PdfOutlineItemBuilder> Items`, `int Count`, `void Replace()` (replace the existing
outline instead of appending; before the first save), and `bool ReplacesExisting`.
`public sealed class PdfOutlineItemBuilder`: `Title`, `Destination`, `Level` (1 for a top-level item), `IsOpen`,
`Style`, and `PdfColor? Color` (each of the last three settable), `Children`, and
`Add(title, destination, isOpen = false, style = None)`, which adds a child and returns it.

### PdfOptionalContent and Its Parts

`PdfDocument.OptionalContent` is the `PdfOptionalContent` of the document (never null; see *Hidden Text and Optional
Content*). `public sealed class PdfOptionalContent`: `IsPresent`, `Groups` (`IReadOnlyList<PdfOptionalContentGroup>`),
`DefaultConfiguration`, `AlternateConfigurations`, `bool IsOn(PdfOptionalContentGroup group, PdfOptionalContentContext?
context = null)`, `bool IsVisible(PdfObject? oc, PdfOptionalContentContext? context = null)`, `PdfOptionalContentGroup?
FindGroup(PdfObject? value)`, and `Issues`.

`public sealed class PdfOptionalContentGroup`: `Name`, `Intents`, `bool HasIntent(string? intent)`, `Usage`,
`Dictionary`, `ObjectId`, and `IsOnByDefault`. `public sealed class PdfOptionalContentConfiguration`: `Name`, `Creator`,
`Intents`, `BaseState`, `OnGroups`, `OffGroups`, `LockedGroups`, `RadioButtonGroups`, `ListMode`, `Order`, and
`AutoStates`. `public sealed record PdfOptionalContentOrderItem(PdfOptionalContentGroup? Group, string? Label,
IReadOnlyList<PdfOptionalContentOrderItem> Children)`. `public sealed record PdfOptionalContentAutoState(
PdfOptionalContentEvent? Event, IReadOnlyList<PdfOptionalContentGroup> Groups, IReadOnlyList<string> Categories)`.

`public enum PdfOptionalContentBaseState`: `On` (0), `Off` (1), and `Unchanged` (2). `public enum
PdfOptionalContentEvent`: `View` (0), `Print` (1), and `Export` (2).

`public sealed class PdfOptionalContentUsage`: `Raw` (the `/Usage` dictionary), `ViewState`, `PrintState`, and
`ExportState` (`bool?`), `PrintSubtype`, `ZoomMin` and `ZoomMax` (`double?`), `LanguageCode`, `LanguagePreferred`
(`bool?`), `UserType`, `UserNames`, `CreatorInfoCreator`, `CreatorInfoSubtype`, and `PageElementSubtype`.

`public sealed record PdfOptionalContentContext`: `static Default` and `ForPrint`, `Configuration`, `Intent`, `Event`,
and `ApplyAutoStates`.

### PdfPageLabels and PdfXmpInfo

`public sealed class PdfPageLabels : IReadOnlyList<PdfPageLabelRange>`: `Count`, the indexer, `string GetLabel(int
pageIndex)`, `bool TryGetPageIndex(string label, out int pageIndex)`, `IsTruncated`, and `Issues`.
`public sealed record PdfPageLabelRange(int StartPageIndex, PdfPageLabelStyle Style, string? Prefix, int FirstNumber)`.
`public enum PdfPageLabelStyle`: `None`, `DecimalArabic`, `UpperRoman`, `LowerRoman`, `UpperLetters`, `LowerLetters`.

`public sealed class PdfXmpInfo`: `IsWellFormed`, `IsTruncated`, `Issues`, `Title`, `Description`, `Rights`,
`IReadOnlyList<string> Creators`, `Subjects`, and `Languages`, `DateTimeOffset? Date`, `CreatorTool`,
`DateTimeOffset? CreationDate` and `ModificationDate`, `Producer`, `Keywords`, `PdfAIdentification? PdfA`,
`int? PdfUaPart`, and `int? PdfUaRevision`.
`public sealed record PdfAIdentification(int Part, string? Conformance, int? Revision, string? Amendment)` with a
`ToString` such as `PDF/A-2b`.

### PdfFontInventory, PdfFontInventoryItem, and PdfFontInventoryOptions

`public sealed class PdfFontInventory : IReadOnlyList<PdfFontInventoryItem>` (see *Fonts Used by a Document*):
`static PdfFontInventory Read(PdfDocument document, PdfFontInventoryOptions? options = null, CancellationToken
cancellationToken = default)`, `Count`, the indexer, `AllEmbedded`, `IsTruncated`, and `Issues`.
`public sealed class PdfFontInventoryItem`: `Name`, `PdfDocumentFontKind Kind`, `IsEmbedded`, `IsSubset`,
`IsStandard14`, `PdfObjectId? ObjectId`, `PdfDictionary Dictionary`, and `IReadOnlyList<int> PageIndexes`.
`public sealed record PdfFontInventoryOptions`: `static Default`, `MaxFonts` (10,000) and `MaxNodes` (1,048,576), each
at least 1.

### PdfJavaScriptInventory, PdfJavaScript, PdfJavaScriptLocation, and PdfJavaScriptInventoryOptions

`public sealed class PdfJavaScriptInventory : IReadOnlyList<PdfJavaScript>` (see *JavaScript in a Document*):
`static PdfJavaScriptInventory Read(PdfDocument document, PdfJavaScriptInventoryOptions? options = null, CancellationToken cancellationToken = default)`,
`Count`, `IsEmpty`, the indexer, `IsTruncated`, and `Issues`. `public sealed class PdfJavaScript`:
`PdfJavaScriptLocation Location`, `string? Trigger`, `string? Name`, `int? PageIndex`, `string? FieldName`,
`string Source`, `IsSourceTruncated`, `IsChained`, and `PdfObjectId? ObjectId`. `public enum PdfJavaScriptLocation`:
`DocumentNameTree`, `DocumentOpenAction`, `DocumentAdditionalAction`, `PageAdditionalAction`, `AnnotationAction`,
`AnnotationAdditionalAction`, and `FormFieldAdditionalAction`. `public sealed record PdfJavaScriptInventoryOptions`:
`static Default`, `MaxScripts` (1,000, at least 1), `MaxSourceLength` (32,768, at least 0), and `MaxNodes` (1,048,576,
at least 1).

### PdfLinearization

`public sealed record PdfLinearization` (see *Linearization*), returned by `PdfDocument.Linearization`, with no public
constructor: `double Version`, `long FileLength`, `int FirstPageObjectNumber`, `int FirstPageIndex` (0 when `/P` is
absent), `int PageCount`, `bool HasHintStream`, `bool HasMatchingFileLength`, `bool HasLaterRevisions`, and
`bool IsValid`.

### PdfViewerPreferences and its enumerations

`public sealed class PdfViewerPreferences` (see *Viewer Preferences, Page Layout and Page Mode*), returned by
`PdfDocument.ViewerPreferences` (never `null`, the same instance every time, with no public constructor), a live view of
the catalog's `/ViewerPreferences` dictionary: `bool IsPresent`, `PdfDictionary? Dictionary`,
`IReadOnlyList<PdfIssue> Issues` (a snapshot of `MetadataDefect` warnings, one per unusable entry), and the properties,
each `get; set;` and `null` when the file does not say (setting `null` removes the entry): `bool? HideToolbar`,
`HideMenubar`, `HideWindowUI`, `FitWindow`, `CenterWindow`, `DisplayDocTitle`, `PickTrayByPdfSize`,
`EnforcePrintScaling`; `PdfNonFullScreenPageMode? NonFullScreenPageMode`; `PdfReadingDirection? Direction`;
`PdfPageBox? ViewArea`, `ViewClip`, `PrintArea`, `PrintClip`; `PdfPrintScaling? PrintScaling`; `PdfDuplexMode? Duplex`;
and `int? NumCopies` (at least 1). `IReadOnlyList<PdfPageRange>? GetPrintPageRanges()` builds a new list each call and
`void SetPrintPageRanges(IEnumerable<PdfPageRange>? ranges)` writes it (`null` removes the entry; an empty list, a
negative index, a range that ends before it starts, and more than 10,000 ranges throw `ArgumentException`). A setter
throws `ArgumentOutOfRangeException` for an enumeration value that is not a member, and every member throws
`ObjectDisposedException` once the document is disposed. The enumerations: `PdfPageLayout` (`SinglePage`, `OneColumn`,
`TwoColumnLeft`, `TwoColumnRight`, `TwoPageLeft`, `TwoPageRight`), `PdfPageMode` (`UseNone`, `UseOutlines`, `UseThumbs`,
`FullScreen`, `UseOptionalContent`, `UseAttachments`), `PdfNonFullScreenPageMode` (`UseNone`, `UseOutlines`,
`UseThumbs`, `UseOptionalContent`), `PdfReadingDirection` (`LeftToRight`, `RightToLeft`), `PdfPageBox` (`MediaBox`,
`CropBox`, `BleedBox`, `TrimBox`, `ArtBox`), `PdfPrintScaling` (`AppDefault`, `None`), and `PdfDuplexMode` (`Simplex`,
`DuplexFlipShortEdge`, `DuplexFlipLongEdge`).
`public sealed record PdfPageRange(int FirstPageIndex, int LastPageIndex)`: zero-based and inclusive.

### PdfAction and PdfDestination

`public class PdfAction`: an action; `Type`, `Dictionary`, and `ObjectId`.

- `PdfUriAction`: `Uri` and `IsMap`. `PdfGoToAction`: `Destination`.
- `PdfRemoteGoToAction`: `FileSpecification`, `FileName`, `Destination` (as written), and `NewWindow`.
- `PdfLaunchAction`: `FileSpecification`, `FileName`, and `NewWindow`. `PdfNamedAction`: `Name`.

`public sealed class PdfDestination`: `Name`, `Kind` (`PdfDestinationKind`: `Unknown`, `XYZ`, `Fit`, `FitH`, `FitV`,
`FitR`, `FitB`, `FitBH`, or `FitBV`), `PageIndex`, `PageObjectId`, `Left`, `Top`, `Right`, `Bottom`, `Zoom`,
`ExplicitDestination`, and `IsResolved`.

`public sealed class PdfDestinationTarget`: the destination of an item you write (a page with a view, or a name; the
instances come from the factories). `Kind` (`PdfDestinationKind`), `Page`, `Name`, `IsNamed`, `Left`, `Top`, `Right`,
`Bottom`, and `Zoom`. The factories are `Fit(page)`, `Position(page, left, top, zoom = null)`, `FitWidth(page, top)`,
`FitHeight(page, left)`, `FitRectangle(page, rectangle)`, `FitBoundingBox(page)`, `FitBoundingBoxWidth(page, top)`,
`FitBoundingBoxHeight(page, left)`, and `Named(name)`. The `FitBoundingBox` variants fit the bounding box of the page's
content (`FitB`, `FitBH`, and `FitBV`) rather than the page; `IsNamed` is true for `Named`, whose `Page` is `null`.

`public sealed class PdfNamedDestinationBuilder` (`PdfDocument.NamedDestinationBuilder`, never null; see *Named
Destinations and Links to Them*): `void Add(string name, PdfDestinationTarget destination)` (refuses a name that is
already registered), `void Set(name, destination)` (replaces it), `bool Contains(name)`, `int Count`, and
`IReadOnlyCollection<string> Names`.

### PdfStructureTree and PdfStructureElement

`public sealed class PdfStructureTree`: the structure tree of a tagged document, read once.

- `static PdfStructureTree Read(PdfDocument document, PdfStructureReadOptions? options = null, CancellationToken
  cancellationToken = default)`.
- `Document`, `MarkInfo`, `IsPresent`, `IsTagged`, `Dictionary`, `Children`, `RoleMap`, `Namespaces`,
  `ParentTreeNextKey`, `ElementCount`, `ContentReferenceCount`, `IsTruncated`, `Issues`, and `IsUsable`.
- `IEnumerable<PdfStructureElement> EnumerateElements()`, `PdfName? GetStandardType(PdfName type,
  PdfStructureNamespace? ns = null)`, `IReadOnlyList<PdfStructureAttribute> GetClassAttributes(PdfName className)`,
  `FindById(ReadOnlySpan<byte> id)`, `FindById(string id)`, and `FindElement` of a page and MCID, a form stream and
  MCID, a `PdfAnnotation`, a `PdfLetter`, or a `PdfPageImage` (through the parent tree).

`public readonly record struct PdfMarkInfo(bool IsPresent, bool IsMarked, bool HasSuspects, bool HasUserProperties)`.

`public sealed record PdfStructureReadOptions`: `static Default`, `int MaxDepth` (256), and `int MaxNodes` (1,048,576).

The defects of the tree are `PdfIssue` values (see *The Issue Model*), with the codes `structure.cyclic-element`,
`structure.shared-element`, `structure.invalid-kid`, `structure.missing-type`, `structure.role-map-cycle`,
`structure.missing-page`, `structure.invalid-attribute`, and `structure.unresolved-object`; a depth or node limit is a
`LimitReached` issue that names `MaxDepth` or `MaxNodes`.

`public abstract class PdfStructureNode`: `Parent`, `IndexInParent`, and `Page`.

- `public sealed class PdfStructureElement : PdfStructureNode`: `Dictionary`, `ObjectId`, `Type`, `StandardType`,
  `HeadingLevel`, `Namespace`, `Depth`, `Kids`, `Elements`, `Id`, `Title`, `Language`, `EffectiveLanguage`,
  `AlternateDescription`, `ActualText`, `Expansion`, `Classes`, `Attributes`, `PdfObject? GetAttribute(PdfName owner,
  PdfName key)`, `RowSpan`, `ColSpan`, `TableHeaders`, `TableScope`, `TableSummary`, `ListNumbering`, `Placement`, and
  `BoundingBox`.
- `public sealed class PdfMarkedContentReference : PdfStructureNode`: `Mcid`, `Dictionary`, `Stream`, `StreamId`,
  `StreamOwner`, and `IsInPageContent`.
- `public sealed class PdfObjectReference : PdfStructureNode`: `Dictionary`, `ObjectId`, and `Object`.

`public sealed class PdfStructureAttribute`: `Owner`, `Namespace`, `Dictionary`, `Revision`, `ClassName`, and
`PdfObject? Get(PdfName key)`. `public sealed class PdfStructureNamespace`: `Uri`, `Dictionary`, and `IsStandard`.

### PdfStructureContent and PdfArtifact

`public sealed class PdfStructureContent`: a structure tree linked to one page's content.

- `static PdfStructureContent Link(PdfStructureTree tree, PdfPage page, PdfStructureContentOptions? options = null,
  CancellationToken cancellationToken = default)` and `static PdfStructureContent LinkExtracted(PdfStructureTree tree,
  PdfPage page, PdfPageText text, IReadOnlyList<PdfPageImage> images, IReadOnlyList<PdfAnnotation> annotations,
  CancellationToken cancellationToken = default)` (the second links content you extracted yourself).
- `Tree`, `Page`, `Text`, `Images`, `Annotations`, `Artifacts`, `UnreferencedLetters`, `UnreferencedImages`,
  `UnreferencedAnnotations`, `EmptyReferences`, `Coverage`, and `IReadOnlyList<PdfIssue> Issues` (the
  extraction issues of the page, not the tree's).
- `GetLetters` and `GetImages` of a `PdfMarkedContentReference`, a `PdfObjectReference`, or a `PdfStructureElement`;
  `GetAnnotation(PdfObjectReference)`; `GetAnnotations(PdfStructureElement)`; `string GetText(PdfStructureElement
  element)` and `GetText(element, out bool isTruncated)`; and `FindElement` of a `PdfLetter`, `PdfPageImage`, or
  `PdfAnnotation`.

`public sealed record PdfStructureContentOptions`: `static Default`, `PdfTextExtractionOptions? Text`, and
`PdfImageExtractionOptions? Images`.

`public sealed class PdfArtifact`: `Sequence`, `Type`, `Subtype`, `BoundingBox`, `Attached`, `Letters`, `Images`, and
`Text`.

`public readonly record struct PdfStructureCoverage`: `LetterCount`, `ReferencedLetterCount`, `ArtifactLetterCount`,
`UnreferencedLetterCount`, `ImageCount`, `ReferencedImageCount`, `ArtifactImageCount`, `UnreferencedImageCount`,
`ReferenceCount`, `EmptyReferenceCount`, `double TextCoverage`, and the `+` operator.

### PdfLogicalStructure and PdfLogicalElement

`public sealed class PdfLogicalStructure`: the logical reading order.

- `static PdfLogicalStructure Read(PdfDocument document, PdfLogicalReadingOptions? options = null, CancellationToken
  cancellationToken = default)` and `static PdfLogicalStructure ReadPage(PdfPage page, PdfLogicalReadingOptions? options
  = null, CancellationToken cancellationToken = default)`.
- `Tree`, `Elements`, `Pages`, `Coverage`, `IsTagged`, `IsUsable`, `IsTruncated`, and
  `IEnumerable<PdfLogicalElement> EnumerateElements()`.

`public sealed class PdfLogicalElement`: `Element`, `Type`, `StandardType`, `HeadingLevel`, `Depth`, `Parent`,
`Children`, `Content`, `PageIndexes`, `AlternateDescription`, `ActualText`, `Language`, `string GetText()`, and
`GetText(out bool isTruncated)`.

`public sealed class PdfLogicalContent`: `Kind` (`PdfLogicalContentKind`: `Element`, `Text`, `Image`, or
`Annotation`), `Element`, `Letters`, `Text`, `Image`, `Annotation`, `PageIndex`, and `Source`.

`public sealed class PdfLogicalPage`: `PageIndex`, `Coverage`, `IsUsable`, `IsTruncated`, `Issues` (the page's
extraction issues), `PdfTextStatistics Statistics`, `Artifacts`, `UnreferencedLetters`, `UnreferencedImages`, and
`UnreferencedAnnotations`.

`public sealed record PdfLogicalReadingOptions`: `static Default`, `Structure`, `Content`, `int MaxTextLength`
(16,000,000), `double MinimumCoverage` (0.9), and `bool IncludeArtifacts` (`false`).

### PdfStructureBuilder and PdfStructureElementBuilder

`public sealed class PdfStructureBuilder`: writes the logical structure of a tagged PDF; `PdfDocument.StructureBuilder`.

- `PdfStructureElementBuilder BeginElement(PdfStandardStructureType type, PdfStructureElementBuilder? parent = null)`
  and `BeginElement(string customType, PdfStandardStructureType mapsTo, PdfStructureElementBuilder? parent = null)`:
  begin an element of a standard type, or of a type of your own mapped in the role map; without a parent it is a child
  of the structure tree root.
- `void DefineClass(string className, PdfName owner, IEnumerable<KeyValuePair<PdfName, PdfObject>> attributes)`:
  defines a class of attributes (the class map).
- `bool DisplayDocumentTitle { get; set; }` (default `true`) and
  `bool TabOrderFollowsStructure { get; set; }` (default `true`): written when the document is saved.
- `PdfUntaggedContentHandling UntaggedContent { get; set; }` (`Allow`, `Report`, `Throw`) and
  `IReadOnlyList<PdfUaIssue> UntaggedContentIssues`.
- `void EnablePdfUa(string title)`: writes the PDF/UA-1 identification and the title into the XMP metadata and the
  document information.
- `bool IsStarted` and `int OpenElementCount`.

`public sealed class PdfStructureElementBuilder : IDisposable`: an element being written.

- `Parent`, `Type` (the name as written), `StandardType`, `IsOpen`, and `ObjectId`.
- `string? Title`, `Language`, `AlternateDescription`, `ActualText`, `Expansion`, and `Id`: written as they are set;
  `null` removes.
- `BeginChild(PdfStandardStructureType type)` and `BeginChild(string customType, PdfStandardStructureType mapsTo)`;
  `End()` and `Dispose()`.
- `AddClass(string className)`; `SetAttribute(PdfName owner, PdfName key, PdfObject value)`; and the typed helpers
  `SetCellSpan(int rowSpan, int colSpan)` and `SetTableHeaders(IEnumerable<string>)`; the single-valued typed attributes
  are properties (`null` removes the attribute): `PdfRectangle? BoundingBox`, `PdfStructurePlacement? Placement`,
  `PdfStructureTableScope? TableScope`, `string? TableSummary`, and `PdfStructureListNumbering? ListNumbering`.
- `AddAnnotation(PdfPage page, PdfReference annotation)` and `AddAnnotation(PdfPage page, PdfAnnotation annotation)`:
  adds the annotation as an object reference kid.

The enumerations: `PdfStandardStructureType` (the PDF 1.7 types), `PdfStructurePlacement` (`Block`, `Inline`, `Before`,
`Start`, `End`), `PdfStructureTableScope` (`Row`, `Column`, `Both`), `PdfStructureListNumbering` (`None`, `Unordered`,
`Ordered`, `Disc`, `Circle`, `Square`, `Decimal`, `UpperRoman`, `LowerRoman`, `UpperAlpha`, `LowerAlpha`),
`PdfUntaggedContentHandling` (`Allow`, `Report`, `Throw`), `PdfArtifactType` (`Pagination`, `Layout`, `Page`,
`Background`), `PdfArtifactSubtype` (`Header`, `Footer`, `Watermark`), and the flags `PdfArtifactEdges` (`None`, `Top`,
`Bottom`, `Left`, `Right`).

### PdfUaChecker and PdfUaIssue

`public static class PdfUaChecker`: `static IReadOnlyList<PdfUaIssue> Check(PdfDocument document)` looks for common
structural problems; a checker, not a validator.

`public sealed record PdfUaIssue(PdfUaIssueKind Kind, string Message, int? PageIndex = null) : IPdfIssue`, with `Code`
and `Severity`. `PdfUaIssueKind` is `NotTagged`, `UntaggedContent`, `MissingAlternateDescription`, `MissingLanguage`,
`MissingTitle`, `DisplayTitleNotSet`, `MissingPdfUaIdentification`, `TableStructure`, `UnreferencedAnnotation`,
`TabOrderNotStructure`, `UnreliableStructure`, `ListStructure`, `HeadingStructure`, `FontNotEmbedded`, `NotdefGlyph`, or
`MissingAnnotationDescription`.

### PdfAConformance, PdfDocument.EnablePdfA, PdfIccProfiles, PdfAChecker, and PdfAIssue

`public enum PdfAConformance`: `A3a = 0`, `A3b = 1`, `A3u = 2`, then `A1a`, `A1b`, `A2a`, `A2b`, `A2u`, `A4`, `A4e`, and
`A4f` (values 3 to 10). The levels of all four parts can be named and are checked; a claim of a part other than 1 to 4
is reported as `UnsupportedConformance`. Only the PDF/A-3 members can be written.

`PdfDocument.EnablePdfA(PdfAConformance conformance)` writes the PDF/A-3 identification and document-level entries now
and at every save (throws `ArgumentOutOfRangeException` for any level that is not `A3a`, `A3b`, or `A3u`, with a message
that says only PDF/A-3 can be written); `PdfDocument.PdfA` is the chosen level or null.

`public static class PdfIccProfiles`: `const string SRgbName` (`sRGB IEC61966-2.1`) and
`static ReadOnlyMemory<byte> SRgb`, the generated sRGB ICC version 2.1 profile.

`public static class PdfAChecker`:
`static IReadOnlyList<PdfAIssue> Check(PdfDocument document, PdfAConformance? conformance = null)`; a checker, not a
validator. With no level it checks the level the XMP metadata claims; with a level it checks that level (see *Checking
PDF/A Files*). It throws `ArgumentNullException` for a null document and `ArgumentOutOfRangeException` for an undefined
level.

`public sealed record PdfAIdentification(int Part, string? Conformance, int? Revision, string? Amendment)` (the claim
the XMP metadata makes) has `bool TryGetConformance(out PdfAConformance conformance)`, which is `true` when the claim is
a valid level of part 1 to 4.

`public sealed record PdfAIssue(PdfAIssueKind Kind, string Message) : IPdfIssue`, with `Code` and `Severity`.
`PdfAIssueKind` is `MissingIdentification`,
`IdentificationMismatch`, `NotTagged`, `MissingLanguage`, `MissingOutputIntent`, `InvalidOutputIntent`,
`MissingExtensionSchema`, `InformationMismatch`, `MissingFileIdentifier`, `VersionNotSupported`, `Encrypted`,
`FontNotEmbedded`, `MissingUnicodeMapping`, `ForbiddenFilter`, `ForbiddenAction`, `ExternalContent`, `ForbiddenFeature`,
`EmbeddedFileNotAssociated`, `UnsupportedConformance`, `EmbeddedFileNotPdfA`, or `DeviceColorSpace`.

### PdfLayoutAnalyzer and PdfLayoutOptions

Namespace `DemaConsulting.PdfKit.Layout`, package `DemaConsulting.PdfKit.Layout`.

`public static class PdfLayoutAnalyzer`: layout analysis.

- `static PdfLayoutDocument Analyze(PdfDocument document, PdfLayoutOptions? options = null, CancellationToken
  cancellationToken = default)`.
- `static PdfLayoutPage AnalyzePage(PdfDocument document, int pageIndex, PdfLayoutOptions? options = null,
  CancellationToken cancellationToken = default)`.
- `static PdfLayoutPage AnalyzeLetters(PdfPage page, IReadOnlyList<PdfLetter> letters,
  IReadOnlyList<PdfPageImage>? images = null, PdfLayoutOptions? options = null, CancellationToken cancellationToken =
  default)`.
- Throws `ArgumentNullException` for null arguments or step options, `ArgumentOutOfRangeException` for option values
  out of range and invalid or repeated page indexes, PdfKitCore's `ObjectDisposedException` and `PdfFormatException`,
  and `OperationCanceledException` when the token is cancelled.

`public sealed record PdfLayoutOptions`: `static Default`, `PdfLayoutMode Mode` (`Automatic`), `PageIndexes` (null),
`PdfTextExtractionOptions? Text`, `PdfLogicalReadingOptions? Reading`, `bool IncludeImages` (`true`),
`bool HonorArtifacts` (`true`), `bool InferHeadings` (`true`), `int MaxLettersPerPage` (250,000),
`bool StructuredRegions` (`true`), `PdfLayoutRegionDetection RegionDetection` (`Tagged`),
`PdfGeometricRegionOptions GeometricRegions` (`Default`), `Words`, `Lines`, `Blocks`, `Figures`,
`ReadingOrder`, and `HeadersFooters`.

`public enum PdfLayoutMode`: `Automatic` and `Geometry`. `public enum PdfLayoutSource`: `Structure` and `Geometry`.
`public enum PdfLayoutHeadingSource`: `None` (0), `Structure` (1), and `FontStatistics` (2).
`public enum PdfLayoutRegionDetection`: `Tagged` (0), `TaggedThenGeometric` (1), and `Geometric` (2).
`public enum PdfLayoutContentKind`: `Empty` (0), `Text` (1), `ImageOnly` (2), and `OcrLayer` (3).

### PdfLayoutDocument and PdfLayoutPage

`public sealed class PdfLayoutDocument`: `Pages`, `IsTagged`, `UsedStructure`, `double BodyFontSize`, `IsTruncated`,
`IReadOnlyList<PdfIssue> Issues` (document-level issues first, then the pages'), `PdfTextStatistics Statistics` (the
sums over the pages), and `string GetText(PdfBlockTextOptions? options = null)`.

`public sealed class PdfLayoutPage`: `PageIndex`, `Source`, `double DisplayWidth` and `DisplayHeight` (display size),
`Items`,
`Blocks`, `Figures`, `Decorations`, `IReadOnlyList<PdfLayoutAnnotationText> AnnotationTexts` (empty unless annotation
text was requested), `Columns`, `PdfStructureCoverage? Coverage`, `double BodyFontSize`, `IsTruncated`,
`IsReadingOrderApproximate`, `IReadOnlyList<PdfIssue> Issues`, `PdfTextStatistics Statistics`,
`PdfLayoutContentKind ContentKind`, `bool IsLikelyScanned`,
`IReadOnlyList<PdfLayoutRegion> Regions` (tagged tables and lists, and geometric ones when asked for; outermost only),
`PdfLayoutRegion? GetRegionOf(PdfLayoutItem item)`,
`IReadOnlyList<PdfLayoutWord> GetWordsIn(region, PdfOverlapRule rule = Center)` and `string GetTextIn(region, rule)`
(for a `PdfQuadrilateral`, an `IReadOnlyList<PdfQuadrilateral>`, a `PdfRectangle`, or a `PdfDisplayRectangle`), and
`string GetText(PdfBlockTextOptions? options = null)`.

`public static class PdfLayoutAnnotationExtensions`: `GetMarkedWords`/`GetMarkedText(this PdfTextMarkupAnnotation,
PdfLayoutPage, PdfOverlapRule rule = Center)` and `GetLinkWords`/`GetLinkText(this PdfLinkAnnotation, PdfLayoutPage,
rule)`.

`public abstract class PdfLayoutRegion` (`Kind` of `PdfLayoutRegionKind` `Table` or `List`,
`PdfLayoutSource Source`, `double Confidence`, `PdfLogicalElement? StructureElement` (null for a geometric region,
row, cell, or item), `PdfObjectId? StructureElementId`, `string StructurePath`, `DisplayBounds`, `FirstItemIndex`,
`FirstPageIndex`, `LastPageIndex`, `ContentItems`) with `PdfLayoutTable` (`Rows`, `RowCount`, `ColumnCount`,
`CaptionBlocks`, `CaptionText`, `CaptionSource`, `Summary`, `FindCellById`), `PdfLayoutTableRow` (`Index`, `Section`,
`IsHeader`, `Cells`, `DisplayBounds`), `PdfLayoutTableCell` (`Column`, `RowSpan`, `ColSpan`, `IsHeaderCell`, `IsInHead`,
`IsHeader`, `Scope`, `Id`, `HeaderIds`, `Items`, `Blocks`, `Text`, `Regions`, `DisplayBounds`), `PdfLayoutList`
(`ListNumbering`, `ListItems`, `ItemCount`), and `PdfLayoutListItem` (`Index`, `LabelBlocks`, `LabelText`, `BodyItems`,
`BodyBlocks`, `BodyText`, `Regions`, `DisplayBounds`); see *Tables and Lists* under *Layout Analysis*.

`public sealed class PdfLayoutAnnotationText`: `PdfAnnotation Annotation`, `int AnnotationIndex`, `string? FieldName`,
`PdfAnnotationTextSource Source` (`Appearance` or `FormValue`), `string Text`, `IReadOnlyList<PdfLayoutWord> Words`
(empty for a form value), `PdfRectangle Rectangle`, and `PdfDisplayRectangle DisplayRectangle` (see *Annotation Text
Items* under *Layout Analysis*).

### PdfLayoutItem, PdfLayoutBlock, and PdfLayoutFigure

`public abstract class PdfLayoutItem`: `PdfLayoutItemKind Kind` (`Block` or `Figure`), `DisplayBounds`,
`int ReadingIndex`, `int ContentIndex`, `int PageIndex`, `PdfName? StructureType`, `int? HeadingLevel` (the structure's
level, or on a page laid out by geometry the inferred one), `PdfLayoutHeadingSource HeadingSource`, and
`PdfLogicalElement? StructureElement` (`StructureType` and `StructureElement` are null on pages laid out by geometry).

`public sealed class PdfLayoutBlock : PdfLayoutItem`: `Lines`, `Letters`, `string Text` (lines joined with line feeds,
cleaned as the layout options say), `string GetText(PdfBlockTextOptions? options)`, `PdfFontStatistics Font`,
`double? LineSpacing`, `double Rotation`, `int? Column`, `int HiddenLetterCount`, `PdfHiddenReasons HiddenReasons`,
`bool IsHidden`, `bool IsEntirelyHidden`, `bool IsVisibilityUndetermined`, `PdfLayoutBlock? PreviousPart`,
`PdfLayoutBlock? NextPart`,
`bool ContinuesFromPrevious`, and `bool ContinuesOnNext`.

`public sealed class PdfLayoutFigure : PdfLayoutItem`: `PdfPageImage? Image`, `string? AlternateDescription`,
`string? Text`, and `Letters` (the last three from a tagged figure), `IReadOnlyList<PdfLayoutBlock> CaptionBlocks`,
`string? CaptionText`, and `PdfLayoutSource? CaptionSource`.

`public sealed record PdfBlockTextOptions`: `static Default`, `bool LineBreaks` (`true`), `bool Dehyphenate` (`false`),
`IReadOnlyList<string> CompoundPrefixes` (`self`, `well`, `non`, `all`, `half`, `cross`, `multi`, `semi`, `anti`,
`quasi`, `pseudo`, `vice`; copied when set; empty disables the rule), `bool ExcludeHiddenText` (`false`),
`bool? ExpandLigatures` (`null`: as `PdfLayoutOptions.Text` says), `PdfUnicodeNormalization? UnicodeNormalization`
(`null`: as `PdfLayoutOptions.Text` says), and `string? UnmappedCharacter` (`null`: what the layout wrote; empty drops
the glyph).

### PdfLayoutLine, PdfLayoutWord, and PdfFontStatistics

`public sealed class PdfLayoutLine`: `Words`, `Letters`, `Text`, `DisplayBounds`, `Rotation`, and `Font`.

`public sealed class PdfLayoutWord`: `Letters`, `Text`, `string GetText(PdfBlockTextOptions? options = null)` (the text
cleaned as the options and the layout say), `DisplayBounds`, `Rotation`, `FontName`, `FontSize`,
`IsBold`, `IsItalic`, `bool IsMonospace`, `PdfBaselineShift BaselineShift` (read-only for callers), `ContentIndex`,
`bool IsHidden`, `bool IsVisibilityUndetermined`, and `PdfHiddenReasons HiddenReasons`.

`public enum PdfBaselineShift`: `None`, `Superscript`, and `Subscript`.

`public sealed record PdfFontStatistics(string FontName, double FontSize, double AverageFontSize, double BoldRatio,
double ItalicRatio, int LetterCount)`: `static Empty`, `IsBold`, and `IsItalic` (more than half of the letters), and the
properties `double MonospaceRatio { get; init; }` (the fraction of monospace letters, default 0) and `IsMonospace` (more
than half).

### PdfLayoutDecoration and PdfLayoutColumn

`public sealed class PdfLayoutDecoration`: `PdfLayoutDecorationKind Kind` (`Header`, `Footer`, `PageNumber`,
`Margin`, or `Artifact`), `PdfLayoutBlock Block`, `bool IsArtifact`, `double Score`, and `string Text`.

`public sealed record PdfLayoutColumn(int Index, PdfDisplayRectangle DisplayBounds)`.

### Layout Step Options

Each is a `public sealed record` with `static Default`; ratios are of the font size:

- `PdfWordOptions`: `DirectionTolerance` (1 degree), `BaselineTolerance` (0.3), `WordGapRatio` (0.2),
  `AdaptiveMinGaps` (4), `MinWordGapRatio` (0.1), `MaxWordGapRatio` (0.6), `RemoveDuplicates` (`true`),
  `DuplicateTolerance` (0.1), `UnmappedCharacter` (U+FFFD), and `ApplyActualText` (`true`).
- `PdfLineOptions`: `VerticalOverlap` (0.5), `MaxWordGap` (1.0), `DetectBaselineShift` (`true`), `ScriptMaxSizeRatio`
  (0.85), and `ScriptMinShiftRatio` (0.15); the last two are in (0, 1).
- `PdfBlockOptions`: `MaxLineGap` (1.0), `MinHorizontalOverlap` (0.3), `FontSizeTolerance` (0.2), `ParagraphSpacing`
  (0.5), `SplitAtIndent` (`true`), `IndentRatio` (1.0), `MinColumnGap` (1.0), and `MaxColumnBlocks` (400).
- `PdfFigureOptions`: `MinSizeRatio` (2.0), `MaxPageAreaRatio` (0.8), and `MaxTextCoverage` (0.5).
- `PdfReadingOrderOptions`: `Tolerance` (0.5) and `MaxGraphItems` (400).
- `PdfGeometricRegionOptions`: `DetectRuledTables`, `DetectWhitespaceTables`, `DetectLists`, and `JoinTablesAcrossPages`
  (`true`), `RulingToleranceRatio` (0.2), `MaxRulingThicknessRatio` (0.3), `MinRulingLengthRatio` (1.0), `MaxRulings`
  (5,000), `MaxGridCells` (20,000), `MinRuledRows` (2), `MinRuledColumns` (2), `MinRuledFraction` (0.5),
  `WhitespaceMinRows` (3), `WhitespaceMinColumns` (3), `MaxCellWords` (6), `MaxMeanCellWords` (3.0),
  `MaxRowSpacingRatio` (2.5), `MaxRowSpacingVariation` (1.75), `AlignmentToleranceRatio` (0.5), `MinAlignedFraction`
  (0.75), `MinListItems` (2), `MaxListLineSpacingRatio` (2.0), and `MaxListItemSpacingRatio` (3.0); see *Tables and
  Lists on Untagged Pages*.
- `PdfHeaderFooterOptions`: `CandidatesPerEdge` (5), `Threshold` (0.5), `UseParity` (`true`), and `MaxCompareLength`
  (64).

### PdfDocumentSigner and PdfSignatureOptions

Namespace `DemaConsulting.PdfKit.Signing`, package `DemaConsulting.PdfKit.Signing`.

`public static class PdfDocumentSigner`: signs and timestamps documents by incremental update.

- `static Task<PdfSigningResult> SignAsync(PdfDocument document, Stream output, IPdfSigner signer,
  PdfSignatureOptions? options = null, CancellationToken cancellationToken = default)`.
- `static Task<byte[]> SignAsync(ReadOnlyMemory<byte> pdf, IPdfSigner signer, PdfSignatureOptions? options = null,
  CancellationToken cancellationToken = default)`.
- `static void AddEmptySignatureField(PdfDocument document, string fieldName, int pageIndex = 0, PdfRectangle? rectangle = null, PdfFieldLock? fieldLock = null)`:
  adds an empty signature field for a later signer (see *Preparing Fields for Later Signers*).
- `static Task<PdfSigningResult> AddDocumentTimestampAsync(PdfDocument document, Stream output,
  IPdfTimestampClient client, PdfDocumentTimestampOptions? options = null, CancellationToken cancellationToken = default)`
  and the overload that takes and returns bytes.

`public sealed record PdfSignatureOptions` (with `PdfSignatureOptions.Default`; a scalar out of range throws when it is
set): `FieldName`, `PageIndex` (0), `Appearance` (null: invisible), `SubFilter` (`CadesDetached`), `DigestAlgorithm`
(`Sha256`), `SignerName`, `Reason`, `Location`, `ContactInfo`, `SigningTime` (now), `Certification` (null), `FieldLock`
(null), `TimestampClient` (null), `ContentsSize` (null: estimated), and
`AllowNewSignatureFieldsUnderFormFillCertification` (`false`).

`public sealed record PdfDocumentTimestampOptions` (with `Default`): `FieldName`, `DigestAlgorithm` (`Sha256`), and
`ContentsSize`.

`public sealed class PdfSigningResult`: `FieldName`, `ByteRange`, `ContentsSize` (bytes reserved), `SignatureSize`
(bytes used), `Length` (of the signed file), `SigningTime`, and `TimestampTime`.

`public enum PdfSubFilter`: `CadesDetached` and `Pkcs7Detached`. `public enum PdfDigestAlgorithm`: `Sha256`,
`Sha384`, and `Sha512`. `public enum PdfCertificationLevel`: `NoChanges` (1), `FormFilling` (2), and
`FormFillingAndAnnotations` (3).

`public sealed class PdfFieldLock`: `PdfFieldLockAction Action` (`All`, `Include`, or `Exclude`), `Fields`, and
`bool Locks(string fieldName)`.

### PdfSignatureAppearance

`public sealed class PdfSignatureAppearance`: `PdfRectangle? Rectangle` (required for a new field, unset for an
existing one), `PdfFont Font` (Helvetica), `double? FontSize` (null: fitted up to 12 points), `bool ShowBorder`
(`true`), and `Action<PdfContentBuilder, PdfSignatureAppearanceContext>? Draw` (null: the default text).

`public sealed class PdfSignatureAppearanceContext`: `Width`, `Height`, `SignerName`, `SigningTime`, `Reason`,
`Location`, and `Certificate`.

### IPdfSigner and PdfCertificateSigner

`public interface IPdfSigner`: `X509Certificate2 Certificate`, `IReadOnlyList<X509Certificate2> CertificateChain`,
`PdfSignatureAlgorithm SignatureAlgorithm`, and `Task<byte[]> SignHashAsync(ReadOnlyMemory<byte> hash,
PdfDigestAlgorithm digestAlgorithm, CancellationToken cancellationToken)`.

`public sealed class PdfCertificateSigner : IPdfSigner`: `PdfCertificateSigner(X509Certificate2 certificate,
IEnumerable<X509Certificate2>? chain = null, PdfSignatureAlgorithm? algorithm = null)` and
`PdfCertificateSigner(X509Certificate2 certificate, AsymmetricAlgorithm privateKey, IEnumerable<X509Certificate2>?
chain = null, PdfSignatureAlgorithm? algorithm = null)`.

`public enum PdfSignatureAlgorithm`: `RsaPkcs1`, `RsaPss`, and `Ecdsa`.

### IPdfTimestampClient and PdfHttpTimestampClient

`public interface IPdfTimestampClient`: `int EstimatedTokenSize` and `Task<byte[]> GetTimestampTokenAsync(
ReadOnlyMemory<byte> hash, PdfDigestAlgorithm digestAlgorithm, CancellationToken cancellationToken)`, which returns an
RFC 3161 timestamp token.

`public sealed class PdfHttpTimestampClient : IPdfTimestampClient`: `PdfHttpTimestampClient(Uri serviceUri,
HttpClient httpClient)`, `ServiceUri`, `PolicyOid`, `EstimatedTokenSize` (8,192), and `MaxResponseSize` (1 MiB).

### PdfSignatureVerifier and PdfVerificationOptions

`public static class PdfSignatureVerifier`: `static PdfSignatureVerification Verify(ReadOnlyMemory<byte> pdf,
PdfVerificationOptions? options = null)` and `Verify(Stream stream, PdfVerificationOptions? options = null)`.

`public sealed record PdfVerificationOptions` (with `Default`; a limit below its minimum throws when it is set):
`Password`, `X509ChainPolicy? ChainPolicy` and `TimestampChainPolicy` (null: no chain validation), `AnalyzeChanges`
(`true`), `AllowNewSignatureFieldsUnderFormFillCertification` (`false`), `MaxInputSize` (1 GiB),
`MaxSignatureContentsSize` (1 MiB),
`MaxRevisionsAnalyzed` (100), `MaxChangedObjects` (10,000), and `MaxSignatures` (1,000).

`public sealed class PdfSignatureVerification`: `Signatures`, `RevisionCount`, `IsEncrypted`, `IsComplete`, `Issues`,
and `AreAllIntact`.

### PdfSignatureInfo and Its Parts

`public sealed class PdfSignatureInfo`: `FieldName`, `PdfSignatureKind Kind` (`Approval`, `Certification`, or
`DocumentTimestamp`), `Filter`, `SubFilter`, `Name`, `Reason`, `Location`, `ContactInfo`, `SigningTime`,
`CmsSigningTime`, `SignerCertificate`, `Certificates`, `DigestAlgorithmOid`, `SignatureAlgorithmOid`, `ByteRange`,
`IsByteRangeValid`, `CoveredRevisionIndex`, `CoversWholeFile`, `IsDigestValid`, `IsSignatureValid`,
`IsSigningCertificateBound`, `Timestamp`, `Chain`, `CertificationLevel`, `FieldLock`, `LaterRevisions`,
`PdfModificationLevel Modifications`, `AreChangesPermitted`, `Issues`, `IsIntact`, and `IsTrusted`.

`public sealed class PdfTimestampInfo`: `Time`, `Authority`, `PolicyOid`, `IsDecoded`, `IsImprintValid`,
`IsSignatureValid`, `Chain`, and `IsValid`.

`public sealed class PdfChainValidation`: `IsValid`, `Elements`, and `Status`.

`public sealed class PdfRevisionChanges`: `RevisionIndex`, `AddedObjects`, `ModifiedObjects`, `FreedObjectNumbers`,
`PdfModificationLevel Level`, `AddedSignatureFields`, `CreatedSignatureFields`, `ChangedFields`, and `IsTruncated`.

`public enum PdfModificationLevel`: `None`, `DocumentSecurity`, `Signatures`, `FormFilling`, `Annotations`, and
`Other`, in increasing order.

`public sealed record PdfSignatureIssue(PdfSignatureIssueKind Kind, string Message) : IPdfIssue`, with `Code` and
`Severity`. `public enum
PdfSignatureIssueKind`: `MalformedSignature`, `InvalidByteRange`, `ContentsMismatch`, `MalformedCms`, `Unsupported`,
`WeakAlgorithm`, `DigestMismatch`, `InvalidSignature`, `SigningCertificateNotBound`, `InvalidTimestamp`,
`UntrustedCertificate`, `DisallowedChanges`, `ChangeAnalysisIncomplete`, `SignatureNotCovered`, and
`InvalidCertification`.

### Object Model

The `DemaConsulting.PdfKit.Objects` namespace holds the PDF object types:

- `PdfObject`: the abstract base of all object types.
- `PdfNull` (`Instance`), `PdfBoolean` (`Value`, `True`, `False`, and `PdfBoolean.FromValue(bool)`, which returns the
  shared one), `PdfInteger` (`long Value`), and `PdfReal` (`double Value`); `PdfNumber.ToDouble()` reads either number
  type.
- `PdfString`: `Bytes`, `Format` (`PdfStringFormat.Literal`, written as `(text)`, or `Hexadecimal`, written as
  `<48656C6C6F>`; both denote the same bytes), and `ToText()`, which decodes a text string;
  `PdfString(ReadOnlyMemory<byte> bytes, PdfStringFormat format)` and `static PdfString FromText(string text)` create
  one.
- `PdfName`: `Value` (the name without its slash), `Bytes`, `PdfName(string value)`, and `PdfName.Of(string value)`,
  which creates any name and shares the common ones (`Type`, `Kids`, `Contents`, ...); `PdfName.FromBytes(bytes)` makes
  a name from raw bytes whose `#xx` escapes are already decoded, for names that are not text.
- `PdfArray`: a list of objects (`IList<PdfObject>`: `Count`, the indexer, `Add`, `Insert`, `Remove`, `RemoveAt`,
  `Clear`, `Contains`, `IndexOf`, and enumeration), with `Get<T>(int index, IPdfObjectResolver? resolver)`, which
  follows references and returns `null` for another type.
- `PdfDictionary`: a map from names to objects in insertion order (`IDictionary<PdfName, PdfObject>`: `Count`, the
  indexer, `Add`, `Remove`, `Clear`, `ContainsKey`, `TryGetValue`, `Keys`, `Values`, and enumeration), with `Get(key)`
  for the stored value and `Get<T>(key, IPdfObjectResolver? resolver)` for a typed value that follows references. Keys
  may be given as `PdfName` or as text, for the indexer, `Get`, `ContainsKey`, and `TryGetValue` alike.
- `PdfStream`: `Dictionary`, `EncodedData`, `Decode(resolver)`, and `GetDecodedData(resolver)` (64 MiB output limit) or
  `GetDecodedData(resolver, maxBytes)`;
  `static PdfStream Create(data, filters, dictionary)` creates one from decoded data, encoding it with `FlateDecode`,
  `ASCIIHexDecode`, or `ASCII85Decode` when filters are given.
- `PdfStreamDecodeResult`: `Data`, `IsComplete`, `RemainingFilters`, and `RemainingDecodeParms`.
- `PdfReference` (`Id`) and `PdfObjectId` (`Number`, `Generation`, and the constant `PdfObjectId.MaxGeneration`, 65535,
  the largest generation PDF allows): indirect references and object identifiers.
- `IPdfObjectResolver`: `GetObject` and `Resolve`, implemented by `PdfDocument`; `PdfDocument.Resolve<T>(value)` follows
  references and returns the object when it has the type `T`, else `null`.

New values are created with constructors, for example `new PdfInteger(5)`, `new PdfReal(0.5)`, `new PdfArray(items)`,
`new PdfDictionary()`, and `new PdfReference(12, 0)`; arrays and dictionaries are mutable, and every change to one that
belongs to a document is saved with it.

### PdfPredefinedCMaps and PdfKitCjk

Namespace `DemaConsulting.PdfKit` (Core): `public interface IPdfPredefinedCMapProvider` with
`bool TryGetCMap(string name, out ReadOnlyMemory<byte> data)`, and `public static class PdfPredefinedCMaps` with
`Register(IPdfPredefinedCMapProvider)`, `bool Unregister(IPdfPredefinedCMapProvider)`, and
`bool IsAvailable(string name)`.

Namespace `DemaConsulting.PdfKit.CJK`, package `DemaConsulting.PdfKit.CJK`: `public static class PdfKitCjk` with
`Register()` (registers the package's provider; idempotent), `IPdfPredefinedCMapProvider Provider`, and
`IReadOnlyList<string> CMapNames` (the 64 names the package carries).

### Exceptions

- `PdfException`: the base of all PDF errors; `string Code` is the stable, machine-readable reason (see *Error Codes*),
  never null or empty, set by the library where it knows the reason and otherwise the general code of the type.
- `PdfFormatException`: malformed input; `long? Offset` is the byte position when known.
- `PdfPasswordException`: a wrong or missing password; `string? Filter`, `string? SubFilter`, `int? Version` (`/V`), and
  `int? Revision` (`/R`) describe the document's encryption scheme.
- `PdfUnsupportedFeatureException`: a feature PdfKit does not support; `string? Feature` names it where the file does.
- `PdfFontLicenseException`: a font whose embedding permissions forbid embedding; `int EmbeddingPermissions` is the
  font's `fsType` value.
- `PdfSigningException` (signing package): a signature or document timestamp that cannot be made, such as a signer
  that fails, a reserved space that is too small, or a field that is already signed.
- `static class PdfErrorCodes`: the `const string` codes, grouped by family (`format.*`, `limit.*`, `encryption.*`,
  `feature.*`, `font.*`, `resource.*`, `content.*`, `text.*`, …).

# Migrating from 0.1.0-beta.11

The next release changes how `PdfAChecker` picks the PDF/A level it checks and extends the PDF/A conformance levels. It
also makes the hidden-text detection follow what a reader sees more closely (squeezed text, strokes that cross text,
blend modes), tells text that is definitely hidden from text whose visibility PdfKit cannot decide (**definite and
undetermined**), and makes the layout's body size ignore hidden letters. The library is before 1.0, so the changes can
break source compatibility, and no binary compatibility is kept for a beta: rebuild what you compile against it. This
chapter lists what changes after 0.1.0-beta.11; the chapters after it list what changed before.

## Changed Check Signature

- `PdfAChecker.Check(PdfDocument)` → `PdfAChecker.Check(PdfDocument, PdfAConformance? = null)`. A call `Check(document)`
  compiles unchanged and checks the level the XMP metadata claims; pass a `PdfAConformance` to check a level you name.
  As the method signature changed, a binary built against an earlier release must be rebuilt.
- `PdfAConformance` has new members after `A3u` (`A1a`, `A1b`, `A2a`, `A2b`, `A2u`, `A4`, `A4e`, and `A4f`; the values
  of `A3a`, `A3b`, and `A3u` are unchanged). A `switch` over the enumeration that has no default case needs cases for
  them. `PdfDocument.EnablePdfA` still writes PDF/A-3 only and now throws `ArgumentOutOfRangeException` for the new
  members (it threw only for undefined values before).

## Changed Checker Behavior

- **`PdfAChecker.Check(document)` checks the claimed level.** A file whose XMP metadata claims PDF/A-1 (1a or 1b),
  PDF/A-2 (2a, 2b, or 2u), or PDF/A-4 (4, 4e, or 4f) is checked against that part now; it used to get an
  `IdentificationMismatch` issue for any part other than 3. A claim of a part other than 1 to 4 gives one
  `UnsupportedConformance` issue and no other issue, so a file that was not checked is never reported as clean. A claim
  that is not a valid level of its part (PDF/A-2 with the conformance `X`, or PDF/A-4 without `pdfaid:rev` 2020) gives
  `IdentificationMismatch` and the file is checked as the base level of the part. A file with no claim still gets
  `MissingIdentification` and is also checked as PDF/A-3b.
- **PDF/A-4 files are checked against PDF 2.0.** The header must be `%PDF-2.n`, the trailer has no information
  dictionary unless the catalog has `/PieceInfo` (and then only `/ModDate`), no extension schema descriptions are
  needed, JavaScript is allowed, and the keys of additional actions are limited; see *Checking PDF/A Files*.
- **The Info and XMP equivalence is no longer checked for PDF/A-3.** `InformationMismatch` is reported only for the
  levels whose standard requires the information dictionary and the XMP metadata to agree (PDF/A-1, which this version
  checks); ISO 19005-2 and ISO 19005-3 have no such rule, and veraPDF does not apply one. A PDF/A-3 file
  whose information differs from its XMP metadata used to get one issue per entry and gets none. A PDF/A-1 file also
  needs exactly one `dc:creator` when the information has an author.
- **PDF/A-2 and PDF/A-3 forbid more actions.** The checker now follows the allow-list of veraPDF (rule 6.5.1-1), which
  accepts only go-to, go-to-remote, go-to-embedded, thread, URI, named, and submit-form actions in these parts. The
  deprecated set-state and no-op actions and the rich-media-execute and go-to-DPart actions are reported as
  `ForbiddenAction` now; a PDF/A-3 or PDF/A-2 file that uses them used to get no issue and gets one per action type.
  The list is an allow-list, so an action whose type ISO 32000 does not define (`/S /Bogus`) and an action dictionary
  without `/S` are reported as well, wherever the action is (the open action, the action of an annotation, an outline
  item, or a form field, an additional action, and a chained `/Next` action); a PDF/A-3 file that has one used to get no
  issue for it and gets a `ForbiddenAction` issue that names the type (or counts the dictionaries without a type) and
  the allowed types and the clause. A dictionary that only has an `/S` entry, such as a structure element or a
  transparency group, is not an action and is not reported. PDF/A-1 and PDF/A-4 have the same allow-list rule.
- **Annotation types are an allow-list.** PDF/A-2 and PDF/A-3 allow the annotation types of ISO 32000-1 other than
  sound, movie, screen, and 3D; PDF/A-1 allows those of PDF 1.4 without file attachments, sound, and movie; an
  annotation of another subtype (a type that the standard does not define) is reported
  as `ForbiddenFeature` now, as are 3D and rich media annotations as before. Only dictionaries that are annotations
  (`/Type /Annot`, or listed in the `/Annots` of a page) are looked at.
- **Page additional actions are forbidden** for PDF/A-2 and PDF/A-3. A page with `/AA` gets a `ForbiddenFeature` issue
  (the catalog's `/AA` was reported before); PDF/A-1 allows them.
- **File specifications need `/F` and `/UF`.** An embedded file whose file specification lacks either, or has a
  value that is null or not a string, is reported as `EmbeddedFileNotAssociated`, for PDF/A-2 and PDF/A-3 (a PDF/A-3
  file with `/UF null` used to pass, as the entry was there). For PDF/A-2 only PDF/A-1 and PDF/A-2 files are allowed as
  attachments (`EmbeddedFileNotPdfA`), and only PDF/A-3 needs `/AFRelationship`, a media type, and an `/AF` entry.
- **A list of embedded files that is incomplete is reported.** The list of `PdfDocument.EmbeddedFiles` is bounded and
  skips what it cannot read; a document whose list was cut short (a limit of the reader) or lacks a file specification
  that names an external file, is not a dictionary, or has no embedded stream used to pass for the files that were
  listed, and now gets one issue that says that the embedded files could not be checked completely (kind
  `EmbeddedFileNotAssociated`, or `EmbeddedFileNotPdfA` for a level that allows only PDF/A attachments). The check of
  the attachments of a PDF/A-2 file and of the base level of PDF/A-4 also has a total budget (256 MiB of decoded data
  and 1,000 attachments in one call, nested ones included); an attachment that the budget keeps from being verified is
  reported as `EmbeddedFileNotPdfA`, naming how many were not verified. Ordinary documents are far below the limits.
- **The output intent profile class is checked as veraPDF does.** An ICC profile of the class `scnr` or `spac` is
  reported as invalid now; only `mntr` and `prtr` are accepted. PdfKit's generated sRGB profile is a `mntr` profile.
- **Messages changed.** The text of the issues for the header version, the identification, additional actions, and
  annotation types names the part that is checked; match on `Kind` or `Code`, not on the message.
- **JavaScript is no longer reported for PDF/A-4 files** (PDF/A-1 to PDF/A-3 still forbid it); the rule is part of the
  level, so a file that claims PDF/A-4 and holds JavaScript gets no `ForbiddenAction` issue for it.

## Added PDF/A Members

- `PdfAChecker.Check(document, conformance)` with the levels `A1a`, `A1b`, `A2a`, `A2b`, `A2u`, `A3a`, `A3b`, `A3u`,
  `A4`, `A4e`, and `A4f`, and the explicit-level rules (see *Checking PDF/A Files*); the rules of PDF/A-1 (transparency,
  optional content, embedded files, cross-reference streams, object streams, JPEG 2000, and others) and of PDF/A-4 (the
  header, the revision, the information dictionary, additional action keys, and the attachment rules of each level) are
  listed there.
- `PdfAIssueKind.UnsupportedConformance` (`pdfa.unsupported-conformance`) and `PdfAIssueKind.EmbeddedFileNotPdfA`
  (`pdfa.embedded-file-not-pdfa`), with the constants `PdfErrorCodes.PdfAUnsupportedConformance` and
  `PdfErrorCodes.PdfAEmbeddedFileNotPdfA`.
- `PdfAIssueKind.DeviceColorSpace` (`pdfa.device-color-space`), with the constant `PdfErrorCodes.PdfADeviceColorSpace`:
  `PdfAChecker` now compares the device colors that content uses (`DeviceRGB`, `DeviceCMYK`) with the output intent. A
  document that passed before (CMYK content, a CMYK JPEG, or a free text annotation with a CMYK text color under the
  sRGB output intent that `EnablePdfA` writes) is now reported, as veraPDF reports it (rule 6.2.4.3; for PDF/A-4 the
  output intent of a page replaces the one of the document for that page, also when the catalog has none).
- `PdfAIdentification.TryGetConformance`, which maps a claim to a `PdfAConformance`.
- `pdfkit check-pdfa --level <level>` and the line `Checked as PDF/A-2b (claimed by the XMP metadata)` of its output.

## Changed Hidden-Text and Layout Behavior

- **Visible behavior change: `SoftMasked` text, which 0.1.0-beta.11 reported as hidden, and the new
  `BlendModeUnevaluated` are now *undetermined*, not hidden.** A glyph under a soft mask (a shadow, a fade, a vignette)
  is usually visible and PdfKit does not evaluate the mask, so it cannot say that the text is hidden. The consequences
  for the same file and the same code, compared with 0.1.0-beta.11:
  - `PdfLetter.IsHidden` is `false` for soft-masked text (`IsVisibilityUndetermined` is `true`); `HiddenReasons` still
    has `SoftMasked`.
  - `HiddenText = Exclude` and `PdfBlockTextOptions.ExcludeHiddenText` **no longer leave soft-masked text out**, and
    `Mark` and `pdfkit text --hidden mark` no longer wrap it in `[hidden: ...]`; `pdfkit text --hidden exclude` prints
    it.
  - Soft-masked text no longer adds to the `HiddenText` issue and no longer counts in
    `Statistics.HiddenGlyphCount` and `HiddenGlyphReasonCounts`; it counts in the new
    `Statistics.UndeterminedGlyphCount` and `UndeterminedGlyphReasonCounts`. So hidden counts, hidden words and blocks
    of the layout, and the visible-only text can only **shrink** for soft-masked text, and a page whose only
    suspicious text was soft masked no longer has a `HiddenText` issue.
  - Code that relied on `Exclude` or `IsHidden` to drop soft-masked text must now check
    `Statistics.UndeterminedGlyphCount` (and `PdfLetter.IsVisibilityUndetermined`) and render the page, or treat the
    text as untrusted itself. **Undetermined means PdfKit cannot decide from the content alone; render the page to
    check.** `pdfkit text --hidden mark` and `exclude` write a new stderr line for such pages
    (`page N: K glyphs with undetermined visibility (soft masked: K); render the page to check`).
  - The layout's body size and heading inference count undetermined letters as visible.
- **More (and some fewer) hidden glyphs are reported.** The hidden-text heuristics changed, so counts in
  `PdfPageText.Statistics`, `PdfLetter.HiddenReasons`, `IsHidden`, and, with `Mark` or `Exclude`, the `HiddenText`
  issue, the layout's hidden words and blocks, and the text that `Exclude` and `PdfBlockTextOptions.ExcludeHiddenText`
  leave out can differ (the default `Include` keeps all text):
  - **`BelowMinimumSize` measures the smaller of the two em sizes.** The rule that flagged a glyph whose advance width
    was below a quarter of `MinimumVisibleFontSize` is gone; the measure is now the smaller of the vertical em size
    (`PointSize`) and the horizontal em size (font size × `Tz` ÷ 100 × the horizontal scale of the text matrix and the
    current transformation matrix), compared with `MinimumVisibleFontSize`. With the default of 1 point, 12-point text
    is now flagged at `Tz` 8 or less (it was `Tz` 2 or less), and with a minimum of 3 points `10 Tz` and `20 Tz` are
    flagged while `25 Tz` (exactly 3), `30 Tz`, `80 Tz`, and `100 Tz` are not. A condensed font at an ordinary size is
    not flagged. There is no new option.
  - **A stroke that crosses text no longer changes the background.** White text that a thin stroke (a black hairline)
    crosses is now `SameColorAsBackground` (the background was unknown). The background is now the paint that covers
    the largest share (more than half) of the glyph box; a stroke or strokes covering more than half of the box, and
    paint of an unknown color (an image, a shading, a curve) over more than a tenth of it, still make the background
    unknown. Text that is mostly on a fill is therefore compared with the fill (before, a fill that covered only part
    of the box made the background unknown), so text straddling the edge of a dark rectangle can now be reported.
  - **Blend modes are evaluated.** `/BM` was ignored (a mode other than Normal never matched); the glyph color is now
    composited over the background under the mode and the constant alpha, with the formulas of ISO 32000-2 §11.3.5 for
    all sixteen modes, before `SameColorAsBackground` and `LowContrast` are decided. White text under Multiply and
    black text under Screen, Lighten, Difference, Exclusion, or ColorDodge on white are now `SameColorAsBackground`.
  - **`BlendModeUnevaluated` (new, value 4096)** is reported for text that paints under a blend mode that is not one of
    the sixteen names, or under a mode other than Normal over a background that is not known (an image, a shading, a
    curve). It is **undetermined**, not hidden (see the first bullet): `IsHidden` is `false`, `Exclude` keeps the text,
    `Mark` adds no issue, and the text counts in the undetermined statistics. Soft masks and transparency groups drawn
    with a blend mode are still not evaluated.
  - **`BackdropUnknown` (new, value 8192)** is reported, as undetermined, for text with no definite reason, painted
    under the Normal blend mode over a background PdfKit cannot see (an image, a shading, a curve, a rotated or
    translucent shape over more than a tenth of the glyph box, a stroke over more than half of it, or a page with more
    than 4,096 paints), when every painted channel has an extreme color: all sRGB channels at least 0.9 (near white) or
    all at most 0.1 (near black). Before, such text had no reason. Colored and mid-tone text is not flagged. Expect
    new undetermined counts on pages with black or white text on photos, rounded boxes, translucent highlights, or
    thick rules; the cost of each is one rendered page (see *Heuristic Reasons* for the rule and its limits).
  - A glyph with a definite and an undetermined reason is hidden (`IsHidden` `true`, all flags stay in
    `HiddenReasons`, counted once in the hidden counts and never in the undetermined ones); `BackdropUnknown` and
    `BlendModeUnevaluated` are not given next to a definite reason.
  - Code that `switch`es over `PdfHiddenReasons` or lists the reasons must handle the new members
    (`BlendModeUnevaluated` = 4096 and `BackdropUnknown` = 8192, and the masks `Definite` and `Undetermined`, which are
    composite values, not reasons); the existing values are unchanged. `ToString()` of a value with all three
    undetermined reasons prints `Undetermined`. `pdfkit text --hidden mark` and the layout issue word the new reasons
    "blend mode not evaluated" and "backdrop not known".
- **The layout's body size, and the heading inference that uses it, ignore hidden letters.**
  `PdfLayoutPage.BodyFontSize`, `PdfLayoutDocument.BodyFontSize`, and the body size of the heading inference are now
  computed from visible letters only (letters that are not `IsHidden`; undetermined letters count as visible), so many
  lines of hidden filler (white 4-point text) no longer pull the body size down and turn visible 12-point lines into
  headings (`HeadingSource = FontStatistics`). A page with only hidden letters keeps the size computed from all its
  letters. `PdfLayoutBlock.Font` still describes every letter of the block.

## Added Hidden-Text and Layout Members

- `PdfHiddenReasons.BlendModeUnevaluated` (4096): a blend mode that cannot be evaluated (see *Heuristic Reasons* under
  *Hidden Text and Optional Content*).
- `PdfHiddenReasons.BackdropUnknown` (8192): white or black text over a background PdfKit cannot see.
- `PdfHiddenReasons.Definite` and `PdfHiddenReasons.Undetermined`: masks of the reasons that make text hidden and of
  the reasons that leave its visibility undetermined (every single reason is in exactly one).
- `PdfLetter.IsVisibilityUndetermined`: an undetermined reason and no definite one; `PdfLetter.IsHidden` is now true
  for a definite reason only.
- `PdfTextStatistics.UndeterminedGlyphCount` and `UndeterminedGlyphReasonCounts`: the glyphs of undetermined
  visibility and the count of each undetermined reason, on `PdfPageText`, `PdfLogicalPage`, `PdfLayoutPage`, and
  (summed) `PdfLayoutDocument`. Render the pages where the count is above zero.
- `PdfLayoutBlock.IsVisibilityUndetermined` and `PdfLayoutWord.IsVisibilityUndetermined`: some letter has undetermined
  visibility. `IsHidden` of both, `IsEntirelyHidden`, `HiddenLetterCount`, and `PdfBlockTextOptions.ExcludeHiddenText`
  concern definitely hidden letters only.

# Migrating from 0.1.0-beta.10

The next release, 0.1.0-beta.11, changes the text of the layout model, the hidden-text detection, the reading and
writing of tagged structure, and the verification and signing of signatures. The library is before 1.0, so the changes
can break source compatibility, and no binary compatibility is kept for a beta: rebuild what you compile against it.
This chapter lists what changes after 0.1.0-beta.10; the chapter after it lists what changed before.

## Changed Signatures

- `PdfBlockTextOptions.ExpandLigatures` `bool` → `bool?`, and `PdfBlockTextOptions.UnicodeNormalization`
  `PdfUnicodeNormalization` → `PdfUnicodeNormalization?`. Both are `null` by default now, which takes the value of the
  same name in `PdfLayoutOptions.Text`; setting them (`ExpandLigatures = true`) compiles unchanged and wins over the
  layout's value. Reading them gives a nullable value, and, as the property types changed, a binary built against an
  earlier release must be rebuilt. No binary compatibility is kept for a beta (see *Block Text and Hyphenation*).

## Changed Behavior

- **Ranges, codes, and identifiers joined without a space.** `PdfLayoutBlock.GetText` with `LineBreaks = false` used to
  add a space when a line ended in a hyphen after a digit or before a digit ("10-" and "20" gave
  "10- 20", "ISO-" and "9001" gave "ISO- 9001"); it joins them without a space now, also with an en dash, the hyphens
  U+2010 and U+2011, and the figure dash U+2012. A hyphen next to a digit is never removed, with or without
  `Dehyphenate`.
- **`Dehyphenate` keeps the hyphen of a compound.** The hyphen is removed only when it is the break of a word: "under-"
  and "standing" still give "understanding", but "well-" and "known", "self-" and "contained", and "state-" and
  "of-the-art" keep their hyphens (they lost them). The document's own
  spelling decides first (a hyphenated form that occurs elsewhere in the document stays hyphenated), then the new
  `PdfBlockTextOptions.CompoundPrefixes`; an empty list switches off only that prefix rule, and the document's own
  spelling still takes precedence.
- **The text options of the layout reach the block text.** `PdfTextExtractionOptions.ExpandLigatures` and
  `UnicodeNormalization` of `PdfLayoutOptions.Text` were ignored by the layout; `PdfLayoutBlock.Text`, `GetText`, and
  the page and document text apply them now unless the `PdfBlockTextOptions` you pass sets the value. With the default
  options nothing changes.
- **Untagged pages get heading levels.** `PdfLayoutItem.HeadingLevel` was null on every page laid out by geometry and is
  now inferred from the font statistics of large or bold short blocks (source `FontStatistics`; see *Headings*), by
  default. Code that took a non-null `HeadingLevel` as proof of a tagged heading must test
  `HeadingSource == PdfLayoutHeadingSource.Structure` instead; set `PdfLayoutOptions.InferHeadings = false` to get the
  old null levels back. The levels of tagged pages, `StructureType`, and the text and bounds of every block do not
  change.
- **More hidden text is detected, and `LowContrast` is on by default.** The hidden-text heuristics are stricter, so a
  page that was clean can now report hidden glyphs, in `PdfLetter.HiddenReasons`, `PdfPageText.Statistics`,
  `IsHidden`, and, with `Mark` or `Exclude`, in the `HiddenText` issue, the layout's hidden words and blocks, and the
  text that `Exclude` and `PdfBlockTextOptions.ExcludeHiddenText` leave out (the default `Include` keeps all text):
  - `PdfHiddenReasons.LowContrast` (new) is reported by default: text whose WCAG contrast ratio with a known background
    is below `PdfTextExtractionOptions.MinimumContrast` (**1.1 by default**: gray 0.96 and lighter on white, not light
    gray text such as 0.85). Set `MinimumContrast = 1` to get the old behavior back.
  - Text inside a stroked shape (a hairline box, a ruled table cell) is compared with what lies behind the shape instead
    of being undecided, so white text in a white box is now `SameColorAsBackground`. A stroke is never a background or a
    cover.
  - Colors are compared in sRGB for every color space: Lab, separation (also at tint 0, which is the white of the
    paper), DeviceN, and ICC based colors (through their alternate space) were unknown and are converted now; CalGray
    and CalRGB are converted through their gamma and matrix instead of being taken as gray and RGB, so a calibrated
    color can differ from the old reading. 0.97 gray on white is now `SameColorAsBackground` (the 0.03 tolerance
    includes its edge). A separation of the `None` colorant matches any background.
  - `PdfHiddenReasons.BelowMinimumSize` measures the rendered glyph: besides the height (`PointSize`, unchanged), a
    glyph whose advance width is below a quarter of `MinimumVisibleFontSize` (a `1 Tz` sliver) is flagged.
  - `PdfHiddenReasons.GlyphDrawsNothing` (new) flags glyphs of embedded TrueType, OpenType, and CFF fonts whose outline
    is empty and glyphs of Type 3 fonts whose procedure paints nothing visible; white space and control characters are
    exempt.
  - `PdfPageImage.VisibleFraction` now also takes off the part of the image that later opaque rectangles and images
    cover (it was 1 for a partly covered image); a fully covered image still has `Occluded`, and its fraction is now 0.
    The setter is internal; the property type and name are unchanged. `PdfImageEvent.GetVisibleFraction` is unchanged:
    it cannot see later content.
  - Code that `switch`es over `PdfHiddenReasons` or lists the reasons must handle the new members (`LowContrast` = 1024
    and `GlyphDrawsNothing` = 2048); the existing values are unchanged. `pdfkit text --hidden mark` and the layout issue
    word them "low contrast with the background" and "glyph draws nothing".
- **Damaged and unusual document structures are read more strictly.** Nothing changes in signatures.
  - The embedded files and page labels report a name or number tree that is nested deeper than 32 levels as a
    `LimitReached` issue named `EmbeddedFileTreeDepth` or `PageLabelTreeDepth` (limit value 32) and `IsTruncated` (the
    deeper entries were left out without a word before); the entry limits keep the names `EmbeddedFileEntries` and
    `PageLabelEntries`. The parent tree of the structure tree reports it as a `LimitReached` issue named
    `ParentTreeDepth` (limit value 32).
  - A `/ToUnicode` map entry with an empty destination (`<41> <>`) now gives its code no text:
    `PdfDocumentFont.GetUnicode` returns null for it instead of falling back to the glyph name or the program's
    character map, and a map of only such entries is honored instead of ignored.
  - `PdfAChecker` reports `MissingUnicodeMapping` for a font whose `/ToUnicode` entry is dangling, not a stream, not a
    usable CMap, or a CMap that maps no code to any text (only empty destinations); it compares an empty information
    entry with the XMP metadata (`InformationMismatch`); and it counts two different direct profile streams in the
    output intents as two profiles.
  - Fonts with a CFF program whose charstring ends with `endchar` after two or three operands, or whose `kern` table
    states more pairs than its first subtable holds, or whose `GPOS` Coverage or ClassDef ranges are unsorted or
    overlap, are no longer subset or kerned from the damaged data: such a CFF font is embedded whole, and the damaged
    kerning subtable is ignored.
- **Letter-limit diagnostics cover the analyzed letters only.** With `PdfLayoutOptions.MaxLettersPerPage` reached, the
  unmapped, private use, and hidden counts of `PdfLayoutPage.Statistics`, their issues, and the content kind used to
  count glyphs beyond the limit; they count the analyzed letters now (hidden letters that `Exclude` dropped stay counted
  for the whole page).
- **`MaxRulingThicknessRatio` decides the thickness of filled rulings.** A filled rectangle thicker than 6 points was
  never a ruling, whatever the option said; the limit is the option times the body font size now, so tables drawn with
  thick bars on a large-font page are found, and a large ratio on a small-font page accepts bars it used to drop.
- **Timestamp chains are judged at the token's time, for time stamping.** The chain of a time-stamping authority that
  falls back to `PdfVerificationOptions.ChainPolicy` is evaluated at the time the token certifies instead of the
  policy's verification time, and every chain of an authority is built for the time-stamping purpose
  (id-kp-timeStamping) unless the policy names application policies of its own. A `TimestampChainPolicy` is used as
  given, so set its `VerificationTime` (for example to the token's time) yourself.
- **A timestamp token must come from a certificate reserved for time stamping.** A token signed by a certificate
  that has no critical extended key usage with id-kp-timeStamping, or that lists another purpose beside it (RFC 3161
  §2.3), is refused when `PdfDocumentSigner` is given it by an `IPdfTimestampClient`, and a signature or document
  timestamp with such a token is not a valid timestamp when it is verified.
- **A signature timestamp must use the requested digest algorithm.** `PdfDocumentSigner` refuses a token from an
  `IPdfTimestampClient` whose message imprint uses another algorithm than the signature's `PdfDigestAlgorithm` (a SHA-1
  token for a SHA-256 signature was embedded before).
- **`PdfVerificationOptions.MaxInputSize` bounds `Verify(Stream)`.** A stream longer than 1 GiB (the default) is refused
  with a `PdfFormatException` instead of being read into memory; raise the option for larger files.
- **`PdfFieldLock.Fields` is a copy.** The list is copied when it is set, so later changes to your list do not change
  the lock, and the list you read back is read-only (`Fields = names` compiles unchanged).
- **`PdfCertificateSigner` compares the public exponent too.** A separate RSA key with the certificate's modulus but
  another public exponent is refused (`ArgumentException`).
- **A saved tagged document is at least PDF 1.4.** `PdfStructureBuilder` raises `PdfDocument.Version` to 1.4 when a save
  writes structure and the version is lower (the header of a full save, the catalog `/Version` of an incremental one);
  a later version is kept. Before, a document set to 1.0 to 1.3 was saved as tagged PDF without its version raised.
- **`PdfStructureTree.Read` reads the parent tree, and `Issues` never changes.** The parent tree used for the reverse
  lookups (`FindElement`) is read, within `PdfStructureReadOptions.MaxNodes`, when the tree is read, not on the first
  lookup, and `PdfStructureTree.Issues` is a snapshot that already holds a node limit issue of the parent tree (it used
  to grow on the first lookup). `PdfUaChecker` therefore reports `UnreliableStructure` for such a tree.

## New Signing APIs

- `PdfVerificationOptions.MaxInputSize`: the most bytes `PdfSignatureVerifier.Verify(Stream, …)` reads (1 GiB by
  default, at least 1024; see *Verification Limits*).

## New Layout APIs

- `PdfLayoutItem.HeadingSource`, the enumeration `PdfLayoutHeadingSource` (`None`, `Structure`, `FontStatistics`), and
  `PdfLayoutOptions.InferHeadings`: where a heading level comes from, and the switch of the inference of heading levels
  on untagged pages (see *Headings*).
- `PdfBlockTextOptions.ExcludeHiddenText`, `UnmappedCharacter`, and `CompoundPrefixes`, and
  `PdfLayoutWord.GetText(PdfBlockTextOptions? options = null)`: visible-only text, the text of unmapped glyphs, the
  compound prefixes of de-hyphenation, and the cleaned text of a word (see *Block Text and Hyphenation*).

## New Core APIs

- `PdfFontInventory.Read`, `PdfFontInventory`, `PdfFontInventoryItem`, and `PdfFontInventoryOptions`: the fonts a
  document uses, whether each is embedded (`AllEmbedded`), and the pages that use it (see *Fonts Used by a Document*).
- `PdfJavaScriptInventory.Read`, `PdfJavaScriptInventory`, `PdfJavaScript`, `PdfJavaScriptLocation`, and
  `PdfJavaScriptInventoryOptions`: the JavaScript a document carries, with each script's location, trigger, page, field,
  and source, and the assertion "no JavaScript" (`IsEmpty && !IsTruncated`); the new issue kind
  `PdfIssueKind.JavaScriptDefect` (value 27) with the code `PdfErrorCodes.JavaScriptDefect` (`javascript.defect`) (see
  *JavaScript in a Document*).
- `PdfDocument.Linearization` and `PdfLinearization`: whether the file is linearized (fast web view), with the recorded
  file length, first page, page count, and hint stream, and `IsValid`, which is false when the length no longer matches,
  an incremental update follows the linearized revision, or the document was repaired; the library never writes a
  linearized file, so a save drops or invalidates it (see *Linearization*).
- `PdfDocument.ViewerPreferences` (`PdfViewerPreferences`), `PdfDocument.PageLayout`, and `PdfDocument.PageMode`: the
  viewer preferences of the catalog as a live, typed, writable view with nullable values (`null` when the file does not
  say, with a `MetadataDefect` warning in `Issues` for an unusable entry), and the page layout and page mode with the
  specification's defaults; the setters write the catalog, in a full save and in an incremental update; the enumerations
  `PdfPageLayout`, `PdfPageMode`, `PdfNonFullScreenPageMode`, `PdfReadingDirection`, `PdfPageBox`, `PdfPrintScaling`,
  and `PdfDuplexMode`, and the record `PdfPageRange` are new. `PdfUaChecker` reads the title display setting through the
  new view (no behavior change); the PDF/UA structure builder still writes it, and the value reads back through
  `DisplayDocTitle` (see *Viewer Preferences, Page Layout and Page Mode*).
- `PdfTextExtractionOptions.MinimumContrast` (a WCAG contrast ratio, 1 to 21, 1.1 by default, 1 turns it off) and the
  reasons `PdfHiddenReasons.LowContrast` and `PdfHiddenReasons.GlyphDrawsNothing` (see *Heuristic Reasons* under *Hidden
  Text and Optional Content*; `PdfLayoutOptions.Text` carries the option to the layout).

# Migrating from 0.1.0-beta.7

The next release finishes the work on the public surface: every public type or member has a use case and a documented
contract, and anything else is internal; there is no experimental tier. The library is before 1.0, so the changes break
source compatibility, and removed members have no `[Obsolete]` stub. This chapter lists what changes after
0.1.0-beta.7; the chapter after it lists what changed before.

## Experimental Marks Are Gone

The ten members that carried `[Experimental("PDFKIT0001")]` are ordinary public API with a written contract now (see
*Working with the Raw Object Graph*): `PdfDocument.Catalog`, `Trailer`, `GetObject`, `AddObject`, and `SetObject`;
`PdfSaveOptions.TrackedObjects`; `PdfContentOperation.Serialize`; and the types `PdfRevision`, `PdfSaveResult`, and
`PdfByteRange`. Their signatures are unchanged except where this chapter says so.

- Delete `<NoWarn>$(NoWarn);PDFKIT0001</NoWarn>` from your project files and `#pragma warning disable PDFKIT0001` from
  your code. The diagnostic no longer exists, so a suppression of it does nothing and is safe to leave until you clean
  up.
- No public type or member of any PdfKit library carries `[Experimental]` or `[Obsolete]` now, and a test keeps it so.

## Removed Members

| Old API | New API |
| --- | --- |
| `PdfPoint.FromTuple((x, y))` | `new PdfPoint(x, y)`, or the implicit conversion: `PdfPoint point = (x, y);` |
| `point.ToTuple()` | `var (x, y) = point;`, or the implicit conversion: `(double X, double Y) tuple = point;` |
| `PdfSaveResult.ObjectOffsets`, `ObjectIds` | Open the saved output: `PdfDocument.Open(bytes)` and `GetObject(id)` |

`PdfSaveResult` keeps `Length`, `StartOffset`, `CrossReferenceOffset`, `HasNewRevision`, and `GetPositions`.

## Changed Signature

- `PdfContentInterpreter.RunForm(form, resolver, initialTransform = null, cancellationToken = default)` →
  `RunForm(form, resolver, initialTransform = null, inheritedResources = null, cancellationToken = default)`. A call
  that passed the token as the fourth argument names it now:
  `RunForm(form, document, matrix, cancellationToken: token)`.
- `PdfPageImage.TryExportFile(out file, out reason)` → `TryExportFile(out file, out reason, cancellationToken =
  default)`. Source that calls it with two arguments compiles unchanged, but the method has a new signature in the
  metadata, so a binary compiled against the earlier one must be rebuilt (it throws `MissingMethodException`
  otherwise). A canceled token throws `OperationCanceledException` (see *Exporting Embedded Images to Files*).

## New APIs

- `PdfDocumentInfo.FindText(key)`, `GetCustomEntries()`, and `SetCustomEntry(key, value)`: read any text entry of the
  document information (a date as the text it is stored as), list the custom text entries, and set or remove one,
  instead of editing `Info.Dictionary` (see *Document Information*).
- `PdfDocumentInfo.Trapped` and the enumeration `PdfTrapped` (`False`, `True`, `Unknown`): read and set the `/Trapped`
  name of the document information, `null` when absent; it is not a custom text entry, so `SetCustomEntry("Trapped",
  ...)` refuses it, and `pdfkit metadata --set Trapped=True` uses the property (see *Document Information*).
- `PdfContentInterpreter.RunForm(..., inheritedResources)`: a form without `/Resources` uses the resources you pass, as
  a form drawn by `Do` uses those of its invoking content, instead of copying the stream with a `/Resources` entry added
  (see *Interpreting Content with a Custom Device*).
- The `annotationSubtype` context key of an `AnnotationDefect` issue: the `/Subtype` of an `/Annots` entry that was
  skipped, instead of reading `page.Dictionary` to find it (see *The Issue Model*).
- Documentation: the chapter *Working with the Raw Object Graph* (the contract, worked examples, and the recipe for the
  document as it was signed), the `PdfErrorCodes` constants by name in *Error Codes*, the context keys of
  `PdfIssue`, and API Reference entries for the builders, optional content, and exported images.

# Migrating from 0.1.0-beta.6

The releases after 0.1.0-beta.6 make the API consistent (see the API design standard of the repository). The library is
before 1.0, so the changes break source compatibility, and removed members have no `[Obsolete]` stub: the compiler
errors are the guide. Each section lists what a change replaces; later changes append their own sections.

## Diagnostics and Failure Model

One issue model (see *The Issue Model*) and one failure model replace the many carriers of the earlier releases.

| Old API | New API |
| --- | --- |
| `PdfExtractionIssue` | `PdfIssue` |
| `PdfExtractionIssueKind` | `PdfIssueKind` |
| `PdfExtractionIssueSeverity` | `PdfIssueSeverity` |
| `PdfStructureIssue`, `PdfStructureIssueKind` | `PdfIssue` (kind `StructureDefect`) |
| `PdfAnnotationIssue` | `PdfIssue` (kind `AnnotationDefect`) |
| `page.GetAnnotations(out var issues)` | `page.ReadAnnotations()` |
| `page.GetContentStreams(out var issues)` | `page.ReadContentStreams()` |
| `page.GetContentOperations(out var issues)` | `page.ReadContentOperations()` |
| `page.GetContentOperations(max, out var issues)` | `page.ReadContentOperations(max)` |
| `PdfContentParser.Parse(content, out var issues)` | `PdfContentParser.ParseWithIssues(content)` |
| `document.ValidatePages()` of `PdfExtractionIssue` | The same call, returning `IReadOnlyList<PdfIssue>` |
| `annotation.GetAppearance(kind, out var problem)` | `annotation.ReadAppearance(kind)` |
| `font.Warnings` (strings) | `font.Issues` (`PdfIssue` values) |
| `PdfFunction.Load` returning `null` | `PdfFunction.TryLoad`, or catch `PdfException` |
| `PdfFunction.LoadAll` returning `null` | `PdfFunction.TryLoadAll`, or catch `PdfException` |

Notes:

- `PdfExtractionIssue*` to `PdfIssue*` is a search and replace: the members are the same, plus the kind
  `AnnotationDefect`. `PdfIssue` is the shared issue of every reader, not only of extraction.
- A structure defect has the kind `StructureDefect` (`LimitReached` for the depth and node limits, which name `MaxDepth`
  or `MaxNodes`). The old kind is the context entry `source`, and the code says which defect it is
  (`structure.cyclic-element`, `structure.invalid-kid`, and so on). `PdfStructureTree.Issues` is an
  `IReadOnlyList<PdfIssue>`.
- An annotation issue has the code `annotation.defect`. `Index` is the context entry `annotationIndex` (absent for the
  `/Annots` array itself, which had -1), and `PageIndex` names the page.
- The `Read...` methods return a `PdfReadResult` that deconstructs:
  `var (annotations, issues) = page.ReadAnnotations();`. The `Get...` methods are unchanged and return the value alone.
  `ReadContentOperations` takes an optional `long? maxBytes` (null for 64 MiB).
- `ReadAppearance` reports the old `problem` string as the `Message` of an `AnnotationAppearance` issue, which has the
  annotation in `ObjectId` and the context entry `annotationIndex`, and no page index.
- Each `font.Issues` entry is a `FontDefect` warning with the code `font.defect`; its `Message` is the old string.
- `PdfFunction.Load` and `LoadAll` never return `null` now: they throw a `PdfException` with `format.malformed`,
  `feature.unsupported`, or `limit.exceeded`, by the reason that `TryLoad` reports. `if (PdfFunction.Load(...) is null)`
  becomes `if (!PdfFunction.TryLoad(..., out var function, out var failure))`.
- `PdfDocument.Issues` keeps its call sites and returns the same snapshot until an edit discards it.
- An undefined `PdfEmbeddedFileOptions.Relationship` now throws `ArgumentOutOfRangeException` when the property is set,
  instead of an `ArgumentException` from `PdfEmbeddedFileBuilder.Add`; an undefined `PdfImportOptions.StructureWrapper`
  is refused the same way. A visibility expression or an interpreter depth limit that is exceeded reports its bound
  in the issue's `LimitName` and `LimitValue`.

## Stable Codes

| Old behavior | New behavior |
| --- | --- |
| Decoded size overflow: `limit.exceeded` | `limit.decoded-size` |
| Unreadable content over its size limit: `content.unreadable` | `limit.decoded-size`, with `LimitName` |
| Predictor row size: `limit.exceeded` | `format.predictor-row-size` |
| Too many xref entries: `limit.exceeded` | `format.xref-invalid` |
| Too many filters: `limit.exceeded` | `format.stream-invalid` |
| Structure issues: `structure.defect` | One code per defect, such as `structure.invalid-kid` |
| No code on UA, PDF/A, signature issues | `pdfua.*`, `pdfa.*`, `signature.*` codes and a severity |
| Missing predefined CMap: `font.defect` | `font.cmap-unavailable` |

Notes:

- `limit.*` now only means that a budget was exhausted (see *Error Codes*). A decoded size beyond its limit has the code
  `limit.decoded-size` as an exception and as an issue, for a filter that expands past the limit, unfiltered data larger
  than the limit, a page content larger than the limit, an object stream, the decoding budget, and a PNG larger than the
  supported size. A bound on the shape of one input (the predictor row size, the entries of a cross-reference section,
  the filters of a stream) is malformed data with a `format.*` code.
- The unreadable-content issue of a spent decoded-size limit now has `LimitName` `MaxContentBytes`, its `LimitValue`,
  and `ResourceCategory` `XObject` for a form. Content that is unreadable for another reason keeps `content.unreadable`,
  and a spent `MaxContentValues` budget is `limit.exceeded` with that `LimitName`. Remove any match on the message text.
- `PdfUaIssue`, `PdfAIssue`, and `PdfSignatureIssue` implement `IPdfIssue` with a `Code` and a `Severity` (additive).
- A font whose predefined CMap no provider has: reference the CJK package or call `PdfKitCjk.Register()`.
- `PdfCertificateSigner.SignHashAsync` throws a `PdfSigningException` (code `signing.failed`) instead of a
  `CryptographicException` for a private key the platform cannot use; the platform exception is the `InnerException`.

## Tool Output

| Old output | New output |
| --- | --- |
| `text --show-issues`: `page N: [Severity] Kind: Message` | The same with ` (code)` appended |
| `check-ua`: `{Kind} (page N): {Message}` | The same with ` (code)` appended |
| `check-pdfa`: `{Kind}: {Message}` | The same with ` (code)` appended |
| `verify`: `Issue: {Message}` | The same with ` (code)` appended |

The output is for people; a program reads the code through the library.

## Options

All options are `sealed record` types with `init`-only properties, a shared `Default`, and `null` meaning `Default` at
the API boundary. A property is validated when it is set: a value outside its documented range throws
`ArgumentOutOfRangeException` (or `ArgumentNullException`) from the `init` accessor, so a bad value is reported where it
is written. Combinations of properties that depend on each other are checked when the options are used.

- `PdfSaveOptions`, `PdfImportOptions`, `PdfEmbeddedFileOptions`, `PdfSignatureOptions`, `PdfDocumentTimestampOptions`,
  `PdfVerificationOptions` as classes → `sealed record` types (use `with`; reference types such as a signer or a chain
  policy are compared by reference); each has a `Default`
- `new PdfContentInterpreter(device, new PdfInterpreterOptions { MaxFormDepth = -1 })` throws from the constructor →
  `new PdfInterpreterOptions { MaxFormDepth = -1 }` throws `ArgumentOutOfRangeException` when it is built
- `new PdfTextExtractor(page, options)` or `PdfTextExtractor.Extract` throws for invalid text options → the options
  throw when the invalid value is set (`UnmappedCharacter = null` is an `ArgumentNullException`)
- `PdfStructureTree.Read`, `PdfLogicalStructure.Read` throw for invalid options → `PdfStructureReadOptions`,
  `PdfLogicalReadingOptions` throw when the value is set
- `PdfSignatureOptions`, `PdfDocumentTimestampOptions`, `PdfVerificationOptions` throw `ArgumentException` when used →
  `ArgumentOutOfRangeException` when the scalar is set (the appearance and the field lock are still checked when
  signing)
- `PdfSaveOptions` with an undefined mode or format, or null tracked objects, throws `ArgumentException` when saving →
  throws when the value is set
- `new PdfLayoutOptions { HiddenText = x }` →
  `new PdfLayoutOptions { Text = new PdfTextExtractionOptions { HiddenText = x } }`
- `new PdfLayoutOptions { OptionalContent = x }` →
  `new PdfLayoutOptions { Text = new PdfTextExtractionOptions { OptionalContent = x } }`
- `new PdfLayoutOptions { AnnotationAppearances = x }` →
  `new PdfLayoutOptions { Text = new PdfTextExtractionOptions { AnnotationAppearances = x } }`
- `new PdfWordOptions { ApplyActualText = x }`, `{ UnmappedCharacter = x }` → `PdfLayoutOptions.Text` with
  `ApplyActualText` or `UnmappedCharacter`

The layout no longer has a precedence rule between its own settings and those of `Text`: `PdfLayoutOptions.Text` is the
one place for the text rules of the layout. The step options of the layout (`PdfWordOptions`, `PdfLineOptions`,
`PdfBlockOptions`, and so on) are still checked when the options are used, because their ratios depend on each other.

## Builders

The builders keep one of three lifecycles: the content builder (`PdfContentBuilder`) stores its result only on an
explicit `Finish()`; the document-feature builders (`OutlineBuilder`, `NamedDestinationBuilder`, `EmbeddedFileBuilder`,
`StructureBuilder`) are completed implicitly, and again when something is added, before a save or before the matching
read model is read; and the scoped builders (`PdfStructureElementBuilder`, `PdfMarkedContentScope`) are disposed to end.

- `document.OutlineBuilder.ReplaceExisting = true;` → `document.OutlineBuilder.Replace();` before the first save
  (`ReplacesExisting` reads it)
- `element.SetTableSummary("x")`, `SetListNumbering(x)`, `SetPlacement(x)`, `SetTableScope(x)`, `SetBoundingBox(x)` →
  `element.TableSummary = "x"`, `ListNumbering = x`, `Placement = x`, `TableScope = x`, `BoundingBox = x` (read back;
  `null` removes the attribute; `SetTableSummary(null)` threw, the property accepts it)
- `document.StructureBuilder.Language = "en"` → `document.Language = "en"` (the document language is settable)

## Interpreter Budgets and Statistics

New in this release; nothing is removed. A renderer that counted what its nested interpreters consumed itself, by
decoding and parsing the content and fonts a second time, can use the exact figures of the library instead.

- Hand each nested interpreter `PdfInterpreterOptions` reduced by the amount consumed so far → Give every interpreter
  `new PdfInterpreterOptions { SharedBudget = budget }` with one `new PdfInterpreterBudget(limits)`
- Re-decode content and font streams and re-derive the parsed value units to count them →
  `PdfContentInterpreter.Statistics` after the run, or `budget.Consumed`
- Count a font once per render yourself → A font is charged once to the budget when it is loaded into the shared
  `PdfInterpreterCache`

The counts of the per-run limits are now those of the work done: the operation, glyph, image, shading, and path segment
that would exceed a limit is not counted (it was before, which only the issue text could show).

## Overloads, Cancellation, and Call Shapes

A method that had an overload only to take a `CancellationToken` or a default now has one signature with a trailing
optional parameter, so the call text of most programs is unchanged (a program that compiled before recompiles; code that
binds a method group, a delegate, or reflection to a specific overload must be updated).

- `Run(page)`, `Run(page, matrix)`, `Run(page, matrix, token)` of `PdfContentInterpreter` →
  `Run(page, matrix = null, token = default)`; a `null` matrix is the identity
- `Run(operations, resources, resolver, matrix[, token])`, `RunForm(form, resolver, matrix[, token])` → the same with
  `PdfMatrix? matrix = null` and a trailing optional token
- `new PdfContentInterpreter(device, options, cache)` → one constructor, `cache` optional (`null` gives the interpreter
  its own)
- `PdfTextExtractor.Extract(page[, options][, token])`, `ExtractAnnotationAppearances` → one method with optional
  `options` and token
- `PdfImageExtractor.Extract`, `PdfStructureTree.Read`, `PdfStructureContent.Link`, `PdfLogicalStructure.Read` and
  `ReadPage`, `PdfLayoutAnalyzer.Analyze`, `AnalyzePage`, `AnalyzeLetters` → one method each with optional `options` and
  token
- `PdfStructureContent.Link(tree, page, text, images, annotations)` →
  `PdfStructureContent.LinkExtracted(tree, page, text, images, annotations[, token])`
- `PdfDocument.Open(byte[] data, ...)` → `Open(ReadOnlyMemory<byte> data, ...)` (the array converts; a `null` array is
  empty data and throws `PdfFormatException`, not `ArgumentNullException`)
- `PdfDocument.Open(x, password, options)` with options required → `Open(x, password = null, options = null)`; `null`
  options are `PdfOpenOptions.Default`
- `document.ImportPages(source, indexes, insertIndex[, options])` →
  `ImportPages(source, indexes, new PdfImportOptions { InsertIndex = insertIndex })`
- `ImportPages(source, indexes, options)`, `AppendDocument(source, options)` with options required → `null` options are
  `PdfImportOptions.Default`; `AppendDocument` ignores `InsertIndex`
- `page.AddLinkAnnotation(rect, "https://...", ...)` → `page.AddLinkAnnotation(rect, new Uri("https://..."), ...)`
  (`new Uri(text, UriKind.RelativeOrAbsolute)` for a variable)
- `page.AddLinkAnnotation(rect, targetPage, left, top, ...)` →
  `page.AddLinkAnnotation(rect, PdfDestinationTarget.Position(targetPage, left, top), ...)`, or
  `PdfDestinationTarget.Fit(targetPage)`
- `page.AddNamedDestinationLink(rect, name, ...)` →
  `page.AddLinkAnnotation(rect, PdfDestinationTarget.Named(name), ...)`
- `page.GetContentData()`, `GetContentData(maxBytes)` → `GetContentData(long? maxBytes = null)`
- `stream.GetDecodedData(resolver)`, `GetDecodedData(resolver, maxBytes)` →
  `GetDecodedData(resolver = null, long? maxBytes = null)`
- `embeddedFile.GetBytes()`, `GetBytes(maxBytes)`; `pageImage.GetJbig2GlobalsBytes()`, `GetJbig2GlobalsBytes(maxBytes)`
  → one method with `long? maxBytes = null`
- `page.GetContentOperations()`, `GetContentOperations(maxBytes)` → `GetContentOperations(long? maxBytes = null)`
- `PdfEmbeddedFont.Load(byte[])`, `PdfImage.FromJpeg(byte[])`, `PdfImage.FromPng(byte[])` → the `ReadOnlySpan<byte>`
  method (the array converts; a `null` array is empty data and throws `PdfFormatException`)
- `GetLettersIn(PdfRectangle)`, `GetTextIn(PdfRectangle)` of `PdfPageText`, `PdfLetter.IsIn(PdfRectangle)`,
  `PdfLayoutPage.GetWordsIn(PdfRectangle)` and `GetTextIn(PdfRectangle)`, `PdfPage.ToDisplay(PdfRectangle)` → the
  `PdfQuadrilateral` method; a `PdfRectangle` converts implicitly (`PdfQuadrilateral.FromRectangle` gives the same
  value)
- `Func<...> f = PdfDocument.Open;` (a method group over a specific overload) → a lambda that calls `Open` with the
  arguments you mean

The analyzer rules RS0026 and RS0027 are enforced for the libraries. The sets that cannot satisfy them because their
members differ in the type of their first parameter (`PdfDocument.Open`, `PdfPage.AddLinkAnnotation`,
`PdfContentInterpreter.Run`) carry a justified suppression on each member.

## Vocabulary

One word for one idea: the names follow the verb, boolean, date, and raw/parsed rules of the API design standard. The
members keep their meaning; only the name changes (the compiler errors are the guide).

- Flags enumerations are plural: `PdfAnnotationFlag` → `PdfAnnotationFlags`, `PdfFormFieldFlag` →
  `PdfFormFieldFlags`, `PdfHiddenReason` → `PdfHiddenReasons`, `PdfEmbeddedFileSource` → `PdfEmbeddedFileSources`
  (their members are unchanged)
- Color spaces: the device color space enumeration `PdfColorSpace` → `PdfDeviceColorSpace` (`PdfColor.Space`,
  `PdfTransparencyGroup.ColorSpace`), and the typed color space class `PdfColorSpaceInfo` → `PdfColorSpace` (with the
  subclasses `PdfIndexedColorSpace` and so on). Rename in this order so that no name changes its meaning twice. Code
  that named the device enumeration `PdfColorSpace` now names `PdfDeviceColorSpace`; code that named
  `PdfColorSpaceInfo` now names `PdfColorSpace`
- Raw object and parsed model: the raw COS object has the `Raw` prefix and the parsed model has the plain name.
  `PdfPageImage.ColorSpace` (the object) → `RawColorSpace` and `PdfPageImage.ColorSpaceInfo` → `ColorSpace`;
  `PdfColorState.ColorSpace` → `RawColorSpace`; `PdfContentScope.GroupColorSpace` → `RawGroupColorSpace`;
  `PdfGraphicsState.SoftMask` (the dictionary) → `RawSoftMask` and `SoftMaskInfo` → `SoftMask`;
  `PdfGraphicsState.BlendMode` (the object) → `RawBlendMode`; `PdfSeparationColorSpace.TintTransform` (the object) →
  `RawTintTransform` and `TintTransformFunction` → `TintTransform`. Code that read `image.ColorSpace` as the object must
  now read `image.RawColorSpace`; code that read `image.ColorSpaceInfo` now reads `image.ColorSpace`, and the same holds
  for `SoftMask`: the old name now has the other meaning, so search for every use
- Dates: `PdfAnnotation.Modified` → `ModificationDate`, `CreationDateText` → `RawCreationDate`, `ModifiedText` →
  `RawModificationDate`; `PdfEmbeddedFile` and `PdfEmbeddedFileOptions` `Created` → `CreationDate` and `Modified` →
  `ModificationDate`; `PdfXmpInfo.CreateDate` → `CreationDate` and `ModifyDate` → `ModificationDate` (`Date` stays: it
  is `dc:date`); the review state `PdfAnnotationReviewState.Date` → `ChangeTime`, `ReviewDate` → `ReviewTime`, and
  `MarkedDate` → `MarkedTime` (they are the times of state changes, not the creation or modification of an object)
- Booleans: `PdfMarkInfo.Marked`, `Suspects`, `UserProperties` → `IsMarked`, `HasSuspects`, `HasUserProperties`;
  `PdfAnnotationReviewState.Marked` → `IsMarked`; `PdfTransparencyGroup.Isolated` and `Knockout` → `IsIsolated` and
  `IsKnockout`; `PdfPathEvent.Close`, `Fill`, `Stroke` → `IsClosed`, `IsFilled`, `IsStroked`; `PdfStateEvent.Applied`
  and `Stored` → `IsApplied` and `IsStored`; `PdfPageImage.Interpolate` → `IsInterpolated`;
  `PdfLetter.IsInHiddenOptionalContent` and `PdfPageImage.IsInHiddenOptionalContent` → `IsOptionalContentHidden` (the
  name the events and scopes already used)
- The character code is not the diagnostic code: `PdfLetter.Code`, `PdfGlyphEvent.Code`, and `PdfCharacterCode.Code`
  (the integer) → `CharacterCode`; `Code` is only the string of a diagnostic
- Device callbacks: override `BeforeOperation` instead of `Operation`, and `AfterOperation` instead of
  `OperationExecuted` (`PdfOperationEvent.Operation`, the operation itself, is unchanged)
- `PdfLayoutPage.Width` and `Height` → `DisplayWidth` and `DisplayHeight`, like `PdfPage`
- `PdfLayoutRegionSource` (`Tagged`, `Geometric`) → `PdfLayoutSource` (`Structure`, `Geometry`), the one source
  enumeration of the layout
- `PdfStructureElement.Elements` (a lazy property) → `EnumerateElements()`
- `page.GetContentOperations()`, `ReadContentOperations()`, and `PdfContentParser.Parse...` return
  `IReadOnlyList<PdfContentOperation>`, not `List<PdfContentOperation>`: call `.ToList()` before inserting or removing
  operations, then store the list with `SetContent`
- `ShowText(params PdfTextItem[])` → `ShowText(params ReadOnlySpan<PdfTextItem>)`: the call text is unchanged, and the
  string and number items still convert implicitly

## Points

A point is a `PdfPoint(X, Y)`, never an unnamed tuple.

- `(double X, double Y)` as the type of `PdfMatrix.Transform`, `PdfPage.ToDisplay(x, y)`, `PdfLetter.Origin` and
  `EndPoint`, `PdfGlyphEvent.Origin` and `Advance`, `PdfPathSegment.Point1` to `Point4` and `GetPoint`, and the corners
  of `PdfQuadrilateral` → `PdfPoint`. `var (x, y) = letter.Origin;` and `letter.Origin.X` compile as before, and the
  point converts implicitly to and from the tuple, so code that names the tuple type or passes a tuple keeps compiling;
  `Assert.Equal((1.0, 2.0), point)` style comparisons need `new PdfPoint(1.0, 2.0)`
- `PdfGlyphOffset(X, Y)` → `PdfPoint(X, Y)` (`PdfGlyphRun.Offsets` and the constructor take points)
- New: `PdfRectangle.FromSize(x, y, width, height)` builds a rectangle from a corner and a size, the shape that
  `PdfContentBuilder.Rectangle` and `PdfDisplayRectangle` already take

## Optional Features Are Never Null

The read model of an optional document feature is never `null`; it says whether the feature is there. This is a silent
change: a test for `null` no longer finds a missing feature, and no compiler error says so.

- `document.Form is null` → `!document.Form.IsPresent`
- `document.PageLabels is null` → `!document.PageLabels.IsPresent`
- `document.OptionalContent is null` → `!document.OptionalContent.IsPresent`
- Code that dereferenced after a `null` check keeps working. Code that relied on `null` (for example
  `document.Form?.Fields.Count ?? 0` or `if (document.Form is { } form)`) now always takes the non-null branch: the form
  is empty, with no fields, no widgets, and no issues. A document without optional content shows everything
  (`IsVisible` returns `true`), and without page labels every page is labeled with its decimal number
- `Encryption` and `GetXmpInfo()` stay nullable: they are single values, not read models

## Predefined Names

The predefined `PdfName` properties are internal, because a partial list of names is a convenience and not a contract.
Each removed property is a name that equals its own property name, so every one has the same replacement: the name
compares by value, so `new PdfName("Kids")` or `PdfName.Of("Kids")` equals the name that was predefined; `Of` shares
the instance of the common names and creates every other name without caching it.

| Old | New |
| :-- | :-- |
| `PdfName.A` | `PdfName.Of("A")` |
| `PdfName.Annots` | `PdfName.Of("Annots")` |
| `PdfName.ASCII85Decode` | `PdfName.Of("ASCII85Decode")` |
| `PdfName.ASCIIHexDecode` | `PdfName.Of("ASCIIHexDecode")` |
| `PdfName.Author` | `PdfName.Of("Author")` |
| `PdfName.B` | `PdfName.Of("B")` |
| `PdfName.Catalog` | `PdfName.Of("Catalog")` |
| `PdfName.Contents` | `PdfName.Of("Contents")` |
| `PdfName.Count` | `PdfName.Of("Count")` |
| `PdfName.CreationDate` | `PdfName.Of("CreationDate")` |
| `PdfName.Creator` | `PdfName.Of("Creator")` |
| `PdfName.CropBox` | `PdfName.Of("CropBox")` |
| `PdfName.D` | `PdfName.Of("D")` |
| `PdfName.DecodeParms` | `PdfName.Of("DecodeParms")` |
| `PdfName.Dest` | `PdfName.Of("Dest")` |
| `PdfName.Encrypt` | `PdfName.Of("Encrypt")` |
| `PdfName.Extends` | `PdfName.Of("Extends")` |
| `PdfName.Filter` | `PdfName.Of("Filter")` |
| `PdfName.First` | `PdfName.Of("First")` |
| `PdfName.FlateDecode` | `PdfName.Of("FlateDecode")` |
| `PdfName.ID` | `PdfName.Of("ID")` |
| `PdfName.Index` | `PdfName.Of("Index")` |
| `PdfName.Info` | `PdfName.Of("Info")` |
| `PdfName.Keywords` | `PdfName.Of("Keywords")` |
| `PdfName.Kids` | `PdfName.Of("Kids")` |
| `PdfName.Length` | `PdfName.Of("Length")` |
| `PdfName.MediaBox` | `PdfName.Of("MediaBox")` |
| `PdfName.Metadata` | `PdfName.Of("Metadata")` |
| `PdfName.ModDate` | `PdfName.Of("ModDate")` |
| `PdfName.N` | `PdfName.Of("N")` |
| `PdfName.ObjStm` | `PdfName.Of("ObjStm")` |
| `PdfName.P` | `PdfName.Of("P")` |
| `PdfName.Page` | `PdfName.Of("Page")` |
| `PdfName.Pages` | `PdfName.Of("Pages")` |
| `PdfName.Parent` | `PdfName.Of("Parent")` |
| `PdfName.Prev` | `PdfName.Of("Prev")` |
| `PdfName.Producer` | `PdfName.Of("Producer")` |
| `PdfName.Resources` | `PdfName.Of("Resources")` |
| `PdfName.Root` | `PdfName.Of("Root")` |
| `PdfName.Rotate` | `PdfName.Of("Rotate")` |
| `PdfName.Size` | `PdfName.Of("Size")` |
| `PdfName.StructParent` | `PdfName.Of("StructParent")` |
| `PdfName.StructParents` | `PdfName.Of("StructParents")` |
| `PdfName.Subject` | `PdfName.Of("Subject")` |
| `PdfName.Subtype` | `PdfName.Of("Subtype")` |
| `PdfName.Title` | `PdfName.Of("Title")` |
| `PdfName.Type` | `PdfName.Of("Type")` |
| `PdfName.Version` | `PdfName.Of("Version")` |
| `PdfName.W` | `PdfName.Of("W")` |
| `PdfName.XRef` | `PdfName.Of("XRef")` |
| `PdfName.XRefStm` | `PdfName.Of("XRefStm")` |

## Statistics of Glyphs

- `text.HiddenGlyphCount`, `HiddenGlyphReasonCounts`, `UnmappedGlyphCount`, and `PrivateUseCount` of `PdfPageText`,
  `PdfLogicalPage`, `PdfLayoutPage`, and `PdfLayoutDocument` → `text.Statistics.HiddenGlyphCount` and so on:
  `Statistics` is a `PdfTextStatistics` with the same four members. For a layout document the statistics are the sums
  over its pages (the hidden glyphs per reason included, which the document did not have before)

## Signatures

- `PdfSignatureInfo.ByteRange` and `PdfSigningResult.ByteRange` (`IReadOnlyList<long>`, four values `[0, a, b, c]`) →
  `IReadOnlyList<PdfByteRange>` of the two ranges `(0, a)` and `(b, c)`: `info.ByteRange[1]` (a) is
  `info.ByteRange[0].Length`, and `info.ByteRange[2]` (b) is `info.ByteRange[1].Offset`. The list is empty when the
  entry is malformed, as before

## Internal Structure

Nothing changes for callers: the Core source folders form layers (a Foundation folder holds the geometry, the colors,
and the issue model that the other folders share), a test fixes which folder may depend on which, and the public
namespaces stay `DemaConsulting.PdfKit` and `DemaConsulting.PdfKit.Objects` (the other libraries use their own single
namespace). No public type is in a folder namespace.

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

The folder of the log file is created when it does not exist, for example with `--log artifacts/logs/tool.log`. An
existing log file is replaced, not appended to, and only once the new log is open, so a log that cannot be opened
keeps the previous one. A link or hard link at the log path is replaced as a name; the file it points to is not changed.
The log file must not be a file the command uses: a `--log` path that names an input or an output of the command (or the
`--results` file), however it is spelled, is refused with an error before any file is touched, so
`pdfkit merge -o result.pdf input.pdf --log input.pdf` never destroys `input.pdf`.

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

Create a three-page report with a heading, a rule, and a centered page number on every page, using two standard
fonts; the font dictionaries are added to the document once and shared by the pages:

```csharp
using DemaConsulting.PdfKit;

using var document = PdfDocument.Create();
document.Info.Title = "Weekly Status";
document.Info.Creator = "Status Reporter";
var heading = PdfStandardFont.HelveticaBold;
var body = PdfStandardFont.Helvetica;

string[] headings = ["Summary", "Progress", "Risks"];
for (var index = 0; index < headings.Length; index++)
{
    var page = document.AddPage(PdfPageSize.Letter);
    var footer = $"Page {index + 1} of {headings.Length}";
    var footerX = (PdfPageSize.Letter.Width - body.MeasureWidth(footer, 10)) / 2;
    page.BeginContent()
        .BeginText()
        .SetFont(heading, 20).MoveText(72, 720).ShowText(headings[index])
        .EndText()
        .SetStrokeColor(PdfColor.FromGray(0.5))
        .MoveTo(72, 710).LineTo(540, 710).Stroke()
        .BeginText()
        .SetFont(body, 10).MoveText(footerX, 36).ShowText(footer)
        .EndText()
        .Finish();
}

document.Save("weekly-status.pdf");
```

The builder encodes the text for the font, so characters such as `(` or `é` need no escaping.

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

using var document = PdfDocument.Open("signed.pdf");
var page = document.AddPage(PdfPageSize.Letter);
page.BeginContent()
    .BeginText()
    .SetFont(PdfStandardFont.Helvetica, 14)
    .MoveText(72, 720)
    .ShowText("Reviewed and accepted, 2026-12-08")
    .EndText()
    .Finish();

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

## Example 10: Embedded Font with a Fallback

Draw a heading with characters beyond the WinAnsi set in an embedded font, falling back to Helvetica (and plain ASCII
text) when the font cannot be loaded or embedded:

```csharp
using DemaConsulting.PdfKit;

PdfFont font;
string heading;
try
{
    font = PdfEmbeddedFont.Load("NotoSans-Regular.ttf");
    heading = "Tolerance: 4.7 kΩ ± 5 %";
}
catch (Exception ex) when (ex is PdfException or IOException)
{
    // PdfFontLicenseException, PdfFormatException, and PdfUnsupportedFeatureException are PdfExceptions
    Console.Error.WriteLine($"Using Helvetica: {ex.Message}");
    font = PdfStandardFont.Helvetica;
    heading = "Tolerance: 4.7 kOhm +/- 5 %";
}

using var document = PdfDocument.Create();
document.AddPage(PdfPageSize.A4).BeginContent()
    .BeginText()
    .SetFont(font, 20)
    .MoveText(72, 770)
    .ShowText(heading)
    .EndText()
    .Finish();
document.Save("multilingual.pdf");
```

When the font loads, the saved document embeds a subset of it holding only the glyphs of the heading, with a
ToUnicode map, so the heading can be searched and copied.

## Example 11: Finding Text on a Page

Find a phrase on every page and report where it is displayed. The plain text inserts nothing between letters, so the
search joins the letters' own text and remembers which letter each character comes from; the area of a match is the
union of its letters' display boxes:

```csharp
using System.Text;
using DemaConsulting.PdfKit;

using var document = PdfDocument.Open("invoice.pdf");
const string Phrase = "Total";
foreach (var page in document.Pages)
{
    // Join the letters' text, remembering the letter each character comes from
    var letters = PdfTextExtractor.Extract(page).Letters;
    var text = new StringBuilder();
    var letterOf = new List<int>();
    for (var index = 0; index < letters.Count; index++)
    {
        var letterText = letters[index].Text ?? "\uFFFD";
        text.Append(letterText);
        letterOf.AddRange(Enumerable.Repeat(index, letterText.Length));
    }

    var all = text.ToString();
    for (var at = all.IndexOf(Phrase, StringComparison.Ordinal); at >= 0;
         at = all.IndexOf(Phrase, at + 1, StringComparison.Ordinal))
    {
        // The display-space area of the match: the union of its letters' boxes
        var boxes = Enumerable.Range(letterOf[at], letterOf[at + Phrase.Length - 1] - letterOf[at] + 1)
            .Select(index => letters[index].DisplayBounds)
            .ToList();
        var left = boxes.Min(box => box.X);
        var top = boxes.Min(box => box.Y);
        var right = boxes.Max(box => box.Right);
        var bottom = boxes.Max(box => box.Bottom);
        Console.WriteLine($"page {page.Index + 1}: \"{Phrase}\" at ({left:0.#}, {top:0.#})-" +
                          $"({right:0.#}, {bottom:0.#}) in {letters[letterOf[at]].FontName}");
    }
}

// page 1: "Total" at (72, 103.4)-(100.7, 114.5) in Helvetica-Bold
```

The search is case-sensitive, so "Subtotal" on the line above does not match. Text with replacement text is matched as
the glyphs show it; search `PdfPageText.Text` instead to match the replacement text.

## Example 12: Tagged Document to Outline

Write the outline of a tagged document from its structure, and fall back for the pages whose tags do not cover their
text:

```csharp
using DemaConsulting.PdfKit;

using var document = PdfDocument.Open("manual.pdf");
var logical = PdfLogicalStructure.Read(document);
if (!logical.IsUsable)
{
    var pages = logical.Pages.Where(page => !page.IsUsable).Select(page => page.PageIndex + 1);
    Console.WriteLine($"Tags not usable on pages {string.Join(", ", pages)}: use layout analysis there");
}

foreach (var element in logical.EnumerateElements())
{
    switch (element.StandardType?.Value)
    {
        case "H" or "H1" or "H2" or "H3" or "H4" or "H5" or "H6":
            Console.WriteLine($"{new string('#', element.HeadingLevel ?? 1)} {element.GetText()}");
            break;
        case "P":
            Console.WriteLine(element.GetText());
            break;
        case "LI":
            Console.WriteLine($"- {element.Children.LastOrDefault()?.GetText()}");
            break;
        case "Figure":
            Console.WriteLine($"![{element.AlternateDescription}]");
            break;
    }
}

// # Installation
// Unpack the archive.
// - Run the installer
// ![Setup dialog]
```

Paragraphs inside list items and table cells are printed as `P` elements too; a real converter tracks the parent of
each element (`Parent`) and writes lists, tables, and links by their structure.

## Example 13: PDF to Markdown Paragraphs

Convert a document to Markdown paragraphs in reading order, with headings from the tags or, on untagged pages, from
the font size, figures as image references, and headers, footers, and page numbers left out:

```csharp
using System.Text;
using DemaConsulting.PdfKit;
using DemaConsulting.PdfKit.Layout;

using var document = PdfDocument.Open("article.pdf");
var layout = PdfLayoutAnalyzer.Analyze(document);
var markdown = new StringBuilder();
var paragraph = new PdfBlockTextOptions { LineBreaks = false, Dehyphenate = true };
foreach (var page in layout.Pages)
{
    foreach (var item in page.Items)
    {
        switch (item)
        {
            case PdfLayoutBlock block when block.HeadingLevel is { } level:
                markdown.AppendLine($"{new string('#', level)} {block.GetText(paragraph)}");
                break;
            case PdfLayoutBlock block when block.StructureType is null && block.Font.FontSize >= layout.BodyFontSize * 1.4:
                markdown.AppendLine($"# {block.GetText(paragraph)}");
                break;
            case PdfLayoutBlock block:
                markdown.AppendLine(block.GetText(paragraph));
                break;
            case PdfLayoutFigure figure:
                markdown.AppendLine($"![{figure.AlternateDescription ?? $"Figure on page {page.PageIndex + 1}"}](figure.png)");
                break;
        }

        markdown.AppendLine();
    }
}

Console.Write(markdown);
```

For the untagged two-page article of the README (a running header, a title, two columns with an image in the second,
and page numbers), the output is below. The running header stays in the body because two pages are too few to tell a
repeated header from repeating body text; in a document of three or more pages it would be left out.

```text
Field Notes on PDF Layout

# Reading Order

Columns are read top to bottom before the next column starts.

Headers and page numbers are kept apart.

Figures are placed where they appear.

![Figure on page 1](figure.png)

Tagged pages use their structure.

Field Notes on PDF Layout

Every letter lands in exactly one block or decoration.
```

## Example 14: Three-Step Approval Workflow

An author certifies a report so that later signatures are the only changes allowed, then a reviewer and an approver sign
it in turn, each in a new revision; finally every signature is verified against the company's own root certificate:

```csharp
using System.Security.Cryptography.X509Certificates;
using DemaConsulting.PdfKit.Signing;

(string File, string Meaning, PdfCertificationLevel? Certification)[] steps =
[
    ("alice.pfx", "Authored", PdfCertificationLevel.FormFilling),
    ("rob.pfx", "Reviewed", null),
    ("ann.pfx", "Approved", null),
];

// Each signer signs the output of the previous step in a new revision
var pdf = File.ReadAllBytes("report.pdf");
foreach (var step in steps)
{
    using var certificate = X509CertificateLoader.LoadPkcs12FromFile(step.File, password);
    pdf = await PdfDocumentSigner.SignAsync(pdf, new PdfCertificateSigner(certificate), new PdfSignatureOptions
    {
        Reason = step.Meaning,
        Certification = step.Certification,
    });
}

File.WriteAllBytes("report-approved.pdf", pdf);

// Verify every signature against the company root
var policy = new X509ChainPolicy
{
    TrustMode = X509ChainTrustMode.CustomRootTrust,
    RevocationMode = X509RevocationMode.NoCheck,
};
policy.CustomTrustStore.Add(X509CertificateLoader.LoadCertificateFromFile("company-root.cer"));
var verification = PdfSignatureVerifier.Verify(pdf, new PdfVerificationOptions { ChainPolicy = policy });
foreach (var signature in verification.Signatures)
{
    Console.WriteLine($"{signature.FieldName} {signature.Kind} by {signature.Name} ({signature.Reason}): " +
        $"revision {signature.CoveredRevisionIndex}, later {signature.Modifications}, trusted {signature.IsTrusted}");
}
```

The output is:

```text
Signature1 Certification by Alice Author (Authored): revision 1, later Signatures, trusted True
Signature2 Approval by Rob Reviewer (Reviewed): revision 2, later Signatures, trusted True
Signature3 Approval by Ann Approver (Approved): revision 3, later None, trusted True
```

The meaning of each signature is its reason, shown by PDF readers in the signature panel. To also print it on the page,
give each step an `Appearance` with its own rectangle; see *Visible Signatures* and *Interoperability and
Limitations*. Had anything other than a signature changed between the steps, `Modifications` would be `Other`, and
`IsIntact` would be false for the certification and every signature made before the change.

# Third-Party Notices

The Core library embeds two sets of third-party data, unmodified, to provide the 14 standard fonts. The data is stored
gzip-compressed and decompressed to the original bytes when a font is first used:

- **Adobe Core14 AFM files**: the font metrics of the 14 standard fonts, Copyright Adobe Systems. Adobe's terms allow
  them to be used, copied, and distributed for any purpose and without charge, provided that the copyright notices
  are kept and that the files are distributed with Adobe's notice, `MustRead.html`, which is embedded with them and
  packed in the package.
- **Adobe Glyph List and ITC Zapf Dingbats Glyph List**: glyph names mapped to Unicode, from
  [Adobe's glyph list repository](https://github.com/adobe-type-tools/agl-aglfn), under the BSD-3-Clause license.

The notices, the glyph lists, and a
[provenance README](https://github.com/demaconsulting/PdfKit/blob/main/src/DemaConsulting.PdfKit.Core/Fonts/thirdparty/README.md)
with the sources and checksums are in the `DemaConsulting.PdfKit.Core` package under `licenses/thirdparty/`.

The CJK package embeds Adobe's open source CMap resources, unmodified and gzip-compressed, under the BSD-3-Clause
license: 59 predefined encoding CMaps from [cmap-resources](https://github.com/adobe-type-tools/cmap-resources)
(release 20231115) and five CID to Unicode maps from
[mapping-resources-pdf](https://github.com/adobe-type-tools/mapping-resources-pdf) (release 20230118). The license
texts, a
[provenance README](https://github.com/demaconsulting/PdfKit/blob/main/src/DemaConsulting.PdfKit.CJK/thirdparty/README.md)
with the sources and SHA-256 checksums of every file, and the checksum list are in the `DemaConsulting.PdfKit.CJK`
package under `licenses/thirdparty/`.

The packages bundle no TrueType or OpenType font: embedded fonts are the ones your application loads, and you remain
responsible for their licenses (PdfKit refuses fonts whose embedding permissions forbid embedding). The tests use the
Open Sans and Source Sans 3 fonts under the SIL Open Font License 1.1; they are test data only and are not packed.

# References

- [REF-1] Continuous Compliance Methodology (<https://github.com/demaconsulting/ContinuousCompliance>)
- [REF-2] OpenType Specification, Microsoft (<https://learn.microsoft.com/typography/opentype/spec/>), including the
  `OS/2` table's `fsType` embedding permissions
- [REF-3] Adobe Technical Note 5411, ToUnicode Mapping File Tutorial
- [REF-4] ISO 32000-2:2020, Document management — Portable document format — Part 2: PDF 2.0
- [REF-5] ISO 16684-1:2019, Graphic technology — Extensible metadata platform (XMP) — Part 1: Data model,
  serialization and core properties
- [REF-6] Adobe Glyph List Specification (<https://github.com/adobe-type-tools/agl-specification>)
