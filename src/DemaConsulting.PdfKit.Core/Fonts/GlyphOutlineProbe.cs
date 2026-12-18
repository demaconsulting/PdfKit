namespace DemaConsulting.PdfKit.Fonts;

/// <summary>
///     Finds out, from the structure of an embedded font program alone, that a glyph has no outline to draw: a TrueType
///     glyph without data or contours, and a CFF charstring without a line or curve operator. Nothing is ever
///     rasterized.
/// </summary>
/// <remarks>
///     <para>
///         <b>TrueType.</b> A glyph is empty when its entry in <c>loca</c> has length 0 (the space, and glyphs a
///         producer blanked out) or its header states 0 contours. A composite glyph (a negative contour count) is
///         never reported as empty, whatever its components; a glyph that is shorter than its header, or whose
///         <c>loca</c> entry is outside the tables, is not reported as empty either.
///     </para>
///     <para>
///         <b>CFF.</b> A charstring is empty when it consists only of numbers, stem hints, hint masks, move operators,
///         and a final <c>endchar</c> with at most a width operand. Anything else (a line or curve, a subroutine call,
///         an escaped operator, an <c>endchar</c> that composes an accented glyph, a truncated charstring, a missing
///         <c>endchar</c>) is not provably empty, so it is reported as not empty; the walk costs at most
///         <see cref="MaxSteps"/> operators.
///     </para>
///     <para>
///         Immutable and thread-safe.
///     </para>
/// </remarks>
internal sealed class GlyphOutlineProbe
{
    /// <summary>
    ///     The most operators and numbers a charstring walk examines.
    /// </summary>
    internal const int MaxSteps = 10_000;

    /// <summary>
    ///     The size of the header of a TrueType glyph: contour count and bounding box.
    /// </summary>
    private const int GlyphHeaderSize = 10;

    /// <summary>
    ///     The font program bytes.
    /// </summary>
    private readonly byte[] _data;

    /// <summary>
    ///     The <c>loca</c> table.
    /// </summary>
    private readonly SfntTable _loca;

    /// <summary>
    ///     The <c>glyf</c> table.
    /// </summary>
    private readonly SfntTable _glyf;

    /// <summary>
    ///     Whether <c>loca</c> holds 32-bit offsets (else 16-bit offsets, halved).
    /// </summary>
    private readonly bool _isLongLoca;

    /// <summary>
    ///     The number of glyphs.
    /// </summary>
    private readonly int _glyphCount;

    /// <summary>
    ///     Initializes a new instance of the <see cref="GlyphOutlineProbe"/> class.
    /// </summary>
    /// <param name="data">The program bytes.</param>
    /// <param name="loca">The <c>loca</c> table.</param>
    /// <param name="glyf">The <c>glyf</c> table.</param>
    /// <param name="isLongLoca">Whether <c>loca</c> holds 32-bit offsets.</param>
    /// <param name="glyphCount">The number of glyphs.</param>
    private GlyphOutlineProbe(byte[] data, SfntTable loca, SfntTable glyf, bool isLongLoca, int glyphCount)
    {
        _data = data;
        _loca = loca;
        _glyf = glyf;
        _isLongLoca = isLongLoca;
        _glyphCount = glyphCount;
    }

    /// <summary>
    ///     Creates the probe of a TrueType or OpenType program with TrueType outlines.
    /// </summary>
    /// <param name="directory">The program's table directory.</param>
    /// <returns>The probe, or null when the program has no usable <c>head</c>, <c>loca</c>, <c>glyf</c>, or glyph count.</returns>
    internal static GlyphOutlineProbe? Create(SfntTableDirectory directory)
    {
        if (directory.GlyphCount is not > 0 ||
            !directory.Tables.TryGetValue("head", out var head) || head.Length < 52 ||
            !directory.Tables.TryGetValue("loca", out var loca) ||
            !directory.Tables.TryGetValue("glyf", out var glyf))
        {
            return null;
        }

        var format = SfntReader.ReadInt16(directory.Data.AsSpan(head.Offset, head.Length), 50);
        return format is 0 or 1 ? new GlyphOutlineProbe(directory.Data, loca, glyf, format == 1, directory.GlyphCount.Value) : null;
    }

    /// <summary>
    ///     Determines whether a TrueType glyph has no outline.
    /// </summary>
    /// <param name="glyphId">The glyph ID.</param>
    /// <returns><see langword="true"/> when the glyph has no data or no contours; false when it has an outline or cannot be read.</returns>
    internal bool IsGlyphEmpty(int glyphId)
    {
        if (glyphId < 0 || glyphId >= _glyphCount)
        {
            return false;
        }

        var entrySize = _isLongLoca ? 4 : 2;
        if ((glyphId + 2L) * entrySize > _loca.Length)
        {
            return false;
        }

        var start = ReadLocation(glyphId);
        var end = ReadLocation(glyphId + 1);
        if (end < start || end > _glyf.Length)
        {
            return false;
        }

        // No data at all, or a header that states no contours; a composite glyph has a negative count
        return end == start ||
            (end - start >= GlyphHeaderSize && SfntReader.ReadInt16(_data.AsSpan(_glyf.Offset + (int)start, GlyphHeaderSize), 0) == 0);
    }

    /// <summary>
    ///     Determines whether a CFF charstring draws nothing: it has no line or curve and does not call a subroutine or
    ///     compose an accented glyph.
    /// </summary>
    /// <param name="charString">The charstring.</param>
    /// <returns><see langword="true"/> when the charstring is provably empty; false otherwise.</returns>
    internal static bool IsCharStringEmpty(ReadOnlySpan<byte> charString)
    {
        var position = 0;
        var operands = 0;
        var stems = 0;
        var steps = 0;
        while (position < charString.Length && ++steps <= MaxSteps)
        {
            var op = charString[position++];
            if (op is 28 or >= 32)
            {
                // A number: two bytes after 28, one after 247 to 254, four after 255
                position += op switch
                {
                    28 => 2,
                    255 => 4,
                    >= 247 => 1,
                    _ => 0,
                };
                operands++;
                continue;
            }

            switch (op)
            {
                case 14:
                    // endchar with at most a width; four or five operands compose an accented glyph
                    return operands <= 1 && position <= charString.Length;
                case 1 or 3 or 18 or 23:
                    stems += operands / 2;
                    operands = 0;
                    break;
                case 19 or 20:
                    // A mask has one bit per stem, including the stems the operator declares
                    stems += operands / 2;
                    operands = 0;
                    position += (stems + 7) / 8;
                    break;
                case 4 or 21 or 22:
                    // Moving the pen draws nothing
                    operands = 0;
                    break;
                default:
                    return false;
            }
        }

        return false;
    }

    /// <summary>
    ///     Reads the offset of a glyph in <c>glyf</c> from <c>loca</c>.
    /// </summary>
    /// <param name="index">The index in <c>loca</c>, known to be inside the table.</param>
    /// <returns>The offset relative to the start of <c>glyf</c>.</returns>
    private long ReadLocation(int index)
    {
        var table = _data.AsSpan(_loca.Offset, _loca.Length);
        return _isLongLoca ? SfntReader.ReadUInt32(table, index * 4) : 2L * SfntReader.ReadUInt16(table, index * 2);
    }
}
