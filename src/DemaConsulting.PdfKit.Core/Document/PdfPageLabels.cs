using System.Collections;
using System.Globalization;

namespace DemaConsulting.PdfKit;

/// <summary>
///     The page labels of a document: the ranges of its page label number tree, and the label each page has, such as
///     <c>iv</c>, <c>A-12</c>, or <c>7</c>.
/// </summary>
/// <remarks>
///     <para>
///         A viewer shows page labels instead of page numbers when the catalog has a <c>/PageLabels</c> number tree
///         (ISO 32000-2 §12.4.2): front matter numbered with lowercase Roman numerals, then the body numbered from 1,
///         an appendix with an <c>A-</c> prefix. <see cref="PdfDocument.PageLabels"/> returns the snapshot, which is not
///         present (<see cref="IsPresent"/> is false, and it has no ranges) when the document has no page label tree; <see cref="PdfDocument.GetPageLabel(int)"/> and
///         <see cref="PdfPage.Label"/> give the label of a page whether or not the document has labels.
///     </para>
///     <para>
///         <b>The list.</b> The collection is the read-only list of the <see cref="PdfPageLabelRange"/> entries in order
///         of their start page. The number tree's keys are zero-based page indexes. A page before the first range (a
///         file whose first key is not 0) has the default label, its decimal one-based page number, and the reading
///         reports one defect.
///     </para>
///     <para>
///         <b>Labels.</b> The label of a page is the range's <see cref="PdfPageLabelRange.Prefix"/> followed by the
///         page's number written in the range's <see cref="PdfPageLabelRange.Style"/>; the number is
///         <see cref="PdfPageLabelRange.FirstNumber"/> plus the page's distance from the start of the range. A range
///         without a style has the prefix alone as the label of each of its pages, so labels can repeat, and
///         <see cref="TryGetPageIndex(string, out int)"/> finds the first page that has a label. Roman numerals use
///         the standard subtractive notation (<c>IV</c>, <c>IX</c>, <c>XL</c>), with <c>M</c> repeated from 4000 on;
///         letters count A to Z, then AA to ZZ, then AAA to ZZZ. A number whose Roman or letter form would be longer
///         than about 1,024 characters (a hostile <c>/St</c>) is written with decimal digits instead, and the reading
///         reports it.
///     </para>
///     <para>
///         <b>Hostile files.</b> The reading never throws for malformed data and cannot be made to loop: the number
///         tree is read with the bounds of the number tree reader (32 levels, 1,048,576 entries, cycles and shared
///         nodes end), at most 100,000 ranges are kept (the ones with the lowest start pages), and a prefix is cut at
///         1,024 characters. A range that cannot be read is skipped and reported in <see cref="Issues"/>; a limit is
///         reported there too, with <see cref="IsTruncated"/> set. An unknown style, a start number that is not a
///         positive integer, and a prefix that is not a text string are reported and read as absent.
///     </para>
///     <para>
///         The snapshot is read once, when first requested, and does not follow later edits of the document, in
///         particular not the insertion or removal of pages; the label of a page is computed from the stored ranges and
///         the page count at the time of the call. It is thread-safe. Instances are created only by the library.
///     </para>
/// </remarks>
public sealed partial class PdfPageLabels : IReadOnlyList<PdfPageLabelRange>
{
    /// <summary>
    ///     The largest number of ranges kept.
    /// </summary>
    internal const int MaxRanges = 100_000;

    /// <summary>
    ///     The longest prefix kept, in characters.
    /// </summary>
    internal const int MaxPrefixLength = 1_024;

    /// <summary>
    ///     The longest Roman or letter form of a number written; a larger number is written in decimal digits.
    /// </summary>
    internal const int MaxNumeralLength = 1_024;

    /// <summary>
    ///     The Roman numerals of the hundreds 0 to 900.
    /// </summary>
    private static readonly string[] RomanHundreds = ["", "C", "CC", "CCC", "CD", "D", "DC", "DCC", "DCCC", "CM"];

    /// <summary>
    ///     The Roman numerals of the tens 0 to 90.
    /// </summary>
    private static readonly string[] RomanTens = ["", "X", "XX", "XXX", "XL", "L", "LX", "LXX", "LXXX", "XC"];

    /// <summary>
    ///     The Roman numerals of the units 0 to 9.
    /// </summary>
    private static readonly string[] RomanUnits = ["", "I", "II", "III", "IV", "V", "VI", "VII", "VIII", "IX"];

    /// <summary>
    ///     The ranges, ordered by start page.
    /// </summary>
    private readonly List<PdfPageLabelRange> _ranges = [];

