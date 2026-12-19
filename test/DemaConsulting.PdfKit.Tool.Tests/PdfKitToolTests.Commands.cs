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
using DemaConsulting.PdfKit.Tool.Tests.Commands;
using static DemaConsulting.PdfKit.Tool.Tests.Commands.CommandTestSupport;

namespace DemaConsulting.PdfKit.Tool.Tests;

/// <summary>
///     System-level integration tests of the PDF commands, run through the built tool DLL.
/// </summary>
public partial class PdfKitToolTests
{
    /// <summary>
    ///     Runs the tool DLL with arguments in a folder.
    /// </summary>
    /// <param name="folder">The working folder.</param>
    /// <param name="output">Receives the standard output and standard error.</param>
    /// <param name="args">The arguments of the tool.</param>
    /// <returns>The exit code.</returns>
    private int RunTool(ScratchDirectory folder, out string output, params string[] args) =>
        Runner.RunInDirectory(out output, folder.Path, "dotnet", [_dllPath, .. args]);

    /// <summary>
    ///     Test that the info command prints the summary of a file.
    /// </summary>
    [Fact]
    public void PdfKitTool_InfoCommand_File_PrintsSummary()
    {
        // Arrange: a two-page file with a title
        using var folder = ScratchDirectory.Create("pdfkit_test_");
        folder.Write("a.pdf", CreateDocument(2, "System test"));

        // Act: run the info command
        var exitCode = RunTool(folder, out var output, "info", "a.pdf");

        // Assert: the summary has no banner and shows the pages and the title
        Assert.Equal(0, exitCode);
        Assert.DoesNotContain("Copyright", output, StringComparison.Ordinal);
        Assert.Contains("Pages: 2", output, StringComparison.Ordinal);
        Assert.Contains("Title: System test", output, StringComparison.Ordinal);
    }

    /// <summary>
    ///     Test that the info command prints the encryption details of an encrypted file and no details for a
    ///     decrypted copy of it.
    /// </summary>
    [Fact]
    public void PdfKitTool_InfoCommand_EncryptedFile_PrintsEncryptionDetails()
    {
        // Arrange: an AES-128 encrypted file
        using var folder = ScratchDirectory.Create("pdfkit_test_");
        folder.Write("secret.pdf", LoadEncryptedFixture("encrypted-aes128-r4-user-password.pdf"));

        // Act: run info with the owner password, decrypt a copy, and run info on the copy
        var infoExit = RunTool(folder, out var output, "info", "secret.pdf", "--password", "owner-secret");
        var decryptExit = RunTool(folder, out _, "decrypt", "secret.pdf", "-o", "plain.pdf", "--password", "owner-secret");
        var copyExit = RunTool(folder, out var copy, "info", "plain.pdf");

        // Assert: the details name the algorithm and the owner credential; the copy is not encrypted
        Assert.Equal(0, infoExit);
        Assert.Equal(0, decryptExit);
        Assert.Equal(0, copyExit);
        Assert.Contains("Encrypted: yes", output, StringComparison.Ordinal);
        Assert.Contains("Algorithm: Aes128 (128-bit key)", output, StringComparison.Ordinal);
        Assert.Contains("Opened with: owner password", output, StringComparison.Ordinal);
        Assert.Contains("Encrypted: no", copy, StringComparison.Ordinal);
        Assert.DoesNotContain("Algorithm:", copy, StringComparison.Ordinal);
    }
    /// <summary>
    ///     Test that the text command prints the text of the selected pages.
    /// </summary>
    [Fact]
    public void PdfKitTool_TextCommand_PageRange_PrintsSelectedPages()
    {
        // Arrange: a three-page file
        using var folder = ScratchDirectory.Create("pdfkit_test_");
        folder.Write("a.pdf", CreateDocument(3));

        // Act: print pages 2 to the end, in reading order and raw
        var readingExit = RunTool(folder, out var reading, "text", "a.pdf", "--pages", "2-");
        var rawExit = RunTool(folder, out var raw, "text", "a.pdf", "--pages", "2-", "--raw");

        // Assert: pages 2 and 3 only, with their separators, in both modes
        Assert.Equal(0, readingExit);
        Assert.Equal(0, rawExit);
        foreach (var text in new[] { reading, raw })
        {
            Assert.Contains("--- Page 2 ---", text, StringComparison.Ordinal);
            Assert.Contains("Sample page 3", text, StringComparison.Ordinal);
            Assert.DoesNotContain("Sample page 1", text, StringComparison.Ordinal);
        }
    }

    /// <summary>
    ///     Test that the text command decodes Japanese text of a font with a predefined CMap and no ToUnicode map out of
    ///     the box, because the tool carries the CJK package, and reports no unmapped glyphs.
    /// </summary>
    [Fact]
    public void PdfKitTool_TextCommand_CjkPredefinedCMap_DecodesTextWithoutSetup()
    {
        // Arrange: a page showing 日本語 in Shift-JIS through the predefined CMap 90ms-RKSJ-H
        using var folder = ScratchDirectory.Create("pdfkit_test_");
        folder.Write("cjk.pdf", CreateCjkDocument());

        // Act: print the text with the issues
        var exitCode = RunTool(folder, out var output, "text", "cjk.pdf", "--show-issues");

        // Assert: the text is decoded and nothing is reported as unmapped
        Assert.Equal(0, exitCode);
        Assert.Contains("日本語", output, StringComparison.Ordinal);
        Assert.DoesNotContain("no Unicode mapping", output, StringComparison.Ordinal);
    }

