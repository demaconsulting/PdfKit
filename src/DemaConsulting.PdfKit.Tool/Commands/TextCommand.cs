// Copyright (c) DEMA Consulting
// 
// Permission is hereby granted, free of charge, to any person obtaining a copy
// of this software and associated documentation files (the "Software"), to deal
// in the Software without restriction, including without limitation the rights
// to use, copy, modify, merge, publish, distribute, sublicense, and/or sell
// copies of the Software, and to permit persons to whom the Software is
// furnished to do so, subject to the following conditions:
// 
// The above copyright notice and this permission notice shall be included in all
// copies or substantial portions of the Software.
// 
// THE SOFTWARE IS PROVIDED "AS IS", WITHOUT WARRANTY OF ANY KIND, EXPRESS OR
// IMPLIED, INCLUDING BUT NOT LIMITED TO THE WARRANTIES OF MERCHANTABILITY,
// FITNESS FOR A PARTICULAR PURPOSE AND NONINFRINGEMENT. IN NO EVENT SHALL THE
// AUTHORS OR COPYRIGHT HOLDERS BE LIABLE FOR ANY CLAIM, DAMAGES OR OTHER
// LIABILITY, WHETHER IN AN ACTION OF CONTRACT, TORT OR OTHERWISE, ARISING FROM,
// OUT OF OR IN CONNECTION WITH THE SOFTWARE OR THE USE OR OTHER DEALINGS IN THE
// SOFTWARE.

using DemaConsulting.PdfKit.Layout;
using DemaConsulting.PdfKit.Tool.Cli;

namespace DemaConsulting.PdfKit.Tool.Commands;

/// <summary>
///     The <c>text</c> command: prints the text of a PDF file.
/// </summary>
/// <remarks>
///     By default the text is in reading order, from <see cref="PdfLayoutAnalyzer"/>, which follows the tag tree
///     when the document has a usable one and the page geometry otherwise. With <c>--raw</c> the text is in content
///     order, as <see cref="PdfTextExtractor"/> finds it. By default the running headers, footers, page numbers, and
///     other decorations that <see cref="PdfLayoutAnalyzer"/> finds are omitted; with <c>--include-decorations</c>
///     they are kept in their reading position instead (the option has no effect with <c>--raw</c>, which already
///     holds every letter). Each page is introduced by a separator line
///     <c>--- Page N ---</c> and followed by its text, so the page boundaries are never lost. With
///     <c>--show-issues</c> the problems found while extracting the text (malformed content, font defects, glyphs
///     without Unicode text, limits that cut the text short) are written to stderr as warnings, one line each; they
///     do not change the text on stdout or the exit code. With <c>--hidden</c> the text a reader cannot see
///     (invisible render mode, zero opacity, clipped away, outside the crop box, in a layer that is off, of zero
///     size, or, by heuristics, the same color as an opaque solid background, covered by a later opaque rectangle
///     or image, or below the minimum visible size) is kept (<c>include</c>, the default), kept
///     and marked (<c>mark</c>: layout text wraps hidden parts as <c>[hidden: ...]</c>), or left out
///     (<c>exclude</c>); for <c>mark</c> and <c>exclude</c> a page with hidden
///     glyphs is also reported on stderr, whatever <c>--show-issues</c> says. Text whose visibility PdfKit cannot
///     decide from the content alone (under a soft mask or an unevaluated blend mode, or white or black text over a
///     backdrop it cannot see) is not hidden: it is always kept, not wrapped, and for <c>mark</c> and <c>exclude</c> a
///     page that has such glyphs is reported on stderr with the advice to render the page to check. The heuristics are conservative and
///     miss text over non-solid backgrounds or covered by other shapes, so a page without a warning is not proof
///     that all its text is visible. With <c>--annotations</c> the text of the
///     selected kinds of annotation (form field values, free text, stamps) follows each page's text as labeled lines
///     (<c>[field NAME] text</c>, <c>[FreeText] text</c>); with <c>--raw</c> it is one plain line per annotation.
/// </remarks>
internal static class TextCommand
{
    /// <summary>
    ///     The name of the command as the user types it.
    /// </summary>
    public const string Name = "text";

