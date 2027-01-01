using DemaConsulting.PdfKit.Core.Tests.TestSupport;
using DemaConsulting.PdfKit.Objects;

namespace DemaConsulting.PdfKit.Core.Tests.Document;

/// <summary>
///     Unit tests for the PdfAChecker unit: <see cref="PdfAChecker"/>, <see cref="PdfAIssue"/>, and
///     <see cref="PdfAIssueKind"/>.
/// </summary>
/// <remarks>
///     Documents are built, saved, and reopened, so the checker reads what a consumer reads; defects are introduced
///     through the public object model before saving or on the reopened document.
/// </remarks>
public class PdfACheckerTests
{
    /// <summary>
    ///     Builds a saved one-page document that is enabled for PDF/A and drawn with an embedded font, changed before it
    ///     is saved.
    /// </summary>
    /// <param name="conformance">The conformance level.</param>
    /// <param name="configure">Changes the document before it is saved, or null.</param>
    /// <returns>The saved document, opened again.</returns>
    private static PdfDocument Build(PdfAConformance conformance = PdfAConformance.A3b, Action<PdfDocument>? configure = null)
    {
        using var built = PdfDocument.Create();
        var page = built.AddPage(PdfPageSize.A4);
        page.BeginContent().BeginText().SetFont(PdfEmbeddedFont.Load(FontFixtures.OpenSans()), 12).MoveText(72, 700).ShowText("Text").EndText().Finish();
        built.Info.Title = "Report";
        built.EnablePdfA(conformance);
        configure?.Invoke(built);
        return PdfDocument.Open(built.ToArray());
    }

    /// <summary>
    ///     Gets the kinds of the problems found in a document.
    /// </summary>
    /// <param name="document">The document.</param>
    /// <returns>The kinds in report order.</returns>
    private static List<PdfAIssueKind> Kinds(PdfDocument document) => PdfAChecker.Check(document).Select(issue => issue.Kind).ToList();

    /// <summary>
    ///     Adds a catalog entry with an object that the writer reaches from the catalog.
    /// </summary>
    /// <param name="document">The document.</param>
    /// <param name="key">The catalog key.</param>
    /// <param name="value">The object.</param>
    private static void AddToCatalog(PdfDocument document, string key, PdfObject value) => document.Catalog[key] = document.AddObject(value);

    /// <summary>
    ///     Proves that a clean document reports nothing and that a null document is refused.
    /// </summary>
    [Fact]
    public void PdfAChecker_Check_CleanDocument_ReportsNothing()
    {
        // Arrange and act
        using var document = Build();

        // Assert
        Assert.Empty(PdfAChecker.Check(document));
        Assert.Throws<ArgumentNullException>(() => PdfAChecker.Check(null!));
    }

    /// <summary>
    ///     Proves that a plain document with a standard font reports the missing identification, output intent, and
    ///     embedded font, and that a document without metadata is told apart from one with metadata but no identification.
    /// </summary>
    [Fact]
    public void PdfAChecker_Check_PlainDocument_ReportsMissingIdentificationIntentAndFont()
    {
        // Arrange: a document without PDF/A, drawn with a standard font, and one with metadata but no identification
        using var built = PdfDocument.Create();
        built.AddPage(PdfPageSize.A4).BeginContent().BeginText().SetFont(PdfStandardFont.Helvetica, 12).MoveText(72, 700).ShowText("Plain").EndText().Finish();
        using var plain = PdfDocument.Open(built.ToArray());
        using var withMetadata = PdfDocument.Open(BuildWithMetadata("<x:xmpmeta xmlns:x=\"adobe:ns:meta/\"/>"));

        // Act
        var plainIssues = PdfAChecker.Check(plain);

        // Assert
        Assert.Equal([PdfAIssueKind.MissingIdentification, PdfAIssueKind.MissingOutputIntent, PdfAIssueKind.FontNotEmbedded], plainIssues.Select(issue => issue.Kind));
        Assert.Contains("has no XMP metadata", plainIssues[0].Message);
        Assert.Contains("Helvetica", plainIssues[2].Message);
        Assert.Contains(PdfAChecker.Check(withMetadata), issue => issue.Kind == PdfAIssueKind.MissingIdentification && issue.Message.Contains("no pdfaid:part", StringComparison.Ordinal));
    }

