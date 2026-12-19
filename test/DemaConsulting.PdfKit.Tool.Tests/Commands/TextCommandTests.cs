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
using DemaConsulting.PdfKit.Tool.Cli;
using DemaConsulting.PdfKit.Tool.Commands;
using static DemaConsulting.PdfKit.Tool.Tests.Commands.CommandTestSupport;

namespace DemaConsulting.PdfKit.Tool.Tests.Commands;

/// <summary>
///     Unit tests for the <see cref="TextCommand"/> class.
/// </summary>
[Collection("Sequential")]
public class TextCommandTests
{
    /// <summary>
    ///     The content of a page with a visible line and a soft-masked line (the page needs the graphics state
    ///     <c>/Mask</c>, see <c>CreateHiddenTextDocument</c>).
    /// </summary>
    private const string SoftMaskedContent =
        "BT /F1 12 Tf 72 700 Td (Visible words) Tj ET q /Mask gs BT /F1 12 Tf 0 g 72 620 Td (masked) Tj ET Q";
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
    ///     Test that the show-issues option writes the issues of a page to stderr, as warnings that do not change the
    ///     exit code, and leaves stdout with the text alone.
    /// </summary>
    [Fact]
    public void TextCommand_Run_ShowIssues_WritesIssuesToStderrNotStdout()
    {
        // Arrange: a page with an unknown operator and three glyphs without Unicode text, and the console captured
        using var folder = ScratchDirectory.Create("pdfkit_test_");
        var path = folder.Write("issues.pdf", CreateIssuesDocument());
        var originalOut = Console.Out;
        var originalError = Console.Error;
        try
        {
            using var outWriter = new StringWriter();
            using var errorWriter = new StringWriter();
            Console.SetOut(outWriter);
            Console.SetError(errorWriter);
            using var context = Context.Create([]);

            // Act: run the command with the option
            TextCommand.Run(context, [path, "--show-issues"]);

            // Assert: stdout holds the text and no issue; stderr holds the warnings; the run did not fail
            Assert.Equal(0, context.ExitCode);
            var stdout = outWriter.ToString();
            var stderr = errorWriter.ToString();
            Assert.Contains("--- Page 1 ---", stdout, StringComparison.Ordinal);
            Assert.Contains("Readable text", stdout, StringComparison.Ordinal);
            Assert.DoesNotContain("[Warning]", stdout, StringComparison.Ordinal);
            Assert.DoesNotContain("Unicode mapping", stdout, StringComparison.Ordinal);
            Assert.Contains("page 1: [Warning] ContentOperation:", stderr, StringComparison.Ordinal);
            Assert.Contains("page 1: [Warning] UnmappedGlyphs: font F2 (CidFont): 3 glyphs had no Unicode mapping", stderr, StringComparison.Ordinal);
            Assert.Contains("page 1: 3 glyphs had no Unicode mapping", stderr, StringComparison.Ordinal);
        }
        finally
        {
            Console.SetOut(originalOut);
            Console.SetError(originalError);
        }
    }

    /// <summary>
    ///     Test that the show-issues option also reports the issues and the unmapped glyph count of the content-order
    ///     text of the raw option.
    /// </summary>
    [Fact]
    public void TextCommand_Run_ShowIssues_Raw_ReportsUnmappedCount()
    {
        // Arrange: a page with three glyphs without Unicode text
        using var folder = ScratchDirectory.Create("pdfkit_test_");
        var path = folder.Write("issues.pdf", CreateIssuesDocument());

        // Act: run the command with --raw and --show-issues
        var (output, exitCode) = Run(folder, TextCommand.Run, path, "--raw", "--show-issues");

        // Assert: the text, the issues, and the count; no failure
        Assert.Equal(0, exitCode);
        Assert.Contains("Readable text", output, StringComparison.Ordinal);
        Assert.Contains("page 1: [Warning] UnmappedGlyphs:", output, StringComparison.Ordinal);
        Assert.Contains("page 1: [Warning] ContentOperation:", output, StringComparison.Ordinal);
        Assert.Contains("page 1: 3 glyphs had no Unicode mapping", output, StringComparison.Ordinal);
    }

