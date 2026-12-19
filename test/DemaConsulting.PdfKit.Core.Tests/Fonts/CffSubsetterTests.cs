using DemaConsulting.PdfKit.Core.Tests.TestSupport;
using DemaConsulting.PdfKit.Fonts;
using static DemaConsulting.PdfKit.Core.Tests.TestSupport.CffTestBuilder;

namespace DemaConsulting.PdfKit.Core.Tests.Fonts;

/// <summary>
///     Unit tests for the CffSubsetter unit (<see cref="CffSubsetter"/>, <see cref="CffCharStringScanner"/>, and
///     <see cref="CffWriter"/>).
/// </summary>
/// <remarks>
///     <para>
///         The inputs are bare CFF programs built byte by byte with <see cref="CffTestBuilder"/> and the Source Sans 3
///         font. Every program the unit writes is checked with the independent <see cref="CffTestReader"/>, which
///         shares no code with the library, and read back with <see cref="CffFontReader"/>, a documented dependency.
///         Nothing is mocked.
///     </para>
///     <para>
///         The sample font has nine glyphs: 0 <c>.notdef</c>; 1 (A) calls local subroutine 0, which calls global
///         subroutine 0; 2 (acute) calls local subroutine 2; 3 declares four stems with a hint mask whose byte equals
///         the <c>callsubr</c> operator and calls local subroutine 3; 4 (Aacute) is the four-argument <c>endchar</c>
///         of A and acute; 5 and 6 call global subroutines 1 and 2; 7 holds every number encoding; 8 computes the
///         numbers of local subroutines 2 and 3. There are four global and five local subroutines.
///     </para>
/// </remarks>
public class CffSubsetterTests
{
    /// <summary>
    ///     The global subroutines of the sample font.
    /// </summary>
    private static readonly byte[][] SampleGlobalSubrs =
    [
        [139, 139, RMoveTo, Return],
        [140, 140, RMoveTo, Return],
        [141, 141, RMoveTo, Return],
        [142, 142, RMoveTo, Return],
    ];

    /// <summary>
    ///     The local subroutines of the sample font.
    /// </summary>
    private static readonly byte[][] SampleLocalSubrs =
    [
        [.. Call(0, 4, global: true), Return],
        [143, 143, RMoveTo, Return],
        [145, 145, RMoveTo, Return],
        [146, 146, RMoveTo, Return],
        [147, 147, RMoveTo, Return],
    ];

    /// <summary>
    ///     The charstrings of the sample font.
    /// </summary>
    private static readonly byte[][] SampleCharStrings =
    [
        [EndChar],
        [.. Call(0, 5), EndChar],
        [.. Call(2, 5), EndChar],
        [139, 139, 139, 139, HStemHm, 139, 139, 139, 139, HintMask, CallSubr, .. Call(3, 5), EndChar],
        [139, 139, .. Number(65), .. Number(194), EndChar],
        [.. Call(1, 4, global: true), EndChar],
        [.. Call(2, 4, global: true), EndChar],
        [28, 1, 0, 255, 0, 0, 128, 0, RMoveTo, 255, 0, 2, 0, 0, EndChar],
        [.. Number(-100), .. Number(-5), 12, 10, CallSubr, .. Number(-90), .. Number(14), 12, 11, CallSubr, EndChar],
    ];

    /// <summary>
    ///     The names of glyphs 1 to 8 of the sample font.
    /// </summary>
    private static readonly string[] SampleNames = ["A", "acute", "B", "Aacute", "C", "D", "E", "F"];

    /// <summary>
    ///     Proves that a subset keeps the charstrings of the used glyphs and .notdef at their IDs, replaces the others
    ///     with a lone endchar, and ends at the highest kept glyph.
    /// </summary>
    [Fact]
    public void CffSubsetter_Subset_UsedGlyphs_KeepsOnlyThoseCharStrings()
    {
        // Act: subset glyph 5 only
        var subset = CffTestReader.Parse(CffSubsetter.Subset(Sample(), [5], "ABCDEF+Synthetic"));

        // Assert: glyphs 0 and 5 hold their original bytes, 1 to 4 are a lone endchar, and nothing follows glyph 5
        Assert.Equal(6, subset.CharStrings.Length);
        Assert.Equal(SampleCharStrings[0], subset.CharStrings[0]);
        Assert.Equal(SampleCharStrings[5], subset.CharStrings[5]);
        Assert.All(subset.CharStrings[1..5], charString => Assert.Equal([EndChar], charString));
    }

    /// <summary>
    ///     Proves that an empty glyph set gives a subset of .notdef alone, which the reader reads as one glyph.
    /// </summary>
    [Fact]
    public void CffSubsetter_Subset_EmptyGlyphSet_KeepsNotdefOnly()
    {
        // Act: subset no glyphs
        var data = CffSubsetter.Subset(Sample(), [], "ABCDEF+Synthetic");
        var subset = CffTestReader.Parse(data);

        // Assert: one glyph, a one-entry charset, and a program the reader accepts
        Assert.Equal([SampleCharStrings[0]], subset.CharStrings);
        Assert.Equal([0], subset.Charset);
        var reader = Read(data);
        Assert.Equal(1, reader.GlyphCount);
    }

