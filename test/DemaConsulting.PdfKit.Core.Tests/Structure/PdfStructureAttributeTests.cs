using DemaConsulting.PdfKit.Core.Tests.TestSupport;
using DemaConsulting.PdfKit.Objects;

namespace DemaConsulting.PdfKit.Core.Tests.Structure;

/// <summary>
///     Unit tests for the PdfStructureAttribute unit (attribute objects, classes, and the standard attributes of
///     elements).
/// </summary>
/// <remarks>
///     Attributes are created by reading hand-written tagged documents (<see cref="TaggedTestFile"/>) with
///     <see cref="PdfStructureTree"/>, their only producer.
/// </remarks>
public class PdfStructureAttributeTests
{
    /// <summary>
    ///     Proves that own attribute objects are read from a dictionary, a stream, and an array with revision numbers,
    ///     with their owners.
    /// </summary>
    [Fact]
    public void PdfStructureAttribute_Read_DictionaryStreamAndArrayWithRevisions()
    {
        // Arrange: one element with a dictionary /A, one with a stream /A, one with [dict 3 dict] (an NSO with /NS)
        using var document = TaggedTestFile.Open(
            "/StructTreeRoot << /K [101 0 R 102 0 R 103 0 R] >>",
            1,
            builder => builder
                .Object(101, "<< /S /P /A << /O /Layout /SpaceBefore 6 >> >>")
                .Object(102, "<< /S /P /A 110 0 R >>")
                .Object(103, "<< /S /P /A [<< /O /List /ListNumbering /Decimal >> 3 << /O /NSO /NS 111 0 R /Role (x) >>] >>")
                .Stream(110, "/O /Table /RowSpan 2", [])
                .Object(111, "<< /Type /Namespace /NS (urn:x) >>"));

        // Act: read the attributes
        var elements = PdfStructureTree.Read(document, null, cancellationToken: TestContext.Current.CancellationToken).Children;

        // Assert: owners, values, revisions, and the namespace
        var layout = Assert.Single(elements[0].Attributes);
        Assert.Equal(("Layout", 6L, 0), (layout.Owner?.Value, Assert.IsType<PdfInteger>(layout.Get(new PdfName("SpaceBefore"))).Value, layout.Revision));
        var stream = Assert.Single(elements[1].Attributes);
        Assert.Equal("Table", stream.Owner?.Value);
        Assert.Equal(2, elements[1].RowSpan);
        Assert.Equal(2, elements[2].Attributes.Count);
        Assert.Equal(("List", 3), (elements[2].Attributes[0].Owner?.Value, elements[2].Attributes[0].Revision));
        Assert.Equal(("NSO", "urn:x"), (elements[2].Attributes[1].Owner?.Value, elements[2].Attributes[1].Namespace?.Uri));
        Assert.Null(elements[2].Attributes[0].ClassName);
        Assert.Null(layout.Get(new PdfName("Missing")));
    }

    /// <summary>
    ///     Proves that classes are expanded through the class map after the own attributes, from a dictionary or an
    ///     array, that revision numbers in <c>/C</c> are dropped from the class names, and that a class shared by two
    ///     elements is one list.
    /// </summary>
    [Fact]
    public void PdfStructureAttribute_Read_ClassMap_ExpandedAfterOwn()
    {
        // Arrange: classes Cell (one dictionary) and Wide (two), an element with own attributes and /C [/Cell 1 /Wide
        // /Unknown], and a second element with /C /Cell
        using var document = TaggedTestFile.Open(
            "/StructTreeRoot << /ClassMap << /Cell << /O /Table /Scope /Column >> /Wide [<< /O /Layout /Width 200 >> << /O /Table /ColSpan 2 >>] >> " +
            "/K [<< /S /TD /A << /O /Table /RowSpan 3 >> /C [/Cell 1 /Wide /Unknown] >> << /S /TH /C /Cell >>] >>",
            1);

        // Act: read the tree and the class
        var tree = PdfStructureTree.Read(document, null, cancellationToken: TestContext.Current.CancellationToken);
        var (cell, header) = (tree.Children[0], tree.Children[1]);

        // Assert: own first, then Cell, then Wide's two; class names without the revision
        Assert.Equal(["Cell", "Wide", "Unknown"], cell.Classes.Select(name => name.Value));
        Assert.Equal([null, "Cell", "Wide", "Wide"], cell.Attributes.Select(attribute => attribute.ClassName?.Value));
        Assert.Equal(["Table", "Table", "Layout", "Table"], cell.Attributes.Select(attribute => attribute.Owner?.Value));
        Assert.Equal((3, 2), (cell.RowSpan, cell.ColSpan));
        Assert.Equal("Column", header.TableScope?.Value);
        Assert.Same(cell.Attributes[1], header.Attributes[0]);
        Assert.Same(tree.GetClassAttributes(new PdfName("Cell"))[0], header.Attributes[0]);
        Assert.Equal(2, tree.GetClassAttributes(new PdfName("Wide")).Count);
        Assert.Empty(tree.GetClassAttributes(new PdfName("Unknown")));
        Assert.Equal(0, header.Attributes[0].Revision);
    }

