using DemaConsulting.PdfKit.Objects;

namespace DemaConsulting.PdfKit;

/// <summary>
///     Registers named destinations in a document: names that stand for a page with a view, which outline items and
///     links lead to by name (ISO 32000-2 §12.3.2.4). Obtain it from <see cref="PdfDocument.NamedDestinationBuilder"/>.
/// </summary>
/// <remarks>
///     <para>
///         <b>Registering.</b> <see cref="Add(string, PdfDestinationTarget)"/> registers a name for an explicit
///         destination (a page with a view, see <see cref="PdfDestinationTarget"/>); <see cref="Set(string, PdfDestinationTarget)"/>
///         does the same and replaces a name that is already registered. The name is written as a text string
///         (PDFDocEncoding when every character fits, UTF-16BE otherwise), which is how <see cref="PdfDestination.Name"/>
///         reads it back. Use the name in <see cref="PdfDestinationTarget.Named(string)"/> for an outline item and in
///         <see cref="PdfPage.AddLinkAnnotation(PdfRectangle, PdfDestinationTarget, string?, IReadOnlyList{PdfQuadrilateral}?)"/>
///         for a link; a name may be used before it is registered.
///     </para>
///     <para>
///         <b>Writing.</b> The registrations are written into the catalog's <c>/Names /Dests</c> name tree when the
///         document is saved, or when a named destination is looked up (so that a link or outline item read from the
///         same document finds it). Existing names in the tree are kept, and a name registered here replaces an existing
///         one. The keys are written in strictly ascending byte order, as a single node for up to 32 names and
///         otherwise as a balanced tree of nodes of at most 32 names with <c>/Kids</c> and <c>/Limits</c>, and the
///         objects of an earlier write are reused by a later one. It works the same for a new document and for a
///         document opened for an incremental update, where only the new and changed objects are appended.
///     </para>
///     <para>
///         The legacy <c>/Dests</c> dictionary of the catalog (PDF 1.1) is left as it is. The builder is not thread-safe,
///         like the document it belongs to.
///     </para>
/// </remarks>
public sealed class PdfNamedDestinationBuilder
{
    /// <summary>
    ///     The document the names are registered in.
    /// </summary>
    private readonly PdfDocument _document;

    /// <summary>
    ///     Merges the names into the catalog's name tree.
    /// </summary>
    private readonly NameTreeEditor _editor;

    /// <summary>
    ///     The destination arrays registered through this builder, by name.
    /// </summary>
    private readonly Dictionary<string, PdfArray> _entries = new(StringComparer.Ordinal);

    /// <summary>
    ///     Whether names were registered since the tree was last written.
    /// </summary>
    private bool _changed;

    /// <summary>
    ///     Initializes a new instance of the <see cref="PdfNamedDestinationBuilder"/> class.
    /// </summary>
    /// <param name="document">The document the names are registered in.</param>
    /// <param name="editor">The editor that writes the name tree.</param>
    internal PdfNamedDestinationBuilder(PdfDocument document, NameTreeEditor editor)
    {
        _document = document;
        _editor = editor;
    }

    /// <summary>
    ///     Gets the number of names registered through this builder.
    /// </summary>
    public int Count => _entries.Count;

    /// <summary>
    ///     Gets the names registered through this builder, in no particular order.
    /// </summary>
    public IReadOnlyCollection<string> Names => _entries.Keys;

    /// <summary>
    ///     Determines whether a name is registered, through this builder or in the name tree the document already has.
    /// </summary>
    /// <param name="name">The name; must not be null.</param>
    /// <returns><see langword="true"/> when the name is registered.</returns>
    /// <exception cref="ArgumentNullException">Thrown when <paramref name="name"/> is null.</exception>
    /// <exception cref="ObjectDisposedException">Thrown when the document has been disposed.</exception>
    /// <exception cref="PdfFormatException">Thrown when the catalog cannot be loaded.</exception>
    public bool Contains(string name)
    {
        ArgumentNullException.ThrowIfNull(name);
        return _entries.ContainsKey(name) || _document.HasNamedDestinationInTree(PdfDestinationTarget.EncodeName(name).Bytes.ToArray());
    }

