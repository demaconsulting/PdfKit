using System.Buffers;

namespace DemaConsulting.PdfKit.Filters;

/// <summary>
///     A bounded, chunked output buffer for the expanding stream filters (Flate, LZW, ASCII85, run-length) that
///     keeps the memory allocated near the number of bytes produced, never a multiple of the limit.
/// </summary>
/// <remarks>
///     <para>
///         A doubling <c>byte[]</c> allocates about twice its final size in total (every earlier, smaller array
///         is garbage) and a final trimmed copy adds the output size once more, so a decompression bomb that is
///         stopped by the limit cost two to three times the limit before it was refused. This buffer writes into
///         arrays rented from a private, bounded pool: a single array that grows by renting a larger
///         one up to <see cref="ChunkBytes"/>, then a list of <see cref="ChunkBytes"/> chunks. Refusing a bomb
///         allocates at most about the limit once, and a successful decode allocates only the exact-size result
///         (plus the chunks it rents, which the pool may reuse).
///     </para>
///     <para>
///         <b>Retention.</b> The pool (<see cref="Pool"/>) keeps at most <see cref="MaxPooledPerBucket"/> arrays of
///         each power-of-two size up to <see cref="ChunkBytes"/>, which is at most about 16 MiB in all for the whole
///         process (8 × the sum of 16 B … 1 MiB). A decode that rents more chunks than that (a large or hostile
///         output) returns the surplus to the pool, which drops it, and the garbage collector reclaims it, so a
///         256 MiB decode does not leave 256 MiB resident, as the unbounded shared pool did (which kept the chunks
///         until its own trimming). The memory a decode holds <em>while</em> it runs is not bounded by the pool, only
///         by the output limit.
///     </para>
///     <para>
///         Every chunk after the first starts with a copy of the last <see cref="WindowBytes"/> bytes of output
///         (the window an LZ77 back-reference may reach), so <see cref="Copy"/> always reads one contiguous
///         array. The copied window is not part of the output. The caller must call <see cref="Dispose"/> (the
///         rented arrays are returned in a <see langword="finally"/> path). Not thread-safe; owned by one decode
///         call.
///     </para>
/// </remarks>
internal sealed class DecodeOutput : IDisposable
{
    /// <summary>
    ///     The size of a chunk: 1 MiB, the largest array <see cref="Pool"/> keeps.
    /// </summary>
    internal const int ChunkBytes = 1 << 20;

    /// <summary>
    ///     The most arrays of one size <see cref="Pool"/> keeps; with the sizes it serves (16 B to
    ///     <see cref="ChunkBytes"/>) that bounds what the process retains between decodes to about 16 MiB.
    /// </summary>
    internal const int MaxPooledPerBucket = 8;

    /// <summary>
    ///     The private pool of the buffers of every decode: bounded, so that the chunks of a large decode are
    ///     released to the garbage collector instead of staying resident.
    /// </summary>
    internal static readonly ArrayPool<byte> Pool = ArrayPool<byte>.Create(ChunkBytes, MaxPooledPerBucket);

    /// <summary>
    ///     The distance of the farthest LZ77 back-reference (a 32 KiB window), copied to the start of each chunk.
    /// </summary>
    private const int WindowBytes = 32768;

    /// <summary>
    ///     The smallest initial capacity, in bytes.
    /// </summary>
    private const int MinimumCapacity = 4096;

    /// <summary>
    ///     The completed chunks, in order; each holds its meaningful bytes from <c>Start</c> to <c>End</c>.
    /// </summary>
    private readonly List<(byte[] Array, int Start, int End)> _full = [];

    /// <summary>
    ///     The name of the filter, used in the message of the limit error.
    /// </summary>
    private readonly string _filterName;

    /// <summary>
    ///     The largest number of bytes the output may hold.
    /// </summary>
    private readonly long _maxBytes;

    /// <summary>
    ///     The receiver of the output when the buffer only inspects it; null when the output is kept.
    /// </summary>
    private readonly IDecodeSink? _sink;

    /// <summary>
    ///     The rented array being written; empty after <see cref="Dispose"/>.
    /// </summary>
    private byte[] _buffer;

