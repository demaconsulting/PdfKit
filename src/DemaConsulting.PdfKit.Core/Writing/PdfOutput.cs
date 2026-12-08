using System.Security.Cryptography;
using System.Text;

namespace DemaConsulting.PdfKit.Writing;

/// <summary>
///     A forward-only byte sink for writing a PDF file that knows its position and can hash what it writes.
/// </summary>
/// <remarks>
///     <para>
///         Every offset a PDF file records (cross-reference entries, <c>startxref</c>, <c>/Prev</c>) is the
///         position of some byte in the output, so the writers need the position of the next byte at all times;
///         and the file identifier is derived from a hash of the written bytes. This class provides both on top
///         of any writable stream, which need not be seekable: <see cref="Position"/> counts the bytes written
///         through this instance, starting at zero, so it is the offset relative to the first byte written. That
///         offset is a file offset because every save starts the file at the first byte it writes; the document
///         refuses a seekable stream that is not at position 0, so for a seekable stream it is also the stream
///         position.
///     </para>
///     <para>
///         Small writes are collected in an internal buffer and passed to the stream in larger blocks;
///         <see cref="Flush"/> must be called once writing is complete. The stream is never closed by this class.
///         Instances are not thread-safe; one instance serves one save operation.
///     </para>
/// </remarks>
internal sealed class PdfOutput : IDisposable
{
    /// <summary>
    ///     The size of the internal write buffer.
    /// </summary>
    private const int BufferSize = 16 * 1024;

    /// <summary>
    ///     The stream the bytes are written to.
    /// </summary>
    private readonly Stream _stream;

    /// <summary>
    ///     The bytes written but not yet passed to the stream.
    /// </summary>
    private readonly byte[] _buffer = new byte[BufferSize];

    /// <summary>
    ///     The number of bytes in <see cref="_buffer"/>.
    /// </summary>
    private int _buffered;

    /// <summary>
    ///     The running SHA-256 hash of the bytes written since <see cref="StartHash"/>, or
    ///     <see langword="null"/> while no hash is being computed.
    /// </summary>
    private IncrementalHash? _hash;

    /// <summary>
    ///     Initializes a new instance of the <see cref="PdfOutput"/> class.
    /// </summary>
    /// <param name="stream">The writable stream to write to; it is not closed by this instance.</param>
    /// <exception cref="ArgumentNullException">Thrown when <paramref name="stream"/> is null.</exception>
    /// <exception cref="ArgumentException">Thrown when <paramref name="stream"/> is not writable.</exception>
    public PdfOutput(Stream stream)
    {
        ArgumentNullException.ThrowIfNull(stream);
        if (!stream.CanWrite)
        {
            throw new ArgumentException("The output stream is not writable.", nameof(stream));
        }

        _stream = stream;
    }

    /// <summary>
    ///     Gets the number of bytes written through this instance, which is the offset of the next byte.
    /// </summary>
    /// <remarks>
    ///     A file offset, because the save starts the file at the first byte written through this instance; it
    ///     equals the underlying stream's position only when the stream started at 0, which the document requires
    ///     of a seekable stream.
    /// </remarks>
    public long Position { get; private set; }

    /// <summary>
    ///     Writes bytes.
    /// </summary>
    /// <param name="bytes">The bytes; may be empty.</param>
    /// <exception cref="IOException">Thrown when the stream fails.</exception>
    public void Write(ReadOnlySpan<byte> bytes)
    {
        // Hash exactly what is written, in order
        _hash?.AppendData(bytes);
        Position += bytes.Length;

        // Large blocks bypass the buffer; small ones are collected
        if (bytes.Length >= BufferSize)
        {
            FlushBuffer();
            _stream.Write(bytes);
            return;
        }

        if (_buffered + bytes.Length > BufferSize)
        {
            FlushBuffer();
        }

        bytes.CopyTo(_buffer.AsSpan(_buffered));
        _buffered += bytes.Length;
    }

    /// <summary>
    ///     Writes one byte.
    /// </summary>
    /// <param name="value">The byte.</param>
    /// <exception cref="IOException">Thrown when the stream fails.</exception>
    public void WriteByte(byte value) => Write([value]);

    /// <summary>
    ///     Writes text that consists of ASCII characters only, one byte per character.
    /// </summary>
    /// <remarks>
    ///     PDF syntax (keywords, numbers, delimiters) is ASCII; callers never pass other characters.
    /// </remarks>
    /// <param name="text">The ASCII text; must not be null.</param>
    /// <exception cref="ArgumentNullException">Thrown when <paramref name="text"/> is null.</exception>
    /// <exception cref="IOException">Thrown when the stream fails.</exception>
    public void WriteAscii(string text)
    {
        ArgumentNullException.ThrowIfNull(text);

        // Small text is converted on the stack; ASCII is one byte per character
        const int stackLimit = 256;
        var bytes = text.Length <= stackLimit ? stackalloc byte[text.Length] : new byte[text.Length];
        Encoding.ASCII.GetBytes(text, bytes);
        Write(bytes);
    }

    /// <summary>
    ///     Starts computing a SHA-256 hash of the bytes written from now on, discarding any hash in progress.
    /// </summary>
    /// <remarks>
    ///     Used to derive the file identifier from the content written before the cross-reference section.
    /// </remarks>
    public void StartHash()
    {
        _hash?.Dispose();
        _hash = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
    }

    /// <summary>
    ///     Returns the SHA-256 hash of the bytes written since <see cref="StartHash"/> and stops hashing.
    /// </summary>
    /// <returns>The 32-byte hash.</returns>
    /// <exception cref="InvalidOperationException">Thrown when no hash was started.</exception>
    public byte[] GetHash()
    {
        var hash = _hash ?? throw new InvalidOperationException("No hash was started.");
        _hash = null;
        using (hash)
        {
            return hash.GetHashAndReset();
        }
    }

    /// <summary>
    ///     Passes all buffered bytes to the stream and flushes the stream.
    /// </summary>
    /// <exception cref="IOException">Thrown when the stream fails.</exception>
    public void Flush()
    {
        FlushBuffer();
        _stream.Flush();
    }

    /// <summary>
    ///     Releases the hash in progress, if any. Buffered bytes are not written; call <see cref="Flush"/> first.
    /// </summary>
    public void Dispose()
    {
        _hash?.Dispose();
        _hash = null;
    }

    /// <summary>
    ///     Passes the buffered bytes to the stream.
    /// </summary>
    /// <exception cref="IOException">Thrown when the stream fails.</exception>
    private void FlushBuffer()
    {
        if (_buffered > 0)
        {
            _stream.Write(_buffer, 0, _buffered);
            _buffered = 0;
        }
    }
}