    /// <summary>
    ///     Proves that the same glyph set, in another order and with duplicates, gives identical bytes.
    /// </summary>
    [Fact]
    public void CffSubsetter_Subset_SameGlyphs_IdenticalOutput()
    {
        // Act: subset the same three glyphs twice
        var first = CffSubsetter.Subset(Sample(), [1, 2, 3], "ABCDEF+Synthetic");
        var second = CffSubsetter.Subset(Sample(), [3, 1, 1, 2], "ABCDEF+Synthetic");

        // Assert: the bytes are identical
        Assert.Equal(first, second);
    }

    /// <summary>
    ///     Proves that invalid arguments are rejected: null arguments and glyph IDs outside the font.
    /// </summary>
    [Fact]
    public void CffSubsetter_Subset_InvalidArguments_Throw()
    {
        // Arrange: the sample font has nine glyphs
        var sample = Sample();

        // Act / Assert: each invalid argument
        Assert.Throws<ArgumentNullException>(() => CffSubsetter.Subset(sample, null!, "Name"));
        Assert.Throws<ArgumentNullException>(() => CffSubsetter.Subset(sample, [], null!));
        Assert.Throws<ArgumentOutOfRangeException>(() => CffSubsetter.Subset(sample, [9], "Name"));
        Assert.Throws<ArgumentOutOfRangeException>(() => CffSubsetter.Subset(sample, [1, -1], "Name"));
    }

    /// <summary>
    ///     Proves that a subset is a CID-keyed program: the Adobe-Identity-0 ROS, one Font DICT with the Private DICT,
    ///     an FDSelect that selects it, an identity charset, the kept identification strings, the font box, and the
    ///     given name, and that the reader reads it as CID-keyed with CIDs equal to glyph IDs.
    /// </summary>
    [Fact]
    public void CffSubsetter_Subset_Output_CidKeyedStructure()
    {
        // Act: subset glyphs 1 and 2 under a tagged name
        var data = CffSubsetter.Subset(Sample(), [1, 2], "ABCDEF+Synthetic");
        var subset = CffTestReader.Parse(data);

        // Assert: the name, the ROS, the strings, and the entries the Top DICT keeps or drops
        Assert.Equal("ABCDEF+Synthetic", subset.Name);
        Assert.True(subset.IsCidKeyed);
        Assert.Equal([391, 392, 0], subset.TopDict[1230]);
        Assert.Equal(["Adobe", "Identity", "Test notice"], subset.Strings);
        Assert.Equal(393, subset.TopDict[1][0]);
        Assert.Equal([-10, -20, 1000, 900], subset.TopDict[5]);
        Assert.Equal(3, subset.TopDict[1234][0]);
        Assert.False(subset.TopDict.ContainsKey(16));
        Assert.False(subset.TopDict.ContainsKey(18));

        // Assert: CIDs equal glyph IDs, and every glyph uses Font DICT 0
        Assert.Equal([0, 1, 2], subset.Charset);
        Assert.Equal([0, 0, 0], subset.FdSelect);

        // Assert: the Private DICT keeps the widths and locates the local subroutines
        Assert.Equal(500, subset.Private![20][0]);
        Assert.Equal(600, subset.Private[21][0]);
        Assert.Equal(3, subset.LocalSubrs.Length);

        // Assert: the reader reads the program as CID-keyed, with every CID selecting the glyph of the same number
        var reader = Read(data);
        Assert.True(reader.IsCidKeyed);
        Assert.Equal("ABCDEF+Synthetic", reader.FontName);
        Assert.Equal(3, reader.GlyphCount);
        Assert.Equal([0, 1, 2], Enumerable.Range(0, 3).Select(reader.GetGlyphIdForCid));
    }

    /// <summary>
    ///     Proves that a program without a Private DICT or subroutines is subset into a program without local
    ///     subroutines and with an empty Private DICT.
    /// </summary>
    [Fact]
    public void CffSubsetter_Subset_NoPrivateDict_WritesEmptyPrivateDict()
    {
        // Act: subset glyph 1 of the minimal synthetic program
        var data = CffSubsetter.Subset(SyntheticFontBuilder.Cff(3), [1], "Name");
        var subset = CffTestReader.Parse(data);

        // Assert: two glyphs, no subroutines, an empty Private DICT, and no kept strings
        Assert.Equal(2, subset.CharStrings.Length);
        Assert.Empty(subset.GlobalSubrs);
        Assert.Empty(subset.LocalSubrs);
        Assert.Empty(subset.Private!);
        Assert.Equal(["Adobe", "Identity"], subset.Strings);
    }

