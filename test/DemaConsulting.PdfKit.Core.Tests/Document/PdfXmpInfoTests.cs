using System.Globalization;
using System.Text;
using System.Xml.Linq;
using DemaConsulting.PdfKit.Core.Tests.TestSupport;

namespace DemaConsulting.PdfKit.Core.Tests.Document;

/// <summary>
///     Unit tests for the PdfXmpInfo unit: <see cref="PdfXmpInfo"/>, <see cref="PdfAIdentification"/>, and the XMP date
///     parser, through <see cref="PdfDocument.GetXmpInfo"/> and the internal packet reader.
/// </summary>
/// <remarks>
///     Packets are written as XML text by <see cref="XmpTestPackets"/>, in the attribute and element forms of RDF, and
///     stored in whole PDF files written in PDF syntax, so every property the reader must find is visible in the test.
/// </remarks>
public class PdfXmpInfoTests
{
    /// <summary>
    ///     Proves that a PDF/A-2b packet whose properties are attributes of the description is read: the PDF/A
    ///     identification, XMP Basic dates with their offsets, and the PDF schema properties.
    /// </summary>
    [Fact]
    public void PdfXmpInfo_GetXmpInfo_PdfA2bAttributeForm_TypedProperties()
    {
        // Arrange: a PDF/A-2b packet with attribute properties
        using var document = XmpTestPackets.Open(XmpTestPackets.PdfA2bAttributes);

        // Act: read the typed view
        var info = document.GetXmpInfo()!;

        // Assert: the PDF/A claim, tool, dates, and PDF schema values
        Assert.True(info.IsWellFormed);
        Assert.Equal(new PdfAIdentification(2, "B", null, null), info.PdfA);
        Assert.Equal("PDF/A-2b", info.PdfA!.ToString());
        Assert.Equal("Writer 9", info.CreatorTool);
        Assert.Equal(new DateTimeOffset(2024, 3, 5, 10, 20, 30, TimeSpan.FromHours(2)), info.CreationDate);
        Assert.Equal(TimeSpan.FromHours(2), info.CreationDate!.Value.Offset);
        Assert.Equal(new DateTimeOffset(2024, 3, 6, 0, 0, 0, TimeSpan.Zero), info.ModificationDate);
        Assert.Equal(("Engine 3", "alpha; beta"), (info.Producer, info.Keywords));

        // Assert: what the packet does not have
        Assert.Null(info.Title);
        Assert.Empty(info.Creators);
        Assert.Null(info.PdfUaPart);
        Assert.Empty(info.Issues);
        Assert.False(info.IsTruncated);
    }

    /// <summary>
    ///     Proves that a packet whose properties are child elements is read: the language alternatives (the default
    ///     item, else the first), the sequence and bags in order without empty items, the date, and the PDF/A
    ///     identification with its revision and amendment.
    /// </summary>
    [Fact]
    public void PdfXmpInfo_GetXmpInfo_ElementForm_AlternativesSequencesAndBags()
    {
        // Arrange: a packet with Alt, Seq, and Bag containers
        using var document = XmpTestPackets.Open(XmpTestPackets.ElementForm);

        // Act: read the typed view
        var info = document.GetXmpInfo()!;

        // Assert: Dublin Core
        Assert.Equal("Title", info.Title);
        Assert.Equal("Premier", info.Description);
        Assert.Equal("(c) Example", info.Rights);
        Assert.Equal(["Ada", "Grace"], info.Creators);
        Assert.Equal(["pdf", "xmp"], info.Subjects);
        Assert.Equal(["en-US"], info.Languages);
        Assert.Equal(new DateTimeOffset(2023, 12, 31, 23, 59, 59, TimeSpan.Zero), info.Date);

        // Assert: XMP Basic with a fraction and a negative offset, the PDF schema, and the identification
        Assert.Equal("Writer 9", info.CreatorTool);
        Assert.Equal(new DateTimeOffset(2024, 3, 5, 10, 20, 30, TimeSpan.FromHours(-5)).AddTicks(TimeSpan.TicksPerSecond / 2), info.CreationDate);
        Assert.Null(info.ModificationDate);
        Assert.Equal("Engine 3", info.Producer);
        Assert.Equal(new PdfAIdentification(3, "U", 2012, "1"), info.PdfA);
        Assert.Equal("PDF/A-3u", info.PdfA!.ToString());
        Assert.Empty(info.Issues);
    }

