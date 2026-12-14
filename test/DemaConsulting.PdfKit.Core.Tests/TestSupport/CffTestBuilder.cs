using System.Text;

namespace DemaConsulting.PdfKit.Core.Tests.TestSupport;

/// <summary>
///     Builds bare name-keyed CFF font programs with a Private DICT, local and global subroutines, and custom
///     charstrings, for testing the CFF subsetter.
/// </summary>
/// <remarks>
///     <para>
///         The layout is header, Name INDEX, Top DICT INDEX, String INDEX, global Subr INDEX, charset (format 0, when
///         given), CharStrings INDEX, Private DICT, and local Subr INDEX. Every DICT offset is a five-byte integer, so
///         the Top DICT length does not depend on the offsets. The Top DICT holds <c>Notice</c> (a custom string),
///         <c>FontBBox</c> of −10 −20 1000 900, the charset, the CharStrings, and the Private DICT, which holds
///         <c>defaultWidthX</c> 500, <c>nominalWidthX</c> 600, and the <c>Subrs</c> offset.
///     </para>
///     <para>
///         Charstrings are written with <see cref="Number"/> and the operator constants of this class.
///     </para>
/// </remarks>
internal static class CffTestBuilder
{
    /// <summary>The <c>hstemhm</c> operator.</summary>
    public const byte HStemHm = 18;

    /// <summary>The <c>hintmask</c> operator.</summary>
    public const byte HintMask = 19;

    /// <summary>The <c>rmoveto</c> operator.</summary>
    public const byte RMoveTo = 21;

    /// <summary>The <c>callsubr</c> operator.</summary>
    public const byte CallSubr = 10;

    /// <summary>The <c>callgsubr</c> operator.</summary>
    public const byte CallGlobalSubr = 29;

    /// <summary>The <c>return</c> operator.</summary>
    public const byte Return = 11;

    /// <summary>The <c>endchar</c> operator.</summary>
    public const byte EndChar = 14;

