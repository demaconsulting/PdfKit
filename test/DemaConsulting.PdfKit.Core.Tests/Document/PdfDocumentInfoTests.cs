using System.Text;
using DemaConsulting.PdfKit.Core.Tests.TestSupport;
using DemaConsulting.PdfKit.Objects;

namespace DemaConsulting.PdfKit.Core.Tests.Document;

/// <summary>
///     Unit tests for the PdfDocumentInfo unit: <see cref="PdfDocumentInfo"/>.
/// </summary>
/// <remarks>
///     The information dictionary is built in memory and indirect values are supplied by the in-memory
///     <see cref="TestObjectResolver"/>, so the unit is tested without the document or the parser.
/// </remarks>
public class PdfDocumentInfoTests
{
    /// <summary>
    ///     Proves that every text entry is decoded, whatever the string encoding.
    /// </summary>
    [Fact]
    public void PdfDocumentInfo_Constructor_TextEntries_DecodesEveryEntry()
    {
        // Arrange: PDFDocEncoding, UTF-16BE, and UTF-8 strings, and a hexadecimal string
        var utf16 = new byte[] { 0xFE, 0xFF }.Concat(Encoding.BigEndianUnicode.GetBytes("Author \u00DC")).ToArray();
        var utf8 = new byte[] { 0xEF, 0xBB, 0xBF }.Concat(Encoding.UTF8.GetBytes("Th\u00E9me")).ToArray();
        var dictionary = new PdfDictionary
        {
            [PdfName.Title] = Text("Annual Report"),
            [PdfName.Author] = new PdfString(utf16),
            [PdfName.Subject] = new PdfString(utf8),
            [PdfName.Keywords] = new PdfString(Encoding.ASCII.GetBytes("pdf, reading"), PdfStringFormat.Hexadecimal),
            [PdfName.Creator] = Text("Writer"),
            [PdfName.Producer] = Text("PdfKit"),
        };

        // Act: read the information
        var info = new PdfDocumentInfo(dictionary, new TestObjectResolver());

        // Assert: every entry decoded, and the dictionary exposed
        Assert.Equal("Annual Report", info.Title);
        Assert.Equal("Author \u00DC", info.Author);
        Assert.Equal("Th\u00E9me", info.Subject);
        Assert.Equal("pdf, reading", info.Keywords);
        Assert.Equal("Writer", info.Creator);
        Assert.Equal("PdfKit", info.Producer);
        Assert.Same(dictionary, info.Dictionary);
    }

    /// <summary>
    ///     Proves that the creation and modification dates are parsed.
    /// </summary>
    [Fact]
    public void PdfDocumentInfo_Constructor_Dates_ParsesDates()
    {
        // Arrange: both dates, one in the PDF 1.7 apostrophe form
        var dictionary = new PdfDictionary
        {
            [PdfName.CreationDate] = Text("D:20200102030405+01'00'"),
            [PdfName.ModDate] = Text("D:20210102Z"),
        };

        // Act: read the information
        var info = new PdfDocumentInfo(dictionary, new TestObjectResolver());

        // Assert: both dates with their offsets
        Assert.Equal(new DateTimeOffset(2020, 1, 2, 3, 4, 5, TimeSpan.FromHours(1)), info.CreationDate);
        Assert.Equal(new DateTimeOffset(2021, 1, 2, 0, 0, 0, TimeSpan.Zero), info.ModificationDate);
    }

    /// <summary>
    ///     Proves that entries written as indirect references are resolved.
    /// </summary>
    [Fact]
    public void PdfDocumentInfo_Constructor_IndirectEntries_ResolvesReferences()
    {
        // Arrange: the title and creation date stored as separate objects
        var resolver = new TestObjectResolver();
        var dictionary = new PdfDictionary
        {
            [PdfName.Title] = resolver.Add(5, Text("Indirect Title")),
            [PdfName.CreationDate] = resolver.Add(6, Text("D:2019")),
        };

        // Act: read the information
        var info = new PdfDocumentInfo(dictionary, resolver);

        // Assert: the referenced values
        Assert.Equal("Indirect Title", info.Title);
        Assert.Equal(new DateTimeOffset(2019, 1, 1, 0, 0, 0, TimeSpan.Zero), info.CreationDate);
    }

    /// <summary>
    ///     Proves that missing entries, entries of the wrong type, and invalid dates read as null.
    /// </summary>
    [Fact]
    public void PdfDocumentInfo_Constructor_MissingOrInvalidEntries_ReadAsNull()
    {
        // Arrange: a name instead of a string, a number, an invalid date, and a dangling reference
        var dictionary = new PdfDictionary
        {
            [PdfName.Title] = new PdfName("NotAString"),
            [PdfName.Author] = new PdfInteger(42),
            [PdfName.CreationDate] = Text("last Tuesday"),
            [PdfName.ModDate] = new PdfReference(99, 0),
        };

        // Act: read the information
        var info = new PdfDocumentInfo(dictionary, new TestObjectResolver());

        // Assert: every property is null
        Assert.Null(info.Title);
        Assert.Null(info.Author);
        Assert.Null(info.Subject);
        Assert.Null(info.Keywords);
        Assert.Null(info.Creator);
        Assert.Null(info.Producer);
        Assert.Null(info.CreationDate);
        Assert.Null(info.ModificationDate);
    }

    /// <summary>
    ///     Proves that a null argument is rejected.
    /// </summary>
    [Fact]
    public void PdfDocumentInfo_Constructor_NullArgument_ThrowsArgumentNullException()
    {
        // Act / Assert: both arguments are required
        Assert.Throws<ArgumentNullException>(() => new PdfDocumentInfo(null!, new TestObjectResolver()));
        Assert.Throws<ArgumentNullException>(() => new PdfDocumentInfo(new PdfDictionary(), null!));
    }

    /// <summary>
    ///     Creates a literal string from text.
    /// </summary>
    /// <param name="text">The ASCII text.</param>
    /// <returns>The string object.</returns>
    private static PdfString Text(string text) => new(Encoding.ASCII.GetBytes(text));
}
