using DemaConsulting.PdfKit.Objects;

namespace DemaConsulting.PdfKit;

/// <summary>
///     Looks up a key in a PDF name tree, such as the named destinations of a document, or reads every pair of one,
///     such as the embedded files of a document.
/// </summary>
/// <remarks>
///     <para>
///         A name tree (ISO 32000-2 §7.9.6) maps string keys to values. Its root and intermediate nodes have
///         <c>/Kids</c> arrays of child nodes, each child carrying <c>/Limits [least greatest]</c>, the range of keys
///         beneath it; leaf nodes (and a root without kids) have <c>/Names [key1 value1 key2 value2 …]</c> arrays.
///         Keys are compared as bytes, as the standard orders them.
///     </para>
///     <para>
///         Real files are often damaged: <c>/Limits</c> may be missing or wrong, nodes may be shared or form cycles,
///         and keys may be names instead of strings. The lookup therefore first descends only into children whose
///         valid <c>/Limits</c> admit the key (a child without valid limits is always searched), and when that finds
///         nothing and some child was skipped because of its limits, searches the whole tree once more ignoring them.
///         Every node is visited at most once per pass (cycles end), the tree is followed at most
///         <see cref="MaxDepth"/> levels below the root, and at most <see cref="MaxNodes"/> tree entries (the root,
///         each <c>/Kids</c> entry whether or not it leads to a new node, and each <c>/Names</c> pair) are examined in
///         total, each charged before it is resolved, so hostile trees (including huge <c>/Kids</c> arrays of one
///         repeated reference, and many distinct leaves sharing one huge <c>/Names</c> array) cannot exhaust the
///         stack, the memory, or the time of the caller. A spent budget ends the search, which then finds nothing. A
///         child that cannot be loaded is skipped. The search walks the <c>/Kids</c> arrays lazily with an explicit
///         stack of one frame per level, not recursion.
///     </para>
///     <para>
///         The reader is stateless and thread-safe; the resolver it is given must be safe for the calling thread.
///     </para>
/// </remarks>
internal static class NameTreeReader
{
    /// <summary>
    ///     The reasons for which a whole-tree read of a name tree or a number tree can end before the whole tree is read.
    /// </summary>
    /// <remarks>
    ///     A set of flags, because one read can meet both limits: a branch cut at the depth limit and, later, a spent
    ///     entry budget. The caller reports each reason with its own limit (<see cref="MaxDepth"/> levels or the entry
    ///     budget), instead of naming one limit for both.
    /// </remarks>
    [Flags]
    internal enum Cutoffs
    {
        /// <summary>
        ///     The whole tree was read.
        /// </summary>
        None = 0,

        /// <summary>
        ///     A node with kids lay deeper than <see cref="MaxDepth"/> levels below the root, so its kids were not read.
        /// </summary>
        Depth = 1,

        /// <summary>
        ///     The entry budget was spent before the whole tree was read.
        /// </summary>
        Entries = 2,
    }

    /// <summary>
    ///     The deepest level below the root that is searched; nodes deeper than this are ignored.
    /// </summary>
    internal const int MaxDepth = 32;

    /// <summary>
    ///     The largest number of tree entries (the root, each <c>/Kids</c> entry, and each <c>/Names</c> pair) examined
    ///     by one lookup, over both passes.
    /// </summary>
    internal const int MaxNodes = 1_048_576;

    /// <summary>
    ///     The name of the leaf entry holding the key and value pairs.
    /// </summary>
    private static readonly PdfName NamesKey = new("Names");

    /// <summary>
    ///     The name of the entry holding the range of keys beneath a child node.
    /// </summary>
    private static readonly PdfName LimitsKey = new("Limits");

    /// <summary>
    ///     Finds the value of a key in a name tree.
    /// </summary>
    /// <param name="root">The root node of the tree, or a reference to it; may be null when the tree is absent.</param>
    /// <param name="key">The key as bytes (the bytes of a string, or of a name); must not be null.</param>
    /// <param name="resolver">The resolver for indirect nodes, keys, and values; must not be null.</param>
    /// <returns>
    ///     The value of the first pair whose key equals <paramref name="key"/>, resolved; <see langword="null"/> when
    ///     the tree is absent, has no such key, or the depth or entry limits stop the search first.
    /// </returns>
    /// <exception cref="ArgumentNullException">Thrown when <paramref name="key"/> or <paramref name="resolver"/> is null.</exception>
    /// <exception cref="ObjectDisposedException">Thrown when the resolver's document has been disposed.</exception>
    internal static PdfObject? Find(PdfObject? root, byte[] key, IPdfObjectResolver resolver) =>
        Find(root, key, resolver, MaxNodes);

