## PdfLayoutAnalyzer

![PdfKitLayout Structure](PdfKitLayoutView.svg)

### Purpose

The `PdfLayoutAnalyzer` unit is the public facade of the layout analysis library. It decides per page whether the
tagged structure or the page geometry lays the page out, runs the extraction the geometry path needs, finds headers
and footers across the analyzed pages, chains the geometric units into one pipeline, and reports the result with the
path used, the structure coverage, and the limit flags. It also analyzes one page on its own and letters (and images)
a caller has already extracted.

Source files: `src/DemaConsulting.PdfKit.Layout/PdfLayoutAnalyzer.cs`, `AnnotationLayout.cs`, `BlockContinuation.cs`,
`HeadingInference.cs`, `LayoutIssues.cs`, `PageContentClassifier.cs`, `PdfLayoutContentKind.cs`,
`PdfLayoutHeadingSource.cs`, `PdfLayoutOptions.cs`, `PdfLayoutAnnotationText.cs`, `PdfLayoutMode.cs`,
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
| `InferHeadings` | true | Blocks of geometry pages get an inferred `HeadingLevel`; false infers none |
| `MaxLettersPerPage` | 250 000 | Letters analyzed per page in content order (at least 1) |
| `StructuredRegions` | true | Tables and lists of tagged pages are reported in `PdfLayoutPage.Regions` (see below) |
| `RegionDetection` | `Tagged` | Also report the tables and lists detected by geometry |
| `GeometricRegions` | `Default` | Thresholds of that detection (`PdfGeometricRegionOptions`) |
| `Words`, `Lines`, `Blocks`, `Figures`, `ReadingOrder`, `HeadersFooters` | each `Default` | Step options |

`Text` is a `PdfTextExtractionOptions`: its `HiddenText` (`PdfHiddenTextHandling`: keep, mark, or exclude hidden
letters, see *Hidden text*) defaults to `Include`, its `OptionalContent` (a `PdfOptionalContentContext`, forwarded to
the text and image extraction) to null, and its `AnnotationAppearances` (the `PdfAnnotationAppearanceKinds` whose text
is reported apart) to `None`.

`Validate()` checks every step record (not null, valid), `Mode`, `RegionDetection`, and `MaxLettersPerPage`,
naming the option, and returns the `LayoutSettings` of the StructureLayout unit. `Include` lays out every letter
(flags and counts only, no issue); `Mark` keeps the hidden letters, splits words at the hidden/visible
boundary, and adds the hidden text issue; `Exclude` leaves hidden letters out and adds the issue. `OptionalContent` is
the text options' (`Text.OptionalContent`) and is applied to the image extraction when its options set none. The text
options of the layout (`Text`, the PdfKitCore defaults when null) are the only source of the hidden text handling
(`Text.HiddenText`), the optional content context, the annotation kinds, the replacement text rule, and the unmapped
character: there is no second setting on `PdfLayoutOptions` and no precedence rule. `EffectiveText(text)` (static)
returns the text options with no annotation selected, and `EffectiveImages` returns the image options with the optional
content context of `Text` applied when they set none; both are used by the geometry path, the structure path's
`ReadingOptions` (for `Reading.Content` when the caller supplies it too; its `Text` is the layout's `Text` when it
sets none), and `ExtractImages`.
`EffectiveText` also forces `AnnotationAppearances` of the text options to `None`, so the page's own extraction (both
paths, and caller-supplied content options) never contains annotations; the settings carry the *effective* annotation
kinds: the layout's value when it is not `None`, else the text options' (`Text.AnnotationAppearances`).

`PdfLayoutMode` (`Automatic`, `Geometry`) and `PdfLayoutSource` (`Structure`, `Geometry`) are public enums;
`PdfLayoutSource` also tells where a region (`PdfLayoutRegion.Source`) and a figure caption (`CaptionSource`) come from,
so there is one source enumeration for pages, regions, and captions.

