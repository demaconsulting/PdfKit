using System.Text;

namespace DemaConsulting.PdfKit.Fonts;

/// <summary>
///     Builds subsets of CFF font programs: a CID-keyed program that holds only the charstrings of the used glyphs, at
///     their original glyph IDs.
/// </summary>
/// <remarks>
///     <para>
///         <b>Output form.</b> The subset is a bare, CID-keyed CFF program (Adobe Technical Note #5176), the form of
///         an embedded <c>/FontFile3</c> stream of subtype <c>CIDFontType0C</c>. A name-keyed program is converted by
///         giving it the <c>ROS</c> (Registry-Ordering-Supplement) Adobe-Identity-0, one Font DICT in an FDArray that
///         holds the program's Private DICT, and an FDSelect that assigns every glyph to that Font DICT. The charset
///         lists CID <c>i</c> for glyph <c>i</c>, so CIDs equal glyph IDs, the same identity the Identity-H encoding of
///         the embedding Type0 font uses; a CIDFontType0 font has no CID-to-GID map, so this is the only mapping.
///     </para>
///     <para>
///         <b>Glyph IDs stay stable.</b> Content streams address glyphs by glyph ID and are written before the set of
///         used glyphs is known, so a subset never renumbers. It keeps the charstrings of glyph 0 (<c>.notdef</c>),
///         the used glyphs, and the glyphs of accented-character compositions (the deprecated four-argument
///         <c>endchar</c>, which names base and accent glyphs by Standard encoding code), replaces every other
///         charstring by a lone <c>endchar</c>, and truncates the glyph count to the highest kept ID plus one.
///     </para>
///     <para>
///         <b>Subroutines.</b> The kept charstrings are walked by <see cref="CffCharStringScanner"/> to find the global
///         and local subroutines they reach, directly or through other subroutines. Unreached subroutines are replaced
///         by a lone <c>return</c>, and trailing unreached ones are removed as long as the INDEX stays in its bias
///         class (107, 1131, or 32768), so subroutine numbers in the kept charstrings stay valid and no charstring is
///         rewritten. Hint data, widths (<c>defaultWidthX</c> and <c>nominalWidthX</c> of the Private DICT), and the
///         charstrings themselves are copied byte for byte.
///     </para>
///     <para>
///         <b>Structures.</b> The program is laid out as header, Name INDEX (the given name), Top DICT INDEX, String
///         INDEX, global Subr INDEX, charset (format 2), FDSelect (format 3), CharStrings INDEX, FDArray INDEX, Private
///         DICT, and local Subr INDEX. All offsets are five-byte integers, so the Top DICT is sized before they are
///         known. The Top DICT keeps <c>FontBBox</c>, <c>FontMatrix</c>, and the identification strings (version,
///         Notice, Copyright, FullName, FamilyName, and Weight), renumbering their string IDs into a rebuilt String
///         INDEX; every other Top DICT entry (encoding, charset, and the like) is replaced or dropped. The Private DICT
///         keeps its entries and has its <c>Subrs</c> offset rewritten.
///     </para>
///     <para>
///         <b>Unsupported and hostile input.</b> CFF2 programs and programs that are already CID-keyed are not
///         subset. Offsets and entries are bounds-checked; any program that is malformed, or whose charstrings the
///         scanner cannot follow, throws a <see cref="PdfFormatException"/>, so the caller can embed the font whole.
///         The output depends only on the program and the glyph set. The class is stateless and thread-safe.
///     </para>
/// </remarks>
internal static class CffSubsetter
{
    /// <summary>The Top DICT key of <c>FontBBox</c>.</summary>
    private const int FontBBoxOperator = 5;

    /// <summary>The Top DICT key of <c>charset</c>.</summary>
    private const int CharsetOperator = 15;

    /// <summary>The Top DICT key of the CharStrings INDEX offset.</summary>
    private const int CharStringsOperator = 17;

    /// <summary>The Top DICT key of the Private DICT size and offset.</summary>
    private const int PrivateOperator = 18;

    /// <summary>The Private DICT key of the local subroutines offset.</summary>
    private const int SubrsOperator = 19;

