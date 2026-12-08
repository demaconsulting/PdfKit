using DemaConsulting.PdfKit.Filters;

namespace DemaConsulting.PdfKit.Images;

/// <summary>
///     The Adam7 interlace support of <see cref="PngDecoder"/>: the size of the filtered image data and the
///     reassembly of the seven passes into the full image.
/// </summary>
internal static partial class PngDecoder
{
    /// <summary>
    ///     The seven Adam7 passes: the first column and row of each pass and the column and row steps between its
    ///     pixels (PNG specification §8.2).
    /// </summary>
    private static readonly (int X, int Y, int StepX, int StepY)[] Adam7Passes =
    [
        (0, 0, 8, 8),
        (4, 0, 8, 8),
        (0, 4, 4, 8),
        (2, 0, 4, 4),
        (0, 2, 2, 4),
        (1, 0, 2, 2),
        (0, 1, 1, 2),
    ];

    /// <summary>
    ///     Computes the size of the inflated, still filtered image data that a header implies.
    /// </summary>
    /// <remarks>
    ///     Each row of each pass has one filter-type byte before its samples; a pass with no columns or no rows has
    ///     no data at all. The arithmetic is 128-bit, so hostile dimensions cannot overflow it.
    /// </remarks>
    /// <param name="header">The header values.</param>
    /// <returns>The size in bytes.</returns>
    private static Int128 GetFilteredSize(PngHeader header)
    {
        if (!header.Interlaced)
        {
            return (Int128)header.Height * (1 + GetRowBytes(header.Width, header.Channels, header.BitDepth));
        }

        Int128 total = 0;
        foreach (var pass in Adam7Passes)
        {
            var (columns, rows) = GetPassSize(header, pass);
            if (columns > 0 && rows > 0)
            {
                total += (Int128)rows * (1 + GetRowBytes(columns, header.Channels, header.BitDepth));
            }
        }

        return total;
    }

    /// <summary>
    ///     Computes the number of columns and rows of one pass.
    /// </summary>
    /// <param name="header">The header values.</param>
    /// <param name="pass">The pass.</param>
    /// <returns>The pass size; either value may be zero for small images.</returns>
    private static (int Columns, int Rows) GetPassSize(PngHeader header, (int X, int Y, int StepX, int StepY) pass)
    {
        var columns = header.Width > pass.X ? ((header.Width - pass.X - 1) / pass.StepX) + 1 : 0;
        var rows = header.Height > pass.Y ? ((header.Height - pass.Y - 1) / pass.StepY) + 1 : 0;
        return (columns, rows);
    }

    /// <summary>
    ///     Reverses the row filters of the seven passes of an interlaced image and scatters their pixels into the full
    ///     image.
    /// </summary>
    /// <param name="header">The header values.</param>
    /// <param name="filtered">The inflated image data, exactly the expected size.</param>
    /// <returns>The samples of the full image, rows without filter bytes.</returns>
    /// <exception cref="PdfFormatException">Thrown when a row has an unknown filter type.</exception>
    private static byte[] DecodeInterlacedRows(PngHeader header, byte[] filtered)
    {
        var rowBytes = (int)GetRowBytes(header.Width, header.Channels, header.BitDepth);
        var samples = new byte[(long)rowBytes * header.Height];
        var position = 0;
        foreach (var pass in Adam7Passes)
        {
            // Empty passes have no data; the others are unfiltered on their own, as small separate images
            var (columns, rows) = GetPassSize(header, pass);
            if (columns == 0 || rows == 0)
            {
                continue;
            }

            var passRowBytes = (int)GetRowBytes(columns, header.Channels, header.BitDepth);
            var passLength = rows * (1 + passRowBytes);
            var passSamples = Predictor.Decode(
                filtered[position..(position + passLength)], PngPredictor, header.Channels, header.BitDepth, columns);
            position += passLength;

            // Place each pass pixel at its position in the full image
            var placement = new PassPlacement(pass, columns, rows, passRowBytes, rowBytes);
            if (header.Channels * header.BitDepth >= 8)
            {
                ScatterBytes(passSamples, samples, placement, header.Channels * header.BitDepth / 8);
            }
            else
            {
                ScatterBits(passSamples, samples, placement, header.BitDepth);
            }
        }

        return samples;
    }

    /// <summary>
    ///     Copies the pixels of a pass whose pixels are whole bytes into the full image.
    /// </summary>
    /// <param name="passSamples">The unfiltered samples of the pass.</param>
    /// <param name="samples">The samples of the full image.</param>
    /// <param name="placement">Where the pass pixels go.</param>
    /// <param name="bytesPerPixel">The size of one pixel in bytes.</param>
    private static void ScatterBytes(byte[] passSamples, byte[] samples, PassPlacement placement, int bytesPerPixel)
    {
        for (var row = 0; row < placement.Rows; row++)
        {
            var targetRow = (long)(placement.Pass.Y + (row * placement.Pass.StepY)) * placement.RowBytes;
            for (var column = 0; column < placement.Columns; column++)
            {
                var source = (row * placement.PassRowBytes) + (column * bytesPerPixel);
                var x = placement.Pass.X + (column * placement.Pass.StepX);
                Array.Copy(passSamples, source, samples, targetRow + ((long)x * bytesPerPixel), bytesPerPixel);
            }
        }
    }

    /// <summary>
    ///     Copies the pixels of a pass with fewer than 8 bits per pixel into the full image, bit by bit.
    /// </summary>
    /// <remarks>
    ///     Pixels below 8 bits only occur with one sample per pixel (gray or palette at 1, 2, or 4 bits), so each
    ///     pixel is one sample. The full image starts zeroed, so setting the sample bits is enough.
    /// </remarks>
    /// <param name="passSamples">The unfiltered samples of the pass.</param>
    /// <param name="samples">The samples of the full image.</param>
    /// <param name="placement">Where the pass pixels go.</param>
    /// <param name="bitDepth">The sample size in bits: 1, 2, or 4.</param>
    private static void ScatterBits(byte[] passSamples, byte[] samples, PassPlacement placement, int bitDepth)
    {
        for (var row = 0; row < placement.Rows; row++)
        {
            var source = passSamples.AsSpan(row * placement.PassRowBytes, placement.PassRowBytes);
            var targetRow = (long)(placement.Pass.Y + (row * placement.Pass.StepY)) * placement.RowBytes;
            for (var column = 0; column < placement.Columns; column++)
            {
                var value = ReadSample(source, column, bitDepth);
                var bit = (long)(placement.Pass.X + (column * placement.Pass.StepX)) * bitDepth;
                samples[targetRow + (bit / 8)] |= (byte)(value << (8 - bitDepth - (int)(bit % 8)));
            }
        }
    }

    /// <summary>
    ///     Describes where the pixels of one pass go in the full image.
    /// </summary>
    /// <param name="Pass">The pass origin and steps.</param>
    /// <param name="Columns">The number of columns of the pass.</param>
    /// <param name="Rows">The number of rows of the pass.</param>
    /// <param name="PassRowBytes">The size of one pass row in bytes.</param>
    /// <param name="RowBytes">The size of one row of the full image in bytes.</param>
    private readonly record struct PassPlacement(
        (int X, int Y, int StepX, int StepY) Pass,
        int Columns,
        int Rows,
        int PassRowBytes,
        int RowBytes);
}
