using DemaConsulting.PdfKit.Objects;
using DemaConsulting.PdfKit.Parsing;

namespace DemaConsulting.PdfKit;

/// <summary>
///     The search of the object store for a usable catalog when the trailer's <c>/Root</c> of a rebuilt table is not one.
/// </summary>
/// <remarks>
///     <para>
///         The root a trailer names is usable when it is a dictionary whose <c>/Pages</c> leads to a dictionary. Some
///         real-world files name another dictionary (the pdf.js file <c>issue9418.pdf</c> names an information-like
///         dictionary), and other readers recover by looking for the catalog themselves. The search takes the first
///         candidate with a usable <c>/Pages</c>, in this order: the direct catalogs the repair scan found, newest first;
///         the catalogs inside object streams; the top of a page tree found by the scan (a <c>/Type /Pages</c> node
///         without a <c>/Parent</c>), newest first; and the page tree tops inside object streams. A catalog found
///         becomes the trailer's <c>/Root</c>; for a page tree top, a catalog dictionary
///         <c>&lt;&lt; /Type /Catalog /Pages ref &gt;&gt;</c> is synthesized, which is no object of the file
///         (<see cref="CatalogIsSynthetic"/>; the document gives it an object number of its own).
///     </para>
///     <para>
///         The search runs only when the root is not usable, and looks at no more than
///         <see cref="MaxFallbackCandidates"/> objects of object streams, in the order of their object numbers from the
///         highest, so a hostile file with many object streams costs a bounded amount of work, which the document's
///         decode and value budgets bound further. When nothing better is found the root the trailer names stays,
///         if it is a dictionary, as it always did.
///     </para>
/// </remarks>
internal sealed partial class ObjectStore
{
    /// <summary>
    ///     The most compressed objects the search for a catalog or a page tree top examines: 10,000.
    /// </summary>
    internal const int MaxFallbackCandidates = 10_000;

    /// <summary>
    ///     Gets what was used instead of the root the trailer declared, or <see langword="null"/> when the declared
    ///     root was used or no trailer declared one.
    /// </summary>
    internal RootFallbackInfo? RootFallback { get; private set; }

    /// <summary>
    ///     Gets a value indicating whether <see cref="Catalog"/> is a dictionary made by the search that is no object of
    ///     the file: the catalog of a page tree top.
    /// </summary>
    internal bool CatalogIsSynthetic { get; private set; }

    /// <summary>
    ///     Describes a root that was used instead of the root the trailer declared.
    /// </summary>
    /// <param name="Fallback">
    ///     <c>catalog</c> when a catalog with a page tree was found, <c>page-tree-root</c> when only the top of a page
    ///     tree was found.
    /// </param>
    /// <param name="DeclaredRoot">The root the trailer declared, as <c>1 0 R</c> or <c>direct dictionary</c>.</param>
    /// <param name="Chosen">The catalog or the page tree top that was chosen.</param>
    internal sealed record RootFallbackInfo(string Fallback, string DeclaredRoot, PdfObjectId Chosen);

    /// <summary>
    ///     Finds the catalog of a rebuilt table: the root of the trailer when it is usable, else a better candidate,
    ///     else the root of the trailer if it is a dictionary.
    /// </summary>
    /// <returns><see langword="true"/> when a catalog was found, now in <see cref="Catalog"/>.</returns>
    /// <exception cref="PdfFormatException">Thrown when the root cannot be loaded.</exception>
    /// <exception cref="PdfUnsupportedFeatureException">Thrown when the root cannot be decoded or decrypted.</exception>
    private bool TryFindRepairedCatalog()
    {
        // A root that cannot be loaded (damaged, or beyond a limit) is no case for a fallback: it is reported as it
        // always was, and a limit that refused it is not worked around by another catalog
        var root = Resolve(Trailer.Get(PdfNames.Root)) as PdfDictionary;
        if (root is not null && HasUsablePages(root))
        {
            // The scan may have chosen this catalog because the one a trailer declared is none
            Catalog = root;
            NoteChosenRoot();
            return true;
        }

        if (TryUseFallbackRoot())
        {
            return true;
        }

        // Nothing better: the root of the trailer stays, as it always did, when it is a dictionary
        if (root is null)
        {
            return false;
        }

        Catalog = root;
        return true;
    }

    /// <summary>
    ///     Looks for a catalog with a page tree, or the top of a page tree, to use instead of the declared root.
    /// </summary>
    /// <returns><see langword="true"/> when one was found and is now the catalog.</returns>
    private bool TryUseFallbackRoot()
    {
        // The direct catalogs of the scan, newest first; then the catalogs of the object streams, which only opening
        // the streams shows; then the top of a page tree, direct first and newest first. The first that works wins
        if (_table.CatalogIds.Reverse().Any(TryUseCatalog))
        {
            return true;
        }

        var (catalogs, pageRoots) = FindCompressedRoots();
        return catalogs.Any(TryUseCatalog) || _table.PageRootIds.Reverse().Concat(pageRoots).Any(TryUsePageRoot);
    }

