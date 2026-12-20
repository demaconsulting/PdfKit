using DemaConsulting.PdfKit.Layout.Tests.TestSupport;

namespace DemaConsulting.PdfKit.Layout.Tests;

/// <summary>
///     Unit tests for the WordGrouper unit: <see cref="WordGrouper"/>, <see cref="PdfLayoutWord"/>, and
///     <see cref="PdfWordOptions"/>.
/// </summary>
/// <remarks>
///     Realistic spacing (explicit spaces, TJ adjustments, character spacing, overprinting, rotation) is tested on
///     letters extracted from synthetic pages built with the PdfKitCore content builder and projected by the
///     LayoutGeometry unit, both documented dependencies; cases that no content stream states directly (ligature text,
///     combining marks, replacement spans, unmapped glyphs, hostile values) are tested with glyphs built from frame
///     values.
/// </remarks>
public class WordGrouperTests
{
    /// <summary>
    ///     Proves that explicit spaces split words, that a space is kept as a letter of the word it follows without
    ///     adding text or width, and that words are ordered by content.
    /// </summary>
    [Fact]
    public void WordGrouper_Group_ExplicitSpaces_SplitsAndKeepsSpaceLetters()
    {
        // Arrange / Act: "Hello world" in 10-point Helvetica
        var words = LayoutTestDocuments.Words(content => content.TextLines(PdfStandardFont.Helvetica, 10, 72, 700, 12, "Hello world"));

        // Assert: two words; the space belongs to the first without widening it
        Assert.Equal(["Hello", "world"], words.Select(word => word.Text));
        Assert.Equal(6, words[0].Letters.Count);
        Assert.Equal(" ", words[0].Letters[^1].Text);
        Assert.Equal(PdfStandardFont.Helvetica.MeasureWidth("Hello", 10), words[0].DisplayBounds.Width, 6);
        Assert.True(words[0].DisplayBounds.Right < words[1].DisplayBounds.X);
        Assert.Equal([0, 6], words.Select(word => word.ContentIndex));
    }

    /// <summary>
    ///     Proves that words drawn in one TJ operation without a space glyph are split at the positioning gap, while
    ///     small adjustments inside a word (kerning) do not split it.
    /// </summary>
    [Fact]
    public void WordGrouper_Group_TjKernedWordsWithoutSpaces_SplitsAtGaps()
    {
        // Arrange / Act: a 0.3 em gap between words, a 0.04 em tightening and a 0.1 em gap inside words
        var words = LayoutTestDocuments.Words(content => content
            .BeginText().SetFont(PdfStandardFont.Helvetica, 10).MoveText(72, 700)
            .ShowText("Hel", 40, "lo", -300, "wor", -100, "ld")
            .EndText());

        // Assert: split only at the word gap
        Assert.Equal(["Hello", "world"], words.Select(word => word.Text));
    }

    /// <summary>
    ///     Proves that loosely tracked text (character spacing of 0.3 em) keeps its words whole because the row's own
    ///     gaps give the threshold, and that the fixed threshold alone would split the letters.
    /// </summary>
    [Fact]
    public void WordGrouper_Group_LooseTracking_KeepsWordsWhole()
    {
        // Arrange: tracked text drawn with 3 points of character spacing at 10 points
        static void Draw(PdfContentBuilder content) => content
            .BeginText().SetFont(PdfStandardFont.Helvetica, 10).SetCharacterSpacing(3).MoveText(72, 700)
            .ShowText("spread out letters here")
            .EndText();

        // Act: group with the defaults and with the row-derived threshold disabled
        var words = LayoutTestDocuments.Words(Draw);
        var fixedOnly = LayoutTestDocuments.Words(Draw, PdfWordOptions.Default with { AdaptiveMinGaps = int.MaxValue });

        // Assert: whole words with the defaults; letters split without the row-derived threshold
        Assert.Equal(["spread", "out", "letters", "here"], words.Select(word => word.Text));
        Assert.True(fixedOnly.Count > 4);
    }

    /// <summary>
    ///     Proves that tightly set text (negative character spacing) is not split inside its words.
    /// </summary>
    [Fact]
    public void WordGrouper_Group_TightSpacing_NoFalseSplits()
    {
        // Arrange / Act: text with -0.8 points of character spacing at 10 points
        var words = LayoutTestDocuments.Words(content => content
            .BeginText().SetFont(PdfStandardFont.TimesRoman, 10).SetCharacterSpacing(-0.8).MoveText(72, 700)
            .ShowText("tightly set words")
            .EndText());

        // Assert: one word per space-separated run
        Assert.Equal(["tightly", "set", "words"], words.Select(word => word.Text));
    }

