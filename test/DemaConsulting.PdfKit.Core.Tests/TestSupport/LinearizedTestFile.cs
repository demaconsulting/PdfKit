using System.Globalization;
using System.Text;

namespace DemaConsulting.PdfKit.Core.Tests.TestSupport;

/// <summary>
///     Builds a real linearized PDF file, in the layout of ISO 32000-2 Annex F, for the tests of the linearization
///     inspection.
/// </summary>
/// <remarks>
///     <para>
///         The file is laid out as the specification and real producers lay it out: the header, the linearization
///         parameter dictionary (the first indirect object, with fixed-width <c>/L</c>, <c>/H</c>, <c>/E</c>, and
///         <c>/T</c> values so that the file can be written twice with the same layout), the first-page cross-reference
///         section with a trailer that has <c>/Root</c> and a <c>/Prev</c> link and ends with <c>startxref 0</c>, the
///         objects of the first page (catalog, first page, encryption dictionary, hint stream), the remaining objects
///         (the page tree root and the other pages), and the main cross-reference section at the end, whose
///         <c>startxref</c> points at the first-page section. The cross-reference sections are classic tables, or
///         cross-reference streams when <see cref="UseXrefStreams"/> is set. The file is written independently of
///         PdfKit's own writer, in PDF syntax, so that the tests read what another producer would write. The file
///         is written twice: once to learn the offsets, and once with them and with the real file length in
///         <c>/L</c>. Every option that makes the file differ from a valid linearized file is explicit.
///     </para>
///     <para>
///         The objects hold no strings and no streams but the hint stream, so an encrypted file needs no encrypted
///         object but the encryption dictionary. Thread-safe: an instance has no state besides its options.
///     </para>
/// </remarks>
internal sealed class LinearizedTestFile
{
    /// <summary>
    ///     The header, with the binary comment that real producers write.
    /// </summary>
    private const string Header = "%PDF-1.7\n%\u00E2\u00E3\u00CF\u00D3\n";

    /// <summary>
    ///     Gets the number of pages of the document, at least 1; the first one is the first page of the file.
    /// </summary>
    public int PageCount { get; init; } = 3;

    /// <summary>
    ///     Gets the text of the <c>/Linearized</c> value.
    /// </summary>
    public string Version { get; init; } = "1.0";

    /// <summary>
    ///     Gets the amount added to the file length written as <c>/L</c>, so that the length no longer matches.
    /// </summary>
    public int LengthDelta { get; init; }

    /// <summary>
    ///     Gets a value indicating whether the file has a hint stream and an <c>/H</c> entry.
    /// </summary>
    public bool HasHintStream { get; init; } = true;

    /// <summary>
    ///     Gets the <c>/P</c> value, or null to leave the entry out.
    /// </summary>
    public int? FirstPageIndex { get; init; }

    /// <summary>
    ///     Gets the keys of the parameter dictionary to leave out: <c>L</c>, <c>O</c>, or <c>N</c>.
    /// </summary>
    public IReadOnlyCollection<string> Omit { get; init; } = [];

    /// <summary>
    ///     Gets comment lines written after the header line, each ending with a line feed.
    /// </summary>
    public string CommentLines { get; init; } = string.Empty;

    /// <summary>
    ///     Gets text written before the header, which shifts every position; not part of the PDF.
    /// </summary>
    public string LeadingBytes { get; init; } = string.Empty;

    /// <summary>
    ///     Gets a value indicating whether the file is encrypted (RC4, 128 bit, empty user password).
    /// </summary>
    public bool Encrypted { get; init; }

    /// <summary>
    ///     Gets a value indicating whether the cross-reference sections are cross-reference streams.
    /// </summary>
    public bool UseXrefStreams { get; init; }

    /// <summary>
    ///     Writes the file.
    /// </summary>
    /// <returns>The bytes of the document.</returns>
    public byte[] ToBytes()
    {
        // The first pass learns the offsets; the second writes them, with the length of the first as the file length
        var first = Assemble(Layout.Empty, 0);
        var length = LeadingBytes.Length + first.Text.Length;
        var second = Assemble(first.Layout, length + LengthDelta);
        return Encoding.Latin1.GetBytes(LeadingBytes + second.Text);
    }

    /// <summary>
    ///     Writes the file and opens it.
    /// </summary>
    /// <returns>The opened document; the caller disposes it.</returns>
    public PdfDocument Open() => PdfDocument.Open(ToBytes());