    /// <summary>
    ///     Test that the show-issues option reports the issues of the document itself once, before the pages, in
    ///     content order as in reading order.
    /// </summary>
    [Fact]
    public void TextCommand_Run_ShowIssues_Raw_ReportsDocumentIssuesBeforePagesOnce()
    {
        // Arrange: a document whose page tree lists a kid that does not exist
        using var folder = ScratchDirectory.Create("pdfkit_test_");
        var path = folder.Write("damaged.pdf", CreateDamagedPageTreeDocument());

        // Act: run the command with --show-issues in content order and in reading order
        var (raw, rawExit) = Run(folder, TextCommand.Run, path, "--raw", "--show-issues");
        var (reading, readingExit) = Run(folder, TextCommand.Run, path, "--show-issues");

        // Assert: the surviving page is printed, and the document issue is reported once, before the page
        Assert.Equal((0, 0), (rawExit, readingExit));
        foreach (var output in new[] { raw, reading })
        {
            Assert.Contains("Surviving page", output, StringComparison.Ordinal);
            var issue = output.IndexOf("document: [Warning] SkippedPageTreeNode:", StringComparison.Ordinal);
            Assert.True(issue >= 0, $"{(ReferenceEquals(output, raw) ? "raw" : "reading")}: {output}");
            Assert.Equal(issue, output.LastIndexOf("document: [Warning] SkippedPageTreeNode:", StringComparison.Ordinal));
            Assert.True(issue < output.IndexOf("--- Page 1 ---", StringComparison.Ordinal), output);
        }
    }

    /// <summary>
    ///     Test that without the show-issues option no issue is reported, in reading order and raw.
    /// </summary>
    [Fact]
    public void TextCommand_Run_ShowIssuesAbsent_NoIssueOutput()
    {
        // Arrange: the same page with issues
        using var folder = ScratchDirectory.Create("pdfkit_test_");
        var path = folder.Write("issues.pdf", CreateIssuesDocument());

        // Act: run the command without the option, in both modes
        var (reading, readingExit) = Run(folder, TextCommand.Run, path);
        var (raw, rawExit) = Run(folder, TextCommand.Run, path, "--raw");

        // Assert: only the text of the page
        Assert.Equal((0, 0), (readingExit, rawExit));
        foreach (var output in new[] { reading, raw })
        {
            Assert.Contains("Readable text", output, StringComparison.Ordinal);
            Assert.DoesNotContain("[Warning]", output, StringComparison.Ordinal);
            Assert.DoesNotContain("Unicode mapping", output, StringComparison.Ordinal);
        }
    }

    /// <summary>
    ///     Test that without the hidden option the text a reader cannot see is printed as before, with no warning, in
    ///     reading order and raw, and that the value include does the same.
    /// </summary>
    [Fact]
    public void TextCommand_Run_HiddenDefault_PrintsHiddenTextWithoutWarning()
    {
        // Arrange: a page with a visible line and an invisible line
        using var folder = ScratchDirectory.Create("pdfkit_test_");
        var path = folder.Write("hidden.pdf", CreateHiddenTextDocument());

        // Act: run the command without the option, with include, and raw
        var (plain, plainExit) = Run(folder, TextCommand.Run, path);
        var (included, includedExit) = Run(folder, TextCommand.Run, path, "--hidden", "include");
        var (raw, rawExit) = Run(folder, TextCommand.Run, path, "--raw");

        // Assert: all the text is printed, unmarked, and nothing is warned about
        Assert.Equal((0, 0, 0), (plainExit, includedExit, rawExit));
        Assert.Equal(plain, included);
        foreach (var output in new[] { plain, raw })
        {
            Assert.Contains("Visible words", output, StringComparison.Ordinal);
            Assert.Contains("Secret instructions", output, StringComparison.Ordinal);
            Assert.DoesNotContain("[hidden:", output, StringComparison.Ordinal);
            Assert.DoesNotContain("hidden glyph", output, StringComparison.Ordinal);
        }
    }

