using DemaConsulting.PdfKit.Core.Tests.TestSupport;

namespace DemaConsulting.PdfKit.Core.Tests.Structure;

/// <summary>
///     Unit tests for the PdfLogicalStructure unit (with PdfLogicalElement, PdfLogicalContent, PdfLogicalPage, and the
///     reading options).
/// </summary>
/// <remarks>
///     Tagged documents are written by hand with <see cref="TaggedTestFile"/> and opened by the Document subsystem; the
///     unit reads them through <see cref="PdfStructureTree"/> and <see cref="PdfStructureContent"/>, its documented
///     dependencies, which in turn use the Extraction subsystem.
/// </remarks>
[Collection(PredefinedCMapRegistry.CollectionName)]
public class PdfLogicalStructureTests
{
    /// <summary>
    ///     Proves that a token cancelled while a later page is being read stops the read of the document with the
    ///     standard cancellation exception, so that no result is returned.
    /// </summary>
    [Fact]
    public void PdfLogicalStructure_Read_CancelledDuringLaterPage_Throws()
    {
        // Arrange: page 1 is plain; page 2 draws a form that uses a CJK font, whose predefined CMap is requested from
        // a provider that cancels the token when it is asked
        PdfPredefinedCMaps.Reset();
        using var source = new CancellationTokenSource();
        var provider = new CancelingCMapProvider(source);
        PdfPredefinedCMaps.Register(provider);
        try
        {
            using var document = TaggedTestFile.Open(
                $"/StructTreeRoot << /K << /S /Document /K [<< /S /P /Pg {TaggedTestFile.PageRef(0)} /K 0 >> << /S /P /Pg {TaggedTestFile.PageRef(1)} /K 0 >>] >> >>",
                [TaggedTestFile.Tagged("P", 0, "A"), TaggedTestFile.Tagged("P", 0, "B") + "/Fm1 Do\n"],
                builder => builder.Stream(
                    110,
                    $"/Type /XObject /Subtype /Form /BBox [0 0 612 792] /Resources << /Font << {CancelingCMapProvider.CjkFontResource} >> >>",
                    PdfTestFileBuilder.Latin1("BT /Cjk 12 Tf 72 600 Td <00410042> Tj ET")),
                resources: "/XObject << /Fm1 110 0 R >>");

            // Act / Assert: the read stops with the cancellation, after the first page was read
            Assert.Throws<OperationCanceledException>(() => PdfLogicalStructure.Read(document, null, source.Token));
            Assert.Equal(1, provider.Requests);
        }
        finally
        {
            PdfPredefinedCMaps.Reset();
        }
    }

    /// <summary>
    ///     Proves that a token that is already cancelled stops reading the logical structure of a document and of a
    ///     page, and that a live token reads them.
    /// </summary>
    [Fact]
    public void PdfLogicalStructure_Read_PreCancelledToken_Throws()
    {
        // Arrange: a tagged document with text and a cancelled token
        using var document = TaggedTestFile.Open(
            $"/StructTreeRoot << /K << /S /P /Pg {TaggedTestFile.PageRef(0)} /K 0 >> >>",
            [TaggedTestFile.Tagged("P", 0, "A")]);
        using var source = new CancellationTokenSource();
        source.Cancel();

        // Act / Assert: both reads throw the cancellation; with a live token they read the text
        Assert.Throws<OperationCanceledException>(() => PdfLogicalStructure.Read(document, null, source.Token));
        Assert.Throws<OperationCanceledException>(() => PdfLogicalStructure.ReadPage(document.Pages[0], null, source.Token));
        Assert.Equal("A", PdfLogicalStructure.Read(document, null, CancellationToken.None).Elements[0].GetText());
        Assert.Equal("A", PdfLogicalStructure.ReadPage(document.Pages[0], null, CancellationToken.None).Elements[0].GetText());
    }

