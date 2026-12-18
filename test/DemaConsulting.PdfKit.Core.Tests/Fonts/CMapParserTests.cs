using System.Globalization;
using System.Text;
using DemaConsulting.PdfKit.Fonts;

namespace DemaConsulting.PdfKit.Core.Tests.Fonts;

/// <summary>
///     Unit tests for the CMapParser unit (CMapParser, CMap, and CodespaceRange).
/// </summary>
/// <remarks>
///     Each test parses a small hand-written CMap program in the syntax of Adobe Technical Note #5014 and ISO 32000-2
///     §9.10.3, so the expected codes, CIDs, and texts can be read from the test itself. No other unit is involved
///     beyond the glyph-name lookup of <c>bfchar</c> name destinations, a documented dependency.
/// </remarks>
public class CMapParserTests
{
    /// <summary>
    ///     The PostScript boilerplate that wraps every real CMap, around a body.
    /// </summary>
    /// <param name="body">The CMap body: definitions and operator blocks.</param>
    /// <returns>The CMap program.</returns>
    private static string Wrap(string body) =>
        "/CIDInit /ProcSet findresource begin 12 dict begin begincmap\n" +
        "/CIDSystemInfo << /Registry (Adobe) /Ordering (UCS) /Supplement 0 >> def\n" +
        body +
        "\nendcmap CMapName currentdict /CMap defineresource pop end end\n";

    /// <summary>
    ///     Parses a CMap program given as text.
    /// </summary>
    /// <param name="text">The program; each character one byte.</param>
    /// <returns>The CMap.</returns>
    private static CMap Parse(string text) => CMapParser.Parse(Encoding.Latin1.GetBytes(text));

    /// <summary>
    ///     Proves that mixed one- and two-byte codespace ranges split a string into codes of the right lengths, with
    ///     each byte of a two-byte code checked against its own range.
    /// </summary>
    [Fact]
    public void CMapParser_Parse_MixedCodespaceRanges_SplitsCodesByteByByte()
    {
        // Arrange: a Shift-JIS-like codespace with one-byte 00-80 and two-byte 8140-9FFC codes
        var cmap = Parse(Wrap("2 begincodespacerange <00> <80> <8140> <9FFC> endcodespacerange"));

        // Act: read a one-byte code, then a two-byte code
        var first = cmap.ReadCode([0x41, 0x81, 0x50], out var firstLength, out var firstMatched);
        var second = cmap.ReadCode([0x81, 0x50], out var secondLength, out var secondMatched);

        // Assert: the codes and their lengths, both inside the codespace
        Assert.Equal((0x41, 1, true), (first, firstLength, firstMatched));
        Assert.Equal((0x8150, 2, true), (second, secondLength, secondMatched));
        Assert.Equal(2, cmap.CodespaceRanges.Count);
    }

    /// <summary>
    ///     Proves that bytes no codespace range contains form a code as long as the shortest range whose first byte
    ///     matches, or the shortest range when none does, and are reported as unmatched.
    /// </summary>
    [Fact]
    public void CMapParser_Parse_UnmatchedBytes_TakeShortestPartialMatchLength()
    {
        // Arrange: one-byte 00-80 and two-byte 8140-9FFC codes
        var cmap = Parse(Wrap("2 begincodespacerange <00> <80> <8140> <9FFC> endcodespacerange"));

        // Act: 9030 lies numerically inside the two-byte range but its second byte does not; FF matches no first byte
        var partial = cmap.ReadCode([0x90, 0x30], out var partialLength, out var partialMatched);
        var none = cmap.ReadCode([0xFF, 0x30], out var noneLength, out var noneMatched);
        var truncated = cmap.ReadCode([0x90], out var truncatedLength, out _);

        // Assert: two bytes for the partial match, one for the unmatched first byte, never past the end
        Assert.Equal((0x9030, 2, false), (partial, partialLength, partialMatched));
        Assert.Equal((0xFF, 1, false), (none, noneLength, noneMatched));
        Assert.Equal((0x90, 1), (truncated, truncatedLength));
    }