    /// <summary>
    ///     Proves that a standard font and a font without a Unicode mapping are reported, the latter only for levels A and U.
    /// </summary>
    /// <param name="conformance">The conformance level.</param>
    /// <param name="unicodeReported">Whether the missing Unicode mapping is reported.</param>
    [Theory]
    [InlineData(PdfAConformance.A3b, false)]
    [InlineData(PdfAConformance.A3u, true)]
    [InlineData(PdfAConformance.A3a, true)]
    public void PdfAChecker_Check_FontsWithoutProgramOrUnicode_ReportedByLevel(PdfAConformance conformance, bool unicodeReported)
    {
        // Arrange: a font dictionary that is neither embedded nor mapped, and a symbolic standard-encoded one
        using var document = Build(conformance, built =>
        {
            AddToCatalog(built, "Probe", new PdfDictionary
            {
                [PdfNames.Type] = new PdfName("Font"),
                [PdfNames.Subtype] = new PdfName("Type1"),
                ["BaseFont"] = new PdfName("Probe"),
            });
        });

        // Act
        var kinds = Kinds(document);

        // Assert
        Assert.Contains(PdfAIssueKind.FontNotEmbedded, kinds);
        Assert.Equal(unicodeReported, kinds.Contains(PdfAIssueKind.MissingUnicodeMapping));
    }

    /// <summary>
    ///     Proves that level A needs a tagged document with a language, and that levels B and U do not.
    /// </summary>
    [Fact]
    public void PdfAChecker_Check_LevelA_NeedsTagsAndLanguage()
    {
        // Arrange and act
        using var levelA = Build(PdfAConformance.A3a);
        using var levelB = Build(PdfAConformance.A3b);
        using var tagged = PdfDocument.Open(PdfAOutputTests.BuildTagged().ToArray());

        // Assert
        Assert.Equal([PdfAIssueKind.NotTagged, PdfAIssueKind.MissingLanguage], Kinds(levelA));
        Assert.Empty(Kinds(levelB));
        Assert.Empty(Kinds(tagged));
    }

    /// <summary>
    ///     Proves that an information dictionary that cannot be read is left out of the comparison with the XMP
    ///     metadata instead of making the check throw (found by fuzzing).
    /// </summary>
    [Fact]
    public void PdfAChecker_Check_UnreadableInformationDictionary_DoesNotThrow()
    {
        // Arrange: a document with well-formed XMP metadata and a damaged information dictionary
        const string xmp = "<?xpacket begin=\"\" id=\"W5M0MpCehiHzreSzNTczkc9d\"?><x:xmpmeta xmlns:x=\"adobe:ns:meta/\"><rdf:RDF xmlns:rdf=\"http://www.w3.org/1999/02/22-rdf-syntax-ns#\"><rdf:Description rdf:about=\"\"/></rdf:RDF></x:xmpmeta><?xpacket end=\"w\"?>";
        using var document = PdfDocument.Open(new PdfTestFileBuilder()
            .Object(1, "<< /Producer <12zz> >>")
            .Object(2, "<< /Type /Pages /Count 1 /Kids [4 0 R] >>")
            .Object(3, "<< /Type /Catalog /Pages 2 0 R /Metadata 5 0 R >>")
            .Object(4, "<< /Type /Page /Parent 2 0 R /MediaBox [0 0 100 100] >>")
            .Stream(5, "/Type /Metadata /Subtype /XML", PdfTestFileBuilder.Latin1(xmp))
            .ClassicXref("/Root 3 0 R /Info 1 0 R")
            .Build());

        // Act: check it
        var issues = PdfAChecker.Check(document);

        // Assert: the check completed and found the missing PDF/A identification
        Assert.Throws<PdfFormatException>(() => document.Info);
        Assert.Contains(issues, issue => issue.Kind == PdfAIssueKind.MissingIdentification);
    }

    /// <summary>
    ///     Proves that a claim of a part that has no checker is reported as unsupported, alone, and that a claim that is
    ///     not a valid level of a part this version checks is reported as a mismatch.
    /// </summary>
    [Fact]
    public void PdfAChecker_Check_WrongIdentification_ReportsUnsupportedOrMismatch()
    {
        // Arrange: part 5, and part 3 with a lower-case letter
        using var part5 = PdfDocument.Open(BuildWithMetadata(Packet("5", "B")));
        using var letter = PdfDocument.Open(BuildWithMetadata(Packet("3", "x")));

        // Act
        var unsupported = PdfAChecker.Check(part5);

        // Assert: part 5 is not checked, so nothing else is reported; the invalid letter is checked as PDF/A-3b
        var issue = Assert.Single(unsupported);
        Assert.Equal(PdfAIssueKind.UnsupportedConformance, issue.Kind);
        Assert.Contains("PDF/A-5b", issue.Message);
        Assert.Contains("PDF/A-1, PDF/A-2, PDF/A-3 and PDF/A-4", issue.Message);
        Assert.Contains("'x'", Assert.Single(PdfAChecker.Check(letter), item => item.Kind == PdfAIssueKind.IdentificationMismatch).Message);
        Assert.Contains(PdfAChecker.Check(letter), item => item.Kind == PdfAIssueKind.MissingOutputIntent);
    }

