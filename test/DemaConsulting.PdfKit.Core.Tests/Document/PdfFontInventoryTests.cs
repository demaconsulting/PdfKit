using System.Collections;
using DemaConsulting.PdfKit.Core.Tests.TestSupport;
using DemaConsulting.PdfKit.Objects;

namespace DemaConsulting.PdfKit.Core.Tests.Document;

/// <summary>
///     Unit tests for the PdfFontInventory unit: <see cref="PdfFontInventory"/>, <see cref="PdfFontInventoryItem"/>,
///     and <see cref="PdfFontInventoryOptions"/>, through <see cref="PdfFontInventory.Read"/>.
/// </summary>
/// <remarks>
///     Each test writes a whole PDF file in PDF syntax with <see cref="FontInventoryTestFile"/>, so every entry that
///     affects the inventory (font dictionaries, descriptors, resource dictionaries, forms, and appearances) is visible
///     in the test, and reads it through the public API.
/// </remarks>
public class PdfFontInventoryTests
{
    /// <summary>
    ///     Reads the inventory of a document with the test's cancellation token.
    /// </summary>
    /// <param name="document">The document.</param>
    /// <param name="options">The options, or null for the defaults.</param>
    /// <returns>The inventory.</returns>
    private static PdfFontInventory Read(PdfDocument document, PdfFontInventoryOptions? options = null) =>
        PdfFontInventory.Read(document, options, TestContext.Current.CancellationToken);

    /// <summary>
    ///     Gets the kind a font file test expects from the subtype of its font.
    /// </summary>
    /// <param name="subtype">The subtype without the slash.</param>
    /// <returns>The kind.</returns>
    private static PdfDocumentFontKind SimpleKind(string subtype) => subtype switch
    {
        "Type1" => PdfDocumentFontKind.Type1,
        "MMType1" => PdfDocumentFontKind.MMType1,
        _ => PdfDocumentFontKind.TrueType,
    };

    /// <summary>
    ///     Proves that a standard font, an embedded TrueType subset, and an embedded composite font are classified:
    ///     name, kind, embedding, subset tag, standard 14 membership, and object identity, and that the inventory is
    ///     not all embedded because of the standard font.
    /// </summary>
    [Fact]
    public void PdfFontInventory_Read_StandardSubsetAndCompositeFonts_Classified()
    {
        // Arrange: Helvetica without a font file, a subset TrueType with FontFile2, and a Type0 font whose CIDFont embeds
        using var document = new FontInventoryTestFile()
            .Page("/Resources << /Font << /F1 10 0 R /F2 11 0 R /F3 12 0 R >> >>")
            .Object(10, FontInventoryTestFile.Font("Type1", "Helvetica"))
            .Object(11, FontInventoryTestFile.Font("TrueType", "ABCDEF+OpenSans", "/FontDescriptor 20 0 R"))
            .Object(12, "<< /Type /Font /Subtype /Type0 /BaseFont /ABCDEF+Noto-Identity-H /Encoding /Identity-H /DescendantFonts [13 0 R] >>")
            .Object(13, "<< /Type /Font /Subtype /CIDFontType2 /BaseFont /ABCDEF+Noto /FontDescriptor 21 0 R >>")
            .Object(20, FontInventoryTestFile.Descriptor("ABCDEF+OpenSans", "/FontFile2 30 0 R"))
            .Object(21, FontInventoryTestFile.Descriptor("ABCDEF+Noto", "/FontFile2 30 0 R"))
            .Stream(30, string.Empty, "font program")
            .Open();

        // Act: read the inventory
        var fonts = Read(document);

        // Assert: three fonts in the order of the resource dictionary
        Assert.Equal(3, fonts.Count);
        Assert.Equal(["Helvetica", "ABCDEF+OpenSans", "ABCDEF+Noto-Identity-H"], fonts.Select(font => font.Name));
        Assert.Equal([PdfDocumentFontKind.Type1, PdfDocumentFontKind.TrueType, PdfDocumentFontKind.Type0CidFontType2], fonts.Select(font => font.Kind));
        Assert.Equal([false, true, true], fonts.Select(font => font.IsEmbedded));
        Assert.Equal([false, true, true], fonts.Select(font => font.IsSubset));
        Assert.Equal([true, false, false], fonts.Select(font => font.IsStandard14));
        Assert.Equal([new PdfObjectId(10, 0), new PdfObjectId(11, 0), new PdfObjectId(12, 0)], fonts.Select(font => font.ObjectId!.Value));
        Assert.Same(document.Resolve(new PdfReference(10, 0)), fonts[0].Dictionary);
        Assert.Equal([[0], [0], [0]], fonts.Select(font => font.PageIndexes.ToArray()));

        // Assert: the standard font makes the inventory not all embedded; nothing is reported
        Assert.False(fonts.AllEmbedded);
        Assert.False(fonts.IsTruncated);
        Assert.Empty(fonts.Issues);
        Assert.Equal("TrueType ABCDEF+OpenSans (embedded)", fonts[1].ToString());
        Assert.Equal("Type1 Helvetica (not embedded)", fonts[0].ToString());
    }

