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
///     Unit tests for the <see cref="PagesCommand"/> class.
/// </summary>
public class PagesCommandTests
{
    /// <summary>
    ///     Test that selecting pages keeps them in the order given, repeats included, and keeps the document information.
    /// </summary>
    [Fact]
    public void PagesCommand_Run_Select_KeepsListedPagesInOrder()
    {
        // Arrange: a four-page document with a title
        using var folder = ScratchDirectory.Create("pdfkit_test_");
        var path = folder.Write("four.pdf", CreateDocument(4, "Four pages"));
        var output = folder.PathOf("selected.pdf");

        // Act: select page 3, then 1-2, then 3 again
        var (text, exitCode) = Run(folder, PagesCommand.Run, path, "-o", output, "--select", "3,1-2,3");

        // Assert: four pages in that order, with the title of the input
        Assert.Equal(0, exitCode);
        Assert.Contains("4 pages", text, StringComparison.Ordinal);
        Assert.Equal(["Sample page 3", "Sample page 1", "Sample page 2", "Sample page 3"], PageTexts(output).Take(4));
        using var document = PdfDocument.Open(output);
        Assert.Equal(4, document.PageCount);
        Assert.Equal("Four pages", document.Info.Title);
    }

    /// <summary>
    ///     Test that a selection keeps the bookmarks and form fields of the selected pages, a deletion removes those of
    ///     the deleted pages, and the switches leave features out of a selection.
    /// </summary>
    [Fact]
    public void PagesCommand_Run_BookmarksAndFields_FollowThePages()
    {
        // Arrange: a three-page file with a bookmark and a field per page
        using var folder = ScratchDirectory.Create("pdfkit_test_");
        var path = folder.Write("three.pdf", CreateFeatureDocument(3));
        var selected = folder.PathOf("selected.pdf");
        var deleted = folder.PathOf("deleted.pdf");
        var plain = folder.PathOf("plain.pdf");

        // Act
        Run(folder, PagesCommand.Run, path, "-o", selected, "--select", "3,1");
        Run(folder, PagesCommand.Run, path, "-o", deleted, "--delete", "2");
        Run(folder, PagesCommand.Run, path, "-o", plain, "--select", "1", "--no-outlines", "--no-forms");

        // Assert
        AssertFeatures(selected, ["Chapter 1", "Chapter 3"], ["Field 3", "Field 1"]);
        Assert.Equal(["Sample page 3", "Sample page 1"], PageTexts(selected).Take(2));
        AssertFeatures(deleted, ["Chapter 1", "Chapter 3"], ["Field 1", "Field 3"]);
        AssertFeatures(plain, [], []);
    }

    /// <summary>
    ///     Test that the merge-only <c>--no-info</c> flag is not accepted by the pages command.
    /// </summary>
    [Fact]
    public void PagesCommand_Run_NoInfoFlag_ThrowsArgumentException()
    {
        // Arrange: a file
        using var folder = ScratchDirectory.Create("pdfkit_test_");
        var path = folder.Write("two.pdf", CreateDocument(2));
        var output = folder.PathOf("out.pdf");

        // Act: select a page with the merge-only flag
        var exception = Assert.Throws<ArgumentException>(
            () => Run(folder, PagesCommand.Run, path, "-o", output, "--select", "1", "--no-info"));

        // Assert: the option is unsupported and nothing is written
        Assert.Contains("Unsupported option '--no-info'", exception.Message, StringComparison.Ordinal);
        Assert.False(File.Exists(output));
    }

    /// <summary>
    ///     Test that a selection keeps the tag structure of the selected page only, and <c>--no-structure</c> leaves it out.
    /// </summary>
    [Fact]
    public void PagesCommand_Run_Structure_FollowsSelectionUnlessSwitchedOff()
    {
        // Arrange: a tagged one-page file
        using var folder = ScratchDirectory.Create("pdfkit_test_");
        var path = folder.Write("tagged.pdf", CreateTaggedDocument());
        var kept = folder.PathOf("kept.pdf");
        var plain = folder.PathOf("plain.pdf");

        // Act
        Run(folder, PagesCommand.Run, path, "-o", kept, "--select", "1");
        Run(folder, PagesCommand.Run, path, "-o", plain, "--select", "1", "--no-structure");

        // Assert
        Assert.Equal(["Tagged heading", "Tagged paragraph text"], ReadTaggedText(kept));
        Assert.Empty(ReadTaggedText(plain));
    }

