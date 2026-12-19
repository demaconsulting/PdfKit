namespace DemaConsulting.PdfKit;

/// <summary>
///     The backdrop query of the paint tracker: what lies behind most of a glyph.
/// </summary>
/// <remarks>
///     <para>
///         <b>The rule.</b> The background of a glyph is the paint that covers the largest share of its box: an opaque
///         solid fill of a known color, or the white of the page where nothing was painted. Paint is taken in paint
///         order, newest first, and each paint counts only for the part of the box that newer paints do not cover (the
///         area of the union of axis-aligned rectangles, exactly). Strokes are the exception: their color is not
///         recorded, so they are not a background; the area they paint inside the box is summed, and a total of more
///         than <see cref="StrokeShareLimit"/> of the box makes the background unknown, while a thinner stroke (a
///         hairline that crosses the text) is ignored. Paint whose color is not known (an image, a shading, a curved or
///         rotated or translucent fill) that covers more than <see cref="UnknownShareLimit"/> of the box makes the
///         background unknown; a smaller sliver is ignored like a hairline. The background must also cover more than
///         <see cref="BackgroundShareLimit"/> of the box, so a tie is unknown.
///     </para>
///     <para>
///         <b>Bounds.</b> The query reads the large records and the cells the box touches, at most
///         <see cref="PaintTracker.MaxProbesPerList"/> records of each list, stopping a list at a fill that contains
///         the whole box (older records lie beneath it); when the probe bound is reached before a list is decided, or
///         more than <see cref="MaxBackdropFills"/> fills overlap the box, the answer is unknown. Once a paint was
///         dropped (<see cref="PaintTracker.Overflowed"/>) every answer is unknown, because the dropped paint may lie
///         over any recorded fill. So the work of a query is bounded by a constant.
///     </para>
/// </remarks>
internal sealed partial class PaintTracker
{
    /// <summary>
    ///     The share of a glyph box that strokes may paint before the background is unknown (half).
    /// </summary>
    internal const double StrokeShareLimit = 0.5;

    /// <summary>
    ///     The share of a glyph box that paint of an unknown color may cover before the background is unknown (a tenth).
    /// </summary>
    internal const double UnknownShareLimit = 0.1;

    /// <summary>
    ///     The share of a glyph box that a background must cover more than (half).
    /// </summary>
    internal const double BackgroundShareLimit = 0.5;

    /// <summary>
    ///     The largest number of fills that may overlap a glyph box before the background is unknown.
    /// </summary>
    internal const int MaxBackdropFills = 16;

    /// <summary>
    ///     Finds what lies behind a glyph: the paints before the call, as recorded.
    /// </summary>
    /// <param name="glyph">The glyph's box in page space; it must have an area.</param>
    /// <param name="color">The color of the opaque solid fill that is the background, when the result is <see cref="BackdropKind.Solid"/>.</param>
    /// <returns>
    ///     <see cref="BackdropKind.Page"/> when the page's white shows through most of the box,
    ///     <see cref="BackdropKind.Solid"/> when an opaque solid fill of a known color covers most of it, and
    ///     <see cref="BackdropKind.Unknown"/> otherwise (see the class remarks), including when a bound was reached.
    /// </returns>
    internal BackdropKind FindBackdrop(PaintBox glyph, out ResolvedColor color)
    {
        color = default;

        // Paint dropped at a bound may lie over any recorded fill and over the glyph, so nothing recorded is a
        // reliable backdrop any more
        if (Overflowed || !glyph.HasArea || !TryGetCellRange(glyph, out var first, out var last) || CellCount(first, last) > MaxQueryCells)
        {
            return BackdropKind.Unknown;
        }

        // The records that overlap the box, over the large records and the cells the box touches
        List<int>? found = null;
        if (!CollectOverlaps(_large, glyph, ref found))
        {
            return BackdropKind.Unknown;
        }

        for (var row = first.Row; row <= last.Row; row++)
        {
            for (var column = first.Column; column <= last.Column; column++)
            {
                if (!CollectOverlaps(_cells[(row * GridSize) + column], glyph, ref found))
                {
                    return BackdropKind.Unknown;
                }
            }
        }

        if (found is null)
        {
            return BackdropKind.Page;
        }

        // Newest first; a record is in the list of each cell it touches
        found.Sort();
        found.Reverse();
        return Decide(found, glyph, out color);
    }

