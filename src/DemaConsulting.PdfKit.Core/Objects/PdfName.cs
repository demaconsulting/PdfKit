using System.Text;
using System.Text.Unicode;

namespace DemaConsulting.PdfKit.Objects;

/// <summary>
///     A PDF name object (<c>/Type</c>): an atomic symbol used chiefly as a dictionary key.
/// </summary>
/// <remarks>
///     <para>
///         A PDF name is a sequence of bytes, not of characters (ISO 32000-2 §7.3.5), so equality and hashing
///         compare the bytes exactly. <see cref="Value"/> presents the bytes as text: as UTF-8 when they are
///         valid UTF-8 (the encoding PDF 2.0 recommends), otherwise byte for byte as Latin-1 so that no
///         information is lost. The leading slash and any <c>#xx</c> escapes are syntax, not part of the name.
///     </para>
///     <para>
///         Equality is by value, so <c>==</c> compares names and a parsed name equals the same name created from text.
///         Instances are immutable and thread-safe.
///     </para>
/// </remarks>
public sealed class PdfName : PdfObject, IEquatable<PdfName>
{
    /// <summary>
    ///     The bytes of the name, owned exclusively by this instance.
    /// </summary>
    private readonly byte[] _bytes;

    /// <summary>
    ///     The hash of <see cref="_bytes"/>, computed once because names are hashed on every dictionary lookup.
    /// </summary>
    private readonly int _hashCode;

    /// <summary>
    ///     Initializes a new instance of the <see cref="PdfName"/> class from text.
    /// </summary>
    /// <param name="value">The name without the leading slash; encoded as UTF-8. May be empty.</param>
    /// <exception cref="ArgumentNullException">Thrown when <paramref name="value"/> is null.</exception>
    public PdfName(string value)
    {
        ArgumentNullException.ThrowIfNull(value);

        // Encode as UTF-8 (PDF 2.0 recommendation); decode the display value back from the bytes so that a
        // name built from text and the same name read from a file always present the same Value
        _bytes = Encoding.UTF8.GetBytes(value);
        Value = DecodeValue(_bytes);
        _hashCode = ComputeHash(_bytes);
    }

    /// <summary>
    ///     Initializes a new instance of the <see cref="PdfName"/> class that takes ownership of a byte array.
    /// </summary>
    /// <param name="bytes">The name bytes; the caller must not modify the array afterwards.</param>
    private PdfName(byte[] bytes)
    {
        _bytes = bytes;
        Value = DecodeValue(bytes);
        _hashCode = ComputeHash(bytes);
    }

    /// <summary>
    ///     Creates a name from text, sharing the instance of a name that the library uses often.
    /// </summary>
    /// <remarks>
    ///     The result equals <c>new PdfName(value)</c>, because names compare by value; the method only avoids creating
    ///     the common names (<c>/Type</c>, <c>/Kids</c>, <c>/Contents</c>, and so on) again and again. A name that the
    ///     library does not use often is created like any other: nothing is cached, so hostile text cannot grow a cache.
    /// </remarks>
    /// <param name="value">The name without the leading slash; encoded as UTF-8. May be empty.</param>
    /// <returns>The name.</returns>
    /// <exception cref="ArgumentNullException">Thrown when <paramref name="value"/> is null.</exception>
    public static PdfName Of(string value)
    {
        ArgumentNullException.ThrowIfNull(value);
        return PdfNames.Find(value) ?? new PdfName(value);
    }

    /// <summary>
    ///     Gets the name as text, without the leading slash.
    /// </summary>
    /// <remarks>
    ///     UTF-8 decoding of the bytes when they are valid UTF-8; otherwise each byte becomes the character
    ///     with the same code (Latin-1), so distinct byte sequences stay distinguishable.
    /// </remarks>
    public string Value { get; }

    /// <summary>
    ///     Gets the bytes of the name, without the leading slash and with <c>#xx</c> escapes already decoded.
    /// </summary>
    public ReadOnlyMemory<byte> Bytes => _bytes;

    /// <summary>
    ///     Creates a name from its raw bytes, as a parser reads them from a file.
    /// </summary>
    /// <param name="bytes">The name bytes, with <c>#xx</c> escapes already decoded; copied by this method.</param>
    /// <returns>A new name holding a private copy of <paramref name="bytes"/>.</returns>
    public static PdfName FromBytes(ReadOnlySpan<byte> bytes) => new(bytes.ToArray());

    /// <summary>
    ///     Determines whether two names are equal.
    /// </summary>
    /// <param name="left">The first name; may be <see langword="null"/>.</param>
    /// <param name="right">The second name; may be <see langword="null"/>.</param>
    /// <returns><see langword="true"/> when both are null or both have the same bytes.</returns>
    public static bool operator ==(PdfName? left, PdfName? right) =>
        left is null ? right is null : left.Equals(right);

    /// <summary>
    ///     Determines whether two names differ.
    /// </summary>
    /// <param name="left">The first name; may be <see langword="null"/>.</param>
    /// <param name="right">The second name; may be <see langword="null"/>.</param>
    /// <returns><see langword="true"/> when the names are not equal.</returns>
    public static bool operator !=(PdfName? left, PdfName? right) => !(left == right);

    /// <summary>
    ///     Determines whether this name has the same bytes as another.
    /// </summary>
    /// <param name="other">The other name; may be <see langword="null"/>.</param>
    /// <returns><see langword="true"/> when the byte sequences are identical.</returns>
    public bool Equals(PdfName? other) =>
        other is not null && (ReferenceEquals(this, other) ||
                              (_hashCode == other._hashCode && _bytes.AsSpan().SequenceEqual(other._bytes)));

    /// <summary>
    ///     Determines whether an object is a name with the same bytes as this one.
    /// </summary>
    /// <param name="obj">The object to compare with; may be <see langword="null"/>.</param>
    /// <returns><see langword="true"/> when <paramref name="obj"/> is a <see cref="PdfName"/> with identical bytes.</returns>
    public override bool Equals(object? obj) => obj is PdfName other && Equals(other);

    /// <inheritdoc />
    public override int GetHashCode() => _hashCode;

    /// <summary>
    ///     Returns the name with its leading slash, for diagnostics.
    /// </summary>
    /// <returns>A slash followed by <see cref="Value"/>, for example <c>/Type</c>.</returns>
    public override string ToString() => "/" + Value;

    /// <summary>
    ///     Computes a hash of name bytes that is stable for the lifetime of the process.
    /// </summary>
    /// <param name="bytes">The name bytes.</param>
    /// <returns>The hash code.</returns>
    private static int ComputeHash(byte[] bytes)
    {
        var hash = new HashCode();
        hash.AddBytes(bytes);
        return hash.ToHashCode();
    }

    /// <summary>
    ///     Converts name bytes to display text without losing information.
    /// </summary>
    /// <param name="bytes">The name bytes.</param>
    /// <returns>The UTF-8 text when the bytes are valid UTF-8; otherwise the Latin-1 text.</returns>
    private static string DecodeValue(byte[] bytes) =>
        Utf8.IsValid(bytes) ? Encoding.UTF8.GetString(bytes) : Encoding.Latin1.GetString(bytes);
}
