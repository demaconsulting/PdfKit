using DemaConsulting.PdfKit.Content;

namespace DemaConsulting.PdfKit.Core.Tests.Content;

/// <summary>
///     Unit tests for the <see cref="PdfGlyphRun"/> class and its <see cref="PdfGlyphOffset"/> values.
/// </summary>
/// <remarks>
///     The unit has no dependencies: each test creates runs directly and checks what they report, the text each
///     glyph carries, and the layout computed from given font widths.
/// </remarks>
public class PdfGlyphRunTests
{
    /// <summary>
    ///     Proves that a run of glyph IDs alone reports its glyphs and no text, advances, offsets, or clusters.
    /// </summary>
    [Fact]
    public void PdfGlyphRun_Constructor_GlyphIdsOnly_ReportsGlyphsWithoutText()
    {
        // Act: a run of three glyph IDs, including the largest two-byte glyph ID
        var run = new PdfGlyphRun([0, 7, 65535]);

        // Assert: the glyphs, and nothing else
        Assert.Equal([0, 7, 65535], run.GlyphIds);
        Assert.Equal(3, run.Count);
        Assert.Null(run.Text);
        Assert.Null(run.Clusters);
        Assert.Null(run.Advances);
        Assert.Null(run.Offsets);
        Assert.Equal([null, null, null], run.GetGlyphTexts());
    }

    /// <summary>
    ///     Proves that the run copies the caller's lists, so later changes to them have no effect, and that its
    ///     lists cannot be changed through casts.
    /// </summary>
    [Fact]
    public void PdfGlyphRun_Constructor_ListsCopied_LaterChangesIgnored()
    {
        // Arrange: lists the caller keeps
        var glyphIds = new List<int> { 1, 2 };
        var clusters = new List<int> { 0, 1 };
        var advances = new List<double> { 500, 400 };
        var offsets = new List<PdfGlyphOffset> { default, new(10, -20) };

        // Act: create the run, then change every list
        var run = new PdfGlyphRun(glyphIds, "ab", clusters, advances, offsets);
        glyphIds[0] = 9;
        clusters[1] = 0;
        advances[0] = 1;
        offsets[1] = default;

        // Assert: the run keeps the values it was given, in read-only lists
        Assert.Equal([1, 2], run.GlyphIds);
        Assert.Equal([0, 1], run.Clusters!);
        Assert.Equal([500.0, 400.0], run.Advances!);
        Assert.Equal([default, new PdfGlyphOffset(10, -20)], run.Offsets!);
        Assert.Equal("ab", run.Text);
        Assert.False(run.GlyphIds is int[]);
    }

    /// <summary>
    ///     Proves that invalid glyph IDs, positions, list lengths, texts, and clusters are refused with the
    ///     documented argument exceptions.
    /// </summary>
    [Fact]
    public void PdfGlyphRun_Constructor_InvalidArguments_Throw()
    {
        // Act / Assert: null glyph IDs, and glyph IDs a two-byte code cannot hold
        Assert.Throws<ArgumentNullException>(() => new PdfGlyphRun(null!));
        Assert.Throws<ArgumentOutOfRangeException>(() => new PdfGlyphRun([-1]));
        Assert.Throws<ArgumentOutOfRangeException>(() => new PdfGlyphRun([65536]));

        // Act / Assert: positions that are not finite, and lists of the wrong length
        Assert.Throws<ArgumentOutOfRangeException>(() => new PdfGlyphRun([1], advances: [double.NaN]));
        Assert.Throws<ArgumentOutOfRangeException>(() => new PdfGlyphRun([1], offsets: [new PdfGlyphOffset(0, double.PositiveInfinity)]));
        Assert.Throws<ArgumentException>(() => new PdfGlyphRun([1, 2], advances: [500]));
        Assert.Throws<ArgumentException>(() => new PdfGlyphRun([1, 2], offsets: [default]));
        Assert.Throws<ArgumentException>(() => new PdfGlyphRun([1, 2], "ab", clusters: [0]));

        // Act / Assert: clusters without text, a text without glyphs, and a text with a different scalar count
        Assert.Throws<ArgumentException>(() => new PdfGlyphRun([1], clusters: [0]));
        Assert.Throws<ArgumentException>(() => new PdfGlyphRun([], "a"));
        Assert.Throws<ArgumentException>(() => new PdfGlyphRun([1, 2], "abc"));
        Assert.Throws<ArgumentException>(() => new PdfGlyphRun([1, 2], "\U0001F600"));

        // Act / Assert: clusters outside the text, splitting a surrogate pair, in no order, or not starting at 0
        Assert.Throws<ArgumentException>(() => new PdfGlyphRun([1, 2], "ab", [0, 2]));
        Assert.Throws<ArgumentException>(() => new PdfGlyphRun([1, 2], "ab", [-1, 0]));
        Assert.Throws<ArgumentException>(() => new PdfGlyphRun([1, 2], "\U0001F600", [0, 1]));
        Assert.Throws<ArgumentException>(() => new PdfGlyphRun([1, 2, 3], "abc", [0, 2, 1]));
        Assert.Throws<ArgumentException>(() => new PdfGlyphRun([1, 2], "abc", [1, 2]));

        // Act / Assert: a cluster text longer than 256 UTF-16 code units, while 256 are accepted
        Assert.Throws<ArgumentException>(() => new PdfGlyphRun([1], new string('x', 257), [0]));
        Assert.Equal(PdfGlyphRun.MaxClusterTextLength, new PdfGlyphRun([1], new string('x', 256), [0]).GetGlyphTexts()[0]!.Length);
    }

