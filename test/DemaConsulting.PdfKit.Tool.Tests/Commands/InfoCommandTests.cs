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

using System.Globalization;
using System.Text;
using DemaConsulting.FileScope;
using DemaConsulting.PdfKit.Tool.Commands;
using static DemaConsulting.PdfKit.Tool.Tests.Commands.CommandTestSupport;

namespace DemaConsulting.PdfKit.Tool.Tests.Commands;

/// <summary>
///     Unit tests for the <see cref="InfoCommand"/> class.
/// </summary>
public class InfoCommandTests
{
    /// <summary>
    ///     Test that the summary of a plain document lists version, pages, encryption, tags, signatures, and title.
    /// </summary>
    [Fact]
    public void InfoCommand_Run_PlainDocument_PrintsSummary()
    {
        // Arrange: a two-page document with a title
        using var folder = ScratchDirectory.Create("pdfkit_test_");
        var path = folder.Write("plain.pdf", CreateDocument(2, "Plain sample"));

        // Act: run the command
        var (output, exitCode) = Run(folder, InfoCommand.Run, path);

        // Assert: every part of the summary is there, and identical pages are collapsed into one line
        Assert.Equal(0, exitCode);
        Assert.Contains($"File: {path}", output, StringComparison.Ordinal);
        Assert.Contains("PDF version: ", output, StringComparison.Ordinal);
        Assert.Contains("Pages: 2", output, StringComparison.Ordinal);
        Assert.Contains("pages 1-2: MediaBox 612 x 792 pt, CropBox 612 x 792 pt, rotation 0", output, StringComparison.Ordinal);
        Assert.Contains("Encrypted: no", output, StringComparison.Ordinal);
        Assert.Contains("Revisions: 1", output, StringComparison.Ordinal);
        Assert.Contains("Tagged: no", output, StringComparison.Ordinal);
        Assert.Contains("Signatures: none", output, StringComparison.Ordinal);
        Assert.Contains("  Title: Plain sample", output, StringComparison.Ordinal);
    }

    /// <summary>
    ///     Test that a document without optional content prints no optional content line.
    /// </summary>
    [Fact]
    public void InfoCommand_Run_NoOptionalContent_PrintsNoOptionalContentLine()
    {
        // Arrange: a plain document
        using var folder = ScratchDirectory.Create("pdfkit_test_");
        var path = folder.Write("plain.pdf", CreateDocument(1));

        // Act: run the command
        var (output, exitCode) = Run(folder, InfoCommand.Run, path);

        // Assert: nothing about layers
        Assert.Equal(0, exitCode);
        Assert.DoesNotContain("Optional content", output, StringComparison.Ordinal);
    }

    /// <summary>
    ///     Test that the optional content summary counts the layers and the ones that are off by default, and lists
    ///     each layer with its state for viewing and for printing.
    /// </summary>
    [Fact]
    public void InfoCommand_Run_OptionalContent_PrintsGroupSummaryWithViewAndPrintState()
    {
        // Arrange: a document with a layer that is on and a layer that is off for viewing and on for printing
        using var folder = ScratchDirectory.Create("pdfkit_test_");
        var path = folder.Write("layers.pdf", CreateOptionalContentDocument());

        // Act: run the command
        var (output, exitCode) = Run(folder, InfoCommand.Run, path);

        // Assert: the summary and one line per layer, between the tagged and signature lines
        Assert.Equal(0, exitCode);
        Assert.Contains("Optional content: 2 groups (1 off by default)", output, StringComparison.Ordinal);
        Assert.Contains("  Visible layer (on by default; intent View; print ON)", output, StringComparison.Ordinal);
        Assert.Contains("  Hidden layer (off by default; intent View; print ON)", output, StringComparison.Ordinal);
        Assert.True(output.IndexOf("Tagged:", StringComparison.Ordinal) < output.IndexOf("Optional content:", StringComparison.Ordinal));
        Assert.True(output.IndexOf("Optional content:", StringComparison.Ordinal) < output.IndexOf("Signatures:", StringComparison.Ordinal));
    }

    /// <summary>
    ///     Test that at most fifty layers are listed, that the rest are counted, and that control characters of a layer
    ///     name cannot start another line.
    /// </summary>
    [Fact]
    public void InfoCommand_Run_ManyOptionalContentGroups_ListsFiftyAndSanitizesNames()
    {
        // Arrange: sixty layers, one of them named with a line feed
        using var folder = ScratchDirectory.Create("pdfkit_test_");
        var path = folder.Write("many.pdf", CreateOptionalContentDocument(60, "Evil\\nname"));

        // Act: run the command
        var (output, _) = Run(folder, InfoCommand.Run, path);

        // Assert: fifty lines of layers, the remaining ten counted, and the name on one line
        Assert.Contains("Optional content: 60 groups (1 off by default)", output, StringComparison.Ordinal);
        Assert.Equal(50, output.Split('\n').Count(line => line.StartsWith("  ", StringComparison.Ordinal) && line.Contains("by default;", StringComparison.Ordinal)));
        Assert.Contains("  ... and 10 more", output, StringComparison.Ordinal);
        Assert.Contains("  Evil name (off by default; intent View; print ON)", output, StringComparison.Ordinal);
    }