    /// <summary>
    ///     The options of the command that take a value.
    /// </summary>
    private static readonly string[] ValueOptions = ["--pages", "--password", "--hidden", "--annotations"];

    /// <summary>
    ///     The options of the command that take no value.
    /// </summary>
    private static readonly string[] FlagOptions = ["--raw", "--include-decorations", "--show-issues"];

    /// <summary>
    ///     Runs the command.
    /// </summary>
    /// <param name="context">The context for output.</param>
    /// <param name="args">The arguments that follow the command name.</param>
    /// <exception cref="ArgumentException">Thrown when the arguments or the page range are invalid.</exception>
    /// <exception cref="InvalidDataException">Thrown when the file cannot be read as a PDF document.</exception>
    public static void Run(Context context, IReadOnlyList<string> args)
    {
        ArgumentNullException.ThrowIfNull(context);
        var reader = ArgumentReader.Parse(Name, args, ValueOptions, FlagOptions);
        var path = reader.RequireSingleInput(Name);

        using var document = PdfFile.Open(context.Files, path, reader.GetValue("--password"));

        // A page may be named twice by the range, but its text is printed once
        var pagesSpec = reader.GetValue("--pages");
        var indexes = pagesSpec == null
            ? Enumerable.Range(0, document.PageCount).ToList()
            : PageRangeParser.Parse(pagesSpec, document.PageCount).Distinct().ToList();
        var showIssues = reader.HasFlag("--show-issues");
        var hidden = ParseHidden(reader.GetValue("--hidden"));
        var annotations = ParseAnnotations(reader.GetValue("--annotations"));

        if (reader.HasFlag("--raw"))
        {
            // The issues of the document itself (no page) come first, once, as in reading order
            if (showIssues)
            {
                WriteIssues(context, "document", DocumentIssues(document, []), 0);
            }

            // The annotation text follows the page text, one line per annotation, as PdfTextExtractor appends it
            var textOptions = new PdfTextExtractionOptions { HiddenText = hidden, AnnotationAppearances = annotations };
            foreach (var index in indexes)
            {
                var text = PdfTextExtractor.Extract(document.Pages[index], textOptions);
                WritePage(context, index, text.Text);
                WriteHiddenWarning(context, hidden, index, text.Statistics.HiddenGlyphCount, text.Statistics.HiddenGlyphReasonCounts);
                WriteUndeterminedWarning(context, hidden, index, text.Statistics.UndeterminedGlyphCount, text.Statistics.UndeterminedGlyphReasonCounts);
                if (showIssues)
                {
                    WriteIssues(context, $"page {index + 1}", text.Issues, text.Statistics.UnmappedGlyphCount);
                }
            }

            return;
        }

        var includeDecorations = reader.HasFlag("--include-decorations");
        var layout = PdfLayoutAnalyzer.Analyze(document, new PdfLayoutOptions { Text = new PdfTextExtractionOptions { HiddenText = hidden, AnnotationAppearances = annotations }, PageIndexes = indexes });

        // The issues of the document itself (no page) come first, once: the damage of the document (page tree) and,
        // in reading order, the problems of its structure
        if (showIssues)
        {
            WriteIssues(context, "document", DocumentIssues(document, layout.Issues), 0);
        }

        var mark = hidden == PdfHiddenTextHandling.Mark;
        foreach (var page in layout.Pages)
        {
            var body = includeDecorations ? GetTextWithDecorations(page, mark) : GetText(page, mark);
            WritePage(context, page.PageIndex, AppendAnnotations(body, page.AnnotationTexts));
            WriteHiddenWarning(context, hidden, page.PageIndex, page.Statistics.HiddenGlyphCount, page.Statistics.HiddenGlyphReasonCounts);
            WriteUndeterminedWarning(context, hidden, page.PageIndex, page.Statistics.UndeterminedGlyphCount, page.Statistics.UndeterminedGlyphReasonCounts);
            if (showIssues)
            {
                WriteIssues(context, $"page {page.PageIndex + 1}", page.Issues, page.Statistics.UnmappedGlyphCount);
            }
        }
    }

