using System.Buffers.Binary;
using System.Globalization;
using System.Text;

namespace DemaConsulting.PdfKit.Core.Tests.TestSupport;

/// <summary>
///     Options that control, and deliberately corrupt, one cross-reference section written by
///     <see cref="PdfTestFileBuilder"/>.
/// </summary>
/// <remarks>
///     The defaults produce a well-formed section; each property introduces one specific defect so that tests
///     can prove the reader tolerates it or reports it.
/// </remarks>
internal sealed record PdfTestXrefOptions
{
    /// <summary>
    ///     Gets the value written after <c>startxref</c> instead of the real section offset, or
    ///     <see langword="null"/> for the real offset.
    /// </summary>
    public long? StartXref { get; init; }

    /// <summary>
    ///     Gets the value written for <c>/Prev</c> instead of the previous section offset, or
    ///     <see langword="null"/> for the real offset.
    /// </summary>
    public long? Prev { get; init; }

    /// <summary>
    ///     Gets a value indicating whether the <c>startxref</c> keyword and <c>%%EOF</c> marker are omitted.
    /// </summary>
    public bool OmitStartXref { get; init; }

    /// <summary>
    ///     Gets a value indicating whether a classic table's first subsection is numbered from 1 although it
    ///     starts with the free-list head (a common writer bug).
    /// </summary>
    public bool SubsectionStartsAtOne { get; init; }

    /// <summary>
    ///     Gets the two-byte end-of-line written after each classic entry: <c>"\r\n"</c>, <c>" \n"</c>, or
    ///     <c>" \r"</c>.
    /// </summary>
    public string EntryEndOfLine { get; init; } = "\r\n";

    /// <summary>
    ///     Gets the offsets written for specific object numbers instead of their real offsets, or
    ///     <see langword="null"/>.
    /// </summary>
    public IReadOnlyDictionary<int, long>? OffsetOverrides { get; init; }

    /// <summary>
    ///     Gets a value indicating whether a cross-reference stream is written uncompressed.
    /// </summary>
    public bool Uncompressed { get; init; }

    /// <summary>
    ///     Gets a value indicating whether a cross-reference stream is compressed with <c>/BrotliDecode</c>
    ///     instead of <c>/FlateDecode</c>.
    /// </summary>
    public bool Brotli { get; init; }
    /// <summary>
    ///     Gets the text written for a cross-reference stream's <c>/Length</c> instead of the real length (for
    ///     example <c>9 0 R</c> or <c>1</c>), or <see langword="null"/> for the real length.
    /// </summary>
    public string? StreamLength { get; init; }
}

/// <summary>
///     Assembles synthetic PDF files byte by byte, computing every offset, for the parsing tests.
/// </summary>
/// <remarks>
///     <para>
///         Ported and generalized from the <c>Build*Pdf</c> helpers of the CanvasNet PDF tests (same owner, MIT).
///         Objects are appended in call order; each call to <see cref="ClassicXref"/>, <see cref="StreamXref"/>,
///         or <see cref="HybridXref"/> ends a revision with a cross-reference section that lists the objects
///         written since the previous section, followed by <c>startxref</c> and <c>%%EOF</c>. Later revisions
///         are incremental updates: their sections link to the previous one with <c>/Prev</c>.
///     </para>
///     <para>
///         The builder records the real offsets (<see cref="ObjectOffsets"/>, <see cref="CrossReferenceOffsets"/>,
///         <see cref="RevisionEndOffsets"/>) so tests can assert them, and <see cref="PdfTestXrefOptions"/>
///         introduces specific defects. Text is written as ISO 8859-1. The builder is independent of the
///         production parser and is not thread-safe.
///     </para>
/// </remarks>
internal sealed class PdfTestFileBuilder
{
    /// <summary>
    ///     The bytes written so far.
    /// </summary>
    private readonly MemoryStream _output = new();