    /// <summary>
    ///     Proves that an element's own attribute takes precedence over a class attribute of the same owner and key,
    ///     that classes are searched in order, and that another owner's attribute is not found.
    /// </summary>
    [Fact]
    public void PdfStructureAttribute_GetAttribute_OwnTakesPrecedenceOverClass()
    {
        // Arrange: own Table RowSpan 4, class A with Table RowSpan 2 and ColSpan 5, class B with Table ColSpan 9
        using var document = TaggedTestFile.Open(
            "/StructTreeRoot << /ClassMap << /A << /O /Table /RowSpan 2 /ColSpan 5 >> /B << /O /Table /ColSpan 9 >> >> " +
            "/K << /S /TD /A << /O /Table /RowSpan 4 >> /C [/A /B] >> >>",
            1);

        // Act: look up the attributes
        var cell = Assert.Single(PdfStructureTree.Read(document, null, cancellationToken: TestContext.Current.CancellationToken).Children);
        var rowSpan = cell.GetAttribute(new PdfName("Table"), new PdfName("RowSpan"));
        var colSpan = cell.GetAttribute(new PdfName("Table"), new PdfName("ColSpan"));
        var otherOwner = cell.GetAttribute(new PdfName("Layout"), new PdfName("RowSpan"));

        // Assert: own RowSpan, class A's ColSpan, nothing for the other owner
        Assert.Equal(4L, Assert.IsType<PdfInteger>(rowSpan).Value);
        Assert.Equal(5L, Assert.IsType<PdfInteger>(colSpan).Value);
        Assert.Null(otherOwner);
        Assert.Equal((4, 5), (cell.RowSpan, cell.ColSpan));
        Assert.Throws<ArgumentNullException>(() => cell.GetAttribute(null!, new PdfName("X")));
        Assert.Throws<ArgumentNullException>(() => cell.GetAttribute(new PdfName("Table"), null!));
    }

    /// <summary>
    ///     Proves the typed table attributes: spans, header identifiers, scope, and summary, and their defaults.
    /// </summary>
    [Fact]
    public void PdfStructureAttribute_Table_RowSpanColSpanHeadersScopeSummary()
    {
        // Arrange: a Table with a summary, a TH with scope Both, a TD spanning 2 by 3 with two headers, and a bare TD
        using var document = TaggedTestFile.Open(
            "/StructTreeRoot << /K [<< /S /Table /A << /O /Table /Summary (Sales) >> >> << /S /TH /ID (h1) /A << /O /Table /Scope /Both >> >> " +
            "<< /S /TD /A << /O /Table /RowSpan 2 /ColSpan 3 /Headers [(h1) (h2)] >> >> << /S /TD >>] >>",
            1);

        // Act: read the elements
        var elements = PdfStructureTree.Read(document, null, cancellationToken: TestContext.Current.CancellationToken).Children;

        // Assert: the values and the defaults
        Assert.Equal("Sales", elements[0].TableSummary);
        Assert.Equal("Both", elements[1].TableScope?.Value);
        Assert.Equal((2, 3), (elements[2].RowSpan, elements[2].ColSpan));
        Assert.Equal(["h1", "h2"], elements[2].TableHeaders.Select(id => id.ToText()));
        Assert.Equal((1, 1), (elements[3].RowSpan, elements[3].ColSpan));
        Assert.Empty(elements[3].TableHeaders);
        Assert.Null(elements[3].TableScope);
        Assert.Null(elements[3].TableSummary);
    }