    /// <summary>
    ///     Decides the background from the records that overlap a glyph box.
    /// </summary>
    /// <param name="found">The indexes of the overlapping records, newest first, with duplicates.</param>
    /// <param name="glyph">The glyph's box.</param>
    /// <param name="color">The background color of a solid result.</param>
    /// <returns>The kind of background.</returns>
    private BackdropKind Decide(List<int> found, PaintBox glyph, out ResolvedColor color)
    {
        color = default;
        var glyphArea = glyph.Width * glyph.Height;

        // Paint older than the newest fill that contains the whole box lies beneath it and cannot show
        var floor = -1;
        foreach (var index in found)
        {
            if (_records[index].IsFill && _records[index].Box.Contains(glyph))
            {
                floor = index;
                break;
            }
        }

        // Strokes: their color is not known, so a thin one is ignored and a dominant one makes the background unknown
        var stroked = 0.0;
        var previous = -1;
        foreach (var index in found)
        {
            if (index < floor)
            {
                break;
            }

            if (index != previous && _records[index].Kind == RecordKind.Stroke)
            {
                stroked += GetStrokedArea(_records[index], glyph);
            }

            previous = index;
        }

        if (stroked > StrokeShareLimit * glyphArea)
        {
            return BackdropKind.Unknown;
        }

        // Fills, newest first: the share of the box each one shows, by the color it shows
        var covers = new List<PaintBox>();
        var shares = new List<(ResolvedColor Color, double Area)>();
        var unknown = 0.0;
        var covered = 0.0;
        var fills = 0;
        previous = -1;
        foreach (var index in found)
        {
            if (index < floor)
            {
                break;
            }

            var record = _records[index];
            if (index == previous || !record.IsFill)
            {
                continue;
            }

            previous = index;
            if (++fills > MaxBackdropFills)
            {
                return BackdropKind.Unknown;
            }

            var part = record.Box.Intersect(glyph);
            if (!part.HasArea)
            {
                continue;
            }

            covers.Add(part);
            var union = RectangleUnion.Area(covers);
            var share = union - covered;
            covered = union;
            if (share <= 0)
            {
                continue;
            }

            if (record.Kind == RecordKind.Solid && record.Color.HasRgb)
            {
                AddShare(shares, record.Color, share);
            }
            else
            {
                unknown += share;
            }
        }

        if (unknown > UnknownShareLimit * glyphArea)
        {
            return BackdropKind.Unknown;
        }

        // The page shows where no fill covers the box; the largest share must be a majority
        var page = Math.Max(0, glyphArea - covered);
        var best = (Color: default(ResolvedColor), Area: page);
        var isPage = true;
        foreach (var share in shares)
        {
            if (share.Area > best.Area)
            {
                best = share;
                isPage = false;
            }
        }

        if (best.Area <= BackgroundShareLimit * glyphArea)
        {
            return BackdropKind.Unknown;
        }

        if (isPage)
        {
            return BackdropKind.Page;
        }

        color = best.Color;
        return BackdropKind.Solid;
    }

    /// <summary>
    ///     Adds an area to the share of a color.
    /// </summary>
    /// <param name="shares">The shares by color.</param>
    /// <param name="color">The color.</param>
    /// <param name="area">The area.</param>
    private static void AddShare(List<(ResolvedColor Color, double Area)> shares, ResolvedColor color, double area)
    {
        for (var index = 0; index < shares.Count; index++)
        {
            var existing = shares[index].Color;
            if (existing.Matches(color, 0))
            {
                shares[index] = (existing, shares[index].Area + area);
                return;
            }
        }

        shares.Add((color, area));
    }

    /// <summary>
    ///     Computes the area a stroke record paints inside a glyph box.
    /// </summary>
    /// <param name="record">The stroke record.</param>
    /// <param name="glyph">The glyph's box.</param>
    /// <returns>The area: exact for a strip or a ring, else the estimate of the record.</returns>
    private static double GetStrokedArea(Record record, PaintBox glyph)
    {
        var inside = record.Box.Intersect(glyph);
        var insideArea = inside.HasArea ? inside.Width * inside.Height : 0;
        if (insideArea <= 0)
        {
            return 0;
        }

        if (record.Estimate is { } estimate)
        {
            return estimate.GetArea(glyph, insideArea);
        }

        var hole = record.Hole.HasArea ? record.Hole.Intersect(inside) : default;
        return insideArea - (hole.HasArea ? hole.Width * hole.Height : 0);
    }

