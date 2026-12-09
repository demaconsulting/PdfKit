using DemaConsulting.PdfKit.Objects;

namespace DemaConsulting.PdfKit;

/// <summary>
///     Looks up a key in a PDF name tree, such as the named destinations of a document.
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
///         <see cref="MaxDepth"/> levels below the root, and at most <see cref="MaxNodes"/> nodes are visited in
///         total, so hostile trees cannot exhaust the stack or the time of the caller. A child that cannot be loaded
///         is skipped. The search uses an explicit stack, not recursion.
///     </para>
///     <para>
///         The reader is stateless and thread-safe; the resolver it is given must be safe for the calling thread.
///     </para>
/// </remarks>
internal static class NameTreeReader
{
    /// <summary>
    ///     The deepest level below the root that is searched; nodes deeper than this are ignored.
    /// </summary>
    internal const int MaxDepth = 32;

    /// <summary>
    ///     The largest number of nodes visited by one lookup, over both passes.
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
    ///     the tree is absent, has no such key, or the limits stop the search first.
    /// </returns>
    /// <exception cref="ArgumentNullException">Thrown when <paramref name="key"/> or <paramref name="resolver"/> is null.</exception>
    /// <exception cref="ObjectDisposedException">Thrown when the resolver's document has been disposed.</exception>
    internal static PdfObject? Find(PdfObject? root, byte[] key, IPdfObjectResolver resolver) =>
        Find(root, key, resolver, MaxNodes);

    /// <summary>
    ///     Finds the value of a key in a name tree, visiting at most a given number of nodes.
    /// </summary>
    /// <remarks>
    ///     The overload behind <see cref="Find(PdfObject?, byte[], IPdfObjectResolver)"/>, which passes
    ///     <see cref="MaxNodes"/>; tests pass small budgets to prove the bound without building huge trees.
    /// </remarks>
    /// <param name="root">The root node of the tree, or a reference to it; may be null when the tree is absent.</param>
    /// <param name="key">The key as bytes; must not be null.</param>
    /// <param name="resolver">The resolver for indirect nodes, keys, and values; must not be null.</param>
    /// <param name="maxNodes">The largest number of nodes visited over both passes; at least 1.</param>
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
    ///     Searches a tree depth first, in kid order.
    /// </summary>
    /// <param name="root">The root node.</param>
    /// <param name="key">The key.</param>
    /// <param name="resolver">The resolver.</param>
    /// <param name="useLimits">Whether children whose valid limits exclude the key are skipped.</param>
    /// <param name="budget">The node budget shared by both passes.</param>
    /// <param name="pruned">Set when a child was skipped because of its limits.</param>
    /// <returns>The value found, or <see langword="null"/>.</returns>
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
        var visited = new HashSet<PdfDictionary>(ReferenceEqualityComparer.Instance);
        var stack = new Stack<(PdfDictionary Node, int Depth)>();
        stack.Push((root, 0));
        while (stack.Count > 0 && budget.Visited < budget.Limit)
        {
            // Visit each node once, so shared nodes and cycles cost nothing more
            var (node, depth) = stack.Pop();
            if (!visited.Add(node))
            {
                continue;
            }

            budget.Visited++;

            // A leaf (or a root holding pairs itself) answers directly
            if (FindInLeaf(node, key, resolver) is { } value)
            {
                return value;
            }

            // Children are pushed in reverse so they are searched in kid order
            if (depth < MaxDepth && TryResolve(node.Get(PdfName.Kids), resolver) is PdfArray kids)
            {
                for (var index = kids.Count - 1; index >= 0; index--)
                {
                    if (TryResolve(kids[index], resolver) is not PdfDictionary kid)
                    {
                        continue;
                    }

                    if (useLimits && Excludes(kid, key, resolver))
                    {
                        pruned = true;
                        continue;
                    }

                    stack.Push((kid, depth + 1));
                }
            }
        }

        return null;
    }

    /// <summary>
    ///     Looks for the key among the pairs of a node's <c>/Names</c> array.
    /// </summary>
    /// <remarks>
    ///     Pairs whose key is neither a string nor a name are skipped; an odd last element is ignored.
    /// </remarks>
    /// <param name="node">The node.</param>
    /// <param name="key">The key.</param>
    /// <param name="resolver">The resolver.</param>
    /// <returns>The resolved value, or <see langword="null"/> when the node has no such key.</returns>
    /// <exception cref="ObjectDisposedException">Thrown when the resolver's document has been disposed.</exception>
    private static PdfObject? FindInLeaf(PdfDictionary node, byte[] key, IPdfObjectResolver resolver)
    {
        if (TryResolve(node.Get(NamesKey), resolver) is not PdfArray names)
        {
            return null;
        }

        for (var index = 0; index + 1 < names.Count; index += 2)
        {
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
    ///     The count of nodes visited by one lookup, shared by its passes, and its limit.
    /// </summary>
    /// <param name="limit">The largest number of nodes the lookup may visit.</param>
    private sealed class SearchBudget(int limit)
    {
        /// <summary>
        ///     Gets the largest number of nodes the lookup may visit.
        /// </summary>
        public int Limit { get; } = limit;

        /// <summary>
        ///     Gets or sets the number of nodes visited so far.
        /// </summary>
        public int Visited { get; set; }
    }
}