    /// <summary>
    ///     Proves that a logical page exposes the extraction issues of its page and the number of its glyphs without
    ///     Unicode text, including glyphs shown by a form, and that a page without problems has none.
    /// </summary>
    [Fact]
    public void PdfLogicalPage_Issues_ExposesTextIssuesAndUnmappedCount()
    {
        // Arrange: page 1 shows text and an unknown operator and draws a form with two glyphs of a CID font without
        // ToUnicode; page 2 shows text only
        const string CidFont =
            "<< /Type /Font /Subtype /Type0 /BaseFont /CidFont /Encoding /Identity-H /DescendantFonts [<< /Type /Font /Subtype /CIDFontType2 " +
            "/BaseFont /CidFont /CIDSystemInfo << /Registry (Adobe) /Ordering (Identity) /Supplement 0 >> >>] >>";
        using var document = TaggedTestFile.Open(
            $"/StructTreeRoot << /K << /S /Document /K [<< /S /P /Pg {TaggedTestFile.PageRef(0)} /K 0 >> << /S /P /Pg {TaggedTestFile.PageRef(1)} /K 0 >>] >> >>",
            [TaggedTestFile.Tagged("P", 0, "A") + "foo\n/Fm1 Do\n", TaggedTestFile.Tagged("P", 0, "B")],
            builder => builder.Stream(
                110,
                $"/Type /XObject /Subtype /Form /BBox [0 0 612 792] /Resources << /Font << /F2 {CidFont} >> >>",
                PdfTestFileBuilder.Latin1("BT /F2 12 Tf 72 600 Td <00070008> Tj ET")),
            resources: "/XObject << /Fm1 110 0 R >>");

        // Act: read the logical structure of both pages
        var structure = PdfLogicalStructure.Read(document, null, cancellationToken: TestContext.Current.CancellationToken);
        var (first, second) = (structure.Pages[0], structure.Pages[1]);

        // Assert: page 1 reports the unknown operator and the font's unmapped glyphs with their count
        Assert.Equal(2, first.Statistics.UnmappedGlyphCount);
        Assert.Contains(first.Issues, issue => issue.Kind == PdfIssueKind.ContentOperation && issue.PageIndex == 0);
        var unmapped = Assert.Single(first.Issues, issue => issue.Kind == PdfIssueKind.UnmappedGlyphs);
        Assert.Equal((2, "CidFont", PdfContentScopeKind.Form), (unmapped.Count, unmapped.FontName, unmapped.Location!.Value.Scope.Kind));

        // Assert: page 2 is clean
        Assert.Equal(0, second.Statistics.UnmappedGlyphCount);
        Assert.Empty(second.Issues);
    }

    /// <summary>
    ///     Proves that a logical page reports the hidden glyphs of its text extraction and their reasons, and that a
    ///     page without hidden text reports none.
    /// </summary>
    [Fact]
    public void PdfLogicalPage_HiddenGlyphs_CountedWithReasons()
    {
        // Arrange: page 1 has visible tagged text and two invisible glyphs; page 2 has visible text only
        using var document = TaggedTestFile.Open(
            $"/StructTreeRoot << /K << /S /Document /K [<< /S /P /Pg {TaggedTestFile.PageRef(0)} /K 0 >> << /S /P /Pg {TaggedTestFile.PageRef(1)} /K 0 >>] >> >>",
            [TaggedTestFile.Tagged("P", 0, "A") + "BT /F1 10 Tf 3 Tr 72 500 Td (xy) Tj ET\n", TaggedTestFile.Tagged("P", 0, "B")]);

        // Act: read the logical structure of both pages
        var structure = PdfLogicalStructure.Read(document, null, cancellationToken: TestContext.Current.CancellationToken);

        // Assert: page 1 counts two glyphs hidden by render mode; page 2 has none
        Assert.Equal(2, structure.Pages[0].Statistics.HiddenGlyphCount);
        Assert.Equal(2, structure.Pages[0].Statistics.HiddenGlyphReasonCounts[PdfHiddenReasons.InvisibleRenderMode]);
        Assert.Equal(0, structure.Pages[1].Statistics.HiddenGlyphCount);
        Assert.Empty(structure.Pages[1].Statistics.HiddenGlyphReasonCounts);
    }

