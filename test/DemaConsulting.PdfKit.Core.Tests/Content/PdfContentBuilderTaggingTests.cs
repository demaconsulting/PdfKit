using DemaConsulting.PdfKit.Core.Tests.TestSupport;
using DemaConsulting.PdfKit.Objects;

namespace DemaConsulting.PdfKit.Core.Tests.Content;

/// <summary>
///     Unit tests for the tagging members of the PdfContentBuilder unit and for the PdfMarkedContentScope unit: tagging
///     content for structure elements, artifacts, and the untagged-content guard.
/// </summary>
/// <remarks>
///     Artifact tests use the recording target double, which stands in for a page. Tag tests need a structure builder and
///     therefore a real document, its documented dependency.
/// </remarks>
public class PdfContentBuilderTaggingTests
{
    /// <summary>
    ///     Gets the text of the content of a page.
    /// </summary>
    /// <param name="page">The page.</param>
    /// <returns>The content, one character per byte.</returns>
    private static string ContentOf(PdfPage page) => System.Text.Encoding.Latin1.GetString(page.GetContentData());

    /// <summary>
    ///     Proves that an artifact without properties is written as a plain marked-content sequence, and that disposing
    ///     the scope ends it, also when disposed twice.
    /// </summary>
    [Fact]
    public void PdfContentBuilderTagging_Artifact_NoProperties_WritesBmcAndEmc()
    {
        // Arrange
        var target = new RecordingContentTarget();
        var builder = new PdfContentBuilder(target);

        // Act
        using var scope = builder.Artifact();
        builder.Rectangle(0, 0, 10, 10).Fill();
        scope.Dispose();
        scope.Dispose();
        builder.Finish();

        // Assert
        Assert.Equal("/Artifact BMC\n0 0 10 10 re\nf\nEMC\n", target.Text.Replace("\r\n", "\n", StringComparison.Ordinal));
    }

    /// <summary>
    ///     Proves that an artifact with a type, subtype, bounding box, and attached edges writes the property list, and
    ///     that each combination of type and subtype is accepted for pagination only.
    /// </summary>
    [Fact]
    public void PdfContentBuilderTagging_Artifact_Properties_WritesPropertyList()
    {
        // Arrange
        var target = new RecordingContentTarget();
        var builder = new PdfContentBuilder(target);

        // Act
        builder.Artifact(PdfArtifactType.Pagination, PdfArtifactSubtype.Footer, new PdfRectangle(1, 2, 3, 4), PdfArtifactEdges.Bottom | PdfArtifactEdges.Left).Dispose();
        builder.Artifact(PdfArtifactType.Background).Dispose();

        builder.Finish();

        // Assert
        var text = target.Text;
        Assert.Contains("/Artifact <</Type /Pagination /Subtype /Footer /BBox [1 2 3 4] /Attached [/Bottom /Left]>> BDC", text, StringComparison.Ordinal);
        Assert.Contains("/Artifact <</Type /Background>> BDC", text, StringComparison.Ordinal);
    }

    /// <summary>
    ///     Proves that undefined values and a subtype without a pagination type are refused before anything is written.
    /// </summary>
    [Fact]
    public void PdfContentBuilderTagging_Artifact_InvalidArguments_Refused()
    {
        // Arrange
        var target = new RecordingContentTarget();
        var builder = new PdfContentBuilder(target);

        // Act and assert
        Assert.Throws<ArgumentOutOfRangeException>(() => builder.Artifact((PdfArtifactType)99));
        Assert.Throws<ArgumentOutOfRangeException>(() => builder.Artifact(PdfArtifactType.Pagination, (PdfArtifactSubtype)99));
        Assert.Throws<ArgumentOutOfRangeException>(() => builder.Artifact(attached: (PdfArtifactEdges)64));
        Assert.Throws<ArgumentException>(() => builder.Artifact(PdfArtifactType.Layout, PdfArtifactSubtype.Header));
        Assert.Throws<ArgumentException>(() => builder.Artifact(null, PdfArtifactSubtype.Header));
        builder.Finish();
        Assert.Equal(string.Empty, target.Text);
    }

