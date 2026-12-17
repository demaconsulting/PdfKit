using DemaConsulting.PdfKit.Layout.Tests.TestSupport;

namespace DemaConsulting.PdfKit.Layout.Tests;

/// <summary>
///     Unit tests for the joining rules of the lines of a block (the <c>HyphenatedBreak</c> rules, reached through
///     <see cref="PdfLayoutBlock.GetText"/>): hyphens and dashes between letters and digits, and the decision whether
///     the hyphen of a word broken at a line end is removed or kept.
/// </summary>
/// <remarks>
///     The blocks are built from glyph runs, so any character can end a line, and they belong to no analysis result:
///     the document's own words are not available, the compound prefixes alone decide. The evidence of a document is
///     covered by <see cref="WordEvidenceTests"/> and the system tests.
/// </remarks>
public class HyphenatedBreakTests
{
    /// <summary>
    ///     The options that join the lines without de-hyphenation.
    /// </summary>
    private static readonly PdfBlockTextOptions Joined = new() { LineBreaks = false };

    /// <summary>
    ///     The options that join the lines and remove the hyphen of a typesetter break.
    /// </summary>
    private static readonly PdfBlockTextOptions Dehyphenated = new() { LineBreaks = false, Dehyphenate = true };

    /// <summary>
    ///     Proves that a hyphen or a dash between letters or digits joins the two lines without a space, with and
    ///     without de-hyphenation, and that a digit next to the hyphen keeps it: the table of the request for ranges,
    ///     codes, and identifiers. A hyphen or a dash that does not stand between two letters or digits keeps the
    ///     space: after a space or a punctuation mark, before a punctuation mark, and the minus sign and the em dash.
    /// </summary>
    /// <param name="first">The first line.</param>
    /// <param name="second">The second line.</param>
    /// <param name="expected">The joined text.</param>
    [Theory]
    [InlineData("pages 10-", "20", "pages 10-20")]
    [InlineData("ISO-", "9001", "ISO-9001")]
    [InlineData("REQ-", "042", "REQ-042")]
    [InlineData("2026-", "12-17", "2026-12-17")]
    [InlineData("10\u2013", "20", "10\u201320")]
    [InlineData("10\u2010", "20", "10\u201020")]
    [InlineData("10\u2011", "20", "10\u201120")]
    [InlineData("555\u2012", "1234", "555\u20121234")]
    [InlineData("COVID-", "19", "COVID-19")]
    [InlineData("Smith\u2013", "Jones", "Smith\u2013Jones")]
    [InlineData("x-", "1", "x-1")]
    [InlineData("a range -", "20", "a range - 20")]
    [InlineData("10 \u2013", "20", "10 \u2013 20")]
    [InlineData("value:-", "20", "value:- 20")]
    [InlineData("10-", "(20)", "10- (20)")]
    [InlineData("10\u2212", "20", "10\u2212 20")]
    [InlineData("word\u2014", "word", "word\u2014 word")]
    [InlineData("done.", "next", "done. next")]
    public void PdfLayoutBlock_GetText_DashAtLineEnd_JoinedBetweenAlphanumericsOnly(string first, string second, string expected)
    {
        // Arrange: two lines, the first ending in a hyphen, a dash, or something else
        var block = TwoLines(first, second);

        // Act / Assert: the same text with and without de-hyphenation, because no hyphen next to a digit is removed
        Assert.Equal(expected, block.GetText(Joined));
        Assert.Equal(expected, block.GetText(Dehyphenated));
    }

    /// <summary>
    ///     Proves that a soft hyphen is still removed without a space, whatever follows it.
    /// </summary>
    [Fact]
    public void PdfLayoutBlock_GetText_SoftHyphenBeforeDigit_RemovedWithoutSpace()
    {
        // Arrange: a line that ends in a soft hyphen and a line that starts with a digit
        var block = TwoLines("part\u00AD", "42 done");

        // Act / Assert: the soft hyphen is dropped and nothing is added
        Assert.Equal("part42 done", block.GetText(Joined));
    }

    /// <summary>
    ///     Proves the typesetter break and the compound of the request's table without document evidence: "under-" and
    ///     "standing" lose the hyphen; "well-known", "self-contained", and "state-of-the-art" keep it.
    /// </summary>
    /// <param name="first">The first line.</param>
    /// <param name="second">The second line.</param>
    /// <param name="expected">The text with de-hyphenation.</param>
    [Theory]
    [InlineData("under-", "standing", "understanding")]
    [InlineData("well-", "known", "well-known")]
    [InlineData("self-", "contained", "self-contained")]
    [InlineData("state-", "of-the-art", "state-of-the-art")]
    [InlineData("state-of-the-", "art", "state-of-the-art")]
    [InlineData("Self-", "contained", "Self-contained")]
    [InlineData("co-", "operate", "cooperate")]
    [InlineData("a long under-", "standing word", "a long understanding word")]
    public void PdfLayoutBlock_GetText_DehyphenateCompoundOrBreak_KeepsCompoundHyphen(string first, string second, string expected)
    {
        // Arrange: a word broken at a line end
        var block = TwoLines(first, second);

        // Act / Assert: de-hyphenation removes a typesetter break only; without it every hyphen stays
        Assert.Equal(expected, block.GetText(Dehyphenated));
        Assert.Equal(first + second, block.GetText(Joined));
    }