    /// <summary>
    ///     Proves the typed list and layout attributes: numbering, placement, and bounding box, and their defaults.
    /// </summary>
    [Fact]
    public void PdfStructureAttribute_ListAndLayout_NumberingPlacementBBox()
    {
        // Arrange: an L numbered by decimals, a block Figure with a bounding box, and a bare P
        using var document = TaggedTestFile.Open(
            "/StructTreeRoot << /K [<< /S /L /A << /O /List /ListNumbering /Decimal >> >> " +
            "<< /S /Figure /A << /O /Layout /Placement /Block /BBox [72 500 272 650] >> >> << /S /P >>] >>",
            1);

        // Act: read the elements
        var elements = PdfStructureTree.Read(document, null, cancellationToken: TestContext.Current.CancellationToken).Children;

        // Assert: the values and the defaults
        Assert.Equal("Decimal", elements[0].ListNumbering.Value);
        Assert.Equal("Block", elements[1].Placement.Value);
        Assert.Equal(new PdfRectangle(72, 500, 272, 650), elements[1].BoundingBox);
        Assert.Equal(("None", "Inline"), (elements[2].ListNumbering.Value, elements[2].Placement.Value));
        Assert.Null(elements[2].BoundingBox);
    }

    /// <summary>
    ///     Proves that malformed attribute entries and standard values are skipped or defaulted, with one issue per
    ///     element for the standard values.
    /// </summary>
    [Fact]
    public void PdfStructureAttribute_Read_DamagedEntries_DefaultsAndIssue()
    {
        // Arrange: /A [(junk) << good >>] and every standard attribute malformed, and a /C entry that is a string
        using var document = TaggedTestFile.Open(
            "/StructTreeRoot << /K << /S /TD /C [(bad)] /A [(junk) << /O /Table /RowSpan 0 /ColSpan (two) /Headers [(h1) 5] /Scope /Diagonal /Summary 7 >> " +
            "<< /O /List /ListNumbering 3 >> << /O /Layout /Placement (Block) /BBox [1 2] >>] >> >>",
            1);

        // Act: read the element
        var tree = PdfStructureTree.Read(document, null, cancellationToken: TestContext.Current.CancellationToken);
        var cell = Assert.Single(tree.Children);

        // Assert: the good attribute objects kept, defaults used, the one valid header kept
        Assert.Equal(3, cell.Attributes.Count);
        Assert.Equal((1, 1), (cell.RowSpan, cell.ColSpan));
        Assert.Equal(["h1"], cell.TableHeaders.Select(id => id.ToText()));
        Assert.Null(cell.TableScope);
        Assert.Null(cell.TableSummary);
        Assert.Equal(("None", "Inline"), (cell.ListNumbering.Value, cell.Placement.Value));
        Assert.Null(cell.BoundingBox);

        // Assert: the junk entry, the bad class entry, and one issue naming every malformed standard attribute
        var issues = tree.Issues.Where(issue => issue.Kind == PdfStructureIssueKind.InvalidAttribute).ToList();
        Assert.Equal(3, issues.Count);
        Assert.Contains(issues, issue => issue.Message.Contains("RowSpan, ColSpan, Headers, Scope, Summary, ListNumbering, Placement, BBox", StringComparison.Ordinal));
    }

