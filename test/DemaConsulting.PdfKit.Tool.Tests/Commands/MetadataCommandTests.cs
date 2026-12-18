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
///     Unit tests for the <see cref="MetadataCommand"/> class.
/// </summary>
public class MetadataCommandTests
{
    /// <summary>
    ///     The XMP packet the tests write into documents.
    /// </summary>
    private const string Xmp =
        "<x:xmpmeta xmlns:x=\"adobe:ns:meta/\"><rdf:RDF xmlns:rdf=\"http://www.w3.org/1999/02/22-rdf-syntax-ns#\">" +
        "<rdf:Description rdf:about=\"\" xmlns:dc=\"http://purl.org/dc/elements/1.1/\"><dc:title>Tool XMP</dc:title>" +
        "</rdf:Description></rdf:RDF></x:xmpmeta>";

    /// <summary>
    ///     Test that without modifications the command prints the information and whether XMP exists.
    /// </summary>
    [Fact]
    public void MetadataCommand_Run_NoModifications_PrintsInformationAndXmpStatus()
    {
        // Arrange: a document with a title and no XMP
        using var folder = ScratchDirectory.Create("pdfkit_test_");
        var path = folder.Write("a.pdf", CreateDocument(1, "Titled"));

        // Act: run the command
        var (output, exitCode) = Run(folder, MetadataCommand.Run, path);

        // Assert: the title and the XMP status are printed
        Assert.Equal(0, exitCode);
        Assert.Contains("  Title: Titled", output, StringComparison.Ordinal);
        Assert.Contains("XMP metadata: none", output, StringComparison.Ordinal);
    }

    /// <summary>
    ///     Test that set and remove change standard and custom entries, with ISO 8601 dates.
    /// </summary>
    [Fact]
    public void MetadataCommand_Run_SetAndRemove_WritesChangedFile()
    {
        // Arrange: a document with a title and an author
        using var folder = ScratchDirectory.Create("pdfkit_test_");
        var path = folder.Write("a.pdf", CreateDocument(1, "Old"));
        var output = folder.PathOf("b.pdf");

        // Act: change the title, drop the author, and add a date and a custom entry
        var (text, _) = Run(
            folder,
            MetadataCommand.Run,
            path,
            "-o",
            output,
            "--set",
            "title=New = title",
            "--remove",
            "Author",
            "--set",
            "CreationDate=2026-12-10T10:46:49Z",
            "--set",
            "Project=Apollo");

        // Assert: the new file has the changes, and the input is unchanged
        Assert.Contains($"Wrote {output}", text, StringComparison.Ordinal);
        using var changed = PdfDocument.Open(output);
        Assert.Equal("New = title", changed.Info.Title);
        Assert.Null(changed.Info.Author);
        Assert.Equal(new DateTimeOffset(2026, 12, 10, 10, 46, 49, TimeSpan.Zero), changed.Info.CreationDate);
        Assert.Contains("Project: Apollo", PdfFile.DescribeInfo(changed.Info));
        using var original = PdfDocument.Open(path);
        Assert.Equal("Old", original.Info.Title);
    }

    /// <summary>
    ///     Test that a modification without an output file is an error.
    /// </summary>
    [Fact]
    public void MetadataCommand_Run_ModificationWithoutOutput_ThrowsArgumentException()
    {
        // Arrange: an input file
        using var folder = ScratchDirectory.Create("pdfkit_test_");
        var path = folder.Write("a.pdf", CreateDocument(1));

        // Act / Assert: --set needs -o
        Assert.Contains("output file is required", Assert.Throws<ArgumentException>(() => Run(folder, MetadataCommand.Run, path, "--set", "Title=x")).Message, StringComparison.Ordinal);
    }

