using DemaConsulting.PdfKit.Core.Tests.TestSupport;

namespace DemaConsulting.PdfKit.Core.Tests.Extraction;

/// <summary>
///     Unit tests of the content kind behavior of the PdfTextExtractor unit: <see cref="PdfContentKinds"/>,
///     <see cref="PdfLetter.ContentKind"/>, <see cref="PdfTextExtractionOptions.ContentKinds"/>,
///     <see cref="PdfPageText.GetLetters(PdfContentKinds)"/>, and <see cref="PdfPageText.GetText(PdfContentKinds)"/>.
/// </summary>
/// <remarks>
///     Each test opens a hand-written one-page document (<see cref="ExtractionTestFile"/>, independent of PdfKit's
///     writer) whose content states the case directly. The test font is 500 units wide per code with a descent and
///     ascent of −200 and 800, so a 10-point glyph box is 5 wide and 10 high. Each piece of text is shown at its own
///     position, so that the pieces do not run into each other in the region tests.
/// </remarks>
public class PdfTextExtractorContentKindsTests
{
    /// <summary>
    ///     The pieces of the all-kinds page in content order: the text and the kind its glyphs must have.
    /// </summary>
    private static readonly (string Text, PdfContentKinds Kind)[] Pieces =
    [
        ("body", PdfContentKinds.Body),
        ("head", PdfContentKinds.Header),
        ("foot", PdfContentKinds.Footer),
        ("mark", PdfContentKinds.Watermark),
        ("num", PdfContentKinds.OtherPagination),
        ("pag", PdfContentKinds.OtherPagination),
        ("lay", PdfContentKinds.Layout),
        ("back", PdfContentKinds.Background),
        ("page", PdfContentKinds.OtherArtifact),
        ("plain", PdfContentKinds.OtherArtifact),
        ("odd", PdfContentKinds.OtherArtifact),
    ];

    /// <summary>
    ///     The content of the all-kinds page, one piece per entry of <see cref="Pieces"/>.
    /// </summary>
    private const string AllKindsContent =
        "BT /F1 10 Tf 1 0 0 1 72 700 Tm (body) Tj ET " +
        "/Artifact << /Type /Pagination /Subtype /Header >> BDC BT /F1 10 Tf 1 0 0 1 72 780 Tm (head) Tj ET EMC " +
        "/Artifact << /Type /Pagination /Subtype /Footer >> BDC BT /F1 10 Tf 1 0 0 1 72 30 Tm (foot) Tj ET EMC " +
        "/Artifact << /Type /Pagination /Subtype /Watermark >> BDC BT /F1 10 Tf 1 0 0 1 200 400 Tm (mark) Tj ET EMC " +
        "/Artifact << /Type /Pagination /Subtype /PageNum >> BDC BT /F1 10 Tf 1 0 0 1 300 30 Tm (num) Tj ET EMC " +
        "/Artifact << /Type /Pagination >> BDC BT /F1 10 Tf 1 0 0 1 400 30 Tm (pag) Tj ET EMC " +
        "/Artifact << /Type /Layout >> BDC BT /F1 10 Tf 1 0 0 1 72 500 Tm (lay) Tj ET EMC " +
        "/Artifact << /Type /Background >> BDC BT /F1 10 Tf 1 0 0 1 72 600 Tm (back) Tj ET EMC " +
        "/Artifact << /Type /Page >> BDC BT /F1 10 Tf 1 0 0 1 72 650 Tm (page) Tj ET EMC " +
        "/Artifact BMC BT /F1 10 Tf 1 0 0 1 72 550 Tm (plain) Tj ET EMC " +
        "/Artifact << /Type /Foo >> BDC BT /F1 10 Tf 1 0 0 1 72 450 Tm (odd) Tj ET EMC";

    /// <summary>
    ///     Proves that every letter reports exactly one single defined kind, never <see cref="PdfContentKinds.None"/>
    ///     and never a combination, and that the kinds are those of the pieces of the all-kinds page.
    /// </summary>
    [Fact]
    public void PdfTextExtractor_Extract_EveryArtifactKind_ClassifiedByTypeAndSubtype()
    {
        // Arrange: body text and one piece for each way of writing an artifact
        using var document = Open(AllKindsContent);

        // Act: extract with the default options
        var text = PdfTextExtractor.Extract(document.Pages[0], null, TestContext.Current.CancellationToken);

        // Assert: each letter has the kind of its piece, always a single defined value
        var expected = Pieces.SelectMany(piece => piece.Text.Select(_ => piece.Kind)).ToArray();
        Assert.Equal(expected, text.Letters.Select(letter => letter.ContentKind).ToArray());
        Assert.All(text.Letters, letter => Assert.True(Enum.IsDefined(letter.ContentKind) && letter.ContentKind != PdfContentKinds.None));
        Assert.All(text.Letters, letter => Assert.True(System.Numerics.BitOperations.IsPow2((uint)letter.ContentKind)));
        Assert.Empty(text.Issues);
    }

    /// <summary>
    ///     Proves that a letter outside every artifact is body, also inside tagged content that is not an artifact.
    /// </summary>
    [Fact]
    public void PdfTextExtractor_Extract_OutsideEveryArtifact_LetterIsBody()
    {
        // Arrange: plain text, text in tagged marked content, and text in a marked-content sequence of another tag
        using var document = Open(
            "BT /F1 10 Tf 72 700 Td (a) Tj ET " +
            "/P << /MCID 0 >> BDC BT /F1 10 Tf 72 690 Td (b) Tj ET EMC " +
            "/Span BMC BT /F1 10 Tf 72 680 Td (c) Tj ET EMC");

        // Act
        var text = PdfTextExtractor.Extract(document.Pages[0], null, TestContext.Current.CancellationToken);

        // Assert: every letter is body
        Assert.Equal("abc", text.Text);
        Assert.All(text.Letters, letter => Assert.Equal(PdfContentKinds.Body, letter.ContentKind));
    }