    /// <summary>
    ///     Test that a document with an interactive form prints the form summary line between the layers and the
    ///     signatures: the field count, how many are filled, how many are signed, and whether the form asks viewers
    ///     to regenerate the appearances.
    /// </summary>
    [Fact]
    public void InfoCommand_Run_FormDocument_PrintsFormSummary()
    {
        // Arrange: a form with five fields, four of them with a value, and an unsigned signature field
        using var folder = ScratchDirectory.Create("pdfkit_test_");
        var plain = folder.Write("form.pdf", CreateFormDocument());
        var stale = folder.Write("stale.pdf", CreateFormDocument(needAppearances: true));

        // Act: run the command on both
        var (output, exitCode) = Run(folder, InfoCommand.Run, plain);
        var (staleOutput, staleExit) = Run(folder, InfoCommand.Run, stale);

        // Assert: the summary line is between the tagged and signature lines, and NeedAppearances follows the form
        Assert.Equal((0, 0), (exitCode, staleExit));
        Assert.Contains("Form: 5 fields (4 filled, 0 signed), NeedAppearances no", output, StringComparison.Ordinal);
        Assert.Contains("Form: 5 fields (4 filled, 0 signed), NeedAppearances yes", staleOutput, StringComparison.Ordinal);
        Assert.True(output.IndexOf("Tagged:", StringComparison.Ordinal) < output.IndexOf("Form:", StringComparison.Ordinal));
        Assert.True(output.IndexOf("Form:", StringComparison.Ordinal) < output.IndexOf("Signatures:", StringComparison.Ordinal));
    }

    /// <summary>
    ///     Test that a document without an interactive form prints no form line.
    /// </summary>
    [Fact]
    public void InfoCommand_Run_NoForm_PrintsNoFormLine()
    {
        // Arrange: a plain document
        using var folder = ScratchDirectory.Create("pdfkit_test_");
        var path = folder.Write("plain.pdf", CreateDocument(1));

        // Act: run the command
        var (output, exitCode) = Run(folder, InfoCommand.Run, path);

        // Assert: nothing about forms
        Assert.Equal(0, exitCode);
        Assert.DoesNotContain("Form:", output, StringComparison.Ordinal);
    }

    /// <summary>
    ///     Test that the language, page label examples, embedded file summary, and PDF/A and PDF/UA identification are
    ///     printed between the form and signature lines, and that a portfolio is reported.
    /// </summary>
    [Fact]
    public void InfoCommand_Run_FeaturesDocument_PrintsLanguageLabelsEmbeddedFilesAndConformance()
    {
        // Arrange: a document with a language, page labels, two attachments, and PDF/A and PDF/UA identification, and a portfolio
        using var folder = ScratchDirectory.Create("pdfkit_test_");
        var path = folder.Write("features.pdf", CreateFeaturesDocument());
        var portfolio = folder.Write("portfolio.pdf", CreateFeaturesDocument(portfolio: true));

        // Act: run the command on both
        var (output, exitCode) = Run(folder, InfoCommand.Run, path);
        var (portfolioOutput, portfolioExit) = Run(folder, InfoCommand.Run, portfolio);

        // Assert: every feature line, with the labels of the first page, the start of each later range, and the last page
        Assert.Equal((0, 0), (exitCode, portfolioExit));
        Assert.Contains("Language: en-US", output, StringComparison.Ordinal);
        Assert.Contains("Page labels: page 1 = \"i\", page 3 = \"1\", page 5 = \"7\"", output, StringComparison.Ordinal);
        Assert.Contains("Embedded files: 2 (1 attachment annotation, 1 in the name tree), portfolio no", output, StringComparison.Ordinal);
        Assert.Contains("PDF/A: PDF/A-2b", output, StringComparison.Ordinal);
        Assert.Contains("PDF/UA: PDF/UA-1", output, StringComparison.Ordinal);
        Assert.Contains("Embedded files: 2 (1 attachment annotation, 1 in the name tree), portfolio yes", portfolioOutput, StringComparison.Ordinal);

        // Assert: the lines follow the tagged line and precede the signature line, in this order
        string[] order = ["Tagged:", "Language:", "Page labels:", "Embedded files:", "PDF/A:", "PDF/UA:", "Signatures:"];
        var positions = order.Select(prefix => output.IndexOf(prefix, StringComparison.Ordinal)).ToList();
        Assert.DoesNotContain(-1, positions);
        Assert.Equal(positions.Order(), positions);
    }

