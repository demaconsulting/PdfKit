using DemaConsulting.PdfKit.Objects;

namespace DemaConsulting.PdfKit;

/// <summary>
///     The width part of <see cref="PdfDocumentFont"/>: horizontal widths of simple and composite fonts, and vertical
///     metrics of composite fonts.
/// </summary>
public sealed partial class PdfDocumentFont
{
    /// <summary>
    ///     The default width of composite-font glyphs (<c>/DW</c>), in glyph space units.
    /// </summary>
    private const double DefaultCidWidth = 1000;

    /// <summary>
    ///     The default vertical origin of composite-font glyphs (first element of <c>/DW2</c>), in glyph space units.
    /// </summary>
    private const double DefaultVerticalPosition = 880;

    /// <summary>
    ///     The default vertical advance of composite-font glyphs (second element of <c>/DW2</c>), in glyph space units.
    /// </summary>
    private const double DefaultVerticalAdvance = -1000;

    /// <summary>
    ///     The largest number of individual widths a <c>/W</c> or <c>/W2</c> array may define.
    /// </summary>
    private const int MaxIndividualWidths = 1_048_576;

    /// <summary>
    ///     The largest number of CIDs one range of a <c>/W</c> or <c>/W2</c> array may span.
    /// </summary>
    private const int MaxWidthRangeSpan = 65_536;

    /// <summary>
    ///     The width of each code of a simple font from <c>/Widths</c> (or, for a TrueType font without
    ///     <c>/Widths</c>, from its embedded program's advances), in glyph space units; NaN where not stated.
    /// </summary>
    private double[]? _simpleWidths;

    /// <summary>
    ///     The descriptor's <c>/MissingWidth</c>, when the descriptor states one.
    /// </summary>
    private double? _missingWidth;

    /// <summary>
    ///     The default width of a composite font (<c>/DW</c>), in glyph space units.
    /// </summary>
    private double _defaultCidWidth = DefaultCidWidth;

    /// <summary>
    ///     The horizontal widths of a composite font (<c>/W</c>), or null when there are none.
    /// </summary>
    private CidMetrics<double>? _cidWidths;

    /// <summary>
    ///     The vertical metrics of a composite font (<c>/W2</c>), or null when there are none.
    /// </summary>
    private CidMetrics<(double W1, double Vx, double Vy)>? _cidVerticalMetrics;

    /// <summary>
    ///     The default vertical origin (<c>/DW2</c> first element), in glyph space units.
    /// </summary>
    private double _defaultVerticalPosition = DefaultVerticalPosition;

    /// <summary>
    ///     The default vertical advance (<c>/DW2</c> second element), in glyph space units.
    /// </summary>
    private double _defaultVerticalAdvance = DefaultVerticalAdvance;

    /// <summary>
    ///     Gets the horizontal width of a code: the displacement w0 in text space units at font size 1.
    /// </summary>
    /// <remarks>
    ///     <para>
    ///         Simple fonts: <c>/Widths</c>[code − <c>/FirstChar</c>] when the code is from <c>/FirstChar</c> to
    ///         <c>/LastChar</c> and the entry is a number; for a TrueType font without <c>/Widths</c>, the advance
    ///         width (<c>hmtx</c>) of the glyph the code selects in the embedded TrueType or OpenType program, scaled
    ///         by its units per em, when it selects a glyph other than <c>.notdef</c>; else the descriptor's
    ///         <c>/MissingWidth</c> when stated; else the AFM width of the code's glyph when the font is a standard 14
    ///         font (or an alias of one); else 0. Composite fonts: the code's CID in <c>/W</c>, else <c>/DW</c>
    ///         (default 1000).
    ///     </para>
    ///     <para>
    ///         Glyph space widths are divided by 1000; Type 3 widths are scaled by the horizontal scale of the font
    ///         matrix instead.
    ///     </para>
    /// </remarks>
    /// <param name="code">The code.</param>
    /// <returns>The width; 0 when the font states none.</returns>
    public double GetWidth(int code) => IsComposite ? GetCidWidth(GetCid(code) ?? 0) / 1000.0 : GetSimpleWidth(code);