    /// <summary>
    ///     Finds the value of a key in a name tree, examining at most a given number of tree entries.
    /// </summary>
    /// <remarks>
    ///     The overload behind <see cref="Find(PdfObject?, byte[], IPdfObjectResolver)"/>, which passes
    ///     <see cref="MaxNodes"/>; tests pass small budgets to prove the bound without building huge trees.
    /// </remarks>
    /// <param name="root">The root node of the tree, or a reference to it; may be null when the tree is absent.</param>
    /// <param name="key">The key as bytes; must not be null.</param>
    /// <param name="resolver">The resolver for indirect nodes, keys, and values; must not be null.</param>
    /// <param name="maxNodes">
    ///     The largest number of tree entries (the root, each <c>/Kids</c> entry, and each <c>/Names</c> pair) examined
    ///     over both passes; at least 1.
    /// </param>
    /// <returns>The value found, or <see langword="null"/>.</returns>
    /// <exception cref="ArgumentNullException">Thrown when <paramref name="key"/> or <paramref name="resolver"/> is null.</exception>
    /// <exception cref="ArgumentOutOfRangeException">Thrown when <paramref name="maxNodes"/> is less than 1.</exception>
    /// <exception cref="ObjectDisposedException">Thrown when the resolver's document has been disposed.</exception>
    internal static PdfObject? Find(PdfObject? root, byte[] key, IPdfObjectResolver resolver, int maxNodes)
    {
        ArgumentNullException.ThrowIfNull(key);
        ArgumentNullException.ThrowIfNull(resolver);
        ArgumentOutOfRangeException.ThrowIfLessThan(maxNodes, 1);

        // The root itself must be a dictionary; a damaged root means there is no tree
        if (TryResolve(root, resolver) is not PdfDictionary rootNode)
        {
            return null;
        }

        // Guided by the limits first; then, only when the limits excluded some child, the whole tree
        var budget = new SearchBudget(maxNodes);
        var found = Search(rootNode, key, resolver, useLimits: true, budget, out var pruned);
        if (found is null && pruned)
        {
            found = Search(rootNode, key, resolver, useLimits: false, budget, out _);
        }

        return found;
    }

    /// <summary>
    ///     Reads every key and value pair of a name tree.
    /// </summary>
    /// <remarks>
    ///     <para>
    ///         The whole tree is read once, for callers that list every entry (such as the embedded files of a
    ///         document) instead of looking up one key. The walk is the one <see cref="NumberTreeReader"/> makes: the
    ///         <c>/Limits</c> entries are ignored, every node is read at most once (shared nodes and cycles end), the
    ///         tree is followed at most <see cref="MaxDepth"/> levels below the root, and at most
    ///         <see cref="MaxNodes"/> entries (the root, each <c>/Kids</c> entry, and each pair) are charged, each
    ///         before it is resolved; a node whose non-empty <c>/Kids</c> array lies beyond the depth limit is not read
    ///         from that position (and stays unread, so a shorter path to it later in <c>/Kids</c> still reads it in
    ///         full, whatever the order of the kids) and, like a spent budget, is reported as a cutoff. Nodes, keys,
    ///         and values that cannot be loaded are skipped, pairs
    ///         whose key is neither a string nor a name are skipped, and an odd last element is ignored. Every pair is
    ///         kept in tree order, including a key that occurs twice, so the caller decides what a repeated name means.
    ///     </para>
    /// </remarks>
    /// <param name="root">The root node of the tree, or a reference to it; may be null when the tree is absent.</param>
    /// <param name="resolver">The resolver for indirect nodes and keys; must not be null.</param>
    /// <param name="cutoff">Set to the reasons, if any, for which the read ended before the whole tree was read.</param>
    /// <returns>
    ///     The pairs in tree order, with resolved keys (a <see cref="PdfString"/> or a <see cref="PdfName"/>) and values
    ///     as written in the tree (so that a value is loaded only when it is used); empty when the tree is absent or its
    ///     root is not a dictionary.
    /// </returns>
    /// <exception cref="ArgumentNullException">Thrown when <paramref name="resolver"/> is null.</exception>
    /// <exception cref="ObjectDisposedException">Thrown when the resolver's document has been disposed.</exception>
    internal static IReadOnlyList<(PdfObject Key, PdfObject Value)> ReadAll(PdfObject? root, IPdfObjectResolver resolver, out Cutoffs cutoff) =>
        ReadAll(root, resolver, MaxNodes, out cutoff);