    /// <summary>
    ///     Test that a language with control characters prints on one line with the controls shown as spaces, that
    ///     associated files are counted in their own place, and that a limit that cuts the attachment reading short
    ///     adds "incomplete".
    /// </summary>
    [Fact]
    public void InfoCommand_Run_AdversarialLanguageAndAssociatedFiles_SanitizedCountedAndIncomplete()
    {
        // Arrange: a language holding a line feed and a bell, a catalog that lists the second attachment as an associated
        // file once, and one that lists it 1,001 times (one more than the limit)
        using var folder = ScratchDirectory.Create("pdfkit_test_");
        var language = folder.Write("language.pdf", CreateFeaturesDocument(language: "en\\nGB\\007"));
        var associated = folder.Write("associated.pdf", CreateFeaturesDocument(associatedEntries: 1));
        var many = folder.Write("many.pdf", CreateFeaturesDocument(associatedEntries: 1_001));

        // Act: run the command on the three
        var (languageOutput, languageExit) = Run(folder, InfoCommand.Run, language);
        var (associatedOutput, associatedExit) = Run(folder, InfoCommand.Run, associated);
        var (manyOutput, manyExit) = Run(folder, InfoCommand.Run, many);

        // Assert: the language is one line with spaces in place of the controls
        Assert.Equal((0, 0, 0), (languageExit, associatedExit, manyExit));
        var languageLine = Assert.Single(languageOutput.ReplaceLineEndings("\n").Split('\n'), line => line.StartsWith("Language:", StringComparison.Ordinal));
        Assert.Equal("Language: en GB ", languageLine);
        Assert.DoesNotContain('\a', languageOutput);

        // Assert: the associated file is counted in its own place, and the file reached from three places counts in each
        Assert.Contains("Embedded files: 2 (1 attachment annotation, 1 in the name tree, 1 associated), portfolio no", associatedOutput, StringComparison.Ordinal);
        Assert.DoesNotContain("incomplete", associatedOutput, StringComparison.Ordinal);

        // Assert: past the limit the summary says it is incomplete
        Assert.Contains("Embedded files: 2 (1 attachment annotation, 1 in the name tree, 1 associated), portfolio no, incomplete", manyOutput, StringComparison.Ordinal);
    }

    /// <summary>
    ///     Test that a document without these features prints none of their lines.
    /// </summary>
    [Fact]
    public void InfoCommand_Run_PlainDocument_PrintsNoFeatureLines()
    {
        // Arrange: a plain document
        using var folder = ScratchDirectory.Create("pdfkit_test_");
        var path = folder.Write("plain.pdf", CreateDocument(1));

        // Act: run the command
        var (output, exitCode) = Run(folder, InfoCommand.Run, path);

        // Assert: nothing about language, labels, attachments, or conformance
        Assert.Equal(0, exitCode);
        foreach (var prefix in new[] { "Language:", "Page labels:", "Outline:", "Embedded files:", "PDF/A:", "PDF/UA:" })
        {
            Assert.DoesNotContain(prefix, output, StringComparison.Ordinal);
        }
    }

    /// <summary>
    ///     Test that the page label line gives at most four examples and ends with the last page.
    /// </summary>
    [Fact]
    public void InfoCommand_Run_ManyLabelRanges_ListsFourExamplesEndingWithLastPage()
    {
        // Arrange: eight pages with six label ranges
        using var folder = ScratchDirectory.Create("pdfkit_test_");
        var path = folder.Write(
            "labels.pdf",
            CreateFeaturesDocument(pageLabels: "0 << /S /r >> 1 << /S /D >> 2 << /S /A >> 3 << /S /a >> 4 << /P (X-) /S /D >> 5 << /S /R >>", pageCount: 8));

        // Act: run the command
        var (output, exitCode) = Run(folder, InfoCommand.Run, path);

        // Assert: the first three examples and the last page
        Assert.Equal(0, exitCode);
        Assert.Contains("Page labels: page 1 = \"i\", page 2 = \"1\", page 3 = \"A\", page 8 = \"III\"", output, StringComparison.Ordinal);
    }

    /// <summary>
    ///     Test that a document with an outline prints the number of items and top-level items after the page labels and
    ///     before the embedded files, and that a document without one prints no outline line.
    /// </summary>
    [Fact]
    public void InfoCommand_Run_OutlineDocument_PrintsOutlineSummary()
    {
        // Arrange: a document with a three-item outline (two top-level), and a plain document
        using var folder = ScratchDirectory.Create("pdfkit_test_");
        var path = folder.Write("outline.pdf", CreateFeaturesDocument(outline: true));
        var plain = folder.Write("plain.pdf", CreateDocument(1));

        // Act: run the command on both
        var (output, exitCode) = Run(folder, InfoCommand.Run, path);
        var (plainOutput, plainExit) = Run(folder, InfoCommand.Run, plain);

        // Assert: the summary line between the page labels and the embedded files, and nothing for the plain document
        Assert.Equal((0, 0), (exitCode, plainExit));
        Assert.Contains("Outline: 3 items (2 top-level)", output, StringComparison.Ordinal);
        var positions = new[] { "Page labels:", "Outline:", "Embedded files:" }.Select(prefix => output.IndexOf(prefix, StringComparison.Ordinal)).ToList();
        Assert.DoesNotContain(-1, positions);
        Assert.Equal(positions.Order(), positions);
        Assert.DoesNotContain("Outline:", plainOutput, StringComparison.Ordinal);
    }