    /// <summary>
    ///     Proves that a row whose words are separated by gaps smaller than the default threshold, but clearly larger
    ///     than its letter gaps, is split at those gaps by the row-derived threshold.
    /// </summary>
    [Fact]
    public void WordGrouper_Group_TightlySetRow_SplitsAtSmallWordGaps()
    {
        // Arrange: five two-letter words with 0.02 em letter gaps and 0.15 em word gaps at 10 points
        var glyphs = new List<LayoutGlyph>();
        var position = 0.0;
        var index = 0;
        foreach (var word in new[] { "ab", "cd", "ef", "gh", "ij" })
        {
            foreach (var letter in word)
            {
                glyphs.Add(TestGlyphs.At(letter.ToString(), position, 100, index++));
                position += 5.2;
            }

            position += 1.3;
        }

        // Act: group the glyphs
        var words = WordGrouper.Group(glyphs, PdfWordOptions.Default, TestContext.Current.CancellationToken);

        // Assert: one word per pair
        Assert.Equal(["ab", "cd", "ef", "gh", "ij"], words.Select(word => word.Text));
    }

    /// <summary>
    ///     Proves that a gap at least as wide as the row's gaps across explicit spaces splits a word even when the
    ///     row's gap clusters would put it with the letter gaps.
    /// </summary>
    [Fact]
    public void WordGrouper_Group_GapWiderThanSpacedGap_SplitsWord()
    {
        // Arrange: 0.28 em gaps across two spaces, a 0.6 em gap, and a 0.33 em gap without a space, at 10 points
        LayoutGlyph[] glyphs =
        [
            TestGlyphs.At("a", 0, 100, 0),
            TestGlyphs.At("b", 5, 100, 1),
            TestGlyphs.At(" ", 10, 100, 2, width: 2.8),
            TestGlyphs.At("c", 12.8, 100, 3),
            TestGlyphs.At("d", 17.8, 100, 4),
            TestGlyphs.At(" ", 22.8, 100, 5, width: 2.8),
            TestGlyphs.At("e", 25.6, 100, 6),
            TestGlyphs.At("f", 30.6, 100, 7),
            TestGlyphs.At("g", 41.6, 100, 8),
            TestGlyphs.At("h", 46.6, 100, 9),
            TestGlyphs.At("i", 54.9, 100, 10),
        ];

        // Act: group the glyphs
        var words = WordGrouper.Group(glyphs, PdfWordOptions.Default, TestContext.Current.CancellationToken);

        // Assert: the 0.33 em gap splits like the spaced gaps
        Assert.Equal(["ab", "cd", "ef", "gh", "i"], words.Select(word => word.Text));
    }

    /// <summary>
    ///     Proves that text of different directions is grouped separately, each word reporting its direction, and that
    ///     rotated words read in their writing direction.
    /// </summary>
    [Fact]
    public void WordGrouper_Group_RotatedText_SeparateWordsPerDirection()
    {
        // Arrange / Act: upright text, text running up the page, and text running down the page
        var words = LayoutTestDocuments.Words(content => content
            .BeginText().SetFont(PdfStandardFont.Helvetica, 10)
            .SetTextMatrix(new PdfMatrix(1, 0, 0, 1, 72, 700)).ShowText("Across")
            .SetTextMatrix(new PdfMatrix(0, 1, -1, 0, 300, 200)).ShowText("Up text")
            .SetTextMatrix(new PdfMatrix(0, -1, 1, 0, 400, 600)).ShowText("Down")
            .EndText());

        // Assert: each word in its direction
        Assert.Equal(
            [("Across", 0.0), ("Up", 270.0), ("text", 270.0), ("Down", 90.0)],
            words.Select(word => (word.Text, word.Rotation)));
    }