    /// <summary>The Top DICT key of <c>FontMatrix</c> (12 7).</summary>
    private const int FontMatrixOperator = 1207;

    /// <summary>The Top DICT key of <c>ROS</c> (12 30), which marks a CID-keyed program.</summary>
    private const int RosOperator = 1230;

    /// <summary>The Top DICT key of <c>CIDCount</c> (12 34).</summary>
    private const int CidCountOperator = 1234;

    /// <summary>The Top DICT key of <c>FDArray</c> (12 36).</summary>
    private const int FdArrayOperator = 1236;

    /// <summary>The Top DICT key of <c>FDSelect</c> (12 37).</summary>
    private const int FdSelectOperator = 1237;

    /// <summary>The length of an integer operand plus the single-byte operator that follows it.</summary>
    private const int IntegerEntryLength = CffWriter.IntegerLength + 1;

    /// <summary>The byte of the <c>endchar</c> operator, the charstring of an unused glyph.</summary>
    private const byte EndChar = 14;

    /// <summary>The byte of the <c>return</c> operator, the body of an unused subroutine.</summary>
    private const byte Return = 11;

    /// <summary>The header length: major, minor, header size, and absolute offset size.</summary>
    private const int HeaderLength = 4;

    /// <summary>The smallest subroutine count of the 1131 bias class.</summary>
    private const int MediumBiasFloor = 1240;

    /// <summary>The smallest subroutine count of the 32768 bias class.</summary>
    private const int LargeBiasFloor = 33900;

    /// <summary>
    ///     The Top DICT keys of the identification strings that a subset keeps: <c>version</c>, <c>Notice</c>,
    ///     <c>FullName</c>, <c>FamilyName</c>, <c>Weight</c>, and <c>Copyright</c>.
    /// </summary>
    private static readonly int[] StringOperators = [0, 1, 2, 3, 4, 1200];

    /// <summary>
    ///     Builds a CID-keyed subset of a name-keyed CFF program.
    /// </summary>
    /// <param name="cff">The bare CFF program (the <c>CFF </c> table of an OpenType font).</param>
    /// <param name="usedGlyphIds">
    ///     The glyph IDs the document shows, each below the glyph count; duplicates are allowed and the order does not
    ///     matter. May be empty, in which case the subset holds only <c>.notdef</c>. Must not be null.
    /// </param>
    /// <param name="fontName">The font name for the Name INDEX, for example <c>ABCDEF+SourceSans3-Regular</c>.</param>
    /// <returns>The subset program.</returns>
    /// <exception cref="ArgumentNullException">Thrown when an argument is null.</exception>
    /// <exception cref="ArgumentOutOfRangeException">Thrown when a glyph ID is negative or not below the glyph count.</exception>
    /// <exception cref="PdfFormatException">
    ///     Thrown when the program is malformed, CFF2, or CID-keyed, or its charstrings cannot be followed.
    /// </exception>
    public static byte[] Subset(ReadOnlyMemory<byte> cff, IReadOnlyCollection<int> usedGlyphIds, string fontName)
    {
        ArgumentNullException.ThrowIfNull(usedGlyphIds);
        ArgumentNullException.ThrowIfNull(fontName);
        var source = Source.Read(cff);
        foreach (var glyph in usedGlyphIds)
        {
            if (glyph < 0 || glyph >= source.CharStrings.Length)
            {
                throw new ArgumentOutOfRangeException(
                    nameof(usedGlyphIds), glyph, "A glyph ID is outside the glyphs of the font.");
            }
        }

        // Keep the used glyphs and their components, and find the subroutines they reach
        var scanner = new CffCharStringScanner(cff, source.GlobalSubrs, source.LocalSubrs);
        var kept = CollectGlyphs(source, usedGlyphIds, scanner);
        var glyphCount = kept.Max + 1;
        var charStrings = new List<byte[]>(glyphCount);
        for (var glyph = 0; glyph < glyphCount; glyph++)
        {
            charStrings.Add(kept.Contains(glyph) ? source.Copy(source.CharStrings[glyph]) : [EndChar]);
        }

        var globalSubrs = BuildSubrs(source, source.GlobalSubrs, scanner.UsedGlobalSubrs);
        var localSubrs = BuildSubrs(source, source.LocalSubrs, scanner.UsedLocalSubrs);
        return Assemble(source, fontName, charStrings, globalSubrs, localSubrs);
    }