    /// <summary>
    ///     Test that the mark option wraps the text a reader cannot see in the reading-order text, keeps the visible
    ///     text as it is, and warns about the page with the reason and the count.
    /// </summary>
    [Fact]
    public void TextCommand_Run_HiddenMark_WrapsHiddenTextAndWarns()
    {
        // Arrange: a page with a visible line and an invisible line
        using var folder = ScratchDirectory.Create("pdfkit_test_");
        var path = folder.Write("hidden.pdf", CreateHiddenTextDocument());

        // Act: run the command with mark (the value is not case sensitive)
        var (output, exitCode) = Run(folder, TextCommand.Run, path, "--hidden", "Mark");

        // Assert: the hidden block is marked, the visible one is not, and the page is warned about
        Assert.Equal(0, exitCode);
        Assert.Contains("Visible words", output, StringComparison.Ordinal);
        Assert.DoesNotContain("[hidden: Visible", output, StringComparison.Ordinal);
        Assert.Contains("[hidden: Secret instructions]", output, StringComparison.Ordinal);
        Assert.Contains("page 1: 19 hidden glyphs (invisible render mode: 19)", output, StringComparison.Ordinal);
    }

    /// <summary>
    ///     Test that the mark option wraps only the hidden words of a line that mixes visible and hidden words, so no
    ///     hidden word reads as visible text.
    /// </summary>
    [Fact]
    public void TextCommand_Run_HiddenMark_MixedLine_WrapsOnlyHiddenWords()
    {
        // Arrange: one line whose last two words are drawn in the invisible render mode
        using var folder = ScratchDirectory.Create("pdfkit_test_");
        var path = folder.Write("mixed.pdf", CreateHiddenTextDocument("BT /F1 12 Tf 72 700 Td (Visible words) Tj ( ) Tj 3 Tr (secret plan) Tj ET"));

        // Act: run the command with mark
        var (output, _) = Run(folder, TextCommand.Run, path, "--hidden", "mark");

        // Assert: the visible words are plain and the hidden run is wrapped once
        Assert.Contains("Visible words [hidden: secret plan]", output, StringComparison.Ordinal);
    }

    /// <summary>
    ///     Test that the exclude option leaves the text a reader cannot see out of the output, in reading order and
    ///     raw, and still warns about the page.
    /// </summary>
    [Fact]
    public void TextCommand_Run_HiddenExclude_OmitsHiddenTextAndWarns()
    {
        // Arrange: a page with a visible line and an invisible line
        using var folder = ScratchDirectory.Create("pdfkit_test_");
        var path = folder.Write("hidden.pdf", CreateHiddenTextDocument());

        // Act: run the command with exclude, in reading order and raw
        var (reading, readingExit) = Run(folder, TextCommand.Run, path, "--hidden", "exclude");
        var (raw, rawExit) = Run(folder, TextCommand.Run, path, "--raw", "--hidden", "exclude");

        // Assert: only the visible text is printed, and the page is warned about
        Assert.Equal((0, 0), (readingExit, rawExit));
        foreach (var output in new[] { reading, raw })
        {
            Assert.Contains("Visible words", output, StringComparison.Ordinal);
            Assert.DoesNotContain("Secret", output, StringComparison.Ordinal);
            Assert.Contains("page 1: 19 hidden glyphs (invisible render mode: 19)", output, StringComparison.Ordinal);
        }
    }

    /// <summary>
    ///     Test that the raw option with mark keeps the plain text and only adds the warning.
    /// </summary>
    [Fact]
    public void TextCommand_Run_HiddenMark_Raw_KeepsPlainTextAndWarns()
    {
        // Arrange: a page with a visible line and an invisible line
        using var folder = ScratchDirectory.Create("pdfkit_test_");
        var path = folder.Write("hidden.pdf", CreateHiddenTextDocument());

        // Act: run the command with --raw and mark
        var (output, _) = Run(folder, TextCommand.Run, path, "--raw", "--hidden", "mark");

        // Assert: the text is not wrapped, and the page is warned about
        Assert.Contains("Secret instructions", output, StringComparison.Ordinal);
        Assert.DoesNotContain("[hidden:", output, StringComparison.Ordinal);
        Assert.Contains("page 1: 19 hidden glyphs (invisible render mode: 19)", output, StringComparison.Ordinal);
    }

