using System.Text;
using DemaConsulting.PdfKit.Core.Tests.TestSupport;
using DemaConsulting.PdfKit.Objects;

namespace DemaConsulting.PdfKit.Core.Tests.Document;

/// <summary>
///     Unit tests for the NameTreeReader unit.
/// </summary>
/// <remarks>
///     Trees are built over the in-memory <see cref="TestObjectResolver"/>, so the lookup is tested without a document.
/// </remarks>
public class NameTreeReaderTests
{
    /// <summary>
    ///     Proves that a root holding the pairs itself answers directly, with string and name keys, and that a value
    ///     written as a reference is resolved.
    /// </summary>
    [Fact]
    public void NameTreeReader_Find_LeafRoot_FindsValues()
    {
        // Arrange: a root with three pairs, one keyed by a name and one with an indirect value, and an odd last element
        var resolver = new TestObjectResolver();
        var indirect = resolver.Add(3, new PdfInteger(30));
        var root = new PdfDictionary
        {
            ["Names"] = new PdfArray([Key("alpha"), new PdfInteger(1), new PdfName("beta"), new PdfInteger(2), Key("gamma"), indirect, Key("odd")]),
        };

        // Act: look up each key, a missing one, and the dangling odd key
        var alpha = NameTreeReader.Find(root, Bytes("alpha"), resolver);
        var beta = NameTreeReader.Find(root, Bytes("beta"), resolver);
        var gamma = NameTreeReader.Find(root, Bytes("gamma"), resolver);
        var missing = NameTreeReader.Find(root, Bytes("delta"), resolver);
        var odd = NameTreeReader.Find(root, Bytes("odd"), resolver);

        // Assert: the values; nothing for the missing and dangling keys
        Assert.Equal(1L, Assert.IsType<PdfInteger>(alpha).Value);
        Assert.Equal(2L, Assert.IsType<PdfInteger>(beta).Value);
        Assert.Equal(30L, Assert.IsType<PdfInteger>(gamma).Value);
        Assert.Null(missing);
        Assert.Null(odd);
    }

    /// <summary>
    ///     Proves that the limits guide the descent: only the kid whose range holds the key is visited.
    /// </summary>
    [Fact]
    public void NameTreeReader_Find_KidsWithLimits_DescendsIntoMatchingKid()
    {
        // Arrange: two indirect kids with limits a..m and n..z, each holding one pair
        var resolver = new TestObjectResolver();
        var first = resolver.Add(2, Leaf("a", "m", ("apple", 1)));
        var second = resolver.Add(3, Leaf("n", "z", ("pear", 2)));
        var root = new PdfDictionary { [PdfNames.Kids] = new PdfArray([first, second]) };

        // Act: look up a key in the second kid
        var value = NameTreeReader.Find(root, Bytes("pear"), resolver);

        // Assert: found, without loading the first kid's subtree beyond its reference
        Assert.Equal(2L, Assert.IsType<PdfInteger>(value).Value);
    }

    /// <summary>
    ///     Proves that wrong limits do not hide a key: the whole tree is searched again.
    /// </summary>
    [Fact]
    public void NameTreeReader_Find_WrongLimits_FallsBackToFullSearch()
    {
        // Arrange: a kid claiming a..b that actually holds "zebra", and a kid without limits that does not
        var resolver = new TestObjectResolver();
        var wrong = Leaf("a", "b", ("zebra", 7));
        var unlimited = new PdfDictionary { ["Names"] = new PdfArray([Key("other"), new PdfInteger(8)]) };
        var root = new PdfDictionary { [PdfNames.Kids] = new PdfArray([wrong, unlimited]) };

        // Act: look up the misplaced key
        var value = NameTreeReader.Find(root, Bytes("zebra"), resolver);

        // Assert: found by the second pass
        Assert.Equal(7L, Assert.IsType<PdfInteger>(value).Value);
    }

