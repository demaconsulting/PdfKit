using System.Text;
using DemaConsulting.PdfKit.Objects;

namespace DemaConsulting.PdfKit.Fonts;

/// <summary>
///     The encoding of a simple font read from a document: the glyph name and Unicode text of each single-byte code,
///     from the font dictionary's <c>/Encoding</c> entry over a base encoding.
/// </summary>
/// <remarks>
///     <para>
///         ISO 32000-2 §9.6.5 lets a simple font's <c>/Encoding</c> be the name of a base encoding, or a dictionary
///         with an optional <c>/BaseEncoding</c> name and a <c>/Differences</c> array that renames codes. The base
///         encodings are StandardEncoding, MacRomanEncoding, MacExpertEncoding, and WinAnsiEncoding; PDFDocEncoding
///         is accepted as well, because some producers name it. Without an explicit base, the caller supplies the
///         default (the font's built-in encoding as far as PdfKit knows it, chosen by font type and flags; see the
///         decoded font's design).
///     </para>
///     <para>
///         <c>/Differences</c> holds integers and names: an integer sets the next code, each name renames that code
///         and advances it. Codes outside 0 to 255, names before the first integer, names longer than
///         <see cref="MaxGlyphNameLength"/>, and other element types are ignored with a warning. Each glyph name's
///         Unicode text comes from <see cref="GlyphNames"/>.
///     </para>
///     <para>
///         The encoding is computed once; instances are immutable and thread-safe.
///     </para>
/// </remarks>
internal sealed class SimpleFontEncoding
{
    /// <summary>
    ///     The name of StandardEncoding.
    /// </summary>
    public const string StandardEncodingName = "StandardEncoding";

    /// <summary>
    ///     The name of WinAnsiEncoding.
    /// </summary>
    public const string WinAnsiEncodingName = "WinAnsiEncoding";

    /// <summary>
    ///     The name of MacRomanEncoding.
    /// </summary>
    public const string MacRomanEncodingName = "MacRomanEncoding";

    /// <summary>
    ///     The name of MacExpertEncoding.
    /// </summary>
    public const string MacExpertEncodingName = "MacExpertEncoding";

    /// <summary>
    ///     The name of PDFDocEncoding.
    /// </summary>
    public const string PdfDocEncodingName = "PDFDocEncoding";

    /// <summary>
    ///     The longest glyph name a <c>/Differences</c> array may give a code: 255 characters, the CFF limit. A
    ///     longer name is ignored, so that every lookup by a code's glyph name, done for each glyph shown, stays
    ///     short.
    /// </summary>
    public const int MaxGlyphNameLength = 255;

    /// <summary>
    ///     The <c>/BaseEncoding</c> key of an encoding dictionary.
    /// </summary>
    private static readonly PdfName BaseEncodingKey = new("BaseEncoding");

    /// <summary>
    ///     The <c>/Differences</c> key of an encoding dictionary.
    /// </summary>
    private static readonly PdfName DifferencesKey = new("Differences");

    /// <summary>
    ///     PDFDocEncoding as glyph names, built on first use.
    /// </summary>
    private static readonly Lazy<StandardEncoding> PdfDocEncodingData = new(CreatePdfDoc);

    /// <summary>
    ///     The glyph name of each code, or null for an undefined code.
    /// </summary>
    private readonly string?[] _glyphNames;

    /// <summary>
    ///     The Unicode text of each code, or null when its glyph name maps to nothing.
    /// </summary>
    private readonly string?[] _unicode;

    /// <summary>
    ///     Initializes a new instance of the <see cref="SimpleFontEncoding"/> class.
    /// </summary>
    /// <param name="glyphNames">The glyph names per code; 256 entries, owned by the instance.</param>
    /// <param name="baseEncodingName">The name of the base encoding used, or null.</param>
    /// <param name="hasDifferences">Whether a <c>/Differences</c> array renamed codes.</param>
    /// <param name="zapfDingbats">Whether glyph names are ZapfDingbats names.</param>
    /// <param name="producerConventions">Whether the producer glyph-name conventions apply.</param>
    private SimpleFontEncoding(
        string?[] glyphNames,
        string? baseEncodingName,
        bool hasDifferences,
        bool zapfDingbats,
        bool producerConventions)
    {
        _glyphNames = glyphNames;
        BaseEncodingName = baseEncodingName;
        HasDifferences = hasDifferences;

        // Decode every glyph name once, so lookups are table reads
        _unicode = new string?[256];
        for (var code = 0; code < 256; code++)
        {
            if (glyphNames[code] is { } name)
            {
                _unicode[code] = GlyphNames.ToUnicode(name, zapfDingbats, producerConventions);
            }
        }
    }

