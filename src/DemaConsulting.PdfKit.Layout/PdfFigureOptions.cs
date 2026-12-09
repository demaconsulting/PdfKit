namespace DemaConsulting.PdfKit.Layout;

/// <summary>
///     The options of figure detection: which drawn images become figures of the reading order.
/// </summary>
/// <remarks>
///     <para>
///         A page draws many images that are not content: bullets, icons, rules, and logos too small to be figures,
///         and backgrounds behind the whole page or behind a box of text. The defaults keep an image as a figure when
///         its smaller side is at least two body-text lines high (twice the body font size), it covers less than 80 %
///         of the page, and text covers less than half of its area. Sizes are ratios of the page's body font size, so
///         the same options work at any scale.
///     </para>
///     <para>
///         An immutable record; use a <c>with</c> expression to change a value. Values are checked when the options
///         are used: <see cref="MinSizeRatio"/> must be finite and greater than 0, and the area ratios in (0, 1]. Safe
///         to share between threads.
///     </para>
/// </remarks>
public sealed record PdfFigureOptions
{
    /// <summary>
    ///     Gets the default options.
    /// </summary>
    public static PdfFigureOptions Default { get; } = new();

    /// <summary>
    ///     Gets the smallest width and height of a figure, as a ratio of the page's body font size. Default 2.0: a
    ///     bullet, an inline icon, or a rule (thin in one direction) is smaller and is left out as decoration.
    /// </summary>
    public double MinSizeRatio { get; init; } = 2.0;

    /// <summary>
    ///     Gets the largest part of the page area a figure may cover; a larger image is a page background (a scanned
    ///     page image, a watermark, or a colored page) and is left out. Default 0.8; must be in (0, 1].
    /// </summary>
    public double MaxPageAreaRatio { get; init; } = 0.8;

    /// <summary>
    ///     Gets the largest part of a figure's area that text blocks lying inside it may cover; with more text the
    ///     image is a background behind that text (a shaded box or a sidebar) and is left out, while a chart with a
    ///     few labels stays a figure. Default 0.5; must be in (0, 1].
    /// </summary>
    public double MaxTextCoverage { get; init; } = 0.5;

    /// <summary>
    ///     Checks that every value is usable.
    /// </summary>
    /// <exception cref="ArgumentOutOfRangeException">Thrown when a value is out of its documented range.</exception>
    internal void Validate()
    {
        LayoutGeometry.RequirePositive(MinSizeRatio, nameof(MinSizeRatio));
        LayoutGeometry.RequirePositive(MaxPageAreaRatio, nameof(MaxPageAreaRatio));
        LayoutGeometry.RequireOption(MaxPageAreaRatio <= 1.0, MaxPageAreaRatio, nameof(MaxPageAreaRatio), "The page area ratio must be at most 1.");
        LayoutGeometry.RequirePositive(MaxTextCoverage, nameof(MaxTextCoverage));
        LayoutGeometry.RequireOption(MaxTextCoverage <= 1.0, MaxTextCoverage, nameof(MaxTextCoverage), "The text coverage must be at most 1.");
    }
}