    /// <summary>
    ///     Test that the hidden-text warning goes to stderr whatever the show-issues option says, that stdout holds the
    ///     text alone, and that the silent option suppresses the warning.
    /// </summary>
    [Fact]
    public void TextCommand_Run_HiddenWarning_StderrWithoutShowIssuesAndCanBeSilenced()
    {
        // Arrange: a page with an invisible line, and the console captured
        using var folder = ScratchDirectory.Create("pdfkit_test_");
        var path = folder.Write("hidden.pdf", CreateHiddenTextDocument());
        var originalOut = Console.Out;
        var originalError = Console.Error;
        try
        {
            using var outWriter = new StringWriter();
            using var errorWriter = new StringWriter();
            Console.SetOut(outWriter);
            Console.SetError(errorWriter);

            // Act: run the command with exclude, then again silently
            using (var context = Context.Create([]))
            {
                TextCommand.Run(context, [path, "--hidden", "exclude"]);
                Assert.Equal(0, context.ExitCode);
            }

            var warned = errorWriter.ToString();
            using (var silent = Context.Create(["--silent"]))
            {
                TextCommand.Run(silent, [path, "--hidden", "exclude"]);
            }

            // Assert: stderr holds the warning once (not twice), stdout no warning, and silence adds nothing
            Assert.Contains("page 1: 19 hidden glyphs (invisible render mode: 19)", warned, StringComparison.Ordinal);
            Assert.DoesNotContain("HiddenText", warned, StringComparison.Ordinal);
            Assert.DoesNotContain("hidden glyphs", outWriter.ToString(), StringComparison.Ordinal);
            Assert.Equal(warned, errorWriter.ToString());
        }
        finally
        {
            Console.SetOut(originalOut);
            Console.SetError(originalError);
        }
    }

    /// <summary>
    ///     Test that the mark option keeps text whose visibility is undetermined (under a soft mask) in the reading-order
    ///     and raw text without wrapping it, and warns about the page with the reason, the count, and the advice to render.
    /// </summary>
    [Fact]
    public void TextCommand_Run_UndeterminedMark_KeepsTextAndWarnsOnStderr()
    {
        // Arrange: a page with a visible line and a soft-masked line
        using var folder = ScratchDirectory.Create("pdfkit_test_");
        var path = folder.Write("masked.pdf", CreateHiddenTextDocument(SoftMaskedContent, softMask: true));

        // Act: run the command with mark, in reading order and raw
        var (reading, readingExit) = Run(folder, TextCommand.Run, path, "--hidden", "mark");
        var (raw, rawExit) = Run(folder, TextCommand.Run, path, "--raw", "--hidden", "mark");

        // Assert: the text is kept and not marked as hidden, and the page is warned about as undetermined, not hidden
        Assert.Equal((0, 0), (readingExit, rawExit));
        foreach (var output in new[] { reading, raw })
        {
            Assert.Contains("masked", output, StringComparison.Ordinal);
            Assert.DoesNotContain("[hidden:", output, StringComparison.Ordinal);
            Assert.Contains("page 1: 6 glyphs with undetermined visibility (soft masked: 6); render the page to check", output, StringComparison.Ordinal);
            Assert.DoesNotContain("hidden glyph", output, StringComparison.Ordinal);
        }
    }

