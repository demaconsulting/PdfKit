using DemaConsulting.PdfKit.Core.Tests.TestSupport;
using DemaConsulting.PdfKit.Objects;

namespace DemaConsulting.PdfKit.Core.Tests;

/// <summary>
///     System-level tests of tagged PDF structure: reading the structure tree, linking it to page content, the logical
///     reading order, the usability verdict, and the bounds on hostile trees.
/// </summary>
/// <remarks>
///     Like the other system tests, each test uses only the public API on whole PDF files: tagged documents built with
///     PdfKit's content builder (which writes marked content with MCIDs) and given their structure tree through the
///     object model (<see cref="TestStructureBuilder"/>, since PdfKit writes no structure), saved, and read back; and
///     hostile files from the independent <see cref="TaggedTestFile"/>.
/// </remarks>
public partial class PdfKitCoreTests
{
    /// <summary>
    ///     Proves that the structure tree of a built tagged document is read after saving and reopening: mark
    ///     information, elements in order with roles, properties, and attributes, and lookups by identifier.
    /// </summary>
    [Fact]
    public void PdfKitCore_StructureTree_BuiltTaggedDocument_SavedAndReopened()
    {
        // Arrange: a built two-page report with a role-mapped heading, a figure with a description, and a table cell
        using var built = PdfDocument.Create();
        var first = built.AddPage(PdfPageSize.A4);
        var second = built.AddPage(PdfPageSize.A4);
        first.BeginContent()
            .BeginMarkedContent(new PdfName("Title"), 0)
            .BeginText().SetFont(PdfStandardFont.HelveticaBold, 18).MoveText(72, 760).ShowText("Report").EndText()
            .EndMarkedContent()
            .Finish();
        second.BeginContent()
            .BeginMarkedContent(new PdfName("TD"), 0)
            .BeginText().SetFont(PdfStandardFont.Helvetica, 12).MoveText(72, 700).ShowText("42").EndText()
            .EndMarkedContent()
            .Finish();
        var structure = new TestStructureBuilder(built);
        structure.Root["RoleMap"] = new PdfDictionary { ["Title"] = new PdfName("H1") };
        var root = structure.Element(null, "Document", first, new PdfDictionary { ["Lang"] = PdfString.FromText("en") });
        var title = structure.Element(root, "Title", entries: new PdfDictionary { ["ID"] = PdfString.FromText("t") });
        structure.Mcid(title, 0);
        structure.Element(root, "Figure", entries: new PdfDictionary { ["Alt"] = PdfString.FromText("Logo") });
        var table = structure.Element(root, "Table", second);
        var row = structure.Element(table, "TR");
        structure.Mcid(structure.Element(row, "TD", entries: new PdfDictionary { ["A"] = new PdfDictionary { ["O"] = new PdfName("Table"), ["ColSpan"] = new PdfInteger(2) } }), 0);
        structure.Root["IDTree"] = new PdfDictionary { ["Names"] = new PdfArray([PdfString.FromText("t"), title]) };
        structure.Finish();
        using var document = PdfDocument.Open(built.ToArray());

        // Act: read the tree
        var tree = PdfStructureTree.Read(document);
        var elements = tree.EnumerateElements().ToList();

        // Assert: tagged, every element in tree order with its standard type and properties
        Assert.True(tree.IsTagged);
        Assert.True(tree.IsUsable);
        Assert.Equal(["Document", "H1", "Figure", "Table", "TR", "TD"], elements.Select(element => element.StandardType?.Value));
        Assert.Equal(1, elements[1].HeadingLevel);
        Assert.Equal("Logo", elements[2].AlternateDescription);
        Assert.Equal(("en", 1), (elements[5].EffectiveLanguage, elements[5].Page?.Index));
        Assert.Equal(2, elements[5].ColSpan);
        Assert.Same(elements[1], tree.FindById("t"));
        Assert.Equal(2, tree.ContentReferenceCount);
        Assert.Empty(tree.Issues);
    }

