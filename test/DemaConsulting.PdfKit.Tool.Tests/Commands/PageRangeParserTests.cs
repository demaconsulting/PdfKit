// Copyright (c) DEMA Consulting
// 
// Permission is hereby granted, free of charge, to any person obtaining a copy
// of this software and associated documentation files (the "Software"), to deal
// in the Software without restriction, including without limitation the rights
// to use, copy, modify, merge, publish, distribute, sublicense, and/or sell
// copies of the Software, and to permit persons to whom the Software is
// furnished to do so, subject to the following conditions:
// 
// The above copyright notice and this permission notice shall be included in all
// copies or substantial portions of the Software.
// 
// THE SOFTWARE IS PROVIDED "AS IS", WITHOUT WARRANTY OF ANY KIND, EXPRESS OR
// IMPLIED, INCLUDING BUT NOT LIMITED TO THE WARRANTIES OF MERCHANTABILITY,
// FITNESS FOR A PARTICULAR PURPOSE AND NONINFRINGEMENT. IN NO EVENT SHALL THE
// AUTHORS OR COPYRIGHT HOLDERS BE LIABLE FOR ANY CLAIM, DAMAGES OR OTHER
// LIABILITY, WHETHER IN AN ACTION OF CONTRACT, TORT OR OTHERWISE, ARISING FROM,
// OUT OF OR IN CONNECTION WITH THE SOFTWARE OR THE USE OR OTHER DEALINGS IN THE
// SOFTWARE.

using DemaConsulting.PdfKit.Tool.Commands;

namespace DemaConsulting.PdfKit.Tool.Tests.Commands;

/// <summary>
///     Unit tests for the <see cref="PageRangeParser"/> class.
/// </summary>
public class PageRangeParserTests
{
    /// <summary>
    ///     Test that single pages, ranges, and open ranges parse into zero-based indexes in the order given.
    /// </summary>
    [Fact]
    public void PageRangeParser_Parse_PagesRangesAndOpenRange_ReturnsZeroBasedIndexes()
    {
        // Arrange: a list with a single page, a range, and an open range, out of order
        const string spec = "5, 1-2,4-";

        // Act: parse it for a six-page document
        var result = PageRangeParser.Parse(spec, 6);

        // Assert: the pages keep the order given and the open range runs to the last page
        Assert.Equal([4, 0, 1, 3, 4, 5], result);
    }

    /// <summary>
    ///     Test that a page may be listed more than once.
    /// </summary>
    [Fact]
    public void PageRangeParser_Parse_RepeatedPage_KeepsDuplicates()
    {
        // Act: parse a list that names page 2 twice
        var result = PageRangeParser.Parse("2,2", 3);

        // Assert: both entries are kept
        Assert.Equal([1, 1], result);
    }

    /// <summary>
    ///     Test that malformed lists are rejected with a message that names the problem.
    /// </summary>
    [Theory]
    [InlineData("", "must not be empty")]
    [InlineData("  ", "must not be empty")]
    [InlineData("1,,2", "Invalid page range")]
    [InlineData("a", "Invalid page range")]
    [InlineData("-3", "Invalid page range")]
    [InlineData("1-2-3", "Invalid page range")]
    [InlineData("0", "numbered from 1")]
    [InlineData("3-1", "runs backwards")]
    [InlineData("4", "out of range")]
    [InlineData("2-9", "out of range")]
    [InlineData("4-", "out of range")]
    public void PageRangeParser_Parse_InvalidList_ThrowsArgumentException(string spec, string expected)
    {
        // Act: parse the list for a three-page document
        var exception = Assert.Throws<ArgumentException>(() => PageRangeParser.Parse(spec, 3));

        // Assert: the message says what is wrong
        Assert.Contains(expected, exception.Message, StringComparison.Ordinal);
    }

    /// <summary>
    ///     Test that a null list is rejected.
    /// </summary>
    [Fact]
    public void PageRangeParser_Parse_NullList_ThrowsArgumentNullException()
    {
        // Act / Assert: a null list is a programming error
        Assert.Throws<ArgumentNullException>(() => PageRangeParser.Parse(null!, 3));
    }

    /// <summary>
    ///     Test that rotation lists parse into page indexes with their angles.
    /// </summary>
    [Fact]
    public void PageRangeParser_ParseRotations_AnglesAndRanges_ReturnsEntries()
    {
        // Act: parse a list with two entries
        var result = PageRangeParser.ParseRotations("90:2-3,180:5", 5);

        // Assert: one entry per page, each with its angle
        Assert.Equal([(1, 90), (2, 90), (4, 180)], result);
    }

    /// <summary>
    ///     Test that malformed rotation lists are rejected.
    /// </summary>
    [Theory]
    [InlineData("", "must not be empty")]
    [InlineData("2-3", "Invalid rotation")]
    [InlineData("x:2", "Invalid rotation")]
    [InlineData("45:2", "Invalid rotation angle")]
    [InlineData("90:9", "out of range")]
    public void PageRangeParser_ParseRotations_InvalidList_ThrowsArgumentException(string spec, string expected)
    {
        // Act: parse the list for a five-page document
        var exception = Assert.Throws<ArgumentException>(() => PageRangeParser.ParseRotations(spec, 5));

        // Assert: the message says what is wrong
        Assert.Contains(expected, exception.Message, StringComparison.Ordinal);
    }

    /// <summary>
    ///     Test that formatting collapses consecutive pages, sorts, and removes duplicates.
    /// </summary>
    [Fact]
    public void PageRangeParser_Format_ConsecutivePages_CollapsesRuns()
    {
        // Act: format zero-based indexes that are out of order and repeat
        var result = PageRangeParser.Format([4, 0, 1, 2, 2, 6]);

        // Assert: runs collapse and pages are one-based
        Assert.Equal("1-3,5,7", result);
    }

    /// <summary>
    ///     Test that formatting no pages gives an empty text.
    /// </summary>
    [Fact]
    public void PageRangeParser_Format_NoPages_ReturnsEmpty()
    {
        // Act / Assert: no pages, no text
        Assert.Equal(string.Empty, PageRangeParser.Format([]));
    }

    /// <summary>
    ///     Test that the range-character check accepts only digits, commas, and hyphens.
    /// </summary>
    [Theory]
    [InlineData("1-3,5", true)]
    [InlineData("7", true)]
    [InlineData("", false)]
    [InlineData("\\a.pdf", false)]
    [InlineData("1 2", false)]
    public void PageRangeParser_LooksLikeRange_Text_ReportsCharacterSet(string text, bool expected)
    {
        // Act / Assert: only range characters qualify
        Assert.Equal(expected, PageRangeParser.LooksLikeRange(text));
    }
}