    /// <summary>
    ///     Test that the display line reports the page layout, the page mode, and whether the title is shown, only when
    ///     one of them is not the default.
    /// </summary>
    [Fact]
    public void InfoCommand_Run_DisplayDocument_PrintsLayoutModeAndTitle()
    {
        // Arrange: a document that sets all three, one that only asks for the full-screen mode, and a plain document
        using var folder = ScratchDirectory.Create("pdfkit_test_");
        var all = folder.Write("all.pdf", CreateDisplayDocument(PdfPageLayout.OneColumn, PdfPageMode.UseOutlines, true));
        var mode = folder.Write("mode.pdf", CreateDisplayDocument(PdfPageLayout.SinglePage, PdfPageMode.FullScreen, false));
        var defaults = folder.Write("defaults.pdf", CreateDisplayDocument(PdfPageLayout.SinglePage, PdfPageMode.UseNone, false));
        var plain = folder.Write("plain.pdf", CreateDocument(1));

        // Act: run the command on the four
        var (allOutput, allExit) = Run(folder, InfoCommand.Run, all);
        var (modeOutput, modeExit) = Run(folder, InfoCommand.Run, mode);
        var (defaultsOutput, defaultsExit) = Run(folder, InfoCommand.Run, defaults);
        var (plainOutput, plainExit) = Run(folder, InfoCommand.Run, plain);

        // Assert: the settings are on one line, and the defaults (an explicit false title included) print nothing
        Assert.Equal((0, 0, 0, 0), (allExit, modeExit, defaultsExit, plainExit));
        Assert.Contains("Display: page layout OneColumn, page mode UseOutlines, display title yes", allOutput, StringComparison.Ordinal);
        Assert.Contains("Display: page layout SinglePage, page mode FullScreen, display title no", modeOutput, StringComparison.Ordinal);
        Assert.DoesNotContain("Display:", defaultsOutput, StringComparison.Ordinal);
        Assert.DoesNotContain("Display:", plainOutput, StringComparison.Ordinal);
    }

    /// <summary>
    ///     Test that a linearized file is reported as a valid fast web view, that an update appended to it is reported
    ///     as not valid, and that a file that is not linearized prints no line.
    /// </summary>
    [Fact]
    public void InfoCommand_Run_LinearizedDocument_PrintsValidThenNotValid()
    {
        // Arrange: a linearized file, a copy with an incremental update appended, and a plain document
        var bytes = CreateLinearizedDocument();
        byte[] updated;
        using (var document = PdfDocument.Open(bytes))
        {
            document.Info.Title = "Updated";
            updated = document.ToArray(new PdfSaveOptions { Mode = PdfSaveMode.Incremental });
        }

        using var folder = ScratchDirectory.Create("pdfkit_test_");
        var valid = folder.Write("valid.pdf", bytes);
        var stale = folder.Write("stale.pdf", updated);
        var plain = folder.Write("plain.pdf", CreateDocument(1));

        // Act: run the command on the three
        var (validOutput, validExit) = Run(folder, InfoCommand.Run, valid);
        var (staleOutput, staleExit) = Run(folder, InfoCommand.Run, stale);
        var (plainOutput, plainExit) = Run(folder, InfoCommand.Run, plain);

        // Assert: valid, not valid, and nothing
        Assert.Equal((0, 0, 0), (validExit, staleExit, plainExit));
        Assert.Contains("Linearized: yes (valid)", validOutput, StringComparison.Ordinal);
        Assert.Contains("Revisions: 2", validOutput, StringComparison.Ordinal);
        Assert.Contains("Linearized: yes (not valid)", staleOutput, StringComparison.Ordinal);
        Assert.DoesNotContain("Linearized:", plainOutput, StringComparison.Ordinal);
    }

    /// <summary>
    ///     Test that the fonts line counts the fonts and says whether they are all embedded or names the ones that are
    ///     not, and that a document without fonts prints no line.
    /// </summary>
    [Fact]
    public void InfoCommand_Run_FontDocument_PrintsEmbeddingSummary()
    {
        // Arrange: an embedded font only, an embedded font and Helvetica, a PdfKit document in Helvetica, and a document without text
        using var folder = ScratchDirectory.Create("pdfkit_test_");
        var embedded = folder.Write("embedded.pdf", CreateFontDocument(true));
        var mixed = folder.Write("mixed.pdf", CreateFontDocument(true, "Helvetica"));
        var helvetica = folder.Write("helvetica.pdf", CreateDocument(1));
        var none = folder.Write("none.pdf", CreateCleanPdfADocument());

        // Act: run the command on the four
        var (embeddedOutput, embeddedExit) = Run(folder, InfoCommand.Run, embedded);
        var (mixedOutput, mixedExit) = Run(folder, InfoCommand.Run, mixed);
        var (helveticaOutput, helveticaExit) = Run(folder, InfoCommand.Run, helvetica);
        var (noneOutput, noneExit) = Run(folder, InfoCommand.Run, none);

        // Assert: the summaries, and no line when there is no font
        Assert.Equal((0, 0, 0, 0), (embeddedExit, mixedExit, helveticaExit, noneExit));
        Assert.Contains("Fonts: 1 (all embedded)", embeddedOutput, StringComparison.Ordinal);
        Assert.Contains("Fonts: 2 (1 not embedded: Helvetica)", mixedOutput, StringComparison.Ordinal);
        Assert.Contains("Fonts: 1 (1 not embedded: Helvetica)", helveticaOutput, StringComparison.Ordinal);
        Assert.DoesNotContain("Fonts:", noneOutput, StringComparison.Ordinal);
    }

