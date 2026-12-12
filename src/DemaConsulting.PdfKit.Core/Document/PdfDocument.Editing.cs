using System.Runtime.CompilerServices;
using DemaConsulting.PdfKit.Content;
using DemaConsulting.PdfKit.Objects;

namespace DemaConsulting.PdfKit;

/// <summary>
///     The editing members of <see cref="PdfDocument"/>: adding and replacing indirect objects, editing the page
///     list, and importing pages from other documents.
/// </summary>
public sealed partial class PdfDocument
{
    /// <summary>
    ///     The mapping from source objects to their copies in this document, per source document instance, so that
    ///     objects shared by pages imported in separate calls are copied once.
    /// </summary>
    /// <remarks>
    ///     A weak table, so that the mappings do not keep source documents alive.
    /// </remarks>
    private readonly ConditionalWeakTable<PdfDocument, Dictionary<PdfObjectId, PdfReference>> _importMaps = [];

    /// <summary>
    ///     The resource cache shared by the content builders of every page and form of the document, created on
    ///     first use.
    /// </summary>
    private DocumentResourceCache? _resourceCache;

    /// <summary>
    ///     Gets the resource cache of the document, through which content builders add each font, image, and
    ///     graphics state to the document once and share it across pages and forms.
    /// </summary>
    /// <remarks>
    ///     Created on first access. It adds objects through <see cref="AddObject"/>, so registering a new resource
    ///     after disposal throws <see cref="ObjectDisposedException"/>.
    /// </remarks>
    internal DocumentResourceCache ResourceCache => _resourceCache ??= new DocumentResourceCache(AddObject, this);

    /// <summary>
    ///     Adds a new indirect object to the document.
    /// </summary>
    /// <remarks>
    ///     <para>
    ///         The object receives the next free object number, past every number the original file uses, and
    ///         generation 0, so it never collides with an object of an earlier revision. Store the returned
    ///         reference in the document (for example in a dictionary entry) to make the object part of it: a full
    ///         save writes only objects reachable from the catalog and the document information, while an
    ///         incremental save writes every added object.
    ///     </para>
    ///     <para>
    ///         Streams must be indirect objects: create one with <see cref="PdfStream.Create"/>, add it here, and
    ///         refer to it, because a stream written as a direct value cannot be saved.
    ///     </para>
    /// </remarks>
    /// <param name="value">The object; must not be null.</param>
    /// <returns>A reference to the new object.</returns>
    /// <exception cref="ArgumentNullException">Thrown when <paramref name="value"/> is null.</exception>
    /// <exception cref="ObjectDisposedException">Thrown when the document has been disposed.</exception>
    /// <exception cref="InvalidOperationException">
    ///     Thrown when no object number below <see cref="int.MaxValue"/> is left past every number the document
    ///     uses or declares (for example when the file uses object number <see cref="int.MaxValue"/>).
    /// </exception>
    public PdfReference AddObject(PdfObject value)
    {
        ArgumentNullException.ThrowIfNull(value);
        ThrowIfDisposed();
        return _tracker.Add(value);
    }

    /// <summary>
    ///     Defines or replaces the indirect object with a given identity.
    /// </summary>
    /// <remarks>
    ///     <para>
    ///         The new value takes the place of the object with the same number, whatever its generation, for
    ///         <see cref="GetObject"/> and for every save; references with another generation then resolve to the
    ///         null object. Use it to replace a stream (stream data is immutable), to give a new object a chosen
    ///         identity, or as an explicit way to have an object written by an incremental save. Setting
    ///         <see cref="PdfNull.Instance"/> effectively deletes the object.
    ///     </para>
    ///     <para>
    ///         Edits made in place to a loaded object need no call: they are found when the document is saved. The
    ///         page list and document information are built again on their next access, so that they reflect the
    ///         replacement.
    ///     </para>
    /// </remarks>
    /// <param name="id">The identity; its object number must be at least 1 and below <see cref="int.MaxValue"/>.</param>
    /// <param name="value">The object; must not be null.</param>
    /// <exception cref="ArgumentNullException">Thrown when <paramref name="value"/> is null.</exception>
    /// <exception cref="ArgumentOutOfRangeException">Thrown when the object number is 0 or <see cref="int.MaxValue"/>.</exception>
    /// <exception cref="ObjectDisposedException">Thrown when the document has been disposed.</exception>
    public void SetObject(PdfObjectId id, PdfObject value)
    {
        ArgumentNullException.ThrowIfNull(value);
        ThrowIfDisposed();
        _tracker.Set(id, value);

        // The replaced object may be part of the page tree or the information dictionary
        _pages = null;
        _info = null;
        DiscardPageIssues();
    }

