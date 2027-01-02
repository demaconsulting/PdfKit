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
[![NuGet CJK][badge-nuget-cjk]][link-nuget-cjk]
[![NuGet Tool][badge-nuget-tool]][link-nuget-tool]

<!-- IMPORTANT: All links in this file must be absolute URLs.
     This file is distributed in packages and relative links will not resolve. -->

DemaConsulting.PdfKit is a foundational .NET library for reading, building, modifying, extracting content from, and
digitally signing PDF files without relying on heavy layout engines or restrictive licenses. It is the shared PDF
engine for CanvasNet, DocDown, ReviewCenter, and MarkPrint. A companion `pdfkit` dotnet tool provides command-line PDF
manipulation.

The diagram below shows how an application calls the libraries and how a user or CI pipeline runs the `pdfkit` tool.

![PdfKit architecture: an application calls the Layout library (reading order from tags or geometry), which is built on the Core library (reads, writes, draws, and extracts PDF content), or calls Core and the Signing library (sign and verify) directly. A user or CI pipeline runs the pdfkit tool, which calls the libraries to read and write PDF files and print reports][architecture]

## Features

- 📄 **Reading**: Open PDFs from a path, stream, or memory, even encrypted or damaged ones, and list the damage
  tolerated as issues
- ✍️ **Writing**: Create documents, edit pages and objects, save in full or incrementally, and encrypt on save (AES-256
  and AES-128; legacy RC4 for compatibility only)
- 🧬 **Raw Object Graph**: The catalog, trailer, objects, revisions, and saved byte positions are public and documented,
  with a stated contract, for everything that has no typed model (replace a stream, edit the catalog, slice the document
  as it was signed)
- 🔀 **Merging**: Import pages with their bookmarks, form fields, and tag structure
- 🎨 **Page Drawing**: Shapes, text in standard and subset embedded fonts, glyph runs, axial and radial gradients
  (also with stop opacity), tiling patterns, and alpha and luminosity soft masks
- 🖼️ **Images**: Draw JPEG and PNG images and raw pixel buffers, with transparency
- ⚙️ **Content**: Parse, edit, and interpret content (active resources, pattern colors, typed soft masks, transparency
  groups, state events, and shared font caches for devices); extract text and images (diagnostics, cancellation)
- ♿ **Tagged PDF Reading**: Structure tree, roles, artifacts, and logical reading order
- 🧮 **PDF Functions**: Sampled, exponential, stitching, and PostScript calculator functions as a typed, evaluable
  model (tint transforms of Separation and DeviceN colors, shading functions), with bounded loading
- 🏷️ **Tagged PDF Writing**: Write tags and artifacts, mark PDF/UA, and check common problems
- 🧱 **Layout Analysis**: Words, lines, blocks, and columns in reading order, tags first, with tagged tables and lists
  as regions, superscript and subscript words, and monospace (code) text
- 🔎 **Text Under Regions**: The letters and words under a highlight, underline, or link (or any region, rotated or
  not), with a documented overlap rule, to quote highlights and label links
- 🧹 **Body Text Without Page Furniture**: Every letter reports whether it is body text or a header, footer, watermark,
  or other artifact the file marks, and extraction can keep only the kinds you choose (for example the body alone, for
  search or a language model); untagged files degrade to all body text, and a region of the page picks their headers
  and footers by position
- 🕵️ **Hidden Text and Layers**: Optional content (layers), clip tracking, and detection of invisible, clipped, and
  off-layer text, with options to mark or exclude it before the text reaches a language model; text PdfKit cannot judge
  is reported as undetermined, not hidden, so a renderer is asked only where needed
- 📝 **Forms and Annotation Appearances**: Read form fields, values, and widgets; select annotation appearances; and
  extract the text of filled forms, free text, and stamps on request, labeled by field, in Core, Layout, and the
  `pdfkit info` and `pdfkit text --annotations` commands