    /// <summary>
    ///     Test that an output without a modification is an error.
    /// </summary>
    [Fact]
    public void MetadataCommand_Run_OutputWithoutModification_ThrowsArgumentException()
    {
        // Arrange: an input file
        using var folder = ScratchDirectory.Create("pdfkit_test_");
        var path = folder.Write("a.pdf", CreateDocument(1));

        // Act / Assert: -o alone has nothing to write
        Assert.Contains("--output requires", Assert.Throws<ArgumentException>(() => Run(folder, MetadataCommand.Run, path, "-o", folder.PathOf("b.pdf"))).Message, StringComparison.Ordinal);
    }

    /// <summary>
    ///     Test that invalid assignments and dates are rejected.
    /// </summary>
    [Fact]
    public void MetadataCommand_Run_InvalidAssignmentOrDate_ThrowsArgumentException()
    {
        // Arrange: an input file and an output path
        using var folder = ScratchDirectory.Create("pdfkit_test_");
        var path = folder.Write("a.pdf", CreateDocument(1));
        var output = folder.PathOf("b.pdf");

        // Act / Assert: no equals sign, an empty key, and a date that is not a date
        Assert.Contains("Key=Value", Assert.Throws<ArgumentException>(() => Run(folder, MetadataCommand.Run, path, "-o", output, "--set", "Title")).Message, StringComparison.Ordinal);
        Assert.Contains("Key=Value", Assert.Throws<ArgumentException>(() => Run(folder, MetadataCommand.Run, path, "-o", output, "--set", "=x")).Message, StringComparison.Ordinal);
        Assert.Contains("ISO 8601", Assert.Throws<ArgumentException>(() => Run(folder, MetadataCommand.Run, path, "-o", output, "--set", "ModDate=yesterday")).Message, StringComparison.Ordinal);
        Assert.False(File.Exists(output));
    }

    /// <summary>
    ///     Test that XMP is written into a file from an XML file and read back out with --xmp-out.
    /// </summary>
    [Fact]
    public void MetadataCommand_Run_XmpInAndOut_RoundTripsXmp()
    {
        // Arrange: a document, an XMP file, and an output that will receive the XMP
        using var folder = ScratchDirectory.Create("pdfkit_test_");
        var path = folder.Write("a.pdf", CreateDocument(1));
        var xmpIn = folder.PathOf("in.xml");
        File.WriteAllText(xmpIn, Xmp);
        var withXmp = folder.PathOf("b.pdf");

        // Act: write the XMP, then read it out of the result and print the status
        Run(folder, MetadataCommand.Run, path, "-o", withXmp, "--xmp", xmpIn);
        var xmpOut = folder.PathOf(Path.Join("sub", "out.xml"));
        var (output, _) = Run(folder, MetadataCommand.Run, withXmp, "--xmp-out", xmpOut);

        // Assert: the XMP is present and the written file holds the title
        Assert.Contains("XMP metadata: present", output, StringComparison.Ordinal);
        Assert.Contains("Tool XMP", File.ReadAllText(xmpOut), StringComparison.Ordinal);
    }

    /// <summary>
    ///     Test that writing the XMP of a document without XMP is an error.
    /// </summary>
    [Fact]
    public void MetadataCommand_Run_XmpOutWithoutXmp_ThrowsInvalidOperationException()
    {
        // Arrange: a document without XMP
        using var folder = ScratchDirectory.Create("pdfkit_test_");
        var path = folder.Write("a.pdf", CreateDocument(1));

        // Act / Assert: there is nothing to write
        Assert.Throws<InvalidOperationException>(() => Run(folder, MetadataCommand.Run, path, "--xmp-out", folder.PathOf("x.xml")));
    }

