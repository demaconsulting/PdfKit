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
///     Subsystem tests for the Commands subsystem: the commands working together through the dispatcher.
/// </summary>
public class CommandsSubsystemTests
{
    /// <summary>
    ///     Runs a command line through <see cref="Context"/> and <see cref="CommandDispatcher"/> and returns the output
    ///     and the exit code.
    /// </summary>
    /// <param name="folder">The folder for the log file.</param>
    /// <param name="args">The command line.</param>
    /// <returns>The output and the exit code.</returns>
    private static (string Output, int ExitCode) Dispatch(ScratchDirectory folder, params string[] args)
    {
        // A log file that exists already is replaced, so every dispatch starts with an empty log
        var log = folder.PathOf("dispatch.log");
        int exitCode;
        using (var context = Context.Create(["--silent", "--log", log, .. args]))
        {
            CommandDispatcher.Run(context);
            exitCode = context.ExitCode;
        }

        return (File.ReadAllText(log), exitCode);
    }

    /// <summary>
    ///     Test that merge, pages, metadata, info, and text compose: the output of one command is the input of the next.
    /// </summary>
    [Fact]
    public void CommandsSubsystem_Workflow_MergeSelectRetitleInspect_ProducesExpectedDocument()
    {
        // Arrange: two documents
        using var folder = ScratchDirectory.Create("pdfkit_test_");
        var a = folder.Write("a.pdf", CreateDocument(3));
        var b = folder.Write("b.pdf", CreateDocument(2));
        var merged = folder.PathOf("merged.pdf");
        var selected = folder.PathOf("selected.pdf");
        var titled = folder.PathOf("titled.pdf");

        // Act: merge, keep the last pages, set a title, then inspect and extract the text
        Assert.Equal(0, Dispatch(folder, "merge", "-o", merged, a, b).ExitCode);
        Assert.Equal(0, Dispatch(folder, "pages", merged, "-o", selected, "--select", "5,1").ExitCode);
        Assert.Equal(0, Dispatch(folder, "metadata", selected, "-o", titled, "--set", "Title=Combined").ExitCode);
        var info = Dispatch(folder, "info", titled);
        var text = Dispatch(folder, "text", titled);

        // Assert: two pages, titled, with the text of the selected pages in order
        Assert.Contains("Pages: 2", info.Output, StringComparison.Ordinal);
        Assert.Contains("Title: Combined", info.Output, StringComparison.Ordinal);
        Assert.True(
            text.Output.IndexOf("Sample page 2", StringComparison.Ordinal) < text.Output.IndexOf("Sample page 1", StringComparison.Ordinal),
            text.Output);
    }

    /// <summary>
    ///     Test that info reports the encryption details with the credential used, and that decrypt and info
    ///     compose: the decrypted copy reports no encryption.
    /// </summary>
    [Fact]
    public void CommandsSubsystem_InfoEncrypted_UserAndOwnerPassword_ReportsCredentialThenDecryptedCopy()
    {
        // Arrange: an RC4-40 encrypted file
        using var folder = ScratchDirectory.Create("pdfkit_test_");
        var path = folder.Write("secret.pdf", LoadEncryptedFixture("encrypted-rc4-40-r2-user-password.pdf"));
        var copy = folder.PathOf("plain.pdf");

        // Act: inspect with each password, decrypt, and inspect the copy
        var user = Dispatch(folder, "info", path, "--password", "user-secret");
        var owner = Dispatch(folder, "info", path, "--password", "owner-secret");
        Assert.Equal(0, Dispatch(folder, "decrypt", path, "-o", copy, "--password", "user-secret").ExitCode);
        var plain = Dispatch(folder, "info", copy);

        // Assert: the same cipher either way, the credential differs, and the copy is plain
        Assert.Contains("Algorithm: Rc4 (40-bit key)", user.Output, StringComparison.Ordinal);
        Assert.Contains("Opened with: user password", user.Output, StringComparison.Ordinal);
        Assert.Contains("Algorithm: Rc4 (40-bit key)", owner.Output, StringComparison.Ordinal);
        Assert.Contains("Opened with: owner password", owner.Output, StringComparison.Ordinal);
        Assert.Contains("Encrypted: no", plain.Output, StringComparison.Ordinal);
        Assert.DoesNotContain("Opened with:", plain.Output, StringComparison.Ordinal);
    }

