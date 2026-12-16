namespace DemaConsulting.PdfKit.Security;

/// <summary>
///     The RC4 stream cipher, which the PDF Standard security handler uses for revisions 2 to 4.
/// </summary>
/// <remarks>
///     <para>
///         RC4 is cryptographically broken and .NET does not provide it, but documents encrypted with security
///         handler revisions 2 to 4 (ISO 32000-2 §7.6.3 and §7.6.4) can only be read, and legacy files for
///         compatibility written, with it: the cipher is
///         mandated by the file format, not chosen by PdfKit. The class implements the classic key-scheduling
///         and pseudo-random generation algorithms. RC4 is symmetric, so the same transform encrypts and
///         decrypts.
///     </para>
///     <para>
///         The class is stateless and thread-safe; every call builds its own cipher state.
///     </para>
/// </remarks>
internal static class Rc4
{
    /// <summary>
    ///     The shortest key RC4 accepts, in bytes.
    /// </summary>
    public const int MinKeyLength = 1;

    /// <summary>
    ///     The longest key RC4 accepts, in bytes; longer keys would not influence the 256-byte state.
    /// </summary>
    public const int MaxKeyLength = 256;

    /// <summary>
    ///     The size of the RC4 state permutation.
    /// </summary>
    private const int StateSize = 256;

    /// <summary>
    ///     Encrypts or decrypts data with RC4.
    /// </summary>
    /// <remarks>
    ///     The data is combined (exclusive or) with the key stream that starts at its first byte; no bytes of
    ///     the key stream are discarded, as the PDF format requires. The input is not modified.
    /// </remarks>
    /// <param name="key">The key; between <see cref="MinKeyLength"/> and <see cref="MaxKeyLength"/> bytes.</param>
    /// <param name="data">The data to transform; may be empty.</param>
    /// <returns>A new array of the same length as <paramref name="data"/> holding the transformed bytes.</returns>
    /// <exception cref="ArgumentException">Thrown when <paramref name="key"/> is empty or longer than 256 bytes.</exception>
    public static byte[] Transform(ReadOnlySpan<byte> key, ReadOnlySpan<byte> data)
    {
        // Reject keys the algorithm cannot use: an empty key has no bytes to cycle through
        if (key.Length is < MinKeyLength or > MaxKeyLength)
        {
            throw new ArgumentException("The RC4 key must be between 1 and 256 bytes long.", nameof(key));
        }

        // Key-scheduling algorithm: permute the identity state under control of the key
        Span<byte> state = stackalloc byte[StateSize];
        for (var i = 0; i < StateSize; i++)
        {
            state[i] = (byte)i;
        }

        var j = 0;
        for (var i = 0; i < StateSize; i++)
        {
            j = (j + state[i] + key[i % key.Length]) & 0xFF;
            (state[i], state[j]) = (state[j], state[i]);
        }

        // Pseudo-random generation algorithm: produce one key stream byte per data byte and combine them
        var output = new byte[data.Length];
        var x = 0;
        j = 0;
        for (var n = 0; n < data.Length; n++)
        {
            x = (x + 1) & 0xFF;
            j = (j + state[x]) & 0xFF;
            (state[x], state[j]) = (state[j], state[x]);
            output[n] = (byte)(data[n] ^ state[(state[x] + state[j]) & 0xFF]);
        }

        return output;
    }
}