    /// <summary>
    ///     Gets the name of the base encoding the codes start from (such as <c>WinAnsiEncoding</c>), <c>BuiltIn</c>
    ///     for the caller's default, or null when there was no base encoding.
    /// </summary>
    public string? BaseEncodingName { get; }

    /// <summary>
    ///     Gets a value indicating whether a <c>/Differences</c> array renamed codes.
    /// </summary>
    public bool HasDifferences { get; }

    /// <summary>
    ///     Gets PDFDocEncoding as glyph names: each defined code's character named by <see cref="GlyphNames.GetName"/>.
    /// </summary>
    public static StandardEncoding PdfDoc => PdfDocEncodingData.Value;

    /// <summary>
    ///     Builds the encoding of a simple font.
    /// </summary>
    /// <param name="encoding">The font dictionary's <c>/Encoding</c> value (resolved or not), or null when absent.</param>
    /// <param name="resolver">The resolver for references inside the encoding; must not be null.</param>
    /// <param name="defaultBase">
    ///     The base encoding used without an explicit one (the font's built-in encoding as far as known), or null
    ///     for none.
    /// </param>
    /// <param name="zapfDingbats">Whether the font is ZapfDingbats, whose glyph names are its own.</param>
    /// <param name="producerConventions">
    ///     Whether the <c>gXX</c> and <c>cDD</c> producer glyph-name conventions apply (only for fonts without a
    ///     ToUnicode map).
    /// </param>
    /// <param name="warnings">Receives a description of each defect; must not be null.</param>
    /// <returns>The encoding.</returns>
    /// <exception cref="ArgumentNullException">Thrown when <paramref name="resolver"/> or <paramref name="warnings"/> is null.</exception>
    /// <exception cref="PdfException">Thrown by the resolver when an object cannot be read.</exception>
    public static SimpleFontEncoding Create(
        PdfObject? encoding,
        IPdfObjectResolver resolver,
        StandardEncoding? defaultBase,
        bool zapfDingbats,
        bool producerConventions,
        ICollection<string> warnings)
    {
        ArgumentNullException.ThrowIfNull(resolver);
        ArgumentNullException.ThrowIfNull(warnings);

        // Select the base encoding: a name, a dictionary's /BaseEncoding, or the caller's default
        var resolved = encoding is null ? null : resolver.Resolve(encoding);
        var dictionary = resolved as PdfDictionary;
        var baseName = resolved switch
        {
            PdfName name => name,
            PdfDictionary => dictionary!.Get<PdfName>(BaseEncodingKey, resolver),
            _ => null,
        };
        if (resolved is not (null or PdfNull or PdfName or PdfDictionary))
        {
            warnings.Add("The font's /Encoding is neither a name nor a dictionary; the built-in encoding is used.");
        }

        var (baseEncoding, baseEncodingName) = SelectBase(baseName, defaultBase, warnings);

        // Start from the base encoding's names, then apply the differences
        var glyphNames = new string?[256];
        for (var code = 0; code < 256; code++)
        {
            glyphNames[code] = baseEncoding?.GetGlyphName(code);
        }

        var differences = dictionary?.Get<PdfArray>(DifferencesKey, resolver);
        if (differences is not null)
        {
            ApplyDifferences(differences, resolver, glyphNames, warnings);
        }

        return new SimpleFontEncoding(glyphNames, baseEncodingName, differences is not null, zapfDingbats, producerConventions);
    }

    /// <summary>
    ///     Gets the glyph name of a code.
    /// </summary>
    /// <param name="code">The code.</param>
    /// <returns>The glyph name, or null when the code is undefined or outside 0 to 255.</returns>
    public string? GetGlyphName(int code) => code is >= 0 and < 256 ? _glyphNames[code] : null;

    /// <summary>
    ///     Gets the Unicode text of a code, from its glyph name.
    /// </summary>
    /// <param name="code">The code.</param>
    /// <returns>The text, or null when the code is undefined or its glyph name maps to nothing.</returns>
    public string? GetUnicode(int code) => code is >= 0 and < 256 ? _unicode[code] : null;