    /// <summary>
    ///     Reads every key and value pair of a name tree, reading at most a given number of tree entries.
    /// </summary>
    /// <remarks>
    ///     The overload behind <see cref="ReadAll(PdfObject?, IPdfObjectResolver, out Cutoffs)"/>, which passes
    ///     <see cref="MaxNodes"/>; tests pass small budgets to prove the bound without building huge trees.
    /// </remarks>
    /// <param name="root">The root node of the tree, or a reference to it; may be null when the tree is absent.</param>
    /// <param name="resolver">The resolver for indirect nodes and keys; must not be null.</param>
    /// <param name="maxNodes">The largest number of tree entries (the root, each kid entry, and each pair) read; at least 1.</param>
    /// <param name="cutoff">Set to the reasons, if any, for which the read ended before the whole tree was read.</param>
    /// <param name="cancellationToken">
    ///     A token polled while the tree is read (once per kid entry and every 256 pairs of a leaf); the default token
    ///     never cancels.
    /// </param>
    /// <returns>The pairs in tree order, values unresolved.</returns>
    /// <exception cref="ArgumentNullException">Thrown when <paramref name="resolver"/> is null.</exception>
    /// <exception cref="ArgumentOutOfRangeException">Thrown when <paramref name="maxNodes"/> is less than 1.</exception>
    /// <exception cref="ObjectDisposedException">Thrown when the resolver's document has been disposed.</exception>
    /// <exception cref="OperationCanceledException">Thrown when the token is cancelled.</exception>
    internal static IReadOnlyList<(PdfObject Key, PdfObject Value)> ReadAll(
        PdfObject? root,
        IPdfObjectResolver resolver,
        int maxNodes,
        out Cutoffs cutoff,
        CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        ArgumentNullException.ThrowIfNull(resolver);
        ArgumentOutOfRangeException.ThrowIfLessThan(maxNodes, 1);
        cutoff = Cutoffs.None;
        var entries = new List<(PdfObject Key, PdfObject Value)>();

        // The root itself must be a dictionary; a damaged root means there is no tree
        if (TryResolve(root, resolver) is not PdfDictionary rootNode)
        {
            return entries;
        }

        // The root costs one entry and contributes its own pairs (a root holding pairs itself); maxNodes is at least 1
        var budget = maxNodes - 1;
        var visited = new HashSet<PdfDictionary>(ReferenceEqualityComparer.Instance) { rootNode };
        var cutNodes = new HashSet<PdfDictionary>(ReferenceEqualityComparer.Instance);
        if (!ReadLeaf(rootNode, resolver, entries, ref budget, cancellationToken))
        {
            cutoff = Cutoffs.Entries;
            return entries;
        }

        // Depth first in kid order over lazy frames: one frame per level, never one stack slot per kid entry
        var stack = new Stack<KidsFrame>();
        if (KidsFrame.Of(rootNode, 0, resolver) is { } rootFrame)
        {
            stack.Push(rootFrame);
        }

        while (stack.Count > 0)
        {
            // A frame whose entries are done ends its node
            var frame = stack.Peek();
            if (frame.Next >= frame.Kids.Count)
            {
                stack.Pop();
                continue;
            }

            // Every kid entry costs one unit before it is resolved, so duplicates and entries that are not
            // dictionaries count against the budget too
            cancellationToken.ThrowIfCancellationRequested();
            if (budget-- <= 0)
            {
                cutoff |= Cutoffs.Entries;
                break;
            }

            var raw = frame.Kids[frame.Next++];
            if (TryResolve(raw, resolver) is not PdfDictionary kid || visited.Contains(kid))
            {
                continue;
            }

            // A node whose kids lie beyond the depth limit is not read from here, and is not marked as read: the same
            // node reached by a shorter path later in /Kids is then read in full, so the result does not depend on
            // the order of the kids
            if (KidsFrame.IsCutOff(kid, frame.Depth, resolver))
            {
                cutNodes.Add(kid);
                continue;
            }

            visited.Add(kid);

            // A leaf contributes its pairs (the budget may end it part way); an intermediate node's kids come next
            if (!ReadLeaf(kid, resolver, entries, ref budget, cancellationToken))
            {
                cutoff |= Cutoffs.Entries;
                break;
            }

            if (KidsFrame.Of(kid, frame.Depth, resolver) is { } kidFrame)
            {
                stack.Push(kidFrame);
            }
        }

        // A node cut off at the depth limit counts only if no shorter path read it in full, so that the report, like
        // the result, does not depend on the order of the kids
        if (cutNodes.Any(node => !visited.Contains(node)))
        {
            cutoff |= Cutoffs.Depth;
        }

        return entries;
    }