    /// <summary>
    ///     The newest offset of each object number.
    /// </summary>
    private readonly Dictionary<int, long> _objectOffsets = [];

    /// <summary>
    ///     The direct objects written in the current revision: number, generation, and offset.
    /// </summary>
    private readonly List<(int Number, int Generation, long Offset)> _directObjects = [];

    /// <summary>
    ///     The compressed objects written in the current revision: number, object stream number, and index.
    /// </summary>
    private readonly List<(int Number, int StreamNumber, int Index)> _compressedObjects = [];

    /// <summary>
    ///     The offsets of the cross-reference sections written so far.
    /// </summary>
    private readonly List<long> _crossReferenceOffsets = [];

    /// <summary>
    ///     The offsets just past each revision's <c>%%EOF</c> line.
    /// </summary>
    private readonly List<long> _revisionEndOffsets = [];

    /// <summary>
    ///     The largest object number written so far.
    /// </summary>
    private int _maxNumber;

    /// <summary>
    ///     Initializes a new instance of the <see cref="PdfTestFileBuilder"/> class and writes the header.
    /// </summary>
    /// <param name="header">The header line(s); by default <c>%PDF-1.7</c> and a binary comment.</param>
    public PdfTestFileBuilder(string header = "%PDF-1.7\n%\u00E2\u00E3\u00CF\u00D3\n") => Raw(header);

    /// <summary>
    ///     Gets the newest offset of each object number written directly.
    /// </summary>
    public IReadOnlyDictionary<int, long> ObjectOffsets => _objectOffsets;

    /// <summary>
    ///     Gets the offsets of the cross-reference sections, oldest first.
    /// </summary>
    public IReadOnlyList<long> CrossReferenceOffsets => _crossReferenceOffsets;

    /// <summary>
    ///     Gets the offsets just past each revision's <c>%%EOF</c> line, oldest first.
    /// </summary>
    public IReadOnlyList<long> RevisionEndOffsets => _revisionEndOffsets;

    /// <summary>
    ///     Gets the number of bytes written so far.
    /// </summary>
    public long Position => _output.Length;

    /// <summary>
    ///     Encodes text as ISO 8859-1 bytes.
    /// </summary>
    /// <param name="text">The text.</param>
    /// <returns>The bytes.</returns>
    public static byte[] Latin1(string text) => Encoding.Latin1.GetBytes(text);

    /// <summary>
    ///     Appends raw text, for example junk or comments.
    /// </summary>
    /// <param name="text">The text, written as ISO 8859-1.</param>
    /// <returns>This builder.</returns>
    public PdfTestFileBuilder Raw(string text) => Raw(Latin1(text));

    /// <summary>
    ///     Appends raw bytes.
    /// </summary>
    /// <param name="bytes">The bytes.</param>
    /// <returns>This builder.</returns>
    public PdfTestFileBuilder Raw(byte[] bytes)
    {
        _output.Write(bytes);
        return this;
    }

    /// <summary>
    ///     Appends an indirect object <c>n g obj body endobj</c>.
    /// </summary>
    /// <param name="number">The object number.</param>
    /// <param name="body">The object body in PDF syntax.</param>
    /// <param name="generation">The generation number.</param>
    /// <returns>This builder.</returns>
    public PdfTestFileBuilder Object(int number, string body, int generation = 0)
    {
        BeginObject(number, generation);
        return Raw($"{number} {generation} obj\n{body}\nendobj\n");
    }