    /// <summary>
    ///     Proves that a pagination artifact is a header, footer, or watermark by its subtype, and other pagination for
    ///     another subtype or none.
    /// </summary>
    [Fact]
    public void PdfTextExtractor_Extract_PaginationArtifacts_ClassifiedBySubtype()
    {
        // Arrange: pagination artifacts with each subtype, an unknown one, and none
        using var document = Open(
            "/Artifact << /Type /Pagination /Subtype /Header >> BDC BT /F1 10 Tf 72 700 Td (a) Tj ET EMC " +
            "/Artifact << /Type /Pagination /Subtype /Footer >> BDC BT /F1 10 Tf 72 690 Td (b) Tj ET EMC " +
            "/Artifact << /Type /Pagination /Subtype /Watermark >> BDC BT /F1 10 Tf 72 680 Td (c) Tj ET EMC " +
            "/Artifact << /Type /Pagination /Subtype /Bates >> BDC BT /F1 10 Tf 72 670 Td (d) Tj ET EMC " +
            "/Artifact << /Type /Pagination >> BDC BT /F1 10 Tf 72 660 Td (e) Tj ET EMC");

        // Act
        var text = PdfTextExtractor.Extract(document.Pages[0], null, TestContext.Current.CancellationToken);

        // Assert
        Assert.Equal(
            [PdfContentKinds.Header, PdfContentKinds.Footer, PdfContentKinds.Watermark, PdfContentKinds.OtherPagination, PdfContentKinds.OtherPagination],
            text.Letters.Select(letter => letter.ContentKind).ToArray());
    }

    /// <summary>
    ///     Proves that the layout and background artifact types give their own kinds.
    /// </summary>
    [Fact]
    public void PdfTextExtractor_Extract_LayoutAndBackgroundArtifacts_ClassifiedByType()
    {
        // Arrange
        using var document = Open(
            "/Artifact << /Type /Layout >> BDC BT /F1 10 Tf 72 700 Td (a) Tj ET EMC " +
            "/Artifact << /Type /Background >> BDC BT /F1 10 Tf 72 690 Td (b) Tj ET EMC");

        // Act
        var text = PdfTextExtractor.Extract(document.Pages[0], null, TestContext.Current.CancellationToken);

        // Assert
        Assert.Equal([PdfContentKinds.Layout, PdfContentKinds.Background], text.Letters.Select(letter => letter.ContentKind).ToArray());
    }

    /// <summary>
    ///     Proves that every other artifact is other artifact: no type and subtype (a marked-content tag or an empty
    ///     property list), the page and inline types, an unknown type, and an unknown subtype without a type.
    /// </summary>
    [Fact]
    public void PdfTextExtractor_Extract_OtherArtifacts_ClassifiedAsOtherArtifact()
    {
        // Arrange
        using var document = Open(
            "/Artifact BMC BT /F1 10 Tf 72 700 Td (a) Tj ET EMC " +
            "/Artifact << >> BDC BT /F1 10 Tf 72 690 Td (b) Tj ET EMC " +
            "/Artifact << /Type /Page >> BDC BT /F1 10 Tf 72 680 Td (c) Tj ET EMC " +
            "/Artifact << /Type /Inline >> BDC BT /F1 10 Tf 72 670 Td (d) Tj ET EMC " +
            "/Artifact << /Type /Foo >> BDC BT /F1 10 Tf 72 660 Td (e) Tj ET EMC " +
            "/Artifact << /Subtype /Unknown >> BDC BT /F1 10 Tf 72 650 Td (f) Tj ET EMC");

        // Act
        var text = PdfTextExtractor.Extract(document.Pages[0], null, TestContext.Current.CancellationToken);

        // Assert
        Assert.Equal("abcdef", text.Text);
        Assert.All(text.Letters, letter => Assert.Equal(PdfContentKinds.OtherArtifact, letter.ContentKind));
    }

    /// <summary>
    ///     Proves that a subtype without a type is accepted.
    /// </summary>
    [Fact]
    public void PdfTextExtractor_Extract_SubtypeWithoutType_Accepted()
    {
        // Arrange: a header, footer, and watermark subtype with no type
        using var document = Open(
            "/Artifact << /Subtype /Header >> BDC BT /F1 10 Tf 72 700 Td (a) Tj ET EMC " +
            "/Artifact << /Subtype /Footer >> BDC BT /F1 10 Tf 72 690 Td (b) Tj ET EMC " +
            "/Artifact << /Subtype /Watermark >> BDC BT /F1 10 Tf 72 680 Td (c) Tj ET EMC");

        // Act
        var text = PdfTextExtractor.Extract(document.Pages[0], null, TestContext.Current.CancellationToken);

        // Assert: the subtype decides
        Assert.Equal([PdfContentKinds.Header, PdfContentKinds.Footer, PdfContentKinds.Watermark], text.Letters.Select(letter => letter.ContentKind).ToArray());
    }