    /// <summary>
    ///     Proves that elements are given in tree order, not page order, with their content from the right pages.
    /// </summary>
    [Fact]
    public void PdfLogicalStructure_Read_ElementsInTreeOrderAcrossPages()
    {
        // Arrange: a heading on page 2 listed before a paragraph on page 1
        using var document = TaggedTestFile.Open(
            "/MarkInfo << /Marked true >> /StructTreeRoot << /K << /S /Document /K [101 0 R 102 0 R] >> >>",
            [TaggedTestFile.Tagged("P", 0, "First"), TaggedTestFile.Tagged("H1", 0, "Second")],
            builder => builder
                .Object(101, $"<< /S /H1 /Pg {TaggedTestFile.PageRef(1)} /K 0 >>")
                .Object(102, $"<< /S /P /Pg {TaggedTestFile.PageRef(0)} /K 0 >>"));

        // Act: read the document
        var structure = PdfLogicalStructure.Read(document, null, cancellationToken: TestContext.Current.CancellationToken);

        // Assert: tree order, each element's text and pages, and both pages read
        var root = Assert.Single(structure.Elements);
        Assert.Equal(["Document", "H1", "P"], structure.EnumerateElements().Select(element => element.Type.Value));
        Assert.Equal("SecondFirst", root.GetText());
        Assert.Equal(("Second", 1), (root.Children[0].GetText(), root.Children[0].HeadingLevel));
        Assert.Equal([1], root.Children[0].PageIndexes);
        Assert.Equal([0], root.Children[1].PageIndexes);
        Assert.Empty(root.PageIndexes);
        Assert.Equal([0, 1], structure.Pages.Select(page => page.PageIndex));
        Assert.Same(root, root.Children[0].Parent);
        Assert.Equal(2, root.Children[0].Depth);
        Assert.True(structure.IsTagged);
    }

    /// <summary>
    ///     Proves that an element's content follows its kids in order: text, child elements, images, and annotations,
    ///     with their pages and sources.
    /// </summary>
    [Fact]
    public void PdfLogicalStructure_Read_ContentInKidOrder_TextImagesAnnotations()
    {
        // Arrange: a P of "a", a Span "b", and "c"; a Link of "Go" and its annotation; a Figure with an image
        using var document = TaggedTestFile.Open(
            $"/StructTreeRoot << /K << /S /Document /Pg {TaggedTestFile.PageRef(0)} /K [<< /S /P /K [0 << /S /Span /K 1 >> 2] >> " +
            "<< /S /Link /K [3 << /Type /OBJR /Obj 120 0 R >>] >> << /S /Figure /Alt (Dot) /K 4 >>] >> >>",
            [TaggedTestFile.Tagged("P", 0, "a") + TaggedTestFile.Tagged("Span", 1, "b") + TaggedTestFile.Tagged("P", 2, "c") +
             TaggedTestFile.Tagged("Link", 3, "Go", 650) + "/Figure << /MCID 4 >> BDC q 10 0 0 10 72 500 cm /Im1 Do Q EMC\n"],
            builder => builder
                .Object(120, "<< /Type /Annot /Subtype /Link /Rect [72 645 100 665] >>")
                .Stream(130, "/Type /XObject /Subtype /Image /Width 1 /Height 1 /ColorSpace /DeviceGray /BitsPerComponent 8", [0]),
            ["/Annots [120 0 R]"],
            "/XObject << /Im1 130 0 R >>");

        // Act: read the document
        var structure = PdfLogicalStructure.Read(document, null, cancellationToken: TestContext.Current.CancellationToken);
        var (paragraph, link, figure) = (structure.Elements[0].Children[0], structure.Elements[0].Children[1], structure.Elements[0].Children[2]);

        // Assert: the kinds in kid order, with their values
        Assert.Equal(
            [PdfLogicalContentKind.Text, PdfLogicalContentKind.Element, PdfLogicalContentKind.Text],
            paragraph.Content.Select(item => item.Kind));
        Assert.Equal(("a", "c"), (paragraph.Content[0].Text, paragraph.Content[2].Text));
        Assert.Same(paragraph.Children[0], paragraph.Content[1].Element);
        Assert.Equal(-1, paragraph.Content[1].PageIndex);
        Assert.Equal([PdfLogicalContentKind.Text, PdfLogicalContentKind.Annotation], link.Content.Select(item => item.Kind));
        Assert.NotNull(link.Content[1].Annotation);
        Assert.IsType<PdfObjectReference>(link.Content[1].Source);
        var image = Assert.Single(figure.Content);
        Assert.Equal((PdfLogicalContentKind.Image, 0), (image.Kind, image.PageIndex));
        Assert.NotNull(image.Image);
        Assert.Empty(image.Letters);
        Assert.Null(image.Text);
        Assert.Equal("Dot", figure.AlternateDescription);
        Assert.Equal(2, paragraph.Content[0].Letters.Count + paragraph.Content[2].Letters.Count);
    }