    /// <summary>
    ///     Collects the glyphs a subset keeps: <c>.notdef</c>, the used glyphs, and the glyphs of accent compositions,
    ///     transitively, scanning every kept charstring.
    /// </summary>
    /// <param name="source">The parsed program.</param>
    /// <param name="usedGlyphIds">The used glyph IDs, all in range.</param>
    /// <param name="scanner">The scanner that records the subroutines reached.</param>
    /// <returns>The kept glyph IDs in ascending order.</returns>
    /// <exception cref="PdfFormatException">Thrown when a charstring cannot be followed or a component is unknown.</exception>
    private static SortedSet<int> CollectGlyphs(Source source, IReadOnlyCollection<int> usedGlyphIds, CffCharStringScanner scanner)
    {
        var kept = new SortedSet<int>(usedGlyphIds) { 0 };
        var pending = new Stack<int>(kept);
        CffFontReader? reader = null;
        while (pending.Count > 0)
        {
            var glyph = pending.Pop();
            if (scanner.Scan(source.CharStrings[glyph]) is not { } composition)
            {
                continue;
            }

            // The base and accent are Standard encoding codes, resolved through the glyph names of the charset
            reader ??= CffFontReader.Read(source.Data, new List<string>());
            ReadOnlySpan<int> codes = [composition.Base, composition.Accent];
            foreach (var code in codes)
            {
                var component = ResolveStandardGlyph(reader, code);
                if (kept.Add(component))
                {
                    pending.Push(component);
                }
            }
        }

        return kept;
    }

    /// <summary>
    ///     Finds the glyph a Standard encoding code names.
    /// </summary>
    /// <param name="reader">The reader of the program, or null when it cannot be read.</param>
    /// <param name="code">The Standard encoding code.</param>
    /// <returns>The glyph ID.</returns>
    /// <exception cref="PdfFormatException">Thrown when the program has no glyph for the code.</exception>
    private static int ResolveStandardGlyph(CffFontReader? reader, int code)
    {
        var name = StandardEncodings.Standard.GetGlyphName(code);
        if (reader is null || name is null || reader.GetGlyphId(name) is not { } glyphId)
        {
            throw new PdfFormatException("A CFF accented glyph names a component the font does not have.", 0)
            {
                Code = PdfErrorCodes.FontProgramInvalid,
            };
        }

        return glyphId;
    }

    /// <summary>
    ///     Builds the subroutines of a subset: the used ones unchanged, the others a lone <c>return</c>.
    /// </summary>
    /// <param name="source">The parsed program.</param>
    /// <param name="entries">The position and length of each subroutine.</param>
    /// <param name="used">The indices of the used subroutines.</param>
    /// <returns>The subroutines; fewer than the source's when trailing ones are unused and the bias class allows.</returns>
    private static List<byte[]> BuildSubrs(Source source, (int Offset, int Length)[] entries, HashSet<int> used)
    {
        // Dropping trailing subroutines must not change the bias, which depends on the count
        var floor = 0;
        if (entries.Length >= LargeBiasFloor)
        {
            floor = LargeBiasFloor;
        }
        else if (entries.Length >= MediumBiasFloor)
        {
            floor = MediumBiasFloor;
        }

        var count = Math.Min(Math.Max(used.Count == 0 ? 0 : used.Max() + 1, floor), entries.Length);
        var subrs = new List<byte[]>(count);
        for (var index = 0; index < count; index++)
        {
            subrs.Add(used.Contains(index) ? source.Copy(entries[index]) : [Return]);
        }

        return subrs;
    }