    /// <summary>
    ///     Test that the text and info commands work with the hidden text option and the layer summary: info names the
    ///     layer that is off by default, text excludes the text that only that layer draws, and an invisible text layer is
    ///     marked.
    /// </summary>
    [Fact]
    public void CommandsSubsystem_HiddenText_LayerSummaryAndExclusion_ReportAndOmitHiddenText()
    {
        // Arrange: a document with a layer that is off by default, and one with an invisible text layer
        using var folder = ScratchDirectory.Create("pdfkit_test_");
        var layers = folder.Write("layers.pdf", CreateOptionalContentDocument());
        var invisible = folder.Write("invisible.pdf", CreateHiddenTextDocument());

        // Act: summarize the layers, and read the text of both files by default and without hidden text
        var info = Dispatch(folder, "info", layers);
        var layerText = Dispatch(folder, "text", layers);
        var layerExcluded = Dispatch(folder, "text", layers, "--hidden", "exclude");
        var invisibleMarked = Dispatch(folder, "text", invisible, "--hidden", "mark");

        // Assert: the layer is listed as off by default, and its text is read by default and left out when excluded
        Assert.Contains("Hidden layer (off by default; intent View; print ON)", info.Output, StringComparison.Ordinal);
        Assert.Contains("Only in hidden layer", layerText.Output, StringComparison.Ordinal);
        Assert.Contains("Shown in layer", layerExcluded.Output, StringComparison.Ordinal);
        Assert.DoesNotContain("Only in hidden layer", layerExcluded.Output, StringComparison.Ordinal);
        Assert.Contains("page 1: 20 hidden glyphs (hidden layer: 20)", layerExcluded.Output, StringComparison.Ordinal);

        // Assert: the invisible text layer is marked, not dropped
        Assert.Contains("[hidden: Secret instructions]", invisibleMarked.Output, StringComparison.Ordinal);
    }

    /// <summary>
    ///     Test that info and text work together on a filled form: info summarizes the form, and text prints the
    ///     fields' answers only when the annotations are selected, without the password field's value.
    /// </summary>
    [Fact]
    public void CommandsSubsystem_InfoAndText_FormFile_SummarizeFormAndPrintFieldText()
    {
        // Arrange: a form whose fields have appearances, values only, and a password
        using var folder = ScratchDirectory.Create("pdfkit_test_");
        var form = folder.Write("form.pdf", CreateFormDocument());

        // Act: summarize the form and read its text by default and with widgets selected
        var info = Dispatch(folder, "info", form);
        var plain = Dispatch(folder, "text", form);
        var widgets = Dispatch(folder, "text", form, "--annotations", "widgets");

        // Assert: the summary names the fields; the answers are in the text only on request
        Assert.Contains("Form: 5 fields (4 filled, 0 signed), NeedAppearances no", info.Output, StringComparison.Ordinal);
        Assert.DoesNotContain("Ada Lovelace", plain.Output, StringComparison.Ordinal);
        Assert.Contains("[field name] Ada Lovelace", widgets.Output, StringComparison.Ordinal);
        Assert.Contains("[field city] London", widgets.Output, StringComparison.Ordinal);
        Assert.DoesNotContain("hunter2", widgets.Output, StringComparison.Ordinal);
    }
    /// <summary>
    ///     Test that merge and pages carry bookmarks, form fields, and tag structure with the pages, and the switches
    ///     leave them out.
    /// </summary>
    [Fact]
    public void CommandsSubsystem_MergeAndPages_CarryFeaturesWithPages()
    {
        // Arrange: a two-page and a one-page file with bookmarks and fields, and a tagged file
        using var folder = ScratchDirectory.Create("pdfkit_test_");
        var a = folder.Write("a.pdf", CreateFeatureDocument(2));
        var b = folder.Write("b.pdf", CreateFeatureDocument(1));
        var tagged = folder.Write("tagged.pdf", CreateTaggedDocument());
        var merged = folder.PathOf("merged.pdf");
        var selected = folder.PathOf("selected.pdf");
        var deleted = folder.PathOf("deleted.pdf");
        var plain = folder.PathOf("plain.pdf");
        var mergedTagged = folder.PathOf("merged-tagged.pdf");
        var plainTagged = folder.PathOf("plain-tagged.pdf");

        // Act: merge, select from the merge, delete from the merge, merge without features, and merge tagged files
        Assert.Equal(0, Dispatch(folder, "merge", "-o", merged, a, b).ExitCode);
        Assert.Equal(0, Dispatch(folder, "pages", merged, "-o", selected, "--select", "3,2").ExitCode);
        Assert.Equal(0, Dispatch(folder, "pages", merged, "-o", deleted, "--delete", "2").ExitCode);
        Assert.Equal(
            0,
            Dispatch(folder, "merge", "-o", plain, a, b, "--no-outlines", "--no-forms", "--no-structure", "--no-info").ExitCode);
        Assert.Equal(0, Dispatch(folder, "merge", "-o", mergedTagged, tagged, tagged).ExitCode);
        Assert.Equal(0, Dispatch(folder, "merge", "-o", plainTagged, tagged, tagged, "--no-structure").ExitCode);

        // Assert: the features follow the pages through both commands (bookmarks in document order, fields in the order of the pages), the fields renamed on collision
        AssertFeatures(merged, ["Chapter 1", "Chapter 2", "Chapter 1"], ["Field 1", "Field 2", "Field 1_2"]);
        AssertFeatures(selected, ["Chapter 2", "Chapter 1"], ["Field 1_2", "Field 2"]);
        AssertFeatures(deleted, ["Chapter 1", "Chapter 1"], ["Field 1", "Field 1_2"]);
        AssertFeatures(plain, [], []);
        Assert.Equal(4, ReadTaggedText(mergedTagged).Count);
        Assert.Empty(ReadTaggedText(plainTagged));
    }