    /// <summary>
    ///     Gets the vertical metrics of a code: its vertical displacement and the position vector from the horizontal
    ///     origin to the vertical origin, in text space units at font size 1.
    /// </summary>
    /// <remarks>
    ///     Used for vertical writing (ISO 32000-2 §9.7.4.3). The CID's <c>/W2</c> entry gives all three values; else
    ///     <c>/DW2</c> (default [880 −1000]) gives the vertical origin's height and the displacement, and the origin's
    ///     horizontal position is half the horizontal width. Fonts that are not composite use the defaults.
    /// </remarks>
    /// <param name="code">The code.</param>
    /// <returns>
    ///     The vertical displacement <c>W1</c> (normally negative: downward) and the position vector
    ///     (<c>Vx</c>, <c>Vy</c>).
    /// </returns>
    public (double W1, double Vx, double Vy) GetVerticalMetrics(int code)
    {
        if (IsComposite && _cidVerticalMetrics is not null && _cidVerticalMetrics.TryGet(GetCid(code) ?? 0, out var metrics))
        {
            return (metrics.W1 / 1000.0, metrics.Vx / 1000.0, metrics.Vy / 1000.0);
        }

        return (_defaultVerticalAdvance / 1000.0, GetWidth(code) / 2.0, _defaultVerticalPosition / 1000.0);
    }

    /// <summary>
    ///     Gets the width of a simple font's code.
    /// </summary>
    /// <param name="code">The code.</param>
    /// <returns>The width in text space units at font size 1.</returns>
    private double GetSimpleWidth(int code)
    {
        // Type 3 glyph space maps to text space through the font matrix; all others are 1/1000 units
        var scale = Kind == PdfDocumentFontKind.Type3 ? FontMatrix.A : 0.001;
        if (_simpleWidths is not null && code is >= 0 and < 256 && !double.IsNaN(_simpleWidths[code]))
        {
            return _simpleWidths[code] * scale;
        }

        if (_missingWidth is { } missing)
        {
            return missing * scale;
        }

        if (StandardFont is { } standard && GetGlyphName(code) is { } glyphName &&
            PdfStandardFont.Get(standard).TryGetGlyphWidth(glyphName, out var afmWidth))
        {
            return afmWidth / 1000.0;
        }

        return 0.0;
    }

    /// <summary>
    ///     Gets the width of a composite font's CID.
    /// </summary>
    /// <param name="cid">The CID.</param>
    /// <returns>The width in glyph space units.</returns>
    private double GetCidWidth(int cid) =>
        _cidWidths is not null && _cidWidths.TryGet(cid, out var width) ? width : _defaultCidWidth;

    /// <summary>
    ///     Reads <c>/FirstChar</c>, <c>/LastChar</c>, and <c>/Widths</c> of a simple font, and the descriptor's
    ///     <c>/MissingWidth</c>; a TrueType font without <c>/Widths</c> takes the widths of its embedded program.
    /// </summary>
    private void LoadSimpleWidths()
    {
        if (Descriptor is { } descriptor && descriptor.Dictionary.Get<PdfNumber>("MissingWidth", _resolver) is not null)
        {
            _missingWidth = descriptor.MissingWidth;
        }

        var widths = Dictionary.Get<PdfArray>("Widths", _resolver);
        if (widths is null)
        {
            LoadProgramWidths();
            return;
        }

        // Place each width at its code; entries past /LastChar or outside 0 to 255 are not used
        var firstChar = (long)Math.Clamp(Dictionary.Get<PdfNumber>("FirstChar", _resolver)?.ToDouble() ?? 0, -1, 256);
        var lastChar = (long)Math.Clamp(
            Dictionary.Get<PdfNumber>("LastChar", _resolver)?.ToDouble() ?? firstChar + widths.Count - 1, -1, 256);
        _simpleWidths = new double[256];
        Array.Fill(_simpleWidths, double.NaN);
        var malformed = false;
        for (var index = 0; index < widths.Count; index++)
        {
            var code = firstChar + index;
            if (code > lastChar || code > 255)
            {
                break;
            }

            if (code < 0)
            {
                continue;
            }

            if (_resolver.Resolve(widths[index]) is PdfNumber number)
            {
                _simpleWidths[code] = number.ToDouble();
            }
            else
            {
                malformed = true;
            }
        }

        if (malformed)
        {
            AddWarning("The /Widths array holds entries that are not numbers; those codes use the missing width.");
        }
    }

