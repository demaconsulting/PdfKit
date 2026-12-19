using DemaConsulting.PdfKit.Content;
using DemaConsulting.PdfKit.Core.Tests.TestSupport;
using DemaConsulting.PdfKit.Objects;

namespace DemaConsulting.PdfKit.Core.Tests.Content;

/// <summary>
///     Unit tests for the shading members of the PdfContentBuilder unit (<c>PaintShading</c>, <c>SetFillShading</c>,
///     and <c>SetStrokeShading</c>), and for the shading and shading pattern caching of the document resource cache.
/// </summary>
/// <remarks>
///     The tests use the recording target double, which stands in for a page, and real documents where the page or
///     the form is the subject. The shading, the resource registry, the resource cache, and the soft mask definition
///     are documented dependencies used as they are.
/// </remarks>
public class PdfContentBuilderShadingTests
{
    /// <summary>
    ///     A red-to-blue gradient.
    /// </summary>
    private static readonly PdfGradientStop[] RedToBlue =
    [
        new PdfGradientStop(0, PdfColor.FromRgb(1, 0, 0)),
        new PdfGradientStop(1, PdfColor.FromRgb(0, 0, 1)),
    ];

    /// <summary>
    ///     A red-to-transparent gradient.
    /// </summary>
    private static readonly PdfGradientStop[] Fading =
    [
        new PdfGradientStop(0, PdfColor.FromRgb(1, 0, 0)),
        new PdfGradientStop(1, PdfColor.FromRgb(1, 0, 0), 0),
    ];

    /// <summary>
    ///     Proves that an opaque shading is painted with the sh operator under a name in the /Shading resources, and
    ///     that the shading dictionary is added to the document.
    /// </summary>
    [Fact]
    public void PdfContentBuilder_PaintShading_Opaque_WritesShOperatorAndResources()
    {
        // Arrange
        var target = new RecordingContentTarget();
        var shading = PdfShading.Axial((0, 0), (100, 0), RedToBlue);

        // Act
        new PdfContentBuilder(target).PaintShading(shading).Finish();

        // Assert: one object, the shading, named /Sh1
        Assert.Equal("/Sh1 sh\n", target.Text);
        var dictionary = Assert.IsType<PdfDictionary>(Assert.Single(target.Objects.Objects));
        Assert.Equal(2, ((PdfInteger)dictionary["ShadingType"]).Value);
        Assert.Equal(new PdfReference(1, 0), target.Category("Shading")["Sh1"]);
    }

    /// <summary>
    ///     Proves that two shadings get the names /Sh1 and /Sh2, and that the same shading used twice is one object under
    ///     one name.
    /// </summary>
    [Fact]
    public void PdfContentBuilder_PaintShading_TwoShadingsAndRepeat_NamedOncePerShading()
    {
        // Arrange
        var target = new RecordingContentTarget();
        var first = PdfShading.Axial((0, 0), (100, 0), RedToBlue);
        var second = PdfShading.Radial((0, 0), 0, (0, 0), 10, RedToBlue);

        // Act
        new PdfContentBuilder(target).PaintShading(first).PaintShading(second).PaintShading(first).Finish();

        // Assert
        Assert.Equal("/Sh1 sh\n/Sh2 sh\n/Sh1 sh\n", target.Text);
        Assert.Equal(2, target.Objects.Objects.Count);
        Assert.Equal(2, target.Category("Shading").Count);
    }

    /// <summary>
    ///     Proves that a shading painted on two pages of one document is one object of the document, and that two
    ///     separately created equal shadings are two.
    /// </summary>
    [Fact]
    public void PdfContentBuilder_PaintShading_TwoPagesSameShading_OneDocumentObject()
    {
        // Arrange
        using var document = PdfDocument.Create();
        var shading = PdfShading.Axial((0, 0), (100, 0), RedToBlue);
        var twin = PdfShading.Axial((0, 0), (100, 0), RedToBlue);

        // Act
        var pages = new[] { PdfPageSize.A4, PdfPageSize.A4 }.Select(size => document.AddPage(size)).ToArray();
        pages[0].BeginContent().PaintShading(shading).PaintShading(twin).Finish();
        pages[1].BeginContent().PaintShading(shading).Finish();

        // Assert: the pages' /Sh1 are the same object, the twin is another
        var first = Assert.IsType<PdfDictionary>(pages[0].Resources.Get("Shading"));
        var second = Assert.IsType<PdfDictionary>(pages[1].Resources.Get("Shading"));
        Assert.Equal(first["Sh1"], second["Sh1"]);
        Assert.NotEqual(first["Sh1"], first["Sh2"]);
    }

