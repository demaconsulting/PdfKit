using DemaConsulting.PdfKit.Core.Tests.TestSupport;
using DemaConsulting.PdfKit.Objects;

namespace DemaConsulting.PdfKit.Core.Tests.Document;

/// <summary>
///     Unit tests for the page label writing members of the PdfPageLabels unit: <see cref="PdfDocument.SetPageLabels"/>
///     and <see cref="PdfDocument.RemovePageLabels"/>, with the validation of <see cref="PdfPageLabelRange"/> values.
/// </summary>
/// <remarks>
///     Every test writes labels through the document and checks the result with the independent page label reader of
///     the same or a reopened document, and with the raw number tree for the entries the reader does not expose.
/// </remarks>
public class PdfPageLabelsWriterTests
{
    /// <summary>
    ///     Proves that ranges of every style round-trip as equal ranges, that the labels of the pages and the lookup of a
    ///     label's page follow them, and that the document shows them before it is saved.
    /// </summary>
    [Fact]
    public void PdfPageLabelsWriter_SetPageLabels_AllStyles_RoundTripAsEqualRanges()
    {
        // Arrange: twelve pages and one range of each style, with prefixes and first numbers
        using var document = AnnotationTestFile.CreateDocument(12);
        PdfPageLabelRange[] ranges =
        [
            new(0, PdfPageLabelStyle.LowerRoman, null, 1),
            new(2, PdfPageLabelStyle.DecimalArabic, null, 1),
            new(5, PdfPageLabelStyle.UpperRoman, "App-", 3),
            new(7, PdfPageLabelStyle.UpperLetters, null, 1),
            new(9, PdfPageLabelStyle.LowerLetters, "x", 2),
            new(11, PdfPageLabelStyle.None, "Back", 1),
        ];

        // Act: set the labels, read them in the same document, then save and reopen
        document.SetPageLabels(ranges);
        var sameDocument = document.PageLabels.ToArray();
        using var reopened = PdfDocument.Open(document.ToArray());

        // Assert: equal ranges both ways, the labels of the pages, and the page of a label
        Assert.Equal(ranges, sameDocument);
        Assert.Equal(ranges, reopened.PageLabels.ToArray());
        Assert.Empty(reopened.PageLabels.Issues);
        Assert.Equal(
            ["i", "ii", "1", "2", "3", "App-III", "App-IV", "A", "B", "xb", "xc", "Back"],
            Enumerable.Range(0, 12).Select(reopened.GetPageLabel));
        Assert.True(reopened.TryGetPageIndex("App-IV", out var index));
        Assert.Equal(6, index);
    }

    /// <summary>
    ///     Proves the entries of the page label dictionaries: the style names, the prefix only when there is one (an
    ///     empty prefix is none), the first number only when it is not 1, and integer keys that are the start pages.
    /// </summary>
    [Fact]
    public void PdfPageLabelsWriter_SetPageLabels_RangeDictionaries_HaveOnlyNeededEntries()
    {
        // Arrange: a range of each shape
        using var document = AnnotationTestFile.CreateDocument(10);
        document.SetPageLabels(
        [
            new(0, PdfPageLabelStyle.LowerRoman, string.Empty, 1),
            new(2, PdfPageLabelStyle.DecimalArabic, "P-", 7),
            new(4, PdfPageLabelStyle.UpperLetters, null, 1),
            new(6, PdfPageLabelStyle.None, "Café", 1),
            new(8, PdfPageLabelStyle.UpperRoman, null, 2),
        ]);

        // Act: read the raw tree of the saved document
        using var reopened = PdfDocument.Open(document.ToArray());
        var root = Assert.IsType<PdfDictionary>(reopened.Resolve(reopened.Catalog["PageLabels"]));
        var nums = Assert.IsType<PdfArray>(root["Nums"]);
        var keys = Enumerable.Range(0, 5).Select(index => ((PdfInteger)nums[index * 2]).Value).ToArray();
        var dictionaries = Enumerable.Range(0, 5).Select(index => Assert.IsType<PdfDictionary>(reopened.Resolve(nums[index * 2 + 1]))).ToArray();

        // Assert: keys and entries
        Assert.Equal([0L, 2, 4, 6, 8], keys);
        Assert.Equal(["S"], dictionaries[0].Keys.Select(key => key.Value));
        Assert.Equal("r", ((PdfName)dictionaries[0]["S"]).Value);
        Assert.Equal(["P", "S", "St"], dictionaries[1].Keys.Select(key => key.Value).Order());
        Assert.Equal(7L, ((PdfInteger)dictionaries[1]["St"]).Value);
        Assert.Equal("A", ((PdfName)dictionaries[2]["S"]).Value);
        Assert.False(dictionaries[2].ContainsKey("P"));
        Assert.False(dictionaries[3].ContainsKey("S"));
        Assert.Equal("Café", ((PdfString)dictionaries[3]["P"]).ToText());
        Assert.Equal("R", ((PdfName)dictionaries[4]["S"]).Value);
        Assert.Null(reopened.PageLabels[0].Prefix);
    }

