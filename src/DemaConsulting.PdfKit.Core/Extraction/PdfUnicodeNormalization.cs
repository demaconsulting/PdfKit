namespace DemaConsulting.PdfKit;

/// <summary>
///     The Unicode normalization form that <see cref="PdfTextExtractionOptions.UnicodeNormalization"/> and
///     <c>PdfBlockTextOptions.UnicodeNormalization</c> of PdfKitLayout apply to extracted text.
/// </summary>
/// <remarks>
///     The forms are those of Unicode Standard Annex #15. The numeric values are explicit and are never renumbered or
///     reused; later versions may add members.
/// </remarks>
public enum PdfUnicodeNormalization
{
    /// <summary>
    ///     The text is not normalized: it is exactly what the fonts map the glyphs to. This is the default.
    /// </summary>
    None = 0,

    /// <summary>
    ///     Normalization form C: canonical decomposition followed by canonical composition, so that a base letter and
    ///     its combining accent become one composed character where one exists. Compatibility characters (ligatures,
    ///     presentation forms, full-width letters) are kept.
    /// </summary>
    NFC = 1,

    /// <summary>
    ///     Normalization form KC: compatibility decomposition followed by canonical composition. Besides what
    ///     <see cref="NFC"/> does, it turns compatibility characters into their ordinary equivalents: the ligatures
    ///     U+FB00 to U+FB06 into letters, the contextual forms of Arabic and Hebrew presentation blocks into their base
    ///     letters, full-width letters into ordinary ones, and superscript and fraction characters into digits and
    ///     letters. Use it for search and for text a language model reads; do not use it where the distinction matters
    ///     (for example for a formula).
    /// </summary>
    NFKC = 2,
}
