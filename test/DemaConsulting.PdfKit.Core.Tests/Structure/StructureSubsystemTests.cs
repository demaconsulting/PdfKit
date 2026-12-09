using DemaConsulting.PdfKit.Core.Tests.TestSupport;
using DemaConsulting.PdfKit.Objects;

namespace DemaConsulting.PdfKit.Core.Tests.Structure;

/// <summary>
///     Subsystem tests for the Structure subsystem: reading the structure tree of tagged documents, resolving roles,
///     attributes, and inherited properties, and bounding the work of hostile trees.
/// </summary>
/// <remarks>
///     Tagged documents are built with PdfKit's content builder and fonts (Content and Fonts subsystems), their
///     structure added through the object model (<see cref="TestStructureBuilder"/>), saved, and reopened (Document
///     subsystem), or written by hand with <see cref="TaggedTestFile"/>. These are the subsystem's documented
///     dependencies; nothing is mocked.
/// </remarks>
public class StructureSubsystemTests
{
    /// <summary>
    ///     Proves that a built tagged document's tree is read after saving: producer types resolved through the role
    ///     map, class and own attributes combined, languages inherited, and elements found by identifier and through the
    ///     parent tree.
    /// </summary>
    [Fact]
    public void StructureSubsystem_RoleMapAttributesLanguage_Resolved()
    {
        // Arrange: a document in en-US with a Sect in de-DE holding a Heading1, a table cell with a class and own
        // attributes, and an ID tree
        using var built = PdfDocument.Create();
        var page = built.AddPage(PdfPageSize.A4);
        page.BeginContent()
            .BeginMarkedContent(new PdfName("Heading1"), 0)
            .BeginText().SetFont(PdfStandardFont.Helvetica, 18).MoveText(72, 760).ShowText("Title").EndText()
            .EndMarkedContent()
            .Finish();
        var structure = new TestStructureBuilder(built);
        structure.Root["RoleMap"] = new PdfDictionary { ["Heading1"] = new PdfName("H1"), ["Cell"] = new PdfName("TD") };
        structure.Root["ClassMap"] = new PdfDictionary { ["Wide"] = new PdfDictionary { ["O"] = new PdfName("Table"), ["ColSpan"] = new PdfInteger(2) } };
        var sect = structure.Element(null, "Sect", page, new PdfDictionary { ["Lang"] = PdfString.FromText("de-DE") });
        var heading = structure.Element(sect, "Heading1", entries: new PdfDictionary { ["ID"] = PdfString.FromText("h-1") });
        structure.Mcid(heading, 0);
        structure.Element(null, "Cell", page, new PdfDictionary
        {
            ["C"] = new PdfName("Wide"),
            ["A"] = new PdfDictionary { ["O"] = new PdfName("Table"), ["RowSpan"] = new PdfInteger(3) },
        });
        structure.Root["IDTree"] = new PdfDictionary { ["Names"] = new PdfArray([PdfString.FromText("h-1"), heading]) };
        structure.ParentTree(0, new PdfArray([heading]));
        page.Dictionary["StructParents"] = new PdfInteger(0);
        built.Catalog["Lang"] = PdfString.FromText("en-US");
        structure.Finish();
        using var document = PdfDocument.Open(built.ToArray());

        // Act: read the tree
        var tree = PdfStructureTree.Read(document);
        var headingElement = tree.FindById("h-1");
        var cell = tree.Children[1];

        // Assert: tagged and usable, roles resolved, languages inherited, attributes combined
        Assert.True(tree.IsTagged);
        Assert.True(tree.IsUsable);
        Assert.Equal(("Heading1", "H1", 1), (headingElement?.Type.Value, headingElement?.StandardType?.Value, headingElement?.HeadingLevel));
        Assert.Equal(("de-DE", "de-DE"), (tree.Children[0].Language, headingElement?.EffectiveLanguage));
        Assert.Equal(("TD", "en-US"), (cell.StandardType?.Value, cell.EffectiveLanguage));
        Assert.Equal((3, 2), (cell.RowSpan, cell.ColSpan));
        Assert.Equal(["Wide"], cell.Classes.Select(name => name.Value));
        Assert.Same(document.Pages[0], headingElement?.Page);
        Assert.Same(headingElement, tree.FindElement(document.Pages[0], 0));
        Assert.Empty(tree.Issues);
    }

    /// <summary>
    ///     Proves that hostile trees are read within bounds and reported: cycles through kids, shared elements, nesting
    ///     10,000 levels deep, a role-map cycle, and a node budget; and that a missing parent tree gives no reverse
    ///     lookups.
    /// </summary>
    [Fact]
    public void StructureSubsystem_HostileTrees_BoundedAndReported()
    {
        // Arrange: a root listing a cyclic Sect, a Div sharing it, a role-map cycle, and a 10,000-deep chain of Divs
        const int Levels = 10_000;
        using var document = TaggedTestFile.Open(
            "/StructTreeRoot << /RoleMap << /A /B /B /A >> /K [101 0 R 102 0 R << /S /A >> 1000 0 R] >>",
            [TaggedTestFile.Tagged("P", 0, "x")],
            builder =>
            {
                builder
                    .Object(101, $"<< /S /Sect /Pg {TaggedTestFile.PageRef(0)} /K [101 0 R 0] >>")
                    .Object(102, "<< /S /Div /K [101 0 R] >>");
                for (var level = 0; level < Levels; level++)
                {
                    builder.Object(1000 + level, level + 1 < Levels ? $"<< /S /Div /K {1001 + level} 0 R >>" : "<< /S /P >>");
                }
            },
            ["/StructParents 0"]);

        // Act: read with the defaults and with a budget of 50 nodes
        var tree = PdfStructureTree.Read(document);
        var budgeted = PdfStructureTree.Read(document, new PdfStructureReadOptions { MaxNodes = 50 });

        // Assert: every defect reported, the depth cut at 256 levels, the tree truncated
        var kinds = tree.Issues.Select(issue => issue.Kind).ToHashSet();
        Assert.Superset(
            new HashSet<PdfStructureIssueKind>
            {
                PdfStructureIssueKind.CyclicElement,
                PdfStructureIssueKind.SharedElement,
                PdfStructureIssueKind.RoleMapCycle,
                PdfStructureIssueKind.DepthExceeded,
            },
            kinds);
        Assert.Equal(3 + 256, tree.ElementCount);
        Assert.True(tree.IsTruncated);
        Assert.False(tree.IsUsable);

        // Assert: the budget stops the read early and is reported; no parent tree means no reverse lookup
        Assert.True(budgeted.ElementCount < 50);
        Assert.Contains(budgeted.Issues, issue => issue.Kind == PdfStructureIssueKind.NodeLimitReached);
        Assert.Null(tree.FindElement(document.Pages[0], 0));
    }
}
