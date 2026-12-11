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
///     Unit tests for the <see cref="MergeCommand"/> class.
/// </summary>
public class MergeCommandTests
{
    /// <summary>
    ///     Test that two files are merged in the order given.
    /// </summary>
    [Fact]
    public void MergeCommand_Run_TwoFiles_ConcatenatesPages()
    {
        // Arrange: a two-page file and a one-page file
        using var folder = ScratchDirectory.Create("pdfkit_test_");
        var a = folder.Write("a.pdf", CreateDocument(2));
        var b = folder.Write("b.pdf", CreateDocument(1));
        var output = folder.PathOf("merged.pdf");

        // Act: merge b first, then a
        var (text, exitCode) = Run(folder, MergeCommand.Run, "-o", output, b, a);

        // Assert: three pages, b's page first
        Assert.Equal(0, exitCode);
        Assert.Contains("3 pages from 2 files", text, StringComparison.Ordinal);
        Assert.Equal(["Sample page 1", "Sample page 1", "Sample page 2"], PageTexts(output));
    }

    /// <summary>
    ///     Test that bookmarks and form fields come with the pages, a field name used twice gets a suffix, and the flags
    ///     leave the features out.
    /// </summary>
    [Fact]
    public void MergeCommand_Run_BookmarksAndFields_FollowPagesUnlessSwitchedOff()
    {
        // Arrange: a two-page and a one-page file, each with bookmarks and fields
        using var folder = ScratchDirectory.Create("pdfkit_test_");
        var a = folder.Write("a.pdf", CreateFeatureDocument(2));
        var b = folder.Write("b.pdf", CreateFeatureDocument(1));
        var all = folder.PathOf("all.pdf");
        var plain = folder.PathOf("plain.pdf");

        // Act: merge by default, then without bookmarks and fields
        Run(folder, MergeCommand.Run, "-o", all, a, b);
        Run(folder, MergeCommand.Run, "-o", plain, a, b, "--no-outlines", "--no-forms");

        // Assert: three bookmarks, three fields with the repeated name renamed; nothing without the switches
        AssertFeatures(all, ["Chapter 1", "Chapter 2", "Chapter 1"], ["Field 1", "Field 2", "Field 1_2"]);
        AssertFeatures(plain, [], []);
    }

    /// <summary>
    ///     Test that the document information of the first input is kept unless <c>--no-info</c> is given.
    /// </summary>
    [Fact]
    public void MergeCommand_Run_DocumentInfo_FromFirstInputUnlessSwitchedOff()
    {
        // Arrange: a titled and an untitled file
        using var folder = ScratchDirectory.Create("pdfkit_test_");
        var titled = folder.Write("titled.pdf", CreateDocument(1, "First title"));
        var other = folder.Write("other.pdf", CreateDocument(1, "Second title"));
        var kept = folder.PathOf("kept.pdf");
        var dropped = folder.PathOf("dropped.pdf");

        // Act
        Run(folder, MergeCommand.Run, "-o", kept, titled, other);
        Run(folder, MergeCommand.Run, "-o", dropped, titled, other, "--no-info");

        // Assert
        using var keptDocument = PdfDocument.Open(kept);
        using var droppedDocument = PdfDocument.Open(dropped);
        Assert.Equal("First title", keptDocument.Info.Title);
        Assert.Null(droppedDocument.Info.Title);
    }

    /// <summary>
    ///     Test that the tag structure of the inputs is kept unless <c>--no-structure</c> is given.
    /// </summary>
    [Fact]
    public void MergeCommand_Run_Structure_KeptUnlessSwitchedOff()
    {
        // Arrange: a tagged file named twice
        using var folder = ScratchDirectory.Create("pdfkit_test_");
        var tagged = folder.Write("tagged.pdf", CreateTaggedDocument());
        var kept = folder.PathOf("kept.pdf");
        var plain = folder.PathOf("plain.pdf");

        // Act: merge by default, then without the structure
        Run(folder, MergeCommand.Run, "-o", kept, tagged, tagged);
        Run(folder, MergeCommand.Run, "-o", plain, tagged, tagged, "--no-structure");

        // Assert: both copies of the headings and paragraphs are in the tree; there is no tree without the switch
        Assert.Equal(
            ["Tagged heading", "Tagged paragraph text", "Tagged heading", "Tagged paragraph text"],
            ReadTaggedText(kept));
        Assert.Empty(ReadTaggedText(plain));
    }

    /// <summary>
    ///     Test that a page range after a colon selects pages of one input.
    /// </summary>
    [Fact]
    public void MergeCommand_Run_InputWithRange_TakesOnlyThosePages()
    {
        // Arrange: a four-page file and a one-page file
        using var folder = ScratchDirectory.Create("pdfkit_test_");
        var a = folder.Write("a.pdf", CreateDocument(4));
        var b = folder.Write("b.pdf", CreateDocument(1));
        var output = folder.PathOf("merged.pdf");

        // Act: take pages 2-3 and 4 of a, then all of b
        Run(folder, MergeCommand.Run, "--output", output, $"{a}:2-3,4", b);

        // Assert: pages 2, 3, 4 of a, then b's page
        Assert.Equal(["Sample page 2", "Sample page 3", "Sample page 4", "Sample page 1"], PageTexts(output));
    }

