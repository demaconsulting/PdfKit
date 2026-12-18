namespace DemaConsulting.PdfKit.Layout;

/// <summary>
///     A horizontal or vertical line segment a page draws (a stroked line, a rectangle edge, or a thin filled
///     rectangle), in display space.
/// </summary>
/// <param name="Position">The coordinate across the line: the y of a horizontal ruling, the x of a vertical one.</param>
/// <param name="Start">The smaller coordinate along the line.</param>
/// <param name="End">The larger coordinate along the line.</param>
/// <param name="Thickness">The thickness of the drawn line or rectangle.</param>
/// <param name="IsFilled">Whether the ruling is a filled rectangle rather than a stroked line.</param>
internal readonly record struct Ruling(double Position, double Start, double End, double Thickness, bool IsFilled);

/// <summary>
///     The axis-aligned ruling candidates of a page, split by direction.
/// </summary>
/// <param name="Horizontal">The horizontal rulings.</param>
/// <param name="Vertical">The vertical rulings.</param>
/// <param name="IsTruncated">Whether the page had more candidates than the limit and the rest were left out.</param>
internal sealed record PageRulings(IReadOnlyList<Ruling> Horizontal, IReadOnlyList<Ruling> Vertical, bool IsTruncated)
{
    /// <summary>
    ///     Gets the rulings of a page that draws none.
    /// </summary>
    public static PageRulings None { get; } = new([], [], false);

    /// <summary>
    ///     Gets the width of the page in display space, or 0 when unknown.
    /// </summary>
    public double PageWidth { get; init; }

    /// <summary>
    ///     Gets the height of the page in display space, or 0 when unknown.
    /// </summary>
    public double PageHeight { get; init; }
}

/// <summary>
///     A content device that collects the axis-aligned lines a page draws, the input of ruled table detection.
/// </summary>
/// <remarks>
///     <para>
///         Only what a table can be ruled with is kept: the straight segments of stroked paths (a <c>m</c> and
///         <c>l</c> that run horizontally or vertically to within <see cref="AxisTolerance"/> points), the four edges
///         of a stroked rectangle, and filled rectangles no thicker than the maximum thickness the caller gives (the
///         ruled table detection passes <see cref="PdfGeometricRegionOptions.MaxRulingThicknessRatio"/> times the body
///         font size, so no rectangle that option accepts is dropped here) that are at least twice as long as thick (a
///         thin rectangle is how many producers draw a rule). Curves, slanted
///         lines, large filled rectangles (cell backgrounds), colors, and dash patterns are ignored; paths in
///         optional content that is off or clipped away entirely are skipped. Everything is in display space, so a
///         rotated page gives the same rulings as the upright page.
///     </para>
///     <para>
///         The work is bounded: at most the given number of candidates is kept (the run then stops and the result is
///         flagged truncated), and the interpreter's own limits apply. An instance serves one page and is not shared
///         between threads.
///     </para>
/// </remarks>
internal sealed class RulingCollector : PdfContentDevice
{
    /// <summary>
    ///     The largest deviation from the axis, in points, of a line that is taken for horizontal or vertical.
    /// </summary>
    internal const double AxisTolerance = 0.25;

    /// <summary>
    ///     The largest thickness, in points, of a filled rectangle that is collected as a ruling when the caller gives
    ///     no other maximum; with the default <see cref="PdfGeometricRegionOptions.MaxRulingThicknessRatio"/> it is the
    ///     thickness of a 20-point body font.
    /// </summary>
    internal const double DefaultMaxFilledThickness = 6.0;

    /// <summary>
    ///     The thickness assumed for a stroke of line width 0, which a renderer draws one device pixel wide.
    /// </summary>
    private const double HairlineThickness = 0.5;

    /// <summary>
    ///     The transformation from page space to display space.
    /// </summary>
    private readonly PdfMatrix _display;

    /// <summary>
    ///     The largest number of candidates kept.
    /// </summary>
    private readonly int _limit;