    /// <summary>
    ///     Builds an XMP packet with a PDF/A identification.
    /// </summary>
    /// <param name="part">The part.</param>
    /// <param name="conformance">The conformance letter.</param>
    /// <returns>The packet.</returns>
    private static string Packet(string part, string conformance) =>
        $"<x:xmpmeta xmlns:x=\"adobe:ns:meta/\"><rdf:RDF xmlns:rdf=\"http://www.w3.org/1999/02/22-rdf-syntax-ns#\"><rdf:Description rdf:about=\"\" xmlns:pdfaid=\"http://www.aiim.org/pdfa/ns/id/\"><pdfaid:part>{part}</pdfaid:part><pdfaid:conformance>{conformance}</pdfaid:conformance></rdf:Description></rdf:RDF></x:xmpmeta>";

    /// <summary>
    ///     Builds a saved document with an output intent and the given metadata text, which PDF/A output is not enabled for.
    /// </summary>
    /// <param name="packet">The XMP packet.</param>
    /// <returns>The saved bytes.</returns>
    private static byte[] BuildWithMetadata(string packet)
    {
        using var built = PdfDocument.Create();
        built.AddPage(PdfPageSize.A4);
        built.SetXmpMetadata(packet);
        return built.ToArray();
    }

    /// <summary>
    ///     Proves that schemas without an extension schema description are reported, including the PDF/UA identification
    ///     in metadata that was not written by PdfKit, and that a described schema is accepted.
    /// </summary>
    [Fact]
    public void PdfAChecker_Check_SchemasWithoutDescription_ReportedUntilDescribed()
    {
        // Arrange: metadata with the PDF/UA identification and a private schema, then the same with the private schema described
        const string Head = "<x:xmpmeta xmlns:x=\"adobe:ns:meta/\"><rdf:RDF xmlns:rdf=\"http://www.w3.org/1999/02/22-rdf-syntax-ns#\"><rdf:Description rdf:about=\"\" xmlns:pdfaid=\"http://www.aiim.org/pdfa/ns/id/\" xmlns:pdfuaid=\"http://www.aiim.org/pdfua/ns/id/\" xmlns:my=\"urn:example:my\" xmlns:pdfaExtension=\"http://www.aiim.org/pdfa/ns/extension/\" xmlns:pdfaSchema=\"http://www.aiim.org/pdfa/ns/schema#\" xmlns:pdfaProperty=\"http://www.aiim.org/pdfa/ns/property#\"><pdfaid:part>3</pdfaid:part><pdfaid:conformance>B</pdfaid:conformance><pdfuaid:part>1</pdfuaid:part><my:Value>1</my:Value>";
        const string Tail = "</rdf:Description></rdf:RDF></x:xmpmeta>";
        const string Described = "<pdfaExtension:schemas><rdf:Bag><rdf:li rdf:parseType=\"Resource\"><pdfaSchema:schema>My schema</pdfaSchema:schema><pdfaSchema:namespaceURI>urn:example:my</pdfaSchema:namespaceURI><pdfaSchema:prefix>my</pdfaSchema:prefix><pdfaSchema:property><rdf:Seq><rdf:li rdf:parseType=\"Resource\"><pdfaProperty:name>Value</pdfaProperty:name></rdf:li></rdf:Seq></pdfaSchema:property></rdf:li></rdf:Bag></pdfaExtension:schemas>";
        const string Stray = "<pdfaExtension:schemas><rdf:Bag><rdf:li rdf:parseType=\"Resource\"><pdfaSchema:namespaceURI>urn:example:my</pdfaSchema:namespaceURI></rdf:li></rdf:Bag></pdfaExtension:schemas>";
        using var bare = PdfDocument.Open(BuildWithMetadata(Head + Tail));
        using var stray = PdfDocument.Open(BuildWithMetadata(Head + Stray + Tail));
        using var described = PdfDocument.Open(BuildWithMetadata(Head + Described + Tail));

        // Act
        var messages = PdfAChecker.Check(bare).Where(issue => issue.Kind == PdfAIssueKind.MissingExtensionSchema).Select(issue => issue.Message).ToList();

        // Assert
        Assert.Equal(2, messages.Count);
        Assert.Contains(messages, message => message.Contains("pdfua/ns/id", StringComparison.Ordinal));
        Assert.Contains(messages, message => message.Contains("urn:example:my", StringComparison.Ordinal));
        var remaining = PdfAChecker.Check(described).Where(issue => issue.Kind == PdfAIssueKind.MissingExtensionSchema).ToList();
        Assert.Contains("pdfua/ns/id", Assert.Single(remaining).Message);

        // A namespace named without the schema name, prefix, and properties is not a description
        Assert.Equal(2, PdfAChecker.Check(stray).Count(issue => issue.Kind == PdfAIssueKind.MissingExtensionSchema));
    }

