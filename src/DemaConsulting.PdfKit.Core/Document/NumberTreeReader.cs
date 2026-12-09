using DemaConsulting.PdfKit.Objects;

namespace DemaConsulting.PdfKit;

/// <summary>
///     Reads the key and value pairs of a PDF number tree, such as the parent tree of a tagged document.
/// </summary>
/// <remarks>
///     <para>
///         A number tree (ISO 32000-2 §7.9.7) maps integer keys to values. Its root and intermediate nodes have
///         <c>/Kids</c> arrays of child nodes; leaf nodes (and a root without kids) have
///         <c>/Nums [key1 value1 key2 value2 …]</c> arrays. It is the integer-keyed sibling of the name tree read by
///         <see cref="NameTreeReader"/>.
///     </para>
///     <para>
///         The whole tree is read once into a map instead of being searched key by key, because its callers look up
///         many keys (one per page, form, and annotation of a document): a key-by-key search of a damaged tree whose
///         <c>/Limits</c> are wrong would cost the whole tree for every key, while one read costs it once. The
///         <c>/Limits</c> entries are therefore not needed and are ignored, so wrong limits cannot hide a key.
///     </para>
///     <para>
///         Real files are often damaged and hostile files are built to exhaust readers: every node is read at most
///         once (shared nodes and cycles end), the tree is followed at most <see cref="MaxDepth"/> levels below the
///         root, and at most <see cref="MaxNodes"/> nodes and pairs are read in total. Nodes, keys, and values that
///         cannot be loaded, and keys that are not integers, are skipped. When a key occurs twice, the first pair in
///         kid order wins. The read uses an explicit stack, not recursion.
///     </para>
///     <para>
///         The reader is stateless and thread-safe; the resolver it is given must be safe for the calling thread.
///     </para>
/// </remarks>
internal static class NumberTreeReader
{
    /// <summary>
    ///     The deepest level below the root that is read; nodes deeper than this are ignored.
    /// </summary>
    internal const int MaxDepth = 32;

    /// <summary>
    ///     The largest number of nodes and pairs read from one tree.
    /// </summary>
    internal const int MaxNodes = 1_048_576;

    /// <summary>
    ///     The name of the leaf entry holding the key and value pairs.
    /// </summary>
    private static readonly PdfName NumsKey = new("Nums");

    /// <summary>
    ///     Reads every key and value pair of a number tree.
    /// </summary>
    /// <param name="root">The root node of the tree, or a reference to it; may be null when the tree is absent.</param>
    /// <param name="resolver">The resolver for indirect nodes and keys; must not be null.</param>
    /// <param name="isTruncated">Set when the node budget ended the read before the whole tree was read.</param>
    /// <returns>
    ///     The pairs by key, values unresolved (as written in the tree, so that a value is loaded only when it is
    ///     looked up); empty when the tree is absent or its root is not a dictionary.
    /// </returns>
    /// <exception cref="ArgumentNullException">Thrown when <paramref name="resolver"/> is null.</exception>
    /// <exception cref="ObjectDisposedException">Thrown when the resolver's document has been disposed.</exception>
    internal static IReadOnlyDictionary<long, PdfObject> ReadAll(PdfObject? root, IPdfObjectResolver resolver, out bool isTruncated) =>
        ReadAll(root, resolver, MaxNodes, out isTruncated);