    /// <summary>
    ///     Adds the pairs of a node's <c>/Names</c> array to the list.
    /// </summary>
    /// <remarks>
    ///     Pairs whose key (after resolving) is neither a string nor a name are skipped; an odd last element is
    ///     ignored; a key that is already in the list is kept again, in order.
    /// </remarks>
    /// <param name="node">The node.</param>
    /// <param name="resolver">The resolver.</param>
    /// <param name="entries">The list being filled.</param>
    /// <param name="budget">The remaining entry budget, reduced by one per pair read.</param>
    /// <param name="cancellationToken">The token polled every 256 pairs.</param>
    /// <returns><see langword="false"/> when the budget ran out before all pairs were read.</returns>
    /// <exception cref="ObjectDisposedException">Thrown when the resolver's document has been disposed.</exception>
    /// <exception cref="OperationCanceledException">Thrown when the token is cancelled.</exception>
    private static bool ReadLeaf(
        PdfDictionary node,
        IPdfObjectResolver resolver,
        List<(PdfObject Key, PdfObject Value)> entries,
        ref int budget,
        CancellationToken cancellationToken)
    {
        if (TryResolve(node.Get(NamesKey), resolver) is not PdfArray names)
        {
            return true;
        }

        for (var index = 0; index + 1 < names.Count; index += 2)
        {
            // Poll every 256 pairs (index advances by two)
            if ((index & 0x1FF) == 0)
            {
                cancellationToken.ThrowIfCancellationRequested();
            }

            if (budget-- <= 0)
            {
                return false;
            }

            if (TryResolve(names[index], resolver) is { } key and (PdfString or PdfName))
            {
                entries.Add((key, names[index + 1]));
            }
        }

        return true;
    }