    /// <summary>
    ///     Proves that painting a shading is refused in a path, in a text object, and after Finish, that null is
    ///     refused, and that a refused call writes and registers nothing.
    /// </summary>
    [Fact]
    public void PdfContentBuilder_PaintShading_InPathTextOrAfterFinish_ThrowsInvalidOperationException()
    {
        // Arrange
        var target = new RecordingContentTarget();
        var shading = PdfShading.Axial((0, 0), (100, 0), RedToBlue);
        var builder = new PdfContentBuilder(target);

        // Act and assert: null, in a path, in a text object
        Assert.Throws<ArgumentNullException>(() => builder.PaintShading(null!));
        builder.MoveTo(0, 0);
        Assert.Throws<InvalidOperationException>(() => builder.PaintShading(shading));
        builder.LineTo(1, 1).EndPath();
        builder.BeginText();
        Assert.Throws<InvalidOperationException>(() => builder.PaintShading(shading));
        builder.EndText();
        builder.Finish();
        Assert.Throws<InvalidOperationException>(() => builder.PaintShading(shading));

        // Assert: nothing was registered
        Assert.Empty(target.Objects.Objects);
        Assert.False(target.Resources.ContainsKey("Shading"));
    }

    /// <summary>
    ///     Proves that a shading with stop opacity is painted as q, a graphics state with a luminosity soft mask, sh, and
    ///     Q, and that the mask group paints a DeviceGray shading.
    /// </summary>
    [Fact]
    public void PdfContentBuilder_PaintShading_StopOpacity_WritesQGsShQWithLuminosityMask()
    {
        // Arrange
        var target = new RecordingContentTarget();
        var shading = PdfShading.Axial((0, 0), (100, 0), Fading);

        // Act
        new PdfContentBuilder(target).PaintShading(shading).Finish();

        // Assert: gray shading (1), mask group form (2), graphics state (3), shading (4)
        Assert.Equal("q\n/GS1 gs\n/Sh1 sh\nQ\n", target.Text);
        Assert.Equal(4, target.Objects.Objects.Count);
        var mask = Assert.IsType<PdfDictionary>(Assert.IsType<PdfDictionary>(target.Objects.Objects[2])["SMask"]);
        Assert.Equal(new PdfName("Luminosity"), mask["S"]);
        Assert.Equal(new PdfReference(2, 0), mask["G"]);
        Assert.Equal(new PdfName("DeviceGray"), Assert.IsType<PdfDictionary>(target.Objects.Objects[0])["ColorSpace"]);
        Assert.Equal(new PdfName("DeviceRGB"), Assert.IsType<PdfDictionary>(target.Objects.Objects[3])["ColorSpace"]);
        Assert.Equal(new PdfReference(4, 0), target.Category("Shading")["Sh1"]);
        Assert.Equal(new PdfReference(3, 0), target.Category("ExtGState")["GS1"]);
    }