    /// <summary>
    ///     Lays out and writes the subset program.
    /// </summary>
    /// <param name="source">The parsed program.</param>
    /// <param name="fontName">The font name.</param>
    /// <param name="charStrings">The charstring of each glyph of the subset.</param>
    /// <param name="globalSubrs">The global subroutines.</param>
    /// <param name="localSubrs">The local subroutines; empty for none.</param>
    /// <returns>The program bytes.</returns>
    private static byte[] Assemble(
        Source source,
        string fontName,
        List<byte[]> charStrings,
        List<byte[]> globalSubrs,
        List<byte[]> localSubrs)
    {
        var glyphCount = charStrings.Count;
        var strings = new List<byte[]> { Encoding.ASCII.GetBytes("Adobe"), Encoding.ASCII.GetBytes("Identity") };
        var topPrefix = BuildTopDictPrefix(source, glyphCount, strings);
        var nameIndex = CffWriter.WriteIndex([Encoding.ASCII.GetBytes(fontName)]);
        var stringIndex = CffWriter.WriteIndex(strings);
        var globalIndex = CffWriter.WriteIndex(globalSubrs);
        var charset = BuildCharset(glyphCount);
        var fdSelect = BuildFdSelect(glyphCount);
        var charStringIndex = CffWriter.WriteIndex(charStrings);
        var privateDict = BuildPrivate(source, localSubrs.Count > 0);
        var localIndex = localSubrs.Count > 0 ? CffWriter.WriteIndex(localSubrs) : [];

        // The Top DICT and the FDArray have fixed lengths, so every offset can be computed before they are written
        var topIndexLength = CffWriter.WriteIndex([BuildTopDict(topPrefix, 0, 0, 0, 0)]).Length;
        var fdArrayLength = CffWriter.WriteIndex([BuildFontDict(0, 0)]).Length;
        var charsetOffset = HeaderLength + nameIndex.Length + topIndexLength + stringIndex.Length + globalIndex.Length;
        var fdSelectOffset = charsetOffset + charset.Length;
        var charStringsOffset = fdSelectOffset + fdSelect.Length;
        var fdArrayOffset = charStringsOffset + charStringIndex.Length;
        var privateOffset = fdArrayOffset + fdArrayLength;
        var topIndex = CffWriter.WriteIndex([BuildTopDict(topPrefix, charsetOffset, charStringsOffset, fdArrayOffset, fdSelectOffset)]);
        var fdArray = CffWriter.WriteIndex([BuildFontDict(privateDict.Length, privateOffset)]);

        using var output = new MemoryStream();
        output.Write([1, 0, HeaderLength, 4]);
        foreach (var part in new[]
        {
            nameIndex, topIndex, stringIndex, globalIndex, charset, fdSelect, charStringIndex, fdArray, privateDict, localIndex,
        })
        {
            output.Write(part);
        }

        return output.ToArray();
    }

    /// <summary>
    ///     Builds the part of the Top DICT that does not hold offsets: the <c>ROS</c>, the kept entries, and the
    ///     <c>CIDCount</c>.
    /// </summary>
    /// <param name="source">The parsed program.</param>
    /// <param name="glyphCount">The glyph count of the subset.</param>
    /// <param name="strings">The String INDEX entries; receives the kept identification strings after the two of the ROS.</param>
    /// <returns>The DICT bytes.</returns>
    private static List<byte> BuildTopDictPrefix(Source source, int glyphCount, List<byte[]> strings)
    {
        // ROS must come first (Adobe TN5176): Registry and Ordering are the first two custom strings (SIDs 391 and 392).
        // The operands use the compact integer form (2 + 2 + 1 bytes) because veraPDF's fast path for a CID-keyed
        // program reads the supplement at byte 4 of the Top DICT and otherwise warns that the Top DICT does not begin
        // with ROS; their values do not depend on the layout, so the DICT length stays fixed
        var dict = new List<byte>();
        CffWriter.AppendCompactInteger(dict, CffStandardStrings.Count);
        CffWriter.AppendCompactInteger(dict, CffStandardStrings.Count + 1);
        CffWriter.AppendCompactInteger(dict, 0);
        CffWriter.AppendOperator(dict, RosOperator);

        // Keep the font box and matrix verbatim
        var top = source.TopDict.Span;
        foreach (var entry in CffWriter.SplitDict(top).Where(entry => entry.Key is FontBBoxOperator or FontMatrixOperator))
        {
            dict.AddRange(top[entry.Start..entry.End]);
        }

        foreach (var key in StringOperators)
        {
            AppendStringEntry(source, key, strings, dict);
        }

        CffWriter.AppendInteger(dict, glyphCount);
        CffWriter.AppendOperator(dict, CidCountOperator);
        return dict;
    }