    /// <summary>
    ///     The largest thickness of a filled rectangle that is collected.
    /// </summary>
    private readonly double _maxFilledThickness;

    /// <summary>
    ///     The horizontal candidates.
    /// </summary>
    private readonly List<Ruling> _horizontal = [];

    /// <summary>
    ///     The vertical candidates.
    /// </summary>
    private readonly List<Ruling> _vertical = [];

    /// <summary>
    ///     Initializes a new instance of the <see cref="RulingCollector"/> class.
    /// </summary>
    /// <param name="page">The page whose display transformation maps the paths.</param>
    /// <param name="limit">The largest number of candidates kept; at least 1.</param>
    /// <param name="maxFilledThickness">The largest thickness of a filled rectangle that is collected.</param>
    private RulingCollector(PdfPage page, int limit, double maxFilledThickness)
    {
        _display = page.DisplayTransform;
        _limit = limit;
        _maxFilledThickness = maxFilledThickness;
    }

    /// <summary>
    ///     Gets a value indicating whether a candidate was left out because of the limit.
    /// </summary>
    private bool IsTruncated { get; set; }

    /// <summary>
    ///     Collects the rulings of a page by running its content through the interpreter.
    /// </summary>
    /// <param name="page">The page.</param>
    /// <param name="limit">The largest number of candidates kept.</param>
    /// <param name="optionalContent">The optional content context, or null for the document's default configuration.</param>
    /// <param name="cancellationToken">The token that cancels the pass.</param>
    /// <param name="maxFilledThickness">The largest thickness, in points, of a filled rectangle that is collected as a ruling.</param>
    /// <returns>The rulings of the page.</returns>
    /// <exception cref="OperationCanceledException">Thrown when the token is cancelled.</exception>
    public static PageRulings Collect(
        PdfPage page,
        int limit,
        PdfOptionalContentContext? optionalContent,
        CancellationToken cancellationToken,
        double maxFilledThickness = DefaultMaxFilledThickness)
    {
        var collector = new RulingCollector(page, limit, maxFilledThickness);
        var options = new PdfInterpreterOptions { ReportOperations = false, OptionalContent = optionalContent };
        new PdfContentInterpreter(collector, options).Run(page, PdfMatrix.Identity, cancellationToken);
        return new PageRulings(collector._horizontal, collector._vertical, collector.IsTruncated)
        {
            PageWidth = page.DisplayWidth,
            PageHeight = page.DisplayHeight,
        };
    }

    /// <inheritdoc/>
    public override void PaintPath(in PdfPathEvent e)
    {
        if (e.IsOptionalContentHidden || e.State.IsClipEmpty || (!e.IsFilled && !e.IsStroked))
        {
            return;
        }

        var thickness = e.IsStroked ? StrokeThickness(e.State) : 0.0;
        var current = (X: 0.0, Y: 0.0);
        var start = current;
        foreach (var segment in e.Path.Segments)
        {
            if (IsTruncated)
            {
                return;
            }

            switch (segment.Kind)
            {
                case PdfPathSegmentKind.MoveTo:
                    current = start = Display(segment.Point1);
                    break;
                case PdfPathSegmentKind.LineTo:
                    var target = Display(segment.Point1);
                    AddStroke(e.IsStroked, current, target, thickness);
                    current = target;
                    break;
                case PdfPathSegmentKind.ClosePath:
                    AddStroke(e.IsStroked, current, start, thickness);
                    current = start;
                    break;
                case PdfPathSegmentKind.CurveTo:
                    current = Display(segment.Point3);
                    break;
                default:
                    AddRectangle(segment, e, thickness);
                    break;
            }
        }
    }

    /// <summary>
    ///     Maps a page-space point to display space.
    /// </summary>
    /// <param name="point">The point.</param>
    /// <returns>The display point.</returns>
    private PdfPoint Display(PdfPoint point) => _display.Transform(point.X, point.Y);