    /// <summary>
    ///     Test that the text command decodes Simplified Chinese and Korean text of fonts with predefined CMaps and no
    ///     ToUnicode map, and the text of an Identity-H font of an Adobe collection, out of the box, with nothing
    ///     reported as unmapped.
    /// </summary>
    [Fact]
    public void PdfKitTool_TextCommand_CjkChineseKoreanAndCollection_DecodesTextWithoutSetup()
    {
        // Arrange: 中文 in GBK through GBK-EUC-H, 한국어 in UHC through KSCms-UHC-H, and the CIDs 843 and 845 of
        // Adobe-Japan1 (the hiragana あ and い) through Identity-H
        using var folder = ScratchDirectory.Create("pdfkit_test_");
        folder.Write("chinese.pdf", CreateCjkDocument("GBK-EUC-H", "GB1", "D6D0CEC4"));
        folder.Write("korean.pdf", CreateCjkDocument("KSCms-UHC-H", "Korea1", "C7D1B1B9BEEE"));
        folder.Write("collection.pdf", CreateCjkDocument("Identity-H", "Japan1", "034B034D"));

        // Act: print the text of each with the issues
        var chineseExit = RunTool(folder, out var chinese, "text", "chinese.pdf", "--show-issues");
        var koreanExit = RunTool(folder, out var korean, "text", "korean.pdf", "--show-issues");
        var collectionExit = RunTool(folder, out var collection, "text", "collection.pdf", "--show-issues");

        // Assert: the text of each is decoded and nothing is reported as unmapped
        Assert.Equal((0, 0, 0), (chineseExit, koreanExit, collectionExit));
        Assert.Contains("中文", chinese, StringComparison.Ordinal);
        Assert.Contains("한국어", korean, StringComparison.Ordinal);
        Assert.Contains("あい", collection, StringComparison.Ordinal);
        foreach (var output in new[] { chinese, korean, collection })
        {
            Assert.DoesNotContain("no Unicode mapping", output, StringComparison.Ordinal);
        }
    }

    /// <summary>
    ///     Test that the text command with --show-issues reports the issues of a damaged page and the glyphs without
    ///     Unicode text, still prints the text, and does not fail the run.
    /// </summary>
    [Fact]
    public void PdfKitTool_TextCommand_ShowIssues_ReportsMalformedPage()
    {
        // Arrange: a page with an unknown operator and three glyphs of a CID font without ToUnicode
        using var folder = ScratchDirectory.Create("pdfkit_test_");
        folder.Write("issues.pdf", CreateIssuesDocument());

        // Act: print the text with and without the option
        var plainExit = RunTool(folder, out var plain, "text", "issues.pdf");
        var issuesExit = RunTool(folder, out var issues, "text", "issues.pdf", "--show-issues");

        // Assert: no failure either way; the option adds the warnings and nothing else
        Assert.Equal((0, 0), (plainExit, issuesExit));
        Assert.Contains("--- Page 1 ---", issues, StringComparison.Ordinal);
        Assert.Contains("Readable text", issues, StringComparison.Ordinal);
        Assert.Contains("page 1: [Warning] ContentOperation:", issues, StringComparison.Ordinal);
        Assert.Contains("page 1: 3 glyphs had no Unicode mapping", issues, StringComparison.Ordinal);
        Assert.DoesNotContain("[Warning]", plain, StringComparison.Ordinal);
    }

    /// <summary>
    ///     Test that the text command's hidden option keeps, marks, or leaves out text a reader cannot see, through the
    ///     built tool, and warns about the page when it is marked or excluded.
    /// </summary>
    [Fact]
    public void PdfKitTool_TextCommand_Hidden_IncludesMarksOrExcludesInvisibleText()
    {
        // Arrange: a page with a visible line and an invisible text layer line
        using var folder = ScratchDirectory.Create("pdfkit_test_");
        folder.Write("hidden.pdf", CreateHiddenTextDocument());

        // Act: print the text by default, marked, and excluded, and with an invalid value
        var plainExit = RunTool(folder, out var plain, "text", "hidden.pdf");
        var markExit = RunTool(folder, out var marked, "text", "hidden.pdf", "--hidden", "mark");
        var excludeExit = RunTool(folder, out var excluded, "text", "hidden.pdf", "--hidden", "exclude");
        var invalidExit = RunTool(folder, out var invalid, "text", "hidden.pdf", "--hidden", "drop");

        // Assert: the default prints everything without a warning
        Assert.Equal((0, 0, 0), (plainExit, markExit, excludeExit));
        Assert.Contains("Secret instructions", plain, StringComparison.Ordinal);
        Assert.DoesNotContain("hidden glyph", plain, StringComparison.Ordinal);

        // Assert: mark wraps the hidden text and warns; exclude leaves it out and warns
        Assert.Contains("[hidden: Secret instructions]", marked, StringComparison.Ordinal);
        Assert.Contains("page 1: 19 hidden glyphs (invisible render mode: 19)", marked, StringComparison.Ordinal);
        Assert.DoesNotContain("Secret", excluded, StringComparison.Ordinal);
        Assert.Contains("page 1: 19 hidden glyphs", excluded, StringComparison.Ordinal);

        // Assert: an invalid value is an argument error with exit code 1
        Assert.Equal(1, invalidExit);
        Assert.Contains("include, mark, or exclude", invalid, StringComparison.Ordinal);
    }

    /// <summary>
    ///     Test that the text command's hidden option names the heuristic reasons: text of the page's white, text under
    ///     a later opaque rectangle, and text below the minimum size are marked and counted.
    /// </summary>
    [Fact]
    public void PdfKitTool_TextCommand_Hidden_NamesHeuristicReasons()
    {
        // Arrange: a visible line, white text on the white page, text covered by a rectangle, and text of half a point
        using var folder = ScratchDirectory.Create("pdfkit_test_");
        folder.Write(
            "painted.pdf",
            CreateHiddenTextDocument(
                "BT /F1 12 Tf 72 700 Td (Visible words) Tj 1 g 0 -80 Td (white) Tj ET " +
                "0 g BT /F1 12 Tf 72 500 Td (covered) Tj ET 1 g 60 490 100 30 re f " +
                "0 g BT /F1 0.5 Tf 72 400 Td (tiny) Tj ET"));

        // Act: print the text marked
        var markExit = RunTool(folder, out var marked, "text", "painted.pdf", "--hidden", "mark");

        // Assert: the three kinds are named with their counts
        Assert.Equal(0, markExit);
        Assert.Contains("[hidden: white]", marked, StringComparison.Ordinal);
        Assert.Contains("page 1: 16 hidden glyphs (same color as the background: 5, covered by later content: 7, below the minimum size: 4)", marked, StringComparison.Ordinal);
    }