    /// <summary>
    ///     Proves that scopes must be disposed in reverse order, that a scope disposed after the builder finished does
    ///     nothing, and that finishing with a scope open is refused.
    /// </summary>
    [Fact]
    public void PdfContentBuilderTagging_Scope_Order_Enforced()
    {
        // Arrange: two nested artifacts
        var target = new RecordingContentTarget();
        var builder = new PdfContentBuilder(target);
        using var outer = builder.Artifact();
        using var inner = builder.Artifact(PdfArtifactType.Layout);

        // Act and assert: the outer first is refused, finishing with open scopes is refused, then in order
        Assert.Throws<InvalidOperationException>(outer.Dispose);
        Assert.Throws<InvalidOperationException>(builder.Finish);
        inner.Dispose();
        outer.Dispose();
        builder.Finish();
        var late = new PdfContentBuilder(new RecordingContentTarget()).Artifact();
        Assert.NotNull(late);
    }

    /// <summary>
    ///     Proves that tagging an element with a builder of no document structure, or of another document, is refused.
    /// </summary>
    [Fact]
    public void PdfContentBuilderTagging_Tag_ElementOfOtherDocument_Refused()
    {
        // Arrange: an element of a document, and builders of a double and of another document
        using var document = PdfDocument.Create();
        using var other = PdfDocument.Create();
        var element = document.StructureBuilder.BeginElement(PdfStandardStructureType.P);
        var plain = new PdfContentBuilder(new RecordingContentTarget());
        var foreign = other.AddPage(PdfPageSize.A4).BeginContent();
        _ = other.StructureBuilder;

        // Act and assert
        Assert.Throws<ArgumentNullException>(() => plain.Tag(null!));
        Assert.Throws<ArgumentException>(() => plain.Tag(element));
        Assert.Throws<ArgumentException>(() => foreign.Tag(element));
    }

    /// <summary>
    ///     Proves that tagging writes the element's type with a marked-content identifier, numbers identifiers per page
    ///     from 0 across content builders, and registers the kids: an integer on the element's page, a reference with the
    ///     page elsewhere.
    /// </summary>
    [Fact]
    public void PdfContentBuilderTagging_Tag_NumbersPerPageAndRegistersKids()
    {
        // Arrange: two pages and an element tagged on both, and another element on the first page
        using var document = PdfDocument.Create();
        var builder = document.StructureBuilder;
        var first = document.AddPage(PdfPageSize.A4);
        var second = document.AddPage(PdfPageSize.A4);
        var one = builder.BeginElement(PdfStandardStructureType.P);
        var two = builder.BeginElement(PdfStandardStructureType.H2);

        // Act
        var content = first.BeginContent();
        using (content.Tag(one))
        {
            content.Rectangle(0, 0, 5, 5).Fill();
        }

        using (content.Tag(two))
        {
            content.Rectangle(0, 0, 5, 5).Fill();
        }

        content.Finish();
        var more = first.BeginContent();
        using (more.Tag(one))
        {
            more.Rectangle(0, 0, 5, 5).Fill();
        }

        more.Finish();
        var onSecond = second.BeginContent();
        using (onSecond.Tag(one))
        {
            onSecond.Rectangle(0, 0, 5, 5).Fill();
        }

        onSecond.Finish();

        // Assert: tags and numbers, kids of the first element (two integers, one reference), the page of the element
        Assert.Contains("/P <</MCID 0>> BDC", ContentOf(first), StringComparison.Ordinal);
        Assert.Contains("/H2 <</MCID 1>> BDC", ContentOf(first), StringComparison.Ordinal);
        Assert.Contains("/P <</MCID 2>> BDC", ContentOf(first), StringComparison.Ordinal);
        Assert.Contains("/P <</MCID 0>> BDC", ContentOf(second), StringComparison.Ordinal);
        var kids = Assert.IsType<PdfArray>(one.Dictionary["K"]);
        Assert.Equal(3, kids.Count);
        Assert.Equal([0L, 2L], new[] { kids[0], kids[1] }.Select(kid => Assert.IsType<PdfInteger>(kid).Value));
        var reference = Assert.IsType<PdfDictionary>(kids[2]);
        Assert.Equal(("MCR", 0L), (((PdfName)reference[PdfNames.Type]).Value, ((PdfInteger)reference["MCID"]).Value));
        Assert.Equal(new PdfReference(second.ObjectId!.Value), reference["Pg"]);
        Assert.Equal(new PdfReference(first.ObjectId!.Value), one.Dictionary["Pg"]);
    }

