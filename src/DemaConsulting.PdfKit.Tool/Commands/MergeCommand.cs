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

using DemaConsulting.FileScope;
using DemaConsulting.PdfKit.Tool.Cli;

namespace DemaConsulting.PdfKit.Tool.Commands;

/// <summary>
///     The <c>merge</c> command: combines pages of several PDF files into a new file.
/// </summary>
/// <remarks>
///     Each input is a file path, optionally followed by <c>:ranges</c> (a page-range list such as
///     <c>report.pdf:1-3,5</c>); an input without ranges contributes all its pages. The pages are copied into a new
///     document with <see cref="PdfDocument.ImportPages(PdfDocument, IEnumerable{int}, PdfImportOptions?)"/> in the
///     order given, with their bookmarks, form fields, and tag structure, and the document information of the first
///     input; the <c>--no-outlines</c>, <c>--no-forms</c>, <c>--no-structure</c>, and <c>--no-info</c> flags leave the
///     matching feature out. The output must differ from every input.
/// </remarks>
internal static class MergeCommand
{
    /// <summary>
    ///     The name of the command as the user types it.
    /// </summary>
    public const string Name = "merge";

    /// <summary>
    ///     The options of the command that take a value.
    /// </summary>
    private static readonly string[] ValueOptions = ["--output|-o", "--password"];

    /// <summary>
    ///     Runs the command.
    /// </summary>
    /// <param name="context">The context for output.</param>
    /// <param name="args">The arguments that follow the command name.</param>
    /// <exception cref="ArgumentException">Thrown when the arguments or a page range are invalid.</exception>
    /// <exception cref="InvalidDataException">Thrown when an input cannot be read or the output cannot be written.</exception>
    public static void Run(Context context, IReadOnlyList<string> args)
    {
        ArgumentNullException.ThrowIfNull(context);
        var reader = ArgumentReader.Parse(Name, args, ValueOptions, [.. PdfFile.ImportFlags, "--no-info"]);
        if (reader.Positionals.Count == 0)
        {
            throw new ArgumentException("Command 'merge' requires at least one input file");
        }

        var inputs = reader.Positionals.Select(argument => SplitRanges(context.Files, argument)).ToList();
        var output = PdfFile.RequireOutput(context.Files, reader.GetValue("--output"), inputs.Select(input => input.Path));
        var password = reader.GetValue("--password");

        // Copy the pages of each input, in order, into a new document
        var options = PdfFile.ReadImportOptions(reader, copyDocumentInfo: !reader.HasFlag("--no-info"));
        using var merged = PdfDocument.Create();
        foreach (var (path, ranges) in inputs)
        {
            using var source = PdfFile.Open(context.Files, path, password);
            var indexes = ranges == null
                ? Enumerable.Range(0, source.PageCount).ToList()
                : PageRangeParser.Parse(ranges, source.PageCount);
            merged.ImportPages(source, indexes, options);
        }

        PdfFile.Save(context.Files, merged, output);
        context.WriteLine($"Wrote {output}: {merged.PageCount} pages from {inputs.Count} files");
    }

    /// <summary>
    ///     Splits an input argument into its file path and its optional page-range list.
    /// </summary>
    /// <param name="files">The file scope that decides whether the whole argument names an existing file.</param>
    /// <param name="argument">The argument, such as <c>report.pdf:1-3</c>.</param>
    /// <returns>The path and the range list, or <see langword="null"/> for the ranges when none were given.</returns>
    /// <remarks>
    ///     The text after the last colon is a range list only when it consists of digits, commas, and hyphens and
    ///     the whole argument is not an existing file, so a drive letter or a file name with a colon stays a path.
    /// </remarks>
    internal static (string Path, string? Ranges) SplitRanges(Scope files, string argument)
    {
        var colon = argument.LastIndexOf(':');
        if (colon > 0 && PageRangeParser.LooksLikeRange(argument[(colon + 1)..]) && !PdfFile.IsFile(files, argument))
        {
            return (argument[..colon], argument[(colon + 1)..]);
        }

        return (argument, null);
    }
}