    /// <summary>
    ///     Proves that reading one page keeps only the elements with content on it and their ancestors, and extracts
    ///     only that page.
    /// </summary>
    [Fact]
    public void PdfLogicalStructure_ReadPage_PrunedToPageWithAncestors()
    {
        // Arrange: two sections, each with a paragraph on its own page
        using var document = TaggedTestFile.Open(
            "/StructTreeRoot << /K << /S /Document /K [<< /S /Sect /K 101 0 R >> << /S /Sect /K 102 0 R >>] >> >>",
            [TaggedTestFile.Tagged("P", 0, "A"), TaggedTestFile.Tagged("P", 0, "B")],
            builder => builder
                .Object(101, $"<< /S /P /Pg {TaggedTestFile.PageRef(0)} /K 0 >>")
                .Object(102, $"<< /S /P /Pg {TaggedTestFile.PageRef(1)} /K 0 >>"));

        // Act: read the second page
        var structure = PdfLogicalStructure.ReadPage(document.Pages[1], null, cancellationToken: TestContext.Current.CancellationToken);

        // Assert: the document, the second section, and its paragraph only
        Assert.Equal(["Document", "Sect", "P"], structure.EnumerateElements().Select(element => element.Type.Value));
        Assert.Equal("B", structure.Elements[0].GetText());
        Assert.Equal(1, Assert.Single(structure.Pages).PageIndex);
    }

    /// <summary>
    ///     Proves the text rules: an element's replacement text replaces its subtree, while the alternate description
    ///     is not substituted.
    /// </summary>
    [Fact]
    public void PdfLogicalStructure_GetText_ActualTextReplacesSubtreeAltNotSubstituted()
    {
        // Arrange: a Span "Dr." with /ActualText (Doctor), and a Figure with /Alt (Chart) holding "X"
        using var document = TaggedTestFile.Open(
            $"/StructTreeRoot << /K << /S /Document /Pg {TaggedTestFile.PageRef(0)} /K [<< /S /Span /ActualText (Doctor) /K [<< /S /Span /K 0 >>] >> " +
            "<< /S /Figure /Alt (Chart) /K 1 >>] >> >>",
            [TaggedTestFile.Tagged("Span", 0, "Dr.") + TaggedTestFile.Tagged("Figure", 1, "X", 650)]);

        // Act: read the document
        var structure = PdfLogicalStructure.Read(document, null, cancellationToken: TestContext.Current.CancellationToken);
        var root = structure.Elements[0];

        // Assert: Doctor in place of "Dr.", X and not Chart
        Assert.Equal("DoctorX", root.GetText());
        Assert.Equal("Doctor", root.Children[0].ActualText);
        Assert.Equal("Dr.", root.Children[0].Children[0].GetText());
        Assert.Equal(("X", "Chart"), (root.Children[1].GetText(), root.Children[1].AlternateDescription));
    }

    /// <summary>
    ///     Proves that the text of an element is cut at the reading's text length limit and reported.
    /// </summary>
    /// <param name="limit">The text length limit.</param>
    /// <param name="expected">The expected text.</param>
    [Theory]
    [InlineData(3, "Hel")]
    [InlineData(0, "")]
    public void PdfLogicalStructure_GetText_MaxTextLength_Truncated(int limit, string expected)
    {
        // Arrange: a paragraph "Hello"
        using var document = TaggedTestFile.Open(
            $"/StructTreeRoot << /K << /S /P /Pg {TaggedTestFile.PageRef(0)} /K 0 >> >>",
            [TaggedTestFile.Tagged("P", 0, "Hello")]);

        // Act: read with the limit
        var structure = PdfLogicalStructure.Read(document, new PdfLogicalReadingOptions { MaxTextLength = limit }, TestContext.Current.CancellationToken);
        var text = structure.Elements[0].GetText(out var truncated);

        // Assert: cut and reported; the full text with the default limit
        Assert.Equal((expected, true), (text, truncated));
        Assert.Equal("Hello", PdfLogicalStructure.Read(document, null, cancellationToken: TestContext.Current.CancellationToken).Elements[0].GetText());
    }

    /// <summary>
    ///     Proves that a page whose text extraction was cut short by a limit is not usable, even when the letters it did
    ///     extract are all covered by the structure, and that the document verdict follows.
    /// </summary>
    [Fact]
    public void PdfLogicalStructure_IsUsable_TruncatedTextExtraction_NotUsable()
    {
        // Arrange: a fully tagged page, read with the default limit and with a limit of two letters
        using var document = TaggedTestFile.Open(
            "/StructTreeRoot << /K [101 0 R] >>",
            [TaggedTestFile.Tagged("P", 0, "Hello")],
            builder => builder.Object(101, $"<< /S /P /Pg {TaggedTestFile.PageRef(0)} /K 0 >>"));

        // Act
        var complete = PdfLogicalStructure.Read(document, null, cancellationToken: TestContext.Current.CancellationToken);
        var cut = PdfLogicalStructure.Read(document, new PdfLogicalReadingOptions { Content = new PdfStructureContentOptions { Text = new PdfTextExtractionOptions { MaxTextLength = 2 } } }, TestContext.Current.CancellationToken);

        // Assert: complete extraction is usable; the truncated one is flagged and not usable, page and document
        Assert.True(complete.IsUsable);
        Assert.True(Assert.Single(complete.Pages).IsUsable);
        Assert.True(cut.IsTruncated);
        Assert.True(Assert.Single(cut.Pages).IsTruncated);
        Assert.False(Assert.Single(cut.Pages).IsUsable);
        Assert.False(cut.IsUsable);
    }