    /// <summary>
    ///     Proves that every font file entry marks a font embedded, whichever simple font kind has it, and that an entry
    ///     that does not resolve to a stream, or a descriptor without one, does not.
    /// </summary>
    /// <param name="subtype">The font subtype.</param>
    /// <param name="fileEntry">The descriptor's font file entry.</param>
    /// <param name="expected">Whether the font is embedded.</param>
    [Theory]
    [InlineData("Type1", "/FontFile 30 0 R", true)]
    [InlineData("MMType1", "/FontFile 30 0 R", true)]
    [InlineData("TrueType", "/FontFile2 30 0 R", true)]
    [InlineData("Type1", "/FontFile3 30 0 R", true)]
    [InlineData("TrueType", "/FontFile2 99 0 R", false)]
    [InlineData("TrueType", "/FontFile2 7", false)]
    [InlineData("Type1", "", false)]
    public void PdfFontInventory_Read_FontFileEntries_EmbeddedOnlyWithAStream(string subtype, string fileEntry, bool expected)
    {
        // Arrange: one font whose descriptor has the entry
        using var document = new FontInventoryTestFile()
            .Page("/Resources << /Font << /F1 10 0 R >> >>")
            .Object(10, FontInventoryTestFile.Font(subtype, "Probe", "/FontDescriptor 20 0 R"))
            .Object(20, FontInventoryTestFile.Descriptor("Probe", fileEntry))
            .Stream(30, string.Empty, "font program")
            .Open();

        // Act
        var font = Assert.Single(Read(document));

        // Assert: embedded only when the entry is a stream; the kind is the subtype's
        Assert.Equal(expected, font.IsEmbedded);
        Assert.Equal(SimpleKind(subtype), font.Kind);
    }

    /// <summary>
    ///     Proves that the standard 14 test strips the subset tag and accepts the aliases, that a standard font can also
    ///     be embedded, and that a composite or Type 3 font with a standard name is not a standard 14 font.
    /// </summary>
    [Fact]
    public void PdfFontInventory_Read_StandardFourteen_AliasesTagsAndEmbeddedStandard()
    {
        // Arrange: aliases, a tagged name, an embedded Helvetica, a Type0 and a Type 3 font named Helvetica
        using var document = new FontInventoryTestFile()
            .Page("/Resources << /Font << /A 10 0 R /B 11 0 R /C 12 0 R /D 13 0 R /E 15 0 R /F 17 0 R >> >>")
            .Object(10, FontInventoryTestFile.Font("TrueType", "Arial,Bold"))
            .Object(11, FontInventoryTestFile.Font("Type1", "ABCDEF+Times-Roman"))
            .Object(12, FontInventoryTestFile.Font("Type1", "Helvetica-Oblique", "/FontDescriptor 20 0 R"))
            .Object(13, "<< /Type /Font /Subtype /Type0 /BaseFont /Helvetica /Encoding /Identity-H /DescendantFonts [14 0 R] >>")
            .Object(14, "<< /Type /Font /Subtype /CIDFontType0 /BaseFont /Helvetica >>")
            .Object(15, "<< /Type /Font /Subtype /Type3 /Name /Helvetica /FontBBox [0 0 1 1] /FontMatrix [1 0 0 1 0 0] /CharProcs << >> /Encoding << >> /FirstChar 0 /LastChar 0 /Widths [0] >>")
            .Object(17, FontInventoryTestFile.Font("Type1", "Probe"))
            .Object(20, FontInventoryTestFile.Descriptor("Helvetica-Oblique", "/FontFile 30 0 R"))
            .Stream(30, string.Empty, "font program")
            .Open();

        // Act
        var fonts = Read(document);

        // Assert: the standard test per font, and the embedding independent of it
        Assert.Equal([true, true, true, false, false, false], fonts.Select(font => font.IsStandard14));
        Assert.Equal([false, false, true, false, true, false], fonts.Select(font => font.IsEmbedded));
        Assert.Equal([false, true, false, false, false, false], fonts.Select(font => font.IsSubset));
        Assert.Equal(["Arial,Bold", "ABCDEF+Times-Roman", "Helvetica-Oblique", "Helvetica", string.Empty, "Probe"], fonts.Select(font => font.Name));
    }

