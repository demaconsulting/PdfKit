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
public partial class CheckPdfACommandTests
{
    /// <summary>
    ///     An issue line of the output: <c>Kind: message (code)</c>.
    /// </summary>
    [GeneratedRegex(@"^[A-Za-z]+: .+ \([^)]+\)$")]
    private static partial Regex IssueLine();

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

        // Assert: no issues, and the first line names the level that was checked and why
        Assert.True(exitCode == 0, output);
        Assert.Contains("Checked as PDF/A-3b (claimed by the XMP metadata)", output, StringComparison.Ordinal);
        Assert.Contains("No common PDF/A-3b violations found.", output, StringComparison.Ordinal);
    }

    /// <summary>
    ///     Test that a file that claims PDF/A-2b is checked as PDF/A-2b and the success message names that level.
    /// </summary>
    [Fact]
    public void CheckPdfACommand_Run_ClaimedPart2_ChecksClaimedLevel()
    {
        // Arrange: a clean file whose XMP metadata claims PDF/A-2b
        using var folder = ScratchDirectory.Create("pdfkit_test_");
        var path = folder.Write("part2.pdf", CreateCleanPdfADocument(2, "B"));

        // Act: check it without a level
        var (output, exitCode) = Run(folder, CheckPdfACommand.Run, path);

        // Assert: the claimed level was checked, and the result is level-specific
        Assert.True(exitCode == 0, output);
        Assert.Contains("Checked as PDF/A-2b (claimed by the XMP metadata)", output, StringComparison.Ordinal);
        Assert.Contains("No common PDF/A-2b violations found.", output, StringComparison.Ordinal);
    }

    /// <summary>
    ///     Test that <c>--level</c> accepts the level with or without the prefix, in any case, and checks that level.
    /// </summary>
    /// <param name="level">The value of the option.</param>
    [Theory]
    [InlineData("2b")]
    [InlineData("A2b")]
    [InlineData("PDF/A-2b")]
    [InlineData("pdf/a-2B")]
    [InlineData(" 2B ")]
    public void CheckPdfACommand_Run_LevelOptionForms_AllNameTheSameLevel(string level)
    {
        // Arrange: a clean PDF/A-2b file
        using var folder = ScratchDirectory.Create("pdfkit_test_");
        var path = folder.Write("part2.pdf", CreateCleanPdfADocument(2, "B"));

        // Act: check it against the level
        var (output, exitCode) = Run(folder, CheckPdfACommand.Run, path, "--level", level);

        // Assert
        Assert.True(exitCode == 0, output);
        Assert.Contains("Checked as PDF/A-2b (requested with --level)", output, StringComparison.Ordinal);
        Assert.Contains("No common PDF/A-2b violations found.", output, StringComparison.Ordinal);
    }

    /// <summary>
    ///     Test that a value that is not a level is rejected and names the values that are.
    /// </summary>
    /// <param name="value">The value of the option.</param>
    [Theory]
    [InlineData("5")]
    [InlineData("2")]
    [InlineData("1u")]
    [InlineData("b")]
    [InlineData("")]
    public void CheckPdfACommand_Run_InvalidLevel_ThrowsArgumentException(string value)
    {
        // Arrange
        using var folder = ScratchDirectory.Create("pdfkit_test_");
        var path = folder.Write("clean.pdf", CreateCleanPdfADocument());

        // Act and assert
        var exception = Assert.Throws<ArgumentException>(() => Run(folder, CheckPdfACommand.Run, path, "--level", value));
        Assert.Equal($"Invalid --level value '{value}'; use 1a, 1b, 2a, 2b, 2u, 3a, 3b, 3u, 4, 4e, or 4f", exception.Message);
    }

    /// <summary>
    ///     Test that a file checked against a level it does not claim gets a mismatch and the requested level is named.
    /// </summary>
    [Fact]
    public void CheckPdfACommand_Run_LevelOtherThanClaim_ReportsMismatch()
    {
        // Arrange: a clean PDF/A-3b file
        using var folder = ScratchDirectory.Create("pdfkit_test_");
        var path = folder.Write("clean.pdf", CreateCleanPdfADocument());

        // Act: check it as PDF/A-2b
        var (output, exitCode) = Run(folder, CheckPdfACommand.Run, path, "--level", "2b");

        // Assert
        Assert.Equal(1, exitCode);
        Assert.Contains("Checked as PDF/A-2b (requested with --level)", output, StringComparison.Ordinal);
        Assert.Contains("IdentificationMismatch: The XMP metadata claims PDF/A-3b; the document is checked as PDF/A-2b. (pdfa.identification-mismatch)", output, StringComparison.Ordinal);
        Assert.DoesNotContain("No common", output, StringComparison.Ordinal);
    }

    /// <summary>
    ///     Test that a file that claims PDF/A-1b is checked as PDF/A-1b, that <c>--level 1a</c> is accepted and a level A
    ///     request is not satisfied by a level B claim, and that a PDF/A-1 violation is reported by name.
    /// </summary>
    [Fact]
    public void CheckPdfACommand_Run_Part1_ChecksClaimedLevelAndReportsViolations()
    {
        // Arrange: a clean file that claims PDF/A-1b, and one that also has a cross-reference stream (PDF/A-1 forbids it)
        using var folder = ScratchDirectory.Create("pdfkit_test_");
        var part1 = CreateCleanPdfADocument(1, "B");
        var path = folder.Write("part1.pdf", part1);
        using var streamed = PdfDocument.Open(part1);
        var streamPath = folder.Write("streamed.pdf", streamed.ToArray(new PdfSaveOptions { CrossReferenceFormat = PdfCrossReferenceFormat.Stream }));

        // Act
        var (claimed, exitClaimed) = Run(folder, CheckPdfACommand.Run, path);
        var (levelA, exitLevelA) = Run(folder, CheckPdfACommand.Run, path, "--level", "1a");
        var (stream, exitStream) = Run(folder, CheckPdfACommand.Run, streamPath);

        // Assert
        Assert.True(exitClaimed == 0, claimed);
        Assert.Contains("Checked as PDF/A-1b (claimed by the XMP metadata)", claimed, StringComparison.Ordinal);
        Assert.Contains("No common PDF/A-1b violations found.", claimed, StringComparison.Ordinal);
        Assert.Equal(1, exitLevelA);
        Assert.Contains("Checked as PDF/A-1a (requested with --level)", levelA, StringComparison.Ordinal);
        Assert.Contains("IdentificationMismatch: The XMP metadata claims PDF/A-1b; the document is checked as PDF/A-1a.", levelA, StringComparison.Ordinal);
        Assert.Equal(1, exitStream);
        Assert.Contains("ForbiddenFeature: The file uses a cross-reference stream, which PDF/A-1 forbids", stream, StringComparison.Ordinal);
    }

    /// <summary>
    ///     Test that a file that claims a level of PDF/A-4 is checked as that level, named as claimed, and that a
    ///     violation of PDF/A-4 (an information dictionary, level F without an embedded file) is reported by name.
    /// </summary>
    /// <param name="letter">The conformance letter.</param>
    /// <param name="name">The name of the level.</param>
    [Theory]
    [InlineData(null, "PDF/A-4")]
    [InlineData("E", "PDF/A-4e")]
    [InlineData("F", "PDF/A-4f")]
    public void CheckPdfACommand_Run_Part4_ChecksClaimedLevelAndReportsViolations(string? letter, string name)
    {
        // Arrange: a clean file, one that keeps an information dictionary, and a PDF/A-4 file claimed as level F without a file
        using var folder = ScratchDirectory.Create("pdfkit_test_");
        var path = folder.Write("part4.pdf", CreateCleanPdfA4Document(letter));
        using var withInformation = PdfDocument.Open(CreateCleanPdfA4Document(letter));
        withInformation.Info.Title = "A title";
        var informationPath = folder.Write("information.pdf", withInformation.ToArray());
        var noAttachment = folder.Write("no-attachment.pdf", CreateCleanPdfADocument(4, "F", 2020));

        // Act
        var (claimed, exitClaimed) = Run(folder, CheckPdfACommand.Run, path);
        var (information, exitInformation) = Run(folder, CheckPdfACommand.Run, informationPath);
        var (missing, exitMissing) = Run(folder, CheckPdfACommand.Run, noAttachment);

        // Assert
        Assert.True(exitClaimed == 0, claimed);
        Assert.Contains($"Checked as {name} (claimed by the XMP metadata)", claimed, StringComparison.Ordinal);
        Assert.Contains($"No common {name} violations found.", claimed, StringComparison.Ordinal);
        Assert.Equal(1, exitInformation);
        Assert.Contains("ForbiddenFeature: The trailer has an information dictionary (/Info), which PDF/A-4 forbids", information, StringComparison.Ordinal);
        Assert.Equal(1, exitMissing);
        Assert.Contains("Checked as PDF/A-4f (claimed by the XMP metadata)", missing, StringComparison.Ordinal);
        Assert.Contains("EmbeddedFileNotAssociated: The catalog has no /EmbeddedFiles name tree in its name dictionary; PDF/A-4f needs one.", missing, StringComparison.Ordinal);
    }

    /// <summary>
    ///     Test that a claim of a part that is not checked is reported as unsupported, never as a clean result, and that
    ///     no level is named as checked.
    /// </summary>
    [Fact]
    public void CheckPdfACommand_Run_UnsupportedClaim_ReportedNotClean()
    {
        // Arrange: files that claim parts that do not exist
        using var folder = ScratchDirectory.Create("pdfkit_test_");
        var part5 = folder.Write("part5.pdf", CreateCleanPdfADocument(5, null, 2025));
        var part9 = folder.Write("part9.pdf", CreateCleanPdfADocument(9, "B"));

        // Act: check the claims
        var (claimed5, exit5) = Run(folder, CheckPdfACommand.Run, part5);
        var (claimed9, exit9) = Run(folder, CheckPdfACommand.Run, part9);

        // Assert: each gives the unsupported issue and its code, fails the run, names the parts that are checked, and names no checked level
        Assert.Equal([1, 1], [exit5, exit9]);
        foreach (var output in new[] { claimed5, claimed9 })
        {
            Assert.Contains("UnsupportedConformance:", output, StringComparison.Ordinal);
            Assert.Contains("this version checks only PDF/A-1, PDF/A-2, PDF/A-3 and PDF/A-4", output, StringComparison.Ordinal);
            Assert.Contains("(pdfa.unsupported-conformance)", output, StringComparison.Ordinal);
            Assert.Contains("PDF/A check failed: 1 issue found.", output, StringComparison.Ordinal);
            Assert.DoesNotContain("Checked as", output, StringComparison.Ordinal);
            Assert.DoesNotContain("No common", output, StringComparison.Ordinal);
        }
    }

    /// <summary>
    ///     Test that a file without a PDF/A claim is reported and named as checked as PDF/A-3b.
    /// </summary>
    [Fact]
    public void CheckPdfACommand_Run_NoClaim_ChecksAsPdfA3b()
    {
        // Arrange
        using var folder = ScratchDirectory.Create("pdfkit_test_");
        var path = folder.Write("plain.pdf", CreateDocument(1));

        // Act
        var (output, exitCode) = Run(folder, CheckPdfACommand.Run, path);

        // Assert
        Assert.Equal(1, exitCode);
        Assert.Contains("Checked as PDF/A-3b (the file claims no PDF/A level)", output, StringComparison.Ordinal);
        Assert.Contains("MissingIdentification:", output, StringComparison.Ordinal);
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
            .Where(line => IssueLine().IsMatch(line))
            .ToList();
        var issueLine = Assert.Single(issueLines);
        Assert.StartsWith("FontNotEmbedded:", issueLine, StringComparison.Ordinal);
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
