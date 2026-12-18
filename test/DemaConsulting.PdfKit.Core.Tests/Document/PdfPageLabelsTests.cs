using DemaConsulting.PdfKit.Core.Tests.TestSupport;

namespace DemaConsulting.PdfKit.Core.Tests.Document;

/// <summary>
///     Unit tests for the PdfPageLabels unit: <see cref="PdfPageLabels"/>, <see cref="PdfPageLabelRange"/>, and
///     <see cref="PdfPageLabelStyle"/>, through <see cref="PdfDocument.PageLabels"/>,
///     <see cref="PdfDocument.GetPageLabel(int)"/>, and <see cref="PdfDocument.TryGetPageIndex(string, out int)"/>.
/// </summary>
/// <remarks>
///     Each test writes a whole PDF file in PDF syntax with <see cref="PageLabelTestFile"/>, so every entry that
///     affects a label is visible in the test, and reads it through the document.
/// </remarks>
public class PdfPageLabelsTests
{
    /// <summary>
    ///     Proves that ranges number their pages from their start page: lowercase Roman front matter, decimal body, and an
    ///     appendix with a prefix and a first number, and that the stored ranges are exposed in order.
    /// </summary>
    [Fact]
    public void PdfPageLabels_Ranges_RomanDecimalAndPrefixed_PagesLabeledFromRangeStart()
    {
        // Arrange: ten pages in three ranges
        using var document = PageLabelTestFile.Open(
            10,
            PageLabelTestFile.Labels("0 << /S /r >> 3 << /S /D >> 7 << /S /D /P (A-) /St 5 >>"));

        // Act: read the labels
        var labels = document.PageLabels;
        var result = Enumerable.Range(0, 10).Select(document.GetPageLabel).ToArray();

        // Assert: each page's label
        Assert.Equal(["i", "ii", "iii", "1", "2", "3", "4", "A-5", "A-6", "A-7"], result);

        // Assert: the ranges in order, with the stored values
        Assert.Equal(3, labels.Count);
        Assert.Equal(new PdfPageLabelRange(0, PdfPageLabelStyle.LowerRoman, null, 1), labels[0]);
        Assert.Equal(new PdfPageLabelRange(7, PdfPageLabelStyle.DecimalArabic, "A-", 5), labels[2]);
        Assert.Equal([0, 3, 7], labels.Select(range => range.StartPageIndex).ToArray());
        Assert.Empty(labels.Issues);
        Assert.False(labels.IsTruncated);
    }

    /// <summary>
    ///     Proves that every style writes its numbers correctly, including the subtractive Roman notation, the
    ///     repeated Roman M from 4000, and the letters that repeat after Z.
    /// </summary>
    /// <param name="style">The <c>/S</c> name.</param>
    /// <param name="first">The <c>/St</c> number of the first page.</param>
    /// <param name="expected">The label of the first page.</param>
    [Theory]
    [InlineData("D", 12, "12")]
    [InlineData("R", 4, "IV")]
    [InlineData("R", 9, "IX")]
    [InlineData("R", 49, "XLIX")]
    [InlineData("R", 1994, "MCMXCIV")]
    [InlineData("R", 3999, "MMMCMXCIX")]
    [InlineData("R", 4000, "MMMM")]
    [InlineData("r", 14, "xiv")]
    [InlineData("A", 1, "A")]
    [InlineData("A", 26, "Z")]
    [InlineData("A", 27, "AA")]
    [InlineData("A", 52, "ZZ")]
    [InlineData("A", 53, "AAA")]
    [InlineData("a", 28, "bb")]
    public void PdfPageLabels_GetLabel_Styles_NumbersWrittenInStyle(string style, int first, string expected)
    {
        // Arrange: one page whose range has the style and first number
        using var document = PageLabelTestFile.Open(1, PageLabelTestFile.Labels($"0 << /S /{style} /St {first} >>"));

        // Act: get the label
        var label = document.GetPageLabel(0);

        // Assert: the number in the style
        Assert.Equal(expected, label);
    }

    /// <summary>
    ///     Proves that a range without a style labels each of its pages with its prefix alone, so that labels repeat,
    ///     and that a prefix written as UTF-16 text is decoded.
    /// </summary>
    [Fact]
    public void PdfPageLabels_GetLabel_PrefixOnlyRange_LabelsRepeat()
    {
        // Arrange: pages 1 and 2 labeled "Cover", then decimal pages with a UTF-16 prefix
        using var document = PageLabelTestFile.Open(
            4,
            PageLabelTestFile.Labels($"0 << /P (Cover) >> 2 << /S /D /P {EmbeddedFileTestFile.Utf16("\u00C4-")} >>"));

        // Act: get the labels and look the repeated one up
        var labels = Enumerable.Range(0, 4).Select(document.GetPageLabel).ToArray();
        var found = document.TryGetPageIndex("Cover", out var index);

        // Assert: the repeated prefix, the decoded prefix, and the first page found
        Assert.Equal(["Cover", "Cover", "\u00C4-1", "\u00C4-2"], labels);
        Assert.True(found);
        Assert.Equal(0, index);
    }

