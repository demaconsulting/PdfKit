namespace DemaConsulting.PdfKit.Layout;

/// <summary>
///     The kind of a page decoration: content that repeats from page to page or is marked as an artifact, and is
///     kept out of the page's reading order.
/// </summary>
public enum PdfLayoutDecorationKind
{
    /// <summary>A running header near the top of the page.</summary>
    Header,

    /// <summary>A running footer near the bottom of the page.</summary>
    Footer,

    /// <summary>A page number, such as "3", "iv", "Page 3", "3 of 10", or "- 3 -".</summary>
    PageNumber,

    /// <summary>Repeating text in the left or right margin, such as a running side title or a stamp.</summary>
    Margin,

    /// <summary>Content the page marks as an <c>/Artifact</c> that is neither a header, a footer, nor a page number.</summary>
    Artifact,
}