    /// <summary>
    ///     Searches a tree depth first, in kid order.
    /// </summary>
    /// <remarks>
    ///     The <c>/Kids</c> arrays are walked lazily with one <see cref="KidsFrame"/> per level, and each kid entry is
    ///     charged to the budget before it is resolved, so a huge <c>/Kids</c> array (for example one reference repeated
    ///     millions of times) costs at most the remaining budget in time and one frame in memory. A kid entry that is
    ///     not a dictionary, is already visited, or is excluded by its limits has still cost its unit. The
    ///     <c>/Names</c> pairs of the root and of each node visited are charged too, one unit per pair, so many
    ///     distinct leaves sharing one huge <c>/Names</c> array pay for every pair they scan; when the budget runs out
    ///     during a scan the search ends.
    /// </remarks>
    /// <param name="root">The root node.</param>
    /// <param name="key">The key.</param>
    /// <param name="resolver">The resolver.</param>
    /// <param name="useLimits">Whether children whose valid limits exclude the key are skipped.</param>
    /// <param name="budget">
    ///     The entry budget shared by both passes (the root, each kid entry, and each <c>/Names</c> pair cost one unit).
    /// </param>
    /// <param name="pruned">Set when a child was skipped because of its limits.</param>
    /// <returns>
    ///     The value found, or <see langword="null"/> when the key is not found or the budget is spent first.
    /// </returns>
    /// <exception cref="ObjectDisposedException">Thrown when the resolver's document has been disposed.</exception>
    private static PdfObject? Search(
        PdfDictionary root,
        byte[] key,
        IPdfObjectResolver resolver,
        bool useLimits,
        SearchBudget budget,
        out bool pruned)
    {
        pruned = false;

        // The root costs one entry and answers directly when it holds the key itself
        if (!budget.TryCharge())
        {
            return null;
        }

        // Its pairs are charged too; a budget spent on them ends the search
        var visited = new HashSet<PdfDictionary>(ReferenceEqualityComparer.Instance) { root };
        var stack = new Stack<KidsFrame>();
        if (SearchNode(root, 0, key, resolver, budget, stack, out var rootValue))
        {
            return rootValue;
        }

        // Depth first in kid order over lazy frames: one frame per level, never one stack slot per kid entry
        while (stack.Count > 0)
        {
            // A frame whose entries are done ends its node
            var frame = stack.Peek();
            if (frame.Next >= frame.Kids.Count)
            {
                stack.Pop();
                continue;
            }

            // Every kid entry costs one unit before it is resolved, so duplicates, entries that are not dictionaries,
            // and kids excluded by their limits all count against the budget
            if (!budget.TryCharge())
            {
                return null;
            }

            var raw = frame.Kids[frame.Next++];
            if (TryResolve(raw, resolver) is not PdfDictionary kid || visited.Contains(kid))
            {
                continue;
            }

            if (useLimits && Excludes(kid, key, resolver))
            {
                pruned = true;
                continue;
            }

            // A node whose kids lie beyond the depth limit has only its own pairs searched, and is not marked as
            // visited: the same node reached by a shorter path later in /Kids is then searched in full, so the
            // answer does not depend on the order of the kids (the budget bounds any repeated visit)
            if (!KidsFrame.IsCutOff(kid, frame.Depth, resolver))
            {
                visited.Add(kid);
            }

            if (SearchNode(kid, frame.Depth, key, resolver, budget, stack, out var value))
            {
                return value;
            }
        }

        return null;
    }

    /// <summary>
    ///     Looks for the key in a node's own pairs and, when it is not there, queues the node's kids for the walk.
    /// </summary>
    /// <remarks>
    ///     A leaf answers directly, or ends the search when its pairs spend the budget; an intermediate node's kids are
    ///     searched next, in order.
    /// </remarks>
    /// <param name="node">The node.</param>
    /// <param name="depth">The depth of the node's parent frame, from which the kids' depth is derived.</param>
    /// <param name="key">The key.</param>
    /// <param name="resolver">The resolver.</param>
    /// <param name="budget">The entry budget, charged one unit per pair scanned.</param>
    /// <param name="stack">The walk stack, which receives the frame of the node's kids when it has any.</param>
    /// <param name="value">Receives the resolved value when the search ends here; otherwise <see langword="null"/>.</param>
    /// <returns>
    ///     <see langword="true"/> when the search is over (the key was found or the budget is spent);
    ///     <see langword="false"/> when it continues with the kids.
    /// </returns>
    /// <exception cref="ObjectDisposedException">Thrown when the resolver's document has been disposed.</exception>
    private static bool SearchNode(
        PdfDictionary node,
        int depth,
        byte[] key,
        IPdfObjectResolver resolver,
        SearchBudget budget,
        Stack<KidsFrame> stack,
        out PdfObject? value)
    {
        value = FindInLeaf(node, key, resolver, budget, out var exhausted);
        if (value is not null || exhausted)
        {
            return true;
        }

        if (KidsFrame.Of(node, depth, resolver) is { } kidFrame)
        {
            stack.Push(kidFrame);
        }

        return false;
    }