    /// <summary>
    ///     Uses a catalog as the root when it is one and has a usable page tree.
    /// </summary>
    /// <param name="id">The identity of the candidate.</param>
    /// <returns><see langword="true"/> when the candidate is now the catalog and the trailer's root.</returns>
    private bool TryUseCatalog(PdfObjectId id)
    {
        if (TryLoadDictionary(id) is not { } candidate ||
            candidate.Get(PdfNames.Type) is not PdfName type || type != PdfNames.Catalog ||
            !HasUsablePages(candidate))
        {
            return false;
        }

        Catalog = candidate;
        Trailer[PdfNames.Root] = new PdfReference(id);
        NoteRootFallback("catalog", id);
        return true;
    }

    /// <summary>
    ///     Uses the top of a page tree as the root, through a catalog made for it, when the candidate is one.
    /// </summary>
    /// <param name="id">The identity of the candidate.</param>
    /// <returns><see langword="true"/> when the candidate is the page tree of a synthesized catalog that is now the catalog.</returns>
    private bool TryUsePageRoot(PdfObjectId id)
    {
        if (TryLoadDictionary(id) is not { } candidate || !IsPageTreeTop(candidate))
        {
            return false;
        }

        Catalog = new PdfDictionary
        {
            [PdfNames.Type] = PdfNames.Catalog,
            [PdfNames.Pages] = new PdfReference(id),
        };
        CatalogIsSynthetic = true;
        NoteRootFallback("page-tree-root", id);
        return true;
    }

    /// <summary>
    ///     Finds the catalogs and the page tree tops among the objects of the object streams, within the candidate limit.
    /// </summary>
    /// <returns>The identities of the catalogs and of the page tree tops found, each from the highest object number.</returns>
    private (List<PdfObjectId> Catalogs, List<PdfObjectId> PageRoots) FindCompressedRoots()
    {
        var catalogs = new List<PdfObjectId>();
        var pageRoots = new List<PdfObjectId>();
        var compressed = _table.Entries
            .Where(item => item.Value.Type == CrossReferenceEntryType.Compressed)
            .Select(item => item.Key)
            .OrderByDescending(number => number)
            .Take(MaxFallbackCandidates);
        foreach (var number in compressed)
        {
            var id = new PdfObjectId(number, 0);
            if (TryLoadDictionary(id) is not { } candidate)
            {
                continue;
            }

            if (candidate.Get(PdfNames.Type) is PdfName type && type == PdfNames.Catalog)
            {
                catalogs.Add(id);
            }
            else if (IsPageTreeTop(candidate))
            {
                pageRoots.Add(id);
            }
        }

        return (catalogs, pageRoots);
    }

    /// <summary>
    ///     Determines whether a dictionary is the top of a page tree: a <c>/Type /Pages</c> node without a <c>/Parent</c>.
    /// </summary>
    /// <param name="dictionary">The dictionary.</param>
    /// <returns><see langword="true"/> for a page tree node that has no parent.</returns>
    private static bool IsPageTreeTop(PdfDictionary dictionary) =>
        dictionary.Get(PdfNames.Type) is PdfName type && type == PdfNames.Pages && !dictionary.ContainsKey(PdfNames.Parent);

    /// <summary>
    ///     Loads an object when it is a dictionary, treating an object that cannot be loaded as not a candidate.
    /// </summary>
    /// <param name="id">The identity of the object.</param>
    /// <returns>The dictionary, or <see langword="null"/>.</returns>
    private PdfDictionary? TryLoadDictionary(PdfObjectId id)
    {
        try
        {
            return GetObject(id) as PdfDictionary;
        }
        catch (Exception exception) when (exception is PdfException || IsUnexpectedFailure(exception))
        {
            // A damaged object cannot be the catalog
            return null;
        }
    }

    /// <summary>
    ///     Records the root used instead of the declared one, when a trailer declared a root that is not the same object.
    /// </summary>
    /// <param name="fallback">The kind of fallback: <c>catalog</c> or <c>page-tree-root</c>.</param>
    /// <param name="chosen">The catalog or the page tree top that was chosen.</param>
    private void NoteRootFallback(string fallback, PdfObjectId chosen)
    {
        var declared = _table.DeclaredRoot;

        // The declared root is used when it is the very object chosen (the same number and generation); a catalog
        // that stands in for a page tree top is never the declared root, which is no catalog
        if (declared is null ||
            (fallback == "catalog" && declared is PdfReference reference && reference.Id == chosen))
        {
            return;
        }

        RootFallback = new RootFallbackInfo(fallback, declared is PdfReference declaredReference ? $"{declaredReference.Id} R" : "direct dictionary", chosen);
    }

    /// <summary>
    ///     Records that the rebuilt table's root, which the scan chose because the declared one is no catalog, differs
    ///     from the root a trailer declared.
    /// </summary>
    private void NoteChosenRoot()
    {
        if (Trailer.Get(PdfNames.Root) is PdfReference chosen)
        {
            NoteRootFallback("catalog", chosen.Id);
        }
    }
}