    /// <summary>
    ///     Finds a base encoding by its PDF name.
    /// </summary>
    /// <param name="name">The name, such as <c>WinAnsiEncoding</c>.</param>
    /// <returns>The encoding, or null when the name is not a base encoding PdfKit knows.</returns>
    public static StandardEncoding? FindBaseEncoding(string name) => name switch
    {
        StandardEncodingName => StandardEncodings.Standard,
        WinAnsiEncodingName => StandardEncodings.WinAnsi,
        MacRomanEncodingName => StandardEncodings.MacRoman,
        MacExpertEncodingName => StandardEncodings.MacExpert,
        PdfDocEncodingName => PdfDoc,
        _ => null,
    };

    /// <summary>
    ///     Selects the base encoding from its name, or the default when there is no usable name.
    /// </summary>
    /// <param name="baseName">The base encoding's name, or null.</param>
    /// <param name="defaultBase">The default base encoding, or null.</param>
    /// <param name="warnings">Receives a warning for an unknown name.</param>
    /// <returns>The base encoding (possibly null) and the name recorded for it.</returns>
    private static (StandardEncoding? Encoding, string? Name) SelectBase(
        PdfName? baseName,
        StandardEncoding? defaultBase,
        ICollection<string> warnings)
    {
        if (baseName is not null)
        {
            if (FindBaseEncoding(baseName.Value) is { } named)
            {
                return (named, baseName.Value);
            }

            warnings.Add($"The base encoding /{baseName.Value} is not known; the built-in encoding is used.");
        }

        return (defaultBase, defaultBase is null ? null : "BuiltIn");
    }

    /// <summary>
    ///     Applies a <c>/Differences</c> array to the glyph names.
    /// </summary>
    /// <param name="differences">The array of integers and names.</param>
    /// <param name="resolver">The resolver for referenced elements.</param>
    /// <param name="glyphNames">The glyph names per code, updated in place.</param>
    /// <param name="warnings">Receives a description of each defect.</param>
    private static void ApplyDifferences(
        PdfArray differences,
        IPdfObjectResolver resolver,
        string?[] glyphNames,
        ICollection<string> warnings)
    {
        int? code = null;
        var outOfRange = false;
        var malformed = false;
        var tooLong = false;
        foreach (var element in differences)
        {
            switch (resolver.Resolve(element))
            {
                case PdfInteger integer:
                    code = (int)Math.Clamp(integer.Value, -1, 256);
                    break;

                case PdfName name when code is { } current:
                    if (name.Value.Length > MaxGlyphNameLength)
                    {
                        tooLong = true;
                    }
                    else if (current is >= 0 and < 256)
                    {
                        glyphNames[current] = name.Value;
                    }
                    else
                    {
                        outOfRange = true;
                    }

                    code = current + 1;
                    break;

                default:
                    malformed = true;
                    break;
            }
        }

        if (tooLong)
        {
            warnings.Add($"The /Differences array holds glyph names longer than {MaxGlyphNameLength} characters; they are ignored.");
        }

        if (outOfRange)
        {
            warnings.Add("The /Differences array names codes outside 0 to 255; they are ignored.");
        }

        if (malformed)
        {
            warnings.Add("The /Differences array holds elements that are neither codes nor names after a code; they are ignored.");
        }
    }

    /// <summary>
    ///     Builds PDFDocEncoding as glyph names.
    /// </summary>
    /// <remarks>
    ///     Codes from 0x18 upward that PDFDocEncoding defines are named after their characters; the control codes
    ///     below 0x18 show no glyphs and stay undefined.
    /// </remarks>
    /// <returns>The encoding.</returns>
    private static StandardEncoding CreatePdfDoc()
    {
        var codeNames = new Dictionary<int, string>();
        for (var code = 0x18; code < 256; code++)
        {
            var character = PdfDocEncoding.Decode([(byte)code])[0];
            if (character != (char)Rune.ReplacementChar.Value)
            {
                codeNames.Add(code, GlyphNames.GetName(character));
            }
        }

        return StandardEncodings.CreateBuiltIn(
            codeNames,
            name => StandardEncodings.AdobeGlyphList.TryGetValue(name, out var value) ? value : null,
            []);
    }
}