    /// <summary>
    ///     Proves that the reverse lookup finds the first page with a label, uses ordinal comparison, and misses labels that
    ///     no page has, and that it follows a change of the page count.
    /// </summary>
    [Fact]
    public void PdfPageLabels_TryGetPageIndex_Labels_FoundOrdinalAndFollowsPageCount()
    {
        // Arrange: Roman then decimal labels, with a body that repeats the label "1" in a second range
        using var document = PageLabelTestFile.Open(
            5,
            PageLabelTestFile.Labels("0 << /S /r >> 2 << /S /D >> 4 << /S /D /St 1 >>"));

        // Act: look labels up
        var roman = document.TryGetPageIndex("ii", out var romanIndex);
        var repeated = document.TryGetPageIndex("1", out var repeatedIndex);
        var wrongCase = document.TryGetPageIndex("II", out var wrongCaseIndex);
        var missing = document.TryGetPageIndex("9", out var missingIndex);
        var beforeAdd = document.TryGetPageIndex("3", out var beforeIndex);
        document.AddPage(new PdfRectangle(0, 0, 100, 100));
        var afterAdd = document.TryGetPageIndex("2", out var afterIndex);

        // Assert: first match, ordinal comparison, misses report -1, and the added page is found
        Assert.True(roman);
        Assert.Equal(1, romanIndex);
        Assert.True(repeated);
        Assert.Equal(2, repeatedIndex);
        Assert.False(wrongCase);
        Assert.Equal(-1, wrongCaseIndex);
        Assert.False(missing);
        Assert.Equal(-1, missingIndex);
        Assert.False(beforeAdd);
        Assert.Equal(-1, beforeIndex);
        Assert.True(afterAdd);
        Assert.Equal(3, afterIndex);
        Assert.Throws<ArgumentNullException>(() => document.TryGetPageIndex(null!, out _));
        Assert.Throws<ArgumentNullException>(() => document.PageLabels.TryGetPageIndex(null!, out _));
    }

    /// <summary>
    ///     Proves that a document without page labels has none, labels its pages with their decimal page numbers, and
    ///     finds a page only by a canonical page number.
    /// </summary>
    [Fact]
    public void PdfPageLabels_Default_NoLabels_DecimalPageNumbers()
    {
        // Arrange: a document without a number tree, and one whose /PageLabels is not a dictionary
        using var document = PageLabelTestFile.Open(3, string.Empty);
        using var damaged = PageLabelTestFile.Open(2, "/PageLabels 5");

        // Act: get labels and look numbers up
        var labels = Enumerable.Range(0, 3).Select(document.GetPageLabel).ToArray();
        var found = document.TryGetPageIndex("3", out var index);

        // Assert: page labels that are not present (never null), decimal labels, and only canonical numbers within the
        // page count are found
        Assert.False(document.PageLabels.IsPresent);
        Assert.False(damaged.PageLabels.IsPresent);
        Assert.Empty(document.PageLabels);
        Assert.Equal("2", document.PageLabels.GetLabel(1));
        Assert.Empty(document.PageLabels.Issues);
        Assert.Equal(["1", "2", "3"], labels);
        Assert.True(found);
        Assert.Equal(2, index);
        Assert.False(document.TryGetPageIndex("03", out var padded));
        Assert.Equal(-1, padded);
        Assert.False(document.TryGetPageIndex("0", out _));
        Assert.False(document.TryGetPageIndex("4", out _));
        Assert.False(document.TryGetPageIndex("-1", out _));
        Assert.False(document.TryGetPageIndex("x", out _));
        Assert.Equal("2", damaged.GetPageLabel(1));
    }

    /// <summary>
    ///     Proves that a page before the first range has its decimal page number as the label, with one issue.
    /// </summary>
    [Fact]
    public void PdfPageLabels_GetLabel_FirstRangeNotAtZero_EarlierPagesDecimalWithIssue()
    {
        // Arrange: a single range that starts at page index 2
        using var document = PageLabelTestFile.Open(4, PageLabelTestFile.Labels("2 << /S /r >>"));

        // Act: get the labels
        var labels = Enumerable.Range(0, 4).Select(document.GetPageLabel).ToArray();

        // Assert: pages 1 and 2 are labeled by number and the range starts at page 3, with one defect
        Assert.Equal(["1", "2", "i", "ii"], labels);
        var issue = Assert.Single(document.PageLabels.Issues);
        Assert.Equal((PdfIssueKind.MetadataDefect, PdfIssueSeverity.Warning), (issue.Kind, issue.Severity));
        Assert.Contains("not page 1", issue.Message, StringComparison.Ordinal);
    }