    /// <summary>
    ///     Proves that information that differs from the XMP metadata, or is missing there, is reported entry by entry,
    ///     with dates compared as instants, by the rules of a level that requires the equivalence (a PDF/A-1 profile
    ///     rule, applied here to the PDF/A-3b profile with the rule switched on), and that PDF/A-3 itself does not.
    /// </summary>
    [Fact]
    public void PdfAChecker_Check_InformationDiffersFromMetadata_ReportedPerEntry()
    {
        // Arrange: a synchronized document, then changes on the reopened document
        using var document = Build(configure: built => built.Info.CreationDate = new DateTimeOffset(2026, 1, 1, 12, 0, 0, TimeSpan.FromHours(2)));
        Assert.Empty(PdfAChecker.Check(document));
        Assert.Empty(InformationIssues(document));
        var created = document.Info.CreationDate!.Value;

        // Act: the same instant in another offset is equal; other values differ
        document.Info.CreationDate = created.ToOffset(TimeSpan.FromHours(-3));
        var same = InformationIssues(document);
        document.Info.Title = "Changed";
        document.Info.Author = "Someone";
        document.Info.Subject = "Subject";
        document.Info.ModificationDate = created.AddDays(1);
        var messages = InformationIssues(document).Select(issue => issue.Message).ToList();

        // Assert: PDF/A-3 does not require the equivalence, so the standard check reports nothing
        Assert.Empty(same);
        Assert.Equal(4, messages.Count);
        Assert.All(new[] { "/Title", "/Author", "/Subject", "/ModDate" }, entry => Assert.Contains(messages, message => message.Contains(entry, StringComparison.Ordinal)));
        Assert.Empty(PdfAChecker.Check(document));
    }

    /// <summary>
    ///     Gets the information mismatches that a profile requiring the Info and XMP equivalence reports.
    /// </summary>
    /// <param name="document">The document.</param>
    /// <returns>The mismatch issues.</returns>
    private static List<PdfAIssue> InformationIssues(PdfDocument document) =>
        PdfAChecker.CheckRules(document, PdfAProfile.For(PdfAConformance.A3b) with { RequiresInfoXmpEquivalence = true })
            .Where(issue => issue.Kind == PdfAIssueKind.InformationMismatch)
            .ToList();

    /// <summary>
    ///     Proves that an information entry that is present but empty is compared with the XMP metadata like any other:
    ///     it disagrees with an absent XMP property and agrees with one that is present and empty, which is what the PDF/A
    ///     writer produces for it, so that a document PdfKit writes is clean.
    /// </summary>
    [Fact]
    public void PdfAChecker_Check_EmptyInformationEntry_ComparedWithMetadata()
    {
        // Arrange: a synchronized document whose Title is "Report" in both places, and one written with empty entries
        using var document = Build();
        Assert.Empty(PdfAChecker.Check(document));
        using var written = Build(configure: built =>
        {
            built.Info.Author = string.Empty;
            built.Info.Subject = string.Empty;
            built.Info.Keywords = string.Empty;
        });

        // Act: empty the Title (the XMP still says Report), and add an empty Keywords entry the XMP has nothing for
        document.Info.Title = string.Empty;
        document.Info.Keywords = string.Empty;
        var messages = InformationIssues(document).Select(issue => issue.Message).ToList();

        // Assert: the Title and the Keywords disagree, and the entries the writer wrote empty agree
        Assert.Equal(2, messages.Count);
        Assert.Contains(messages, message => message.Contains("/Title", StringComparison.Ordinal));
        Assert.Contains(messages, message => message.Contains("/Keywords", StringComparison.Ordinal));
        Assert.Empty(InformationIssues(written));
        Assert.Empty(PdfAChecker.Check(written));
    }

    /// <summary>
    ///     Proves that a <c>/ToUnicode</c> entry that is a dangling reference, is not a stream, or holds no usable CMap
    ///     does not count as a Unicode mapping, while a valid CMap does.
    /// </summary>
    [Fact]
    public void PdfAChecker_Check_UnusableToUnicode_ReportedMissing()
    {
        // Arrange: Type 1 probe fonts without a standard encoding that differ only in their /ToUnicode entry
        const string Valid = "/CIDInit /ProcSet findresource begin 12 dict begin begincmap 1 begincodespacerange <00> <FF> endcodespacerange 1 beginbfchar <41> <0041> endbfchar endcmap end end";
        using var document = Build(PdfAConformance.A3u, built =>
        {
            void Probe(string name, PdfObject? toUnicode)
            {
                var font = new PdfDictionary
                {
                    [PdfNames.Type] = new PdfName("Font"),
                    [PdfNames.Subtype] = new PdfName("Type1"),
                    ["BaseFont"] = new PdfName(name),
                };
                if (toUnicode is not null)
                {
                    font["ToUnicode"] = toUnicode;
                }

                AddToCatalog(built, name, font);
            }

            Probe("Dangling", new PdfReference(9999, 0));
            Probe("NotStream", new PdfInteger(1));
            Probe("Garbage", built.AddObject(PdfStream.Create("this is not a CMap"u8)));
            Probe("OnlyEmpty", built.AddObject(PdfStream.Create(System.Text.Encoding.ASCII.GetBytes(Valid.Replace("<41> <0041>", "<41> <>", StringComparison.Ordinal)))));
            Probe("Good", built.AddObject(PdfStream.Create(System.Text.Encoding.ASCII.GetBytes(Valid))));
        });

        // Act
        var messages = PdfAChecker.Check(document).Where(issue => issue.Kind == PdfAIssueKind.MissingUnicodeMapping).Select(issue => issue.Message).ToList();

        // Assert: the four unusable maps are reported (one maps every code it states to no text), the valid one is not
        Assert.Equal(4, messages.Count);
        Assert.All(new[] { "Dangling", "NotStream", "Garbage", "OnlyEmpty" }, name => Assert.Contains(messages, message => message.Contains(name, StringComparison.Ordinal)));
        Assert.DoesNotContain(messages, message => message.Contains("Good", StringComparison.Ordinal));
    }

