using DemaConsulting.PdfKit.Objects;

namespace DemaConsulting.PdfKit;

/// <summary>
///     Writes the key and value pairs of a PDF number tree or name tree as a balanced tree of small nodes, such as the
///     parent tree and the ID tree of a tagged document.
/// </summary>
/// <remarks>
///     <para>
///         A tree of at most <see cref="NodeSize"/> pairs is a single root node holding <c>/Nums</c> or <c>/Names</c>
///         (ISO 32000-2 §7.9.6 and §7.9.7). A larger tree is written bottom up: the pairs are split into leaf nodes of
///         <see cref="NodeSize"/> pairs, each with its <c>/Limits</c>, and the nodes of each level are grouped
///         <see cref="NodeSize"/> at a time under intermediate nodes (<c>/Kids</c> and <c>/Limits</c>) until one root
///         with <c>/Kids</c> and no limits remains. Every node except the root is therefore small, and the depth grows
///         only logarithmically, which stays far below the depth that <see cref="NumberTreeReader"/> follows.
///     </para>
///     <para>
///         Each node is handed to a callback that stores it as an indirect object and returns its reference, so that
///         the caller decides how objects are numbered; the nodes are produced in a fixed order (leaves first, then
///         each level above, the root last), which lets a caller that writes the same tree again reuse the same
///         objects. The writer is stateless and thread-safe; the callback is called on the calling thread.
///     </para>
/// </remarks>
internal static class TreeWriter
{
    /// <summary>
    ///     The largest number of pairs in a leaf node and of kids in an intermediate or root node.
    /// </summary>
    internal const int NodeSize = 32;

    /// <summary>
    ///     The entry of a leaf node of a number tree.
    /// </summary>
    private static readonly PdfName NumsKey = new("Nums");

    /// <summary>
    ///     The entry of a leaf node of a name tree.
    /// </summary>
    private static readonly PdfName NamesKey = new("Names");

    /// <summary>
    ///     The limits entry of every node except the root.
    /// </summary>
    private static readonly PdfName LimitsKey = new("Limits");

    /// <summary>
    ///     Writes a number tree.
    /// </summary>
    /// <param name="pairs">The pairs, with strictly ascending keys; must not be null.</param>
    /// <param name="addNode">Stores a node as an indirect object and returns its reference; must not be null.</param>
    /// <returns>The reference of the root node; a tree without pairs is a root with an empty <c>/Nums</c> array.</returns>
    /// <exception cref="ArgumentNullException">Thrown when an argument is null.</exception>
    /// <exception cref="ArgumentException">Thrown when the keys are not strictly ascending.</exception>
    internal static PdfReference WriteNumberTree(
        IReadOnlyList<KeyValuePair<long, PdfObject>> pairs,
        Func<PdfDictionary, PdfReference> addNode)
    {
        ArgumentNullException.ThrowIfNull(pairs);
        ArgumentNullException.ThrowIfNull(addNode);
        for (var index = 1; index < pairs.Count; index++)
        {
            if (pairs[index].Key <= pairs[index - 1].Key)
            {
                throw new ArgumentException("The number tree keys must be strictly ascending.", nameof(pairs));
            }
        }

        return Write(
            [.. pairs.Select(pair => new TreePair(new PdfInteger(pair.Key), pair.Value))],
            NumsKey,
            addNode);
    }

