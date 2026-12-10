using DemaConsulting.PdfKit.Objects;
using DemaConsulting.PdfKit.StructureWriting;

namespace DemaConsulting.PdfKit;

/// <summary>
///     The members of <see cref="PdfStructureBuilder"/> that let the document's page editing import and remove structure
///     of whole pages: opening the tree for editing, the maps of the root, and the pages whose tab order follows it.
/// </summary>
public sealed partial class PdfStructureBuilder
{
    /// <summary>
    ///     Opens the structure tree for editing, creating it (and marking the document as tagged) when the document has
    ///     none, or opening the existing one for appending.
    /// </summary>
    /// <returns>The reference to the root, its kids array, and the bookkeeping of the parent tree keys.</returns>
    /// <exception cref="InvalidOperationException">Thrown when an existing structure tree cannot be appended to.</exception>
    internal (PdfReference Root, PdfArray Kids, StructureBookkeeper Bookkeeper) OpenForEditing()
    {
        EnsureRoot();
        return (_rootReference!, _rootKids!, _bookkeeper!);
    }

    /// <summary>
    ///     Gets a map of the root (role map or class map), creating it when missing; the tree must have been opened.
    /// </summary>
    /// <param name="key">The entry of the root.</param>
    /// <returns>The map dictionary.</returns>
    internal PdfDictionary GetMap(PdfName key) => EnsureMap(key);

    /// <summary>
    ///     Adds an object to the document, for the elements an import creates.
    /// </summary>
    /// <param name="value">The object.</param>
    /// <returns>The reference to it.</returns>
    internal PdfReference AddElementObject(PdfObject value) => _add(value);

    /// <summary>
    ///     Records that a page has structure, so that its tab order follows it when the document is saved.
    /// </summary>
    /// <param name="page">The page.</param>
    internal void NotePage(PdfPage page) => _pages[page.Dictionary] = page;
}
