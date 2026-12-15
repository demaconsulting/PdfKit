using DemaConsulting.PdfKit.Objects;

namespace DemaConsulting.PdfKit.Core.Tests.StructureWriting;

/// <summary>
///     Unit tests for the PdfStructureElementBuilder unit.
/// </summary>
/// <remarks>
///     Elements are created by the structure builder of a real document, their documented origin; the tests look at the
///     dictionaries the elements write.
/// </remarks>
public class PdfStructureElementBuilderTests
{
    /// <summary>
    ///     Begins an element of a new document.
    /// </summary>
    /// <param name="document">The new document.</param>
    /// <param name="type">The element type.</param>
    /// <returns>The open element.</returns>
    private static PdfStructureElementBuilder Begin(out PdfDocument document, PdfStandardStructureType type = PdfStandardStructureType.P)
    {
        document = PdfDocument.Create();
        return document.StructureBuilder.BeginElement(type);
    }

    /// <summary>
    ///     Proves that the text properties are written as text strings and removed by null.
    /// </summary>
    [Fact]
    public void PdfStructureElementBuilder_TextProperties_WrittenAndRemoved()
    {
        // Arrange and act: set every property
        using var owner = PdfDocument.Create();
        var element = owner.StructureBuilder.BeginElement(PdfStandardStructureType.Figure);
        element.Title = "Title";
        element.Language = "fr-CA";
        element.AlternateDescription = "Un schéma";
        element.ActualText = "Actual";
        element.Expansion = "Expanded";

        // Assert: entries and getters
        string[] keys = ["T", "Lang", "Alt", "ActualText", "E"];
        Assert.Equal(["Title", "fr-CA", "Un schéma", "Actual", "Expanded"], keys.Select(key => ((PdfString)element.Dictionary[key]).ToText()));
        Assert.Equal(("Title", "fr-CA", "Un schéma", "Actual", "Expanded"), (element.Title, element.Language, element.AlternateDescription, element.ActualText, element.Expansion));

        // Removal
        element.Title = null;
        element.Language = null;
        element.AlternateDescription = null;
        element.ActualText = null;
        element.Expansion = null;
        Assert.DoesNotContain(element.Dictionary.Keys, key => key.Value is "T" or "Lang" or "Alt" or "ActualText" or "E");
        Assert.Null(element.Title);
    }

    /// <summary>
    ///     Proves that ending is idempotent, that an ended element accepts no kids, and that disposing ends it.
    /// </summary>
    [Fact]
    public void PdfStructureElementBuilder_End_EndedElement_RefusesKidsAndEndsOnDispose()
    {
        // Arrange
        var element = Begin(out var owner);
        using var _ = owner;

        // Act
        element.Dispose();
        element.End();

        // Assert
        Assert.False(element.IsOpen);
        Assert.Throws<InvalidOperationException>(() => element.BeginChild(PdfStandardStructureType.Span));
        Assert.Throws<InvalidOperationException>(() => element.BeginChild("Mine", PdfStandardStructureType.Span));
        Assert.Equal(0, owner.StructureBuilder.OpenElementCount);
        Assert.Null(element.Parent);
    }

    /// <summary>
    ///     Proves that attributes are kept per owner: one owner is a dictionary, several are an array, the owner entry is
    ///     protected, and a set attribute is replaced.
    /// </summary>
    [Fact]
    public void PdfStructureElementBuilder_SetAttribute_PerOwner_DictionaryOrArray()
    {
        // Arrange
        var element = Begin(out var owner, PdfStandardStructureType.TD);
        using var _ = owner;

        // Act: one owner, then a second, then replace a value
        element.SetAttribute(new PdfName("Table"), new PdfName("Scope"), new PdfName("Row"));
        var single = Assert.IsType<PdfDictionary>(element.Dictionary["A"]);
        element.SetAttribute(new PdfName("Layout"), new PdfName("Width"), new PdfInteger(5));
        element.SetAttribute(new PdfName("Table"), new PdfName("Scope"), new PdfName("Column"));

        // Assert
        Assert.Equal("Table", ((PdfName)single["O"]).Value);
        var array = Assert.IsType<PdfArray>(element.Dictionary["A"]);
        Assert.Equal(["Table", "Layout"], array.Select(item => ((PdfName)((PdfDictionary)item)["O"]).Value));
        Assert.Equal("Column", ((PdfName)((PdfDictionary)array[0])["Scope"]).Value);
        Assert.Throws<ArgumentException>(() => element.SetAttribute(new PdfName("Table"), new PdfName("O"), new PdfName("X")));
        Assert.Throws<ArgumentNullException>(() => element.SetAttribute(null!, new PdfName("A"), new PdfName("X")));
        Assert.Throws<ArgumentNullException>(() => element.SetAttribute(new PdfName("Table"), null!, new PdfName("X")));
        Assert.Throws<ArgumentNullException>(() => element.SetAttribute(new PdfName("Table"), new PdfName("A"), null!));
    }