    /// <summary>
    ///     Test that a path with a drive-style colon is not split into a range.
    /// </summary>
    [Theory]
    [InlineData("C:\\files\\a.pdf", "C:\\files\\a.pdf", null)]
    [InlineData("a.pdf:1-3", "a.pdf", "1-3")]
    [InlineData("a.pdf:2", "a.pdf", "2")]
    [InlineData("a.pdf", "a.pdf", null)]
    [InlineData("a.pdf:x", "a.pdf:x", null)]
    public void MergeCommand_SplitRanges_Argument_SplitsOnlyRanges(string argument, string path, string? ranges)
    {
        // Arrange: a scope over a folder; the path is rooted or does not exist, so only the shape of the argument counts
        using var workspace = ScratchDirectory.Create("pdfkit_test_");

        // Act: split the argument
        var result = MergeCommand.SplitRanges(workspace.Scope, argument);

        // Assert: only a trailing range list is split off
        Assert.Equal((path, ranges), result);
    }

    /// <summary>
    ///     Test that an existing file whose name ends in a colon and digits is used as a path.
    /// </summary>
    [Fact]
    public void MergeCommand_SplitRanges_ExistingFile_IsNotSplit()
    {
        // Arrange: a file whose name ends in a colon and digits; a colon is not valid in a Windows file name, so on
        // Windows the file has a plain name and the test only shows that an existing file is never split
        var name = OperatingSystem.IsWindows() ? "a.pdf" : "a.pdf:2";
        using var workspace = ScratchDirectory.Create("pdfkit_test_");
        workspace.Scope.WriteFile(name, CreateDocument(1));

        // PathOf applies FileScope's portable naming rules, which refuse the colon that Unix allows, so the path of this
        // deliberately non-portable name is joined with the native rules
        var path = Path.Join(workspace.Path, name);

        // Act / Assert: the whole argument is the path while the file exists
        Assert.Equal((path, null), MergeCommand.SplitRanges(workspace.Scope, path));
    }

    /// <summary>
    ///     Test that a folder is never taken for an input file, so a range is split off an argument that names a
    ///     folder (a name with a colon is valid on Unix only).
    /// </summary>
    [Fact]
    public void MergeCommand_SplitRanges_ExistingFolder_IsSplit()
    {
        // Arrange: a folder whose name ends in a colon and digits
        if (OperatingSystem.IsWindows())
        {
            Assert.Skip("A colon is not valid in a Windows folder name.");
        }

        using var workspace = ScratchDirectory.Create("pdfkit_test_");
        var folder = Path.Join(workspace.Path, "folder:1"); // a name PathOf refuses as non-portable, valid on Unix
        Directory.CreateDirectory(folder);

        // Act: split the argument that names the folder
        var result = MergeCommand.SplitRanges(workspace.Scope, folder);

        // Assert: the folder is not a file, so the range is split off
        Assert.Equal((workspace.PathOf("folder"), "1"), result);
    }

    /// <summary>
    ///     Test that an output equal to an input is refused and nothing is written.
    /// </summary>
    [Fact]
    public void MergeCommand_Run_OutputIsInput_ThrowsArgumentException()
    {
        // Arrange: an input file
        using var folder = ScratchDirectory.Create("pdfkit_test_");
        var a = folder.Write("a.pdf", CreateDocument(1));
        var original = File.ReadAllBytes(a);

        // Act: merge into the input
        var exception = Assert.Throws<ArgumentException>(() => Run(folder, MergeCommand.Run, "-o", a, a));

        // Assert: refused, and the input is unchanged
        Assert.Contains("is the input file", exception.Message, StringComparison.Ordinal);
        Assert.Equal(original, File.ReadAllBytes(a));
    }

    /// <summary>
    ///     Test that a missing output or missing inputs are argument errors.
    /// </summary>
    [Fact]
    public void MergeCommand_Run_MissingOutputOrInputs_ThrowsArgumentException()
    {
        // Arrange: a context that writes to a log
        using var folder = ScratchDirectory.Create("pdfkit_test_");
        var a = folder.Write("a.pdf", CreateDocument(1));

        // Act / Assert: no output, then no input
        Assert.Contains("output file is required", Assert.Throws<ArgumentException>(() => Run(folder, MergeCommand.Run, a)).Message, StringComparison.Ordinal);
        Assert.Contains("at least one input", Assert.Throws<ArgumentException>(() => Run(folder, MergeCommand.Run, "-o", "x.pdf")).Message, StringComparison.Ordinal);
    }

    /// <summary>
    ///     Test that a page range past the end of an input is an error.
    /// </summary>
    [Fact]
    public void MergeCommand_Run_RangeOutOfRange_ThrowsArgumentException()
    {
        // Arrange: a one-page input
        using var folder = ScratchDirectory.Create("pdfkit_test_");
        var a = folder.Write("a.pdf", CreateDocument(1));

        // Act / Assert: page 2 does not exist
        Assert.Throws<ArgumentException>(() => Run(folder, MergeCommand.Run, "-o", folder.PathOf("o.pdf"), $"{a}:2"));
    }
}
