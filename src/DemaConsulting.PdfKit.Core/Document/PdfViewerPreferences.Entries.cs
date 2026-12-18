using DemaConsulting.PdfKit.Objects;

namespace DemaConsulting.PdfKit;

/// <summary>
///     The entry tables of <see cref="PdfViewerPreferences"/>: the name of every enumeration value, the rule that
///     decides whether a stored value is usable, and the parsers that turn a stored value into a typed one.
/// </summary>
public sealed partial class PdfViewerPreferences
{
    /// <summary>
    ///     The most page ranges <c>/PrintPageRange</c> may hold before the entry is treated as malformed, so that a
    ///     hostile array cannot make each read expensive.
    /// </summary>
    internal const int MaxPrintPageRanges = 10_000;

    /// <summary>
    ///     The name of the <c>/Enforce</c> array element that makes a viewer refuse to override the print scaling.
    /// </summary>
    private const string PrintScalingName = "PrintScaling";

    /// <summary>
    ///     The names of the <see cref="PdfPageLayout"/> values, as the catalog's <c>/PageLayout</c> entry writes them.
    /// </summary>
    internal static readonly NameMap<PdfPageLayout> PageLayoutNames = new(
        (PdfPageLayout.SinglePage, "SinglePage"),
        (PdfPageLayout.OneColumn, "OneColumn"),
        (PdfPageLayout.TwoColumnLeft, "TwoColumnLeft"),
        (PdfPageLayout.TwoColumnRight, "TwoColumnRight"),
        (PdfPageLayout.TwoPageLeft, "TwoPageLeft"),
        (PdfPageLayout.TwoPageRight, "TwoPageRight"));

    /// <summary>
    ///     The names of the <see cref="PdfPageMode"/> values, as the catalog's <c>/PageMode</c> entry writes them.
    /// </summary>
    internal static readonly NameMap<PdfPageMode> PageModeNames = new(
        (PdfPageMode.UseNone, "UseNone"),
        (PdfPageMode.UseOutlines, "UseOutlines"),
        (PdfPageMode.UseThumbs, "UseThumbs"),
        (PdfPageMode.FullScreen, "FullScreen"),
        (PdfPageMode.UseOptionalContent, "UseOC"),
        (PdfPageMode.UseAttachments, "UseAttachments"));

    /// <summary>
    ///     The names of the <see cref="PdfNonFullScreenPageMode"/> values.
    /// </summary>
    private static readonly NameMap<PdfNonFullScreenPageMode> NonFullScreenPageModeNames = new(
        (PdfNonFullScreenPageMode.UseNone, "UseNone"),
        (PdfNonFullScreenPageMode.UseOutlines, "UseOutlines"),
        (PdfNonFullScreenPageMode.UseThumbs, "UseThumbs"),
        (PdfNonFullScreenPageMode.UseOptionalContent, "UseOC"));

    /// <summary>
    ///     The names of the <see cref="PdfReadingDirection"/> values.
    /// </summary>
    private static readonly NameMap<PdfReadingDirection> DirectionNames = new(
        (PdfReadingDirection.LeftToRight, "L2R"),
        (PdfReadingDirection.RightToLeft, "R2L"));

    /// <summary>
    ///     The names of the <see cref="PdfPageBox"/> values.
    /// </summary>
    private static readonly NameMap<PdfPageBox> PageBoxNames = new(
        (PdfPageBox.MediaBox, "MediaBox"),
        (PdfPageBox.CropBox, "CropBox"),
        (PdfPageBox.BleedBox, "BleedBox"),
        (PdfPageBox.TrimBox, "TrimBox"),
        (PdfPageBox.ArtBox, "ArtBox"));

    /// <summary>
    ///     The names of the <see cref="PdfPrintScaling"/> values.
    /// </summary>
    private static readonly NameMap<PdfPrintScaling> PrintScalingNames = new(
        (PdfPrintScaling.AppDefault, "AppDefault"),
        (PdfPrintScaling.None, "None"));

    /// <summary>
    ///     The names of the <see cref="PdfDuplexMode"/> values.
    /// </summary>
    private static readonly NameMap<PdfDuplexMode> DuplexNames = new(
        (PdfDuplexMode.Simplex, "Simplex"),
        (PdfDuplexMode.DuplexFlipShortEdge, "DuplexFlipShortEdge"),
        (PdfDuplexMode.DuplexFlipLongEdge, "DuplexFlipLongEdge"));

