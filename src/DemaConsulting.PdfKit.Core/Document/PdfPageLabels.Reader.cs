using System.Globalization;
using DemaConsulting.PdfKit.Objects;

namespace DemaConsulting.PdfKit;

/// <summary>
///     The reader of <see cref="PdfPageLabels"/>: reads the page label number tree into ranges.
/// </summary>
public sealed partial class PdfPageLabels
{
    /// <summary>
    ///     Reads the page labels of a catalog.
    /// </summary>
    /// <param name="catalog">The catalog.</param>
    /// <param name="document">The document the catalog belongs to.</param>
    /// <returns>The snapshot; one that is not present (see <see cref="IsPresent"/>) when the catalog has no <c>/PageLabels</c> number tree.</returns>
    /// <exception cref="ObjectDisposedException">Thrown when the document has been disposed.</exception>
    internal static PdfPageLabels Read(PdfDictionary catalog, PdfDocument document)
    {
        if (PdfForm.ReadEntry(catalog, "PageLabels", document) is not PdfDictionary root)
        {
            return CreateAbsent(document);
        }

        var labels = new PdfPageLabels(document);
        labels.ReadRanges(root);
        return labels;
    }

    /// <summary>
    ///     Creates the page labels of a document that has none.
    /// </summary>
    /// <param name="document">The document.</param>
    /// <returns>Page labels that are not present.</returns>
    internal static PdfPageLabels CreateAbsent(PdfDocument document) => new(document, isPresent: false);

    /// <summary>
    ///     Reads the ranges of a number tree.
    /// </summary>
    /// <param name="root">The root node of the tree.</param>
    /// <exception cref="ObjectDisposedException">Thrown when the document has been disposed.</exception>
    private void ReadRanges(PdfDictionary root)
    {
        var pairs = NumberTreeReader.ReadAll(root, _document, out var cutoff);
        if (cutoff.HasFlag(NameTreeReader.Cutoffs.Entries))
        {
            _log.AddLimit(
                $"The page label number tree has more than {NumberTreeReader.MaxNodes.ToString(CultureInfo.InvariantCulture)} entries; later ranges are not read.",
                "PageLabelEntries",
                NumberTreeReader.MaxNodes);
        }

        if (cutoff.HasFlag(NameTreeReader.Cutoffs.Depth))
        {
            _log.AddLimit(
                $"The page label number tree is nested deeper than {NumberTreeReader.MaxDepth.ToString(CultureInfo.InvariantCulture)} levels; the ranges below that depth are not read.",
                "PageLabelTreeDepth",
                NumberTreeReader.MaxDepth);
        }

        // Ranges are applied in order of start page, whatever the order of the tree's pairs
        foreach (var (key, value) in pairs.OrderBy(pair => pair.Key))
        {
            if (key is < 0 or > int.MaxValue)
            {
                _log.AddDefect($"A page label range starts at page index {key.ToString(CultureInfo.InvariantCulture)}, which is not a page index; it is skipped");
                continue;
            }

            if (NameTreeReader.TryResolve(value, _document) is not PdfDictionary dictionary)
            {
                _log.AddDefect($"The page label range at page index {key.ToString(CultureInfo.InvariantCulture)} is not a dictionary; it is skipped");
                continue;
            }

            if (_ranges.Count >= MaxRanges)
            {
                _log.AddLimit(
                    $"The page labels have more than {MaxRanges.ToString(CultureInfo.InvariantCulture)} ranges; later ranges are not kept.",
                    "PageLabelRanges",
                    MaxRanges);
                break;
            }

            _ranges.Add(ReadRange((int)key, dictionary));
        }

        if (_ranges.Count > 0 && _ranges[0].StartPageIndex > 0)
        {
            _log.AddDefect(
                $"The first page label range starts at page {(_ranges[0].StartPageIndex + 1L).ToString(CultureInfo.InvariantCulture)}, not page 1; " +
                "the earlier pages are labeled with their decimal page numbers");
        }
    }

    /// <summary>
    ///     Reads one page label dictionary.
    /// </summary>
    /// <param name="start">The start page index, which is the tree key.</param>
    /// <param name="dictionary">The page label dictionary.</param>
    /// <returns>The range.</returns>
    /// <exception cref="ObjectDisposedException">Thrown when the document has been disposed.</exception>
    private PdfPageLabelRange ReadRange(int start, PdfDictionary dictionary)
    {
        var where = $"The page label range at page index {start.ToString(CultureInfo.InvariantCulture)}";
        var style = ReadStyle(PdfForm.ReadEntry(dictionary, "S", _document), where);

        // The prefix is a text string; an empty one is no prefix
        string? prefix = null;
        var prefixEntry = PdfForm.ReadEntry(dictionary, "P", _document);
        if (prefixEntry is PdfString text)
        {
            var value = PdfEmbeddedFiles.Truncate(text.ToText(), MaxPrefixLength, $"{where} has a prefix that", _log);
            prefix = value.Length == 0 ? null : value;
        }
        else if (prefixEntry is not null)
        {
            _log.AddDefect($"{where} has a prefix (/P) that is not a text string; it is ignored");
        }

        // The first number is a positive integer; it defaults to 1
        var first = 1;
        var firstEntry = PdfForm.ReadEntry(dictionary, "St", _document);
        if (firstEntry is PdfInteger { Value: >= 1 and <= int.MaxValue } number)
        {
            first = (int)number.Value;
        }
        else if (firstEntry is not null)
        {
            _log.AddDefect($"{where} has a first number (/St) that is not a positive integer; 1 is used");
        }

        if (IsTooLong(style, first))
        {
            _log.AddDefect($"{where} has a first number ({first.ToString(CultureInfo.InvariantCulture)}) that is too large for its style; decimal digits are used");
        }

        return new PdfPageLabelRange(start, style, prefix, first);
    }

    /// <summary>
    ///     Reads the style of a page label dictionary.
    /// </summary>
    /// <param name="entry">The resolved <c>/S</c> entry, or null.</param>
    /// <param name="where">The start of a message that says which range it is.</param>
    /// <returns>The style; <see cref="PdfPageLabelStyle.None"/> when the entry is absent or not understood.</returns>
    private PdfPageLabelStyle ReadStyle(PdfObject? entry, string where)
    {
        if (entry is null)
        {
            return PdfPageLabelStyle.None;
        }

        var style = entry is PdfName name
            ? name.Value switch
            {
                "D" => PdfPageLabelStyle.DecimalArabic,
                "R" => PdfPageLabelStyle.UpperRoman,
                "r" => PdfPageLabelStyle.LowerRoman,
                "A" => PdfPageLabelStyle.UpperLetters,
                "a" => PdfPageLabelStyle.LowerLetters,
                _ => PdfPageLabelStyle.None,
            }
            : PdfPageLabelStyle.None;
        if (style == PdfPageLabelStyle.None)
        {
            _log.AddDefect($"{where} has a style (/S) that is not understood; the range has no page number");
        }

        return style;
    }
}