`PdfLayoutPage` (public sealed class, immutable): `PageIndex`, `Source`, `DisplayWidth`/`DisplayHeight` (display size),
`Items` (reading order), `Blocks` and `Figures` (the items filtered by kind, computed once), `Decorations` (artifacts
first, then repeating blocks top to bottom), `Columns`, `Coverage` (`PdfStructureCoverage?`, set when the logical
structure was read), `BodyFontSize` (letter-weighted mode of the block font sizes of the certainly visible letters; the
visible or undetermined letters when none is certain, then all letters; 0 without text), `IsTruncated`,
`IsReadingOrderApproximate`, `Issues` (`IReadOnlyList<PdfIssue>`, never null), and `Statistics` (a `PdfTextStatistics`
of PdfKitCore, never null: `UnmappedGlyphCount`, `PrivateUseCount`, `HiddenGlyphCount`, and `HiddenGlyphReasonCounts`,
the extraction's counts of the definitely hidden glyphs, kept or excluded, and how many have each single
`PdfHiddenReasons`, and `UndeterminedGlyphCount` and `UndeterminedGlyphReasonCounts`, the counts of the glyphs of
undetermined visibility and of each undetermined reason (the signal to render the page); on the structure path copied
from `PdfLogicalPage`, for caller letters counted from the letters given; default `PdfTextStatistics.Empty`),
`AnnotationTexts` (`IReadOnlyList<PdfLayoutAnnotationText>`, empty by default; see *Annotation text*),
`GetText(options)` (block texts joined with blank lines; figures, decorations, and annotation texts contribute none),
`ToString()`. The page issues are, in order, PdfKitCore's extraction issues of the page, on the structure path the
structure tree's issues attributed to the page, the issues of the annotation extraction, then the layout's own limits on
the structure path (on the geometry path the annotation issues come after the letter limit issue and before the graph
limit issue; see *Issues*).

*Regions.* `PdfLayoutPage.Regions` (`IReadOnlyList<PdfLayoutRegion>`, empty by default and on geometry pages unless
`RegionDetection` asks for geometric regions) holds the outermost tables and lists that `StructureLayout` built (see
that unit for the types and the algorithm), copied from `StructurePage.Regions` by `StructuredPage`, and, on a geometry
page with `RegionDetection` other than `Tagged`, the regions of the GeometricRegions unit: `PrepareGeometry` reads the
rulings of the page (`RulingCollector`, a second pass over the page's content, only when ruled tables are on and only
once the body font size is known, as `GeometricRegions.Detect` asks; `AnalyzeLetters` reads the page given), calls
`GeometricRegions.Detect` in place of the plain line and block grouping, adds a `LimitReached` issue for the limit it
reports, and `FinishGeometry` applies the regions after the reading order (`RegionAssembly.Apply`) before the figure
captions are assigned; `Analyze` joins the tables of the analyzed pages (`RegionAssembly.JoinTables`) before the
paragraph continuation is linked. `Validate` resolves `StructuredRegions && RegionDetection != Geometric` into the
settings and rejects an undefined `RegionDetection` and a null or invalid `GeometricRegions`. They are a collection next
to the items, not item kinds: `Items`, `Blocks`, `Figures`, and `GetText` do not change for the tagged regions (and for
every page without geometric detection), so a consumer that only reads blocks is not affected; a geometric region
deliberately rebuilds the blocks of its cells and list items (see the geometric regions below), and a consumer that
wants tables and lists emits each region where `FirstItemIndex` equals an item's reading index and skips the items
`GetRegionOf(item)` reports as belonging to a region (a lazily built dictionary of the regions' content items, by
reference). `StructuredRegions` only saves the work. The page also keeps the page's display transformation
(`DisplayTransform`, internal, set from `PdfPage.DisplayTransform` by both paths) for the text helpers.

*Text under a region.* `GetWordsIn(region, rule)` and `GetTextIn(region, rule)` (partial class `PdfLayoutPage.Text.cs`)
take a quadrilateral (a `PdfRectangle` converts implicitly) or a list of quadrilaterals in page space, or a
`PdfDisplayRectangle`, which is mapped to page space with the inverse of the stored display transformation
(`PdfMatrix.TryInvert`; an unknown or singular transformation throws `InvalidOperationException`). The words searched
are those of the body blocks in reading order followed by those of the decorations' blocks (links and highlights also
lie on running headers and footers); the annotation texts are not searched. A word is selected by the PdfKitCore rule
(`PdfLetter.IsIn`) applied to its visible letters (the glyphs that are not white space and have a letter): with `Center`
and `HalfArea` when at least half of them are selected, with `Any` when one is, with `Contained` when all are; a word
with no visible letter is never selected. The text is the selected words' text (read with `PdfLayoutWord.GetText()`, so
the layout's ligature and normalization clean-up applies; words with empty text skipped) joined with a space within a
block and a line feed between blocks. Hidden words are included (`PdfLayoutWord.IsHidden` tells).
`PdfLayoutAnnotationExtensions` (public static class) adds `GetMarkedWords`/`GetMarkedText` for
`PdfTextMarkupAnnotation` and `GetLinkWords`/`GetLinkText` for `PdfLinkAnnotation`, which use the quadrilaterals or else
the rectangle.

