using DemaConsulting.PdfKit.Objects;

namespace DemaConsulting.PdfKit;

/// <summary>
///     The outline member of <see cref="PdfDocument"/>: the snapshot of the document's outline (bookmarks).
/// </summary>
public sealed partial class PdfDocument
{
    /// <summary>
    ///     Guards <see cref="_outline"/>.
    /// </summary>
#if NET9_0_OR_GREATER
    private readonly Lock _outlineLock = new();
#else
    private readonly object _outlineLock = new();
#endif

    /// <summary>
    ///     The outline snapshot, read on first access.
    /// </summary>
    private PdfOutline? _outline;

    /// <summary>
    ///     Gets the outline (bookmarks) of the document: the author's own table of contents, with each item's title,
    ///     level, and target.
    /// </summary>
    /// <remarks>
    ///     <para>
    ///         Read on first access, under a lock, and cached: the same instance is returned afterwards, and the
    ///         snapshot does not follow later edits of the document. A document without an <c>/Outlines</c> dictionary
    ///         has an outline without items (<see cref="PdfOutline.Count"/> is 0), never <see langword="null"/>. See
    ///         <see cref="PdfOutline"/> for how the tree is read and bounded.
    ///     </para>
    ///     <para>
    ///         Reading never throws for malformed data; a catalog that cannot be loaded reads as no outline. The defects
    ///         found are in <see cref="PdfOutline.Issues"/>.
    ///     </para>
    /// </remarks>
    /// <exception cref="ObjectDisposedException">Thrown when the document has been disposed.</exception>
    public PdfOutline Outline
    {
        get
        {
            ThrowIfDisposed();
            lock (_outlineLock)
            {
                return _outline ??= ReadOutline();
            }
        }
    }

    /// <summary>
    ///     Reads the outline, treating a catalog that cannot be loaded as one without an outline.
    /// </summary>
    /// <returns>The outline.</returns>
    /// <exception cref="ObjectDisposedException">Thrown when the document has been disposed.</exception>
    private PdfOutline ReadOutline()
    {
        try
        {
            return PdfOutline.Read(Catalog, this);
        }
        catch (PdfException)
        {
            // A catalog that cannot be loaded has no usable outline
            return PdfOutline.Read(new PdfDictionary(), this);
        }
    }
}