    /// <summary>
    ///     Appends a stream object.
    /// </summary>
    /// <param name="number">The object number.</param>
    /// <param name="dictionaryEntries">Extra dictionary entries in PDF syntax, without the brackets.</param>
    /// <param name="data">The stream data.</param>
    /// <param name="length">
    ///     The text written for <c>/Length</c>: <see langword="null"/> for the real length, an empty string to omit
    ///     the entry, or any other text such as <c>999</c> or <c>9 0 R</c>.
    /// </param>
    /// <param name="generation">The generation number.</param>
    /// <returns>This builder.</returns>
    public PdfTestFileBuilder Stream(int number, string dictionaryEntries, byte[] data, string? length = null, int generation = 0)
    {
        BeginObject(number, generation);
        var lengthEntry = length switch
        {
            null => $" /Length {data.Length}",
            "" => string.Empty,
            _ => $" /Length {length}",
        };
        Raw($"{number} {generation} obj\n<< {dictionaryEntries}{lengthEntry} >>\nstream\n");
        Raw(data);
        return Raw("\nendstream\nendobj\n");
    }

    /// <summary>
    ///     Appends a Flate-compressed object stream holding the given objects.
    /// </summary>
    /// <param name="number">The object number of the object stream.</param>
    /// <param name="objects">The compressed objects: object number and body.</param>
    /// <returns>This builder.</returns>
    public PdfTestFileBuilder ObjectStream(int number, params (int Number, string Body)[] objects) =>
        ObjectStream(number, string.Empty, objects);

    /// <summary>
    ///     Appends a Flate-compressed object stream holding the given objects, with extra dictionary entries.
    /// </summary>
    /// <param name="number">The object number of the object stream.</param>
    /// <param name="extraEntries">Extra dictionary entries such as <c>/Extends 9 0 R</c>.</param>
    /// <param name="objects">The compressed objects: object number and body.</param>
    /// <returns>This builder.</returns>
    public PdfTestFileBuilder ObjectStream(int number, string extraEntries, params (int Number, string Body)[] objects) =>
        WriteObjectStream(number, extraEntries, brotli: false, objects);

    /// <summary>
    ///     Appends a Flate-compressed object stream whose compressed data is then transformed (encrypted) by the caller.
    /// </summary>
    /// <param name="number">The object number of the object stream.</param>
    /// <param name="transform">Turns the compressed data into the bytes stored, for example by encrypting it.</param>
    /// <param name="objects">The compressed objects: object number and body.</param>
    /// <returns>This builder.</returns>
    public PdfTestFileBuilder ObjectStream(
        int number,
        Func<byte[], byte[]> transform,
        params (int Number, string Body)[] objects) =>
        WriteObjectStream(number, string.Empty, brotli: false, objects, transform);

    /// <summary>
    ///     Appends a Brotli-compressed object stream (<c>/Filter /BrotliDecode</c>) holding the given objects.
    /// </summary>
    /// <param name="number">The object number of the object stream.</param>
    /// <param name="objects">The compressed objects: object number and body.</param>
    /// <returns>This builder.</returns>
    public PdfTestFileBuilder BrotliObjectStream(int number, params (int Number, string Body)[] objects) =>
        WriteObjectStream(number, string.Empty, brotli: true, objects);

    /// <summary>
    ///     Appends an object stream holding the given objects, compressed with Flate or Brotli.
    /// </summary>
    /// <param name="number">The object number of the object stream.</param>
    /// <param name="extraEntries">Extra dictionary entries such as <c>/Extends 9 0 R</c>.</param>
    /// <param name="brotli">Whether to compress with Brotli instead of Flate.</param>
    /// <param name="objects">The compressed objects: object number and body.</param>
    /// <param name="transform">Turns the compressed data into the bytes stored; null stores it as it is.</param>
    /// <returns>This builder.</returns>
    private PdfTestFileBuilder WriteObjectStream(
        int number,
        string extraEntries,
        bool brotli,
        (int Number, string Body)[] objects,
        Func<byte[], byte[]>? transform = null)
    {
        // Lay out the bodies and the header of number and relative offset pairs
        var header = new StringBuilder();
        var bodies = new StringBuilder();
        for (var index = 0; index < objects.Length; index++)
        {
            header.Append(CultureInfo.InvariantCulture, $"{objects[index].Number} {bodies.Length} ");
            bodies.Append(objects[index].Body).Append('\n');
            _compressedObjects.Add((objects[index].Number, number, index));
            _maxNumber = Math.Max(_maxNumber, objects[index].Number);
        }

        var first = header.Length;
        var raw = Latin1(header.ToString() + bodies);
        var data = brotli ? TestEncoders.BrotliCompress(raw) : TestEncoders.ZlibCompress(raw);
        if (transform is not null)
        {
            data = transform(data);
        }
        var filter = brotli ? "BrotliDecode" : "FlateDecode";
        return Stream(
            number,
            $"/Type /ObjStm /N {objects.Length} /First {first} /Filter /{filter} {extraEntries}".TrimEnd(),
            data);
    }