    /// <summary>
    ///     Test that the exclude option keeps text whose visibility is undetermined, and still warns about the page.
    /// </summary>
    [Fact]
    public void TextCommand_Run_UndeterminedExclude_KeepsTextAndWarnsOnStderr()
    {
        // Arrange: a page with a visible line and a soft-masked line
        using var folder = ScratchDirectory.Create("pdfkit_test_");
        var path = folder.Write("masked.pdf", CreateHiddenTextDocument(SoftMaskedContent, softMask: true));

        // Act: run the command with exclude, in reading order and raw
        var (reading, readingExit) = Run(folder, TextCommand.Run, path, "--hidden", "exclude");
        var (raw, rawExit) = Run(folder, TextCommand.Run, path, "--raw", "--hidden", "exclude");

        // Assert: the soft-masked text is printed and the page is warned about
        Assert.Equal((0, 0), (readingExit, rawExit));
        foreach (var output in new[] { reading, raw })
        {
            Assert.Contains("masked", output, StringComparison.Ordinal);
            Assert.Contains("page 1: 6 glyphs with undetermined visibility (soft masked: 6); render the page to check", output, StringComparison.Ordinal);
        }
    }

    /// <summary>
    ///     Test that without the hidden option, and with include, text whose visibility is undetermined is printed and
    ///     nothing is warned about, as for hidden text.
    /// </summary>
    [Fact]
    public void TextCommand_Run_UndeterminedDefault_WritesNothing()
    {
        // Arrange: a page with a visible line and a soft-masked line
        using var folder = ScratchDirectory.Create("pdfkit_test_");
        var path = folder.Write("masked.pdf", CreateHiddenTextDocument(SoftMaskedContent, softMask: true));

        // Act: run the command without the option, with include, and raw
        var (plain, plainExit) = Run(folder, TextCommand.Run, path);
        var (included, includedExit) = Run(folder, TextCommand.Run, path, "--hidden", "include");
        var (raw, rawExit) = Run(folder, TextCommand.Run, path, "--raw");

        // Assert: the text is printed and nothing is warned about
        Assert.Equal((0, 0, 0), (plainExit, includedExit, rawExit));
        Assert.Equal(plain, included);
        foreach (var output in new[] { plain, raw })
        {
            Assert.Contains("masked", output, StringComparison.Ordinal);
            Assert.DoesNotContain("undetermined", output, StringComparison.Ordinal);
        }
    }

    /// <summary>
    ///     Test that a page with both hidden text and text of undetermined visibility gets both warnings, wraps only the
    ///     hidden text when marking, and that the exit code stays 0.
    /// </summary>
    [Fact]
    public void TextCommand_Run_UndeterminedAndHidden_WritesBothLines()
    {
        // Arrange: a page with a visible line, a soft-masked line, and white text on the white page
        using var folder = ScratchDirectory.Create("pdfkit_test_");
        var path = folder.Write(
            "both.pdf",
            CreateHiddenTextDocument(SoftMaskedContent + " BT /F1 12 Tf 1 g 72 540 Td (white) Tj ET", softMask: true));

        // Act: run the command with mark
        var (output, exitCode) = Run(folder, TextCommand.Run, path, "--hidden", "mark");

        // Assert: the hidden text is wrapped, the soft-masked text is not, and both lines are written
        Assert.Equal(0, exitCode);
        Assert.Contains("[hidden: white]", output, StringComparison.Ordinal);
        Assert.DoesNotContain("[hidden: masked", output, StringComparison.Ordinal);
        Assert.Contains("page 1: 5 hidden glyphs (same color as the background: 5)", output, StringComparison.Ordinal);
        Assert.Contains("page 1: 6 glyphs with undetermined visibility (soft masked: 6); render the page to check", output, StringComparison.Ordinal);
    }

    /// <summary>
    ///     Test that an unknown hidden value is an argument error that lists the valid values.
    /// </summary>
    [Fact]
    public void TextCommand_Run_HiddenInvalidValue_ThrowsArgumentException()
    {
        // Arrange: a one-page document
        using var folder = ScratchDirectory.Create("pdfkit_test_");
        var path = folder.Write("one.pdf", CreateDocument(1));

        // Act / Assert: the value is not one of the three
        var exception = Assert.Throws<ArgumentException>(() => Run(folder, TextCommand.Run, path, "--hidden", "drop"));
        Assert.Contains("'drop'", exception.Message, StringComparison.Ordinal);
        Assert.Contains("include, mark, or exclude", exception.Message, StringComparison.Ordinal);
    }