    /// <summary>
    ///     Proves that glyphs of different directions at the same position never share a word.
    /// </summary>
    [Fact]
    public void WordGrouper_Group_OverlappingDirections_NeverShareWord()
    {
        // Arrange: an upright glyph and a quarter-turned glyph with the same frame coordinates
        LayoutGlyph[] glyphs =
        [
            TestGlyphs.At("a", 0, 100, 0),
            TestGlyphs.At("b", 5, 100, 1, frame: TextFrame.FromAngle(270)),
        ];

        // Act: group the glyphs
        var words = WordGrouper.Group(glyphs, PdfWordOptions.Default, TestContext.Current.CancellationToken);

        // Assert: one word per direction
        Assert.Equal([("a", 0.0), ("b", 270.0)], words.Select(word => (word.Text, word.Rotation)));
    }

    /// <summary>
    ///     Proves that a ligature glyph contributes all its characters to its word.
    /// </summary>
    [Fact]
    public void WordGrouper_Group_LigatureGlyph_ContributesAllCharacters()
    {
        // Arrange: a "fi" ligature glyph followed by "nd"
        LayoutGlyph[] glyphs =
        [
            TestGlyphs.At("fi", 0, 100, 0, width: 5.5),
            TestGlyphs.At("n", 5.5, 100, 1),
            TestGlyphs.At("d", 10.5, 100, 2),
        ];

        // Act: group the glyphs
        var words = WordGrouper.Group(glyphs, PdfWordOptions.Default, TestContext.Current.CancellationToken);

        // Assert: one word with every character
        Assert.Equal("find", Assert.Single(words).Text);
    }

    /// <summary>
    ///     Proves that a combining mark joins the word of the glyph it is drawn over and is written after it, even when
    ///     the content draws the mark first, and that a mark over nothing stays a glyph of its own.
    /// </summary>
    [Fact]
    public void WordGrouper_Group_CombiningMark_AfterBase()
    {
        // Arrange: an acute accent drawn before the "e" it sits over, then "t", and a lone mark far away
        LayoutGlyph[] glyphs =
        [
            TestGlyphs.At("\u0301", 1, 100, 0, width: 3),
            TestGlyphs.At("e", 0, 100, 1),
            TestGlyphs.At("t", 5, 100, 2),
            TestGlyphs.At("\u0300", 100, 100, 3, width: 3),
        ];

        // Act: group the glyphs
        var words = WordGrouper.Group(glyphs, PdfWordOptions.Default, TestContext.Current.CancellationToken);

        // Assert: the accent follows its base; the lone mark is a word of its own
        Assert.Equal(["e\u0301t", "\u0300"], words.Select(word => word.Text));
        Assert.Equal([1, 0, 2], words[0].Glyphs.Select(glyph => glyph.ContentIndex));
        Assert.Equal(0, words[0].ContentIndex);
    }

    /// <summary>
    ///     Proves that combining marks over nothing do not disturb the search for the base of a later mark: two lone
    ///     marks ahead of a word stay glyphs of their own, and a mark drawn over a letter of the word still attaches
    ///     to that letter.
    /// </summary>
    [Fact]
    public void WordGrouper_Group_LoneMarksBeforeWord_LaterMarkFindsBase()
    {
        // Arrange: two lone marks, then "abcde", then an acute accent over "d" that starts just before it
        LayoutGlyph[] glyphs =
        [
            TestGlyphs.At("a", 120, 100, 0),
            TestGlyphs.At("b", 125, 100, 1),
            TestGlyphs.At("c", 130, 100, 2),
            TestGlyphs.At("d", 135, 100, 3),
            TestGlyphs.At("e", 140, 100, 4),
            TestGlyphs.At("\u0300", 10, 100, 5, width: 3),
            TestGlyphs.At("\u0302", 60, 100, 6, width: 3),
            TestGlyphs.At("\u0301", 134, 100, 7, width: 3),
        ];

        // Act: group the glyphs
        var words = WordGrouper.Group(glyphs, PdfWordOptions.Default, TestContext.Current.CancellationToken);

        // Assert: the accent follows "d"; each lone mark is a word of its own; every glyph is kept once
        Assert.Equal(["abcd\u0301e", "\u0300", "\u0302"], words.Select(word => word.Text));
        Assert.Equal([0, 1, 2, 3, 7, 4], words[0].Glyphs.Select(glyph => glyph.ContentIndex));
        Assert.Equal(8, words.Sum(word => word.Glyphs.Count));
    }