    /// <summary>
    ///     Reads every key and value pair of a number tree, reading at most a given number of nodes and pairs.
    /// </summary>
    /// <remarks>
    ///     The overload behind <see cref="ReadAll(PdfObject?, IPdfObjectResolver, out bool)"/>, which passes
    ///     <see cref="MaxNodes"/>; callers with their own limit, and tests proving the bound without building huge
    ///     trees, pass a smaller budget.
    /// </remarks>
    /// <param name="root">The root node of the tree, or a reference to it; may be null when the tree is absent.</param>
    /// <param name="resolver">The resolver for indirect nodes and keys; must not be null.</param>
    /// <param name="maxNodes">The largest number of nodes and pairs read; at least 1.</param>
    /// <param name="isTruncated">Set when the budget ended the read before the whole tree was read.</param>
    /// <returns>The pairs by key, values unresolved.</returns>
    /// <exception cref="ArgumentNullException">Thrown when <paramref name="resolver"/> is null.</exception>
    /// <exception cref="ArgumentOutOfRangeException">Thrown when <paramref name="maxNodes"/> is less than 1.</exception>
    /// <exception cref="ObjectDisposedException">Thrown when the resolver's document has been disposed.</exception>
    internal static IReadOnlyDictionary<long, PdfObject> ReadAll(
        PdfObject? root,
        IPdfObjectResolver resolver,
        int maxNodes,
        out bool isTruncated)
    {
        ArgumentNullException.ThrowIfNull(resolver);
        ArgumentOutOfRangeException.ThrowIfLessThan(maxNodes, 1);
        isTruncated = false;
        var entries = new Dictionary<long, PdfObject>();

        // The root itself must be a dictionary; a damaged root means there is no tree
        if (NameTreeReader.TryResolve(root, resolver) is not PdfDictionary rootNode)
        {
            return entries;
        }

        // Depth first in kid order, each node once, within the depth and the shared node-and-pair budget
        var visited = new HashSet<PdfDictionary>(ReferenceEqualityComparer.Instance);
        var stack = new Stack<(PdfDictionary Node, int Depth)>();
        stack.Push((rootNode, 0));
        var budget = maxNodes;
        while (stack.Count > 0)
        {
            var (node, depth) = stack.Pop();
            if (!visited.Add(node))
            {
                continue;
            }

            if (budget-- <= 0)
            {
                isTruncated = true;
                break;
            }

            // A leaf (or a root holding pairs itself) contributes its pairs; the budget may end it part way
            if (!ReadLeaf(node, resolver, entries, ref budget))
            {
                isTruncated = true;
                break;
            }

            // Children are pushed in reverse so they are read in kid order
            if (depth < MaxDepth && NameTreeReader.TryResolve(node.Get(PdfName.Kids), resolver) is PdfArray kids)
            {
                for (var index = kids.Count - 1; index >= 0; index--)
                {
                    if (NameTreeReader.TryResolve(kids[index], resolver) is PdfDictionary kid)
                    {
                        stack.Push((kid, depth + 1));
                    }
                }
            }
        }

        return entries;
    }

    /// <summary>
    ///     Adds the pairs of a node's <c>/Nums</c> array to the map.
    /// </summary>
    /// <remarks>
    ///     Pairs whose key is not an integer (after resolving) are skipped; an odd last element is ignored; a key
    ///     already in the map keeps its first value.
    /// </remarks>
    /// <param name="node">The node.</param>
    /// <param name="resolver">The resolver.</param>
    /// <param name="entries">The map being filled.</param>
    /// <param name="budget">The remaining node-and-pair budget, reduced by one per pair read.</param>
    /// <returns><see langword="false"/> when the budget ran out before all pairs were read.</returns>
    /// <exception cref="ObjectDisposedException">Thrown when the resolver's document has been disposed.</exception>
    private static bool ReadLeaf(PdfDictionary node, IPdfObjectResolver resolver, Dictionary<long, PdfObject> entries, ref int budget)
    {
        if (NameTreeReader.TryResolve(node.Get(NumsKey), resolver) is not PdfArray nums)
        {
            return true;
        }

        for (var index = 0; index + 1 < nums.Count; index += 2)
        {
            if (budget-- <= 0)
            {
                return false;
            }

            if (NameTreeReader.TryResolve(nums[index], resolver) is PdfInteger key)
            {
                entries.TryAdd(key.Value, nums[index + 1]);
            }
        }

        return true;
    }
}