    /// <summary>
    ///     Proves that a type other than pagination wins over the subtype.
    /// </summary>
    [Fact]
    public void PdfTextExtractor_Extract_TypeOtherThanPagination_WinsOverSubtype()
    {
        // Arrange: a layout type with a header subtype, a background type with a footer subtype, and an unknown type
        // with a footer subtype
        using var document = Open(
            "/Artifact << /Type /Layout /Subtype /Header >> BDC BT /F1 10 Tf 72 700 Td (a) Tj ET EMC " +
            "/Artifact << /Type /Background /Subtype /Footer >> BDC BT /F1 10 Tf 72 690 Td (b) Tj ET EMC " +
            "/Artifact << /Type /Unknown /Subtype /Footer >> BDC BT /F1 10 Tf 72 680 Td (c) Tj ET EMC");

        // Act
        var text = PdfTextExtractor.Extract(document.Pages[0], null, TestContext.Current.CancellationToken);

        // Assert
        Assert.Equal([PdfContentKinds.Layout, PdfContentKinds.Background, PdfContentKinds.OtherArtifact], text.Letters.Select(letter => letter.ContentKind).ToArray());
    }

    /// <summary>
    ///     Proves that the classification needs no structure tree: a document without one has its artifacts classified.
    /// </summary>
    [Fact]
    public void PdfTextExtractor_Extract_DocumentWithoutStructureTree_ArtifactsClassified()
    {
        // Arrange: the all-kinds page, in a document whose catalog has no structure tree
        using var document = Open(AllKindsContent);
        Assert.Null(document.Catalog.Get("StructTreeRoot"));

        // Act
        var text = PdfTextExtractor.Extract(document.Pages[0], null, TestContext.Current.CancellationToken);

        // Assert: the kinds are those of the pieces
        Assert.Equal(
            Pieces.SelectMany(piece => piece.Text.Select(_ => piece.Kind)).ToArray(),
            text.Letters.Select(letter => letter.ContentKind).ToArray());
    }

    /// <summary>
    ///     Proves that the default extraction is unchanged by content kinds: all text is extracted, the default is
    ///     <see cref="PdfContentKinds.All"/>, and choosing it explicitly gives the same letters and text.
    /// </summary>
    [Fact]
    public void PdfTextExtractor_Extract_DefaultOptions_AllTextAsBefore()
    {
        // Arrange: the all-kinds page
        using var document = Open(AllKindsContent);

        // Act: extract with the defaults, and with All chosen
        var byDefault = PdfTextExtractor.Extract(document.Pages[0], null, TestContext.Current.CancellationToken);
        var explicitAll = PdfTextExtractor.Extract(
            document.Pages[0], new PdfTextExtractionOptions { ContentKinds = PdfContentKinds.All }, TestContext.Current.CancellationToken);

        // Assert: the golden text of the page, as extraction always gave it, and the same letters
        Assert.Equal(PdfContentKinds.All, PdfTextExtractionOptions.Default.ContentKinds);
        Assert.Equal("body" + "head" + "foot" + "mark" + "num" + "pag" + "lay" + "back" + "page" + "plain" + "odd", byDefault.Text);
        Assert.Equal(byDefault.Text, explicitAll.Text);
        Assert.Equal(byDefault.Letters.Count, explicitAll.Letters.Count);
        Assert.Equal(41, byDefault.Letters.Count);
    }

    /// <summary>
    ///     Proves that the chosen kinds decide which letters and text are extracted, in content order.
    /// </summary>
    /// <param name="kinds">The kinds to extract.</param>
    /// <param name="expected">The text of the pieces of those kinds, in content order.</param>
    [Theory]
    [InlineData(PdfContentKinds.Body, "body")]
    [InlineData(PdfContentKinds.Header | PdfContentKinds.Footer, "head" + "foot")]
    [InlineData(PdfContentKinds.Watermark, "mark")]
    [InlineData(PdfContentKinds.OtherPagination, "num" + "pag")]
    [InlineData(PdfContentKinds.Layout | PdfContentKinds.Background, "lay" + "back")]
    [InlineData(PdfContentKinds.OtherArtifact, "page" + "plain" + "odd")]
    [InlineData(PdfContentKinds.Artifacts, "head" + "foot" + "mark" + "num" + "pag" + "lay" + "back" + "page" + "plain" + "odd")]
    [InlineData(PdfContentKinds.All & ~PdfContentKinds.Watermark, "body" + "head" + "foot" + "num" + "pag" + "lay" + "back" + "page" + "plain" + "odd")]
    public void PdfTextExtractor_Extract_ChosenKinds_OnlyThoseLettersAndText(PdfContentKinds kinds, string expected)
    {
        // Arrange: the all-kinds page
        using var document = Open(AllKindsContent);

        // Act: extract only the chosen kinds
        var text = PdfTextExtractor.Extract(
            document.Pages[0], new PdfTextExtractionOptions { ContentKinds = kinds }, TestContext.Current.CancellationToken);

        // Assert: letters and text agree, and every letter is of a chosen kind
        Assert.Equal(expected, text.Text);
        Assert.Equal(text.Text, string.Concat(text.Letters.Select(letter => letter.Text)));
        Assert.All(text.Letters, letter => Assert.NotEqual(PdfContentKinds.None, letter.ContentKind & kinds));
        Assert.Empty(text.Issues);
    }