    /// <summary>
    ///     Collects the issues that belong to the document and to no page, each once.
    /// </summary>
    /// <param name="document">The document, whose own issues (a damaged page tree) come first.</param>
    /// <param name="analysisIssues">The issues of a layout analysis, of which those without a page are added.</param>
    /// <returns>The document's issues followed by the analysis' issues that name no page and are not yet listed.</returns>
    private static List<PdfIssue> DocumentIssues(PdfDocument document, IReadOnlyList<PdfIssue> analysisIssues)
    {
        var issues = new List<PdfIssue>(document.Issues);
        issues.AddRange(analysisIssues.Where(issue => issue.PageIndex is null && !issues.Exists(known => known.Kind == issue.Kind && known.Message == issue.Message)));
        return issues;
    }

    /// <summary>
    ///     Reads the value of <c>--hidden</c>.
    /// </summary>
    /// <param name="value">The value, or <see langword="null"/> when the option was not given.</param>
    /// <returns>The handling; <see cref="PdfHiddenTextHandling.Include"/> when the option was not given.</returns>
    /// <exception cref="ArgumentException">Thrown when the value is not <c>include</c>, <c>mark</c>, or <c>exclude</c>.</exception>
    private static PdfHiddenTextHandling ParseHidden(string? value)
    {
        if (value is null)
        {
            return PdfHiddenTextHandling.Include;
        }

        return value.ToUpperInvariant() switch
        {
            "INCLUDE" => PdfHiddenTextHandling.Include,
            "MARK" => PdfHiddenTextHandling.Mark,
            "EXCLUDE" => PdfHiddenTextHandling.Exclude,
            _ => throw new ArgumentException($"Invalid --hidden value '{value}'; use include, mark, or exclude"),
        };
    }

    /// <summary>
    ///     Reads the value of <c>--annotations</c>.
    /// </summary>
    /// <param name="value">The value, or <see langword="null"/> when the option was not given.</param>
    /// <returns>The kinds; <see cref="PdfAnnotationAppearanceKinds.None"/> when the option was not given.</returns>
    /// <exception cref="ArgumentException">
    ///     Thrown when the value is empty or has an entry that is not <c>widgets</c>, <c>freetext</c>, <c>stamps</c>,
    ///     <c>others</c>, or <c>all</c>.
    /// </exception>
    private static PdfAnnotationAppearanceKinds ParseAnnotations(string? value)
    {
        if (value is null)
        {
            return PdfAnnotationAppearanceKinds.None;
        }

        var kinds = PdfAnnotationAppearanceKinds.None;
        foreach (var entry in value.Split(','))
        {
            kinds |= entry.Trim().ToUpperInvariant() switch
            {
                "WIDGETS" => PdfAnnotationAppearanceKinds.Widgets,
                "FREETEXT" => PdfAnnotationAppearanceKinds.FreeText,
                "STAMPS" => PdfAnnotationAppearanceKinds.Stamps,
                "OTHERS" => PdfAnnotationAppearanceKinds.Others,
                "ALL" => PdfAnnotationAppearanceKinds.All,
                _ => throw new ArgumentException($"Invalid --annotations value '{value}'; use a comma-separated list of widgets, freetext, stamps, others, or all"),
            };
        }

        return kinds;
    }