    /// <summary>
    ///     Appends a Top DICT entry whose operand is a string ID, renumbering the string into the new String INDEX.
    /// </summary>
    /// <param name="source">The parsed program.</param>
    /// <param name="key">The operator key.</param>
    /// <param name="strings">The new String INDEX entries; receives the string when it is not a standard string.</param>
    /// <param name="dict">The DICT bytes.</param>
    private static void AppendStringEntry(Source source, int key, List<byte[]> strings, List<byte> dict)
    {
        if (!source.TopValues.TryGetValue(key, out var operands) ||
            operands.Length != 1 ||
            !double.IsInteger(operands[0]) ||
            operands[0] < 0)
        {
            return;
        }

        var sid = (int)operands[0];
        if (sid >= CffStandardStrings.Count)
        {
            // A custom string moves to the next free position of the new String INDEX
            var index = sid - CffStandardStrings.Count;
            if (index >= source.Strings.Length)
            {
                return;
            }

            strings.Add(source.Copy(source.Strings[index]));
            sid = CffStandardStrings.Count + strings.Count - 1;
        }

        CffWriter.AppendInteger(dict, sid);
        CffWriter.AppendOperator(dict, key);
    }

    /// <summary>
    ///     Completes the Top DICT with the offsets of the charset, CharStrings, FDArray, and FDSelect.
    /// </summary>
    /// <param name="prefix">The part built by <see cref="BuildTopDictPrefix"/>.</param>
    /// <param name="charset">The charset offset.</param>
    /// <param name="charStrings">The CharStrings INDEX offset.</param>
    /// <param name="fdArray">The FDArray INDEX offset.</param>
    /// <param name="fdSelect">The FDSelect offset.</param>
    /// <returns>The DICT bytes; their length does not depend on the offsets.</returns>
    private static byte[] BuildTopDict(List<byte> prefix, int charset, int charStrings, int fdArray, int fdSelect)
    {
        var dict = new List<byte>(prefix);
        (int Value, int Key)[] offsets =
        [
            (charset, CharsetOperator),
            (charStrings, CharStringsOperator),
            (fdArray, FdArrayOperator),
            (fdSelect, FdSelectOperator),
        ];
        foreach (var (value, key) in offsets)
        {
            CffWriter.AppendInteger(dict, value);
            CffWriter.AppendOperator(dict, key);
        }

        return [.. dict];
    }

    /// <summary>
    ///     Builds the Font DICT that locates the Private DICT.
    /// </summary>
    /// <param name="privateSize">The Private DICT size.</param>
    /// <param name="privateOffset">The Private DICT offset.</param>
    /// <returns>The DICT bytes.</returns>
    private static byte[] BuildFontDict(int privateSize, int privateOffset)
    {
        var dict = new List<byte>(2 * IntegerEntryLength);
        CffWriter.AppendInteger(dict, privateSize);
        CffWriter.AppendInteger(dict, privateOffset);
        CffWriter.AppendOperator(dict, PrivateOperator);
        return [.. dict];
    }

    /// <summary>
    ///     Builds the charset: CID <c>i</c> for glyph <c>i</c>.
    /// </summary>
    /// <param name="glyphCount">The glyph count.</param>
    /// <returns>A format 2 charset with one range; for a single glyph only the format byte (format 0, no entries).</returns>
    private static byte[] BuildCharset(int glyphCount)
    {
        if (glyphCount <= 1)
        {
            return [0];
        }

        // One range from CID 1, covering glyphs 1 to glyphCount − 1
        var left = glyphCount - 2;
        return [2, 0, 1, (byte)(left >> 8), (byte)left];
    }

    /// <summary>
    ///     Builds the FDSelect: every glyph uses Font DICT 0.
    /// </summary>
    /// <param name="glyphCount">The glyph count.</param>
    /// <returns>A format 3 FDSelect with one range.</returns>
    private static byte[] BuildFdSelect(int glyphCount) =>
        [3, 0, 1, 0, 0, 0, (byte)(glyphCount >> 8), (byte)glyphCount];