    /// <summary>
    ///     Test that the check commands give exit code 0 for a good file and 1 for a bad one.
    /// </summary>
    [Fact]
    public void CommandsSubsystem_CheckCommands_GoodAndBadFiles_ReturnExpectedExitCodes()
    {
        // Arrange: a signed document, a tampered copy, a PDF/UA document, and a PDF/A document
        using var folder = ScratchDirectory.Create("pdfkit_test_");
        var signed = CreateSignedDocument(out _);
        var good = folder.Write("signed.pdf", signed);
        var bad = folder.Write("tampered.pdf", Tamper(signed));
        var tagged = folder.Write("tagged.pdf", CreateCleanPdfUaDocument());
        var plain = folder.Write("plain.pdf", CreateDocument(1));
        var pdfa = folder.Write("pdfa.pdf", CreateCleanPdfADocument());
        var pdfa2 = folder.Write("pdfa2.pdf", CreateCleanPdfADocument(2, "B"));
        var pdfa1 = folder.Write("pdfa1.pdf", CreateCleanPdfADocument(1, "B"));
        var pdfa4 = folder.Write("pdfa4.pdf", CreateCleanPdfA4Document());
        var pdfa9 = folder.Write("pdfa9.pdf", CreateCleanPdfADocument(9, "B"));

        // Act / Assert: verify, check-ua, and check-pdfa pass for good files and fail for bad ones
        Assert.Equal(0, Dispatch(folder, "verify", good).ExitCode);
        Assert.Equal(1, Dispatch(folder, "verify", bad).ExitCode);
        Assert.Equal(0, Dispatch(folder, "check-ua", tagged).ExitCode);
        Assert.Equal(1, Dispatch(folder, "check-ua", plain).ExitCode);
        Assert.Equal(0, Dispatch(folder, "check-pdfa", pdfa).ExitCode);
        Assert.Equal(1, Dispatch(folder, "check-pdfa", plain).ExitCode);

        // The claimed level is checked, an explicit level is applied, and a claim of a part that is not checked fails
        Assert.Equal(0, Dispatch(folder, "check-pdfa", pdfa2).ExitCode);
        Assert.Equal(0, Dispatch(folder, "check-pdfa", pdfa1).ExitCode);
        Assert.Equal(0, Dispatch(folder, "check-pdfa", pdfa4).ExitCode);
        Assert.Equal(0, Dispatch(folder, "check-pdfa", pdfa2, "--level", "2b").ExitCode);
        Assert.Equal(1, Dispatch(folder, "check-pdfa", pdfa2, "--level", "3b").ExitCode);
        Assert.Equal(1, Dispatch(folder, "check-pdfa", pdfa2, "--level", "1b").ExitCode);
        Assert.Equal(1, Dispatch(folder, "check-pdfa", pdfa2, "--level", "4").ExitCode);
        Assert.Equal(0, Dispatch(folder, "check-pdfa", pdfa4, "--level", "4").ExitCode);
        Assert.Equal(1, Dispatch(folder, "check-pdfa", pdfa4, "--level", "4f").ExitCode);
        Assert.Equal(1, Dispatch(folder, "check-pdfa", pdfa9).ExitCode);
    }