    /// <summary>
    ///     Proves the usability verdict: per page by its text coverage against the threshold, for the document by the
    ///     summed coverage, and never for a suspect tree.
    /// </summary>
    [Fact]
    public void PdfLogicalStructure_IsUsable_CoverageThresholdPerPageAndDocument()
    {
        // Arrange: page 1 fully tagged ("Hello"); page 2 with "A" tagged and "BC" untagged
        const string Pages = "/StructTreeRoot << /K [101 0 R 102 0 R] >>";
        Action<PdfTestFileBuilder> objects = builder => builder
            .Object(101, $"<< /S /P /Pg {TaggedTestFile.PageRef(0)} /K 0 >>")
            .Object(102, $"<< /S /P /Pg {TaggedTestFile.PageRef(1)} /K 0 >>");
        string[] contents = [TaggedTestFile.Tagged("P", 0, "Hello"), TaggedTestFile.Tagged("P", 0, "A") + "BT /F1 12 Tf 72 600 Td (BC) Tj ET\n"];
        using var document = TaggedTestFile.Open(Pages, contents, objects);
        using var suspect = TaggedTestFile.Open("/MarkInfo << /Marked true /Suspects true >> " + Pages, contents, objects);

        // Act: read with the default threshold, with 0.5, and the suspect document
        var strict = PdfLogicalStructure.Read(document, null, cancellationToken: TestContext.Current.CancellationToken);
        var lenient = PdfLogicalStructure.Read(document, new PdfLogicalReadingOptions { MinimumCoverage = 0.5 }, TestContext.Current.CancellationToken);
        var suspectStructure = PdfLogicalStructure.Read(suspect, new PdfLogicalReadingOptions { MinimumCoverage = 0 }, TestContext.Current.CancellationToken);

        // Assert: page 1 usable, page 2 not (1 of 3 letters); the document at 6 of 8 only with the lower threshold
        Assert.Equal([true, false], strict.Pages.Select(page => page.IsUsable));
        Assert.Equal(6.0 / 8, strict.Coverage.TextCoverage, 10);
        Assert.False(strict.IsUsable);
        Assert.True(lenient.IsUsable);
        Assert.Equal([true, false], lenient.Pages.Select(page => page.IsUsable));
        Assert.False(suspectStructure.IsUsable);
        Assert.All(suspectStructure.Pages, page => Assert.False(page.IsUsable));
    }

    /// <summary>
    ///     Proves that a page whose references all find no content is not usable even though it has no unreferenced
    ///     text (its text coverage is 1), that a page without references or text stays usable, and that the whole is
    ///     judged by the same rule over the pages read.
    /// </summary>
    [Fact]
    public void PdfLogicalStructure_IsUsable_AllReferencesEmpty_NotUsable()
    {
        // Arrange: page 1 holds only a page number artifact but its element references MCID 0; page 2 is fully
        // tagged; page 3 is blank and unreferenced
        const string Root = "/StructTreeRoot << /K [101 0 R 102 0 R] >>";
        Action<PdfTestFileBuilder> objects = builder => builder
            .Object(101, $"<< /S /P /Pg {TaggedTestFile.PageRef(0)} /K 0 >>")
            .Object(102, $"<< /S /P /Pg {TaggedTestFile.PageRef(1)} /K 0 >>");
        const string ArtifactOnly = "/Artifact BMC BT /F1 12 Tf 72 40 Td (1) Tj ET EMC\n";
        using var document = TaggedTestFile.Open(Root, [ArtifactOnly, TaggedTestFile.Tagged("P", 0, "Hello"), string.Empty], objects);
        using var single = TaggedTestFile.Open($"/StructTreeRoot << /K << /S /P /Pg {TaggedTestFile.PageRef(0)} /K 0 >> >>", [ArtifactOnly]);

        // Act: read both documents
        var structure = PdfLogicalStructure.Read(document, null, cancellationToken: TestContext.Current.CancellationToken);
        var singleStructure = PdfLogicalStructure.Read(single, null, cancellationToken: TestContext.Current.CancellationToken);

        // Assert: the page with only empty references is not usable despite full text coverage; the others are
        Assert.Equal(1.0, structure.Pages[0].Coverage.TextCoverage);
        Assert.Equal((1, 1), (structure.Pages[0].Coverage.ReferenceCount, structure.Pages[0].Coverage.EmptyReferenceCount));
        Assert.Equal([false, true, true], structure.Pages.Select(page => page.IsUsable));
        Assert.True(structure.IsUsable);
        Assert.True(singleStructure.Tree.IsUsable);
        Assert.False(singleStructure.IsUsable);
        Assert.False(Assert.Single(singleStructure.Pages).IsUsable);
    }