    /// <summary>
    ///     The index in <see cref="_buffer"/> of the first output byte (after the copied window).
    /// </summary>
    private int _start;

    /// <summary>
    ///     The index in <see cref="_buffer"/> after the last byte written.
    /// </summary>
    private int _used;

    /// <summary>
    ///     Initializes a new instance of the <see cref="DecodeOutput"/> class.
    /// </summary>
    /// <param name="filterName">The filter name for the limit error, such as <c>FlateDecode</c>.</param>
    /// <param name="maxBytes">The output limit, already validated by the caller (between zero and the maximum array length).</param>
    /// <param name="expectedBytes">A hint for the first capacity, such as a multiple of the input length; clamped to a sane range.</param>
    /// <param name="sink">
    ///     When given, the output is passed to the sink piece by piece and not retained (apart from the window of
    ///     the last 32 KiB), so that <see cref="ToArray"/> is not available; call <see cref="Flush"/> after the last write.
    /// </param>
    public DecodeOutput(string filterName, long maxBytes, long expectedBytes, IDecodeSink? sink = null)
    {
        _filterName = filterName;
        _maxBytes = maxBytes;
        _sink = sink;
        _buffer = Pool.Rent((int)Math.Clamp(expectedBytes, MinimumCapacity, ChunkBytes));
    }

    /// <summary>
    ///     Gets the number of bytes written so far.
    /// </summary>
    public int Count { get; private set; }

    /// <summary>
    ///     Appends one byte.
    /// </summary>
    /// <param name="value">The byte to append.</param>
    /// <exception cref="PdfFormatException">Thrown when the byte would exceed the output limit.</exception>
    public void Write(byte value)
    {
        EnsureRoom(1);
        _buffer[_used++] = value;
        Count++;
    }

    /// <summary>
    ///     Appends a run of bytes.
    /// </summary>
    /// <param name="values">The bytes to append; at most 64 KiB.</param>
    /// <exception cref="PdfFormatException">Thrown when the bytes would exceed the output limit.</exception>
    public void Write(ReadOnlySpan<byte> values)
    {
        values.CopyTo(GetSpan(values.Length));
        Advance(values.Length);
    }

    /// <summary>
    ///     Appends a copy of earlier output (an LZ77 back-reference).
    /// </summary>
    /// <remarks>
    ///     When the source and destination overlap (a distance shorter than the length) the most recent bytes
    ///     repeat, so the copy goes byte by byte; otherwise the bytes are copied as one block.
    /// </remarks>
    /// <param name="distance">How far back the copy starts; between 1 and the smaller of <see cref="Count"/> and 32,768.</param>
    /// <param name="length">The number of bytes to copy; at most 64 KiB.</param>
    /// <exception cref="PdfFormatException">Thrown when the bytes would exceed the output limit.</exception>
    public void Copy(int distance, int length)
    {
        EnsureRoom(length);
        var source = _used - distance;
        if (distance >= length)
        {
            _buffer.AsSpan(source, length).CopyTo(_buffer.AsSpan(_used));
            _used += length;
        }
        else
        {
            for (var i = 0; i < length; i++)
            {
                _buffer[_used++] = _buffer[source + i];
            }
        }

        Count += length;
    }

    /// <summary>
    ///     Reserves room for bytes the caller writes directly.
    /// </summary>
    /// <remarks>
    ///     The span is valid until the next call that writes to or reserves room in this buffer. The caller
    ///     writes into it and then calls <see cref="Advance"/> with the number of bytes written.
    /// </remarks>
    /// <param name="length">The number of bytes about to be written; at most 64 KiB.</param>
    /// <returns>A span of exactly <paramref name="length"/> bytes at the end of the output.</returns>
    /// <exception cref="PdfFormatException">Thrown when the bytes would exceed the output limit.</exception>
    public Span<byte> GetSpan(int length)
    {
        EnsureRoom(length);
        return _buffer.AsSpan(_used, length);
    }

    /// <summary>
    ///     Counts bytes written into a span from <see cref="GetSpan"/>.
    /// </summary>
    /// <param name="length">The number of bytes written; at most the length that was reserved.</param>
    public void Advance(int length)
    {
        _used += length;
        Count += length;
    }

