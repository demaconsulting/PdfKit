using System.Buffers.Binary;
using System.Text;
using DemaConsulting.PdfKit.Core.Tests.TestSupport;
using DemaConsulting.PdfKit.Objects;

namespace DemaConsulting.PdfKit.Core.Tests.Document;

/// <summary>
///     Unit tests for the PdfAOutput unit: <see cref="PdfDocument.EnablePdfA(PdfAConformance)"/> and the entries it
///     writes (identification, synchronized metadata, output intent, associated files), the generated sRGB profile
///     (<see cref="PdfIccProfiles"/>), and <see cref="PdfAConformance"/>.
/// </summary>
/// <remarks>
///     Documents are saved and reopened, so the tests read what a consumer reads; the profile is parsed here byte by byte,
///     independently of the generator.
/// </remarks>
public class PdfAOutputTests
{
    /// <summary>
    ///     The embedded font the tests draw with.
    /// </summary>
    private static readonly PdfEmbeddedFont TestFont = PdfEmbeddedFont.Load(FontFixtures.OpenSans());

    /// <summary>
    ///     Builds a one-page tagged document with a title, a language, and the PDF/A and PDF/UA identification.
    /// </summary>
    /// <param name="conformance">The PDF/A conformance level.</param>
    /// <param name="pdfUaFirst">Whether PDF/UA is enabled before PDF/A.</param>
    /// <returns>The document.</returns>
    internal static PdfDocument BuildTagged(PdfAConformance conformance = PdfAConformance.A3a, bool pdfUaFirst = true)
    {
        var document = PdfDocument.Create();
        var page = document.AddPage(PdfPageSize.A4);
        var content = page.BeginContent();
        var element = document.StructureBuilder.BeginElement(PdfStandardStructureType.P);
        using (content.Tag(element))
        {
            content.BeginText().SetFont(TestFont, 12).MoveText(72, 700).ShowText("PDF/A text").EndText();
        }

        content.Finish();
        element.End();
        document.Language = "en-US";
        document.Info.Author = "Jane Doe";
        if (pdfUaFirst)
        {
            document.StructureBuilder.EnablePdfUa("PDF/A report");
            document.EnablePdfA(conformance);
        }
        else
        {
            document.EnablePdfA(conformance);
            document.StructureBuilder.EnablePdfUa("PDF/A report");
        }

        return document;
    }

    /// <summary>
    ///     Reads a big-endian unsigned integer from a profile.
    /// </summary>
    /// <param name="profile">The profile.</param>
    /// <param name="offset">The offset.</param>
    /// <returns>The value.</returns>
    private static uint UInt(byte[] profile, int offset) => BinaryPrimitives.ReadUInt32BigEndian(profile.AsSpan(offset));