    /// <summary>
    ///     Ends the revision with a classic cross-reference table and trailer.
    /// </summary>
    /// <param name="trailerEntries">Trailer entries such as <c>/Root 1 0 R</c>; <c>/Size</c> and <c>/Prev</c> are added.</param>
    /// <param name="options">Options and defects, or <see langword="null"/> for a well-formed section.</param>
    /// <returns>This builder.</returns>
    public PdfTestFileBuilder ClassicXref(string trailerEntries, PdfTestXrefOptions? options = null) =>
        WriteClassic(trailerEntries, options ?? new PdfTestXrefOptions(), hybridOffset: null);

    /// <summary>
    ///     Ends the revision with a cross-reference stream.
    /// </summary>
    /// <param name="number">The object number of the cross-reference stream.</param>
    /// <param name="trailerEntries">Trailer entries such as <c>/Root 1 0 R</c>; <c>/Size</c> and <c>/Prev</c> are added.</param>
    /// <param name="options">Options and defects, or <see langword="null"/> for a well-formed section.</param>
    /// <returns>This builder.</returns>
    public PdfTestFileBuilder StreamXref(int number, string trailerEntries, PdfTestXrefOptions? options = null)
    {
        options ??= new PdfTestXrefOptions();
        var offset = Position;

        // The stream lists every object of the revision, including itself
        BeginObject(number, 0);
        var rows = new List<(int Number, byte Type, long Field2, int Field3)>();
        if (_crossReferenceOffsets.Count == 0)
        {
            rows.Add((0, 0, 0, 0xFFFF));
        }

        rows.AddRange(_directObjects.Select(o => (o.Number, (byte)1, OffsetFor(o.Number, o.Offset, options), o.Generation)));
        rows.AddRange(_compressedObjects.Select(o => (o.Number, (byte)2, (long)o.StreamNumber, o.Index)));
        WriteStreamSection(number, rows, trailerEntries, options);
        return EndRevision(offset, options);
    }

    /// <summary>
    ///     Ends the revision with a hybrid section: a cross-reference stream for the compressed objects, then a
    ///     classic table for the direct objects whose trailer names the stream with <c>/XRefStm</c>.
    /// </summary>
    /// <param name="streamNumber">The object number of the cross-reference stream.</param>
    /// <param name="trailerEntries">Trailer entries such as <c>/Root 1 0 R</c>.</param>
    /// <param name="options">Options and defects, or <see langword="null"/> for a well-formed section.</param>
    /// <returns>This builder.</returns>
    public PdfTestFileBuilder HybridXref(int streamNumber, string trailerEntries, PdfTestXrefOptions? options = null)
    {
        options ??= new PdfTestXrefOptions();

        // Write the stream with only the compressed objects; it is not itself listed anywhere
        var streamOffset = Position;
        _maxNumber = Math.Max(_maxNumber, streamNumber);
        var rows = _compressedObjects.Select(o => (o.Number, (byte)2, (long)o.StreamNumber, o.Index)).ToList();
        Raw($"{streamNumber} 0 obj\n");
        WriteStreamBody(rows, string.Empty, options);
        return WriteClassic(trailerEntries, options, streamOffset);
    }