    /// <summary>
    ///     Returns the bytes written so far.
    /// </summary>
    /// <returns>A new array holding exactly <see cref="Count"/> bytes (the only allocation that grows with the output).</returns>
    /// <exception cref="InvalidOperationException">Thrown when the buffer passes its output to a sink.</exception>
    public byte[] ToArray()
    {
        if (_sink is not null)
        {
            throw new InvalidOperationException("A buffer with a sink does not keep its output.");
        }

        // Allocate the exact result once and copy the chunks into it in order
        var result = GC.AllocateUninitializedArray<byte>(Count);
        var position = 0;
        foreach (var (array, start, end) in _full)
        {
            array.AsSpan(start, end - start).CopyTo(result.AsSpan(position));
            position += end - start;
        }

        _buffer.AsSpan(_start, _used - _start).CopyTo(result.AsSpan(position));
        return result;
    }

    /// <summary>
    ///     Passes the bytes not yet delivered to the sink.
    /// </summary>
    /// <remarks>Does nothing when the buffer has no sink. Call it once, after the last write.</remarks>
    public void Flush()
    {
        if (_sink is null)
        {
            return;
        }

        _sink.Consume(_buffer.AsSpan(_start, _used - _start));
        _start = _used;
    }

    /// <summary>
    ///     Returns every rented array to the pool, which keeps only its bounded share (see the remarks of the
    ///     class) and lets the rest be collected.
    /// </summary>
    public void Dispose()
    {
        foreach (var (array, _, _) in _full)
        {
            Pool.Return(array);
        }

        _full.Clear();
        if (_buffer.Length > 0)
        {
            Pool.Return(_buffer);
            _buffer = [];
        }
    }

    /// <summary>
    ///     Makes room for more bytes, enforcing the output limit before anything is written.
    /// </summary>
    /// <param name="length">The number of bytes about to be written.</param>
    /// <exception cref="PdfFormatException">Thrown when the bytes would exceed the output limit.</exception>
    private void EnsureRoom(int length)
    {
        // Refuse before writing so that a decompression bomb never grows the output past the limit
        if (length > _maxBytes - Count)
        {
            throw new PdfFormatException(
                $"The {_filterName} data expands beyond the limit of {_maxBytes} bytes.")
            {
                Code = PdfErrorCodes.LimitDecodedSize,
            };
        }

        if (_used + length <= _buffer.Length)
        {
            return;
        }

        // Grow the single array up to one chunk; after that start a new chunk that begins with the window
        if (_used + length <= ChunkBytes)
        {
            var larger = Pool.Rent(Math.Max(_used + length, Math.Min(_buffer.Length * 2, ChunkBytes)));
            _buffer.AsSpan(0, _used).CopyTo(larger);
            Pool.Return(_buffer);
            _buffer = larger;
            return;
        }

        if (_sink is null)
        {
            StartChunk();
        }
        else
        {
            DrainChunk(_sink);
        }
    }

    /// <summary>
    ///     Delivers the full chunk to the sink and reuses the same array, which restarts with the window of the last
    ///     bytes of output.
    /// </summary>
    /// <param name="sink">The receiver.</param>
    private void DrainChunk(IDecodeSink sink)
    {
        sink.Consume(_buffer.AsSpan(_start, _used - _start));
        var window = Math.Min(Count, WindowBytes);

        // The spans may overlap; Span.CopyTo copies as if through a temporary buffer
        _buffer.AsSpan(_used - window, window).CopyTo(_buffer);
        _start = window;
        _used = window;
    }

    /// <summary>
    ///     Completes the current chunk and starts a new one that begins with the last bytes of output, so that a
    ///     back-reference never reaches across chunks.
    /// </summary>
    private void StartChunk()
    {
        var window = Math.Min(Count, WindowBytes);
        var next = Pool.Rent(ChunkBytes);
        _buffer.AsSpan(_used - window, window).CopyTo(next);
        _full.Add((_buffer, _start, _used));
        _buffer = next;
        _start = window;
        _used = window;
    }
}
