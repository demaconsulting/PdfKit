using DemaConsulting.PdfKit.Objects;

namespace DemaConsulting.PdfKit;

/// <summary>
///     An axis-aligned box in page space that tolerates degenerate and non-finite input, for the hidden-text
///     heuristics (a <see cref="PdfRectangle"/> throws for a coordinate that is not finite).
/// </summary>
/// <param name="Left">The smaller x coordinate.</param>
/// <param name="Bottom">The smaller y coordinate.</param>
/// <param name="Right">The larger x coordinate.</param>
/// <param name="Top">The larger y coordinate.</param>
internal readonly record struct PaintBox(double Left, double Bottom, double Right, double Top)
{
    /// <summary>
    ///     Gets the width.
    /// </summary>
    internal double Width => Right - Left;

    /// <summary>
    ///     Gets the height.
    /// </summary>
    internal double Height => Top - Bottom;

    /// <summary>
    ///     Gets a value indicating whether the box has a positive area.
    /// </summary>
    internal bool HasArea => Width > 0 && Height > 0;

    /// <summary>
    ///     Creates a box from a rectangle.
    /// </summary>
    /// <param name="rectangle">The rectangle.</param>
    /// <returns>The box.</returns>
    internal static PaintBox From(PdfRectangle rectangle) => new(rectangle.Left, rectangle.Bottom, rectangle.Right, rectangle.Top);

    /// <summary>
    ///     Determines whether this box and another overlap in an area (touching edges do not overlap).
    /// </summary>
    /// <param name="other">The other box.</param>
    /// <returns><see langword="true"/> when the overlap has a positive area.</returns>
    internal bool Overlaps(PaintBox other) =>
        Left < other.Right && Right > other.Left && Bottom < other.Top && Top > other.Bottom;

    /// <summary>
    ///     Determines whether this box contains another entirely, within a small tolerance for rounding.
    /// </summary>
    /// <param name="other">The other box.</param>
    /// <returns><see langword="true"/> when no part of <paramref name="other"/> lies outside this box.</returns>
    internal bool Contains(PaintBox other) =>
        Left <= other.Left + PaintTracker.Epsilon && Right >= other.Right - PaintTracker.Epsilon &&
        Bottom <= other.Bottom + PaintTracker.Epsilon && Top >= other.Top - PaintTracker.Epsilon;

    /// <summary>
    ///     Computes the overlap of this box with another.
    /// </summary>
    /// <param name="other">The other box.</param>
    /// <returns>The overlap; may be empty (see <see cref="HasArea"/>).</returns>
    internal PaintBox Intersect(PaintBox other) =>
        new(Math.Max(Left, other.Left), Math.Max(Bottom, other.Bottom), Math.Min(Right, other.Right), Math.Min(Top, other.Top));
}

/// <summary>
///     What lies behind a glyph, as far as the recorded paint tells.
/// </summary>
internal enum BackdropKind
{
    /// <summary>
    ///     Not known: something that is not a plain opaque solid fill lies behind the glyph, the glyph is only partly on
    ///     a fill, or the tracker's bounds were reached.
    /// </summary>
    Unknown,

    /// <summary>
    ///     Nothing was painted behind the glyph: the page's own white.
    /// </summary>
    Page,

    /// <summary>
    ///     An opaque solid fill of a known color covers the glyph.
    /// </summary>
    Solid,
}

