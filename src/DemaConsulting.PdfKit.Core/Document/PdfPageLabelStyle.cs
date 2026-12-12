namespace DemaConsulting.PdfKit;

/// <summary>
///     How the page number of a page label range is written (the <c>/S</c> entry of a page label dictionary, ISO
///     32000-2 §12.4.2).
/// </summary>
public enum PdfPageLabelStyle
{
    /// <summary>
    ///     The labels have no number: they are the range's prefix alone (the <c>/S</c> entry is absent or not
    ///     understood).
    /// </summary>
    None = 0,

    /// <summary>
    ///     Decimal Arabic numerals: 1, 2, 3 (<c>/S /D</c>).
    /// </summary>
    DecimalArabic = 1,

    /// <summary>
    ///     Uppercase Roman numerals: I, II, III, IV (<c>/S /R</c>).
    /// </summary>
    UpperRoman = 2,

    /// <summary>
    ///     Lowercase Roman numerals: i, ii, iii, iv (<c>/S /r</c>).
    /// </summary>
    LowerRoman = 3,

    /// <summary>
    ///     Uppercase letters: A to Z, then AA to ZZ, then AAA (<c>/S /A</c>).
    /// </summary>
    UpperLetters = 4,

    /// <summary>
    ///     Lowercase letters: a to z, then aa to zz, then aaa (<c>/S /a</c>).
    /// </summary>
    LowerLetters = 5,
}