    /// <summary>
    ///     Proves that artifacts and unreferenced content are kept per page only when requested.
    /// </summary>
    [Fact]
    public void PdfLogicalStructure_Read_ArtifactsKeptOnlyWhenRequested()
    {
        // Arrange: a tagged paragraph, a page number artifact, and untagged text
        using var document = TaggedTestFile.Open(
            $"/StructTreeRoot << /K << /S /P /Pg {TaggedTestFile.PageRef(0)} /K 0 >> >>",
            [TaggedTestFile.Tagged("P", 0, "Body") + "/Artifact << /Type /Pagination /Subtype /PageNum >> BDC BT /F1 12 Tf 300 30 Td (7) Tj ET EMC\n" +
             "BT /F1 12 Tf 72 600 Td (loose) Tj ET\n"]);

        // Act: read without and with the option
        var plain = PdfLogicalStructure.Read(document, null, cancellationToken: TestContext.Current.CancellationToken);
        var full = PdfLogicalStructure.Read(document, new PdfLogicalReadingOptions { IncludeArtifacts = true }, TestContext.Current.CancellationToken);

        // Assert: nothing kept by default; the artifact and the loose letters on request; coverage either way
        Assert.Empty(plain.Pages[0].Artifacts);
        Assert.Empty(plain.Pages[0].UnreferencedLetters);
        Assert.Equal(("PageNum", "7"), (Assert.Single(full.Pages[0].Artifacts).Subtype?.Value, full.Pages[0].Artifacts[0].Text));
        Assert.Equal(5, full.Pages[0].UnreferencedLetters.Count);
        Assert.Empty(full.Pages[0].UnreferencedImages);
        Assert.Empty(full.Pages[0].UnreferencedAnnotations);
        Assert.Equal(plain.Pages[0].Coverage, full.Pages[0].Coverage);
        Assert.Equal("Body", plain.Elements[0].GetText());
    }

    /// <summary>
    ///     Proves that invalid arguments are refused with the documented exceptions.
    /// </summary>
    [Fact]
    public void PdfLogicalStructure_Read_InvalidArguments_Throw()
    {
        // Arrange: a document
        using var document = TaggedTestFile.Open(string.Empty, 1);

        // Act / Assert: nulls and options out of range
        Assert.Throws<ArgumentNullException>(() => PdfLogicalStructure.Read(null!, null, cancellationToken: TestContext.Current.CancellationToken));
        Assert.Throws<ArgumentNullException>(() => PdfLogicalStructure.ReadPage(null!, null, cancellationToken: TestContext.Current.CancellationToken));
        Assert.Throws<ArgumentOutOfRangeException>(() => PdfLogicalStructure.Read(document, new PdfLogicalReadingOptions { MaxTextLength = -1 }, TestContext.Current.CancellationToken));
        Assert.Throws<ArgumentOutOfRangeException>(() => PdfLogicalStructure.Read(document, new PdfLogicalReadingOptions { MinimumCoverage = 1.5 }, TestContext.Current.CancellationToken));
        Assert.Throws<ArgumentOutOfRangeException>(() => PdfLogicalStructure.Read(document, new PdfLogicalReadingOptions { MinimumCoverage = double.NaN }, TestContext.Current.CancellationToken));
        Assert.Throws<ArgumentOutOfRangeException>(() => PdfLogicalStructure.ReadPage(document.Pages[0], new PdfLogicalReadingOptions { Structure = new PdfStructureReadOptions { MaxDepth = 0 } }, TestContext.Current.CancellationToken));
    }
}
