namespace DemaConsulting.PdfKit;

/// <summary>
///     The justification (quadding) of the text of a free text annotation (<c>/Q</c>).
/// </summary>
public enum PdfTextJustification
{
    /// <summary>
    ///     Left-justified (<c>/Q 0</c>, also the value when the entry is absent or not understood).
    /// </summary>
    Left = 0,

    /// <summary>
    ///     Centered (<c>/Q 1</c>).
    /// </summary>
    Center = 1,

    /// <summary>
    ///     Right-justified (<c>/Q 2</c>).
    /// </summary>
    Right = 2,
}