    /// <summary>
    ///     Estimates the area that the stroke of a path that is not made of axis-aligned lines and rectangles paints
    ///     inside a box, from the line width and the length of the path inside the box.
    /// </summary>
    /// <remarks>
    ///     A path of at most <see cref="MaxSegments"/> pieces (a curve counts as the three pieces of its control
    ///     polygon, which is longer than the curve) is kept, and the area in a box is the line width times the length
    ///     of the pieces inside the box widened by half the line width, at most the area of the box: it is exact for a
    ///     straight line through the box and too large (so, on the safe side) for a line that only grazes it. A longer
    ///     path is estimated by its density, the width times its length over the area of its bounds widened by half the
    ///     width, and a thick one (wider than <see cref="ThickWidth"/> points) is taken to cover whatever lies in its
    ///     bounds. The estimate is cheap: its cost is bounded by the number of pieces.
    /// </remarks>
    private sealed class StrokeEstimate
    {
        /// <summary>
        ///     The largest number of straight pieces kept.
        /// </summary>
        internal const int MaxSegments = 16;

        /// <summary>
        ///     The line width, in points, above which a path of more than <see cref="MaxSegments"/> pieces is taken to
        ///     cover its bounds.
        /// </summary>
        internal const double ThickWidth = 2;

        /// <summary>
        ///     The line width on the page.
        /// </summary>
        private readonly double _width;

        /// <summary>
        ///     The pieces as x1, y1, x2, y2 in sequence; null when the path has more than <see cref="MaxSegments"/>.
        /// </summary>
        private readonly double[]? _pieces;

        /// <summary>
        ///     The share of the bounds that a path of many pieces paints, 0 to 1.
        /// </summary>
        private readonly double _density;

        /// <summary>
        ///     Initializes a new instance of the <see cref="StrokeEstimate"/> class.
        /// </summary>
        /// <param name="width">The line width on the page.</param>
        /// <param name="pieces">The pieces, or null.</param>
        /// <param name="density">The density used without pieces.</param>
        private StrokeEstimate(double width, double[]? pieces, double density)
        {
            _width = width;
            _pieces = pieces;
            _density = density;
        }

        /// <summary>
        ///     Creates the estimate for the stroke of a path.
        /// </summary>
        /// <param name="path">The path in page space.</param>
        /// <param name="width">The line width on the page.</param>
        /// <param name="bounds">The bounds of the path.</param>
        /// <returns>The estimate.</returns>
        internal static StrokeEstimate Create(PdfPath path, double width, PaintBox bounds)
        {
            var pieces = new List<double>();
            var count = 0;
            var length = 0.0;
            PdfPoint start = default;
            PdfPoint current = default;
            foreach (var segment in path.Segments)
            {
                switch (segment.Kind)
                {
                    case PdfPathSegmentKind.MoveTo:
                        start = segment.Point1;
                        current = start;
                        break;

                    case PdfPathSegmentKind.ClosePath:
                        Add(pieces, ref count, ref length, current, start);
                        current = start;
                        break;

                    case PdfPathSegmentKind.Rectangle:
                        Add(pieces, ref count, ref length, segment.Point1, segment.Point2);
                        Add(pieces, ref count, ref length, segment.Point2, segment.Point3);
                        Add(pieces, ref count, ref length, segment.Point3, segment.Point4);
                        Add(pieces, ref count, ref length, segment.Point4, segment.Point1);
                        start = segment.Point1;
                        current = start;
                        break;

                    default:
                        // A line, or a curve through the points of its control polygon
                        for (var index = 0; index < segment.PointCount; index++)
                        {
                            var point = segment.GetPoint(index);
                            Add(pieces, ref count, ref length, current, point);
                            current = point;
                        }

                        break;
                }
            }

            if (count <= MaxSegments)
            {
                return new StrokeEstimate(width, pieces.ToArray(), 0);
            }

            var tight = (bounds.Width + width) * (bounds.Height + width);
            var density = width > ThickWidth || tight <= 0 ? 1 : Math.Min(1, width * length / tight);
            return new StrokeEstimate(width, null, double.IsFinite(density) ? density : 1);
        }