    /// <summary>
    ///     Proves that painting a transparent shading twice, and on two targets of one document, shares the graphics
    ///     state, the mask group form, and the shading.
    /// </summary>
    [Fact]
    public void PdfContentBuilder_PaintShading_StopOpacityTwice_SharesExtGStateAndMaskForm()
    {
        // Arrange: two targets of one document
        var first = new RecordingContentTarget();
        var second = new RecordingContentTarget(first.ResourceCache);
        var shading = PdfShading.Axial((0, 0), (100, 0), Fading);

        // Act
        new PdfContentBuilder(first).PaintShading(shading).PaintShading(shading).Finish();
        new PdfContentBuilder(second).PaintShading(shading).Finish();

        // Assert: the four objects of the first painting only
        Assert.Equal("q\n/GS1 gs\n/Sh1 sh\nQ\nq\n/GS1 gs\n/Sh1 sh\nQ\n", first.Text);
        Assert.Equal(4, first.Objects.Objects.Count);
        Assert.Single(first.Objects.Objects.OfType<PdfStream>());
        Assert.Equal(first.Category("ExtGState")["GS1"], second.Category("ExtGState")["GS1"]);
        Assert.Equal(first.Category("Shading")["Sh1"], second.Category("Shading")["Sh1"]);
    }

    /// <summary>
    ///     Proves that names that the resources already hold are not overwritten: the shading gets the next free
    ///     name.
    /// </summary>
    [Fact]
    public void PdfContentBuilder_PaintShading_ExistingNames_NotOverwritten()
    {
        // Arrange: resources that hold /Sh1 and /GS1 from another producer
        var target = new RecordingContentTarget();
        target.Resources["Shading"] = new PdfDictionary { ["Sh1"] = new PdfReference(90, 0) };
        target.Resources["ExtGState"] = new PdfDictionary { ["GS1"] = new PdfReference(91, 0) };

        // Act
        new PdfContentBuilder(target)
            .PaintShading(PdfShading.Axial((0, 0), (1, 0), RedToBlue))
            .PaintShading(PdfShading.Axial((0, 0), (1, 0), Fading))
            .Finish();

        // Assert
        Assert.Equal("/Sh2 sh\nq\n/GS2 gs\n/Sh3 sh\nQ\n", target.Text);
        Assert.Equal(new PdfReference(90, 0), target.Category("Shading")["Sh1"]);
        Assert.Equal(new PdfReference(91, 0), target.Category("ExtGState")["GS1"]);
    }

    /// <summary>
    ///     Proves that a shading painted in a form XObject is registered in the form's own resources.
    /// </summary>
    [Fact]
    public void PdfContentBuilder_PaintShading_InForm_RegistersInFormResources()
    {
        // Arrange
        var target = new RecordingContentTarget();
        var form = new PdfFormXObject(target.ResourceCache, new PdfRectangle(0, 0, 10, 10), PdfMatrix.Identity, null);

        // Act
        form.BeginContent().PaintShading(PdfShading.Axial((0, 0), (10, 0), RedToBlue)).Finish();

        // Assert
        var stream = target.Objects.GetStream(form.Reference!);
        var resources = Assert.IsType<PdfDictionary>(stream.Dictionary["Resources"]);
        Assert.Equal(new PdfReference(1, 0), Assert.IsType<PdfDictionary>(resources["Shading"])["Sh1"]);
        Assert.False(target.Resources.ContainsKey("Shading"));
    }

    /// <summary>
    ///     Proves that a shading painted on a page of a disposed document is refused.
    /// </summary>
    [Fact]
    public void PdfContentBuilder_PaintShading_DisposedDocument_ThrowsObjectDisposedException()
    {
        // Arrange
        using var document = PdfDocument.Create();
        var content = document.AddPage(PdfPageSize.A4).BeginContent();
        var shading = PdfShading.Axial((0, 0), (10, 0), RedToBlue);
        document.Dispose();

        // Act and assert
        Assert.Throws<ObjectDisposedException>(() => content.PaintShading(shading));
    }