    /// <summary>
    ///     Proves that more ranges than fit one node are written as a balanced tree whose every range is read back.
    /// </summary>
    [Fact]
    public void PdfPageLabelsWriter_SetPageLabels_ManyRanges_BalancedTreeReadBack()
    {
        // Arrange: 100 ranges that each start at an even page
        using var document = AnnotationTestFile.CreateDocument(1);
        var ranges = Enumerable.Range(0, 100)
            .Select(index => new PdfPageLabelRange(index * 2, PdfPageLabelStyle.DecimalArabic, $"s{index}-", index + 1))
            .ToArray();

        // Act: set and reopen
        document.SetPageLabels(ranges);
        using var reopened = PdfDocument.Open(document.ToArray());
        var root = Assert.IsType<PdfDictionary>(reopened.Resolve(reopened.Catalog["PageLabels"]));

        // Assert: a tree with kids and limits, and every range
        Assert.True(root.ContainsKey("Kids"));
        Assert.False(root.ContainsKey("Limits"));
        Assert.Equal(ranges, reopened.PageLabels.ToArray());
    }

    /// <summary>
    ///     Proves that new labels replace the labels a document already has, in a full save and in an incremental update,
    ///     that setting them again reuses the objects of the first call, and that removing them leaves decimal labels.
    /// </summary>
    [Fact]
    public void PdfPageLabelsWriter_SetPageLabels_ExistingLabels_ReplacedReusedAndRemoved()
    {
        // Arrange: an opened document that has labels of its own
        using var document = PageLabelTestFile.Open(6, PageLabelTestFile.Labels("0 << /S /r >> 2 << /S /D >>"));

        // Act: replace them, in a full and an incremental save; set again with more ranges, and then remove them
        document.SetPageLabels([new(0, PdfPageLabelStyle.UpperLetters, null, 1), new(3, PdfPageLabelStyle.DecimalArabic, "N", 1)]);
        using var full = PdfDocument.Open(document.ToArray());
        using var incremental = PdfDocument.Open(document.ToArray(new PdfSaveOptions { Mode = PdfSaveMode.Incremental }));
        var nextBefore = document.AddObject(PdfNull.Instance).Id.Number;
        document.SetPageLabels([new(0, PdfPageLabelStyle.LowerLetters, null, 1)]);
        var nextAfter = document.AddObject(PdfNull.Instance).Id.Number;
        var again = document.GetPageLabel(4);
        document.RemovePageLabels();
        document.RemovePageLabels();

        // Assert: replaced in both saves, reused objects, and decimal labels after removal
        Assert.Equal(["A", "B", "C", "N1", "N2", "N3"], Enumerable.Range(0, 6).Select(full.GetPageLabel));
        Assert.Equal(["A", "B", "C", "N1", "N2", "N3"], Enumerable.Range(0, 6).Select(incremental.GetPageLabel));
        Assert.Equal(nextBefore + 1, nextAfter);
        Assert.Equal("e", again);
        Assert.False(document.PageLabels.IsPresent);
        Assert.Equal("5", document.GetPageLabel(4));
        Assert.False(document.Catalog.ContainsKey("PageLabels"));
    }

    /// <summary>
    ///     Proves that invalid ranges are refused and leave the document without labels: no ranges, a null range, a first
    ///     range that does not start at page 0, start pages that are not ascending, a first number below 1 or too large
    ///     for its style, an undefined style, and a prefix that is too long.
    /// </summary>
    [Fact]
    public void PdfPageLabelsWriter_SetPageLabels_InvalidRanges_ThrowAndChangeNothing()
    {
        // Arrange: a document and a valid first range
        using var document = AnnotationTestFile.CreateDocument(3);
        var first = new PdfPageLabelRange(0, PdfPageLabelStyle.DecimalArabic, null, 1);

        // Act and assert: each invalid input
        Assert.Throws<ArgumentNullException>(() => document.SetPageLabels(null!));
        Assert.Throws<ArgumentException>(() => document.SetPageLabels([]));
        Assert.Throws<ArgumentException>(() => document.SetPageLabels([first, null!]));
        Assert.Throws<ArgumentException>(() => document.SetPageLabels([new(1, PdfPageLabelStyle.DecimalArabic, null, 1)]));
        Assert.Throws<ArgumentException>(() => document.SetPageLabels([first, new(2, PdfPageLabelStyle.LowerRoman, null, 1), new(2, PdfPageLabelStyle.DecimalArabic, null, 1)]));
        Assert.Throws<ArgumentException>(() => document.SetPageLabels([first, new(2, PdfPageLabelStyle.LowerRoman, null, 1), new(1, PdfPageLabelStyle.DecimalArabic, null, 1)]));
        Assert.Throws<ArgumentException>(() => document.SetPageLabels([new(-1, PdfPageLabelStyle.DecimalArabic, null, 1)]));
        Assert.Throws<ArgumentOutOfRangeException>(() => document.SetPageLabels([new(0, PdfPageLabelStyle.DecimalArabic, null, 0)]));
        Assert.Throws<ArgumentOutOfRangeException>(() => document.SetPageLabels([new(0, PdfPageLabelStyle.UpperRoman, null, 2_000_000)]));
        Assert.Throws<ArgumentOutOfRangeException>(() => document.SetPageLabels([new(0, (PdfPageLabelStyle)9, null, 1)]));
        Assert.Throws<ArgumentException>(() => document.SetPageLabels([new(0, PdfPageLabelStyle.DecimalArabic, new string('p', PdfPageLabels.MaxPrefixLength + 1), 1)]));
        Assert.False(document.PageLabels.IsPresent);
        Assert.False(document.Catalog.ContainsKey("PageLabels"));
        Assert.Throws<ObjectDisposedException>(() =>
        {
            var disposed = AnnotationTestFile.CreateDocument(1);
            disposed.Dispose();
            disposed.SetPageLabels([first]);
        });
    }
}
