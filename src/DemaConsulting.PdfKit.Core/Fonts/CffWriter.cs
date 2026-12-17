using System.Globalization;

namespace DemaConsulting.PdfKit.Fonts;

/// <summary>
///     Writes and splits the building blocks of a CFF font program: INDEX structures, fixed-width DICT integers and
///     operators, and the entries of a DICT.
/// </summary>
/// <remarks>
///     <para>
///         All DICT integers are written in the five-byte form (operator 29), so the length of a DICT never depends on
///         the offsets it holds and a program can be laid out before its offsets are known.
///     </para>
///     <para>
///         <see cref="SplitDict"/> treats its input as hostile: every operand is bounds-checked and a reserved byte or
///         truncated operand throws a <see cref="PdfFormatException"/>. The class is stateless and thread-safe.
///     </para>
/// </remarks>
internal static class CffWriter
{
    /// <summary>
    ///     The key base of the escaped DICT operators (12 followed by a second byte): the key is 1200 plus the second byte.
    /// </summary>
    public const int EscapedKeyBase = 1200;

    /// <summary>
    ///     The length of an integer written by <see cref="AppendInteger"/>.
    /// </summary>
    public const int IntegerLength = 5;

    /// <summary>
    ///     The first byte of a five-byte integer operand.
    /// </summary>
    private const byte FiveByteInteger = 29;

    /// <summary>
    ///     The first byte of an escaped operator.
    /// </summary>
    private const byte Escape = 12;

    /// <summary>
    ///     Builds a CFF INDEX.
    /// </summary>
    /// <param name="entries">The entries; at most 65535.</param>
    /// <returns>The INDEX bytes: only the zero count for no entries, else the count, the smallest offset size that
    ///     fits, the offsets, and the data.</returns>
    /// <exception cref="ArgumentException">Thrown when there are more than 65535 entries.</exception>
    public static byte[] WriteIndex(IReadOnlyList<byte[]> entries)
    {
        ArgumentNullException.ThrowIfNull(entries);
        if (entries.Count > ushort.MaxValue)
        {
            throw new ArgumentException("A CFF INDEX holds at most 65535 entries.", nameof(entries));
        }

        if (entries.Count == 0)
        {
            return [0, 0];
        }

        // Offsets are relative to the byte before the data, so the first is 1
        long total = 1;
        foreach (var entry in entries)
        {
            total += entry.Length;
        }

        var offsetSize = OffsetSizeFor(total);
        using var output = new MemoryStream();
        output.WriteByte((byte)(entries.Count >> 8));
        output.WriteByte((byte)entries.Count);
        output.WriteByte((byte)offsetSize);
        long offset = 1;
        WriteOffset(output, offset, offsetSize);
        foreach (var entry in entries)
        {
            offset += entry.Length;
            WriteOffset(output, offset, offsetSize);
        }

        foreach (var entry in entries)
        {
            output.Write(entry);
        }

        return output.ToArray();
    }

    /// <summary>
    ///     Appends an integer operand in its five-byte form.
    /// </summary>
    /// <param name="dict">The DICT bytes.</param>
    /// <param name="value">The value.</param>
    public static void AppendInteger(List<byte> dict, int value)
    {
        dict.Add(FiveByteInteger);
        dict.Add((byte)(value >> 24));
        dict.Add((byte)(value >> 16));
        dict.Add((byte)(value >> 8));
        dict.Add((byte)value);
    }

    /// <summary>
    ///     Appends an integer operand in its shortest form: one byte for −107 to 107, two bytes for 108 to 1131 and
    ///     −1131 to −108, else the five-byte form.
    /// </summary>
    /// <remarks>
    ///     Only operands whose value never depends on the layout may use this form, since the length of the DICT must
    ///     not change when the offsets are known. The <c>ROS</c> operands of a subset use it because veraPDF recognizes
    ///     the <c>ROS</c> operator at the start of a Top DICT with a fast path that assumes the compact encoding of the
    ///     Registry and Ordering string IDs.
    /// </remarks>
    /// <param name="dict">The DICT bytes.</param>
    /// <param name="value">The value.</param>
    public static void AppendCompactInteger(List<byte> dict, int value)
    {
        switch (value)
        {
            case >= -107 and <= 107:
                dict.Add((byte)(value + 139));
                break;
            case >= 108 and <= 1131:
                dict.Add((byte)(247 + ((value - 108) >> 8)));
                dict.Add((byte)(value - 108));
                break;
            case >= -1131 and <= -108:
                dict.Add((byte)(251 + ((-value - 108) >> 8)));
                dict.Add((byte)(-value - 108));
                break;
            default:
                AppendInteger(dict, value);
                break;
        }
    }

