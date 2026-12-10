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
        using var folder = new TempFolder();
        var a = folder.Write("a.pdf", CreateDocument(2));
        var b = folder.Write("b.pdf", CreateDocument(1));
        var output = folder.File("merged.pdf");

        // Act: merge b first, then a
        var (text, exitCode) = Run(folder, MergeCommand.Run, "-o", output, b, a);

        // Assert: three pages, b's page first
        Assert.Equal(0, exitCode);
        Assert.Contains("3 pages from 2 files", text, StringComparison.Ordinal);
        Assert.Equal(["Sample page 1", "Sample page 1", "Sample page 2"], PageTexts(output));
    }

    /// <summary>
    ///     Test that a page range after a colon selects pages of one input.
    /// </summary>
    [Fact]
    public void MergeCommand_Run_InputWithRange_TakesOnlyThosePages()
    {
        // Arrange: a four-page file and a one-page file
        using var folder = new TempFolder();
        var a = folder.Write("a.pdf", CreateDocument(4));
        var b = folder.Write("b.pdf", CreateDocument(1));
        var output = folder.File("merged.pdf");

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
        // Act: split the argument
        var result = MergeCommand.SplitRanges(argument);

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
        using var folder = new TempFolder();
        var path = folder.File(name);
        File.WriteAllBytes(path, CreateDocument(1));

        // Act / Assert: the whole argument is the path while the file exists
        Assert.Equal((path, null), MergeCommand.SplitRanges(path));
    }

    /// <summary>
    ///     Test that an output equal to an input is refused and nothing is written.
    /// </summary>
    [Fact]
    public void MergeCommand_Run_OutputIsInput_ThrowsArgumentException()
    {
        // Arrange: an input file
        using var folder = new TempFolder();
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
        using var folder = new TempFolder();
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
        using var folder = new TempFolder();
        var a = folder.Write("a.pdf", CreateDocument(1));

        // Act / Assert: page 2 does not exist
        Assert.Throws<ArgumentException>(() => Run(folder, MergeCommand.Run, "-o", folder.File("o.pdf"), $"{a}:2"));
    }
}
