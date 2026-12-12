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
///     do not change the text on stdout or the exit code.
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
    private static readonly string[] ValueOptions = ["--pages", "--password"];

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

        if (reader.HasFlag("--raw"))
        {
            foreach (var index in indexes)
            {
                var text = PdfTextExtractor.Extract(document.Pages[index]);
                WritePage(context, index, text.Text);
                if (showIssues)
                {
                    WriteIssues(context, $"page {index + 1}", text.Issues, text.UnmappedGlyphCount);
                }
            }

            return;
        }

        var includeDecorations = reader.HasFlag("--include-decorations");
        var layout = PdfLayoutAnalyzer.Analyze(document, new PdfLayoutOptions { PageIndexes = indexes });

        // The issues of the document itself (no page) come first, once
        if (showIssues)
        {
            WriteIssues(context, "document", [.. layout.Issues.Where(issue => issue.PageIndex is null)], 0);
        }

        foreach (var page in layout.Pages)
        {
            WritePage(context, page.PageIndex, includeDecorations ? GetTextWithDecorations(page) : page.GetText());
            if (showIssues)
            {
                WriteIssues(context, $"page {page.PageIndex + 1}", page.Issues, page.UnmappedGlyphCount);
            }
        }
    }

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
    private static void WriteIssues(Context context, string scope, IReadOnlyList<PdfExtractionIssue> issues, int unmappedGlyphCount)
    {
        foreach (var issue in issues)
        {
            context.WriteWarning($"{scope}: [{issue.Severity}] {issue.Kind}: {issue.Message}");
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
    /// <returns>The texts of the blocks and decorations, separated by blank lines.</returns>
    private static string GetTextWithDecorations(PdfLayoutPage page)
    {
        var texts = page.Blocks.Select(block => (Block: block, Text: block.GetText(null))).ToList();
        var ordered = page.Decorations
            .Select(decoration => decoration.Block)
            .OrderBy(block => block.DisplayBounds.Y)
            .ThenBy(block => block.DisplayBounds.X);
        foreach (var block in ordered)
        {
            var index = texts.FindIndex(entry => entry.Block.DisplayBounds.Y > block.DisplayBounds.Y);
            texts.Insert(index < 0 ? texts.Count : index, (block, block.GetText(null)));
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
