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
    private readonly Lock _outlineLock = new();

    /// <summary>
    ///     The outline snapshot, read on first access.
    /// </summary>
    private PdfOutline? _outline;

    /// <summary>
    ///     The outline builder, created on first access.
    /// </summary>
    private PdfOutlineBuilder? _outlineBuilder;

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

            // Items added through the builder are written first, so that the snapshot includes them
            _outlineBuilder?.Complete();
            lock (_outlineLock)
            {
                return _outline ??= ReadOutline();
            }
        }
    }

    /// <summary>
    ///     Gets the builder that writes the outline (bookmarks) of this document.
    /// </summary>
    /// <remarks>
    ///     Created on first access. Nothing is added to the document until an item is added; see
    ///     <see cref="PdfOutlineBuilder"/> for what it writes, how saving completes the outline, and how it combines
    ///     with an outline the document already has.
    /// </remarks>
    /// <example>
    ///     Write a two-level outline with named and explicit destinations:
    ///     <code language="csharp">
    ///     using DemaConsulting.PdfKit;
    ///
    ///     using var document = PdfDocument.Create();
    ///     var first = document.AddPage(PdfPageSize.A4);
    ///     var second = document.AddPage(PdfPageSize.A4);
    ///
    ///     var chapter = document.OutlineBuilder.Add("Chapter 1", PdfDestinationTarget.Fit(first), isOpen: true);
    ///     chapter.Add("Section 1.1", PdfDestinationTarget.Position(first, 72, 500));
    ///     chapter.Add("Section 1.2", PdfDestinationTarget.Named("sec-1-2"));
    ///     document.OutlineBuilder.Add("Appendix", PdfDestinationTarget.Fit(second), style: PdfOutlineItemStyles.Bold);
    ///
    ///     document.Save("outlined.pdf");
    ///     </code>
    /// </example>
    /// <exception cref="ObjectDisposedException">Thrown when the document has been disposed.</exception>
    public PdfOutlineBuilder OutlineBuilder
    {
        get
        {
            ThrowIfDisposed();
            return _outlineBuilder ??= new PdfOutlineBuilder(this, AddObject, _tracker.Set);
        }
    }

    /// <summary>
    ///     Discards the outline snapshot, so that the next read of <see cref="Outline"/> reads the written outline.
    /// </summary>
    internal void InvalidateOutline()
    {
        lock (_outlineLock)
        {
            _outline = null;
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