    /// <summary>
    ///     Proves that only the subroutines the kept charstrings reach, directly or through other subroutines, are
    ///     kept; unreached ones become a lone return and trailing unreached ones are removed.
    /// </summary>
    [Fact]
    public void CffSubsetter_Subset_Subroutines_KeepsReachableOnly()
    {
        // Act: subset glyphs 1 (local 0, global 0), 2 (local 2), and 3 (local 3)
        var subset = CffTestReader.Parse(CffSubsetter.Subset(Sample(), [1, 2, 3], "ABCDEF+Synthetic"));

        // Assert: local subroutines 0, 2, and 3 are kept, 1 is a return, and 4 (trailing) is removed
        Assert.Equal([SampleLocalSubrs[0], [Return], SampleLocalSubrs[2], SampleLocalSubrs[3]], subset.LocalSubrs);

        // Assert: global subroutine 0 is kept; the unreached 1 to 3 are removed as trailing
        Assert.Equal([SampleGlobalSubrs[0]], subset.GlobalSubrs);

        // Act: subset glyph 5, which calls global subroutine 1 directly
        var global = CffTestReader.Parse(CffSubsetter.Subset(Sample(), [5], "ABCDEF+Synthetic"));

        // Assert: global 0 (unreached) is a return in front of the kept global 1, and there are no local subroutines
        Assert.Equal([[Return], SampleGlobalSubrs[1]], global.GlobalSubrs);
        Assert.Empty(global.LocalSubrs);
        Assert.False(global.Private!.ContainsKey(19));
    }

    /// <summary>
    ///     Proves that the mask bytes of hintmask and the numbers of every encoding are skipped, and that the
    ///     subroutine numbers computed with add, sub, and the other tracked operators are followed.
    /// </summary>
    [Fact]
    public void CffSubsetter_Subset_HintMaskAndComputedNumbers_FollowsSubroutines()
    {
        // Act: subset glyph 3 (mask byte 10 equals the callsubr operator), glyph 7 (every number form), and glyph 8
        var masked = CffTestReader.Parse(CffSubsetter.Subset(Sample(), [3], "ABCDEF+Synthetic"));
        var numbers = CffTestReader.Parse(CffSubsetter.Subset(Sample(), [7], "ABCDEF+Synthetic"));
        var computed = CffTestReader.Parse(CffSubsetter.Subset(Sample(), [8], "ABCDEF+Synthetic"));

        // Assert: glyph 3 reaches only local subroutine 3, as the mask byte is not an operator
        Assert.Equal([[Return], [Return], [Return], SampleLocalSubrs[3]], masked.LocalSubrs);

        // Assert: glyph 7 reaches no subroutine
        Assert.Empty(numbers.LocalSubrs);
        Assert.Empty(numbers.GlobalSubrs);
        Assert.Equal(SampleCharStrings[7], numbers.CharStrings[7]);

        // Assert: glyph 8 computes the numbers of local subroutines 2 and 3 (−100 + −5 and −90 − 14)
        Assert.Equal([[Return], [Return], SampleLocalSubrs[2], SampleLocalSubrs[3]], computed.LocalSubrs);
    }

    /// <summary>
    ///     Proves that the stack operators dup, exch, neg, and the untracked ones that only change the stack depth
    ///     are followed.
    /// </summary>
    [Fact]
    public void CffSubsetter_Subset_StackOperators_FollowsSubroutines()
    {
        // Arrange: glyph 1 computes local subroutine 1 with neg, dup, drop, and exch around an untracked mul
        var charStrings = new[]
        {
            SampleCharStrings[0],
            (byte[])[.. Number(106), 12, 14, 12, 27, 12, 18, CallSubr, .. Number(3), .. Number(-106), 12, 28, 12, 18, .. Number(3), .. Number(4), 12, 24, 12, 18, CallSubr, .. Number(1), .. Number(2), 12, 3, 12, 18, .. Number(5), 12, 35, EndChar],
        };
        var data = Build(charStrings, localSubrs: SampleLocalSubrs);

        // Act: subset glyph 1
        var subset = CffTestReader.Parse(CffSubsetter.Subset(data, [1], "Name"));

        // Assert: neg gives −106 (local subroutine 1), and exch then drop leaves −106 again
        Assert.Equal([[Return], SampleLocalSubrs[1]], subset.LocalSubrs);
    }