    /// <summary>
    ///     Proves that a CMap without codespace ranges reads two-byte codes, and that an empty string is refused.
    /// </summary>
    [Fact]
    public void CMap_ReadCode_NoCodespaceRanges_ReadsTwoBytes()
    {
        // Arrange: a CMap with mappings but no codespace ranges
        var cmap = Parse(Wrap("1 begincidchar <0001> 5 endcidchar"));

        // Act: read a code
        var code = cmap.ReadCode([0x00, 0x01, 0x02], out var length, out var matched);

        // Assert: two bytes, unmatched; and no code from no bytes
        Assert.Equal((1, 2, false), (code, length, matched));
        Assert.Throws<ArgumentException>(() => cmap.ReadCode([], out _, out _));
    }

    /// <summary>
    ///     Proves that cidchar, cidrange, notdefchar, and notdefrange map codes to CIDs, mappings before notdef
    ///     mappings, and that codes nothing covers have no CID.
    /// </summary>
    [Fact]
    public void CMapParser_Parse_CidMappings_MapCodesToCids()
    {
        // Arrange: single and range CID mappings, and notdef mappings
        var cmap = Parse(Wrap(
            "1 begincodespacerange <0000> <FFFF> endcodespacerange\n" +
            "1 begincidchar <0005> 100 endcidchar\n" +
            "1 begincidrange <0010> <001F> 200 endcidrange\n" +
            "1 beginnotdefchar <0030> 1 endnotdefchar\n" +
            "1 beginnotdefrange <0000> <00FF> 2 endnotdefrange"));

        // Act / Assert: single, range start, range end, notdef char, notdef range, and uncovered codes
        Assert.Equal(100, cmap.GetCid(0x0005));
        Assert.Equal(200, cmap.GetCid(0x0010));
        Assert.Equal(215, cmap.GetCid(0x001F));
        Assert.Equal(1, cmap.GetCid(0x0030));
        Assert.Equal(2, cmap.GetCid(0x0040));
        Assert.Null(cmap.GetCid(0x0100));
        Assert.True(cmap.HasCidMappings);
    }

    /// <summary>
    ///     Proves that bfchar maps codes to UTF-16BE text, including a surrogate pair, a ligature's letters, a
    ///     single-byte destination, and a glyph-name destination.
    /// </summary>
    [Fact]
    public void CMapParser_Parse_BfChar_MapsTextSurrogatesLigaturesAndNames()
    {
        // Arrange: ordinary, surrogate-pair, ligature, one-byte, glyph-name, and empty destinations
        var cmap = Parse(Wrap(
            "6 beginbfchar\n" +
            "<01> <0041>\n<02> <D83DDE00>\n<03> <00660069>\n<04> <42>\n<05> /fi\n<06> <>\n" +
            "endbfchar"));

        // Act / Assert: each code's text; the empty destination maps nothing
        Assert.Equal("A", cmap.GetUnicode(1));
        Assert.Equal("\U0001F600", cmap.GetUnicode(2));
        Assert.Equal("fi", cmap.GetUnicode(3));
        Assert.Equal("B", cmap.GetUnicode(4));
        Assert.Equal("\uFB01", cmap.GetUnicode(5));
        Assert.Null(cmap.GetUnicode(6));
        Assert.Null(cmap.GetUnicode(7));
    }

