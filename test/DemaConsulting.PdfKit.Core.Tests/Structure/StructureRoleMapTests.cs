using DemaConsulting.PdfKit.Core.Tests.TestSupport;
using DemaConsulting.PdfKit.Objects;
using DemaConsulting.PdfKit.Structure;

namespace DemaConsulting.PdfKit.Core.Tests.Structure;

/// <summary>
///     Unit tests for the StructureRoleMap unit.
/// </summary>
/// <remarks>
///     Role maps are built from object-model dictionaries over the in-memory <see cref="TestObjectResolver"/>, and
///     namespaces are created directly, so the resolution is tested without a document.
/// </remarks>
public class StructureRoleMapTests
{
    /// <summary>
    ///     Proves the standard type sets: the PDF 1.7 types, the PDF 2.0 additions only in the PDF 2.0 set, and
    ///     numbered headings beyond H6 only in PDF 2.0.
    /// </summary>
    [Fact]
    public void StructureRoleMap_IsStandardType_Pdf17AndPdf2Sets()
    {
        // Arrange: types of each kind
        var p = new PdfName("P");
        var h6 = new PdfName("H6");
        var h7 = new PdfName("H7");
        var aside = new PdfName("Aside");
        var custom = new PdfName("Heading1");
        var h0 = new PdfName("H0");

        // Act / Assert: PDF 1.7 set
        Assert.True(StructureRoleMap.IsStandardType(p, pdf2: false));
        Assert.True(StructureRoleMap.IsStandardType(h6, pdf2: false));
        Assert.False(StructureRoleMap.IsStandardType(h7, pdf2: false));
        Assert.False(StructureRoleMap.IsStandardType(aside, pdf2: false));

        // Act / Assert: PDF 2.0 set
        Assert.True(StructureRoleMap.IsStandardType(p, pdf2: true));
        Assert.True(StructureRoleMap.IsStandardType(h7, pdf2: true));
        Assert.True(StructureRoleMap.IsStandardType(aside, pdf2: true));
        Assert.False(StructureRoleMap.IsStandardType(custom, pdf2: true));
        Assert.False(StructureRoleMap.IsStandardType(h0, pdf2: true));

        // Act / Assert: heading levels
        Assert.Equal(7, StructureRoleMap.GetHeadingLevel(h7));
        Assert.Null(StructureRoleMap.GetHeadingLevel(new PdfName("H")));
        Assert.Null(StructureRoleMap.GetHeadingLevel(h0));

        // Act / Assert: PDF 2.0 allows any level, so every level up to Int32.MaxValue is a heading and larger ones are not
        Assert.Equal(int.MaxValue, StructureRoleMap.GetHeadingLevel(new PdfName("H2147483647")));
        Assert.Equal(1000000000, StructureRoleMap.GetHeadingLevel(new PdfName("H1000000000")));
        Assert.True(StructureRoleMap.IsStandardType(new PdfName("H2147483647"), pdf2: true));
        Assert.Null(StructureRoleMap.GetHeadingLevel(new PdfName("H2147483648")));
        Assert.Null(StructureRoleMap.GetHeadingLevel(new PdfName("H99999999999")));
        Assert.Null(StructureRoleMap.GetHeadingLevel(new PdfName("H01")));
        Assert.False(StructureRoleMap.IsStandardType(new PdfName("H2147483648"), pdf2: true));
    }

    /// <summary>
    ///     Proves that a producer type maps through a chain of the role map (including an indirect value) to a standard
    ///     type, that a standard type resolves to itself even when the role map remaps it, and that an unmapped type
    ///     has none.
    /// </summary>
    [Fact]
    public void StructureRoleMap_Resolve_CustomChain_ReturnsStandardType()
    {
        // Arrange: Title -> Heading1 -> H1 (the last mapping indirect), and P remapped to Span
        var resolver = new TestObjectResolver();
        var h1 = resolver.Add(2, new PdfName("H1"));
        var roleMap = new PdfDictionary { ["Title"] = new PdfName("Heading1"), ["Heading1"] = h1, ["P"] = new PdfName("Span") };
        var map = new StructureRoleMap(roleMap, _ => null, resolver);

        // Act: resolve each
        var title = map.Resolve(new PdfName("Title"), null, out var titleCycle);
        var p = map.Resolve(new PdfName("P"), null, out _);
        var unmapped = map.Resolve(new PdfName("Unknown"), null, out var unmappedCycle);

        // Assert: H1 through the chain; P itself; nothing for the unmapped type, which is not a cycle
        Assert.Equal("H1", title?.Value);
        Assert.False(titleCycle);
        Assert.Equal("P", p?.Value);
        Assert.Null(unmapped);
        Assert.False(unmappedCycle);
    }

