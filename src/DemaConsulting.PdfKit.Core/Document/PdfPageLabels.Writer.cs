using System.Globalization;
using DemaConsulting.PdfKit.Objects;

namespace DemaConsulting.PdfKit;

/// <summary>
///     The writer of <see cref="PdfPageLabels"/>: checks the ranges of a document's page labels and turns them into the
///     pairs of the catalog's <c>/PageLabels</c> number tree.
/// </summary>
public sealed partial class PdfPageLabels
{
    /// <summary>
    ///     The <c>/S</c> entry of a page label dictionary: the numbering style.
    /// </summary>
    private static readonly PdfName StyleKey = new("S");

    /// <summary>
    ///     The <c>/St</c> entry of a page label dictionary: the number of the first page of the range.
    /// </summary>
    private static readonly PdfName FirstNumberKey = new("St");

    /// <summary>
    ///     Checks the ranges of a document's page labels (ISO 32000-2 §12.4.2) and copies them.
    /// </summary>
    /// <remarks>
    ///     The first range must start at page index 0 so that every page has a label, the ranges must start at strictly
    ///     ascending pages, each first number must be at least 1 and not too large for its style, and each prefix must
    ///     not be longer than the reader keeps; these are the rules the reader applies, so what is accepted here reads
    ///     back unchanged (apart from an empty prefix, which reads back as none).
    /// </remarks>
    /// <param name="ranges">The ranges; must not be null.</param>
    /// <returns>The checked ranges in order; not empty.</returns>
    /// <exception cref="ArgumentNullException">Thrown when <paramref name="ranges"/> is null.</exception>
    /// <exception cref="ArgumentException">
    ///     Thrown when there are no ranges or more than 100000, a range is null, the first range does not start at page
    ///     index 0, the start pages are not strictly ascending, or a prefix is too long.
    /// </exception>
    /// <exception cref="ArgumentOutOfRangeException">
    ///     Thrown when a first number is less than 1 or too large for its style, or a style is not defined.
    /// </exception>
    internal static List<PdfPageLabelRange> ValidateRanges(IEnumerable<PdfPageLabelRange> ranges)
    {
        ArgumentNullException.ThrowIfNull(ranges);
        var list = new List<PdfPageLabelRange>(ranges);
        if (list.Count == 0 || list.Count > MaxRanges)
        {
            throw new ArgumentException($"There must be between 1 and {MaxRanges.ToString(CultureInfo.InvariantCulture)} page label ranges; use RemovePageLabels to remove the labels.", nameof(ranges));
        }

        for (var index = 0; index < list.Count; index++)
        {
            var range = list[index] ?? throw new ArgumentException("A page label range must not be null.", nameof(ranges));
            RequireValid(range, index == 0 ? null : list[index - 1]);
        }

        if (list[0].StartPageIndex != 0)
        {
            throw new ArgumentException("The first page label range must start at page index 0, so that every page has a label.", nameof(ranges));
        }

        return list;
    }

    /// <summary>
    ///     Converts checked ranges to the pairs of the number tree: the start page index and the page label dictionary.
    /// </summary>
    /// <param name="ranges">The ranges from <see cref="ValidateRanges"/>.</param>
    /// <returns>The pairs, with strictly ascending keys.</returns>
    internal static List<KeyValuePair<long, PdfObject>> ToTreePairs(IReadOnlyList<PdfPageLabelRange> ranges)
    {
        var pairs = new List<KeyValuePair<long, PdfObject>>(ranges.Count);
        foreach (var range in ranges)
        {
            var dictionary = new PdfDictionary();
            if (StyleName(range.Style) is { } style)
            {
                dictionary[StyleKey] = style;
            }

            if (!string.IsNullOrEmpty(range.Prefix))
            {
                dictionary[PdfNames.P] = PdfString.FromText(range.Prefix);
            }

            if (range.FirstNumber != 1)
            {
                dictionary[FirstNumberKey] = new PdfInteger(range.FirstNumber);
            }

            pairs.Add(KeyValuePair.Create((long)range.StartPageIndex, (PdfObject)dictionary));
        }

        return pairs;
    }

    /// <summary>
    ///     Checks one range against the rules of the reader and against the range before it.
    /// </summary>
    /// <param name="range">The range.</param>
    /// <param name="previous">The range before it, or <see langword="null"/> for the first.</param>
    /// <exception cref="ArgumentException">Thrown when the range does not start after the previous one or its prefix is too long.</exception>
    /// <exception cref="ArgumentOutOfRangeException">Thrown when the first number or the style is not valid.</exception>
    private static void RequireValid(PdfPageLabelRange range, PdfPageLabelRange? previous)
    {
        if (range.StartPageIndex < 0 || (previous is not null && range.StartPageIndex <= previous.StartPageIndex))
        {
            throw new ArgumentException("The page label ranges must start at strictly ascending, non-negative page indexes.", nameof(range));
        }

        if (!Enum.IsDefined(range.Style))
        {
            throw new ArgumentOutOfRangeException(nameof(range), range.Style, "The page label style is not defined.");
        }

        if (range.FirstNumber < 1)
        {
            throw new ArgumentOutOfRangeException(nameof(range), range.FirstNumber, "The first number of a page label range must be at least 1.");
        }

        if (IsTooLong(range.Style, range.FirstNumber))
        {
            throw new ArgumentOutOfRangeException(nameof(range), range.FirstNumber, "The first number is too large for the style of the page label range.");
        }

        if (range.Prefix is { Length: > MaxPrefixLength })
        {
            throw new ArgumentException($"The prefix of a page label range must not be longer than {MaxPrefixLength.ToString(CultureInfo.InvariantCulture)} characters.", nameof(range));
        }
    }

    /// <summary>
    ///     Gets the <c>/S</c> name of a style.
    /// </summary>
    /// <param name="style">The style.</param>
    /// <returns>The name, or <see langword="null"/> for <see cref="PdfPageLabelStyle.None"/>.</returns>
    private static PdfName? StyleName(PdfPageLabelStyle style) => style switch
    {
        PdfPageLabelStyle.DecimalArabic => new PdfName("D"),
        PdfPageLabelStyle.UpperRoman => new PdfName("R"),
        PdfPageLabelStyle.LowerRoman => new PdfName("r"),
        PdfPageLabelStyle.UpperLetters => new PdfName("A"),
        PdfPageLabelStyle.LowerLetters => new PdfName("a"),
        _ => null,
    };
}
