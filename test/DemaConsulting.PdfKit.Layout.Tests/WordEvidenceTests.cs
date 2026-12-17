using DemaConsulting.PdfKit.Layout.Tests.TestSupport;

namespace DemaConsulting.PdfKit.Layout.Tests;

/// <summary>
///     Unit tests for <c>WordEvidence</c>, the index of the unbroken words of an analysis result that decides the
///     hyphen of a word broken at a line end.
/// </summary>
public class WordEvidenceTests
{
    /// <summary>
    ///     Proves that the index counts unbroken words by form, ignoring case and the punctuation around a word, and
    ///     leaves out the fragments of words broken at a line end, words with digits or other characters inside, and
    ///     suspended hyphens.
    /// </summary>
    [Fact]
    public void WordEvidence_Build_CountsUnbrokenWordsByForm()
    {
        // Arrange: a block with unbroken words, a word broken at a hyphen, and words that are no candidates
        var block = Assert.Single(LayoutTestDocuments.Blocks(content => content.TextLines(
            PdfStandardFont.Helvetica,
            10,
            72,
            700,
            12,
            "The crossover of staff, a Well-Known rule, (well-known) and pre- and post-war",
            "under-",
            "standing and crossover 10-20 a/b ISO-9001 co-",
            "operate")));

        // Act: build the evidence
        var evidence = WordEvidence.Build([block]);

        // Assert: the unbroken words are counted by form, with the case and the punctuation ignored
        Assert.Equal(2, evidence.CountJoined("crossover"));
        Assert.Equal(2, evidence.CountJoined("CROSSOVER"));
        Assert.Equal(1, evidence.CountJoined("staff"));
        Assert.Equal(2, evidence.CountHyphenated("well-known"));
        Assert.Equal(2, evidence.CountHyphenated("Well\u2010Known"));
        Assert.Equal(1, evidence.CountHyphenated("post-war"));

        // Assert: the fragments of a broken word are no evidence, nor are digits, other characters, or a suspended hyphen
        Assert.Equal(0, evidence.CountJoined("understanding"));
        Assert.Equal(0, evidence.CountJoined("standing"));
        Assert.Equal(0, evidence.CountJoined("operate"));
        Assert.Equal(0, evidence.CountJoined("pre"));
        Assert.Equal(0, evidence.CountHyphenated("10-20"));
        Assert.Equal(0, evidence.CountHyphenated("iso-9001"));
        Assert.Equal(0, evidence.CountJoined("a/b"));
        Assert.Equal(0, evidence.CountJoined("well-known"));
    }

    /// <summary>
    ///     Proves that the normal form ignores case and soft hyphens and unifies the hyphens.
    /// </summary>
    [Fact]
    public void WordEvidence_Normalize_LowercaseUnifiedHyphensNoSoftHyphen()
    {
        // Arrange / Act / Assert: case, hyphen kinds, and soft hyphens
        Assert.Equal("well-known", WordEvidence.Normalize("Well\u2010Known"));
        Assert.Equal("a-b-c", WordEvidence.Normalize("A\u2011B-C"));
        Assert.Equal("word", WordEvidence.Normalize("Wo\u00ADrd"));
    }
}