- 💬 **Review Annotations**: Add sticky notes, free text, highlights, underlines, strike-outs, and squiggly underlines
  with authors, dates, replies, review states, popups, and generated appearance streams, as typed objects that the
  readers read back, in tagged documents, in PDF/A documents when the PDF/A restrictions of the user guide are met
  (no state changes, which are hidden, and an embedded font for free text), and in incremental updates
- 📎 **Embedded Files**: List the attachments, file attachment annotations, and associated files of a document, with
  names, media types, dates, relationships, and portfolio descriptions, and extract their data safely within size
  limits
- 🏷️ **Page Labels and Typed Metadata**: Give each page its label (`iv`, `A-12`) and find pages by label, read
  the document language, and read the XMP title, creators, dates, and PDF/A and PDF/UA identification as typed values
  without parsing RDF, tolerant of damaged metadata, read and write custom document properties (information entries and
  XMP properties in a namespace you name, declared for PDF/A as they are written), and read the decode array, component
  count, and intent of images
- 🔎 **Document Inspection**: List the fonts a document uses and whether each is embedded, list the JavaScript it
  carries and where, check whether it is a valid linearized fast web view, and read and set its viewer preferences
  (such as showing the title), page layout, and page mode, as typed values that never throw for damaged files (see
  [inspecting a document][link-guide-inspecting])
- 🔏 **Signing**: PAdES signatures, timestamps, certification, and external key stores
- ✔️ **Verification**: Check each signature, its certificate chain (against roots you supply, offline unless you opt
  in to online revocation), later changes, and a checked/not-checked summary
- 🗄️ **PDF/A**: Write PDF/A-3 documents and check files against the PDF/A level they claim or one you name (PDF/A-1,
  PDF/A-2, PDF/A-3, and PDF/A-4 including 4e and 4f; a claim of a part that is not checked is reported, never passed
  silently), also with `pdfkit check-pdfa --level`
- 🈷️ **CJK Text**: Optional package decodes CJK fonts that lack a ToUnicode map
- 🧰 **Command-Line Tool**: `pdfkit` inspects (including language, page labels, attachments, fonts, scripts, viewer
  settings, linearization, and PDF/A and PDF/UA identification), merges, edits, decrypts, and verifies PDFs
- 📖 **API Reference Included**: Each library package ships a Markdown reference in `api/`
- 🖥️ **Cross-Platform**: Libraries target .NET 10 and 11 on Windows, Linux, and macOS
- 🛡️ **Continuous Compliance**: CI generates evidence using [Continuous Compliance][link-continuous-compliance]

## Installation

The libraries and the tool need .NET 10 or later. The Layout, Signing, and CJK libraries depend on
the Core library of the same version.

```bash
dotnet add package DemaConsulting.PdfKit.Core       # read, write, draw, extract, and tag PDF files
dotnet add package DemaConsulting.PdfKit.Layout     # optional: words, lines, blocks, and reading order
dotnet add package DemaConsulting.PdfKit.Signing    # optional: sign documents and verify signatures
dotnet add package DemaConsulting.PdfKit.CJK        # optional: CMaps to extract the text of CJK fonts
dotnet tool install -g DemaConsulting.PdfKit.Tool   # the pdfkit command
```

## Getting Started

Run the `pdfkit` tool on a PDF file:

```bash
pdfkit info report.pdf                              # version, pages, tags, signatures
pdfkit text report.pdf --pages 1-3                  # text in reading order
pdfkit merge -o all.pdf a.pdf b.pdf:2-4             # pages of several files
pdfkit verify signed.pdf --trust root.cer           # signatures and later changes
pdfkit check-ua report.pdf                          # PDF/UA accessibility issues
pdfkit check-pdfa report.pdf                        # common violations of the claimed PDF/A level (--level; not a validator)
pdfkit help                                         # all commands and topics, with examples
```

Or from code, open a document and extract the text of a page, with the position of every letter:

```csharp
using System;
using DemaConsulting.PdfKit;

using var document = PdfDocument.Open("letter.pdf");
var text = PdfTextExtractor.Extract(document.Pages[0]);
Console.WriteLine(text.Text);

var box = text.Letters[0].DisplayBounds; // display space: origin top-left, y downward
Console.WriteLine($"First letter at ({box.X:0.##}, {box.Y:0.##})");
```

With the `DemaConsulting.PdfKit.Layout` package, read the blocks of each page in reading order:

```csharp
using System;
using System.Linq;
using DemaConsulting.PdfKit;
using DemaConsulting.PdfKit.Layout;

using var document = PdfDocument.Open("article.pdf");
foreach (var page in PdfLayoutAnalyzer.Analyze(document).Pages)
{
    foreach (var block in page.Items.OfType<PdfLayoutBlock>())
    {
        Console.WriteLine(block.GetText(new PdfBlockTextOptions { LineBreaks = false }));
    }
}
```

With the `DemaConsulting.PdfKit.Signing` package, sign a document by incremental update and verify the result:

```csharp
using System;
using System.IO;
using System.Security.Cryptography.X509Certificates;
using DemaConsulting.PdfKit;
using DemaConsulting.PdfKit.Signing;

var password = Environment.GetEnvironmentVariable("SIGNER_PASSWORD");
using var certificate = X509CertificateLoader.LoadPkcs12FromFile("signer.pfx", password);

using (var document = PdfDocument.Open("report.pdf"))
using (var output = File.Create("report-signed.pdf"))
{
    await PdfDocumentSigner.SignAsync(document, output, new PdfCertificateSigner(certificate),
        new PdfSignatureOptions { Reason = "Approved", Location = "Ottawa" });
}

foreach (var signature in PdfSignatureVerifier.Verify(File.ReadAllBytes("report-signed.pdf")).Signatures)
{
    Console.WriteLine($"{signature.FieldName}: {signature.Name}, intact {signature.IsIntact}");
}
```

For a document signed by Jane Doe, the output is `Signature1: Jane Doe, intact True`. PdfKit does not lay out pages,
decode image pixels, or render pages; see the [User Guide][link-guide-status] for the scope and limits.

## API Reference

Each library NuGet package includes a Markdown API reference, generated by [ApiMark][link-apimark] from the XML
documentation comments, in the `api/` folder at the root of the package. Start at `api/api.md` (the index); its
"Start here" link opens the overview of the package's namespace, which has a **How do I...?** task index (what to start
from for writing, reading, rendering, extracting, or signing) and complete examples, and states what the package does
not do. After a restore the files are in the NuGet global-packages folder, so an IDE or a coding agent can read them
without network access. See the [User Guide][link-guide-api] for where to find them.

## Learn More

The [User Guide][link-guide] covers everything else:

- [Library usage][link-guide-usage], [extracting text and images][link-guide-extraction],
  [reading tagged structure][link-guide-structure], and [layout analysis][link-guide-layout]
- [Creating documents][link-guide-writing], [writing page content][link-guide-content],
  [embedded fonts][link-guide-fonts], and [writing tagged PDF][link-guide-tagged-writing]
- [Digital signatures][link-guide-signing]: timestamps, certification, external key stores, and trust
- [The `pdfkit` tool: commands, page ranges, and exit codes][link-guide-tool] and the
  [built-in help][link-guide-help]
- [Scope and limits][link-guide-status], [examples][link-guide-examples], and the
  [third-party notices][link-guide-notices]

## Self-Validation

Run the built-in validation tests of the tool, and optionally save the results as TRX (`.trx`) or JUnit (`.xml`):

```bash
pdfkit --validate
pdfkit --validate --results results.trx
```

## Documentation

Generated documentation, attached to each release on the [PdfKit releases page][link-releases], includes the Build
Notes, the User Guide, the Code Quality Report, the Requirements and their Justifications, and the Trace Matrix.

## Contributing

