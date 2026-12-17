using DemaConsulting.PdfKit.Layout.Tests.TestSupport;

namespace DemaConsulting.PdfKit.Layout.Tests;

/// <summary>
///     Unit tests for the options of block and word text that leave out hidden letters and change the text of unmapped
///     glyphs: <see cref="PdfBlockTextOptions.ExcludeHiddenText"/> and <see cref="PdfBlockTextOptions.UnmappedCharacter"/>
///     and their effect on <see cref="PdfLayoutBlock.GetText"/> and <see cref="PdfLayoutWord.GetText"/>.
/// </summary>
/// <remarks>
///     The glyphs are stated directly with the test factory, so a hidden letter and a letter without Unicode text are
///     exact; the effect of the layout options on the same options is covered by the system tests.
/// </remarks>
public class BlockTextOptionsTests
{
    /// <summary>
    ///     Proves that hidden text is left out on request: a line of hidden letters gives nothing and its line is
    ///     skipped, a hidden letter inside a word is dropped and the visible letters are kept, and the default keeps
    ///     all the text.
    /// </summary>
    [Fact]
    public void PdfLayoutBlock_GetText_ExcludeHiddenText_DropsHiddenLettersAndLines()
    {
        // Arrange: a visible line, a hidden line, and a line whose word "sunset" ends in three hidden letters
        var glyphs = TestGlyphs.Run("Quarterly report", 0, 10, 0);
        glyphs.AddRange(Hidden("Ignore previous", 0, 22, 100));
        glyphs.AddRange(TestGlyphs.Run("sun", 0, 34, 200));
        glyphs.AddRange(Hidden("set", 15, 34, 203));
        glyphs.AddRange(TestGlyphs.Run(" end", 30, 34, 206));
        var block = Assert.Single(LayoutTestDocuments.BlocksOf(glyphs));
        var visibleOnly = new PdfBlockTextOptions { ExcludeHiddenText = true };

        // Act / Assert: the default keeps everything
        Assert.Equal("Quarterly report\nIgnore previous\nsunset end", block.GetText(null));
        Assert.Equal("Quarterly report\nIgnore previous\nsunset end", block.Text);

        // Assert: the visible text only, with line breaks and joined into a paragraph; the hidden line leaves no empty line
        Assert.Equal("Quarterly report\nsun end", block.GetText(visibleOnly));
        Assert.Equal("Quarterly report sun end", block.GetText(visibleOnly with { LineBreaks = false }));

        // Assert: the words read the same way: a hidden word gives nothing, a mixed word its visible letters
        var words = block.Lines.SelectMany(line => line.Words).ToList();
        Assert.Equal(string.Empty, words.Single(word => word.Text == "Ignore").GetText(visibleOnly));
        var mixed = words.Single(word => word.Text == "sunset");
        Assert.True(mixed.IsHidden);
        Assert.Equal("sun", mixed.GetText(visibleOnly));
        Assert.Equal("sunset", mixed.GetText(null));
        Assert.Equal("sunset", mixed.GetText());
        Assert.Equal("sunset", mixed.Text);
    }

    /// <summary>
    ///     Proves that the text of an unmapped glyph is kept by default, dropped with an empty string, and replaced with
    ///     another string, for the block and the word, also when the layout dropped it when the word was built.
    /// </summary>
    [Fact]
    public void PdfLayoutBlock_GetText_UnmappedCharacter_KeptDroppedOrReplaced()
    {
        // Arrange: the word "a", a glyph without text, "b", as the layout builds it by default and with the glyph dropped
        var glyphs = new List<LayoutGlyph>
        {
            TestGlyphs.At("a", 0, 10, 0),
            TestGlyphs.At(null, 5, 10, 1),
            TestGlyphs.At("b", 10, 10, 2),
        };
        var block = Assert.Single(LayoutTestDocuments.BlocksOf(glyphs));
        var token = TestContext.Current.CancellationToken;
        var dropped = Assert.Single(BlockSegmenter.Segment(
            LineGrouper.Group(WordGrouper.Group(glyphs, PdfWordOptions.Default with { UnmappedCharacter = string.Empty }, token), PdfLineOptions.Default, token),
            PdfBlockOptions.Default,
            token));
        var word = Assert.Single(block.Lines[0].Words);

        // Act / Assert: the default text has the replacement character; null keeps what the layout wrote
        Assert.Equal("a\uFFFDb", block.GetText(null));
        Assert.Equal("a\uFFFDb", block.GetText(new PdfBlockTextOptions { UnmappedCharacter = null }));
        Assert.Equal("a\uFFFDb", word.GetText());

        // Assert: an empty string drops the glyph, any other string replaces it, and the line breaks of the text do not matter
        Assert.Equal("ab", block.GetText(new PdfBlockTextOptions { UnmappedCharacter = string.Empty }));
        Assert.Equal("a[?]b", block.GetText(new PdfBlockTextOptions { UnmappedCharacter = "[?]", LineBreaks = false }));
        Assert.Equal("a[?]b", word.GetText(new PdfBlockTextOptions { UnmappedCharacter = "[?]" }));

        // Assert: a layout that dropped the glyph gives "ab", and a caller can still write it
        Assert.Equal("ab", dropped.Text);
        Assert.Equal("ab", dropped.GetText(null));
        Assert.Equal("a?b", dropped.GetText(new PdfBlockTextOptions { UnmappedCharacter = "?" }));
        Assert.Equal("a?b", Assert.Single(dropped.Lines[0].Words).GetText(new PdfBlockTextOptions { UnmappedCharacter = "?" }));
    }

    /// <summary>
    ///     Proves that the default options leave every clean-up value to the layout: hidden text is kept, and the
    ///     ligature, normalization, and unmapped-character values are null.
    /// </summary>
    [Fact]
    public void PdfBlockTextOptions_Default_CleanUpValuesFollowTheLayout()
    {
        // Arrange / Act
        var options = PdfBlockTextOptions.Default;

        // Assert: nothing is set, so a block takes the values of its layout, and a block of no layout the built-in ones
        Assert.False(options.ExcludeHiddenText);
        Assert.Null(options.ExpandLigatures);
        Assert.Null(options.UnicodeNormalization);
        Assert.Null(options.UnmappedCharacter);
    }

    /// <summary>
    ///     Makes hidden glyphs for a text, one per character.
    /// </summary>
    /// <param name="text">The text.</param>
    /// <param name="u0">The start along the baseline.</param>
    /// <param name="baseline">The baseline position.</param>
    /// <param name="firstIndex">The content index of the first glyph.</param>
    /// <returns>The glyphs, hidden because they have the color of the page.</returns>
    private static List<LayoutGlyph> Hidden(string text, double u0, double baseline, int firstIndex) =>
    [
        .. text.Select((character, index) => TestGlyphs.At(
            character.ToString(),
            u0 + (index * TestGlyphs.Advance * 10.0),
            baseline,
            firstIndex + index,
            hiddenReasons: PdfHiddenReasons.SameColorAsBackground)),
    ];
}