    /// <summary>
    ///     Proves that two different direct profile streams in two output intents are reported as different profiles,
    ///     while the same direct stream shared by both is not.
    /// </summary>
    [Fact]
    public void PdfAChecker_Check_DirectProfiles_DistinguishedByIdentity()
    {
        // Arrange and act: two intents whose profiles are direct streams, different in one document and shared in the other
        static List<PdfAIssue> Issues(bool shared)
        {
            using var document = Build();
            var intents = (PdfArray)document.Resolve(document.Catalog["OutputIntents"]);
            var first = (PdfDictionary)document.Resolve(intents[0]);
            var profile = PdfStream.Create(PdfIccProfiles.SRgb.Span, null, new PdfDictionary { ["N"] = new PdfInteger(3) });
            first["DestOutputProfile"] = profile;
            intents.Add(new PdfDictionary
            {
                ["S"] = new PdfName("GTS_PDFA1"),
                ["OutputConditionIdentifier"] = PdfString.FromText("Other"),
                ["DestOutputProfile"] = shared ? profile : PdfStream.Create(PdfIccProfiles.SRgb.Span, null, new PdfDictionary { ["N"] = new PdfInteger(3) }),
            });
            return PdfAChecker.Check(document).Where(issue => issue.Kind == PdfAIssueKind.InvalidOutputIntent).ToList();
        }

        // Assert
        Assert.Contains("different ICC profiles", Assert.Single(Issues(shared: false)).Message);
        Assert.Empty(Issues(shared: true));
    }

    /// <summary>
    ///     Proves that output intent problems are reported: no intent, an intent of another subtype, a missing identifier,
    ///     a missing or invalid profile, a mismatching component count, and two different profiles.
    /// </summary>
    [Fact]
    public void PdfAChecker_Check_OutputIntents_ProblemsDescribed()
    {
        // Arrange and act: one document per defect
        static List<PdfAIssue> Issues(Action<PdfDocument, PdfDictionary> damage)
        {
            using var document = Build();
            var intents = (PdfArray)document.Resolve(document.Catalog["OutputIntents"]);
            damage(document, (PdfDictionary)document.Resolve(intents[0]));
            return PdfAChecker.Check(document).Where(issue => issue.Kind is PdfAIssueKind.MissingOutputIntent or PdfAIssueKind.InvalidOutputIntent).ToList();
        }

        var none = Issues((document, _) => document.Catalog.Remove("OutputIntents"));
        var otherSubtype = Issues((_, intent) => intent["S"] = new PdfName("GTS_PDFX"));
        var noIdentifier = Issues((_, intent) => intent.Remove("OutputConditionIdentifier"));
        var noProfile = Issues((_, intent) => intent.Remove("DestOutputProfile"));
        var badProfile = Issues((built, intent) => intent["DestOutputProfile"] = built.AddObject(PdfStream.Create("not a profile"u8, null, new PdfDictionary { ["N"] = new PdfInteger(3) })));
        var wrongCount = Issues((built, intent) => intent["DestOutputProfile"] = built.AddObject(PdfStream.Create(PdfIccProfiles.SRgb.Span, null, new PdfDictionary { ["N"] = new PdfInteger(1) })));
        var noCount = Issues((built, intent) => intent["DestOutputProfile"] = built.AddObject(PdfStream.Create(PdfIccProfiles.SRgb.Span, null, new PdfDictionary())));
        var zeroSize = Issues((built, intent) =>
        {
            var profile = PdfIccProfiles.SRgb.ToArray();
            profile.AsSpan(0, 4).Clear();
            intent["DestOutputProfile"] = built.AddObject(PdfStream.Create(profile, null, new PdfDictionary { ["N"] = new PdfInteger(3) }));
        });
        var two = Issues((built, _) =>
        {
            var array = (PdfArray)built.Resolve(built.Catalog["OutputIntents"]);
            array.Add(new PdfDictionary
            {
                ["S"] = new PdfName("GTS_PDFA1"),
                ["OutputConditionIdentifier"] = PdfString.FromText("Other"),
                ["DestOutputProfile"] = built.AddObject(PdfStream.Create(PdfIccProfiles.SRgb.Span, null, new PdfDictionary { ["N"] = new PdfInteger(3) })),
            });
        });

        // Assert
        Assert.Equal(PdfAIssueKind.MissingOutputIntent, Assert.Single(none).Kind);
        Assert.Equal(PdfAIssueKind.MissingOutputIntent, Assert.Single(otherSubtype).Kind);
        Assert.Contains("OutputConditionIdentifier", Assert.Single(noIdentifier).Message);
        Assert.Contains("DestOutputProfile", Assert.Single(noProfile).Message);
        Assert.Contains("shorter than the 128-byte ICC header", Assert.Single(badProfile).Message);
        Assert.Contains("/N 1", Assert.Single(wrongCount).Message);
        Assert.Contains("no /N", Assert.Single(noCount).Message);
        Assert.Contains("smaller than the 128-byte ICC header", Assert.Single(zeroSize).Message);
        Assert.Contains("different ICC profiles", Assert.Single(two).Message);
    }