    /// <summary>
    ///     Test that the fonts line names at most five fonts that are not embedded, says how many more there are, and
    ///     shows a name with control characters on one line.
    /// </summary>
    [Fact]
    public void InfoCommand_Run_ManyFontsWithoutProgram_NamesFiveAndSanitizes()
    {
        // Arrange: an embedded font and seven fonts without a font file, the first named with a line feed
        using var folder = ScratchDirectory.Create("pdfkit_test_");
        var path = folder.Write(
            "fonts.pdf",
            CreateFontDocument(true, "Bad#0AName", "Helvetica", "Courier", "Times-Roman", "Symbol", "ZapfDingbats", "Helvetica-Bold"));

        // Act: run the command
        var (output, exitCode) = Run(folder, InfoCommand.Run, path);

        // Assert: eight fonts, seven not embedded, five named, and the name on one line
        Assert.Equal(0, exitCode);
        var line = Assert.Single(output.ReplaceLineEndings("\n").Split('\n'), text => text.StartsWith("Fonts:", StringComparison.Ordinal));
        Assert.Equal("Fonts: 8 (7 not embedded: Bad Name, Helvetica, Courier, Times-Roman, Symbol, and 2 more)", line);
    }

    /// <summary>
    ///     Test that the JavaScript line counts the scripts, says that the count is incomplete when a limit cut the reading
    ///     short, and is not printed for a document without scripts.
    /// </summary>
    [Fact]
    public void InfoCommand_Run_JavaScriptDocument_PrintsScriptCount()
    {
        // Arrange: one script, two chained scripts, 1,001 chained scripts (one over the limit), and a plain document
        using var folder = ScratchDirectory.Create("pdfkit_test_");
        var one = folder.Write("one.pdf", CreateJavaScriptDocument(1));
        var two = folder.Write("two.pdf", CreateJavaScriptDocument(2));
        var many = folder.Write("many.pdf", CreateJavaScriptDocument(1_001));
        var plain = folder.Write("plain.pdf", CreateDocument(1));

        // Act: run the command on the four
        var (oneOutput, oneExit) = Run(folder, InfoCommand.Run, one);
        var (twoOutput, twoExit) = Run(folder, InfoCommand.Run, two);
        var (manyOutput, manyExit) = Run(folder, InfoCommand.Run, many);
        var (plainOutput, plainExit) = Run(folder, InfoCommand.Run, plain);

        // Assert: the counts, the incomplete marker past the limit, and no line without scripts
        Assert.Equal((0, 0, 0, 0), (oneExit, twoExit, manyExit, plainExit));
        Assert.Contains("JavaScript: 1 script\n", oneOutput.ReplaceLineEndings("\n"), StringComparison.Ordinal);
        Assert.Contains("JavaScript: 2 scripts\n", twoOutput.ReplaceLineEndings("\n"), StringComparison.Ordinal);
        Assert.Contains("JavaScript: 1000 scripts, incomplete", manyOutput, StringComparison.Ordinal);
        Assert.DoesNotContain("JavaScript:", plainOutput, StringComparison.Ordinal);
    }

    /// <summary>
    ///     Test that the document property lines follow the embedded files line, are in the order display, linearized,
    ///     fonts, and JavaScript, and precede the signature line.
    /// </summary>
    [Fact]
    public void InfoCommand_Run_DocumentPropertyLines_InDocumentedOrder()
    {
        // Arrange: a linearized file that has a page mode, a title preference, a font without a program, and a script
        using var folder = ScratchDirectory.Create("pdfkit_test_");
        var path = folder.Write(
            "properties.pdf",
            CreateLinearizedDocument(
                "/PageMode /UseOutlines /ViewerPreferences << /DisplayDocTitle true >> /OpenAction 2 0 R",
                "/Resources << /Font << /F1 3 0 R >> >>",
                "<< /Type /Action /S /JavaScript /JS (app.alert(1);) >>",
                "<< /Type /Font /Subtype /Type1 /BaseFont /Helvetica >>"));

        // Act: run the command
        var (output, exitCode) = Run(folder, InfoCommand.Run, path);

        // Assert: every line, in order
        Assert.Equal(0, exitCode);
        Assert.Contains("Display: page layout SinglePage, page mode UseOutlines, display title yes", output, StringComparison.Ordinal);
        Assert.Contains("Linearized: yes (valid)", output, StringComparison.Ordinal);
        Assert.Contains("Fonts: 1 (1 not embedded: Helvetica)", output, StringComparison.Ordinal);
        Assert.Contains("JavaScript: 1 script", output, StringComparison.Ordinal);
        string[] order = ["Tagged:", "Display:", "Linearized:", "Fonts:", "JavaScript:", "Signatures:"];
        var positions = order.Select(prefix => output.IndexOf(prefix, StringComparison.Ordinal)).ToList();
        Assert.DoesNotContain(-1, positions);
        Assert.Equal(positions.Order(), positions);
    }

