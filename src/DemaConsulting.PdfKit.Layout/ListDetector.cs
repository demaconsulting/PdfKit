using System.Text.RegularExpressions;
using DemaConsulting.PdfKit.Objects;

namespace DemaConsulting.PdfKit.Layout;

/// <summary>
///     Finds the bullet and numbered lists of a page that no structure declares: consecutive lines that start with a
///     bullet glyph or an enumerator at one left edge, with continuation lines at the hanging indent.
/// </summary>
/// <remarks>
///     <para>
///         <b>Item starts.</b> A row (see <see cref="LineRow"/>) starts an item when its first word is a label and the
///         row has a body: either one line with more words after the label, or two lines, the first holding the label
///         alone (a label set apart from its text by a tab). A label is a single bullet glyph (<c>•</c>, <c>◦</c>,
///         <c>▪</c>, <c>▫</c>, <c>■</c>, <c>□</c>, <c>●</c>, <c>○</c>, <c>‣</c>, <c>⁃</c>, <c>∙</c>, <c>·</c>, <c>†</c>,
///         a private use glyph, and the ambiguous <c>-</c>, <c>–</c>, <c>—</c>, and <c>*</c>) or an enumerator: one to
///         three digits, one letter, or two to six roman numeral letters, with a trailing <c>.</c> or <c>)</c> and an
///         optional leading <c>(</c>. A multi-level number such as <c>1.2</c> is a heading and not a label, and a number
///         followed by the name of a month (<c>12. March</c>) is a date, not a label.
///     </para>
///     <para>
///         <b>Items.</b> The list goes on while the next row either starts an item of a compatible kind whose label
///         is aligned with the first label within <see cref="PdfGeometricRegionOptions.AlignmentToleranceRatio"/>
///         times the font size and is at most <see cref="PdfGeometricRegionOptions.MaxListItemSpacingRatio"/> font
///         sizes below the row before, or is a single line aligned with the body of the current item (the hanging
///         indent, within the same tolerance) at most <see cref="PdfGeometricRegionOptions.MaxListLineSpacingRatio"/>
///         font sizes below it. Anything else ends the list; a label at another indent ends it too, so a nested list is
///         a list of its own. A list is reported when it has at least
///         <see cref="PdfGeometricRegionOptions.MinListItems"/> items (one more when it is marked only by a hyphen, a
///         dash, or an asterisk, which also begin ordinary sentences).
///     </para>
///     <para>
///         <b>Confidence.</b> <c>0.5</c>, plus <c>0.2</c> when the labels are regular (the same bullet glyph, or
///         numbers counting up from the first), plus <c>0.15</c> when the bodies start at one indent, plus <c>0.1</c> for
///         three or more items, minus <c>0.1</c> for an ambiguous marker, at most <see cref="MaxConfidence"/>. The work
///         is linear in the rows. Stateless and safe for concurrent use.
///     </para>
/// </remarks>
internal static partial class ListDetector
{
    /// <summary>
    ///     The most confident a list is reported to be.
    /// </summary>
    internal const double MaxConfidence = 0.9;

    /// <summary>
    ///     The bullet glyphs that are unambiguous markers.
    /// </summary>
    private const string Bullets = "\u2022\u25E6\u25AA\u25AB\u25A0\u25A1\u25CF\u25CB\u2023\u2043\u2219\u00B7\u2020";

    /// <summary>
    ///     The markers that also begin ordinary sentences: hyphen-minus, en dash, em dash, and asterisk.
    /// </summary>
    private const string Ambiguous = "-\u2013\u2014*";

    /// <summary>
    ///     The letters of the roman numerals a label may have, in upper case.
    /// </summary>
    private static readonly char[] RomanLetters = ['I', 'V', 'X', 'L', 'C'];

    /// <summary>
    ///     The names of the months, full and abbreviated: English, and those that the runtime knows for German, French,
    ///     Spanish, Italian, Dutch, and Portuguese (none of them when the runtime has no culture data).
    /// </summary>
    private static readonly HashSet<string> Months = BuildMonths();

    /// <summary>
    ///     The kinds of label.
    /// </summary>
    private enum Kind
    {
        /// <summary>A bullet glyph.</summary>
        Bullet,

        /// <summary>A number.</summary>
        Decimal,