/// <summary>
///     Records, in paint order and in page space, what the content paints (opaque solid fills, opaque images, and
///     everything else as an unknown paint) so that the text extractor can tell what lies behind a glyph and whether a
///     later paint covers it, without rasterizing anything.
/// </summary>
/// <remarks>
///     <para>
///         <b>What is recorded.</b> A path fill is an opaque solid cover only when it is one axis-aligned
///         rectangle (a <c>re</c>, or a closed four-line axis-aligned subpath), its fill color is solid, alpha is 1, the
///         blend mode is Normal, no soft mask is in the graphics state, no enclosing transparency group was drawn with
///         alpha below 1, a non-Normal blend mode, or a soft mask, and every clip in effect is an axis-aligned
///         rectangle (so the region painted is the rectangle intersected with the clip bounds). An image is an opaque
///         cover under the same conditions when it is not a stencil mask, has no <c>/SMask</c>, <c>/Mask</c>, or
///         <c>/SMaskInData</c>, and its outline is an axis-aligned rectangle (image bounds only: pixels are never
///         decoded). Every other paint — curved or rotated paths, translucent fills, strokes (their bounds widened by
///         half the line width times the miter limit), shadings, pattern fills, and everything inside a Type 3 glyph
///         procedure — is recorded as an <see cref="BackdropKind.Unknown"/> paint over its bounds. Paint that cannot
///         show (optional content that is off, an empty or disjoint clip) is not recorded.
///     </para>
///     <para>
///         <b>Bounds.</b> At most <see cref="MaxRecords"/> paints are recorded; later ones are dropped and
///         <see cref="Overflowed"/> is set, which makes every later backdrop query answer
///         <see cref="BackdropKind.Unknown"/>. Records are indexed by a <see cref="GridSize"/> × <see cref="GridSize"/>
///         grid over the page's crop box: a record that covers more than <see cref="MaxCellsPerRecord"/> cells goes
///         into a list of large records (at most <see cref="MaxLargeRecords"/>, then overflow), and a query probes at
///         most <see cref="MaxProbesPerList"/> records of each list it reads, newest first, and answers "not known"
///         (no backdrop, no occlusion) when that does not decide it. So the work of a query is bounded by a constant, and
///         recording costs the cells the record covers, whatever the number of glyphs and paints. <see cref="Probes"/>
///         counts the records examined.
///     </para>
///     <para>
///         Not thread-safe: one tracker belongs to one extractor.
///     </para>
/// </remarks>
internal sealed class PaintTracker
{
    /// <summary>
    ///     The largest number of paints recorded.
    /// </summary>
    internal const int MaxRecords = 4096;

    /// <summary>
    ///     The number of grid cells along each axis of the page.
    /// </summary>
    internal const int GridSize = 16;

    /// <summary>
    ///     The largest number of grid cells a record is entered into; a larger record is kept in the list of large
    ///     records.
    /// </summary>
    internal const int MaxCellsPerRecord = 16;

    /// <summary>
    ///     The largest number of large records.
    /// </summary>
    internal const int MaxLargeRecords = 64;

    /// <summary>
    ///     The largest number of records a query examines in one list.
    /// </summary>
    internal const int MaxProbesPerList = 64;

    /// <summary>
    ///     The largest number of grid cells a query box may span for a backdrop query; a bigger box answers unknown.
    /// </summary>
    internal const int MaxQueryCells = 16;

    /// <summary>
    ///     The rounding tolerance of containment, in points.
    /// </summary>
    internal const double Epsilon = 1e-6;

    /// <summary>
    ///     The kind of a record.
    /// </summary>
    private enum RecordKind : byte
    {
        /// <summary>
        ///     Something is painted over the bounds, but not a plain opaque solid.
        /// </summary>
        Unknown,

        /// <summary>
        ///     An opaque solid fill of the whole box.
        /// </summary>
        Solid,

        /// <summary>
        ///     An opaque image over the whole box.
        /// </summary>
        Image,
    }

    /// <summary>
    ///     One recorded paint.
    /// </summary>
    /// <param name="Box">The region painted.</param>
    /// <param name="Kind">The kind.</param>
    /// <param name="Color">The fill color of a solid record.</param>
    private readonly record struct Record(PaintBox Box, RecordKind Kind, ResolvedColor Color);

    /// <summary>
    ///     The state of the content run that a form or a glyph procedure changes and restores.
    /// </summary>
    /// <param name="ClipInexact">Whether a clip in effect is not an axis-aligned rectangle.</param>
    /// <param name="Translucent">Whether an enclosing group was drawn with alpha below 1 or a blend mode other than Normal.</param>
    /// <param name="SoftMasked">Whether an enclosing group was drawn with a soft mask.</param>
    /// <param name="InType3">Whether the content is a Type 3 glyph procedure.</param>
    private readonly record struct Frame(bool ClipInexact, bool Translucent, bool SoftMasked, bool InType3);

    /// <summary>
    ///     The page's crop box, which the grid covers.
    /// </summary>
    private readonly PaintBox _extent;

    /// <summary>
    ///     The width of a grid cell.
    /// </summary>
    private readonly double _cellWidth;

    /// <summary>
    ///     The height of a grid cell.
    /// </summary>
    private readonly double _cellHeight;