    /// <summary>
    ///     Test that metadata that cannot be read, or that declares nothing, prints no conformance line and does not
    ///     fail the command.
    /// </summary>
    [Fact]
    public void InfoCommand_Run_UnreadableOrSilentMetadata_PrintsNoConformanceAndSucceeds()
    {
        // Arrange: a document whose metadata is not XML, and one whose metadata declares only PDF/UA
        using var folder = ScratchDirectory.Create("pdfkit_test_");
        var broken = folder.Write("broken.pdf", CreateFeaturesDocument(xmp: "<not xml"));
        var onlyUa = folder.Write(
            "ua.pdf",
            CreateFeaturesDocument(xmp: "<x:xmpmeta xmlns:x=\"adobe:ns:meta/\"><rdf:RDF xmlns:rdf=\"http://www.w3.org/1999/02/22-rdf-syntax-ns#\">" +
                "<rdf:Description rdf:about=\"\" xmlns:pdfuaid=\"http://www.aiim.org/pdfua/ns/id/\"><pdfuaid:part>2</pdfuaid:part></rdf:Description></rdf:RDF></x:xmpmeta>"));

        // Act: run the command on both
        var (brokenOutput, brokenExit) = Run(folder, InfoCommand.Run, broken);
        var (uaOutput, uaExit) = Run(folder, InfoCommand.Run, onlyUa);

        // Assert: the broken metadata prints no conformance, the other only PDF/UA, and the rest of the summary is intact
        Assert.Equal((0, 0), (brokenExit, uaExit));
        Assert.DoesNotContain("PDF/A:", brokenOutput, StringComparison.Ordinal);
        Assert.DoesNotContain("PDF/UA:", brokenOutput, StringComparison.Ordinal);
        Assert.Contains("Signatures: none", brokenOutput, StringComparison.Ordinal);
        Assert.DoesNotContain("PDF/A:", uaOutput, StringComparison.Ordinal);
        Assert.Contains("PDF/UA: PDF/UA-2", uaOutput, StringComparison.Ordinal);
    }

    /// <summary>
    ///     Test that pages of different sizes and rotations get one line per size.
    /// </summary>
    [Fact]
    public void InfoCommand_Run_MixedPageSizes_PrintsOneLinePerSize()
    {
        // Arrange: three pages: Letter, A4 rotated, Letter
        using var folder = ScratchDirectory.Create("pdfkit_test_");
        using (var document = PdfDocument.Create())
        {
            document.AddPage(PdfPageSize.Letter);
            document.AddPage(PdfPageSize.A4).Rotation = 90;
            document.AddPage(PdfPageSize.Letter);
            File.WriteAllBytes(folder.PathOf("mixed.pdf"), document.ToArray());
        }

        // Act: run the command
        var (output, _) = Run(folder, InfoCommand.Run, folder.PathOf("mixed.pdf"));

        // Assert: the Letter pages share a line even though they are not adjacent
        Assert.Contains("Pages: 3", output, StringComparison.Ordinal);
        Assert.Contains("pages 1,3: MediaBox 612 x 792 pt", output, StringComparison.Ordinal);
        Assert.Contains("page 2: MediaBox 595.28 x 841.89 pt, CropBox 595.28 x 841.89 pt, rotation 90", output, StringComparison.Ordinal);
    }

    /// <summary>
    ///     Test that pages whose boxes differ in any coordinate are not grouped, even when the rounded sizes are equal.
    /// </summary>
    [Fact]
    public void InfoCommand_Run_BoxesDifferInOriginOrFraction_PrintsOneLineEach()
    {
        // Arrange: three pages with the same displayed size: one at the origin, one shifted, one 0.001 points wider
        using var folder = ScratchDirectory.Create("pdfkit_test_");
        using (var document = PdfDocument.Create())
        {
            document.AddPage(new PdfRectangle(0, 0, 612, 792));
            document.AddPage(new PdfRectangle(10, 10, 622, 802));
            document.AddPage(new PdfRectangle(0, 0, 612.001, 792));
            document.AddPage(new PdfRectangle(0, 0, 612, 792));
            File.WriteAllBytes(folder.PathOf("boxes.pdf"), document.ToArray());
        }

        // Act: run the command
        var (output, _) = Run(folder, InfoCommand.Run, folder.PathOf("boxes.pdf"));

        // Assert: only the identical pages 1 and 4 share a line
        Assert.Contains("pages 1,4: MediaBox 612 x 792 pt", output, StringComparison.Ordinal);
        Assert.Contains("page 2: MediaBox 612 x 792 pt", output, StringComparison.Ordinal);
        Assert.Contains("page 3: MediaBox 612 x 792 pt", output, StringComparison.Ordinal);
    }

