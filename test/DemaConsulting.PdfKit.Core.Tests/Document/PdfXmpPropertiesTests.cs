using System.Text;
using System.Xml.Linq;
using DemaConsulting.PdfKit.Core.Tests.TestSupport;
using DemaConsulting.PdfKit.Objects;

namespace DemaConsulting.PdfKit.Core.Tests.Document;

/// <summary>
///     Unit tests for the PdfXmpProperties unit: <see cref="PdfDocument.FindXmpProperty"/>,
///     <see cref="PdfDocument.GetXmpProperties"/>, and <see cref="PdfDocument.SetXmpProperty"/>, and the extension
///     schema descriptions they keep in step.
/// </summary>
/// <remarks>
///     Documents are saved and reopened, so the tests read what a consumer reads. Foreign packets are written as XML
///     text by the tests, so the expected structure is visible and no PdfKit writer is involved in it.
/// </remarks>
public class PdfXmpPropertiesTests
{
    /// <summary>The namespace of the first custom schema the tests use.</summary>
    private const string Report = "https://example.com/ns/report/1.0/";

    /// <summary>The namespace of the second custom schema the tests use.</summary>
    private const string Audit = "https://example.com/ns/audit/1.0/";

    /// <summary>The Dublin Core namespace.</summary>
    private const string DublinCore = "http://purl.org/dc/elements/1.1/";

    /// <summary>The RDF namespace.</summary>
    private static readonly XNamespace Rdf = "http://www.w3.org/1999/02/22-rdf-syntax-ns#";

    /// <summary>The PDF/A schema description namespace.</summary>
    private static readonly XNamespace PdfASchema = "http://www.aiim.org/pdfa/ns/schema#";

    /// <summary>The PDF/A property description namespace.</summary>
    private static readonly XNamespace PdfAProperty = "http://www.aiim.org/pdfa/ns/property#";

    /// <summary>The PDF/A extension namespace.</summary>
    private static readonly XNamespace PdfAExtension = "http://www.aiim.org/pdfa/ns/extension/";

    /// <summary>The embedded font the PDF/A documents are drawn with.</summary>
    private static readonly PdfEmbeddedFont TestFont = PdfEmbeddedFont.Load(FontFixtures.OpenSans());

    /// <summary>
    ///     Saves a document and opens the bytes again.
    /// </summary>
    /// <param name="document">The document.</param>
    /// <returns>The reopened document.</returns>
    private static PdfDocument Reopen(PdfDocument document) => PdfDocument.Open(document.ToArray());

    /// <summary>
    ///     Builds a one-page document.
    /// </summary>
    /// <returns>The document.</returns>
    private static PdfDocument NewDocument()
    {
        var document = PdfDocument.Create();
        document.AddPage(PdfPageSize.A4);
        return document;
    }

    /// <summary>
    ///     Builds a one-page PDF/A-3b document, setting the properties before or after enabling PDF/A.
    /// </summary>
    /// <param name="propertiesFirst">Whether the properties are set before <see cref="PdfDocument.EnablePdfA(PdfAConformance)"/>.</param>
    /// <returns>The created document.</returns>
    private static PdfDocument BuildPdfA(bool propertiesFirst)
    {
        var document = PdfDocument.Create();
        document.AddPage(PdfPageSize.A4).BeginContent().BeginText().SetFont(TestFont, 12).MoveText(72, 700).ShowText("Text").EndText().Finish();
        document.Info.Title = "Report";
        if (propertiesFirst)
        {
            SetTwoProperties(document);
        }

        document.EnablePdfA(PdfAConformance.A3b);
        if (!propertiesFirst)
        {
            SetTwoProperties(document);
        }

        return document;
    }

    /// <summary>
    ///     Builds a tagged PDF/A-3a document that is also PDF/UA-1, with the properties set at the given point.
    /// </summary>
    /// <param name="propertiesFirst">Whether the properties are set before the PDF/UA and PDF/A calls.</param>
    /// <param name="pdfUaFirst">Whether PDF/UA is enabled before PDF/A.</param>
    /// <returns>The created document.</returns>
    private static PdfDocument BuildTaggedPdfA(bool propertiesFirst, bool pdfUaFirst)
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
        if (propertiesFirst)
        {
            SetTwoProperties(document);
        }

        if (pdfUaFirst)
        {
            document.StructureBuilder.EnablePdfUa("PDF/A report");
            document.EnablePdfA(PdfAConformance.A3a);
        }
        else
        {
            document.EnablePdfA(PdfAConformance.A3a);
            document.StructureBuilder.EnablePdfUa("PDF/A report");
        }

        if (!propertiesFirst)
        {
            SetTwoProperties(document);
        }