    /// <summary>
    ///     Proves that bfrange increments the last character of a string destination across the range (also a
    ///     supplementary character), and maps an array destination element by element.
    /// </summary>
    [Fact]
    public void CMapParser_Parse_BfRange_IncrementsStringsAndMapsArrays()
    {
        // Arrange: an incremented range, a supplementary-character range, and an array range
        var cmap = Parse(Wrap(
            "3 beginbfrange\n" +
            "<0020> <0022> <0041>\n" +
            "<0030> <0031> <D835DC00>\n" +
            "<0040> <0043> [<0066006C> <0058> <D83DDE00>]\n" +
            "endbfrange"));

        // Act / Assert: the incremented letters, the incremented mathematical letters, and the array elements
        Assert.Equal(["A", "B", "C"], [cmap.GetUnicode(0x20)!, cmap.GetUnicode(0x21)!, cmap.GetUnicode(0x22)!]);
        Assert.Equal("\U0001D401", cmap.GetUnicode(0x31));
        Assert.Equal("fl", cmap.GetUnicode(0x40));
        Assert.Equal("X", cmap.GetUnicode(0x41));
        Assert.Equal("\U0001F600", cmap.GetUnicode(0x42));
        Assert.Null(cmap.GetUnicode(0x43));
    }

    /// <summary>
    ///     Proves that the usecmap operand, the CMap name, and the writing mode definitions are read.
    /// </summary>
    [Fact]
    public void CMapParser_Parse_UseCMapNameAndWMode_AreRead()
    {
        // Arrange: a vertical CMap that uses another
        var cmap = Parse(Wrap("/CMapName /Custom-V def\n/WMode 1 def\n/Base-V usecmap"));

        // Act / Assert: the name, the used CMap, and the vertical writing mode
        Assert.Equal("Custom-V", cmap.Name);
        Assert.Equal("Base-V", cmap.UseCMapName);
        Assert.True(cmap.IsVertical);
        Assert.False(Parse(Wrap("/WMode 0 def")).IsVertical);
    }

    /// <summary>
    ///     Proves that an attached parent CMap supplies codespace ranges and mappings the child lacks, that the
    ///     child's mappings win, and that the child inherits the parent's writing mode unless it sets its own.
    /// </summary>
    [Fact]
    public void CMap_AttachParent_ChildWinsParentFillsIn()
    {
        // Arrange: a parent with codespace, CID, and Unicode mappings, and a child overriding some of them
        var parent = Parse(Wrap(
            "/WMode 1 def\n1 begincodespacerange <00> <FF> endcodespacerange\n" +
            "2 begincidchar <01> 10 <02> 20 endcidchar\n2 beginbfchar <01> <0061> <02> <0062> endbfchar"));
        var child = Parse(Wrap("1 begincidchar <01> 11 endcidchar\n1 beginbfchar <02> <0042> endbfchar"));

        // Act: attach the parent
        child.AttachParent(parent);

        // Assert: the child's own mappings, the parent's for the rest, and the parent's codespace and writing mode
        Assert.Equal((11, 20), (child.GetCid(1), child.GetCid(2)));
        Assert.Equal(("a", "B"), (child.GetUnicode(1), child.GetUnicode(2)));
        Assert.Equal((0x41, 1), (child.ReadCode([0x41, 0x42], out var length, out _), length));
        Assert.True(child.IsVertical);
        Assert.Same(parent, child.Parent);
    }

    /// <summary>
    ///     Proves that the predefined Identity CMaps read two-byte codes as the CID of the same value, and that an
    ///     unknown predefined CMap reads two-byte codes, maps none, and records a warning.
    /// </summary>
    [Fact]
    public void CMap_PredefinedCMaps_IdentityAndUnknown()
    {
        // Arrange: Identity-H, Identity-V, and an unknown vertical CJK CMap
        var horizontal = CMap.CreateIdentity(vertical: false);
        var vertical = CMap.CreateIdentity(vertical: true);
        var unknown = CMap.CreateUnknownPredefined("UniJIS-UCS2-V");

        // Act / Assert: two-byte codes whose CIDs are their values, and the writing modes
        Assert.Equal((0x1234, 2), (horizontal.ReadCode([0x12, 0x34, 0x56], out var length, out _), length));
        Assert.Equal(0x1234, horizontal.GetCid(0x1234));
        Assert.Equal((false, true), (horizontal.IsVertical, vertical.IsVertical));

        // Act / Assert: the unknown CMap splits two-byte codes, maps no CID, and says why
        Assert.Equal(2, unknown.CodespaceRanges[0].Length);
        Assert.Null(unknown.GetCid(0x1234));
        Assert.True(unknown.IsVertical);
        Assert.Contains("UniJIS-UCS2-V", Assert.Single(unknown.Warnings), StringComparison.Ordinal);
    }

