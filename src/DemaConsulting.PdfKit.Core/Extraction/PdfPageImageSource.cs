namespace DemaConsulting.PdfKit;

/// <summary>
///     Where an image found by <see cref="PdfImageExtractor"/> is stored.
/// </summary>
public enum PdfPageImageSource
{
    /// <summary>
    ///     An image XObject: a stream named in the resources and drawn by <c>Do</c>.
    /// </summary>
    XObject,

    /// <summary>
    ///     An inline image: the data written in the content itself between <c>BI</c>, <c>ID</c>, and <c>EI</c>.
    /// </summary>
    Inline,
}