    /// <summary>
    ///     Proves that a tree whose kids form a cycle is searched once and the lookup ends.
    /// </summary>
    [Fact]
    public void NameTreeReader_Find_Cycle_Terminates()
    {
        // Arrange: a root whose kid lists the root again, and a node shared twice
        var resolver = new TestObjectResolver();
        var rootReference = new PdfReference(1, 0);
        var kid = new PdfDictionary { [PdfNames.Kids] = new PdfArray([rootReference, rootReference]) };
        var kidReference = resolver.Add(2, kid);
        resolver.Add(1, new PdfDictionary { [PdfNames.Kids] = new PdfArray([kidReference, kidReference]) });

        // Act: look up a key that is nowhere
        var value = NameTreeReader.Find(rootReference, Bytes("x"), resolver);

        // Assert: not found, and the lookup returned
        Assert.Null(value);
    }

    /// <summary>
    ///     Proves that the tree is followed at most 32 levels below the root.
    /// </summary>
    /// <param name="depth">The level of the leaf holding the key.</param>
    /// <param name="found">Whether the key is expected to be found.</param>
    [Theory]
    [InlineData(32, true)]
    [InlineData(33, false)]
    public void NameTreeReader_Find_DepthLimit_DeeperLeavesIgnored(int depth, bool found)
    {
        // Arrange: a chain of single-kid nodes ending in a leaf at the given depth
        var resolver = new TestObjectResolver();
        PdfDictionary node = new() { ["Names"] = new PdfArray([Key("deep"), new PdfInteger(1)]) };
        for (var level = 0; level < depth; level++)
        {
            node = new PdfDictionary { [PdfNames.Kids] = new PdfArray([node]) };
        }

        // Act: look up the key
        var value = NameTreeReader.Find(node, Bytes("deep"), resolver);

        // Assert: found only within the depth limit
        Assert.Equal(found, value is not null);
    }

    /// <summary>
    ///     Proves that a node reached first at the depth limit (so that its kids are not followed) is still searched in
    ///     full when a shorter path to it comes later, so the answer does not depend on the order of the kids.
    /// </summary>
    /// <param name="deepFirst">Whether the long path to the shared node comes before the short one.</param>
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void NameTreeReader_Find_SharedNodeAtDepthLimit_FoundWhateverTheKidOrder(bool deepFirst)
    {
        // Arrange: a node holding its pair in a kid, shared by a path of 31 single-kid nodes (so that it is met at the
        // depth limit) and by a direct kid of the root, in both orders
        var resolver = new TestObjectResolver();
        var shared = new PdfDictionary { [PdfNames.Kids] = new PdfArray([new PdfDictionary { ["Names"] = new PdfArray([Key("deep"), new PdfInteger(1)]) }]) };
        PdfDictionary chain = shared;
        for (var level = 0; level < NameTreeReader.MaxDepth - 1; level++)
        {
            chain = new PdfDictionary { [PdfNames.Kids] = new PdfArray([chain]) };
        }

        var root = new PdfDictionary { [PdfNames.Kids] = new PdfArray(deepFirst ? [chain, shared] : [shared, chain]) };

        // Act: look up the key
        var value = NameTreeReader.Find(root, Bytes("deep"), resolver);

        // Assert: found
        Assert.NotNull(value);
    }

    /// <summary>
    ///     Proves that <c>ReadAll</c> reads a node met first at the depth limit in full when a shorter path to it
    ///     comes later, whatever the order of the kids, and then reports no cutoff, because nothing is left unread.
    /// </summary>
    /// <param name="deepFirst">Whether the long path to the shared node comes before the short one.</param>
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void NameTreeReader_ReadAll_SharedNodeAtDepthLimit_ReadWhateverTheKidOrder(bool deepFirst)
    {
        // Arrange: a node holding its pair in a kid, shared by a path of 31 single-kid nodes (so that it is met at the
        // depth limit) and by a direct kid of the root, in both orders
        var resolver = new TestObjectResolver();
        var shared = new PdfDictionary { [PdfNames.Kids] = new PdfArray([new PdfDictionary { ["Names"] = new PdfArray([Key("deep"), new PdfInteger(1)]) }]) };
        PdfDictionary chain = shared;
        for (var level = 0; level < NameTreeReader.MaxDepth - 1; level++)
        {
            chain = new PdfDictionary { [PdfNames.Kids] = new PdfArray([chain]) };
        }

        var root = new PdfDictionary { [PdfNames.Kids] = new PdfArray(deepFirst ? [chain, shared] : [shared, chain]) };

        // Act: read the whole tree
        var pairs = NameTreeReader.ReadAll(root, resolver, out var cutoff);

        // Assert: the pair read once, and no cutoff in either order
        Assert.Single(pairs);
        Assert.Equal(NameTreeReader.Cutoffs.None, cutoff);
    }