    /// <summary>
    ///     Test that deleting pages removes exactly those pages.
    /// </summary>
    [Fact]
    public void PagesCommand_Run_Delete_RemovesListedPages()
    {
        // Arrange: a five-page document
        using var folder = ScratchDirectory.Create("pdfkit_test_");
        var path = folder.Write("five.pdf", CreateDocument(5));
        var output = folder.PathOf("deleted.pdf");

        // Act: delete pages 2 and 4-5
        Run(folder, PagesCommand.Run, path, "--output", output, "--delete", "2,4-5");

        // Assert: pages 1 and 3 remain
        Assert.Equal(["Sample page 1", "Sample page 3"], PageTexts(output));
    }

    /// <summary>
    ///     Test that deleting every page is refused.
    /// </summary>
    [Fact]
    public void PagesCommand_Run_DeleteEveryPage_ThrowsArgumentException()
    {
        // Arrange: a two-page document
        using var folder = ScratchDirectory.Create("pdfkit_test_");
        var path = folder.Write("two.pdf", CreateDocument(2));

        // Act / Assert: no page would remain
        var exception = Assert.Throws<ArgumentException>(() =>
            Run(folder, PagesCommand.Run, path, "-o", folder.PathOf("o.pdf"), "--delete", "1-"));
        Assert.Contains("at least one page must remain", exception.Message, StringComparison.Ordinal);
    }

    /// <summary>
    ///     Test that rotating adds the angle to the rotation the pages have.
    /// </summary>
    [Fact]
    public void PagesCommand_Run_Rotate_AddsAngleToPages()
    {
        // Arrange: a three-page document whose page 3 is already rotated by 90 degrees
        using var folder = ScratchDirectory.Create("pdfkit_test_");
        using (var document = PdfDocument.Open(CreateDocument(3)))
        {
            document.Pages[2].Rotation = 90;
            File.WriteAllBytes(folder.PathOf("in.pdf"), document.ToArray());
        }

        var output = folder.PathOf("rotated.pdf");

        // Act: rotate pages 1-2 by 90 and page 3 by 180
        Run(folder, PagesCommand.Run, folder.PathOf("in.pdf"), "-o", output, "--rotate", "90:1-2,180:3");

        // Assert: 90, 90, and 90 + 180 = 270
        using var rotated = PdfDocument.Open(output);
        Assert.Equal([90, 90, 270], rotated.Pages.Select(page => page.Rotation));
    }

    /// <summary>
    ///     Test that exactly one operation is required.
    /// </summary>
    [Fact]
    public void PagesCommand_Run_NoOperationOrTwo_ThrowsArgumentException()
    {
        // Arrange: an input file
        using var folder = ScratchDirectory.Create("pdfkit_test_");
        var path = folder.Write("a.pdf", CreateDocument(2));
        var output = folder.PathOf("o.pdf");

        // Act / Assert: none, then two operations
        Assert.Contains("exactly one", Assert.Throws<ArgumentException>(() => Run(folder, PagesCommand.Run, path, "-o", output)).Message, StringComparison.Ordinal);
        Assert.Contains("exactly one", Assert.Throws<ArgumentException>(() =>
            Run(folder, PagesCommand.Run, path, "-o", output, "--select", "1", "--delete", "2")).Message, StringComparison.Ordinal);
    }

    /// <summary>
    ///     Test that the input file is never overwritten.
    /// </summary>
    [Fact]
    public void PagesCommand_Run_OutputIsInput_ThrowsArgumentException()
    {
        // Arrange: an input file
        using var folder = ScratchDirectory.Create("pdfkit_test_");
        var path = folder.Write("a.pdf", CreateDocument(2));
        var original = File.ReadAllBytes(path);

        // Act / Assert: refused, and the input is unchanged
        Assert.Throws<ArgumentException>(() => Run(folder, PagesCommand.Run, path, "-o", path, "--delete", "1"));
        Assert.Equal(original, File.ReadAllBytes(path));
    }

    /// <summary>
    ///     Test that an invalid range is rejected before anything is written.
    /// </summary>
    [Fact]
    public void PagesCommand_Run_InvalidRange_ThrowsArgumentExceptionAndWritesNothing()
    {
        // Arrange: a two-page document
        using var folder = ScratchDirectory.Create("pdfkit_test_");
        var path = folder.Write("a.pdf", CreateDocument(2));
        var output = folder.PathOf("o.pdf");

        // Act / Assert: page 9 does not exist, and no output file appears
        Assert.Throws<ArgumentException>(() => Run(folder, PagesCommand.Run, path, "-o", output, "--select", "9"));
        Assert.False(File.Exists(output));
    }
}