    /// <summary>
    ///     Proves that the ranges are applied in order of start page whatever the order of the tree, that kids are
    ///     followed, and that a cycle in the tree ends.
    /// </summary>
    [Fact]
    public void PdfPageLabels_Ranges_KidsOutOfOrderAndCycle_SortedAndTerminates()
    {
        // Arrange: a root whose second leaf has the first range, and a kid that refers back to the root
        using var document = PageLabelTestFile.Open(
            4,
            "/PageLabels 10 0 R",
            "<< /Kids [11 0 R 12 0 R 10 0 R] >>",
            "<< /Nums [2 << /S /D /P (B) >>] >>",
            "<< /Nums [0 << /S /D /P (A) >>] >>");

        // Act: read the labels
        var labels = document.PageLabels;

        // Assert: sorted by start page, labels as ranged, and a clean read
        Assert.Equal([0, 2], labels.Select(range => range.StartPageIndex).ToArray());
        Assert.Equal(["A1", "A2", "B1", "B2"], Enumerable.Range(0, 4).Select(document.GetPageLabel).ToArray());
        Assert.Empty(labels.Issues);
    }

    /// <summary>
    ///     Proves that a number tree nested deeper than the fixed depth limit of the reader is reported as that depth
    ///     limit (its own limit name and value), not as the 1,048,576 entry limit.
    /// </summary>
    [Fact]
    public void PdfPageLabels_Ranges_TreeDeeperThanLimit_ReportsDepthLimitNotEntryLimit()
    {
        // Arrange: a chain of single-kid nodes (objects 10 up), the leaf with the range 33 levels below the root
        var levels = NumberTreeReader.MaxDepth + 1;
        var objects = Enumerable.Range(0, levels).Select(level => $"<< /Kids [{11 + level} 0 R] >>")
            .Append("<< /Nums [0 << /S /r >>] >>")
            .ToArray();
        using var document = PageLabelTestFile.Open(1, "/PageLabels 10 0 R", objects);

        // Act: read the labels
        var labels = document.PageLabels;

        // Assert: one depth limit issue, no entry limit issue, the cut reported as truncation, and the deep range unread
        var issue = Assert.Single(labels.Issues);
        Assert.Equal((PdfIssueKind.LimitReached, "PageLabelTreeDepth", (long?)NumberTreeReader.MaxDepth), (issue.Kind, issue.LimitName, issue.LimitValue));
        Assert.Contains("32 levels", issue.Message, StringComparison.Ordinal);
        Assert.DoesNotContain("1048576", issue.Message, StringComparison.Ordinal);
        Assert.True(labels.IsTruncated);
        Assert.Empty(labels);
    }

    /// <summary>
    ///     Proves that damaged entries are skipped or read as absent with one issue each: a negative key, a range that is
    ///     not a dictionary, an unknown style, a first number that is not a positive integer, and a prefix that is not a
    ///     string.
    /// </summary>
    [Fact]
    public void PdfPageLabels_Issues_DamagedEntries_SkippedOrAbsentAndReported()
    {
        // Arrange: a negative key, a number as a range, and four ranges with one damaged entry each
        using var document = PageLabelTestFile.Open(
            5,
            PageLabelTestFile.Labels("-1 << /S /D >> 0 7 1 << /S /X >> 2 << /S /D /St 0 >> 3 << /S /D /P 5 >> 4 << /S /D /St (x) >>"));

        // Act: read the labels
        var labels = document.PageLabels;
        var messages = labels.Issues.Select(issue => issue.Message).ToArray();

        // Assert: the negative key and the number are skipped; the others are read with defaults
        Assert.Equal([1, 2, 3, 4], labels.Select(range => range.StartPageIndex).ToArray());
        Assert.Equal([PdfPageLabelStyle.None, PdfPageLabelStyle.DecimalArabic, PdfPageLabelStyle.DecimalArabic, PdfPageLabelStyle.DecimalArabic], labels.Select(range => range.Style).ToArray());
        Assert.Equal(["1", "", "1", "1", "1"], Enumerable.Range(0, 5).Select(document.GetPageLabel).ToArray());

        // Assert: one issue for each damaged entry
        Assert.All(labels.Issues, issue => Assert.Equal(PdfIssueKind.MetadataDefect, issue.Kind));
        Assert.Contains(messages, message => message.Contains("index -1", StringComparison.Ordinal));
        Assert.Contains(messages, message => message.Contains("index 0 is not a dictionary", StringComparison.Ordinal));
        Assert.Contains(messages, message => message.Contains("style (/S)", StringComparison.Ordinal));
        Assert.Contains(messages, message => message.Contains("first number (/St)", StringComparison.Ordinal));
        Assert.Contains(messages, message => message.Contains("prefix (/P)", StringComparison.Ordinal));
    }