    /// <summary>
    ///     Looks for the key among the pairs of a node's <c>/Names</c> array.
    /// </summary>
    /// <remarks>
    ///     Pairs whose key is neither a string nor a name are skipped; an odd last element is ignored. Each pair is
    ///     charged one unit of the budget before its key is resolved, as <see cref="NumberTreeReader"/> charges its
    ///     pairs, so a huge <c>/Names</c> array, even one shared by many distinct leaves, costs at most the remaining
    ///     budget.
    /// </remarks>
    /// <param name="node">The node.</param>
    /// <param name="key">The key.</param>
    /// <param name="resolver">The resolver.</param>
    /// <param name="budget">The entry budget of the lookup, charged one unit per pair scanned.</param>
    /// <param name="exhausted">
    ///     Set when the budget was spent before the scan ended, in which case the lookup must stop; cleared otherwise.
    /// </param>
    /// <returns>
    ///     The resolved value, or <see langword="null"/> when the node has no such key or the budget is spent before
    ///     it is reached.
    /// </returns>
    /// <exception cref="ObjectDisposedException">Thrown when the resolver's document has been disposed.</exception>
    private static PdfObject? FindInLeaf(
        PdfDictionary node,
        byte[] key,
        IPdfObjectResolver resolver,
        SearchBudget budget,
        out bool exhausted)
    {
        exhausted = false;
        if (TryResolve(node.Get(NamesKey), resolver) is not PdfArray names)
        {
            return null;
        }

        for (var index = 0; index + 1 < names.Count; index += 2)
        {
            // Every pair costs one unit before its key is resolved, so a shared huge array is never scanned for free
            if (!budget.TryCharge())
            {
                exhausted = true;
                return null;
            }

            if (KeyBytes(TryResolve(names[index], resolver)) is { } candidate && candidate.Span.SequenceEqual(key))
            {
                return TryResolve(names[index + 1], resolver);
            }
        }

        return null;
    }

    /// <summary>
    ///     Determines whether a child's limits are valid and exclude the key.
    /// </summary>
    /// <param name="kid">The child node.</param>
    /// <param name="key">The key.</param>
    /// <param name="resolver">The resolver.</param>
    /// <returns>
    ///     <see langword="true"/> when <c>/Limits</c> is an array of two string or name keys and the key falls outside
    ///     them; <see langword="false"/> when the key is within them or the limits are missing or invalid.
    /// </returns>
    /// <exception cref="ObjectDisposedException">Thrown when the resolver's document has been disposed.</exception>
    private static bool Excludes(PdfDictionary kid, byte[] key, IPdfObjectResolver resolver)
    {
        if (TryResolve(kid.Get(LimitsKey), resolver) is not PdfArray { Count: 2 } limits ||
            KeyBytes(TryResolve(limits[0], resolver)) is not { } least ||
            KeyBytes(TryResolve(limits[1], resolver)) is not { } greatest)
        {
            return false;
        }

        var span = key.AsSpan();
        return span.SequenceCompareTo(least.Span) < 0 || span.SequenceCompareTo(greatest.Span) > 0;
    }

    /// <summary>
    ///     Gets the bytes of a key: a string's bytes, or a name's bytes for trees written with name keys.
    /// </summary>
    /// <param name="value">The resolved key.</param>
    /// <returns>The bytes, or <see langword="null"/> when the value is neither a string nor a name.</returns>
    private static ReadOnlyMemory<byte>? KeyBytes(PdfObject? value) => value switch
    {
        PdfString text => text.Bytes,
        PdfName name => name.Bytes,
        _ => null,
    };

    /// <summary>
    ///     Resolves a value, treating a value that cannot be loaded as absent.
    /// </summary>
    /// <remarks>
    ///     The tolerant resolution shared by the readers of document structure (name trees, annotations, actions, and
    ///     destinations), which skip damaged parts instead of failing: a <see cref="PdfException"/> while loading
    ///     becomes <see langword="null"/>, while <see cref="ObjectDisposedException"/> still propagates.
    /// </remarks>
    /// <param name="value">The value; may be null.</param>
    /// <param name="resolver">The resolver.</param>
    /// <returns>The resolved value, or <see langword="null"/> when it cannot be loaded.</returns>
    /// <exception cref="ObjectDisposedException">Thrown when the resolver's document has been disposed.</exception>
    internal static PdfObject? TryResolve(PdfObject? value, IPdfObjectResolver resolver)
    {
        try
        {
            return resolver.Resolve(value);
        }
        catch (PdfException)
        {
            // A damaged node, key, or value is skipped like a missing one
            return null;
        }
    }