    /// <summary>
    ///     Writes a name tree.
    /// </summary>
    /// <param name="pairs">The pairs, with keys in strictly ascending byte order; must not be null.</param>
    /// <param name="addNode">Stores a node as an indirect object and returns its reference; must not be null.</param>
    /// <returns>The reference of the root node; a tree without pairs is a root with an empty <c>/Names</c> array.</returns>
    /// <exception cref="ArgumentNullException">Thrown when an argument is null.</exception>
    /// <exception cref="ArgumentException">Thrown when the keys are not in strictly ascending byte order.</exception>
    internal static PdfReference WriteNameTree(
        IReadOnlyList<KeyValuePair<byte[], PdfObject>> pairs,
        Func<PdfDictionary, PdfReference> addNode)
    {
        ArgumentNullException.ThrowIfNull(pairs);
        ArgumentNullException.ThrowIfNull(addNode);
        for (var index = 1; index < pairs.Count; index++)
        {
            if (pairs[index].Key.AsSpan().SequenceCompareTo(pairs[index - 1].Key) <= 0)
            {
                throw new ArgumentException("The name tree keys must be in strictly ascending byte order.", nameof(pairs));
            }
        }

        return Write(
            [.. pairs.Select(pair => new TreePair(new PdfString(pair.Key), pair.Value))],
            NamesKey,
            addNode);
    }

    /// <summary>
    ///     Writes the tree for the pairs of either kind.
    /// </summary>
    /// <param name="pairs">The checked pairs.</param>
    /// <param name="leafKey">The entry that holds the pairs of a leaf.</param>
    /// <param name="addNode">Stores a node and returns its reference.</param>
    /// <returns>The reference of the root.</returns>
    private static PdfReference Write(IReadOnlyList<TreePair> pairs, PdfName leafKey, Func<PdfDictionary, PdfReference> addNode)
    {
        // One node holds a small tree: it is the root, so it has no limits
        if (pairs.Count <= NodeSize)
        {
            return addNode(new PdfDictionary { [leafKey] = Flatten(pairs, 0, pairs.Count) });
        }

        // Leaves first, then each level of nodes above them
        var level = new List<TreeNode>();
        for (var start = 0; start < pairs.Count; start += NodeSize)
        {
            var count = Math.Min(NodeSize, pairs.Count - start);
            var limits = new PdfArray([pairs[start].Key, pairs[start + count - 1].Key]);
            var reference = addNode(new PdfDictionary { [LimitsKey] = limits, [leafKey] = Flatten(pairs, start, count) });
            level.Add(new TreeNode(reference, pairs[start].Key, pairs[start + count - 1].Key));
        }

        while (level.Count > NodeSize)
        {
            var parents = new List<TreeNode>();
            for (var start = 0; start < level.Count; start += NodeSize)
            {
                var count = Math.Min(NodeSize, level.Count - start);
                var group = level.GetRange(start, count);
                var limits = new PdfArray([group[0].Low, group[^1].High]);
                var reference = addNode(new PdfDictionary
                {
                    [LimitsKey] = limits,
                    [PdfNames.Kids] = new PdfArray(group.Select(node => (PdfObject)node.Reference)),
                });
                parents.Add(new TreeNode(reference, group[0].Low, group[^1].High));
            }

            level = parents;
        }

        return addNode(new PdfDictionary { [PdfNames.Kids] = new PdfArray(level.Select(node => (PdfObject)node.Reference)) });
    }

    /// <summary>
    ///     Flattens a run of pairs into the alternating key and value array of a leaf.
    /// </summary>
    /// <param name="pairs">The pairs.</param>
    /// <param name="start">The index of the first pair.</param>
    /// <param name="count">The number of pairs.</param>
    /// <returns>The array.</returns>
    private static PdfArray Flatten(IReadOnlyList<TreePair> pairs, int start, int count)
    {
        var array = new PdfArray();
        for (var index = start; index < start + count; index++)
        {
            array.Add(pairs[index].Key);
            array.Add(pairs[index].Value);
        }

        return array;
    }

    /// <summary>
    ///     A pair of a tree.
    /// </summary>
    /// <param name="Key">The key as an object.</param>
    /// <param name="Value">The value.</param>
    private sealed record TreePair(PdfObject Key, PdfObject Value);

    /// <summary>
    ///     A written node and the lowest and highest keys below it.
    /// </summary>
    /// <param name="Reference">The node.</param>
    /// <param name="Low">The lowest key.</param>
    /// <param name="High">The highest key.</param>
    private sealed record TreeNode(PdfReference Reference, PdfObject Low, PdfObject High);
}
