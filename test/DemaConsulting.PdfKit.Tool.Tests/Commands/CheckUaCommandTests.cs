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
///     Unit tests for the <see cref="CheckUaCommand"/> class.
/// </summary>
public class CheckUaCommandTests
{
    /// <summary>
    ///     Test that an untagged document has issues, which are printed and give exit code 1.
    /// </summary>
    [Fact]
    public void CheckUaCommand_Run_UntaggedDocument_PrintsIssuesAndFails()
    {
        // Arrange: a plain document without tags
        using var folder = ScratchDirectory.Create("pdfkit_test_");
        var path = folder.Write("plain.pdf", CreateDocument(1));

        // Act: check it
        var (output, exitCode) = Run(folder, CheckUaCommand.Run, path);

        // Assert: the checker reports that the document is not tagged, and the summary fails the run
        Assert.Equal(1, exitCode);
        Assert.Contains("NotTagged", output, StringComparison.Ordinal);
        Assert.Contains("PDF/UA check failed", output, StringComparison.Ordinal);
    }

    /// <summary>
    ///     Test that a document written as PDF/UA that has nothing to report passes.
    /// </summary>
    [Fact]
    public void CheckUaCommand_Run_CleanPdfUaDocument_PassesWithExitCodeZero()
    {
        // Arrange: a tagged, PDF/UA-identified document without text
        using var folder = ScratchDirectory.Create("pdfkit_test_");
        var path = folder.Write("clean.pdf", CreateCleanPdfUaDocument());

        // Act: check it
        var (output, exitCode) = Run(folder, CheckUaCommand.Run, path);

        // Assert: no issues
        Assert.True(exitCode == 0, output);
        Assert.Contains("No PDF/UA issues found.", output, StringComparison.Ordinal);
    }

    /// <summary>
    ///     Test that a tagged document with a standard font is reported for the font only, with its page.
    /// </summary>
    [Fact]
    public void CheckUaCommand_Run_StandardFont_ReportsOnlyFontIssueWithPage()
    {
        // Arrange: a tagged document that shows text in Helvetica, which cannot be embedded
        using var folder = ScratchDirectory.Create("pdfkit_test_");
        var path = folder.Write("tagged.pdf", CreateTaggedDocument());

        // Act: check it
        var (output, exitCode) = Run(folder, CheckUaCommand.Run, path);

        // Assert: one issue, with its page, and the singular summary
        Assert.Equal(1, exitCode);
        Assert.Contains("FontNotEmbedded (page 1):", output, StringComparison.Ordinal);
        Assert.Contains("PDF/UA check failed: 1 issue found.", output, StringComparison.Ordinal);
    }

    /// <summary>
    ///     Test that invalid arguments are rejected.
    /// </summary>
    [Fact]
    public void CheckUaCommand_Run_NoFile_ThrowsArgumentException()
    {
        // Arrange: a context that writes to a log
        using var folder = ScratchDirectory.Create("pdfkit_test_");

        // Act / Assert: the file is required
        Assert.Throws<ArgumentException>(() => Run(folder, CheckUaCommand.Run));
    }
}