    /// <summary>
    ///     Writes the whole file text using the positions of an earlier pass.
    /// </summary>
    /// <param name="previous">The layout the earlier pass found.</param>
    /// <param name="recordedLength">The file length to write as <c>/L</c>.</param>
    /// <returns>The text, one character per byte, and the layout of this pass.</returns>
    private (string Text, Layout Layout) Assemble(Layout previous, long recordedLength)
    {
        // Number the objects: the main section first, then the first-page section, as real producers do
        var next = 1;
        var pagesRoot = next++;
        var otherPages = Enumerable.Range(0, PageCount - 1).Select(_ => next++).ToArray();
        var mainStream = UseXrefStreams ? next++ : 0;
        var mainCount = next;
        var linearization = next++;
        var catalog = next++;
        var firstPage = next++;
        var encryptor = Encrypted ? PdfTestEncryptor.CreateRc4(3, 128, string.Empty, "owner") : null;
        var encrypt = Encrypted ? next++ : 0;
        var hint = HasHintStream ? next++ : 0;
        var firstStream = UseXrefStreams ? next++ : 0;
        var size = next;
        var firstCount = size - linearization;
        var text = new StringBuilder(Header).Append(CommentLines);
        var offsets = new Dictionary<int, long>();

        // The linearization parameter dictionary is the first object
        offsets[linearization] = text.Length;
        var parameters = new StringBuilder($"/Linearized {Version}");
        AppendIf(parameters, "L", $" /L {recordedLength.ToString("D10", CultureInfo.InvariantCulture)}");
        if (HasHintStream)
        {
            parameters.Append($" /H [{previous.HintOffset:D10} {previous.HintLength:D10}]");
        }

        AppendIf(parameters, "O", $" /O {firstPage.ToString(CultureInfo.InvariantCulture)}");
        parameters.Append($" /E {previous.EndOfFirst:D10}");
        AppendIf(parameters, "N", $" /N {PageCount.ToString(CultureInfo.InvariantCulture)}");
        parameters.Append($" /T {previous.MainTable:D10}");
        if (FirstPageIndex is { } index)
        {
            parameters.Append($" /P {index.ToString(CultureInfo.InvariantCulture)}");
        }

        text.Append($"{linearization} 0 obj\n<< {parameters} >>\nendobj\n");

        // The first-page cross-reference section: a trailer with /Root and /Prev, ending with startxref 0
        var firstXref = text.Length;
        var extras = encryptor is null ? string.Empty : $" /Encrypt {encrypt} 0 R {PdfTestEncryptor.TrailerId}";
        var firstTrailer = $"/Size {size} /Root {catalog} 0 R /Prev {previous.MainXref:D10}{extras}";
        if (UseXrefStreams)
        {
            offsets[firstStream] = firstXref;
            var data = string.Concat(Enumerable.Range(linearization, firstCount).Select(number => Row(number == firstStream ? firstXref : previous.Offset(number))));
            text.Append($"{firstStream} 0 obj\n<< /Type /XRef /W [1 4 2] /Index [{linearization} {firstCount}] {firstTrailer} /Length {data.Length} >>\nstream\n{data}\nendstream\nendobj\n");
            text.Append("startxref\n0\n%%EOF\n");
        }
        else
        {
            text.Append($"xref\n{linearization} {firstCount}\n");
            for (var number = linearization; number < size; number++)
            {
                text.Append(Entry(previous.Offset(number)));
            }

            text.Append($"trailer\n<< {firstTrailer} >>\nstartxref\n0\n%%EOF\n");
        }

        // The objects of the first page
        offsets[catalog] = text.Length;
        text.Append($"{catalog} 0 obj\n<< /Type /Catalog /Pages {pagesRoot} 0 R >>\nendobj\n");
        offsets[firstPage] = text.Length;
        text.Append($"{firstPage} 0 obj\n<< /Type /Page /Parent {pagesRoot} 0 R >>\nendobj\n");
        if (encryptor is not null)
        {
            offsets[encrypt] = text.Length;
            text.Append($"{encrypt} 0 obj\n{encryptor.EncryptDictionaryText}\nendobj\n");
        }

        long hintOffset = 0;
        long hintLength = 0;
        if (HasHintStream)
        {
            hintOffset = text.Length;
            offsets[hint] = hintOffset;
            text.Append($"{hint} 0 obj\n<< /Length 4 >>\nstream\nhint\nendstream\nendobj\n");
            hintLength = text.Length - hintOffset;
        }

        var endOfFirst = text.Length;

        // The remaining objects, then the main cross-reference section, whose startxref points at the first-page section
        var kids = string.Join(' ', new[] { firstPage }.Concat(otherPages).Select(number => $"{number} 0 R"));
        offsets[pagesRoot] = text.Length;
        text.Append($"{pagesRoot} 0 obj\n<< /Type /Pages /Kids [{kids}] /Count {PageCount.ToString(CultureInfo.InvariantCulture)} /MediaBox [0 0 612 792] >>\nendobj\n");
        foreach (var number in otherPages)
        {
            offsets[number] = text.Length;
            text.Append($"{number} 0 obj\n<< /Type /Page /Parent {pagesRoot} 0 R >>\nendobj\n");
        }

        var mainXref = text.Length;
        long mainTable;
        if (UseXrefStreams)
        {
            offsets[mainStream] = mainXref;
            mainTable = mainXref;
            var data = Row(0, free: true) + string.Concat(Enumerable.Range(1, mainCount - 1).Select(number => Row(number == mainStream ? mainXref : previous.Offset(number))));
            text.Append($"{mainStream} 0 obj\n<< /Type /XRef /Size {size} /W [1 4 2] /Index [0 {mainCount}] /Length {data.Length} >>\nstream\n{data}\nendstream\nendobj\n");
        }
        else
        {
            var table = $"xref\n0 {mainCount}\n";
            mainTable = mainXref + table.Length;
            text.Append(table).Append("0000000000 65535 f \n");
            for (var number = 1; number < mainCount; number++)
            {
                text.Append(Entry(previous.Offset(number)));
            }

            text.Append($"trailer\n<< /Size {size} >>\n");
        }

        text.Append($"startxref\n{firstXref}\n%%EOF\n");
        return (text.ToString(), new Layout(firstXref, mainXref, mainTable, endOfFirst, hintOffset, hintLength, offsets));
    }