    /// <summary>
    ///     Appends the annotation texts of a page to its text, one labeled line each, after a blank line.
    /// </summary>
    /// <remarks>
    ///     The line is <c>[field NAME] text</c> for a form field, and <c>[Subtype] text</c> for another annotation
    ///     (<c>[Widget]</c> for a widget the form does not list). The text of the file is made safe to print: line
    ///     breaks become spaces, so that one annotation is one line, and other control characters become spaces.
    /// </remarks>
    /// <param name="body">The text of the page.</param>
    /// <param name="texts">The annotation texts of the page.</param>
    /// <returns>The text of the page followed by the annotation lines; the text itself when there are none.</returns>
    private static string AppendAnnotations(string body, IReadOnlyList<PdfLayoutAnnotationText> texts)
    {
        if (texts.Count == 0)
        {
            return body;
        }

        var lines = texts.Select(item =>
            $"[{(item.FieldName is null ? Printable(item.Annotation.Subtype?.Value ?? "Annotation") : $"field {Printable(item.FieldName)}")}] {Printable(item.Text)}");
        var annotations = string.Join('\n', lines);
        return body.Length == 0 ? annotations : $"{body}\n\n{annotations}";
    }

    /// <summary>
    ///     Replaces the control characters (line breaks included) of a text read from the file with spaces.
    /// </summary>
    /// <param name="text">The text.</param>
    /// <returns>The text with each control character replaced by a space.</returns>
    private static string Printable(string text) =>
        string.Create(text.Length, text, static (span, source) =>
        {
            for (var index = 0; index < source.Length; index++)
            {
                span[index] = char.IsControl(source[index]) ? ' ' : source[index];
            }
        });

    /// <summary>
    ///     Warns on stderr that a page has text a reader cannot see, when the text was marked or excluded.
    /// </summary>
    /// <remarks>
    ///     The line is <c>page N: K hidden glyphs (reason: count, ...)</c>. It is written whatever
    ///     <c>--show-issues</c> says, because the caller asked for the hidden text to be handled; <c>--silent</c> still
    ///     suppresses it. Nothing is written for the default <c>include</c>, which keeps the output of earlier versions.
    /// </remarks>
    /// <param name="context">The context for output.</param>
    /// <param name="hidden">The handling that was asked for.</param>
    /// <param name="pageIndex">The zero-based page index.</param>
    /// <param name="count">The number of hidden glyphs of the page.</param>
    /// <param name="reasons">The number of hidden glyphs per single reason.</param>
    private static void WriteHiddenWarning(
        Context context,
        PdfHiddenTextHandling hidden,
        int pageIndex,
        int count,
        IReadOnlyDictionary<PdfHiddenReasons, int> reasons)
    {
        if (hidden == PdfHiddenTextHandling.Include || count == 0)
        {
            return;
        }

        var glyphs = count == 1 ? "1 hidden glyph" : $"{count} hidden glyphs";
        var why = string.Join(", ", reasons.OrderBy(entry => entry.Key).Select(entry => $"{DescribeReason(entry.Key)}: {entry.Value}"));
        context.WriteWarning($"page {pageIndex + 1}: {glyphs} ({why})");
    }

    /// <summary>
    ///     Warns on stderr that a page has text whose visibility PdfKit cannot decide, when hidden text handling was
    ///     asked for (<c>mark</c> or <c>exclude</c>).
    /// </summary>
    /// <remarks>
    ///     The line is <c>page N: K glyphs with undetermined visibility (reason: count, ...); render the page to
    ///     check</c>. The text itself is kept and not wrapped in <c>[hidden: ...]</c>, because it is not known to be
    ///     hidden. Like the hidden warning it is written whatever <c>--show-issues</c> says, <c>--silent</c> suppresses
    ///     it, and nothing is written for the default <c>include</c>.
    /// </remarks>
    /// <param name="context">The context for output.</param>
    /// <param name="hidden">The handling that was asked for.</param>
    /// <param name="pageIndex">The zero-based page index.</param>
    /// <param name="count">The number of glyphs with undetermined visibility of the page.</param>
    /// <param name="reasons">The number of those glyphs per single reason.</param>
    private static void WriteUndeterminedWarning(
        Context context,
        PdfHiddenTextHandling hidden,
        int pageIndex,
        int count,
        IReadOnlyDictionary<PdfHiddenReasons, int> reasons)
    {
        if (hidden == PdfHiddenTextHandling.Include || count == 0)
        {
            return;
        }

        var glyphs = count == 1 ? "1 glyph" : $"{count} glyphs";
        var why = string.Join(", ", reasons.OrderBy(entry => entry.Key).Select(entry => $"{DescribeReason(entry.Key)}: {entry.Value}"));
        context.WriteWarning($"page {pageIndex + 1}: {glyphs} with undetermined visibility ({why}); render the page to check");
    }