        /// <summary>A lowercase letter.</summary>
        LowerAlpha,

        /// <summary>An uppercase letter.</summary>
        UpperAlpha,

        /// <summary>A lowercase roman numeral of two or more letters.</summary>
        LowerRoman,

        /// <summary>An uppercase roman numeral of two or more letters.</summary>
        UpperRoman,
    }

    /// <summary>
    ///     Matches an enumerator: a number, a letter, or two to six letters that may be a roman numeral, with its
    ///     punctuation; <see cref="IsRoman"/> decides about the letters.
    /// </summary>
    [GeneratedRegex(
        @"^\(?(?:(?<d>\d{1,3})|(?<a>[a-z])|(?<A>[A-Z])|(?<r>\p{Ll}{2,6})|(?<R>\p{Lu}{2,6}))[.)]$",
        RegexOptions.CultureInvariant,
        matchTimeoutMilliseconds: 1000)]
    private static partial Regex EnumeratorPattern();

    /// <summary>
    ///     Finds the lists among the rows of a page.
    /// </summary>
    /// <param name="rows">The rows of the page, top to bottom.</param>
    /// <param name="lineOptions">The line options, to build the lines of labels and bodies.</param>
    /// <param name="options">The region options.</param>
    /// <param name="cancellationToken">The token that cancels the detection.</param>
    /// <returns>The lists and the lines they took.</returns>
    /// <exception cref="OperationCanceledException">Thrown when the token is cancelled.</exception>
    public static RegionScan Detect(IReadOnlyList<LineRow> rows, PdfLineOptions lineOptions, PdfGeometricRegionOptions options, CancellationToken cancellationToken)
    {
        var plans = new List<RegionPlan>();
        var consumed = new HashSet<PdfLayoutLine>(ReferenceEqualityComparer.Instance);
        var index = 0;
        while (index < rows.Count)
        {
            LayoutGeometry.Poll(index, cancellationToken);
            if (!TryStart(rows[index], out var start))
            {
                index++;
                continue;
            }

            var (items, next) = Collect(rows, index, start, options);
            var required = options.MinListItems + (items[0].Start.Marker.IsAmbiguous ? 1 : 0);
            if (items.Count >= required)
            {
                plans.Add(Build(items, lineOptions, options));
                foreach (var item in items)
                {
                    consumed.UnionWith(item.Lines);
                }
            }

            index = next;
        }

        return new RegionScan(plans, consumed);
    }

    /// <summary>
    ///     Collects the items of the list that starts at a row.
    /// </summary>
    /// <param name="rows">The rows of the page.</param>
    /// <param name="first">The index of the row that starts the list.</param>
    /// <param name="start">The start of the first item.</param>
    /// <param name="options">The region options.</param>
    /// <returns>The items, and the index of the first row that is not part of the list.</returns>
    private static (List<Item> Items, int Next) Collect(IReadOnlyList<LineRow> rows, int first, Start start, PdfGeometricRegionOptions options)
    {
        var items = new List<Item> { new(start) };
        var next = first + 1;
        for (; next < rows.Count; next++)
        {
            var row = rows[next];
            var gap = row.Baseline - rows[next - 1].Baseline;
            var tolerance = options.AlignmentToleranceRatio * row.Size;
            if (TryStart(row, out var following))
            {
                var isAligned = Math.Abs(following.LabelU0 - start.LabelU0) <= tolerance;
                if (!isAligned || gap > options.MaxListItemSpacingRatio * row.Size || !AreCompatible(start.Marker, following.Marker))
                {
                    break;
                }

                items.Add(new Item(following));
            }
            else if (row.Lines.Count == 1 && gap <= options.MaxListLineSpacingRatio * row.Size && Math.Abs(row.Lines[0].U0 - items[^1].Start.BodyU0) <= tolerance)
            {
                items[^1].Continuation.Add(row.Lines[0]);
            }
            else
            {
                break;
            }
        }

        return (items, next);
    }