    /// <summary>
    ///     Builds the Private DICT of the subset: the entries of the source's, with the <c>Subrs</c> offset pointing at
    ///     the local subroutines placed directly behind it.
    /// </summary>
    /// <param name="source">The parsed program.</param>
    /// <param name="hasLocalSubrs">Whether the subset has local subroutines.</param>
    /// <returns>The DICT bytes; empty when the source has no Private DICT.</returns>
    private static byte[] BuildPrivate(Source source, bool hasLocalSubrs)
    {
        var original = source.Data.Span.Slice(source.Private.Offset, source.Private.Length);
        var dict = new List<byte>(original.Length + IntegerEntryLength);
        foreach (var entry in CffWriter.SplitDict(original).Where(entry => entry.Key != SubrsOperator))
        {
            dict.AddRange(original[entry.Start..entry.End]);
        }

        if (hasLocalSubrs)
        {
            // The offset is relative to the start of the Private DICT, which ends with this entry
            CffWriter.AppendInteger(dict, dict.Count + IntegerEntryLength);
            CffWriter.AppendOperator(dict, SubrsOperator);
        }

        return [.. dict];
    }

    /// <summary>
    ///     The parsed parts of a name-keyed CFF program that a subset is built from.
    /// </summary>
    private sealed class Source
    {
        /// <summary>
        ///     Gets the program bytes.
        /// </summary>
        public required ReadOnlyMemory<byte> Data { get; init; }

        /// <summary>
        ///     Gets the bytes of the Top DICT.
        /// </summary>
        public required ReadOnlyMemory<byte> TopDict { get; init; }

        /// <summary>
        ///     Gets the operands of each Top DICT operator.
        /// </summary>
        public required Dictionary<int, double[]> TopValues { get; init; }

        /// <summary>
        ///     Gets the position and length of each String INDEX entry.
        /// </summary>
        public required (int Offset, int Length)[] Strings { get; init; }

        /// <summary>
        ///     Gets the position and length of each charstring.
        /// </summary>
        public required (int Offset, int Length)[] CharStrings { get; init; }

        /// <summary>
        ///     Gets the position and length of each global subroutine.
        /// </summary>
        public required (int Offset, int Length)[] GlobalSubrs { get; init; }

        /// <summary>
        ///     Gets the position and length of each local subroutine.
        /// </summary>
        public required (int Offset, int Length)[] LocalSubrs { get; init; }

        /// <summary>
        ///     Gets the position and length of the Private DICT; zero length when the program has none.
        /// </summary>
        public required (int Offset, int Length) Private { get; init; }

        /// <summary>
        ///     Reads and validates the structures of a name-keyed CFF program.
        /// </summary>
        /// <param name="cff">The program bytes.</param>
        /// <returns>The parsed program.</returns>
        /// <exception cref="PdfFormatException">Thrown when the program is malformed, CFF2, or CID-keyed.</exception>
        public static Source Read(ReadOnlyMemory<byte> cff)
        {
            var data = cff.Span;
            if (data.Length < HeaderLength || data[0] != 1 || data[2] < HeaderLength)
            {
                throw Malformed("The CFF header is invalid or the program is not CFF version 1.");
            }

            var position = (int)data[2];
            CffFontReader.ReadIndex(data, ref position);
            var topDicts = CffFontReader.ReadIndex(data, ref position);
            var strings = CffFontReader.ReadIndex(data, ref position);
            var globalSubrs = CffFontReader.ReadIndex(data, ref position);
            if (topDicts.Length == 0)
            {
                throw Malformed("The CFF Top DICT INDEX is empty.");
            }

            var topValues = CffFontReader.ReadDict(data, topDicts[0].Offset, topDicts[0].Length);
            if (topValues.ContainsKey(RosOperator))
            {
                throw Malformed("The CFF program is CID-keyed and is not subset.");
            }

            position = GetOffset(topValues, CharStringsOperator, data.Length);
            var charStrings = CffFontReader.ReadIndex(data, ref position);
            if (charStrings.Length == 0)
            {
                throw Malformed("The CFF CharStrings INDEX is empty.");
            }

            var (privateRange, localSubrs) = ReadPrivate(data, topValues);
            return new Source
            {
                Data = cff,
                TopDict = cff.Slice(topDicts[0].Offset, topDicts[0].Length),
                TopValues = topValues,
                Strings = strings,
                CharStrings = charStrings,
                GlobalSubrs = globalSubrs,
                LocalSubrs = localSubrs,
                Private = privateRange,
            };
        }

