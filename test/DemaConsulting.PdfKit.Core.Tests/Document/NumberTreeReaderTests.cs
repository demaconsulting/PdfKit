using DemaConsulting.PdfKit.Core.Tests.TestSupport;
using DemaConsulting.PdfKit.Objects;

namespace DemaConsulting.PdfKit.Core.Tests.Document;

/// <summary>
///     Unit tests for the NumberTreeReader unit.
/// </summary>
/// <remarks>
///     Trees are built over the in-memory <see cref="TestObjectResolver"/>, so the reader is tested without a document.
/// </remarks>
public class NumberTreeReaderTests
{
    /// <summary>
    ///     Proves that a root holding the pairs itself gives every pair, values unresolved, and that an odd last
    ///     element and keys that are not integers are skipped.
    /// </summary>
    [Fact]
    public void NumberTreeReader_ReadAll_LeafRoot_ReadsPairs()
    {
        // Arrange: a root with two pairs (one value indirect, one key indirect), a name key, and an odd last element
        var resolver = new TestObjectResolver();
        var indirectValue = resolver.Add(3, new PdfInteger(30));
        var indirectKey = resolver.Add(4, new PdfInteger(7));
        var root = new PdfDictionary
        {
            ["Nums"] = new PdfArray([new PdfInteger(0), new PdfInteger(10), indirectKey, indirectValue, new PdfName("x"), new PdfInteger(1), new PdfInteger(9)]),
        };

        // Act: read the tree
        var entries = NumberTreeReader.ReadAll(root, resolver, out var cutoff);

        // Assert: the two integer-keyed pairs, the indirect value kept as written
        Assert.Equal(NameTreeReader.Cutoffs.None, cutoff);
        Assert.Equal([0L, 7L], entries.Keys.Order());
        Assert.Equal(10L, Assert.IsType<PdfInteger>(entries[0]).Value);
        Assert.Equal(indirectValue, entries[7]);
    }

    /// <summary>
    ///     Proves that the pairs of every kid are read, in kid order, and that the first pair of a duplicated key wins.
    /// </summary>
    [Fact]
    public void NumberTreeReader_ReadAll_Kids_ReadsEveryLeafInKidOrder()
    {
        // Arrange: two indirect kids with limits, the second repeating key 1 with another value
        var resolver = new TestObjectResolver();
        var first = resolver.Add(2, Leaf((0, "a"), (1, "b")));
        var second = resolver.Add(3, Leaf((1, "dup"), (5, "c")));
        var root = new PdfDictionary { [PdfNames.Kids] = new PdfArray([first, second]) };

        // Act: read the tree
        var entries = NumberTreeReader.ReadAll(root, resolver, out var cutoff);

        // Assert: every key, the first value of the duplicate
        Assert.Equal(NameTreeReader.Cutoffs.None, cutoff);
        Assert.Equal([0L, 1L, 5L], entries.Keys.Order());
        Assert.Equal("b", Assert.IsType<PdfString>(entries[1]).ToText());
    }

    /// <summary>
    ///     Proves that wrong limits cannot hide a key, because limits are not used.
    /// </summary>
    [Fact]
    public void NumberTreeReader_ReadAll_WrongLimits_KeysStillRead()
    {
        // Arrange: a kid claiming 0..1 that holds key 100
        var resolver = new TestObjectResolver();
        var wrong = Leaf((100, "far"));
        wrong["Limits"] = new PdfArray([new PdfInteger(0), new PdfInteger(1)]);
        var root = new PdfDictionary { [PdfNames.Kids] = new PdfArray([wrong]) };

        // Act: read the tree
        var entries = NumberTreeReader.ReadAll(root, resolver, out _);

        // Assert: the misplaced key is read
        Assert.Equal("far", Assert.IsType<PdfString>(entries[100]).ToText());
    }

    /// <summary>
    ///     Proves that a tree whose kids form a cycle and share a node is read once and the read ends.
    /// </summary>
    [Fact]
    public void NumberTreeReader_ReadAll_Cycle_Terminates()
    {
        // Arrange: a root whose kid lists the root again, and a leaf shared twice
        var resolver = new TestObjectResolver();
        var rootReference = new PdfReference(1, 0);
        var leaf = resolver.Add(3, Leaf((4, "four")));
        var kid = new PdfDictionary { [PdfNames.Kids] = new PdfArray([rootReference, leaf, leaf]) };
        var kidReference = resolver.Add(2, kid);
        resolver.Add(1, new PdfDictionary { [PdfNames.Kids] = new PdfArray([kidReference, kidReference]) });

        // Act: read the tree
        var entries = NumberTreeReader.ReadAll(rootReference, resolver, out var cutoff);

        // Assert: the one leaf, and the read returned without a cutoff
        Assert.Equal(NameTreeReader.Cutoffs.None, cutoff);
        Assert.Equal([4L], entries.Keys);
    }