    /// <summary>
    ///     Proves that the PDF/UA identification and the title of the packet <see cref="PdfStructureBuilder"/> style
    ///     writes are read.
    /// </summary>
    [Fact]
    public void PdfXmpInfo_GetXmpInfo_PdfUa1_PartRevisionAndTitle()
    {
        // Arrange: a PDF/UA-1 packet
        using var document = XmpTestPackets.Open(XmpTestPackets.PdfUa1);

        // Act: read the typed view
        var info = document.GetXmpInfo()!;

        // Assert: the part, the revision, the title, and no PDF/A claim
        Assert.Equal((1, 2024), (info.PdfUaPart, info.PdfUaRevision));
        Assert.Equal("Accessible", info.Title);
        Assert.Null(info.PdfA);
    }

    /// <summary>
    ///     Proves that a document without a metadata stream, and one whose <c>/Metadata</c> is not a stream, gives
    ///     null.
    /// </summary>
    [Fact]
    public void PdfXmpInfo_GetXmpInfo_NoMetadataStream_Null()
    {
        // Arrange: a document without metadata, one whose entry is a number, and a created document
        using var none = EmbeddedFileTestFile.Open(string.Empty, []);
        using var number = EmbeddedFileTestFile.Open("/Metadata 5", []);
        using var created = AnnotationTestFile.CreateDocument(1);

        // Act and assert: no information
        Assert.Null(none.GetXmpInfo());
        Assert.Null(number.GetXmpInfo());
        Assert.Null(created.GetXmpInfo());
    }

    /// <summary>
    ///     Proves that metadata that is not well-formed XML or has a document type definition is not thrown for: the
    ///     information has no properties, <see cref="PdfXmpInfo.IsWellFormed"/> is false, and one issue says why.
    /// </summary>
    /// <param name="text">The metadata text.</param>
    [Theory]
    [InlineData(XmpTestPackets.Malformed)]
    [InlineData(XmpTestPackets.WithDtd)]
    public void PdfXmpInfo_GetXmpInfo_MalformedOrDtd_NotWellFormedWithIssue(string text)
    {
        // Arrange: a document with the damaged metadata
        using var document = XmpTestPackets.Open(text);

        // Act: read the typed view, which the XML getter refuses with an exception
        var info = document.GetXmpInfo()!;

        // Assert: nothing is thrown, and the failure is reported
        Assert.Throws<PdfFormatException>(document.GetXmpMetadataDocument);
        Assert.False(info.IsWellFormed);
        Assert.Null(info.Title);
        var issue = Assert.Single(info.Issues);
        Assert.Equal((PdfIssueKind.MetadataDefect, PdfIssueSeverity.Warning), (issue.Kind, issue.Severity));
        Assert.Contains("XMP", issue.Message, StringComparison.Ordinal);
    }

    /// <summary>
    ///     Proves that a metadata stream whose filter data is damaged gives an information without properties and one
    ///     issue instead of an exception.
    /// </summary>
    [Fact]
    public void PdfXmpInfo_GetXmpInfo_UndecodableStream_NotWellFormedWithIssue()
    {
        // Arrange: a stream that claims Flate compression but holds text
        using var document = XmpTestPackets.Open(Encoding.ASCII.GetBytes("this is not a zlib stream"), "/Type /Metadata /Subtype /XML /Filter /FlateDecode");

        // Act: read the typed view
        var info = document.GetXmpInfo()!;

        // Assert: reported, not thrown
        Assert.False(info.IsWellFormed);
        Assert.Single(info.Issues);
    }

