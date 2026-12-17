namespace DemaConsulting.PdfKit.Layout;

/// <summary>
///     What decides the text of a word when it is read: whether hidden letters are left out and what stands for an
///     unmapped glyph.
/// </summary>
/// <param name="ExcludeHidden">Whether the text of hidden letters is left out.</param>
/// <param name="Unmapped">The text of an unmapped glyph, or null for the text the layout analysis gave it.</param>
internal readonly record struct WordTextRules(bool ExcludeHidden, string? Unmapped)
{
    /// <summary>
    ///     Gets the rules that give the text of the words as the analysis built it.
    /// </summary>
    public static WordTextRules Default => default;

    /// <summary>
    ///     Gets a value indicating whether the rules leave the text of a word as built.
    /// </summary>
    public bool IsDefault => !ExcludeHidden && Unmapped is null;

    /// <summary>
    ///     Takes the rules from block text options.
    /// </summary>
    /// <param name="options">The options.</param>
    /// <returns>The rules.</returns>
    public static WordTextRules From(PdfBlockTextOptions options) => new(options.ExcludeHiddenText, options.UnmappedCharacter);
}
