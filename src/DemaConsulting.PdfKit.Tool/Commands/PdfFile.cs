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
using System.Text;
using DemaConsulting.PdfKit.Objects;
using DemaConsulting.PdfKit.Tool.Utilities;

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
        ["Title", "Author", "Subject", "Keywords", "Creator", "Producer", "CreationDate", "ModDate"];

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
    /// <param name="path">The path of the file.</param>
    /// <returns>The bytes of the file.</returns>
    /// <exception cref="ArgumentException">Thrown when <paramref name="path"/> is null, empty, or blank.</exception>
    /// <exception cref="FileNotFoundException">Thrown when the file does not exist.</exception>
    public static byte[] ReadAllBytes(string path)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(path);
        if (!File.Exists(path))
        {
            throw new FileNotFoundException($"File not found: '{path}'", path);
        }

        return File.ReadAllBytes(path);
    }

    /// <summary>
    ///     Opens a PDF file.
    /// </summary>
    /// <param name="path">The path of the file.</param>
    /// <param name="password">The password of an encrypted file, or <see langword="null"/>.</param>
    /// <returns>The opened document; the caller disposes it.</returns>
    /// <exception cref="FileNotFoundException">Thrown when the file does not exist.</exception>
    /// <exception cref="InvalidDataException">
    ///     Thrown when the file is not a readable PDF document or the password is missing or wrong.
    /// </exception>
    public static PdfDocument Open(string path, string? password) =>
        Open(ReadAllBytes(path), path, password);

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
    /// <param name="output">The output path, or <see langword="null"/> when the option was not given.</param>
    /// <param name="inputs">The input paths.</param>
    /// <returns>The output path.</returns>
    /// <exception cref="ArgumentException">
    ///     Thrown when the output path is missing, or names the same file as an input; the tool never overwrites an
    ///     input file.
    /// </exception>
    public static string RequireOutput(string? output, IEnumerable<string> inputs)
    {
        ArgumentNullException.ThrowIfNull(inputs);
        if (string.IsNullOrWhiteSpace(output))
        {
            throw new ArgumentException("An output file is required (-o|--output)");
        }

        var comparison = OperatingSystem.IsWindows() || OperatingSystem.IsMacOS()
            ? StringComparison.OrdinalIgnoreCase
            : StringComparison.Ordinal;
        var fullOutput = Path.GetFullPath(output);
        var resolvedOutput = ResolveLinks(fullOutput);
        if (inputs.Any(input =>
            {
                var fullInput = Path.GetFullPath(input);
                return string.Equals(fullInput, fullOutput, comparison) ||
                       string.Equals(ResolveLinks(fullInput), resolvedOutput, comparison);
            }))
        {
            throw new ArgumentException($"The output file '{output}' is the input file; choose a different output file");
        }

        return output;
    }

    /// <summary>
    ///     Resolves a symbolic link in the file name or in the folder of a path, so that two spellings of one file
    ///     compare equal.
    /// </summary>
    /// <param name="fullPath">A full path.</param>
    /// <returns>The full path with the file link and the folder link followed; the path itself when there is none.</returns>
    private static string ResolveLinks(string fullPath)
    {
        try
        {
            var folder = Path.GetDirectoryName(fullPath);
            var name = Path.GetFileName(fullPath);
            if (folder != null && Directory.Exists(folder))
            {
                folder = new DirectoryInfo(folder).ResolveLinkTarget(true)?.FullName ?? folder;
            }

            var resolved = folder == null ? fullPath : Path.Join(folder, name);
            return new FileInfo(resolved).ResolveLinkTarget(true)?.FullName ?? resolved;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or NotSupportedException)
        {
            // A path that cannot be resolved is compared as written
            return fullPath;
        }
    }

    /// <summary>
    ///     Saves a document to a file, creating the folder of the file when it does not exist.
    /// </summary>
    /// <param name="document">The document to save.</param>
    /// <param name="output">The output path; an existing file is replaced.</param>
    /// <param name="options">The save options, or <see langword="null"/> for the defaults.</param>
    /// <remarks>
    ///     The file is written to a temporary file in the folder of the output and then moved over it (see
    ///     <see cref="WriteFile"/>), so a failure leaves no partial output.
    /// </remarks>
    /// <exception cref="ArgumentNullException">Thrown when <paramref name="document"/> is null.</exception>
    /// <exception cref="InvalidDataException">Thrown when the document cannot be written as a PDF file.</exception>
    public static void Save(PdfDocument document, string output, PdfSaveOptions? options = null)
    {
        ArgumentNullException.ThrowIfNull(document);
        try
        {
            WriteFile(output, temporary => document.Save(temporary, options));
        }
        catch (PdfException ex)
        {
            throw new InvalidDataException($"Cannot write '{output}': {ex.Message}", ex);
        }
    }

    /// <summary>
    ///     Writes text to a file as UTF-8 without a byte order mark, with the safeguards of <see cref="WriteFile"/>.
    /// </summary>
    /// <param name="output">The output path; an existing file is replaced.</param>
    /// <param name="text">The text.</param>
    public static void WriteText(string output, string text) =>
        WriteFile(output, temporary => File.WriteAllText(temporary, text, new UTF8Encoding(false)));

    /// <summary>
    ///     Writes an output file through a temporary file in its folder and then replaces the destination.
    /// </summary>
    /// <param name="output">The output path; the folder is created when it does not exist.</param>
    /// <param name="write">Writes the content to the temporary path it is given.</param>
    /// <remarks>
    ///     The destination is replaced by a move, never opened for writing, so an output that is a symbolic or hard
    ///     link to another file (such as an input) never truncates that file, and a failure leaves no partial output.
    ///     The temporary file is deleted when anything fails.
    /// </remarks>
    /// <exception cref="ArgumentNullException">Thrown when <paramref name="write"/> is null.</exception>
    public static void WriteFile(string output, Action<string> write)
    {
        ArgumentNullException.ThrowIfNull(write);
        PathHelpers.CreateParentDirectory(output);
        var fullOutput = Path.GetFullPath(output);
        var temporary = Path.Join(
            Path.GetDirectoryName(fullOutput),
            $".{Path.GetFileName(fullOutput)}.{Guid.NewGuid():N}.tmp");
        try
        {
            write(temporary);
            File.Move(temporary, fullOutput, overwrite: true);
        }
        catch
        {
            // Never leave the temporary file behind; the failure itself is reported by the caller
            File.Delete(temporary);
            throw;
        }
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
                _ => info.ModificationDate is { } modified ? FormatDate(modified) : null
            };
            if (value != null)
            {
                lines.Add($"{key}: {value}");
            }
        }

        // The other entries that hold text, such as custom keys
        foreach (var key in info.Dictionary.Keys.Where(key =>
                     !StandardInfoKeys.Contains(key.Value) && info.Dictionary.Get(key) is PdfString))
        {
            lines.Add($"{key.Value}: {((PdfString)info.Dictionary.Get(key)!).ToText()}");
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
