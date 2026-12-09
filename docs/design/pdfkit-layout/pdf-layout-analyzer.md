## PdfLayoutAnalyzer

![PdfKitLayout Structure](PdfKitLayoutView.svg)

### Purpose

The `PdfLayoutAnalyzer` unit is the public facade of the layout analysis library. It decides per page whether the
tagged structure or the page geometry lays the page out, runs the extraction the geometry path needs, finds headers
and footers across the analyzed pages, chains the geometric units into one pipeline, and reports the result with the
path used, the structure coverage, and the limit flags. It also analyzes one page on its own and letters (and images)
a caller has already extracted.

Source files: `src/DemaConsulting.PdfKit.Layout/PdfLayoutAnalyzer.cs`, `PdfLayoutOptions.cs`, `PdfLayoutMode.cs`,
`PdfLayoutSource.cs`, `PdfLayoutDocument.cs`, and `PdfLayoutPage.cs`.

### Data Model

`PdfLayoutOptions` (public sealed record, `Default`):

| Option | Default | Meaning |
| --- | --- | --- |
| `Mode` | `Automatic` | `Automatic`: structure per page where usable; `Geometry`: geometry for every page |
| `PageIndexes` | null | Pages to analyze in result order (distinct, in range); null for all in page order |
| `Text` | null | Text extraction options of the geometry path (and of the structure path without `Reading.Content`) |
| `Reading` | null | Logical reading options (coverage threshold); `IncludeArtifacts` is always forced on |
| `IncludeImages` | true | Images become figures; false ignores images |
| `HonorArtifacts` | true | `/Artifact` content becomes decorations; false analyzes it as content |
| `MaxLettersPerPage` | 250 000 | Letters analyzed per page in content order (at least 1) |
| `Words`, `Lines`, `Blocks`, `Figures`, `ReadingOrder`, `HeadersFooters` | each `Default` | Step options |

`Validate()` checks every step record (not null, valid), `Mode` (defined), and `MaxLettersPerPage`, naming the option,
and returns the `LayoutSettings` of the StructureLayout unit.

`PdfLayoutMode` (`Automatic`, `Geometry`) and `PdfLayoutSource` (`Structure`, `Geometry`) are public enums.

`PdfLayoutPage` (public sealed class, immutable): `PageIndex`, `Source`, `Width`/`Height` (display size), `Items`
(reading order), `Blocks` and `Figures` (the items filtered by kind, computed once), `Decorations` (artifacts first,
then repeating blocks top to bottom), `Columns`, `Coverage` (`PdfStructureCoverage?`, set when the logical structure
was read), `BodyFontSize` (letter-weighted mode of the block font sizes, 0 without text), `IsTruncated`,
`IsReadingOrderApproximate`, `GetText(options)` (block texts joined with blank lines; figures and decorations
contribute none), `ToString()`.

`PdfLayoutDocument` (public sealed class, immutable): `Pages`, `IsTagged` (`PdfStructureTree.IsTagged`),
`UsedStructure` (some page from the structure), `BodyFontSize` (over all pages' blocks), `IsTruncated` (any page), and
`GetText(options)` (page texts joined with blank lines).

`GeometryPage` (private nested record): a geometric page between block segmentation and header and footer detection —
page, all glyphs (artifacts included, in content order), body blocks, artifact decorations, images, truncation, and
coverage.

### Key Methods

**Analyze(document, options)**:

1. Validate the options; resolve the page list (`PageList`: all pages, or the requested ones, each in range and given
   once).
2. Build the logical reading options (`ReadingOptions`: the caller's, with `IncludeArtifacts = true` and, without
   caller content options, `Content.Text = options.Text`). Read the structure tree once
   (`PdfStructureTree.Read`). In `Automatic` mode with a usable tree, read the logical structure (`ReadStructure`):
   `PdfLogicalStructure.Read` once when every page is analyzed, else `PdfLogicalStructure.ReadPage` per requested
   page (which re-reads the tree per page; documented cost); one `StructureLayout` per logical structure. An untagged
   document or an unusable tree is not read further, so its pages are extracted once.
3. For each requested page: when its logical page `IsUsable`, lay it out with `StructureLayout.Layout`, detect its
   columns, and build the page (`StructuredPage`). Otherwise extract its letters (`PdfTextExtractor.Extract` with
   `options.Text`) and, when images are included, its drawn images (`PdfImageExtractor.Extract`), and prepare it
   (`PrepareGeometry`): keep the first `MaxLettersPerPage` letters, project them, turn artifacts into decorations
   (`HeaderFooterDetector.Artifacts`) and keep them out of the body when honored, and segment the body into blocks
   (`WordGrouper` → `LineGrouper` → `BlockSegmenter.Segment`).
4. Run `HeaderFooterDetector.Detect` over the prepared geometric pages in requested order (fewer than two give no
   repetition).
5. Finish each geometric page (`FinishGeometry`): columns of the body blocks (`BlockSegmenter.DetectColumns`), figures
   (`FigureDetector.Detect` with all glyphs, the body blocks, the display size, and `HonorArtifacts`, only when there
   are images and the page has a finite positive area), and one reading order of blocks and figures
   (`ReadingOrderDetector.Order`), whose approximation flag becomes `IsReadingOrderApproximate`.

**AnalyzePage(document, pageIndex, options)**: validates the index and runs `Analyze` with `PageIndexes = [pageIndex]`
(so no repetition across pages).

**AnalyzeLetters(page, letters, images, options)**: validates; runs `PrepareGeometry` on the caller's letters (and
images when included) and `FinishGeometry` with no repeating decorations. Nothing is extracted; `Mode` and
`PageIndexes` are ignored.

Determinism: every step is deterministic; pages are processed in requested order; no parallelism.

### Error Handling

`ArgumentNullException` for a null document, page, letter list, letter, image, or step option record (named);
`ArgumentOutOfRangeException` for option values out of range (named), page indexes out of range or repeated
(`PageIndexes`), and an invalid `pageIndex`; PdfKitCore's exceptions propagate: `ObjectDisposedException` for a disposed
document, `PdfFormatException` when the catalog or page tree cannot be loaded, `ArgumentOutOfRangeException` /
`ArgumentException` for invalid PdfKitCore reading or extraction options. Content defects never throw; PdfKitCore
reports them as issues and the extraction limits as truncation, which the page reports.

### Dependencies

- **StructureLayout** — the structure path and `LayoutSettings`, `HasArea`.
- **LayoutGeometry**, **WordGrouper**, **LineGrouper**, **BlockSegmenter**, **FigureDetector**,
  **ReadingOrderDetector**, **HeaderFooterDetector** — the geometry path.
- **PdfKitCore** — `PdfDocument` (pages), `PdfPage` (index, display size), `PdfTextExtractor`, `PdfImageExtractor`,
  `PdfStructureTree` (usability), `PdfLogicalStructure` (logical pages and verdicts), `PdfStructureContentOptions` and
  `PdfStructureCoverage` (PdfStructureContent).
- Tests: documents are built with the PdfKitCore document and content API (tagged ones with the adapted structure
  builder), saved, and reopened.

### Callers

- Consumers of the library (such as DocDown) call `Analyze`, `AnalyzePage`, or `AnalyzeLetters`.
