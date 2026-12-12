namespace DemaConsulting.PdfKit;

/// <summary>
///     The geometry behind the text-under-region helpers: tests a letter's glyph box against a convex region
///     according to a <see cref="PdfOverlapRule"/>, and joins selected letters into text.
/// </summary>
/// <remarks>
///     <para>
///         Everything works on quadrilaterals in one space (page space for letters and annotations, display space is
///         mapped to page space first), so rotated glyph boxes and rotated highlights are handled exactly: the region is
///         a convex polygon, the glyph box is clipped against it (Sutherland-Hodgman) and the areas are compared. A
///         region whose four corners do not form a convex quadrilateral (a twisted or dented <c>/QuadPoints</c> entry)
///         is replaced by its axis-aligned bounds, and a region without area selects nothing. Each test costs a
///         constant number of operations, so a selection costs the number of letters times the number of regions.
///     </para>
///     <para>
///         Static and pure, so it is thread-safe.
///     </para>
/// </remarks>
internal static class PdfRegionGeometry
{
    /// <summary>
    ///     The relative tolerance of area comparisons.
    /// </summary>
    private const double AreaTolerance = 1e-9;

    /// <summary>
    ///     The absolute distance tolerance, in the units of the space, of containment tests.
    /// </summary>
    private const double DistanceTolerance = 1e-9;

    /// <summary>
    ///     The gap, as a fraction of the point size, between the end of one letter and the start of the next along the
    ///     baseline above which a space is inserted.
    /// </summary>
    private const double GapRatio = 0.2;

    /// <summary>
    ///     The distance across the baseline, as a fraction of the point size, above which two letters are on different
    ///     lines.
    /// </summary>
    private const double LineRatio = 0.5;

    /// <summary>
    ///     Prepares a region: its corners as a convex polygon in counterclockwise order.
    /// </summary>
    /// <param name="region">The region.</param>
    /// <returns>The convex polygon, or an empty array when the region has no area.</returns>
    internal static (double X, double Y)[] Prepare(PdfQuadrilateral region)
    {
        var corners = Corners(region);
        var area = SignedArea(corners);

        // A twisted or dented quadrilateral has no single outline (a bow tie even has no signed area); use its
        // bounds instead
        if (!IsConvex(corners))
        {
            var bounds = region.GetBounds();
            if (bounds.Width <= 0.0 || bounds.Height <= 0.0)
            {
                return [];
            }

            return [(bounds.Left, bounds.Bottom), (bounds.Right, bounds.Bottom), (bounds.Right, bounds.Top), (bounds.Left, bounds.Top)];
        }

        if (Math.Abs(area) <= 0.0)
        {
            return [];
        }

        // Counterclockwise, so that the inside is on the left of every edge
        return area < 0.0 ? [corners[3], corners[2], corners[1], corners[0]] : corners;
    }

    /// <summary>
    ///     Decides whether a glyph box is in a prepared region by a rule.
    /// </summary>
    /// <param name="target">The glyph box.</param>
    /// <param name="region">The prepared region (<see cref="Prepare"/>).</param>
    /// <param name="rule">The rule.</param>
    /// <returns><see langword="true"/> when the rule selects the glyph box.</returns>
    internal static bool Matches(PdfQuadrilateral target, (double X, double Y)[] region, PdfOverlapRule rule)
    {
        if (region.Length == 0)
        {
            return false;
        }

        var corners = Corners(target);
        var area = Math.Abs(SignedArea(corners));
        if (rule == PdfOverlapRule.Center || area <= 0.0)
        {
            var center = ((corners[0].X + corners[1].X + corners[2].X + corners[3].X) / 4.0, (corners[0].Y + corners[1].Y + corners[2].Y + corners[3].Y) / 4.0);
            return Contains(region, center);
        }

        var shared = Math.Abs(SignedArea(Clip(corners, region)));
        return rule switch
        {
            PdfOverlapRule.HalfArea => shared >= area * (0.5 - AreaTolerance),
            PdfOverlapRule.Any => shared > area * AreaTolerance,
            PdfOverlapRule.Contained => shared >= area * (1.0 - AreaTolerance),
            _ => throw new ArgumentOutOfRangeException(nameof(rule), rule, "The overlap rule is not defined."),
        };
    }

