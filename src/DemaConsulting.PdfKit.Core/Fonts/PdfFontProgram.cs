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
    ///     The version bytes that start a TrueType font: 1.0.
    /// </summary>
    private static readonly byte[] TrueTypeVersion = [0x00, 0x01, 0x00, 0x00];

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
    ///     Gets the program's format as the descriptor declares it: the entry that holds it and, for
    ///     <c>/FontFile3</c>, its <c>/Subtype</c>.
    /// </summary>
    /// <remarks>
    ///     The declaration is a hint: producers mislabel programs, so the font reads the program as what its data is
    ///     (see <see cref="PdfDocumentFont.DetectedProgramKind"/>), and reports a font warning when the two disagree.
    /// </remarks>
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

        var kind = fontFile3.Dictionary.Get<PdfName>(PdfNames.Subtype, resolver)?.Value switch
        {
            "Type1C" => PdfFontProgramKind.Type1C,
            "CIDFontType0C" => PdfFontProgramKind.CidFontType0C,
            "OpenType" => PdfFontProgramKind.OpenType,
            _ => PdfFontProgramKind.Unknown,
        };
        return new PdfFontProgram(kind, fontFile3, resolver);
    }

    /// <summary>
    ///     Recognizes the format of a font program from its first bytes, whatever the descriptor entry or
    ///     <c>/Subtype</c> says.
    /// </summary>
    /// <remarks>
    ///     <para>
    ///         Producers mislabel programs: an OpenType font with CFF outlines under <c>/Type1C</c> or
    ///         <c>/CIDFontType0C</c>, a TrueType or a bare CFF program under <c>/OpenType</c>, or either under the wrong
    ///         <c>/FontFile</c> key. The data says what it is: an OpenType font starts with <c>OTTO</c>, a TrueType font
    ///         with <c>00 01 00 00</c>, <c>true</c>, or <c>ttcf</c>, a Type 1 program with <c>%!</c> (or the PFB segment
    ///         marker <c>80 01</c>), and a bare CFF program with a header whose major version is 1, whose header size is
    ///         at least 4 and within the data, and whose offset size is 1 to 4 (ISO 32000-2 §9.9; Adobe Technical Note
    ///         5176 §6). A bare CFF program is reported as <see cref="PdfFontProgramKind.Type1C"/>; the header does not
    ///         tell whether it is CID-keyed.
    ///     </para>
    /// </remarks>
    /// <param name="data">The decoded program.</param>
    /// <returns>The format, or null when the data starts like none of them.</returns>
    internal static PdfFontProgramKind? Detect(ReadOnlySpan<byte> data)
    {
        if (data.Length < 4)
        {
            return null;
        }

        if (data.StartsWith("OTTO"u8))
        {
            return PdfFontProgramKind.OpenType;
        }

        if (data.StartsWith(TrueTypeVersion) || data.StartsWith("true"u8) || data.StartsWith("ttcf"u8))
        {
            return PdfFontProgramKind.TrueType;
        }

        if (data.StartsWith("%!"u8) || (data[0] == 0x80 && data[1] == 0x01))
        {
            return PdfFontProgramKind.Type1;
        }

        // A CFF header: major version 1, then the minor version, the header size, and the offset size
        return data[0] == 1 && data[2] >= 4 && data[2] <= data.Length && data[3] is >= 1 and <= 4
            ? PdfFontProgramKind.Type1C
            : null;
    }

    /// <summary>
    ///     Tells whether a declared format and the format of the data are the same reading: the two CFF kinds are one
    ///     format, which the header cannot tell apart.
    /// </summary>
    /// <param name="declared">The format the descriptor entry and <c>/Subtype</c> declare.</param>
    /// <param name="detected">The format <see cref="Detect"/> found.</param>
    /// <returns><see langword="true"/> when the declaration agrees with the data.</returns>
    internal static bool IsSameFormat(PdfFontProgramKind declared, PdfFontProgramKind detected) =>
        declared == detected ||
        (declared is PdfFontProgramKind.Type1C or PdfFontProgramKind.CidFontType0C &&
         detected is PdfFontProgramKind.Type1C or PdfFontProgramKind.CidFontType0C);

    /// <summary>
    ///     Describes the disagreement between a declared format and the format of the data, for a font warning.
    /// </summary>
    /// <param name="declared">The declared format.</param>
    /// <param name="detected">The format of the data.</param>
    /// <returns>The sentence.</returns>
    internal static string DescribeMislabel(PdfFontProgramKind declared, PdfFontProgramKind detected) =>
        declared == PdfFontProgramKind.Unknown
            ? $"The font program's /Subtype is missing or not recognized, but its data is {Describe(detected)}; it is read as such."
            : $"The font program is declared as {Describe(declared)} but its data is {Describe(detected)}; it is read as such.";

    /// <summary>
    ///     Names a format for a message.
    /// </summary>
    /// <param name="kind">The format.</param>
    /// <returns>The name with its article.</returns>
    private static string Describe(PdfFontProgramKind kind) => kind switch
    {
        PdfFontProgramKind.Type1 => "a Type 1 program",
        PdfFontProgramKind.TrueType => "a TrueType font",
        PdfFontProgramKind.Type1C or PdfFontProgramKind.CidFontType0C => "a bare CFF program",
        PdfFontProgramKind.OpenType => "an OpenType font",
        _ => "of an unknown format",
    };
}