    /// <summary>
    ///     Test that every command that writes a PDF file refuses the input file as its output and leaves it unchanged.
    /// </summary>
    [Fact]
    public void CommandsSubsystem_OutputProtection_InputAsOutput_RefusedByEveryWritingCommand()
    {
        // Arrange: an input file
        using var folder = ScratchDirectory.Create("pdfkit_test_");
        var path = folder.Write("a.pdf", CreateDocument(2));
        var original = File.ReadAllBytes(path);

        // Act: name the input as the output of each writing command
        var results = new[]
        {
            Dispatch(folder, "merge", "-o", path, path),
            Dispatch(folder, "pages", path, "-o", path, "--delete", "1"),
            Dispatch(folder, "metadata", path, "-o", path, "--set", "Title=x"),
            Dispatch(folder, "decrypt", path, "-o", path)
        };

        // Assert: each reports the error with exit code 1, and the input is unchanged
        Assert.All(results, result =>
        {
            Assert.Equal(1, result.ExitCode);
            Assert.Contains("is the input file", result.Output, StringComparison.Ordinal);
        });
        Assert.Equal(original, File.ReadAllBytes(path));
    }

    /// <summary>
    ///     Test that decrypt output can be read by the other commands.
    /// </summary>
    [Fact]
    public void CommandsSubsystem_Decrypt_CopyOfDocument_CanBeInspected()
    {
        // Arrange: a document
        using var folder = ScratchDirectory.Create("pdfkit_test_");
        var path = folder.Write("a.pdf", CreateDocument(2, "Copy me"));
        var copy = folder.PathOf("copy.pdf");

        // Act: decrypt it, then inspect the copy
        Assert.Equal(0, Dispatch(folder, "decrypt", path, "-o", copy).ExitCode);
        var info = Dispatch(folder, "info", copy);

        // Assert: the copy has the pages and the title
        Assert.Contains("Pages: 2", info.Output, StringComparison.Ordinal);
        Assert.Contains("Title: Copy me", info.Output, StringComparison.Ordinal);
    }

    /// <summary>
    ///     Test that the info command, dispatched on a document with a language, page labels, attachments, and
    ///     conformance, reports each of them, and that a copy made by the decrypt command can still be inspected.
    /// </summary>
    [Fact]
    public void CommandsSubsystem_InfoFeatures_DispatchedOnFeaturesDocumentAndItsCopy_ReportsFeatures()
    {
        // Arrange: a document with a language, page labels, attachments, and conformance, a decrypted copy of it, and a
        // plain document with none of these
        using var folder = ScratchDirectory.Create("pdfkit_test_");
        var path = folder.Write("features.pdf", CreateFeaturesDocument());
        var plain = folder.Write("plain.pdf", CreateDocument(1));
        var copy = folder.PathOf("copy.pdf");

        // Act: inspect the original, decrypt it into a copy, inspect the copy, and inspect the plain document
        var original = Dispatch(folder, "info", path);
        Assert.Equal(0, Dispatch(folder, "decrypt", path, "-o", copy).ExitCode);
        var copied = Dispatch(folder, "info", copy);
        var bare = Dispatch(folder, "info", plain);

        // Assert: the original reports every feature, including PDF/UA, and the copy still reads
        Assert.Equal(0, original.ExitCode);
        Assert.Contains("Language: en-US", original.Output, StringComparison.Ordinal);
        Assert.Contains("Page labels: page 1 = \"i\"", original.Output, StringComparison.Ordinal);
        Assert.Contains("Embedded files: 2 ", original.Output, StringComparison.Ordinal);
        Assert.Contains("PDF/A: PDF/A-2b", original.Output, StringComparison.Ordinal);
        Assert.Contains("PDF/UA: PDF/UA-1", original.Output, StringComparison.Ordinal);
        Assert.Equal(0, copied.ExitCode);
        Assert.Contains("Pages: 5", copied.Output, StringComparison.Ordinal);
        Assert.Contains("PDF/UA: PDF/UA-1", copied.Output, StringComparison.Ordinal);

        // Assert: a document without the features reports none of them, PDF/UA included
        Assert.Equal(0, bare.ExitCode);
        foreach (var prefix in new[] { "Language:", "Page labels:", "Embedded files:", "PDF/A:", "PDF/UA:" })
        {
            Assert.DoesNotContain(prefix, bare.Output, StringComparison.Ordinal);
        }
    }

