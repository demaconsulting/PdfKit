namespace DemaConsulting.PdfKit.Fonts;

/// <summary>
///     The validated glyph locations and composite structure of a TrueType face's <c>glyf</c> and <c>loca</c> tables.
/// </summary>
/// <remarks>
///     <para>
///         The subsetter copies glyph data by range and must know which glyphs each composite glyph is built from.
///         This class finds both without interpreting outlines: it reads the <c>loca</c> offsets, and of each glyph
///         only the header and, for a composite glyph, the component records. A simple glyph's end points,
///         instructions, flags, and coordinate bytes are bounds-checked but not interpreted.
///     </para>
///     <para>
///         Everything is validated when the table is read, so later subsetting cannot fail on font data: the offsets
///         must not decrease and must stay inside <c>glyf</c>; every non-empty glyph must hold its 10-byte header;
///         every simple glyph's end points, instructions, flags, and coordinates must fit in the glyph;
///         every component record must fit in its glyph and name a glyph ID below the glyph count; and the composite
///         graph must be free of cycles and at most <see cref="MaxCompositeDepth"/> levels deep. The walk uses an
///         explicit stack, so hostile nesting cannot exhaust the call stack. Violations are reported as
///         <see cref="PdfFormatException"/>. The class is immutable and thread-safe.
///     </para>
/// </remarks>
internal sealed class GlyfTable
{
    /// <summary>
    ///     The maximum nesting depth of composite glyphs: a composite of simple glyphs has depth 1.
    /// </summary>
    public const int MaxCompositeDepth = 16;

    /// <summary>
    ///     The size in bytes of a glyph header (number of contours and bounding box).
    /// </summary>
    private const int GlyphHeaderSize = 10;

    /// <summary>
    ///     Simple glyph flag: the next byte counts further repetitions of this flag.
    /// </summary>
    private const int RepeatFlag = 0x08;

    /// <summary>
    ///     Simple glyph flag: the x coordinate is one byte.
    /// </summary>
    private const int XShortVector = 0x02;

    /// <summary>
    ///     Simple glyph flag: the y coordinate is one byte.
    /// </summary>
    private const int YShortVector = 0x04;

    /// <summary>
    ///     Simple glyph flag: the x coordinate repeats (or, when short, is positive).
    /// </summary>
    private const int XSameOrPositive = 0x10;

    /// <summary>
    ///     Simple glyph flag: the y coordinate repeats (or, when short, is positive).
    /// </summary>
    private const int YSameOrPositive = 0x20;

    /// <summary>
    ///     Component flag: the arguments are 16-bit words instead of bytes.
    /// </summary>
    private const int Arg1And2AreWords = 0x0001;

    /// <summary>
    ///     Component flag: a single F2Dot14 scale follows the arguments.
    /// </summary>
    private const int WeHaveAScale = 0x0008;

    /// <summary>
    ///     Component flag: another component record follows.
    /// </summary>
    private const int MoreComponents = 0x0020;

    /// <summary>
    ///     Component flag: separate x and y F2Dot14 scales follow the arguments.
    /// </summary>
    private const int WeHaveAnXAndYScale = 0x0040;

    /// <summary>
    ///     Component flag: a 2 by 2 F2Dot14 transformation follows the arguments.
    /// </summary>
    private const int WeHaveATwoByTwo = 0x0080;

    /// <summary>
    ///     Cycle-check depth marking a glyph the walk has not reached yet.
    /// </summary>
    private const int UnvisitedDepth = -1;

    /// <summary>
    ///     Cycle-check depth marking a glyph on the current walk; reaching it again closes a cycle.
    /// </summary>
    private const int OnStackDepth = -2;

    /// <summary>
    ///     The <c>loca</c> offsets relative to the start of <c>glyf</c>; glyph <c>i</c> spans
    ///     <c>[offsets[i], offsets[i + 1])</c>.
    /// </summary>
    private readonly long[] _offsets;