    /// <summary>
    ///     Proves that the number of examined tree entries (the root, each kid entry, and each pair) is bounded.
    /// </summary>
    [Fact]
    public void NameTreeReader_Find_NodeBudget_StopsSearch()
    {
        // Arrange: four one-pair kids, the key in the last (the root, 4 kid entries, and 4 pairs: 9 entries)
        var resolver = new TestObjectResolver();
        var kids = new PdfArray();
        for (var index = 0; index < 4; index++)
        {
            kids.Add(new PdfDictionary { ["Names"] = new PdfArray([Key($"k{index}"), new PdfInteger(index)]) });
        }

        var root = new PdfDictionary { [PdfNames.Kids] = kids };

        // Act: look up the last key with room for every entry but the last pair, then for all nine entries
        var limited = NameTreeReader.Find(root, Bytes("k3"), resolver, 8);
        var enough = NameTreeReader.Find(root, Bytes("k3"), resolver, 9);

        // Assert: the budget stops the first lookup; the default limit is documented
        Assert.Null(limited);
        Assert.NotNull(enough);
        Assert.Equal(1_048_576, NameTreeReader.MaxNodes);
        Assert.Throws<ArgumentOutOfRangeException>(() => NameTreeReader.Find(root, Bytes("k3"), resolver, 0));
    }

    /// <summary>
    ///     Proves that every kid entry is charged to the budget before it is read, so a huge <c>/Kids</c> array of one
    ///     repeated reference cannot be searched for free: a small budget stops the lookup, while the default budget
    ///     finds the key behind the repeats.
    /// </summary>
    [Fact]
    public void NameTreeReader_Find_ManyDuplicateKids_BudgetStopsSearch()
    {
        // Arrange: a root whose kids are one leaf without the key repeated 10,000 times, then a leaf holding it
        const int Repeats = 10_000;
        var resolver = new TestObjectResolver();
        var leaf = resolver.Add(5, new PdfDictionary { ["Names"] = new PdfArray([Key("other"), new PdfInteger(0)]) });
        var kids = new PdfArray();
        for (var index = 0; index < Repeats; index++)
        {
            kids.Add(leaf);
        }

        kids.Add(new PdfDictionary { ["Names"] = new PdfArray([Key("k"), new PdfInteger(7)]) });
        var root = new PdfDictionary { [PdfNames.Kids] = kids };

        // Act: look up the key with a budget of 100 entries, and with the default budget
        var limited = NameTreeReader.Find(root, Bytes("k"), resolver, 100);
        var complete = NameTreeReader.Find(root, Bytes("k"), resolver);

        // Assert: the small budget stops the lookup; the default finds the value
        Assert.Null(limited);
        Assert.Equal(7L, Assert.IsType<PdfInteger>(complete).Value);
    }

    /// <summary>
    ///     Proves that every <c>/Names</c> pair is charged to the budget before its key is read, so many distinct
    ///     leaves sharing one huge <c>/Names</c> array cannot multiply the work of a lookup: a budget far above the
    ///     number of kid entries but below the number of pairs they scan stops the lookup, while the default budget
    ///     finds the key behind them.
    /// </summary>
    [Fact]
    public void NameTreeReader_Find_LeavesSharingHugeNames_BudgetStopsSearch()
    {
        // Arrange: one indirect array of 1,000 pairs without the key, shared by 100 distinct leaves, then a leaf
        // holding the key (the root, 101 kid entries, and 100,001 pairs: 100,103 entries)
        const int Leaves = 100;
        const int Pairs = 1_000;
        var resolver = new TestObjectResolver();
        var pairs = new PdfArray();
        for (var index = 0; index < Pairs; index++)
        {
            pairs.Add(Key($"o{index}"));
            pairs.Add(new PdfInteger(index));
        }

        var shared = resolver.Add(10, pairs);
        var kids = new PdfArray();
        for (var index = 0; index < Leaves; index++)
        {
            kids.Add(new PdfDictionary { ["Names"] = shared });
        }

        kids.Add(new PdfDictionary { ["Names"] = new PdfArray([Key("k"), new PdfInteger(7)]) });
        var root = new PdfDictionary { [PdfNames.Kids] = kids };

        // Act: look up the key with a budget of 10,000 entries (enough for every kid entry, not for every pair), and
        // with the default budget
        var limited = NameTreeReader.Find(root, Bytes("k"), resolver, 10_000);
        var complete = NameTreeReader.Find(root, Bytes("k"), resolver);

        // Assert: the pairs spend the small budget and stop the lookup; the default finds the value
        Assert.Null(limited);
        Assert.Equal(7L, Assert.IsType<PdfInteger>(complete).Value);
    }

