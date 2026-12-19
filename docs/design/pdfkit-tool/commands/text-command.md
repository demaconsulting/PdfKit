### TextCommand

#### Purpose

`TextCommand` implements the `text` command. Its responsibility is to print the text of a PDF file page by page, in
reading order by default (without page decorations unless `--include-decorations` is given) or in content order with
`--raw`, for all pages or for the pages named by `--pages`. With `--show-issues` it also reports, as warnings on
stderr, what the extraction found wrong or tolerated on each printed page. With `--hidden` it keeps, marks, or leaves
out the text a reader cannot see, and warns about each page that has some when it is marked or left out, and about each
page whose text has undetermined visibility (which it always keeps). With
`--annotations` it also prints the text of annotations (form field values, free text, stamps) after each page's text.

#### Data Model

`TextCommand` holds no instance state. The class is `internal static` with the following members:

- `Name` — the public constant `"text"`, the command name as the user types it.
- `ValueOptions` — the private array `["--pages", "--password", "--hidden", "--annotations"]`.
- `FlagOptions` — the private array `["--raw", "--include-decorations", "--show-issues"]`.

#### Key Methods

**Run**: Runs the command.

- *Parameters*: `Context context` — the context for output; `IReadOnlyList<string> args` — the
  arguments that follow the command name.
- *Returns*: `void`.
- *Preconditions*: `context` is non-null.
- *Postconditions*: For each selected page, the separator line `--- Page N ---` (one-based `N`),
  the text of the page, and an empty line have been written through `Context.WriteLine`; with `--show-issues` the
  issues have been written through `Context.WriteWarning`; the file is unchanged.

Steps: (1) parse the arguments with `ArgumentReader.Parse` and take the single input path with
`RequireSingleInput`; (2) open the document with `PdfFile.Open` and the `--password` value; (3)
select the page indexes: all pages without `--pages`, otherwise the result of
`PageRangeParser.Parse` for the range and the page count with duplicates removed, so a page named
twice is printed once; (4) with `--raw`, write each selected page with the text from
`PdfTextExtractor.Extract` (PdfKitCore), in content order; (5) otherwise call
`PdfLayoutAnalyzer.Analyze` (PdfKitLayout) once with `PdfLayoutOptions.PageIndexes` set to the
selected indexes and write each returned page with `GetText()`, or with `GetTextWithDecorations` when
`--include-decorations` is given. The layout analyzer follows the
tag tree when the document has a usable one and the page geometry otherwise. (6) With `--show-issues`, before the text
of the first page, in both modes, call `WriteIssues` once for the issues of the document that belong to no page, under
the scope `document` (`DocumentIssues`: the `PdfDocument.Issues` of a damaged page tree, then, in reading order, the
issues of the layout analysis that name no page and are not already listed), and after the text of each page call
`WriteIssues` with the page's `Issues` and `Statistics.UnmappedGlyphCount` (`PdfPageText` with `--raw`, `PdfLayoutPage`
otherwise).

**Hidden text.** `ParseHidden` reads `--hidden` (case-insensitive `include`, `mark`, or `exclude`; none means `include`)
and throws `ArgumentException` "Invalid --hidden value 'x'; use include, mark, or exclude" otherwise. The value is
passed as `PdfTextExtractionOptions.HiddenText`, directly with `--raw` and as `PdfLayoutOptions.Text` otherwise, so with
`include` the output equals that of earlier versions. For `mark` in reading order, `GetBlockText` wraps the text of a
block with `IsEntirelyHidden` as `[hidden: text]`; a block that mixes hidden and visible words is written line by line
(`GetLineText`), each run of consecutive hidden words wrapped on its own, so no hidden word reads as visible text; the
block texts are joined with blank lines like `PdfLayoutPage.GetText`, with or without decorations. With `--raw` the text
is the plain concatenation and `mark` only adds the warning. `WriteHiddenWarning` writes, for `mark` and `exclude` and
each page with hidden glyphs, `page N: K hidden glyphs (reason: count, ...)` through `Context.WriteWarning` (stderr, the
log; suppressed by `--silent`), whether or not `--show-issues` is given, because the caller asked for the hidden text to
be handled; with `--show-issues` the extraction's own `HiddenText` issue is listed as well. The reasons include the
conservative heuristics `SameColorAsBackground`, `LowContrast`, `Occluded`, `BelowMinimumSize`, and
`GlyphDrawsNothing` (definite), which `DescribeReason` words as "same color as the background", "low
contrast with the background", "covered by later content", "below the minimum size", and "glyph draws
nothing". The undetermined reasons `SoftMasked`, `BlendModeUnevaluated`, and `BackdropUnknown` ("soft masked", "blend
mode not evaluated", and "backdrop not known") do not make text hidden: such text is printed as it is by every value of
`--hidden` and is never wrapped in `[hidden: ...]`. `WriteUndeterminedWarning`, called next to `WriteHiddenWarning` on
both paths (the hidden line first when a page has both), writes for `mark` and `exclude` and each page with
`Statistics.UndeterminedGlyphCount` above zero `page N: K glyphs with undetermined visibility (soft masked: 3, ...);
render the page to check` through `Context.WriteWarning`, whether or not `--show-issues` is given and not at all for the
default `include` (as for hidden text). Undetermined means PdfKit cannot decide from the content alone; render the page
to check. Hidden text the
heuristics cannot decide otherwise (colored text over a non-solid background, covered by shapes other than
opaque rectangles and images, a contrast above the minimum) is not
reported, so no warning is not proof that all text is visible, as the help card says.