    /// <summary>
    ///     Proves that a packet stored as UTF-16 with a byte order mark is read, as the XMP text getter reads it.
    /// </summary>
    [Fact]
    public void PdfXmpInfo_GetXmpInfo_Utf16Packet_Read()
    {
        // Arrange: the PDF/UA packet as UTF-16 little endian with a byte order mark
        var bytes = Encoding.Unicode.GetPreamble().Concat(Encoding.Unicode.GetBytes(XmpTestPackets.PdfUa1)).ToArray();
        using var document = XmpTestPackets.Open(bytes);

        // Act: read the typed view
        var info = document.GetXmpInfo()!;

        // Assert: the properties are found
        Assert.Equal((1, "Accessible"), (info.PdfUaPart, info.Title));
    }

    /// <summary>
    ///     Proves that a value that is not a number, a part that is not positive, and a date that is not valid are
    ///     reported and read as absent, each once.
    /// </summary>
    [Fact]
    public void PdfXmpInfo_Read_BadValues_ReportedAndAbsent()
    {
        // Arrange: bad integer, part, and dates
        var packet = XmpTestPackets.Wrap(
            "<rdf:Description xmlns:xmp=\"http://ns.adobe.com/xap/1.0/\" xmlns:pdfaid=\"http://www.aiim.org/pdfa/ns/id/\" " +
            "xmlns:pdfuaid=\"http://www.aiim.org/pdfua/ns/id/\" xmlns:dc=\"http://purl.org/dc/elements/1.1/\" " +
            "pdfaid:part=\"0\" pdfuaid:part=\"one\" xmp:CreateDate=\"yesterday\" xmp:ModifyDate=\"2024-02-30\" />");

        // Act: read the packet
        var info = PdfXmpInfo.Read(XDocument.Parse(packet));

        // Assert: absent properties, and a defect for each
        Assert.Null(info.PdfA);
        Assert.Null(info.PdfUaPart);
        Assert.Null(info.CreationDate);
        Assert.Null(info.ModificationDate);
        Assert.Equal(4, info.Issues.Count);
        Assert.All(info.Issues, issue => Assert.Equal(PdfIssueKind.MetadataDefect, issue.Kind));
        Assert.Contains(info.Issues, issue => issue.Message.Contains("pdfuaid:part", StringComparison.Ordinal) && issue.Message.Contains("not an integer", StringComparison.Ordinal));
        Assert.Contains(info.Issues, issue => issue.Message.Contains("pdfaid:part is 0", StringComparison.Ordinal));
        Assert.Contains(info.Issues, issue => issue.Message.Contains("xmp:CreateDate", StringComparison.Ordinal) && issue.Message.Contains("not a date", StringComparison.Ordinal));
    }

    /// <summary>
    ///     Proves that properties are found in any of several descriptions, that the first occurrence of a repeated
    ///     property wins with one issue, and that empty items carry nothing.
    /// </summary>
    [Fact]
    public void PdfXmpInfo_Read_SeveralDescriptions_FirstOccurrenceWins()
    {
        // Arrange: the title twice in two descriptions, the PDF/A part in the second, and an empty title alternative
        var packet = XmpTestPackets.Wrap(
            "<rdf:Description xmlns:dc=\"http://purl.org/dc/elements/1.1/\"><dc:title><rdf:Alt><rdf:li xml:lang=\"x-default\">First</rdf:li></rdf:Alt></dc:title>" +
            "<dc:description><rdf:Alt><rdf:li xml:lang=\"x-default\">  </rdf:li></rdf:Alt></dc:description></rdf:Description>" +
            "<rdf:Description xmlns:dc=\"http://purl.org/dc/elements/1.1/\" xmlns:pdfaid=\"http://www.aiim.org/pdfa/ns/id/\" dc:title=\"Second\" pdfaid:part=\"1\" pdfaid:conformance=\" \" />");

        // Act: read the packet
        var info = PdfXmpInfo.Read(XDocument.Parse(packet));

        // Assert: the first title, one defect for the repeat, no description, and the part with no conformance
        Assert.Equal("First", info.Title);
        Assert.Null(info.Description);
        Assert.Equal(new PdfAIdentification(1, null, null, null), info.PdfA);
        Assert.Equal("PDF/A-1", info.PdfA!.ToString());
        var issue = Assert.Single(info.Issues);
        Assert.Contains("dc:title occurs more than once", issue.Message, StringComparison.Ordinal);
    }