    /// <summary>
    ///     Proves that encryption and a header version after 1.7 are reported, and that the encryption of an opened file
    ///     is found.
    /// </summary>
    [Fact]
    public void PdfAChecker_Check_EncryptionAndVersion_Reported()
    {
        // Arrange
        using var encrypted = PdfDocument.Open(FixtureLoader.Load("encrypted-rc4-128-r3-user-password.pdf"), "user-secret");
        using var versioned = Build(configure: built => built.Version = new Version(2, 0));

        // Act and assert
        Assert.Contains(PdfAIssueKind.Encrypted, Kinds(encrypted));
        Assert.Equal([PdfAIssueKind.VersionNotSupported], Kinds(versioned));
    }

    /// <summary>
    ///     Proves that a file with no <c>%PDF-</c> header does not pass the header check on the version it is assumed to
    ///     have: the same document with its header is clean.
    /// </summary>
    [Fact]
    public void PdfAChecker_Check_NoHeader_ReportsVersionNotSupported()
    {
        // Arrange: a conforming file, and the same file with the header's marker spoiled (the offsets stay valid)
        using var created = PdfDocument.Create();
        var page = created.AddPage(PdfPageSize.A4);
        page.BeginContent().BeginText().SetFont(PdfEmbeddedFont.Load(FontFixtures.OpenSans()), 12).MoveText(72, 700).ShowText("Text").EndText().Finish();
        created.Info.Title = "Report";
        created.EnablePdfA(PdfAConformance.A3b);
        var bytes = created.ToArray();
        var spoiledBytes = (byte[])bytes.Clone();
        spoiledBytes[1] = (byte)'X';
        using var intact = PdfDocument.Open(bytes);
        using var spoiled = PdfDocument.Open(spoiledBytes);

        // Act: check both
        var intactKinds = Kinds(intact);
        var spoiledKinds = Kinds(spoiled);

        // Assert: only the file without a header is reported, although its assumed version is in range
        Assert.Empty(intactKinds);
        Assert.False(spoiled.HasValidHeader);
        Assert.Equal([PdfAIssueKind.VersionNotSupported], spoiledKinds);
    }

