namespace DemaConsulting.PdfKit;

/// <summary>
///     The kinds of items in the content of a <see cref="PdfLogicalElement"/>.
/// </summary>
public enum PdfLogicalContentKind
{
    /// <summary>
    ///     A child element (<see cref="PdfLogicalContent.Element"/>).
    /// </summary>
    Element,

    /// <summary>
    ///     The letters of one marked-content sequence or form (<see cref="PdfLogicalContent.Letters"/> and
    ///     <see cref="PdfLogicalContent.Text"/>).
    /// </summary>
    Text,

    /// <summary>
    ///     One drawn image (<see cref="PdfLogicalContent.Image"/>).
    /// </summary>
    Image,

    /// <summary>
    ///     One annotation (<see cref="PdfLogicalContent.Annotation"/>).
    /// </summary>
    Annotation,
}