    /// <summary>
    ///     Adds a new, blank page of the given size at the end of the document.
    /// </summary>
    /// <remarks>
    ///     See <see cref="InsertPage"/>; common sizes are in <see cref="PdfPageSize"/>.
    /// </remarks>
    /// <param name="mediaBox">The page's media box, for example <see cref="PdfPageSize.A4"/>.</param>
    /// <returns>The new page.</returns>
    /// <exception cref="ObjectDisposedException">Thrown when the document has been disposed.</exception>
    /// <exception cref="PdfFormatException">Thrown when the page tree cannot be read.</exception>
    /// <exception cref="PdfUnsupportedFeatureException">Thrown when the page tree node that receives the page is not an indirect object.</exception>
    public PdfPage AddPage(PdfRectangle mediaBox)
    {
        ThrowIfDisposed();
        return InsertPage(Pages.Count, mediaBox);
    }

    /// <summary>
    ///     Inserts a new, blank page of the given size, so that it has the given position.
    /// </summary>
    /// <remarks>
    ///     <para>
    ///         The page is a new object with its own <c>/MediaBox</c> and an empty <c>/Resources</c> dictionary, and
    ///         no content; add content with <see cref="PdfPage.SetContent(ReadOnlySpan{byte})"/>. It joins the page tree node that holds
    ///         the page currently at <paramref name="index"/>, just before it, or, when appending, the node that
    ///         holds the last page (the root of an empty document). Where that node defines a crop box or a rotation,
    ///         the new page gets its media box as crop box and no rotation, so it looks as created. The counts of the
    ///         page tree are updated.
    ///     </para>
    ///     <para>
    ///         <see cref="PdfPage"/> instances obtained before the call are out of date afterwards: read
    ///         <see cref="Pages"/> again.
    ///     </para>
    /// </remarks>
    /// <param name="index">The position of the new page, from 0 (first) to <see cref="PageCount"/> (last).</param>
    /// <param name="mediaBox">The page's media box, for example <see cref="PdfPageSize.Letter"/>.</param>
    /// <returns>The new page.</returns>
    /// <exception cref="ArgumentOutOfRangeException">Thrown when <paramref name="index"/> is outside 0 to <see cref="PageCount"/>.</exception>
    /// <exception cref="ObjectDisposedException">Thrown when the document has been disposed.</exception>
    /// <exception cref="PdfFormatException">Thrown when the page tree cannot be read.</exception>
    /// <exception cref="PdfUnsupportedFeatureException">Thrown when the page tree node that receives the page is not an indirect object.</exception>
    public PdfPage InsertPage(int index, PdfRectangle mediaBox)
    {
        ThrowIfDisposed();

        // Find the place first, so a refused insertion adds no object
        var point = PageEditor.FindInsertionPoint(Catalog, this, Pages, index);
        var page = new PdfDictionary
        {
            [PdfName.Type] = PdfName.Page,
            [PdfName.MediaBox] = mediaBox.ToPdfArray(),
        };
        PageEditor.InsertAt(point, [(_tracker.Add(page), page)], this);
        return RebuildPages()[index];
    }

    /// <summary>
    ///     Removes a page from the document.
    /// </summary>
    /// <remarks>
    ///     <para>
    ///         The page leaves the page tree, and page tree nodes left without kids are removed too (never the root);
    ///         the counts of the page tree are updated. The page object stays in the document until a full save leaves
    ///         it out, and link annotations of other pages that point to it are not changed.
    ///         <see cref="PdfPage"/> instances obtained before the call are out of date afterwards.
    ///     </para>
    ///     <para>
    ///         The document-level features of the page go with it: outline items whose destination is the page are
    ///         dropped (an item with kept descendants stays as a plain item without a destination); the widgets of the
    ///         page leave their form fields, and a field with no widget left leaves the form; the structure content
    ///         that refers to the page is removed, elements left empty by that are removed, and the parent tree entries
    ///         of the page and its annotations are dropped. Named destinations are not edited. A structure tree that
    ///         cannot be opened for editing is left as it is.
    ///     </para>
    /// </remarks>
    /// <param name="index">The position of the page to remove, from 0 to <see cref="PageCount"/> minus 1.</param>
    /// <exception cref="ArgumentOutOfRangeException">Thrown when <paramref name="index"/> is not a page position.</exception>
    /// <exception cref="ObjectDisposedException">Thrown when the document has been disposed.</exception>
    /// <exception cref="PdfFormatException">Thrown when the page tree cannot be read.</exception>
    /// <exception cref="PdfUnsupportedFeatureException">Thrown when the page is the root of the page tree.</exception>
    public void RemovePage(int index)
    {
        ThrowIfDisposed();
        var removed = index >= 0 && index < Pages.Count ? Pages[index] : null;
        PageEditor.Remove(Pages, index, this);
        RebuildPages();

        // What the page held in the outline, the form, and the structure tree goes with it
        if (removed is not null)
        {
            PageFeatureEditor.RemovePage(this, removed.Dictionary, removed.ObjectId);
        }
    }