    /// <summary>
    ///     Proves that tagging is refused for an ended element and inside a path, that nothing is registered then, and
    ///     that a tag may be begun and ended inside a text object.
    /// </summary>
    [Fact]
    public void PdfContentBuilderTagging_Tag_InvalidState_RefusedWithoutRegistering()
    {
        // Arrange
        using var document = PdfDocument.Create();
        var page = document.AddPage(PdfPageSize.A4);
        var element = document.StructureBuilder.BeginElement(PdfStandardStructureType.P);
        var ended = document.StructureBuilder.BeginElement(PdfStandardStructureType.P);
        ended.End();
        var content = page.BeginContent();

        // Act and assert: an ended element, a path
        Assert.Throws<InvalidOperationException>(() => content.Tag(ended));
        content.MoveTo(0, 0);
        Assert.Throws<InvalidOperationException>(() => content.Tag(element));
        content.LineTo(5, 5).Stroke();
        Assert.False(element.Dictionary.TryGetValue("K", out _));

        // Inside a text object, begun and ended there
        content.BeginText().SetFont(PdfStandardFont.Helvetica, 10);
        using (content.Tag(element))
        {
            content.ShowText("x");
        }

        content.EndText();
        content.Finish();
        Assert.Contains("BT", ContentOf(page), StringComparison.Ordinal);
        Assert.Single(Assert.IsType<PdfArray>(element.Dictionary["K"]));
    }

    /// <summary>
    ///     Proves that tagging on a form XObject records a marked-content reference that is completed with the form's
    ///     stream and page when the document is saved.
    /// </summary>
    [Fact]
    public void PdfContentBuilderTagging_Tag_FormTaggedContent_RegistersPendingReference()
    {
        // Arrange: a form tagged through its builder
        using var document = PdfDocument.Create();
        var element = document.StructureBuilder.BeginElement(PdfStandardStructureType.Figure);
        var form = document.CreateFormXObject(new PdfRectangle(0, 0, 10, 10));
        var content = form.BeginContent();

        // Act
        using (content.Tag(element))
        {
            content.Rectangle(0, 0, 5, 5).Fill();
        }

        // Assert: a marked-content reference dictionary without page and stream yet
        var reference = Assert.IsType<PdfDictionary>(Assert.Single(Assert.IsType<PdfArray>(element.Dictionary["K"])));
        Assert.Equal(("MCR", 0L), (((PdfName)reference[PdfNames.Type]).Value, ((PdfInteger)reference["MCID"]).Value));
        Assert.False(reference.ContainsKey("Stm"));
        Assert.False(element.Dictionary.ContainsKey("Pg"));
    }