    /// <summary>
    ///     Proves that a range spanning more than 65,536 codes is ignored with a warning while the next entries are
    ///     still read.
    /// </summary>
    [Fact]
    public void CMapParser_Parse_OversizedRange_IgnoredWithWarning()
    {
        // Arrange: a four-byte range of 65,537 codes followed by a valid range
        var cmap = Parse(Wrap(
            "2 beginbfrange <00000000> <00010000> <0041> <0001> <0002> <0061> endbfrange"));

        // Act / Assert: the oversized range maps nothing, the next range is kept, and a warning names the limit
        Assert.Null(cmap.GetUnicode(0));
        Assert.Equal("b", cmap.GetUnicode(2));
        Assert.Contains(cmap.Warnings, warning => warning.Contains("65536", StringComparison.Ordinal));
    }

    /// <summary>
    ///     Proves that a reversed bfrange is ignored with a warning whether its destination is a string or an array,
    ///     while the next entries are still read.
    /// </summary>
    [Fact]
    public void CMapParser_Parse_ReversedBfRange_IgnoredWithWarning()
    {
        // Arrange: a reversed range with an array destination, one with a string destination, and a valid range
        var cmap = Parse(Wrap(
            "3 beginbfrange <0010> <0005> [<0041> <0042>] <0020> <0018> <0043> <0001> <0001> <0061> endbfrange"));

        // Act / Assert: the reversed ranges map nothing, the valid one is kept, and each reversed range is reported
        Assert.Null(cmap.GetUnicode(0x10));
        Assert.Null(cmap.GetUnicode(0x05));
        Assert.Null(cmap.GetUnicode(0x20));
        Assert.Equal("a", cmap.GetUnicode(1));
        Assert.Equal(2, cmap.Warnings.Count(warning => warning.Contains("reversed", StringComparison.Ordinal)));
    }

    /// <summary>
    ///     Proves that a destination longer than 256 UTF-16 code units is cut to 256 (or 255, not to split a surrogate
    ///     pair) with a warning, in a bfchar, an array bfrange, and a string bfrange, and that a range whose
    ///     incremented text would grow past the limit maps nothing for those codes.
    /// </summary>
    [Fact]
    public void CMapParser_Parse_LongUnicodeDestination_CutWithWarning()
    {
        // Arrange: a bfchar of 300 Bs; a bfchar of 255 Bs, a surrogate pair, and more; and an array bfrange of 300 Cs
        // a string bfrange from 255 Ds and U+FFFF, whose second code would end in a surrogate pair (257 code units)
        var bs = string.Concat(Enumerable.Repeat("0042", 300));
        var split = string.Concat(Enumerable.Repeat("0042", 255)) + "D83DDE00" + "0042";
        var cs = string.Concat(Enumerable.Repeat("0043", 300));
        var ds = string.Concat(Enumerable.Repeat("0044", 255)) + "FFFF";
        var cmap = Parse(Wrap(
            $"2 beginbfchar <01> <{bs}> <02> <{split}> endbfchar " +
            $"2 beginbfrange <03> <03> [<{cs}>] <04> <05> <{ds}> endbfrange"));

        // Act: look the codes up
        var texts = Enumerable.Range(1, 5).Select(code => cmap.GetUnicode(code)).ToList();

        // Assert: each text cut to the limit (the surrogate pair dropped whole); the incremented code unmapped; each
        // long destination reported
        Assert.Equal(256, CMap.MaxUnicodeLength);
        Assert.Equal(new string('B', 256), texts[0]);
        Assert.Equal(new string('B', 255), texts[1]);
        Assert.Equal(new string('C', 256), texts[2]);
        Assert.Equal(new string('D', 255) + "\uFFFF", texts[3]);
        Assert.Null(texts[4]);
        Assert.Equal(3, cmap.Warnings.Count(warning => warning.Contains("only the first 256", StringComparison.Ordinal)));
    }

