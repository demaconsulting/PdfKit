using System.Buffers.Binary;

namespace DemaConsulting.PdfKit.Core.Tests.TestSupport;

/// <summary>
///     Builds single-directory TIFF files in either byte order for the tests, independently of PdfKit's reader and
///     writer.
/// </summary>
/// <remarks>
///     The file has the header, the directory with the given tags (SHORT or LONG values, stored in the entry or at an
///     offset as the TIFF specification requires), and the strips. Stateless and thread-safe.
/// </remarks>
internal static class TestTiffBuilder
{
    /// <summary>
    ///     Builds a bilevel CCITT TIFF file.
    /// </summary>
    /// <param name="width">The image width.</param>
    /// <param name="height">The image length.</param>
    /// <param name="compression">The compression tag: 3 or 4.</param>
    /// <param name="strips">The compressed strips, in order.</param>
    /// <param name="littleEndian">Whether the file is little-endian.</param>
    /// <param name="photometric">The photometric interpretation.</param>
    /// <param name="t4Options">The <c>T4Options</c> value, or null for no tag.</param>
    /// <param name="rowsPerStrip">The rows per strip, or null for no tag (one strip).</param>
    /// <param name="extra">Further tags as tag, SHORT value, replacing a tag of the same number.</param>
    /// <param name="removeTags">The numbers of tags to leave out.</param>
    /// <param name="nextDirectory">The offset of the next directory; 0 for none.</param>
    /// <param name="overlapStrips">Whether every strip offset points at the first strip, so the strips overlap.</param>
    /// <returns>The file.</returns>
    public static byte[] Ccitt(
        int width,
        int height,
        int compression,
        byte[][] strips,
        bool littleEndian = true,
        int photometric = 0,
        int? t4Options = null,
        int? rowsPerStrip = null,
        (int Tag, int Value)[]? extra = null,
        int[]? removeTags = null,
        int nextDirectory = 0,
        bool overlapStrips = false)
    {
        var tags = new SortedDictionary<int, (int Type, uint[] Values)>
        {
            [256] = (4, [(uint)width]),
            [257] = (4, [(uint)height]),
            [258] = (3, [1]),
            [259] = (3, [(uint)compression]),
            [262] = (3, [(uint)photometric]),
            [277] = (3, [1]),
        };
        if (t4Options is { } options)
        {
            tags[compression == 3 ? 292 : 293] = (4, [(uint)options]);
        }

        if (rowsPerStrip is { } rows)
        {
            tags[278] = (4, [(uint)rows]);
        }

        foreach (var (tag, value) in extra ?? [])
        {
            tags[tag] = (3, [(uint)value]);
        }

        foreach (var tag in removeTags ?? [])
        {
            tags.Remove(tag);
        }

        // The strip offsets and byte counts depend on the layout, so first compute where everything goes
        var entryCount = tags.Count + 2;
        var directorySize = 2 + (12 * entryCount) + 4;
        var extraOffset = 8 + directorySize;
        var stripCountSize = strips.Length * 4;
        var offsetsAt = extraOffset;
        var countsAt = offsetsAt + stripCountSize;
        var dataAt = countsAt + stripCountSize;
        var offsets = new uint[strips.Length];
        var position = dataAt;
        for (var i = 0; i < strips.Length; i++)
        {
            offsets[i] = (uint)(overlapStrips ? dataAt : position);
            position += strips[i].Length;
        }

        tags[273] = (4, offsets);
        tags[279] = (4, [.. strips.Select(strip => (uint)strip.Length)]);

        var file = new byte[position];
        void U16(int at, int value)
        {
            if (littleEndian)
            {
                BinaryPrimitives.WriteUInt16LittleEndian(file.AsSpan(at), (ushort)value);
            }
            else
            {
                BinaryPrimitives.WriteUInt16BigEndian(file.AsSpan(at), (ushort)value);
            }
        }

        void U32(int at, uint value)
        {
            if (littleEndian)
            {
                BinaryPrimitives.WriteUInt32LittleEndian(file.AsSpan(at), value);
            }
            else
            {
                BinaryPrimitives.WriteUInt32BigEndian(file.AsSpan(at), value);
            }
        }

        file[0] = file[1] = littleEndian ? (byte)'I' : (byte)'M';
        U16(2, 42);
        U32(4, 8);
        U16(8, tags.Count);
        var entry = 10;
        var next = extraOffset;
        foreach (var (tag, (type, values)) in tags)
        {
            U16(entry, tag);
            U16(entry + 2, type);
            U32(entry + 4, (uint)values.Length);
            var size = type == 3 ? 2 : 4;
            var at = values.Length * size <= 4 ? entry + 8 : next;
            if (at == next && values.Length * size > 4)
            {
                U32(entry + 8, (uint)next);
                next += values.Length * size;
            }

            for (var i = 0; i < values.Length; i++)
            {
                if (type == 3)
                {
                    U16(at + (2 * i), (int)values[i]);
                }
                else
                {
                    U32(at + (4 * i), values[i]);
                }
            }

            entry += 12;
        }

        U32(entry, (uint)nextDirectory);
        for (var i = 0; i < strips.Length; i++)
        {
            strips[i].CopyTo(file, (int)offsets[i]);
        }

        return file;
    }
}
