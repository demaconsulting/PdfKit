namespace DemaConsulting.PdfKit.Filters;

/// <summary>
///     Reverses the PNG and TIFF predictors that may follow the <c>FlateDecode</c> and <c>LZWDecode</c>
///     filters (ISO 32000-2 §7.4.4.4).
/// </summary>
/// <remarks>
///     <para>
///         A predictor stores each sample as its difference from a neighboring sample, which compresses image
///         and cross-reference data much better. The data is organized in rows of <c>Columns</c> samples, each
///         sample having <c>Colors</c> components of <c>BitsPerComponent</c> bits; a row occupies
///         <c>ceil(Colors × BitsPerComponent × Columns / 8)</c> bytes.
///     </para>
///     <para>
///         <c>/Predictor 2</c> is the TIFF horizontal predictor: each component is stored as its difference,
///         modulo 2^bits, from the same component of the sample to its left. It is reversed for every
///         component size the standard allows (1, 2, 4, 8, and 16 bits).
///     </para>
///     <para>
///         <c>/Predictor 10</c> to <c>15</c> select the PNG predictors. Whatever the value, each row is
///         preceded by a tag byte naming the PNG filter used for that row (0 None, 1 Sub, 2 Up, 3 Average,
///         4 Paeth): the standard says the value only announces that PNG prediction is in use. PNG filters
///         operate on bytes, with a left neighbor one whole sample (at least one byte) back.
///     </para>
///     <para>
///         A final row cut short by truncated data is reversed as far as it goes, so truncated data keeps all
///         the bytes it has; invalid parameters or an unknown PNG tag are reported as malformed. Ported and
///         extended from CanvasNet (same owner, MIT), which reversed the TIFF predictor only for 8-bit
///         components. The class is stateless and thread-safe.
///     </para>
/// </remarks>
internal static class Predictor
{
    /// <summary>
    ///     The predictor value meaning no prediction.
    /// </summary>
    public const int None = 1;

    /// <summary>
    ///     The predictor value of the TIFF horizontal predictor.
    /// </summary>
    public const int Tiff = 2;

    /// <summary>
    ///     The lowest predictor value that selects PNG prediction.
    /// </summary>
    public const int FirstPng = 10;

    /// <summary>
    ///     The highest predictor value that selects PNG prediction.
    /// </summary>
    public const int LastPng = 15;

    /// <summary>
    ///     The largest row size accepted, in bytes; far beyond any real image, and small enough that the row
    ///     arithmetic (including the PNG tag byte) cannot overflow.
    /// </summary>
    private const long MaxRowBytes = int.MaxValue / 2;

    /// <summary>
    ///     Reverses a predictor.
    /// </summary>
    /// <param name="data">The predicted data, as produced by the preceding filter.</param>
    /// <param name="predictor">The <c>/Predictor</c> value: 1, 2, or 10 to 15.</param>
    /// <param name="colors">The <c>/Colors</c> value: the number of components per sample, at least 1.</param>
    /// <param name="bitsPerComponent">The <c>/BitsPerComponent</c> value: 1, 2, 4, 8, or 16.</param>
    /// <param name="columns">The <c>/Columns</c> value: the number of samples per row, at least 1.</param>
    /// <returns>
    ///     The original data: <paramref name="data"/> itself for predictor 1, otherwise a new array. A final
    ///     partial row yields as many bytes as it has (minus its tag byte for PNG).
    /// </returns>
    /// <exception cref="ArgumentNullException">Thrown when <paramref name="data"/> is null.</exception>
    /// <exception cref="PdfFormatException">
    ///     Thrown when a parameter is outside its valid values, the row size exceeds the supported maximum, or a
    ///     PNG row has an unknown tag byte.
    /// </exception>
    public static byte[] Decode(byte[] data, int predictor, int colors, int bitsPerComponent, int columns)
    {
        ArgumentNullException.ThrowIfNull(data);

        // Validate every parameter, since each comes straight from the file
        if (predictor is not (None or Tiff) and not (>= FirstPng and <= LastPng))
        {
            throw new PdfFormatException($"The predictor value {predictor} is not defined.") { Code = PdfErrorCodes.FormatStreamInvalid };
        }

        if (colors < 1)
        {
            throw new PdfFormatException($"The predictor /Colors value {colors} is not positive.") { Code = PdfErrorCodes.FormatStreamInvalid };
        }

        if (bitsPerComponent is not (1 or 2 or 4 or 8 or 16))
        {
            throw new PdfFormatException(
                $"The predictor /BitsPerComponent value {bitsPerComponent} is not 1, 2, 4, 8, or 16.")
            {
                Code = PdfErrorCodes.FormatStreamInvalid,
            };
        }

        if (columns < 1)
        {
            throw new PdfFormatException($"The predictor /Columns value {columns} is not positive.") { Code = PdfErrorCodes.FormatStreamInvalid };
        }

        // Compute the row size in 128-bit arithmetic so hostile values cannot overflow it
        var rowBits = (Int128)colors * bitsPerComponent * columns;
        if ((rowBits + 7) / 8 > MaxRowBytes)
        {
            throw new PdfFormatException(
                $"The predictor row size of {(rowBits + 7) / 8} bytes exceeds the supported maximum of {MaxRowBytes} bytes.")
            {
                Code = PdfErrorCodes.FormatPredictorRowSize,
            };
        }

        var rowBytes = (long)((rowBits + 7) / 8);

        return predictor switch
        {
            None => data,
            Tiff => DecodeTiff(data, colors, bitsPerComponent, colors * (long)columns, (int)rowBytes),
            _ => DecodePng(data, (int)(((long)colors * bitsPerComponent + 7) / 8), (int)rowBytes),
        };
    }