    /// <summary>
    ///     Proves that the generated sRGB profile has the structure of an ICC version 2.1 display profile: the header
    ///     fields, a tag table whose entries are 4-byte aligned and inside the profile, the white point, colorants that
    ///     add up to it, and a monotonic tone curve that follows the sRGB transfer function.
    /// </summary>
    [Fact]
    public void PdfAOutput_SRgbProfile_Layout_IsAValidIccDisplayProfile()
    {
        // Arrange and act: parse the generated profile
        var profile = PdfIccProfiles.SRgb.ToArray();
        var count = (int)UInt(profile, 128);
        var tags = Enumerable.Range(0, count)
            .Select(index => (Signature: Encoding.ASCII.GetString(profile.AsSpan(132 + (12 * index), 4)), Offset: (int)UInt(profile, 136 + (12 * index)), Size: (int)UInt(profile, 140 + (12 * index))))
            .ToDictionary(tag => tag.Signature);

        // Assert: the header
        Assert.Equal((uint)profile.Length, UInt(profile, 0));
        Assert.Equal(0u, (uint)profile.Length % 4);
        Assert.Equal(0x02100000u, UInt(profile, 8));
        Assert.Equal("mntr", Encoding.ASCII.GetString(profile.AsSpan(12, 4)));
        Assert.Equal("RGB ", Encoding.ASCII.GetString(profile.AsSpan(16, 4)));
        Assert.Equal("XYZ ", Encoding.ASCII.GetString(profile.AsSpan(20, 4)));
        Assert.Equal("acsp", Encoding.ASCII.GetString(profile.AsSpan(36, 4)));
        Assert.Equal((0xF6D6u, 0x10000u, 0xD32Du), (UInt(profile, 68), UInt(profile, 72), UInt(profile, 76)));
        Assert.True(profile.AsSpan(100, 28).ToArray().All(value => value == 0));

        // Assert: the tag table
        Assert.Equal(["bTRC", "bXYZ", "cprt", "desc", "gTRC", "gXYZ", "rTRC", "rXYZ", "wtpt"], tags.Keys.Order(StringComparer.Ordinal));
        Assert.All(tags.Values, tag =>
        {
            Assert.Equal(0, tag.Offset % 4);
            Assert.True(tag.Offset >= 128 + 4 + (12 * count));
            Assert.True(tag.Offset + tag.Size <= profile.Length);
        });
        Assert.Equal((tags["rTRC"].Offset, tags["rTRC"].Offset), (tags["gTRC"].Offset, tags["bTRC"].Offset));

        // Assert: the colorants add up to the D50 white point
        double Xyz(string signature, int index) => (int)UInt(profile, tags[signature].Offset + 8 + (4 * index)) / 65536.0;
        var white = Enumerable.Range(0, 3).Select(index => Xyz("wtpt", index)).ToArray();
        var sum = Enumerable.Range(0, 3).Select(index => Xyz("rXYZ", index) + Xyz("gXYZ", index) + Xyz("bXYZ", index)).ToArray();
        Assert.Equal([0.9642, 1.0, 0.8249], white, new DoubleComparer(0.0001));
        Assert.Equal(white, sum, new DoubleComparer(0.001));

        // Assert: the tone curve is monotonic, spans the range, and follows the sRGB function at the middle
        var curve = tags["rTRC"];
        var samples = (int)UInt(profile, curve.Offset + 8);
        var values = Enumerable.Range(0, samples).Select(index => (int)BinaryPrimitives.ReadUInt16BigEndian(profile.AsSpan(curve.Offset + 12 + (2 * index)))).ToArray();
        Assert.Equal(12 + (2 * samples), curve.Size);
        Assert.Equal((0, 65535), (values[0], values[^1]));
        Assert.Equal(values.Order(), values);
        var middle = (double)(samples / 2) / (samples - 1);
        Assert.Equal(Math.Pow((middle + 0.055) / 1.055, 2.4) * 65535, values[samples / 2], 1.0);

        // Assert: the text tags are NUL-terminated ASCII and the generator's header check accepts the profile
        Assert.Equal("text", Encoding.ASCII.GetString(profile.AsSpan(tags["cprt"].Offset, 4)));
        Assert.Equal(0, profile[tags["cprt"].Offset + tags["cprt"].Size - 1]);
        Assert.Equal("desc", Encoding.ASCII.GetString(profile.AsSpan(tags["desc"].Offset, 4)));
        Assert.Null(PdfIccProfiles.CheckHeader(profile, 3));
    }

    /// <summary>
    ///     Proves that the profile header check refuses what an output intent cannot use: a short profile, a missing
    ///     signature, an oversized length, a profile version or class that PDF/A does not allow, and a color space that
    ///     does not match the declared number of components.
    /// </summary>
    [Fact]
    public void PdfAOutput_CheckHeader_InvalidHeaders_Described()
    {
        // Arrange: variations of the valid profile
        var valid = PdfIccProfiles.SRgb.ToArray();
        byte[] Changed(Action<byte[]> change)
        {
            var copy = (byte[])valid.Clone();
            change(copy);
            return copy;
        }

        // Act and assert: each defect is described
        Assert.Contains("shorter", PdfIccProfiles.CheckHeader(valid.AsSpan(0, 64), 3));
        Assert.Contains("acsp", PdfIccProfiles.CheckHeader(Changed(profile => profile[36] = 0), 3));
        Assert.Contains("larger", PdfIccProfiles.CheckHeader(valid.AsSpan(0, 200), 3));
        Assert.Contains("smaller", PdfIccProfiles.CheckHeader(Changed(profile => profile.AsSpan(0, 4).Clear()), 3));
        Assert.Contains("smaller", PdfIccProfiles.CheckHeader(Changed(profile => BinaryPrimitives.WriteUInt32BigEndian(profile, 127)), 3));
        Assert.Contains("version", PdfIccProfiles.CheckHeader(Changed(profile => profile[8] = 3), 3));
        Assert.Contains("is not mntr or prtr", PdfIccProfiles.CheckHeader(Changed(profile => profile[12] = (byte)'x'), 3));
        Assert.Contains("class 'scnr'", PdfIccProfiles.CheckHeader(Changed(profile => "scnr"u8.CopyTo(profile.AsSpan(12))), 3));
        Assert.Contains("class 'spac'", PdfIccProfiles.CheckHeader(Changed(profile => "spac"u8.CopyTo(profile.AsSpan(12))), 3));
        Assert.Null(PdfIccProfiles.CheckHeader(Changed(profile => "prtr"u8.CopyTo(profile.AsSpan(12))), 3));
        Assert.Contains("/N 4", PdfIccProfiles.CheckHeader(valid, 4));
        Assert.Null(PdfIccProfiles.CheckHeader(Changed(profile => profile[8] = 4), 3));
        Assert.Equal("sRGB IEC61966-2.1", PdfIccProfiles.SRgbName);
    }