Contributions are welcome. See [CONTRIBUTING.md][link-contributing] for development setup, coding
standards, and the pull request process, and review our [Code of Conduct][link-code-of-conduct]. For bug
reports, feature requests, and questions, use [GitHub Issues][link-issues]. For security concerns and vulnerability
reporting, see our [Security Policy][link-security-policy].

## License

Copyright (c) DEMA Consulting. Licensed under the MIT License. See [LICENSE][link-license] for details.

By contributing to this project, you agree that your contributions will be licensed under the MIT License.

The Core package embeds Adobe font metrics and glyph lists, and the CJK package Adobe's CMap resources; their license
notices ship in the packages under `licenses/thirdparty/`. See the [third-party notices][link-guide-notices] for the
details.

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
[badge-nuget-cjk]: https://img.shields.io/nuget/v/DemaConsulting.PdfKit.CJK?style=plastic&label=PdfKit.CJK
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
[link-nuget-cjk]: https://www.nuget.org/packages/DemaConsulting.PdfKit.CJK
[link-nuget-tool]: https://www.nuget.org/packages/DemaConsulting.PdfKit.Tool
[link-apimark]: https://github.com/demaconsulting/ApiMark
[link-continuous-compliance]: https://github.com/demaconsulting/ContinuousCompliance
[link-contributing]: https://github.com/demaconsulting/PdfKit/blob/main/CONTRIBUTING.md
[link-code-of-conduct]: https://github.com/demaconsulting/PdfKit/blob/main/CODE_OF_CONDUCT.md
[link-issues]: https://github.com/demaconsulting/PdfKit/issues
[link-security-policy]: https://github.com/demaconsulting/PdfKit/blob/main/SECURITY.md
[link-releases]: https://github.com/demaconsulting/PdfKit/releases
[link-guide]: https://github.com/demaconsulting/PdfKit/blob/main/docs/user_guide/introduction.md
[link-guide-status]: https://github.com/demaconsulting/PdfKit/blob/main/docs/user_guide/introduction.md#status
[link-guide-usage]: https://github.com/demaconsulting/PdfKit/blob/main/docs/user_guide/introduction.md#library-usage
[link-guide-inspecting]: https://github.com/demaconsulting/PdfKit/blob/main/docs/user_guide/introduction.md#inspecting-a-document
[link-guide-api]: https://github.com/demaconsulting/PdfKit/blob/main/docs/user_guide/introduction.md#api-reference
[link-guide-writing]: https://github.com/demaconsulting/PdfKit/blob/main/docs/user_guide/introduction.md#creating-a-document
[link-guide-content]: https://github.com/demaconsulting/PdfKit/blob/main/docs/user_guide/introduction.md#writing-page-content
[link-guide-fonts]: https://github.com/demaconsulting/PdfKit/blob/main/docs/user_guide/introduction.md#embedded-fonts
[link-guide-tagged-writing]: https://github.com/demaconsulting/PdfKit/blob/main/docs/user_guide/introduction.md#writing-tagged-pdf
[link-guide-extraction]: https://github.com/demaconsulting/PdfKit/blob/main/docs/user_guide/introduction.md#extracting-text
[link-guide-structure]: https://github.com/demaconsulting/PdfKit/blob/main/docs/user_guide/introduction.md#reading-tagged-structure
[link-guide-layout]: https://github.com/demaconsulting/PdfKit/blob/main/docs/user_guide/introduction.md#layout-analysis
[link-guide-signing]: https://github.com/demaconsulting/PdfKit/blob/main/docs/user_guide/introduction.md#digital-signatures
[link-guide-tool]: https://github.com/demaconsulting/PdfKit/blob/main/docs/user_guide/introduction.md#tool-usage
[link-guide-help]: https://github.com/demaconsulting/PdfKit/blob/main/docs/user_guide/introduction.md#built-in-help
[link-guide-examples]: https://github.com/demaconsulting/PdfKit/blob/main/docs/user_guide/introduction.md#examples
[link-guide-notices]: https://github.com/demaconsulting/PdfKit/blob/main/docs/user_guide/introduction.md#third-party-notices