    /// <summary>
    ///     Proves that no more than 1,048,576 mappings are kept and that the limit is reported.
    /// </summary>
    [Fact]
    public void CMapParser_Parse_TooManyMappings_StopsAtLimit()
    {
        // Arrange: 17 ranges of 65,536 codes each, one more than the limit allows
        var body = new StringBuilder("17 begincidrange\n");
        for (var index = 0; index < 17; index++)
        {
            body.Append(CultureInfo.InvariantCulture, $"<{index:X4}0000> <{index:X4}FFFF> {index}\n");
        }

        // Act: parse the ranges
        var cmap = Parse(Wrap(body.Append("endcidrange").ToString()));

        // Assert: the first 16 ranges are kept, the 17th is not, and the limit is reported
        Assert.Equal(CMap.MaxMappings, cmap.MappingCount);
        Assert.Equal(15, cmap.GetCid(0x000F0000));
        Assert.Null(cmap.GetCid(0x00100000));
        Assert.Contains(cmap.Warnings, warning => warning.Contains("too many mappings", StringComparison.Ordinal));
    }

    /// <summary>
    ///     Proves that a block holding millions of operands that form no entry is read to its end keyword: the valid
    ///     mappings before and after the flood are kept, the defect is reported, and the CMap's definitions after the
    ///     block are still read.
    /// </summary>
    [Fact]
    public void CMapParser_Parse_OperandFloodInBlock_ValidEntriesKept()
    {
        // Arrange: a bfchar block whose two mappings surround 2,000,000 integer operands, then a name definition
        var flood = string.Concat(Enumerable.Repeat("0 ", 2_000_000));
        var text = Wrap($"2 beginbfchar <41> <0058> {flood}<42> <0059> endbfchar\n/CMapName /After def");

        // Act: parse the CMap
        var cmap = Parse(text);

        // Assert: both mappings are kept, the flood is reported as malformed entries, and parsing went on
        Assert.Equal(("X", "Y"), (cmap.GetUnicode(0x41), cmap.GetUnicode(0x42)));
        Assert.Equal(2, cmap.MappingCount);
        Assert.Contains(cmap.Warnings, warning => warning.Contains("not a code and a string", StringComparison.Ordinal));
        Assert.Equal("After", cmap.Name);
    }

    /// <summary>
    ///     Proves that once a CMap holds the most mappings it keeps, the rest of the block, however long, is read to
    ///     its end keyword and dropped, the limit reported once, and the CMap's definitions after it are still read.
    /// </summary>
    [Fact]
    public void CMapParser_Parse_FullCMap_RestOfBlockSkipped()
    {
        // Arrange: 16 ranges of 65,536 codes (the limit), then 1,000 more ranges and 1,000,000 operands in the same
        // block, then a name definition
        var body = new StringBuilder("1016 begincidrange\n");
        for (var index = 0; index < 1016; index++)
        {
            body.Append(CultureInfo.InvariantCulture, $"<{index:X4}0000> <{index:X4}FFFF> {index}\n");
        }

        body.Append(string.Concat(Enumerable.Repeat("0 ", 1_000_000))).Append("endcidrange\n/CMapName /After def");

        // Act: parse the CMap
        var cmap = Parse(Wrap(body.ToString()));

        // Assert: the limit is kept and reported once, the block ended at its keyword, and parsing went on
        Assert.Equal(CMap.MaxMappings, cmap.MappingCount);
        Assert.Single(cmap.Warnings, warning => warning.Contains("too many mappings", StringComparison.Ordinal));
        Assert.DoesNotContain(cmap.Warnings, warning => warning.Contains("ended", StringComparison.Ordinal));
        Assert.Equal("After", cmap.Name);
    }

