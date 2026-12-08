namespace DemaConsulting.PdfKit;

/// <summary>
///     Names the 14 standard fonts that every PDF reader provides without the font being embedded
///     (ISO 32000-2 §9.6.2.2).
/// </summary>
public enum PdfStandardFontName
{
    /// <summary>Helvetica (PostScript name <c>Helvetica</c>).</summary>
    Helvetica,

    /// <summary>Helvetica Bold (PostScript name <c>Helvetica-Bold</c>).</summary>
    HelveticaBold,

    /// <summary>Helvetica Oblique (PostScript name <c>Helvetica-Oblique</c>).</summary>
    HelveticaOblique,

    /// <summary>Helvetica Bold Oblique (PostScript name <c>Helvetica-BoldOblique</c>).</summary>
    HelveticaBoldOblique,

    /// <summary>Times Roman (PostScript name <c>Times-Roman</c>).</summary>
    TimesRoman,

    /// <summary>Times Bold (PostScript name <c>Times-Bold</c>).</summary>
    TimesBold,

    /// <summary>Times Italic (PostScript name <c>Times-Italic</c>).</summary>
    TimesItalic,

    /// <summary>Times Bold Italic (PostScript name <c>Times-BoldItalic</c>).</summary>
    TimesBoldItalic,

    /// <summary>Courier (PostScript name <c>Courier</c>).</summary>
    Courier,

    /// <summary>Courier Bold (PostScript name <c>Courier-Bold</c>).</summary>
    CourierBold,

    /// <summary>Courier Oblique (PostScript name <c>Courier-Oblique</c>).</summary>
    CourierOblique,

    /// <summary>Courier Bold Oblique (PostScript name <c>Courier-BoldOblique</c>).</summary>
    CourierBoldOblique,

    /// <summary>Symbol (PostScript name <c>Symbol</c>): Greek letters and mathematical symbols.</summary>
    Symbol,

    /// <summary>ITC Zapf Dingbats (PostScript name <c>ZapfDingbats</c>): ornaments and pictographs.</summary>
    ZapfDingbats,
}
