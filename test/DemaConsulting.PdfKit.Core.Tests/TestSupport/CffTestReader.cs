using System.Globalization;
using System.Text;

namespace DemaConsulting.PdfKit.Core.Tests.TestSupport;

/// <summary>
///     An independent reader of bare CFF font programs, used to verify the CFF programs PdfKit writes.
/// </summary>
/// <remarks>
///     The reader shares no code with the library, so a test that checks a CFF subset with it does not verify the
///     subsetter with the code under test. It reads the header, the Name, Top DICT, String, global subroutine, and
///     CharStrings INDEXes, the Top DICT, the charset (formats 0, 1, and 2), the FDSelect (format 3) and first Font
///     DICT of a CID-keyed program, and the Private DICT with its local subroutines. It throws on anything it cannot
///     read, which fails the test. Instances are immutable.
/// </remarks>
internal sealed class CffTestReader
{
    /// <summary>
    ///     Initializes a new reader over a CFF program.
    /// </summary>
    /// <param name="data">The program.</param>
    private CffTestReader(byte[] data)
    {
        int position = data[2];
        var names = ReadIndex(data, ref position);
        var topDicts = ReadIndex(data, ref position);
        var strings = ReadIndex(data, ref position);
        GlobalSubrs = ReadIndex(data, ref position);
        Name = Encoding.ASCII.GetString(names[0]);
        TopDict = ReadDict(topDicts[0]);
        TopDictBytes = topDicts[0];
        Strings = [.. strings.Select(Encoding.ASCII.GetString)];
        IsCidKeyed = TopDict.ContainsKey(1230);
        var charStringsPosition = (int)TopDict[17][0];
        CharStrings = ReadIndex(data, ref charStringsPosition);
        Charset = ReadCharset(data, TopDict.TryGetValue(15, out var charsetOffset) ? (int)charsetOffset[0] : 0, CharStrings.Length);

        // A CID-keyed program holds its Private DICT in the first Font DICT; a name-keyed one in the Top DICT
        var privateOperands = TopDict.GetValueOrDefault(18);
        if (IsCidKeyed)
        {
            var fdPosition = (int)TopDict[1236][0];
            var fontDict = ReadDict(ReadIndex(data, ref fdPosition)[0]);
            privateOperands = fontDict.GetValueOrDefault(18);
            FdSelect = ReadFdSelect(data, (int)TopDict[1237][0], CharStrings.Length);
        }

        if (privateOperands is not null)
        {
            var size = (int)privateOperands[0];
            var offset = (int)privateOperands[1];
            Private = ReadDict(data[offset..(offset + size)]);
            if (Private.TryGetValue(19, out var subrs))
            {
                var subrsPosition = offset + (int)subrs[0];
                LocalSubrs = ReadIndex(data, ref subrsPosition);
            }
        }
    }

    /// <summary>
    ///     Gets the font name of the Name INDEX.
    /// </summary>
    public string Name { get; }

    /// <summary>
    ///     Gets the operands of each Top DICT operator (escaped operators keyed 1200 plus their second byte).
    /// </summary>
    public Dictionary<int, double[]> TopDict { get; }

    /// <summary>
    ///     Gets the raw bytes of the Top DICT, in the order they are stored.
    /// </summary>
    public byte[] TopDictBytes { get; }

    /// <summary>
    ///     Gets the custom strings of the String INDEX (SID 391 and up).
    /// </summary>
    public string[] Strings { get; }

    /// <summary>
    ///     Gets a value indicating whether the program is CID-keyed.
    /// </summary>
    public bool IsCidKeyed { get; }

    /// <summary>
    ///     Gets the global subroutines.
    /// </summary>
    public byte[][] GlobalSubrs { get; }

    /// <summary>
    ///     Gets the charstring of each glyph.
    /// </summary>
    public byte[][] CharStrings { get; }

    /// <summary>
    ///     Gets the SID (or CID) of each glyph; 0 for glyph 0.
    /// </summary>
    public int[] Charset { get; }

    /// <summary>
    ///     Gets the Font DICT index of each glyph of a CID-keyed program; empty for a name-keyed one.
    /// </summary>
    public int[] FdSelect { get; } = [];

    /// <summary>
    ///     Gets the operands of each Private DICT operator, or null when the program has no Private DICT.
    /// </summary>
    public Dictionary<int, double[]>? Private { get; }

    /// <summary>
    ///     Gets the local subroutines; empty for none.
    /// </summary>
    public byte[][] LocalSubrs { get; } = [];

    /// <summary>
    ///     Reads a CFF program.
    /// </summary>
    /// <param name="data">The program bytes.</param>
    /// <returns>The reader.</returns>
    public static CffTestReader Parse(byte[] data) => new(data);