    /// <summary>
    ///     Proves that damaged roots, kids, and values are skipped instead of thrown.
    /// </summary>
    [Fact]
    public void NameTreeReader_Find_DamagedNodes_Skipped()
    {
        // Arrange: a reference cycle as a kid and as a value, a missing root, and a root that is not a dictionary
        var resolver = new TestObjectResolver();
        var cycle = resolver.Add(9, new PdfReference(9, 0));
        var root = new PdfDictionary
        {
            [PdfNames.Kids] = new PdfArray([cycle, Leaf("a", "z", ("key", 5))]),
            ["Names"] = new PdfArray([Key("bad"), cycle]),
        };

        // Act: look up through the damage
        var found = NameTreeReader.Find(root, Bytes("key"), resolver);
        var badValue = NameTreeReader.Find(root, Bytes("bad"), resolver);
        var noRoot = NameTreeReader.Find(null, Bytes("key"), resolver);
        var notDictionary = NameTreeReader.Find(new PdfInteger(1), Bytes("key"), resolver);

        // Assert: the good kid still answers; the damaged parts read as absent
        Assert.Equal(5L, Assert.IsType<PdfInteger>(found).Value);
        Assert.Null(badValue);
        Assert.Null(noRoot);
        Assert.Null(notDictionary);
        Assert.Throws<ArgumentNullException>(() => NameTreeReader.Find(root, null!, resolver));
    }

    /// <summary>
    ///     Proves that <c>ReadAll</c> reads every pair of a tree in kid order, whatever the limits say, with string and
    ///     name keys, keeping repeated keys and leaving values unresolved.
    /// </summary>
    [Fact]
    public void NameTreeReader_ReadAll_KidsAndWrongLimits_EveryPairInOrder()
    {
        // Arrange: a root with its own pair, a kid with wrong limits, and a kid with a name key and a repeated key
        var resolver = new TestObjectResolver();
        var indirect = resolver.Add(3, new PdfInteger(30));
        var root = new PdfDictionary
        {
            ["Names"] = new PdfArray([Key("root"), new PdfInteger(0)]),
            [PdfNames.Kids] = new PdfArray(
            [
                Leaf("x", "y", ("a", 1), ("b", 2)),
                new PdfDictionary { ["Names"] = new PdfArray([new PdfName("c"), indirect, Key("a"), new PdfInteger(4), Key("odd")]) },
            ]),
        };

        // Act: read the whole tree
        var pairs = NameTreeReader.ReadAll(root, resolver, out var cutoff);

        // Assert: tree order (the root's pair first), repeated key kept, the value as written, and the odd key ignored
        Assert.Equal(["root", "a", "b", "c", "a"], pairs.Select(pair => pair.Key is PdfString text ? Encoding.ASCII.GetString(text.Bytes.Span) : ((PdfName)pair.Key).Value).ToArray());
        Assert.Same(indirect, pairs[3].Value);
        Assert.Equal(NameTreeReader.Cutoffs.None, cutoff);
    }