    /// <summary>
    ///     Test that an unknown annotations value, an empty entry, and an unknown entry are argument errors that list
    ///     the valid kinds.
    /// </summary>
    [Fact]
    public void TextCommand_Run_AnnotationsInvalidValue_ThrowsArgumentException()
    {
        // Arrange: a one-page document
        using var folder = ScratchDirectory.Create("pdfkit_test_");
        var path = folder.Write("one.pdf", CreateDocument(1));

        // Act / Assert: the value is not a list of the kinds
        var exception = Assert.Throws<ArgumentException>(() => Run(folder, TextCommand.Run, path, "--annotations", "widgets,bogus"));
        Assert.Contains("'widgets,bogus'", exception.Message, StringComparison.Ordinal);
        Assert.Contains("widgets, freetext, stamps, others, or all", exception.Message, StringComparison.Ordinal);
        Assert.Throws<ArgumentException>(() => Run(folder, TextCommand.Run, path, "--annotations", "widgets,"));
    }

    /// <summary>
    ///     Test that without the annotations option the output of a form document has no annotation text, in reading
    ///     order and raw.
    /// </summary>
    [Fact]
    public void TextCommand_Run_AnnotationsDefault_PrintsNoAnnotationText()
    {
        // Arrange: a form document
        using var folder = ScratchDirectory.Create("pdfkit_test_");
        var path = folder.Write("form.pdf", CreateFormDocument());

        // Act: run the command in reading order and raw, without the option
        var (reading, readingExit) = Run(folder, TextCommand.Run, path);
        var (raw, rawExit) = Run(folder, TextCommand.Run, path, "--raw");

        // Assert: only the page text is printed
        Assert.Equal((0, 0), (readingExit, rawExit));
        Assert.Equal("--- Page 1 ---\nApplication form\n\n", reading.ReplaceLineEndings("\n"));
        Assert.Contains("Application form", raw, StringComparison.Ordinal);
        foreach (var output in new[] { reading, raw })
        {
            Assert.DoesNotContain("Ada Lovelace", output, StringComparison.Ordinal);
            Assert.DoesNotContain("London", output, StringComparison.Ordinal);
        }
    }

    /// <summary>
    ///     Test that the widgets kind prints the fields after the page text as labeled lines: the value drawn by the
    ///     appearance, the value of a field without one, a name and value with a line feed on one line, and never the
    ///     value of a password field.
    /// </summary>
    [Fact]
    public void TextCommand_Run_AnnotationsWidgets_PrintsLabeledFieldLines()
    {
        // Arrange: a form document
        using var folder = ScratchDirectory.Create("pdfkit_test_");
        var path = folder.Write("form.pdf", CreateFormDocument());

        // Act: run the command with widgets (the value is not case sensitive)
        var (output, exitCode) = Run(folder, TextCommand.Run, path, "--annotations", "Widgets");

        // Assert: the page text, a blank line, then one line per field with a value
        Assert.Equal(0, exitCode);
        Assert.Equal(
            "--- Page 1 ---\nApplication form\n\n[field name] Ada Lovelace\n[field city] London\n[field note name] first second\n\n",
            output.ReplaceLineEndings("\n"));
        Assert.DoesNotContain("hunter2", output, StringComparison.Ordinal);
    }

    /// <summary>
    ///     Test that kinds that select nothing in the document add nothing, and that a list with spaces that names
    ///     widgets and all select the same annotations.
    /// </summary>
    [Fact]
    public void TextCommand_Run_AnnotationsKinds_SelectByKind()
    {
        // Arrange: a form document, which has widgets only
        using var folder = ScratchDirectory.Create("pdfkit_test_");
        var path = folder.Write("form.pdf", CreateFormDocument());

        // Act: run the command with other kinds, with a list, and with all
        var (others, _) = Run(folder, TextCommand.Run, path, "--annotations", "freetext,stamps,others");
        var (list, _) = Run(folder, TextCommand.Run, path, "--annotations", "stamps, widgets");
        var (all, _) = Run(folder, TextCommand.Run, path, "--annotations", "all");

        // Assert: no widget text without the widgets kind; the same output for a list with it and for all
        Assert.DoesNotContain("[field", others, StringComparison.Ordinal);
        Assert.Contains("[field name] Ada Lovelace", list, StringComparison.Ordinal);
        Assert.Equal(list, all);
    }