    /// <summary>
    ///     Appends an operator.
    /// </summary>
    /// <param name="dict">The DICT bytes.</param>
    /// <param name="key">The operator key: the operator byte, or 1200 plus the second byte of an escaped operator.</param>
    public static void AppendOperator(List<byte> dict, int key)
    {
        if (key >= EscapedKeyBase)
        {
            dict.Add(Escape);
            dict.Add((byte)(key - EscapedKeyBase));
        }
        else
        {
            dict.Add((byte)key);
        }
    }

    /// <summary>
    ///     Splits a DICT into its entries: each operator with the operands in front of it.
    /// </summary>
    /// <param name="dict">The DICT bytes.</param>
    /// <returns>The entries in order, each with its key, and the range of its operands and operator in the DICT.</returns>
    /// <exception cref="PdfFormatException">Thrown for a truncated operand or operator or a reserved byte.</exception>
    public static List<DictEntry> SplitDict(ReadOnlySpan<byte> dict)
    {
        var entries = new List<DictEntry>();
        var start = 0;
        var position = 0;
        while (position < dict.Length)
        {
            var first = dict[position];
            if (first > 21)
            {
                position = SkipOperand(dict, position);
                continue;
            }

            // An operator ends the entry; 12 escapes to a second byte
            var key = (int)first;
            position++;
            if (first == Escape)
            {
                if (position >= dict.Length)
                {
                    throw Malformed("A CFF DICT ends inside an escaped operator.", position);
                }

                key = EscapedKeyBase + dict[position++];
            }

            entries.Add(new DictEntry(key, start, position));
            start = position;
        }

        if (start != dict.Length)
        {
            throw Malformed("A CFF DICT ends with operands and no operator.", start);
        }

        return entries;
    }

    /// <summary>
    ///     Gets the position after the operand that starts at a position.
    /// </summary>
    /// <param name="dict">The DICT bytes.</param>
    /// <param name="position">The position of the operand's first byte.</param>
    /// <returns>The position after the operand.</returns>
    /// <exception cref="PdfFormatException">Thrown for a truncated operand or a reserved byte.</exception>
    private static int SkipOperand(ReadOnlySpan<byte> dict, int position)
    {
        var first = dict[position];
        var length = first switch
        {
            28 => 3,
            29 => 5,
            >= 32 and <= 246 => 1,
            >= 247 and <= 254 => 2,
            30 => -1,
            _ => 0,
        };
        if (length == 0)
        {
            throw Malformed(string.Create(CultureInfo.InvariantCulture, $"A CFF DICT holds the reserved byte {first}."), position);
        }

        if (length > 0)
        {
            return position + length <= dict.Length ? position + length : throw Malformed("A CFF DICT operand is truncated.", position);
        }

        // A real number runs through nibbles until one of them is 15
        for (var index = position + 1; index < dict.Length; index++)
        {
            if ((dict[index] & 0x0F) == 0x0F || (dict[index] >> 4) == 0x0F)
            {
                return index + 1;
            }
        }

        throw Malformed("A CFF DICT real number is truncated.", position);
    }

    /// <summary>
    ///     Gets the smallest offset size that holds a value.
    /// </summary>
    /// <param name="largest">The largest offset to write.</param>
    /// <returns>1 to 4.</returns>
    private static int OffsetSizeFor(long largest)
    {
        var size = 1;
        for (var limit = 0xFFL; largest > limit && size < 4; limit = (limit << 8) | 0xFF)
        {
            size++;
        }

        return size;
    }

    /// <summary>
    ///     Writes a big-endian offset.
    /// </summary>
    /// <param name="output">The output.</param>
    /// <param name="value">The offset.</param>
    /// <param name="size">The offset size, 1 to 4.</param>
    private static void WriteOffset(Stream output, long value, int size)
    {
        for (var shift = 8 * (size - 1); shift >= 0; shift -= 8)
        {
            output.WriteByte((byte)(value >> shift));
        }
    }

    /// <summary>
    ///     Creates the exception for a malformed CFF structure.
    /// </summary>
    /// <param name="message">The message.</param>
    /// <param name="offset">The position in the structure.</param>
    /// <returns>The exception.</returns>
    private static PdfFormatException Malformed(string message, int offset) =>
        new(message, offset) { Code = PdfErrorCodes.FontProgramInvalid };

    /// <summary>
    ///     One entry of a DICT: an operator and the operands before it.
    /// </summary>
    /// <param name="Key">The operator key: the operator byte, or 1200 plus the second byte of an escaped operator.</param>
    /// <param name="Start">The position of the first operand byte (or of the operator when there are no operands).</param>
    /// <param name="End">The position after the operator.</param>
    public readonly record struct DictEntry(int Key, int Start, int End);
}