    /// <summary>
    ///     Proves the usability verdict on built documents: an untagged document and one whose tags are flagged as
    ///     suspect are not usable, a tagged one is.
    /// </summary>
    [Fact]
    public void PdfKitCore_StructureUsability_UntaggedSuspectAndTagged()
    {
        // Arrange: the same one-paragraph page without structure, with suspect structure, and with good structure
        static byte[] Build(bool tagged, bool suspects)
        {
            using var built = PdfDocument.Create();
            var page = built.AddPage(PdfPageSize.A4);
            page.BeginContent()
                .BeginMarkedContent(new PdfName("P"), 0)
                .BeginText().SetFont(PdfStandardFont.Helvetica, 12).MoveText(72, 700).ShowText("Text").EndText()
                .EndMarkedContent()
                .Finish();
            if (tagged)
            {
                var structure = new TestStructureBuilder(built);
                structure.Mcid(structure.Element(null, "P", page), 0);
                structure.Finish(suspects: suspects);
            }

            return built.ToArray();
        }

        using var untagged = PdfDocument.Open(Build(tagged: false, suspects: false));
        using var suspect = PdfDocument.Open(Build(tagged: true, suspects: true));
        using var tagged = PdfDocument.Open(Build(tagged: true, suspects: false));

        // Act: read the three trees
        var untaggedTree = PdfStructureTree.Read(untagged);
        var suspectTree = PdfStructureTree.Read(suspect);
        var taggedTree = PdfStructureTree.Read(tagged);

        // Assert: only the good tree is usable; the suspect one still claims to be tagged
        Assert.Equal((false, false), (untaggedTree.IsTagged, untaggedTree.IsUsable));
        Assert.Equal((true, true, false), (suspectTree.IsTagged, suspectTree.MarkInfo.Suspects, suspectTree.IsUsable));
        Assert.Equal((true, true), (taggedTree.IsTagged, taggedTree.IsUsable));
    }

    /// <summary>
    ///     Proves that a hostile tree (cycles, sharing, 10,000-level nesting, and a role-map cycle) is read within the
    ///     documented limits, reported, and judged unusable.
    /// </summary>
    [Fact]
    public void PdfKitCore_StructureLimits_HostileTree_Bounded()
    {
        // Arrange: a Sect listing itself, a Div sharing it, a role-map cycle, and a 10,000-deep chain
        const int Levels = 10_000;
        using var document = TaggedTestFile.Open(
            "/MarkInfo << /Marked true >> /StructTreeRoot << /RoleMap << /X /Y /Y /X >> /K [101 0 R 102 0 R << /S /X >> 1000 0 R] >>",
            1,
            builder =>
            {
                builder
                    .Object(101, "<< /S /Sect /K [101 0 R] >>")
                    .Object(102, "<< /S /Div /K [101 0 R] >>");
                for (var level = 0; level < Levels; level++)
                {
                    builder.Object(1000 + level, level + 1 < Levels ? $"<< /S /Div /K {1001 + level} 0 R >>" : "<< /S /P >>");
                }
            });

        // Act: read the tree
        var tree = PdfStructureTree.Read(document);

        // Assert: cut at the default depth, every defect reported, unusable
        Assert.Equal(3 + PdfStructureReadOptions.Default.MaxDepth, tree.ElementCount);
        Assert.True(tree.IsTruncated);
        Assert.False(tree.IsUsable);
        Assert.Contains(tree.Issues, issue => issue.Kind == PdfStructureIssueKind.CyclicElement);
        Assert.Contains(tree.Issues, issue => issue.Kind == PdfStructureIssueKind.SharedElement);
        Assert.Contains(tree.Issues, issue => issue.Kind == PdfStructureIssueKind.RoleMapCycle);
        Assert.Contains(tree.Issues, issue => issue.Kind == PdfStructureIssueKind.DepthExceeded);
    }
}