    /// <summary>
    ///     Test that the text command's hidden option evaluates blend modes: white text under Multiply is named as the
    ///     color of the background (hidden), and text under an unknown blend mode is reported as undetermined, not hidden,
    ///     and is not wrapped.
    /// </summary>
    [Fact]
    public void PdfKitTool_TextCommand_Hidden_NamesBlendModeReasons()
    {
        // Arrange: a visible line, white text under Multiply, and black text under an unknown blend mode
        using var folder = ScratchDirectory.Create("pdfkit_test_");
        folder.Write(
            "blend.pdf",
            CreateHiddenTextDocument(
                "BT /F1 12 Tf 72 700 Td (Visible words) Tj ET /Mul gs BT /F1 12 Tf 1 g 72 620 Td (white) Tj ET " +
                "/Bog gs BT /F1 12 Tf 0 g 72 540 Td (maybe) Tj ET",
                "/Mul << /BM /Multiply >> /Bog << /BM /Bogus >>"));

        // Act: print the text marked
        var markExit = RunTool(folder, out var marked, "text", "blend.pdf", "--hidden", "mark");

        // Assert: the hidden reason is named, and the unevaluated blend mode is an undetermined line
        Assert.Equal(0, markExit);
        Assert.Contains("[hidden: white]", marked, StringComparison.Ordinal);
        Assert.DoesNotContain("[hidden: maybe]", marked, StringComparison.Ordinal);
        Assert.Contains("page 1: 5 hidden glyphs (same color as the background: 5)", marked, StringComparison.Ordinal);
        Assert.Contains("page 1: 5 glyphs with undetermined visibility (blend mode not evaluated: 5); render the page to check", marked, StringComparison.Ordinal);
    }

    /// <summary>
    ///     Test that through the built tool, soft-masked text (hidden in 0.1.0-beta.11) is undetermined: it is printed by
    ///     every handling without a hidden mark, and the page gets the undetermined line when marked or excluded.
    /// </summary>
    [Fact]
    public void PdfKitTool_TextCommand_Hidden_SoftMaskedTextIsUndeterminedNotHidden()
    {
        // Arrange: a visible line and a soft-masked line
        using var folder = ScratchDirectory.Create("pdfkit_test_");
        folder.Write("masked.pdf", CreateHiddenTextDocument("BT /F1 12 Tf 72 700 Td (Visible words) Tj ET q /Mask gs BT /F1 12 Tf 0 g 72 620 Td (masked) Tj ET Q", softMask: true));

        // Act: print the text by default, marked, and excluded
        var plainExit = RunTool(folder, out var plain, "text", "masked.pdf");
        var markExit = RunTool(folder, out var marked, "text", "masked.pdf", "--hidden", "mark");
        var excludeExit = RunTool(folder, out var excluded, "text", "masked.pdf", "--hidden", "exclude");

        // Assert: every handling prints the soft-masked text; none wraps it or calls it hidden
        Assert.Equal((0, 0, 0), (plainExit, markExit, excludeExit));
        foreach (var output in new[] { plain, marked, excluded })
        {
            Assert.Contains("masked", output, StringComparison.Ordinal);
            Assert.DoesNotContain("[hidden:", output, StringComparison.Ordinal);
            Assert.DoesNotContain("hidden glyph", output, StringComparison.Ordinal);
        }

        // Assert: only mark and exclude add the undetermined line
        Assert.DoesNotContain("undetermined", plain, StringComparison.Ordinal);
        Assert.Contains("page 1: 6 glyphs with undetermined visibility (soft masked: 6); render the page to check", marked, StringComparison.Ordinal);
        Assert.Contains("page 1: 6 glyphs with undetermined visibility (soft masked: 6); render the page to check", excluded, StringComparison.Ordinal);
    }

    /// <summary>
    ///     Test that the text command's hidden option names the reasons of the stricter heuristics: light gray text of low
    ///     contrast and text squeezed to a sliver by a horizontal scaling.
    /// </summary>
    [Fact]
    public void PdfKitTool_TextCommand_Hidden_NamesLowContrastAndSliverReasons()
    {
        // Arrange: a visible line, light gray text, and a sliver at 1 Tz
        using var folder = ScratchDirectory.Create("pdfkit_test_");
        folder.Write(
            "strict.pdf",
            CreateHiddenTextDocument(
                "BT /F1 12 Tf 72 700 Td (Visible words) Tj 0.96 g 0 -80 Td (pale) Tj 0 g 1 Tz 0 -80 Td (sliver) Tj ET"));

        // Act: print the text marked
        var markExit = RunTool(folder, out var marked, "text", "strict.pdf", "--hidden", "mark");

        // Assert: the reasons are named with their counts
        Assert.Equal(0, markExit);
        Assert.Contains("[hidden: pale]", marked, StringComparison.Ordinal);
        Assert.Contains("page 1: 10 hidden glyphs (below the minimum size: 6, low contrast with the background: 4)", marked, StringComparison.Ordinal);
    }