    /// <summary>
    ///     Proves that the highest ICC major version is a parameter of the header check: PDF/A-1 allows version 2 only,
    ///     and the other parts allow 2 and 4.
    /// </summary>
    [Fact]
    public void PdfAOutput_CheckHeader_MaxMajorVersion_LimitsTheProfileVersion()
    {
        // Arrange
        var version2 = PdfIccProfiles.SRgb.ToArray();
        var version4 = (byte[])version2.Clone();
        version4[8] = 4;

        // Act and assert
        Assert.Null(PdfIccProfiles.CheckHeader(version2, 3, 2));
        Assert.Equal("the profile version 4 is not 2", PdfIccProfiles.CheckHeader(version4, 3, 2));
        Assert.Null(PdfIccProfiles.CheckHeader(version4, 3, 4));
        Assert.Equal("the profile version 3 is not 2 or 4", PdfIccProfiles.CheckHeader(version2.Select((value, index) => index == 8 ? (byte)3 : value).ToArray(), 3));
    }

    /// <summary>
    ///     Proves that only the PDF/A-3 levels can be written: the levels of the other parts are checked, not written, and
    ///     an undefined value is refused too, without changing the level that was enabled.
    /// </summary>
    /// <param name="level">The level that cannot be written.</param>
    [Theory]
    [InlineData(PdfAConformance.A1a)]
    [InlineData(PdfAConformance.A1b)]
    [InlineData(PdfAConformance.A2a)]
    [InlineData(PdfAConformance.A2b)]
    [InlineData(PdfAConformance.A2u)]
    [InlineData(PdfAConformance.A4)]
    [InlineData(PdfAConformance.A4e)]
    [InlineData(PdfAConformance.A4f)]
    [InlineData((PdfAConformance)99)]
    public void PdfAOutput_EnablePdfA_LevelOfAnotherPart_Throws(PdfAConformance level)
    {
        // Arrange
        using var document = PdfDocument.Create();
        document.EnablePdfA(PdfAConformance.A3u);

        // Act
        var exception = Assert.Throws<ArgumentOutOfRangeException>(() => document.EnablePdfA(level));

        // Assert
        Assert.Equal("conformance", exception.ParamName);
        Assert.Contains("Only the PDF/A-3 levels", exception.Message);
        Assert.Equal(PdfAConformance.A3u, document.PdfA);
    }

    /// <summary>
    ///     Proves that the shipped values of the PDF/A-3 members stay and that the members of the other parts follow them.
    /// </summary>
    [Fact]
    public void PdfAOutput_PdfAConformance_Values_Pdf3FirstThenOtherParts()
    {
        // Arrange and act
        var values = Enum.GetValues<PdfAConformance>().Select(level => (level.ToString(), (int)level)).ToList();

        // Assert
        Assert.Equal(
            [("A3a", 0), ("A3b", 1), ("A3u", 2), ("A1a", 3), ("A1b", 4), ("A2a", 5), ("A2b", 6), ("A2u", 7), ("A4", 8), ("A4e", 9), ("A4f", 10)],
            values);
    }