    /// <summary>
    ///     The paints recorded, in paint order.
    /// </summary>
    private readonly List<Record> _records = [];

    /// <summary>
    ///     The indexes of the records of each grid cell, in paint order; a list is created on first use.
    /// </summary>
    private readonly List<int>?[] _cells = new List<int>?[GridSize * GridSize];

    /// <summary>
    ///     The indexes of the large records, in paint order.
    /// </summary>
    private readonly List<int> _large = [];

    /// <summary>
    ///     The frames of the content runs that are running, innermost on top.
    /// </summary>
    private readonly Stack<Frame> _frames = new();

    /// <summary>
    ///     The values of <see cref="_clipInexact"/> saved by <c>q</c>.
    /// </summary>
    private readonly Stack<bool> _saved = new();

    /// <summary>
    ///     The color reducer.
    /// </summary>
    private readonly ExtractionColors _colors;

    /// <summary>
    ///     Whether a clip in effect is not an axis-aligned rectangle.
    /// </summary>
    private bool _clipInexact;

    /// <summary>
    ///     Whether an enclosing group makes what it paints translucent.
    /// </summary>
    private bool _translucent;

    /// <summary>
    ///     Whether an enclosing group is drawn with a soft mask.
    /// </summary>
    private bool _softMasked;

    /// <summary>
    ///     The number of open Type 3 glyph procedures.
    /// </summary>
    private int _type3Depth;

    /// <summary>
    ///     Initializes a new instance of the <see cref="PaintTracker"/> class.
    /// </summary>
    /// <param name="cropBox">The page's crop box, which the grid covers.</param>
    /// <param name="resolver">The document that resolves references, for colors.</param>
    internal PaintTracker(PdfRectangle cropBox, IPdfObjectResolver resolver)
    {
        _extent = PaintBox.From(cropBox);
        _cellWidth = Math.Max(_extent.Width, 1) / GridSize;
        _cellHeight = Math.Max(_extent.Height, 1) / GridSize;
        _colors = new ExtractionColors(resolver);
    }

    /// <summary>
    ///     Gets the number of paints recorded so far; a glyph shown now is behind the records with a lower index.
    /// </summary>
    internal int Count => _records.Count;

    /// <summary>
    ///     Gets a value indicating whether a paint was dropped because a bound was reached.
    /// </summary>
    internal bool Overflowed { get; private set; }

    /// <summary>
    ///     Gets the number of records examined by queries so far (a work counter).
    /// </summary>
    internal long Probes { get; private set; }

    /// <summary>
    ///     Gets a value indicating whether an enclosing transparency group was drawn with a soft mask.
    /// </summary>
    internal bool InSoftMaskedGroup => _softMasked;

    /// <summary>
    ///     Gets the color reducer.
    /// </summary>
    internal ExtractionColors Colors => _colors;

    /// <summary>
    ///     Notes that a content run begins: a form or glyph procedure, with the transparency it was drawn with.
    /// </summary>
    /// <param name="e">The event.</param>
    internal void BeginContent(in PdfContentScopeEvent e)
    {
        _frames.Push(new Frame(_clipInexact, _translucent, _softMasked, _type3Depth > 0));
        if (e.InvokingState is { } invoking)
        {
            _translucent |= invoking.FillAlpha < 1 || invoking.StrokeAlpha < 1 || !IsNormalBlend(invoking);
            _softMasked |= HasSoftMask(invoking);
        }

        if (e.Scope.Kind == PdfContentScopeKind.Type3Glyph)
        {
            _type3Depth++;
        }
    }

    /// <summary>
    ///     Notes that a content run ends, restoring what it changed.
    /// </summary>
    /// <param name="e">The event.</param>
    internal void EndContent(in PdfContentScopeEvent e)
    {
        if (_frames.Count == 0)
        {
            return;
        }

        var frame = _frames.Pop();
        _clipInexact = frame.ClipInexact;
        _translucent = frame.Translucent;
        _softMasked = frame.SoftMasked;
        if (e.Scope.Kind == PdfContentScopeKind.Type3Glyph && _type3Depth > 0)
        {
            _type3Depth--;
        }
    }

    /// <summary>
    ///     Notes that the interpreter saved the graphics state.
    /// </summary>
    /// <param name="e">The event.</param>
    internal void SaveState(in PdfStateEvent e)
    {
        if (e.IsStored)
        {
            _saved.Push(_clipInexact);
        }
    }