    /// <summary>
    ///     The issues found while reading.
    /// </summary>
    private readonly IssueLog _log = new(IssueFactory.CreateMetadataDefect, "page label");

    /// <summary>
    ///     Guards <see cref="_reverse"/>.
    /// </summary>
    private readonly Lock _lock = new();

    /// <summary>
    ///     The document, which gives the number of pages.
    /// </summary>
    private readonly PdfDocument _document;

    /// <summary>
    ///     The page index of each label for <see cref="_reverseCount"/> pages, built on first use.
    /// </summary>
    private Dictionary<string, int>? _reverse;

    /// <summary>
    ///     The page count <see cref="_reverse"/> was built for.
    /// </summary>
    private int _reverseCount;

    /// <summary>
    ///     Initializes a new instance of the <see cref="PdfPageLabels"/> class without ranges.
    /// </summary>
    /// <param name="document">The document the labels belong to.</param>
    /// <param name="isPresent">Whether the catalog has a page label number tree.</param>
    private PdfPageLabels(PdfDocument document, bool isPresent = true)
    {
        _document = document;
        IsPresent = isPresent;
    }

    /// <summary>
    ///     Gets whether the document has page labels: the catalog has a <c>/PageLabels</c> number tree.
    /// </summary>
    /// <remarks>
    ///     A document without page labels has page labels that are not present: the list is empty and the label of every
    ///     page is its decimal one-based page number. <see cref="PdfDocument.PageLabels"/> is never null.
    /// </remarks>
    public bool IsPresent { get; }

    /// <summary>
    ///     Gets the number of ranges.
    /// </summary>
    public int Count => _ranges.Count;

    /// <summary>
    ///     Gets whether a limit cut the reading short, so that the list is incomplete. Whenever it is set,
    ///     <see cref="Issues"/> has an issue of kind <see cref="PdfIssueKind.LimitReached"/> that says which
    ///     limit.
    /// </summary>
    public bool IsTruncated => _log.IsTruncated;

    /// <summary>
    ///     Gets the defects found while reading, in the order found: those of kind
    ///     <see cref="PdfIssueKind.MetadataDefect"/>, and <see cref="PdfIssueKind.LimitReached"/>
    ///     for a limit with <see cref="PdfIssue.LimitName"/> <c>PageLabelEntries</c>,
    ///     <c>PageLabelTreeDepth</c>, or <c>PageLabelRanges</c>; empty when there are none.
    /// </summary>
    /// <remarks>
    ///     A snapshot is returned on each call. Each distinct message is reported once. At most 100 defects are kept,
    ///     followed by one issue that says so; issues that report a limit are always kept.
    /// </remarks>
    public IReadOnlyList<PdfIssue> Issues => _log.Snapshot();

    /// <summary>
    ///     Gets the range at an index.
    /// </summary>
    /// <param name="index">The zero-based index, in order of start page.</param>
    /// <returns>The range.</returns>
    /// <exception cref="ArgumentOutOfRangeException">Thrown when <paramref name="index"/> is out of range.</exception>
    public PdfPageLabelRange this[int index] => _ranges[index];

    /// <summary>
    ///     Gets the label of a page.
    /// </summary>
    /// <remarks>
    ///     A page before the first range, and every page when the tree has no valid range, has its decimal one-based
    ///     page number as the label. The result is never null; it is empty for a page of a range that has neither a
    ///     style nor a prefix.
    /// </remarks>
    /// <param name="pageIndex">The zero-based page index.</param>
    /// <returns>The label.</returns>
    /// <exception cref="ArgumentOutOfRangeException">
    ///     Thrown when <paramref name="pageIndex"/> is negative or not less than the document's page count.
    /// </exception>
    /// <exception cref="ObjectDisposedException">Thrown when the document has been disposed.</exception>
    /// <exception cref="PdfFormatException">Thrown when the page tree cannot be read.</exception>
    public string GetLabel(int pageIndex)
    {
        var count = _document.PageCount;
        if (pageIndex < 0 || pageIndex >= count)
        {
            throw new ArgumentOutOfRangeException(nameof(pageIndex), pageIndex, $"The page index must be at least 0 and less than the page count {count.ToString(CultureInfo.InvariantCulture)}.");
        }

        return LabelOf(pageIndex);
    }

    /// <summary>
    ///     Finds the first page that has a label.
    /// </summary>
    /// <remarks>
    ///     The comparison is ordinal (case and accents matter). Labels can repeat; the first page in document order
    ///     wins. The lookup is built over the page count the first time it is needed and rebuilt when the page count
    ///     has changed.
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
        var count = _document.PageCount;
        Dictionary<string, int> reverse;
        lock (_lock)
        {
            if (_reverse is null || _reverseCount != count)
            {
                var built = new Dictionary<string, int>(StringComparer.Ordinal);
                for (var index = 0; index < count; index++)
                {
                    built.TryAdd(LabelOf(index), index);
                }

                _reverse = built;
                _reverseCount = count;
            }

            reverse = _reverse;
        }

