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
        using var folder = new TempFolder();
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
        using var folder = new TempFolder();
        var path = folder.Write("a.pdf", CreateDocument(1, "Old"));
        var output = folder.File("b.pdf");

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
        using var folder = new TempFolder();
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
        using var folder = new TempFolder();
        var path = folder.Write("a.pdf", CreateDocument(1));

        // Act / Assert: -o alone has nothing to write
        Assert.Contains("--output requires", Assert.Throws<ArgumentException>(() => Run(folder, MetadataCommand.Run, path, "-o", folder.File("b.pdf"))).Message, StringComparison.Ordinal);
    }

    /// <summary>
    ///     Test that invalid assignments and dates are rejected.
    /// </summary>
    [Fact]
    public void MetadataCommand_Run_InvalidAssignmentOrDate_ThrowsArgumentException()
    {
        // Arrange: an input file and an output path
        using var folder = new TempFolder();
        var path = folder.Write("a.pdf", CreateDocument(1));
        var output = folder.File("b.pdf");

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
        using var folder = new TempFolder();
        var path = folder.Write("a.pdf", CreateDocument(1));
        var xmpIn = folder.File("in.xml");
        File.WriteAllText(xmpIn, Xmp);
        var withXmp = folder.File("b.pdf");

        // Act: write the XMP, then read it out of the result and print the status
        Run(folder, MetadataCommand.Run, path, "-o", withXmp, "--xmp", xmpIn);
        var xmpOut = folder.File(Path.Join("sub", "out.xml"));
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
        using var folder = new TempFolder();
        var path = folder.Write("a.pdf", CreateDocument(1));

        // Act / Assert: there is nothing to write
        Assert.Throws<InvalidOperationException>(() => Run(folder, MetadataCommand.Run, path, "--xmp-out", folder.File("x.xml")));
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
