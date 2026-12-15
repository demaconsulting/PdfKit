using System.Globalization;
using DemaConsulting.PdfKit.Objects;

namespace DemaConsulting.PdfKit;

/// <summary>
///     The page label members of <see cref="PdfDocument"/>: the snapshot of the document's page label ranges and the
///     label of each page.
/// </summary>
public sealed partial class PdfDocument
{
    /// <summary>
    ///     The catalog entry of the page labels number tree.
    /// </summary>
    private static readonly PdfName PageLabelsKey = new("PageLabels");
    /// <summary>
    ///     The page labels snapshot, read on first access; not present when the document has none.
    /// </summary>
    private PdfPageLabels? _pageLabels;

    /// <summary>
    ///     Whether <see cref="_pageLabels"/> has been read.
    /// </summary>
    private bool _pageLabelsRead;

    /// <summary>
    ///     The pool of the node objects of the page label number tree this document wrote, reused when it writes the
    ///     labels again.
    /// </summary>
    private TreeNodePool? _pageLabelPool;

    /// <summary>
    ///     Sets the page labels of the document: the ranges of pages that are labeled in the same way, written as the
    ///     catalog's <c>/PageLabels</c> number tree (ISO 32000-2 §12.4.2).
    /// </summary>
    /// <remarks>
    ///     <para>
    ///         The ranges are the counterpart of the <see cref="PageLabels"/> read model, so what is written reads back
    ///         as the same ranges: for example front matter in lowercase Roman numerals and the body in decimal from 1
    ///         is <c>[new(0, LowerRoman, null, 1), new(4, DecimalArabic, null, 1)]</c>. The first range must start at
    ///         page index 0 so that every page has a label, the start pages must be strictly ascending, each first
    ///         number must be at least 1 (and not too large for its style), and a prefix must not be longer than 1024
    ///         characters; an empty prefix is written as none. The ranges are not checked against the page count, so the
    ///         labels may be set before the pages are added.
    ///     </para>
    ///     <para>
    ///         The labels replace any labels the document has: the new number tree is written at once (a single node for
    ///         up to 32 ranges, otherwise a balanced tree), the catalog's <c>/PageLabels</c> entry refers to it, and
    ///         <see cref="PageLabels"/>, <see cref="GetPageLabel(int)"/>, and <see cref="PdfPage.Label"/> reflect it
    ///         immediately. Calling the method again reuses the objects of the earlier call. It works for a new document
    ///         and for an opened one saved in full or incrementally.
    ///     </para>
    /// </remarks>
    /// <param name="ranges">The ranges; must not be null or empty.</param>
    /// <exception cref="ArgumentNullException">Thrown when <paramref name="ranges"/> is null.</exception>
    /// <exception cref="ArgumentException">
    ///     Thrown when there are no ranges, a range is null, the first range does not start at page index 0, the start
    ///     pages are not strictly ascending, or a prefix is too long.
    /// </exception>
    /// <exception cref="ArgumentOutOfRangeException">
    ///     Thrown when a first number is less than 1 or too large for its style, or a style is not defined.
    /// </exception>
    /// <exception cref="ObjectDisposedException">Thrown when the document has been disposed.</exception>
    /// <exception cref="InvalidOperationException">Thrown when no object number is left for a node.</exception>
    /// <exception cref="PdfFormatException">Thrown when the catalog cannot be loaded.</exception>
    public void SetPageLabels(IEnumerable<PdfPageLabelRange> ranges)
    {
        ArgumentNullException.ThrowIfNull(ranges);
        ThrowIfDisposed();
        var checkedRanges = PdfPageLabels.ValidateRanges(ranges);
        var catalog = Catalog;
        var pool = _pageLabelPool ??= new TreeNodePool(AddObject, _tracker.Set);
        pool.Begin();
        catalog[PageLabelsKey] = TreeWriter.WriteNumberTree(PdfPageLabels.ToTreePairs(checkedRanges), pool.Node);
        pool.Retire();
        InvalidatePageLabels();
    }

    /// <summary>
    ///     Removes the page labels of the document by removing the catalog's <c>/PageLabels</c> entry.
    /// </summary>
    /// <remarks>
    ///     Does nothing when the catalog has no such entry. The number tree objects are not deleted: a full save drops
    ///     them unless something else refers to them, and an incremental save writes the changed catalog.
    ///     <see cref="PageLabels"/> is then not present and every page is labeled with its decimal page number.
    /// </remarks>
    /// <exception cref="ObjectDisposedException">Thrown when the document has been disposed.</exception>
    /// <exception cref="PdfFormatException">Thrown when the catalog cannot be loaded.</exception>
    public void RemovePageLabels()
    {
        ThrowIfDisposed();
        var catalog = Catalog;
        if (catalog.ContainsKey(PageLabelsKey))
        {
            catalog.Remove(PageLabelsKey);
            InvalidatePageLabels();
        }
    }