    /// <summary>
    ///     Test that the info command reports the language, page labels, embedded files, and PDF/A and PDF/UA
    ///     identification of a file through the built tool, and prints none of them for a plain file.
    /// </summary>
    [Fact]
    public void PdfKitTool_InfoCommand_DocumentFeatures_PrintsLanguageLabelsAttachmentsAndConformance()
    {
        // Arrange: a file with the features, and a plain file
        using var folder = ScratchDirectory.Create("pdfkit_test_");
        folder.Write("features.pdf", CreateFeaturesDocument());
        folder.Write("plain.pdf", CreateDocument(1));

        // Act: run the info command on both
        var featuresExit = RunTool(folder, out var features, "info", "features.pdf");
        var plainExit = RunTool(folder, out var plain, "info", "plain.pdf");

        // Assert: the features are reported for the first file only
        Assert.Equal((0, 0), (featuresExit, plainExit));
        Assert.Contains("Language: en-US", features, StringComparison.Ordinal);
        Assert.Contains("Page labels: page 1 = \"i\", page 3 = \"1\", page 5 = \"7\"", features, StringComparison.Ordinal);
        Assert.Contains("Embedded files: 2 (1 attachment annotation, 1 in the name tree), portfolio no", features, StringComparison.Ordinal);
        Assert.Contains("PDF/A: PDF/A-2b", features, StringComparison.Ordinal);
        Assert.Contains("PDF/UA: PDF/UA-1", features, StringComparison.Ordinal);
        Assert.DoesNotContain("Embedded files:", plain, StringComparison.Ordinal);
        Assert.DoesNotContain("PDF/A:", plain, StringComparison.Ordinal);
    }

    /// <summary>
    ///     Test that the info command reports how a viewer opens a file, whether it is linearized, the fonts it uses and
    ///     whether they are embedded, and the JavaScript it carries, through the built tool, and prints none of them for
    ///     a file without these properties.
    /// </summary>
    [Fact]
    public void PdfKitTool_InfoCommand_DocumentProperties_PrintsDisplayLinearizationFontsAndJavaScript()
    {
        // Arrange: a linearized file with the properties, a file with an embedded and a standard font, and a file without text
        using var folder = ScratchDirectory.Create("pdfkit_test_");
        folder.Write(
            "properties.pdf",
            CreateLinearizedDocument(
                "/PageLayout /TwoPageLeft /PageMode /UseOutlines /ViewerPreferences << /DisplayDocTitle true >> /OpenAction 2 0 R",
                "/Resources << /Font << /F1 3 0 R >> >>",
                "<< /Type /Action /S /JavaScript /JS (app.alert(1);) >>",
                "<< /Type /Font /Subtype /Type1 /BaseFont /Helvetica >>"));
        folder.Write("fonts.pdf", CreateFontDocument(true, "Courier"));
        folder.Write("none.pdf", CreateCleanPdfADocument());

        // Act: run the info command on the three
        var propertiesExit = RunTool(folder, out var properties, "info", "properties.pdf");
        var fontsExit = RunTool(folder, out var fonts, "info", "fonts.pdf");
        var noneExit = RunTool(folder, out var none, "info", "none.pdf");

        // Assert: every property is reported for the first file
        Assert.Equal((0, 0, 0), (propertiesExit, fontsExit, noneExit));
        Assert.Contains("Display: page layout TwoPageLeft, page mode UseOutlines, display title yes", properties, StringComparison.Ordinal);
        Assert.Contains("Linearized: yes (valid)", properties, StringComparison.Ordinal);
        Assert.Contains("Fonts: 1 (1 not embedded: Helvetica)", properties, StringComparison.Ordinal);
        Assert.Contains("JavaScript: 1 script", properties, StringComparison.Ordinal);

        // Assert: the fonts are reported for the second file, and nothing for the third
        Assert.Contains("Fonts: 2 (1 not embedded: Courier)", fonts, StringComparison.Ordinal);
        foreach (var prefix in new[] { "Display:", "Linearized:", "Fonts:", "JavaScript:" })
        {
            Assert.DoesNotContain(prefix, none, StringComparison.Ordinal);
        }
    }

    /// <summary>
    ///     Test that the info command summarizes the optional content (layers) of a file, through the built tool, and
    ///     prints nothing about layers for a file without any.
    /// </summary>
    [Fact]
    public void PdfKitTool_InfoCommand_OptionalContent_PrintsLayerSummary()
    {
        // Arrange: a file with a layer that is off by default, and a plain file
        using var folder = ScratchDirectory.Create("pdfkit_test_");
        folder.Write("layers.pdf", CreateOptionalContentDocument());
        folder.Write("plain.pdf", CreateDocument(1));

        // Act: run the info command on both
        var layersExit = RunTool(folder, out var layers, "info", "layers.pdf");
        var plainExit = RunTool(folder, out var plain, "info", "plain.pdf");

        // Assert: the layers are summarized for the first file only
        Assert.Equal((0, 0), (layersExit, plainExit));
        Assert.Contains("Optional content: 2 groups (1 off by default)", layers, StringComparison.Ordinal);
        Assert.Contains("Hidden layer (off by default; intent View; print ON)", layers, StringComparison.Ordinal);
        Assert.DoesNotContain("Optional content", plain, StringComparison.Ordinal);
    }