    /// <summary>
    ///     Proves that a hyphen before an uppercase letter is kept, and that the other kinds of hyphen (U+2010 and
    ///     U+2011) are removed like the hyphen-minus when they break a word.
    /// </summary>
    /// <param name="first">The first line.</param>
    /// <param name="second">The second line.</param>
    /// <param name="expected">The text with de-hyphenation.</param>
    [Theory]
    [InlineData("under-", "Standing", "under-Standing")]
    [InlineData("under\u2010", "standing", "understanding")]
    [InlineData("under\u2011", "standing", "understanding")]
    [InlineData("under\u2013", "standing", "under\u2013standing")]
    public void PdfLayoutBlock_GetText_DehyphenateHyphenKinds_OnlyLowercaseHyphenRemoved(string first, string second, string expected)
    {
        // Arrange: lines that end in a hyphen or an en dash
        var block = TwoLines(first, second);

        // Act / Assert: only a hyphen before a lowercase letter is removed; an en dash is never removed
        Assert.Equal(expected, block.GetText(Dehyphenated));
    }

    /// <summary>
    ///     Proves that the compound prefixes are configurable: an empty list removes the hyphen after "well", a custom
    ///     list keeps it after "co", and the comparison ignores case.
    /// </summary>
    [Fact]
    public void PdfBlockTextOptions_CompoundPrefixes_ConfigurableAndCaseInsensitive()
    {
        // Arrange: a compound that the default list knows and a break that it does not
        var wellKnown = TwoLines("well-", "known");
        var cooperate = TwoLines("co-", "operate");

        // Act: switch the list off, and replace it
        var none = Dehyphenated with { CompoundPrefixes = [] };
        var custom = Dehyphenated with { CompoundPrefixes = ["CO"] };

        // Assert: the default list keeps "well-known" only, an empty one keeps nothing, a custom one keeps its words
        Assert.Equal("well-known", wellKnown.GetText(Dehyphenated));
        Assert.Equal("wellknown", wellKnown.GetText(none));
        Assert.Equal("cooperate", cooperate.GetText(Dehyphenated));
        Assert.Equal("co-operate", cooperate.GetText(custom));
        Assert.Equal("wellknown", wellKnown.GetText(custom));
    }

    /// <summary>
    ///     Proves that the default compound prefixes are the documented ones, that the list is copied when it is set,
    ///     and that a null list or a null word is refused.
    /// </summary>
    [Fact]
    public void PdfBlockTextOptions_CompoundPrefixes_DefaultCopiedAndValidated()
    {
        // Arrange / Act: read the default list, and set a list that is changed afterwards
        var list = new List<string> { "self" };
        var options = new PdfBlockTextOptions { CompoundPrefixes = list };
        list.Add("well");

        // Assert: the default holds the documented words and never "under" or "pre"; the copy is not affected
        Assert.Equal(
            ["self", "well", "non", "all", "half", "cross", "multi", "semi", "anti", "quasi", "pseudo", "vice"],
            PdfBlockTextOptions.Default.CompoundPrefixes);
        Assert.Equal(["self"], options.CompoundPrefixes);
        Assert.Throws<ArgumentNullException>(() => new PdfBlockTextOptions { CompoundPrefixes = null! });
        Assert.Throws<ArgumentNullException>(() => new PdfBlockTextOptions { CompoundPrefixes = [null!] });

        // Assert: the returned list is read-only and is not the backing array, so the shared default cannot be changed
        Assert.IsNotType<string[]>(PdfBlockTextOptions.Default.CompoundPrefixes);
        Assert.IsNotType<string[]>(options.CompoundPrefixes);
        Assert.Throws<NotSupportedException>(() => ((IList<string>)options.CompoundPrefixes)[0] = "x");
        Assert.Throws<NotSupportedException>(() => ((IList<string>)PdfBlockTextOptions.Default.CompoundPrefixes).Add("x"));
        Assert.Equal(["self"], options.CompoundPrefixes);
        Assert.Equal(12, PdfBlockTextOptions.Default.CompoundPrefixes.Count);
    }

    /// <summary>
    ///     Builds the one block of two lines of text, one above the other.
    /// </summary>
    /// <param name="first">The first line.</param>
    /// <param name="second">The second line.</param>
    /// <returns>The block.</returns>
    private static PdfLayoutBlock TwoLines(string first, string second)
    {
        var glyphs = TestGlyphs.Run(first, 0, 10, 0);
        glyphs.AddRange(TestGlyphs.Run(second, 0, 22, 100));
        return Assert.Single(LayoutTestDocuments.BlocksOf(glyphs));
    }
}