    /// <summary>
    ///     Proves that a Type 3 font counts as embedded, has an empty name when it has no base font, and that the fonts
    ///     its glyphs use through its own resources are found.
    /// </summary>
    [Fact]
    public void PdfFontInventory_Read_Type3Font_EmbeddedWithItsResourcesFonts()
    {
        // Arrange: a Type 3 font whose resources name a standard font
        using var document = new FontInventoryTestFile()
            .Page("/Resources << /Font << /T3 10 0 R >> >>")
            .Object(10, "<< /Type /Font /Subtype /Type3 /FontBBox [0 0 1 1] /FontMatrix [1 0 0 1 0 0] /CharProcs << >> /Encoding << >> /FirstChar 0 /LastChar 0 /Widths [0] /Resources << /Font << /G1 11 0 R >> >> >>")
            .Object(11, FontInventoryTestFile.Font("Type1", "Courier"))
            .Open();

        // Act
        var fonts = Read(document);

        // Assert: the Type 3 font is embedded and unnamed, then the font its glyphs use, which is not
        Assert.Equal([PdfDocumentFontKind.Type3, PdfDocumentFontKind.Type1], fonts.Select(font => font.Kind));
        Assert.Equal([string.Empty, "Courier"], fonts.Select(font => font.Name));
        Assert.Equal([true, false], fonts.Select(font => font.IsEmbedded));
        Assert.False(fonts.AllEmbedded);
    }

    /// <summary>
    ///     Proves that a composite font's embedding and kind come from its descendant CIDFont, whether the descendant is
    ///     in an array or a bare dictionary, that a CIDFont without a descriptor is not embedded, and that a missing or
    ///     unknown descendant gives the unknown kind with a defect.
    /// </summary>
    [Fact]
    public void PdfFontInventory_Read_CompositeFonts_DescendantDecidesKindAndEmbedding()
    {
        // Arrange: a CFF CIDFont in an array without a font file, a bare-dictionary descendant with FontFile3, no descendant, and an odd subtype
        using var document = new FontInventoryTestFile()
            .Page("/Resources << /Font << /A 10 0 R /B 11 0 R /C 12 0 R /D 13 0 R >> >>")
            .Object(10, "<< /Type /Font /Subtype /Type0 /BaseFont /Alpha /DescendantFonts [14 0 R] >>")
            .Object(11, "<< /Type /Font /Subtype /Type0 /DescendantFonts 15 0 R >>")
            .Object(12, "<< /Type /Font /Subtype /Type0 /BaseFont /Gamma >>")
            .Object(13, "<< /Type /Font /Subtype /Type0 /BaseFont /Delta /DescendantFonts [16 0 R] >>")
            .Object(14, "<< /Type /Font /Subtype /CIDFontType0 /BaseFont /Alpha /FontDescriptor 20 0 R >>")
            .Object(15, "<< /Type /Font /Subtype /CIDFontType0 /BaseFont /BetaCid /FontDescriptor 21 0 R >>")
            .Object(16, "<< /Type /Font /Subtype /CIDFontType9 /BaseFont /Delta >>")
            .Object(20, FontInventoryTestFile.Descriptor("Alpha"))
            .Object(21, FontInventoryTestFile.Descriptor("BetaCid", "/FontFile3 30 0 R"))
            .Stream(30, "/Subtype /CIDFontType0C", "font program")
            .Open();

        // Act
        var fonts = Read(document);

        // Assert: kinds from the descendants, the name of the descendant when the composite has none
        Assert.Equal(
            [PdfDocumentFontKind.Type0CidFontType0, PdfDocumentFontKind.Type0CidFontType0, PdfDocumentFontKind.Unknown, PdfDocumentFontKind.Unknown],
            fonts.Select(font => font.Kind));
        Assert.Equal(["Alpha", "BetaCid", "Gamma", "Delta"], fonts.Select(font => font.Name));
        Assert.Equal([false, true, false, false], fonts.Select(font => font.IsEmbedded));

        // Assert: the missing and unknown descendants are reported as font defects
        Assert.Equal(2, fonts.Issues.Count);
        Assert.All(fonts.Issues, issue => Assert.Equal(PdfIssueKind.FontDefect, issue.Kind));
        Assert.Contains(fonts.Issues, issue => issue.Message.Contains("no descendant", StringComparison.Ordinal));
        Assert.Contains(fonts.Issues, issue => issue.Message.Contains("CIDFontType9", StringComparison.Ordinal));
    }