    /// <summary>
    ///     Decides whether a row starts a list item.
    /// </summary>
    /// <param name="row">The row.</param>
    /// <param name="start">Receives the start.</param>
    /// <returns>True when the row starts an item.</returns>
    private static bool TryStart(LineRow row, out Start start)
    {
        start = null!;
        var line = row.Lines[0];
        var label = line.Words.ToList().FindIndex(word => !word.IsBlank);
        if (label < 0 || !TryMarker(line.Words[label].Text, out var marker))
        {
            return false;
        }

        // The body is the rest of the line, or the next line of a row whose first line holds the label alone
        var rest = line.Words.Skip(label + 1).FirstOrDefault(word => !word.IsBlank);

        // A number followed by a month name is a date ("12. March"), not a label
        if (marker.Kind == Kind.Decimal && rest is not null && IsMonth(rest.Text))
        {
            return false;
        }
        if (row.Lines.Count == 1 && rest is not null)
        {
            start = new Start(marker, label, line, null, line.Words[label].U0, rest.U0);
            return true;
        }

        if (row.Lines.Count == 2 && rest is null)
        {
            start = new Start(marker, label, line, row.Lines[1], line.Words[label].U0, row.Lines[1].U0);
            return true;
        }

        return false;
    }

    /// <summary>
    ///     Decides whether a word is the name of a month (full or abbreviated; see <see cref="Months"/>), so that the
    ///     number before it is the day of a date.
    /// </summary>
    /// <param name="text">The text of the word.</param>
    /// <returns>True for a month name.</returns>
    private static bool IsMonth(string text) => Months.Contains(text.TrimEnd('.', ',', ';', ':'));

    /// <summary>
    ///     Collects the month names of the English (invariant) culture and of the other cultures the runtime knows.
    /// </summary>
    /// <returns>The names without trailing periods, compared ignoring case.</returns>
    private static HashSet<string> BuildMonths()
    {
        var months = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var name in new[] { "en", "de", "fr", "es", "it", "nl", "pt" })
        {
            System.Globalization.DateTimeFormatInfo format;
            try
            {
                format = System.Globalization.CultureInfo.GetCultureInfo(name).DateTimeFormat;
            }
            catch (System.Globalization.CultureNotFoundException)
            {
                continue;
            }

            foreach (var month in format.MonthNames.Concat(format.AbbreviatedMonthNames).Concat(format.MonthGenitiveNames))
            {
                if (month.Length > 0)
                {
                    months.Add(month.TrimEnd('.'));
                }
            }
        }

