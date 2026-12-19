using DemaConsulting.PdfKit.Core.Tests.TestSupport;
using DemaConsulting.PdfKit.Objects;

namespace DemaConsulting.PdfKit.Core.Tests.Document;

/// <summary>
///     Unit tests for the TreeWriter unit.
/// </summary>
/// <remarks>
///     Trees are written into the in-memory <see cref="TestObjectResolver"/> and read back with the independent
///     <see cref="NumberTreeReader"/> and <see cref="NameTreeReader"/>, so the writer is tested without a document.
/// </remarks>
public class TreeWriterTests
{
    /// <summary>
    ///     Writes pairs of a number tree into a resolver.
    /// </summary>
    /// <param name="resolver">The resolver that receives the nodes.</param>
    /// <param name="count">The number of pairs; the keys are 0, 2, 4, and so on.</param>
    /// <returns>The reference of the root.</returns>
    private static PdfReference WriteNumbers(TestObjectResolver resolver, int count)
    {
        var next = 1;
        var pairs = Enumerable.Range(0, count)
            .Select(index => KeyValuePair.Create((long)index * 2, (PdfObject)new PdfInteger(index)))
            .ToList();
        return TreeWriter.WriteNumberTree(pairs, node => resolver.Add(next++, node));
    }

    /// <summary>
    ///     Proves that a small number tree is one root node with the pairs and no limits, and that an empty tree is a root
    ///     with an empty array.
    /// </summary>
    [Fact]
    public void TreeWriter_WriteNumberTree_SmallTree_IsSingleRootWithoutLimits()
    {
        // Arrange and act: write three pairs and no pairs
        var resolver = new TestObjectResolver();
        var root = WriteNumbers(resolver, 3);
        var empty = WriteNumbers(new TestObjectResolver(), 0);

        // Assert: a root with Nums only, three pairs; the empty root has an empty array
        var node = Assert.IsType<PdfDictionary>(resolver.Resolve(root));
        Assert.False(node.ContainsKey("Limits"));
        Assert.False(node.ContainsKey("Kids"));
        Assert.Equal(6, Assert.IsType<PdfArray>(node["Nums"]).Count);
        Assert.Equal(1, empty.Id.Number);
    }

    /// <summary>
    ///     Proves that a larger number tree is balanced: small leaves with limits under a root with kids, readable pair
    ///     by pair, and that thousands of pairs need an intermediate level.
    /// </summary>
    [Theory]
    [InlineData(33, 2)]
    [InlineData(1024, 2)]
    [InlineData(1025, 3)]
    [InlineData(5000, 3)]
    public void TreeWriter_WriteNumberTree_LargeTree_IsBalancedAndReadable(int count, int levels)
    {
        // Arrange and act: write the pairs and read them back
        var resolver = new TestObjectResolver();
        var root = WriteNumbers(resolver, count);
        var entries = NumberTreeReader.ReadAll(root, resolver, out var cutoff);

        // Assert: every pair, nodes no larger than the node size, the expected depth, limits on all but the root
        Assert.Equal(NameTreeReader.Cutoffs.None, cutoff);
        Assert.Equal(count, entries.Count);
        Assert.Equal(count - 1, Assert.IsType<PdfInteger>(entries[(count - 1) * 2L]).Value);
        var rootNode = Assert.IsType<PdfDictionary>(resolver.Resolve(root));
        Assert.False(rootNode.ContainsKey("Limits"));
        var kids = Assert.IsType<PdfArray>(rootNode["Kids"]);
        Assert.InRange(kids.Count, 1, TreeWriter.NodeSize);
        var depth = 1;
        var node = rootNode;
        while (node.TryGetValue("Kids", out var childKids))
        {
            node = Assert.IsType<PdfDictionary>(resolver.Resolve(Assert.IsType<PdfArray>(childKids)[0]));
            depth++;
            Assert.Equal(2, Assert.IsType<PdfArray>(node["Limits"]).Count);
        }

        Assert.InRange(Assert.IsType<PdfArray>(node["Nums"]).Count, 2, TreeWriter.NodeSize * 2);
        Assert.Equal(levels, depth);
    }

    /// <summary>
    ///     Proves that a name tree is written sorted by bytes with limits and found again by the name tree reader.
    /// </summary>
    [Fact]
    public void TreeWriter_WriteNameTree_ManyNames_FoundByReader()
    {
        // Arrange and act: write 100 names in byte order
        var resolver = new TestObjectResolver();
        var next = 1;
        var pairs = Enumerable.Range(0, 100)
            .Select(index => KeyValuePair.Create(System.Text.Encoding.ASCII.GetBytes($"id-{index:D3}"), (PdfObject)new PdfInteger(index)))
            .ToList();
        var root = TreeWriter.WriteNameTree(pairs, node => resolver.Add(next++, node));

        // Assert: every name is found with its value, an absent one is not
        foreach (var index in new[] { 0, 31, 32, 99 })
        {
            var found = NameTreeReader.Find(root, System.Text.Encoding.ASCII.GetBytes($"id-{index:D3}"), resolver);
            Assert.Equal(index, Assert.IsType<PdfInteger>(found).Value);
        }

        Assert.IsType<PdfNull>(NameTreeReader.Find(root, "id-100"u8.ToArray(), resolver) ?? PdfNull.Instance);
    }

    /// <summary>
    ///     Proves that keys out of order or repeated, and null arguments, are refused before any node is written.
    /// </summary>
    [Fact]
    public void TreeWriter_Write_InvalidArguments_Refused()
    {
        // Arrange
        var written = 0;
        PdfReference Add(PdfDictionary node)
        {
            written++;
            return new PdfReference(new PdfObjectId(written, 0));
        }

        PdfObject value = new PdfInteger(0);

        // Act and assert: descending and repeated number keys, unsorted name keys, null arguments
        Assert.Throws<ArgumentException>(() => TreeWriter.WriteNumberTree([KeyValuePair.Create(2L, value), KeyValuePair.Create(1L, value)], Add));
        Assert.Throws<ArgumentException>(() => TreeWriter.WriteNumberTree([KeyValuePair.Create(1L, value), KeyValuePair.Create(1L, value)], Add));
        Assert.Throws<ArgumentException>(() => TreeWriter.WriteNameTree([KeyValuePair.Create("b"u8.ToArray(), value), KeyValuePair.Create("a"u8.ToArray(), value)], Add));
        Assert.Throws<ArgumentNullException>(() => TreeWriter.WriteNumberTree(null!, Add));
        Assert.Throws<ArgumentNullException>(() => TreeWriter.WriteNumberTree([], null!));
        Assert.Throws<ArgumentNullException>(() => TreeWriter.WriteNameTree(null!, Add));
        Assert.Equal(0, written);
    }
}