    /// <summary>
    ///     Proves that a font used by several pages is listed once with the ascending pages that use it, also when it is
    ///     named twice in one resource dictionary or reached through an annotation of the same page, and that pages
    ///     without the font are not listed for it.
    /// </summary>
    [Fact]
    public void PdfFontInventory_Read_SharedFontAcrossPages_ListedOnceWithPageIndexes()
    {
        // Arrange: pages 0 and 2 use F1 (page 0 also by an alias and through an annotation), page 1 uses F2
        using var document = new FontInventoryTestFile()
            .Page("/Resources << /Font << /F1 10 0 R /Alias 10 0 R >> >> /Annots [50 0 R]")
            .Page("/Resources << /Font << /F2 11 0 R >> >>")
            .Page("/Resources << /Font << /F1 10 0 R >> >>")
            .Object(10, FontInventoryTestFile.Font("Type1", "Probe"))
            .Object(11, FontInventoryTestFile.Font("Type1", "Other"))
            .Object(50, "<< /Type /Annot /Subtype /FreeText /Rect [0 0 10 10] /AP << /N 40 0 R >> >>")
            .Stream(40, "/Type /XObject /Subtype /Form /BBox [0 0 10 10] /Resources << /Font << /F1 10 0 R >> >>")
            .Open();

        // Act
        var fonts = Read(document);

        // Assert: two fonts, in order of discovery, with their pages
        Assert.Equal(["Probe", "Other"], fonts.Select(font => font.Name));
        Assert.Equal([[0, 2], [1]], fonts.Select(font => font.PageIndexes.ToArray()));
    }

    /// <summary>
    ///     Proves that a direct font dictionary inherited by every page from the page tree is one font with no object
    ///     identifier, and that thousands of pages sharing their resources are listed in ascending order.
    /// </summary>
    [Fact]
    public void PdfFontInventory_Read_InheritedDirectFontAndManyPages_OneFontAllPagesAscending()
    {
        // Arrange: 3,000 pages inherit one direct font dictionary and one form that uses a second font
        using var document = new FontInventoryTestFile()
            .Tree("/Resources << /Font << /F1 << /Type /Font /Subtype /Type1 /BaseFont /Direct >> >> /XObject << /Fm 40 0 R >> >>")
            .Pages(3000, string.Empty)
            .Object(10, FontInventoryTestFile.Font("Type1", "Probe"))
            .Stream(40, "/Type /XObject /Subtype /Form /BBox [0 0 10 10] /Resources << /Font << /F2 10 0 R >> >>")
            .Open();

        // Act
        var fonts = Read(document);

        // Assert: both fonts have every page once, ascending; the direct one has no object identifier
        Assert.Equal(["Direct", "Probe"], fonts.Select(font => font.Name));
        Assert.Null(fonts[0].ObjectId);
        Assert.Equal(new PdfObjectId(10, 0), fonts[1].ObjectId);
        Assert.Equal(Enumerable.Range(0, 3000), fonts[0].PageIndexes);
        Assert.Equal(Enumerable.Range(0, 3000), fonts[1].PageIndexes);
        Assert.False(fonts.IsTruncated);
    }

