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

using System.Globalization;
using DemaConsulting.FileScope;
using DemaConsulting.PdfKit.Tool.Cli;

namespace DemaConsulting.PdfKit.Tool.Commands;

/// <summary>
///     Opens, saves, and describes PDF files for the commands, turning library failures into clear messages.
/// </summary>
/// <remarks>
///     The unit is the one place where the commands touch a PDF file, so the messages for a missing file, a wrong
///     password, and a malformed file are the same for every command, and every output file is checked and
///     prepared the same way. It holds no state.
/// </remarks>
internal static class PdfFile
{
    /// <summary>
    ///     The entries of the document information dictionary that <see cref="DescribeInfo"/> lists first, in order.
    /// </summary>
    private static readonly string[] StandardInfoKeys =
        ["Title", "Author", "Subject", "Keywords", "Creator", "Producer", "CreationDate", "ModDate", "Trapped"];

    /// <summary>
    ///     The flags of the commands that import pages, each of which leaves one kind of document-level feature out.
    /// </summary>
    public static readonly string[] ImportFlags = ["--no-outlines", "--no-forms", "--no-structure"];

    /// <summary>
    ///     Reads the import options a command's flags select: outlines, form fields, and structure are imported unless
    ///     the matching flag is given.
    /// </summary>
    /// <param name="reader">The parsed arguments of the command.</param>
    /// <param name="copyDocumentInfo">Whether the target takes the document information of the first source.</param>
    /// <returns>The options.</returns>
    public static PdfImportOptions ReadImportOptions(ArgumentReader reader, bool copyDocumentInfo) => new()
    {
        ImportOutlines = !reader.HasFlag("--no-outlines"),
        ImportFormFields = !reader.HasFlag("--no-forms"),
        ImportStructure = !reader.HasFlag("--no-structure"),
        CopyDocumentInfo = copyDocumentInfo,
    };

    /// <summary>
    ///     Reads the bytes of an input file.
    /// </summary>
    /// <param name="files">The file scope that resolves <paramref name="path"/> and reads the file.</param>
    /// <param name="path">The path of the file, as the user wrote it.</param>
    /// <returns>The bytes of the file.</returns>
    /// <exception cref="ArgumentNullException">Thrown when <paramref name="files"/> is null.</exception>
    /// <exception cref="ArgumentException">Thrown when <paramref name="path"/> is null, empty, or blank.</exception>
    /// <exception cref="FileNotFoundException">Thrown when the file does not exist.</exception>
    public static byte[] ReadAllBytes(Scope files, string path)
    {
        ArgumentNullException.ThrowIfNull(files);
        ArgumentException.ThrowIfNullOrWhiteSpace(path);
        try
        {
            return files.ReadAllBytes(path);
        }
        catch (FileNotFoundException ex)
        {
            // Keep the message the commands have always printed for a missing input
            throw new FileNotFoundException($"File not found: '{path}'", path, ex);
        }
    }

    /// <summary>
    ///     Reads the text of an input file as UTF-8.
    /// </summary>
    /// <param name="files">The file scope that resolves <paramref name="path"/> and reads the file.</param>
    /// <param name="path">The path of the file, as the user wrote it.</param>
    /// <returns>The text of the file.</returns>
    /// <exception cref="ArgumentNullException">Thrown when <paramref name="files"/> is null.</exception>
    /// <exception cref="ArgumentException">Thrown when <paramref name="path"/> is null, empty, or blank.</exception>
    /// <exception cref="FileNotFoundException">Thrown when the file does not exist.</exception>
    public static string ReadAllText(Scope files, string path)
    {
        ArgumentNullException.ThrowIfNull(files);
        ArgumentException.ThrowIfNullOrWhiteSpace(path);
        try
        {
            return files.ReadAllText(path);
        }
        catch (FileNotFoundException ex)
        {
            throw new FileNotFoundException($"File not found: '{path}'", path, ex);
        }
    }

    /// <summary>
    ///     Decides whether a path names an existing regular file, without ever throwing for a path the scope refuses.
    /// </summary>
    /// <param name="files">The file scope that resolves <paramref name="path"/>.</param>
    /// <param name="path">The path, as the user wrote it.</param>
    /// <returns>
    ///     <see langword="true"/> when the path names a file (a link to a file counts); <see langword="false"/> when it
    ///     does not exist, names a folder or another kind of entry, or is refused.
    /// </returns>
    /// <exception cref="ArgumentNullException">Thrown when <paramref name="files"/> or <paramref name="path"/> is null.</exception>
    public static bool IsFile(Scope files, string path)
    {
        ArgumentNullException.ThrowIfNull(files);
        ArgumentNullException.ThrowIfNull(path);
        return files.TryFileExists(path, out var exists, out _) && exists;
    }