    /// <summary>
    ///     Test that the dispatcher runs the info command on a linearized file that sets how a viewer opens it, uses a
    ///     font without a font program, and runs a script, that a copy rewritten by the metadata command is no longer
    ///     linearized but keeps the other lines, and that a document without these properties prints none of them.
    /// </summary>
    [Fact]
    public void CommandsSubsystem_InfoDocumentProperties_DispatchedOnLinearizedFileAndItsCopy_ReportsPropertyLines()
    {
        // Arrange: a linearized file with the properties, and a plain document without text
        var bytes = CreateLinearizedDocument(
            "/PageMode /UseOutlines /OpenAction 2 0 R",
            "/Resources << /Font << /F1 3 0 R >> >>",
            "<< /Type /Action /S /JavaScript /JS (app.alert(1);) >>",
            "<< /Type /Font /Subtype /Type1 /BaseFont /Courier >>");
        using var folder = ScratchDirectory.Create("pdfkit_test_");
        var path = folder.Write("linearized.pdf", bytes);
        var copy = folder.PathOf("copy.pdf");
        var plain = folder.Write("plain.pdf", CreateCleanPdfADocument());

        // Act: inspect the file, rewrite it in full with the metadata command (a full save drops the linearization), and
        // inspect the copy and the plain document
        var original = Dispatch(folder, "info", path);
        Assert.Equal(0, Dispatch(folder, "metadata", path, "-o", copy, "--set", "Title=Rewritten").ExitCode);
        var rewritten = Dispatch(folder, "info", copy);
        var bare = Dispatch(folder, "info", plain);

        // Assert: the original reports the properties
        Assert.Equal(0, original.ExitCode);
        Assert.Contains("Display: page layout SinglePage, page mode UseOutlines, display title no", original.Output, StringComparison.Ordinal);
        Assert.Contains("Linearized: yes (valid)", original.Output, StringComparison.Ordinal);
        Assert.Contains("Fonts: 1 (1 not embedded: Courier)", original.Output, StringComparison.Ordinal);
        Assert.Contains("JavaScript: 1 script", original.Output, StringComparison.Ordinal);

        // Assert: the rewritten copy keeps the display, fonts, and script lines and is no longer linearized
        Assert.Equal(0, rewritten.ExitCode);
        Assert.Contains("Display:", rewritten.Output, StringComparison.Ordinal);
        Assert.Contains("Fonts: 1 (1 not embedded: Courier)", rewritten.Output, StringComparison.Ordinal);
        Assert.Contains("JavaScript: 1 script", rewritten.Output, StringComparison.Ordinal);
        Assert.DoesNotContain("Linearized:", rewritten.Output, StringComparison.Ordinal);

        // Assert: a document without the properties prints none of them
        Assert.Equal(0, bare.ExitCode);
        foreach (var prefix in new[] { "Display:", "Linearized:", "Fonts:", "JavaScript:" })
        {
            Assert.DoesNotContain(prefix, bare.Output, StringComparison.Ordinal);
        }
    }
}