    /// <summary>
    ///     Proves that the tree is followed at most 32 levels below the root.
    /// </summary>
    /// <param name="depth">The level of the leaf holding the key.</param>
    /// <param name="found">Whether the key is expected to be read.</param>
    [Theory]
    [InlineData(32, true)]
    [InlineData(33, false)]
    public void NumberTreeReader_ReadAll_DepthLimit_DeeperLeavesIgnored(int depth, bool found)
    {
        // Arrange: a chain of single-kid nodes ending in a leaf at the given depth
        var resolver = new TestObjectResolver();
        var node = Leaf((42, "deep"));
        for (var level = 0; level < depth; level++)
        {
            node = new PdfDictionary { [PdfNames.Kids] = new PdfArray([node]) };
        }

        // Act: read the tree
        var entries = NumberTreeReader.ReadAll(node, resolver, out var cutoff);

        // Assert: read only within the depth limit, and the cut-off reported as the depth limit
        Assert.Equal(found, entries.ContainsKey(42));
        Assert.Equal(found ? NameTreeReader.Cutoffs.None : NameTreeReader.Cutoffs.Depth, cutoff);
    }

    /// <summary>
    ///     Proves that a node met first at the depth limit (so that its kids are not followed) is read in full when a
    ///     shorter path to it comes later, whatever the order of the kids, and that no cutoff is then reported because
    ///     nothing is left unread.
    /// </summary>
    /// <param name="deepFirst">Whether the long path to the shared node comes before the short one.</param>
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void NumberTreeReader_ReadAll_SharedNodeAtDepthLimit_ReadWhateverTheKidOrder(bool deepFirst)
    {
        // Arrange: a node holding its pair in a kid, shared by a path of 31 single-kid nodes (so that it is met at the
        // depth limit) and by a direct kid of the root, in both orders
        var resolver = new TestObjectResolver();
        var shared = new PdfDictionary { [PdfNames.Kids] = new PdfArray([Leaf((42, "deep"))]) };
        PdfDictionary chain = shared;
        for (var level = 0; level < NumberTreeReader.MaxDepth - 1; level++)
        {
            chain = new PdfDictionary { [PdfNames.Kids] = new PdfArray([chain]) };
        }

        var root = new PdfDictionary { [PdfNames.Kids] = new PdfArray(deepFirst ? [chain, shared] : [shared, chain]) };

        // Act: read the whole tree
        var entries = NumberTreeReader.ReadAll(root, resolver, out var cutoff);

        // Assert: the pair read, and no cutoff in either order
        Assert.Equal([42L], entries.Keys);
        Assert.Equal(NameTreeReader.Cutoffs.None, cutoff);
    }

    /// <summary>
    ///     Proves that a node that is cut off at the depth limit by every path to it is reported as the depth cutoff,
    ///     together with the entry cutoff when the budget also ends the read.
    /// </summary>
    [Fact]
    public void NumberTreeReader_ReadAll_DepthAndBudget_BothReasonsReported()
    {
        // Arrange: a chain whose node at the depth limit has kids, then (after the chain) a leaf of two pairs, with a
        // budget that the root, the 33 kid entries down to the cut node and to the leaf, and the first pair use up
        var resolver = new TestObjectResolver();
        PdfDictionary cut = new() { [PdfNames.Kids] = new PdfArray([Leaf((1, "x"))]) };
        PdfDictionary chain = cut;
        for (var level = 0; level < NumberTreeReader.MaxDepth - 1; level++)
        {
            chain = new PdfDictionary { [PdfNames.Kids] = new PdfArray([chain]) };
        }

        var root = new PdfDictionary { [PdfNames.Kids] = new PdfArray([chain, Leaf((2, "a"), (3, "b"))]) };

        // Act: read with a budget that ends inside the second leaf
        var limited = NumberTreeReader.ReadAll(root, resolver, 35, out var cutoff);

        // Assert: both reasons are reported, and the pair read before the budget ended is kept
        Assert.Equal(NameTreeReader.Cutoffs.Depth | NameTreeReader.Cutoffs.Entries, cutoff);
        Assert.Equal([2L], limited.Keys);
    }

