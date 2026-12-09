namespace DemaConsulting.PdfKit.Layout;

/// <summary>
///     Why figure detection leaves an image out of the reading order, or <see cref="None"/> when it keeps it.
/// </summary>
internal enum FigureExclusion
{
    /// <summary>The image is a figure.</summary>
    None,

    /// <summary>The image is not drawn, or has no display bounds.</summary>
    NotDrawn,

    /// <summary>The image is drawn inside an <c>/Artifact</c> marked-content sequence and artifacts are honored.</summary>
    Artifact,

    /// <summary>The image lies entirely outside the page.</summary>
    OffPage,

    /// <summary>The image's width or height is below the minimum figure size (a bullet, icon, or rule).</summary>
    TooSmall,

    /// <summary>The image covers too much of the page (a page background).</summary>
    Background,

    /// <summary>Text blocks cover too much of the image (a background behind text).</summary>
    TextBackground,
}
