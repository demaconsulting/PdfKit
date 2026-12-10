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
///     order, as <see cref="PdfTextExtractor"/> finds it. Each page is introduced by a separator line
///     <c>--- Page N ---</c> and followed by its text, so the page boundaries are never lost.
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
    private static readonly string[] FlagOptions = ["--raw"];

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

        using var document = PdfFile.Open(path, reader.GetValue("--password"));

        // A page may be named twice by the range, but its text is printed once
        var pagesSpec = reader.GetValue("--pages");
        var indexes = pagesSpec == null
            ? Enumerable.Range(0, document.PageCount).ToList()
            : PageRangeParser.Parse(pagesSpec, document.PageCount).Distinct().ToList();

        if (reader.HasFlag("--raw"))
        {
            foreach (var index in indexes)
            {
                WritePage(context, index, PdfTextExtractor.Extract(document.Pages[index]).Text);
            }

            return;
        }

        var layout = PdfLayoutAnalyzer.Analyze(document, new PdfLayoutOptions { PageIndexes = indexes });
        foreach (var page in layout.Pages)
        {
            WritePage(context, page.PageIndex, page.GetText());
        }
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