    /// <summary>
    ///     Proves that a word drawn twice at nearly the same position (a simulated bold) contributes its text once and
    ///     keeps every letter, and that the duplicates are kept when duplicate removal is off.
    /// </summary>
    [Fact]
    public void WordGrouper_Group_FakeBoldDuplicates_Suppressed()
    {
        // Arrange: "Bold" drawn at x = 72 and again 0.3 points to the right
        static void Draw(PdfContentBuilder content) => content
            .TextLines(PdfStandardFont.Helvetica, 10, 72, 700, 12, "Bold")
            .TextLines(PdfStandardFont.Helvetica, 10, 72.3, 700, 12, "Bold");

        // Act: group with and without duplicate removal
        var words = LayoutTestDocuments.Words(Draw);
        var kept = LayoutTestDocuments.Words(Draw, PdfWordOptions.Default with { RemoveDuplicates = false });

        // Assert: one word with all eight letters; without removal every letter is written twice
        var word = Assert.Single(words);
        Assert.Equal("Bold", word.Text);
        Assert.Equal(8, word.Letters.Count);
        Assert.Equal(string.Concat("Bold".Select(letter => $"{letter}{letter}")), Assert.Single(kept).Text);
    }

    /// <summary>
    ///     Proves that the replacement text of an /ActualText span is written once, at the span's first glyph in content
    ///     order, and that the glyphs' own text is written when replacement is off.
    /// </summary>
    [Fact]
    public void WordGrouper_Group_ActualTextSpan_WrittenOnce()
    {
        // Arrange: two glyphs of a span replaced by "Z", drawn right to left, followed by "c"
        LayoutGlyph[] glyphs =
        [
            TestGlyphs.At("B", 5, 100, 1, actualText: "Z", actualTextSpan: 0),
            TestGlyphs.At("A", 0, 100, 0, actualText: "Z", actualTextSpan: 0),
            TestGlyphs.At("c", 10, 100, 2),
        ];

        // Act: group with and without replacement text
        var replaced = WordGrouper.Group(glyphs, PdfWordOptions.Default, TestContext.Current.CancellationToken);
        var own = WordGrouper.Group(glyphs, PdfWordOptions.Default with { ApplyActualText = false }, TestContext.Current.CancellationToken);

        // Assert: the replacement once in place of the span; the own text otherwise
        Assert.Equal("Zc", Assert.Single(replaced).Text);
        Assert.Equal("ABc", Assert.Single(own).Text);
    }

    /// <summary>
    ///     Proves that a glyph the font maps to no text writes the unmapped-character text, and that an empty text
    ///     writes nothing.
    /// </summary>
    [Fact]
    public void WordGrouper_Group_UnmappedGlyph_UnmappedCharacter()
    {
        // Arrange: "a", an unmapped glyph, a glyph with empty text, and "b"
        LayoutGlyph[] glyphs =
        [
            TestGlyphs.At("a", 0, 100, 0),
            TestGlyphs.At(null, 5, 100, 1),
            TestGlyphs.At(string.Empty, 10, 100, 2),
            TestGlyphs.At("b", 15, 100, 3),
        ];

        // Act: group with the default and a custom unmapped text
        var standard = WordGrouper.Group(glyphs, PdfWordOptions.Default, TestContext.Current.CancellationToken);
        var custom = WordGrouper.Group(glyphs, PdfWordOptions.Default with { UnmappedCharacter = "?" }, TestContext.Current.CancellationToken);

        // Assert: the unmapped text in place of the unmapped glyph
        Assert.Equal("a\uFFFDb", Assert.Single(standard).Text);
        Assert.Equal("a?b", Assert.Single(custom).Text);
    }