    /// <summary>
    ///     Takes the width of each code of a TrueType font without <c>/Widths</c> from its embedded program: the
    ///     advance of the glyph the code selects (ISO 32000-2 §9.6.5.4), scaled from the program's units per em.
    /// </summary>
    /// <remarks>
    ///     Codes that select <c>.notdef</c> or no glyph keep no width, so the missing width and later fallbacks apply.
    ///     Requires the encoding, which selects the glyphs, to be loaded first.
    /// </remarks>
    private void LoadProgramWidths()
    {
        if (Kind != PdfDocumentFontKind.TrueType || _programAdvances is null)
        {
            return;
        }

        _simpleWidths = new double[256];
        Array.Fill(_simpleWidths, double.NaN);
        for (var code = 0; code < 256; code++)
        {
            if (GetSimpleGlyphId(code) is > 0 and var glyphId && GetProgramAdvance(glyphId) is { } advance)
            {
                _simpleWidths[code] = advance;
            }
        }
    }

    /// <summary>
    ///     Reads <c>/DW</c>, <c>/W</c>, <c>/DW2</c>, and <c>/W2</c> of a CIDFont.
    /// </summary>
    /// <param name="descendant">The CIDFont dictionary.</param>
    private void LoadCidWidths(PdfDictionary descendant)
    {
        if (descendant.Get<PdfNumber>("DW", _resolver) is { } defaultWidth)
        {
            _defaultCidWidth = defaultWidth.ToDouble();
        }

        if (descendant.Get<PdfArray>("W", _resolver) is { } widths)
        {
            _cidWidths = ReadCidMetrics(widths, 1, values => values[0], "/W");
        }

        if (descendant.Get<PdfArray>("DW2", _resolver) is { Count: 2 } defaults &&
            _resolver.Resolve(defaults[0]) is PdfNumber position && _resolver.Resolve(defaults[1]) is PdfNumber advance)
        {
            _defaultVerticalPosition = position.ToDouble();
            _defaultVerticalAdvance = advance.ToDouble();
        }

        if (descendant.Get<PdfArray>("W2", _resolver) is { } verticals)
        {
            _cidVerticalMetrics = ReadCidMetrics(verticals, 3, values => (values[0], values[1], values[2]), "/W2");
        }
    }

    /// <summary>
    ///     Reads a <c>/W</c> or <c>/W2</c> array: entries <c>c [v …]</c> (consecutive CIDs from c) and
    ///     <c>cfirst clast v</c> (one value for a range of CIDs), each value being <paramref name="arity"/> numbers.
    /// </summary>
    /// <remarks>
    ///     Malformed entries are skipped one element at a time with a warning; ranges larger than
    ///     <see cref="MaxWidthRangeSpan"/> and individual values beyond <see cref="MaxIndividualWidths"/> are
    ///     dropped. The first value given for a CID wins.
    /// </remarks>
    /// <typeparam name="T">The metric type.</typeparam>
    /// <param name="array">The array.</param>
    /// <param name="arity">The number of numbers per value: 1 for <c>/W</c>, 3 for <c>/W2</c>.</param>
    /// <param name="create">Builds a value from its numbers.</param>
    /// <param name="key">The entry name, for warnings.</param>
    /// <returns>The metrics.</returns>
    private CidMetrics<T> ReadCidMetrics<T>(PdfArray array, int arity, Func<double[], T> create, string key)
    {
        var metrics = new CidMetrics<T>();
        var malformed = false;
        var index = 0;
        while (index < array.Count)
        {
            // Each entry starts with a CID, followed by an array of values or a last CID and one value
            if (_resolver.Resolve(array[index]) is not PdfInteger { Value: >= 0 and <= int.MaxValue } first)
            {
                malformed = true;
                index++;
                continue;
            }

            var next = index + 1 < array.Count ? _resolver.Resolve(array[index + 1]) : PdfNull.Instance;
            if (next is PdfArray values)
            {
                malformed |= !AddIndividualMetrics(metrics, (int)first.Value, values, arity, create);
                index += 2;
            }
            else if (next is PdfInteger last && TryReadNumbers(array, index + 2, arity, out var numbers))
            {
                malformed |= !AddRangeMetrics(metrics, first.Value, last.Value, create(numbers));
                index += 2 + arity;
            }
            else
            {
                malformed = true;
                index++;
            }
        }

        if (malformed)
        {
            AddWarning($"The {key} array holds malformed or oversized entries; they are ignored.");
        }

        return metrics;
    }

