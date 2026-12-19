using DemaConsulting.PdfKit.Objects;

namespace DemaConsulting.PdfKit;

/// <summary>
///     Adds entries to one of the name trees of the catalog's names dictionary (<c>/Dests</c> or
///     <c>/EmbeddedFiles</c>), keeping the entries the tree already has.
/// </summary>
/// <remarks>
///     <para>
///         The tree is read in full with <see cref="NameTreeReader"/>, the entries to add replace the entries with the
///         same key, and the merged entries are written as a new tree with <see cref="TreeWriter"/>: a single node for
///         a small tree and a balanced tree of <see cref="TreeWriter.NodeSize"/>-sized nodes (<c>/Kids</c> and
///         <c>/Limits</c>) for a larger one, with the keys in strictly ascending byte order as ISO 32000-2 §7.9.6
///         requires. The new root replaces the tree's entry in the names dictionary, which is created when the catalog
///         has none; the nodes of an earlier tree of the document stay where they are, unreferenced, and a full save
///         drops them. The nodes this editor wrote earlier are reused by later writes (see <see cref="TreeNodePool"/>).
///         Not thread-safe, like the document it edits.
///     </para>
/// </remarks>
/// <param name="document">The document whose catalog holds the tree; must not be null.</param>
/// <param name="treeKey">The key of the tree in the names dictionary, for example <c>Dests</c>; must not be null.</param>
/// <param name="pool">The pool that stores the nodes; must not be null.</param>
internal sealed class NameTreeEditor(PdfDocument document, PdfName treeKey, TreeNodePool pool)
{
    /// <summary>
    ///     The catalog entry of the names dictionary.
    /// </summary>
    private static readonly PdfName NamesKey = new("Names");

    /// <summary>
    ///     Orders the keys of a name tree: byte by byte, a shorter key before a longer one it begins.
    /// </summary>
    private static readonly Comparer<byte[]> KeyOrder = Comparer<byte[]>.Create((left, right) => left.AsSpan().SequenceCompareTo(right));

    /// <summary>
    ///     Merges entries into the tree and writes it.
    /// </summary>
    /// <param name="additions">The entries to add, each replacing an existing entry with the same key; must not be null.</param>
    /// <exception cref="ArgumentNullException">Thrown when <paramref name="additions"/> is null.</exception>
    /// <exception cref="ObjectDisposedException">Thrown when the document has been disposed.</exception>
    /// <exception cref="InvalidOperationException">
    ///     Thrown when the existing tree is too large to merge (see <see cref="NameTreeReader.MaxNodes"/>) or no object
    ///     number is left for a node.
    /// </exception>
    /// <exception cref="PdfFormatException">Thrown when the catalog cannot be loaded.</exception>
    internal void Write(IEnumerable<KeyValuePair<byte[], PdfObject>> additions)
    {
        ArgumentNullException.ThrowIfNull(additions);
        var catalog = document.Catalog;
        if (document.Resolve(catalog.Get(NamesKey)) is not PdfDictionary names)
        {
            names = [];
            catalog[NamesKey] = names;
        }

        // The tree's existing entries first, so that the new ones replace those with the same key
        var merged = new SortedDictionary<byte[], PdfObject>(KeyOrder);
        var existing = NameTreeReader.ReadAll(names.Get(treeKey), document, out var cutoff);
        if (cutoff != NameTreeReader.Cutoffs.None)
        {
            throw new InvalidOperationException($"The existing /{treeKey.Value} name tree is too large to merge.");
        }

        foreach (var (key, value) in existing)
        {
            if (KeyBytes(key) is { } bytes)
            {
                merged[bytes] = value;
            }
        }

        foreach (var pair in additions)
        {
            merged[pair.Key] = pair.Value;
        }

        pool.Begin();
        names[treeKey] = TreeWriter.WriteNameTree([.. merged], pool.Node);
        pool.Retire();
    }

    /// <summary>
    ///     Gets the bytes of a name tree key.
    /// </summary>
    /// <param name="key">The resolved key: a string or a name.</param>
    /// <returns>The bytes, or <see langword="null"/> for any other object.</returns>
    private static byte[]? KeyBytes(PdfObject key) => key switch
    {
        PdfString text => text.Bytes.ToArray(),
        PdfName name => name.Bytes.ToArray(),
        _ => null,
    };
}