    /// <summary>
    ///     Test that the info and text commands report a filled form through the built tool: the form summary, no
    ///     annotation text by default, and the labeled answers with the annotations option.
    /// </summary>
    [Fact]
    public void PdfKitTool_Commands_InfoAndTextOnFilledForm_ReportFieldsAndAnnotationText()
    {
        // Arrange: a filled form and a plain file
        using var folder = ScratchDirectory.Create("pdfkit_test_");
        folder.Write("form.pdf", CreateFormDocument());
        folder.Write("plain.pdf", CreateDocument(1));

        // Act: run the commands
        var infoExit = RunTool(folder, out var info, "info", "form.pdf");
        var plainInfoExit = RunTool(folder, out var plainInfo, "info", "plain.pdf");
        var defaultExit = RunTool(folder, out var defaultText, "text", "form.pdf");
        var annotationsExit = RunTool(folder, out var annotations, "text", "form.pdf", "--annotations", "widgets");
        var invalidExit = RunTool(folder, out var invalid, "text", "form.pdf", "--annotations", "drop");

        // Assert: the summary is printed for the form only
        Assert.Equal((0, 0, 0, 0), (infoExit, plainInfoExit, defaultExit, annotationsExit));
        Assert.Contains("Form: 5 fields (4 filled, 0 signed), NeedAppearances no", info, StringComparison.Ordinal);
        Assert.DoesNotContain("Form:", plainInfo, StringComparison.Ordinal);

        // Assert: the answers are in the text only with the option, labeled with the field name
        Assert.DoesNotContain("Ada Lovelace", defaultText, StringComparison.Ordinal);
        Assert.Contains("[field name] Ada Lovelace", annotations, StringComparison.Ordinal);
        Assert.DoesNotContain("hunter2", annotations, StringComparison.Ordinal);

        // Assert: an invalid value is an argument error with exit code 1
        Assert.Equal(1, invalidExit);
        Assert.Contains("widgets, freetext, stamps, others, or all", invalid, StringComparison.Ordinal);
    }

    /// <summary>
    ///     Test that the structure command prints the tag tree of a tagged file.
    /// </summary>
    [Fact]
    public void PdfKitTool_StructureCommand_TaggedFile_PrintsTagTree()
    {
        // Arrange: a tagged file
        using var folder = ScratchDirectory.Create("pdfkit_test_");
        folder.Write("tagged.pdf", CreateTaggedDocument());

        // Act: run the structure command
        var exitCode = RunTool(folder, out var output, "structure", "tagged.pdf");

        // Assert: the tree shows the heading and its text
        Assert.Equal(0, exitCode);
        Assert.Contains("H1  \"Tagged heading\"", output, StringComparison.Ordinal);
    }

    /// <summary>
    ///     Test that merge and pages write files that the other commands can read.
    /// </summary>
    [Fact]
    public void PdfKitTool_ModifyCommands_MergeAndPages_WriteNewFiles()
    {
        // Arrange: two files
        using var folder = ScratchDirectory.Create("pdfkit_test_");
        folder.Write("a.pdf", CreateDocument(3));
        folder.Write("b.pdf", CreateDocument(2));

        // Act: merge, delete one page, rotate one page, and set a title
        var merge = RunTool(folder, out _, "merge", "-o", "merged.pdf", "a.pdf", "b.pdf:2");
        var delete = RunTool(folder, out _, "pages", "merged.pdf", "-o", "deleted.pdf", "--delete", "1");
        var rotate = RunTool(folder, out _, "pages", "deleted.pdf", "-o", "rotated.pdf", "--rotate", "90:1");
        var title = RunTool(folder, out _, "metadata", "rotated.pdf", "-o", "final.pdf", "--set", "Title=Final");
        var exitCode = RunTool(folder, out var info, "info", "final.pdf");

        // Assert: all steps succeeded; the final file has 3 pages (3 + 1 - 1), a rotated first page, and the title
        Assert.Equal([0, 0, 0, 0, 0], [merge, delete, rotate, title, exitCode]);
        Assert.Contains("Pages: 3", info, StringComparison.Ordinal);
        Assert.Contains("rotation 90", info, StringComparison.Ordinal);
        Assert.Contains("Title: Final", info, StringComparison.Ordinal);
    }

    /// <summary>
    ///     Test that merge and pages carry bookmarks, form fields, and tag structure with the pages.
    /// </summary>
    [Fact]
    public void PdfKitTool_MergeAndPages_BookmarksFieldsAndStructure_FollowPages()
    {
        // Arrange: a two-page file with bookmarks and fields, and a tagged file
        using var folder = ScratchDirectory.Create("pdfkit_test_");
        folder.Write("a.pdf", CreateFeatureDocument(2));
        folder.Write("tagged.pdf", CreateTaggedDocument());

        // Act: merge the file twice, select pages from the merge, delete a page, and merge a tagged file with and
        // without its structure
        var merge = RunTool(folder, out _, "merge", "-o", "merged.pdf", "a.pdf", "a.pdf");
        var select = RunTool(folder, out _, "pages", "merged.pdf", "-o", "selected.pdf", "--select", "4,1");
        var delete = RunTool(folder, out _, "pages", "merged.pdf", "-o", "deleted.pdf", "--delete", "1-2");
        var tagged = RunTool(folder, out _, "merge", "-o", "tagged-out.pdf", "tagged.pdf");
        var plain = RunTool(folder, out _, "merge", "-o", "plain-out.pdf", "tagged.pdf", "--no-structure");

        // Assert: every step succeeded and the features followed the pages
        Assert.Equal([0, 0, 0, 0, 0], [merge, select, delete, tagged, plain]);
        AssertFeatures(
            folder.PathOf("merged.pdf"),
            ["Chapter 1", "Chapter 2", "Chapter 1", "Chapter 2"],
            ["Field 1", "Field 2", "Field 1_2", "Field 2_2"]);
        AssertFeatures(folder.PathOf("selected.pdf"), ["Chapter 1", "Chapter 2"], ["Field 2_2", "Field 1"]);
        AssertFeatures(folder.PathOf("deleted.pdf"), ["Chapter 1", "Chapter 2"], ["Field 1_2", "Field 2_2"]);
        Assert.Equal(["Tagged heading", "Tagged paragraph text"], ReadTaggedText(folder.PathOf("tagged-out.pdf")));
        Assert.Empty(ReadTaggedText(folder.PathOf("plain-out.pdf")));
    }