    /// <summary>
    ///     Proves that content PDF/A forbids is reported once per kind: LZW and crypt filters, external streams, scripts and
    ///     other forbidden actions, named actions, additional actions of the catalog, form flags, automatic optional
    ///     content states, transfer functions, and annotation types.
    /// </summary>
    [Fact]
    public void PdfAChecker_Check_ForbiddenContent_Reported()
    {
        // Arrange: a document with every kind of forbidden content added to objects the catalog reaches
        using var document = Build(configure: built =>
        {
            var lzw = new PdfStream(new PdfDictionary { [PdfNames.Filter] = new PdfName("LZWDecode") }, new byte[] { 1 });
            var external = new PdfStream(new PdfDictionary { ["F"] = PdfString.FromText("file.bin") }, new byte[] { 1 });
            AddToCatalog(built, "Probe", new PdfArray
            {
                built.AddObject(lzw),
                built.AddObject(external),
                new PdfDictionary { ["S"] = new PdfName("JavaScript"), ["JS"] = PdfString.FromText("app.alert(1)") },
                new PdfDictionary { ["S"] = new PdfName("Launch") },
                new PdfDictionary { ["S"] = new PdfName("Named"), ["N"] = new PdfName("Print") },
                new PdfDictionary { ["S"] = new PdfName("Named"), ["N"] = new PdfName("NextPage") },
                new PdfDictionary { [PdfNames.Type] = new PdfName("ExtGState"), ["TR"] = new PdfDictionary() },
                new PdfDictionary { [PdfNames.Type] = new PdfName("ExtGState"), ["TR2"] = new PdfName("Default") },
                new PdfDictionary { [PdfNames.Type] = new PdfName("Annot"), [PdfNames.Subtype] = new PdfName("Movie") },
                new PdfDictionary { [PdfNames.Type] = new PdfName("Annot"), [PdfNames.Subtype] = new PdfName("Link") },
                new PdfDictionary { [PdfNames.Type] = new PdfName("Annot") },
            });
            built.Catalog["AA"] = new PdfDictionary();
            built.Catalog["AcroForm"] = new PdfDictionary { ["NeedAppearances"] = PdfBoolean.True, ["XFA"] = new PdfArray() };
            built.Catalog["OCProperties"] = new PdfDictionary { ["OCGs"] = new PdfArray(), ["D"] = new PdfDictionary { ["AS"] = new PdfArray() } };
        });

        // Act
        var issues = PdfAChecker.Check(document);
        var messages = issues.Select(issue => issue.Message).ToList();

        // Assert
        Assert.Equal(6, issues.Count(issue => issue.Kind == PdfAIssueKind.ForbiddenFeature));
        Assert.Contains(messages, message => message.Contains("additional actions (/AA)", StringComparison.Ordinal));
        Assert.Contains(messages, message => message.Contains("/NeedAppearances", StringComparison.Ordinal));
        Assert.Contains(messages, message => message.Contains("XFA", StringComparison.Ordinal));
        Assert.Contains(messages, message => message.Contains("/AS", StringComparison.Ordinal));
        Assert.Contains(messages, message => message.Contains("JavaScript action", StringComparison.Ordinal));
        Assert.Contains(messages, message => message.Contains("Launch action", StringComparison.Ordinal));
        Assert.Contains(messages, message => message.Contains("Named Print", StringComparison.Ordinal));
        Assert.DoesNotContain(messages, message => message.Contains("NextPage", StringComparison.Ordinal));
        Assert.Contains(messages, message => message.Contains("Movie annotations", StringComparison.Ordinal));
        Assert.DoesNotContain(messages, message => message.Contains("Link", StringComparison.Ordinal));
        Assert.Contains(messages, message => message.Contains("1 stream(s) use the LZWDecode", StringComparison.Ordinal));
        Assert.Contains(messages, message => message.Contains("1 stream(s) refer to external content", StringComparison.Ordinal));
        Assert.Contains(messages, message => message.Contains("1 graphics state(s) set a transfer function", StringComparison.Ordinal));
    }

    /// <summary>
    ///     Proves that a stream that uses the Brotli filter is reported for every PDF/A level, with its own message, and
    ///     that the message about the LZW and crypt filters is not affected.
    /// </summary>
    /// <param name="conformance">The conformance level.</param>
    [Theory]
    [InlineData(PdfAConformance.A1b)]
    [InlineData(PdfAConformance.A2b)]
    [InlineData(PdfAConformance.A3b)]
    [InlineData(PdfAConformance.A4)]
    public void PdfAChecker_Check_BrotliStream_ReportsForbiddenFilterForEveryLevel(PdfAConformance conformance)
    {
        // Arrange: a document with a Brotli stream reached from the catalog
        using var document = Build(PdfAConformance.A3b, built =>
        {
            var brotli = new PdfStream(new PdfDictionary { [PdfNames.Filter] = new PdfName("BrotliDecode") }, new byte[] { 1 });
            AddToCatalog(built, "Probe", new PdfArray { built.AddObject(brotli) });
        });

        // Act: check the rules of the level (only part 3 can be written, so the others are checked by their profile)
        var forbidden = PdfAChecker.CheckRules(document, PdfAProfile.For(conformance))
            .Where(issue => issue.Kind == PdfAIssueKind.ForbiddenFilter).ToList();

        // Assert: one finding names the Brotli filter, and none names LZW
        var finding = Assert.Single(forbidden);
        Assert.Contains("1 stream(s) use the BrotliDecode filter", finding.Message, StringComparison.Ordinal);
        Assert.DoesNotContain("LZWDecode", finding.Message, StringComparison.Ordinal);
    }