    /// <summary>
    ///     Proves that a number too large for a Roman or letter style is written in decimal digits, with an issue, so
    ///     that a hostile first number cannot make a label millions of characters long.
    /// </summary>
    [Fact]
    public void PdfPageLabels_GetLabel_HugeFirstNumber_DecimalDigitsWithIssue()
    {
        // Arrange: Roman and letter ranges that start at the largest first number
        using var document = PageLabelTestFile.Open(
            2,
            PageLabelTestFile.Labels("0 << /S /R /St 2147483647 >> 1 << /S /a /St 2147483647 >>"));

        // Act: get the labels
        var roman = document.GetPageLabel(0);
        var letters = document.GetPageLabel(1);

        // Assert: decimal digits, and a defect for each range
        Assert.Equal("2147483647", roman);
        Assert.Equal("2147483647", letters);
        Assert.Equal(2, document.PageLabels.Issues.Count);
        Assert.All(document.PageLabels.Issues, issue => Assert.Contains("too large", issue.Message, StringComparison.Ordinal));
    }

    /// <summary>
    ///     Proves that a prefix longer than the limit is cut with an issue.
    /// </summary>
    [Fact]
    public void PdfPageLabels_Bounds_LongPrefix_CutWithIssue()
    {
        // Arrange: a prefix of 2,000 characters
        using var document = PageLabelTestFile.Open(1, PageLabelTestFile.Labels($"0 << /S /D /P ({new string('p', 2000)}) >>"));

        // Act: read the range
        var range = document.PageLabels[0];

        // Assert: cut at the limit, and reported
        Assert.Equal(PdfPageLabels.MaxPrefixLength, range.Prefix!.Length);
        Assert.Single(document.PageLabels.Issues);
    }

    /// <summary>
    ///     Proves that more ranges than the limit are cut with a limit issue and the truncated flag, keeping the ranges
    ///     with the lowest start pages.
    /// </summary>
    [Fact]
    public void PdfPageLabels_Bounds_TooManyRanges_TruncatedWithLimitIssue()
    {
        // Arrange: one more range than the limit
        var pairs = string.Join(' ', Enumerable.Range(0, PdfPageLabels.MaxRanges + 1).Select(index => $"{index} << /S /D >>"));
        using var document = PageLabelTestFile.Open(1, PageLabelTestFile.Labels(pairs));

        // Act: read the labels
        var labels = document.PageLabels;

        // Assert: the limit is reported and the lowest ranges are kept
        Assert.Equal(PdfPageLabels.MaxRanges, labels.Count);
        Assert.True(labels.IsTruncated);
        var issue = Assert.Single(labels.Issues);
        Assert.Equal((PdfIssueKind.LimitReached, "PageLabelRanges"), (issue.Kind, issue.LimitName));
        Assert.Equal(PdfPageLabels.MaxRanges - 1, labels[^1].StartPageIndex);
    }

    /// <summary>
    ///     Proves that an index outside the pages is refused, that the snapshot is cached, and that a disposed document
    ///     throws.
    /// </summary>
    [Fact]
    public void PdfPageLabels_GetLabel_OutOfRangeCachedAndDisposed_ThrowsAndCaches()
    {
        // Arrange: two labeled pages and a document to dispose
        using var document = PageLabelTestFile.Open(2, PageLabelTestFile.Labels("0 << /S /D >>"));
        var labels = document.PageLabels;

        // Act and assert: bad indexes throw, the snapshot is the same instance, and disposal throws
        Assert.Throws<ArgumentOutOfRangeException>(() => document.GetPageLabel(-1));
        Assert.Throws<ArgumentOutOfRangeException>(() => document.GetPageLabel(2));
        Assert.Throws<ArgumentOutOfRangeException>(() => labels.GetLabel(2));
        Assert.Same(labels, document.PageLabels);
        document.Dispose();
        Assert.Throws<ObjectDisposedException>(() => document.PageLabels);
        Assert.Throws<ObjectDisposedException>(() => document.GetPageLabel(0));
        Assert.Throws<ObjectDisposedException>(() => document.TryGetPageIndex("1", out _));

        // Assert: a document without labels refuses a bad index too
        using var plain = PageLabelTestFile.Open(1, string.Empty);
        Assert.Throws<ArgumentOutOfRangeException>(() => plain.GetPageLabel(1));
    }
}