    /// <summary>
    ///     Proves that a packet without any description reads as no properties with one issue, and that a null packet is
    ///     refused.
    /// </summary>
    [Fact]
    public void PdfXmpInfo_Read_NoDescription_IssueAndNullArgumentRefused()
    {
        // Arrange: well-formed XML that is not an XMP packet
        var document = XDocument.Parse("<note>hello</note>");

        // Act: read it
        var info = PdfXmpInfo.Read(document);

        // Assert: well-formed but empty, with a defect
        Assert.True(info.IsWellFormed);
        Assert.Null(info.Title);
        Assert.Single(info.Issues);
        Assert.Throws<ArgumentNullException>(() => PdfXmpInfo.Read(null!));
    }

    /// <summary>
    ///     Proves that hostile packets are bounded: more descriptions than the limit, more items than the limit, and a
    ///     value longer than the limit.
    /// </summary>
    [Fact]
    public void PdfXmpInfo_Read_HostilePackets_BoundedWithIssues()
    {
        // Arrange: too many descriptions, a bag of too many items, and a title of 70,000 characters
        var descriptions = XmpTestPackets.Wrap(string.Concat(Enumerable.Repeat("<rdf:Description/>", PdfXmpInfo.MaxDescriptions + 1)));
        var items = XmpTestPackets.Wrap(
            "<rdf:Description xmlns:dc=\"http://purl.org/dc/elements/1.1/\"><dc:subject><rdf:Bag>" +
            string.Concat(Enumerable.Repeat("<rdf:li>s</rdf:li>", PdfXmpInfo.MaxItems + 5)) +
            "</rdf:Bag></dc:subject></rdf:Description>");
        var longValue = XmpTestPackets.Wrap($"<rdf:Description xmlns:xmp=\"http://ns.adobe.com/xap/1.0/\" xmp:CreatorTool=\"{new string('t', 70_000)}\"/>");

        // Act: read the packets
        var tooMany = PdfXmpInfo.Read(XDocument.Parse(descriptions));
        var manyItems = PdfXmpInfo.Read(XDocument.Parse(items));
        var cut = PdfXmpInfo.Read(XDocument.Parse(longValue));

        // Assert: the description limit is reported as a limit
        Assert.True(tooMany.IsTruncated);
        Assert.Equal("XmpDescriptions", Assert.Single(tooMany.Issues, issue => issue.Kind == PdfIssueKind.LimitReached).LimitName);

        // Assert: the items are cut at the limit, with a defect
        Assert.Equal(PdfXmpInfo.MaxItems, manyItems.Subjects.Count);
        Assert.Contains(manyItems.Issues, issue => issue.Message.Contains("more than 1000 items", StringComparison.Ordinal));

        // Assert: the long value is cut at the limit, with a defect
        Assert.Equal(PdfXmpInfo.MaxValueLength, cut.CreatorTool!.Length);
        Assert.Single(cut.Issues);
    }

    /// <summary>
    ///     Proves that a claim without a conformance level or revision is named by its part alone, and that records with
    ///     the same values are equal.
    /// </summary>
    [Fact]
    public void PdfXmpInfo_PdfAIdentification_ToStringAndEquality_ByValue()
    {
        // Arrange: claims of PDF/A-4 and of PDF/A-1a
        var four = new PdfAIdentification(4, null, 2020, null);
        var oneA = new PdfAIdentification(1, "A", null, null);

        // Act and assert: the short names and value equality
        Assert.Equal("PDF/A-4", four.ToString());
        Assert.Equal("PDF/A-1a", oneA.ToString());
        Assert.Equal(oneA, new PdfAIdentification(1, "A", null, null));
    }