    /// <summary>
    ///     Proves that a shading color is selected with the pattern color space and the scn operator, with the pattern
    ///     in the /Pattern resources whose dictionary refers to the shading, and that no matrix is written for the
    ///     identity.
    /// </summary>
    [Fact]
    public void PdfContentBuilder_SetFillShading_WritesPatternColorSpaceAndScn()
    {
        // Arrange
        var target = new RecordingContentTarget();
        var shading = PdfShading.Axial((0, 0), (100, 0), RedToBlue);

        // Act
        new PdfContentBuilder(target).SetFillShading(shading).Rectangle(0, 0, 10, 10).Fill().Finish();

        // Assert: the shading (1) and the pattern (2)
        Assert.Equal("/Pattern cs\n/P1 scn\n0 0 10 10 re\nf\n", target.Text);
        Assert.Equal(2, target.Objects.Objects.Count);
        var pattern = Assert.IsType<PdfDictionary>(target.Objects.Objects[1]);
        Assert.Equal(new PdfName("Pattern"), pattern["Type"]);
        Assert.Equal(2, ((PdfInteger)pattern["PatternType"]).Value);
        Assert.Equal(new PdfReference(1, 0), pattern["Shading"]);
        Assert.False(pattern.ContainsKey("Matrix"));
        Assert.Equal(new PdfReference(2, 0), target.Category("Pattern")["P1"]);
        Assert.False(target.Resources.ContainsKey("Shading"));
    }

    /// <summary>
    ///     Proves that the stroke variant writes the uppercase operators.
    /// </summary>
    [Fact]
    public void PdfContentBuilder_SetStrokeShading_WritesUppercaseOperators()
    {
        // Arrange
        var target = new RecordingContentTarget();

        // Act
        new PdfContentBuilder(target)
            .SetStrokeShading(PdfShading.Radial((5, 5), 0, (5, 5), 5, RedToBlue))
            .Rectangle(0, 0, 10, 10)
            .Stroke()
            .Finish();

        // Assert
        Assert.Equal("/Pattern CS\n/P1 SCN\n0 0 10 10 re\nS\n", target.Text);
    }

    /// <summary>
    ///     Proves that a matrix is written to the pattern dictionary as it is, relative to the default coordinate system.
    /// </summary>
    [Fact]
    public void PdfContentBuilder_SetFillShading_Matrix_WrittenInPatternDictionary()
    {
        // Arrange
        var target = new RecordingContentTarget();

        // Act
        new PdfContentBuilder(target)
            .SetFillShading(PdfShading.Axial((0, 0), (1, 0), RedToBlue), new PdfMatrix(100, 0, 0, 50, 72, 600))
            .Finish();

        // Assert
        var pattern = Assert.IsType<PdfDictionary>(target.Objects.Objects[1]);
        Assert.Equal(
            [100.0, 0, 0, 50, 72, 600],
            Assert.IsType<PdfArray>(pattern["Matrix"]).Select(item => ((PdfNumber)item).ToDouble()));
    }

    /// <summary>
    ///     Proves that the same shading and matrix are one pattern object, and that another matrix is another pattern
    ///     object over the same shading object, for fill and stroke alike.
    /// </summary>
    [Fact]
    public void PdfContentBuilder_SetFillShading_SameAndDifferentMatrix_PatternsSharedPerMatrix()
    {
        // Arrange
        var target = new RecordingContentTarget();
        var shading = PdfShading.Axial((0, 0), (1, 0), RedToBlue);
        var moved = PdfMatrix.Translation(10, 0);

        // Act
        new PdfContentBuilder(target)
            .SetFillShading(shading)
            .SetStrokeShading(shading, PdfMatrix.Identity)
            .SetFillShading(shading, moved)
            .SetStrokeShading(shading, moved)
            .Finish();

        // Assert: one shading, two patterns, named /P1 and /P2
        Assert.Equal("/Pattern cs\n/P1 scn\n/Pattern CS\n/P1 SCN\n/Pattern cs\n/P2 scn\n/Pattern CS\n/P2 SCN\n", target.Text);
        Assert.Equal(3, target.Objects.Objects.Count);
        Assert.Equal(
            Assert.IsType<PdfDictionary>(target.Objects.Objects[1])["Shading"],
            Assert.IsType<PdfDictionary>(target.Objects.Objects[2])["Shading"]);
    }