    /// <summary>
    ///     Proves that each word reports its bounds, direction, dominant font name and size, bold and italic style, and
    ///     the content index of its first letter.
    /// </summary>
    [Fact]
    public void WordGrouper_Group_WordProperties_BoundsFontAndContentIndex()
    {
        // Arrange / Act: a bold 12-point word and an italic 9-point word below it
        var words = LayoutTestDocuments.Words(content => content
            .TextLines(PdfStandardFont.HelveticaBold, 12, 72, 700, 14, "Bold")
            .TextLines(PdfStandardFont.TimesItalic, 9, 72, 650, 11, "Italic"));

        // Assert: font and style per word
        var bold = words[0];
        var italic = words[1];
        Assert.Equal(("Helvetica-Bold", 12.0, true, false, 0), (bold.FontName, bold.FontSize, bold.IsBold, bold.IsItalic, bold.ContentIndex));
        Assert.Equal(("Times-Italic", 9.0, false, true, 4), (italic.FontName, italic.FontSize, italic.IsBold, italic.IsItalic, italic.ContentIndex));

        // Assert: bounds in display space (y down) and the upright direction
        Assert.Equal(72, bold.DisplayBounds.X, 6);
        Assert.Equal(PdfStandardFont.HelveticaBold.MeasureWidth("Bold", 12), bold.DisplayBounds.Width, 6);
        Assert.True(bold.DisplayBounds.Y < 92 && bold.DisplayBounds.Bottom > 92);
        Assert.True(italic.DisplayBounds.Y > bold.DisplayBounds.Bottom);
        Assert.Equal(0, bold.Rotation);
        Assert.Equal("Bold", bold.ToString());
    }

    /// <summary>
    ///     Proves that a word of Courier letters is monospace, that a word of Helvetica or mixed letters is not (a
    ///     word is monospace when more than half of its letters are), and that a word is not shifted before it is
    ///     placed in a line.
    /// </summary>
    [Fact]
    public void WordGrouper_Group_CourierWord_IsMonospace()
    {
        // Arrange / Act: a Courier word, a Helvetica word, and a Courier-Bold word below them
        var words = LayoutTestDocuments.Words(content => content
            .TextLines(PdfStandardFont.Courier, 10, 72, 700, 14, "code")
            .TextLines(PdfStandardFont.Helvetica, 10, 72, 650, 14, "prose")
            .TextLines(PdfStandardFont.CourierBold, 10, 72, 600, 14, "bold"));

        // Assert: monospace for the Courier fonts only, with a ratio of 1 or 0, and no shift outside a line
        Assert.Equal([true, false, true], words.Select(word => word.IsMonospace));
        Assert.Equal([1.0, 0.0, 1.0], words.Select(word => word.Font.MonospaceRatio));
        Assert.All(words, word => Assert.Equal(PdfBaselineShift.None, word.BaselineShift));
    }

    /// <summary>
    ///     Proves that explicit spaces before the first word of a row lead that word, and that a row of spaces only is
    ///     one word without text.
    /// </summary>
    [Fact]
    public void WordGrouper_Group_LeadingSpacesAndBlankRow_KeptInWords()
    {
        // Arrange: a row starting with a space, and a row with only spaces
        var glyphs = TestGlyphs.Run(" ab", 0, 100, 0);
        glyphs.AddRange(TestGlyphs.Run("  ", 0, 200, 3));

        // Act: group the glyphs
        var words = WordGrouper.Group(glyphs, PdfWordOptions.Default, TestContext.Current.CancellationToken);

        // Assert: the leading space leads the word; the blank row is an empty word
        Assert.Equal(["ab", string.Empty], words.Select(word => word.Text));
        Assert.Equal([0, 1, 2], words[0].Glyphs.Select(glyph => glyph.ContentIndex));
        Assert.True(words[1].IsBlank);
        Assert.Equal(2, words[1].Glyphs.Count);
    }

    /// <summary>
    ///     Proves that the result does not depend on the order of the input list: shuffled glyphs give the same words.
    /// </summary>
    [Fact]
    public void WordGrouper_Group_ShuffledInput_SameWords()
    {
        // Arrange: three rows of words, and the same glyphs in a shuffled order
        var glyphs = TestGlyphs.Run("alpha beta gamma", 0, 100, 0);
        glyphs.AddRange(TestGlyphs.Run("delta  epsilon", 0, 112, 100));
        glyphs.AddRange(TestGlyphs.Run("zeta eta", 200, 100, 200));
        var random = new Random(42);
        var shuffled = glyphs.OrderBy(_ => random.Next()).ToList();

        // Act: group both lists
        var first = WordGrouper.Group(glyphs, PdfWordOptions.Default, TestContext.Current.CancellationToken);
        var second = WordGrouper.Group(shuffled, PdfWordOptions.Default, TestContext.Current.CancellationToken);

        // Assert: identical words with identical glyphs
        Assert.Equal(["alpha", "beta", "gamma", "delta", "epsilon", "zeta", "eta"], first.Select(word => word.Text));
        Assert.Equal(
            first.Select(word => string.Join(',', word.Glyphs.Select(glyph => glyph.ContentIndex))),
            second.Select(word => string.Join(',', word.Glyphs.Select(glyph => glyph.ContentIndex))));
    }