    /// <summary>
    ///     The count of tree entries (the root, each kid entry, and each <c>/Names</c> pair) examined by one lookup,
    ///     shared by its passes, and its limit.
    /// </summary>
    /// <param name="limit">The largest number of entries the lookup may examine.</param>
    private sealed class SearchBudget(int limit)
    {
        /// <summary>
        ///     Gets the largest number of entries the lookup may examine.
        /// </summary>
        public int Limit { get; } = limit;

        /// <summary>
        ///     Gets the number of entries examined so far.
        /// </summary>
        public int Visited { get; private set; }

        /// <summary>
        ///     Charges one entry to the budget before it is examined.
        /// </summary>
        /// <returns>
        ///     <see langword="true"/> when the budget had an entry left (now used); <see langword="false"/> when it is
        ///     spent, in which case the lookup must stop.
        /// </returns>
        public bool TryCharge()
        {
            if (Visited >= Limit)
            {
                return false;
            }

            Visited++;
            return true;
        }
    }

    /// <summary>
    ///     One level of a lazy walk over a name or number tree: the <c>/Kids</c> array of a node and the position of
    ///     its next kid entry.
    /// </summary>
    /// <remarks>
    ///     Shared by <see cref="NameTreeReader"/> and <see cref="NumberTreeReader"/> so that both walk <c>/Kids</c>
    ///     arrays the same way: the entries are read one at a time, each charged to the walker's budget before it is
    ///     resolved, instead of every entry being resolved and pushed first. A walk holds at most one frame per level,
    ///     so at most <see cref="MaxDepth"/> frames, however long the arrays are. Not thread-safe; owned by one walk.
    /// </remarks>
    /// <param name="kids">The resolved <c>/Kids</c> array.</param>
    /// <param name="depth">The level below the root of the kids in the array (1 for the kids of the root).</param>
    internal sealed class KidsFrame(PdfArray kids, int depth)
    {
        /// <summary>
        ///     Gets the resolved <c>/Kids</c> array.
        /// </summary>
        public PdfArray Kids { get; } = kids;

        /// <summary>
        ///     Gets the level below the root of the kids in the array (1 for the kids of the root).
        /// </summary>
        public int Depth { get; } = depth;

        /// <summary>
        ///     Gets or sets the index of the next kid entry to read.
        /// </summary>
        public int Next { get; set; }

        /// <summary>
        ///     Creates the frame of a node's kids, when the node has kids within the depth limit.
        /// </summary>
        /// <param name="node">The node.</param>
        /// <param name="depth">The level of the node below the root (0 for the root).</param>
        /// <param name="resolver">The resolver for an indirect <c>/Kids</c> array.</param>
        /// <returns>
        ///     The frame; <see langword="null"/> when the node is at <see cref="MaxDepth"/> or deeper (its kids are
        ///     ignored), or its <c>/Kids</c> is missing, cannot be loaded, or is not an array.
        /// </returns>
        /// <exception cref="ObjectDisposedException">Thrown when the resolver's document has been disposed.</exception>
        public static KidsFrame? Of(PdfDictionary node, int depth, IPdfObjectResolver resolver) =>
            depth < MaxDepth && TryResolve(node.Get(PdfNames.Kids), resolver) is PdfArray kids ? new KidsFrame(kids, depth + 1) : null;

        /// <summary>
        ///     Determines whether a node's kids are ignored only because the node is at <see cref="MaxDepth"/> or deeper.
        /// </summary>
        /// <param name="node">The node.</param>
        /// <param name="depth">The level of the node below the root (0 for the root).</param>
        /// <param name="resolver">The resolver for an indirect <c>/Kids</c> array.</param>
        /// <returns>
        ///     <see langword="true"/> when the node is at <see cref="MaxDepth"/> or deeper and has a non-empty
        ///     <c>/Kids</c> array that <see cref="Of"/> therefore refused; otherwise <see langword="false"/>.
        /// </returns>
        /// <exception cref="ObjectDisposedException">Thrown when the resolver's document has been disposed.</exception>
        public static bool IsCutOff(PdfDictionary node, int depth, IPdfObjectResolver resolver) =>
            depth >= MaxDepth && TryResolve(node.Get(PdfNames.Kids), resolver) is PdfArray { Count: > 0 };
    }
}
