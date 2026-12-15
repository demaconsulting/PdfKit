using DemaConsulting.PdfKit.Objects;

namespace DemaConsulting.PdfKit;

/// <summary>
///     The destination lookups of <see cref="PdfDocument"/>: finding a page's index by its dictionary and the value of
///     a named destination, used when annotations and actions are read.
/// </summary>
public sealed partial class PdfDocument
{
    /// <summary>
    ///     The name of the catalog's named destinations dictionary (PDF 1.1) and of the destinations name tree in the
    ///     names dictionary (PDF 1.2).
    /// </summary>
    private static readonly PdfName DestsKey = new("Dests");

    /// <summary>
    ///     The name of the catalog's names dictionary.
    /// </summary>
    private static readonly PdfName NamesKey = new("Names");

    /// <summary>
    ///     The page list <see cref="_pageIndexes"/> was built from; a different list means the map is out of date.
    /// </summary>
    private IReadOnlyList<PdfPage>? _indexedPages;

    /// <summary>
    ///     The index of each page by the identity of its dictionary, built on first use for <see cref="_indexedPages"/>.
    /// </summary>
    private Dictionary<PdfDictionary, int>? _pageIndexes;

    /// <summary>
    ///     The named destination builder, created on first access.
    /// </summary>
    private PdfNamedDestinationBuilder? _namedDestinationBuilder;

    /// <summary>
    ///     Gets the builder that registers named destinations in this document and writes them into the catalog's
    ///     <c>/Names /Dests</c> name tree.
    /// </summary>
    /// <remarks>
    ///     Created on first access. Nothing is added to the document until a name is registered; see
    ///     <see cref="PdfNamedDestinationBuilder"/> for what it writes, when, and how it merges with the names the
    ///     document already has. Use <see cref="PdfPage.AddLinkAnnotation(PdfRectangle, PdfDestinationTarget, string?, IReadOnlyList{PdfQuadrilateral}?)"/> with <see cref="PdfDestinationTarget.Named(string)"/>
    ///     for a link to a name and <see cref="PdfDestinationTarget.Named(string)"/> for an outline item.
    /// </remarks>
    /// <example>
    ///     Register a destination and link to it from another page, in a tagged document:
    ///     <code language="csharp">
    ///     using DemaConsulting.PdfKit;
    ///
    ///     using var document = PdfDocument.Create();
    ///     var contents = document.AddPage(PdfPageSize.A4);
    ///     var chapter = document.AddPage(PdfPageSize.A4);
    ///
    ///     document.NamedDestinationBuilder.Add("chapter-1", PdfDestinationTarget.Position(chapter, 72, 760));
    ///     contents.AddLinkAnnotation(new PdfRectangle(72, 700, 200, 714), PdfDestinationTarget.Named("chapter-1"), "Chapter 1");
    ///
    ///     document.Save("linked.pdf");
    ///     </code>
    /// </example>
    /// <exception cref="ObjectDisposedException">Thrown when the document has been disposed.</exception>
    public PdfNamedDestinationBuilder NamedDestinationBuilder
    {
        get
        {
            ThrowIfDisposed();
            return _namedDestinationBuilder ??= new PdfNamedDestinationBuilder(
                this,
                new NameTreeEditor(this, DestsKey, new TreeNodePool(AddObject, _tracker.Set)));
        }
    }

    /// <summary>
    ///     Determines whether the <c>/Names /Dests</c> name tree has a key, without writing pending names first.
    /// </summary>
    /// <param name="key">The bytes of the name.</param>
    /// <returns><see langword="true"/> when the tree has the key.</returns>
    /// <exception cref="ObjectDisposedException">Thrown when the document has been disposed.</exception>
    /// <exception cref="PdfFormatException">Thrown when the catalog cannot be loaded.</exception>
    internal bool HasNamedDestinationInTree(byte[] key) => FromTree(Catalog, key) is not null;

