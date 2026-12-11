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

using DemaConsulting.FileScope;
using DemaConsulting.PdfKit.Tool.Commands;
using static DemaConsulting.PdfKit.Tool.Tests.Commands.CommandTestSupport;

namespace DemaConsulting.PdfKit.Tool.Tests.Commands;

/// <summary>
///     Unit tests for the <see cref="TextCommand"/> class.
/// </summary>
public class TextCommandTests
{
    /// <summary>
    ///     Test that every page is printed after its separator line, in reading order.
    /// </summary>
    [Fact]
    public void TextCommand_Run_AllPages_PrintsEachPageAfterSeparator()
    {
        // Arrange: a three-page document
        using var folder = ScratchDirectory.Create("pdfkit_test_");
        var path = folder.Write("three.pdf", CreateDocument(3));

        // Act: run the command
        var (output, exitCode) = Run(folder, TextCommand.Run, path);

        // Assert: each page has its separator followed by its text
        Assert.Equal(0, exitCode);
        var lines = output.Split('\n').Select(line => line.TrimEnd('\r')).ToList();
        Assert.Equal("--- Page 1 ---", lines[0]);
        Assert.Equal("Sample page 1", lines[1]);
        Assert.Contains("--- Page 2 ---", lines);
        Assert.Contains("Sample page 3", lines);
    }

    /// <summary>
    ///     Test that the page range limits the pages and keeps their numbers.
    /// </summary>
    [Fact]
    public void TextCommand_Run_PageRange_PrintsOnlyThosePages()
    {
        // Arrange: a four-page document
        using var folder = ScratchDirectory.Create("pdfkit_test_");
        var path = folder.Write("four.pdf", CreateDocument(4));

        // Act: ask for pages 2 and 4
        var (output, _) = Run(folder, TextCommand.Run, path, "--pages", "2,4");

        // Assert: only those pages, with their own numbers
        Assert.Contains("--- Page 2 ---", output, StringComparison.Ordinal);
        Assert.Contains("--- Page 4 ---", output, StringComparison.Ordinal);
        Assert.DoesNotContain("Page 1", output, StringComparison.Ordinal);
        Assert.DoesNotContain("Sample page 3", output, StringComparison.Ordinal);
    }

    /// <summary>
    ///     Test that the raw option prints the content-order text of the extractor.
    /// </summary>
    [Fact]
    public void TextCommand_Run_RawOption_PrintsContentOrderText()
    {
        // Arrange: a two-page document
        using var folder = ScratchDirectory.Create("pdfkit_test_");
        var path = folder.Write("two.pdf", CreateDocument(2));

        // Act: run the command with --raw
        var (output, exitCode) = Run(folder, TextCommand.Run, path, "--raw");

        // Assert: the separators and the text of both pages
        Assert.Equal(0, exitCode);
        Assert.Contains("--- Page 1 ---", output, StringComparison.Ordinal);
        Assert.Contains("Sample page 1", output, StringComparison.Ordinal);
        Assert.Contains("Sample page 2", output, StringComparison.Ordinal);
    }

    /// <summary>
    ///     Test that the text of a tagged document is read through its structure.
    /// </summary>
    [Fact]
    public void TextCommand_Run_TaggedDocument_PrintsStructureText()
    {
        // Arrange: a tagged document
        using var folder = ScratchDirectory.Create("pdfkit_test_");
        var path = folder.Write("tagged.pdf", CreateTaggedDocument());

        // Act: run the command
        var (output, _) = Run(folder, TextCommand.Run, path);

        // Assert: heading before paragraph
        var heading = output.IndexOf("Tagged heading", StringComparison.Ordinal);
        var paragraph = output.IndexOf("Tagged paragraph text", StringComparison.Ordinal);
        Assert.True(heading >= 0 && paragraph > heading, output);
    }

    /// <summary>
    ///     Test that headers, footers, and page numbers are omitted by default and kept in their reading position with
    ///     the include-decorations option.
    /// </summary>
    [Fact]
    public void TextCommand_Run_IncludeDecorations_KeepsDecorationsInPosition()
    {
        // Arrange: a four-page document with a header, a footer, and a page number on every page
        using var folder = ScratchDirectory.Create("pdfkit_test_");
        var path = folder.Write("decorated.pdf", CreateDecoratedDocument(4));

        // Act: run the command without and with the option, for all pages (detection needs the neighboring pages)
        var (plainAll, _) = Run(folder, TextCommand.Run, path);
        var (includedAll, exitCode) = Run(folder, TextCommand.Run, path, "--include-decorations");
        var plain = PageText(plainAll, 2);
        var included = PageText(includedAll, 2);

        // Assert: omitted by default; with the option the header comes first, then the body, then footer and number
        Assert.Equal(0, exitCode);
        Assert.Contains("Body line of page 2", plain, StringComparison.Ordinal);
        Assert.DoesNotContain("Quarterly Report", plain, StringComparison.Ordinal);
        Assert.DoesNotContain("Confidential draft", plain, StringComparison.Ordinal);
        Assert.DoesNotContain("Page 2", plain, StringComparison.Ordinal);
        var header = included.IndexOf("Quarterly Report", StringComparison.Ordinal);
        var body = included.IndexOf("Body line of page 2", StringComparison.Ordinal);
        var footer = included.IndexOf("Confidential draft", StringComparison.Ordinal);
        var number = included.IndexOf("Page 2", StringComparison.Ordinal);
        Assert.True(header >= 0 && header < body && body < footer && footer < number, included);
    }

    /// <summary>
    ///     Test that an invalid page range is an argument error.
    /// </summary>
    [Fact]
    public void TextCommand_Run_PageOutOfRange_ThrowsArgumentException()
    {
        // Arrange: a one-page document
        using var folder = ScratchDirectory.Create("pdfkit_test_");
        var path = folder.Write("one.pdf", CreateDocument(1));

        // Act / Assert: page 2 does not exist
        var exception = Assert.Throws<ArgumentException>(() => Run(folder, TextCommand.Run, path, "--pages", "2"));
        Assert.Contains("out of range", exception.Message, StringComparison.Ordinal);
    }

    /// <summary>
    ///     Returns the part of the output that belongs to one page.
    /// </summary>
    /// <param name="output">The output of the command.</param>
    /// <param name="page">The one-based page number.</param>
    /// <returns>The text between the separator line of the page and the next separator, without the separator.</returns>
    private static string PageText(string output, int page)
    {
        var start = output.IndexOf($"--- Page {page} ---", StringComparison.Ordinal) + $"--- Page {page} ---".Length;
        var end = output.IndexOf($"--- Page {page + 1} ---", start, StringComparison.Ordinal);
        return output[start..(end < 0 ? output.Length : end)];
    }
}
