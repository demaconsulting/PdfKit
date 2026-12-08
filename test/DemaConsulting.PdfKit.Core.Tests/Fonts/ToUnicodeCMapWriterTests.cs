using System.Text;
using DemaConsulting.PdfKit.Core.Tests.TestSupport;
using DemaConsulting.PdfKit.Fonts;

namespace DemaConsulting.PdfKit.Core.Tests.Fonts;

/// <summary>
///     Unit tests for the ToUnicodeCMapWriter unit.
/// </summary>
/// <remarks>
///     The CMaps are checked as text and with the independent <see cref="ToUnicodeTestParser"/>, so the mappings are
///     never verified with the writer's own code. The unit has no dependencies, so nothing is mocked.
/// </remarks>
public class ToUnicodeCMapWriterTests
{
    /// <summary>
    ///     Proves that a map is written as the standard Adobe-Identity-UCS CMap with a two-byte codespace.
    /// </summary>
    [Fact]
    public void ToUnicodeCMapWriter_Write_Map_WritesStandardCMap()
    {
        // Act: write two mappings
        var cmap = ToUnicodeCMapWriter.Write(new Dictionary<int, string> { [36] = "A", [171] = "\u00E9" });

        // Assert: the exact standard text
        const string expected =
            "/CIDInit /ProcSet findresource begin\n" +
            "12 dict begin\n" +
            "begincmap\n" +
            "/CIDSystemInfo << /Registry (Adobe) /Ordering (UCS) /Supplement 0 >> def\n" +
            "/CMapName /Adobe-Identity-UCS def\n" +
            "/CMapType 2 def\n" +
            "1 begincodespacerange\n" +
            "<0000> <FFFF>\n" +
            "endcodespacerange\n" +
            "2 beginbfchar\n" +
            "<0024> <0041>\n" +
            "<00AB> <00E9>\n" +
            "endbfchar\n" +
            "endcmap\n" +
            "CMapName currentdict /CMap defineresource pop\n" +
            "end\n" +
            "end\n";
        Assert.Equal(expected, Encoding.ASCII.GetString(cmap));
    }

    /// <summary>
    ///     Proves that entries are written in ascending code order whatever the map order.
    /// </summary>
    [Fact]
    public void ToUnicodeCMapWriter_Write_UnsortedCodes_SortedByCode()
    {
        // Act: write codes inserted in descending order
        var text = Encoding.ASCII.GetString(ToUnicodeCMapWriter.Write(new Dictionary<int, string>
        {
            [0xFFFF] = "z",
            [0x0100] = "y",
            [0x0000] = "x",
        }));

        // Assert: ascending codes, including the lowest and highest
        var first = text.IndexOf("<0000> <0078>", StringComparison.Ordinal);
        var second = text.IndexOf("<0100> <0079>", StringComparison.Ordinal);
        var third = text.IndexOf("<FFFF> <007A>", StringComparison.Ordinal);
        Assert.True(first >= 0 && first < second && second < third);
    }

    /// <summary>
    ///     Proves that more than 100 entries are split into blocks of at most 100.
    /// </summary>
    [Fact]
    public void ToUnicodeCMapWriter_Write_ManyEntries_SplitsIntoBlocksOf100()
    {
        // Arrange: 250 mappings
        var map = Enumerable.Range(1, 250).ToDictionary(code => code, code => ((char)(0x4E00 + code)).ToString());

        // Act: write and parse them back
        var cmap = ToUnicodeCMapWriter.Write(map);
        var text = Encoding.ASCII.GetString(cmap);

        // Assert: blocks of 100, 100, and 50 that round-trip every mapping
        Assert.Contains("100 beginbfchar", text, StringComparison.Ordinal);
        Assert.Equal(2, text.Split("100 beginbfchar").Length - 1);
        Assert.Contains("50 beginbfchar", text, StringComparison.Ordinal);
        Assert.Equal(map, ToUnicodeTestParser.Parse(cmap));
    }

    /// <summary>
    ///     Proves that supplementary characters are written as surrogate pairs and ligatures as several characters.
    /// </summary>
    [Fact]
    public void ToUnicodeCMapWriter_Write_SupplementaryAndLigatureText_WritesUtf16BigEndian()
    {
        // Arrange: a supplementary character, a ligature, and a combining sequence
        var map = new Dictionary<int, string> { [6] = "\U0001F600", [7] = "ffi", [8] = "e\u0301" };

        // Act: write the CMap
        var cmap = ToUnicodeCMapWriter.Write(map);
        var text = Encoding.ASCII.GetString(cmap);

        // Assert: UTF-16BE destinations that parse back to the same text
        Assert.Contains("<0006> <D83DDE00>", text, StringComparison.Ordinal);
        Assert.Contains("<0007> <006600660069>", text, StringComparison.Ordinal);
        Assert.Contains("<0008> <00650301>", text, StringComparison.Ordinal);
        Assert.Equal(map, ToUnicodeTestParser.Parse(cmap));
    }