    /// <summary>
    ///     Proves that the glyphs an accented glyph is composed of (the four-argument endchar) are kept with the
    ///     subroutines they reach.
    /// </summary>
    [Fact]
    public void CffSubsetter_Subset_AccentedGlyph_KeepsComponents()
    {
        // Act: subset only glyph 4, the endchar of A and acute
        var subset = CffTestReader.Parse(CffSubsetter.Subset(Sample(), [4], "ABCDEF+Synthetic"));

        // Assert: A, acute, and Aacute are kept; B is a lone endchar
        Assert.Equal(5, subset.CharStrings.Length);
        Assert.Equal(SampleCharStrings[1], subset.CharStrings[1]);
        Assert.Equal(SampleCharStrings[2], subset.CharStrings[2]);
        Assert.Equal([EndChar], subset.CharStrings[3]);
        Assert.Equal(SampleCharStrings[4], subset.CharStrings[4]);

        // Assert: the subroutines of the components are kept (local 0 and 2, and global 0 through local 0)
        Assert.Equal([SampleLocalSubrs[0], [Return], SampleLocalSubrs[2]], subset.LocalSubrs);
        Assert.Equal([SampleGlobalSubrs[0]], subset.GlobalSubrs);
    }

    /// <summary>
    ///     Proves that trailing unused subroutines are removed only down to the bias class of the original count, so
    ///     the numbers in the kept charstrings stay valid.
    /// </summary>
    [Fact]
    public void CffSubsetter_Subset_LargeSubroutineCount_KeepsBiasClass()
    {
        // Arrange: 1300 local subroutines (bias 1131); glyph 1 calls number 5, glyph 2 number 1250
        byte[][] subrs = [.. Enumerable.Range(0, 1300).Select(index => index is 5 or 1250 ? (byte[])[139, 139, RMoveTo, Return] : [Return])];
        var data = Build([SampleCharStrings[0], [.. Call(5, 1300), EndChar], [.. Call(1250, 1300), EndChar]], localSubrs: subrs);

        // Act: subset each glyph
        var low = CffTestReader.Parse(CffSubsetter.Subset(data, [1], "Name"));
        var high = CffTestReader.Parse(CffSubsetter.Subset(data, [2], "Name"));

        // Assert: the low call keeps 1240 subroutines (the floor of the class), the high one 1251
        Assert.Equal(1240, low.LocalSubrs.Length);
        Assert.Equal(subrs[5], low.LocalSubrs[5]);
        Assert.Equal(1251, high.LocalSubrs.Length);
        Assert.Equal(subrs[1250], high.LocalSubrs[1250]);
        Assert.Equal([Return], high.LocalSubrs[1249]);
    }

    /// <summary>
    ///     Proves that malformed input and charstrings the scanner cannot follow are reported with
    ///     PdfFormatException, so the caller can embed the font whole.
    /// </summary>
    [Fact]
    public void CffSubsetter_Subset_MalformedInput_ThrowsPdfFormatException()
    {
        // Arrange: damaged programs
        var sample = Sample();
        var cff2 = Sample();
        cff2[0] = 2;
        var cidKeyed = SyntheticFontBuilder.CffProgram(3, cidKeyed: true);

        // Act / Assert: each is rejected
        Assert.Throws<PdfFormatException>(() => CffSubsetter.Subset(sample.AsMemory(..^5), [1], "Name"));
        Assert.Throws<PdfFormatException>(() => CffSubsetter.Subset(sample.AsMemory(..10), [1], "Name"));
        Assert.Throws<PdfFormatException>(() => CffSubsetter.Subset(cff2, [1], "Name"));
        Assert.Throws<PdfFormatException>(() => CffSubsetter.Subset(cidKeyed, [1], "Name"));
        Assert.Throws<PdfFormatException>(() => CffSubsetter.Subset(SyntheticFontBuilder.Cff(0), [0], "Name"));
    }

    /// <summary>
    ///     Proves that a present Private operator with a missing size, a Subrs operator with other than one operand,
    ///     and a Subrs offset that falls inside the Private DICT are reported with PdfFormatException instead of
    ///     being subset as if the data were valid.
    /// </summary>
    [Fact]
    public void CffSubsetter_Subset_MalformedPrivateDict_ThrowsPdfFormatException()
    {
        // Arrange: a missing Private size, two Subrs operands, and Subrs offsets inside the Private DICT
        var missingSize = Build(SampleCharStrings, SampleGlobalSubrs, SampleLocalSubrs, omitPrivateSize: true);
        var extraOperand = Build(SampleCharStrings, SampleGlobalSubrs, SampleLocalSubrs, extraSubrsOperand: true);
        var insideZero = Build(SampleCharStrings, SampleGlobalSubrs, SampleLocalSubrs, subrsOffset: 0);
        var insideEnd = Build(SampleCharStrings, SampleGlobalSubrs, SampleLocalSubrs, subrsOffset: 10);

        // Act / Assert: each is rejected
        Assert.Throws<PdfFormatException>(() => CffSubsetter.Subset(missingSize, [1], "Name"));
        Assert.Throws<PdfFormatException>(() => CffSubsetter.Subset(extraOperand, [1], "Name"));
        Assert.Throws<PdfFormatException>(() => CffSubsetter.Subset(insideZero, [1], "Name"));
        Assert.Throws<PdfFormatException>(() => CffSubsetter.Subset(insideEnd, [1], "Name"));
        Assert.NotEmpty(CffSubsetter.Subset(Sample(), [1], "Name"));
    }