    /// <summary>
    ///     Proves that hostile input completes and still places every glyph in exactly one word: thousands of glyphs at
    ///     one point, huge and tiny sizes, and non-finite coordinates.
    /// </summary>
    [Fact]
    public void WordGrouper_Group_HostileSizes_EveryGlyphOnce()
    {
        // Arrange: 5 000 glyphs at one point, plus glyphs with huge, zero, and non-finite values
        var glyphs = Enumerable.Range(0, 5_000).Select(index => TestGlyphs.At("a", 10, 10, index)).ToList();
        glyphs.Add(LayoutGlyph.Create("h", TextFrame.Horizontal, 0, -1e9, 1e9, 1e9, 0, 1e12, 5_000));
        glyphs.Add(LayoutGlyph.Create("z", TextFrame.Horizontal, 3, 3, 3, 3, 3, 0, 5_001));
        glyphs.Add(LayoutGlyph.Create("n", TextFrame.Horizontal, double.NaN, double.NaN, double.PositiveInfinity, double.NegativeInfinity, double.NaN, double.NaN, 5_002));

        // Act: group the glyphs
        var words = WordGrouper.Group(glyphs, PdfWordOptions.Default, TestContext.Current.CancellationToken);

        // Assert: every glyph exactly once
        var indexes = words.SelectMany(word => word.Glyphs).Select(glyph => glyph.ContentIndex).Order().ToList();
        Assert.Equal(Enumerable.Range(0, 5_003), indexes);
    }

    /// <summary>
    ///     Proves that unusable options and arguments are rejected with the name of the offending option or argument.
    /// </summary>
    [Fact]
    public void WordGrouper_Group_InvalidOptions_Throws()
    {
        // Arrange: options each with one value out of range
        var defaults = PdfWordOptions.Default;
        (PdfWordOptions Options, string Name)[] invalid =
        [
            (defaults with { DirectionTolerance = 0 }, nameof(PdfWordOptions.DirectionTolerance)),
            (defaults with { DirectionTolerance = 50 }, nameof(PdfWordOptions.DirectionTolerance)),
            (defaults with { BaselineTolerance = double.NaN }, nameof(PdfWordOptions.BaselineTolerance)),
            (defaults with { WordGapRatio = -1 }, nameof(PdfWordOptions.WordGapRatio)),
            (defaults with { MinWordGapRatio = 0.7 }, nameof(PdfWordOptions.MinWordGapRatio)),
            (defaults with { MaxWordGapRatio = double.PositiveInfinity }, nameof(PdfWordOptions.MaxWordGapRatio)),
            (defaults with { DuplicateTolerance = 0 }, nameof(PdfWordOptions.DuplicateTolerance)),
            (defaults with { AdaptiveMinGaps = 1 }, nameof(PdfWordOptions.AdaptiveMinGaps)),
        ];

        // Act / Assert: each is rejected with the option's name
        foreach (var (options, name) in invalid)
        {
            var error = Assert.Throws<ArgumentOutOfRangeException>(() => WordGrouper.Group([], options, TestContext.Current.CancellationToken));
            Assert.Equal(name, error.ParamName);
        }

        // Act / Assert: null arguments and a null unmapped text
        Assert.Throws<ArgumentNullException>(() => WordGrouper.Group([], defaults with { UnmappedCharacter = null! }, TestContext.Current.CancellationToken));
        Assert.Throws<ArgumentNullException>(() => WordGrouper.Group(null!, defaults, TestContext.Current.CancellationToken));
        Assert.Throws<ArgumentNullException>(() => WordGrouper.Group([], null!, TestContext.Current.CancellationToken));
        Assert.Throws<ArgumentNullException>(() => WordGrouper.Group([null!], defaults, TestContext.Current.CancellationToken));
        Assert.Empty(WordGrouper.Group([], defaults, TestContext.Current.CancellationToken));
    }