    /// <summary>
    ///     The component glyph IDs of each composite glyph in record order; empty for simple and empty glyphs.
    /// </summary>
    private readonly int[][] _components;

    /// <summary>
    ///     The <c>yMax</c> of each glyph's header, or <see langword="null"/> for an empty glyph.
    /// </summary>
    private readonly short?[] _yMax;

    /// <summary>
    ///     Initializes a new table from validated values.
    /// </summary>
    /// <param name="glyf">The position of the <c>glyf</c> table in the font data.</param>
    /// <param name="offsets">The validated glyph offsets.</param>
    /// <param name="components">The components of each glyph.</param>
    /// <param name="yMax">The top of each glyph.</param>
    private GlyfTable(SfntTable glyf, long[] offsets, int[][] components, short?[] yMax)
    {
        Glyf = glyf;
        _offsets = offsets;
        _components = components;
        _yMax = yMax;
    }

    /// <summary>
    ///     Gets the position of the <c>glyf</c> table in the font data.
    /// </summary>
    public SfntTable Glyf { get; }

    /// <summary>
    ///     Gets the number of glyphs, equal to the glyph count of the face.
    /// </summary>
    public int GlyphCount => _components.Length;

    /// <summary>
    ///     Reads and validates the <c>glyf</c> and <c>loca</c> tables of a face.
    /// </summary>
    /// <param name="face">A face with TrueType outlines. Must not be null.</param>
    /// <returns>The validated table.</returns>
    /// <exception cref="ArgumentNullException">Thrown when <paramref name="face"/> is null.</exception>
    /// <exception cref="ArgumentException">Thrown when the face has CFF outlines.</exception>
    /// <exception cref="PdfFormatException">
    ///     Thrown when <c>loca</c> is too short, an offset decreases or points past <c>glyf</c>, a glyph is shorter
    ///     than its header, a component record is truncated or names a glyph ID at or above the glyph count, or the
    ///     composite glyphs form a cycle or nest deeper than <see cref="MaxCompositeDepth"/>.
    /// </exception>
    public static GlyfTable Read(SfntFace face)
    {
        ArgumentNullException.ThrowIfNull(face);
        if (face.IsCff || !face.TryGetTable("glyf", out var glyf) || !face.TryGetTable("loca", out var loca))
        {
            throw new ArgumentException("The face has no TrueType outlines.", nameof(face));
        }

        // Read and validate the glyph locations, then each glyph's header and components
        var offsets = ReadOffsets(face, glyf, loca);
        var components = new int[face.GlyphCount][];
        var yMax = new short?[face.GlyphCount];
        for (var glyph = 0; glyph < face.GlyphCount; glyph++)
        {
            components[glyph] = ReadGlyph(face, glyf, offsets, glyph, out yMax[glyph]);
        }

        // Reject cycles and excessive nesting once, so the subsetter's closure is always finite and shallow
        ValidateCompositeGraph(components, glyf.Offset);
        return new GlyfTable(glyf, offsets, components, yMax);
    }

    /// <summary>
    ///     Gets the byte range of a glyph's data within the <c>glyf</c> table.
    /// </summary>
    /// <param name="glyphId">The glyph ID, below <see cref="GlyphCount"/>.</param>
    /// <returns>The offset relative to the start of <c>glyf</c> and the length; the length is 0 for an empty glyph.</returns>
    /// <exception cref="ArgumentOutOfRangeException">Thrown when <paramref name="glyphId"/> is out of range.</exception>
    public (int Offset, int Length) GetGlyphRange(int glyphId)
    {
        CheckGlyphId(glyphId);
        return ((int)_offsets[glyphId], (int)(_offsets[glyphId + 1] - _offsets[glyphId]));
    }