    /// <summary>
    ///     Reverses the TIFF horizontal predictor.
    /// </summary>
    /// <param name="data">The predicted data.</param>
    /// <param name="colors">The number of components per sample.</param>
    /// <param name="bitsPerComponent">The component size in bits.</param>
    /// <param name="componentsPerRow">The number of components in a row (<c>Colors × Columns</c>).</param>
    /// <param name="rowBytes">The row size in bytes.</param>
    /// <returns>The original data, the same length as <paramref name="data"/>.</returns>
    private static byte[] DecodeTiff(byte[] data, int colors, int bitsPerComponent, long componentsPerRow, int rowBytes)
    {
        // Work on a copy, row by row; buffers are never sized from the parameters alone, so hostile
        // parameters cannot force a large allocation
        var result = (byte[])data.Clone();
        var mask = (1 << bitsPerComponent) - 1;
        for (var rowStart = 0; rowStart < result.Length; rowStart += rowBytes)
        {
            // A final partial row restores the components it holds completely; the padding bits at the end of
            // a row are not components and are left alone
            var rowData = result.AsSpan(rowStart, Math.Min(rowBytes, result.Length - rowStart));
            var components = Math.Min(componentsPerRow, rowData.Length * 8L / bitsPerComponent);

            // Each component is the sum, modulo its size, of its stored difference and the same component one
            // sample to the left; components are processed left to right so that neighbor is already restored
            for (var component = colors; component < components; component++)
            {
                var left = ReadComponent(rowData, component - colors, bitsPerComponent);
                var difference = ReadComponent(rowData, component, bitsPerComponent);
                WriteComponent(rowData, component, bitsPerComponent, (left + difference) & mask);
            }
        }

        return result;
    }

    /// <summary>
    ///     Reads one component from a row of packed components, most significant bit first.
    /// </summary>
    /// <param name="row">The row.</param>
    /// <param name="index">The component index within the row.</param>
    /// <param name="bits">The component size: 1, 2, 4, 8, or 16 bits.</param>
    /// <returns>The component value.</returns>
    private static int ReadComponent(ReadOnlySpan<byte> row, int index, int bits)
    {
        // Sixteen-bit components are big-endian byte pairs; smaller ones are packed within bytes
        if (bits == 16)
        {
            return (row[index * 2] << 8) | row[(index * 2) + 1];
        }

        var bitOffset = index * bits;
        var shift = 8 - bits - (bitOffset % 8);
        return (row[bitOffset / 8] >> shift) & ((1 << bits) - 1);
    }

    /// <summary>
    ///     Writes one component into a row of packed components, most significant bit first.
    /// </summary>
    /// <param name="row">The row.</param>
    /// <param name="index">The component index within the row.</param>
    /// <param name="bits">The component size: 1, 2, 4, 8, or 16 bits.</param>
    /// <param name="value">The component value, already reduced modulo 2^bits.</param>
    private static void WriteComponent(Span<byte> row, int index, int bits, int value)
    {
        if (bits == 16)
        {
            row[index * 2] = (byte)(value >> 8);
            row[(index * 2) + 1] = (byte)value;
            return;
        }

        // Replace only this component's bits within its byte
        var bitOffset = index * bits;
        var shift = 8 - bits - (bitOffset % 8);
        var mask = ((1 << bits) - 1) << shift;
        row[bitOffset / 8] = (byte)((row[bitOffset / 8] & ~mask) | (value << shift));
    }