`PdfLayoutDocument` (public sealed class, immutable): `Pages`, `IsTagged` (`PdfStructureTree.IsTagged`), `UsedStructure`
(some page from the structure), `BodyFontSize` (over all pages' blocks, certainly visible letters only, then visible or
undetermined, then all), `IsTruncated` (any page), `Issues` (the document-level issues, which have `PageIndex == null`,
first, then each page's issues in ascending page index order, whatever order the pages were requested in), `Statistics`
(the sum over the pages of each count of `PdfTextStatistics`, the counts per hidden and per undetermined reason
included), and `GetText(options)` (page texts joined with blank lines). The internal constructor takes the
document-level issues.

`GeometryPage` (private nested record): a geometric page between block segmentation and header and footer detection —
page, all glyphs (artifacts included, in content order), body blocks, artifact decorations, images, truncation,
coverage, the issues so far (including the annotation extraction's), the text statistics (the unmapped, private use, and
hidden glyph counts with the per-reason counts), and the annotation texts.

`PdfLayoutAnnotationText` (public sealed class, immutable, internal constructor): `Annotation`, `AnnotationIndex`
(`Annotation.Index`), `FieldName`, `Source` (`PdfAnnotationTextSource`: `Appearance` or `FormValue`), `Text` (never
empty), `Words` (empty for a form value), `Rectangle` and `DisplayRectangle` (from the annotation), `ToString()`.

`AnnotationLayout` (internal sealed class, immutable): the annotation texts of one page with the issues and truncation
flag of the extraction that produced them; `None` is the shared empty instance (no items, no issues, not truncated) used
whenever no kind is selected, so the default path adds no work and no allocation per page. `Extract(page, text,
settings, token)` returns `None` without kinds; otherwise it calls `PdfTextExtractor.ExtractAnnotationAppearances`
with the effective text options (the body's, so `HiddenText` and `OptionalContent` apply) and the effective kinds,
keeps at most `MaxLetters` letters (adding the letter limit issue when it cut), and builds the items. `FromLetters`
builds the items of caller letters (no issues). Items are built per annotation (key: `SourceAnnotation.Index`):
`LayoutGlyph.Project`, `WordGrouper.Group` (with `splitHidden` for `Mark`), `LineGrouper.Group`, and the text is the
non-empty line texts joined with line feeds; letters that are hidden are dropped first for `Exclude`. For each entry of
the extraction the item takes the entry's annotation, field name, and source; an appearance entry whose letters give
no text keeps the entry's own text, and a form value entry has no words.

`LayoutIssues` also holds `CountHidden(letters)` (the number of hidden letters and the count per single reason, a
letter counting once for each of its reasons, and the number of letters of undetermined visibility with the count per
undetermined reason, in one small internal record that replaces the tuple threaded through `Retain`, the page
extraction, and `GeometryPage`) and `HiddenText(page, count, reasons, lettersSeen, excluded)`, which
builds the `HiddenText` warning of a page the layout counted itself (caller letters) with the wording of PdfKitCore's
extraction issue: "page N contains K invisible characters (likely an OCR text layer)" when the glyphs hidden by the
invisible render mode are at least half of the letters seen (a documented heuristic: the text layer of a scan is
invisible by rendering mode while ordinary pages rarely hide most of their text that way), otherwise "page N contains K
hidden characters (reason: count, ...)", followed by "; they were excluded" when the letters were left out; the
`Count` is K and the context holds the handling and the count per reason. Pages from the extraction (both paths) carry
PdfKitCore's issue, which reaches the structure path through `PdfStructureContent.Issues` and `PdfLogicalPage.Issues`.

`LayoutIssues` (internal static class, stateless): builds the issues the layout reports itself and combines the issues
of the passes. `LetterLimit(limit, page)` is a `LimitReached` error (`LimitName` `MaxLetters`, `LimitValue` the limit);
`GraphLimit(limit, page)` is a `LimitReached` issue of severity information (`MaxGraphItems`); the tree's own issues
(`PdfStructureTree.Issues`, already `PdfIssue` values with a code, severity, `source` context entry, and object id) are
attributed to pages by `AttributeTreeIssues`, which copies an issue with `PageIndex` set for each page that shows its
element and keeps the others as document issues. `CombineImageIssues(text, image)` returns the text pass's issues
followed by the image pass's issues the text pass did not report (a limit is the same issue by its name, any other by
its kind, message, location, font, and object; the text pass can stop early at its text limit while the image pass runs
on, so a later defect is found by the image pass alone). `Unmapped(letters, applyActualText, page)` counts the letters
that are not `HasUnicode` and are not covered by an applied `/ActualText` span (the rule of PdfKitCore's text extractor)
and creates one `UnmappedGlyphs` warning per distinct font, in order of first occurrence, with the count, the font name,
the first letter's location, and `PdfDocumentFont.GetUnmappedReason()`. `PrivateUse(letters, applyActualText, page)`
does the same for the letters whose `PdfLetter.IsPrivateUse` is true and that no applied span covers: one
`PrivateUseCharacters` information issue per font with the count, the font name, and the location of the first letter
(the unmapped and private use counting share one private `TallyByFont`). The counts on the extraction paths come from
PdfKitCore (`PdfPageText.Statistics.PrivateUseCount`, `PdfLogicalPage.Statistics.PrivateUseCount`), whose issues are
already in the page's issues; only `AnalyzeLetters` creates the issues itself, after the unmapped ones and before the
hidden text issue. `PdfLayoutDocument.Statistics.PrivateUseCount` is the sum over the pages. The text of the layout is
not changed by private use letters.

**Content kind (scanned pages).** `PdfLayoutPage.ContentKind` (`internal init`; `PdfLayoutContentKind`: `Empty` 0,
`Text` 1, `ImageOnly` 2, `OcrLayer` 3, explicit values) and the derived `IsLikelyScanned` (`OcrLayer` or `ImageOnly`)
are set when the page is built (`StructuredPage` and `FinishGeometry`, so `AnalyzePage` and `AnalyzeLetters` have them)
by `PageContentClassifier.Classify` (internal static):

1. *Letters seen*: the letters of the body blocks, the decorations' blocks, and the letters tagged inside figures, plus
   the hidden letters the layout left out (`max(0, Statistics.HiddenGlyphCount - hidden letters in the layout)`, which
   is the excluded ones under `Exclude`). Letters dropped by `IncludeInvisibleText = false` and letters beyond
   `MaxLettersPerPage` are not counted (the first never reach the extraction's counts, the second are only in the
   extraction's hidden count when hidden).
2. *No letters seen*: `ImageOnly` when the image coverage is at least `ScanImageCoverage` (0.5), else `Empty`.
   `Coverage(images, width, height)` is the largest area, over the drawn, visible (`!IsHidden`) images with display
   bounds, of the bounds clipped to the page divided by the page area (0 for a page without area). The images are those
   the geometry path extracted (none without `IncludeImages`); on the structure path those of the figures plus the
   images the structure misses and those of the artifacts (`StructuredImages`), because a page-sized image is a
   background and never a figure.
3. *Letters seen*: `OcrLayer` when `IsOcrTextLayer(invisible, lettersSeen)` (`invisible` =
   `Statistics.HiddenGlyphReasonCounts` of `InvisibleRenderMode`; at least one, and `invisible × 2 >= lettersSeen`),
   else `Text`.

`IsOcrTextLayer` is the very function `LayoutIssues.HiddenText` uses for the "likely an OCR text layer" wording
(PdfKitCore creates the same wording with the same rule for the extraction path), so the property and the message agree;
the issue is reported as before, and the kind does not depend on `HiddenText` (the counts are made whatever the handling
is). A visibly drawn text layer is `Text`, by design. Cost: linear in the letters (a count) and the images.

**Replacement text.** The words (`WordGrouper`) write an `/ActualText` replacement once, at the span's first letter,
when `Text.ApplyActualText` is true (default); lines, blocks, and page and document texts are made of the words.
`PdfLayoutOptions.Validate` copies `Text.ApplyActualText` and `Text.UnmappedCharacter` into the (internal) properties of
the word options of the settings, so one option decides the layout and the unmapped count. The ligature and
normalization options of `Text` are not applied to the layout, whose text is normalized when read
(`PdfBlockTextOptions`, see BlockSegmenter).

### Key Methods

**Analyze(document, options = null, cancellationToken = default)**:

1. Validate the options; resolve the page list (`PageList`: all pages, or the requested ones, each in range and given
   once); throw `OperationCanceledException` when the token is already cancelled, before any work.
2. Build the logical reading options (`ReadingOptions`: the caller's, with `IncludeArtifacts = true` and, without
   caller content options, `Content.Text = options.EffectiveText(options.Text)`; caller content options get the
   effective text and image options too, see the data model). Read the structure tree once
   (`PdfStructureTree.Read` with the token). In `Automatic` mode with a usable tree, read the logical structure
   (`ReadStructure`): `PdfLogicalStructure.Read` once when every page is analyzed, else
   `PdfLogicalStructure.ReadPage` per requested page (which re-reads the tree per page; documented cost); one
   `StructureLayout` per logical structure. An untagged document or an unusable tree is not read further, so its
   pages are extracted once. Then attribute the tree's issues (`AttributeTreeIssues`): an issue whose object id is an
   element with content of its own (`StructureLayout.PagesOf`) on a page that is laid out from the same structure
   layout and has a usable verdict is mapped (`LayoutIssues.FromStructure`) with that page index and kept for the
   page; every other issue is mapped without a page and becomes a document issue.
3. For each requested page (polling the token first): extract the page's annotation texts apart from its content
   (`AnnotationLayout.Extract`: nothing, and no cost, unless a kind is selected). When its logical page `IsUsable`, lay
   it out with `StructureLayout.Layout`, detect its columns, and build the page (`StructuredPage`) with the logical
   page's issues, its attributed tree issues, the annotation extraction's issues, the letter limit issue when the
   structure layout reports it (the logical page's unmapped, private use, and hidden diagnostics are then restricted to
   the retained letters by `LayoutIssues.Retain`), the graph limit issue when the missed content was ordered
   approximately, the logical page's unmapped count, and its hidden counts. Otherwise extract its letters
   (`PdfTextExtractor.Extract` with `options.EffectiveText(options.Text)` and the token) and, when images are included,
   its drawn images (`ExtractImages`: a `PdfImageExtractor` run by a `PdfContentInterpreter` with the token and the
   layout's optional content context, so that its `Issues` can be read), and prepare it (`PrepareGeometry`): keep the
   first `MaxLettersPerPage` letters (adding the letter limit issue when letters were left out; the unmapped, private
   use, and hidden counts and their issues are then counted again over the kept letters by `LayoutIssues.Retain`, so
   glyphs beyond the limit are neither counted nor reported; `Exclude` keeps the extraction's hidden count, as those
   letters are not among the letters, but the undetermined count is always recounted over the kept letters, since
   undetermined letters are never dropped by `Exclude` and the letter limit can cut them), project them, turn
   artifacts into decorations (`HeaderFooterDetector.Artifacts`)
   and keep them out of the body when honored, and segment the body into blocks (`WordGrouper` → `LineGrouper` →
   `BlockSegmenter.Segment`, with `splitHidden` for `Mark`); the page's issues are the extraction's issues combined with
   the image pass's by `LayoutIssues.CombineImageIssues`, and its unmapped count the extraction's.
4. Run `HeaderFooterDetector.Detect` over the prepared geometric pages in requested order (fewer than two give no
   repetition).
5. Finish each geometric page (`FinishGeometry`): columns of the body blocks (`BlockSegmenter.DetectColumns`), figures
   (`FigureDetector.Detect` with all glyphs, the body blocks, the display size, and `HonorArtifacts`, only when there
   are images and the page has a finite positive area), and one reading order of blocks and figures
   (`ReadingOrderDetector.Order`), whose approximation flag becomes `IsReadingOrderApproximate` and, with the graph
   limit issue, an issue of the page.
6. Build the document with the document issues, after linking the blocks of paragraphs that a column or page break cuts
   (`BlockContinuation.Link`, see below), inferring the heading levels of the geometry pages (`HeadingInference.Apply`,
   see below; skipped when `InferHeadings` is off), and attaching one `LayoutTextContext` to every block (body and
   decoration) and
   word of the result (`LayoutTextContext.Attach`, see BlockSegmenter): it carries the clean-up values of
   `PdfLayoutOptions.Text` and the lazily built word evidence of all the analyzed pages. `AnalyzeLetters` attaches its
   one page the same way, and `AnalyzePage` (one page through `Analyze`) has the evidence of that page only.

**Block continuation.** `PdfLayoutBlock.PreviousPart`/`NextPart` (`internal set`, null by default) with the derived
`ContinuesFromPrevious`/`ContinuesOnNext`, and `PdfLayoutItem.PageIndex` (`internal set`, -1 until the page is built;
`PdfLayoutPage.PageIndex`'s `init` accessor places the page's items on it), which locates the partner. The links are
set by `BlockContinuation.Link(pages, token)` (internal static) once all analyzed pages exist, by `Analyze` (so
`AnalyzePage` links the columns of its page) and by `AnalyzeLetters` (one page). It pairs pages by index (`byIndex`
dictionary; the requested order does not matter; pages two apart are never paired) and for each page runs:

1. *Columns*: consecutive body blocks `A`, `B` of `Blocks` (reading order, decorations removed) that both have a
   `Column` and in different columns are tested with the heuristic.
2. *Elements* (structure): the blocks whose `StructureElement` has a standard type `P`, `BlockQuote`, `Note`, or
   `FENote` are keyed by the element's object id (`object n g`) or its path of indexes in the tree (`path i/j/k`, so the
   key is also equal between separate per-page readings); the page's block of an element is linked to the next page's
   first block of the same element. Authoritative: no text test.
3. *Pages*: the last body block of the page and the first body block of the next page are tested with the heuristic.

The heuristic (`IsHeuristicPair`) is not used when both blocks come from the structure (different elements are separate
paragraphs). Otherwise all of the following must hold: both are body paragraphs (not entirely hidden, dominant font
size > 0 and between 0.8 and 1.25 of the body font size of the block's page, when the page has one); the first block's
text, trailing white space and closing quotes and brackets (`" ' ’ ” » › ) ] } 」 』 ）`) ignored, does not end in
`. ! ? … : ;` or their CJK forms, or it ends in a hyphen (U+002D, U+2010, U+2011) after a letter or a soft hyphen
(U+00AD); the second block starts (after white space) with a lowercase letter, or, after a hyphen ending, with any
letter; the dominant font sizes differ by at most 10 % of the larger, `IsBold`, `IsItalic`, and `IsMonospace` agree, and
the directions differ by at most one degree. A link is made only when the first block has no `NextPart` and the second
no `PreviousPart`, so the links form chains. Text without letter case (Chinese) is not linked by the heuristic, by
design. The work is linear in the blocks and the polling is once per page.

**Heading inference.** `PdfLayoutItem.HeadingLevel` is the structure's level (`internal init`, now stored apart) or,
when that is null, the level `HeadingInference.Apply(pages, token)` (internal static) gives through
`PdfLayoutItem.InferHeading(level)`, which does nothing for an item that has a structure level; `HeadingSource`
(`PdfLayoutHeadingSource`: `None`, `Structure`, `FontStatistics`) derives from which of the two is set. `Apply` runs
once over all analyzed pages (`Analyze` and `AnalyzeLetters`, when `PdfLayoutOptions.InferHeadings` is on, the default):

1. *Body*: the body size is the weighted mode of the dominant font sizes of the certainly visible letters of the blocks
   of all pages (the same value as `PdfLayoutDocument.BodyFontSize`): the letters with no hidden reason and no
   undetermined one, taken from the internal `PdfLayoutBlock.CertainFont` (weights are its letter counts), so neither
   hidden letters such as white filler nor letters of undetermined visibility (soft-masked text, text under a blend mode
   PdfKit cannot evaluate; issue 82) shift it. The body bold fraction is the bold share of those letters in the blocks
   within 5 percent of that size. `LayoutGeometry.StatisticsOf` picks the letters once for the whole set of blocks, in
   three tiers: the certainly visible letters; when no block has one, the visible or undetermined letters
   (`PdfLayoutBlock.VisibleFont`, the earlier rule); and when there are none either, all letters (`PdfLayoutBlock.Font`,
   the unchanged fallback for hidden-only pages). Undetermined letters stay in the text and the blocks; only the
   statistics leave them out. No option was needed: the statistics are what a reader sees, and no use case calls for
   counting letters PdfKit could not confirm. No text, no inference. The candidates need no change: `IsStandalone`
   already rejects blocks with hidden letters, so a candidate's own size and weight are those of visible text.
2. *Candidates*, for each geometry page (polling the token per page) and each block among its items in reading order:
   the shape (`HasHeadingText`: at most 2 lines, at most 20 words, at least 2 letters, not ending in `. , ; :`, not
   starting with a bullet or dash), standing alone (`IsStandalone`: not hidden, not continued from or onto another
   block, not monospace, within one degree of horizontal, not an item of a region of the page, not the caption block of
   a figure or table, its center not within 7 percent of the page height of the top or bottom, no other block of at most
   2 lines beside it horizontally with a vertical overlap of at least half the smaller height), and the style: a
   dominant size of at least 1.15 times the body size, or (`IsBoldLine`) a regular body (bold fraction under 0.5), a
   size of at least 0.95 times the body size, one line of at most 12 words with at least 90 percent bold letters,
   followed by a visible, regular, region-free block (`IntroducesText`).
3. *Rank*: the distinct candidate sizes, largest first, form groups (a size below 0.97 of the largest of the current
   group starts a new one); the distinct styles (group, bold) ordered by group, bold first, give the level
   `min(rank + 1, 6)` to each candidate block.

The pass is linear in the blocks apart from the row-mate test (quadratic in the blocks of a page, which the page's own
limits bound), changes only blocks whose structure level is null, and runs before `LayoutTextContext.Attach`.

**AnalyzePage(document, pageIndex, options = null, cancellationToken = default)**: validates the index and runs
`Analyze` with `PageIndexes = [pageIndex]` (so no repetition across pages).

**AnalyzeLetters(page, letters, images = null, options = null, cancellationToken = default)**: validates; throws when
the token is already cancelled; takes the letters that have a `SourceAnnotation` out of the body and lays them out as
annotation texts (`AnnotationLayout.FromLetters`, whatever the options select; they are in no count); counts the hidden
letters (`LayoutIssues.CountHidden`, which also counts the letters of undetermined visibility) and, for `Exclude`,
drops the hidden ones (still counted; letters of undetermined visibility are kept); counts the unmapped letters of the
letters that remain (`LayoutIssues.Unmapped`, with `options.Text.ApplyActualText`, default true); adds the `HiddenText`
issue for `Mark` or `Exclude` when the page has hidden letters; runs `PrepareGeometry` on the caller's letters (and
images when included) and `FinishGeometry` with no repeating decorations. Nothing is extracted, so the page has no
content or font issues: its issues are the unmapped-glyph issues, the hidden text issue, and the letter limit. `Mode`
and `PageIndexes` are ignored.

**Hidden text.** Hidden state is computed once, by PdfKitCore's extraction (`PdfLetter.HiddenReasons`), and copied to
`LayoutGlyph.HiddenReasons`. `Include` changes nothing about grouping, so default results group every letter alike.
`Mark` passes `splitHidden` to every `WordGrouper.Group` call (the geometry path, both structure-path calls, and the
artifact decorations), so a word is hidden or visible as a whole; hidden and visible words on one baseline can still
share a line and a block, which the block's `HiddenLetterCount`, `IsHidden`, and `IsEntirelyHidden` (hidden letters and
no visible non-space letter) and each word's `IsHidden` and `HiddenReasons` make visible. `Exclude` is applied once, at
the extraction (Core's `PdfTextExtractionOptions.HiddenText`, forwarded to both paths), so no layout stage sees hidden
letters; only `AnalyzeLetters` filters itself. Images are not removed (they carry `PdfPageImage.IsHidden`). **Definite
and undetermined.** `LayoutGlyph.IsHidden` is PdfKitCore's `PdfLetter.IsHidden`, a definite reason only, so everything
keyed on it (the `Exclude` filtering, `splitHidden`, `ExcludeHiddenText`, the `[hidden: ...]` marking) acts on
definitely hidden text only and treats text of undetermined visibility as visible, with no further change. The one
exception is the statistics: the body size and the heading inference leave letters of undetermined visibility out too
(see *Heading inference*), because text PdfKit cannot confirm must not decide what the visible body is.
`LayoutGlyph.IsVisibilityUndetermined` (internal) feeds `PdfLayoutWord.IsVisibilityUndetermined` (some measured letter
is undetermined; independent of `IsHidden`: a `Mark` word cannot mix hidden and visible letters, but it can hold
undetermined letters next to either, and the flag is not derived from the union of reasons, which cannot tell a hidden
letter plus an undetermined one from one letter with both) and `PdfLayoutBlock.IsVisibilityUndetermined` (an internal
`UndeterminedLetterCount`, computed next to `HiddenLetterCount`, above zero). `HiddenReasons` of words and blocks is the
union of all reasons, undetermined ones included. A word grouper never splits at the undetermined state. Undetermined
means PdfKit cannot decide from the content alone; render the page to check, and the page-level signal is
`Statistics.UndeterminedGlyphCount` (the `HiddenText` issue stays definite-only and no issue kind was added). Hidden
reasons are Core's, including its documented heuristics (same color as the background, low contrast, occluded, below the
minimum size, glyph draws nothing, and the undetermined soft masked, blend mode not evaluated, and backdrop not known);
`LayoutIssues` names them in the page issue (its `SingleReasons` list and `DescribeReason` carry the new ones: nothing
else in the layout changes, since word, block, and page hiding derive from `LayoutGlyph.HiddenReasons`), and
`PdfLayoutOptions.Text` carries `MinimumVisibleFontSize` and `MinimumContrast` to the extraction. Not detected, by
design: what Core's heuristics do not cover (colored text over images or curved shapes, contrast above the minimum).

**Annotation text.** Reported apart from the body, never in reading order (the decision and its rationale are in the
system design). Two extractions per page when a kind is selected, none otherwise: the page's own (always with no
annotation selected) and `ExtractAnnotationAppearances`. Because the annotation letters never reach the structure path,
`PdfLogicalPage.Coverage` and `IsUsable` are those of the page without annotations (a test pins a tagged page staying on
the structure path). The page's glyph counts are the body's. The extraction's issues (the summary of skipped
annotations, limits, defects of an appearance) are added to the page's issues, and its truncation sets `IsTruncated`;
the letter limit applies to the annotation letters separately. Signing is not involved: `SignatureFieldReader` is not
refactored onto the PdfKitCore form model (see the PdfForm design).