    /// <summary>
    ///     Proves that the budget counts the root, each kid entry, and each pair, stops the read, and reports
    ///     truncation; that the default is 1,048,576; and that a zero budget is refused.
    /// </summary>
    [Fact]
    public void NumberTreeReader_ReadAll_NodeBudget_StopsAndReportsTruncation()
    {
        // Arrange: a root with two leaves of two pairs each (the root, 2 kid entries, and 4 pairs: 7 entries)
        var resolver = new TestObjectResolver();
        var root = new PdfDictionary { [PdfNames.Kids] = new PdfArray([Leaf((0, "a"), (1, "b")), Leaf((2, "c"), (3, "d"))]) };

        // Act: read with a budget one short, an exact budget, and a zero budget
        var shortRead = NumberTreeReader.ReadAll(root, resolver, 6, out var shortCutoff);
        var exactRead = NumberTreeReader.ReadAll(root, resolver, 7, out var exactCutoff);

        // Assert: the short read misses the last pair and says so; the exact read is complete; the limits
        Assert.Equal(NameTreeReader.Cutoffs.Entries, shortCutoff);
        Assert.Equal(3, shortRead.Count);
        Assert.Equal(NameTreeReader.Cutoffs.None, exactCutoff);
        Assert.Equal(4, exactRead.Count);
        Assert.Equal(1_048_576, NumberTreeReader.MaxNodes);
        Assert.Throws<ArgumentOutOfRangeException>(() => NumberTreeReader.ReadAll(root, resolver, 0, out _));
    }

    /// <summary>
    ///     Proves that every kid entry is charged to the budget before it is read, so a huge <c>/Kids</c> array of one
    ///     repeated reference and of entries that are not dictionaries cannot be walked for free: a small budget ends
    ///     the read with truncation reported, while the default budget reads the whole tree.
    /// </summary>
    [Fact]
    public void NumberTreeReader_ReadAll_ManyDuplicateKids_BudgetStopsAndReportsTruncation()
    {
        // Arrange: a root whose kids are one leaf repeated 10,000 times, 10,000 integers, and a last leaf with key 2
        const int Repeats = 10_000;
        var resolver = new TestObjectResolver();
        var leaf = resolver.Add(5, Leaf((1, "one")));
        var kids = new PdfArray();
        for (var index = 0; index < Repeats; index++)
        {
            kids.Add(leaf);
        }

        for (var index = 0; index < Repeats; index++)
        {
            kids.Add(new PdfInteger(0));
        }

        kids.Add(Leaf((2, "two")));
        var root = new PdfDictionary { [PdfNames.Kids] = kids };

        // Act: read with a budget of 100 entries, and with the default budget
        var limited = NumberTreeReader.ReadAll(root, resolver, 100, out var limitedCutoff);
        var complete = NumberTreeReader.ReadAll(root, resolver, out var completeCutoff);

        // Assert: the small budget ends the read before the last leaf and says so; the default reads every key
        Assert.Equal(NameTreeReader.Cutoffs.Entries, limitedCutoff);
        Assert.Equal([1L], limited.Keys);
        Assert.Equal(NameTreeReader.Cutoffs.None, completeCutoff);
        Assert.Equal([1L, 2L], complete.Keys.Order());
    }

    /// <summary>
    ///     Proves that damaged trees are read as far as they can be: kids and keys that cannot be loaded are skipped, a
    ///     missing root or one that is not a dictionary gives no pairs, and a null resolver is refused.
    /// </summary>
    [Fact]
    public void NumberTreeReader_ReadAll_DamagedNodes_Skipped()
    {
        // Arrange: a kid that refers to itself (cannot be loaded), a key that refers to itself, and a good leaf
        var resolver = new TestObjectResolver();
        var cyclicKid = resolver.Add(5, new PdfReference(5, 0));
        var cyclicKey = resolver.Add(6, new PdfReference(6, 0));
        var good = new PdfDictionary { ["Nums"] = new PdfArray([cyclicKey, new PdfInteger(1), new PdfInteger(2), new PdfInteger(20)]) };
        var root = new PdfDictionary { [PdfNames.Kids] = new PdfArray([cyclicKid, good, new PdfInteger(3)]) };

        // Act: read the damaged tree, a missing root, and a root that is not a dictionary
        var entries = NumberTreeReader.ReadAll(root, resolver, out _);
        var missing = NumberTreeReader.ReadAll(null, resolver, out _);
        var notDictionary = NumberTreeReader.ReadAll(new PdfInteger(1), resolver, out _);

        // Assert: only the good pair; nothing for the others; a null resolver refused
        Assert.Equal([2L], entries.Keys);
        Assert.Empty(missing);
        Assert.Empty(notDictionary);
        Assert.Throws<ArgumentNullException>(() => NumberTreeReader.ReadAll(root, null!, out _));
    }

    /// <summary>
    ///     Builds a leaf node with string values.
    /// </summary>
    /// <param name="pairs">The keys and the text of their values.</param>
    /// <returns>The leaf.</returns>
    private static PdfDictionary Leaf(params (int Key, string Value)[] pairs) =>
        new() { ["Nums"] = new PdfArray(pairs.SelectMany(pair => new PdfObject[] { new PdfInteger(pair.Key), PdfString.FromText(pair.Value) })) };
}