    /// <summary>
    ///     Returns the file bytes.
    /// </summary>
    /// <returns>A new array with everything written so far.</returns>
    public byte[] Build() => _output.ToArray();

    /// <summary>
    ///     Records the start of a direct object.
    /// </summary>
    /// <param name="number">The object number.</param>
    /// <param name="generation">The generation number.</param>
    private void BeginObject(int number, int generation)
    {
        _objectOffsets[number] = Position;
        _directObjects.Add((number, generation, Position));
        _maxNumber = Math.Max(_maxNumber, number);
    }

    /// <summary>
    ///     Gets the offset to write for an object, honoring an override.
    /// </summary>
    /// <param name="number">The object number.</param>
    /// <param name="offset">The real offset.</param>
    /// <param name="options">The options.</param>
    /// <returns>The offset to write.</returns>
    private static long OffsetFor(int number, long offset, PdfTestXrefOptions options) =>
        options.OffsetOverrides is not null && options.OffsetOverrides.TryGetValue(number, out var value) ? value : offset;

    /// <summary>
    ///     Writes a classic table, its trailer, and the end of the revision.
    /// </summary>
    /// <param name="trailerEntries">The trailer entries.</param>
    /// <param name="options">The options.</param>
    /// <param name="hybridOffset">The offset of the hybrid stream, or <see langword="null"/>.</param>
    /// <returns>This builder.</returns>
    private PdfTestFileBuilder WriteClassic(string trailerEntries, PdfTestXrefOptions options, long? hybridOffset)
    {
        var offset = Position;
        var text = new StringBuilder("xref\n");

        // The first revision lists 0 to the largest number, gaps free; later ones list runs of their objects
        var entries = _directObjects
            .GroupBy(o => o.Number)
            .Select(g => g.Last())
            .ToDictionary(o => o.Number, o => (o.Generation, Offset: OffsetFor(o.Number, o.Offset, options)));
        var numbers = _crossReferenceOffsets.Count == 0
            ? Enumerable.Range(0, entries.Keys.DefaultIfEmpty(0).Max() + 1).ToList()
            : [.. entries.Keys.Order()];
        foreach (var run in SplitRuns(numbers))
        {
            var start = run[0] == 0 && options.SubsectionStartsAtOne ? 1 : run[0];
            text.Append(CultureInfo.InvariantCulture, $"{start} {run.Count}\n");
            foreach (var number in run)
            {
                if (entries.TryGetValue(number, out var entry))
                {
                    text.Append(CultureInfo.InvariantCulture, $"{entry.Offset:D10} {entry.Generation:D5} n");
                }
                else
                {
                    text.Append(number == 0 ? "0000000000 65535 f" : "0000000000 00000 f");
                }

                text.Append(options.EntryEndOfLine);
            }
        }

        // The trailer adds /Size, /Prev, and /XRefStm to the caller's entries
        text.Append(CultureInfo.InvariantCulture, $"trailer\n<< /Size {_maxNumber + 1} {trailerEntries}");
        AppendPrev(text, options);
        if (hybridOffset is { } hybrid)
        {
            text.Append(CultureInfo.InvariantCulture, $" /XRefStm {hybrid}");
        }

        text.Append(" >>\n");
        Raw(text.ToString());
        return EndRevision(offset, options);
    }

    /// <summary>
    ///     Splits sorted object numbers into runs of consecutive numbers.
    /// </summary>
    /// <param name="numbers">The sorted numbers.</param>
    /// <returns>The runs.</returns>
    private static List<List<int>> SplitRuns(List<int> numbers)
    {
        var runs = new List<List<int>>();
        foreach (var number in numbers)
        {
            if (runs.Count == 0 || runs[^1][^1] != number - 1)
            {
                runs.Add([]);
            }

            runs[^1].Add(number);
        }

        return runs;
    }