    /// <summary>
    ///     Gets the glyphs a composite glyph is built from.
    /// </summary>
    /// <param name="glyphId">The glyph ID, below <see cref="GlyphCount"/>.</param>
    /// <returns>The direct component glyph IDs in record order; empty for a simple or empty glyph.</returns>
    /// <exception cref="ArgumentOutOfRangeException">Thrown when <paramref name="glyphId"/> is out of range.</exception>
    public IReadOnlyList<int> GetComponents(int glyphId)
    {
        CheckGlyphId(glyphId);
        return _components[glyphId];
    }

    /// <summary>
    ///     Gets the top of a glyph's bounding box as stated in its header.
    /// </summary>
    /// <remarks>
    ///     Used to estimate the cap height and x-height of fonts whose <c>OS/2</c> table does not state them.
    /// </remarks>
    /// <param name="glyphId">The glyph ID, below <see cref="GlyphCount"/>.</param>
    /// <param name="yMax">The <c>yMax</c> of the glyph in font units, or 0 for an empty glyph.</param>
    /// <returns><see langword="true"/> when the glyph has outline data; <see langword="false"/> for an empty glyph.</returns>
    /// <exception cref="ArgumentOutOfRangeException">Thrown when <paramref name="glyphId"/> is out of range.</exception>
    public bool TryGetYMax(int glyphId, out int yMax)
    {
        CheckGlyphId(glyphId);
        yMax = _yMax[glyphId] ?? 0;
        return _yMax[glyphId].HasValue;
    }