    /// <summary>
    ///     Test that a command never overwrites its input.
    /// </summary>
    [Fact]
    public void PdfKitTool_ModifyCommands_OutputIsInput_RefusesAndKeepsInput()
    {
        // Arrange: a file
        using var folder = ScratchDirectory.Create("pdfkit_test_");
        var path = folder.Write("a.pdf", CreateDocument(2));
        var original = File.ReadAllBytes(path);

        // Act: ask for the input as the output of each modifying command
        var exitCodes = new[]
        {
            RunTool(folder, out var pagesOutput, "pages", "a.pdf", "-o", "a.pdf", "--delete", "1"),
            RunTool(folder, out _, "merge", "-o", "a.pdf", "a.pdf"),
            RunTool(folder, out _, "metadata", "a.pdf", "-o", "a.pdf", "--set", "Title=x"),
            RunTool(folder, out _, "decrypt", "a.pdf", "-o", "a.pdf")
        };

        // Assert: every command failed with exit code 1, said why, and left the file unchanged
        Assert.All(exitCodes, code => Assert.Equal(1, code));
        Assert.Contains("is the input file", pagesOutput, StringComparison.Ordinal);
        Assert.Equal(original, File.ReadAllBytes(path));
    }

    /// <summary>
    ///     Test that the log file never replaces a file the command reads or writes, however the command names it.
    /// </summary>
    [Fact]
    public void PdfKitTool_LogFlag_NamesFileOfCommand_RefusesAndKeepsFile()
    {
        // Arrange: a PDF, an XMP input file, and a certificate, each of which the log must not replace
        using var folder = ScratchDirectory.Create("pdfkit_test_");
        var path = folder.Write("a.pdf", CreateDocument(2));
        var original = File.ReadAllBytes(path);
        File.WriteAllText(folder.PathOf("in.xml"), "<x/>");
        File.WriteAllBytes(folder.PathOf("root.cer"), [1, 2, 3]);

        // Act: name a file of the command as the log, as the input, the output, a ranged input, a spelling of the
        // input, the XMP input, and the trust file
        string[][] runs =
        {
            ["merge", "-o", "result.pdf", "a.pdf", "--log", "a.pdf"],
            ["merge", "--log", "a.pdf", "-o", "result.pdf", "a.pdf:1"],
            ["merge", "-o", "result.pdf", "a.pdf", "--log", "sub/../a.pdf"],
            ["pages", "a.pdf", "-o", "result.pdf", "--delete", "1", "--log", "a.pdf"],
            ["metadata", "a.pdf", "--log", "a.pdf"],
            ["metadata", "a.pdf", "-o", "result.pdf", "--xmp", "in.xml", "--log", "in.xml"],
            ["decrypt", "a.pdf", "-o", "result.pdf", "--log", "a.pdf"],
            ["decrypt", "a.pdf", "-o", "result.pdf", "--log", "result.pdf"],
            ["info", "--log", "a.pdf", "a.pdf"],
            ["text", "a.pdf", "--log", "a.pdf"],
            ["verify", "a.pdf", "--trust", "root.cer", "--log", "root.cer"]
        };
        var results = runs.Select(args => (ExitCode: RunTool(folder, out var output, args), Output: output)).ToList();

        // Assert: every run failed with exit code 1 and said why, and nothing was created, replaced, or emptied
        Assert.All(results, result =>
        {
            Assert.Equal(1, result.ExitCode);
            Assert.Contains("Error: The log file", result.Output, StringComparison.Ordinal);
        });
        Assert.Equal(original, File.ReadAllBytes(path));
        Assert.Equal("<x/>", File.ReadAllText(folder.PathOf("in.xml")));
        Assert.Equal<byte>([1, 2, 3], File.ReadAllBytes(folder.PathOf("root.cer")));
        Assert.False(File.Exists(folder.PathOf("result.pdf")));
    }

    /// <summary>
    ///     Test that decrypt writes a copy of the file.
    /// </summary>
    [Fact]
    public void PdfKitTool_DecryptCommand_File_WritesCopy()
    {
        // Arrange: a file
        using var folder = ScratchDirectory.Create("pdfkit_test_");
        folder.Write("a.pdf", CreateDocument(1));

        // Act: decrypt it
        var exitCode = RunTool(folder, out var output, "decrypt", "a.pdf", "-o", "copy.pdf");

        // Assert: the copy exists
        Assert.Equal(0, exitCode);
        Assert.Contains("copy.pdf", output, StringComparison.Ordinal);
        Assert.True(File.Exists(folder.PathOf("copy.pdf")));
    }

    /// <summary>
    ///     Test that verify passes for an intact signature, and fails for a tampered file and for a missing trust root.
    /// </summary>
    [Fact]
    public void PdfKitTool_VerifyCommand_Signatures_ExitCodeFollowsVerdict()
    {
        // Arrange: a signed file, its certificate, a tampered copy, and an unsigned file
        using var folder = ScratchDirectory.Create("pdfkit_test_");
        var signed = CreateSignedDocument(out var certificate);
        folder.Write("signed.pdf", signed);
        folder.Write("tampered.pdf", Tamper(signed));
        folder.Write("plain.pdf", CreateDocument(1));
        folder.Write("root.cer", certificate);

        // Act: verify each
        var intact = RunTool(folder, out var intactOutput, "verify", "signed.pdf");
        var trusted = RunTool(folder, out var trustedOutput, "verify", "signed.pdf", "--trust", "root.cer");
        var tampered = RunTool(folder, out var tamperedOutput, "verify", "tampered.pdf");
        var unsigned = RunTool(folder, out var unsignedOutput, "verify", "plain.pdf");

        // Assert: 0, 0, 1, 1, with the verdict in the output
        Assert.Equal([0, 0, 1, 1], [intact, trusted, tampered, unsigned]);
        Assert.Contains("Verification passed", intactOutput, StringComparison.Ordinal);
        Assert.Contains("Trusted: yes", trustedOutput, StringComparison.Ordinal);
        Assert.Contains("a signature is not intact", tamperedOutput, StringComparison.Ordinal);
        Assert.Contains("the document has no signatures", unsignedOutput, StringComparison.Ordinal);
    }

