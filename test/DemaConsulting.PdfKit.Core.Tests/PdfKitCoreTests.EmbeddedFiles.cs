using System.Text;
using DemaConsulting.PdfKit.Core.Tests.TestSupport;

namespace DemaConsulting.PdfKit.Core.Tests;

/// <summary>
///     System-level tests of the embedded files read API.
/// </summary>
/// <remarks>
///     Like the other system tests, the test uses only the public API on a whole PDF file written by the independent
///     <see cref="PdfTestFileBuilder"/> in PDF syntax and opened with <see cref="PdfDocument"/>: a document with an
///     attached, compressed invoice.
/// </remarks>
public partial class PdfKitCoreTests
{
    /// <summary>
    ///     Proves that a document with an attached file is read end to end: the attachment is listed by name with its
    ///     description, media type, and size, its compressed data is extracted and checked against its checksum, a
    ///     tighter limit refuses it, and a document without attachments lists none.
    /// </summary>
    [Fact]
    public void PdfKitCore_EmbeddedFiles_AttachedFile_ListedAndExtracted()
    {
        // Arrange: a document with a compressed XML invoice attached, and one without attachments
        var invoice = EmbeddedFileTestFile.Bytes(string.Concat(Enumerable.Repeat("<line>hello world</line>", 20)));
        using var document = EmbeddedFileTestFile.Open(
            "/Names << /EmbeddedFiles << /Names [(invoice.xml) 10 0 R] >> >>",
            [EmbeddedFileTestFile.Spec("(invoice.xml)", 20, "/Desc (Invoice data) /AFRelationship /Data")],
            more: builder => EmbeddedFileTestFile.Stream(
                builder,
                20,
                invoice,
                $"/Subtype /application{EmbeddedFileTestFile.EscapedSlash}xml /Params << /Size {invoice.Length} >>",
                flate: true));
        using var plain = EmbeddedFileTestFile.Open(string.Empty, []);

        // Act: list the files and extract the attachment
        var file = document.EmbeddedFiles.Find("invoice.xml")!;
        var bytes = file.GetBytes();
        using var stream = file.OpenRead();

        // Assert: the properties
        Assert.Equal(("invoice.xml", "Invoice data", "application/xml", "Data"), (file.Name, file.Description, file.MediaType, file.Relationship));
        Assert.Equal((long)invoice.Length, file.Size);
        Assert.Equal(PdfEmbeddedFileSources.NameTree, file.Source);

        // Assert: the data, and the limit
        Assert.Equal(invoice, bytes);
        Assert.Equal(invoice.Length, stream.Length);
        Assert.Throws<PdfFormatException>(() => file.GetBytes(10));
        Assert.Empty(document.EmbeddedFiles.Issues);
        Assert.Empty(plain.EmbeddedFiles);
        Assert.Contains("hello world", Encoding.ASCII.GetString(bytes), StringComparison.Ordinal);
    }
}