        /// <summary>
        ///     Estimates the area the stroke paints inside a glyph box.
        /// </summary>
        /// <param name="glyph">The glyph's box.</param>
        /// <param name="insideArea">The area of the glyph box within the region of the record; the area never exceeds it.</param>
        /// <returns>The estimated area.</returns>
        internal double GetArea(PaintBox glyph, double insideArea)
        {
            if (_pieces is null)
            {
                return _density * insideArea;
            }

            var reach = _width / 2;
            var widened = new PaintBox(glyph.Left - reach, glyph.Bottom - reach, glyph.Right + reach, glyph.Top + reach);
            var length = 0.0;
            for (var index = 0; index + 3 < _pieces.Length; index += 4)
            {
                length += ClippedLength(_pieces[index], _pieces[index + 1], _pieces[index + 2], _pieces[index + 3], widened);
            }

            return Math.Min(insideArea, _width * length);
        }

        /// <summary>
        ///     Adds a piece: counts it, sums its length, and keeps it while the path is short.
        /// </summary>
        /// <param name="pieces">The pieces kept.</param>
        /// <param name="count">The number of pieces so far; updated.</param>
        /// <param name="length">The length so far; updated.</param>
        /// <param name="from">The start of the piece.</param>
        /// <param name="to">The end of the piece.</param>
        private static void Add(List<double> pieces, ref int count, ref double length, PdfPoint from, PdfPoint to)
        {
            count++;
            length += double.Hypot(to.X - from.X, to.Y - from.Y);
            if (count <= MaxSegments)
            {
                pieces.Add(from.X);
                pieces.Add(from.Y);
                pieces.Add(to.X);
                pieces.Add(to.Y);
            }
        }

        /// <summary>
        ///     Computes the length of the part of a line segment that lies inside a box (parametric line clipping).
        /// </summary>
        /// <param name="x1">The x coordinate of the start.</param>
        /// <param name="y1">The y coordinate of the start.</param>
        /// <param name="x2">The x coordinate of the end.</param>
        /// <param name="y2">The y coordinate of the end.</param>
        /// <param name="box">The box.</param>
        /// <returns>The length inside the box.</returns>
        private static double ClippedLength(double x1, double y1, double x2, double y2, PaintBox box)
        {
            var dx = x2 - x1;
            var dy = y2 - y1;
            Span<double> p = [-dx, dx, -dy, dy];
            Span<double> q = [x1 - box.Left, box.Right - x1, y1 - box.Bottom, box.Top - y1];
            var enter = 0.0;
            var leave = 1.0;
            for (var side = 0; side < 4; side++)
            {
                if (Math.Abs(p[side]) <= double.Epsilon)
                {
                    // Parallel to this side: outside when beyond it
                    if (q[side] < 0)
                    {
                        return 0;
                    }
                }
                else
                {
                    var t = q[side] / p[side];
                    if (p[side] < 0)
                    {
                        enter = Math.Max(enter, t);
                    }
                    else
                    {
                        leave = Math.Min(leave, t);
                    }
                }
            }

            return leave > enter ? (leave - enter) * double.Hypot(dx, dy) : 0;
        }
    }

    /// <summary>
    ///     Scans a list newest first for the records that overlap a box, down to a fill that contains the whole box.
    /// </summary>
    /// <param name="list">The indexes of the records, in paint order; may be null.</param>
    /// <param name="glyph">The box.</param>
    /// <param name="found">Receives the indexes of the overlapping records (created on first use).</param>
    /// <returns><see langword="false"/> when the probe bound was reached before the list was decided.</returns>
    private bool CollectOverlaps(List<int>? list, PaintBox glyph, ref List<int>? found)
    {
        if (list is null)
        {
            return true;
        }

        var probes = 0;
        for (var position = list.Count - 1; position >= 0; position--)
        {
            if (++probes > MaxProbesPerList)
            {
                Probes += probes - 1;
                return false;
            }

            var index = list[position];
            var record = _records[index];
            if (!record.PaintsOver(glyph))
            {
                continue;
            }

            (found ??= []).Add(index);

            // Older records than a fill that contains the box lie beneath it
            if (record.IsFill && record.Box.Contains(glyph))
            {
                break;
            }
        }

        Probes += probes;
        return true;
    }
}
