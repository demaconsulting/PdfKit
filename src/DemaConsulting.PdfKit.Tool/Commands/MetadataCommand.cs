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
using DemaConsulting.PdfKit.Tool.Cli;

namespace DemaConsulting.PdfKit.Tool.Commands;

/// <summary>
///     The <c>metadata</c> command: shows or changes the document information and the XMP metadata of a PDF file.
/// </summary>
/// <remarks>
///     <para>
///         Without <c>--set</c>, <c>--remove</c>, or <c>--xmp</c> the command only prints the document information
///         and whether the file has XMP metadata, and <c>--xmp-out</c> writes that XMP to a file. With a
///         modification it requires <c>--output</c> and writes a new file. The entries <c>Title</c>, <c>Author</c>,
///         <c>Subject</c>, <c>Keywords</c>, <c>Creator</c>, <c>Producer</c>, <c>CreationDate</c>, <c>ModDate</c> (or
///         <c>ModificationDate</c>) and <c>Trapped</c> are matched without regard to case; any other key is a custom
///         text entry. The two dates are given in ISO 8601, such as <c>2026-12-10T10:46:49Z</c>; a date without an
///         offset is read as UTC. <c>Trapped</c> takes <c>True</c>, <c>False</c>, or <c>Unknown</c> in any case.
///     </para>
///     <para>
///         <c>--remove</c> entries are applied before <c>--set</c> entries, so a key that is in both ends with the
///         new value.
///     </para>
/// </remarks>
internal static class MetadataCommand
{
    /// <summary>
    ///     The name of the command as the user types it.
    /// </summary>
    public const string Name = "metadata";

    /// <summary>
    ///     The options of the command that take a value.
    /// </summary>
    private static readonly string[] ValueOptions =
        ["--output|-o", "--set", "--remove", "--xmp", "--xmp-out", "--password"];

    /// <summary>
    ///     The canonical name of the modification date entry of the document information.
    /// </summary>
    private const string ModDateKey = "ModDate";

    /// <summary>
    ///     The canonical name of the trapping entry of the document information.
    /// </summary>
    private const string TrappedKey = "Trapped";

    /// <summary>
    ///     The standard entries of the document information, in their canonical spelling.
    /// </summary>
    private static readonly string[] StandardKeys =
        ["Title", "Author", "Subject", "Keywords", "Creator", "Producer", "CreationDate", ModDateKey, TrappedKey];

    /// <summary>
    ///     The ISO 8601 formats a date is accepted in: a date, or a date and time to the minute, second, or fraction of
    ///     a second, each with no zone (read as UTC), <c>Z</c>, or an offset such as <c>+01:00</c>.
    /// </summary>
    private static readonly string[] DateFormats =
    [
        "yyyy-MM-dd",
        .. new[] { "yyyy-MM-dd'T'HH:mm", "yyyy-MM-dd'T'HH:mm:ss", "yyyy-MM-dd'T'HH:mm:ss.FFFFFFF" }
            .SelectMany(time => new[] { time, time + "'Z'", time + "zzz" })
    ];

    /// <summary>
    ///     Runs the command.
    /// </summary>
    /// <param name="context">The context for output.</param>
    /// <param name="args">The arguments that follow the command name.</param>
    /// <exception cref="ArgumentException">Thrown when the arguments, a key, or a date are invalid.</exception>
    /// <exception cref="InvalidDataException">Thrown when a file cannot be read or written as a PDF document.</exception>
    public static void Run(Context context, IReadOnlyList<string> args)
    {
        ArgumentNullException.ThrowIfNull(context);
        var reader = ArgumentReader.Parse(Name, args, ValueOptions, []);
        var path = reader.RequireSingleInput(Name);

        var sets = reader.GetValues("--set");
        var removes = reader.GetValues("--remove");
        var xmpFile = reader.GetValue("--xmp");
        var modifies = sets.Count > 0 || removes.Count > 0 || xmpFile != null;
        var outputOption = reader.GetValue("--output");
        if (!modifies && outputOption != null)
        {
            throw new ArgumentException("--output requires --set, --remove, or --xmp; without them the command only prints");
        }

        // Check the arguments before any file is read; the PDF output must differ from the PDF input and from the XMP
        // input file (which is read before the output is written), and the XMP output is held to the same rules
        var output = modifies
            ? PdfFile.RequireOutput(context.Files, outputOption, new[] { path, xmpFile }.OfType<string>())
            : null;
        var xmpOut = reader.GetValue("--xmp-out");
        if (xmpOut != null)
        {
            PdfFile.RequireOutput(context.Files, xmpOut, new[] { path, xmpFile, output }.OfType<string>());
        }

        var assignments = sets.Select(ParseAssignment).ToList();

        using var document = PdfFile.Open(context.Files, path, reader.GetValue("--password"));
        if (modifies)
        {
            foreach (var key in removes)
            {
                Remove(document.Info, key);
            }

            foreach (var (key, value) in assignments)
            {
                Set(document.Info, key, value);
            }

            if (xmpFile != null)
            {
                document.SetXmpMetadata(PdfFile.ReadAllText(context.Files, xmpFile));
            }
        }

        if (xmpOut != null)
        {
            WriteXmp(context, document, xmpOut);
        }

        if (output != null)
        {
            PdfFile.Save(context.Files, document, output);
            context.WriteLine($"Wrote {output}");
            return;
        }

        context.WriteLine("Document information:");
        foreach (var line in PdfFile.DescribeInfo(document.Info))
        {
            context.WriteLine($"  {line}");
        }

        context.WriteLine($"XMP metadata: {(document.GetXmpMetadata() != null ? "present" : "none")}");
    }

