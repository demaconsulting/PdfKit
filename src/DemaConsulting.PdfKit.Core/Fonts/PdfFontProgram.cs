using DemaConsulting.PdfKit.Objects;

namespace DemaConsulting.PdfKit;

/// <summary>
///     A font program embedded in a document: its format and the stream that holds it.
/// </summary>
/// <remarks>
///     <para>
///         A decoded font reports its program so that callers can render glyphs or read glyph data with their own
///         font engine; PdfKit itself does not parse glyph outlines. The program comes from the font descriptor's
///         <c>/FontFile</c> (Type 1), <c>/FontFile2</c> (TrueType), or <c>/FontFile3</c> (CFF or OpenType, by its
///         <c>/Subtype</c>) entry.
///     </para>
///     <para>
///         Instances are immutable; <see cref="GetData"/> decodes afresh on every call and is as thread-safe as the
///         document it reads from.
///     </para>
/// </remarks>
public sealed class PdfFontProgram
{
    /// <summary>
    ///     The resolver of the document the program belongs to.
    /// </summary>
    private readonly IPdfObjectResolver _resolver;

    /// <summary>
    ///     Initializes a new instance of the <see cref="PdfFontProgram"/> class.
    /// </summary>
    /// <param name="kind">The program's format.</param>
    /// <param name="stream">The stream that holds the program; must not be null.</param>
    /// <param name="resolver">The resolver of the document the stream belongs to; must not be null.</param>
    /// <exception cref="ArgumentNullException">Thrown when <paramref name="stream"/> or <paramref name="resolver"/> is null.</exception>
    internal PdfFontProgram(PdfFontProgramKind kind, PdfStream stream, IPdfObjectResolver resolver)
    {
        ArgumentNullException.ThrowIfNull(stream);
        ArgumentNullException.ThrowIfNull(resolver);

        Kind = kind;
        Stream = stream;
        _resolver = resolver;
    }

    /// <summary>
    ///     Gets the program's format.
    /// </summary>
    public PdfFontProgramKind Kind { get; }

    /// <summary>
    ///     Gets the stream that holds the program, with its dictionary (<c>/Length1</c>, <c>/Length2</c>,
    ///     <c>/Length3</c>, <c>/Subtype</c>, …) and its encoded data.
    /// </summary>
    public PdfStream Stream { get; }

    /// <summary>
    ///     Decodes the program's data through all of the stream's filters.
    /// </summary>
    /// <remarks>
    ///     The decoded program may be at most 64 MiB, twice the largest fonts in use, so that a decompression bomb
    ///     in a font stream is reported rather than exhausting memory.
    /// </remarks>
    /// <param name="resolver">
    ///     The resolver for indirect filter entries; null to use the document the font was loaded from.
    /// </param>
    /// <returns>A new array holding the font program bytes, which the caller owns.</returns>
    /// <exception cref="PdfFormatException">
    ///     Thrown when the filter entries or data are malformed, or the decoded data exceeds 64 MiB.
    /// </exception>
    /// <exception cref="PdfUnsupportedFeatureException">Thrown when a filter is not one PdfKit knows.</exception>
    /// <exception cref="PdfException">Thrown by the resolver when an object cannot be read.</exception>
    public byte[] GetData(IPdfObjectResolver? resolver = null) =>
        Stream.DecodeToArray(resolver ?? _resolver, PdfDocumentFont.MaxProgramBytes);

    /// <summary>
    ///     Finds the font program of a font descriptor.
    /// </summary>
    /// <remarks>
    ///     The entries are tried in the order <c>/FontFile</c>, <c>/FontFile2</c>, <c>/FontFile3</c>; an entry that
    ///     is not a stream is ignored.
    /// </remarks>
    /// <param name="descriptor">The font descriptor dictionary; must not be null.</param>
    /// <param name="resolver">The resolver of the document; must not be null.</param>
    /// <returns>The program, or null when the descriptor embeds none.</returns>
    /// <exception cref="ArgumentNullException">Thrown when an argument is null.</exception>
    /// <exception cref="PdfException">Thrown by the resolver when an object cannot be read.</exception>
    internal static PdfFontProgram? Find(PdfDictionary descriptor, IPdfObjectResolver resolver)
    {
        ArgumentNullException.ThrowIfNull(descriptor);
        ArgumentNullException.ThrowIfNull(resolver);

        if (descriptor.Get<PdfStream>("FontFile", resolver) is { } type1)
        {
            return new PdfFontProgram(PdfFontProgramKind.Type1, type1, resolver);
        }

        if (descriptor.Get<PdfStream>("FontFile2", resolver) is { } trueType)
        {
            return new PdfFontProgram(PdfFontProgramKind.TrueType, trueType, resolver);
        }

        if (descriptor.Get<PdfStream>("FontFile3", resolver) is not { } fontFile3)
        {
            return null;
        }

        var kind = fontFile3.Dictionary.Get<PdfName>(PdfName.Subtype, resolver)?.Value switch
        {
            "Type1C" => PdfFontProgramKind.Type1C,
            "CIDFontType0C" => PdfFontProgramKind.CidFontType0C,
            "OpenType" => PdfFontProgramKind.OpenType,
            _ => PdfFontProgramKind.Unknown,
        };
        return new PdfFontProgram(kind, fontFile3, resolver);
    }
}
