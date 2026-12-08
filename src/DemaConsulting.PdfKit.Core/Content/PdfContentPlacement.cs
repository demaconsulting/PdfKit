namespace DemaConsulting.PdfKit;

/// <summary>
///     Where new content goes on a page that already has content.
/// </summary>
public enum PdfContentPlacement
{
    /// <summary>
    ///     Keep the existing content and draw the new content after it, on top. When the page has content, it is
    ///     wrapped in <c>q</c> and <c>Q</c> so the new content starts from the default graphics state.
    /// </summary>
    Append,

    /// <summary>
    ///     Discard the existing content and use only the new content.
    /// </summary>
    Replace,
}
