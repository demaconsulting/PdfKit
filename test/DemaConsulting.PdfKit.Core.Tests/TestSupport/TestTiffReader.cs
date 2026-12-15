using System.Buffers.Binary;

namespace DemaConsulting.PdfKit.Core.Tests.TestSupport;

/// <summary>
///     A minimal reader of the image file directory of a TIFF file, independent of PdfKit's own TIFF code.
/// </summary>
/// <remarks>
///     Reads the header (either byte order), the first directory, and every entry with its values, so the tests can
///     check the tags and the strip of a file PdfKit wrote and, for the import tests, build and inspect files in both
///     byte orders. Not part of the library; it trusts its input, which the tests build.
/// </remarks>
internal sealed class TestTiffReader
{
    /// <summary>
    ///     The tag values by tag number.
    /// </summary>
    private readonly Dictionary<int, uint[]> _tags = [];

    /// <summary>
    ///     The TIFF data.
    /// </summary>
    private readonly byte[] _data;

    /// <summary>
    ///     Whether the file is little-endian.
    /// </summary>
    private readonly bool _littleEndian;

    /// <summary>
    ///     Initializes a new instance of the <see cref="TestTiffReader"/> class and reads the first directory.
    /// </summary>
    /// <param name="data">The TIFF file.</param>
    public TestTiffReader(byte[] data)
    {
        _data = data;
        _littleEndian = data[0] == (byte)'I';
        Assert.Equal(42, ReadU16(2));
        var directory = (int)ReadU32(4);
        var count = ReadU16(directory);
        for (var i = 0; i < count; i++)
        {
            ReadEntry(directory + 2 + (12 * i));
        }

        NextDirectory = ReadU32(directory + 2 + (12 * count));
    }

    /// <summary>
    ///     Gets the offset of the next directory; 0 for the last.
    /// </summary>
    public uint NextDirectory { get; }

    /// <summary>
    ///     Gets the tag numbers in the order of the directory, which TIFF requires to be ascending.
    /// </summary>
    public IReadOnlyList<int> Tags => [.. _tags.Keys];

    /// <summary>
    ///     Gets the first value of a tag.
    /// </summary>
    /// <param name="tag">The tag number.</param>
    /// <returns>The value.</returns>
    public uint Get(int tag) => _tags[tag][0];

    /// <summary>
    ///     Determines whether a tag is present.
    /// </summary>
    /// <param name="tag">The tag number.</param>
    /// <returns><see langword="true"/> when the directory has the tag.</returns>
    public bool Has(int tag) => _tags.ContainsKey(tag);

    /// <summary>
    ///     Gets the resolution fraction of a tag as a number.
    /// </summary>
    /// <param name="tag">The tag number (282 or 283).</param>
    /// <returns>The numerator divided by the denominator.</returns>
    public double GetResolution(int tag) => (double)_tags[tag][0] / _tags[tag][1];

    /// <summary>
    ///     Gets the concatenated strips of the file.
    /// </summary>
    /// <returns>The strips in order.</returns>
    public byte[] GetStrips()
    {
        var offsets = _tags[273];
        var counts = _tags[279];
        Assert.Equal(offsets.Length, counts.Length);
        return [.. offsets.Zip(counts, (offset, count) => _data.AsSpan((int)offset, (int)count).ToArray()).SelectMany(strip => strip)];
    }

    /// <summary>
    ///     Reads one directory entry.
    /// </summary>
    /// <param name="position">The position of the entry.</param>
    private void ReadEntry(int position)
    {
        var tag = ReadU16(position);
        var type = ReadU16(position + 2);
        var count = (int)ReadU32(position + 4);
        var size = type switch
        {
            3 => 2,
            4 => 4,
            5 => 8,
            _ => 1,
        };

        // Values that fit in four bytes are stored in the entry; others at the offset it holds
        var start = count * size <= 4 ? position + 8 : (int)ReadU32(position + 8);
        var values = new List<uint>();
        for (var i = 0; i < count; i++)
        {
            switch (type)
            {
                case 3:
                    values.Add(ReadU16(start + (2 * i)));
                    break;
                case 5:
                    values.Add(ReadU32(start + (8 * i)));
                    values.Add(ReadU32(start + (8 * i) + 4));
                    break;
                default:
                    values.Add(ReadU32(start + (4 * i)));
                    break;
            }
        }

        _tags[tag] = [.. values];
    }

    /// <summary>
    ///     Reads a 16-bit number in the file's byte order.
    /// </summary>
    /// <param name="position">The position.</param>
    /// <returns>The number.</returns>
    private ushort ReadU16(int position) => _littleEndian
        ? BinaryPrimitives.ReadUInt16LittleEndian(_data.AsSpan(position))
        : BinaryPrimitives.ReadUInt16BigEndian(_data.AsSpan(position));

    /// <summary>
    ///     Reads a 32-bit number in the file's byte order.
    /// </summary>
    /// <param name="position">The position.</param>
    /// <returns>The number.</returns>
    private uint ReadU32(int position) => _littleEndian
        ? BinaryPrimitives.ReadUInt32LittleEndian(_data.AsSpan(position))
        : BinaryPrimitives.ReadUInt32BigEndian(_data.AsSpan(position));
}