    /// <summary>
    ///     Appends the <c>/Prev</c> entry when there is a previous section or an override.
    /// </summary>
    /// <param name="text">The trailer text.</param>
    /// <param name="options">The options.</param>
    private void AppendPrev(StringBuilder text, PdfTestXrefOptions options)
    {
        var prev = options.Prev ?? (_crossReferenceOffsets.Count > 0 ? _crossReferenceOffsets[^1] : null);
        if (prev is { } value)
        {
            text.Append(CultureInfo.InvariantCulture, $" /Prev {value}");
        }
    }

    /// <summary>
    ///     Writes a cross-reference stream object, header included.
    /// </summary>
    /// <param name="number">The object number of the stream.</param>
    /// <param name="rows">The rows: number, type, second field, third field.</param>
    /// <param name="trailerEntries">The trailer entries.</param>
    /// <param name="options">The options.</param>
    private void WriteStreamSection(
        int number,
        List<(int Number, byte Type, long Field2, int Field3)> rows,
        string trailerEntries,
        PdfTestXrefOptions options)
    {
        var text = new StringBuilder().Append(CultureInfo.InvariantCulture, $"/Size {_maxNumber + 1} {trailerEntries}");
        AppendPrev(text, options);
        Raw($"{number} 0 obj\n");
        WriteStreamBody(rows, text.ToString(), options);
    }

    /// <summary>
    ///     Writes the dictionary, data, and end of a cross-reference stream whose header has been written.
    /// </summary>
    /// <param name="rows">The rows: number, type, second field, third field.</param>
    /// <param name="entries">Extra dictionary entries.</param>
    /// <param name="options">The options.</param>
    private void WriteStreamBody(
        List<(int Number, byte Type, long Field2, int Field3)> rows,
        string entries,
        PdfTestXrefOptions options)
    {
        // Encode rows with widths 1, 4, 2 in object number order, one /Index range per run
        var sorted = rows.OrderBy(r => r.Number).ToList();
        var data = new List<byte>();
        foreach (var row in sorted)
        {
            var bytes = new byte[7];
            bytes[0] = row.Type;
            BinaryPrimitives.WriteUInt32BigEndian(bytes.AsSpan(1), (uint)row.Field2);
            BinaryPrimitives.WriteUInt16BigEndian(bytes.AsSpan(5), (ushort)row.Field3);
            data.AddRange(bytes);
        }

        var index = string.Join(' ', SplitRuns([.. sorted.Select(r => r.Number)]).Select(run => $"{run[0]} {run.Count}"));
        byte[] raw = [.. data];
        byte[] encoded;
        string filter;
        if (options.Brotli)
        {
            encoded = TestEncoders.BrotliCompress(raw);
            filter = " /Filter /BrotliDecode";
        }
        else if (options.Uncompressed)
        {
            encoded = raw;
            filter = string.Empty;
        }
        else
        {
            encoded = TestEncoders.ZlibCompress(raw);
            filter = " /Filter /FlateDecode";
        }
        Raw($"<< /Type /XRef /W [1 4 2] /Index [{index}] {entries}{filter} /Length {options.StreamLength ?? encoded.Length.ToString(CultureInfo.InvariantCulture)} >>\nstream\n");
        Raw(encoded);
        Raw("\nendstream\nendobj\n");
    }

    /// <summary>
    ///     Writes <c>startxref</c> and <c>%%EOF</c> and starts a new revision.
    /// </summary>
    /// <param name="offset">The offset of the section just written.</param>
    /// <param name="options">The options.</param>
    /// <returns>This builder.</returns>
    private PdfTestFileBuilder EndRevision(long offset, PdfTestXrefOptions options)
    {
        if (!options.OmitStartXref)
        {
            Raw($"startxref\n{options.StartXref ?? offset}\n%%EOF\n");
        }

        _crossReferenceOffsets.Add(offset);
        _revisionEndOffsets.Add(Position);
        _directObjects.Clear();
        _compressedObjects.Clear();
        return this;
    }
}