    /// <summary>
    ///     Notes that the interpreter restored the graphics state.
    /// </summary>
    /// <param name="e">The event.</param>
    internal void RestoreState(in PdfStateEvent e)
    {
        if (e.IsApplied && _saved.Count > 0)
        {
            _clipInexact = _saved.Pop();
        }
    }

    /// <summary>
    ///     Notes a clip: a clip that is not an axis-aligned rectangle makes the clip bounds inexact.
    /// </summary>
    /// <param name="e">The event.</param>
    internal void Clip(in PdfClipEvent e)
    {
        if (e.Kind == PdfClipKind.Text || !TryGetRectangle(e.Path, out _))
        {
            _clipInexact = true;
        }
    }

    /// <summary>
    ///     Records a painted path.
    /// </summary>
    /// <param name="e">The event.</param>
    internal void PaintPath(in PdfPathEvent e)
    {
        var state = e.State;
        if ((!e.IsFilled && !e.IsStroked) || e.IsOptionalContentHidden || state.IsClipEmpty || Overflowed || !TryGetBounds(e.Path, out var bounds))
        {
            return;
        }

        if (e.IsFilled)
        {
            RecordFill(e, bounds);
        }

        if (e.IsStroked)
        {
            // A stroke reaches half the line width, more at a sharp miter, from the path
            var scale = Math.Max(double.Hypot(state.Transform.A, state.Transform.B), double.Hypot(state.Transform.C, state.Transform.D));
            var reach = Math.Max(0.5, 0.5 * state.LineWidth * scale * Math.Max(1, state.MiterLimit));
            var stroked = ClipTo(state, new PaintBox(bounds.Left - reach, bounds.Bottom - reach, bounds.Right + reach, bounds.Top + reach));
            if (stroked.HasArea)
            {
                Add(stroked, RecordKind.Unknown, default);
            }
        }
    }

    /// <summary>
    ///     Records the fill of a path: an opaque solid when it is one rectangle in an opaque context, else an unknown
    ///     paint over its bounds.
    /// </summary>
    /// <param name="e">The event.</param>
    /// <param name="bounds">The bounds of the path.</param>
    private void RecordFill(in PdfPathEvent e, PaintBox bounds)
    {
        var state = e.State;
        var clipped = ClipTo(state, bounds);
        if (!clipped.HasArea)
        {
            return;
        }

        // The region of an opaque rectangle is exactly the rectangle within the clip bounds, which are exact when every
        // clip is a rectangle
        var solid = default(ResolvedColor);
        var region = default(PaintBox);
        if (TryGetRectangle(e.Path, out var rectangle) && IsOpaque(state, state.FillAlpha) && !_clipInexact)
        {
            solid = _colors.Resolve(state.FillColor);
            region = ClipTo(state, rectangle);
        }

        if (solid.IsSolid && region.HasArea)
        {
            Add(region, RecordKind.Solid, solid);
        }
        else
        {
            Add(clipped, RecordKind.Unknown, default);
        }
    }

    /// <summary>
    ///     Records a painted image.
    /// </summary>
    /// <param name="e">The event.</param>
    internal void PaintImage(in PdfImageEvent e)
    {
        var state = e.State;
        var quad = e.Quad;
        if (e.IsOptionalContentHidden || state.IsClipEmpty || Overflowed || !IsFinite(quad))
        {
            return;
        }

        var bounds = new PaintBox(
            Math.Min(Math.Min(quad.BottomLeft.X, quad.BottomRight.X), Math.Min(quad.TopRight.X, quad.TopLeft.X)),
            Math.Min(Math.Min(quad.BottomLeft.Y, quad.BottomRight.Y), Math.Min(quad.TopRight.Y, quad.TopLeft.Y)),
            Math.Max(Math.Max(quad.BottomLeft.X, quad.BottomRight.X), Math.Max(quad.TopRight.X, quad.TopLeft.X)),
            Math.Max(Math.Max(quad.BottomLeft.Y, quad.BottomRight.Y), Math.Max(quad.TopRight.Y, quad.TopLeft.Y)));
        var region = ClipTo(state, bounds);
        if (!region.HasArea)
        {
            return;
        }

        var opaque = !e.IsImageMask && IsAxisAligned(quad) && !_clipInexact && IsOpaque(state, state.FillAlpha) && HasNoAlpha(e.Dictionary);
        Add(region, opaque ? RecordKind.Image : RecordKind.Unknown, default);
    }