    /// <summary>
    ///     Computes the displayed thickness of a stroke.
    /// </summary>
    /// <param name="state">The graphics state of the painted path.</param>
    /// <returns>The line width scaled by the transformations, in display points.</returns>
    private double StrokeThickness(PdfGraphicsState state)
    {
        var matrix = state.Transform;
        var scale = Math.Sqrt(Math.Abs((matrix.A * matrix.D) - (matrix.B * matrix.C)));
        var display = Math.Sqrt(Math.Abs((_display.A * _display.D) - (_display.B * _display.C)));
        var width = state.LineWidth * scale * display;
        return width > 0.0 ? width : HairlineThickness;
    }

    /// <summary>
    ///     Adds the line between two points of a stroked path when it is horizontal or vertical.
    /// </summary>
    /// <param name="isStroked">Whether the path is stroked; a filled-only path adds no line.</param>
    /// <param name="from">The start point.</param>
    /// <param name="to">The end point.</param>
    /// <param name="thickness">The thickness of the stroke.</param>
    private void AddStroke(bool isStroked, PdfPoint from, PdfPoint to, double thickness)
    {
        if (!isStroked)
        {
            return;
        }

        var dx = Math.Abs(to.X - from.X);
        var dy = Math.Abs(to.Y - from.Y);
        if (dy <= AxisTolerance && dx > AxisTolerance)
        {
            Add(_horizontal, new Ruling((from.Y + to.Y) / 2.0, Math.Min(from.X, to.X), Math.Max(from.X, to.X), thickness, false));
        }
        else if (dx <= AxisTolerance && dy > AxisTolerance)
        {
            Add(_vertical, new Ruling((from.X + to.X) / 2.0, Math.Min(from.Y, to.Y), Math.Max(from.Y, to.Y), thickness, false));
        }
    }

    /// <summary>
    ///     Adds the edges of a stroked rectangle, or the ruling a thin filled rectangle is.
    /// </summary>
    /// <param name="segment">The rectangle segment.</param>
    /// <param name="e">The painted path.</param>
    /// <param name="thickness">The thickness of the stroke.</param>
    private void AddRectangle(PdfPathSegment segment, in PdfPathEvent e, double thickness)
    {
        var corners = new[] { Display(segment.Point1), Display(segment.Point2), Display(segment.Point3), Display(segment.Point4) };
        var left = corners.Min(corner => corner.X);
        var right = corners.Max(corner => corner.X);
        var top = corners.Min(corner => corner.Y);
        var bottom = corners.Max(corner => corner.Y);

        // A rotated or sheared rectangle has no horizontal and vertical edges
        if (corners.Any(corner => Math.Min(corner.X - left, right - corner.X) > AxisTolerance || Math.Min(corner.Y - top, bottom - corner.Y) > AxisTolerance))
        {
            return;
        }

        var (width, height) = (right - left, bottom - top);
        if (e.IsStroked)
        {
            AddStroke(true, (left, top), (right, top), thickness);
            AddStroke(true, (left, bottom), (right, bottom), thickness);
            AddStroke(true, (left, top), (left, bottom), thickness);
            AddStroke(true, (right, top), (right, bottom), thickness);
            return;
        }

        // A filled rectangle is a rule when it is thin and long
        var (shorter, longer) = (Math.Min(width, height), Math.Max(width, height));
        if (shorter > _maxFilledThickness || longer < 2.0 * shorter || longer <= AxisTolerance)
        {
            return;
        }

        if (height <= width)
        {
            Add(_horizontal, new Ruling((top + bottom) / 2.0, left, right, height, true));
        }
        else
        {
            Add(_vertical, new Ruling((left + right) / 2.0, top, bottom, width, true));
        }
    }

    /// <summary>
    ///     Adds a candidate, or flags the truncation and stops the run when the limit is reached.
    /// </summary>
    /// <param name="list">The list of the candidate's direction.</param>
    /// <param name="ruling">The candidate.</param>
    private void Add(List<Ruling> list, Ruling ruling)
    {
        if (_horizontal.Count + _vertical.Count >= _limit)
        {
            IsTruncated = true;
            RequestStop();
            return;
        }

        list.Add(ruling);
    }
}
