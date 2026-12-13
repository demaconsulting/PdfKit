using DemaConsulting.PdfKit.Core.Tests.TestSupport;
using DemaConsulting.PdfKit.Objects;

namespace DemaConsulting.PdfKit.Core.Tests.Document;

/// <summary>
///     Unit tests for the name tree writing members of the TreeWriter unit: <c>NameTreeEditor</c> and
///     <c>TreeNodePool</c>.
/// </summary>
/// <remarks>
///     The editor edits the catalog of a real document, its documented dependency, and the results are read back with
///     the independent <see cref="NameTreeReader"/>.
/// </remarks>
public class NameTreeEditorTests
{
    /// <summary>
    ///     Creates an editor for a name tree of a document, with its own node pool.
    /// </summary>
    /// <param name="document">The document.</param>
    /// <param name="key">The key of the tree in the names dictionary.</param>
    /// <returns>The editor.</returns>
    private static NameTreeEditor CreateEditor(PdfDocument document, string key) =>
        new(document, new PdfName(key), new TreeNodePool(document.AddObject, (id, value) => document.SetObject(id, value)));

    /// <summary>
    ///     Reads the pairs of a name tree of the document's names dictionary as text keys and integer values.
    /// </summary>
    /// <param name="document">The document.</param>
    /// <param name="key">The key of the tree.</param>
    /// <returns>The pairs in tree order.</returns>
    private static List<(string Key, long Value)> ReadPairs(PdfDocument document, string key)
    {
        var names = Assert.IsType<PdfDictionary>(document.Resolve(document.Catalog["Names"]));
        return NameTreeReader.ReadAll(names[key], document, out _)
            .Select(pair => (((PdfString)pair.Key).ToText(), ((PdfInteger)pair.Value).Value))
            .ToList();
    }

    /// <summary>
    ///     Writes one entry for a key.
    /// </summary>
    /// <param name="key">The key text.</param>
    /// <param name="value">The value.</param>
    /// <returns>The entry.</returns>
    private static KeyValuePair<byte[], PdfObject> Entry(string key, long value) =>
        KeyValuePair.Create(PdfString.FromText(key).Bytes.ToArray(), (PdfObject)new PdfInteger(value));

    /// <summary>
    ///     Proves that the editor creates the names dictionary when the catalog has none and writes the entries in
    ///     ascending key order.
    /// </summary>
    [Fact]
    public void NameTreeEditor_Write_NoNamesDictionary_CreatesTreeInKeyOrder()
    {
        // Arrange: a document without names
        using var document = AnnotationTestFile.CreateDocument(1);
        var editor = CreateEditor(document, "Dests");

        // Act: write entries out of order
        editor.Write([Entry("b", 2), Entry("c", 3), Entry("a", 1)]);

        // Assert: the tree is in key order
        Assert.Equal([("a", 1L), ("b", 2L), ("c", 3L)], ReadPairs(document, "Dests"));
    }

    /// <summary>
    ///     Proves that the editor keeps the entries of an existing tree, replaces the entries with the same key, keeps
    ///     the other trees of the names dictionary, and refuses a missing argument.
    /// </summary>
    [Fact]
    public void NameTreeEditor_Write_ExistingTree_MergesReplacesAndKeepsOtherTrees()
    {
        // Arrange: an existing tree with two entries and another tree in the names dictionary
        using var document = AnnotationTestFile.CreateDocument(1);
        document.Catalog["Names"] = new PdfDictionary
        {
            ["Dests"] = new PdfDictionary { ["Names"] = new PdfArray([PdfString.FromText("a"), new PdfInteger(1), PdfString.FromText("c"), new PdfInteger(3)]) },
            ["EmbeddedFiles"] = new PdfDictionary(),
        };
        var editor = CreateEditor(document, "Dests");

        // Act: add b and replace c
        editor.Write([Entry("b", 2), Entry("c", 30)]);

        // Assert: merged, replaced, and the other tree kept
        Assert.Equal([("a", 1L), ("b", 2L), ("c", 30L)], ReadPairs(document, "Dests"));
        Assert.True(((PdfDictionary)document.Catalog["Names"]).ContainsKey("EmbeddedFiles"));
        Assert.Throws<ArgumentNullException>(() => editor.Write(null!));
    }

    /// <summary>
    ///     Proves that a later write reuses the objects of the earlier one, so that no node object is added, and that a
    ///     smaller tree empties the nodes it no longer needs.
    /// </summary>
    [Fact]
    public void NameTreeEditor_Write_WrittenAgain_ReusesAndRetiresNodeObjects()
    {
        // Arrange: a first write of 100 entries (four leaves and a root)
        using var document = AnnotationTestFile.CreateDocument(1);
        var pool = new TreeNodePool(document.AddObject, (id, value) => document.SetObject(id, value));
        var editor = new NameTreeEditor(document, new PdfName("Dests"), pool);
        editor.Write(Enumerable.Range(0, 100).Select(index => Entry($"k{index:D3}", index)));
        var nodes = pool.Count;
        var next = document.AddObject(PdfNull.Instance).Id.Number;

        // Act: write one more entry, and then replace the names dictionary with a tiny tree
        editor.Write([Entry("k999", 999)]);
        var afterGrowth = document.AddObject(PdfNull.Instance).Id.Number;
        document.Catalog["Names"] = new PdfDictionary();
        editor.Write([Entry("only", 1)]);

        // Assert: the same node objects were used, and the unused ones are null objects now
        Assert.Equal(5, nodes);
        Assert.Equal(next + 1, afterGrowth);
        Assert.Equal(5, pool.Count);
        Assert.Equal([("only", 1L)], ReadPairs(document, "Dests"));

        // The first pooled object now holds the single root node and the other four are null objects
        Assert.IsType<PdfDictionary>(document.GetObject(pool.Ids[0]));
        Assert.All(pool.Ids.Skip(1), id => Assert.IsType<PdfNull>(document.GetObject(id)));
    }
}