    /// <summary>
    ///     Builds a CFF program.
    /// </summary>
    /// <param name="charStrings">The charstring of each glyph, glyph 0 first.</param>
    /// <param name="globalSubrs">The global subroutines; null for none.</param>
    /// <param name="localSubrs">The local subroutines; null for none (no <c>Subrs</c> entry in the Private DICT).</param>
    /// <param name="charsetSids">The SID of each glyph from glyph 1 (a format 0 charset); null for the ISOAdobe charset.</param>
    /// <param name="fontName">The font name.</param>
    /// <param name="notice">The <c>Notice</c> string, or null for none.</param>
    /// <param name="subrsOffset">The <c>Subrs</c> offset to write instead of the correct one; null for the correct one.</param>
    /// <param name="omitPrivateSize">Whether the <c>Private</c> operator lacks its size operand.</param>
    /// <param name="extraSubrsOperand">Whether the <c>Subrs</c> operator has a second operand.</param>
    /// <returns>The program bytes.</returns>
    public static byte[] Build(
        IReadOnlyList<byte[]> charStrings,
        IReadOnlyList<byte[]>? globalSubrs = null,
        IReadOnlyList<byte[]>? localSubrs = null,
        IReadOnlyList<int>? charsetSids = null,
        string fontName = "Synthetic",
        string? notice = "Test notice",
        int? subrsOffset = null,
        bool omitPrivateSize = false,
        bool extraSubrsOperand = false)
    {
        var nameIndex = SyntheticFontBuilder.CffIndex([Encoding.ASCII.GetBytes(fontName)]);
        var stringIndex = SyntheticFontBuilder.CffIndex(notice is null ? [] : [Encoding.ASCII.GetBytes(notice)]);
        var globalIndex = SyntheticFontBuilder.CffIndex(globalSubrs ?? []);
        var charStringIndex = SyntheticFontBuilder.CffIndex(charStrings);
        var localIndex = localSubrs is null ? [] : SyntheticFontBuilder.CffIndex(localSubrs);
        byte[] charset = charsetSids is null ? [] : [0, .. charsetSids.SelectMany(sid => new[] { (byte)(sid >> 8), (byte)sid })];

        // The Private DICT: widths, and the Subrs offset (relative to the Private DICT) when there are local subroutines
        var privateDict = new List<byte>();
        AppendInteger(privateDict, 500);
        privateDict.Add(20);
        AppendInteger(privateDict, 600);
        privateDict.Add(21);
        if (localSubrs is not null)
        {
            if (extraSubrsOperand)
            {
                AppendInteger(privateDict, 0);
            }

            AppendInteger(privateDict, subrsOffset ?? privateDict.Count + 6);
            privateDict.Add(19);
        }

        byte[] TopDict(int charsetOffset, int charStringsOffset, int privateOffset)
        {
            var dict = new List<byte>();
            if (notice is not null)
            {
                AppendInteger(dict, 391);
                dict.Add(1);
            }

            foreach (var value in new[] { -10, -20, 1000, 900 })
            {
                AppendInteger(dict, value);
            }

            dict.Add(5);
            if (charsetSids is not null)
            {
                AppendInteger(dict, charsetOffset);
                dict.Add(15);
            }

            AppendInteger(dict, charStringsOffset);
            dict.Add(17);
            if (!omitPrivateSize)
            {
                AppendInteger(dict, privateDict.Count);
            }

            AppendInteger(dict, privateOffset);
            dict.Add(18);
            return [.. dict];
        }

        byte[] header = [1, 0, 4, 4];
        var topIndexLength = SyntheticFontBuilder.CffIndex([TopDict(0, 0, 0)]).Length;
        var charsetStart = header.Length + nameIndex.Length + topIndexLength + stringIndex.Length + globalIndex.Length;
        var charStringsStart = charsetStart + charset.Length;
        var privateStart = charStringsStart + charStringIndex.Length;
        var topIndex = SyntheticFontBuilder.CffIndex([TopDict(charsetStart, charStringsStart, privateStart)]);
        return [.. header, .. nameIndex, .. topIndex, .. stringIndex, .. globalIndex, .. charset, .. charStringIndex, .. privateDict, .. localIndex];
    }

    /// <summary>
    ///     Encodes a charstring integer from −1131 to 1131.
    /// </summary>
    /// <param name="value">The value.</param>
    /// <returns>The one or two bytes.</returns>
    public static byte[] Number(int value)
    {
        if (value is >= -107 and <= 107)
        {
            return [(byte)(value + 139)];
        }

        Assert.InRange(value, -1131, 1131);
        if (value < 0)
        {
            var magnitude = -value - 108;
            return [(byte)(251 + (magnitude / 256)), (byte)(magnitude % 256)];
        }

        return [(byte)(247 + ((value - 108) / 256)), (byte)((value - 108) % 256)];
    }

    /// <summary>
    ///     Builds the bytes that call a subroutine by its index: the number (minus the bias) and the call operator.
    /// </summary>
    /// <param name="index">The subroutine index.</param>
    /// <param name="count">The number of subroutines of the kind, which decides the bias.</param>
    /// <param name="global">Whether the subroutine is global.</param>
    /// <returns>The bytes.</returns>
    public static byte[] Call(int index, int count, bool global = false)
    {
        var bias = count < 1240 ? 107 : 1131;
        return [.. Number(index - bias), global ? CallGlobalSubr : CallSubr];
    }

    /// <summary>
    ///     Appends a five-byte DICT integer.
    /// </summary>
    /// <param name="dict">The DICT bytes.</param>
    /// <param name="value">The value.</param>
    private static void AppendInteger(List<byte> dict, int value)
    {
        dict.Add(29);
        dict.AddRange([(byte)(value >> 24), (byte)(value >> 16), (byte)(value >> 8), (byte)value]);
    }
}