    /// <summary>
    ///     Proves that the typed attribute properties write the standard owners, names, and values and read them back, that
    ///     null removes an attribute, and that spans of 1 are left out.
    /// </summary>
    [Fact]
    public void PdfStructureElementBuilder_TypedAttributes_WriteStandardValues()
    {
        // Arrange and act
        var element = Begin(out var owner, PdfStandardStructureType.TH);
        using var _ = owner;
        element.BoundingBox = new PdfRectangle(1, 2, 3, 4);
        element.Placement = PdfStructurePlacement.Inline;
        element.TableScope = PdfStructureTableScope.Both;
        element.SetCellSpan(1, 3);
        element.SetTableHeaders(["h1", "h2"]);
        element.TableSummary = "Sums";
        element.ListNumbering = PdfStructureListNumbering.LowerRoman;
        var attributes = Assert.IsType<PdfArray>(element.Dictionary["A"]).Cast<PdfDictionary>().ToDictionary(item => ((PdfName)item["O"]).Value);

        // Assert
        Assert.Equal(4, Assert.IsType<PdfArray>(attributes["Layout"]["BBox"]).Count);
        Assert.Equal("Inline", ((PdfName)attributes["Layout"]["Placement"]).Value);
        Assert.Equal("Both", ((PdfName)attributes["Table"]["Scope"]).Value);
        Assert.Equal(3L, ((PdfInteger)attributes["Table"]["ColSpan"]).Value);
        Assert.False(attributes["Table"].ContainsKey("RowSpan"));
        Assert.Equal(["h1", "h2"], ((PdfArray)attributes["Table"]["Headers"]).Select(item => ((PdfString)item).ToText()));
        Assert.Equal("Sums", ((PdfString)attributes["Table"]["Summary"]).ToText());
        Assert.Equal("LowerRoman", ((PdfName)attributes["List"]["ListNumbering"]).Value);
        element.SetCellSpan(2, 1);
        Assert.Equal(2L, ((PdfInteger)((PdfDictionary)((PdfArray)element.Dictionary["A"])[1])["RowSpan"]).Value);
        Assert.Throws<ArgumentOutOfRangeException>(() => element.SetCellSpan(0, 1));
        Assert.Throws<ArgumentOutOfRangeException>(() => element.SetCellSpan(1, 0));
        Assert.Throws<ArgumentOutOfRangeException>(() => element.Placement = (PdfStructurePlacement)99);
        Assert.Throws<ArgumentOutOfRangeException>(() => element.TableScope = (PdfStructureTableScope)99);
        Assert.Throws<ArgumentOutOfRangeException>(() => element.ListNumbering = (PdfStructureListNumbering)99);
        Assert.Throws<ArgumentNullException>(() => element.SetTableHeaders(null!));
        Assert.Throws<ArgumentNullException>(() => element.SetTableHeaders([null!]));

        // Assert: the values are properties that read back, and null removes the attribute
        Assert.Equal(("Sums", PdfStructurePlacement.Inline), (element.TableSummary, element.Placement));
        element.TableSummary = null;
        Assert.Null(element.TableSummary);
        Assert.False(attributes["Table"].ContainsKey("Summary"));
    }

