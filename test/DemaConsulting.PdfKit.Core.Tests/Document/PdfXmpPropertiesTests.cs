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
    ///     Proves that the properties of a namespace are listed in the order of the packet, and that a namespace
    ///     without properties gives an empty result.
    /// </summary>
    [Fact]
    public void PdfXmpProperties_GetXmpProperties_TwoProperties_ListedInPacketOrder()
    {
        // Arrange: two properties whose names are not in alphabetical order
        using var document = NewDocument();
        document.SetXmpProperty(Report, "rep", "Zeta", "z");
        document.SetXmpProperty(Report, "rep", "Alpha", "a");

        // Act
        using var reopened = Reopen(document);
        var report = reopened.GetXmpProperties(Report);

        // Assert: packet order, and an empty result for a namespace that is not in the packet
        Assert.Equal(["Zeta", "Alpha"], report.Keys);
        Assert.Equal(["z", "a"], report.Values);
        Assert.Empty(reopened.GetXmpProperties("urn:example:none"));
    }

    /// <summary>
    ///     Proves that the same local name in two namespaces gives two properties that are read apart.
    /// </summary>
    [Fact]
    public void PdfXmpProperties_FindXmpProperty_SameLocalNameInTwoNamespaces_KeptApart()
    {
        // Arrange
        using var document = NewDocument();
        document.SetXmpProperty(Report, "rep", "Alpha", "a");
        document.SetXmpProperty(Audit, "aud", "Alpha", "other");

        // Act
        using var reopened = Reopen(document);

        // Assert: each namespace has its own value and its own list
        Assert.Equal("a", reopened.FindXmpProperty(Report, "Alpha"));
        Assert.Equal("other", reopened.FindXmpProperty(Audit, "Alpha"));
        Assert.Equal(new Dictionary<string, string> { ["Alpha"] = "a" }, reopened.GetXmpProperties(Report));
        Assert.Equal(new Dictionary<string, string> { ["Alpha"] = "other" }, reopened.GetXmpProperties(Audit));
    }

    /// <summary>
    ///     Proves that a property of a document without metadata is written as one declared element in a new packet,
    ///     with one schema description in one <c>pdfaExtension:schemas</c> bag, although the document is not PDF/A.
    /// </summary>
    [Fact]
    public void PdfXmpProperties_SetXmpProperty_NonPdfADocument_CreatesBagAndDeclaresProperty()
    {
        // Arrange: a document without metadata and without PDF/A
        using var document = NewDocument();
        Assert.Null(document.GetXmpMetadata());

        // Act
        document.SetXmpProperty(Report, "rep", "Fact", "x");

        // Assert: one bag that holds one description, which declares the property
        var xmp = document.GetXmpMetadataDocument()!;
        var bag = Assert.Single(xmp.Descendants(PdfAExtension + "schemas")).Element(Rdf + "Bag");
        Assert.NotNull(bag);
        Assert.Equal(["Fact"], DeclaredNames(Assert.Single(SchemaResources(document))));
        Assert.Equal("x", Assert.Single(xmp.Descendants(XNamespace.Get(Report) + "Fact")).Value);
    }

    /// <summary>
    ///     Proves that two namespaces are declared in two schema descriptions, each naming its own properties.
    /// </summary>
    [Fact]
    public void PdfXmpProperties_SetXmpProperty_TwoNamespaces_OneSchemaDescriptionEach()
    {
        // Arrange and act: two properties in one namespace and one in another
        using var document = NewDocument();
        document.SetXmpProperty(Report, "rep", "Zeta", "z");
        document.SetXmpProperty(Report, "rep", "Alpha", "a");
        document.SetXmpProperty(Audit, "aud", "Alpha", "other");
        using var reopened = Reopen(document);

        // Assert: one description per namespace, naming its properties in order
        var resources = SchemaResources(reopened);
        Assert.Equal(2, resources.Count);
        Assert.Equal(["Zeta", "Alpha"], DeclaredNames(resources.Single(item => item.Element(PdfASchema + "namespaceURI")!.Value == Report)));
        Assert.Equal(["Alpha"], DeclaredNames(resources.Single(item => item.Element(PdfASchema + "namespaceURI")!.Value == Audit)));
    }

    /// <summary>
    ///     Proves that the declaration holds the schema name, the namespace, the prefix, and for each property the name,
    ///     the value type Text, and the category external.
    /// </summary>
    [Fact]
    public void PdfXmpProperties_SetXmpProperty_Declaration_HasRequiredFields()
    {
        // Arrange and act: two properties in one namespace
        using var document = NewDocument();
        document.SetXmpProperty(Report, "rep", "Plain", "1");
        document.SetXmpProperty(Report, "rep", "Other", "2");
        var resource = SchemaResources(document).Single();
        var entries = resource.Descendants(PdfAProperty + "name").Select(item => item.Parent!).ToList();
        static string Field(XElement entry, string name) => entry.Element(PdfAProperty + name)!.Value;

        // Assert: the fields of the description and of each property
        Assert.Equal("Custom properties (rep)", resource.Element(PdfASchema + "schema")!.Value);
        Assert.Equal(Report, resource.Element(PdfASchema + "namespaceURI")!.Value);
        Assert.Equal("rep", resource.Element(PdfASchema + "prefix")!.Value);
        Assert.Equal(["Plain", "Other"], entries.Select(entry => Field(entry, "name")));
        Assert.Equal(["Text", "Text"], entries.Select(entry => Field(entry, "valueType")));
        Assert.Equal(["external", "external"], entries.Select(entry => Field(entry, "category")));
    }

    /// <summary>
    ///     Proves that the description of a declared property is generated, given (trimmed), kept when a later write
    ///     gives none, and replaced when a later write gives one.
    /// </summary>
    [Fact]
    public void PdfXmpProperties_SetXmpProperty_DeclarationDescription_GeneratedGivenKeptAndReplaced()
    {
        // Arrange and act: the first property has a generated description, the second a given one
        using var document = NewDocument();
        document.SetXmpProperty(Report, "rep", "Plain", "1");
        document.SetXmpProperty(Report, "rep", "Described", "2", "  What it means  ");
        static string Description(PdfDocument document, string name) =>
            SchemaResources(document).Single().Descendants(PdfAProperty + "name").Single(item => item.Value == name).Parent!
                .Element(PdfAProperty + "description")!.Value;

        // Assert: generated and trimmed given descriptions
        Assert.Equal("Custom property Plain", Description(document, "Plain"));
        Assert.Equal("What it means", Description(document, "Described"));

        // Act: setting again without a description keeps it; a given one replaces it
        document.SetXmpProperty(Report, "rep", "Described", "3");
        var kept = Description(document, "Described");
        document.SetXmpProperty(Report, "rep", "Described", "3", "Changed");
        var replaced = Description(document, "Described");

        // Assert
        Assert.Equal("What it means", kept);
        Assert.Equal("Changed", replaced);
    }

    /// <summary>
    ///     Proves that a null value removes the declaration of the property and keeps the declarations of the
    ///     properties that stay.
    /// </summary>
    [Fact]
    public void PdfXmpProperties_SetXmpProperty_NullValue_RemovesDeclarationAndKeepsOthers()
    {
        // Arrange: two properties in one namespace and one in another
        using var document = NewDocument();
        document.SetXmpProperty(Report, "rep", "One", "1");
        document.SetXmpProperty(Report, "rep", "Two", "2");
        document.SetXmpProperty(Audit, "aud", "Only", "3");

        // Act: remove one property
        document.SetXmpProperty(Report, "rep", "One", null);

        // Assert: the other property and its declaration stay, and so does the other namespace
        Assert.Equal(["Two"], DeclaredNames(SchemaResources(document).Single(item => item.Element(PdfASchema + "namespaceURI")!.Value == Report)));
        Assert.Equal(["Only"], DeclaredNames(SchemaResources(document).Single(item => item.Element(PdfASchema + "namespaceURI")!.Value == Audit)));
        Assert.Equal("2", document.FindXmpProperty(Report, "Two"));
    }

    /// <summary>
    ///     Proves that removing the last property of a namespace drops its schema description, and removing the last
    ///     description drops the schema list.
    /// </summary>
    [Fact]
    public void PdfXmpProperties_SetXmpProperty_NullValue_RemovesEmptySchemaDescriptionAndList()
    {
        // Arrange: one property in each of two namespaces
        using var document = NewDocument();
        document.SetXmpProperty(Report, "rep", "Two", "2");
        document.SetXmpProperty(Audit, "aud", "Only", "3");

        // Act and assert: removing the last property of a namespace drops its description
        document.SetXmpProperty(Report, "rep", "Two", null);
        Assert.Equal(Audit, Assert.Single(SchemaResources(document)).Element(PdfASchema + "namespaceURI")!.Value);

        // Act and assert: removing the last description drops the list
        document.SetXmpProperty(Audit, "aud", "Only", null);
        Assert.Empty(document.GetXmpMetadataDocument()!.Descendants(PdfAExtension + "schemas"));
        using var reopened = Reopen(document);
        Assert.Empty(reopened.GetXmpProperties(Report));
        Assert.Empty(reopened.GetXmpProperties(Audit));
    }

    /// <summary>
    ///     Proves that a null value removes the property in every form and in every description: the attribute, an
    ///     element with a language attribute, and repeated elements.
    /// </summary>
    [Fact]
    public void PdfXmpProperties_SetXmpProperty_NullValue_RemovesEveryFormInEveryDescription()
    {
        // Arrange: the property as an attribute, as elements in two descriptions, next to another property
        using var document = XmpTestPackets.Open(XmpTestPackets.Wrap(
            $"<rdf:Description rdf:about=\"\" xmlns:r=\"{Report}\" r:Fact=\"attribute\"><r:Fact xml:lang=\"en\">with attribute</r:Fact><r:Keep>k</r:Keep></rdf:Description>" +
            $"<rdf:Description rdf:about=\"\" xmlns:r=\"{Report}\"><r:Fact>second</r:Fact><r:Fact>third</r:Fact></rdf:Description>"));

        // Act
        document.SetXmpProperty(Report, "rep", "Fact", null);

        // Assert: nothing of the property remains and the other property is untouched
        var xmp = document.GetXmpMetadataDocument()!;
        Assert.Empty(xmp.Descendants(XNamespace.Get(Report) + "Fact"));
        Assert.DoesNotContain(xmp.Descendants(Rdf + "Description").SelectMany(item => item.Attributes()), attribute => attribute.Name.LocalName == "Fact");
        Assert.Null(document.FindXmpProperty(Report, "Fact"));
        Assert.Equal("k", document.FindXmpProperty(Report, "Keep"));
    }

    /// <summary>
    ///     Proves that a property is written as a simple text element of the first description of a packet that has
    ///     several.
    /// </summary>
    [Fact]
    public void PdfXmpProperties_SetXmpProperty_SeveralDescriptions_ElementInFirstDescription()
    {
        // Arrange: a packet with two descriptions
        using var document = XmpTestPackets.Open(XmpTestPackets.Wrap(
            "<rdf:Description rdf:about=\"\" xmlns:ex=\"urn:example:other\"><ex:A>a</ex:A></rdf:Description>" +
            "<rdf:Description rdf:about=\"\" xmlns:ex=\"urn:example:other\"><ex:B>b</ex:B></rdf:Description>"));

        // Act
        document.SetXmpProperty(Report, "rep", "Fact", "x");

        // Assert: the element is a child of the first description and holds the text
        var descriptions = document.GetXmpMetadataDocument()!.Descendants(Rdf + "Description").ToList();
        var element = Assert.Single(descriptions[0].Elements(XNamespace.Get(Report) + "Fact"));
        Assert.Equal("x", element.Value);
        Assert.False(element.HasElements);
        Assert.Empty(descriptions[1].Elements(XNamespace.Get(Report) + "Fact"));
    }

    /// <summary>
    ///     Proves that a property of a document without metadata creates a new packet that holds it.
    /// </summary>
    [Fact]
    public void PdfXmpProperties_SetXmpProperty_NoMetadata_CreatesPacket()
    {
        // Arrange: a document without metadata
        using var document = NewDocument();
        Assert.Null(document.GetXmpMetadata());

        // Act
        document.SetXmpProperty(Report, "rep", "Fact", "x");

        // Assert: a packet exists, and the value is in it after a save
        Assert.NotNull(document.GetXmpMetadata());
        using var reopened = Reopen(document);
        Assert.Equal("x", reopened.FindXmpProperty(Report, "Fact"));
    }

    /// <summary>
    ///     Proves that an element that is replaced keeps its place among the other properties of its description.
    /// </summary>
    [Fact]
    public void PdfXmpProperties_SetXmpProperty_ExistingElement_KeepsItsPlace()
    {
        // Arrange: a property between two others
        using var document = XmpTestPackets.Open(XmpTestPackets.Wrap(
            $"<rdf:Description rdf:about=\"\" xmlns:r=\"{Report}\"><r:Before>b</r:Before><r:Fact>old</r:Fact><r:After>a</r:After></rdf:Description>"));

        // Act
        document.SetXmpProperty(Report, "rep", "Fact", "new");

        // Assert: the order of the properties is unchanged and the value is new
        Assert.Equal(["Before", "Fact", "After"], document.GetXmpProperties(Report).Keys);
        Assert.Equal("new", document.FindXmpProperty(Report, "Fact"));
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
    ///     Proves that a property is read from the attribute form and from a simple child element of a description.
    /// </summary>
    [Fact]
    public void PdfXmpProperties_FindXmpProperty_ForeignPacket_AttributeAndSimpleElementRead()
    {
        // Arrange: one property as an attribute and one as an element, in the second of two descriptions
        using var document = XmpTestPackets.Open(XmpTestPackets.Wrap(
            $"<rdf:Description rdf:about=\"\" xmlns:r=\"{Report}\" r:Attr=\"attribute value\"></rdf:Description>" +
            $"<rdf:Description rdf:about=\"\" xmlns:r=\"{Report}\"><r:Simple>element value</r:Simple></rdf:Description>"));

        // Act and assert: both forms give their text, and a missing name gives null
        Assert.Equal("attribute value", document.FindXmpProperty(Report, "Attr"));
        Assert.Equal("element value", document.FindXmpProperty(Report, "Simple"));
        Assert.Null(document.FindXmpProperty(Report, "Missing"));
        Assert.Equal(["Attr", "Simple"], document.GetXmpProperties(Report).Keys);
    }

    /// <summary>
    ///     Proves that a property is read from the default item (else the first item) of an <c>rdf:Alt</c>, and from
    ///     the first item of an <c>rdf:Seq</c> and an <c>rdf:Bag</c>.
    /// </summary>
    [Fact]
    public void PdfXmpProperties_FindXmpProperty_ForeignPacket_ContainersReadFromDefaultOrFirstItem()
    {
        // Arrange: an Alt with a default item, an Alt without one, a Seq, and a Bag
        using var document = XmpTestPackets.Open(XmpTestPackets.Wrap(
            $"<rdf:Description rdf:about=\"\" xmlns:r=\"{Report}\">" +
            "<r:Alt><rdf:Alt><rdf:li xml:lang=\"de\">German</rdf:li><rdf:li xml:lang=\"x-default\">Default</rdf:li></rdf:Alt></r:Alt>" +
            "<r:AltFirst><rdf:Alt><rdf:li xml:lang=\"de\">German</rdf:li><rdf:li xml:lang=\"fr\">French</rdf:li></rdf:Alt></r:AltFirst>" +
            "<r:Seq><rdf:Seq><rdf:li>first</rdf:li><rdf:li>second</rdf:li></rdf:Seq></r:Seq>" +
            "<r:Bag><rdf:Bag><rdf:li>only</rdf:li></rdf:Bag></r:Bag></rdf:Description>"));

        // Act and assert: the default item, else the first item
        Assert.Equal("Default", document.FindXmpProperty(Report, "Alt"));
        Assert.Equal("German", document.FindXmpProperty(Report, "AltFirst"));
        Assert.Equal("first", document.FindXmpProperty(Report, "Seq"));
        Assert.Equal("only", document.FindXmpProperty(Report, "Bag"));
    }

    /// <summary>
    ///     Proves that the first occurrence of a name wins, also across descriptions.
    /// </summary>
    [Fact]
    public void PdfXmpProperties_FindXmpProperty_ForeignPacket_FirstOccurrenceWins()
    {
        // Arrange: a name twice in the first description and again in the second
        using var document = XmpTestPackets.Open(XmpTestPackets.Wrap(
            $"<rdf:Description rdf:about=\"\" xmlns:r=\"{Report}\"><r:Twice>one</r:Twice><r:Twice>zero</r:Twice></rdf:Description>" +
            $"<rdf:Description rdf:about=\"\" xmlns:r=\"{Report}\"><r:Twice>two</r:Twice><r:Later>later</r:Later></rdf:Description>"));

        // Act and assert: the first text, listed once
        Assert.Equal("one", document.FindXmpProperty(Report, "Twice"));
        Assert.Equal("later", document.FindXmpProperty(Report, "Later"));
        Assert.Equal(["Twice", "Later"], document.GetXmpProperties(Report).Keys);
        Assert.Equal("one", document.GetXmpProperties(Report)["Twice"]);
    }

    /// <summary>
    ///     Proves that a property that holds another structure, or an empty container, is left out.
    /// </summary>
    [Fact]
    public void PdfXmpProperties_FindXmpProperty_ForeignPacket_StructuresLeftOut()
    {
        // Arrange: a structure, an empty sequence, and a simple property
        using var document = XmpTestPackets.Open(XmpTestPackets.Wrap(
            $"<rdf:Description rdf:about=\"\" xmlns:r=\"{Report}\">" +
            "<r:Structure><r:Inner>x</r:Inner></r:Structure><r:Empty><rdf:Seq/></r:Empty><r:Simple>s</r:Simple></rdf:Description>"));

        // Act and assert: only the simple property is found
        Assert.Null(document.FindXmpProperty(Report, "Structure"));
        Assert.Null(document.FindXmpProperty(Report, "Empty"));
        Assert.Equal(["Simple"], document.GetXmpProperties(Report).Keys);
    }

    /// <summary>
    ///     Proves that the properties of the standard namespaces can be read too.
    /// </summary>
    [Fact]
    public void PdfXmpProperties_FindXmpProperty_StandardNamespace_Read()
    {
        // Arrange: a Dublin Core title and a PDF schema producer
        using var document = XmpTestPackets.Open(XmpTestPackets.Wrap(
            $"<rdf:Description rdf:about=\"\" xmlns:dc=\"{DublinCore}\" xmlns:pdf=\"http://ns.adobe.com/pdf/1.3/\" pdf:Producer=\"Engine 3\">" +
            "<dc:title><rdf:Alt><rdf:li xml:lang=\"x-default\">A title</rdf:li></rdf:Alt></dc:title></rdf:Description>"));

        // Act and assert
        Assert.Equal("A title", document.FindXmpProperty(DublinCore, "title"));
        Assert.Equal("Engine 3", document.FindXmpProperty("http://ns.adobe.com/pdf/1.3/", "Producer"));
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
    ///     Proves that an empty namespace, a namespace that is not an absolute URI, and a namespace with white space or
    ///     control characters are refused with <see cref="ArgumentException"/> before anything changes.
    /// </summary>
    /// <param name="namespaceUri">The namespace.</param>
    [Theory]
    [InlineData("")]
    [InlineData("relative/namespace")]
    [InlineData("urn:has space")]
    [InlineData("urn:has\ttab")]
    [InlineData("urn:has\u0001control")]
    public void PdfXmpProperties_SetXmpProperty_InvalidNamespace_ThrowsAndChangesNothing(string namespaceUri)
    {
        // Arrange
        using var document = NewDocument();

        // Act and assert: refused, and no metadata was created
        Assert.Throws<ArgumentException>(() => document.SetXmpProperty(namespaceUri, "p", "n", "v"));
        Assert.Null(document.GetXmpMetadata());
    }

    /// <summary>
    ///     Proves that a namespace that PDF/A or PdfKit manages (the predefined schemas, RDF, XML, the XMP wrapper, and
    ///     the PDF/UA identification) is refused with <see cref="ArgumentException"/> before anything changes.
    /// </summary>
    /// <param name="namespaceUri">The managed namespace.</param>
    /// <param name="name">A name in that namespace.</param>
    [Theory]
    [InlineData("http://purl.org/dc/elements/1.1/", "title")]
    [InlineData("http://ns.adobe.com/pdf/1.3/", "Keywords")]
    [InlineData("http://www.aiim.org/pdfa/ns/id/", "part")]
    [InlineData("http://www.aiim.org/pdfa/ns/extension/", "schemas")]
    [InlineData("http://www.aiim.org/pdfua/ns/id/", "part")]
    [InlineData("http://www.w3.org/1999/02/22-rdf-syntax-ns#", "about")]
    [InlineData("http://www.w3.org/XML/1998/namespace", "lang")]
    [InlineData("adobe:ns:meta/", "xmpmeta")]
    public void PdfXmpProperties_SetXmpProperty_ManagedNamespace_ThrowsAndChangesNothing(string namespaceUri, string name)
    {
        // Arrange
        using var document = NewDocument();

        // Act and assert: refused, and no metadata was created
        Assert.Throws<ArgumentException>(() => document.SetXmpProperty(namespaceUri, "ex", name, "v"));
        Assert.Null(document.GetXmpMetadata());
    }

    /// <summary>
    ///     Proves that an empty prefix, a prefix that is not an XML name without a colon, a prefix that starts with
    ///     xml, and a prefix that PDF/A or XMP reserves are refused with <see cref="ArgumentException"/> before
    ///     anything changes.
    /// </summary>
    /// <param name="prefix">The prefix.</param>
    [Theory]
    [InlineData("")]
    [InlineData("dc")]
    [InlineData("pdfaExtension")]
    [InlineData("xml")]
    [InlineData("xml.p")]
    [InlineData("1p")]
    [InlineData("a:b")]
    [InlineData("a b")]
    public void PdfXmpProperties_SetXmpProperty_InvalidPrefix_ThrowsAndChangesNothing(string prefix)
    {
        // Arrange
        using var document = NewDocument();

        // Act and assert: refused, and no metadata was created
        Assert.Throws<ArgumentException>(() => document.SetXmpProperty(Report, prefix, "n", "v"));
        Assert.Null(document.GetXmpMetadata());
    }

    /// <summary>
    ///     Proves that an empty name and a name that is not an XML name without a colon are refused with
    ///     <see cref="ArgumentException"/> before anything changes.
    /// </summary>
    /// <param name="name">The name.</param>
    [Theory]
    [InlineData("")]
    [InlineData("1n")]
    [InlineData("a:b")]
    [InlineData("a b")]
    public void PdfXmpProperties_SetXmpProperty_InvalidName_ThrowsAndChangesNothing(string name)
    {
        // Arrange
        using var document = NewDocument();

        // Act and assert: refused, and no metadata was created
        Assert.Throws<ArgumentException>(() => document.SetXmpProperty(Report, "p", name, "v"));
        Assert.Null(document.GetXmpMetadata());
    }

    /// <summary>
    ///     Proves that a value with a carriage return or a character XML cannot hold is refused with
    ///     <see cref="ArgumentException"/> before anything changes.
    /// </summary>
    /// <param name="value">The value.</param>
    [Theory]
    [InlineData("a\rb")]
    [InlineData("a\u0001b")]
    [InlineData("\uFFFF")]
    public void PdfXmpProperties_SetXmpProperty_InvalidValue_ThrowsAndChangesNothing(string value)
    {
        // Arrange
        using var document = NewDocument();

        // Act and assert: refused, and no metadata was created
        Assert.Throws<ArgumentException>(() => document.SetXmpProperty(Report, "p", "n", value));
        Assert.Null(document.GetXmpMetadata());
    }

    /// <summary>
    ///     Proves that an empty or white-space description, a description with a carriage return, and a description
    ///     with a character XML cannot hold are refused with <see cref="ArgumentException"/> before anything changes.
    /// </summary>
    /// <param name="description">The description.</param>
    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("line\rbreak")]
    [InlineData("control\u0001")]
    public void PdfXmpProperties_SetXmpProperty_InvalidDescription_ThrowsAndChangesNothing(string description)
    {
        // Arrange
        using var document = NewDocument();

        // Act and assert: refused, and no metadata was created
        Assert.Throws<ArgumentException>(() => document.SetXmpProperty(Report, "p", "n", "v", description));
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
    ///     Proves that null arguments are refused with <see cref="ArgumentNullException"/>, and that the reads refuse an
    ///     empty namespace or name with <see cref="ArgumentException"/>.
    /// </summary>
    [Fact]
    public void PdfXmpProperties_Members_NullAndEmptyArguments_Throw()
    {
        // Arrange
        using var document = NewDocument();

        // Act and assert: null arguments
        Assert.Throws<ArgumentNullException>(() => document.SetXmpProperty(null!, "p", "n", "v"));
        Assert.Throws<ArgumentNullException>(() => document.SetXmpProperty(Report, null!, "n", "v"));
        Assert.Throws<ArgumentNullException>(() => document.SetXmpProperty(Report, "p", null!, "v"));
        Assert.Throws<ArgumentNullException>(() => document.FindXmpProperty(null!, "n"));
        Assert.Throws<ArgumentNullException>(() => document.FindXmpProperty(Report, null!));
        Assert.Throws<ArgumentNullException>(() => document.GetXmpProperties(null!));

        // Act and assert: empty lookups
        Assert.Throws<ArgumentException>(() => document.FindXmpProperty(string.Empty, "n"));
        Assert.Throws<ArgumentException>(() => document.FindXmpProperty(Report, string.Empty));
        Assert.Throws<ArgumentException>(() => document.GetXmpProperties(string.Empty));
        Assert.Null(document.GetXmpMetadata());
    }

    /// <summary>
    ///     Proves that a closed document refuses the members with <see cref="ObjectDisposedException"/>.
    /// </summary>
    [Fact]
    public void PdfXmpProperties_Members_ClosedDocument_ThrowsObjectDisposed()
    {
        // Arrange
        var document = NewDocument();
        document.Dispose();

        // Act and assert
        Assert.Throws<ObjectDisposedException>(() => document.SetXmpProperty(Report, "p", "n", "v"));
        Assert.Throws<ObjectDisposedException>(() => document.FindXmpProperty(Report, "n"));
        Assert.Throws<ObjectDisposedException>(() => document.GetXmpProperties(Report));
    }

    /// <summary>
    ///     Proves that a prefix that the packet binds to another namespace is refused and nothing changes.
    /// </summary>
    [Fact]
    public void PdfXmpProperties_SetXmpProperty_PrefixBoundToOtherNamespace_ThrowsAndChangesNothing()
    {
        // Arrange: a packet that binds ex to another namespace
        using var document = XmpTestPackets.Open(XmpTestPackets.Wrap(
            "<rdf:Description rdf:about=\"\" xmlns:ex=\"urn:example:other\"><ex:Thing>t</ex:Thing></rdf:Description>"));
        var before = document.GetXmpMetadata();

        // Act and assert: the conflicting prefix is refused and nothing changed
        Assert.Throws<ArgumentException>(() => document.SetXmpProperty(Audit, "ex", "Fact", "x"));
        Assert.Equal(before, document.GetXmpMetadata());
    }

    /// <summary>
    ///     Proves that the prefix the packet already binds to the namespace is reused whatever prefix is asked for.
    /// </summary>
    [Fact]
    public void PdfXmpProperties_SetXmpProperty_PrefixAlreadyBound_ExistingPrefixReused()
    {
        // Arrange: a packet that binds r to the report namespace
        using var document = XmpTestPackets.Open(XmpTestPackets.Wrap(
            $"<rdf:Description rdf:about=\"\" xmlns:r=\"{Report}\"><r:Thing>t</r:Thing></rdf:Description>"));

        // Act: ask for another prefix
        document.SetXmpProperty(Report, "rep", "Fact", "x");
        var xmp = document.GetXmpMetadataDocument()!;

        // Assert: the element uses r, the declaration names r, and rep was never declared
        Assert.Equal("r", xmp.Descendants(XNamespace.Get(Report) + "Fact").Single().GetPrefixOfNamespace(Report));
        Assert.Equal("r", SchemaResources(document).Single().Element(PdfASchema + "prefix")!.Value);
        Assert.DoesNotContain("xmlns:rep", document.GetXmpMetadata(), StringComparison.Ordinal);
        Assert.Equal("x", document.FindXmpProperty(Report, "Fact"));
    }

    /// <summary>
    ///     Builds a packet whose wrapper element binds extra prefixes.
    /// </summary>
    /// <param name="wrapperBindings">Namespace declarations for the <c>x:xmpmeta</c> element, or empty.</param>
    /// <param name="descriptions">The <c>rdf:Description</c> elements.</param>
    /// <returns>The packet text.</returns>
    private static string PacketWithWrapperBindings(string wrapperBindings, string descriptions) =>
        "<?xpacket begin=\"\uFEFF\" id=\"W5M0MpCehiHzreSzNTczkc9d\"?>" +
        $"<x:xmpmeta xmlns:x=\"adobe:ns:meta/\" {wrapperBindings}><rdf:RDF xmlns:rdf=\"http://www.w3.org/1999/02/22-rdf-syntax-ns#\">" +
        descriptions +
        "</rdf:RDF></x:xmpmeta><?xpacket end=\"w\"?>";

    /// <summary>
    ///     Counts the declarations of a namespace in the packet of a document, on every element.
    /// </summary>
    /// <param name="document">The document.</param>
    /// <param name="namespaceUri">The namespace name.</param>
    /// <returns>The number of <c>xmlns:</c> attributes that bind the namespace.</returns>
    private static int CountBindings(PdfDocument document, string namespaceUri) =>
        document.GetXmpMetadataDocument()!.Descendants().Attributes().Count(item => item.IsNamespaceDeclaration && item.Value == namespaceUri);

    /// <summary>
    ///     Proves that a namespace that only the second description binds, as an attribute or as an element, keeps its
    ///     prefix: the requested prefix is ignored, no second binding is made, the new property goes to the description
    ///     that has the binding, the declaration names the existing prefix, and both properties read back.
    /// </summary>
    /// <param name="attributeForm">Whether the existing property of the namespace is an attribute or an element.</param>
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void PdfXmpProperties_SetXmpProperty_NamespaceBoundOnSecondDescription_ExistingPrefixWins(bool attributeForm)
    {
        // Arrange: the first description binds another namespace, the second binds the report namespace to r
        var attribute = attributeForm ? " r:Thing=\"t\"" : string.Empty;
        var element = attributeForm ? string.Empty : "<r:Thing>t</r:Thing>";
        using var document = XmpTestPackets.Open(XmpTestPackets.Wrap(
            "<rdf:Description rdf:about=\"\" xmlns:ex=\"urn:example:other\"><ex:A>a</ex:A></rdf:Description>" +
            $"<rdf:Description rdf:about=\"\" xmlns:r=\"{Report}\"{attribute}>{element}</rdf:Description>"));

        // Act: ask for another prefix
        document.SetXmpProperty(Report, "rep", "Fact", "x");

        // Assert: the element sits in the second description with the prefix r, and r is the only binding
        var descriptions = document.GetXmpMetadataDocument()!.Descendants(Rdf + "Description").ToList();
        Assert.Empty(descriptions[0].Elements(XNamespace.Get(Report) + "Fact"));
        var fact = Assert.Single(descriptions[1].Elements(XNamespace.Get(Report) + "Fact"));
        Assert.Equal("r", fact.GetPrefixOfNamespace(Report));
        Assert.Equal(1, CountBindings(document, Report));
        Assert.DoesNotContain("xmlns:rep", document.GetXmpMetadata(), StringComparison.Ordinal);
        Assert.Equal("r", Assert.Single(SchemaResources(document)).Element(PdfASchema + "prefix")!.Value);

        // Assert: both properties read back
        Assert.Equal("x", document.FindXmpProperty(Report, "Fact"));
        Assert.Equal("t", document.FindXmpProperty(Report, "Thing"));
        Assert.Equal(["Thing", "Fact"], document.GetXmpProperties(Report).Keys);
    }

    /// <summary>
    ///     Proves that a binding on an element around the descriptions (the <c>x:xmpmeta</c> wrapper) is the existing
    ///     prefix: it is reused and the requested prefix is not bound again.
    /// </summary>
    [Fact]
    public void PdfXmpProperties_SetXmpProperty_NamespaceBoundOnWrapper_ExistingPrefixWins()
    {
        // Arrange: the wrapper binds the report namespace to r
        using var document = XmpTestPackets.Open(PacketWithWrapperBindings(
            $"xmlns:r=\"{Report}\"",
            "<rdf:Description rdf:about=\"\"/>"));

        // Act
        document.SetXmpProperty(Report, "rep", "Fact", "x");

        // Assert: one binding, the prefix r on the element and in the declaration
        var fact = document.GetXmpMetadataDocument()!.Descendants(XNamespace.Get(Report) + "Fact").Single();
        Assert.Equal("r", fact.GetPrefixOfNamespace(Report));
        Assert.Equal(1, CountBindings(document, Report));
        Assert.Equal("r", Assert.Single(SchemaResources(document)).Element(PdfASchema + "prefix")!.Value);
        Assert.Equal("x", document.FindXmpProperty(Report, "Fact"));
    }

    /// <summary>
    ///     Proves that the prefix the packet binds to the namespace wins over a conflict of the requested prefix: a
    ///     request is ignored, not checked, when the namespace already has a prefix.
    /// </summary>
    [Fact]
    public void PdfXmpProperties_SetXmpProperty_NamespaceBoundOnSecondDescription_RequestedPrefixBoundElsewhereIgnored()
    {
        // Arrange: the first description binds rep to another namespace, the second binds r to the report namespace
        using var document = XmpTestPackets.Open(XmpTestPackets.Wrap(
            "<rdf:Description rdf:about=\"\" xmlns:rep=\"urn:example:other\"><rep:A>a</rep:A></rdf:Description>" +
            $"<rdf:Description rdf:about=\"\" xmlns:r=\"{Report}\"><r:Thing>t</r:Thing></rdf:Description>"));

        // Act
        document.SetXmpProperty(Report, "rep", "Fact", "x");

        // Assert: no exception, and the property is in the second description with the prefix r
        Assert.Equal("x", document.FindXmpProperty(Report, "Fact"));
        Assert.Equal(1, CountBindings(document, Report));
        var fact = document.GetXmpMetadataDocument()!.Descendants(XNamespace.Get(Report) + "Fact").Single();
        Assert.Equal("r", fact.GetPrefixOfNamespace(Report));
    }

    /// <summary>
    ///     Proves that a requested prefix that a later description, or the wrapper, binds to another namespace is
    ///     refused and nothing changes, although that binding is not in scope of the first description.
    /// </summary>
    /// <param name="onWrapper">Whether the conflicting binding is on the wrapper element rather than a later description.</param>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void PdfXmpProperties_SetXmpProperty_PrefixBoundToOtherNamespaceLater_ThrowsAndChangesNothing(bool onWrapper)
    {
        // Arrange: the conflicting binding of ex is on the second description or on the wrapper, not on the first description
        var text = onWrapper
            ? PacketWithWrapperBindings("xmlns:ex=\"urn:example:other\"", "<rdf:Description rdf:about=\"\"/>")
            : XmpTestPackets.Wrap(
                "<rdf:Description rdf:about=\"\"/>" +
                "<rdf:Description rdf:about=\"\" xmlns:ex=\"urn:example:other\"><ex:Thing>t</ex:Thing></rdf:Description>");
        using var document = XmpTestPackets.Open(text);
        var before = document.GetXmpMetadata();

        // Act and assert: the conflicting prefix is refused and nothing changed
        Assert.Throws<ArgumentException>(() => document.SetXmpProperty(Audit, "ex", "Fact", "x"));
        Assert.Equal(before, document.GetXmpMetadata());
    }

    /// <summary>
    ///     Proves that the properties of a namespace are read from any description, in the attribute form and in the
    ///     element form, also when each description binds the namespace to its own prefix.
    /// </summary>
    [Fact]
    public void PdfXmpProperties_FindXmpProperty_LaterDescriptions_BothFormsRead()
    {
        // Arrange: the second description has an attribute and the third an element, each with its own prefix
        using var document = XmpTestPackets.Open(XmpTestPackets.Wrap(
            "<rdf:Description rdf:about=\"\" xmlns:ex=\"urn:example:other\"><ex:A>a</ex:A></rdf:Description>" +
            $"<rdf:Description rdf:about=\"\" xmlns:r=\"{Report}\" r:FromAttribute=\"attribute\"/>" +
            $"<rdf:Description rdf:about=\"\" xmlns:q=\"{Report}\"><q:FromElement>element</q:FromElement></rdf:Description>"));

        // Act and assert: both are found by name and listed in packet order
        Assert.Equal("attribute", document.FindXmpProperty(Report, "FromAttribute"));
        Assert.Equal("element", document.FindXmpProperty(Report, "FromElement"));
        Assert.Null(document.FindXmpProperty(Report, "A"));
        Assert.Equal(new Dictionary<string, string> { ["FromAttribute"] = "attribute", ["FromElement"] = "element" }, document.GetXmpProperties(Report));
    }

    /// <summary>
    ///     Proves that a property that sits on a later description is replaced there, in place: the attribute becomes
    ///     an element of that description, and an element with an attribute keeps its place; nothing is added to the
    ///     first description and no prefix is bound again.
    /// </summary>
    /// <param name="attributeForm">Whether the existing property is an attribute or an element with a language attribute.</param>
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void PdfXmpProperties_SetXmpProperty_PropertyOnSecondDescription_ReplacedInPlace(bool attributeForm)
    {
        // Arrange: the property exists only on the second description
        var attribute = attributeForm ? " r:Fact=\"old\"" : string.Empty;
        var middle = attributeForm ? string.Empty : "<r:Fact xml:lang=\"en\">old</r:Fact>";
        using var document = XmpTestPackets.Open(XmpTestPackets.Wrap(
            "<rdf:Description rdf:about=\"\" xmlns:ex=\"urn:example:other\"><ex:A>a</ex:A></rdf:Description>" +
            $"<rdf:Description rdf:about=\"\" xmlns:r=\"{Report}\"{attribute}><r:Before>b</r:Before>{middle}<r:After>z</r:After></rdf:Description>"));

        // Act
        document.SetXmpProperty(Report, "rep", "Fact", "new");

        // Assert: one plain element in the second description, no attribute, no copy in the first description
        var xmp = document.GetXmpMetadataDocument()!;
        var descriptions = xmp.Descendants(Rdf + "Description").ToList();
        Assert.Empty(descriptions[0].Elements(XNamespace.Get(Report) + "Fact"));
        var fact = Assert.Single(xmp.Descendants(XNamespace.Get(Report) + "Fact"));
        Assert.Same(descriptions[1], fact.Parent);
        Assert.Equal("new", fact.Value);
        Assert.False(fact.HasAttributes);
        Assert.Empty(xmp.Descendants().Attributes(XNamespace.Get(Report) + "Fact"));
        Assert.Equal(1, CountBindings(document, Report));
        Assert.Equal("new", document.FindXmpProperty(Report, "Fact"));

        // Assert: the element form keeps its place between the other properties
        string[] expected = attributeForm ? ["Before", "After", "Fact"] : ["Before", "Fact", "After"];
        Assert.Equal(expected, document.GetXmpProperties(Report).Keys);
    }

    /// <summary>
    ///     Proves that a schema description and list that a later description holds are reused and kept in step when a
    ///     property is set, and that removing the property removes its declaration from them.
    /// </summary>
    [Fact]
    public void PdfXmpProperties_SetXmpProperty_SchemaDescriptionOnSecondDescription_ReusedAndRemovedFrom()
    {
        // Arrange: the second description binds the namespace and holds the schema list that describes it
        using var document = XmpTestPackets.Open(XmpTestPackets.Wrap(
            "<rdf:Description rdf:about=\"\" xmlns:ex=\"urn:example:other\"><ex:A>a</ex:A></rdf:Description>" +
            $"<rdf:Description rdf:about=\"\" xmlns:r=\"{Report}\"><r:Other>o</r:Other>{ReportSchemas("r", null)}</rdf:Description>"));

        // Act: set the property
        document.SetXmpProperty(Report, "rep", "Fact", "x");

        // Assert: one list and one description, which names both properties; the first description got nothing
        var xmp = document.GetXmpMetadataDocument()!;
        Assert.Single(xmp.Descendants(PdfAExtension + "schemas"));
        Assert.Equal(["Other", "Fact"], DeclaredNames(Assert.Single(SchemaResources(document))));
        Assert.Equal(1, CountBindings(document, Report));
        Assert.DoesNotContain("xmlns:rep", document.GetXmpMetadata(), StringComparison.Ordinal);

        // Act: remove the property
        document.SetXmpProperty(Report, "rep", "Fact", null);

        // Assert: the declaration is gone, the other one stays
        Assert.Null(document.FindXmpProperty(Report, "Fact"));
        Assert.Equal(["Other"], DeclaredNames(Assert.Single(SchemaResources(document))));
    }

    /// <summary>Builds the text of a complete schema description of the report namespace.</summary>
    /// <param name="prefix">The prefix the description names.</param>
    /// <param name="factType">The value type the description declares for the property <c>Fact</c>, or null for no such declaration.</param>
    /// <returns>The <c>pdfaExtension:schemas</c> element.</returns>
    private static string ReportSchemas(string prefix, string? factType)
    {
        var fact = factType is null
            ? string.Empty
            : $"<rdf:li rdf:parseType=\"Resource\"><pdfaProperty:name>Fact</pdfaProperty:name><pdfaProperty:valueType>{factType}</pdfaProperty:valueType><pdfaProperty:category>external</pdfaProperty:category><pdfaProperty:description>Old</pdfaProperty:description></rdf:li>";
        return
            "<pdfaExtension:schemas xmlns:pdfaExtension=\"http://www.aiim.org/pdfa/ns/extension/\" xmlns:pdfaSchema=\"http://www.aiim.org/pdfa/ns/schema#\" xmlns:pdfaProperty=\"http://www.aiim.org/pdfa/ns/property#\"><rdf:Bag>" +
            $"<rdf:li rdf:parseType=\"Resource\"><pdfaSchema:schema>Mine</pdfaSchema:schema><pdfaSchema:namespaceURI>{Report}</pdfaSchema:namespaceURI><pdfaSchema:prefix>{prefix}</pdfaSchema:prefix><pdfaSchema:property><rdf:Seq>" +
            "<rdf:li rdf:parseType=\"Resource\"><pdfaProperty:name>Other</pdfaProperty:name><pdfaProperty:valueType>Text</pdfaProperty:valueType><pdfaProperty:category>internal</pdfaProperty:category><pdfaProperty:description>Kept</pdfaProperty:description></rdf:li>" +
            fact +
            "</rdf:Seq></pdfaSchema:property></rdf:li></rdf:Bag></pdfaExtension:schemas>";
    }

    /// <summary>
    ///     Proves that a property is added to a complete schema description of its namespace, which keeps its other
    ///     properties, its name, and its single place.
    /// </summary>
    [Fact]
    public void PdfXmpProperties_SetXmpProperty_CompleteSchemaDescription_PropertyAddedToIt()
    {
        // Arrange: a complete description with the right prefix and one declared property
        using var document = XmpTestPackets.Open(XmpTestPackets.Wrap(
            $"<rdf:Description rdf:about=\"\" xmlns:r=\"{Report}\"><r:Other>o</r:Other>{ReportSchemas("r", null)}</rdf:Description>"));

        // Act
        document.SetXmpProperty(Report, "rep", "Fact", "x");

        // Assert: one description, with its name, both properties, and the new one declared as text
        var report = Assert.Single(SchemaResources(document));
        Assert.Equal("Mine", report.Element(PdfASchema + "schema")!.Value);
        Assert.Equal(["Other", "Fact"], DeclaredNames(report));
    }

    /// <summary>
    ///     Proves that a complete schema description that names another prefix than the packet binds gets the prefix of
    ///     the packet instead of a second description.
    /// </summary>
    [Fact]
    public void PdfXmpProperties_SetXmpProperty_SchemaDescriptionWithOtherPrefix_PrefixRepaired()
    {
        // Arrange: a description that names the prefix wrong while the packet binds r
        using var document = XmpTestPackets.Open(XmpTestPackets.Wrap(
            $"<rdf:Description rdf:about=\"\" xmlns:r=\"{Report}\"><r:Other>o</r:Other>{ReportSchemas("wrong", null)}</rdf:Description>"));

        // Act
        document.SetXmpProperty(Report, "rep", "Fact", "x");

        // Assert: one description with the prefix of the packet
        var report = Assert.Single(SchemaResources(document));
        Assert.Equal("r", report.Element(PdfASchema + "prefix")!.Value);
        Assert.Equal(["Other", "Fact"], DeclaredNames(report));
    }

    /// <summary>
    ///     Proves that an incomplete schema description of the namespace is replaced by a complete one instead of being
    ///     duplicated.
    /// </summary>
    [Fact]
    public void PdfXmpProperties_SetXmpProperty_IncompleteSchemaDescription_ReplacedNotDuplicated()
    {
        // Arrange: a description that has only the namespace
        var schemas =
            "<pdfaExtension:schemas xmlns:pdfaExtension=\"http://www.aiim.org/pdfa/ns/extension/\" xmlns:pdfaSchema=\"http://www.aiim.org/pdfa/ns/schema#\"><rdf:Bag>" +
            $"<rdf:li rdf:parseType=\"Resource\"><pdfaSchema:namespaceURI>{Audit}</pdfaSchema:namespaceURI></rdf:li></rdf:Bag></pdfaExtension:schemas>";
        using var document = XmpTestPackets.Open(XmpTestPackets.Wrap(
            $"<rdf:Description rdf:about=\"\" xmlns:a=\"{Audit}\">{schemas}</rdf:Description>"));

        // Act
        document.SetXmpProperty(Audit, "aud", "Approver", "Jane");

        // Assert: one description, complete, with the property declared
        var audit = Assert.Single(SchemaResources(document));
        Assert.Equal(["Approver"], DeclaredNames(audit));
        Assert.Equal("Custom properties (a)", audit.Element(PdfASchema + "schema")!.Value);
        Assert.Equal("a", audit.Element(PdfASchema + "prefix")!.Value);
    }

    /// <summary>
    ///     Proves that a declaration of the property with another value type is replaced by the type Text instead of
    ///     being duplicated.
    /// </summary>
    [Fact]
    public void PdfXmpProperties_SetXmpProperty_DeclarationWithOtherValueType_ReplacedNotDuplicated()
    {
        // Arrange: a declaration of Fact as an Integer
        using var document = XmpTestPackets.Open(XmpTestPackets.Wrap(
            $"<rdf:Description rdf:about=\"\" xmlns:r=\"{Report}\"><r:Other>o</r:Other>{ReportSchemas("r", "Integer")}</rdf:Description>"));

        // Act
        document.SetXmpProperty(Report, "rep", "Fact", "x");

        // Assert: one declaration of Fact, as text
        var report = Assert.Single(SchemaResources(document));
        Assert.Equal(["Other", "Fact"], DeclaredNames(report));
        var fact = report.Descendants(PdfAProperty + "name").Single(item => item.Value == "Fact").Parent!;
        Assert.Equal(("Text", "Custom property Fact"), (fact.Element(PdfAProperty + "valueType")!.Value, fact.Element(PdfAProperty + "description")!.Value));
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
    ///     Proves that the read is bounded by the description limit of the typed view.
    /// </summary>
    [Fact]
    public void PdfXmpProperties_FindXmpProperty_HostilePacket_ReadStopsAtDescriptionLimit()
    {
        // Arrange: 1,001 descriptions, the property in the first and a second one only in the last
        var descriptions = new StringBuilder($"<rdf:Description rdf:about=\"\" xmlns:r=\"{Report}\"><r:First>yes</r:First></rdf:Description>");
        for (var index = 0; index < PdfXmpInfo.MaxDescriptions - 1; index++)
        {
            descriptions.Append($"<rdf:Description rdf:about=\"\" xmlns:r=\"{Report}\"><r:N{index}>v</r:N{index}></rdf:Description>");
        }

        descriptions.Append($"<rdf:Description rdf:about=\"\" xmlns:r=\"{Report}\"><r:Beyond>no</r:Beyond></rdf:Description>");
        using var hostile = XmpTestPackets.Open(XmpTestPackets.Wrap(descriptions.ToString()));

        // Act and assert: the read stops at the limit
        Assert.Equal("yes", hostile.FindXmpProperty(Report, "First"));
        Assert.Equal("v", hostile.FindXmpProperty(Report, "N5"));
        Assert.Null(hostile.FindXmpProperty(Report, "Beyond"));
        Assert.Equal(PdfXmpInfo.MaxDescriptions, hostile.GetXmpProperties(Report).Count);
    }

    /// <summary>
    ///     Proves that a very long value round trips whole.
    /// </summary>
    [Fact]
    public void PdfXmpProperties_FindXmpProperty_LongValue_ExactValue()
    {
        // Arrange
        var longValue = new string('x', 200_000);
        using var document = NewDocument();
        document.SetXmpProperty(Report, "rep", "Long", longValue);

        // Act
        using var reopened = Reopen(document);

        // Assert: the long value is whole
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