    /// <summary>
    ///     Proves that fonts are found through nested form XObjects, a form that uses itself (without looping), a tiling
    ///     pattern (and not a shading pattern), the font of a graphics state, the group of a soft mask, and the
    ///     normal and state appearance streams of an annotation, in the order the walk meets them.
    /// </summary>
    [Fact]
    public void PdfFontInventory_Read_FormsPatternsGraphicsStatesAndAppearances_AllReached()
    {
        // Arrange: each route reaches a font of its own
        using var document = new FontInventoryTestFile()
            .Page("/Resources << /XObject << /Fm0 40 0 R >> /Pattern << /P1 42 0 R /P2 << /PatternType 2 >> >> /ExtGState << /GS1 << /Type /ExtGState /Font [10 0 R 12] >> /GS2 << /SMask << /S /Alpha /G 43 0 R >> >> >> >> /Annots [50 0 R]")
            .Object(10, FontInventoryTestFile.Font("Type1", "FromGraphicsState"))
            .Object(11, FontInventoryTestFile.Font("Type1", "FromForm"))
            .Object(12, FontInventoryTestFile.Font("Type1", "FromNestedForm"))
            .Object(13, FontInventoryTestFile.Font("Type1", "FromPattern"))
            .Object(14, FontInventoryTestFile.Font("Type1", "FromSoftMask"))
            .Object(15, FontInventoryTestFile.Font("Type1", "FromAppearance"))
            .Object(16, FontInventoryTestFile.Font("Type1", "FromStateAppearance"))
            .Object(50, "<< /Type /Annot /Subtype /Widget /Rect [0 0 10 10] /AP << /N 44 0 R /D << /Yes 45 0 R /Off 4 0 R >> >> >>")
            .Stream(40, "/Subtype /Form /BBox [0 0 1 1] /Resources << /Font << /F 11 0 R >> /XObject << /Fm1 41 0 R >> >>")
            .Stream(41, "/Subtype /Form /BBox [0 0 1 1] /Resources << /Font << /F 12 0 R >> /XObject << /Fm1 41 0 R /Fm0 40 0 R >> >>")
            .Stream(42, "/PatternType 1 /PaintType 1 /TilingType 1 /BBox [0 0 10 10] /XStep 10 /YStep 10 /Resources << /Font << /F 13 0 R >> >>")
            .Stream(43, "/Subtype /Form /BBox [0 0 1 1] /Resources << /Font << /F 14 0 R >> >>")
            .Stream(44, "/Subtype /Form /BBox [0 0 1 1] /Resources << /Font << /F 15 0 R >> >>")
            .Stream(45, "/Subtype /Form /BBox [0 0 1 1] /Resources << /Font << /F 16 0 R >> >>")
            .Open();

        // Act
        var fonts = Read(document);

        // Assert: the graphics state's font first (the page's own fonts), then the children in order, then the annotation
        Assert.Equal(
            ["FromGraphicsState", "FromForm", "FromNestedForm", "FromPattern", "FromSoftMask", "FromAppearance", "FromStateAppearance"],
            fonts.Select(font => font.Name));
        Assert.All(fonts, font => Assert.Equal([0], font.PageIndexes));
        Assert.Empty(fonts.Issues);
        Assert.False(fonts.IsTruncated);
    }

    /// <summary>
    ///     Proves that a document without fonts has an empty inventory that is all embedded, and that the inventory
    ///     enumerates and indexes like a read-only list.
    /// </summary>
    [Fact]
    public void PdfFontInventory_Read_NoFontsAndListContract_EmptyAndAllEmbedded()
    {
        // Arrange: a page without resources, and a page with one font
        using var empty = new FontInventoryTestFile().Page().Open();
        using var single = new FontInventoryTestFile()
            .Page("/Resources << /Font << /F1 10 0 R >> >>")
            .Object(10, FontInventoryTestFile.Font("Type1", "Probe"))
            .Open();

        // Act
        var none = Read(empty);
        var one = Read(single);

        // Assert: empty is all embedded; the list contract of the one-font inventory
        Assert.Empty(none);
        Assert.True(none.AllEmbedded);
        Assert.False(none.IsTruncated);
        Assert.Single(one);
        Assert.Equal("Probe", one[0].Name);
        Assert.Equal(["Probe"], one.Select(font => font.Name));
        Assert.Single(((IEnumerable)one).Cast<PdfFontInventoryItem>());
        Assert.Throws<ArgumentOutOfRangeException>(() => one[1]);
    }