    /// <summary>
    ///     Moves a page to another position.
    /// </summary>
    /// <remarks>
    ///     The page joins the page tree node of the page now at <paramref name="toIndex"/> (counted without the
    ///     moved page). A page that changes node first receives the inherited <c>/Resources</c>,
    ///     <c>/MediaBox</c>, <c>/CropBox</c>, and <c>/Rotate</c> values it used as entries of its own, so it looks
    ///     the same in its new place; nodes left without kids are removed and the counts are updated.
    ///     The page keeps its identity, so outline destinations, form fields, and structure content that refer to it
    ///     need no change: the logical order of the structure tree does not depend on the order of the pages.
    ///     <see cref="PdfPage"/> instances obtained before the call are out of date afterwards.
    /// </remarks>
    /// <param name="fromIndex">The position of the page to move.</param>
    /// <param name="toIndex">The position the page has after the move.</param>
    /// <exception cref="ArgumentOutOfRangeException">Thrown when an index is not a page position.</exception>
    /// <exception cref="ObjectDisposedException">Thrown when the document has been disposed.</exception>
    /// <exception cref="PdfFormatException">Thrown when the page tree cannot be read.</exception>
    /// <exception cref="PdfUnsupportedFeatureException">
    ///     Thrown when the page or the node that receives it is not an indirect object.
    /// </exception>
    public void MovePage(int fromIndex, int toIndex)
    {
        ThrowIfDisposed();
        PageEditor.Move(Pages, fromIndex, toIndex, this);
        RebuildPages();
    }

    /// <summary>
    ///     Imports pages from another document at the end of this document.
    /// </summary>
    /// <remarks>
    ///     See <see cref="ImportPages(PdfDocument, IEnumerable{int}, int)"/>. The outline items, form fields, and structure of
    ///     the pages are imported with them; use <see cref="ImportPages(PdfDocument, IEnumerable{int}, PdfImportOptions)"/>
    ///     to choose which features come along.
    /// </remarks>
    /// <param name="source">The document to copy from; must not be this document.</param>
    /// <param name="sourcePageIndexes">The positions of the pages to copy, in the order they are added; may repeat.</param>
    /// <returns>The new pages, in order.</returns>
    /// <exception cref="ArgumentNullException">Thrown when an argument is null.</exception>
    /// <exception cref="ArgumentException">Thrown when <paramref name="source"/> is this document.</exception>
    /// <exception cref="ArgumentOutOfRangeException">Thrown when a source index is not a page position of the source.</exception>
    /// <exception cref="ObjectDisposedException">Thrown when either document has been disposed.</exception>
    /// <exception cref="PdfFormatException">Thrown when a page tree or a source object cannot be read.</exception>
    /// <exception cref="PdfUnsupportedFeatureException">Thrown when the node that receives the pages is not an indirect object.</exception>
    public IReadOnlyList<PdfPage> ImportPages(PdfDocument source, IEnumerable<int> sourcePageIndexes)
    {
        ThrowIfDisposed();
        return ImportPages(source, sourcePageIndexes, Pages.Count);
    }