    /// <summary>
    ///     Proves that the content kinds option refuses no kind at all and undefined bits, is All by default, and is
    ///     carried by a copy.
    /// </summary>
    [Fact]
    public void PdfTextExtractionOptions_ContentKinds_InvalidValues_Throw()
    {
        // Arrange and Act and Assert: nothing is not a choice, and neither is a bit that no kind has
        Assert.Throws<ArgumentOutOfRangeException>(() => new PdfTextExtractionOptions { ContentKinds = PdfContentKinds.None });
        Assert.Throws<ArgumentOutOfRangeException>(() => new PdfTextExtractionOptions { ContentKinds = (PdfContentKinds)256 });
        Assert.Throws<ArgumentOutOfRangeException>(() => new PdfTextExtractionOptions { ContentKinds = PdfContentKinds.Body | (PdfContentKinds)512 });

        // Assert: the default and a copy with another choice
        var body = new PdfTextExtractionOptions { ContentKinds = PdfContentKinds.Body };
        var copy = body with { MaxTextLength = 10 };
        Assert.Equal(PdfContentKinds.All, new PdfTextExtractionOptions().ContentKinds);
        Assert.Equal(PdfContentKinds.Body, copy.ContentKinds);
    }

    /// <summary>
    ///     Proves that the innermost artifact decides: an artifact inside another gives its own kind, and the text after
    ///     it returns to the kind of the outer one.
    /// </summary>
    [Fact]
    public void PdfTextExtractor_Extract_NestedArtifacts_InnermostDecides()
    {
        // Arrange: a header artifact that holds a layout artifact between two pieces of its own text
        using var document = Open(
            "/Artifact << /Type /Pagination /Subtype /Header >> BDC BT /F1 10 Tf 72 780 Td (a) Tj " +
            "/Artifact << /Type /Layout >> BDC (b) Tj EMC (c) Tj ET EMC BT /F1 10 Tf 72 700 Td (d) Tj ET");

        // Act: extract
        var text = PdfTextExtractor.Extract(document.Pages[0], null, TestContext.Current.CancellationToken);

        // Assert: the inner artifact is layout, the outer one header, and what follows both is body
        Assert.Equal(
            [PdfContentKinds.Header, PdfContentKinds.Layout, PdfContentKinds.Header, PdfContentKinds.Body],
            text.Letters.Select(letter => letter.ContentKind).ToArray());
    }

    /// <summary>
    ///     Proves that a property list that the content names as a resource is read through the resolver, so indirect
    ///     values of its type and subtype classify like direct ones.
    /// </summary>
    [Fact]
    public void PdfTextExtractor_Extract_NamedPropertyListWithIndirectType_Classified()
    {
        // Arrange: a footer artifact whose property list is the page resource /P1, with its type an indirect object
        using var document = Open(
            "/Artifact /P1 BDC BT /F1 10 Tf 72 30 Td (foot) Tj ET EMC BT /F1 10 Tf 72 700 Td (body) Tj ET",
            "/Properties << /P1 10 0 R >>",
            builder => builder.Object(10, "<< /Type 11 0 R /Subtype /Footer >>").Object(11, "/Pagination"));

        // Act: extract only the body, and only the footer
        var body = PdfTextExtractor.Extract(document.Pages[0], new PdfTextExtractionOptions { ContentKinds = PdfContentKinds.Body }, TestContext.Current.CancellationToken);
        var footer = PdfTextExtractor.Extract(document.Pages[0], new PdfTextExtractionOptions { ContentKinds = PdfContentKinds.Footer }, TestContext.Current.CancellationToken);

        // Assert: the named, indirect property list made the text a footer
        Assert.Equal("body", body.Text);
        Assert.Equal("foot", footer.Text);
    }

    /// <summary>
    ///     Proves that the kind follows the marked content into form XObjects: an artifact inside a form drawn by body
    ///     content is an artifact, and body text inside a form drawn inside an artifact belongs to that artifact.
    /// </summary>
    [Fact]
    public void PdfTextExtractor_Extract_FormXObjects_ArtifactKindSpansForms()
    {
        // Arrange: a form with a header artifact and body text, drawn by the page; and a plain form drawn inside a
        // layout artifact
        using var document = Open(
            "/Fm1 Do /Artifact << /Type /Layout >> BDC /Fm2 Do EMC",
            "/XObject << /Fm1 10 0 R /Fm2 11 0 R >>",
            builder => builder
                .Stream(10, "/Type /XObject /Subtype /Form /BBox [0 0 612 792] /Resources << /Font << /F1 5 0 R >> >>", PdfTestFileBuilder.Latin1(
                    "/Artifact << /Type /Pagination /Subtype /Header >> BDC BT /F1 10 Tf 72 780 Td (head) Tj ET EMC BT /F1 10 Tf 72 700 Td (body) Tj ET"))
                .Stream(11, "/Type /XObject /Subtype /Form /BBox [0 0 612 792] /Resources << /Font << /F1 5 0 R >> >>", PdfTestFileBuilder.Latin1(
                    "BT /F1 10 Tf 72 600 Td (deco) Tj ET")));

        // Act: extract
        var text = PdfTextExtractor.Extract(document.Pages[0], null, TestContext.Current.CancellationToken);

        // Assert: the header and the body of the first form, and the layout kind of the second
        Assert.Equal(
            [("head", PdfContentKinds.Header), ("body", PdfContentKinds.Body), ("deco", PdfContentKinds.Layout)],
            GroupByKind(text));
    }