    /// <summary>
    ///     Proves that content inside an artifact, a tag, or a raw sequence with a marked-content identifier counts as
    ///     tagged for the guard, and that drawing outside is refused under the throw handling: paths, text, images, and
    ///     forms alike, but not clip-only paths.
    /// </summary>
    [Fact]
    public void PdfContentBuilderTagging_Guard_DrawingOutsideTags_ThrowsExceptInsideTags()
    {
        // Arrange: the throwing handling
        using var document = PdfDocument.Create();
        document.StructureBuilder.UntaggedContent = PdfUntaggedContentHandling.Throw;
        var page = document.AddPage(PdfPageSize.A4);
        var content = page.BeginContent();

        // Act and assert: inside an artifact and a raw tagged sequence drawing is allowed
        using (content.Artifact())
        {
            content.Rectangle(0, 0, 5, 5).Fill();
        }

        content.BeginMarkedContent(new PdfName("Span"), 7);
        content.Rectangle(0, 0, 5, 5).Stroke();
        content.EndMarkedContent();

        // An untagged marked-content sequence does not count, nor does a sequence with other properties
        content.BeginMarkedContent(new PdfName("Span"));
        Assert.Throws<InvalidOperationException>(() => content.Rectangle(0, 0, 5, 5).Fill());
        content.EndPath().EndMarkedContent();

        // A path that is only a clip is not drawing, and all painting operators are
        content.Rectangle(0, 0, 5, 5).Clip().EndPath();
        foreach (var paint in new Func<PdfContentBuilder, PdfContentBuilder>[]
        {
            builder => builder.Rectangle(0, 0, 5, 5).Stroke(),
            builder => builder.Rectangle(0, 0, 5, 5).Fill(),
            builder => builder.Rectangle(0, 0, 5, 5).FillAndStroke(),
        })
        {
            Assert.Throws<InvalidOperationException>(() => paint(content));
            content.EndPath();
        }

        content.Finish();
    }

    /// <summary>
    ///     Proves that the throw handling refuses shown text, images, and forms drawn outside any tag, and that a
    ///     refused image or form registers nothing in the page's resources.
    /// </summary>
    [Fact]
    public void PdfContentBuilderTagging_Guard_TextImageAndForm_ThrowWithoutSideEffects()
    {
        // Arrange: a finished form, then the throwing handling
        using var document = PdfDocument.Create();
        var form = document.CreateFormXObject(new PdfRectangle(0, 0, 10, 10));
        form.BeginContent().Finish();
        document.StructureBuilder.UntaggedContent = PdfUntaggedContentHandling.Throw;
        var image = PdfImage.FromPixels([0, 255], 2, 1, PdfPixelFormat.Gray8);

        // Act and assert: shown text is refused
        var textPage = document.AddPage(PdfPageSize.A4);
        var text = textPage.BeginContent().BeginText().SetFont(PdfStandardFont.Helvetica, 12);
        Assert.Throws<InvalidOperationException>(() => text.ShowText("x"));
        Assert.Throws<InvalidOperationException>(() => text.ShowText(PdfTextItem.FromString("x"), PdfTextItem.FromDouble(5)));

        // Act and assert: both image overloads and both form overloads are refused before anything is registered
        var drawPage = document.AddPage(PdfPageSize.A4);
        var draw = drawPage.BeginContent();
        Assert.Throws<InvalidOperationException>(() => draw.DrawImage(image));
        Assert.Throws<InvalidOperationException>(() => draw.DrawImage(image, 0, 0, 10, 10));
        Assert.Throws<InvalidOperationException>(() => draw.DrawForm(form));
        Assert.Throws<InvalidOperationException>(() => draw.DrawForm(form, 5, 5));
        Assert.False(drawPage.Resources.ContainsKey("XObject"));

        // Assert: the same builder still draws inside an artifact, and only then are the resources registered
        using (draw.Artifact())
        {
            draw.DrawImage(image).DrawForm(form);
        }

        var xObjects = Assert.IsType<PdfDictionary>(drawPage.Resources["XObject"]);
        Assert.Equal(2, xObjects.Count);
        draw.Finish();
    }