    /// <summary>
    ///     The rules that say what a usable value of each entry looks like, in the order <see cref="Issues"/> reports
    ///     them. An entry that is present but fails its rule reads as <see langword="null"/> and is reported.
    /// </summary>
    private static readonly EntryRule[] Rules =
    [
        new("HideToolbar", (_, value) => value is PdfBoolean, "a boolean"),
        new("HideMenubar", (_, value) => value is PdfBoolean, "a boolean"),
        new("HideWindowUI", (_, value) => value is PdfBoolean, "a boolean"),
        new("FitWindow", (_, value) => value is PdfBoolean, "a boolean"),
        new("CenterWindow", (_, value) => value is PdfBoolean, "a boolean"),
        new("DisplayDocTitle", (_, value) => value is PdfBoolean, "a boolean"),
        new("NonFullScreenPageMode", (_, value) => NonFullScreenPageModeNames.Parse(value) is not null, NonFullScreenPageModeNames.Describe()),
        new("Direction", (_, value) => DirectionNames.Parse(value) is not null, DirectionNames.Describe()),
        new("ViewArea", (_, value) => PageBoxNames.Parse(value) is not null, PageBoxNames.Describe()),
        new("ViewClip", (_, value) => PageBoxNames.Parse(value) is not null, PageBoxNames.Describe()),
        new("PrintArea", (_, value) => PageBoxNames.Parse(value) is not null, PageBoxNames.Describe()),
        new("PrintClip", (_, value) => PageBoxNames.Parse(value) is not null, PageBoxNames.Describe()),
        new("PrintScaling", (_, value) => PrintScalingNames.Parse(value) is not null, PrintScalingNames.Describe()),
        new("Duplex", (_, value) => DuplexNames.Parse(value) is not null, DuplexNames.Describe()),
        new("PickTrayByPDFSize", (_, value) => value is PdfBoolean, "a boolean"),
        new("PrintPageRange", (document, value) => ParsePageRanges(document, value) is not null, "an array of pairs of page numbers, each pair a range from the first to the last page (at most 10,000 pairs)"),
        new("NumCopies", (_, value) => ParseNumCopies(value) is not null, "an integer of at least 1"),
        new("Enforce", (document, value) => ParseEnforce(document, value) is not null, "an array of names"),
    ];

    /// <summary>
    ///     Parses a stored <c>/NumCopies</c> value.
    /// </summary>
    /// <param name="value">The resolved entry value; must not be null.</param>
    /// <returns>The number of copies, or <see langword="null"/> when the value is not a whole number of at least 1.</returns>
    private static int? ParseNumCopies(PdfObject value)
    {
        // A whole number written as a real (2.0) is accepted, as other writers produce it
        if (value is not PdfNumber number)
        {
            return null;
        }

        var copies = number.ToDouble();
        return copies >= 1 && copies <= int.MaxValue && Math.Abs(copies - Math.Round(copies)) < 1e-9 ? (int)Math.Round(copies) : null;
    }

    /// <summary>
    ///     Parses a stored <c>/PrintPageRange</c> value into zero-based, inclusive page ranges.
    /// </summary>
    /// <remarks>
    ///     The value is an array of integer pairs of one-based page numbers (ISO 32000-2 §12.2). It is malformed when
    ///     it is not an array, has an odd number of elements, holds more than <see cref="MaxPrintPageRanges"/> pairs,
    ///     or has an element that is not a page number of at least 1 (and at most <c>int.MaxValue + 1</c>, the page
    ///     number of the largest zero-based index) or a pair whose last page is before its first.
    ///     An empty array is a valid value with no ranges.
    /// </remarks>
    /// <param name="document">The document that resolves indirect elements; must not be null.</param>
    /// <param name="value">The resolved entry value; must not be null.</param>
    /// <returns>The ranges, or <see langword="null"/> when the value is malformed.</returns>
    private static List<PdfPageRange>? ParsePageRanges(PdfDocument document, PdfObject value)
    {
        if (value is not PdfArray array || array.Count % 2 != 0 || array.Count / 2 > MaxPrintPageRanges)
        {
            return null;
        }

        try
        {
            var ranges = new List<PdfPageRange>(array.Count / 2);
            for (var index = 0; index < array.Count; index += 2)
            {
                // Both elements of a pair are page numbers counted from 1, and the range must not run backwards; the
                // largest page number is int.MaxValue + 1, the one-based number of the largest zero-based index, so every
                // range the setter can write reads back
                if (document.Resolve(array[index]) is not PdfInteger { Value: >= 1 and <= int.MaxValue + 1L } first ||
                    document.Resolve(array[index + 1]) is not PdfInteger { Value: >= 1 and <= int.MaxValue + 1L } last ||
                    last.Value < first.Value)
                {
                    return null;
                }

                ranges.Add(new PdfPageRange((int)(first.Value - 1), (int)(last.Value - 1)));
            }

            return ranges;
        }
        catch (PdfException)
        {
            // An element that cannot be loaded makes the whole entry unusable
            return null;
        }
    }