        /// <summary>
        ///     Copies the bytes of an entry.
        /// </summary>
        /// <param name="entry">The position and length, inside the data.</param>
        /// <returns>The bytes.</returns>
        public byte[] Copy((int Offset, int Length) entry) => Data.Slice(entry.Offset, entry.Length).ToArray();

        /// <summary>
        ///     Reads the Private DICT and the local subroutines it locates.
        /// </summary>
        /// <param name="data">The program bytes.</param>
        /// <param name="topValues">The Top DICT.</param>
        /// <returns>The position and length of the Private DICT and of each local subroutine; empty without a Private DICT.</returns>
        /// <exception cref="PdfFormatException">Thrown when the Private DICT or its subroutines lie outside the data.</exception>
        private static ((int Offset, int Length) Range, (int Offset, int Length)[] Subrs) ReadPrivate(
            ReadOnlySpan<byte> data,
            Dictionary<int, double[]> topValues)
        {
            if (!topValues.TryGetValue(PrivateOperator, out var operands))
            {
                return ((0, 0), []);
            }

            if (operands.Length != 2)
            {
                throw Malformed("The CFF Private operator does not have a size and an offset.");
            }

            var size = ToOffset(operands[0], data.Length);
            var offset = ToOffset(operands[1], data.Length);
            if ((long)size + offset > data.Length)
            {
                throw Malformed("The CFF Private DICT lies outside the program.");
            }

            var privateValues = CffFontReader.ReadDict(data, offset, size);
            if (!privateValues.TryGetValue(SubrsOperator, out var subrsOperands))
            {
                return ((offset, size), []);
            }

            if (subrsOperands.Length != 1)
            {
                throw Malformed("The CFF Subrs operator does not have exactly one offset.");
            }

            var subrsOffset = GetOffset(privateValues, SubrsOperator, data.Length);
            if (subrsOffset < size)
            {
                throw Malformed("The CFF local subroutines overlap the Private DICT.");
            }

            var position = offset + subrsOffset;
            return position < data.Length
                ? ((offset, size), CffFontReader.ReadIndex(data, ref position))
                : throw Malformed("The CFF local subroutines lie outside the program.");
        }

        /// <summary>
        ///     Gets the last operand of an operator as an offset inside the data.
        /// </summary>
        /// <param name="dict">The DICT.</param>
        /// <param name="key">The operator key.</param>
        /// <param name="length">The data length.</param>
        /// <returns>The offset.</returns>
        /// <exception cref="PdfFormatException">Thrown when the operator is missing or its operand is not an offset inside the data.</exception>
        private static int GetOffset(Dictionary<int, double[]> dict, int key, int length) =>
            dict.TryGetValue(key, out var operands) && operands.Length > 0
                ? ToOffset(operands[^1], length)
                : throw Malformed("A CFF DICT lacks a required offset.");

        /// <summary>
        ///     Converts a DICT operand to an offset inside the data.
        /// </summary>
        /// <param name="value">The operand.</param>
        /// <param name="length">The data length.</param>
        /// <returns>The offset.</returns>
        /// <exception cref="PdfFormatException">Thrown when the operand is not an integer from 0 up to the length.</exception>
        private static int ToOffset(double value, int length) =>
            double.IsInteger(value) && value >= 0 && value <= length
                ? (int)value
                : throw Malformed("A CFF DICT offset lies outside the program.");

        /// <summary>
        ///     Creates the exception for a program that cannot be subset.
        /// </summary>
        /// <param name="message">The message.</param>
        /// <returns>The exception.</returns>
        private static PdfFormatException Malformed(string message) =>
            new(message, 0) { Code = PdfErrorCodes.FontProgramInvalid };
    }
}