    /// <summary>
    ///     Proves that a text with an unpaired surrogate is refused, with or without clusters, while surrogate pairs
    ///     are accepted.
    /// </summary>
    [Fact]
    public void PdfGlyphRun_Constructor_UnpairedSurrogate_ThrowsArgumentException()
    {
        // Act / Assert: a lone high surrogate at the end, a lone low surrogate at the start, and a high surrogate
        // followed by a letter, in cluster texts and in texts without clusters
        var high = Assert.Throws<ArgumentException>(() => new PdfGlyphRun([1, 2], "a\uD83D", [0, 1]));
        Assert.Equal("text", high.ParamName);
        Assert.Throws<ArgumentException>(() => new PdfGlyphRun([1, 2], "\uDE00a", [0, 1]));
        Assert.Throws<ArgumentException>(() => new PdfGlyphRun([1], "\uD83Da", [0]));
        Assert.Throws<ArgumentException>(() => new PdfGlyphRun([1, 2], "a\uD83D"));
        Assert.Throws<ArgumentException>(() => new PdfGlyphRun([1], "\uDE00"));

        // Act / Assert: a surrogate pair in a cluster text is accepted unchanged
        Assert.Equal("\U0001F600b", new PdfGlyphRun([6], "\U0001F600b", [0]).GetGlyphTexts()[0]);
    }

    /// <summary>
    ///     Proves that a text without clusters gives each glyph one Unicode scalar value, with surrogate pairs kept
    ///     together.
    /// </summary>
    [Fact]
    public void PdfGlyphRun_GetGlyphTexts_TextWithoutClusters_OneScalarPerGlyph()
    {
        // Act: three glyphs for a letter, an emoji (a surrogate pair), and another letter
        var run = new PdfGlyphRun([1, 6, 2], "a\U0001F600b");

        // Assert: one scalar value per glyph
        Assert.Equal(["a", "\U0001F600", "b"], run.GetGlyphTexts());
    }

    /// <summary>
    ///     Proves that the text of a ligature (n:1), a decomposition (1:n), and a many-to-many cluster (n:m) goes to
    ///     the first glyph of the cluster, and the other glyphs of the cluster carry no text.
    /// </summary>
    [Fact]
    public void PdfGlyphRun_GetGlyphTexts_LigatureDecompositionAndManyToMany_TextOnFirstGlyphOfCluster()
    {
        // Arrange: "ffi" as one ligature glyph, "Ä" as A and a dieresis, "ab" as two glyphs of one cluster, and an
        // emoji at the end
        const string Text = "ffi\u00C4ab\U0001F600";

        // Act: glyph clusters 0 (ffi), 3 (Ä, two glyphs), 4 (ab, two glyphs), and 6 (the emoji)
        var run = new PdfGlyphRun([10, 1, 5, 2, 3, 6], Text, [0, 3, 3, 4, 4, 6]);

        // Assert: each cluster's text on its first glyph
        Assert.Equal(["ffi", "\u00C4", null, "ab", null, "\U0001F600"], run.GetGlyphTexts());
    }

    /// <summary>
    ///     Proves that the clusters of a right-to-left run, in visual order, give each cluster's text to the first
    ///     glyph of the cluster in run order.
    /// </summary>
    [Fact]
    public void PdfGlyphRun_GetGlyphTexts_RightToLeft_TextOnFirstGlyphInRunOrder()
    {
        // Act: a run in visual order whose clusters decrease: "lam-alef" (2 characters) as two glyphs, then a letter
        var run = new PdfGlyphRun([20, 21, 22], "\u0628\u0644\u0627", [1, 1, 0]);

        // Assert: the cluster at index 1 runs to the end of the text; the cluster at index 0 is one character
        Assert.Equal(["\u0644\u0627", null, "\u0628"], run.GetGlyphTexts());
    }

