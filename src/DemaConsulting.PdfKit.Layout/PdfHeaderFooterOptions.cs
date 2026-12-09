namespace DemaConsulting.PdfKit.Layout;

/// <summary>
///     The options of header and footer detection: how blocks repeating across pages are found.
/// </summary>
/// <remarks>
///     <para>
///         The defaults follow Klampfl et al. (2014): the first five blocks from each page edge are candidates, and
///         documents of more than three pages are also compared with the pages two away, so headers and footers that
///         alternate between odd and even pages are found. The default threshold is 0.5 rather than the 0.25 of the
///         paper: the normalized edit similarity of the first 64 characters of two unrelated English paragraphs is
///         about 0.23 on average, so with 0.25 body paragraphs that start at the same place on consecutive pages are
///         taken for decorations, while true running headers, footers, and page numbers score 0.6 to 1.
///     </para>
///     <para>
///         An immutable record; use a <c>with</c> expression to change a value. Values are checked when the options
///         are used: <see cref="CandidatesPerEdge"/> must be in [1, 100], <see cref="Threshold"/> in [0, 1), and
///         <see cref="MaxCompareLength"/> in [1, 4096]. Safe to share between threads.
///     </para>
/// </remarks>
public sealed record PdfHeaderFooterOptions
{
    /// <summary>
    ///     Gets the default options.
    /// </summary>
    public static PdfHeaderFooterOptions Default { get; } = new();

    /// <summary>
    ///     Gets the number of blocks taken from each edge of a page (top, bottom, left, right) as candidates and
    ///     compared with the blocks of the other pages. Default 5.
    /// </summary>
    public int CandidatesPerEdge { get; init; } = 5;

    /// <summary>
    ///     Gets the score a candidate must exceed to be a decoration. Default 0.5 (see the class remarks).
    /// </summary>
    public double Threshold { get; init; } = 0.5;

    /// <summary>
    ///     Gets a value indicating whether documents of more than three pages are also compared with the pages two
    ///     away (same parity), which finds headers and footers that alternate between odd and even pages. Default true.
    /// </summary>
    public bool UseParity { get; init; } = true;

    /// <summary>
    ///     Gets the number of leading characters of two texts compared, which bounds the comparison work. Default 64.
    /// </summary>
    public int MaxCompareLength { get; init; } = 64;

    /// <summary>
    ///     Checks that every value is usable.
    /// </summary>
    /// <exception cref="ArgumentOutOfRangeException">Thrown when a value is out of its documented range.</exception>
    internal void Validate()
    {
        LayoutGeometry.RequireOption(CandidatesPerEdge is >= 1 and <= 100, CandidatesPerEdge, nameof(CandidatesPerEdge), "The candidates per edge must be in [1, 100].");
        LayoutGeometry.RequireOption(double.IsFinite(Threshold) && Threshold >= 0.0 && Threshold < 1.0, Threshold, nameof(Threshold), "The threshold must be in [0, 1).");
        LayoutGeometry.RequireOption(MaxCompareLength is >= 1 and <= 4096, MaxCompareLength, nameof(MaxCompareLength), "The compare length must be in [1, 4096].");
    }
}