    /// <summary>
    ///     Records a painted shading, which fills the current clip.
    /// </summary>
    /// <param name="e">The event.</param>
    internal void PaintShading(in PdfShadingEvent e)
    {
        var state = e.State;
        if (e.IsOptionalContentHidden || state.IsClipEmpty || Overflowed)
        {
            return;
        }

        var region = ClipTo(state, _extent);
        if (region.HasArea)
        {
            Add(region, RecordKind.Unknown, default);
        }
    }

    /// <summary>
    ///     Finds what lies behind a glyph: the paints before the call, as recorded.
    /// </summary>
    /// <param name="glyph">The glyph's box in page space; it must have an area.</param>
    /// <param name="color">The color of the opaque solid fill that covers the glyph, when the result is <see cref="BackdropKind.Solid"/>.</param>
    /// <returns>
    ///     <see cref="BackdropKind.Page"/> when nothing was painted over the box, <see cref="BackdropKind.Solid"/> when
    ///     the newest paint over any part of the box is an opaque solid fill of a known color that covers the whole box,
    ///     and <see cref="BackdropKind.Unknown"/> otherwise (including when a bound was reached).
    /// </returns>
    internal BackdropKind FindBackdrop(PaintBox glyph, out ResolvedColor color)
    {
        color = default;
        if (!glyph.HasArea || !TryGetCellRange(glyph, out var first, out var last) || CellCount(first, last) > MaxQueryCells)
        {
            return BackdropKind.Unknown;
        }

        // The newest record that overlaps the box, over the large records and the cells the box touches
        var newest = -1;
        if (!ScanNewestOverlap(_large, glyph, ref newest) || !ScanCells(first, last, glyph, ref newest))
        {
            return BackdropKind.Unknown;
        }

        if (newest < 0)
        {
            return Overflowed ? BackdropKind.Unknown : BackdropKind.Page;
        }

        var record = _records[newest];
        if (record.Kind != RecordKind.Solid || !record.Color.HasRgb || !record.Box.Contains(glyph))
        {
            return BackdropKind.Unknown;
        }

        color = record.Color;
        return BackdropKind.Solid;
    }

    /// <summary>
    ///     Scans the lists of a range of grid cells for the newest record that overlaps a box.
    /// </summary>
    /// <param name="first">The first cell.</param>
    /// <param name="last">The last cell.</param>
    /// <param name="glyph">The box.</param>
    /// <param name="newest">The newest overlapping record found so far; updated.</param>
    /// <returns><see langword="false"/> when the probe bound was reached in a cell before it decided.</returns>
    private bool ScanCells((int Column, int Row) first, (int Column, int Row) last, PaintBox glyph, ref int newest)
    {
        for (var row = first.Row; row <= last.Row; row++)
        {
            for (var column = first.Column; column <= last.Column; column++)
            {
                if (!ScanNewestOverlap(_cells[(row * GridSize) + column], glyph, ref newest))
                {
                    return false;
                }
            }
        }

        return true;
    }

    /// <summary>
    ///     Determines whether an opaque fill or image painted after a given point covers a box entirely.
    /// </summary>
    /// <param name="box">The box in page space.</param>
    /// <param name="after">The value of <see cref="Count"/> when the box was painted; only later records count.</param>
    /// <returns><see langword="true"/> when one later opaque record contains the box; false when none does or the probe bound was reached.</returns>
    internal bool IsCoveredAfter(PaintBox box, int after)
    {
        if (!box.HasArea || after >= _records.Count || !TryGetCellRange(box, out var first, out var last))
        {
            return false;
        }

        // Any record that contains the box covers the cell of its center
        var column = Math.Clamp((first.Column + last.Column) / 2, 0, GridSize - 1);
        var row = Math.Clamp((first.Row + last.Row) / 2, 0, GridSize - 1);
        return ScanCover(_large, box, after) || ScanCover(_cells[(row * GridSize) + column], box, after);
    }