    /// <summary>
    ///     Proves that with the hidden-split option a hidden run next to visible letters is its own word, that every
    ///     word is hidden or visible as a whole with its reasons, and that without the option the same glyphs form one
    ///     word that reports the hidden letters it holds.
    /// </summary>
    [Fact]
    public void WordGrouper_Group_SplitHidden_HiddenRunSplitsFromVisibleNeighbor()
    {
        // Arrange: "ab" visible followed without a gap by "cd" hidden by the invisible render mode, then " ef" visible
        LayoutGlyph[] glyphs =
        [
            TestGlyphs.At("a", 0, 100, 0),
            TestGlyphs.At("b", 5, 100, 1),
            TestGlyphs.At("c", 10, 100, 2, hiddenReasons: PdfHiddenReasons.InvisibleRenderMode),
            TestGlyphs.At("d", 15, 100, 3, hiddenReasons: PdfHiddenReasons.InvisibleRenderMode | PdfHiddenReasons.ClippedOut),
            TestGlyphs.At(" ", 20, 100, 4),
            TestGlyphs.At("e", 25, 100, 5),
            TestGlyphs.At("f", 30, 100, 6),
        ];

        // Act: group with and without the split
        var split = WordGrouper.Group(glyphs, PdfWordOptions.Default, splitHidden: true, TestContext.Current.CancellationToken);
        var joined = WordGrouper.Group(glyphs, PdfWordOptions.Default, TestContext.Current.CancellationToken);

        // Assert: the hidden run is a word of its own, hidden as a whole, with the union of its reasons
        Assert.Equal(["ab", "cd", "ef"], split.Select(word => word.Text));
        Assert.Equal([false, true, false], split.Select(word => word.IsHidden));
        Assert.Equal(PdfHiddenReasons.None, split[0].HiddenReasons);
        Assert.Equal(PdfHiddenReasons.InvisibleRenderMode | PdfHiddenReasons.ClippedOut, split[1].HiddenReasons);

        // Assert: without the split the neighbors share a word that still reports its hidden letters
        Assert.Equal(["abcd", "ef"], joined.Select(word => word.Text));
        Assert.Equal([true, false], joined.Select(word => word.IsHidden));
    }

    /// <summary>
    ///     Proves that the undetermined state never splits a word, while a definite change still does: with the
    ///     hidden-split option, letters whose visibility is undetermined stay in the word of their visible neighbors and
    ///     flag it, a hidden letter next to them is a word of its own, and a hidden letter that also has an
    ///     undetermined reason is hidden and not undetermined.
    /// </summary>
    [Fact]
    public void WordGrouper_Group_UndeterminedState_NoSplitAndWordFlag()
    {
        // Arrange: "ab" visible followed without a gap by "cd" soft masked (undetermined), then "e" hidden with a soft mask too, then " fg" visible
        LayoutGlyph[] glyphs =
        [
            TestGlyphs.At("a", 0, 100, 0),
            TestGlyphs.At("b", 5, 100, 1),
            TestGlyphs.At("c", 10, 100, 2, hiddenReasons: PdfHiddenReasons.SoftMasked),
            TestGlyphs.At("d", 15, 100, 3, hiddenReasons: PdfHiddenReasons.SoftMasked | PdfHiddenReasons.BackdropUnknown),
            TestGlyphs.At("e", 20, 100, 4, hiddenReasons: PdfHiddenReasons.InvisibleRenderMode | PdfHiddenReasons.SoftMasked),
            TestGlyphs.At(" ", 25, 100, 5),
            TestGlyphs.At("f", 30, 100, 6),
            TestGlyphs.At("g", 35, 100, 7),
        ];

        // Act: group with the split
        var split = WordGrouper.Group(glyphs, PdfWordOptions.Default, splitHidden: true, TestContext.Current.CancellationToken);

        // Assert: the undetermined letters stay with "ab" and flag the word; the hidden letter is a word of its own
        Assert.Equal(["abcd", "e", "fg"], split.Select(word => word.Text));
        Assert.Equal([false, true, false], split.Select(word => word.IsHidden));
        Assert.Equal([true, false, false], split.Select(word => word.IsVisibilityUndetermined));
        Assert.Equal(PdfHiddenReasons.SoftMasked | PdfHiddenReasons.BackdropUnknown, split[0].HiddenReasons);
        Assert.Equal(PdfHiddenReasons.InvisibleRenderMode | PdfHiddenReasons.SoftMasked, split[1].HiddenReasons);
    }