        // English is always known, whatever the runtime has
        months.UnionWith(["January", "February", "March", "April", "May", "June", "July", "August", "September", "October", "November", "December", "Jan", "Feb", "Mar", "Apr", "Jun", "Jul", "Aug", "Sep", "Sept", "Oct", "Nov", "Dec"]);
        return months;
    }

    /// <summary>
    ///     Reads the text of a word as a list label.
    /// </summary>
    /// <param name="text">The text of the word.</param>
    /// <param name="marker">Receives the marker.</param>
    /// <returns>True when the text is a bullet or an enumerator.</returns>
    private static bool TryMarker(string text, out Marker marker)
    {
        marker = default;
        if (text.Length == 1 && (Bullets.Contains(text[0]) || Ambiguous.Contains(text[0]) || text[0] is >= '\uE000' and <= '\uF8FF'))
        {
            marker = new Marker(Kind.Bullet, 0, text[0], Ambiguous.Contains(text[0]));
            return true;
        }

        var match = EnumeratorPattern().Match(text);
        if (!match.Success)
        {
            return false;
        }

        if (match.Groups["d"].Success)
        {
            marker = new Marker(Kind.Decimal, int.Parse(match.Groups["d"].Value, System.Globalization.CultureInfo.InvariantCulture), '\0', false);
        }
        else if (match.Groups["a"].Success)
        {
            marker = new Marker(Kind.LowerAlpha, match.Groups["a"].Value[0] - 'a' + 1, '\0', false);
        }
        else if (match.Groups["A"].Success)
        {
            marker = new Marker(Kind.UpperAlpha, match.Groups["A"].Value[0] - 'A' + 1, '\0', false);
        }
        else if (match.Groups["r"].Success)
        {
            if (!IsRoman(match.Groups["r"].Value))
            {
                return false;
            }

            marker = new Marker(Kind.LowerRoman, Roman(match.Groups["r"].Value), '\0', false);
        }
        else
        {
            if (!IsRoman(match.Groups["R"].Value))
            {
                return false;
            }

            marker = new Marker(Kind.UpperRoman, Roman(match.Groups["R"].Value), '\0', false);
        }

        return true;
    }

    /// <summary>
    ///     Decides whether letters are a roman numeral: only the letters I, V, X, L, and C, in either case.
    /// </summary>
    /// <param name="text">The letters.</param>
    /// <returns>True when every letter is a roman numeral letter.</returns>
    private static bool IsRoman(string text) => text.All(letter => RomanLetters.Contains(char.ToUpperInvariant(letter)));

    /// <summary>
    ///     Reads a roman numeral.
    /// </summary>
    /// <param name="text">The letters, in either case, limited to I, V, X, L, and C.</param>
    /// <returns>The value.</returns>
    private static int Roman(string text)
    {
        var total = 0;
        for (var index = 0; index < text.Length; index++)
        {
            var value = RomanValue(text[index]);
            total += index + 1 < text.Length && value < RomanValue(text[index + 1]) ? -value : value;
        }

        return total;
    }

    /// <summary>
    ///     Gives the value of a roman numeral letter.
    /// </summary>
    /// <param name="letter">The letter.</param>
    /// <returns>The value.</returns>
    private static int RomanValue(char letter) => char.ToUpperInvariant(letter) switch
    {
        'I' => 1,
        'V' => 5,
        'X' => 10,
        'L' => 50,
        _ => 100,
    };

    /// <summary>
    ///     Decides whether two markers can belong to one list: the same kind, or letters of one case (a single letter
    ///     such as <c>i</c> reads as a letter or a numeral).
    /// </summary>
    /// <param name="first">The first marker.</param>
    /// <param name="second">The second marker.</param>
    /// <returns>True when the markers are compatible.</returns>
    private static bool AreCompatible(Marker first, Marker second) =>
        first.Kind == second.Kind || (IsLower(first.Kind) && IsLower(second.Kind)) || (IsUpper(first.Kind) && IsUpper(second.Kind));

    /// <summary>
    ///     Decides whether a kind is a lowercase letter or numeral.
    /// </summary>
    /// <param name="kind">The kind.</param>
    /// <returns>True for lowercase alpha and roman.</returns>
    private static bool IsLower(Kind kind) => kind is Kind.LowerAlpha or Kind.LowerRoman;

    /// <summary>
    ///     Decides whether a kind is an uppercase letter or numeral.
    /// </summary>
    /// <param name="kind">The kind.</param>
    /// <returns>True for uppercase alpha and roman.</returns>
    private static bool IsUpper(Kind kind) => kind is Kind.UpperAlpha or Kind.UpperRoman;

    /// <summary>
    ///     Builds the list of some items.
    /// </summary>
    /// <param name="items">The items.</param>
    /// <param name="lineOptions">The line options.</param>
    /// <param name="options">The region options.</param>
    /// <returns>The list.</returns>
    private static ListPlan Build(List<Item> items, PdfLineOptions lineOptions, PdfGeometricRegionOptions options)
    {
        var size = LayoutGeometry.Median(items.Select(item => item.Start.LabelLine.Size));
        var bodies = items.Select(item => item.Start.BodyU0).ToList();
        var median = LayoutGeometry.Median(bodies);
        var isAligned = bodies.All(body => Math.Abs(body - median) <= options.AlignmentToleranceRatio * size);
        var confidence = 0.5 + (IsRegular(items) ? 0.2 : 0.0) + (isAligned ? 0.15 : 0.0) + (items.Count >= 3 ? 0.1 : 0.0) - (items[0].Start.Marker.IsAmbiguous ? 0.1 : 0.0);
        return new ListPlan(Numbering(items), [.. items.Select(item => ToItem(item, lineOptions))], Math.Min(MaxConfidence, confidence));
    }

    /// <summary>
    ///     Turns an item into the blocks of its label and its body.
    /// </summary>
    /// <param name="item">The item.</param>
    /// <param name="lineOptions">The line options.</param>
    /// <returns>The item with its label and body blocks.</returns>
    private static ItemPlan ToItem(Item item, PdfLineOptions lineOptions)
    {
        var start = item.Start;
        var body = new List<PdfLayoutLine>();
        PdfLayoutBlock label;
        if (start.TextLine is { } text)
        {
            label = new PdfLayoutBlock([start.LabelLine]);
            body.Add(text);
        }
        else
        {
            var split = start.LabelIndex + 1;
            label = new PdfLayoutBlock([LineGrouper.Build(start.LabelLine.Words.Take(split), lineOptions)]);
            body.Add(LineGrouper.Build(start.LabelLine.Words.Skip(split), lineOptions));
        }

        body.AddRange(item.Continuation);
        return new ItemPlan(label, new PdfLayoutBlock(body));
    }

    /// <summary>
    ///     Decides whether the labels of a list are regular: the same bullet glyph, or numbers counting up by one from
    ///     the first.
    /// </summary>
    /// <param name="items">The items.</param>
    /// <returns>True for regular labels.</returns>
    private static bool IsRegular(List<Item> items)
    {
        var first = items[0].Start.Marker;
        for (var index = 1; index < items.Count; index++)
        {
            var marker = items[index].Start.Marker;
            var isRegular = first.Kind == Kind.Bullet ? marker.Glyph == first.Glyph : marker.Ordinal == first.Ordinal + index;
            if (!isRegular)
            {
                return false;
            }
        }

        return true;
    }

    /// <summary>
    ///     Reads the numbering of a list from its labels.
    /// </summary>
    /// <param name="items">The items.</param>
    /// <returns>The <c>/ListNumbering</c> name.</returns>
    private static PdfName Numbering(List<Item> items)
    {
        var first = items[0].Start.Marker;
        var name = first.Kind switch
        {
            Kind.Decimal => "Decimal",
            Kind.LowerAlpha or Kind.LowerRoman => items.Any(item => item.Start.Marker.Kind == Kind.LowerRoman) ? "LowerRoman" : "LowerAlpha",
            Kind.UpperAlpha or Kind.UpperRoman => items.Any(item => item.Start.Marker.Kind == Kind.UpperRoman) ? "UpperRoman" : "UpperAlpha",
            _ => BulletNumbering(first.Glyph),
        };
        return new PdfName(name);
    }

    /// <summary>
    ///     Names the numbering of a bullet glyph.
    /// </summary>
    /// <param name="glyph">The glyph.</param>
    /// <returns>The <c>/ListNumbering</c> name.</returns>
    private static string BulletNumbering(char glyph) => glyph switch
    {
        '\u2022' or '\u25CF' or '\u2219' or '\u00B7' or '\u2023' or (>= '\uE000' and <= '\uF8FF') => "Disc",
        '\u25E6' or '\u25CB' => "Circle",
        '\u25AA' or '\u25A0' or '\u25AB' or '\u25A1' => "Square",
        _ => "Unordered",
    };

    /// <summary>
    ///     A list label read from the text of a word.
    /// </summary>
    /// <param name="Kind">The kind of the label.</param>
    /// <param name="Ordinal">The number the label counts, for an enumerator.</param>
    /// <param name="Glyph">The bullet glyph, for a bullet.</param>
    /// <param name="IsAmbiguous">Whether the marker also begins ordinary sentences.</param>
    private readonly record struct Marker(Kind Kind, int Ordinal, char Glyph, bool IsAmbiguous);

    /// <summary>
    ///     The first row of a list item.
    /// </summary>
    /// <param name="Marker">The label.</param>
    /// <param name="LabelIndex">The index of the label among the words of <paramref name="LabelLine"/>.</param>
    /// <param name="LabelLine">The line that holds the label.</param>
    /// <param name="TextLine">The line that holds the text when the label stands alone, otherwise null.</param>
    /// <param name="LabelU0">The left edge of the label.</param>
    /// <param name="BodyU0">The left edge of the text after the label.</param>
    private sealed record Start(Marker Marker, int LabelIndex, PdfLayoutLine LabelLine, PdfLayoutLine? TextLine, double LabelU0, double BodyU0);

    /// <summary>
    ///     A list item under construction: its first row and the continuation lines.
    /// </summary>
    /// <param name="Start">The first row.</param>
    private sealed record Item(Start Start)
    {
        /// <summary>
        ///     Gets the continuation lines at the hanging indent.
        /// </summary>
        public List<PdfLayoutLine> Continuation { get; } = [];

        /// <summary>
        ///     Gets every line of the item.
        /// </summary>
        public IEnumerable<PdfLayoutLine> Lines => new[] { Start.LabelLine }.Concat(Start.TextLine is { } text ? [text] : []).Concat(Continuation);
    }
}