    /// <summary>
    ///     Imports pages from another document, inserting them at a position of this document.
    /// </summary>
    /// <remarks>
    ///     <para>
    ///         Each page is copied with every object it uses (content, resources, fonts, images, annotations),
    ///         renumbered into this document. Objects shared by imported pages are copied once, also across calls
    ///         that import from the same source instance, so merging documents that share fonts does not duplicate
    ///         them. The attributes a page inherits in the source become its own entries. The source's page tree and
    ///         article threads are not copied: references to pages that are not imported become null, and link
    ///         annotations to such pages are removed. The document-level features of the pages are imported as
    ///         <paramref name="options"/> ask (all but the document information by default): the outline items that
    ///         lead to the pages, the form fields of their widgets, and the logical structure of their tagged content;
    ///         see <see cref="PdfImportOptions"/> for the rules (what happens to items that lead elsewhere, name
    ///         collisions of fields, signature fields, and conflicts of role maps). A page imported more than once
    ///         has widgets of its own in every copy, so its form fields are imported for each copy (the later fields are
    ///         renamed); the outline and the structure know it by its first copy. An encrypted source is allowed (its objects
    ///         are held decrypted); the copies are not encrypted.
    ///     </para>
    ///     <para>
    ///         The source is read but not changed, except that the embedded fonts it uses are completed for the
    ///         glyphs it shows so far, as saving it would (see <see cref="Save(Stream, PdfSaveOptions?)"/>); text the
    ///         source shows with an embedded font after its pages were imported does not reach the copies already made
    ///         of that font. The source may be disposed afterwards. <see cref="PdfPage"/> instances of this document
    ///         obtained before the call are out of date afterwards.
    ///     </para>
    /// </remarks>
    /// <param name="source">The document to copy from; must not be this document.</param>
    /// <param name="sourcePageIndexes">The positions of the pages to copy, in the order they are inserted; may repeat.</param>
    /// <param name="insertIndex">The position of the first new page, from 0 to <see cref="PageCount"/>.</param>
    /// <param name="options">The features to import with the pages, or <see langword="null"/> for the defaults.</param>
    /// <returns>The new pages, in order.</returns>
    /// <exception cref="ArgumentNullException">Thrown when an argument is null.</exception>
    /// <exception cref="ArgumentException">Thrown when <paramref name="source"/> is this document.</exception>
    /// <exception cref="ArgumentOutOfRangeException">
    ///     Thrown when a source index is not a page position of the source, or <paramref name="insertIndex"/> is
    ///     outside 0 to <see cref="PageCount"/>.
    /// </exception>
    /// <exception cref="ObjectDisposedException">Thrown when either document has been disposed.</exception>
    /// <exception cref="PdfFormatException">Thrown when a page tree or a source object cannot be read.</exception>
    /// <exception cref="PdfUnsupportedFeatureException">Thrown when the node that receives the pages is not an indirect object.</exception>
    /// <exception cref="InvalidOperationException">Thrown when a source value is nested too deeply to copy.</exception>
    public IReadOnlyList<PdfPage> ImportPages(PdfDocument source, IEnumerable<int> sourcePageIndexes, int insertIndex, PdfImportOptions? options)
    {
        ArgumentNullException.ThrowIfNull(source);
        ArgumentNullException.ThrowIfNull(sourcePageIndexes);
        ThrowIfDisposed();
        if (ReferenceEquals(source, this))
        {
            throw new ArgumentException("Pages cannot be imported from the same document; use MovePage instead.", nameof(source));
        }

        // Check every argument before anything is copied
        var sourcePages = source.Pages;
        var indexes = sourcePageIndexes.ToList();
        var invalid = indexes.FindIndex(index => index < 0 || index >= sourcePages.Count);
        if (invalid >= 0)
        {
            throw new ArgumentOutOfRangeException(nameof(sourcePageIndexes), indexes[invalid], "A source page index is not a page of the source document.");
        }

        var point = PageEditor.FindInsertionPoint(Catalog, this, Pages, insertIndex);
        if (indexes.Count == 0)
        {
            return [];
        }

        // Complete the source's embedded fonts, so the copies hold their font programs rather than placeholders
        source.CompleteEmbeddedFonts();

        // Copy the pages and their objects, then link the copies into the page tree
        var shared = _importMaps.GetValue(source, _ => []);
        var importer = ObjectImporter.Create(source, sourcePages, this, _tracker, shared);
        var copies = importer.Run([.. indexes.Select(index => sourcePages[index])]);
        PageEditor.InsertAt(point, copies, this);
        var imported = RebuildPages();

        // Then what belongs to the pages beyond their own objects: outline items, form fields, structure, information
        PageFeatureEditor.Import(source, this, importer, imported, options ?? PdfImportOptions.Default);
        return [.. imported.Skip(insertIndex).Take(copies.Count)];
    }