    /// <summary>
    ///     Splits a <c>Key=Value</c> argument at its first equals sign.
    /// </summary>
    /// <param name="text">The argument.</param>
    /// <returns>The key and the value.</returns>
    /// <exception cref="ArgumentException">Thrown when the argument has no key or no equals sign.</exception>
    internal static (string Key, string Value) ParseAssignment(string text)
    {
        var equals = text.IndexOf('=', StringComparison.Ordinal);
        if (equals < 1)
        {
            throw new ArgumentException($"Invalid --set value '{text}'; use Key=Value");
        }

        return (text[..equals], text[(equals + 1)..]);
    }

    /// <summary>
    ///     Writes the XMP metadata of the document to a file.
    /// </summary>
    /// <param name="context">The context for output.</param>
    /// <param name="document">The document.</param>
    /// <param name="file">The path of the XML file to write.</param>
    /// <exception cref="InvalidOperationException">Thrown when the document has no XMP metadata.</exception>
    private static void WriteXmp(Context context, PdfDocument document, string file)
    {
        var xmp = document.GetXmpMetadata() ??
                  throw new InvalidOperationException("The document has no XMP metadata to write");
        PdfFile.WriteText(context.Files, file, xmp);
        context.WriteLine($"Wrote XMP metadata to {file}");
    }

    /// <summary>
    ///     Sets one entry of the document information.
    /// </summary>
    /// <param name="info">The document information.</param>
    /// <param name="key">The entry name.</param>
    /// <param name="value">The new value; a date for the two date entries.</param>
    /// <exception cref="ArgumentException">Thrown when a date value is not ISO 8601.</exception>
    private static void Set(PdfDocumentInfo info, string key, string value)
    {
        switch (CanonicalKey(key))
        {
            case "Title": info.Title = value; break;
            case "Author": info.Author = value; break;
            case "Subject": info.Subject = value; break;
            case "Keywords": info.Keywords = value; break;
            case "Creator": info.Creator = value; break;
            case "Producer": info.Producer = value; break;
            case "CreationDate": info.CreationDate = ParseDate(key, value); break;
            case ModDateKey: info.ModificationDate = ParseDate(key, value); break;
            case TrappedKey: info.Trapped = ParseTrapped(key, value); break;
            default: info.SetCustomEntry(key, value); break;
        }
    }

    /// <summary>
    ///     Removes one entry of the document information.
    /// </summary>
    /// <param name="info">The document information.</param>
    /// <param name="key">The entry name.</param>
    private static void Remove(PdfDocumentInfo info, string key)
    {
        switch (CanonicalKey(key))
        {
            case "Title": info.Title = null; break;
            case "Author": info.Author = null; break;
            case "Subject": info.Subject = null; break;
            case "Keywords": info.Keywords = null; break;
            case "Creator": info.Creator = null; break;
            case "Producer": info.Producer = null; break;
            case "CreationDate": info.CreationDate = null; break;
            case ModDateKey: info.ModificationDate = null; break;
            case TrappedKey: info.Trapped = null; break;
            default: info.SetCustomEntry(key, null); break;
        }
    }

    /// <summary>
    ///     Maps a standard entry name, written in any case, to its canonical spelling.
    /// </summary>
    /// <param name="key">The entry name.</param>
    /// <returns>
    ///     The canonical name of a standard entry (<c>ModificationDate</c> maps to <c>ModDate</c>), or
    ///     <see langword="null"/> for a custom entry.
    /// </returns>
    private static string? CanonicalKey(string key) =>
        StandardKeys.FirstOrDefault(standard => string.Equals(standard, key, StringComparison.OrdinalIgnoreCase)) ??
        (string.Equals(key, "ModificationDate", StringComparison.OrdinalIgnoreCase) ? ModDateKey : null);

    /// <summary>
    ///     Parses a trapping state: <c>True</c>, <c>False</c>, or <c>Unknown</c> in any case.
    /// </summary>
    /// <param name="key">The entry name, for the error message.</param>
    /// <param name="value">The text.</param>
    /// <returns>The state.</returns>
    /// <exception cref="ArgumentException">Thrown when the text is not one of the three states.</exception>
    private static PdfTrapped ParseTrapped(string key, string value)
    {
        var match = Enum.GetValues<PdfTrapped>().Cast<PdfTrapped?>()
            .FirstOrDefault(state => string.Equals(state.ToString(), value, StringComparison.OrdinalIgnoreCase));
        return match ?? throw new ArgumentException($"Invalid value '{value}' for {key}; use True, False, or Unknown");
    }

    /// <summary>
    ///     Parses an ISO 8601 date and time; a value without an offset is read as UTC.
    /// </summary>
    /// <param name="key">The entry name, for the error message.</param>
    /// <param name="value">The text.</param>
    /// <returns>The date and time.</returns>
    /// <exception cref="ArgumentException">Thrown when the text is not a date and time.</exception>
    private static DateTimeOffset ParseDate(string key, string value)
    {
        if (!DateTimeOffset.TryParseExact(value, DateFormats, CultureInfo.InvariantCulture, DateTimeStyles.AssumeUniversal, out var date))
        {
            throw new ArgumentException(
                $"Invalid date '{value}' for {key}; use ISO 8601: yyyy-MM-dd or yyyy-MM-ddTHH:mm[:ss[.fraction]] " +
                "with an optional Z or +hh:mm zone, such as 2026-12-10T10:46:49Z");
        }

        return date;
    }
}