    /// <summary>
    ///     Proves that a type of a non-standard PDF 2.0 namespace maps through that namespace's role map, both to a
    ///     PDF 1.7 type by name and to a type of another namespace by array, and that standard namespaces need no map.
    /// </summary>
    [Fact]
    public void StructureRoleMap_Resolve_Pdf2Namespace_FollowsRoleMapNS()
    {
        // Arrange: a PDF 2.0 namespace, and a custom namespace mapping Chapter to [Sect pdf2] and Para to P
        var resolver = new TestObjectResolver();
        var pdf2Dictionary = new PdfDictionary { ["NS"] = PdfString.FromText("http://iso.org/pdf2/ssn") };
        var pdf2 = new PdfStructureNamespace(pdf2Dictionary, "http://iso.org/pdf2/ssn", null);
        var customMap = new PdfDictionary
        {
            ["Chapter"] = new PdfArray([new PdfName("Aside"), pdf2Dictionary]),
            ["Para"] = new PdfName("P"),
        };
        var custom = new PdfStructureNamespace(new PdfDictionary(), "urn:custom", customMap);
        var map = new StructureRoleMap(null, value => ReferenceEquals(value, pdf2Dictionary) ? pdf2 : null, resolver);

        // Act: resolve the custom types and a PDF 2.0 type
        var chapter = map.Resolve(new PdfName("Chapter"), custom, out _);
        var para = map.Resolve(new PdfName("Para"), custom, out _);
        var title = map.Resolve(new PdfName("Title"), pdf2, out _);
        var titleWithoutNamespace = map.Resolve(new PdfName("Title"), null, out _);

        // Assert: Aside in PDF 2.0, P in PDF 1.7, Title standard only in the PDF 2.0 namespace
        Assert.Equal("Aside", chapter?.Value);
        Assert.Equal("P", para?.Value);
        Assert.Equal("Title", title?.Value);
        Assert.Null(titleWithoutNamespace);
        Assert.True(pdf2.IsStandard);
        Assert.False(custom.IsStandard);
    }

    /// <summary>
    ///     Proves that a role map cycle gives no standard type and reports the cycle, every time it is asked.
    /// </summary>
    [Fact]
    public void StructureRoleMap_Resolve_Cycle_ReturnsNullAndReportsCycle()
    {
        // Arrange: A -> B -> A
        var resolver = new TestObjectResolver();
        var roleMap = new PdfDictionary { ["A"] = new PdfName("B"), ["B"] = new PdfName("A") };
        var map = new StructureRoleMap(roleMap, _ => null, resolver);

        // Act: resolve twice (the second from the memo)
        var first = map.Resolve(new PdfName("A"), null, out var firstCycle);
        var second = map.Resolve(new PdfName("A"), null, out var secondCycle);

        // Assert: no type, a cycle both times
        Assert.Null(first);
        Assert.True(firstCycle);
        Assert.Null(second);
        Assert.True(secondCycle);
    }

    /// <summary>
    ///     Proves that a chain of more than 32 mappings is cut, while a chain of exactly 32 resolves.
    /// </summary>
    /// <param name="length">The number of mappings before the standard type.</param>
    /// <param name="resolves">Whether the chain is expected to resolve.</param>
    [Theory]
    [InlineData(32, true)]
    [InlineData(33, false)]
    public void StructureRoleMap_Resolve_ChainLongerThanLimit_ReturnsNull(int length, bool resolves)
    {
        // Arrange: T0 -> T1 -> ... -> T(length-1) -> P
        var resolver = new TestObjectResolver();
        var roleMap = new PdfDictionary();
        for (var index = 0; index < length; index++)
        {
            roleMap[$"T{index}"] = new PdfName(index == length - 1 ? "P" : $"T{index + 1}");
        }

        var map = new StructureRoleMap(roleMap, _ => null, resolver);

        // Act: resolve the start of the chain
        var standard = map.Resolve(new PdfName("T0"), null, out var cycle);

        // Assert: P within the limit; nothing and a cycle beyond it
        Assert.Equal(resolves ? "P" : null, standard?.Value);
        Assert.Equal(!resolves, cycle);
    }
}