    /// <summary>
    ///     Reverses the PNG predictors, using each row's tag byte.
    /// </summary>
    /// <param name="data">The predicted data: rows of one tag byte followed by <paramref name="rowBytes"/> bytes.</param>
    /// <param name="bytesPerSample">The distance, in bytes, to the left neighbor (at least 1).</param>
    /// <param name="rowBytes">The row size in bytes, excluding the tag byte.</param>
    /// <returns>The original data without tag bytes.</returns>
    /// <exception cref="PdfFormatException">Thrown when a row has a tag byte other than 0 to 4.</exception>
    private static byte[] DecodePng(byte[] data, int bytesPerSample, int rowBytes)
    {
        // Each full row is a tag byte plus the row; a final partial row keeps the bytes it has after its tag
        var stride = rowBytes + 1L;
        var fullRows = data.Length / stride;
        var partialBytes = Math.Max(0, (int)(data.Length % stride) - 1);
        var result = new byte[(fullRows * rowBytes) + partialBytes];

        // The row buffers never exceed the data, so hostile parameters cannot force a large allocation; the
        // row above the first row is all zeros
        var bufferLength = Math.Min(rowBytes, result.Length);
        var previous = new byte[bufferLength];
        var current = new byte[bufferLength];
        var target = 0;
        for (var source = 0L; source + 1 < data.Length; source += stride)
        {
            // Restore the bytes the row has; each byte depends only on bytes to its left and above
            var available = (int)Math.Min(rowBytes, data.Length - source - 1);
            var row = current.AsSpan(0, available);
            data.AsSpan((int)source + 1, available).CopyTo(row);
            DecodePngRow(data[source], row, previous, bytesPerSample, source);

            row.CopyTo(result.AsSpan(target));
            target += available;
            (previous, current) = (current, previous);
        }

        return result;
    }

    /// <summary>
    ///     Reverses one PNG-filtered row in place.
    /// </summary>
    /// <param name="tag">The row's tag byte, naming the PNG filter.</param>
    /// <param name="row">The filtered row on entry; the original row on return.</param>
    /// <param name="previous">The original row above, or zeros for the first row.</param>
    /// <param name="bytesPerSample">The distance, in bytes, to the left neighbor.</param>
    /// <param name="offset">The position of the tag byte, reported when it is invalid.</param>
    /// <exception cref="PdfFormatException">Thrown when <paramref name="tag"/> is not 0 to 4.</exception>
    private static void DecodePngRow(byte tag, Span<byte> row, ReadOnlySpan<byte> previous, int bytesPerSample, long offset)
    {
        // Process bytes left to right so the left neighbor is already restored
        for (var i = 0; i < row.Length; i++)
        {
            var left = i >= bytesPerSample ? row[i - bytesPerSample] : 0;
            var up = previous[i];
            var upperLeft = i >= bytesPerSample ? previous[i - bytesPerSample] : 0;
            var prediction = tag switch
            {
                0 => 0,
                1 => left,
                2 => up,
                3 => (left + up) / 2,
                4 => Paeth(left, up, upperLeft),
                _ => throw new PdfFormatException($"The PNG predictor row tag {tag} is not 0 to 4.", offset) { Code = PdfErrorCodes.FormatStreamInvalid },
            };

            row[i] = (byte)(row[i] + prediction);
        }
    }

    /// <summary>
    ///     Computes the PNG Paeth prediction: whichever neighbor is closest to <c>left + up - upperLeft</c>.
    /// </summary>
    /// <param name="left">The byte to the left (0 if none).</param>
    /// <param name="up">The byte above (0 if none).</param>
    /// <param name="upperLeft">The byte above and to the left (0 if none).</param>
    /// <returns>The predicted byte value.</returns>
    private static int Paeth(int left, int up, int upperLeft)
    {
        // Ties are broken in the order left, up, upper-left, as the PNG specification requires
        var estimate = left + up - upperLeft;
        var distanceLeft = Math.Abs(estimate - left);
        var distanceUp = Math.Abs(estimate - up);
        var distanceUpperLeft = Math.Abs(estimate - upperLeft);
        if (distanceLeft <= distanceUp && distanceLeft <= distanceUpperLeft)
        {
            return left;
        }

        return distanceUp <= distanceUpperLeft ? up : upperLeft;
    }
}