    /// <summary>
    ///     Proves that marked content with other purposes does not change the kind: an artifact that carries an MCID
    ///     is still an artifact, body marked content inside an artifact stays in the artifact, and an artifact inside
    ///     tagged content is an artifact.
    /// </summary>
    [Fact]
    public void PdfTextExtractor_Extract_ArtifactMixedWithMcidAndOtherTags_StaysArtifact()
    {
        // Arrange: a footer with an MCID, a tagged sequence inside an artifact, an artifact inside a tagged
        // sequence, and a tagged sequence with no artifact
        using var document = Open(
            "/Artifact << /Type /Pagination /Subtype /Footer /MCID 3 >> BDC BT /F1 10 Tf 72 30 Td (a) Tj ET EMC " +
            "/Artifact BMC /P << /MCID 1 >> BDC BT /F1 10 Tf 72 40 Td (b) Tj ET EMC EMC " +
            "/P << /MCID 2 >> BDC /Artifact << /Type /Layout >> BDC BT /F1 10 Tf 72 50 Td (c) Tj ET EMC EMC " +
            "/P << /MCID 0 >> BDC BT /F1 10 Tf 72 700 Td (d) Tj ET EMC");

        // Act: extract
        var text = PdfTextExtractor.Extract(document.Pages[0], null, TestContext.Current.CancellationToken);

        // Assert: the kinds do not depend on the MCIDs, which the letters still report
        Assert.Equal(
            [PdfContentKinds.Footer, PdfContentKinds.OtherArtifact, PdfContentKinds.Layout, PdfContentKinds.Body],
            text.Letters.Select(letter => letter.ContentKind).ToArray());
        Assert.Equal([3, 1, 2, 0], text.Letters.Select(letter => letter.Mcid).ToArray());
    }

    /// <summary>
    ///     Proves that the replacement text of an excluded artifact is neither applied nor written, while the
    ///     replacement text of body content is unaffected.
    /// </summary>
    [Fact]
    public void PdfTextExtractor_Extract_ActualText_ExcludedArtifactWritesNoReplacement()
    {
        // Arrange: a footer artifact with replacement text and a body span with replacement text
        using var document = Open(
            "/Artifact << /Type /Pagination /Subtype /Footer /ActualText (REPLACED) >> BDC BT /F1 10 Tf 72 30 Td (foot) Tj ET EMC " +
            "/Span << /ActualText (fi) >> BDC BT /F1 10 Tf 72 700 Td (x) Tj ET EMC");

        // Act: extract everything and the body only
        var all = PdfTextExtractor.Extract(document.Pages[0], null, TestContext.Current.CancellationToken);
        var body = PdfTextExtractor.Extract(document.Pages[0], new PdfTextExtractionOptions { ContentKinds = PdfContentKinds.Body }, TestContext.Current.CancellationToken);

        // Assert: with everything, each span writes its replacement once; the body alone has the body replacement and
        // nothing of the footer
        Assert.Equal("REPLACED" + "fi", all.Text);
        Assert.Equal("fi", body.Text);
        Assert.Equal(["x"], body.Letters.Select(letter => letter.Text));
        Assert.Equal(["fi"], body.Letters.Select(letter => letter.ActualText));
    }

    /// <summary>
    ///     Proves that a span that holds excluded letters does not bring the excluded text back through its
    ///     replacement text: it writes its replacement at its first body letter only, and nothing when it holds no body
    ///     letter.
    /// </summary>
    [Fact]
    public void PdfTextExtractor_Extract_ActualText_EnclosingSpanDoesNotRestoreExcludedText()
    {
        // Arrange: a body span that holds an excluded footer letter among its own, and a body span that holds only an
        // excluded footer
        using var document = Open(
            "/Span << /ActualText (WHOLE) >> BDC BT /F1 10 Tf 72 690 Td (ab) Tj ET /Artifact << /Type /Pagination /Subtype /Footer >> BDC BT /F1 10 Tf 72 40 Td (zz) Tj ET EMC EMC " +
            "/Span << /ActualText (GONE) >> BDC /Artifact << /Type /Pagination /Subtype /Footer >> BDC BT /F1 10 Tf 72 50 Td (yy) Tj ET EMC EMC");

        // Act: extract everything and the body only
        var all = PdfTextExtractor.Extract(document.Pages[0], null, TestContext.Current.CancellationToken);
        var body = PdfTextExtractor.Extract(document.Pages[0], new PdfTextExtractionOptions { ContentKinds = PdfContentKinds.Body }, TestContext.Current.CancellationToken);

        // Assert: with everything, each span writes its replacement once; the body alone has the replacement of the
        // first span and nothing for the span that holds no body letter
        Assert.Equal("WHOLE" + "GONE", all.Text);
        Assert.Equal("WHOLE", body.Text);
        Assert.Equal(["a", "b"], body.Letters.Select(letter => letter.Text));
        Assert.Equal(["WHOLE", "WHOLE"], body.Letters.Select(letter => letter.ActualText));
    }

    /// <summary>
    ///     Proves that letters of kinds that are not chosen are not charged against the text length limit.
    /// </summary>
    [Fact]
    public void PdfTextExtractor_Extract_ExcludedKinds_NotChargedAgainstTextLimit()
    {
        // Arrange: a long invisible footer and a short body, with a text limit that only the body fits
        var footer = new string('f', 50);
        using var document = Open(
            $"/Artifact << /Type /Pagination /Subtype /Footer >> BDC BT /F1 10 Tf 3 Tr 72 30 Td ({footer}) Tj ET EMC BT /F1 10 Tf 0 Tr 72 700 Td (abc) Tj ET");
        var options = new PdfTextExtractionOptions { MaxTextLength = 5 };

        // Act: extract the body only, and everything
        var body = PdfTextExtractor.Extract(document.Pages[0], options with { ContentKinds = PdfContentKinds.Body }, TestContext.Current.CancellationToken);
        var all = PdfTextExtractor.Extract(document.Pages[0], options, TestContext.Current.CancellationToken);

        // Assert: the body alone fits; with everything the limit cuts the page short
        Assert.Equal("abc", body.Text);
        Assert.False(body.IsTruncated);
        Assert.True(all.IsTruncated);
    }

