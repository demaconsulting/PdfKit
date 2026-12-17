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

using System.Text.RegularExpressions;
using DemaConsulting.FileScope;
using DemaConsulting.PdfKit.Tool.Commands;
using static DemaConsulting.PdfKit.Tool.Tests.Commands.CommandTestSupport;

namespace DemaConsulting.PdfKit.Tool.Tests.Commands;

/// <summary>
///     Unit tests for the <see cref="CheckPdfACommand"/> class.
/// </summary>
public class CheckPdfACommandTests
{
    /// <summary>
    ///     Test that a document that is not PDF/A has issues, which are printed with their codes and give exit code 1.
    /// </summary>
    [Fact]
    public void CheckPdfACommand_Run_NotPdfADocument_PrintsIssuesAndFails()
    {
        // Arrange: a plain document without the PDF/A identification
        using var folder = ScratchDirectory.Create("pdfkit_test_");
        var path = folder.Write("plain.pdf", CreateDocument(1));

        // Act: check it
        var (output, exitCode) = Run(folder, CheckPdfACommand.Run, path);

        // Assert: the checker reports the missing identification with its code, and the summary fails the run
        Assert.Equal(1, exitCode);
        Assert.Contains("MissingIdentification:", output, StringComparison.Ordinal);
        Assert.Contains("PDF/A check failed", output, StringComparison.Ordinal);
    }

    /// <summary>
    ///     Test that a document written as PDF/A that has nothing to report passes.
    /// </summary>
    [Fact]
    public void CheckPdfACommand_Run_CleanPdfADocument_PassesWithExitCodeZero()
    {
        // Arrange: a PDF/A-3b document without text
        using var folder = ScratchDirectory.Create("pdfkit_test_");
        var path = folder.Write("clean.pdf", CreateCleanPdfADocument());

        // Act: check it
        var (output, exitCode) = Run(folder, CheckPdfACommand.Run, path);

        // Assert: no issues
        Assert.True(exitCode == 0, output);
        Assert.Contains("No common PDF/A-3 violations found.", output, StringComparison.Ordinal);
    }

    /// <summary>
    ///     Test that a PDF/A document with a standard font is reported for the font only, with the singular summary.
    /// </summary>
    [Fact]
    public void CheckPdfACommand_Run_StandardFont_ReportsOnlyFontIssue()
    {
        // Arrange: a PDF/A document that shows text in Helvetica, which cannot be embedded
        using var folder = ScratchDirectory.Create("pdfkit_test_");
        var path = folder.Write("font.pdf", CreatePdfADocumentWithStandardFont());

        // Act: check it
        var (output, exitCode) = Run(folder, CheckPdfACommand.Run, path);

        // Assert: one issue, with its code, and the singular summary
        Assert.Equal(1, exitCode);
        Assert.Contains("FontNotEmbedded:", output, StringComparison.Ordinal);
        Assert.Contains("PDF/A check failed: 1 issue found.", output, StringComparison.Ordinal);

        // Assert: the font issue is the only issue line, and no other kind of issue is reported
        // (issue lines have the form "Kind: message (code)")
        var issueLines = output.Split('\n')
            .Select(line => line.Trim())
            .Where(line => Regex.IsMatch(line, @"^[A-Za-z]+: .+ \([^)]+\)$"))
            .ToList();
        Assert.Single(issueLines);
        Assert.StartsWith("FontNotEmbedded:", issueLines[0], StringComparison.Ordinal);
    }

    /// <summary>
    ///     Test that the output states that the check is not a conformance validator and recommends veraPDF, whether
    ///     the check passes or fails.
    /// </summary>
    [Fact]
    public void CheckPdfACommand_Run_AnyResult_StatesLimitationAndRecommendsVeraPdf()
    {
        // Arrange: a passing and a failing document
        using var folder = ScratchDirectory.Create("pdfkit_test_");
        var clean = folder.Write("clean.pdf", CreateCleanPdfADocument());
        var plain = folder.Write("plain.pdf", CreateDocument(1));

        // Act: check both
        var (cleanOutput, _) = Run(folder, CheckPdfACommand.Run, clean);
        var (plainOutput, _) = Run(folder, CheckPdfACommand.Run, plain);

        // Assert: both outputs carry the note
        foreach (var output in new[] { cleanOutput, plainOutput })
        {
            Assert.Contains("not a conformance validator", output, StringComparison.Ordinal);
            Assert.Contains("veraPDF", output, StringComparison.Ordinal);
        }
    }

    /// <summary>
    ///     Test that invalid arguments are rejected.
    /// </summary>
    [Fact]
    public void CheckPdfACommand_Run_NoFile_ThrowsArgumentException()
    {
        // Arrange: a context that writes to a log
        using var folder = ScratchDirectory.Create("pdfkit_test_");

        // Act / Assert: the file is required
        Assert.Throws<ArgumentException>(() => Run(folder, CheckPdfACommand.Run));
    }
}