    /// <summary>
    ///     Parses a stored <c>/Enforce</c> value into whether it names the print scaling.
    /// </summary>
    /// <param name="document">The document that resolves indirect elements; must not be null.</param>
    /// <param name="value">The resolved entry value; must not be null.</param>
    /// <returns>
    ///     Whether the array contains <c>/PrintScaling</c>, or <see langword="null"/> when the value is not an array.
    /// </returns>
    private static bool? ParseEnforce(PdfDocument document, PdfObject value)
    {
        if (value is not PdfArray array)
        {
            return null;
        }

        try
        {
            return array.Any(element => IsPrintScalingName(document, element));
        }
        catch (PdfException)
        {
            // An element that cannot be loaded makes the whole entry unusable
            return null;
        }
    }

    /// <summary>
    ///     Determines whether an element of the <c>/Enforce</c> array is the name <c>/PrintScaling</c>.
    /// </summary>
    /// <param name="document">The document that resolves an indirect element; must not be null.</param>
    /// <param name="element">The array element; must not be null.</param>
    /// <returns><see langword="true"/> when the element (after resolving a reference) is that name.</returns>
    private static bool IsPrintScalingName(PdfDocument document, PdfObject element) =>
        document.Resolve(element) is PdfName { Value: PrintScalingName };

    /// <summary>
    ///     One rule of <see cref="Rules"/>: the entry's key, the test for a usable value, and how to say what is
    ///     expected.
    /// </summary>
    /// <param name="Key">The entry name without the slash.</param>
    /// <param name="IsUsable">Whether a resolved value (never null or the PDF null object) can be read as the entry's type.</param>
    /// <param name="Expected">What a usable value looks like, for the issue message.</param>
    private sealed record EntryRule(string Key, Func<PdfDocument, PdfObject, bool> IsUsable, string Expected);

    /// <summary>
    ///     The two-way table between the values of an enumeration and the PDF names that stand for them.
    /// </summary>
    /// <typeparam name="T">The enumeration.</typeparam>
    internal sealed class NameMap<T>
        where T : struct, Enum
    {
        /// <summary>
        ///     The values by name.
        /// </summary>
        private readonly Dictionary<string, T> _byName = new(StringComparer.Ordinal);

        /// <summary>
        ///     The names by value.
        /// </summary>
        private readonly Dictionary<T, string> _byValue = [];

        /// <summary>
        ///     Initializes a new instance of the <see cref="NameMap{T}"/> class.
        /// </summary>
        /// <param name="entries">Every value with its name; must not be null.</param>
        public NameMap(params (T Value, string Name)[] entries)
        {
            foreach (var (value, name) in entries)
            {
                _byName.Add(name, value);
                _byValue.Add(value, name);
            }
        }

        /// <summary>
        ///     Reads a stored value.
        /// </summary>
        /// <param name="value">The resolved entry value; must not be null.</param>
        /// <returns>The enumeration value, or <see langword="null"/> when the value is not a known name.</returns>
        public T? Parse(PdfObject value) =>
            value is PdfName name && _byName.TryGetValue(name.Value, out var parsed) ? parsed : null;

        /// <summary>
        ///     Gets the name to store for a value.
        /// </summary>
        /// <param name="value">The enumeration value.</param>
        /// <returns>The PDF name.</returns>
        /// <exception cref="ArgumentOutOfRangeException">Thrown when <paramref name="value"/> is not a defined member.</exception>
        public PdfName ToName(T value) =>
            _byValue.TryGetValue(value, out var name)
                ? new PdfName(name)
                : throw new ArgumentOutOfRangeException(nameof(value), value, $"The value is not a member of {typeof(T).Name}.");

        /// <summary>
        ///     Describes the accepted names for an issue message.
        /// </summary>
        /// <returns>For example <c>one of the names /L2R, /R2L</c>.</returns>
        public string Describe() => "one of the names " + string.Join(", ", _byName.Keys.Select(name => "/" + name));
    }
}