    /// <summary>
    ///     Decides whether a letter is in any of the regions.
    /// </summary>
    /// <param name="letter">The letter.</param>
    /// <param name="regions">The prepared regions.</param>
    /// <param name="rule">The rule.</param>
    /// <returns><see langword="true"/> when the rule selects the letter for some region.</returns>
    internal static bool MatchesAny(PdfLetter letter, IReadOnlyList<(double X, double Y)[]> regions, PdfOverlapRule rule) =>
        regions.Any(region => Matches(letter.Quad, region, rule));

    /// <summary>
    ///     Prepares a list of regions.
    /// </summary>
    /// <param name="regions">The regions; must not be null.</param>
    /// <returns>The prepared regions.</returns>
    /// <exception cref="ArgumentNullException">Thrown when <paramref name="regions"/> is null.</exception>
    internal static List<(double X, double Y)[]> PrepareAll(IReadOnlyList<PdfQuadrilateral> regions)
    {
        ArgumentNullException.ThrowIfNull(regions);
        var prepared = new List<(double X, double Y)[]>(regions.Count);
        foreach (var region in regions)
        {
            prepared.Add(Prepare(region));
        }

        return prepared;
    }

    /// <summary>
    ///     Validates a rule.
    /// </summary>
    /// <param name="rule">The rule.</param>
    /// <exception cref="ArgumentOutOfRangeException">Thrown when the rule is not defined.</exception>
    internal static void RequireRule(PdfOverlapRule rule)
    {
        if (!Enum.IsDefined(rule))
        {
            throw new ArgumentOutOfRangeException(nameof(rule), rule, "The overlap rule is not defined.");
        }
    }

    /// <summary>
    ///     Maps a display-space rectangle back to the page-space quadrilateral it shows.
    /// </summary>
    /// <param name="transform">The page's display transformation.</param>
    /// <param name="region">The display-space region.</param>
    /// <returns>The page-space quadrilateral; <see langword="null"/> when the transformation cannot be inverted.</returns>
    internal static PdfQuadrilateral? ToPageSpace(PdfMatrix transform, PdfDisplayRectangle region)
    {
        if (!transform.TryInvert(out var inverse))
        {
            return null;
        }

        var corners = new[]
        {
            inverse.Transform(region.X, region.Bottom),
            inverse.Transform(region.Right, region.Bottom),
            inverse.Transform(region.Right, region.Y),
            inverse.Transform(region.X, region.Y),
        };
        return corners.All(corner => double.IsFinite(corner.X) && double.IsFinite(corner.Y))
            ? new PdfQuadrilateral(corners[0], corners[1], corners[2], corners[3])
            : null;
    }

    /// <summary>
    ///     Joins letters into text: each letter's text (or <paramref name="unmapped"/> when it has none), with a space
    ///     where the geometry shows a gap or a line break and the text has none.
    /// </summary>
    /// <remarks>
    ///     Two consecutive letters are separated by a space when the second starts more than 0.2 of a point size after
    ///     the end of the first along the first's baseline, or lies more than half a point size away from its
    ///     baseline (another line), unless one of them already is or starts or ends with white space. Letters of
    ///     vertical fonts are joined as they are.
    /// </remarks>
    /// <param name="letters">The letters in the order to join them.</param>
    /// <param name="unmapped">The text of a letter without Unicode text.</param>
    /// <returns>The text.</returns>
    internal static string JoinLetters(IReadOnlyList<PdfLetter> letters, string unmapped)
    {
        var text = new System.Text.StringBuilder();
        PdfLetter? previous = null;
        foreach (var letter in letters)
        {
            var current = letter.Text ?? unmapped;
            if (previous is not null && text.Length > 0 && current.Length > 0 && !char.IsWhiteSpace(text[^1]) && !char.IsWhiteSpace(current[0]) && IsGap(previous, letter))
            {
                text.Append(' ');
            }

            text.Append(current);
            if (current.Length > 0)
            {
                previous = letter;
            }
        }

        return text.ToString();
    }