    /// <summary>
    ///     Proves that malformed entries, codes longer than four bytes, stray delimiters, and blocks ended by the
    ///     wrong keyword are skipped with warnings while the valid mappings around them are kept.
    /// </summary>
    [Fact]
    public void CMapParser_Parse_MalformedEntries_SkippedWithWarnings()
    {
        // Arrange: valid mappings mixed with a five-byte code, a wrong destination type, a stray ')', a reversed
        // range, an odd-length destination, and a block ended by another block's keyword
        var cmap = Parse(Wrap(
            "4 beginbfchar <0102030405> <0041> <01> 7 <02> <0042> ) <03> <004300> endbfchar\n" +
            "1 beginbfrange <0010> <0005> <0041> endbfrange\n" +
            "1 begincidchar <04> 9 endbfchar\n" +
            "1 begincidchar <05> 10 endcidchar"));

        // Act / Assert: the valid mappings, with the odd trailing byte of the last destination ignored
        Assert.Equal("B", cmap.GetUnicode(2));
        Assert.Equal("C", cmap.GetUnicode(3));
        Assert.Null(cmap.GetUnicode(1));
        Assert.Null(cmap.GetUnicode(0x10));
        Assert.Equal((9, 10), (cmap.GetCid(4), cmap.GetCid(5)));
        Assert.True(cmap.Warnings.Count >= 4);
    }

    /// <summary>
    ///     Proves that an unterminated literal string ends the CMap, keeping the mappings read before it, and that
    ///     data with no CMap content yields an empty CMap without throwing.
    /// </summary>
    [Fact]
    public void CMapParser_Parse_UnterminatedStringAndGarbage_NeverThrows()
    {
        // Arrange: a mapping followed by an unterminated string, and binary garbage
        var truncated = Parse(Wrap("1 beginbfchar <01> <0041> endbfchar\n(unterminated"));
        var garbage = CMapParser.Parse(new byte[] { 0xFF, 0x00, (byte)'>', (byte)']', (byte)'<', (byte)'G', 0x80 });

        // Act / Assert: the earlier mapping is kept and the defect reported; the garbage maps nothing
        Assert.Equal("A", truncated.GetUnicode(1));
        Assert.NotEmpty(truncated.Warnings);
        Assert.False(garbage.HasUnicodeMappings);
        Assert.False(garbage.HasCidMappings);
    }

    /// <summary>
    ///     Proves that a codespace range tests each byte of a code against the bytes of its low and high codes.
    /// </summary>
    [Fact]
    public void CodespaceRange_Contains_ChecksEachByte()
    {
        // Arrange: the two-byte range 8140-9FFC
        var range = new CodespaceRange(2, 0x8140, 0x9FFC);

        // Act / Assert: inside, second byte below its range, first byte outside, and too short
        Assert.True(range.Contains([0x90, 0x50]));
        Assert.False(range.Contains([0x90, 0x30]));
        Assert.False(range.Contains([0xA0, 0x50]));
        Assert.False(range.Contains([0x90]));
        Assert.True(range.ContainsFirstByte(0x81));
        Assert.False(range.ContainsFirstByte(0x80));
    }