    /// <summary>
    ///     Test that the XMP output may not be the input PDF, however its path is spelled, nor the PDF output or the
    ///     XMP input, and that nothing is written.
    /// </summary>
    [Fact]
    public void MetadataCommand_Run_XmpOutIsAnInput_ThrowsArgumentException()
    {
        // Arrange: a PDF, an XMP input file, and an output name
        using var folder = ScratchDirectory.Create("pdfkit_test_");
        var path = folder.Write("a.pdf", CreateDocument(1));
        var original = File.ReadAllBytes(path);
        var xmpIn = folder.PathOf("in.xml");
        File.WriteAllText(xmpIn, Xmp);
        var output = folder.PathOf("b.pdf");
        var spelled = Path.Join(folder.Path, "sub", "..", "a.pdf");

        // Act / Assert: each spelling of an input, and the PDF output, is refused
        Assert.Contains("is the input file", Assert.Throws<ArgumentException>(() => Run(folder, MetadataCommand.Run, path, "--xmp-out", path)).Message, StringComparison.Ordinal);
        Assert.Contains("is the input file", Assert.Throws<ArgumentException>(() => Run(folder, MetadataCommand.Run, path, "--xmp-out", spelled)).Message, StringComparison.Ordinal);
        Assert.Contains("is the input file", Assert.Throws<ArgumentException>(() => Run(folder, MetadataCommand.Run, path, "-o", output, "--xmp", xmpIn, "--xmp-out", xmpIn)).Message, StringComparison.Ordinal);
        Assert.Contains("is the input file", Assert.Throws<ArgumentException>(() => Run(folder, MetadataCommand.Run, path, "-o", output, "--xmp", xmpIn, "--xmp-out", output)).Message, StringComparison.Ordinal);
        Assert.Equal(original, File.ReadAllBytes(path));
        Assert.False(File.Exists(output));
    }

    /// <summary>
    ///     Test that the PDF output may not be the XMP input file, however its path is spelled, and that the XMP file is
    ///     left as it is.
    /// </summary>
    [Fact]
    public void MetadataCommand_Run_OutputIsXmpInput_ThrowsArgumentException()
    {
        // Arrange: a PDF and an XMP input file
        using var folder = ScratchDirectory.Create("pdfkit_test_");
        var path = folder.Write("a.pdf", CreateDocument(1));
        var xmpIn = folder.PathOf("in.xml");
        File.WriteAllText(xmpIn, Xmp);
        var spelled = Path.Join(folder.Path, "sub", "..", "in.xml");

        // Act / Assert: the PDF output may not replace the XMP input, however it is spelled
        Assert.Contains("is the input file", Assert.Throws<ArgumentException>(() => Run(folder, MetadataCommand.Run, path, "-o", xmpIn, "--xmp", xmpIn)).Message, StringComparison.Ordinal);
        Assert.Contains("is the input file", Assert.Throws<ArgumentException>(() => Run(folder, MetadataCommand.Run, path, "-o", spelled, "--xmp", xmpIn)).Message, StringComparison.Ordinal);
        Assert.Equal(Xmp, File.ReadAllText(xmpIn));
    }

    /// <summary>
    ///     Test that dates in the documented ISO 8601 formats are accepted, with a zone or as UTC.
    /// </summary>
    [Theory]
    [InlineData("2026-12-10", "2026-12-10T00:00:00+00:00")]
    [InlineData("2026-12-10T10:46", "2026-12-10T10:46:00+00:00")]
    [InlineData("2026-12-10T10:46:49", "2026-12-10T10:46:49+00:00")]
    [InlineData("2026-12-10T10:46:49Z", "2026-12-10T10:46:49+00:00")]
    [InlineData("2026-12-10T10:46:49.5Z", "2026-12-10T10:46:49+00:00")]
    [InlineData("2026-12-10T10:46:49.123456+01:00", "2026-12-10T10:46:49+01:00")]
    [InlineData("2026-12-10T10:46-05:00", "2026-12-10T10:46:00-05:00")]
    [InlineData("2026-12-10T10:46:49+0100", "2026-12-10T10:46:49+01:00")]
    public void MetadataCommand_Run_IsoDate_IsAccepted(string value, string expected)
    {
        // Arrange: a document
        using var folder = ScratchDirectory.Create("pdfkit_test_");
        var path = folder.Write("a.pdf", CreateDocument(1));
        var output = folder.PathOf("b.pdf");

        // Act: set the creation date
        Run(folder, MetadataCommand.Run, path, "-o", output, "--set", $"CreationDate={value}");

        // Assert: the date is stored, shown in ISO 8601 with its offset
        using var changed = PdfDocument.Open(output);
        Assert.Contains($"CreationDate: {expected}", PdfFile.DescribeInfo(changed.Info));
    }

