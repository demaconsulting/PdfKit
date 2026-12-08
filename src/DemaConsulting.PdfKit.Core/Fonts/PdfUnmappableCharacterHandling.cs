namespace DemaConsulting.PdfKit;

/// <summary>
///     Selects what happens to a character that a font cannot encode.
/// </summary>
/// <remarks>
///     A font encodes only the characters its encoding covers: the standard text fonts cover the WinAnsi character
///     set, Symbol and ZapfDingbats their own glyphs. Callers that render user-supplied text usually prefer a visible
///     placeholder to a failure, while callers that must not lose text prefer to be told; this choice lets each caller
///     decide.
/// </remarks>
public enum PdfUnmappableCharacterHandling
{
    /// <summary>
    ///     Replace the character with the font's substitute glyph: the question mark, or the space for fonts without
    ///     a question mark (ZapfDingbats).
    /// </summary>
    Substitute,

    /// <summary>
    ///     Reject the text with an <see cref="ArgumentException"/> naming the character and its position.
    /// </summary>
    Throw,
}
