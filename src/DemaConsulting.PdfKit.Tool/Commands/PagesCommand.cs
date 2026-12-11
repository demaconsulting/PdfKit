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
///     The <c>pages</c> command: selects, deletes, or rotates the pages of a PDF file and writes a new file.
/// </summary>
/// <remarks>
///     Exactly one operation is given per invocation, so the page numbers always refer to the pages of the input
///     file: <c>--select</c> keeps the listed pages in the listed order (pages may repeat), <c>--delete</c> removes
///     the listed pages, and <c>--rotate</c> turns the listed pages clockwise by an angle added to the rotation
///     they have. To combine operations, run the command again on its output. The output must differ from the input.
///     The document-level features of the pages (bookmarks, form fields, and tag structure) follow the pages: removing a
///     page removes what belongs to it, and selecting imports it again; <c>--no-outlines</c>, <c>--no-forms</c>, and
///     <c>--no-structure</c> leave a kind of feature out of a selection.
/// </remarks>
internal static class PagesCommand
{
    /// <summary>
    ///     The name of the command as the user types it.
    /// </summary>
    public const string Name = "pages";

    /// <summary>
    ///     The options of the command that take a value.
    /// </summary>
    private static readonly string[] ValueOptions = ["--output|-o", "--select", "--delete", "--rotate", "--password"];

    /// <summary>
    ///     The options that name the operation to apply; exactly one is required.
    /// </summary>
    private static readonly string[] OperationOptions = ["--select", "--delete", "--rotate"];

    /// <summary>
    ///     Runs the command.
    /// </summary>
    /// <param name="context">The context for output.</param>
    /// <param name="args">The arguments that follow the command name.</param>
    /// <exception cref="ArgumentException">Thrown when the arguments, a page range, or a rotation are invalid.</exception>
    /// <exception cref="InvalidDataException">Thrown when the input cannot be read or the output cannot be written.</exception>
    public static void Run(Context context, IReadOnlyList<string> args)
    {
        ArgumentNullException.ThrowIfNull(context);
        var reader = ArgumentReader.Parse(Name, args, ValueOptions, PdfFile.ImportFlags);
        var path = reader.RequireSingleInput(Name);

        var operations = OperationOptions.Where(name => reader.GetValue(name) != null).ToList();
        if (operations.Count != 1)
        {
            throw new ArgumentException("Command 'pages' requires exactly one of --select, --delete, or --rotate");
        }

        var output = PdfFile.RequireOutput(context.Files, reader.GetValue("--output"), [path]);
        var password = reader.GetValue("--password");
        var spec = reader.GetValue(operations[0])!;

        using var document = PdfFile.Open(context.Files, path, password);
        switch (operations[0])
        {
            case "--select":
                Select(context.Files, document, path, password, PageRangeParser.Parse(spec, document.PageCount), PdfFile.ReadImportOptions(reader, copyDocumentInfo: false));
                break;
            case "--delete":
                Delete(document, PageRangeParser.Parse(spec, document.PageCount));
                break;
            default:
                Rotate(document, PageRangeParser.ParseRotations(spec, document.PageCount));
                break;
        }

        PdfFile.Save(context.Files, document, output);
        context.WriteLine($"Wrote {output}: {document.PageCount} pages");
    }

    /// <summary>
    ///     Keeps the listed pages, in the listed order.
    /// </summary>
    /// <param name="files">The file scope that reads the document.</param>
    /// <param name="document">The document to change.</param>
    /// <param name="path">The path of the document, which is opened a second time as the source of the copies.</param>
    /// <param name="password">The password, or <see langword="null"/>.</param>
    /// <param name="indexes">The zero-based indexes of the pages to keep.</param>
    /// <param name="options">The features to import with the pages.</param>
    private static void Select(Scope files, PdfDocument document, string path, string? password, IReadOnlyList<int> indexes, PdfImportOptions options)
    {
        // A document cannot import from itself, so the pages come from a second copy. The original pages are removed
        // first (taking their bookmarks, form fields, and structure content with them), so that the imported
        // features meet an empty outline, form, and structure tree and no field is renamed; the document information
        // and the catalog of the input stay
        using var source = PdfFile.Open(files, path, password);
        for (var index = document.PageCount - 1; index >= 0; index--)
        {
            document.RemovePage(index);
        }

        document.ImportPages(source, indexes, options);
    }

    /// <summary>
    ///     Removes the listed pages.
    /// </summary>
    /// <param name="document">The document to change.</param>
    /// <param name="indexes">The zero-based indexes of the pages to remove; duplicates are ignored.</param>
    /// <exception cref="ArgumentException">Thrown when the list names every page, which would leave no pages.</exception>
    private static void Delete(PdfDocument document, IReadOnlyList<int> indexes)
    {
        var distinct = indexes.Distinct().OrderDescending().ToList();
        if (distinct.Count >= document.PageCount)
        {
            throw new ArgumentException("The pages to delete are every page of the document; at least one page must remain");
        }

        // Remove from the end so the remaining indexes stay valid
        foreach (var index in distinct)
        {
            document.RemovePage(index);
        }
    }

    /// <summary>
    ///     Rotates the listed pages clockwise, adding the angle to the rotation each page has.
    /// </summary>
    /// <param name="document">The document to change.</param>
    /// <param name="rotations">The zero-based page indexes with their angles.</param>
    private static void Rotate(PdfDocument document, IReadOnlyList<(int PageIndex, int Degrees)> rotations)
    {
        foreach (var (pageIndex, degrees) in rotations)
        {
            var page = document.Pages[pageIndex];
            page.Rotation = (page.Rotation + degrees) % 360;
        }
    }
}