    /// <summary>
    ///     Proves that letters of kinds that are not chosen are not counted as hidden, while the kept letters are
    ///     counted as before.
    /// </summary>
    [Fact]
    public void PdfTextExtractor_Extract_ExcludedKinds_NotCountedAsHidden()
    {
        // Arrange: a long invisible footer and a visible body
        var footer = new string('f', 50);
        using var document = Open(
            $"/Artifact << /Type /Pagination /Subtype /Footer >> BDC BT /F1 10 Tf 3 Tr 72 30 Td ({footer}) Tj ET EMC BT /F1 10 Tf 0 Tr 72 700 Td (abc) Tj ET");

        // Act: extract the body only, with hidden text marked, and the footer only
        var body = PdfTextExtractor.Extract(document.Pages[0], new PdfTextExtractionOptions { ContentKinds = PdfContentKinds.Body, HiddenText = PdfHiddenTextHandling.Mark }, TestContext.Current.CancellationToken);
        var footerOnly = PdfTextExtractor.Extract(document.Pages[0], new PdfTextExtractionOptions { ContentKinds = PdfContentKinds.Footer }, TestContext.Current.CancellationToken);

        // Assert: the excluded footer is not counted, and the footer counts when it is chosen
        Assert.Equal(0, body.Statistics.HiddenGlyphCount);
        Assert.Equal(50, footerOnly.Statistics.HiddenGlyphCount);
    }

    /// <summary>
    ///     Proves that letters of kinds that are not chosen report no issue.
    /// </summary>
    [Fact]
    public void PdfTextExtractor_Extract_ExcludedKinds_ReportNoIssue()
    {
        // Arrange: a long invisible footer and a short body, with a text limit that only the body fits
        var footer = new string('f', 50);
        using var document = Open(
            $"/Artifact << /Type /Pagination /Subtype /Footer >> BDC BT /F1 10 Tf 3 Tr 72 30 Td ({footer}) Tj ET EMC BT /F1 10 Tf 0 Tr 72 700 Td (abc) Tj ET");
        var options = new PdfTextExtractionOptions { MaxTextLength = 5 };

        // Act: extract the body only, and everything
        var body = PdfTextExtractor.Extract(document.Pages[0], options with { ContentKinds = PdfContentKinds.Body }, TestContext.Current.CancellationToken);
        var all = PdfTextExtractor.Extract(document.Pages[0], options, TestContext.Current.CancellationToken);

        // Assert: no issue for the body alone, and the limit is reported with everything
        Assert.Empty(body.Issues);
        Assert.Contains(all.Issues, issue => issue.Kind == PdfIssueKind.LimitReached);
    }

    /// <summary>
    ///     Proves that the paint of an excluded artifact still covers the body text under it: the covered body letters
    ///     are hidden for the reason Occluded whether the artifact is extracted or not.
    /// </summary>
    [Fact]
    public void PdfTextExtractor_Extract_ExcludedArtifactPaint_StillCoversBodyText()
    {
        // Arrange: body text, then an opaque rectangle in a background artifact over it
        using var document = Open(
            "BT /F1 10 Tf 72 700 Td (body) Tj ET /Artifact << /Type /Background >> BDC 0 g 60 690 100 30 re f EMC");

        // Act: extract everything, and the body only
        var all = PdfTextExtractor.Extract(document.Pages[0], null, TestContext.Current.CancellationToken);
        var body = PdfTextExtractor.Extract(document.Pages[0], new PdfTextExtractionOptions { ContentKinds = PdfContentKinds.Body }, TestContext.Current.CancellationToken);

        // Assert: the body is covered in both
        Assert.All(all.Letters, letter => Assert.True((letter.HiddenReasons & PdfHiddenReasons.Occluded) != 0));
        Assert.All(body.Letters, letter => Assert.True((letter.HiddenReasons & PdfHiddenReasons.Occluded) != 0));
        Assert.Equal("body", body.Text);
    }

    /// <summary>
    ///     Proves that the letters of a page text for chosen kinds are the letters that an extraction of those kinds
    ///     gives, in content order.
    /// </summary>
    [Fact]
    public void PdfPageText_GetLetters_ByKind_AgreeWithExtractionTimeChoice()
    {
        // Arrange: the all-kinds page extracted completely, and the footer alone
        using var document = Open(AllKindsContent);
        var page = document.Pages[0];
        var all = PdfTextExtractor.Extract(page, null, TestContext.Current.CancellationToken);
        var footerOnly = PdfTextExtractor.Extract(page, new PdfTextExtractionOptions { ContentKinds = PdfContentKinds.Footer }, TestContext.Current.CancellationToken);

        // Act and Assert: the view holds the same letters as the extraction of that kind, and all kinds hold every letter
        Assert.Equal(footerOnly.Letters.Select(letter => (letter.Text, letter.Origin)), all.GetLetters(PdfContentKinds.Footer).Select(letter => (letter.Text, letter.Origin)));
        Assert.Equal("head" + "foot", string.Concat(all.GetLetters(PdfContentKinds.Header | PdfContentKinds.Footer).Select(letter => letter.Text)));
        Assert.Equal(all.Letters.Count, all.GetLetters(PdfContentKinds.All).Count);

        // Assert: a view of a restricted extraction has only its letters
        Assert.Empty(footerOnly.GetLetters(PdfContentKinds.Body));
    }