    /// <summary>
    ///     Proves that damaged entries never throw: a resource entry that is not a font dictionary, a missing font object,
    ///     a font category that is not a dictionary, an unknown subtype, and a descriptor that is not a dictionary are
    ///     reported as font defects, and the other fonts are listed.
    /// </summary>
    [Fact]
    public void PdfFontInventory_Read_DamagedEntries_ReportedWithoutThrowing()
    {
        // Arrange: page 0 has a number, a missing object, and a good font; page 1 has a font category that is a number;
        // page 2 has an unknown subtype and a descriptor that is a number
        using var document = new FontInventoryTestFile()
            .Page("/Resources << /Font << /F1 5 /F2 99 0 R /F3 10 0 R >> >>")
            .Page("/Resources << /Font 7 >>")
            .Page("/Resources << /Font << /F4 11 0 R /F5 12 0 R >> >>")
            .Object(10, FontInventoryTestFile.Font("Type1", "Probe"))
            .Object(11, "<< /Type /Font /Subtype /Wobbly /BaseFont /Odd >>")
            .Object(12, FontInventoryTestFile.Font("TrueType", "Bad", "/FontDescriptor 5"))
            .Open();

        // Act
        var fonts = Read(document);

        // Assert: the three fonts that are dictionaries are listed, the odd one has the unknown kind
        Assert.Equal(["Probe", "Odd", "Bad"], fonts.Select(font => font.Name));
        Assert.Equal([PdfDocumentFontKind.Type1, PdfDocumentFontKind.Unknown, PdfDocumentFontKind.TrueType], fonts.Select(font => font.Kind));
        Assert.Equal([false, false, false], fonts.Select(font => font.IsEmbedded));

        // Assert: every damage is one font defect warning that names its cause
        Assert.All(fonts.Issues, issue => Assert.Equal((PdfIssueKind.FontDefect, PdfIssueSeverity.Warning), (issue.Kind, issue.Severity)));
        Assert.Contains(fonts.Issues, issue => issue.Message.Contains("/F1", StringComparison.Ordinal));
        Assert.Contains(fonts.Issues, issue => issue.Message.Contains("/F2", StringComparison.Ordinal));
        Assert.Contains(fonts.Issues, issue => issue.Message.Contains("/Font entry", StringComparison.Ordinal));
        Assert.Contains(fonts.Issues, issue => issue.Message.Contains("/Wobbly", StringComparison.Ordinal));
        Assert.Contains(fonts.Issues, issue => issue.Message.Contains("/FontDescriptor", StringComparison.Ordinal));
        Assert.Equal(5, fonts.Issues.Count);
        Assert.False(fonts.IsTruncated);
    }

    /// <summary>
    ///     Proves that fonts beyond <see cref="PdfFontInventoryOptions.MaxFonts"/> are not listed, and that the inventory
    ///     says so with a limit issue and the truncated flag while the fonts it lists keep their pages.
    /// </summary>
    [Fact]
    public void PdfFontInventory_Read_MaxFonts_TruncatedWithLimitIssue()
    {
        // Arrange: three fonts on two pages and a limit of two
        using var document = new FontInventoryTestFile()
            .Page("/Resources << /Font << /F1 10 0 R /F2 11 0 R >> >>")
            .Page("/Resources << /Font << /F1 10 0 R /F3 12 0 R >> >>")
            .Object(10, FontInventoryTestFile.Font("Type1", "One"))
            .Object(11, FontInventoryTestFile.Font("Type1", "Two"))
            .Object(12, FontInventoryTestFile.Font("Type1", "Three"))
            .Open();

        // Act
        var fonts = Read(document, PdfFontInventoryOptions.Default with { MaxFonts = 2 });

        // Assert: the first two are listed with their pages, and the limit is reported once
        Assert.Equal(["One", "Two"], fonts.Select(font => font.Name));
        Assert.Equal([[0, 1], [0]], fonts.Select(font => font.PageIndexes.ToArray()));
        Assert.True(fonts.IsTruncated);
        var issue = Assert.Single(fonts.Issues);
        Assert.Equal(PdfIssueKind.LimitReached, issue.Kind);
        Assert.Equal(nameof(PdfFontInventoryOptions.MaxFonts), issue.LimitName);
        Assert.Equal(2L, issue.LimitValue);
    }

