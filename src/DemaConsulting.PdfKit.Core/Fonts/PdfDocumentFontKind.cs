namespace DemaConsulting.PdfKit;

/// <summary>
///     Names the kind of a font read from a document, from its font dictionary's <c>/Subtype</c> and, for composite
///     fonts, its descendant CIDFont's subtype (ISO 32000-2 §9.6 and §9.7).
/// </summary>
public enum PdfDocumentFontKind
{
    /// <summary>A Type 1 font (<c>/Type1</c>), including the standard 14 fonts.</summary>
    Type1,

    /// <summary>A multiple master Type 1 font instance (<c>/MMType1</c>), decoded as a Type 1 font.</summary>
    MMType1,

    /// <summary>A simple TrueType font (<c>/TrueType</c>).</summary>
    TrueType,

    /// <summary>A Type 3 font (<c>/Type3</c>), whose glyphs are content streams.</summary>
    Type3,

    /// <summary>A composite font (<c>/Type0</c>) whose descendant is a CIDFontType0 (CFF-based) CIDFont.</summary>
    Type0CidFontType0,

    /// <summary>A composite font (<c>/Type0</c>) whose descendant is a CIDFontType2 (TrueType-based) CIDFont.</summary>
    Type0CidFontType2,

    /// <summary>
    ///     A font whose subtype is missing or not one of the above, or a composite font without a usable descendant
    ///     CIDFont; it is decoded as well as its entries allow.
    /// </summary>
    Unknown,
}