    /// <summary>
    ///     Test that with the raw option the annotation text is taken by the text extraction options: one plain line
    ///     per annotation follows the page text, without a label.
    /// </summary>
    [Fact]
    public void TextCommand_Run_AnnotationsRaw_UsesTextOption()
    {
        // Arrange: a form document
        using var folder = ScratchDirectory.Create("pdfkit_test_");
        var path = folder.Write("form.pdf", CreateFormDocument());

        // Act: run the command raw, with widgets
        var (output, exitCode) = Run(folder, TextCommand.Run, path, "--raw", "--annotations", "widgets");

        // Assert: the plain lines follow the page text
        Assert.Equal(0, exitCode);
        Assert.Contains("Application form", output, StringComparison.Ordinal);
        Assert.Contains("Ada Lovelace", output, StringComparison.Ordinal);
        Assert.Contains("London", output, StringComparison.Ordinal);
        Assert.DoesNotContain("[field", output, StringComparison.Ordinal);
        Assert.DoesNotContain("hunter2", output, StringComparison.Ordinal);
        Assert.True(output.IndexOf("Application form", StringComparison.Ordinal) < output.IndexOf("Ada Lovelace", StringComparison.Ordinal));
    }

    /// <summary>
    ///     Test that the free text, stamp, and other kinds print the labeled lines of real annotations of those
    ///     kinds, selected one by one, with the line break of a two-line free text shown as a space, and that with the
    ///     raw option the same annotations follow the page text as plain lines.
    /// </summary>
    [Fact]
    public void TextCommand_Run_AnnotationsFreeTextStampsOthers_PrintsLabeledLinesByKind()
    {
        // Arrange: a document with a two-line free text annotation, a stamp, and a sticky note
        using var folder = ScratchDirectory.Create("pdfkit_test_");
        var path = folder.Write("annotations.pdf", CreateAnnotationDocument());

        // Act: run the command with every kind, with each kind alone, and raw
        var (all, allExit) = Run(folder, TextCommand.Run, path, "--annotations", "all");
        var (freeText, _) = Run(folder, TextCommand.Run, path, "--annotations", "freetext");
        var (stamps, _) = Run(folder, TextCommand.Run, path, "--annotations", "stamps");
        var (others, _) = Run(folder, TextCommand.Run, path, "--annotations", "others");
        var (raw, rawExit) = Run(folder, TextCommand.Run, path, "--raw", "--annotations", "all");

        // Assert: one labeled line per annotation, the line break shown as a space
        Assert.Equal(0, allExit);
        Assert.Equal(
            "--- Page 1 ---\nPage body\n\n[FreeText] first second\n[Stamp] APPROVED\n[Text] Sticky\n\n",
            all.ReplaceLineEndings("\n"));

        // Assert: each kind selects only its own annotation
        Assert.Equal("--- Page 1 ---\nPage body\n\n[FreeText] first second\n\n", freeText.ReplaceLineEndings("\n"));
        Assert.Equal("--- Page 1 ---\nPage body\n\n[Stamp] APPROVED\n\n", stamps.ReplaceLineEndings("\n"));
        Assert.Equal("--- Page 1 ---\nPage body\n\n[Text] Sticky\n\n", others.ReplaceLineEndings("\n"));

        // Assert: raw has the plain texts after the page text and no labels
        Assert.Equal(0, rawExit);
        Assert.Contains("APPROVED", raw, StringComparison.Ordinal);
        Assert.Contains("Sticky", raw, StringComparison.Ordinal);
        Assert.Contains("first", raw, StringComparison.Ordinal);
        Assert.DoesNotContain("[Stamp]", raw, StringComparison.Ordinal);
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