    /// <summary>
    ///     Test that check-ua fails for an untagged file and passes for a clean PDF/UA file.
    /// </summary>
    [Fact]
    public void PdfKitTool_CheckUaCommand_Files_ExitCodeFollowsIssues()
    {
        // Arrange: an untagged file and a clean PDF/UA file
        using var folder = ScratchDirectory.Create("pdfkit_test_");
        folder.Write("plain.pdf", CreateDocument(1));
        folder.Write("clean.pdf", CreateCleanPdfUaDocument());

        // Act: check both
        var plain = RunTool(folder, out var plainOutput, "check-ua", "plain.pdf");
        var clean = RunTool(folder, out var cleanOutput, "check-ua", "clean.pdf");

        // Assert: 1 with issues, 0 without
        Assert.Equal(1, plain);
        Assert.Contains("NotTagged", plainOutput, StringComparison.Ordinal);
        Assert.Equal(0, clean);
        Assert.Contains("No PDF/UA issues found.", cleanOutput, StringComparison.Ordinal);
    }

    /// <summary>
    ///     Test that check-pdfa fails for a file that is not PDF/A and passes for a clean PDF/A file, and that both
    ///     outputs state that the check is not a conformance validator.
    /// </summary>
    [Fact]
    public void PdfKitTool_CheckPdfACommand_Files_ExitCodeFollowsIssues()
    {
        // Arrange: a file that is not PDF/A and a clean PDF/A-3b file
        using var folder = ScratchDirectory.Create("pdfkit_test_");
        folder.Write("plain.pdf", CreateDocument(1));
        folder.Write("clean.pdf", CreateCleanPdfADocument());

        // Act: check both
        var plain = RunTool(folder, out var plainOutput, "check-pdfa", "plain.pdf");
        var clean = RunTool(folder, out var cleanOutput, "check-pdfa", "clean.pdf");

        // Assert: 1 with issues, 0 without, and the limitation is stated either way
        Assert.Equal(1, plain);
        Assert.Contains("MissingIdentification", plainOutput, StringComparison.Ordinal);
        Assert.Equal(0, clean);
        Assert.Contains("No common PDF/A-3b violations found.", cleanOutput, StringComparison.Ordinal);
        Assert.Contains("not a conformance validator", plainOutput, StringComparison.Ordinal);
        Assert.Contains("veraPDF", cleanOutput, StringComparison.Ordinal);
    }

    /// <summary>
    ///     Test that check-pdfa --level checks the named level, that a clean PDF/A-2b file passes as claimed and as
    ///     requested, that a level the file does not claim fails with a mismatch, and that a claim of a part that is not
    ///     checked fails with the unsupported issue instead of passing.
    /// </summary>
    [Fact]
    public void PdfKitTool_CheckPdfACommand_Level_ChecksNamedLevelAndNeverPassesUnchecked()
    {
        // Arrange: a clean file that claims PDF/A-2b, one that claims PDF/A-4, and one that claims a part that is not checked
        using var folder = ScratchDirectory.Create("pdfkit_test_");
        folder.Write("part2.pdf", CreateCleanPdfADocument(2, "B"));
        folder.Write("part4.pdf", CreateCleanPdfA4Document());
        folder.Write("part9.pdf", CreateCleanPdfADocument(9, "B"));

        // Act: check the first as claimed, as PDF/A-2b, and as PDF/A-3b, the second as claimed and as PDF/A-4, and the third
        var claimed = RunTool(folder, out var claimedOutput, "check-pdfa", "part2.pdf");
        var requested = RunTool(folder, out var requestedOutput, "check-pdfa", "part2.pdf", "--level", "2b");
        var other = RunTool(folder, out var otherOutput, "check-pdfa", "part2.pdf", "--level", "3b");
        var part4 = RunTool(folder, out var part4Output, "check-pdfa", "part4.pdf", "--level", "4");
        var unsupported = RunTool(folder, out var unsupportedOutput, "check-pdfa", "part9.pdf");

        // Assert
        Assert.Equal(0, claimed);
        Assert.Contains("No common PDF/A-2b violations found.", claimedOutput, StringComparison.Ordinal);
        Assert.Equal(0, requested);
        Assert.Contains("Checked as PDF/A-2b (requested with --level)", requestedOutput, StringComparison.Ordinal);
        Assert.Equal(1, other);
        Assert.Contains("IdentificationMismatch", otherOutput, StringComparison.Ordinal);
        Assert.Equal(0, part4);
        Assert.Contains("No common PDF/A-4 violations found.", part4Output, StringComparison.Ordinal);
        Assert.Equal(1, unsupported);
        Assert.Contains("UnsupportedConformance", unsupportedOutput, StringComparison.Ordinal);
        Assert.DoesNotContain("No common", unsupportedOutput, StringComparison.Ordinal);
    }