    /// <summary>
    ///     Scans a list newest first for the newest record that overlaps a box.
    /// </summary>
    /// <param name="list">The indexes of the records, in paint order; may be null.</param>
    /// <param name="glyph">The box.</param>
    /// <param name="newest">The newest overlapping record found so far; updated.</param>
    /// <returns><see langword="false"/> when the probe bound was reached before the list decided its newest overlap.</returns>
    private bool ScanNewestOverlap(List<int>? list, PaintBox glyph, ref int newest)
    {
        if (list is null)
        {
            return true;
        }

        var probes = 0;
        for (var position = list.Count - 1; position >= 0; position--)
        {
            // Older records than the newest found cannot change the answer
            var index = list[position];
            if (index < newest)
            {
                return true;
            }

            if (++probes > MaxProbesPerList)
            {
                Probes += probes - 1;
                return false;
            }

            if (_records[index].Box.Overlaps(glyph))
            {
                newest = index;
                Probes += probes;
                return true;
            }
        }

        Probes += probes;
        return true;
    }

    /// <summary>
    ///     Scans a list newest first, down to a point, for an opaque record that contains a box.
    /// </summary>
    /// <param name="list">The indexes of the records, in paint order; may be null.</param>
    /// <param name="box">The box.</param>
    /// <param name="after">Only records with at least this index count.</param>
    /// <returns><see langword="true"/> when an opaque record contains the box.</returns>
    private bool ScanCover(List<int>? list, PaintBox box, int after)
    {
        if (list is null)
        {
            return false;
        }

        var probes = 0;
        for (var position = list.Count - 1; position >= 0 && probes < MaxProbesPerList; position--)
        {
            var index = list[position];
            if (index < after)
            {
                break;
            }

            probes++;
            var record = _records[index];
            if (record.Kind != RecordKind.Unknown && record.Box.Contains(box))
            {
                Probes += probes;
                return true;
            }
        }

        Probes += probes;
        return false;
    }

    /// <summary>
    ///     Adds a record, unless a bound was reached.
    /// </summary>
    /// <param name="box">The region painted.</param>
    /// <param name="kind">The kind.</param>
    /// <param name="color">The color of a solid record.</param>
    private void Add(PaintBox box, RecordKind kind, ResolvedColor color)
    {
        if (_records.Count >= MaxRecords || !TryGetCellRange(box, out var first, out var last))
        {
            Overflowed = true;
            return;
        }

        var index = _records.Count;
        if (CellCount(first, last) > MaxCellsPerRecord)
        {
            if (_large.Count >= MaxLargeRecords)
            {
                Overflowed = true;
                return;
            }

            _large.Add(index);
        }
        else
        {
            for (var row = first.Row; row <= last.Row; row++)
            {
                for (var column = first.Column; column <= last.Column; column++)
                {
                    (_cells[(row * GridSize) + column] ??= []).Add(index);
                }
            }
        }

        _records.Add(new Record(box, kind, color));
    }

    /// <summary>
    ///     Gets the grid cells a box touches.
    /// </summary>
    /// <param name="box">The box.</param>
    /// <param name="first">The cell of the lower left corner.</param>
    /// <param name="last">The cell of the upper right corner.</param>
    /// <returns><see langword="false"/> when a coordinate is not finite.</returns>
    private bool TryGetCellRange(PaintBox box, out (int Column, int Row) first, out (int Column, int Row) last)
    {
        first = default;
        last = default;
        if (!double.IsFinite(box.Left) || !double.IsFinite(box.Bottom) || !double.IsFinite(box.Right) || !double.IsFinite(box.Top))
        {
            return false;
        }

        first = (CellOf(box.Left, _extent.Left, _cellWidth), CellOf(box.Bottom, _extent.Bottom, _cellHeight));
        last = (CellOf(box.Right, _extent.Left, _cellWidth), CellOf(box.Top, _extent.Bottom, _cellHeight));
        return true;
    }

    /// <summary>
    ///     Gets the number of cells of a range.
    /// </summary>
    /// <param name="first">The first cell.</param>
    /// <param name="last">The last cell.</param>
    /// <returns>The number of cells.</returns>
    private static int CellCount((int Column, int Row) first, (int Column, int Row) last) =>
        (last.Column - first.Column + 1) * (last.Row - first.Row + 1);