    /// <summary>
    ///     Reads an INDEX and advances past it.
    /// </summary>
    /// <param name="data">The bytes.</param>
    /// <param name="position">The INDEX position; advanced past it.</param>
    /// <returns>The entries.</returns>
    private static byte[][] ReadIndex(byte[] data, ref int position)
    {
        var count = (data[position] << 8) | data[position + 1];
        position += 2;
        if (count == 0)
        {
            return [];
        }

        var size = data[position++];
        var start = position;
        int OffsetAt(int index) => Enumerable.Range(0, size).Aggregate(0, (value, step) => (value << 8) | data[start + (index * size) + step]);
        var origin = start + ((count + 1) * size) - 1;
        var entries = Enumerable.Range(0, count).Select(index => data[(origin + OffsetAt(index))..(origin + OffsetAt(index + 1))]).ToArray();
        position = origin + OffsetAt(count);
        return entries;
    }

    /// <summary>
    ///     Reads a DICT into the operands of each operator.
    /// </summary>
    /// <param name="dict">The DICT bytes.</param>
    /// <returns>The operands of each operator; the last of a repeated operator wins.</returns>
    private static Dictionary<int, double[]> ReadDict(byte[] dict)
    {
        var result = new Dictionary<int, double[]>();
        var operands = new List<double>();
        var position = 0;
        while (position < dict.Length)
        {
            var b = dict[position++];
            if (b <= 21)
            {
                var key = b == 12 ? 1200 + dict[position++] : b;
                result[key] = [.. operands];
                operands.Clear();
            }
            else if (b == 28)
            {
                operands.Add((short)((dict[position] << 8) | dict[position + 1]));
                position += 2;
            }
            else if (b == 29)
            {
                operands.Add((dict[position] << 24) | (dict[position + 1] << 16) | (dict[position + 2] << 8) | dict[position + 3]);
                position += 4;
            }
            else if (b == 30)
            {
                operands.Add(ReadReal(dict, ref position));
            }
            else if (b <= 246)
            {
                operands.Add(b - 139);
            }
            else if (b <= 250)
            {
                operands.Add(((b - 247) * 256) + dict[position++] + 108);
            }
            else
            {
                operands.Add((-(b - 251) * 256) - dict[position++] - 108);
            }
        }

        return result;
    }

    /// <summary>
    ///     Reads a real number operand.
    /// </summary>
    /// <param name="dict">The DICT bytes.</param>
    /// <param name="position">The position after the 30 byte; advanced past the number.</param>
    /// <returns>The value.</returns>
    private static double ReadReal(byte[] dict, ref int position)
    {
        var text = new StringBuilder();
        string[] nibbles = ["0", "1", "2", "3", "4", "5", "6", "7", "8", "9", ".", "E", "E-", "", "-", ""];
        while (true)
        {
            var b = dict[position++];
            if ((b >> 4) == 15)
            {
                break;
            }

            text.Append(nibbles[b >> 4]);
            if ((b & 15) == 15)
            {
                break;
            }

            text.Append(nibbles[b & 15]);
        }

        return double.Parse(text.ToString(), CultureInfo.InvariantCulture);
    }

    /// <summary>
    ///     Reads a charset.
    /// </summary>
    /// <param name="data">The bytes.</param>
    /// <param name="offset">The charset offset; 0 is the predefined ISOAdobe charset.</param>
    /// <param name="glyphCount">The glyph count.</param>
    /// <returns>The SID or CID of each glyph.</returns>
    private static int[] ReadCharset(byte[] data, int offset, int glyphCount)
    {
        var charset = new int[glyphCount];
        if (offset == 0)
        {
            return [.. Enumerable.Range(0, glyphCount)];
        }

        var format = data[offset];
        var position = offset + 1;
        var glyph = 1;
        while (glyph < glyphCount)
        {
            if (format == 0)
            {
                charset[glyph++] = (data[position] << 8) | data[position + 1];
                position += 2;
                continue;
            }

            var first = (data[position] << 8) | data[position + 1];
            var left = format == 1 ? data[position + 2] : (data[position + 2] << 8) | data[position + 3];
            position += format == 1 ? 3 : 4;
            for (var step = 0; step <= left && glyph < glyphCount; step++)
            {
                charset[glyph++] = first + step;
            }
        }

        return charset;
    }

    /// <summary>
    ///     Reads a format 3 FDSelect.
    /// </summary>
    /// <param name="data">The bytes.</param>
    /// <param name="offset">The FDSelect offset.</param>
    /// <param name="glyphCount">The glyph count.</param>
    /// <returns>The Font DICT index of each glyph.</returns>
    private static int[] ReadFdSelect(byte[] data, int offset, int glyphCount)
    {
        Assert.Equal(3, data[offset]);
        var ranges = (data[offset + 1] << 8) | data[offset + 2];
        var result = new int[glyphCount];
        for (var index = 0; index < ranges; index++)
        {
            var record = offset + 3 + (3 * index);
            var first = (data[record] << 8) | data[record + 1];
            var next = (data[record + 3] << 8) | data[record + 4];
            Array.Fill(result, data[record + 2], first, next - first);
        }

        Assert.Equal(glyphCount, (data[offset + 3 + (3 * ranges)] << 8) | data[offset + 4 + (3 * ranges)]);
        return result;
    }
}