**Annotation text.** `ParseAnnotations` reads `--annotations` as a comma-separated list of case-insensitive `widgets`,
`freetext`, `stamps`, `others`, and `all` (entries trimmed, flags combined; none means
`PdfAnnotationAppearanceKinds.None`) and throws `ArgumentException` "Invalid --annotations value 'x'; use a
comma-separated list of widgets, freetext, stamps, others, or all" for an empty or unknown entry. The value is passed as
`PdfTextExtractionOptions.AnnotationAppearances` with `--raw` (the extractor appends one plain line per annotation to
the page text, without a label) and through `PdfLayoutOptions.Text` otherwise. In reading order,
`AppendAnnotations` writes after the page text (including its decorations, when asked for), following a blank line, one
line per `PdfLayoutPage.AnnotationTexts` item: `[field NAME] text` for an item with a field name and `[Subtype] text`
for another annotation (`[Annotation]` when it has no subtype). The names and texts come from the file, so `Printable`
replaces every control character, line feeds included, with a space: one annotation is one line, and a value cannot
forge another line or move the cursor. Password fields never yield text (PdfKitCore), so their values are never printed.
The annotation issues are listed with `--show-issues` through the page's `Issues`. The items are never part of the
reading order, so without `--annotations` the output is that of earlier versions.

**WriteIssues**: Writes the issues of a scope as warnings, one `Context.WriteWarning` line each in the form
`page N: [Severity] Kind: Message (code)` (`document: ...` for the document), followed, when the unmapped glyph count is
positive, by `page N: K glyphs had no Unicode mapping`. The format is for people, not for scripts. The warnings go to
stderr (and the log), so stdout holds the text alone, and they do not set the error state, so the exit code is
unchanged. Nothing is written without `--show-issues`.

**GetTextWithDecorations**: Returns the text of a layout page with its decorations kept in their reading position. The
text of each body block (in reading order) is the starting list; the decoration blocks, ordered by display top then
left, are inserted one by one before the first entry whose top is lower on the page than the decoration's top, or
appended when none is; so a header comes first, a footer or page number last, and a margin text beside the body lines it
is level with. The texts are joined with blank lines like `PdfLayoutPage.GetText`. Because decorations come from
repetition across the analyzed pages, `--pages` limits what the analyzer can compare; a single selected page has no
repeating decorations (only artifacts), so its headers and footers stay in the body either way. `--include-decorations`
has no effect with `--raw`, whose text already holds every letter.

**WritePage**: Writes the separator line, the text, and an empty line for one page.

#### Error Handling

`Run` throws `ArgumentNullException` for a null context. `ArgumentException` is thrown for invalid
arguments (from `ArgumentReader`) and for an invalid or out-of-range `--pages` list (from
`PageRangeParser`). A missing file surfaces as `FileNotFoundException` and a file that cannot be
read as a PDF document as `InvalidDataException`, both from `PdfFile.Open`. The command does not
catch these; `CommandDispatcher` and `Program` turn them into an `Error:` message and exit code 1.

#### Dependencies

- **ArgumentReader** — parses the arguments and supplies the input path, option values, and the
  `--raw` flag.
- **PdfFile** — opens the document.
- **PageRangeParser** — parses the `--pages` range list.
- **Context** — receives every output line through `WriteLine` and, with `--show-issues`, every issue line through
  `WriteWarning`.
- **PdfKitCore** — `PdfDocument` and `PdfTextExtractor` for the content-order text, `PdfPageText.Issues` and
  `PdfPageText.Statistics` (`PdfTextStatistics`), and `PdfIssue`.
- **PdfKitLayout** — `PdfLayoutAnalyzer.Analyze` and `PdfLayoutOptions` (`PageIndexes`, `HiddenText`,
  `AnnotationAppearances`) for the
  reading-order text, and `PdfLayoutPage.Issues`, `PdfLayoutPage.Statistics` (`UnmappedGlyphCount`,
  `HiddenGlyphCount`, and `HiddenGlyphReasonCounts`), `PdfLayoutPage.AnnotationTexts` with `PdfLayoutAnnotationText`,
  `PdfLayoutBlock.IsHidden`, `PdfLayoutBlock.IsEntirelyHidden`,
  `PdfLayoutWord.IsHidden`, and `PdfLayoutDocument.Issues` for the issues and the marks. PdfKitCore also supplies
  `PdfHiddenTextHandling`, `PdfHiddenReasons`, `PdfTextExtractionOptions.HiddenText`,
  `PdfPageText.Statistics.HiddenGlyphCount`,
  `PdfAnnotationAppearanceKinds`, and `PdfTextExtractionOptions.AnnotationAppearances`.

#### Callers

- **CommandDispatcher** — calls `TextCommand.Run` when the command name is `text`.
