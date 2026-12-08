namespace DemaConsulting.PdfKit;

/// <summary>
///     One element of a <c>TJ</c> text array: a text to show, or a position adjustment between texts.
/// </summary>
/// <remarks>
///     <para>
///         <c>TJ</c> shows a sequence of strings and moves the text position between them (ISO 32000-2 §9.4.3). An
///         adjustment is in thousandths of the text space unit: a positive value moves the next glyph to the left
///         (closer, for horizontal text), a negative value to the right. Kerning, letter spacing within a word, and
///         justified text all use it.
///     </para>
///     <para>
///         A string or a number converts implicitly, so a call reads like the operator:
///         <c>builder.ShowText("A", 70, "V")</c>. The type is an immutable value and thread-safe; the default value
///         is an adjustment of zero.
///     </para>
/// </remarks>
public readonly record struct PdfTextItem
{
    /// <summary>
    ///     Initializes a new instance of the <see cref="PdfTextItem"/> struct.
    /// </summary>
    /// <param name="text">The text, or <see langword="null"/> for an adjustment.</param>
    /// <param name="adjustment">The adjustment; zero for a text.</param>
    /// <param name="isText">Whether the item is a text.</param>
    private PdfTextItem(string? text, double adjustment, bool isText)
    {
        Text = text;
        Adjustment = adjustment;
        IsText = isText;
    }

    /// <summary>
    ///     Gets a value indicating whether the item is a text to show rather than an adjustment.
    /// </summary>
    public bool IsText { get; }

    /// <summary>
    ///     Gets the text to show, or <see langword="null"/> for an adjustment (and for a text item created from a
    ///     null string, which the content builder refuses).
    /// </summary>
    public string? Text { get; }

    /// <summary>
    ///     Gets the position adjustment in thousandths of the text space unit; zero for a text.
    /// </summary>
    public double Adjustment { get; }

    /// <summary>
    ///     Converts a text to a text item.
    /// </summary>
    /// <param name="text">The text; the content builder refuses null when the item is shown.</param>
    public static implicit operator PdfTextItem(string text) => FromString(text);

    /// <summary>
    ///     Converts an adjustment to an adjustment item.
    /// </summary>
    /// <param name="adjustment">The adjustment in thousandths of the text space unit.</param>
    public static implicit operator PdfTextItem(double adjustment) => FromDouble(adjustment);

    /// <summary>
    ///     Creates a text item.
    /// </summary>
    /// <remarks>
    ///     The named alternative of the implicit conversion from <see cref="string"/>. Nothing is checked here;
    ///     the content builder checks the item when it is shown.
    /// </remarks>
    /// <param name="text">The text; the content builder refuses null when the item is shown.</param>
    /// <returns>The item.</returns>
    public static PdfTextItem FromString(string text) => new(text, 0, true);

    /// <summary>
    ///     Creates an adjustment item.
    /// </summary>
    /// <remarks>
    ///     The named alternative of the implicit conversion from <see cref="double"/>. Nothing is checked here;
    ///     the content builder refuses an adjustment that is not finite when the item is shown.
    /// </remarks>
    /// <param name="adjustment">The adjustment in thousandths of the text space unit.</param>
    /// <returns>The item.</returns>
    public static PdfTextItem FromDouble(double adjustment) => new(null, adjustment, false);
}