    /// <summary>
    ///     Proves that a document enabled for PDF/A-3a with PDF/UA-1 saves with the identification, the extension schema
    ///     of the PDF/UA identification, the synchronized information and metadata, the output intent with the embedded
    ///     profile, the file identifier, and the binary comment, in either order of enabling, and that the checker finds
    ///     nothing.
    /// </summary>
    /// <param name="pdfUaFirst">Whether PDF/UA is enabled before PDF/A.</param>
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void PdfAOutput_EnablePdfA_TaggedDocument_WritesAllDocumentLevelEntries(bool pdfUaFirst)
    {
        // Arrange and act: build, save, and reopen
        using var built = BuildTagged(PdfAConformance.A3a, pdfUaFirst);
        var bytes = built.ToArray();
        using var document = PdfDocument.Open(bytes);
        var xmp = Assert.IsType<PdfXmpInfo>(document.GetXmpInfo());
        var xml = Assert.IsType<System.Xml.Linq.XDocument>(document.GetXmpMetadataDocument());
        var intent = Assert.IsType<PdfDictionary>(document.Resolve(Assert.Single(Assert.IsType<PdfArray>(document.Resolve(document.Catalog["OutputIntents"])))));
        var profile = Assert.IsType<PdfStream>(document.Resolve(intent["DestOutputProfile"]));

        // Assert: the identification, both parts, the title, the author, and the extension schema
        Assert.Equal(new PdfAIdentification(3, "A", null, null), xmp.PdfA);
        Assert.Equal(1, xmp.PdfUaPart);
        Assert.Equal("PDF/A report", xmp.Title);
        Assert.Equal(["Jane Doe"], xmp.Creators);
        Assert.Contains("PDF/UA identification schema", xml.ToString());
        Assert.Empty(PdfAMetadata.FindNamespacesWithoutDescription(xml));

        // Assert: the information and the XMP agree, with a producer and dates added
        Assert.Equal("DemaConsulting.PdfKit", document.Info.Producer);
        Assert.Equal("DemaConsulting.PdfKit", xmp.Producer);
        Assert.NotNull(document.Info.CreationDate);
        Assert.Equal(document.Info.CreationDate, xmp.CreationDate);
        Assert.Equal(document.Info.ModificationDate, xmp.ModificationDate);

        // Assert: the output intent and its profile
        Assert.Equal(("GTS_PDFA1", "sRGB IEC61966-2.1"), (((PdfName)intent["S"]).Value, ((PdfString)intent["OutputConditionIdentifier"]).ToText()));
        Assert.Equal("sRGB IEC61966-2.1", ((PdfString)intent["Info"]).ToText());
        Assert.Equal(3, ((PdfInteger)profile.Dictionary["N"]).Value);
        Assert.Equal(PdfIccProfiles.SRgb.ToArray(), profile.GetDecodedData(document));

        // Assert: the header has a binary comment, the trailer an identifier, and the checkers find nothing
        Assert.Equal("%PDF-1.7\n%", Encoding.ASCII.GetString(bytes, 0, 10));
        Assert.True(bytes[10] >= 0x80 && bytes[11] >= 0x80 && bytes[12] >= 0x80 && bytes[13] >= 0x80);
        Assert.Equal(2, Assert.IsType<PdfArray>(document.Resolve(document.Trailer["ID"])).Count);
        Assert.Empty(PdfAChecker.Check(document));
        Assert.Empty(PdfUaChecker.Check(document));
    }

    /// <summary>
    ///     Proves that the three conformance levels write their letter and that saving twice reuses the metadata stream
    ///     and the output intent instead of writing them again.
    /// </summary>
    [Fact]
    public void PdfAOutput_EnablePdfA_LevelsAndRepeatedSaves_LetterWrittenAndObjectsReused()
    {
        // Arrange and act: each level, and two saves of one document
        var letters = new[] { PdfAConformance.A3a, PdfAConformance.A3b, PdfAConformance.A3u }.Select(level =>
        {
            using var built = PdfDocument.Create();
            built.AddPage(PdfPageSize.A4);
            built.EnablePdfA(level);
            using var reopened = PdfDocument.Open(built.ToArray());
            return reopened.GetXmpInfo()!.PdfA!.Conformance;
        }).ToList();
        using var twice = PdfDocument.Create();
        twice.AddPage(PdfPageSize.A4);
        twice.EnablePdfA(PdfAConformance.A3b);
        var metadata = twice.Catalog["Metadata"];
        var created = twice.Info.CreationDate;
        twice.ToArray();
        twice.ToArray();

        // Assert
        Assert.Equal(["A", "B", "U"], letters);
        Assert.Same(metadata, twice.Catalog["Metadata"]);
        Assert.Single(Assert.IsType<PdfArray>(twice.Catalog["OutputIntents"]));
        Assert.Equal(created, twice.Info.CreationDate);
        Assert.Equal(PdfAConformance.A3b, twice.PdfA);
    }

