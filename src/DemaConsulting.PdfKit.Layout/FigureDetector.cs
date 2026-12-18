using System.Diagnostics.CodeAnalysis;

namespace DemaConsulting.PdfKit.Layout;

/// <summary>
///     Turns the images drawn on a page into figure regions of the reading order, leaving out decorations and
///     backgrounds.
/// </summary>
/// <remarks>
///     <para>
///         Images take part in reading order as first-class regions (an extension of Aiello et al. 2002 and Klampfl et
///         al. 2014, who order text blocks only), so this unit decides which images are content and gives each kept
///         image a content-order key comparable with the keys of text blocks. An image is left out, in this order of
///         tests, when it is not drawn or has no display bounds; when it is drawn inside an <c>/Artifact</c>
///         marked-content sequence and artifacts are honored; when it lies outside the page; when its width or height
///         (clipped to the page) is below <see cref="PdfFigureOptions.MinSizeRatio"/> times the body font size (a
///         bullet, icon, or rule); when it covers more than <see cref="PdfFigureOptions.MaxPageAreaRatio"/> of the page
///         (a page background); or when text blocks lying inside it cover more than
///         <see cref="PdfFigureOptions.MaxTextCoverage"/> of its area (a background behind text). A kept image becomes
///         a <see cref="PdfLayoutFigure"/> with its bounds clipped to the page.
///     </para>
///     <para>
///         <b>Content order.</b> Letters are numbered in content order (their glyph content index) and an image is
///         drawn between two of them. Both the letters and the image carry where the content draws them
///         (<see cref="PdfContentLocation"/>), so the image's key is the content index of the first letter whose
///         location path (<see cref="PdfContentLocation.GetPath"/>, compared element by element, a prefix first) comes
///         after the image's, with the image's rank among the kept images in content order (see
///         <see cref="LayoutContentKey"/>). One merge pass over the letters gives every key.
///     </para>
///     <para>
///         The work is bounded: each image tests at most <see cref="SpatialGrid{T}.DefaultMaxCandidates"/> blocks
///         through a grid. The result depends only on the inputs. Stateless and safe for concurrent use.
///     </para>
/// </remarks>
internal static class FigureDetector
{
    /// <summary>
    ///     The smallest part of a block's area that must lie inside an image for the block to count as text on it.
    /// </summary>
    internal const double ContainedRatio = 0.9;

    /// <summary>
    ///     Finds the figures of a page among its images.
    /// </summary>
    /// <param name="images">The images of the page (normally from <see cref="PdfImageExtractor.Extract(PdfPage, PdfImageExtractionOptions, CancellationToken)"/>); must not be null or hold null.</param>
    /// <param name="glyphs">All glyphs of the page in content order, artifacts included, whose content indexes the block keys use; must not be null.</param>
    /// <param name="blocks">The text blocks of the page, which give the body font size and the text over images; must not be null.</param>
    /// <param name="pageWidth">The display width of the page; must be finite and greater than 0.</param>
    /// <param name="pageHeight">The display height of the page; must be finite and greater than 0.</param>
    /// <param name="honorArtifacts">Whether images drawn as artifacts are left out.</param>
    /// <param name="options">The figure options; must not be null and must be valid.</param>
    /// <param name="cancellationToken">The token that cancels the detection; polled before each image.</param>
    /// <returns>The figures, in content order.</returns>
    /// <exception cref="ArgumentNullException">Thrown when an argument or an image is null.</exception>
    /// <exception cref="ArgumentOutOfRangeException">Thrown when a page dimension or an option is out of its documented range.</exception>
    /// <exception cref="OperationCanceledException">Thrown when <paramref name="cancellationToken"/> is cancelled.</exception>
    [SuppressMessage("Major Code Smell", "S107:Methods should not have too many parameters",
        Justification = "An internal entry point whose parameters are the independent inputs of figure detection (images, glyphs, blocks, page size, artifact handling, options); a parameter object would only wrap them.")]
    public static IReadOnlyList<PdfLayoutFigure> Detect(
        IReadOnlyList<PdfPageImage> images,
        IReadOnlyList<LayoutGlyph> glyphs,
        IReadOnlyList<PdfLayoutBlock> blocks,
        double pageWidth,
        double pageHeight,
        bool honorArtifacts,
        PdfFigureOptions options,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(images);
        ArgumentNullException.ThrowIfNull(glyphs);
        ArgumentNullException.ThrowIfNull(blocks);
        ArgumentNullException.ThrowIfNull(options);
        LayoutGeometry.RequirePositive(pageWidth, nameof(pageWidth));
        LayoutGeometry.RequirePositive(pageHeight, nameof(pageHeight));
        options.Validate();
        cancellationToken.ThrowIfCancellationRequested();
        if (images.Any(image => image is null))
        {
            throw new ArgumentNullException(nameof(images), "An image is null.");
        }

        // Classify each image against the page and the text on it
        var bodySize = BodySize(blocks);
        var grid = BlockGrid(blocks, bodySize);
        var kept = new List<(PdfPageImage Image, PdfDisplayRectangle Bounds)>();
        foreach (var image in images)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var isArtifact = honorArtifacts && LayoutGlyph.FindArtifact(image.MarkedContent) is not null;
            var (exclusion, bounds) = Classify(image.IsDrawn ? image.DisplayBounds : null, isArtifact, pageWidth, pageHeight, bodySize, grid, options);
            if (exclusion == FigureExclusion.None)
            {
                kept.Add((image, bounds));
            }
        }