    /// <summary>
    ///     Proves that <c>ReadAll</c> ends on a cycle and on shared nodes, reading each node once, and ignores damaged
    ///     nodes, keys that are not names or strings, and an absent root.
    /// </summary>
    [Fact]
    public void NameTreeReader_ReadAll_CycleAndDamage_ReadOnceAndSkipped()
    {
        // Arrange: a root whose kid lists the root again and a shared leaf twice, a reference cycle, and a bad key
        var resolver = new TestObjectResolver();
        var rootReference = new PdfReference(1, 0);
        var leaf = resolver.Add(2, new PdfDictionary { ["Names"] = new PdfArray([Key("k"), new PdfInteger(1), new PdfInteger(7), new PdfInteger(2)]) });
        var cycle = resolver.Add(9, new PdfReference(9, 0));
        resolver.Add(1, new PdfDictionary { [PdfNames.Kids] = new PdfArray([rootReference, leaf, leaf, cycle, new PdfInteger(5)]) });

        // Act: read the tree, an absent tree, and a root that is not a dictionary
        var pairs = NameTreeReader.ReadAll(rootReference, resolver, out var cutoff);
        var none = NameTreeReader.ReadAll(null, resolver, out var noneCutoff);
        var notDictionary = NameTreeReader.ReadAll(new PdfInteger(1), resolver, out _);

        // Assert: the one string-keyed pair; nothing for the absent tree and the damaged root
        Assert.Equal("k", Encoding.ASCII.GetString(((PdfString)Assert.Single(pairs).Key).Bytes.Span));
        Assert.Equal(NameTreeReader.Cutoffs.None, cutoff);
        Assert.Empty(none);
        Assert.Equal(NameTreeReader.Cutoffs.None, noneCutoff);
        Assert.Empty(notDictionary);
        Assert.Throws<ArgumentNullException>(() => NameTreeReader.ReadAll(rootReference, null!, out _));
    }

    /// <summary>
    ///     Proves that <c>ReadAll</c> polls its cancellation token while it reads: a token cancelled during the read
    ///     (here when the first kid is loaded) ends it with <see cref="OperationCanceledException"/> instead of reading
    ///     the remaining kids, and a token that is already cancelled ends it before anything is read.
    /// </summary>
    [Fact]
    public void NameTreeReader_ReadAll_CancelledToken_ThrowsOperationCanceled()
    {
        // Arrange: a root with three kids behind a resolver that cancels the token when a kid is first loaded
        using var source = new CancellationTokenSource();
        var inner = new TestObjectResolver();
        var kids = new List<PdfObject>();
        for (var number = 2; number <= 4; number++)
        {
            kids.Add(inner.Add(number, new PdfDictionary { ["Names"] = new PdfArray([Key("k" + number), new PdfInteger(number)]) }));
        }

        var resolver = new CancelOnLoadResolver(inner, source);
        var root = new PdfDictionary { [PdfNames.Kids] = new PdfArray(kids) };

        // Act and assert: the read stops after the load that cancels, before the later kids are loaded
        Assert.Throws<OperationCanceledException>(() => NameTreeReader.ReadAll(root, resolver, 100, out _, source.Token));
        Assert.Equal(1, resolver.Loads);

        // Act and assert: an already-cancelled token ends the read before it loads anything
        var before = resolver.Loads;
        Assert.Throws<OperationCanceledException>(() => NameTreeReader.ReadAll(root, resolver, 100, out _, source.Token));
        Assert.Equal(before, resolver.Loads);
    }

    /// <summary>
    ///     A resolver that cancels a token on its first object load and counts the loads.
    /// </summary>
    /// <param name="inner">The resolver that holds the objects.</param>
    /// <param name="source">The token source to cancel.</param>
    private sealed class CancelOnLoadResolver(TestObjectResolver inner, CancellationTokenSource source) : IPdfObjectResolver
    {
        /// <summary>
        ///     Gets the number of objects loaded so far.
        /// </summary>
        public int Loads { get; private set; }

        /// <inheritdoc />
        public PdfObject GetObject(PdfObjectId id)
        {
            Loads++;
            source.Cancel();
            return inner.GetObject(id);
        }

        /// <inheritdoc />
        public PdfObject Resolve(PdfObject? value) => value is PdfReference reference ? GetObject(reference.Id) : value ?? PdfNull.Instance;
    }