    /// <summary>
    ///     Proves that <see cref="PdfFontInventoryOptions.MaxNodes"/> bounds the work: a budget too small for the document
    ///     ends the walk with a limit issue and the truncated flag, and the default budget reads the same document in full.
    /// </summary>
    [Fact]
    public void PdfFontInventory_Read_MaxNodes_TruncatedWithLimitIssue()
    {
        // Arrange: 50 pages whose own, distinct resource dictionaries use one font
        using var document = new FontInventoryTestFile()
            .Pages(50, "/Resources << /Font << /F1 10 0 R >> >>")
            .Object(10, FontInventoryTestFile.Font("Type1", "Probe"))
            .Open();

        // Act
        var small = Read(document, PdfFontInventoryOptions.Default with { MaxNodes = 20 });
        var full = Read(document);

        // Assert: the small budget cuts the walk and says so
        Assert.True(small.IsTruncated);
        var issue = Assert.Single(small.Issues);
        Assert.Equal(PdfIssueKind.LimitReached, issue.Kind);
        Assert.Equal(nameof(PdfFontInventoryOptions.MaxNodes), issue.LimitName);
        Assert.Equal(20L, issue.LimitValue);
        Assert.True(small[0].PageIndexes.Count < 50);

        // Assert: the default budget finds every page
        Assert.False(full.IsTruncated);
        Assert.Equal(50, full[0].PageIndexes.Count);
    }

    /// <summary>
    ///     Proves that a token that is already cancelled ends the read with <see cref="OperationCanceledException"/>.
    /// </summary>
    [Fact]
    public void PdfFontInventory_Read_CancelledToken_ThrowsOperationCanceled()
    {
        // Arrange: a small document and a cancelled token
        using var document = new FontInventoryTestFile().Page().Open();
        using var source = new CancellationTokenSource();
        source.Cancel();

        // Act and assert: the read is cancelled, never swallowed
        Assert.Throws<OperationCanceledException>(() => PdfFontInventory.Read(document, null, source.Token));
    }

    /// <summary>
    ///     Proves that the arguments are checked: a null document, a disposed document, and option values below 1.
    /// </summary>
    [Fact]
    public void PdfFontInventory_Read_InvalidArguments_ThrowDocumentedExceptions()
    {
        // Arrange: a document that is disposed
        var disposed = new FontInventoryTestFile().Page().Open();
        disposed.Dispose();

        // Act and assert: the caller mistakes
        Assert.Throws<ArgumentNullException>(() => Read(null!));
        Assert.Throws<ObjectDisposedException>(() => Read(disposed));
        Assert.Throws<ArgumentOutOfRangeException>(() => PdfFontInventoryOptions.Default with { MaxFonts = 0 });
        Assert.Throws<ArgumentOutOfRangeException>(() => PdfFontInventoryOptions.Default with { MaxNodes = 0 });
        Assert.Equal((10_000, 1_048_576), (PdfFontInventoryOptions.Default.MaxFonts, PdfFontInventoryOptions.Default.MaxNodes));
    }

    /// <summary>
    ///     Proves that the inventory is not cached: an edit of the document's resources is seen by the next read, while an
    ///     earlier snapshot keeps its list.
    /// </summary>
    [Fact]
    public void PdfFontInventory_Read_AfterEdit_NextReadSeesTheEdit()
    {
        // Arrange: a document with one font, read once
        using var document = new FontInventoryTestFile()
            .Page("/Resources << /Font << /F1 10 0 R >> >>")
            .Object(10, FontInventoryTestFile.Font("Type1", "Probe"))
            .Open();
        var before = Read(document);

        // Act: add a font to the page's resources and read again
        var category = document.Pages[0].Resources.Get<PdfDictionary>("Font", document)!;
        category["F2"] = new PdfDictionary
        {
            [PdfNames.Type] = new PdfName("Font"),
            [PdfNames.Subtype] = new PdfName("Type1"),
            ["BaseFont"] = new PdfName("Added"),
        };
        var after = Read(document);

        // Assert: the first snapshot is unchanged, the second has the added font
        Assert.Equal(["Probe"], before.Select(font => font.Name));
        Assert.Equal(["Probe", "Added"], after.Select(font => font.Name));
    }