    /// <summary>
    ///     Test that a tagged document is reported as tagged with a usable structure.
    /// </summary>
    [Fact]
    public void InfoCommand_Run_TaggedDocument_ReportsTagged()
    {
        // Arrange: a tagged document
        using var folder = ScratchDirectory.Create("pdfkit_test_");
        var path = folder.Write("tagged.pdf", CreateTaggedDocument());

        // Act: run the command
        var (output, _) = Run(folder, InfoCommand.Run, path);

        // Assert: tagged with a usable structure
        Assert.Contains("Tagged: yes (structure usable: yes", output, StringComparison.Ordinal);
    }

    /// <summary>
    ///     Test that a signed document reports its signature and a tampered one reports it as not intact.
    /// </summary>
    [Fact]
    public void InfoCommand_Run_SignedAndTamperedDocuments_SummarizesSignatures()
    {
        // Arrange: a signed document and a copy with a changed byte
        using var folder = ScratchDirectory.Create("pdfkit_test_");
        var signed = CreateSignedDocument(out _);
        var intactPath = folder.Write("signed.pdf", signed);
        var tamperedPath = folder.Write("tampered.pdf", Tamper(signed));

        // Act: run the command on both
        var (intact, _) = Run(folder, InfoCommand.Run, intactPath);
        var (tampered, _) = Run(folder, InfoCommand.Run, tamperedPath);

        // Assert: the summaries differ in the intact count
        Assert.Contains("Signatures: 1 (intact: 1, not intact: 0)", intact, StringComparison.Ordinal);
        Assert.Contains("Signatures: 1 (intact: 0, not intact: 1)", tampered, StringComparison.Ordinal);
    }

    /// <summary>
    ///     Test that arguments are validated: no file, two files, and an unknown option.
    /// </summary>
    [Fact]
    public void InfoCommand_Run_InvalidArguments_ThrowsArgumentException()
    {
        // Arrange: a context that writes to a log
        using var folder = ScratchDirectory.Create("pdfkit_test_");

        // Act / Assert: each invalid call is an argument error
        Assert.Throws<ArgumentException>(() => Run(folder, InfoCommand.Run));
        Assert.Throws<ArgumentException>(() => Run(folder, InfoCommand.Run, "a.pdf", "b.pdf"));
        Assert.Throws<ArgumentException>(() => Run(folder, InfoCommand.Run, "a.pdf", "--bogus"));
    }

    /// <summary>
    ///     Test that a missing file is an error.
    /// </summary>
    [Fact]
    public void InfoCommand_Run_MissingFile_ThrowsFileNotFoundException()
    {
        // Arrange: a path that does not exist
        using var folder = ScratchDirectory.Create("pdfkit_test_");

        // Act / Assert: the command reports the missing file
        Assert.Throws<FileNotFoundException>(() => Run(folder, InfoCommand.Run, folder.PathOf("missing.pdf")));
    }

    /// <summary>
    ///     Test that an encrypted document reports its algorithm, key length, crypt filters, permissions, and the
    ///     credential that opened it.
    /// </summary>
    /// <param name="fileName">The fixture.</param>
    /// <param name="password">The password; null for none.</param>
    /// <param name="algorithm">The expected algorithm line.</param>
    /// <param name="handler">The expected security handler line.</param>
    /// <param name="filters">The expected crypt filter line.</param>
    /// <param name="openedWith">The expected credential line.</param>
    [Theory]
    [InlineData("encrypted-rc4-40-r2-user-password.pdf", "user-secret", "Algorithm: Rc4 (40-bit key)", "Security handler: Standard (V 1, R 2)", "Crypt filters: strings Rc4, streams Rc4, embedded files Rc4", "Opened with: user password")]
    [InlineData("encrypted-aes128-r4-user-password.pdf", "owner-secret", "Algorithm: Aes128 (128-bit key)", "Security handler: Standard (V 4, R 4)", "Crypt filters: strings AesV2, streams AesV2, embedded files AesV2", "Opened with: owner password")]
    [InlineData("encrypted-aes256-r6-empty-user-password.pdf", null, "Algorithm: Aes256 (256-bit key)", "Security handler: Standard (V 5, R 6)", "Crypt filters: strings AesV3, streams AesV3, embedded files AesV3", "Opened with: empty user password")]
    public void InfoCommand_Run_EncryptedDocument_PrintsEncryptionDetails(
        string fileName,
        string? password,
        string algorithm,
        string handler,
        string filters,
        string openedWith)
    {
        // Arrange: an encrypted fixture on disk
        using var folder = ScratchDirectory.Create("pdfkit_test_");
        var path = folder.Write(fileName, LoadEncryptedFixture(fileName));
        string[] args = password is null ? [path] : [path, "--password", password];

        // Act: run the command with the password
        var (output, exitCode) = Run(folder, InfoCommand.Run, args);

        // Assert: the encryption details are listed below the Encrypted line, and the rest of the summary remains
        Assert.Equal(0, exitCode);
        Assert.Contains("Encrypted: yes", output, StringComparison.Ordinal);
        Assert.Contains($"  {handler}", output, StringComparison.Ordinal);
        Assert.Contains($"  {algorithm}", output, StringComparison.Ordinal);
        Assert.Contains($"  {filters}", output, StringComparison.Ordinal);
        Assert.Contains("  Metadata encrypted: yes", output, StringComparison.Ordinal);
        Assert.Contains("  Permissions: ", output, StringComparison.Ordinal);
        Assert.Contains("(P = ", output, StringComparison.Ordinal);
        Assert.Contains($"  {openedWith}", output, StringComparison.Ordinal);
        Assert.Contains("Revisions: 1", output, StringComparison.Ordinal);
    }