    /// <summary>
    ///     Proves that hostile classes are bounded: many classes sharing one huge array of one attribute object with
    ///     many keys are charged to the node limit and indexed without the keys, and a class named many times by one
    ///     element contributes its attribute objects once; a class first used after the read is still read.
    /// </summary>
    [Fact]
    public void PdfStructureAttribute_Read_HostileSharedClasses_Bounded()
    {
        // Arrange: 1,000 classes naming one array of 10,000 references to one attribute object with 10,000 extra keys,
        // an element naming every class, and a class Late named by no element
        const int Classes = 1_000;
        const int Entries = 10_000;
        var classMap = string.Join(' ', Enumerable.Range(0, Classes).Select(index => $"/C{index} 150 0 R"));
        var names = string.Join(' ', Enumerable.Range(0, Classes).Select(index => $"/C{index}"));
        var keys = string.Join(' ', Enumerable.Range(0, Entries).Select(index => $"/K{index} 0"));
        using var shared = TaggedTestFile.Open(
            $"/StructTreeRoot << /ClassMap << {classMap} /Late << /O /List /ListNumbering /Disc >> >> /K [<< /S /TD /C [{names}] >> << /S /P >>] >>",
            1,
            builder => builder
                .Object(150, $"[{string.Join(' ', Enumerable.Repeat("151 0 R", Entries))}]")
                .Object(151, $"<< /O /Table /RowSpan 2 {keys} >>"));

        // Arrange: one class of 10 attribute objects named 100,000 times by one element
        using var repeated = TaggedTestFile.Open(
            $"/StructTreeRoot << /ClassMap << /Wide [{string.Join(' ', Enumerable.Repeat("<< /O /Layout /Width 1 >>", 10))}] >> " +
            $"/K << /S /P /C [{string.Join(' ', Enumerable.Repeat("/Wide", 100_000))}] >> >>",
            1);

        // Act: read both trees
        var sharedTree = PdfStructureTree.Read(shared, null, cancellationToken: TestContext.Current.CancellationToken);
        var repeatedTree = PdfStructureTree.Read(repeated, null, cancellationToken: TestContext.Current.CancellationToken);

        // Assert: the node limit cut the shared classes short and was reported; the first class still applies
        var cell = sharedTree.Children[0];
        Assert.True(sharedTree.IsTruncated);
        Assert.Contains(sharedTree.Issues, issue => issue.Kind == PdfStructureIssueKind.NodeLimitReached);
        Assert.Single(sharedTree.Children);
        Assert.Equal(2L, Assert.IsType<PdfInteger>(cell.GetAttribute(new PdfName("Table"), new PdfName("RowSpan"))).Value);
        Assert.InRange(cell.Attributes.Count, Entries, PdfStructureReadOptions.Default.MaxNodes);
        Assert.Equal(0L, Assert.IsType<PdfInteger>(cell.GetAttribute(new PdfName("Table"), new PdfName("K9999"))).Value);
        Assert.Equal("Disc", Assert.IsType<PdfName>(Assert.Single(sharedTree.GetClassAttributes(new PdfName("Late"))).Get(new PdfName("ListNumbering"))).Value);

        // Assert: the repeated class's names are kept as written, its attribute objects listed once
        var paragraph = Assert.Single(repeatedTree.Children);
        Assert.False(repeatedTree.IsTruncated);
        Assert.Equal(100_000, paragraph.Classes.Count);
        Assert.Equal(10, paragraph.Attributes.Count);
    }

    /// <summary>
    ///     Proves that the header cell identifiers of <c>/Headers</c> count against the node limit: a long array read
    ///     with a small limit is cut short, the read ends and is reported as truncated, while the default limit reads
    ///     every identifier.
    /// </summary>
    [Fact]
    public void PdfStructureAttribute_Read_LongHeaders_ChargedToNodeLimit()
    {
        // Arrange: a TD whose /Headers names 100 header cells, followed by a P
        var headers = string.Join(' ', Enumerable.Range(0, 100).Select(index => $"(h{index})"));
        using var document = TaggedTestFile.Open(
            $"/StructTreeRoot << /K [<< /S /TD /A << /O /Table /Headers [{headers}] >> >> << /S /P >>] >>",
            1);

        // Act: read with a limit of 10 nodes (the TD and its attribute object cost 2, leaving 8 identifiers), and with
        // the default limit
        var limited = PdfStructureTree.Read(document, new PdfStructureReadOptions { MaxNodes = 10 }, TestContext.Current.CancellationToken);
        var complete = PdfStructureTree.Read(document, null, cancellationToken: TestContext.Current.CancellationToken);

        // Assert: the limit cut the identifiers short, ended the read before the P, and was reported once
        Assert.True(limited.IsTruncated);
        Assert.Single(limited.Issues, issue => issue.Kind == PdfStructureIssueKind.NodeLimitReached);
        var cell = Assert.Single(limited.Children);
        Assert.Equal(Enumerable.Range(0, 8).Select(index => $"h{index}"), cell.TableHeaders.Select(id => id.ToText()));

        // Assert: the default limit reads every identifier and both elements
        Assert.False(complete.IsTruncated);
        Assert.Equal(2, complete.Children.Count);
        Assert.Equal(100, complete.Children[0].TableHeaders.Count);
    }
}