    /// <summary>
    ///     Proves that a run without advances or offsets lays out as its glyphs only, in one segment.
    /// </summary>
    [Fact]
    public void PdfGlyphRun_Layout_DefaultAdvances_GlyphsOnly()
    {
        // Arrange: three glyphs
        var run = new PdfGlyphRun([1, 2, 3]);

        // Act: lay them out with their widths
        var segments = run.Layout([600, 620, 580]);

        // Assert: one segment on the baseline holding the glyphs in order, without adjustments
        var segment = Assert.Single(segments);
        Assert.Equal(0, segment.Y);
        Assert.Equal([GlyphRunElement.Glyph(0), GlyphRunElement.Glyph(1), GlyphRunElement.Glyph(2)], segment.Elements);
    }

    /// <summary>
    ///     Proves that custom advances and horizontal offsets become adjustments relative to the font widths, with
    ///     a final adjustment that ends the text position at the end of the advances.
    /// </summary>
    [Fact]
    public void PdfGlyphRun_Layout_AdvancesAndXOffsets_AdjustmentsAndEndAdjustment()
    {
        // Arrange: glyphs of width 500 that advance by 520 and 480, the second moved 10 units right
        var run = new PdfGlyphRun([1, 2], advances: [520, 480], offsets: [default, new PdfGlyphOffset(10, 0)]);

        // Act: lay them out
        var segment = Assert.Single(run.Layout([500, 500]));

        // Assert: glyph 1 belongs at 530 but the text position is at 500, so -30 moves it right; the position then
        // is 1030 and the pen 1000, so 30 moves it back to the end of the advances
        Assert.Equal(
            [GlyphRunElement.Glyph(0), GlyphRunElement.Adjust(-30), GlyphRunElement.Glyph(1), GlyphRunElement.Adjust(30)],
            segment.Elements);
    }

    /// <summary>
    ///     Proves that vertical offsets split the run into segments at each change, with the horizontal adjustments
    ///     carried across the segments.
    /// </summary>
    [Fact]
    public void PdfGlyphRun_Layout_YOffsets_SplitIntoSegments()
    {
        // Arrange: A, a zero-advance mark moved back over A and up by 120, then V
        var run = new PdfGlyphRun(
            [1, 5, 3],
            advances: [600, 0, 580],
            offsets: [default, new PdfGlyphOffset(-450, 120), default]);

        // Act: lay them out with the widths 600, 300, and 580
        var segments = run.Layout([600, 300, 580]);

        // Assert: three segments; the mark is moved left by 450 and V right by 150 to the pen at 600
        Assert.Equal([0.0, 120.0, 0.0], segments.Select(segment => segment.Y));
        Assert.Equal([GlyphRunElement.Glyph(0)], segments[0].Elements);
        Assert.Equal([GlyphRunElement.Adjust(450), GlyphRunElement.Glyph(1)], segments[1].Elements);
        Assert.Equal([GlyphRunElement.Adjust(-150), GlyphRunElement.Glyph(2)], segments[2].Elements);
    }

    /// <summary>
    ///     Proves that an empty run lays out as no segments and that the widths must match the glyphs.
    /// </summary>
    [Fact]
    public void PdfGlyphRun_Layout_EmptyRunOrWrongWidthCount_NoSegmentsOrThrows()
    {
        // Act / Assert: an empty run has no segments; a width count that differs from the glyph count is refused
        Assert.Empty(new PdfGlyphRun([]).Layout([]));
        Assert.Throws<ArgumentException>(() => new PdfGlyphRun([1, 2]).Layout([500]));
    }

    /// <summary>
    ///     Proves that glyph offsets are values with coordinates and value equality, and that the default is no
    ///     displacement.
    /// </summary>
    [Fact]
    public void PdfGlyphOffset_Values_CoordinatesAndEquality()
    {
        // Act: an offset and the default value
        var offset = new PdfGlyphOffset(-12.5, 40);

        // Assert: its coordinates, value equality, and the zero default
        Assert.Equal((-12.5, 40.0), (offset.X, offset.Y));
        Assert.Equal(new PdfGlyphOffset(-12.5, 40), offset);
        Assert.Equal((0.0, 0.0), (default(PdfGlyphOffset).X, default(PdfGlyphOffset).Y));
    }
}
