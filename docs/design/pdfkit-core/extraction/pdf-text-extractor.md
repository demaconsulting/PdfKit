### PdfTextExtractor

![Extraction Structure](ExtractionView.svg)

#### Purpose

The `PdfTextExtractor` unit extracts the text of a page: one `PdfLetter` per glyph the page and the form XObjects it
draws show, with everything known about it, and the plain text in content order, with marked-content replacement text
(`/ActualText`) applied. It is a content device run by the content interpreter.

The extractor also reports what went wrong while it extracted (content and font defects, glyphs without Unicode text,
and the limits that cut the page short) as `PdfIssue` values, and honors a cancellation token.

Opt-in, it also extracts the text of annotations (filled-in form fields, free text notes, stamps, and others), which is
drawn by their appearance streams and not by the page's content: after the page it runs the normal appearance of each
selected annotation, tags the letters with the annotation and form field, and reports each annotation's text.

Opt-in, it also extracts only some kinds of content: every letter reports whether it is body text or the kind of
artifact (running header, footer, watermark, and others) it lies in, from the marked content, and
`PdfTextExtractionOptions.ContentKinds` chooses the kinds that are extracted (`PdfContentKinds`; all by default, which
leaves the result as it was). `PdfPageText.GetLetters(kinds)` and `GetText(kinds)` give the same views of one
extraction.

Opt-in, it also cleans the plain text: `ExpandLigatures` and `UnicodeNormalization` rewrite `PdfPageText.Text` (letters
keep the text of their glyphs), by the public `PdfTextNormalizer`. It always counts the letters whose text is a private
use character (`PdfPageText.Statistics.PrivateUseCount`, `PdfLetter.IsPrivateUse`) and reports them with one issue per
font.

Source files: `src/DemaConsulting.PdfKit.Core/Extraction/PdfTextExtractor.cs`, `PdfTextExtractor.Annotations.cs` (the
annotation pass), `PdfTextExtractor.Painted.cs`, `PaintTracker.cs` and `PaintTracker.Backdrop.cs` (the paint record and
the backdrop query), `BlendModes.cs` (the blend mode arithmetic), `ExtractionColors.cs`, `ExtractionVisibility.cs`,
`PdfLetter.cs`, `PdfPageText.cs`, `PdfTextStatistics.cs`, `PdfTextExtractionOptions.cs`,
`PdfTextNormalizer.cs`, `PdfUnicodeNormalization.cs`, `PdfAnnotationAppearanceKinds.cs`, `PdfContentKinds.cs`,
`ExtractionContentKind.cs`,
`PdfAnnotationText.cs`, `PdfAnnotationTextSource.cs`, `ExtractionIssueMapper.cs` (shared with the image extractor), and,
in the `Foundation` folder, `PdfIssue.cs`, `PdfIssueKind.cs`, `PdfIssueSeverity.cs`, `IssueFactory.cs` (the issue
construction shared with the `Document` classes), and `IssueLog.cs` (the thread-safe, bounded issue list of the
snapshots of document data).

#### Data Model