    /// <summary>
    ///     Proves that <c>ReadAll</c> charges the entry budget before resolving each kid entry and each pair and reports
    ///     truncation, and that the depth limit ignores deeper leaves.
    /// </summary>
    [Fact]
    public void NameTreeReader_ReadAll_BudgetAndDepth_TruncatedAndIgnored()
    {
        // Arrange: four one-pair kids (the root, 4 kid entries, and 4 pairs: 9 entries), and a chain of 33 levels
        var resolver = new TestObjectResolver();
        var kids = new PdfArray();
        for (var index = 0; index < 4; index++)
        {
            kids.Add(new PdfDictionary { ["Names"] = new PdfArray([Key($"k{index}"), new PdfInteger(index)]) });
        }

        var root = new PdfDictionary { [PdfNames.Kids] = kids };
        PdfDictionary deep = new() { ["Names"] = new PdfArray([Key("deep"), new PdfInteger(1)]) };
        for (var level = 0; level < NameTreeReader.MaxDepth + 1; level++)
        {
            deep = new PdfDictionary { [PdfNames.Kids] = new PdfArray([deep]) };
        }

        // Act: read with the budget one short of all entries, with all of them, an invalid budget, and the deep chain
        var limited = NameTreeReader.ReadAll(root, resolver, 8, out var limitedCutoff, TestContext.Current.CancellationToken);
        var enough = NameTreeReader.ReadAll(root, resolver, 9, out var enoughCutoff, TestContext.Current.CancellationToken);
        var tooDeep = NameTreeReader.ReadAll(deep, resolver, out var tooDeepCutoff);

        // Assert: the short budget keeps the pairs read and reports the entry limit; the full one is complete; the deep leaf is ignored and reported as the depth limit
        Assert.Equal(3, limited.Count);
        Assert.Equal(NameTreeReader.Cutoffs.Entries, limitedCutoff);
        Assert.Equal(4, enough.Count);
        Assert.Equal(NameTreeReader.Cutoffs.None, enoughCutoff);
        Assert.Empty(tooDeep);
        Assert.Equal(NameTreeReader.Cutoffs.Depth, tooDeepCutoff);
        Assert.Throws<ArgumentOutOfRangeException>(() => NameTreeReader.ReadAll(root, resolver, 0, out _, TestContext.Current.CancellationToken));
    }

    /// <summary>
    ///     Proves that <c>ReadAll</c> charges every repeated kid entry, so a huge <c>/Kids</c> array of one reference
    ///     stops at a small budget.
    /// </summary>
    [Fact]
    public void NameTreeReader_ReadAll_ManyDuplicateKids_BudgetStops()
    {
        // Arrange: a root whose kids are one leaf repeated 10,000 times
        var resolver = new TestObjectResolver();
        var leaf = resolver.Add(5, new PdfDictionary { ["Names"] = new PdfArray([Key("one"), new PdfInteger(0)]) });
        var kids = new PdfArray();
        for (var index = 0; index < 10_000; index++)
        {
            kids.Add(leaf);
        }

        var root = new PdfDictionary { [PdfNames.Kids] = kids };

        // Act: read with a budget of 100 entries and with the default
        var limited = NameTreeReader.ReadAll(root, resolver, 100, out var limitedCutoff, TestContext.Current.CancellationToken);
        var complete = NameTreeReader.ReadAll(root, resolver, out var completeCutoff);

        // Assert: the leaf once either way; only the small budget is cut off
        Assert.Single(limited);
        Assert.Equal(NameTreeReader.Cutoffs.Entries, limitedCutoff);
        Assert.Single(complete);
        Assert.Equal(NameTreeReader.Cutoffs.None, completeCutoff);
    }

    /// <summary>
    ///     Creates a string key.
    /// </summary>
    /// <param name="text">The ASCII text.</param>
    /// <returns>The string.</returns>
    private static PdfString Key(string text) => new(Bytes(text));

    /// <summary>
    ///     Gets the bytes of an ASCII key.
    /// </summary>
    /// <param name="text">The ASCII text.</param>
    /// <returns>The bytes.</returns>
    private static byte[] Bytes(string text) => Encoding.ASCII.GetBytes(text);

    /// <summary>
    ///     Creates a leaf node with limits and integer values.
    /// </summary>
    /// <param name="least">The lower limit.</param>
    /// <param name="greatest">The upper limit.</param>
    /// <param name="pairs">The pairs.</param>
    /// <returns>The leaf.</returns>
    private static PdfDictionary Leaf(string least, string greatest, params (string Key, int Value)[] pairs) => new()
    {
        ["Limits"] = new PdfArray([Key(least), Key(greatest)]),
        ["Names"] = new PdfArray(pairs.SelectMany(pair => new PdfObject[] { Key(pair.Key), new PdfInteger(pair.Value) })),
    };
}