**Cancellation.** The token is polled before the first work of every method, before each requested page, between the
stages of a page, and inside the bulk loops of the units the analyzer calls (each unit's design states its
granularity); it is passed to PdfKitCore's structure reading and extraction. A cancelled token throws
`OperationCanceledException` from the polling point; nothing catches it, so no partial result is returned and no
issue is created. The analyzer keeps no state between calls, so the document stays usable.

**Issues.** The composition above guarantees that whenever a page is truncated it has at least one `LimitReached`
issue: extraction truncation comes with PdfKitCore's limit issue (its invariant), and the layout's letter limit adds
its own. Document-level issues are never repeated on pages.

Determinism: every step is deterministic; pages are processed in requested order; no parallelism.

### Error Handling

`ArgumentNullException` for a null document, page, letter list, letter, image, or step option record (named);
`ArgumentOutOfRangeException` for option values out of range (named), page indexes out of range or repeated
(`PageIndexes`), and an invalid `pageIndex`; PdfKitCore's exceptions propagate: `ObjectDisposedException` for a disposed
document, `PdfFormatException` when the catalog or page tree cannot be loaded, `ArgumentOutOfRangeException` /
`ArgumentException` for invalid PdfKitCore reading or extraction options. `OperationCanceledException` propagates
from the token (and is never swallowed or reported as an issue). Content defects never throw; PdfKitCore
reports them as issues and the extraction limits as truncation, which the page reports with the issues above.