    /// <summary>
    ///     Proves that a CMap with many ranges finds the same CID, notdef CID, and Unicode text as scanning the ranges in
    ///     order would, including when ranges overlap (the first range read wins), and that a CMap's numeric array such
    ///     as <c>/XUID</c> is not reported as a defect while a <c>bfrange</c> destination array of numbers still is.
    /// </summary>
    [Fact]
    public void CMapParser_Parse_ManyRanges_FindsLikeAScanAndReportsOnlyDestinationArrays()
    {
        // Arrange: 200 disjoint ranges of ten codes with a gap of ten, written in descending order, as CID ranges and as
        // Unicode ranges, plus an XUID array
        var cmap = CMapParser.Parse(Encoding.Latin1.GetBytes(ManyRangesProgram()));

        // Act / Assert: every code of every block, and the first code of each gap, a code below and above all ranges
        Assert.Empty(cmap.Warnings);
        for (var block = 0; block < 200; block++)
        {
            for (var offset = 0; offset < 10; offset++)
            {
                var code = (block * 20) + offset;
                Assert.Equal(1000 + (block * 10) + offset, cmap.GetCid(code));
                Assert.Equal(char.ConvertFromUtf32(0x4E00 + (block * 10) + offset), cmap.GetUnicode(code));
            }

            Assert.Null(cmap.GetCid((block * 20) + 10));
            Assert.Null(cmap.GetUnicode((block * 20) + 19));
        }

        Assert.Null(cmap.GetCid(0x1000));

        // Arrange: 40 disjoint ranges and a last range that overlaps all of them
        var overlapped = CMapParser.Parse(Encoding.Latin1.GetBytes(OverlappingRangesProgram()));

        // Act / Assert: the earlier range wins where ranges overlap, the later one covers the rest
        Assert.Equal(5, overlapped.GetCid(5));
        Assert.Equal(305, overlapped.GetCid((3 * 20) + 5));
        Assert.Equal(9000 + 15, overlapped.GetCid(15));
        Assert.Equal(9000 + 0x1FF, overlapped.GetCid(0x1FF));

        // Arrange: a bfrange whose destination array holds numbers
        var badDestination = CMapParser.Parse(Encoding.Latin1.GetBytes("begincmap\n1 begincodespacerange <00> <FF> endcodespacerange\n1 beginbfrange <01> <02> [1 2] endbfrange\nendcmap"));

        // Assert: that use of an array is reported
        Assert.Contains(badDestination.Warnings, warning => warning.Contains("destination array", StringComparison.Ordinal));
    }

    /// <summary>
    ///     Proves that empty destinations are kept as explicit mappings to no text, in bfchar, bfrange, and array
    ///     destinations, so that a CMap of only empty mappings still counts as having mappings and the first mapping of
    ///     a code wins.
    /// </summary>
    [Fact]
    public void CMapParser_Parse_EmptyDestinations_AreExplicitNoText()
    {
        // Arrange: an empty bfchar, an empty bfrange, an empty array element, and an empty then a real mapping of one code
        var cmap = Parse(Wrap(
            "3 beginbfchar <06> <> <08> <> <08> <0041> endbfchar\n" +
            "2 beginbfrange <10> <12> <> <20> <21> [<> <0042>] endbfrange"));
        var onlyEmpty = Parse(Wrap("1 beginbfchar <41> <> endbfchar"));

        // Act / Assert: explicit no-text answers are told apart from codes the CMap does not state
        Assert.True(cmap.TryGetUnicode(6, out var six));
        Assert.Null(six);
        Assert.True(cmap.TryGetUnicode(0x11, out var inRange));
        Assert.Null(inRange);
        Assert.True(cmap.TryGetUnicode(0x20, out var element));
        Assert.Null(element);
        Assert.True(cmap.TryGetUnicode(0x21, out var second));
        Assert.Equal("B", second);
        Assert.True(cmap.TryGetUnicode(8, out var first));
        Assert.Null(first);
        Assert.False(cmap.TryGetUnicode(7, out _));
        Assert.False(cmap.TryGetUnicode(0x13, out _));
        Assert.Null(cmap.GetUnicode(6));

        // Assert: a CMap of only empty mappings has mappings, but no mapping to text; one with a real mapping has both
        Assert.True(onlyEmpty.HasUnicodeMappings);
        Assert.False(onlyEmpty.HasUnicodeText);
        Assert.True(cmap.HasUnicodeText);
        Assert.True(onlyEmpty.TryGetUnicode(0x41, out _));
    }