    /// <summary>
    ///     Describes a single hidden-text reason.
    /// </summary>
    /// <param name="reason">The reason.</param>
    /// <returns>The description.</returns>
    private static string DescribeReason(PdfHiddenReasons reason) => reason switch
    {
        PdfHiddenReasons.InvisibleRenderMode => "invisible render mode",
        PdfHiddenReasons.Transparent => "transparent",
        PdfHiddenReasons.ClippedOut => "clipped out",
        PdfHiddenReasons.OutsideCropBox => "outside the crop box",
        PdfHiddenReasons.OptionalContentHidden => "hidden layer",
        PdfHiddenReasons.ZeroSize => "zero size",
        PdfHiddenReasons.SameColorAsBackground => "same color as the background",
        PdfHiddenReasons.Occluded => "covered by later content",
        PdfHiddenReasons.SoftMasked => "soft masked",
        PdfHiddenReasons.BelowMinimumSize => "below the minimum size",
        PdfHiddenReasons.LowContrast => "low contrast with the background",
        PdfHiddenReasons.GlyphDrawsNothing => "glyph draws nothing",
        PdfHiddenReasons.BlendModeUnevaluated => "blend mode not evaluated",
        PdfHiddenReasons.BackdropUnknown => "backdrop not known",
        _ => reason.ToString(),
    };

    /// <summary>
    ///     Returns the text of a block, with the hidden parts wrapped in <c>[hidden: ...]</c> when marking.
    /// </summary>
    /// <remarks>
    ///     A block with no visible letter is wrapped as a whole. A block that mixes hidden and visible words is written
    ///     line by line, each run of hidden words wrapped on its own, so that no hidden word reads as visible text.
    /// </remarks>
    /// <param name="block">The block.</param>
    /// <param name="mark">Whether hidden text is marked.</param>
    /// <returns>The text of the block.</returns>
    private static string GetBlockText(PdfLayoutBlock block, bool mark)
    {
        var text = block.GetText(null);
        if (!mark || !block.IsHidden || text.Length == 0)
        {
            return text;
        }

        if (block.IsEntirelyHidden)
        {
            return $"[hidden: {text}]";
        }

        return string.Join('\n', block.Lines.Select(GetLineText).Where(line => line.Length > 0));
    }

    /// <summary>
    ///     Returns the text of a line whose hidden words are wrapped in <c>[hidden: ...]</c>, one wrapper per run of
    ///     consecutive hidden words.
    /// </summary>
    /// <param name="line">The line.</param>
    /// <returns>The text of the line.</returns>
    private static string GetLineText(PdfLayoutLine line)
    {
        var parts = new List<string>();
        var run = new List<string>();
        foreach (var word in line.Words.Where(word => word.Text.Length > 0))
        {
            if (word.IsHidden)
            {
                run.Add(word.Text);
                continue;
            }

            FlushRun(parts, run);
            parts.Add(word.Text);
        }

        FlushRun(parts, run);
        return string.Join(' ', parts);
    }

    /// <summary>
    ///     Moves a run of hidden words into the parts of a line as one wrapped part.
    /// </summary>
    /// <param name="parts">The parts of the line so far.</param>
    /// <param name="run">The texts of the run; cleared.</param>
    private static void FlushRun(List<string> parts, List<string> run)
    {
        if (run.Count == 0)
        {
            return;
        }

        parts.Add($"[hidden: {string.Join(' ', run)}]");
        run.Clear();
    }