        return document;
    }

    /// <summary>
    ///     Sets one property in each of two namespaces.
    /// </summary>
    /// <param name="document">The document.</param>
    private static void SetTwoProperties(PdfDocument document)
    {
        document.SetXmpProperty(Report, "rep", "Digest", "sha256:abc", "The digest of the source text");
        document.SetXmpProperty(Audit, "aud", "Approver", "Jane Doe");
    }

    /// <summary>
    ///     Gets the extension schema description resources of a document's packet.
    /// </summary>
    /// <param name="document">The document.</param>
    /// <returns>The <c>rdf:li</c> schema descriptions.</returns>
    private static List<XElement> SchemaResources(PdfDocument document) =>
        document.GetXmpMetadataDocument()!.Descendants(PdfAExtension + "schemas").Descendants(Rdf + "li")
            .Where(item => item.Element(PdfASchema + "namespaceURI") is not null).ToList();

    /// <summary>
    ///     Gets the declared property names of a schema description.
    /// </summary>
    /// <param name="resource">The schema description.</param>
    /// <returns>The names.</returns>
    private static List<string> DeclaredNames(XElement resource) =>
        resource.Descendants(PdfAProperty + "name").Select(item => item.Value).ToList();

    /// <summary>
    ///     Gets the kinds of the problems the PDF/A checker finds, at the level the document was written for.
    /// </summary>
    /// <param name="document">The document.</param>
    /// <returns>The problems as text.</returns>
    private static List<string> CheckerMessages(PdfDocument document) =>
        PdfAChecker.Check(document).Select(issue => $"{issue.Kind}: {issue.Message}").ToList();

    /// <summary>
    ///     Proves that a property set on a document is read back exactly after saving and reopening: plain text,
    ///     Unicode with surrogate pairs, XML special characters, leading and trailing spaces, tabs and line feeds, and the
    ///     empty string.
    /// </summary>
    /// <param name="value">The text.</param>
    [Theory]
    [InlineData("plain text")]
    [InlineData("日本語 and 😀 and ü")]
    [InlineData("a & b < c > d \" e ' f ]]> g")]
    [InlineData("  leading and trailing  ")]
    [InlineData("tab\there\nnew line")]
    [InlineData("   ")]
    [InlineData("")]
    public void PdfXmpProperties_FindXmpProperty_SetThenSaveReopen_ReturnsExactText(string value)
    {
        // Arrange: a document with one property
        using var document = NewDocument();
        document.SetXmpProperty(Report, "rep", "Fact", value);

        // Act: read it from the document, and from the saved bytes
        using var reopened = Reopen(document);

        // Assert: the text is exact in both
        Assert.Equal(value, document.FindXmpProperty(Report, "Fact"));
        Assert.Equal(value, reopened.FindXmpProperty(Report, "Fact"));
    }

    /// <summary>
    ///     Proves that setting a property again replaces its single element and keeps a single declaration.
    /// </summary>
    [Fact]
    public void PdfXmpProperties_SetXmpProperty_Overwrite_ReplacesSingleElementAndSingleDeclaration()
    {
        // Arrange: a property set twice with different text
        using var document = NewDocument();
        document.SetXmpProperty(Report, "rep", "Fact", "first");

        // Act
        document.SetXmpProperty(Report, "rep", "Fact", "second");
        using var reopened = Reopen(document);

        // Assert: one element, one schema description, one declared property
        var xmp = reopened.GetXmpMetadataDocument()!;
        var element = Assert.Single(xmp.Descendants(XNamespace.Get(Report) + "Fact"));
        Assert.Equal("second", element.Value);
        Assert.Equal("second", reopened.FindXmpProperty(Report, "Fact"));
        var resource = Assert.Single(SchemaResources(reopened));
        Assert.Equal(["Fact"], DeclaredNames(resource));
    }

    /// <summary>
    ///     Proves that two namespaces and two properties of one namespace are all declared, listed in packet order, and
    ///     kept apart when the local name is the same.
    /// </summary>
    [Fact]
    public void PdfXmpProperties_GetXmpProperties_TwoNamespacesAndTwoProperties_AllDeclaredInPacketOrder()
    {
        // Arrange
        using var document = NewDocument();
        document.SetXmpProperty(Report, "rep", "Zeta", "z");
        document.SetXmpProperty(Report, "rep", "Alpha", "a");
        document.SetXmpProperty(Audit, "aud", "Alpha", "other");

        // Act
        using var reopened = Reopen(document);
        var report = reopened.GetXmpProperties(Report);
        var audit = reopened.GetXmpProperties(Audit);

        // Assert: packet order, distinct namespaces, and one description per namespace naming its properties
        Assert.Equal(["Zeta", "Alpha"], report.Keys);
        Assert.Equal(["z", "a"], report.Values);
        Assert.Equal(new Dictionary<string, string> { ["Alpha"] = "other" }, audit);
        Assert.Empty(reopened.GetXmpProperties("urn:example:none"));
        var resources = SchemaResources(reopened);
        Assert.Equal(2, resources.Count);
        Assert.Equal(["Zeta", "Alpha"], DeclaredNames(resources.Single(item => item.Element(PdfASchema + "namespaceURI")!.Value == Report)));
        Assert.Equal(["Alpha"], DeclaredNames(resources.Single(item => item.Element(PdfASchema + "namespaceURI")!.Value == Audit)));
    }

    /// <summary>
    ///     Proves that the declaration holds what PDF/A requires of an extension schema property: the schema name, the
    ///     namespace, the prefix, and for each property the name, the value type Text, the category external, and a
    ///     description, which is generated, given, kept, and replaced as the method documents.
    /// </summary>
    [Fact]
    public void PdfXmpProperties_SetXmpProperty_Declaration_HasRequiredFieldsAndDescriptionRules()
    {
        // Arrange and act: the first property has a generated description, the second a given one
        using var document = NewDocument();
        document.SetXmpProperty(Report, "rep", "Plain", "1");
        document.SetXmpProperty(Report, "rep", "Described", "2", "  What it means  ");
        var entries = SchemaResources(document).Single().Descendants(PdfAProperty + "name").Select(item => item.Parent!).ToList();
        static string Field(XElement entry, string name) => entry.Element(PdfAProperty + name)!.Value;

        // Assert: the fields, and the trimmed given description
        var resource = SchemaResources(document).Single();
        Assert.Equal("Custom properties (rep)", resource.Element(PdfASchema + "schema")!.Value);
        Assert.Equal(Report, resource.Element(PdfASchema + "namespaceURI")!.Value);
        Assert.Equal("rep", resource.Element(PdfASchema + "prefix")!.Value);
        Assert.Equal(["Text", "Text"], entries.Select(entry => Field(entry, "valueType")));
        Assert.Equal(["external", "external"], entries.Select(entry => Field(entry, "category")));
        Assert.Equal(["Custom property Plain", "What it means"], entries.Select(entry => Field(entry, "description")));

        // Act: setting again without a description keeps it; a given one replaces it
        document.SetXmpProperty(Report, "rep", "Described", "3");
        var kept = Field(SchemaResources(document).Single().Descendants(PdfAProperty + "name").Select(item => item.Parent!).Last(), "description");
        document.SetXmpProperty(Report, "rep", "Described", "3", "Changed");
        var replaced = Field(SchemaResources(document).Single().Descendants(PdfAProperty + "name").Select(item => item.Parent!).Last(), "description");

        // Assert
        Assert.Equal("What it means", kept);
        Assert.Equal("Changed", replaced);
    }

    /// <summary>
    ///     Proves that a null value removes the property, its declaration, and the schema description and list when they
    ///     become empty, and keeps the declarations of the properties that stay.
    /// </summary>
    [Fact]
    public void PdfXmpProperties_SetXmpProperty_NullValue_RemovesPropertyDeclarationAndEmptySchema()
    {
        // Arrange: two properties in one namespace and one in another
        using var document = NewDocument();
        document.SetXmpProperty(Report, "rep", "One", "1");
        document.SetXmpProperty(Report, "rep", "Two", "2");
        document.SetXmpProperty(Audit, "aud", "Only", "3");

        // Act and assert: removing one keeps the other and its declaration
        document.SetXmpProperty(Report, "rep", "One", null);
        Assert.Null(document.FindXmpProperty(Report, "One"));
        Assert.Equal("2", document.FindXmpProperty(Report, "Two"));
        Assert.Equal(["Two"], DeclaredNames(SchemaResources(document).Single(item => item.Element(PdfASchema + "namespaceURI")!.Value == Report)));

        // Act and assert: removing the last property of a namespace drops its description, and the last description the list
        document.SetXmpProperty(Report, "rep", "Two", null);
        Assert.Equal(Audit, Assert.Single(SchemaResources(document)).Element(PdfASchema + "namespaceURI")!.Value);
        document.SetXmpProperty(Audit, "aud", "Only", null);
        Assert.Empty(document.GetXmpMetadataDocument()!.Descendants(PdfAExtension + "schemas"));
        using var reopened = Reopen(document);
        Assert.Empty(reopened.GetXmpProperties(Report));
        Assert.Empty(reopened.GetXmpProperties(Audit));
    }

    /// <summary>
    ///     Proves that removing a property that is absent creates no metadata, changes nothing in a packet that has
    ///     none of it, and adds no revision to an incremental save.
    /// </summary>
    [Fact]
    public void PdfXmpProperties_SetXmpProperty_RemoveAbsent_NoMetadataAndNoChange()
    {
        // Arrange: a document without metadata, and a saved one that has a property
        using var bare = NewDocument();
        using var document = NewDocument();
        document.SetXmpProperty(Report, "rep", "Fact", "x");
        var saved = document.ToArray();
        using var opened = PdfDocument.Open(saved);
        var before = opened.GetXmpMetadata();

        // Act
        bare.SetXmpProperty(Report, "rep", "Fact", null);
        opened.SetXmpProperty(Report, "rep", "Other", null);
        opened.SetXmpProperty(Audit, "aud", "Fact", null);

        // Assert: no metadata was created, the packet is unchanged, and the metadata is not a changed object
        Assert.Null(bare.GetXmpMetadata());
        Assert.Equal(before, opened.GetXmpMetadata());
        using var untouched = PdfDocument.Open(saved);
        Assert.Equal(untouched.Catalog.Get("Metadata")?.ToString(), opened.Catalog.Get("Metadata")?.ToString());
    }

    /// <summary>
    ///     Proves that setting an equal value again does not write a new metadata stream.
    /// </summary>
    [Fact]
    public void PdfXmpProperties_SetXmpProperty_SameValueTwice_DoesNotRewriteMetadata()
    {
        // Arrange: a saved document with a property, and a packet written after the properties (PDF/A adds its own)
        using var source = BuildPdfA(propertiesFirst: true);
        using var document = PdfDocument.Open(source.ToArray());
        var reference = document.Catalog.Get("Metadata")?.ToString();
        var packet = document.GetXmpMetadata();

        // Act: set the same values again, in the order they were written and reversed
        document.SetXmpProperty(Report, "rep", "Digest", "sha256:abc", "The digest of the source text");
        document.SetXmpProperty(Audit, "aud", "Approver", "Jane Doe");
        document.SetXmpProperty(Report, "rep", "Digest", "sha256:abc");

        // Assert: the catalog still names the same stream and the text is unchanged
        Assert.Equal(reference, document.Catalog.Get("Metadata")?.ToString());
        Assert.Equal(packet, document.GetXmpMetadata());
    }

    /// <summary>
    ///     Proves that properties written by other tools are read: the attribute form, a simple element, and the first
    ///     or default item of an <c>rdf:Alt</c>, <c>rdf:Seq</c>, and <c>rdf:Bag</c>, the first occurrence winning and a
    ///     structure being left out, and that the standard namespaces can be read too.
    /// </summary>
    [Fact]
    public void PdfXmpProperties_FindXmpProperty_ForeignPacket_AttributeFormAndContainersRead()
    {
        // Arrange: a packet with every form in two descriptions
        using var document = XmpTestPackets.Open(XmpTestPackets.Wrap(
            $"<rdf:Description rdf:about=\"\" xmlns:r=\"{Report}\" xmlns:dc=\"{DublinCore}\" r:Attr=\"attribute value\">" +
            "<r:Simple>element value</r:Simple>" +
            "<r:Alt><rdf:Alt><rdf:li xml:lang=\"de\">German</rdf:li><rdf:li xml:lang=\"x-default\">Default</rdf:li></rdf:Alt></r:Alt>" +
            "<r:Seq><rdf:Seq><rdf:li>first</rdf:li><rdf:li>second</rdf:li></rdf:Seq></r:Seq>" +
            "<r:Bag><rdf:Bag><rdf:li>only</rdf:li></rdf:Bag></r:Bag>" +
            "<r:Structure><r:Inner>x</r:Inner></r:Structure>" +
            "<r:Empty><rdf:Seq/></r:Empty>" +
            "<r:Twice>one</r:Twice>" +
            "<dc:title><rdf:Alt><rdf:li xml:lang=\"x-default\">A title</rdf:li></rdf:Alt></dc:title></rdf:Description>" +
            $"<rdf:Description rdf:about=\"\" xmlns:r=\"{Report}\"><r:Twice>two</r:Twice><r:Later>later</r:Later></rdf:Description>"));

        // Act
        var all = document.GetXmpProperties(Report);

        // Assert: each form is read, the first occurrence wins, and unreadable structures are absent
        Assert.Equal("attribute value", document.FindXmpProperty(Report, "Attr"));
        Assert.Equal("element value", document.FindXmpProperty(Report, "Simple"));
        Assert.Equal("Default", document.FindXmpProperty(Report, "Alt"));
        Assert.Equal("first", document.FindXmpProperty(Report, "Seq"));
        Assert.Equal("only", document.FindXmpProperty(Report, "Bag"));
        Assert.Equal("one", document.FindXmpProperty(Report, "Twice"));
        Assert.Equal("later", document.FindXmpProperty(Report, "Later"));
        Assert.Null(document.FindXmpProperty(Report, "Structure"));
        Assert.Null(document.FindXmpProperty(Report, "Empty"));
        Assert.Null(document.FindXmpProperty(Report, "Missing"));
        Assert.Equal(["Attr", "Simple", "Alt", "Seq", "Bag", "Twice", "Later"], all.Keys);
        Assert.Equal("A title", document.FindXmpProperty(DublinCore, "title"));
    }

    /// <summary>
    ///     Proves that reading never throws for metadata that is missing, not well-formed, has a document type
    ///     definition, or cannot be decoded, and gives null and an empty result.
    /// </summary>
    /// <param name="kind">The kind of damage.</param>
    [Theory]
    [InlineData("none")]
    [InlineData("malformed")]
    [InlineData("dtd")]
    [InlineData("undecodable")]
    public void PdfXmpProperties_FindXmpProperty_UnreadableOrMissingMetadata_ReturnsNullAndEmpty(string kind)
    {
        // Arrange
        using var document = kind switch
        {
            "none" => NewDocument(),
            "malformed" => XmpTestPackets.Open(XmpTestPackets.Malformed),
            "dtd" => XmpTestPackets.Open(XmpTestPackets.WithDtd),
            _ => XmpTestPackets.Open(Encoding.ASCII.GetBytes("this is not a zlib stream"), "/Type /Metadata /Subtype /XML /Filter /FlateDecode"),
        };

        // Act and assert: nothing is thrown
        Assert.Null(document.FindXmpProperty(Report, "Fact"));
        Assert.Empty(document.GetXmpProperties(Report));
    }

    /// <summary>
    ///     Proves that a write to a packet that cannot be read throws <see cref="PdfFormatException"/> and leaves the
    ///     damaged packet as it was, instead of replacing it.
    /// </summary>
    /// <param name="text">The damaged metadata text.</param>
    [Theory]
    [InlineData(XmpTestPackets.Malformed)]
    [InlineData(XmpTestPackets.WithDtd)]
    public void PdfXmpProperties_SetXmpProperty_UnreadablePacket_ThrowsPdfFormatExceptionAndLeavesPacket(string text)
    {
        // Arrange
        using var document = XmpTestPackets.Open(text);

        // Act and assert: refused for a value and for a removal, and the packet is untouched
        Assert.Throws<PdfFormatException>(() => document.SetXmpProperty(Report, "rep", "Fact", "x"));
        Assert.Throws<PdfFormatException>(() => document.SetXmpProperty(Report, "rep", "Fact", null));
        Assert.Equal(text, document.GetXmpMetadata());
    }

    /// <summary>
    ///     Proves that arguments the method refuses throw <see cref="ArgumentException"/>: an empty, relative, or
    ///     white-space namespace, a namespace PDF/A or PdfKit manages, a reserved or invalid prefix, an invalid name, a
    ///     value with a character XML cannot hold or a carriage return, and an empty description.
    /// </summary>
    /// <param name="namespaceUri">The namespace.</param>
    /// <param name="prefix">The prefix.</param>
    /// <param name="name">The name.</param>
    /// <param name="value">The value.</param>
    /// <param name="description">The description.</param>
    [Theory]
    [InlineData("", "p", "n", "v", null)]
    [InlineData("relative/namespace", "p", "n", "v", null)]
    [InlineData("urn:has space", "p", "n", "v", null)]
    [InlineData("urn:has\ttab", "p", "n", "v", null)]
    [InlineData("http://purl.org/dc/elements/1.1/", "ex", "title", "v", null)]
    [InlineData("http://ns.adobe.com/pdf/1.3/", "ex", "Keywords", "v", null)]
    [InlineData("http://www.aiim.org/pdfa/ns/id/", "ex", "part", "v", null)]
    [InlineData("http://www.aiim.org/pdfa/ns/extension/", "ex", "schemas", "v", null)]
    [InlineData("http://www.aiim.org/pdfua/ns/id/", "ex", "part", "v", null)]
    [InlineData("http://www.w3.org/1999/02/22-rdf-syntax-ns#", "ex", "about", "v", null)]
    [InlineData("http://www.w3.org/XML/1998/namespace", "ex", "lang", "v", null)]
    [InlineData("adobe:ns:meta/", "ex", "xmpmeta", "v", null)]
    [InlineData(Report, "", "n", "v", null)]
    [InlineData(Report, "dc", "n", "v", null)]
    [InlineData(Report, "pdfaExtension", "n", "v", null)]
    [InlineData(Report, "xml", "n", "v", null)]
    [InlineData(Report, "xml.p", "n", "v", null)]
    [InlineData(Report, "1p", "n", "v", null)]
    [InlineData(Report, "a:b", "n", "v", null)]
    [InlineData(Report, "a b", "n", "v", null)]
    [InlineData(Report, "p", "", "v", null)]
    [InlineData(Report, "p", "1n", "v", null)]
    [InlineData(Report, "p", "a:b", "v", null)]
    [InlineData(Report, "p", "a b", "v", null)]
    [InlineData(Report, "p", "n", "a\rb", null)]
    [InlineData(Report, "p", "n", "a\u0001b", null)]
    [InlineData(Report, "p", "n", "\uFFFF", null)]
    [InlineData(Report, "p", "n", "v", "")]
    [InlineData(Report, "p", "n", "v", "   ")]
    [InlineData(Report, "p", "n", "v", "line\rbreak")]
    public void PdfXmpProperties_SetXmpProperty_InvalidArguments_ThrowsAndChangesNothing(string namespaceUri, string prefix, string name, string? value, string? description)
    {
        // Arrange
        using var document = NewDocument();

        // Act and assert: refused, and no metadata was created
        Assert.Throws<ArgumentException>(() => document.SetXmpProperty(namespaceUri, prefix, name, value, description));
        Assert.Null(document.GetXmpMetadata());
    }

    /// <summary>
    ///     Proves that a lone surrogate, which XML cannot hold, is refused in a namespace, a value, and a description
    ///     (the test data of a theory cannot carry one, so the strings are built here).
    /// </summary>
    [Fact]
    public void PdfXmpProperties_SetXmpProperty_LoneSurrogate_Throws()
    {
        // Arrange
        using var document = NewDocument();
        var lone = new string([(char)0xD800]);

        // Act and assert: each place that takes text refuses it, and no metadata was created
        Assert.Throws<ArgumentException>(() => document.SetXmpProperty("urn:lone" + lone, "p", "n", "v"));
        Assert.Throws<ArgumentException>(() => document.SetXmpProperty(Report, "p", "n", "lone" + lone));
        Assert.Throws<ArgumentException>(() => document.SetXmpProperty(Report, "p", "n", "v", "lone" + lone));
        Assert.Null(document.GetXmpMetadata());
    }

    /// <summary>
    ///     Proves that null arguments, a closed document, and an empty lookup are refused with the documented
    ///     exceptions, and that reads accept any non-empty namespace and name.
    /// </summary>
    [Fact]
    public void PdfXmpProperties_Members_NullArgumentsAndClosedDocument_Throw()
    {
        // Arrange
        var document = NewDocument();

        // Act and assert: null arguments
        Assert.Throws<ArgumentNullException>(() => document.SetXmpProperty(null!, "p", "n", "v"));
        Assert.Throws<ArgumentNullException>(() => document.SetXmpProperty(Report, null!, "n", "v"));
        Assert.Throws<ArgumentNullException>(() => document.SetXmpProperty(Report, "p", null!, "v"));
        Assert.Throws<ArgumentNullException>(() => document.FindXmpProperty(null!, "n"));
        Assert.Throws<ArgumentNullException>(() => document.FindXmpProperty(Report, null!));
        Assert.Throws<ArgumentNullException>(() => document.GetXmpProperties(null!));
        Assert.Throws<ArgumentException>(() => document.FindXmpProperty(string.Empty, "n"));
        Assert.Throws<ArgumentException>(() => document.FindXmpProperty(Report, string.Empty));
        Assert.Throws<ArgumentException>(() => document.GetXmpProperties(string.Empty));

        // Act and assert: a closed document
        document.Dispose();
        Assert.Throws<ObjectDisposedException>(() => document.SetXmpProperty(Report, "p", "n", "v"));
        Assert.Throws<ObjectDisposedException>(() => document.FindXmpProperty(Report, "n"));
        Assert.Throws<ObjectDisposedException>(() => document.GetXmpProperties(Report));
    }

    /// <summary>
    ///     Proves that a prefix that the packet binds to another namespace is refused, while the prefix the packet
    ///     already uses for the namespace is reused whatever prefix is asked for.
    /// </summary>
    [Fact]
    public void PdfXmpProperties_SetXmpProperty_PrefixBindings_ConflictRefusedAndExistingPrefixReused()
    {
        // Arrange: a packet that binds ex to another namespace and r to the report namespace
        using var document = XmpTestPackets.Open(XmpTestPackets.Wrap(
            $"<rdf:Description rdf:about=\"\" xmlns:ex=\"urn:example:other\" xmlns:r=\"{Report}\"><ex:Thing>t</ex:Thing></rdf:Description>"));

        // Act and assert: the conflicting prefix is refused and nothing changed
        var before = document.GetXmpMetadata();
        Assert.Throws<ArgumentException>(() => document.SetXmpProperty(Audit, "ex", "Fact", "x"));
        Assert.Equal(before, document.GetXmpMetadata());

        // Act: the report namespace is already bound to r
        document.SetXmpProperty(Report, "rep", "Fact", "x");
        var xmp = document.GetXmpMetadataDocument()!;

        // Assert: the element uses r, the declaration names r, and rep was never declared
        Assert.Equal("r", xmp.Descendants(XNamespace.Get(Report) + "Fact").Single().GetPrefixOfNamespace(Report));
        Assert.Equal("r", SchemaResources(document).Single().Element(PdfASchema + "prefix")!.Value);
        Assert.DoesNotContain("xmlns:rep", document.GetXmpMetadata(), StringComparison.Ordinal);
        Assert.Equal("x", document.FindXmpProperty(Report, "Fact"));
    }

    /// <summary>
    ///     Proves that an existing schema description of the namespace is repaired rather than duplicated: a
    ///     description with another prefix gets the prefix of the packet and keeps its other properties, an incomplete
    ///     description is replaced, and a declaration with another value type is replaced.
    /// </summary>
    [Fact]
    public void PdfXmpProperties_SetXmpProperty_ExistingSchemaDescription_RepairedNotDuplicated()
    {
        // Arrange: a complete description with a wrong prefix and a property of an unsuitable type, plus an incomplete one for another namespace
        const string Schemas =
            "<pdfaExtension:schemas xmlns:pdfaExtension=\"http://www.aiim.org/pdfa/ns/extension/\" xmlns:pdfaSchema=\"http://www.aiim.org/pdfa/ns/schema#\" xmlns:pdfaProperty=\"http://www.aiim.org/pdfa/ns/property#\"><rdf:Bag>" +
            $"<rdf:li rdf:parseType=\"Resource\"><pdfaSchema:schema>Mine</pdfaSchema:schema><pdfaSchema:namespaceURI>{Report}</pdfaSchema:namespaceURI><pdfaSchema:prefix>wrong</pdfaSchema:prefix><pdfaSchema:property><rdf:Seq>" +
            "<rdf:li rdf:parseType=\"Resource\"><pdfaProperty:name>Other</pdfaProperty:name><pdfaProperty:valueType>Text</pdfaProperty:valueType><pdfaProperty:category>internal</pdfaProperty:category><pdfaProperty:description>Kept</pdfaProperty:description></rdf:li>" +
            "<rdf:li rdf:parseType=\"Resource\"><pdfaProperty:name>Fact</pdfaProperty:name><pdfaProperty:valueType>Integer</pdfaProperty:valueType><pdfaProperty:category>external</pdfaProperty:category><pdfaProperty:description>Old</pdfaProperty:description></rdf:li>" +
            "</rdf:Seq></pdfaSchema:property></rdf:li>" +
            $"<rdf:li rdf:parseType=\"Resource\"><pdfaSchema:namespaceURI>{Audit}</pdfaSchema:namespaceURI></rdf:li>" +
            "</rdf:Bag></pdfaExtension:schemas>";
        using var document = XmpTestPackets.Open(XmpTestPackets.Wrap(
            $"<rdf:Description rdf:about=\"\" xmlns:r=\"{Report}\" xmlns:a=\"{Audit}\"><r:Other>o</r:Other>{Schemas}</rdf:Description>"));

        // Act
        document.SetXmpProperty(Report, "rep", "Fact", "x");
        document.SetXmpProperty(Audit, "aud", "Approver", "Jane");

        // Assert: one description per namespace, with the repaired prefix, both report properties, and the text type
        var resources = SchemaResources(document);
        Assert.Equal(2, resources.Count);
        var report = resources.Single(item => item.Element(PdfASchema + "namespaceURI")!.Value == Report);
        Assert.Equal("r", report.Element(PdfASchema + "prefix")!.Value);
        Assert.Equal("Mine", report.Element(PdfASchema + "schema")!.Value);
        Assert.Equal(["Other", "Fact"], DeclaredNames(report));
        var fact = report.Descendants(PdfAProperty + "name").Single(item => item.Value == "Fact").Parent!;
        Assert.Equal(("Text", "Custom property Fact"), (fact.Element(PdfAProperty + "valueType")!.Value, fact.Element(PdfAProperty + "description")!.Value));
        var audit = resources.Single(item => item.Element(PdfASchema + "namespaceURI")!.Value == Audit);
        Assert.Equal(["Approver"], DeclaredNames(audit));
        Assert.Equal("Custom properties (a)", audit.Element(PdfASchema + "schema")!.Value);
    }

    /// <summary>
    ///     Proves that a property in the attribute form or spread over several descriptions is replaced by one element
    ///     and that the element that is kept stays in its place.
    /// </summary>
    [Fact]
    public void PdfXmpProperties_SetXmpProperty_OtherForms_ReplacedByOneElement()
    {
        // Arrange: the property as an attribute, as an element with a language attribute, and as an element in a second description
        using var document = XmpTestPackets.Open(XmpTestPackets.Wrap(
            $"<rdf:Description rdf:about=\"\" xmlns:r=\"{Report}\" r:Fact=\"attribute\"><r:Fact xml:lang=\"en\">with attribute</r:Fact><r:Before>b</r:Before></rdf:Description>" +
            $"<rdf:Description rdf:about=\"\" xmlns:r=\"{Report}\"><r:Fact>second</r:Fact><r:Fact>third</r:Fact><r:After>a</r:After></rdf:Description>"));

        // Act
        document.SetXmpProperty(Report, "rep", "Fact", "replaced");

        // Assert: one element remains, the other properties are untouched and in place
        var xmp = document.GetXmpMetadataDocument()!;
        Assert.Equal("replaced", Assert.Single(xmp.Descendants(XNamespace.Get(Report) + "Fact")).Value);
        Assert.DoesNotContain(xmp.Descendants(Rdf + "Description").SelectMany(item => item.Attributes()), attribute => attribute.Name.LocalName == "Fact");
        Assert.Equal(["Before", "Fact", "After"], document.GetXmpProperties(Report).Keys);
        Assert.Equal("b", document.FindXmpProperty(Report, "Before"));
        Assert.Equal("a", document.FindXmpProperty(Report, "After"));
    }

    /// <summary>
    ///     Proves that the properties, their declarations, and the PDF/A output work together in either order: the
    ///     values survive, the packet holds one description per namespace, and the PDF/A checker finds nothing.
    /// </summary>
    /// <param name="propertiesFirst">Whether the properties are set before PDF/A is enabled.</param>
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void PdfXmpProperties_SetXmpProperty_BeforeAndAfterEnablePdfA_PropertiesAndSchemaSurviveAndCheckerClean(bool propertiesFirst)
    {
        // Arrange and act: a PDF/A-3b document, saved and reopened
        using var built = BuildPdfA(propertiesFirst);
        using var document = Reopen(built);

        // Assert: values, declarations, identification, and a clean check
        Assert.Equal("sha256:abc", document.FindXmpProperty(Report, "Digest"));
        Assert.Equal("Jane Doe", document.FindXmpProperty(Audit, "Approver"));
        Assert.Equal(2, SchemaResources(document).Count);
        Assert.Equal("PDF/A-3b", document.GetXmpInfo()!.PdfA!.ToString());
        Assert.Empty(CheckerMessages(document));
    }

    /// <summary>
    ///     Proves that a PDF/A-3a document that is also PDF/UA-1 keeps the PDF/UA schema description and the custom
    ///     schema descriptions in one bag, in every order of the three calls, and that the checker finds nothing.
    /// </summary>
    /// <param name="propertiesFirst">Whether the properties are set before PDF/UA and PDF/A are enabled.</param>
    /// <param name="pdfUaFirst">Whether PDF/UA is enabled before PDF/A.</param>
    [Theory]
    [InlineData(true, true)]
    [InlineData(true, false)]
    [InlineData(false, true)]
    [InlineData(false, false)]
    public void PdfXmpProperties_SetXmpProperty_WithPdfUaSchema_BothSchemasInOneBag(bool propertiesFirst, bool pdfUaFirst)
    {
        // Arrange and act
        using var built = BuildTaggedPdfA(propertiesFirst, pdfUaFirst);
        using var document = Reopen(built);

        // Assert: one schemas element, one bag, three descriptions (PDF/UA and two custom), values intact, and a clean check
        var xmp = document.GetXmpMetadataDocument()!;
        var bag = Assert.Single(xmp.Descendants(PdfAExtension + "schemas")).Element(Rdf + "Bag")!;
        var namespaces = bag.Elements(Rdf + "li").Select(item => item.Element(PdfASchema + "namespaceURI")!.Value).Order(StringComparer.Ordinal).ToList();
        Assert.Equal(new[] { Audit, Report, "http://www.aiim.org/pdfua/ns/id/" }.Order(StringComparer.Ordinal), namespaces);
        Assert.Equal("sha256:abc", document.FindXmpProperty(Report, "Digest"));
        Assert.Equal("Jane Doe", document.FindXmpProperty(Audit, "Approver"));
        Assert.Equal(1, document.GetXmpInfo()!.PdfUaPart);
        Assert.Empty(CheckerMessages(document));
    }

    /// <summary>
    ///     Proves that a custom entry of the information dictionary next to an XMP property of a PDF/A-3b document
    ///     stays in the dictionary, is not mirrored into XMP (PDF/A-1 to PDF/A-3 do not require it), and the checker
    ///     finds nothing.
    /// </summary>
    [Fact]
    public void PdfXmpProperties_SetXmpProperty_CustomInfoEntryInPdfA3b_NotMirroredAndCheckerClean()
    {
        // Arrange: an information entry and an XMP property in a PDF/A document
        using var built = BuildPdfA(propertiesFirst: false);
        built.Info.SetCustomEntry("ContentDigest", "sha256:info");

        // Act
        using var document = Reopen(built);

        // Assert: both are present, the entry is only in the dictionary, and the check is clean
        Assert.Equal("sha256:info", document.Info.FindText("ContentDigest"));
        Assert.Equal("sha256:abc", document.FindXmpProperty(Report, "Digest"));
        Assert.DoesNotContain("ContentDigest", document.GetXmpMetadata(), StringComparison.Ordinal);
        Assert.Empty(CheckerMessages(document));
    }

    /// <summary>
    ///     Proves that the read is bounded by the description limit of the typed view, and that a very long value
    ///     round trips whole.
    /// </summary>
    [Fact]
    public void PdfXmpProperties_FindXmpProperty_HostilePacketAndLongValue_BoundedReadAndExactValue()
    {
        // Arrange: 1,001 descriptions, the property in the first and a second one only in the last
        var descriptions = new StringBuilder($"<rdf:Description rdf:about=\"\" xmlns:r=\"{Report}\"><r:First>yes</r:First></rdf:Description>");
        for (var index = 0; index < PdfXmpInfo.MaxDescriptions - 1; index++)
        {
            descriptions.Append($"<rdf:Description rdf:about=\"\" xmlns:r=\"{Report}\"><r:N{index}>v</r:N{index}></rdf:Description>");
        }

        descriptions.Append($"<rdf:Description rdf:about=\"\" xmlns:r=\"{Report}\"><r:Beyond>no</r:Beyond></rdf:Description>");
        using var hostile = XmpTestPackets.Open(XmpTestPackets.Wrap(descriptions.ToString()));
        var longValue = new string('x', 200_000);
        using var document = NewDocument();
        document.SetXmpProperty(Report, "rep", "Long", longValue);

        // Act
        using var reopened = Reopen(document);

        // Assert: the read stops at the limit, the long value is whole
        Assert.Equal("yes", hostile.FindXmpProperty(Report, "First"));
        Assert.Equal("v", hostile.FindXmpProperty(Report, "N5"));
        Assert.Null(hostile.FindXmpProperty(Report, "Beyond"));
        Assert.Equal(PdfXmpInfo.MaxDescriptions, hostile.GetXmpProperties(Report).Count);
        Assert.Equal(longValue, reopened.FindXmpProperty(Report, "Long"));
    }

    /// <summary>
    ///     Proves that a property set on an opened document is written by an incremental save as one new revision: the
    ///     original bytes are a prefix of the output and the value is readable.
    /// </summary>
    [Fact]
    public void PdfXmpProperties_SetXmpProperty_OpenedDocumentIncrementalSave_OneNewRevisionAndOriginalBytesKept()
    {
        // Arrange: a saved document, opened
        using var source = NewDocument();
        var original = source.ToArray();
        using var opened = PdfDocument.Open(original);
        var revisions = opened.Revisions.Count;

        // Act
        opened.SetXmpProperty(Report, "rep", "Fact", "added later");
        var updated = opened.ToArray(new PdfSaveOptions { Mode = PdfSaveMode.Incremental });
        using var reopened = PdfDocument.Open(updated);

        // Assert
        Assert.True(updated.AsSpan().StartsWith(original));
        Assert.Equal(revisions + 1, reopened.Revisions.Count);
        Assert.Equal("added later", reopened.FindXmpProperty(Report, "Fact"));
    }
}