    /// <summary>
    ///     Proves that each charstring the scanner cannot follow safely is reported with PdfFormatException.
    /// </summary>
    [Fact]
    public void CffSubsetter_Subset_DamagedCharStrings_ThrowPdfFormatException()
    {
        // Arrange: charstrings with a reserved operator, a computed or missing subroutine number, a subroutine that
        // recurses, truncated operands, an unsupported escaped operator, a stack that is too deep, and an unknown component
        byte[][] charStrings =
        [
            [0, EndChar],
            [.. Number(1), .. Number(2), 12, 24, CallSubr, EndChar],
            [.. Call(9, 5), EndChar],
            [CallSubr, EndChar],
            [.. Call(4, 5), EndChar],
            [139, 139, HintMask],
            [28, 1],
            [12],
            [12, 30, EndChar],
            [.. Enumerable.Repeat((byte)139, 100), EndChar],
            [139, 139, .. Number(90), .. Number(91), EndChar],
            [12, 24, EndChar],
            [139, 139, .. Number(65), 255, 0, 0, 128, 0, EndChar],
            [12, 10, EndChar],
            [139, 139, RMoveTo],
            [Return],
            [.. Call(0, 5)],
        ];
        byte[][] localSubrs = [[Return], [Return], [Return], [Return], [.. Call(4, 5), Return]];
        var data = Build([SampleCharStrings[0], .. charStrings], localSubrs: localSubrs, charsetSids: [.. Enumerable.Range(1, charStrings.Length).Select(index => 33 + index)]);

        // Act / Assert: subsetting each charstring alone throws
        for (var glyph = 1; glyph <= charStrings.Length; glyph++)
        {
            var current = glyph;
            Assert.Throws<PdfFormatException>(() => CffSubsetter.Subset(data, [current], "Name"));
        }
    }

    /// <summary>
    ///     Proves that <c>endchar</c> takes 0, 1, 4, or 5 operands: a charstring ending with 2 or 3 operands is
    ///     malformed and rejected (so the font is embedded whole), while the valid counts are subset.
    /// </summary>
    [Fact]
    public void CffSubsetter_Subset_EndCharOperandCount_OnlyValidCountsAccepted()
    {
        // Arrange: glyphs 1 and 2 end with two and three operands, glyphs 3 and 4 with none and with a width only
        byte[][] charStrings =
        [
            SampleCharStrings[0],
            [139, 139, EndChar],
            [139, 139, 139, EndChar],
            [EndChar],
            [139, EndChar],
        ];
        var data = Build(charStrings);

        // Act / Assert: the malformed ones throw, the valid ones keep their bytes
        Assert.Throws<PdfFormatException>(() => CffSubsetter.Subset(data, [1], "Name"));
        Assert.Throws<PdfFormatException>(() => CffSubsetter.Subset(data, [2], "Name"));
        var subset = CffTestReader.Parse(CffSubsetter.Subset(data, [3, 4], "Name"));
        Assert.Equal(charStrings[3], subset.CharStrings[3]);
        Assert.Equal(charStrings[4], subset.CharStrings[4]);
    }

    /// <summary>
    ///     Proves that a glyph may end with <c>endchar</c> inside a (nested) subroutine, as the Type 2 charstring
    ///     specification allows, while a top-level charstring that runs out of data or returns without an
    ///     <c>endchar</c> is rejected.
    /// </summary>
    [Fact]
    public void CffSubsetter_Subset_EndCharInSubroutine_IsAcceptedAndTruncationRejected()
    {
        // Arrange: local subroutine 0 ends the glyph; subroutine 1 calls it and runs out of data; glyph 1 calls
        // subroutine 1 directly, glyph 2 through a global subroutine; glyph 3 never ends
        byte[][] localSubrs = [[139, 139, RMoveTo, EndChar], [.. Call(0, 2)]];
        byte[][] globalSubrs = [[.. Call(1, 2)]];
        byte[][] charStrings =
        [
            SampleCharStrings[0],
            [.. Call(1, 2)],
            [.. Call(0, 1, global: true)],
            [139, 139, RMoveTo],
        ];
        var data = Build(charStrings, globalSubrs, localSubrs);

        // Act
        var subset = CffTestReader.Parse(CffSubsetter.Subset(data, [1, 2], "Name"));

        // Assert: the glyphs and the subroutines they reach are kept; glyph 3 never ends, subroutine 1 runs on
        Assert.Equal(charStrings[1], subset.CharStrings[1]);
        Assert.Equal(charStrings[2], subset.CharStrings[2]);
        Assert.Equal(localSubrs, subset.LocalSubrs);
        Assert.Throws<PdfFormatException>(() => CffSubsetter.Subset(data, [3], "Name"));
    }