    /// <summary>
    ///     Proves that information set after enabling PDF/A is synchronized into the XMP metadata when the document is
    ///     saved, replacing earlier values, and that other properties of existing metadata and an existing PDF/A output
    ///     intent are kept.
    /// </summary>
    [Fact]
    public void PdfAOutput_EnablePdfA_ExistingMetadataAndInformationChangedLater_SynchronizedAtSave()
    {
        // Arrange: existing XMP with an unrelated property and a title, and an existing output intent
        using var built = PdfDocument.Create();
        built.AddPage(PdfPageSize.A4);
        built.SetXmpMetadata("""
            <x:xmpmeta xmlns:x="adobe:ns:meta/"><rdf:RDF xmlns:rdf="http://www.w3.org/1999/02/22-rdf-syntax-ns#"><rdf:Description rdf:about="" xmlns:xmp="http://ns.adobe.com/xap/1.0/" xmlns:dc="http://purl.org/dc/elements/1.1/" xmp:Rating="4" dc:format="application/pdf"><dc:title><rdf:Alt><rdf:li xml:lang="x-default">Old title</rdf:li></rdf:Alt></dc:title></rdf:Description></rdf:RDF></x:xmpmeta>
            """);
        built.Catalog["OutputIntents"] = new PdfArray
        {
            new PdfDictionary
            {
                ["S"] = new PdfName("GTS_PDFA1"),
                ["OutputConditionIdentifier"] = PdfString.FromText("Custom"),
                ["DestOutputProfile"] = built.AddObject(PdfStream.Create(PdfIccProfiles.SRgb.Span, null, new PdfDictionary { ["N"] = new PdfInteger(3) })),
            },
        };
        built.EnablePdfA(PdfAConformance.A3b);

        // Act: change the information afterwards, with a date in another offset, then save
        var created = new DateTimeOffset(2026, 2, 3, 4, 5, 6, TimeSpan.FromHours(-5));
        built.Info.Title = "New title";
        built.Info.Subject = "About things";
        built.Info.Keywords = "a, b";
        built.Info.Creator = "Writer";
        built.Info.CreationDate = created;
        built.Info.Trapped = PdfTrapped.Unknown;
        using var document = PdfDocument.Open(built.ToArray());
        var xmp = Assert.IsType<PdfXmpInfo>(document.GetXmpInfo());
        var text = document.GetXmpMetadata()!;

        // Assert: synchronized values, kept properties, and the single existing output intent
        Assert.Equal(("New title", "About things", "a, b", "Writer"), (xmp.Title, xmp.Description, xmp.Keywords, xmp.CreatorTool));
        Assert.Equal(created, xmp.CreationDate);
        Assert.Contains("2026-02-03T04:05:06-05:00", text);
        Assert.Contains("xmp:Rating=\"4\"", text);
        Assert.Contains("<pdf:Trapped>Unknown</pdf:Trapped>", text);
        Assert.Contains("dc:format=\"application/pdf\"", text);
        Assert.DoesNotContain("Old title", text);
        Assert.Single(Assert.IsType<PdfArray>(document.Resolve(document.Catalog["OutputIntents"])));
        Assert.Empty(PdfAChecker.Check(document));
    }