    /// <summary>
    ///     Selects the letters of the page's own content under an annotation: those in its quadrilaterals, or in its
    ///     rectangle when it has none.
    /// </summary>
    /// <param name="text">The text of the page; must not be null.</param>
    /// <param name="quadPoints">The annotation's quadrilaterals; may be empty.</param>
    /// <param name="rectangle">The annotation's rectangle.</param>
    /// <param name="rule">The overlap rule.</param>
    /// <returns>The letters in content order, without those of annotation appearances.</returns>
    /// <exception cref="ArgumentNullException">Thrown when <paramref name="text"/> is null.</exception>
    internal static IReadOnlyList<PdfLetter> SelectUnder(PdfPageText text, IReadOnlyList<PdfQuadrilateral> quadPoints, PdfRectangle rectangle, PdfOverlapRule rule)
    {
        ArgumentNullException.ThrowIfNull(text);
        IReadOnlyList<PdfQuadrilateral> regions = quadPoints.Count > 0 ? quadPoints : [PdfQuadrilateral.FromRectangle(rectangle, PdfMatrix.Identity)];
        return [.. text.GetLettersIn(regions, rule).Where(letter => letter.SourceAnnotation is null)];
    }

    /// <summary>
    ///     Gets the corners of a quadrilateral in order around its outline.
    /// </summary>
    /// <param name="quadrilateral">The quadrilateral.</param>
    /// <returns>The four corners.</returns>
    private static (double X, double Y)[] Corners(PdfQuadrilateral quadrilateral) =>
        [quadrilateral.BottomLeft, quadrilateral.BottomRight, quadrilateral.TopRight, quadrilateral.TopLeft];

    /// <summary>
    ///     Computes the signed area of a polygon (positive when counterclockwise).
    /// </summary>
    /// <param name="polygon">The polygon.</param>
    /// <returns>The signed area; 0 for fewer than three points.</returns>
    private static double SignedArea(IReadOnlyList<(double X, double Y)> polygon)
    {
        var sum = 0.0;
        for (var index = 0; index < polygon.Count; index++)
        {
            var (x1, y1) = polygon[index];
            var (x2, y2) = polygon[(index + 1) % polygon.Count];
            sum += (x1 * y2) - (x2 * y1);
        }

        return sum / 2.0;
    }

    /// <summary>
    ///     Decides whether a four-cornered outline is convex: every turn goes the same way.
    /// </summary>
    /// <param name="corners">The corners in order.</param>
    /// <returns><see langword="true"/> when no two turns go opposite ways.</returns>
    private static bool IsConvex((double X, double Y)[] corners)
    {
        var positive = false;
        var negative = false;
        for (var index = 0; index < corners.Length; index++)
        {
            var a = corners[index];
            var b = corners[(index + 1) % corners.Length];
            var c = corners[(index + 2) % corners.Length];
            var cross = ((b.X - a.X) * (c.Y - b.Y)) - ((b.Y - a.Y) * (c.X - b.X));
            positive |= cross > 0.0;
            negative |= cross < 0.0;
        }

        return !(positive && negative);
    }

    /// <summary>
    ///     Decides whether a point lies in a convex counterclockwise polygon, its boundary included.
    /// </summary>
    /// <param name="polygon">The polygon.</param>
    /// <param name="point">The point.</param>
    /// <returns><see langword="true"/> when the point is on the left of (or on) every edge.</returns>
    private static bool Contains((double X, double Y)[] polygon, (double X, double Y) point)
    {
        for (var index = 0; index < polygon.Length; index++)
        {
            var a = polygon[index];
            var b = polygon[(index + 1) % polygon.Length];
            var length = Math.Sqrt(((b.X - a.X) * (b.X - a.X)) + ((b.Y - a.Y) * (b.Y - a.Y)));
            var cross = ((b.X - a.X) * (point.Y - a.Y)) - ((b.Y - a.Y) * (point.X - a.X));
            if (cross < -DistanceTolerance * Math.Max(1.0, length))
            {
                return false;
            }
        }

        return true;
    }