    /// <summary>
    ///     Proves that a CMap whose only mappings with text are in its parent has Unicode text, and that one whose own
    ///     and inherited mappings are all empty ranges or characters does not.
    /// </summary>
    [Fact]
    public void CMapParser_Parse_UnicodeText_OwnRangeAndParent_Counted()
    {
        // Arrange: an empty-range CMap, one that inherits a real mapping, and one that inherits only an empty one
        var emptyRange = Parse(Wrap("1 beginbfrange <10> <12> <> endbfrange"));
        var realParent = Parse(Wrap("1 beginbfchar <41> <0041> endbfchar"));
        var emptyParent = Parse(Wrap("1 beginbfchar <41> <> endbfchar"));
        var child = Parse(Wrap("1 beginbfchar <42> <> endbfchar"));
        var other = Parse(Wrap("1 beginbfchar <42> <> endbfchar"));
        child.AttachParent(realParent);
        other.AttachParent(emptyParent);

        // Act / Assert: an empty range has mappings but no text; text counts from a parent too
        Assert.True(emptyRange.HasUnicodeMappings);
        Assert.False(emptyRange.HasUnicodeText);
        Assert.True(child.HasUnicodeText);
        Assert.True(other.HasUnicodeMappings);
        Assert.False(other.HasUnicodeText);
    }

    /// <summary>
    ///     Proves that many threads making the first lookups of a CMap with many ranges at once all find the right
    ///     CID and text, as the documented safety for concurrent reads promises.
    /// </summary>
    [Fact]
    public void CMap_ManyRanges_ConcurrentFirstLookups_AllCorrect()
    {
        // Arrange: several fresh CMaps, each looked up first by many threads released together
        for (var round = 0; round < 20; round++)
        {
            var cmap = CMapParser.Parse(Encoding.Latin1.GetBytes(ManyRangesProgram()));
            var failures = new int[8];

            // Act: eight workers look up every block, each starting at another one, on the CMap's first use
            Parallel.For(0, failures.Length, worker =>
            {
                for (var block = 0; block < 200; block++)
                {
                    var code = (((block + (worker * 25)) % 200) * 20) + 3;
                    var expected = ((code / 20) * 10) + 3;
                    failures[worker] += cmap.GetCid(code) == 1000 + expected ? 0 : 1;
                    failures[worker] += cmap.GetUnicode(code) == char.ConvertFromUtf32(0x4E00 + expected) ? 0 : 1;
                }
            });

            // Assert
            Assert.All(failures, wrong => Assert.Equal(0, wrong));
        }
    }

    /// <summary>
    ///     Builds a CMap program of 200 disjoint ranges of ten codes with a gap of ten, written in descending order, as
    ///     CID ranges and as Unicode ranges, plus an XUID array.
    /// </summary>
    /// <returns>The CMap program.</returns>
    private static string ManyRangesProgram()
    {
        var program = new StringBuilder("/CIDInit /ProcSet findresource begin 12 dict begin begincmap\n/XUID [1 10 25329] def\n");
        program.Append("1 begincodespacerange <0000> <FFFF> endcodespacerange\n200 begincidrange\n");
        for (var block = 199; block >= 0; block--)
        {
            program.Append(CultureInfo.InvariantCulture, $"<{block * 20:X4}> <{(block * 20) + 9:X4}> {1000 + (block * 10)}\n");
        }

        program.Append("endcidrange\n200 beginbfrange\n");
        for (var block = 199; block >= 0; block--)
        {
            program.Append(CultureInfo.InvariantCulture, $"<{block * 20:X4}> <{(block * 20) + 9:X4}> <{0x4E00 + (block * 10):X4}>\n");
        }

        program.Append("endbfrange\nendcmap CMapName currentdict /CMap defineresource pop end end");
        return program.ToString();
    }

    /// <summary>
    ///     Builds a CMap program of 40 disjoint CID ranges and a last range that overlaps all of them.
    /// </summary>
    /// <returns>The CMap program.</returns>
    private static string OverlappingRangesProgram()
    {
        var program = new StringBuilder("begincmap\n1 begincodespacerange <0000> <FFFF> endcodespacerange\n41 begincidrange\n");
        for (var block = 0; block < 40; block++)
        {
            program.Append(CultureInfo.InvariantCulture, $"<{block * 20:X4}> <{(block * 20) + 9:X4}> {block * 100}\n");
        }

        program.Append("<0000> <0200> 9000\nendcidrange\nendcmap");
        return program.ToString();
    }
}