    /// <summary>
    ///     Proves that charstrings whose subroutine calls fan out beyond the step budget are rejected, so a hostile
    ///     font cannot make saving run for long.
    /// </summary>
    [Fact]
    public void CffSubsetter_Subset_ExponentialCalls_ThrowsPdfFormatException()
    {
        // Arrange: ten levels of subroutines, each calling the next three times, called by 30 glyphs
        byte[][] subrs =
        [
            .. Enumerable.Range(0, 9).Select(level => (byte[])[.. Call(level + 1, 10), .. Call(level + 1, 10), .. Call(level + 1, 10), Return]),
            [139, 139, RMoveTo, Return],
        ];
        byte[][] charStrings = [SampleCharStrings[0], .. Enumerable.Repeat((byte[])[.. Call(0, 10), EndChar], 30)];
        var data = Build(charStrings, localSubrs: subrs);

        // Act / Assert: all glyphs together exceed the budget; one glyph does not
        var exception = Assert.Throws<PdfFormatException>(() => CffSubsetter.Subset(data, [.. Enumerable.Range(1, 30)], "Name"));
        Assert.Contains("too many steps", exception.Message, StringComparison.Ordinal);
        Assert.NotEmpty(CffSubsetter.Subset(data, [1], "Name"));
    }

    /// <summary>
    ///     Proves that a subset of Source Sans 3 holds the unchanged charstrings of the used glyphs and the
    ///     font's Private DICT values, identification strings, and font box, reads back through the reader as a
    ///     CID-keyed program, and is a small fraction of the whole CFF table.
    /// </summary>
    [Fact]
    public void CffSubsetter_Subset_SourceSans3_KeepsUsedGlyphsAndShrinks()
    {
        // Arrange: the CFF table of Source Sans 3 and the glyphs of a line of text
        var whole = SfntTestReader.Parse(FontFixtures.SourceSans3()).GetTable("CFF ");
        var original = CffTestReader.Parse(whole);
        var font = PdfEmbeddedFont.Load(FontFixtures.SourceSans3());
        var used = "Hello, World \u00C4\u00E9".Select(character => font.TryGetGlyphId(character, out var glyph) ? glyph : 0).ToArray();

        // Act: subset the glyphs
        var data = CffSubsetter.Subset(whole, used, "ABCDEF+SourceSans3-Regular");
        var subset = CffTestReader.Parse(data);

        // Assert: used glyphs keep their bytes, the others are a lone endchar, and the program is a fraction of the whole
        var highest = used.Max();
        Assert.Equal(highest + 1, subset.CharStrings.Length);
        foreach (var glyph in used.Distinct())
        {
            Assert.Equal(original.CharStrings[glyph], subset.CharStrings[glyph]);
        }

        Assert.Equal([EndChar], subset.CharStrings[Enumerable.Range(1, highest).First(glyph => !used.Contains(glyph))]);
        Assert.True(data.Length * 10 < whole.Length, $"The subset is {data.Length} bytes, the whole table {whole.Length}.");

        // Assert: widths (the Private DICT's), the font box, and the identification strings are unchanged
        foreach (var key in original.Private!.Keys.Where(key => key != 19))
        {
            Assert.Equal(original.Private[key], subset.Private![key]);
        }

        Assert.Equal(original.TopDict[5], subset.TopDict[5]);
        foreach (var key in new[] { 0, 1, 2, 3, 4, 1200 }.Where(original.TopDict.ContainsKey))
        {
            Assert.Equal(StringOf(original, (int)original.TopDict[key][0]), StringOf(subset, (int)subset.TopDict[key][0]));
        }

        // Assert: the subroutines the glyphs call are kept unchanged at their numbers
        Assert.True(subset.LocalSubrs.Length <= original.LocalSubrs.Length);
        for (var index = 0; index < subset.LocalSubrs.Length; index++)
        {
            Assert.True(subset.LocalSubrs[index].SequenceEqual(original.LocalSubrs[index]) || subset.LocalSubrs[index].SequenceEqual([Return]));
        }

        // Assert: the reader reads a CID-keyed program with CID i at glyph i
        var reader = Read(data);
        Assert.True(reader.IsCidKeyed);
        Assert.Equal(highest + 1, reader.GlyphCount);
        Assert.All(used, glyph => Assert.Equal(glyph, reader.GetGlyphIdForCid(glyph)));
    }

    /// <summary>
    ///     Proves that every charstring of Source Sans 3 can be followed, by subsetting every glyph, which keeps every
    ///     charstring unchanged.
    /// </summary>
    [Fact]
    public void CffSubsetter_Subset_SourceSans3AllGlyphs_ScansEveryCharString()
    {
        // Arrange: the whole CFF table
        var whole = SfntTestReader.Parse(FontFixtures.SourceSans3()).GetTable("CFF ");
        var original = CffTestReader.Parse(whole);

        // Act: subset every glyph
        var subset = CffTestReader.Parse(CffSubsetter.Subset(whole, Enumerable.Range(0, original.CharStrings.Length).ToArray(), "ABCDEF+SourceSans3-Regular"));

        // Assert: every charstring is unchanged and every subroutine count is at most the original's
        Assert.Equal(original.CharStrings, subset.CharStrings);
        Assert.True(subset.GlobalSubrs.Length <= original.GlobalSubrs.Length);
        Assert.True(subset.LocalSubrs.Length <= original.LocalSubrs.Length);
    }