    /// <summary>
    ///     Imports pages from another document at the end of this document, with the given import options.
    /// </summary>
    /// <remarks>
    ///     See <see cref="ImportPages(PdfDocument, IEnumerable{int}, int, PdfImportOptions?)"/>.
    /// </remarks>
    /// <param name="source">The document to copy from; must not be this document.</param>
    /// <param name="sourcePageIndexes">The positions of the pages to copy, in the order they are added; may repeat.</param>
    /// <param name="options">The features to import with the pages; must not be null.</param>
    /// <returns>The new pages, in order.</returns>
    /// <exception cref="ArgumentNullException">Thrown when an argument is null.</exception>
    /// <exception cref="ArgumentException">Thrown when <paramref name="source"/> is this document.</exception>
    /// <exception cref="ArgumentOutOfRangeException">Thrown when a source index is not a page position of the source.</exception>
    /// <exception cref="ObjectDisposedException">Thrown when either document has been disposed.</exception>
    /// <exception cref="PdfFormatException">Thrown when a page tree or a source object cannot be read.</exception>
    /// <exception cref="PdfUnsupportedFeatureException">Thrown when the node that receives the pages is not an indirect object.</exception>
    /// <exception cref="InvalidOperationException">Thrown when a value is nested too deeply to copy, or the structure tree cannot be appended to.</exception>
    public IReadOnlyList<PdfPage> ImportPages(PdfDocument source, IEnumerable<int> sourcePageIndexes, PdfImportOptions options)
    {
        ArgumentNullException.ThrowIfNull(options);
        ThrowIfDisposed();
        return ImportPages(source, sourcePageIndexes, Pages.Count, options);
    }

    /// <summary>
    ///     Imports pages from another document, inserting them at a position of this document, with the default
    ///     import options.
    /// </summary>
    /// <remarks>
    ///     See <see cref="ImportPages(PdfDocument, IEnumerable{int}, int, PdfImportOptions?)"/>, which also describes the
    ///     document-level features (outline items, form fields, and structure) imported with the pages by default; pass
    ///     <see langword="null"/> or <see cref="PdfImportOptions"/> there to choose them.
    /// </remarks>
    /// <param name="source">The document to copy from; must not be this document.</param>
    /// <param name="sourcePageIndexes">The positions of the pages to copy, in the order they are inserted; may repeat.</param>
    /// <param name="insertIndex">The position of the first new page, from 0 to <see cref="PageCount"/>.</param>
    /// <returns>The new pages, in order.</returns>
    /// <exception cref="ArgumentNullException">Thrown when an argument is null.</exception>
    /// <exception cref="ArgumentException">Thrown when <paramref name="source"/> is this document.</exception>
    /// <exception cref="ArgumentOutOfRangeException">Thrown when a source index or <paramref name="insertIndex"/> is out of range.</exception>
    /// <exception cref="ObjectDisposedException">Thrown when either document has been disposed.</exception>
    /// <exception cref="PdfFormatException">Thrown when a page tree or a source object cannot be read.</exception>
    /// <exception cref="PdfUnsupportedFeatureException">Thrown when the node that receives the pages is not an indirect object.</exception>
    /// <exception cref="InvalidOperationException">Thrown when a value is nested too deeply to copy, or the structure tree cannot be appended to.</exception>
    public IReadOnlyList<PdfPage> ImportPages(PdfDocument source, IEnumerable<int> sourcePageIndexes, int insertIndex) =>
        ImportPages(source, sourcePageIndexes, insertIndex, null);

    /// <summary>
    ///     Appends every page of another document to the end of this document, in order.
    /// </summary>
    /// <remarks>
    ///     See <see cref="ImportPages(PdfDocument, IEnumerable{int}, int)"/> for what is copied. The outline items, form
    ///     fields, and structure of the pages are imported with them; use
    ///     <see cref="AppendDocument(PdfDocument, PdfImportOptions)"/> to choose which features come along.
    /// </remarks>
    /// <param name="source">The document to copy from; must not be this document.</param>
    /// <returns>The new pages, in order.</returns>
    /// <exception cref="ArgumentNullException">Thrown when <paramref name="source"/> is null.</exception>
    /// <exception cref="ArgumentException">Thrown when <paramref name="source"/> is this document.</exception>
    /// <exception cref="ObjectDisposedException">Thrown when either document has been disposed.</exception>
    /// <exception cref="PdfFormatException">Thrown when a page tree or a source object cannot be read.</exception>
    /// <exception cref="PdfUnsupportedFeatureException">Thrown when the node that receives the pages is not an indirect object.</exception>
    public IReadOnlyList<PdfPage> AppendDocument(PdfDocument source)
    {
        ArgumentNullException.ThrowIfNull(source);
        return ImportPages(source, Enumerable.Range(0, source.PageCount));
    }