### Dependencies

- **StructureLayout** — the structure path and `LayoutSettings`, `HasArea`.
- **LayoutGeometry**, **WordGrouper**, **LineGrouper**, **BlockSegmenter**, **FigureDetector**,
  **ReadingOrderDetector**, **HeaderFooterDetector** — the geometry path; **GeometricRegions** — the opt-in tables and
  lists of geometry pages.
- **PdfKitCore** — `PdfDocument` (pages), `PdfPage` (index, display size), `PdfTextExtractor` (including
  `ExtractAnnotationAppearances`), `PdfAnnotation` and `PdfAnnotationText` (annotation, source, and field name of an
  item), `PdfAnnotationAppearanceKinds`, `PdfImageExtractor`
  (with its `Issues`), `PdfContentInterpreter` (to run the image pass), `PdfIssue` and its kind and severity
  enumerations, `PdfDocumentFont.GetUnmappedReason`, `PdfStructureTree` (usability and issues), `PdfLogicalStructure`
  (logical pages, verdicts, and their issues), `PdfStructureContentOptions` and `PdfStructureCoverage`
  (PdfStructureContent).
- Tests: documents are built with the PdfKitCore document and content API (tagged ones with the adapted structure
  builder), saved, and reopened.

### Callers

- Consumers of the library (such as DocDown) call `Analyze`, `AnalyzePage`, or `AnalyzeLetters`.