    /// <summary>
    ///     Proves that INDEXes use the smallest offset size that fits, that an empty INDEX is only its count, and
    ///     that too many entries are rejected.
    /// </summary>
    [Fact]
    public void CffWriter_WriteIndex_Sizes_UseSmallestOffsetSize()
    {
        // Act: INDEXes of 1, 2, and 3 byte offsets, and an empty one
        var empty = CffWriter.WriteIndex([]);
        var small = CffWriter.WriteIndex([[1, 2, 3]]);
        var medium = CffWriter.WriteIndex([new byte[300]]);
        var large = CffWriter.WriteIndex([new byte[70000]]);

        // Assert: the count, offset size, offsets, and data of each
        Assert.Equal([0, 0], empty);
        Assert.Equal([0, 1, 1, 1, 4, 1, 2, 3], small);
        Assert.Equal([0, 1, 2, 0, 1, 1, 45], medium[..7]);
        Assert.Equal(307, medium.Length);
        Assert.Equal([0, 1, 3, 0, 0, 1, 1, 17, 113], large[..9]);
        Assert.Throws<ArgumentException>(() => CffWriter.WriteIndex(new byte[65536][]));
        Assert.Throws<ArgumentNullException>(() => CffWriter.WriteIndex(null!));
    }

    /// <summary>
    ///     Proves that a DICT is split into entries of operands and operator, with every operand form, and that a
    ///     reserved byte, a truncated operand or operator, and trailing operands are rejected.
    /// </summary>
    [Fact]
    public void CffWriter_SplitDict_OperandForms_SplitsEntriesAndRejectsMalformed()
    {
        // Arrange: a DICT of a one-byte, two-byte, 28, 29, and real operand, an escaped operator, and an operator
        byte[] dict = [139, 15, 247, 0, 28, 1, 0, 29, 0, 0, 1, 0, 30, 0x0A, 0x14, 0x5F, 12, 7, 0x8C, 21];

        // Act: split it
        var entries = CffWriter.SplitDict(dict);

        // Assert: operators 15, 1207, and 21 with the ranges of their operands
        Assert.Equal([15, 1207, 21], entries.Select(entry => entry.Key));
        Assert.Equal((0, 2), (entries[0].Start, entries[0].End));
        Assert.Equal((2, 18), (entries[1].Start, entries[1].End));
        Assert.Equal((18, dict.Length), (entries[2].Start, entries[2].End));

        // Assert: damaged DICTs are rejected
        Assert.Throws<PdfFormatException>(() => CffWriter.SplitDict([22, 15]));
        Assert.Throws<PdfFormatException>(() => CffWriter.SplitDict([28, 1]));
        Assert.Throws<PdfFormatException>(() => CffWriter.SplitDict([30, 0x12]));
        Assert.Throws<PdfFormatException>(() => CffWriter.SplitDict([139, 12]));
        Assert.Throws<PdfFormatException>(() => CffWriter.SplitDict([139]));
        Assert.Throws<PdfFormatException>(() => CffWriter.SplitDict([247]));
    }

    /// <summary>
    ///     Proves that the ROS is the first operator of the Top DICT (Adobe TN5176 requires it first in a CID-keyed
    ///     program) and that its operands use the compact two-, two-, and one-byte form that veraPDF's fast path
    ///     recognizes, so that the ROS operator sits at bytes 5 and 6 of the Top DICT.
    /// </summary>
    [Fact]
    public void CffSubsetter_Subset_Output_RosIsFirstTopDictOperator()
    {
        // Act: subset glyphs 1 and 2 and split the raw Top DICT
        var subset = CffTestReader.Parse(CffSubsetter.Subset(Sample(), [1, 2], "ABCDEF+Synthetic"));
        var topDict = subset.TopDictBytes;
        var entries = CffWriter.SplitDict(topDict);

        // Assert: the first operator is ROS, with the Adobe-Identity-0 operands in the compact form
        Assert.Equal(CffWriter.EscapedKeyBase + 30, entries[0].Key);
        Assert.Equal(0, entries[0].Start);
        Assert.Equal([248, 27, 248, 28, 139, 12, 30], topDict[..7]);

        // Assert: ROS appears only once, and the rest of the Top DICT is unchanged in content
        Assert.Single(entries, entry => entry.Key == CffWriter.EscapedKeyBase + 30);
        Assert.Equal([391, 392, 0], subset.TopDict[1230]);
        Assert.Equal(3, subset.TopDict[1234][0]);
    }