    /// <summary>
    ///     Appends every page of another document to the end of this document, in order, with the given import options.
    /// </summary>
    /// <remarks>
    ///     See <see cref="ImportPages(PdfDocument, IEnumerable{int}, int, PdfImportOptions?)"/> for what is copied.
    /// </remarks>
    /// <param name="source">The document to copy from; must not be this document.</param>
    /// <param name="options">The features to import with the pages; must not be null.</param>
    /// <returns>The new pages, in order.</returns>
    /// <exception cref="ArgumentNullException">Thrown when an argument is null.</exception>
    /// <exception cref="ArgumentException">Thrown when <paramref name="source"/> is this document.</exception>
    /// <exception cref="ObjectDisposedException">Thrown when either document has been disposed.</exception>
    /// <exception cref="PdfFormatException">Thrown when a page tree or a source object cannot be read.</exception>
    /// <exception cref="PdfUnsupportedFeatureException">Thrown when the node that receives the pages is not an indirect object.</exception>
    /// <exception cref="InvalidOperationException">Thrown when a value is nested too deeply to copy, or the structure tree cannot be appended to.</exception>
    public IReadOnlyList<PdfPage> AppendDocument(PdfDocument source, PdfImportOptions options)
    {
        ArgumentNullException.ThrowIfNull(source);
        ArgumentNullException.ThrowIfNull(options);
        return ImportPages(source, Enumerable.Range(0, source.PageCount), options);
    }

    /// <summary>
    ///     Creates a form XObject of this document: reusable content that pages and other forms of the document can
    ///     paint.
    /// </summary>
    /// <remarks>
    ///     <para>
    ///         Draw the form's content with <see cref="PdfFormXObject.BeginContent"/>; finishing the content adds
    ///         the form to the document. Paint it with <see cref="PdfContentBuilder.DrawForm(PdfFormXObject)"/>
    ///         from a builder of a page or another form of this document. Nothing is added to the document until
    ///         the form's content is finished.
    ///     </para>
    ///     <para>
    ///         A transparency group makes the form composite as one unit (needs PDF 1.4; the version is not raised
    ///         automatically).
    ///     </para>
    /// </remarks>
    /// <param name="boundingBox">The bounding box in form space, to which the form's content is clipped.</param>
    /// <param name="matrix">The form matrix from form space to the space it is painted in; the identity by default.</param>
    /// <param name="group">The transparency group attributes, or <see langword="null"/> (the default) for none.</param>
    /// <returns>The new form.</returns>
    /// <exception cref="ObjectDisposedException">Thrown when the document has been disposed.</exception>
    public PdfFormXObject CreateFormXObject(
        PdfRectangle boundingBox,
        PdfMatrix? matrix = null,
        PdfTransparencyGroup? group = null)
    {
        ThrowIfDisposed();
        return new PdfFormXObject(ResourceCache, boundingBox, matrix ?? PdfMatrix.Identity, group);
    }

    /// <summary>
    ///     Completes the objects of the embedded fonts the document uses, so that they hold the font programs,
    ///     widths, and ToUnicode maps of every glyph shown so far.
    /// </summary>
    /// <remarks>
    ///     Called before every save and before pages are imported from this document. The streams are replaced
    ///     under the identities reserved when each font was first used, so object numbers stay stable. Does nothing
    ///     when the document has not used a font.
    /// </remarks>
    private void CompleteEmbeddedFonts() => _resourceCache?.CompleteFonts(_tracker.Set);

    /// <summary>
    ///     Rewrites the page tree counts after a structural edit and replaces the page list with the new one.
    /// </summary>
    /// <returns>The new page list.</returns>
    /// <exception cref="PdfFormatException">Thrown when the page tree cannot be read.</exception>
    private IReadOnlyList<PdfPage> RebuildPages()
    {
        _pages = AttachPages(PageEditor.UpdateCounts(Catalog, this));
        DiscardPageIssues();
        return _pages;
    }

    /// <summary>
    ///     Gives every page of a new page list the document's tracker, resource cache, and the document itself, so that
    ///     its content methods can add objects and share resources and its annotations can resolve destinations.
    /// </summary>
    /// <param name="pages">The page list.</param>
    /// <returns>The same page list.</returns>
    private IReadOnlyList<PdfPage> AttachPages(IReadOnlyList<PdfPage> pages)
    {
        foreach (var page in pages)
        {
            page.Tracker = _tracker;
            page.ResourceCache = ResourceCache;
            page.Document = this;
        }

        return pages;
    }
}
