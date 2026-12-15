using DemaConsulting.PdfKit.Objects;
using DemaConsulting.PdfKit.Parsing;

namespace DemaConsulting.PdfKit.Core.Tests.TestSupport;

/// <summary>
///     A written PDF file read back through the Parsing subsystem, for verifying the Writing subsystem.
/// </summary>
/// <remarks>
///     The Writing tests use the production readers (<see cref="CrossReferenceReader"/>, <see cref="ObjectParser"/>,
///     and <see cref="ObjectStreamReader"/>) as an independent read-back oracle: the writers share no code with
///     them, so a file they accept and decode to the original values was written correctly. Objects are parsed
///     on every lookup and not decrypted. Not thread-safe; each test creates its own instance.
/// </remarks>
internal sealed class ParsedPdf : IPdfObjectResolver
{
    /// <summary>
    ///     Initializes a new instance of the <see cref="ParsedPdf"/> class.
    /// </summary>
    /// <param name="bytes">The complete file.</param>
    /// <exception cref="PdfFormatException">Thrown when the cross-reference data cannot be read.</exception>
    public ParsedPdf(byte[] bytes)
    {
        Bytes = bytes;
        Table = CrossReferenceReader.Read(bytes);
    }

    /// <summary>
    ///     Gets the file bytes.
    /// </summary>
    public byte[] Bytes { get; }

    /// <summary>
    ///     Gets the cross-reference data read from the file.
    /// </summary>
    public CrossReferenceTable Table { get; }

    /// <summary>
    ///     Gets the newest trailer.
    /// </summary>
    public PdfDictionary Trailer => Table.Trailer;

    /// <summary>
    ///     Gets the number of objects the file holds (in-use and compressed entries).
    /// </summary>
    public int ObjectCount => Table.Entries.Count(entry => entry.Value.Type != CrossReferenceEntryType.Free);

    /// <summary>
    ///     Gets the document catalog.
    /// </summary>
    public PdfDictionary Catalog => Trailer.Get<PdfDictionary>(PdfNames.Root, this)!;

    /// <inheritdoc />
    public PdfObject GetObject(PdfObjectId id)
    {
        // Objects that are absent, free, or of another generation read as null, as in a document
        if (!Table.Entries.TryGetValue(id.Number, out var entry))
        {
            return PdfNull.Instance;
        }

        switch (entry.Type)
        {
            case CrossReferenceEntryType.InUse when entry.Generation == id.Generation:
                return new ObjectParser(new Lexer(Bytes, (int)entry.Offset), this).ParseIndirectObject(id.Number).Value;

            case CrossReferenceEntryType.Compressed when id.Generation == 0:
                var container = (PdfStream)GetObject(new PdfObjectId(entry.StreamNumber, 0));
                return new ObjectStreamReader(new PdfObjectId(entry.StreamNumber, 0), container, this)
                    .ReadObject(entry.StreamIndex, id.Number);

            default:
                return PdfNull.Instance;
        }
    }

    /// <inheritdoc />
    public PdfObject Resolve(PdfObject? value) => PdfReference.ResolveChain(this, value);

    /// <summary>
    ///     Gets the in-use or compressed object numbers, in ascending order.
    /// </summary>
    /// <returns>The object numbers.</returns>
    public List<int> ObjectNumbers() =>
        [.. Table.Entries.Where(entry => entry.Value.Type != CrossReferenceEntryType.Free).Select(entry => entry.Key).Order()];
}