    /// <summary>
    ///     Finds the index of the page with the given dictionary.
    /// </summary>
    /// <remarks>
    ///     Pages are matched by the identity of their dictionary, which is the same instance however the page is
    ///     reached (directly or through a reference), because the document caches its objects. The map is built once
    ///     per page list and rebuilt after the list is (for example after a page edit).
    /// </remarks>
    /// <param name="pageDictionary">The page dictionary.</param>
    /// <returns>The zero-based page index, or <see langword="null"/> when the dictionary is not one of the pages.</returns>
    /// <exception cref="ObjectDisposedException">Thrown when the document has been disposed.</exception>
    /// <exception cref="PdfFormatException">Thrown when the page tree cannot be read.</exception>
    internal int? FindPageIndex(PdfDictionary pageDictionary)
    {
        var pages = Pages;
        if (_pageIndexes is null || !ReferenceEquals(pages, _indexedPages))
        {
            // The first page with a dictionary wins should a damaged tree list one twice
            var indexes = new Dictionary<PdfDictionary, int>(pages.Count, ReferenceEqualityComparer.Instance);
            foreach (var page in pages)
            {
                indexes.TryAdd(page.Dictionary, page.Index);
            }

            _pageIndexes = indexes;
            _indexedPages = pages;
        }

        return _pageIndexes.TryGetValue(pageDictionary, out var index) ? index : null;
    }

    /// <summary>
    ///     Finds the value of a named destination.
    /// </summary>
    /// <remarks>
    ///     A name object is looked up in the catalog's <c>/Dests</c> dictionary first and a string in the
    ///     <c>/Names /Dests</c> name tree first (ISO 32000-2 §12.3.2.4); each is then tried in the other place, as other
    ///     readers do for files that mix the forms. The name tree is searched with <see cref="NameTreeReader"/>, which
    ///     is bounded and cycle-safe.
    /// </remarks>
    /// <param name="name">The name: a <see cref="PdfName"/> or a <see cref="PdfString"/>.</param>
    /// <returns>
    ///     The resolved value (an explicit destination array or a dictionary with <c>/D</c>), or <see langword="null"/>
    ///     when the name is not found or <paramref name="name"/> is neither a name nor a string.
    /// </returns>
    /// <exception cref="ObjectDisposedException">Thrown when the document has been disposed.</exception>
    /// <exception cref="PdfFormatException">Thrown when the catalog cannot be loaded.</exception>
    internal PdfObject? FindNamedDestination(PdfObject name)
    {
        // Names registered through the builder are written first, so that they are found
        _namedDestinationBuilder?.Complete();
        var key = name switch
        {
            PdfName pdfName => pdfName.Bytes.ToArray(),
            PdfString text => text.Bytes.ToArray(),
            _ => null,
        };
        if (key is null)
        {
            return null;
        }

        var catalog = Catalog;
        return name is PdfName
            ? FromDictionary(catalog, key) ?? FromTree(catalog, key)
            : FromTree(catalog, key) ?? FromDictionary(catalog, key);
    }

    /// <summary>
    ///     Looks a named destination up in the catalog's <c>/Dests</c> dictionary.
    /// </summary>
    /// <param name="catalog">The catalog.</param>
    /// <param name="key">The name's bytes.</param>
    /// <returns>The resolved value, or <see langword="null"/> when absent.</returns>
    /// <exception cref="ObjectDisposedException">Thrown when the document has been disposed.</exception>
    private PdfObject? FromDictionary(PdfDictionary catalog, byte[] key) =>
        NameTreeReader.TryResolve(catalog.Get(DestsKey), this) is PdfDictionary dests &&
        NameTreeReader.TryResolve(dests.Get(PdfName.FromBytes(key)), this) is { } value and not PdfNull
            ? value
            : null;

    /// <summary>
    ///     Looks a named destination up in the <c>/Names /Dests</c> name tree.
    /// </summary>
    /// <param name="catalog">The catalog.</param>
    /// <param name="key">The name's bytes.</param>
    /// <returns>The resolved value, or <see langword="null"/> when absent.</returns>
    /// <exception cref="ObjectDisposedException">Thrown when the document has been disposed.</exception>
    private PdfObject? FromTree(PdfDictionary catalog, byte[] key) =>
        NameTreeReader.TryResolve(catalog.Get(NamesKey), this) is PdfDictionary names &&
        NameTreeReader.Find(names.Get(DestsKey), key, this) is { } value and not PdfNull
            ? value
            : null;
}