    /// <summary>
    ///     Proves that the XMP date forms are read with absent fields as the earliest value, absent offsets as UTC,
    ///     fractions, and offsets.
    /// </summary>
    /// <param name="text">The XMP date.</param>
    /// <param name="expected">The expected value in round-trip format.</param>
    [Theory]
    [InlineData("2024", "2024-01-01T00:00:00.0000000+00:00")]
    [InlineData("2024-03", "2024-03-01T00:00:00.0000000+00:00")]
    [InlineData("2024-03-05", "2024-03-05T00:00:00.0000000+00:00")]
    [InlineData("2024-03-05T10:20", "2024-03-05T10:20:00.0000000+00:00")]
    [InlineData("2024-03-05T10:20:30", "2024-03-05T10:20:30.0000000+00:00")]
    [InlineData("2024-03-05T10:20:30Z", "2024-03-05T10:20:30.0000000+00:00")]
    [InlineData("2024-03-05T10:20:30.25+05:30", "2024-03-05T10:20:30.2500000+05:30")]
    [InlineData("2024-03-05T10:20-08:00", "2024-03-05T10:20:00.0000000-08:00")]
    [InlineData("  2024-03-05T10:20:30.123456789Z ", "2024-03-05T10:20:30.1234567+00:00")]
    public void PdfXmpInfo_XmpDate_ValidForms_Parsed(string text, string expected)
    {
        // Act: parse the date
        var parsed = XmpDate.TryParse(text, out var value);

        // Assert: parsed, with the offset kept
        Assert.True(parsed);
        Assert.Equal(expected, value.ToString("O", CultureInfo.InvariantCulture));
    }

    /// <summary>
    ///     Proves that text that is not an XMP date is refused without an exception.
    /// </summary>
    /// <param name="text">The text.</param>
    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("20")]
    [InlineData("0000")]
    [InlineData("2024-13")]
    [InlineData("2024-02-30")]
    [InlineData("2024-03-05T25:00")]
    [InlineData("2024-03-05T10")]
    [InlineData("2024-03-05T10:20:30.")]
    [InlineData("2024-03-05T10:20:60")]
    [InlineData("2024-03-05T10:20:30+1")]
    [InlineData("2024-03-05T10:20:30+10:75")]
    [InlineData("2024-03-05T10:20:30+15:00")]
    [InlineData("2024-03-05 10:20")]
    [InlineData("2024-03-05T10:20:30Z extra")]
    [InlineData("abc")]
    public void PdfXmpInfo_XmpDate_InvalidText_Refused(string? text)
    {
        // Act: parse the text
        var parsed = XmpDate.TryParse(text, out var value);

        // Assert: refused with the default value
        Assert.False(parsed);
        Assert.Equal(default, value);
    }

    /// <summary>
    ///     Proves that the claim a document's XMP metadata makes maps to a conformance level of the checker when it is a
    ///     valid level of a part, and not otherwise, for claims read from real metadata.
    /// </summary>
    /// <param name="part">The claimed part.</param>
    /// <param name="conformance">The claimed letter.</param>
    /// <param name="revision">The claimed revision.</param>
    /// <param name="expected">The level the claim maps to, or null when it is not a valid level.</param>
    [Theory]
    [InlineData(2, "B", null, PdfAConformance.A2b)]
    [InlineData(2, "A", null, PdfAConformance.A2a)]
    [InlineData(3, "U", null, PdfAConformance.A3u)]
    [InlineData(1, "B", null, PdfAConformance.A1b)]
    [InlineData(4, "F", 2020, PdfAConformance.A4f)]
    [InlineData(4, null, 2020, PdfAConformance.A4)]
    [InlineData(4, "F", null, null)]
    [InlineData(2, "x", null, null)]
    [InlineData(5, "B", null, null)]
    public void PdfXmpInfo_TryGetConformance_ClaimReadFromMetadata_MapsToLevel(int part, string? conformance, int? revision, PdfAConformance? expected)
    {
        // Arrange: a document whose metadata makes the claim
        using var document = PdfATestDocuments.Claiming(part, conformance, revision);

        // Act: read the claim and map it
        var claim = document.GetXmpInfo()!.PdfA!;
        var mapped = claim.TryGetConformance(out var level);

        // Assert
        Assert.Equal(expected is not null, mapped);
        Assert.Equal(expected ?? default, level);
    }
}