    /// <summary>
    ///     Test that dates in other formats are rejected, also when the current culture could read them.
    /// </summary>
    [Theory]
    [InlineData("yesterday")]
    [InlineData("12/10/2026")]
    [InlineData("10 Dec 2026")]
    [InlineData("2026-12-10 10:46:49")]
    [InlineData("2026-12-10T10")]
    [InlineData("20261210")]
    [InlineData("2026-12-10T25:00:00Z")]
    public void MetadataCommand_Run_NonIsoDate_ThrowsArgumentException(string value)
    {
        // Arrange: a document
        using var folder = ScratchDirectory.Create("pdfkit_test_");
        var path = folder.Write("a.pdf", CreateDocument(1));

        // Act / Assert: the date is rejected with a message that names the formats
        var exception = Assert.Throws<ArgumentException>(() =>
            Run(folder, MetadataCommand.Run, path, "-o", folder.PathOf("b.pdf"), "--set", $"ModDate={value}"));
        Assert.Contains("ISO 8601", exception.Message, StringComparison.Ordinal);
    }

    /// <summary>
    ///     Test that Trapped is set, shown, and removed through the typed property, in any case, and that an invalid
    ///     value is a clear error.
    /// </summary>
    [Fact]
    public void MetadataCommand_Run_Trapped_SetShownRemovedAndInvalidRejected()
    {
        // Arrange: a document
        using var folder = ScratchDirectory.Create("pdfkit_test_");
        var path = folder.Write("a.pdf", CreateDocument(1));
        var trapped = folder.PathOf("trapped.pdf");
        var cleared = folder.PathOf("cleared.pdf");

        // Act: set the state in another case, show it, then remove it
        Run(folder, MetadataCommand.Run, path, "-o", trapped, "--set", "trapped=unKNOWN");
        var (shown, _) = Run(folder, MetadataCommand.Run, trapped);
        Run(folder, MetadataCommand.Run, trapped, "-o", cleared, "--remove", "TRAPPED");

        // Assert: a name was written and shown, and removing it leaves none
        using (var document = PdfDocument.Open(trapped))
        {
            Assert.Equal(PdfTrapped.Unknown, document.Info.Trapped);
            Assert.Equal("Unknown", Assert.IsType<Objects.PdfName>(document.Info.Dictionary["Trapped"]).Value);
        }

        Assert.Contains("  Trapped: Unknown", shown, StringComparison.Ordinal);
        using var removed = PdfDocument.Open(cleared);
        Assert.Null(removed.Info.Trapped);

        // Assert: an invalid value names the choices and writes nothing
        var output = folder.PathOf("bad.pdf");
        var error = Assert.Throws<ArgumentException>(() => Run(folder, MetadataCommand.Run, path, "-o", output, "--set", "Trapped=maybe"));
        Assert.Contains("True, False, or Unknown", error.Message, StringComparison.Ordinal);
        Assert.False(File.Exists(output));
    }

    /// <summary>
    ///     Test that an assignment splits at the first equals sign.
    /// </summary>
    [Fact]
    public void MetadataCommand_ParseAssignment_ValueWithEquals_SplitsAtFirst()
    {
        // Act: split an assignment whose value holds an equals sign
        var (key, value) = MetadataCommand.ParseAssignment("Subject=a=b");

        // Assert: the key ends at the first one
        Assert.Equal(("Subject", "a=b"), (key, value));
    }
}