    /// <summary>
    ///     Proves that an information value cleared after an earlier PDF/A save is removed from the XMP metadata by the
    ///     next save, in a full save and in an incremental update, so that the two stay synchronized.
    /// </summary>
    /// <param name="incremental"><see langword="true"/> to save incrementally.</param>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void PdfAOutput_EnablePdfA_InformationClearedAfterSave_RemovedFromXmpAtNextSave(bool incremental)
    {
        // Arrange: a PDF/A document saved once with every information value
        using var source = PdfDocument.Create();
        source.AddPage(PdfPageSize.A4);
        source.Info.Title = "Title";
        source.Info.Author = "Author";
        source.Info.Subject = "Subject";
        source.Info.Keywords = "Keywords";
        source.Info.Creator = "Creator";
        source.Info.Producer = "Producer";
        source.Info.CreationDate = new DateTimeOffset(2026, 1, 2, 3, 4, 5, TimeSpan.Zero);
        source.Info.ModificationDate = new DateTimeOffset(2026, 1, 2, 3, 4, 6, TimeSpan.Zero);
        source.Info.Trapped = PdfTrapped.True;
        source.EnablePdfA(PdfAConformance.A3b);
        using var document = PdfDocument.Open(source.ToArray());
        document.EnablePdfA(PdfAConformance.A3b);
        var options = incremental ? new PdfSaveOptions { Mode = PdfSaveMode.Incremental } : null;
        document.ToArray(options);

        // Act: clear some values and save again
        document.Info.Title = null;
        document.Info.Author = null;
        document.Info.Subject = null;
        document.Info.Keywords = null;
        document.Info.Creator = null;
        document.Info.Trapped = null;
        using var reopened = PdfDocument.Open(document.ToArray(options));
        var xmp = Assert.IsType<PdfXmpInfo>(reopened.GetXmpInfo());
        var text = reopened.GetXmpMetadata()!;

        // Assert: the cleared values are gone from the XMP, the others are kept
        Assert.Null(xmp.Title);
        Assert.Null(xmp.Description);
        Assert.Null(xmp.Keywords);
        Assert.Null(xmp.CreatorTool);
        Assert.DoesNotContain("Title", text);
        Assert.DoesNotContain("Author", text);
        Assert.DoesNotContain("Subject", text);
        Assert.DoesNotContain("Trapped", text);
        Assert.Equal("Producer", xmp.Producer);
        Assert.NotNull(xmp.CreationDate);
    }

    /// <summary>
    ///     Proves that an incomplete extension schema description of the PDF/UA identification is repaired, and that the
    ///     prefix the metadata binds for it is the one the description declares.
    /// </summary>
    /// <param name="prefix">The prefix the metadata binds to the PDF/UA namespace.</param>
    /// <param name="existing">The existing extension schema markup, or empty for none.</param>
    [Theory]
    [InlineData("pdfuaid", "")]
    [InlineData("ua", "")]
    [InlineData("pdfuaid", "<pdfaExtension:schemas xmlns:pdfaExtension=\"http://www.aiim.org/pdfa/ns/extension/\" xmlns:pdfaSchema=\"http://www.aiim.org/pdfa/ns/schema#\"><rdf:Bag><rdf:li rdf:parseType=\"Resource\"><pdfaSchema:namespaceURI>http://www.aiim.org/pdfua/ns/id/</pdfaSchema:namespaceURI></rdf:li></rdf:Bag></pdfaExtension:schemas>")]
    [InlineData("ua", "<pdfaExtension:schemas xmlns:pdfaExtension=\"http://www.aiim.org/pdfa/ns/extension/\" xmlns:pdfaSchema=\"http://www.aiim.org/pdfa/ns/schema#\" xmlns:pdfaProperty=\"http://www.aiim.org/pdfa/ns/property#\"><rdf:Bag><rdf:li rdf:parseType=\"Resource\"><pdfaSchema:schema>PDF/UA</pdfaSchema:schema><pdfaSchema:namespaceURI>http://www.aiim.org/pdfua/ns/id/</pdfaSchema:namespaceURI><pdfaSchema:prefix>pdfuaid</pdfaSchema:prefix><pdfaSchema:property><rdf:Seq><rdf:li rdf:parseType=\"Resource\"><pdfaProperty:name>part</pdfaProperty:name></rdf:li></rdf:Seq></pdfaSchema:property></rdf:li></rdf:Bag></pdfaExtension:schemas>")]
    public void PdfAOutput_EnablePdfA_IncompleteOrOtherPrefixExtensionSchema_CompleteDescriptionWritten(string prefix, string existing)
    {
        // Arrange: PDF/UA metadata with the given prefix and the given (incomplete) description
        using var built = PdfDocument.Create();
        built.AddPage(PdfPageSize.A4);
        built.SetXmpMetadata(
            $"<x:xmpmeta xmlns:x=\"adobe:ns:meta/\"><rdf:RDF xmlns:rdf=\"http://www.w3.org/1999/02/22-rdf-syntax-ns#\"><rdf:Description rdf:about=\"\" xmlns:{prefix}=\"http://www.aiim.org/pdfua/ns/id/\">" +
            $"<{prefix}:part>1</{prefix}:part>{existing}</rdf:Description></rdf:RDF></x:xmpmeta>");

        // Act
        built.EnablePdfA(PdfAConformance.A3b);
        using var document = PdfDocument.Open(built.ToArray());
        var text = document.GetXmpMetadata()!;

        // Assert: exactly one complete description with the prefix of the metadata, and nothing left to report
        Assert.Equal(1, text.Split("<pdfaSchema:namespaceURI>http://www.aiim.org/pdfua/ns/id/", StringSplitOptions.None).Length - 1);
        Assert.Contains($"<pdfaSchema:prefix>{prefix}</pdfaSchema:prefix>", text, StringComparison.Ordinal);
        Assert.Contains("<pdfaProperty:name>part</pdfaProperty:name>", text, StringComparison.Ordinal);
        Assert.DoesNotContain(PdfAChecker.Check(document), issue => issue.Kind == PdfAIssueKind.MissingExtensionSchema);
    }