    /// <summary>
    ///     Clips a polygon to a convex counterclockwise polygon (Sutherland-Hodgman).
    /// </summary>
    /// <param name="subject">The polygon to clip.</param>
    /// <param name="clip">The convex clip polygon.</param>
    /// <returns>The part of the subject inside the clip polygon; empty when none.</returns>
    private static List<(double X, double Y)> Clip(IEnumerable<(double X, double Y)> subject, (double X, double Y)[] clip)
    {
        var output = subject.ToList();
        for (var index = 0; index < clip.Length && output.Count > 0; index++)
        {
            var a = clip[index];
            var b = clip[(index + 1) % clip.Length];
            var input = output;
            output = [];
            var previous = input[^1];
            foreach (var current in input)
            {
                var previousSide = Side(a, b, previous);
                var currentSide = Side(a, b, current);
                if (currentSide >= 0.0)
                {
                    if (previousSide < 0.0)
                    {
                        output.Add(Intersect(previous, current, previousSide, currentSide));
                    }

                    output.Add(current);
                }
                else if (previousSide >= 0.0)
                {
                    output.Add(Intersect(previous, current, previousSide, currentSide));
                }

                previous = current;
            }
        }

        return output;
    }

    /// <summary>
    ///     Computes on which side of the directed line from <paramref name="a"/> to <paramref name="b"/> a point lies.
    /// </summary>
    /// <param name="a">The start of the line.</param>
    /// <param name="b">The end of the line.</param>
    /// <param name="point">The point.</param>
    /// <returns>Positive on the left, negative on the right, 0 on the line.</returns>
    private static double Side((double X, double Y) a, (double X, double Y) b, (double X, double Y) point) =>
        ((b.X - a.X) * (point.Y - a.Y)) - ((b.Y - a.Y) * (point.X - a.X));

    /// <summary>
    ///     Computes where a segment crosses a line, given the sides of its ends.
    /// </summary>
    /// <param name="from">The start of the segment.</param>
    /// <param name="to">The end of the segment.</param>
    /// <param name="fromSide">The side value of the start.</param>
    /// <param name="toSide">The side value of the end.</param>
    /// <returns>The crossing point.</returns>
    private static (double X, double Y) Intersect((double X, double Y) from, (double X, double Y) to, double fromSide, double toSide)
    {
        var t = fromSide / (fromSide - toSide);
        return (from.X + (t * (to.X - from.X)), from.Y + (t * (to.Y - from.Y)));
    }

    /// <summary>
    ///     Decides whether a space belongs between two consecutive letters of a selection.
    /// </summary>
    /// <param name="previous">The earlier letter.</param>
    /// <param name="letter">The later letter.</param>
    /// <returns><see langword="true"/> when the letters are on different lines or have a visible gap.</returns>
    private static bool IsGap(PdfLetter previous, PdfLetter letter)
    {
        if (previous.IsVertical || letter.IsVertical)
        {
            return false;
        }

        // The baseline direction of the earlier letter, from its glyph box
        var along = (X: previous.Quad.BottomRight.X - previous.Quad.BottomLeft.X, Y: previous.Quad.BottomRight.Y - previous.Quad.BottomLeft.Y);
        var length = Math.Sqrt((along.X * along.X) + (along.Y * along.Y));
        if (length <= 0.0)
        {
            return false;
        }

        var (ux, uy) = (along.X / length, along.Y / length);
        var offset = (X: letter.Origin.X - previous.EndPoint.X, Y: letter.Origin.Y - previous.EndPoint.Y);
        var gap = (offset.X * ux) + (offset.Y * uy);
        var across = Math.Abs((offset.X * -uy) + (offset.Y * ux));
        var size = Math.Max(previous.PointSize, letter.PointSize);
        return across > LineRatio * size || gap > GapRatio * size;
    }
}