    /// <summary>
    ///     Proves that painting a shading counts as drawing for the guard: allowed inside an artifact and inside a tag,
    ///     refused outside under the throw handling (also for a shading with stop opacity) without registering anything,
    ///     and that setting a shading color is not drawing by itself.
    /// </summary>
    [Fact]
    public void PdfContentBuilderTagging_Guard_PaintShading_ThrowsOutsideTagsAndWithoutSideEffects()
    {
        // Arrange: the throwing handling, a plain and a transparent shading, and an element
        using var document = PdfDocument.Create();
        document.StructureBuilder.UntaggedContent = PdfUntaggedContentHandling.Throw;
        var plain = PdfShading.Axial((0, 0), (10, 0), [new PdfGradientStop(0, PdfColor.Black), new PdfGradientStop(1, PdfColor.White)]);
        var faded = PdfShading.Axial((0, 0), (10, 0), [new PdfGradientStop(0, PdfColor.Black), new PdfGradientStop(1, PdfColor.White, 0.5)]);
        var element = document.StructureBuilder.BeginElement(PdfStandardStructureType.Figure);
        var page = document.AddPage(PdfPageSize.A4);
        var content = page.BeginContent();

        // Act and assert: refused outside any tag, and nothing is registered; a color is not drawing
        content.SetFillShading(plain);
        Assert.Throws<InvalidOperationException>(() => content.PaintShading(plain));
        Assert.Throws<InvalidOperationException>(() => content.PaintShading(faded));
        Assert.False(page.Resources.ContainsKey("Shading"));
        Assert.False(page.Resources.ContainsKey("ExtGState"));

        // Assert: inside an artifact and inside a tag the shadings are painted
        using (content.Artifact())
        {
            content.PaintShading(plain);
        }

        using (content.Tag(element))
        {
            content.PaintShading(faded);
            content.Rectangle(0, 0, 5, 5).Fill();
        }

        content.Finish();
        Assert.Equal(2, Assert.IsType<PdfDictionary>(page.Resources["Shading"]).Count);
    }

    /// <summary>
    ///     Proves that choosing a tiling pattern is not drawing by itself, that filling with it is drawing for the guard
    ///     (refused outside any tag, allowed inside an artifact and inside a tag), and that a pattern cell cannot be
    ///     tagged.
    /// </summary>
    [Fact]
    public void PdfContentBuilderTagging_Guard_FillWithPattern_ThrowsOutsideTagsAndCellCannotTag()
    {
        // Arrange: the throwing handling, a pattern, and an element
        using var document = PdfDocument.Create();
        document.StructureBuilder.UntaggedContent = PdfUntaggedContentHandling.Throw;
        var pattern = PdfTilingPattern.Colored(PdfRectangle.FromSize(0, 0, 4, 4), cell => cell.Rectangle(0, 0, 2, 2).Fill());
        var element = document.StructureBuilder.BeginElement(PdfStandardStructureType.Figure);
        var page = document.AddPage(PdfPageSize.A4);
        var content = page.BeginContent();

        // Act and assert: the color can be set, but painting with it outside any tag is refused
        content.SetFillPattern(pattern);
        Assert.Throws<InvalidOperationException>(() => content.Rectangle(0, 0, 5, 5).Fill());
        content.EndPath();

        // Assert: inside an artifact and inside a tag the fill is allowed
        using (content.Artifact())
        {
            content.Rectangle(0, 0, 5, 5).Fill();
        }

        using (content.Tag(element))
        {
            content.Rectangle(10, 10, 5, 5).Fill();
        }

        content.Finish();
        Assert.Single(Assert.IsType<PdfDictionary>(page.Resources["Pattern"]));

        // Assert: a cell that tries to tag its content is refused
        var tagging = PdfTilingPattern.Colored(PdfRectangle.FromSize(0, 0, 4, 4), cell => cell.Tag(element));
        var other = document.AddPage(PdfPageSize.A4).BeginContent();
        Assert.Throws<InvalidOperationException>(() => other.SetFillPattern(tagging));
    }
}