    /// <summary>
    ///     Discards the page labels snapshot, so that the next read of <see cref="PageLabels"/> reads the catalog again.
    /// </summary>
    private void InvalidatePageLabels()
    {
        _pageLabels = null;
        _pageLabelsRead = false;
    }

    /// <summary>
    ///     Gets the document's page label ranges. It is never null: when the catalog has no <c>/PageLabels</c> number tree
    ///     the page labels are not present (<see cref="PdfPageLabels.IsPresent"/> is false) and have no ranges.
    /// </summary>
    /// <remarks>
    ///     <para>
    ///         Read on first access and cached: the snapshot does not follow later edits of the document (except that
    ///         <see cref="SetPageLabels(IEnumerable{PdfPageLabelRange})"/> and <see cref="RemovePageLabels"/> discard it).
    ///         Use
    ///         <see cref="GetPageLabel(int)"/> for the label of a page, which also works for a document without
    ///         labels.
    ///     </para>
    ///     <para>
    ///         Reading never throws for malformed data; a catalog that cannot be loaded reads as no labels. The defects
    ///         found are in <see cref="PdfPageLabels.Issues"/>.
    ///     </para>
    /// </remarks>
    /// <exception cref="ObjectDisposedException">Thrown when the document has been disposed.</exception>
    public PdfPageLabels PageLabels
    {
        get
        {
            ThrowIfDisposed();
            if (!_pageLabelsRead)
            {
                try
                {
                    _pageLabels = PdfPageLabels.Read(Catalog, this);
                }
                catch (PdfException)
                {
                    // A catalog that cannot be loaded has no usable labels
                    _pageLabels = PdfPageLabels.CreateAbsent(this);
                }

                _pageLabelsRead = true;
            }

            return _pageLabels!;
        }
    }

    /// <summary>
    ///     Gets the label of a page, as a viewer shows it: for example <c>iv</c>, <c>A-12</c>, or <c>7</c>.
    /// </summary>
    /// <remarks>
    ///     The label comes from <see cref="PageLabels"/> (see <see cref="PdfPageLabels"/> for how it is formed). A
    ///     document without page labels labels its pages with their decimal one-based page numbers, so the result is
    ///     never null.
    /// </remarks>
    /// <param name="pageIndex">The zero-based page index.</param>
    /// <returns>The label.</returns>
    /// <exception cref="ArgumentOutOfRangeException">
    ///     Thrown when <paramref name="pageIndex"/> is negative or not less than <see cref="PageCount"/>.
    /// </exception>
    /// <exception cref="ObjectDisposedException">Thrown when the document has been disposed.</exception>
    /// <exception cref="PdfFormatException">Thrown when the page tree cannot be read.</exception>
    public string GetPageLabel(int pageIndex)
    {
        ThrowIfDisposed();
        if (PageLabels is { IsPresent: true } labels)
        {
            return labels.GetLabel(pageIndex);
        }

        var count = PageCount;
        if (pageIndex < 0 || pageIndex >= count)
        {
            throw new ArgumentOutOfRangeException(nameof(pageIndex), pageIndex, $"The page index must be at least 0 and less than the page count {count.ToString(CultureInfo.InvariantCulture)}.");
        }

        return PdfPageLabels.DefaultLabel(pageIndex);
    }

    /// <summary>
    ///     Finds the first page that has a label, the reverse of <see cref="GetPageLabel(int)"/>.
    /// </summary>
    /// <remarks>
    ///     Uses <see cref="PageLabels"/> when the document has them (see <see cref="PdfPageLabels.TryGetPageIndex(string, out int)"/>);
    ///     otherwise the label is a decimal page number written without leading zeros or a sign, from 1 to
    ///     <see cref="PageCount"/>. The comparison is ordinal.
    /// </remarks>
    /// <param name="label">The label to look for; must not be null.</param>
    /// <param name="pageIndex">Receives the zero-based index of the first page with the label, or -1.</param>
    /// <returns><see langword="true"/> when a page has the label.</returns>
    /// <exception cref="ArgumentNullException">Thrown when <paramref name="label"/> is null.</exception>
    /// <exception cref="ObjectDisposedException">Thrown when the document has been disposed.</exception>
    /// <exception cref="PdfFormatException">Thrown when the page tree cannot be read.</exception>
    public bool TryGetPageIndex(string label, out int pageIndex)
    {
        ArgumentNullException.ThrowIfNull(label);
        ThrowIfDisposed();
        if (PageLabels is { IsPresent: true } labels)
        {
            return labels.TryGetPageIndex(label, out pageIndex);
        }

        // Without labels the label of a page is its decimal page number
        if (int.TryParse(label, NumberStyles.None, CultureInfo.InvariantCulture, out var number) &&
            number >= 1 &&
            number <= PageCount &&
            string.Equals(label, PdfPageLabels.DefaultLabel(number - 1), StringComparison.Ordinal))
        {
            pageIndex = number - 1;
            return true;
        }

        pageIndex = -1;
        return false;
    }
}
