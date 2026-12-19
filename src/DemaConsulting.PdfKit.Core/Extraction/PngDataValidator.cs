using DemaConsulting.PdfKit.Filters;

namespace DemaConsulting.PdfKit;

/// <summary>
///     Checks that the zlib data of a PNG-predicted image is a complete, well-formed stream of rows before it is
///     exported unchanged as the <c>IDAT</c> data of a PNG file.
/// </summary>
/// <remarks>
///     <para>
///         The data is inflated once into a sink that keeps nothing: it counts the bytes, accumulates the Adler-32
///         checksum, and checks the filter-type byte that starts each row (0 to 4). That is validation, not pixel
///         processing: no row filter is reversed and no sample is read. The inflater is the library's own
///         (<see cref="FlateFilter"/>), so the result does not depend on how a platform decoder treats a damaged
///         stream, and the Adler-32 is always compared. The output limit of the filter pipeline applies, so a
///         decompression bomb costs only the time to inflate up to the limit.
///     </para>
///     <para>
///         The verdict is <see cref="PngDataVerdict.Corrupt"/> when the header is invalid, the deflate data is
///         truncated or invalid, the checksum is missing or wrong, or bytes follow the checksum;
///         <see cref="PngDataVerdict.LengthMismatch"/> when the stream is intact but inflates to a different number of
///         bytes than the rows need (or beyond the output limit); and <see cref="PngDataVerdict.Corrupt"/> again when
///         the length is right but a row has a filter-type byte above 4. The class is stateless and thread-safe.
///     </para>
/// </remarks>
internal static class PngDataValidator
{
    /// <summary>
    ///     The largest valid PNG filter type (Paeth).
    /// </summary>
    private const byte MaxFilterType = 4;

    /// <summary>
    ///     The modulus of the Adler-32 sums, the largest prime below 65536.
    /// </summary>
    private const uint AdlerModulus = 65521;

    /// <summary>
    ///     The largest number of bytes that can be added to the sums before the modulus must be taken, so that the
    ///     32-bit accumulators do not overflow (the largest run that zlib allows).
    /// </summary>
    private const int AdlerMaxRun = 5552;

    /// <summary>
    ///     Checks the zlib data of an image.
    /// </summary>
    /// <param name="zlib">The zlib stream, as it would be the <c>IDAT</c> data.</param>
    /// <param name="rows">The number of rows of the image.</param>
    /// <param name="rowBytes">The number of bytes of a row without its filter-type byte.</param>
    /// <param name="cancellationToken">The token that stops the inflation; checked for every chunk of output.</param>
    /// <param name="onChunk">
    ///     A test seam that is called after the cancellation check of each chunk of output, with the number of chunks
    ///     checked so far; <see langword="null"/> in production.
    /// </param>
    /// <returns>The verdict.</returns>
    /// <exception cref="OperationCanceledException">Thrown when <paramref name="cancellationToken"/> is canceled.</exception>
    public static PngDataVerdict Validate(
        ReadOnlySpan<byte> zlib,
        long rows,
        long rowBytes,
        CancellationToken cancellationToken,
        Action<int>? onChunk = null)
    {
        var sink = new ValidatingSink(rowBytes + 1, onChunk, cancellationToken);
        FlateInspection inspection;
        try
        {
            inspection = FlateFilter.Inspect(zlib, FilterPipeline.DefaultMaxOutputBytes, sink);
        }
        catch (PdfFormatException exception) when (exception.Code == PdfErrorCodes.LimitDecodedSize)
        {
            // More data than any image of the library's limits holds, so certainly not the rows of this one
            return PngDataVerdict.LengthMismatch;
        }

        if (!inspection.HasHeader ||
            !inspection.IsComplete ||
            !inspection.HasChecksum ||
            inspection.TrailingBytes != 0 ||
            inspection.Checksum != sink.Checksum)
        {
            return PngDataVerdict.Corrupt;
        }

        // The stream is intact; it must hold exactly the rows of the image, each with a valid filter type
        if (!IsExpectedLength(inspection.Length, rows, rowBytes + 1))
        {
            return PngDataVerdict.LengthMismatch;
        }

        return sink.HasInvalidFilterType ? PngDataVerdict.Corrupt : PngDataVerdict.Valid;
    }

    /// <summary>
    ///     Gets the number of bytes of a row of a PNG image, without the filter-type byte.
    /// </summary>
    /// <param name="width">The number of pixels per row.</param>
    /// <param name="components">The number of samples per pixel.</param>
    /// <param name="bitsPerComponent">The number of bits per sample.</param>
    /// <returns>The number of bytes, rounded up to a whole byte.</returns>
    public static long GetRowBytes(int width, int components, int bitsPerComponent) =>
        ((long)width * components * bitsPerComponent + 7) / 8;