    /// <summary>
    ///     Proves that an empty map gives a CMap without mappings.
    /// </summary>
    [Fact]
    public void ToUnicodeCMapWriter_Write_EmptyMap_WritesNoMappings()
    {
        // Act: write no mappings
        var cmap = ToUnicodeCMapWriter.Write(new Dictionary<int, string>());
        var text = Encoding.ASCII.GetString(cmap);

        // Assert: the frame without a bfchar block
        Assert.DoesNotContain("bfchar", text, StringComparison.Ordinal);
        Assert.Contains("endcodespacerange\n" + "endcmap\n", text, StringComparison.Ordinal);
        Assert.Empty(ToUnicodeTestParser.Parse(cmap));
    }

    /// <summary>
    ///     Proves that codes without text are written with an empty destination, merged with the mapped codes in
    ///     ascending code order and counted in the blocks of at most 100 entries.
    /// </summary>
    [Fact]
    public void ToUnicodeCMapWriter_Write_EmptyCodes_WritesEmptyDestinations()
    {
        // Arrange: 150 mapped codes and 60 codes without text, interleaved, one of them listed twice
        var map = Enumerable.Range(0, 150).ToDictionary(index => index * 2, index => ((char)(0x4E00 + index)).ToString());
        var emptyCodes = Enumerable.Range(0, 60).Select(index => (index * 2) + 1).Append(1).ToList();

        // Act: write the CMap and parse it back
        var cmap = ToUnicodeCMapWriter.Write(map, emptyCodes);
        var text = Encoding.ASCII.GetString(cmap);

        // Assert: empty destinations in code order among the mapped codes, in blocks of 100, 100, and 10
        Assert.Contains("<0000> <4E00>\n<0001> <>\n<0002> <4E01>\n", text, StringComparison.Ordinal);
        Assert.Equal(1, text.Split("<0001> <>").Length - 1);
        Assert.Equal(2, text.Split("100 beginbfchar").Length - 1);
        Assert.Contains("10 beginbfchar", text, StringComparison.Ordinal);
        var expected = new Dictionary<int, string>(map);
        foreach (var code in emptyCodes)
        {
            expected[code] = string.Empty;
        }

        Assert.Equal(expected, ToUnicodeTestParser.Parse(cmap));
    }

    /// <summary>
    ///     Proves that codes without text that are invalid, or that also have a text, are rejected.
    /// </summary>
    [Fact]
    public void ToUnicodeCMapWriter_Write_InvalidEmptyCodes_Throw()
    {
        // Arrange: a map with one code
        var map = new Dictionary<int, string> { [1] = "a" };

        // Act / Assert: codes outside 16 bits, and a code with both a text and no text
        Assert.Throws<ArgumentOutOfRangeException>(() => ToUnicodeCMapWriter.Write(map, [-1]));
        Assert.Throws<ArgumentOutOfRangeException>(() => ToUnicodeCMapWriter.Write(map, [0x10000]));
        Assert.Throws<ArgumentException>(() => ToUnicodeCMapWriter.Write(map, [2, 1]));

        // Act / Assert: no codes and null are the same as none
        Assert.Equal(ToUnicodeCMapWriter.Write(map), ToUnicodeCMapWriter.Write(map, []));
        Assert.Equal(ToUnicodeCMapWriter.Write(map), ToUnicodeCMapWriter.Write(map, null));
    }

    /// <summary>
    ///     Proves that the same map always gives the same bytes.
    /// </summary>
    [Fact]
    public void ToUnicodeCMapWriter_Write_SameMap_IdenticalOutput()
    {
        // Arrange: the same mappings inserted in two orders
        var first = new Dictionary<int, string> { [1] = "a", [2] = "b", [3] = "c" };
        var second = new Dictionary<int, string> { [3] = "c", [1] = "a", [2] = "b" };

        // Act / Assert: identical bytes
        Assert.Equal(ToUnicodeCMapWriter.Write(first), ToUnicodeCMapWriter.Write(second));
    }

    /// <summary>
    ///     Proves that invalid maps are rejected.
    /// </summary>
    [Fact]
    public void ToUnicodeCMapWriter_Write_InvalidEntries_Throw()
    {
        // Act / Assert: null map, codes outside 16 bits, empty, null, or too long texts, and the longest valid text
        Assert.Throws<ArgumentNullException>(() => ToUnicodeCMapWriter.Write(null!));
        Assert.Throws<ArgumentOutOfRangeException>(() => ToUnicodeCMapWriter.Write(new Dictionary<int, string> { [-1] = "a" }));
        Assert.Throws<ArgumentOutOfRangeException>(() => ToUnicodeCMapWriter.Write(new Dictionary<int, string> { [0x10000] = "a" }));
        Assert.Throws<ArgumentException>(() => ToUnicodeCMapWriter.Write(new Dictionary<int, string> { [1] = string.Empty }));
        Assert.Throws<ArgumentException>(() => ToUnicodeCMapWriter.Write(new Dictionary<int, string> { [1] = null! }));
        Assert.Throws<ArgumentException>(() => ToUnicodeCMapWriter.Write(new Dictionary<int, string> { [1] = new string('a', 257) }));
        var longest = Encoding.ASCII.GetString(ToUnicodeCMapWriter.Write(new Dictionary<int, string> { [1] = new string('a', 256) }));
        Assert.Contains("<0001> <" + string.Concat(Enumerable.Repeat("0061", 256)) + ">", longest, StringComparison.Ordinal);
    }
}