    /// <summary>
    ///     Test that failures of a command are one-line errors with exit code 1, and that --silent and --log apply.
    /// </summary>
    [Fact]
    public void PdfKitTool_CommandErrors_MissingFileBadRangeUnknownCommand_ReportErrorWithExitCodeOne()
    {
        // Arrange: a one-page file
        using var folder = ScratchDirectory.Create("pdfkit_test_");
        folder.Write("a.pdf", CreateDocument(1));
        folder.Write("text.pdf", "not a PDF"u8.ToArray());

        // Act: run commands that fail in different ways, and one failing command with --silent and --log
        var missing = RunTool(folder, out var missingOutput, "info", "missing.pdf");
        var range = RunTool(folder, out var rangeOutput, "text", "a.pdf", "--pages", "5");
        var malformed = RunTool(folder, out var malformedOutput, "info", "text.pdf");
        var unknown = RunTool(folder, out var unknownOutput, "bogus");
        var silent = RunTool(folder, out var silentOutput, "info", "missing.pdf", "--silent", "--log", "tool.log");

        // Assert: exit code 1 and an Error line each, with no stack trace; silent hides the error but logs it
        Assert.All([missing, range, malformed, unknown, silent], code => Assert.Equal(1, code));
        Assert.Contains("Error: File not found", missingOutput, StringComparison.Ordinal);
        Assert.Contains("Error: Page range '5' is out of range", rangeOutput, StringComparison.Ordinal);
        Assert.Contains("Error: Cannot read 'text.pdf'", malformedOutput, StringComparison.Ordinal);
        Assert.Contains("Error: Unknown command 'bogus'", unknownOutput, StringComparison.Ordinal);
        Assert.DoesNotContain("   at ", missingOutput + rangeOutput + malformedOutput + unknownOutput, StringComparison.Ordinal);
        Assert.True(string.IsNullOrWhiteSpace(silentOutput), silentOutput);
        Assert.Contains("Error: File not found", File.ReadAllText(folder.PathOf("tool.log")), StringComparison.Ordinal);
    }

    /// <summary>
    ///     Test that a command writes document text as UTF-8 to a redirected standard output.
    /// </summary>
    [Fact]
    public void PdfKitTool_CommandOutput_NonAsciiText_IsWrittenAsUtf8()
    {
        // Arrange: a file whose title has non-ASCII characters
        using var folder = ScratchDirectory.Create("pdfkit_test_");
        folder.Write("a.pdf", CreateDocument(1, "Caf\u00e9 \u65e5\u672c"));
        var startInfo = new System.Diagnostics.ProcessStartInfo("dotnet")
        {
            RedirectStandardOutput = true,
            UseShellExecute = false,
            StandardOutputEncoding = new System.Text.UTF8Encoding(false),
            WorkingDirectory = folder.Path
        };
        foreach (var argument in new[] { _dllPath, "info", "a.pdf" })
        {
            startInfo.ArgumentList.Add(argument);
        }

        // Act: run the tool and decode its standard output as UTF-8
        using var process = System.Diagnostics.Process.Start(startInfo)!;
        var output = process.StandardOutput.ReadToEnd();
        process.WaitForExit();

        // Assert: the title comes back unchanged
        Assert.Equal(0, process.ExitCode);
        Assert.Contains("Title: Caf\u00e9 \u65e5\u672c", output, StringComparison.Ordinal);
    }

    /// <summary>
    ///     Test that a command honors the log option for its normal output.
    /// </summary>
    [Fact]
    public void PdfKitTool_CommandOutput_LogOption_WritesReportToLogFile()
    {
        // Arrange: a file
        using var folder = ScratchDirectory.Create("pdfkit_test_");
        folder.Write("a.pdf", CreateDocument(2));

        // Act: run info with --log and --silent
        var exitCode = RunTool(folder, out var output, "info", "a.pdf", "--silent", "--log", "info.log");

        // Assert: nothing on the console, the report in the log
        Assert.Equal(0, exitCode);
        Assert.True(string.IsNullOrWhiteSpace(output), output);
        Assert.Contains("Pages: 2", File.ReadAllText(folder.PathOf("info.log")), StringComparison.Ordinal);
    }

    /// <summary>
    ///     Test that an output reached through a directory link to the input's own folder is the input file: the
    ///     command is refused and the input is not changed.
    /// </summary>
    [Fact]
    public void PdfKitTool_DecryptCommand_OutputThroughJunctionToInputFolder_RefusesAndKeepsInput()
    {
        // Arrange: an input file and a link to its folder; platforms or users that cannot create links skip the test
        using var workspace = ScratchDirectory.Create("pdfkit_test_");
        var input = workspace.Write("real/in.pdf", CreateDocument(2));
        var original = File.ReadAllBytes(input);
        LinkGate.Create(workspace, LinkGate.FolderKind, "alias", "real");


        // Act: decrypt the input into the same file, spelled through the link
        var exitCode = Runner.RunInDirectory(
            out var output,
            workspace.Path,
            "dotnet",
            _dllPath,
            "decrypt",
            Path.Join("real", "in.pdf"),
            "-o",
            Path.Join("alias", "in.pdf"));


        // Assert: exit code 1 with the usual message, and the input is unchanged
        Assert.Equal(1, exitCode);
        Assert.Contains("is the input file", output, StringComparison.Ordinal);
        Assert.Equal(original, File.ReadAllBytes(input));
    }

    /// <summary>
    ///     Test that successful merge and pages runs leave only their output files, with no temporary file behind.
    /// </summary>
    [Fact]
    public void PdfKitTool_ModifyCommands_Success_LeaveNoTemporaryFiles()
    {
        // Arrange: two files
        using var folder = ScratchDirectory.Create("pdfkit_test_");
        folder.Write("a.pdf", CreateDocument(3));
        folder.Write("b.pdf", CreateDocument(2));

        // Act: merge, then select pages from the merge
        var merge = RunTool(folder, out _, "merge", "-o", "merged.pdf", "a.pdf", "b.pdf");
        var select = RunTool(folder, out _, "pages", "merged.pdf", "-o", "selected.pdf", "--select", "1,4");

        // Assert: both succeeded and the folder holds exactly the inputs and the two outputs
        Assert.Equal([0, 0], [merge, select]);
        var names = Directory.GetFileSystemEntries(folder.Path).Select(Path.GetFileName).Order(StringComparer.Ordinal);
        Assert.Equal(["a.pdf", "b.pdf", "merged.pdf", "selected.pdf"], names);
        Assert.DoesNotContain(names, name => name!.EndsWith(".tmp", StringComparison.OrdinalIgnoreCase));
    }
}