    /// <summary>
    ///     Registers a name for a destination.
    /// </summary>
    /// <param name="name">The name; must not be empty or longer than 4096 characters, and must not be registered.</param>
    /// <param name="destination">The destination: a page with a view; must not be null and must not be a named destination.</param>
    /// <exception cref="ArgumentNullException">Thrown when <paramref name="name"/> or <paramref name="destination"/> is null.</exception>
    /// <exception cref="ArgumentException">
    ///     Thrown when <paramref name="name"/> is empty, too long, or already registered, or <paramref name="destination"/>
    ///     is a named destination or its page is not a page of the document.
    /// </exception>
    /// <exception cref="ObjectDisposedException">Thrown when the document has been disposed.</exception>
    /// <exception cref="PdfFormatException">Thrown when the catalog cannot be loaded.</exception>
    public void Add(string name, PdfDestinationTarget destination)
    {
        var array = Prepare(name, destination);
        if (Contains(name))
        {
            throw new ArgumentException($"The destination name '{name}' is already registered; use Set to replace it.", nameof(name));
        }

        _entries.Add(name, array);
        _changed = true;
    }

    /// <summary>
    ///     Registers a name for a destination, replacing the destination of a name that is already registered.
    /// </summary>
    /// <param name="name">The name; must not be empty or longer than 4096 characters.</param>
    /// <param name="destination">The destination: a page with a view; must not be null and must not be a named destination.</param>
    /// <exception cref="ArgumentNullException">Thrown when <paramref name="name"/> or <paramref name="destination"/> is null.</exception>
    /// <exception cref="ArgumentException">
    ///     Thrown when <paramref name="name"/> is empty or too long, or <paramref name="destination"/> is a named
    ///     destination or its page is not a page of the document.
    /// </exception>
    /// <exception cref="ObjectDisposedException">Thrown when the document has been disposed.</exception>
    public void Set(string name, PdfDestinationTarget destination)
    {
        _document.ThrowIfDisposed();
        _entries[name] = Prepare(name, destination);
        _changed = true;
    }

    /// <summary>
    ///     Writes the names into the document's name tree when names were registered since it was last written; called
    ///     before every save and before a named destination is looked up.
    /// </summary>
    /// <exception cref="InvalidOperationException">Thrown when the existing tree is too large to merge or no object number is left.</exception>
    /// <exception cref="PdfFormatException">Thrown when the catalog cannot be loaded.</exception>
    internal void Complete()
    {
        if (!_changed)
        {
            return;
        }

        _editor.Write(_entries.Select(entry =>
            KeyValuePair.Create(PdfDestinationTarget.EncodeName(entry.Key).Bytes.ToArray(), (PdfObject)entry.Value)));

        // Only a completed write clears the pending state, so that a failed merge is retried by the next call
        _changed = false;
    }

    /// <summary>
    ///     Checks a name and its destination and writes the destination as an array.
    /// </summary>
    /// <param name="name">The name.</param>
    /// <param name="destination">The destination.</param>
    /// <returns>The destination array.</returns>
    /// <exception cref="ArgumentNullException">Thrown when the name or destination is null.</exception>
    /// <exception cref="ArgumentException">Thrown when the name or the destination cannot be registered.</exception>
    private PdfArray Prepare(string name, PdfDestinationTarget destination)
    {
        PdfDestinationTarget.RequireName(name);
        ArgumentNullException.ThrowIfNull(destination);
        if (destination.IsNamed)
        {
            throw new ArgumentException("A named destination must be registered for a page with a view, not for another name.", nameof(destination));
        }

        return destination.ToArray(_document);
    }
}
