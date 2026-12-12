using System.Globalization;

namespace DemaConsulting.PdfKit;

/// <summary>
///     The page label members of <see cref="PdfDocument"/>: the snapshot of the document's page label ranges and the
///     label of each page.
/// </summary>
public sealed partial class PdfDocument
{
    /// <summary>
    ///     The page labels snapshot, read on first access; null when the document has none.
    /// </summary>
    private PdfPageLabels? _pageLabels;

    /// <summary>
    ///     Whether <see cref="_pageLabels"/> has been read.
    /// </summary>
    private bool _pageLabelsRead;

    /// <summary>
    ///     Gets the document's page label ranges, or null when the catalog has no <c>/PageLabels</c> number tree.
    /// </summary>
    /// <remarks>
    ///     <para>
    ///         Read on first access and cached: the snapshot does not follow later edits of the document. Use
    ///         <see cref="GetPageLabel(int)"/> for the label of a page, which also works for a document without
    ///         labels.
    ///     </para>
    ///     <para>
    ///         Reading never throws for malformed data; a catalog that cannot be loaded reads as no labels. The defects
    ///         found are in <see cref="PdfPageLabels.Issues"/>.
    ///     </para>
    /// </remarks>
    /// <exception cref="ObjectDisposedException">Thrown when the document has been disposed.</exception>
    public PdfPageLabels? PageLabels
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
                    _pageLabels = null;
                }

                _pageLabelsRead = true;
            }

            return _pageLabels;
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
        if (PageLabels is { } labels)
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
        if (PageLabels is { } labels)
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