    /// <summary>
    ///     Proves that a document created with PdfKit reports its embedded font as embedded before it is saved, that
    ///     a standard font it uses is not, and that a saved and reopened copy reports the same.
    /// </summary>
    [Fact]
    public void PdfFontInventory_Read_CreatedDocument_EmbeddedFontCompletedBeforeSave()
    {
        // Arrange: one page drawn with an embedded font, a second with Helvetica
        using var document = PdfDocument.Create();
        var embedded = PdfEmbeddedFont.Load(SyntheticFontBuilder.Font().Build());
        document.AddPage(PdfPageSize.A4).BeginContent().BeginText().SetFont(embedded, 12).MoveText(72, 700).ShowText("AV").EndText().Finish();
        document.AddPage(PdfPageSize.A4).BeginContent().BeginText().SetFont(PdfStandardFont.Helvetica, 12).MoveText(72, 700).ShowText("Plain").EndText().Finish();

        // Act: read before the first save, then save, reopen, and read again
        var unsaved = Read(document);
        using var reopened = PdfDocument.Open(document.ToArray());
        var saved = Read(reopened);

        // Assert: the embedded font is embedded and used by page 0, Helvetica is not and used by page 1
        Assert.Equal(2, unsaved.Count);
        Assert.True(unsaved[0].IsEmbedded);
        Assert.True(unsaved[0].Kind is PdfDocumentFontKind.Type0CidFontType0 or PdfDocumentFontKind.Type0CidFontType2);
        Assert.Equal([0], unsaved[0].PageIndexes);
        Assert.False(unsaved[1].IsEmbedded);
        Assert.True(unsaved[1].IsStandard14);
        Assert.Equal([1], unsaved[1].PageIndexes);
        Assert.False(unsaved.AllEmbedded);

        // Assert: the reopened copy agrees
        Assert.Equal(unsaved.Select(font => (font.Name, font.Kind, font.IsEmbedded, font.IsSubset)), saved.Select(font => (font.Name, font.Kind, font.IsEmbedded, font.IsSubset)));
    }

    /// <summary>
    ///     Proves that the inventory agrees with the existing checks where their scopes overlap: for every font that is
    ///     not a Type 3 font, embedded means the loaded font has a program, and the number of fonts that are not embedded
    ///     is the number of <see cref="PdfAIssueKind.FontNotEmbedded"/> issues of <see cref="PdfAChecker"/>.
    /// </summary>
    [Fact]
    public void PdfFontInventory_Read_AgreesWithLoadedFontsAndPdfAChecker()
    {
        // Arrange: embedded and not embedded simple and composite fonts, all reachable from the page
        using var document = new FontInventoryTestFile()
            .Page("/Resources << /Font << /A 10 0 R /B 11 0 R /C 12 0 R /D 13 0 R /E 16 0 R >> >>")
            .Object(10, FontInventoryTestFile.Font("Type1", "Helvetica"))
            .Object(11, FontInventoryTestFile.Font("TrueType", "ABCDEF+OpenSans", "/FontDescriptor 20 0 R"))
            .Object(12, "<< /Type /Font /Subtype /Type0 /BaseFont /Noto /Encoding /Identity-H /DescendantFonts [14 0 R] >>")
            .Object(13, "<< /Type /Font /Subtype /Type0 /BaseFont /Plain /Encoding /Identity-H /DescendantFonts [15 0 R] >>")
            .Object(14, "<< /Type /Font /Subtype /CIDFontType2 /BaseFont /Noto /FontDescriptor 21 0 R >>")
            .Object(15, "<< /Type /Font /Subtype /CIDFontType2 /BaseFont /Plain /FontDescriptor 22 0 R >>")
            .Object(16, FontInventoryTestFile.Font("Type1", "Probe", "/FontDescriptor 22 0 R"))
            .Object(20, FontInventoryTestFile.Descriptor("ABCDEF+OpenSans", "/FontFile2 30 0 R"))
            .Object(21, FontInventoryTestFile.Descriptor("Noto", "/FontFile2 30 0 R"))
            .Object(22, FontInventoryTestFile.Descriptor("Plain"))
            .Stream(30, string.Empty, "font program")
            .Open();

        // Act
        var fonts = Read(document);
        var notEmbeddedByChecker = PdfAChecker.Check(document).Count(issue => issue.Kind == PdfAIssueKind.FontNotEmbedded);

        // Assert: the same answer as the loaded font's program for each font
        Assert.Equal(5, fonts.Count);
        foreach (var font in fonts)
        {
            Assert.Equal(PdfDocumentFont.Load(font.Dictionary, document).Program is not null, font.IsEmbedded);
        }

        // Assert: the same number of fonts that are not embedded as the PDF/A checker reports
        Assert.Equal(3, fonts.Count(font => !font.IsEmbedded));
        Assert.Equal(3, notEmbeddedByChecker);
    }
}