    /// <summary>
    ///     Returns the text of a page: the texts of its blocks in reading order, separated by blank lines.
    /// </summary>
    /// <param name="page">The page layout.</param>
    /// <param name="mark">Whether hidden text is marked.</param>
    /// <returns>The text of the page.</returns>
    private static string GetText(PdfLayoutPage page, bool mark) =>
        mark
            ? string.Join("\n\n", page.Blocks.Select(block => GetBlockText(block, true)).Where(text => text.Length > 0))
            : page.GetText();

    /// <summary>
    ///     Writes the issues of a page or of the document as warnings, one line each, followed by the number of
    ///     glyphs without Unicode text when there are some.
    /// </summary>
    /// <remarks>
    ///     The line format is diagnostic output for people, not for parsing: <c>page N: [Severity] Kind: Message</c>,
    ///     and <c>page N: K glyphs had no Unicode mapping</c> for the summary of the unmapped glyphs.
    /// </remarks>
    /// <param name="context">The context for output.</param>
    /// <param name="scope">The scope each line starts with: <c>page N</c> or <c>document</c>.</param>
    /// <param name="issues">The issues.</param>
    /// <param name="unmappedGlyphCount">The number of glyphs without Unicode text; 0 for none.</param>
    private static void WriteIssues(Context context, string scope, IReadOnlyList<PdfIssue> issues, int unmappedGlyphCount)
    {
        foreach (var issue in issues)
        {
            context.WriteWarning($"{scope}: [{issue.Severity}] {issue.Kind}: {issue.Message} ({issue.Code})");
        }

        if (unmappedGlyphCount > 0)
        {
            var glyphs = unmappedGlyphCount == 1 ? "1 glyph had" : $"{unmappedGlyphCount} glyphs had";
            context.WriteWarning($"{scope}: {glyphs} no Unicode mapping");
        }
    }

    /// <summary>
    ///     Returns the text of a page with its decorations kept in their reading position.
    /// </summary>
    /// <remarks>
    ///     The decorations (running headers, footers, page numbers, margin texts, and artifacts) are merged into the
    ///     text blocks by position: each is placed before the first block, in reading order, that starts lower on the
    ///     page than the decoration, or after the last block when none does. A header therefore comes first and a
    ///     footer or page number last, and decorations at the same height keep their left to right order. The blocks
    ///     keep their reading order.
    /// </remarks>
    /// <param name="page">The page layout.</param>
    /// <param name="mark">Whether hidden text is marked.</param>
    /// <returns>The texts of the blocks and decorations, separated by blank lines.</returns>
    private static string GetTextWithDecorations(PdfLayoutPage page, bool mark)
    {
        var texts = page.Blocks.Select(block => (Block: block, Text: GetBlockText(block, mark))).ToList();
        var ordered = page.Decorations
            .Select(decoration => decoration.Block)
            .OrderBy(block => block.DisplayBounds.Y)
            .ThenBy(block => block.DisplayBounds.X);
        foreach (var block in ordered)
        {
            var index = texts.FindIndex(entry => entry.Block.DisplayBounds.Y > block.DisplayBounds.Y);
            texts.Insert(index < 0 ? texts.Count : index, (block, GetBlockText(block, mark)));
        }

        return string.Join("\n\n", texts.Select(entry => entry.Text).Where(text => text.Length > 0));
    }

    /// <summary>
    ///     Writes the separator line and the text of one page.
    /// </summary>
    /// <param name="context">The context for output.</param>
    /// <param name="pageIndex">The zero-based page index.</param>
    /// <param name="text">The text of the page.</param>
    private static void WritePage(Context context, int pageIndex, string text)
    {
        context.WriteLine($"--- Page {pageIndex + 1} ---");
        context.WriteLine(text);
        context.WriteLine(string.Empty);
    }
}