    /// <summary>
    ///     Adds the values of a <c>c [v …]</c> entry to consecutive CIDs.
    /// </summary>
    /// <typeparam name="T">The metric type.</typeparam>
    /// <param name="metrics">The metrics being built.</param>
    /// <param name="first">The first CID.</param>
    /// <param name="values">The array of numbers, <paramref name="arity"/> per CID.</param>
    /// <param name="arity">The number of numbers per value.</param>
    /// <param name="create">Builds a value from its numbers.</param>
    /// <returns><see langword="true"/> when every value was well formed and kept.</returns>
    private bool AddIndividualMetrics<T>(CidMetrics<T> metrics, int first, PdfArray values, int arity, Func<double[], T> create)
    {
        var complete = values.Count % arity == 0;
        for (var offset = 0; offset + arity <= values.Count; offset += arity)
        {
            var cid = (long)first + (offset / arity);
            if (!TryReadNumbers(values, offset, arity, out var numbers) || cid > int.MaxValue ||
                !metrics.TryAdd((int)cid, create(numbers)))
            {
                return false;
            }
        }

        return complete;
    }

    /// <summary>
    ///     Adds the value of a <c>cfirst clast v</c> entry to a range of CIDs.
    /// </summary>
    /// <typeparam name="T">The metric type.</typeparam>
    /// <param name="metrics">The metrics being built.</param>
    /// <param name="first">The first CID.</param>
    /// <param name="last">The last CID.</param>
    /// <param name="value">The value of every CID of the range.</param>
    /// <returns><see langword="true"/> when the range was kept.</returns>
    private static bool AddRangeMetrics<T>(CidMetrics<T> metrics, long first, long last, T value)
    {
        if (last < first || last - first + 1 > MaxWidthRangeSpan || last > int.MaxValue)
        {
            return false;
        }

        metrics.AddRange((int)first, (int)last, value);
        return true;
    }

    /// <summary>
    ///     Reads a number of consecutive numbers from an array.
    /// </summary>
    /// <param name="array">The array.</param>
    /// <param name="start">The index of the first number.</param>
    /// <param name="count">The number of numbers.</param>
    /// <param name="numbers">The numbers; empty when they are not all present and numeric.</param>
    /// <returns><see langword="true"/> when all are present and numeric.</returns>
    private bool TryReadNumbers(PdfArray array, int start, int count, out double[] numbers)
    {
        numbers = new double[count];
        for (var offset = 0; offset < count; offset++)
        {
            if (start + offset >= array.Count || _resolver.Resolve(array[start + offset]) is not PdfNumber number)
            {
                numbers = [];
                return false;
            }

            numbers[offset] = number.ToDouble();
        }

        return true;
    }

    /// <summary>
    ///     The metrics of a composite font per CID: individual values and ranges.
    /// </summary>
    /// <remarks>
    ///     Individual values are looked up first, then ranges in the order read; the first value given for a CID
    ///     wins. Filled while loading, then only read.
    /// </remarks>
    /// <typeparam name="T">The metric type.</typeparam>
    private sealed class CidMetrics<T>
    {
        /// <summary>
        ///     The individual values.
        /// </summary>
        private readonly Dictionary<int, T> _values = [];

        /// <summary>
        ///     The ranges, in the order read.
        /// </summary>
        private readonly List<(int First, int Last, T Value)> _ranges = [];

        /// <summary>
        ///     Adds an individual value unless the limit of <see cref="MaxIndividualWidths"/> is reached.
        /// </summary>
        /// <param name="cid">The CID.</param>
        /// <param name="value">The value; ignored when the CID already has one.</param>
        /// <returns><see langword="true"/> when within the limit.</returns>
        public bool TryAdd(int cid, T value)
        {
            if (_values.Count >= MaxIndividualWidths)
            {
                return false;
            }

            _values.TryAdd(cid, value);
            return true;
        }

        /// <summary>
        ///     Adds a range of CIDs sharing one value.
        /// </summary>
        /// <param name="first">The first CID.</param>
        /// <param name="last">The last CID.</param>
        /// <param name="value">The value.</param>
        public void AddRange(int first, int last, T value) => _ranges.Add((first, last, value));

        /// <summary>
        ///     Looks up the value of a CID.
        /// </summary>
        /// <param name="cid">The CID.</param>
        /// <param name="value">The value found; default when none.</param>
        /// <returns><see langword="true"/> when the CID has a value.</returns>
        public bool TryGet(int cid, out T value)
        {
            if (_values.TryGetValue(cid, out value!))
            {
                return true;
            }

            foreach (var (first, last, rangeValue) in _ranges)
            {
                if (cid >= first && cid <= last)
                {
                    value = rangeValue;
                    return true;
                }
            }

            value = default!;
            return false;
        }
    }
}