    /// <summary>
    ///     Proves that a shading color can be set inside a text object, where color operators are allowed.
    /// </summary>
    [Fact]
    public void PdfContentBuilder_SetFillShading_InTextObject_Allowed()
    {
        // Arrange
        var target = new RecordingContentTarget();

        // Act
        new PdfContentBuilder(target)
            .BeginText()
            .SetFillShading(PdfShading.Axial((0, 0), (100, 0), RedToBlue))
            .SetFont(PdfStandardFont.Helvetica, 12)
            .ShowText("Gradient")
            .EndText()
            .Finish();

        // Assert
        Assert.StartsWith("BT\n/Pattern cs\n/P1 scn\n", target.Text, StringComparison.Ordinal);
    }

    /// <summary>
    ///     Proves that a shading with stop opacity cannot be a fill or stroke color, that null is refused, and that
    ///     nothing is written or registered by the refused calls.
    /// </summary>
    [Fact]
    public void PdfContentBuilder_SetFillShading_StopOpacity_ThrowsArgumentException()
    {
        // Arrange
        var target = new RecordingContentTarget();
        var builder = new PdfContentBuilder(target);
        var shading = PdfShading.Axial((0, 0), (1, 0), Fading);

        // Act and assert
        Assert.Throws<ArgumentException>(() => builder.SetFillShading(shading));
        Assert.Throws<ArgumentException>(() => builder.SetStrokeShading(shading));
        Assert.Throws<ArgumentNullException>(() => builder.SetFillShading(null!));
        Assert.Throws<ArgumentNullException>(() => builder.SetStrokeShading(null!));
        builder.Finish();
        Assert.Equal(string.Empty, target.Text);
        Assert.Empty(target.Objects.Objects);
    }

    /// <summary>
    ///     Proves that a shading color is refused in a path, after a clip, and after Finish, before anything is
    ///     registered.
    /// </summary>
    [Fact]
    public void PdfContentBuilder_SetFillShading_InPath_ThrowsInvalidOperationException()
    {
        // Arrange
        var target = new RecordingContentTarget();
        var shading = PdfShading.Axial((0, 0), (1, 0), RedToBlue);
        var builder = new PdfContentBuilder(target).Rectangle(0, 0, 1, 1);

        // Act and assert: in a path, and while a clip is pending
        Assert.Throws<InvalidOperationException>(() => builder.SetFillShading(shading));
        Assert.Throws<InvalidOperationException>(() => builder.SetStrokeShading(shading));
        builder.Clip();
        Assert.Throws<InvalidOperationException>(() => builder.SetFillShading(shading));
        builder.EndPath().Finish();
        Assert.Throws<InvalidOperationException>(() => builder.SetFillShading(shading));
        Assert.Empty(target.Objects.Objects);
    }

    /// <summary>
    ///     Proves that the resource cache returns one reference per shading instance and one per shading instance and
    ///     matrix for patterns, and refuses null.
    /// </summary>
    [Fact]
    public void DocumentResourceCache_GetShadingAndPattern_RepeatedUse_ReferencesShared()
    {
        // Arrange
        var objects = new TestImageCollector();
        var cache = new DocumentResourceCache(objects.Add, new TestObjectResolver());
        var shading = PdfShading.Axial((0, 0), (1, 0), RedToBlue);
        var other = PdfShading.Axial((0, 0), (1, 0), RedToBlue);

        // Act
        var first = cache.GetShading(shading);
        var again = cache.GetShading(shading);
        var second = cache.GetShading(other);
        var pattern = cache.GetShadingPattern(shading, PdfMatrix.Identity);
        var patternAgain = cache.GetShadingPattern(shading, new PdfMatrix(1, 0, 0, 1, 0, 0));
        var moved = cache.GetShadingPattern(shading, PdfMatrix.Translation(1, 1));
        var otherPattern = cache.GetShadingPattern(other, PdfMatrix.Identity);

        // Assert
        Assert.Equal(first, again);
        Assert.NotEqual(first, second);
        Assert.Equal(pattern, patternAgain);
        Assert.NotEqual(pattern, moved);
        Assert.NotEqual(pattern, otherPattern);
        Assert.Equal(5, objects.Objects.Count);
        Assert.Throws<ArgumentNullException>(() => cache.GetShading(null!));
        Assert.Throws<ArgumentNullException>(() => cache.GetShadingPattern(null!, PdfMatrix.Identity));
    }
}
