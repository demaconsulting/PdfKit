namespace DemaConsulting.PdfKit.Fonts;

/// <summary>
///     One codespace range of a CMap: the byte length of its codes and, for each byte, the range of values it may
///     take.
/// </summary>
/// <remarks>
///     ISO 32000-2 §9.7.6.2 defines a codespace range by a low and a high code of the same length; a code of that
///     length is inside the range when each of its bytes lies between the bytes of the low and high codes at the
///     same position: <c>&lt;8140&gt; &lt;9FFC&gt;</c> holds <c>&lt;9050&gt;</c> but not <c>&lt;9030&gt;</c>, although
///     0x9030 lies numerically between the two codes, because its second byte is below 0x40. Codes are at most four
///     bytes long; the low and high codes are stored as big-endian unsigned integers. Immutable and thread-safe.
/// </remarks>
/// <param name="Length">The number of bytes of each code in the range, from 1 to 4.</param>
/// <param name="Low">The low code, as a big-endian unsigned integer.</param>
/// <param name="High">The high code, as a big-endian unsigned integer.</param>
internal readonly record struct CodespaceRange(int Length, uint Low, uint High)
{
    /// <summary>
    ///     Determines whether a code of the range's length lies inside the range, byte by byte.
    /// </summary>
    /// <param name="code">The code bytes; only the first <see cref="Length"/> bytes are examined.</param>
    /// <returns>
    ///     <see langword="true"/> when <paramref name="code"/> has at least <see cref="Length"/> bytes and each of
    ///     them is between the bytes of <see cref="Low"/> and <see cref="High"/> at the same position.
    /// </returns>
    public bool Contains(ReadOnlySpan<byte> code)
    {
        if (code.Length < Length)
        {
            return false;
        }

        // Compare each byte with the low and high bytes at the same position, most significant first
        for (var index = 0; index < Length; index++)
        {
            var shift = 8 * (Length - 1 - index);
            var low = (byte)(Low >> shift);
            var high = (byte)(High >> shift);
            if (code[index] < low || code[index] > high)
            {
                return false;
            }
        }

        return true;
    }

    /// <summary>
    ///     Determines whether a byte can start a code of this range.
    /// </summary>
    /// <param name="value">The first byte of a code.</param>
    /// <returns><see langword="true"/> when the byte is between the first bytes of the low and high codes.</returns>
    public bool ContainsFirstByte(byte value)
    {
        var shift = 8 * (Length - 1);
        return value >= (byte)(Low >> shift) && value <= (byte)(High >> shift);
    }
}