        if (reverse.TryGetValue(label, out var found))
        {
            pageIndex = found;
            return true;
        }

        pageIndex = -1;
        return false;
    }

    /// <summary>
    ///     Gets an enumerator over the ranges.
    /// </summary>
    /// <returns>The enumerator.</returns>
    public IEnumerator<PdfPageLabelRange> GetEnumerator() => _ranges.GetEnumerator();

    /// <summary>
    ///     Gets an enumerator over the ranges.
    /// </summary>
    /// <returns>The enumerator.</returns>
    IEnumerator IEnumerable.GetEnumerator() => GetEnumerator();

    /// <summary>
    ///     Gets the default label of a page: its decimal one-based page number.
    /// </summary>
    /// <param name="pageIndex">The zero-based page index.</param>
    /// <returns>The label.</returns>
    internal static string DefaultLabel(int pageIndex) => (pageIndex + 1L).ToString(CultureInfo.InvariantCulture);

    /// <summary>
    ///     Writes a page number in a style.
    /// </summary>
    /// <param name="style">The style.</param>
    /// <param name="number">The number, at least 1.</param>
    /// <returns>
    ///     The number as text; for a Roman or letter form that would be longer than <see cref="MaxNumeralLength"/>,
    ///     the decimal digits; empty for <see cref="PdfPageLabelStyle.None"/>.
    /// </returns>
    internal static string FormatNumber(PdfPageLabelStyle style, long number)
    {
        var decimalDigits = number.ToString(CultureInfo.InvariantCulture);
        switch (style)
        {
            case PdfPageLabelStyle.DecimalArabic:
                return decimalDigits;
            case PdfPageLabelStyle.UpperRoman:
            case PdfPageLabelStyle.LowerRoman:
                if (IsTooLong(style, number))
                {
                    return decimalDigits;
                }

                var roman = new string('M', (int)(number / 1000)) +
                    RomanHundreds[(int)(number % 1000 / 100)] +
                    RomanTens[(int)(number % 100 / 10)] +
                    RomanUnits[(int)(number % 10)];
                return style == PdfPageLabelStyle.UpperRoman ? roman : roman.ToLowerInvariant();
            case PdfPageLabelStyle.UpperLetters:
            case PdfPageLabelStyle.LowerLetters:
                if (IsTooLong(style, number))
                {
                    return decimalDigits;
                }

                var letter = (char)((style == PdfPageLabelStyle.UpperLetters ? 'A' : 'a') + (int)((number - 1) % 26));
                return new string(letter, (int)((number - 1) / 26) + 1);
            default:
                return string.Empty;
        }
    }

    /// <summary>
    ///     Gets whether the Roman or letter form of a number would be longer than <see cref="MaxNumeralLength"/>.
    /// </summary>
    /// <param name="style">The style.</param>
    /// <param name="number">The number, at least 1.</param>
    /// <returns><see langword="true"/> for a Roman or letter style and a number too large for it.</returns>
    internal static bool IsTooLong(PdfPageLabelStyle style, long number) => style switch
    {
        PdfPageLabelStyle.UpperRoman or PdfPageLabelStyle.LowerRoman => number / 1000 > MaxNumeralLength - 15,
        PdfPageLabelStyle.UpperLetters or PdfPageLabelStyle.LowerLetters => (number - 1) / 26 + 1 > MaxNumeralLength,
        _ => false,
    };

    /// <summary>
    ///     Computes the label of a page that is known to exist.
    /// </summary>
    /// <param name="pageIndex">The zero-based page index.</param>
    /// <returns>The label.</returns>
    private string LabelOf(int pageIndex)
    {
        // The last range that starts at or before the page (the ranges are in order of start page)
        int low = 0, high = _ranges.Count - 1, found = -1;
        while (low <= high)
        {
            var middle = low + ((high - low) / 2);
            if (_ranges[middle].StartPageIndex <= pageIndex)
            {
                found = middle;
                low = middle + 1;
            }
            else
            {
                high = middle - 1;
            }
        }

        if (found < 0)
        {
            return DefaultLabel(pageIndex);
        }

        var range = _ranges[found];
        var number = range.FirstNumber + ((long)pageIndex - range.StartPageIndex);
        return (range.Prefix ?? string.Empty) + FormatNumber(range.Style, number);
    }
}