    /// <summary>
    ///     Appends an entry of the parameter dictionary unless a test left its key out.
    /// </summary>
    /// <param name="parameters">The entries written so far.</param>
    /// <param name="key">The key.</param>
    /// <param name="entry">The entry text.</param>
    private void AppendIf(StringBuilder parameters, string key, string entry)
    {
        if (!Omit.Contains(key))
        {
            parameters.Append(entry);
        }
    }

    /// <summary>
    ///     Writes a classic cross-reference entry of 20 bytes for an object that is in use.
    /// </summary>
    /// <param name="offset">The offset of the object.</param>
    /// <returns>The entry.</returns>
    private static string Entry(long offset) => $"{offset:D10} 00000 n \n";

    /// <summary>
    ///     Writes a cross-reference stream row (field widths 1, 4, and 2) as characters of one byte each.
    /// </summary>
    /// <param name="offset">The offset of the object.</param>
    /// <param name="free">Whether the row is the free entry of object 0.</param>
    /// <returns>The row.</returns>
    private static string Row(long offset, bool free = false)
    {
        var generation = free ? "\u00FF\u00FF" : "\0\0";
        return $"{(free ? '\0' : '\u0001')}{(char)((offset >> 24) & 0xFF)}{(char)((offset >> 16) & 0xFF)}{(char)((offset >> 8) & 0xFF)}{(char)(offset & 0xFF)}{generation}";
    }

    /// <summary>
    ///     The positions one pass of the writer found.
    /// </summary>
    /// <param name="FirstXref">The offset of the first-page cross-reference section.</param>
    /// <param name="MainXref">The offset of the main cross-reference section.</param>
    /// <param name="MainTable">The offset of the first entry of the main section, written as <c>/T</c>.</param>
    /// <param name="EndOfFirst">The offset after the first-page objects, written as <c>/E</c>.</param>
    /// <param name="HintOffset">The offset of the hint stream object.</param>
    /// <param name="HintLength">The length of the hint stream object.</param>
    /// <param name="Offsets">The offset of each object by object number.</param>
    private sealed record Layout(
        long FirstXref,
        long MainXref,
        long MainTable,
        long EndOfFirst,
        long HintOffset,
        long HintLength,
        IReadOnlyDictionary<int, long> Offsets)
    {
        /// <summary>
        ///     Gets the layout of no pass at all, whose positions are all zero.
        /// </summary>
        public static Layout Empty { get; } = new(0, 0, 0, 0, 0, 0, new Dictionary<int, long>());

        /// <summary>
        ///     Gets the offset of an object, or 0 when the earlier pass did not place it.
        /// </summary>
        /// <param name="number">The object number.</param>
        /// <returns>The offset.</returns>
        public long Offset(int number) => Offsets.GetValueOrDefault(number);
    }
}