    /// <summary>
    ///     Proves that a program with the ROS in a later position of the Top DICT, as some real-world files write it,
    ///     is still read as CID-keyed by the reader.
    /// </summary>
    [Fact]
    public void CffFontReader_Read_RosNotFirst_StillCidKeyed()
    {
        // Arrange: a subset whose Top DICT is rewritten with the ROS entry moved to the end
        var data = CffSubsetter.Subset(Sample(), [1, 2], "ABCDEF+Synthetic");
        var reordered = MoveRosToEnd(data);

        // Act: read the reordered program
        var reader = Read(reordered);

        // Assert: the reader still reads it as CID-keyed with the same glyphs
        Assert.Equal(3, reader.GlyphCount);
        Assert.True(reader.IsCidKeyed);
        Assert.Equal([0, 1, 2], Enumerable.Range(0, 3).Select(reader.GetGlyphIdForCid));
    }

    /// <summary>
    ///     Proves that integers are written in the shortest form that holds them.
    /// </summary>
    [Fact]
    public void CffWriter_AppendCompactInteger_Ranges_UseShortestForm()
    {
        // Act: write one value of each form
        var dict = new List<byte>();
        foreach (var value in new[] { 0, -107, 107, 108, 1131, -108, -1131, 1132, -1132 })
        {
            CffWriter.AppendCompactInteger(dict, value);
        }

        // Assert: one byte, one byte, one byte, two, two, two, two, then five-byte forms
        Assert.Equal(
            [
                139, 32, 246, 247, 0, 250, 255, 251, 0, 254, 255,
                29, 0, 0, 4, 108, 29, 255, 255, 251, 148,
            ],
            dict);
    }

    /// <summary>
    ///     Builds a copy of a program whose Top DICT has its ROS entry moved to the end; the Top DICT keeps its length.
    /// </summary>
    /// <param name="data">A program written by the subsetter.</param>
    /// <returns>The program bytes.</returns>
    private static byte[] MoveRosToEnd(byte[] data)
    {
        // The Name INDEX has one entry and is followed by the Top DICT INDEX, which has one entry
        var nameStart = (int)data[2];
        var nameOffsetSize = data[nameStart + 2];
        var nameEnd = nameStart + 3 + (2 * nameOffsetSize) + ReadOffset(data, nameStart + 3 + nameOffsetSize, nameOffsetSize) - 1;
        var offsetSize = data[nameEnd + 2];
        var dictStart = nameEnd + 3 + (2 * offsetSize);
        var dictLength = ReadOffset(data, nameEnd + 3 + offsetSize, offsetSize) - 1;
        var topDict = data[dictStart..(dictStart + dictLength)];
        var entries = CffWriter.SplitDict(topDict);
        var ros = entries.Single(entry => entry.Key == CffWriter.EscapedKeyBase + 30);
        byte[] reordered = [.. topDict[..ros.Start], .. topDict[ros.End..], .. topDict[ros.Start..ros.End]];
        var result = (byte[])data.Clone();
        reordered.CopyTo(result, dictStart);
        return result;
    }

    /// <summary>
    ///     Reads a big-endian offset.
    /// </summary>
    /// <param name="data">The bytes.</param>
    /// <param name="position">The position of the offset.</param>
    /// <param name="size">The offset size.</param>
    /// <returns>The offset.</returns>
    private static int ReadOffset(byte[] data, int position, int size)
    {
        var value = 0;
        for (var index = 0; index < size; index++)
        {
            value = (value << 8) | data[position + index];
        }

        return value;
    }

    /// <summary>
    ///     Builds the sample font.
    /// </summary>
    /// <returns>The program bytes.</returns>
    private static byte[] Sample() =>
        Build(
            SampleCharStrings,
            SampleGlobalSubrs,
            SampleLocalSubrs,
            [.. SampleNames.Select(Sid)]);

    /// <summary>
    ///     Finds the string ID of a standard string.
    /// </summary>
    /// <param name="name">The string.</param>
    /// <returns>The SID.</returns>
    private static int Sid(string name) =>
        Enumerable.Range(0, CffStandardStrings.Count).First(sid => CffStandardStrings.Get(sid) == name);

    /// <summary>
    ///     Reads a program with the library's reader, which must not warn.
    /// </summary>
    /// <param name="data">The program.</param>
    /// <returns>The reader.</returns>
    private static CffFontReader Read(byte[] data)
    {
        var warnings = new List<string>();
        var reader = CffFontReader.Read(data, warnings);
        Assert.Empty(warnings);
        return Assert.IsType<CffFontReader>(reader);
    }

    /// <summary>
    ///     Gets the string a SID names.
    /// </summary>
    /// <param name="reader">The program the SID belongs to.</param>
    /// <param name="sid">The SID.</param>
    /// <returns>The string.</returns>
    private static string StringOf(CffTestReader reader, int sid) =>
        sid < CffStandardStrings.Count ? CffStandardStrings.Get(sid)! : reader.Strings[sid - CffStandardStrings.Count];
}