    /// <summary>
    ///     Proves that a file embedded without a relationship becomes an associated file when PDF/A output is enabled
    ///     (relationship Unspecified, listed in the catalog's associated files, with a media type and a modification date),
    ///     and that a file with a relationship keeps it.
    /// </summary>
    [Fact]
    public void PdfAOutput_EnablePdfA_EmbeddedFiles_BecomeAssociatedFiles()
    {
        // Arrange: one file without options, one with a relationship, and PDF/A enabled before the files are added
        using var built = PdfDocument.Create();
        built.AddPage(PdfPageSize.A4);
        built.EnablePdfA(PdfAConformance.A3b);
        built.EmbeddedFileBuilder.Add("notes.txt", "notes"u8.ToArray());
        built.EmbeddedFileBuilder.Add("source.md", "# T"u8.ToArray(), new PdfEmbeddedFileOptions
        {
            MediaType = "text/markdown",
            Relationship = PdfAssociatedFileRelationship.Source,
        });

        // Act
        using var document = PdfDocument.Open(built.ToArray());
        var files = document.EmbeddedFiles.ToDictionary(file => file.Name!, StringComparer.Ordinal);
        var associated = Assert.IsType<PdfArray>(document.Resolve(document.Catalog["AF"]));

        // Assert
        Assert.Equal(2, associated.Count);
        Assert.Equal(("Unspecified", "application/octet-stream"), (files["notes.txt"].Relationship, files["notes.txt"].MediaType));
        Assert.NotNull(files["notes.txt"].ModificationDate);
        Assert.Equal(("Source", "text/markdown"), (files["source.md"].Relationship, files["source.md"].MediaType));
        Assert.All(files.Values, file => Assert.True(file.Source.HasFlag(PdfEmbeddedFileSources.Associated)));
        Assert.Empty(PdfAChecker.Check(document));
    }

    /// <summary>
    ///     Proves that an undefined level and a disposed document are refused, and that an encrypted document cannot be
    ///     saved as it is, because PDF/A forbids encryption and writing it is not supported.
    /// </summary>
    [Fact]
    public void PdfAOutput_EnablePdfA_InvalidUse_Refused()
    {
        // Arrange
        using var document = PdfDocument.Create();
        using var encrypted = PdfDocument.Open(FixtureLoader.Load("encrypted-rc4-128-r3-user-password.pdf"), "user-secret");
        using var disposed = PdfDocument.Create();
        disposed.Dispose();

        // Act
        encrypted.EnablePdfA(PdfAConformance.A3b);
        using var decrypted = PdfDocument.Open(encrypted.ToArray(new PdfSaveOptions { RemoveEncryption = true }));

        // Assert: the refusals, and the decrypted copy carries the identification and passes the encryption check
        Assert.Throws<ArgumentOutOfRangeException>(() => document.EnablePdfA((PdfAConformance)99));
        Assert.Throws<ObjectDisposedException>(() => disposed.EnablePdfA(PdfAConformance.A3b));
        Assert.Throws<ObjectDisposedException>(() => disposed.PdfA);
        Assert.Null(document.PdfA);
        Assert.Throws<PdfUnsupportedFeatureException>(() => encrypted.ToArray());
        Assert.Equal(3, decrypted.GetXmpInfo()!.PdfA!.Part);
        Assert.DoesNotContain(PdfAChecker.Check(decrypted), issue => issue.Kind == PdfAIssueKind.Encrypted);
    }

    /// <summary>
    ///     Compares doubles within a tolerance.
    /// </summary>
    /// <param name="tolerance">The largest accepted difference.</param>
    private sealed class DoubleComparer(double tolerance) : IEqualityComparer<double>
    {
        /// <inheritdoc/>
        public bool Equals(double x, double y) => Math.Abs(x - y) <= tolerance;

        /// <inheritdoc/>
        public int GetHashCode(double obj) => obj.GetHashCode();
    }
}
