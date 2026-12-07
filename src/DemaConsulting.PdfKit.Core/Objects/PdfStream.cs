using System.Globalization;

namespace DemaConsulting.PdfKit.Objects;

/// <summary>
///     A PDF stream object: a dictionary that describes a sequence of bytes, and the bytes themselves.
/// </summary>
/// <remarks>
///     <para>
///         A stream (ISO 32000-2 §7.3.8) carries content such as page descriptions, images, and fonts. Its
///         data is normally compressed or otherwise encoded by the filters named in the <c>/Filter</c> entry of
///         <see cref="Dictionary"/>. <see cref="EncodedData"/> holds the data exactly as those filters left it:
///         in an encrypted document it is already decrypted, but it is still filter-encoded.
///     </para>
///     <para>
///         The stream does not keep <c>/Length</c> in step with <see cref="EncodedData"/>; the data length is
///         authoritative, and a writer derives <c>/Length</c> from it. The data memory is not copied, so the
///         caller must not modify it afterwards. The reference to <see cref="Dictionary"/> never changes, but
///         the dictionary itself is mutable and unsynchronized: concurrent reads are safe, modification needs
///         exclusive access.
///     </para>
/// </remarks>
public sealed class PdfStream : PdfObject
{
    /// <summary>
    ///     Initializes a new instance of the <see cref="PdfStream"/> class.
    /// </summary>
    /// <param name="dictionary">The stream dictionary; must not be null. It is used as given, not copied.</param>
    /// <param name="encodedData">
    ///     The filter-encoded data; may be empty. The memory is not copied, so the caller must not modify it
    ///     afterwards.
    /// </param>
    /// <exception cref="ArgumentNullException">Thrown when <paramref name="dictionary"/> is null.</exception>
    public PdfStream(PdfDictionary dictionary, ReadOnlyMemory<byte> encodedData)
    {
        ArgumentNullException.ThrowIfNull(dictionary);

        Dictionary = dictionary;
        EncodedData = encodedData;
    }

    /// <summary>
    ///     Gets the stream dictionary, which describes the data (for example <c>/Filter</c> and
    ///     <c>/DecodeParms</c>).
    /// </summary>
    public PdfDictionary Dictionary { get; }

    /// <summary>
    ///     Gets the stream data after decryption and before the stream filters are applied.
    /// </summary>
    public ReadOnlyMemory<byte> EncodedData { get; }

    /// <summary>
    ///     Returns a short summary of the stream, for diagnostics.
    /// </summary>
    /// <returns>The encoded data length, for example <c>stream (120 bytes)</c>.</returns>
    public override string ToString() =>
        string.Create(CultureInfo.InvariantCulture, $"stream ({EncodedData.Length} bytes)");
}