    /// <summary>
    ///     Test that a document that only encrypts its embedded files, with a crypt filter that asks for the password only
    ///     when a file is accessed, opens without a password and the credential line says that none was needed.
    /// </summary>
    [Fact]
    public void InfoCommand_Run_EfOpenDocument_ReportsNoCredential()
    {
        // Arrange: a document whose encryption dictionary has password values that no password matches, and whose
        // embedded-file crypt filter has /AuthEvent /EFOpen; strings and streams use /Identity
        using var folder = ScratchDirectory.Create("pdfkit_test_");
        var path = folder.Write("ef-open.pdf", CreateEfOpenDocument());

        // Act: run the command without a password
        var (output, exitCode) = Run(folder, InfoCommand.Run, path);

        // Assert: the document opened, is encrypted, and the credential is not the empty user password
        Assert.Equal(0, exitCode);
        Assert.Contains("Pages: 1", output, StringComparison.Ordinal);
        Assert.Contains("Encrypted: yes", output, StringComparison.Ordinal);
        Assert.Contains("  Opened with: none (only the embedded files are encrypted; their contents need the password)", output, StringComparison.Ordinal);
        Assert.DoesNotContain("empty user password", output, StringComparison.Ordinal);
    }

    /// <summary>
    ///     Test that a document that is not encrypted prints no encryption details.
    /// </summary>
    [Fact]
    public void InfoCommand_Run_PlainDocument_PrintsNoEncryptionDetails()
    {
        // Arrange: a plain document
        using var folder = ScratchDirectory.Create("pdfkit_test_");
        var path = folder.Write("plain.pdf", CreateDocument(1));

        // Act: run the command
        var (output, _) = Run(folder, InfoCommand.Run, path);

        // Assert: the encrypted line is followed directly by the revisions, with no detail lines
        Assert.Contains($"Encrypted: no{Environment.NewLine}Revisions: 1", output, StringComparison.Ordinal);
        Assert.DoesNotContain("Algorithm:", output, StringComparison.Ordinal);
        Assert.DoesNotContain("Opened with:", output, StringComparison.Ordinal);
    }

    /// <summary>
    ///     Creates a small document whose encryption dictionary has password values that no password matches, with strings
    ///     and streams in the clear (<c>/Identity</c>) and an embedded-file crypt filter that asks for the password only
    ///     when a file is accessed (<c>/AuthEvent /EFOpen</c>).
    /// </summary>
    /// <returns>The file bytes.</returns>
    private static byte[] CreateEfOpenDocument()
    {
        // The values only need the lengths of an AES-256 (revision 6) dictionary: 48-byte /O and /U, 32-byte /OE and /UE
        static string Zeros(int bytes) => new('0', bytes * 2);
        string[] bodies =
        [
            "<< /Type /Catalog /Pages 2 0 R >>",
            "<< /Type /Pages /Kids [3 0 R] /Count 1 /MediaBox [0 0 200 50] >>",
            "<< /Type /Page /Parent 2 0 R >>",
            $"<< /Filter /Standard /V 5 /R 6 /Length 256 /O <{Zeros(48)}> /U <{Zeros(48)}> /OE <{Zeros(32)}> /UE <{Zeros(32)}> " +
            $"/P -3904 /Perms <{Zeros(16)}> /CF << /StdCF << /CFM /AESV3 /Length 32 /AuthEvent /EFOpen >> >> /StmF /Identity /StrF /Identity /EFF /StdCF >>",
        ];

        // Write the objects, then a classic table that records their offsets
        var text = new StringBuilder("%PDF-2.0\n");
        var offsets = new List<int>();
        for (var index = 0; index < bodies.Length; index++)
        {
            offsets.Add(text.Length);
            text.Append(CultureInfo.InvariantCulture, $"{index + 1} 0 obj\n{bodies[index]}\nendobj\n");
        }

        var table = text.Length;
        text.Append(CultureInfo.InvariantCulture, $"xref\n0 {bodies.Length + 1}\n0000000000 65535 f \n");
        foreach (var offset in offsets)
        {
            text.Append(CultureInfo.InvariantCulture, $"{offset:D10} 00000 n \n");
        }

        text.Append(CultureInfo.InvariantCulture, $"trailer\n<< /Size {bodies.Length + 1} /Root 1 0 R /Encrypt 4 0 R /ID [<00112233445566778899AABBCCDDEEFF> <00112233445566778899AABBCCDDEEFF>] >>\nstartxref\n{table}\n%%EOF\n");
        return Encoding.ASCII.GetBytes(text.ToString());
    }
}