    /// <summary>
    ///     Opens a PDF file.
    /// </summary>
    /// <param name="files">The file scope that resolves <paramref name="path"/> and reads the file.</param>
    /// <param name="path">The path of the file.</param>
    /// <param name="password">The password of an encrypted file, or <see langword="null"/>.</param>
    /// <returns>The opened document; the caller disposes it.</returns>
    /// <exception cref="FileNotFoundException">Thrown when the file does not exist.</exception>
    /// <exception cref="InvalidDataException">
    ///     Thrown when the file is not a readable PDF document or the password is missing or wrong.
    /// </exception>
    public static PdfDocument Open(Scope files, string path, string? password) =>
        Open(ReadAllBytes(files, path), path, password);

    /// <summary>
    ///     Opens a PDF document from bytes that were read from a file.
    /// </summary>
    /// <param name="data">The bytes of the file.</param>
    /// <param name="path">The path of the file, for error messages.</param>
    /// <param name="password">The password of an encrypted file, or <see langword="null"/>.</param>
    /// <returns>The opened document; the caller disposes it.</returns>
    /// <exception cref="InvalidDataException">
    ///     Thrown when the data is not a readable PDF document or the password is missing or wrong.
    /// </exception>
    public static PdfDocument Open(byte[] data, string path, string? password)
    {
        try
        {
            return PdfDocument.Open(data, password);
        }
        catch (PdfException ex)
        {
            throw ReadFailure(ex, path);
        }
    }

    /// <summary>
    ///     Turns a library exception raised while reading a file into the error the tool reports.
    /// </summary>
    /// <param name="exception">The exception of the library.</param>
    /// <param name="path">The path of the file that was being read.</param>
    /// <returns>An exception whose message names the file and the problem.</returns>
    /// <exception cref="ArgumentNullException">Thrown when <paramref name="exception"/> is null.</exception>
    public static InvalidDataException ReadFailure(PdfException exception, string path)
    {
        ArgumentNullException.ThrowIfNull(exception);
        return exception is PdfPasswordException
            ? new InvalidDataException(
                $"Cannot open '{path}': the document is encrypted and the password is missing or wrong (use --password)",
                exception)
            : new InvalidDataException($"Cannot read '{path}': {exception.Message}", exception);
    }

    /// <summary>
    ///     Requires an output path that is present and differs from every input path.
    /// </summary>
    /// <param name="files">The file scope that resolves the paths.</param>
    /// <param name="output">The output path, or <see langword="null"/> when the option was not given.</param>
    /// <param name="inputs">The input paths.</param>
    /// <returns>The output path.</returns>
    /// <remarks>
    ///     Two paths name the same file when their real paths are equal under the comparison of
    ///     <see cref="PathIdentity"/> (<see cref="Scope.TryGetRealPath"/> resolves links, junctions, and the on-disk
    ///     spelling, also for an output that does not exist yet), or when both exist and have the same file identity
    ///     (<see cref="Scope.TryIsSameFile"/>), which also recognizes two hard links of one file.
    /// </remarks>
    /// <exception cref="ArgumentNullException">Thrown when <paramref name="files"/> or <paramref name="inputs"/> is null.</exception>
    /// <exception cref="ArgumentException">
    ///     Thrown when the output path is missing, or names the same file as an input; the tool never overwrites an
    ///     input file.
    /// </exception>
    public static string RequireOutput(Scope files, string? output, IEnumerable<string> inputs)
    {
        ArgumentNullException.ThrowIfNull(files);
        ArgumentNullException.ThrowIfNull(inputs);
        if (string.IsNullOrWhiteSpace(output))
        {
            throw new ArgumentException("An output file is required (-o|--output)");
        }

        if (inputs.Any(input => NamesSameFile(files, input, output)))
        {
            throw new ArgumentException($"The output file '{output}' is the input file; choose a different output file");
        }

        return output;
    }

    /// <summary>
    ///     Decides whether two paths name the same file.
    /// </summary>
    /// <param name="files">The file scope that resolves the paths.</param>
    /// <param name="first">The first path as the user wrote it.</param>
    /// <param name="second">The second path as the user wrote it.</param>
    /// <returns><see langword="true"/> when both paths name one file.</returns>
    /// <remarks>
    ///     The rule of <see cref="RequireOutput"/>: the real paths are equal under <see cref="PathIdentity"/>, or both
    ///     files exist and have the same identity (a hard link). Neither file has to exist.
    /// </remarks>
    /// <exception cref="ArgumentNullException">Thrown when an argument is null.</exception>
    /// <exception cref="ArgumentException">Thrown when a path is malformed and the scope cannot resolve it.</exception>
    public static bool NamesSameFile(Scope files, string first, string second)
    {
        ArgumentNullException.ThrowIfNull(files);
        ArgumentNullException.ThrowIfNull(first);
        ArgumentNullException.ThrowIfNull(second);
        return PathIdentity.Comparer.Equals(RealPath(files, first), RealPath(files, second)) ||
               (files.TryIsSameFile(first, second, out var same, out _) && same);
    }

