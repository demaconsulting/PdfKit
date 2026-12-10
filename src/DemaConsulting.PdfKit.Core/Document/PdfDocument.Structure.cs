using DemaConsulting.PdfKit.Objects;

namespace DemaConsulting.PdfKit;

/// <summary>
///     The structure-writing members of <see cref="PdfDocument"/>: the builder of tagged PDF structure and its
///     completion when the document is saved.
/// </summary>
public sealed partial class PdfDocument
{
    /// <summary>
    ///     The structure builder, created on first access.
    /// </summary>
    private PdfStructureBuilder? _structureBuilder;

    /// <summary>
    ///     Gets the builder that writes the logical structure of a tagged PDF for this document.
    /// </summary>
    /// <remarks>
    ///     Created on first access. Nothing is added to the document until an element is begun; see
    ///     <see cref="PdfStructureBuilder"/> for what it writes, how saving completes the structure, and how it appends
    ///     to a document that already has a structure tree.
    /// </remarks>
    /// <exception cref="ObjectDisposedException">Thrown when the document has been disposed.</exception>
    public PdfStructureBuilder StructureBuilder
    {
        get
        {
            ThrowIfDisposed();
            if (_structureBuilder is null)
            {
                _structureBuilder = new PdfStructureBuilder(this, AddObject, _tracker.Set);
                ResourceCache.Structure = _structureBuilder;
            }

            return _structureBuilder;
        }
    }

    /// <summary>
    ///     Completes the structure the builder wrote: the parent tree, the ID tree, and the page and catalog entries.
    /// </summary>
    /// <remarks>
    ///     Called before every save. Does nothing when no element was begun. The objects it writes are reused by later
    ///     saves.
    /// </remarks>
    /// <exception cref="InvalidOperationException">Thrown when an element is still open or a tagged form is not finished or painted.</exception>
    private void CompleteStructure() => _structureBuilder?.Complete();
}