    /// <summary>
    ///     Proves that the text of a page text for chosen kinds is the text of those letters, joined like the text of a
    ///     region.
    /// </summary>
    [Fact]
    public void PdfPageText_GetText_ByKind_JoinedLikeRegionText()
    {
        // Arrange: the all-kinds page extracted completely
        using var document = Open(AllKindsContent);
        var all = PdfTextExtractor.Extract(document.Pages[0], null, TestContext.Current.CancellationToken);

        // Act and Assert: the text of one kind and of several kinds, the several joined with a space between lines
        Assert.Equal("foot", all.GetText(PdfContentKinds.Footer));
        Assert.Equal("body", all.GetText(PdfContentKinds.Body));
        Assert.Equal("head foot", all.GetText(PdfContentKinds.Header | PdfContentKinds.Footer));

        // Assert: the text joins like the text of a region
        Assert.Equal(all.GetTextIn(new PdfRectangle(0, 0, 612, 100)), all.GetText(PdfContentKinds.Footer | PdfContentKinds.OtherPagination));
    }

    /// <summary>
    ///     Proves that no kind selects no letter and gives empty text.
    /// </summary>
    [Fact]
    public void PdfPageText_GetLettersAndGetText_NoKind_SelectsNothing()
    {
        // Arrange
        using var document = Open(AllKindsContent);
        var all = PdfTextExtractor.Extract(document.Pages[0], null, TestContext.Current.CancellationToken);

        // Act and Assert
        Assert.Empty(all.GetLetters(PdfContentKinds.None));
        Assert.Equal(string.Empty, all.GetText(PdfContentKinds.None));
    }

    /// <summary>
    ///     Proves that a kind with an undefined flag is refused with <see cref="ArgumentOutOfRangeException"/>.
    /// </summary>
    [Fact]
    public void PdfPageText_GetLettersAndGetText_UndefinedFlag_Throws()
    {
        // Arrange
        using var document = Open(AllKindsContent);
        var all = PdfTextExtractor.Extract(document.Pages[0], null, TestContext.Current.CancellationToken);

        // Act and Assert
        Assert.Throws<ArgumentOutOfRangeException>(() => all.GetLetters((PdfContentKinds)256));
        Assert.Throws<ArgumentOutOfRangeException>(() => all.GetText(PdfContentKinds.Body | (PdfContentKinds)1024));
    }

    /// <summary>
    ///     Proves that region extraction composes with content kinds: the header band of the displayed page gives the
    ///     header text with everything extracted and nothing with the body only, and a kind view of a region's letters
    ///     separates what lies in the band.
    /// </summary>
    [Fact]
    public void PdfPageText_GetTextIn_HeaderBand_ComposesWithContentKinds()
    {
        // Arrange: the all-kinds page; the header is at 780 points from the bottom, so 12 points from the top of the
        // display, and the band is the top 40 points of the displayed page
        using var document = Open(AllKindsContent);
        var page = document.Pages[0];
        var band = new PdfDisplayRectangle(0, 0, 612, 40);

        // Act: extract everything and the body only, and read the band
        var all = PdfTextExtractor.Extract(page, null, TestContext.Current.CancellationToken);
        var body = PdfTextExtractor.Extract(page, new PdfTextExtractionOptions { ContentKinds = PdfContentKinds.Body }, TestContext.Current.CancellationToken);

        // Assert: the band holds the header; without the artifacts nothing is in it; the body lies outside it
        Assert.Equal("head", all.GetTextIn(band));
        Assert.Equal(string.Empty, body.GetTextIn(band));
        Assert.Equal([PdfContentKinds.Header], all.GetLettersIn(band).Select(letter => letter.ContentKind).Distinct());
        Assert.Equal("body", body.GetTextIn(new PdfDisplayRectangle(0, 40, 612, 752)));
    }

    /// <summary>
    ///     Proves that every letter of an untagged file is body, whatever the choice of kinds.
    /// </summary>
    [Fact]
    public void PdfTextExtractor_Extract_UntaggedFixture_EveryLetterIsBody()
    {
        // Arrange: a file without marked content, from another producer
        using var document = PdfDocument.Open(FixtureLoader.Load("canvasnet.text-embedded-truetype-font.pdf"));
        var page = document.Pages[0];

        // Act: extract by default, and the body
        var all = PdfTextExtractor.Extract(page, null, TestContext.Current.CancellationToken);
        var body = PdfTextExtractor.Extract(page, new PdfTextExtractionOptions { ContentKinds = PdfContentKinds.Body }, TestContext.Current.CancellationToken);

        // Assert: all body, and the body choice gives the text and letters of the default
        Assert.NotEmpty(all.Letters);
        Assert.All(all.Letters, letter => Assert.Equal(PdfContentKinds.Body, letter.ContentKind));
        Assert.Equal(all.Text, body.Text);
        Assert.Equal(all.Letters.Count, body.Letters.Count);
    }