    /// <summary>
    ///     Finds the real path of a path, so that two spellings of one file compare equal.
    /// </summary>
    /// <param name="files">The file scope that resolves the path.</param>
    /// <param name="path">The path as the user wrote it.</param>
    /// <returns>The real path, or the lexically resolved path when FileScope cannot determine a real path.</returns>
    private static string RealPath(Scope files, string path) =>
        files.TryGetRealPath(path, out var real, out _) ? real : files.Resolve(path);

    /// <summary>
    ///     Saves a document to a file, creating the folder of the file when it does not exist.
    /// </summary>
    /// <param name="files">The file scope that resolves <paramref name="output"/> and writes the file.</param>
    /// <param name="document">The document to save.</param>
    /// <param name="output">The output path; an existing file is replaced.</param>
    /// <param name="options">The save options, or <see langword="null"/> for the defaults.</param>
    /// <remarks>
    ///     The document is streamed into a temporary file next to the output, which then replaces the output in one
    ///     step (see <see cref="Scope.Write(string, Action{Stream})"/>), so no PDF is held in memory twice, a failure leaves no
    ///     partial output, and an output that is a symbolic or hard link to another file (such as an input) never
    ///     truncates that file.
    /// </remarks>
    /// <exception cref="ArgumentNullException">Thrown when <paramref name="files"/> or <paramref name="document"/> is null.</exception>
    /// <exception cref="InvalidDataException">Thrown when the document cannot be written as a PDF file.</exception>
    public static void Save(Scope files, PdfDocument document, string output, PdfSaveOptions? options = null)
    {
        ArgumentNullException.ThrowIfNull(files);
        ArgumentNullException.ThrowIfNull(document);
        try
        {
            files.Write(output, stream => document.Save(stream, options));
        }
        catch (PdfException ex)
        {
            throw new InvalidDataException($"Cannot write '{output}': {ex.Message}", ex);
        }
    }

    /// <summary>
    ///     Writes text to a file as UTF-8 without a byte order mark, with the safeguards of <see cref="Save"/>.
    /// </summary>
    /// <param name="files">The file scope that resolves <paramref name="output"/> and writes the file.</param>
    /// <param name="output">The output path; an existing file is replaced.</param>
    /// <param name="text">The text.</param>
    /// <exception cref="ArgumentNullException">Thrown when <paramref name="files"/> is null.</exception>
    public static void WriteText(Scope files, string output, string text)
    {
        ArgumentNullException.ThrowIfNull(files);
        files.WriteAllText(output, text);
    }

    /// <summary>
    ///     Describes the entries of a document information dictionary as <c>Key: value</c> lines.
    /// </summary>
    /// <param name="info">The document information.</param>
    /// <returns>
    ///     The standard entries that are present, in a fixed order, then the other text entries in file order; a line
    ///     <c>(no document information)</c> when there are none.
    /// </returns>
    /// <exception cref="ArgumentNullException">Thrown when <paramref name="info"/> is null.</exception>
    public static IReadOnlyList<string> DescribeInfo(PdfDocumentInfo info)
    {
        ArgumentNullException.ThrowIfNull(info);

        var lines = new List<string>();
        foreach (var key in StandardInfoKeys)
        {
            var value = key switch
            {
                "Title" => info.Title,
                "Author" => info.Author,
                "Subject" => info.Subject,
                "Keywords" => info.Keywords,
                "Creator" => info.Creator,
                "Producer" => info.Producer,
                "CreationDate" => info.CreationDate is { } created ? FormatDate(created) : null,
                "ModDate" => info.ModificationDate is { } modified ? FormatDate(modified) : null,
                _ => info.Trapped?.ToString()
            };
            if (value != null)
            {
                lines.Add($"{key}: {value}");
            }
        }

        // The other entries that hold text, such as custom keys
        foreach (var (key, text) in info.GetCustomEntries())
        {
            lines.Add($"{key}: {text}");
        }

        if (lines.Count == 0)
        {
            lines.Add("(no document information)");
        }

        return lines;
    }

    /// <summary>
    ///     Formats a date and time as ISO 8601 with the offset, as <c>2026-12-10T10:46:49+00:00</c>.
    /// </summary>
    /// <param name="value">The date and time.</param>
    /// <returns>The ISO 8601 text.</returns>
    public static string FormatDate(DateTimeOffset value) =>
        string.Create(CultureInfo.InvariantCulture, $"{value:yyyy-MM-dd'T'HH:mm:ss}{value:zzz}");
}