    /// <summary>
    ///     Proves that embedded files without a relationship, a media type, or a place in the associated files are
    ///     reported, and that PDF/A-3 transparency is not.
    /// </summary>
    [Fact]
    public void PdfAChecker_Check_EmbeddedFilesAndTransparency_ReportsOnlyFiles()
    {
        // Arrange: a document that is not enabled for PDF/A, with a plain attachment and transparency
        using var built = PdfDocument.Create();
        var page = built.AddPage(PdfPageSize.A4);
        page.BeginContent().BeginText().SetFont(PdfEmbeddedFont.Load(FontFixtures.OpenSans()), 12).MoveText(72, 700).ShowText("Text").EndText().Finish();
        built.EmbeddedFileBuilder.Add("notes.txt", "notes"u8.ToArray());
        built.EmbeddedFileBuilder.Add("ok.txt", "ok"u8.ToArray(), new PdfEmbeddedFileOptions { MediaType = "text/plain", Relationship = PdfAssociatedFileRelationship.Data });
        page.Resources["ExtGState"] = new PdfDictionary { ["GS1"] = new PdfDictionary { ["CA"] = new PdfReal(0.5), ["ca"] = new PdfReal(0.5), ["BM"] = new PdfName("Multiply") } };
        using var document = PdfDocument.Open(built.ToArray());

        // Act
        var issues = PdfAChecker.Check(document).Where(issue => issue.Kind == PdfAIssueKind.EmbeddedFileNotAssociated).ToList();

        // Assert
        var issue = Assert.Single(issues);
        Assert.Contains("'notes.txt' has no /AFRelationship, has no media type", issue.Message);
        Assert.Contains("is not listed in an /AF array", issue.Message);
        Assert.DoesNotContain(PdfAChecker.Check(document), item => item.Kind == PdfAIssueKind.ForbiddenFeature);
    }

    /// <summary>
    ///     Proves that a property of a described schema that the description does not declare is reported once per
    ///     property, in the element and the attribute form, and that a declared property, a predefined schema, and
    ///     PDF/A-4 are not reported.
    /// </summary>
    [Fact]
    public void PdfAChecker_Check_UndeclaredProperty_ReportedPerPropertyUntilDeclared()
    {
        // Arrange: a described schema that declares Value only, used with an element, an attribute, a repeat, and a predefined property
        const string Head = "<x:xmpmeta xmlns:x=\"adobe:ns:meta/\"><rdf:RDF xmlns:rdf=\"http://www.w3.org/1999/02/22-rdf-syntax-ns#\"><rdf:Description rdf:about=\"\" xmlns:pdfaid=\"http://www.aiim.org/pdfa/ns/id/\" xmlns:dc=\"http://purl.org/dc/elements/1.1/\" xmlns:my=\"urn:example:my\" xmlns:pdfaExtension=\"http://www.aiim.org/pdfa/ns/extension/\" xmlns:pdfaSchema=\"http://www.aiim.org/pdfa/ns/schema#\" xmlns:pdfaProperty=\"http://www.aiim.org/pdfa/ns/property#\"";
        const string Schema = "<pdfaExtension:schemas><rdf:Bag><rdf:li rdf:parseType=\"Resource\"><pdfaSchema:schema>My schema</pdfaSchema:schema><pdfaSchema:namespaceURI>urn:example:my</pdfaSchema:namespaceURI><pdfaSchema:prefix>my</pdfaSchema:prefix><pdfaSchema:property><rdf:Seq><rdf:li rdf:parseType=\"Resource\"><pdfaProperty:name>Value</pdfaProperty:name></rdf:li></rdf:Seq></pdfaSchema:property></rdf:li></rdf:Bag></pdfaExtension:schemas>";
        const string Identification = "<pdfaid:part>3</pdfaid:part><pdfaid:conformance>B</pdfaid:conformance>";
        const string Tail = "</rdf:Description></rdf:RDF></x:xmpmeta>";
        using var undeclared = PdfDocument.Open(BuildWithMetadata($"{Head} my:Attr=\"1\">{Identification}{Schema}<my:Value>1</my:Value><my:Other>2</my:Other><my:Other>3</my:Other><dc:unknown>4</dc:unknown>{Tail}"));
        using var declared = PdfDocument.Open(BuildWithMetadata($"{Head}>{Identification}{Schema}<my:Value>1</my:Value>{Tail}"));

        // Act
        static List<string> Messages(PdfDocument document, PdfAConformance? level = null) =>
            PdfAChecker.Check(document, level).Where(issue => issue.Kind == PdfAIssueKind.MissingExtensionSchema).Select(issue => issue.Message).ToList();
        var messages = Messages(undeclared);

        // Assert: the attribute and the element are reported once each, with the prefix, and nothing else is
        Assert.Equal(
            [
                "The XMP property my:Attr is not declared in the extension schema of urn:example:my.",
                "The XMP property my:Other is not declared in the extension schema of urn:example:my.",
            ],
            messages);
        Assert.Empty(Messages(declared));

        // Assert: PDF/A-4 has no extension schema rules
        Assert.Empty(Messages(undeclared, PdfAConformance.A4));
    }

    /// <summary>
    ///     Proves that the issue record and the kinds are values: records with equal members are equal.
    /// </summary>
    [Fact]
    public void PdfAChecker_Issue_RecordEquality_ByValue()
    {
        // Arrange and act
        var first = new PdfAIssue(PdfAIssueKind.Encrypted, "Message");
        var second = new PdfAIssue(PdfAIssueKind.Encrypted, "Message");

        // Assert
        Assert.Equal(first, second);
        Assert.NotEqual(first, new PdfAIssue(PdfAIssueKind.FontNotEmbedded, "Message"));
    }
}