    /// <summary>
    ///     Gets the index of the grid cell along one axis, clamped to the grid.
    /// </summary>
    /// <param name="value">The coordinate.</param>
    /// <param name="origin">The coordinate of the grid's start.</param>
    /// <param name="size">The size of a cell.</param>
    /// <returns>The index, 0 to <see cref="GridSize"/> − 1.</returns>
    private static int CellOf(double value, double origin, double size) =>
        (int)Math.Clamp(Math.Floor((value - origin) / size), 0, GridSize - 1);

    /// <summary>
    ///     Intersects a box with the bounds of the clip in effect.
    /// </summary>
    /// <param name="state">The graphics state.</param>
    /// <param name="box">The box.</param>
    /// <returns>The box, or its overlap with the clip bounds.</returns>
    private static PaintBox ClipTo(PdfGraphicsState state, PaintBox box) =>
        state.ClipBounds is { } clip ? box.Intersect(PaintBox.From(clip)) : box;

    /// <summary>
    ///     Determines whether paint in a state and context is opaque: the given alpha is 1, the blend mode is Normal,
    ///     there is no soft mask, and no enclosing group is translucent, soft masked, or a Type 3 glyph procedure.
    /// </summary>
    /// <param name="state">The graphics state.</param>
    /// <param name="alpha">The constant alpha the paint uses.</param>
    /// <returns><see langword="true"/> when the paint is opaque.</returns>
    private bool IsOpaque(PdfGraphicsState state, double alpha) =>
        alpha >= 1 && IsNormalBlend(state) && !HasSoftMask(state) && !_translucent && !_softMasked && _type3Depth == 0;

    /// <summary>
    ///     Determines whether the blend mode of a state is Normal (or Compatible).
    /// </summary>
    /// <param name="state">The graphics state.</param>
    /// <returns><see langword="true"/> for the Normal and Compatible names.</returns>
    internal static bool IsNormalBlend(PdfGraphicsState state) =>
        state.RawBlendMode is PdfName { Value: "Normal" or "Compatible" };

    /// <summary>
    ///     Determines whether a state has a soft mask.
    /// </summary>
    /// <param name="state">The graphics state.</param>
    /// <returns><see langword="true"/> when a soft mask is set.</returns>
    internal static bool HasSoftMask(PdfGraphicsState state) => state.SoftMask is not null || state.RawSoftMask is not null;

    /// <summary>
    ///     Determines whether an image dictionary has no soft mask, explicit mask, or alpha in its data.
    /// </summary>
    /// <param name="dictionary">The image dictionary.</param>
    /// <returns><see langword="true"/> when the image paints every pixel opaquely.</returns>
    private static bool HasNoAlpha(PdfDictionary dictionary)
    {
        // Any such entry may make pixels transparent, so its presence is enough (the entries are not read)
        return dictionary.Get("SMask") is null && dictionary.Get("Mask") is null && dictionary.Get("SMaskInData") is null;
    }

    /// <summary>
    ///     Determines whether a quadrilateral is an axis-aligned rectangle.
    /// </summary>
    /// <param name="quad">The quadrilateral.</param>
    /// <returns><see langword="true"/> when its edges are parallel to the axes.</returns>
    private static bool IsAxisAligned(PdfQuadrilateral quad) =>
        IsRectangle(quad.BottomLeft, quad.BottomRight, quad.TopRight, quad.TopLeft);

    /// <summary>
    ///     Determines whether four corners in order form an axis-aligned rectangle.
    /// </summary>
    /// <param name="a">The first corner.</param>
    /// <param name="b">The second corner.</param>
    /// <param name="c">The third corner.</param>
    /// <param name="d">The fourth corner.</param>
    /// <returns><see langword="true"/> when consecutive corners share an x or a y coordinate alternately.</returns>
    private static bool IsRectangle((double X, double Y) a, (double X, double Y) b, (double X, double Y) c, (double X, double Y) d) =>
        (Same(a.X, b.X) && Same(b.Y, c.Y) && Same(c.X, d.X) && Same(d.Y, a.Y)) ||
        (Same(a.Y, b.Y) && Same(b.X, c.X) && Same(c.Y, d.Y) && Same(d.X, a.X));

    /// <summary>
    ///     Determines whether two coordinates are the same within the rounding tolerance.
    /// </summary>
    /// <param name="first">The first coordinate.</param>
    /// <param name="second">The second coordinate.</param>
    /// <returns><see langword="true"/> when they differ by at most <see cref="Epsilon"/>.</returns>
    private static bool Same(double first, double second) => Math.Abs(first - second) <= Epsilon;