        // Key the kept images in content order among the letters, and return them in that order
        var keys = ContentKeys([.. kept.Select(entry => entry.Image.Location)], glyphs, cancellationToken);
        return [.. kept
            .Select((entry, index) => new PdfLayoutFigure(entry.Bounds, entry.Image, keys[index]))
            .OrderBy(figure => figure.ContentKey)];
    }

    /// <summary>
    ///     Decides whether an image region is a figure, and clips it to the page.
    /// </summary>
    /// <param name="bounds">The display bounds of the image, or null when it is not drawn.</param>
    /// <param name="isArtifact">Whether the image is an artifact to leave out.</param>
    /// <param name="pageWidth">The display width of the page.</param>
    /// <param name="pageHeight">The display height of the page.</param>
    /// <param name="bodySize">The body font size of the page; greater than 0.</param>
    /// <param name="blockGrid">The grid of the page's text blocks in display space (from <see cref="BlockGrid"/>).</param>
    /// <param name="options">The figure options.</param>
    /// <returns>Why the image is left out (or <see cref="FigureExclusion.None"/>), and its bounds clipped to the page.</returns>
    internal static (FigureExclusion Exclusion, PdfDisplayRectangle Bounds) Classify(
        PdfDisplayRectangle? bounds,
        bool isArtifact,
        double pageWidth,
        double pageHeight,
        double bodySize,
        SpatialGrid<PdfLayoutBlock> blockGrid,
        PdfFigureOptions options)
    {
        // An image without bounds is not drawn, and an artifact is not content (display rectangles are always finite)
        var empty = new PdfDisplayRectangle(0, 0, 0, 0);
        if (bounds is not { } box)
        {
            return (FigureExclusion.NotDrawn, empty);
        }

        if (isArtifact)
        {
            return (FigureExclusion.Artifact, box);
        }

        // Clip the image to the page; nothing left means it lies outside
        var left = Math.Max(0.0, box.X);
        var top = Math.Max(0.0, box.Y);
        var right = Math.Min(pageWidth, box.Right);
        var bottom = Math.Min(pageHeight, box.Bottom);
        if (right < left || bottom < top)
        {
            return (FigureExclusion.OffPage, box);
        }

        var clipped = new PdfDisplayRectangle(left, top, right - left, bottom - top);

        // A small image is decoration and a huge one a page background
        if (Math.Min(clipped.Width, clipped.Height) < options.MinSizeRatio * bodySize)
        {
            return (FigureExclusion.TooSmall, clipped);
        }

        var area = clipped.Width * clipped.Height;
        if (area > options.MaxPageAreaRatio * pageWidth * pageHeight)
        {
            return (FigureExclusion.Background, clipped);
        }

        // An image mostly covered by the text blocks lying on it is a background behind that text; every block of
        // the page may be examined, so dense text cannot hide behind a sampling limit
        var covered = 0.0;
        var blocksOnImage = blockGrid.Query(
            clipped.X, clipped.Y, clipped.Right, clipped.Bottom, out var isTruncated, blockGrid.Count + 1);
        if (isTruncated)
        {
            // Even the full-page limit could not examine the region, so it is too dense with text to be a figure
            return (FigureExclusion.TextBackground, clipped);
        }

        foreach (var blockBounds in blocksOnImage.Select(block => block.DisplayBounds))
        {
            var blockArea = blockBounds.Width * blockBounds.Height;
            var inside = IntersectionArea(blockBounds, clipped);
            if (blockArea > 0.0 && inside >= ContainedRatio * blockArea)
            {
                covered += inside;
            }
        }

        return covered > options.MaxTextCoverage * area
            ? (FigureExclusion.TextBackground, clipped)
            : (FigureExclusion.None, clipped);
    }

    /// <summary>
    ///     Returns the body font size of a page: the size most visible block letters have (all letters when none is
    ///     visible, see <see cref="LayoutGeometry.BodySize"/>), or
    ///     <see cref="ReadingOrderDetector.DefaultBodySize"/> without text.
    /// </summary>
    /// <param name="blocks">The text blocks of the page.</param>
    /// <returns>The body font size; greater than 0.</returns>
    internal static double BodySize(IReadOnlyList<PdfLayoutBlock> blocks)
    {
        var size = LayoutGeometry.BodySize(blocks);
        return size > 0.0 ? size : ReadingOrderDetector.DefaultBodySize;
    }

    /// <summary>
    ///     Indexes the text blocks of a page in display space.
    /// </summary>
    /// <param name="blocks">The text blocks.</param>
    /// <param name="bodySize">The body font size, the smallest cell size.</param>
    /// <returns>The grid of the blocks.</returns>
    internal static SpatialGrid<PdfLayoutBlock> BlockGrid(IReadOnlyList<PdfLayoutBlock> blocks, double bodySize)
    {
        // Cells about one block large keep queries over large images short
        var cellSize = Math.Max(LayoutGeometry.Median(blocks.Select(block => Math.Max(block.DisplayBounds.Width, block.DisplayBounds.Height))), bodySize);
        var grid = new SpatialGrid<PdfLayoutBlock>(cellSize);
        foreach (var block in blocks)
        {
            grid.Add(block, block.DisplayBounds.X, block.DisplayBounds.Y, block.DisplayBounds.Right, block.DisplayBounds.Bottom);
        }

        return grid;
    }

    /// <summary>
    ///     Computes the content-order keys of images among the letters of a page.
    /// </summary>
    /// <remarks>
    ///     An image's slot is the content index of the first glyph, in content index order, whose letter's location
    ///     path comes after the image's location path, or one past the last content index when none does; a glyph
    ///     without a letter counts as drawn before every image. Ranks number the images by location path (an image
    ///     without a location first), ties by their position in the list.
    /// </remarks>
    /// <param name="locations">The content locations of the images (null for none).</param>
    /// <param name="glyphs">All glyphs of the page.</param>
    /// <param name="cancellationToken">The token that cancels the computation; polled while the paths are read, the lists sorted, and the lists merged.</param>
    /// <returns>One key per image, in the same order.</returns>
    /// <exception cref="OperationCanceledException">Thrown when <paramref name="cancellationToken"/> is cancelled.</exception>
    internal static LayoutContentKey[] ContentKeys(
        IReadOnlyList<PdfContentLocation?> locations,
        IReadOnlyList<LayoutGlyph> glyphs,
        CancellationToken cancellationToken = default)
    {
        // Order the images by location path and the glyphs by content index
        var paths = new int[locations.Count][];
        var images = new List<int>(locations.Count);
        for (var index = 0; index < paths.Length; index++)
        {
            LayoutGeometry.Poll(index, cancellationToken);
            paths[index] = locations[index]?.GetPath() ?? [];
            images.Add(index);
        }

        LayoutGeometry.SortPolling(
            images,
            (first, second) =>
            {
                var byPath = PathComparer.Instance.Compare(paths[first], paths[second]);
                return byPath != 0 ? byPath : first.CompareTo(second);
            },
            cancellationToken);
        var glyphOrder = new List<int>(glyphs.Count);
        for (var index = 0; index < glyphs.Count; index++)
        {
            LayoutGeometry.Poll(index, cancellationToken);
            glyphOrder.Add(index);
        }

        // Ties in content index keep the glyphs' input order
        LayoutGeometry.SortPolling(
            glyphOrder,
            (first, second) =>
            {
                var byContent = glyphs[first].ContentIndex.CompareTo(glyphs[second].ContentIndex);
                return byContent != 0 ? byContent : first.CompareTo(second);
            },
            cancellationToken);
        var sorted = new List<LayoutGlyph>(glyphOrder.Count);
        foreach (var index in glyphOrder)
        {
            sorted.Add(glyphs[index]);
        }

        var end = sorted.Count == 0 ? 0 : sorted[^1].ContentIndex + 1;

        // Merge: advance over the glyphs drawn before each image in turn
        var keys = new LayoutContentKey[locations.Count];
        var position = 0;
        for (var rank = 0; rank < images.Count; rank++)
        {
            LayoutGeometry.Poll(rank, cancellationToken);
            var image = images[rank];
            while (position < sorted.Count && IsBefore(sorted[position], paths[image]))
            {
                LayoutGeometry.Poll(position, cancellationToken);
                position++;
            }

            keys[image] = LayoutContentKey.ForImage(position < sorted.Count ? sorted[position].ContentIndex : end, rank);
        }

        return keys;
    }

    /// <summary>
    ///     Decides whether a glyph is drawn before an image.
    /// </summary>
    /// <param name="glyph">The glyph.</param>
    /// <param name="imagePath">The location path of the image.</param>
    /// <returns>True when the glyph's letter comes first, or the glyph has no letter.</returns>
    private static bool IsBefore(LayoutGlyph glyph, int[] imagePath) =>
        glyph.Letter is null || PathComparer.Instance.Compare(glyph.Letter.Location.GetPath(), imagePath) <= 0;

    /// <summary>
    ///     Returns the area of the intersection of two display rectangles.
    /// </summary>
    /// <param name="first">The first rectangle.</param>
    /// <param name="second">The second rectangle.</param>
    /// <returns>The intersection area, or 0.</returns>
    private static double IntersectionArea(PdfDisplayRectangle first, PdfDisplayRectangle second) =>
        LayoutGeometry.Overlap(first.X, first.Right, second.X, second.Right) *
        LayoutGeometry.Overlap(first.Y, first.Bottom, second.Y, second.Bottom);

    /// <summary>
    ///     Orders content location paths element by element, a prefix before its extensions.
    /// </summary>
    private sealed class PathComparer : IComparer<int[]>
    {
        /// <summary>
        ///     Gets the shared instance.
        /// </summary>
        public static PathComparer Instance { get; } = new();

        /// <summary>
        ///     Compares two paths.
        /// </summary>
        /// <param name="x">The first path.</param>
        /// <param name="y">The second path.</param>
        /// <returns>A negative value when <paramref name="x"/> comes first, 0 when equal, a positive value otherwise.</returns>
        public int Compare(int[]? x, int[]? y)
        {
            var first = x ?? [];
            var second = y ?? [];
            for (var index = 0; index < Math.Min(first.Length, second.Length); index++)
            {
                var result = first[index].CompareTo(second[index]);
                if (result != 0)
                {
                    return result;
                }
            }

            return first.Length.CompareTo(second.Length);
        }
    }
}