    /// <summary>
    ///     Determines whether the inflated length is the length of the rows.
    /// </summary>
    /// <param name="length">The inflated length.</param>
    /// <param name="rows">The number of rows.</param>
    /// <param name="rowLength">The length of a row with its filter-type byte.</param>
    /// <returns><see langword="true"/> when the length is exactly <c>rows × rowLength</c>.</returns>
    private static bool IsExpectedLength(long length, long rows, long rowLength) =>
        rows >= 0 && rowLength > 0 && rows <= long.MaxValue / rowLength && length == rows * rowLength;

    /// <summary>
    ///     Computes the Adler-32 of the output and finds invalid filter-type bytes while the output passes by.
    /// </summary>
    private sealed class ValidatingSink : IDecodeSink
    {
        /// <summary>
        ///     The length of a row with its filter-type byte.
        /// </summary>
        private readonly long _rowLength;

        /// <summary>
        ///     The token that stops the inflation.
        /// </summary>
        private readonly CancellationToken _cancellationToken;

        /// <summary>
        ///     The test seam that is called after the cancellation check of each chunk; <see langword="null"/> in
        ///     production.
        /// </summary>
        private readonly Action<int>? _onChunk;

        /// <summary>
        ///     The number of chunks that passed the cancellation check.
        /// </summary>
        private int _chunks;

        /// <summary>
        ///     The first Adler-32 sum (a byte sum), starting at 1.
        /// </summary>
        private uint _sumA = 1;

        /// <summary>
        ///     The second Adler-32 sum (a sum of the first).
        /// </summary>
        private uint _sumB;

        /// <summary>
        ///     The position in the current row of the next byte; zero is the filter-type byte.
        /// </summary>
        private long _column;

        /// <summary>
        ///     Initializes a new instance of the <see cref="ValidatingSink"/> class.
        /// </summary>
        /// <param name="rowLength">The length of a row with its filter-type byte; at least 1.</param>
        /// <param name="onChunk">The test seam called after the cancellation check of each chunk, or <see langword="null"/>.</param>
        /// <param name="cancellationToken">The token that stops the inflation.</param>
        public ValidatingSink(long rowLength, Action<int>? onChunk, CancellationToken cancellationToken)
        {
            _rowLength = rowLength;
            _cancellationToken = cancellationToken;
            _onChunk = onChunk;
        }

        /// <summary>
        ///     Gets the Adler-32 checksum of the bytes consumed so far.
        /// </summary>
        public uint Checksum => (_sumB << 16) | _sumA;

        /// <summary>
        ///     Gets a value indicating whether a row started with a byte above the largest filter type.
        /// </summary>
        public bool HasInvalidFilterType { get; private set; }

        /// <inheritdoc />
        /// <exception cref="OperationCanceledException">Thrown when the token is canceled; the decoder delivers one chunk at a time.</exception>
        public void Consume(ReadOnlySpan<byte> bytes)
        {
            _cancellationToken.ThrowIfCancellationRequested();
            _onChunk?.Invoke(++_chunks);
            CheckFilterTypes(bytes);
            Accumulate(bytes);
        }

        /// <summary>
        ///     Checks the first byte of every row in the bytes.
        /// </summary>
        /// <param name="bytes">The next output bytes.</param>
        private void CheckFilterTypes(ReadOnlySpan<byte> bytes)
        {
            var position = 0;
            while (position < bytes.Length)
            {
                // Jump from one filter-type byte to the next instead of visiting every sample
                if (_column == 0)
                {
                    if (bytes[position] > MaxFilterType)
                    {
                        HasInvalidFilterType = true;
                    }

                    _column = 1;
                    position++;
                    continue;
                }

                var step = (int)Math.Min(_rowLength - _column, bytes.Length - position);
                position += step;
                _column += step;
                if (_column == _rowLength)
                {
                    _column = 0;
                }
            }
        }

        /// <summary>
        ///     Adds the bytes to the Adler-32 sums.
        /// </summary>
        /// <param name="bytes">The next output bytes.</param>
        private void Accumulate(ReadOnlySpan<byte> bytes)
        {
            while (!bytes.IsEmpty)
            {
                var run = bytes[..Math.Min(bytes.Length, AdlerMaxRun)];
                foreach (var value in run)
                {
                    _sumA += value;
                    _sumB += _sumA;
                }

                _sumA %= AdlerModulus;
                _sumB %= AdlerModulus;
                bytes = bytes[run.Length..];
            }
        }
    }
}