    /// <summary>
    ///     Proves that choosing only artifact kinds for an untagged file gives no text, without an error or an issue.
    /// </summary>
    [Fact]
    public void PdfTextExtractor_Extract_UntaggedFixture_ArtifactChoiceGivesNothing()
    {
        // Arrange: a file without marked content, from another producer
        using var document = PdfDocument.Open(FixtureLoader.Load("canvasnet.text-embedded-truetype-font.pdf"));
        var page = document.Pages[0];

        // Act: extract the footer, and all artifacts
        var footer = PdfTextExtractor.Extract(page, new PdfTextExtractionOptions { ContentKinds = PdfContentKinds.Footer }, TestContext.Current.CancellationToken);
        var artifacts = PdfTextExtractor.Extract(page, new PdfTextExtractionOptions { ContentKinds = PdfContentKinds.Artifacts }, TestContext.Current.CancellationToken);

        // Assert: no text, no letter, no issue
        Assert.Equal(string.Empty, footer.Text);
        Assert.Empty(footer.Letters);
        Assert.Empty(footer.Issues);
        Assert.Equal(string.Empty, artifacts.Text);
        Assert.Empty(artifacts.Issues);
    }

    /// <summary>
    ///     Proves that linking a structure tree to a page honors the content kinds of its text options: with everything
    ///     extracted each artifact's type and subtype agree with the kind of its letters, and with the body only no
    ///     artifact is listed and nothing fails.
    /// </summary>
    [Fact]
    public void PdfStructureContent_Link_ContentKinds_ArtifactsAgreeWithLetterKinds()
    {
        // Arrange: a document written with PdfKit's structure writer, with a header, footer, and layout artifact
        using var built = PdfDocument.Create();
        built.Language = "en-US";
        var structure = built.StructureBuilder;
        var page = built.AddPage(PdfPageSize.A4);
        using (var document = structure.BeginElement(PdfStandardStructureType.Document))
        {
            using var paragraph = document.BeginChild(PdfStandardStructureType.P);
            var content = page.BeginContent();
            using (content.Artifact(PdfArtifactType.Pagination, PdfArtifactSubtype.Header))
            {
                content.BeginText().SetFont(PdfStandardFont.Helvetica, 12).MoveText(72, 810).ShowText("Running head").EndText();
            }

            using (content.Tag(paragraph))
            {
                content.BeginText().SetFont(PdfStandardFont.Helvetica, 12).MoveText(72, 700).ShowText("Body text").EndText();
            }

            using (content.Artifact(PdfArtifactType.Layout))
            {
                content.BeginText().SetFont(PdfStandardFont.Helvetica, 12).MoveText(72, 400).ShowText("Decoration").EndText();
            }

            using (content.Artifact(PdfArtifactType.Pagination, PdfArtifactSubtype.Footer))
            {
                content.BeginText().SetFont(PdfStandardFont.Helvetica, 12).MoveText(72, 30).ShowText("Page 1").EndText();
            }

            content.Finish();
        }

        using var reopened = PdfDocument.Open(built.ToArray());
        var tree = PdfStructureTree.Read(reopened, null, cancellationToken: TestContext.Current.CancellationToken);

        // Act: link with everything extracted, and with the body only
        var everything = PdfStructureContent.Link(tree, reopened.Pages[0], null, TestContext.Current.CancellationToken);
        var bodyOnly = PdfStructureContent.Link(
            tree,
            reopened.Pages[0],
            new PdfStructureContentOptions { Text = new PdfTextExtractionOptions { ContentKinds = PdfContentKinds.Body } },
            TestContext.Current.CancellationToken);

        // Assert: three artifacts whose type and subtype agree with the kind of their letters (an independent check
        // of the classifier)
        Assert.Equal(
            [("Pagination", "Header", PdfContentKinds.Header), ("Layout", null, PdfContentKinds.Layout), ("Pagination", "Footer", PdfContentKinds.Footer)],
            everything.Artifacts.Select(artifact => (artifact.Type?.Value, artifact.Subtype?.Value, Assert.Single(artifact.Letters.Select(letter => letter.ContentKind).Distinct()))));

        // Assert: with the body only, no artifact is listed and the body text is linked as before
        Assert.Empty(bodyOnly.Artifacts);
        Assert.All(bodyOnly.UnreferencedLetters, letter => Assert.Equal(PdfContentKinds.Body, letter.ContentKind));
        Assert.Empty(bodyOnly.UnreferencedLetters);
        Assert.Equal("Body text", bodyOnly.GetText(tree.EnumerateElements().First(element => element.StandardType?.Value == "P")));
    }

    /// <summary>
    ///     Groups the letters of a page into runs of one kind, with each run's text.
    /// </summary>
    /// <param name="text">The page text.</param>
    /// <returns>The text and kind of each run, in content order.</returns>
    private static (string Text, PdfContentKinds Kind)[] GroupByKind(PdfPageText text)
    {
        var runs = new List<(string Text, PdfContentKinds Kind)>();
        foreach (var letter in text.Letters)
        {
            if (runs.Count > 0 && runs[^1].Kind == letter.ContentKind)
            {
                runs[^1] = (runs[^1].Text + letter.Text, letter.ContentKind);
            }
            else
            {
                runs.Add((letter.Text ?? string.Empty, letter.ContentKind));
            }
        }

        return [.. runs];
    }

    /// <summary>
    ///     Opens a one-page document whose font <c>/F1</c> is the test font.
    /// </summary>
    /// <param name="content">The page's content stream text.</param>
    /// <param name="resources">Further resource entries, such as a property list dictionary.</param>
    /// <param name="more">Adds objects from number 10 on, or null.</param>
    /// <returns>The opened document; the caller disposes it.</returns>
    private static PdfDocument Open(string content, string resources = "", Action<PdfTestFileBuilder>? more = null) =>
        ExtractionTestFile.Open(
            content,
            $"/Font << /F1 5 0 R >> {resources}",
            objects: builder =>
            {
                builder.Object(5, ExtractionTestFile.TestFont());
                more?.Invoke(builder);
            });
}