    /// <summary>
    ///     Determines whether every corner of a quadrilateral is finite.
    /// </summary>
    /// <param name="quad">The quadrilateral.</param>
    /// <returns><see langword="true"/> when all coordinates are finite.</returns>
    private static bool IsFinite(PdfQuadrilateral quad) =>
        double.IsFinite(quad.BottomLeft.X) && double.IsFinite(quad.BottomLeft.Y) &&
        double.IsFinite(quad.BottomRight.X) && double.IsFinite(quad.BottomRight.Y) &&
        double.IsFinite(quad.TopRight.X) && double.IsFinite(quad.TopRight.Y) &&
        double.IsFinite(quad.TopLeft.X) && double.IsFinite(quad.TopLeft.Y);

    /// <summary>
    ///     Computes the bounds of a path, control points included.
    /// </summary>
    /// <param name="path">The path.</param>
    /// <param name="bounds">The bounds.</param>
    /// <returns><see langword="false"/> when the path has no points or a coordinate is not finite.</returns>
    private static bool TryGetBounds(PdfPath path, out PaintBox bounds)
    {
        var left = double.PositiveInfinity;
        var bottom = double.PositiveInfinity;
        var right = double.NegativeInfinity;
        var top = double.NegativeInfinity;
        foreach (var segment in path.Segments)
        {
            for (var index = 0; index < segment.PointCount; index++)
            {
                var (x, y) = segment.GetPoint(index);
                left = Math.Min(left, x);
                bottom = Math.Min(bottom, y);
                right = Math.Max(right, x);
                top = Math.Max(top, y);
            }
        }

        bounds = new PaintBox(left, bottom, right, top);
        return double.IsFinite(left) && double.IsFinite(bottom) && double.IsFinite(right) && double.IsFinite(top);
    }

    /// <summary>
    ///     Determines whether a path is exactly one axis-aligned rectangle: a rectangle segment, or a move, three or
    ///     four lines (and optionally a close) that form one.
    /// </summary>
    /// <param name="path">The path.</param>
    /// <param name="rectangle">The rectangle.</param>
    /// <returns><see langword="true"/> when the path is one axis-aligned rectangle.</returns>
    private static bool TryGetRectangle(PdfPath path, out PaintBox rectangle)
    {
        rectangle = default;
        var segments = path.Segments;
        if (segments.Count is 1 or 2 && segments[0].Kind == PdfPathSegmentKind.Rectangle)
        {
            var rect = segments[0];
            return (segments.Count == 1 || segments[1].Kind == PdfPathSegmentKind.ClosePath) &&
                IsRectangle(rect.Point1, rect.Point2, rect.Point3, rect.Point4) &&
                TryGetBounds(path, out rectangle);
        }

        return IsRectangleOfLines(segments) && TryGetBounds(path, out rectangle);
    }

    /// <summary>
    ///     Determines whether segments are a move, three or four lines (the last one back to the start), and an
    ///     optional close that form an axis-aligned rectangle.
    /// </summary>
    /// <param name="segments">The segments of the path.</param>
    /// <returns><see langword="true"/> when they form one axis-aligned rectangle.</returns>
    private static bool IsRectangleOfLines(IReadOnlyList<PdfPathSegment> segments)
    {
        if (segments.Count is < 4 or > 6 || segments[0].Kind != PdfPathSegmentKind.MoveTo)
        {
            return false;
        }

        // Lines, then at most one close at the end
        var lines = 0;
        while (lines + 1 < segments.Count && segments[lines + 1].Kind == PdfPathSegmentKind.LineTo)
        {
            lines++;
        }

        var closed = lines + 1 < segments.Count && segments[lines + 1].Kind == PdfPathSegmentKind.ClosePath;
        if (lines is not (3 or 4) || segments.Count != lines + 1 + (closed ? 1 : 0))
        {
            return false;
        }

        var start = segments[0].Point1;
        var backAtStart = lines == 3 || (Same(segments[4].Point1.X, start.X) && Same(segments[4].Point1.Y, start.Y));
        return backAtStart && IsRectangle(start, segments[1].Point1, segments[2].Point1, segments[3].Point1);
    }
}