    /// <summary>
    ///     Rejects a glyph ID outside the table.
    /// </summary>
    /// <param name="glyphId">The glyph ID to check.</param>
    /// <exception cref="ArgumentOutOfRangeException">Thrown when the glyph ID is negative or not below the count.</exception>
    private void CheckGlyphId(int glyphId)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(glyphId);
        ArgumentOutOfRangeException.ThrowIfGreaterThanOrEqual(glyphId, GlyphCount);
    }

    /// <summary>
    ///     Reads and validates the <c>loca</c> offsets.
    /// </summary>
    /// <param name="face">The face.</param>
    /// <param name="glyf">The position of the <c>glyf</c> table.</param>
    /// <param name="loca">The position of the <c>loca</c> table.</param>
    /// <returns>The glyph count plus one offsets, relative to the start of <c>glyf</c>.</returns>
    /// <exception cref="PdfFormatException">
    ///     Thrown when <c>loca</c> is too short, or an offset decreases or points past <c>glyf</c>.
    /// </exception>
    private static long[] ReadOffsets(SfntFace face, SfntTable glyf, SfntTable loca)
    {
        // Short offsets are stored halved; long offsets are stored as is
        var isLong = face.IndexToLocFormat == 1;
        var entrySize = isLong ? 4 : 2;
        var count = face.GlyphCount + 1;
        if ((long)count * entrySize > loca.Length)
        {
            throw SfntReader.Malformed("the 'loca' table is shorter than the glyph count requires", loca.Offset);
        }

        var offsets = new long[count];
        for (var index = 0; index < count; index++)
        {
            var position = loca.Offset + index * entrySize;
            offsets[index] = isLong ? SfntReader.ReadUInt32(face.Data, position) : 2L * SfntReader.ReadUInt16(face.Data, position);
            if ((index > 0 && offsets[index] < offsets[index - 1]) || offsets[index] > glyf.Length)
            {
                throw SfntReader.Malformed("a 'loca' offset decreases or points past the 'glyf' table", position);
            }
        }

        return offsets;
    }

    /// <summary>
    ///     Reads the header and component records of one glyph.
    /// </summary>
    /// <param name="face">The face.</param>
    /// <param name="glyf">The position of the <c>glyf</c> table.</param>
    /// <param name="offsets">The validated glyph offsets.</param>
    /// <param name="glyph">The glyph ID.</param>
    /// <param name="yMax">The glyph's <c>yMax</c>, or <see langword="null"/> for an empty glyph.</param>
    /// <returns>The component glyph IDs; empty for a simple or empty glyph.</returns>
    /// <exception cref="PdfFormatException">
    ///     Thrown when the glyph is shorter than its header, or a component record is truncated or names a glyph
    ///     ID at or above the glyph count.
    /// </exception>
    private static int[] ReadGlyph(SfntFace face, SfntTable glyf, long[] offsets, int glyph, out short? yMax)
    {
        // An empty glyph (for example the space) has no data at all
        yMax = null;
        var length = offsets[glyph + 1] - offsets[glyph];
        if (length == 0)
        {
            return [];
        }

        var start = glyf.Offset + (int)offsets[glyph];
        if (length < GlyphHeaderSize)
        {
            throw SfntReader.Malformed("a glyph is shorter than its header", start);
        }

        // A non-negative contour count marks a simple glyph, whose payload is bounds-checked but never interpreted
        var data = face.Data.AsSpan(start, (int)length);
        yMax = SfntReader.ReadInt16(data, 8);
        var contours = SfntReader.ReadInt16(data, 0);
        if (contours >= 0)
        {
            ValidateSimpleGlyph(data, start, contours);
            return [];
        }

        return ReadComponents(data, start, face.GlyphCount);
    }

    /// <summary>
    ///     Checks that the payload of a simple glyph (end points, instructions, flags, and coordinates) fits in the glyph.
    /// </summary>
    /// <param name="data">The glyph data, at least its header long.</param>
    /// <param name="start">The absolute position of the glyph, for error offsets.</param>
    /// <param name="contours">The number of contours, not negative.</param>
    /// <exception cref="PdfFormatException">
    ///     Thrown when the end points decrease, or the end points, instructions, flags, or coordinates leave the glyph.
    /// </exception>
    private static void ValidateSimpleGlyph(ReadOnlySpan<byte> data, int start, int contours)
    {
        // A glyph without contours has nothing after its header that must be read
        if (contours == 0)
        {
            return;
        }

        // The end point of each contour, which must not decrease; the last gives the point count
        var position = GlyphHeaderSize;
        if (position + (2L * contours) + 2 > data.Length)
        {
            throw SfntReader.Malformed("a simple glyph's end points are truncated", start + (long)position);
        }

        var previous = -1;
        for (var contour = 0; contour < contours; contour++, position += 2)
        {
            var endPoint = SfntReader.ReadUInt16(data, position);
            if (endPoint < previous)
            {
                throw SfntReader.Malformed("a simple glyph's contour end points decrease", start + (long)position);
            }

            previous = endPoint;
        }

        // Skip the instructions
        var pointCount = previous + 1;
        var instructionLength = SfntReader.ReadUInt16(data, position);
        position += 2;
        if (position + (long)instructionLength > data.Length)
        {
            throw SfntReader.Malformed("a simple glyph's instructions are truncated", start + (long)position);
        }

        position += instructionLength;

        // Walk the flags to learn how many coordinate bytes follow them, then check that those bytes fit
        var coordinateBytes = SumCoordinateBytes(data, start, pointCount, ref position);
        if (position + coordinateBytes > data.Length)
        {
            throw SfntReader.Malformed("a simple glyph's coordinates are truncated", start + (long)position);
        }
    }

    /// <summary>
    ///     Walks the flags of a simple glyph (a repeat flag is followed by a repeat count), summing the coordinate bytes
    ///     they announce.
    /// </summary>
    /// <param name="data">The glyph data, at least its header long.</param>
    /// <param name="start">The absolute position of the glyph, for error offsets.</param>
    /// <param name="pointCount">The number of points the contour end points announce.</param>
    /// <param name="position">The position of the first flag on entry; the position after the last flag on return.</param>
    /// <returns>The total length in bytes of the x and y coordinates of all points.</returns>
    /// <exception cref="PdfFormatException">
    ///     Thrown when the flags leave the glyph or describe more points than the contours end at.
    /// </exception>
    private static long SumCoordinateBytes(ReadOnlySpan<byte> data, int start, int pointCount, ref int position)
    {
        long coordinateBytes = 0;
        for (var point = 0; point < pointCount;)
        {
            if (position >= data.Length)
            {
                throw SfntReader.Malformed("a simple glyph's flags are truncated", start + (long)position);
            }

            // A repeat flag is followed by the number of further points that share it
            var flag = data[position++];
            var repeat = 1;
            if ((flag & RepeatFlag) != 0)
            {
                if (position >= data.Length)
                {
                    throw SfntReader.Malformed("a simple glyph's flags are truncated", start + (long)position);
                }

                repeat += data[position++];
            }

            if (point + repeat > pointCount)
            {
                throw SfntReader.Malformed("a simple glyph's flags describe more points than its contours end at", start + (long)position);
            }

            coordinateBytes += (long)repeat * (CoordinateLength(flag, XShortVector, XSameOrPositive) + CoordinateLength(flag, YShortVector, YSameOrPositive));
            point += repeat;
        }

        return coordinateBytes;
    }

    /// <summary>
    ///     Gets the number of bytes a point's x or y coordinate takes.
    /// </summary>
    /// <param name="flag">The point's flag.</param>
    /// <param name="shortVector">The flag bit that makes the coordinate one byte.</param>
    /// <param name="sameOrPositive">The flag bit that, without the short form, repeats the previous coordinate.</param>
    /// <returns>1 for a short coordinate, 0 for a repeated one, otherwise 2.</returns>
    private static int CoordinateLength(int flag, int shortVector, int sameOrPositive)
    {
        if ((flag & shortVector) != 0)
        {
            return 1;
        }

        return (flag & sameOrPositive) != 0 ? 0 : 2;
    }

    /// <summary>
    ///     Reads the component records of a composite glyph.
    /// </summary>
    /// <param name="data">The glyph data, at least its header long.</param>
    /// <param name="start">The absolute position of the glyph, for error offsets.</param>
    /// <param name="glyphCount">The glyph count of the face.</param>
    /// <returns>The component glyph IDs in record order.</returns>
    /// <exception cref="PdfFormatException">
    ///     Thrown when a record does not fit in the glyph or names a glyph ID at or above the glyph count.
    /// </exception>
    private static int[] ReadComponents(ReadOnlySpan<byte> data, int start, int glyphCount)
    {
        var components = new List<int>();
        var position = GlyphHeaderSize;
        int flags;
        do
        {
            // Each record is flags, glyph index, two arguments, and an optional transformation
            if (position + 4 > data.Length)
            {
                throw SfntReader.Malformed("a composite glyph record is truncated", start + (long)position);
            }

            flags = SfntReader.ReadUInt16(data, position);
            var component = SfntReader.ReadUInt16(data, position + 2);
            if (component >= glyphCount)
            {
                throw SfntReader.Malformed("a composite glyph refers to a glyph the font does not have", start + (long)position + 2);
            }

            var recordLength = 4 + ((flags & Arg1And2AreWords) != 0 ? 4 : 2) + TransformationLength(flags);
            if (position + recordLength > data.Length)
            {
                throw SfntReader.Malformed("a composite glyph record is truncated", start + (long)position);
            }

            components.Add(component);
            position += recordLength;
        }
        while ((flags & MoreComponents) != 0);

        return [.. components];
    }

    /// <summary>
    ///     Gets the length of the optional transformation of a component record.
    /// </summary>
    /// <param name="flags">The component flags.</param>
    /// <returns>0, 2, 4, or 8 bytes of F2Dot14 values.</returns>
    private static int TransformationLength(int flags)
    {
        if ((flags & WeHaveATwoByTwo) != 0)
        {
            return 8;
        }

        if ((flags & WeHaveAnXAndYScale) != 0)
        {
            return 4;
        }

        return (flags & WeHaveAScale) != 0 ? 2 : 0;
    }

    /// <summary>
    ///     Validates that the composite glyphs form no cycle and nest at most <see cref="MaxCompositeDepth"/> deep.
    /// </summary>
    /// <remarks>
    ///     An iterative depth-first walk colors each glyph while it is on the stack; reaching a glyph that is on the
    ///     stack is a cycle. The depth of a finished glyph is one more than its deepest component, so each glyph is
    ///     walked once and the whole check is linear in the number of component references.
    /// </remarks>
    /// <param name="components">The component glyph IDs of each glyph.</param>
    /// <param name="glyfOffset">The position of the <c>glyf</c> table, for error offsets.</param>
    /// <exception cref="PdfFormatException">Thrown on a cycle or excessive nesting.</exception>
    private static void ValidateCompositeGraph(int[][] components, int glyfOffset)
    {
        // Every glyph starts unvisited; each unvisited glyph roots one walk
        var depth = new int[components.Length];
        Array.Fill(depth, UnvisitedDepth);
        var stack = new Stack<(int Glyph, int Next)>();
        for (var root = 0; root < components.Length; root++)
        {
            if (depth[root] != UnvisitedDepth)
            {
                continue;
            }

            depth[root] = OnStackDepth;
            stack.Push((root, 0));
            WalkComposites(components, depth, stack, glyfOffset);
        }
    }

    /// <summary>
    ///     Runs the iterative depth-first walk from the glyph already pushed on the stack until the stack is empty.
    /// </summary>
    /// <param name="components">The component glyph IDs of each glyph.</param>
    /// <param name="depth">The depth of each glyph, or <see cref="UnvisitedDepth"/> or <see cref="OnStackDepth"/>.</param>
    /// <param name="stack">The walk stack, holding the root glyph marked <see cref="OnStackDepth"/>.</param>
    /// <param name="glyfOffset">The position of the <c>glyf</c> table, for error offsets.</param>
    /// <exception cref="PdfFormatException">Thrown on a cycle or excessive nesting.</exception>
    private static void WalkComposites(int[][] components, int[] depth, Stack<(int Glyph, int Next)> stack, int glyfOffset)
    {
        while (stack.Count > 0)
        {
            var (glyph, next) = stack.Pop();
            if (next < components[glyph].Length)
            {
                // Descend into the next component, or detect that it closes a cycle
                stack.Push((glyph, next + 1));
                var component = components[glyph][next];
                if (depth[component] == OnStackDepth)
                {
                    throw SfntReader.Malformed("composite glyphs refer to each other in a cycle", glyfOffset);
                }

                if (depth[component] == UnvisitedDepth)
                {
                    depth[component] = OnStackDepth;
                    stack.Push((component, 0));
                }

                continue;
            }

            // All components are finished: the depth is one more than the deepest of them
            depth[glyph] = FinishedDepth(components[glyph], depth, glyfOffset);
        }
    }

    /// <summary>
    ///     Gets the nesting depth of a glyph whose components are all finished.
    /// </summary>
    /// <param name="glyphComponents">The component glyph IDs of the glyph.</param>
    /// <param name="depth">The depth of each glyph; the components are finished.</param>
    /// <param name="glyfOffset">The position of the <c>glyf</c> table, for error offsets.</param>
    /// <returns>0 for a glyph without components, otherwise one more than its deepest component.</returns>
    /// <exception cref="PdfFormatException">Thrown when the depth exceeds <see cref="MaxCompositeDepth"/>.</exception>
    private static int FinishedDepth(int[] glyphComponents, int[] depth, int glyfOffset)
    {
        var glyphDepth = glyphComponents.Length == 0 ? 0 : 1 + glyphComponents.Max(component => depth[component]);
        if (glyphDepth > MaxCompositeDepth)
        {
            throw SfntReader.Malformed("composite glyphs are nested too deeply", glyfOffset);
        }

        return glyphDepth;
    }
}