    /// <summary>
    ///     Proves that an annotation of a page becomes an object reference kid and gets a structure parent key that
    ///     leads back to the element, and that invalid annotations and pages are refused.
    /// </summary>
    [Fact]
    public void PdfStructureElementBuilder_AddAnnotation_ObjectReferenceAndStructParent()
    {
        // Arrange: a page with two links and an element
        var element = Begin(out var owner, PdfStandardStructureType.Link);
        using var _ = owner;
        using var other = PdfDocument.Create();
        var page = owner.AddPage(PdfPageSize.A4);
        var first = page.AddLinkAnnotation(new PdfRectangle(0, 0, 10, 10), new Uri("https://a.example/"));
        var second = page.AddLinkAnnotation(new PdfRectangle(0, 20, 10, 30), new Uri("https://b.example/"));

        // Act
        element.AddAnnotation(page, first);
        element.AddAnnotation(page, page.GetAnnotations()[1]);

        // Assert: two OBJR kids with the page and the annotation, keys 0 and 1 on the annotations
        var kids = Assert.IsType<PdfArray>(element.Dictionary["K"]).Cast<PdfDictionary>().ToList();
        Assert.Equal(["OBJR", "OBJR"], kids.Select(kid => ((PdfName)kid[PdfNames.Type]).Value));
        Assert.Equal([first, second], kids.Select(kid => kid["Obj"]));
        Assert.Equal(new PdfReference(page.ObjectId!.Value), kids[0]["Pg"]);
        Assert.Equal([0L, 1L], new[] { first, second }.Select(reference => ((PdfInteger)((PdfDictionary)owner.GetObject(reference.Id))["StructParent"]).Value));

        // Refusals: again, a non-dictionary, a page of another document, an ended element, null arguments
        Assert.Throws<InvalidOperationException>(() => element.AddAnnotation(page, first));
        Assert.Throws<ArgumentException>(() => element.AddAnnotation(page, new PdfReference(new PdfObjectId(9999, 0))));
        Assert.Throws<InvalidOperationException>(() => element.AddAnnotation(other.AddPage(PdfPageSize.A4), second));
        Assert.Throws<ArgumentNullException>(() => element.AddAnnotation(null!, first));
        Assert.Throws<ArgumentNullException>(() => element.AddAnnotation(page, (PdfReference)null!));
        Assert.Throws<ArgumentNullException>(() => element.AddAnnotation(page, (PdfAnnotation)null!));
        var third = page.AddLinkAnnotation(new PdfRectangle(0, 40, 10, 50), new Uri("https://c.example/"));
        element.End();
        Assert.Throws<InvalidOperationException>(() => element.AddAnnotation(page, third));
    }

    /// <summary>
    ///     Proves that a dictionary that is not in the page's annotations is refused and changed in no way.
    /// </summary>
    [Fact]
    public void PdfStructureElementBuilder_AddAnnotation_NotInPageAnnots_RefusedUnchanged()
    {
        // Arrange: a dictionary that is an object of the document but not an annotation of the page
        var element = Begin(out var owner, PdfStandardStructureType.Link);
        using var _ = owner;
        var page = owner.AddPage(PdfPageSize.A4);
        page.AddLinkAnnotation(new PdfRectangle(0, 0, 10, 10), new Uri("https://a.example/"));
        var foreign = new PdfDictionary { [PdfNames.Type] = new PdfName("Annot") };
        var reference = owner.AddObject(foreign);

        // Act and assert: refused, with no key and no kid
        Assert.Throws<ArgumentException>(() => element.AddAnnotation(page, reference));
        Assert.False(foreign.ContainsKey("StructParent"));
        Assert.False(element.Dictionary.ContainsKey("K"));

        // A page without annotations refuses as well
        Assert.Throws<ArgumentException>(() => element.AddAnnotation(owner.AddPage(PdfPageSize.A4), reference));
    }

    /// <summary>
    ///     Proves that setting a span back to 1 removes the attribute written earlier, and the attribute dictionary and
    ///     entry when nothing else is left in them.
    /// </summary>
    [Fact]
    public void PdfStructureElementBuilder_SetCellSpan_BackToOne_RemovesAttributes()
    {
        // Arrange: spans of 2 and another owner's attribute
        var element = Begin(out var owner, PdfStandardStructureType.TD);
        using var _ = owner;
        element.SetCellSpan(2, 3);
        element.BoundingBox = new PdfRectangle(1, 2, 3, 4);
        var table = Assert.IsType<PdfDictionary>(Assert.IsType<PdfArray>(element.Dictionary["A"])[0]);

        // Act and assert: one span removed, the other kept
        element.SetCellSpan(1, 3);
        Assert.False(table.ContainsKey("RowSpan"));
        Assert.Equal(3L, ((PdfInteger)table["ColSpan"]).Value);

        // Both removed: the table dictionary goes, the layout dictionary is the entry
        element.SetCellSpan(1, 1);
        var layout = Assert.IsType<PdfDictionary>(element.Dictionary["A"]);
        Assert.Equal("Layout", ((PdfName)layout["O"]).Value);

        // The last owner's dictionary goes with its entry
        element.SetCellSpan(4, 1);
        element.SetCellSpan(1, 1);
        Assert.Equal("Layout", ((PdfName)Assert.IsType<PdfDictionary>(element.Dictionary["A"])["O"]).Value);
        var only = Begin(out var second, PdfStandardStructureType.TD);
        using var __ = second;
        only.SetCellSpan(2, 2);
        only.SetCellSpan(1, 1);
        Assert.False(only.Dictionary.ContainsKey("A"));
    }
}