`PdfTextExtractor` (public sealed class, a `PdfContentDevice`): the page, the options, the page's display transformation
(captured at construction, so one extraction uses one transformation), the list of letters, the plain text builder, the
open replacement-text span (`ActualTextSpan`: the marked-content node, the replacement text, the span number, and
whether the replacement was written), the open marked-content sequences whose begin event it received, each with the
outermost sequence with replacement text enclosing it (itself included; a reference map, entries removed when the
sequence ends), the open sequences with the content kind of what they enclose (`_kinds`, likewise), the count of spans
opened so far, the length of the text kept so far (letters' text and replacement texts read), and the truncated flag.
For diagnostics it also holds the issues found so far, the number of them that count against the issue budget (limit
issues do not) and whether one was dropped, the fonts whose warnings were reported (a set by reference) with the last
font checked, and the tally of unmapped glyphs per font (private `UnmappedTally`: the font, the resource name and
location of its first unmapped glyph, and the count; in the order the fonts first showed one), and the total count.

`PdfLetter` (public sealed record with internal constructor and internal `init` accessors): `Text` (null when unknown),
`CharacterCode`, `Cid`, `GlyphId`, `GlyphName`, `Font` and the derived `FontName` (`/BaseFont`, subset tag kept),
`FontSize` (`Tf`), `PointSize` (the length of the text rendering matrix's vertical axis), `Origin` and `EndPoint`
(`PdfPoint`: origin plus the glyph's displacement), `Quad` and `Bounds` (page space), `DisplayBounds` (display space;
the default value when the mapped box is out of range), `Rotation` (baseline direction in display space, degrees
clockwise, 0 to below 360), `RenderingMode` and the derived `IsInvisible`, `IsVertical`, `FillColor`, `StrokeColor`,
`MarkedContent` with the derived `Mcid` (nearest) and `MarkedContentTags` (outermost first), `ContentKind` (a single
`PdfContentKinds` value, `Body` unless an `/Artifact` sequence encloses the glyph), `ActualText`,
`ActualTextSpan`, `Location`, and `IndexInOperation`, and (internal `init`) `SourceAnnotation` (`PdfAnnotation?`),
`SourceAnnotationIndex` (`int?`), and `SourceFieldName` (`string?`), null for a glyph of the page's own content and set
for a glyph an annotation's appearance draws.

`PdfLetter.HasUnicode` (derived) is `Text is not null`: a null `Text` means unknown (an unmapped glyph), while an empty
string means known to be no text and is not unmapped.

`PdfPageText` (public sealed class): `Letters` (a copy), `Text`, `IsTruncated`, `Issues` (never null), `Statistics`
(a `PdfTextStatistics`, never null), and `AnnotationTexts` (empty by default). `PdfTextStatistics` (public sealed
record, `PdfTextStatistics.cs`): `UnmappedGlyphCount`, `PrivateUseCount`, `HiddenGlyphCount`, and
`HiddenGlyphReasonCounts` (a read-only dictionary, empty and never null; definitely hidden glyphs, every single flag of
each, undetermined co-flags included), and `UndeterminedGlyphCount` and `UndeterminedGlyphReasonCounts` (glyphs with no
definite reason and an undetermined one, and the single undetermined flags of those glyphs; the page-level signal that a
page should be rendered to check), all set by `init` accessors that refuse
a negative count or a null dictionary, and the shared instance `Empty` that counts nothing. The same type describes a
page at every level (`PdfLogicalPage`, `PdfLayoutPage`) and, as the sum over its pages, a `PdfLayoutDocument`.
`PdfTextExtractionOptions` (public
sealed record):
`IncludeInvisibleText` (true), `UnmappedCharacter` (U+FFFD), `ApplyActualText` (true), `MaxTextLength` (16,000,000),
`MaxIssues` (1,000), `AnnotationAppearances` (`PdfAnnotationAppearanceKinds.None`), `ExpandLigatures` (false),
`UnicodeNormalization` (`PdfUnicodeNormalization.None`), `ContentKinds` (`PdfContentKinds.All`; refused when `None` or
with an undefined bit), and `Default`. `PdfContentKinds` (public `[Flags]` enum, explicit values): `None` (0), `Body`
(1), `Header` (2), `Footer` (4), `Watermark` (8), `OtherPagination` (16), `Layout` (32), `Background` (64),
`OtherArtifact` (128), `Artifacts` (254, every artifact kind), and `All` (255). `PdfPageText.GetLetters(kinds)` filters
the letters by `(letter.ContentKind & kinds) != 0` and `GetText(kinds)` joins the result with
`PdfRegionGeometry.JoinLetters`, the joining of `GetTextIn`; both refuse an undefined bit and give nothing for `None`.
`ExtractionContentKind` (internal static class, stateless): `Classify(node, resolver)` and
`ClassifyArtifact(artifact, resolver)`.

`PdfUnicodeNormalization` (public enum, explicit values): `None` (0), `NFC` (1), `NFKC` (2).
`PdfTextNormalizer` (public static class): `Normalize(text, expandLigatures, normalization)`, `ExpandLigatures(text)`,
and `ContainsPrivateUse(text)`. `ExpandLigatures` replaces U+FB00 to U+FB04 by `ff`, `fi`, `fl`, `ffi`, `ffl`, U+FB05
and U+FB06 by `st` (the long s t is written as `st`), and the Armenian ligatures U+FB13 to U+FB17 by their two letters
(`ExpansionOf`), after a vectorized search (`IndexOfAnyInRange`) for the first character of U+FB00 to U+FB17 that
returns the same instance when there is none. `Normalize` expands first (when asked), then applies
`string.Normalize` with form C or KC (`IsNormalized` first, so an already normalized text is not copied); text that is
not valid Unicode (an unpaired surrogate) makes the platform throw `ArgumentException`, which is caught and the text
is returned as it is; an undefined form throws `ArgumentOutOfRangeException`. `ContainsPrivateUse` returns false at
once when the text has no UTF-16 unit of U+D800 to U+F8FF (the BMP private use range and the surrogates are the only
places a private use code point can be), and otherwise enumerates the runes and compares the Unicode category with
`PrivateUse` (U+E000 to U+F8FF, U+F0000 to U+FFFFD, U+100000 to U+10FFFD).

`PdfLetter.IsPrivateUse` (derived) is `Text is { } text && ContainsPrivateUse(text)`. `PdfIssueKind` has
`PrivateUseCharacters` (24).

`PdfAnnotationAppearanceKinds` (public `[Flags]` enum): `None` (0), `Widgets` (1), `FreeText` (2), `Stamps` (4),
`Others` (8, every other subtype except `Popup`), and `All` (15). `PdfAnnotationText` (public sealed class, internal
constructor): `Annotation`, `AnnotationIndex`, `FieldName`, `Field` (`PdfFormField?`), `Text` (never empty), `Source`
(`PdfAnnotationTextSource`: `Appearance` or `FormValue`), and the derived `Rectangle` and `DisplayRectangle`.

`PdfIssue` (public sealed record, in this unit because the extractors create it): the required `Kind` (`PdfIssueKind`),
`Severity` (`PdfIssueSeverity`), and `Message`, and the optional `init` members `PageIndex`, `Location`
(`PdfContentLocation`), `FontResourceName`, `FontName` (`/BaseFont`, subset tag kept), `ObjectId`, `LimitName`,
`LimitValue`, `Count`, `Code` (the stable machine-readable code, a `PdfErrorCodes` constant: the one set, else the
general code of the kind from a private `GetDefaultCode` switch, `issue.other` for a kind this version does not know),
and `Context` (an open-ended read-only string dictionary, empty by default; the key `source` carries the name of the
original `PdfContentIssueKind` or of the structure tree's own defect kind). `PdfIssueKind` is a non-exhaustive
enumeration with explicit values that are never renumbered: `Other` (0), `ContentSyntax` (1), `ContentOperation` (2),
`MissingResource` (3), `FontDefect` (4), `UnreadableStream` (5), `RecursiveContent` (6), `LimitReached` (7),
`IssueLimitReached` (8), `UnmappedGlyphs` (9), `StructureDefect` (10), and the document-level kinds `PageTreeCycle`
(11), `SkippedPageTreeNode` (12), `InvalidPageContents` (13), `ReplacedObject` (14), `PageAccessFailure` (15), and
`PagesNotRecoverable` (26, a page tree that yielded no page although it declared or listed pages or could not be read),
which `PdfDocument.Issues`, `PdfDocument.ValidatePages`, and `PdfPage.ReadContentStreams` report (see the *Document*
subsystem); then `HiddenText` (16), `OptionalContent` (17), `FormDefect` (18), `AnnotationAppearance` (19, the summary
or a defect of annotation text extraction), `EmbeddedFileDefect` (20, a defect of the embedded files), `MetadataDefect`
(21, a defect of page labels, the language, or XMP), and `ImageDefect` (22, a defect of an image's description), each
created as a warning by a defect factory (`IssueFactory.CreateFormDefect`, `CreateEmbeddedFileDefect`,
`CreateMetadataDefect`, and `CreateAnnotationEntryDefect`, or `ExtractionIssueMapper.CreateImageDefect`); and
`ConflictingTrailers` (23, trailers of a repaired file that disagree on `/Encrypt`, reported by `PdfDocument.Issues`)
and `FileStructureRepaired` (28, structure tolerated while opening, with the finer codes `format.header-missing`,
`format.header-version-invalid`, `format.generation-clamped`, and `format.root-fallback`, reported by
`PdfDocument.Issues`) and `EncryptionUnreadable` (29, the trailer's `/Encrypt` cannot be read, so the document was
opened without decryption; an error with the code `encryption.unreadable`, reported by `PdfDocument.Issues`); consumers
must tolerate values they do not know. `PdfIssueSeverity` has `Information`, `Warning`, and `Error`.

**IssueFactory** (internal static class, stateless, in the `Foundation` folder): the construction of the issues that
every layer builds in the same way: `CreateLimitReached`, the defect factories above, and `CreateContext` (the read-only
context dictionary; `SourceKey` is the context key `source`). It has no dependency on the readers, so the `Document`
classes and the extractors create identical issues for the same defect. The issues that need a font, an image, or an
extraction setting stay in `ExtractionIssueMapper`.

**IssueLog** (internal sealed class, thread-safe, in the `Foundation` folder): the issue list of the
snapshots of document data (`PdfEmbeddedFiles`, page labels, and metadata), constructed with the factory
of its defect kind and the noun of its "more than" message. `AddDefect` and `AddLimit` record an issue once per
distinct message; at most 100 defects (`MaxIssues`) are kept, followed by one defect that says later ones are not
recorded; an issue of kind `LimitReached` is always kept and sets `IsTruncated`; `Snapshot` returns a copy. It repeats
the rules `PdfForm` applies to its own list, which is left as it is.

**Mapping of content issues.** `ExtractionIssueMapper` (internal static class, stateless, in the `Extraction` folder)
maps each
`PdfContentIssueKind` the interpreter reports to one extraction kind and severity; the image extractor uses the same
table.

| `PdfContentIssueKind` | `PdfIssueKind` | Severity |
| --- | --- | --- |
| `SyntaxError`, `UnexpectedToken`, `OperandsWithoutOperator` | `ContentSyntax` | Warning |
| `TooManyOperands`, `OperatorTooLong`, `InlineImageEndNotFound` | `ContentSyntax` | Warning |
| `UnknownOperator`, `OperandMismatch`, `OperatorOutOfContext` | `ContentOperation` | Warning |
| `UnbalancedRestore`, `StateDepthExceeded`, `UnbalancedMarkedContent` | `ContentOperation` | Warning |
| `MissingResource` | `MissingResource` | Warning |
| `FontError` (without `LimitName`) | `FontDefect` | Warning |
| `FontError` with `LimitName` (`MaxFontBytes`) | `UnreadableStream` | Warning |
| `RecursiveForm`, `RecursionDepthExceeded` | `RecursiveContent` | Warning |
| `OperationLimitReached` | `LimitReached` | Error |
| `UnreadableContent` | `UnreadableStream` | Error |
| `IssueLimitReached` | `IssueLimitReached` | Warning |
| any other kind | `Other` | Warning |

A mapped issue copies the message, `Code`, `Location`, `FontResourceName`, `LimitName`, and `LimitValue` of the content
issue, sets `PageIndex` to the page's index and `ObjectId` to the object identifier of the location's scope, and puts
the original kind name in `Context["source"]` (with `resourceCategory` and `resourceName` for an issue about a named
resource). The mapper returns null for the interpreter's one-line "font has defects" summary (the content issue that
carries `Font`), which is replaced by one issue per font warning. It also builds the issues the extractors create
themselves: font defects, unmapped glyphs, limits reached, and the issue limit.

Invariants: letters are in content order; the plain text holds each span's replacement at most once; the text kept
(the letters' text and the replacement texts read, which include everything in the plain text) never exceeds
`MaxTextLength`; once truncated, nothing more is recorded; whenever `IsTruncated` is true, `Issues` holds at least one
`LimitReached` issue that names the limit; `Issues` holds at most `MaxIssues` issues apart from `LimitReached` issues
and the one `IssueLimitReached` issue.

#### Key Methods

**Extract(page, options = null, cancellationToken = default)**: null options mean the defaults; creates an extractor,
runs the page with a new `PdfContentInterpreter` (default options, the optional content context of the options) with
the token (`Run(page, null, cancellationToken)`), then calls `AddAnnotationAppearances` with the same interpreter
(a no-op for the default `None`, so the default result is the page's content alone), and returns
`GetResult()`; the interpreter polls the token (see *PdfContentInterpreter*) and a cancelled extraction throws
`OperationCanceledException` and returns no result. The options refuse a negative `MaxIssues` when it is set.

**AddAnnotationAppearances(interpreter, cancellationToken)** (`PdfTextExtractor.Annotations.cs`, internal: called by
`Extract` and `ExtractAnnotationAppearances`, which are the entry points; a caller with its own interpreter has no
supported way to share it): returns at once when
`AnnotationAppearances` is `None` or the text is already truncated. Otherwise it walks `PdfPage.GetAnnotations()` in
order, examining only the annotations of a selected kind (`Widget` is `Widgets`, `FreeText`, `Stamp`, `Popup` never,
every other or missing subtype `Others`) and at most `MaxAnnotations` (10,000, an internal constant) of them: the next
one adds a `LimitReached` error (`LimitName` `MaxAnnotations`), sets the truncated flag, and ends the pass. For each
examined annotation:

1. A `Hidden` or `NoView` flag counts it in `_skippedHidden` (the `Print` flag does not make it visible); an `/OC` that
   is off in the options' context (`IsOptionalContentVisible`) counts it in `_skippedOptionalContent`.
2. A widget's field is found with `PdfForm.FindWidgetByDictionary` (the form is read once and cached by the document).
3. `ReadAppearance(Normal)` selects the appearance; its issue is reported as an `AnnotationAppearance`
   warning (`CreateAnnotationDefect`: the annotation's subtype and index, its object identifier, `annotationIndex` in
   the context), subject to the issue budget.
4. A widget whose field has text (`Text` type, `Value`) or choice (`ComboBox`/`ListBox` with a selection, the display
   texts joined with `, `) content, that is not a password field, and that has no usable appearance or whose form has
   `NeedAppearances` (the stored appearance is stale), is recorded as a `FormValue` entry (`AddText`): the text is
   charged to `TryCountText` and appended after a line break; no letters are created, since there is no glyph geometry.
5. Without an appearance (and without a form value) it is counted in `_skippedNoAppearance`.
6. Otherwise `RunAppearance` appends a line break when the text is not empty (charged to `TryCountText`), sets the
   current annotation and field name that `ShowGlyph` copies into each letter, runs
   `interpreter.RunForm(appearance.Stream, resolver, appearance.FitMatrix, token)` (the interpreter applies the form's
   `/Matrix` and clips to `/BBox`; the same interpreter is reused, so fonts are shared), and in a `finally` clears the
   current annotation, the open replacement-text span, and the remembered marked-content map so that an appearance that
   leaves marked content open does not affect the next annotation. A `PdfException` becomes an `AnnotationAppearance`
   warning. The annotation's text is the plain text added by the run (so `/ActualText` and the hidden text handling
   apply); an appearance that showed no text gives no entry and its line break is taken back.

`ReportIssue` copies an interpreter issue received during an appearance with the annotation's identifier and
`annotationIndex` in the context (`TagWithAnnotation`). A limit reached by an appearance (the text limit or an
interpreter limit) sets the truncated flag, which ends the pass. `ExtractAnnotationAppearances(page, options[, token])`
(static) creates an extractor and an interpreter and runs only the pass, for callers (the layout analyzer) that extract
the page's content separately. The cost of the pass is bounded per run by the interpreter's limits and across
annotations by `MaxTextLength`, `MaxIssues`, the annotation count, and the token; a hostile page whose annotations each
approach the interpreter's per-run limits costs their sum, which is why the token is honored.

**GetResult()**: a new `PdfPageText` of a copy of the letters, the (normalized, see below) text so far, the truncated
flag, the issues, and the statistics (the unmapped, private use, hidden, and undetermined-visibility glyph counts, in
one `PdfTextStatistics`).
It appends to a copy of the issues found so far (`AddGlyphSummaries`) one `UnmappedGlyphs` warning per font in the
unmapped tally (message `font F2 (Name): 3 glyphs had no Unicode mapping (<reason>)`, where the reason is
`PdfDocumentFont.GetUnmappedReason()`; `Count`, the font's names, and the location of the font's first unmapped glyph),
then one `PrivateUseCharacters` information issue per font in the private use tally (message
`font F (Name): 2 glyphs map to private use characters, which have no standard meaning`, with the same members), each
counted against the issue budget, and, when any issue was dropped, the `IssueLimitReached` issue, so every snapshot is
consistent with the letters it holds. The plain text is rewritten at the end, after the whole text is built and before
it is returned, when `ExpandLigatures` is set or `UnicodeNormalization` is not `None` (`PdfTextNormalizer.Normalize`;
with both defaults the same string as the builder gives, so the default output is unchanged): it covers replacement
texts and the annotation text that follows the page text; the letters, the annotation text entries, `MaxTextLength`
(charged before the rewrite), and the counts are not affected. The options refuse an undefined `UnicodeNormalization`
when it is set.

**ReportIssue(issue)**: sets the truncated flag for `OperationLimitReached` (the run stopped at an interpreter limit);
for the interpreter's font summary (the issue that carries `Font`) it calls `ReportFontWarnings` and nothing else;
otherwise it maps the issue with `ExtractionIssueMapper.FromContent` (page index of the page, location, object
identifier of the scope) and adds it with `AddIssue`, which keeps `LimitReached` issues whatever the budget (they
explain an incomplete result) and counts the others against `MaxIssues`: once the budget is spent a further issue is
dropped and remembered, and `GetResult` adds one `IssueLimitReached` issue (`LimitName` `MaxIssues`, `LimitValue` the
option); the drop does not set the truncated flag, since the text is not affected.

**ReportFontWarnings(font, resourceName, location)**: reports every warning of a font once per font instance per page:
the interpreter's summary names only the first warning and is reported only when the interpreter loads the font, which a
shared interpreter does on the first page that uses it. It therefore runs both for the summary and from `ShowGlyph`; a
set of fonts compared by reference (and the last font checked, so that glyph after glyph of one font costs a comparison)
ensures each font adds its `Warnings` once, each as a `FontDefect` warning with the message
`font F1 (BaseFont): <warning>`, `FontResourceName`, `FontName`, and the location.

**CountUnmapped(font, resourceName, location)** and **CountPrivateUse(font, resourceName, location)**: called through
`CountUnreadable(e)` by `ShowGlyph` for a recorded letter, except when an applied `/ActualText` span stands for the
letter in the plain text (the span exists and `ApplyActualText` is set): `CountUnmapped` when its `Unicode` is null,
`CountPrivateUse` when it has a private use character (`ContainsPrivateUse`). Each adds to its total and to the font's
tally (`AddToTally`), which keeps the resource name and location of the first such glyph.

**Content kinds.** `BeginMarkedContent` also caches the content kind of the sequence in a reference map (`_kinds`,
removed by `EndMarkedContent` and cleared with the annotation pass's other marked-content state): the classification of
the sequence itself when its tag is `/Artifact` (`ExtractionContentKind.ClassifyArtifact`), the kind of its parent
(`FindContentKind`) otherwise, so the innermost artifact decides and a glyph costs one lookup (a sequence whose begin
event was not received is classified by walking its parents, `ExtractionContentKind.Classify`). `ClassifyArtifact` reads
`/Type` and `/Subtype` through `NameTreeReader.TryResolve` (tolerant: a value that cannot be loaded is absent): a type
other than `Pagination` decides alone (`Layout`, `Background`, else `OtherArtifact`); otherwise (type `Pagination`, or
no type) the subtype `Header`, `Footer`, or `Watermark` gives that kind, and any other gives `OtherPagination` when the
type is `Pagination` and `OtherArtifact` when it is missing. `ShowGlyph` takes the kind after the skipped glyphs and
before the hidden-text classification: when `PdfTextExtractionOptions.ContentKinds` does not contain it, the glyph notes
its paint (`NotePaintedGlyph`), marks the open span as having an excluded letter (`ExcludeLetter`, the flag hidden
exclusion uses, so the replacement of a span is not written at its end), and returns with no tally, no `_glyphsSeen`, no
issue, and no charge to the text limit; `BeginMarkedContent` does not open a span for an excluded sequence (so its
`/ActualText` is neither read nor charged), like it does not for hidden optional content. The kept letter gets
`ContentKind`. With the default (`All`) the test is one bit mask and changes nothing.

**ShowGlyph(e)**: returns for a glyph whose scope chain holds a Type 3 glyph scope (text drawn by a glyph procedure is
part of the glyph), for an invisible glyph when invisible text is excluded, and once truncated. Otherwise it reports the
font's warnings (`ReportFontWarnings`), finds the glyph's span and charges its replacement text once to `ChargeSpan`
(returning when that truncated the text), charges the letter's text (or the unmapped-character text) to `TryCountText`,
builds the letter (`PointSize = hypot(TRM.c, TRM.d)`; `EndPoint = Origin + Advance`; `DisplayBounds` with
`PdfDisplayRectangle.TryCreate(display, Quad)`; `Rotation` from the baseline `(TRM.a, TRM.b)` mapped by the linear part
of the display transformation, `atan2(dy, dx)` in degrees, negative angles plus 360), adds it, counts it with
`CountUnreadable` (unmapped, or private use text) when no applied span supplies its text, and appends to the text: the
span's replacement when the span exists, replacement text is applied, and it was not yet written; nothing more for the
span's other letters; otherwise the letter's text or the unmapped-character text.

**BeginMarkedContent(e)**: remembers the sequence's outermost sequence with replacement text (its parent's, else itself
when it has a string `/ActualText`), so no event walks the stack of open sequences; then, when the sequence is not
inside a Type 3 glyph procedure (whose marked content belongs to the glyph's drawing and would otherwise add its
replacement each time the glyph is drawn), no span is open, and the sequence is its own outermost one, opens a span
(`OpenSpan`) with the next number; nothing once truncated. **EndMarkedContent(e)**: forgets the sequence; when it is the
open span's, writes the replacement if replacement text is applied, no letter wrote it, the span's letters were not
excluded as hidden, and the text is not truncated (charging it to `ChargeSpan` first), and closes the span.

**OpenSpan(node)** reads the replacement with `ReadActualText`; null when it cannot be read. It charges nothing:
**ChargeSpan(span, location)** charges the replacement's length to `TryCountText` once, when a kept letter of the span
or the end of the span brings the replacement into the text, so a span whose letters are all excluded as hidden costs
nothing against the limit. **TryCountText(length, location)**: adds the length to the text kept when the total
stays within `MaxTextLength`; otherwise, the first time, it adds one `LimitReached` error issue (`LimitName`
`MaxTextLength`, `LimitValue` the option, the page index, and the location of the text that did not fit, always kept),
sets the truncated flag, asks the interpreter to stop the run (`RequestStop`), and returns false.
**HasActualText(node)** tells whether the
`/ActualText` entry resolves to a string without decoding it, so searching enclosing sequences costs no decoding.

**FindSpan(markedContent)**: the outermost sequence with replacement text enclosing the glyph (`FindOutermost`): the
open span when it is the span's node; otherwise a span opened through `OpenSpan` (a defensive path for sequences that
began without an event), or null when there is none. **FindOutermost(node)** answers from the remembered sequences,
and walks the parents with `HasActualText` only for a sequence whose begin event it did not receive.

**ReadActualText(node)**: `/ActualText` of the property list, resolved through the page's resolver and decoded with
`PdfString.ToText` (UTF-16BE with a byte order mark, UTF-8 with its mark, or PDFDocEncoding); null when absent, not a
string, or unreadable.

**Hidden text.** Each glyph event, after the glyphs of Type 3 procedures and (when asked) invisible glyphs are skipped
and before the font warnings and the text limit are consulted, is classified with
`ExtractionVisibility.Classify(state, bounds, event's IsOptionalContentHidden, page crop box, rendering mode, point size 0)`
and `ExtractionVisibility.ClassifyHeuristic(event, certain reasons, options, tracker)` (below the minimum size by the
smaller of the rendered horizontal and vertical em sizes, soft masked, and the same color as the background, low
contrast, an unevaluated blend mode (including that of an enclosing transparency group), or an unknown backdrop from the
`PaintTracker` the content events feed; see the subsystem design) into `PdfHiddenReasons` flags and counted. The reasons
are in two categories (the masks `Definite` and `Undetermined`; see the subsystem design): `IsHidden` of the letter is a
definite reason, `IsVisibilityUndetermined` an undetermined one without a definite one. `ClassifyHeuristic` does not add
`BackdropUnknown` or `BlendModeUnevaluated` to a glyph that already has a definite reason from `Classify`,
`ClassifyGlyphContent`, or `BelowMinimumSize`, and gives `BackdropUnknown` (no definite reason, Normal blend, backdrop
unknown, every painted channel an extreme sRGB color: all channels at least 0.9 or all at most 0.1, fill and stroke
both; `ExtractionVisibility.ExtremeColorLimit`) from the one backdrop query it already makes, so the tracker bounds are
unchanged. Before the heuristics, `ClassifyGlyphContent` adds `GlyphDrawsNothing` for a glyph whose embedded font
outline is empty (`HasEmptyOutline`, cached per font and glyph in `_emptyOutlines`, at most `MaxGlyphVerdicts`) or a
Type 3 glyph whose earlier occurrence painted nothing (`_type3DrawsNothing`, keyed by font, code, and alpha context; a
glyph shown in hidden optional content, an empty clip, or outside the clip is never watched, so it gives no verdict),
skipping text without a character a reader would see (`HasVisibleText`: not white space, control, format, or combining
mark). Counting is `_glyphsSeen`, `_hiddenCount`, and once per single flag in `_hiddenReasonCounts` for a glyph with a
definite reason, and `_undeterminedCount` and once per single flag in `_undeterminedReasonCounts` for a glyph with
undetermined reasons only (`TallyHidden`; a glyph is in one tally). With `PdfHiddenTextHandling.Exclude` a definitely
hidden glyph (`IsExcludedAsHidden`: a definite reason) then returns, recorded nowhere but the tallies, and marks the
open replacement-text span so that its replacement is not written at its end (`ActualTextSpan.ExcludeLetter`); a span in
optional content that is off is not opened at all; a glyph of undetermined visibility is kept like visible text.
Otherwise the letter keeps the reasons in `HiddenReasons`, with its `VisibleFraction`. The partial file
`PdfTextExtractor.Painted.cs` holds the event overrides that feed the tracker (not for annotation appearances) and the
late decision of reasons that are known after later content ran. `Occluded`: each kept letter remembers the tracker's
record count when it was shown (`_letterPaintCount`), and `GetResult` asks `IsCoveredAfter` once per letter
(`FindLate`). `GlyphDrawsNothing` of a Type 3 glyph seen the first time: `ShowGlyph` notes the letter as pending
(`NoteType3Letter`), `BeginContent` of the glyph procedure's scope starts a `Type3Run`, the paint events of the run
(`PaintPath`, `PaintImage`, `PaintShading`, and glyphs shown inside, through `Type3Paint.IsVisible`) set its `Painted`
flag, and `EndContent` of that scope (`FinishType3Run`) remembers the verdict and, for a procedure that painted nothing,
records the reason for the letter in `_lateReasons` (nothing is recorded after the text limit or an interpreter limit,
which stop a run early). `FindLate` does this on a snapshot, never changing the recorded letters or counts, so repeated
reads agree: the letters found are copied with the extra reasons, the hidden count and the count of each reason are
adjusted (a letter that was of undetermined visibility and gets a late definite reason moves from the undetermined
tally, subtracting its flags from the undetermined counts, to the hidden tally, adding the flags it keeps, which are
those of before except `BackdropUnknown` and `BlendModeUnevaluated` (`NotWithDefinite`: the check at once never gives
them next to a definite reason, so neither does the late one; `SoftMasked` stays) plus the late ones; a letter that was
hidden gets only the new flags; a clean one counts as hidden), and with `Exclude` the letters are dropped (the late
definite ones only) and the text rebuilt from the pieces `AppendText` recorded (`_segments`, kept only for `Exclude`): a
piece goes with its letter, and a replacement text with its span only when every letter of the span is gone. Annotation
appearance text is kept in segments too (`TextSegment.Annotation` is the position of the annotation's entry), so the
rebuild also takes the text of a taken-out letter out of the annotation's `PdfAnnotationText`, drops an entry whose
letters are all gone together with its line break, and joins what stays with one line break each, leaving the plain
text, the letters, and `AnnotationTexts` in step; the values of form fields are kept as they are. `GetResult` adds,
after the unmapped-glyph summaries and within the issue budget, the one `HiddenText` summary of
`ExtractionIssueMapper.CreateHiddenText` for `Mark` and `Exclude` when something is hidden (definite reasons only: a
page with undetermined text alone gets no issue, and the new reason is named "backdrop not known" by `DescribeReason`;
no `PdfIssueKind` was added, because undetermined text is not a defect of the file and the statistics carry the signal).
The static `Extract` methods pass `options.OptionalContent` to the interpreter they create. The constructor refuses an
undefined `HiddenText` with `ArgumentOutOfRangeException`, a negative, infinite, or NaN `MinimumVisibleFontSize` the
same way, a `MinimumContrast` outside 1 to 21 or NaN the same way (when the option is set), and an
`AnnotationAppearances` with a bit outside `All` the same way.

**Annotation summary.** `GetResult` also adds, after the hidden-text summary and within the issue budget, one
`AnnotationAppearance` information issue (`CreateAnnotationSkips`) when the pass skipped any annotation: `Count` is the
total and the context holds `hidden`, `optionalContentOff`, and `noAppearance`. It also gives `AnnotationTexts` (a copy
of the entries in `/Annots` order).

**Text under a region** (`PdfLetter.IsIn`, `PdfPageText.GetLettersIn` and `GetTextIn`, `PdfOverlapRule`,
`PdfRegionGeometry`). A region is a `PdfQuadrilateral` in page space (a `PdfRectangle` converts implicitly, as a
quadrilateral with the identity), a list of them, or a `PdfDisplayRectangle`, which `PdfPageText` maps back to page
space with the inverse of the page's display transformation (`PdfMatrix.TryInvert`; the page's transformation is stored
on the result when the extractor makes it) and tests as a rotated quadrilateral, so it is exact on rotated pages.
`PdfRegionGeometry` prepares each region once: a convex quadrilateral becomes a counterclockwise polygon (a clockwise
one is reversed), one that is twisted or dented (a bow tie, whose signed area is zero) is replaced by its axis-aligned
bounds, and one without area selects nothing. A letter's glyph box (`Quad`, an affine image of a rectangle, so always
convex) is then tested by the rule: **Center** (the default) — the average of its corners lies in the region, boundary
included (a distance tolerance of 1e-9); **HalfArea** — the Sutherland-Hodgman clip of the box by the region has at
least half the box's area; **Any** — the clip has area above a billionth of the box's (touching an edge is not an
overlap); **Contained** — the clip has all the box's area (within a billionth). A box without area (a zero-width glyph)
falls back to Center. The tolerance makes the edge cases deterministic: a letter exactly half inside is selected by
HalfArea, a letter whose center is on the boundary by Center, and adjacent regions that share an edge can select one
letter twice only when its center is on the edge. The letters are returned in content order, each once, however many
regions select them; the cost is the letters times the regions. The annotation conveniences
(`GetMarkedLetters`/`GetMarkedText`, `GetLinkLetters`/`GetLinkText`) choose the quadrilaterals (or the rectangle when
there are none) and drop the letters of annotation appearances. `PdfRegionGeometry.JoinLetters` builds the text: each
letter's text (U+FFFD when it has none) in order, with one space between two consecutive letters when neither side
already has white space and the next letter's origin is more than a fifth of the larger point size beyond the previous
letter's end point along the previous baseline, or more than half a point size off its baseline (another line); letters
of vertical fonts are joined as they are. Words, hyphen removal, and reading order are the layout library's business.

#### Error Handling

The constructor throws `ArgumentNullException` for a null page, `ArgumentException` for a null unmapped-character text,
and `ArgumentOutOfRangeException` for a negative `MaxTextLength` or `MaxIssues`, and for a `ContentKinds` value that is
`None` or has an undefined flag (from the `init` accessor; `PdfPageText.GetLetters` and `GetText` refuse an undefined
flag). Text beyond `MaxTextLength` is not an
error: extraction keeps what it has, marks the result truncated, and explains it with a `LimitReached` issue. Content
defects are the interpreter's: they are reported to `ReportIssue`, which records them as issues instead of failing;
unreadable `/ActualText` values are ignored; a glyph box whose display
bounds are not finite gets the default display rectangle. `ObjectDisposedException` from the interpreter propagates.
Cancellation is not an issue: `OperationCanceledException` from the interpreter propagates unchanged and no result is
returned. Extractors are not thread-safe (one per page and run), while a `CancellationToken` is thread-safe.

#### Dependencies

- **PdfContentDevice** and **PdfContentInterpreter** (Interpretation subsystem) — the device base class, the glyph and
  marked-content events, scopes, locations, and marked content; the interpreter that runs the page.
- **PdfGraphicsState** (Interpretation subsystem) — the colors (`PdfColorState`) of the letters.
- **PdfDocumentFont** (Fonts subsystem) — the letter's font, its `Warnings`, and `GetUnmappedReason()`.
- **PdfPage** (Document subsystem) — the display transformation, the resolver, `PdfQuadrilateral`, `PdfRectangle`, and
  `PdfDisplayRectangle`; the annotations of the page.
- **PdfAnnotation**, **PdfAppearance**, **PdfForm**, **PdfFormField** (Document subsystem) — the annotation pass: the
  annotation's flags, optional content, and normal appearance with its fit matrix, and the field of a widget with its
  value.
- **PdfMatrix** (Content subsystem) — the text rendering and display matrices, and the inverse of the display matrix
  that maps display-space regions back to page space.
- **PdfContentIssue** (Content subsystem) — the issues the interpreter reports, mapped to extraction issues.
- **PdfObject**, **PdfName**, and **PdfString** (Objects subsystem) — reading `/ActualText`, `/Type`, and `/Subtype`.
- **NameTreeReader** (Document subsystem) — the tolerant resolution (`TryResolve`) of the artifact's `/Type` and
  `/Subtype`.

#### Callers

- Applications — extract the text of pages and read its issues; opt in to annotation text; select the text under a
  region; extract the body or the page furniture by content kind.
- **PdfAnnotation** (Document subsystem) — `PdfTextMarkupAnnotation` and `PdfLinkAnnotation` select the letters under
  their areas with `PdfPageText`.
- **PdfStructureContent** (Structure subsystem) — runs the text pass of a page with a token and reads its issues.