    /// <summary>
    ///     Proves that with the hidden-split option a hidden duplicate of a visible glyph and a hidden combining mark
    ///     over a visible letter are not absorbed by the visible glyph, so hidden text never disappears into a visible
    ///     word, while the same glyphs without the option are absorbed as before.
    /// </summary>
    [Fact]
    public void WordGrouper_Group_SplitHidden_HiddenDuplicateAndMark_NotAttachedToVisible()
    {
        // Arrange: a visible "a" with a hidden duplicate at the same place, and a visible "e" with a hidden accent over it
        LayoutGlyph[] glyphs =
        [
            TestGlyphs.At("a", 0, 100, 0),
            TestGlyphs.At("a", 0, 100, 1, hiddenReasons: PdfHiddenReasons.Transparent),
            TestGlyphs.At("e", 50, 100, 2),
            TestGlyphs.At("\u0301", 51, 100, 3, width: 3, hiddenReasons: PdfHiddenReasons.Transparent),
        ];

        // Act: group with and without the split
        var split = WordGrouper.Group(glyphs, PdfWordOptions.Default, splitHidden: true, TestContext.Current.CancellationToken);
        var joined = WordGrouper.Group(glyphs, PdfWordOptions.Default, TestContext.Current.CancellationToken);

        // Assert: every hidden glyph stays in a hidden word of its own
        Assert.Equal(4, split.Sum(word => word.Glyphs.Count));
        Assert.All(split, word => Assert.Equal(word.Glyphs.All(glyph => glyph.IsHidden), word.IsHidden));
        Assert.Equal(2, split.Count(word => word.IsHidden));
        Assert.Equal(2, split.Count(word => !word.IsHidden));
        Assert.Contains(split, word => word.IsHidden && word.Text == "\u0301");

        // Assert: without the split the duplicate and the accent join the visible glyphs
        Assert.Equal(["a", "e\u0301"], joined.Select(word => word.Text));
    }

    /// <summary>
    ///     Proves that a word of explicit spaces only reports the hidden state of its spaces, and that a hidden space
    ///     after a visible word does not make that word hidden.
    /// </summary>
    [Fact]
    public void WordGrouper_Group_SplitHidden_SpacesDoNotDecideWordState()
    {
        // Arrange: a visible word followed by a hidden space, then a visible word
        LayoutGlyph[] glyphs =
        [
            TestGlyphs.At("a", 0, 100, 0),
            TestGlyphs.At(" ", 5, 100, 1, hiddenReasons: PdfHiddenReasons.OutsideCropBox),
            TestGlyphs.At("b", 10, 100, 2),
        ];

        // Act: group with the split
        var words = WordGrouper.Group(glyphs, PdfWordOptions.Default, splitHidden: true, TestContext.Current.CancellationToken);

        // Assert: both words are visible
        Assert.Equal(["a", "b"], words.Select(word => word.Text));
        Assert.All(words, word => Assert.False(word.IsHidden));
    }

    /// <summary>
    ///     Proves that a cancelled token stops the grouping: a token that is already cancelled throws before any
    ///     work, a token cancelled while the glyphs are read throws instead of completing, and a token that is not
    ///     cancelled gives the same words as no token.
    /// </summary>
    [Fact]
    public void WordGrouper_Group_CancelledToken_ThrowsOperationCanceled()
    {
        // Arrange: the glyphs of a line, a cancelled token, and a list that cancels a source when its fifth glyph is read
        var glyphs = LayoutTestDocuments.Glyphs(content => content.TextLines(PdfStandardFont.Helvetica, 10, 72, 700, 12, "Some words to group"));
        using var cancelled = new CancellationTokenSource();
        cancelled.Cancel();
        using var source = new CancellationTokenSource();
        var cancelOnRead = new CancelOnReadList<LayoutGlyph>(glyphs, source, 5);

        // Act / Assert: the cancelled token throws, and so does the token cancelled while the glyphs were read
        Assert.ThrowsAny<OperationCanceledException>(() => WordGrouper.Group(glyphs, PdfWordOptions.Default, cancelled.Token));
        Assert.ThrowsAny<OperationCanceledException>(() => WordGrouper.Group(cancelOnRead, PdfWordOptions.Default, source.Token));
        Assert.True(cancelOnRead.Reads >= 5);

        // Assert: a token that is not cancelled completes with the words
        Assert.Equal(
            ["Some", "words", "to", "group"],
            WordGrouper.Group(glyphs, PdfWordOptions.Default, TestContext.Current.CancellationToken).Select(word => word.Text));
    }
}
