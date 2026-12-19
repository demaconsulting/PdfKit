using System.Text;
using DemaConsulting.PdfKit.Content;
using DemaConsulting.PdfKit.Core.Tests.TestSupport;
using DemaConsulting.PdfKit.Objects;

namespace DemaConsulting.PdfKit.Core.Tests.Content;

/// <summary>
///     Unit tests for the PdfTilingPattern unit and its options, and for the tiling pattern caching of the document
///     resource cache.
/// </summary>
/// <remarks>
///     The tests draw patterns through a builder on the recording target double, which stands in for a page, and
///     inspect the objects its resource cache adds. The content builder, the resource registry, the resource cache,
///     and the stream content target are documented dependencies used as they are.
/// </remarks>
public class PdfTilingPatternTests
{
    /// <summary>
    ///     The cell of a 10 by 20 pattern.
    /// </summary>
    private static readonly PdfRectangle Cell = PdfRectangle.FromSize(0, 0, 10, 20);

    /// <summary>
    ///     Proves that a colored pattern is written as a type 1 pattern stream with its cell content, bounding box,
    ///     steps, and resources, and that nothing is written until the pattern is used.
    /// </summary>
    [Fact]
    public void PdfTilingPattern_Colored_WritesType1StreamWithCellContentBboxStepsAndResources()
    {
        // Arrange: a cell that draws a rectangle
        var pattern = PdfTilingPattern.Colored(Cell, cell => cell.SetFillColor(PdfColor.FromRgb(1, 0, 0)).Rectangle(0, 0, 5, 5).Fill());

        // Act
        var target = Apply(pattern);

        // Assert: the stream is the only object, named /P1, and holds the cell content
        var stream = target.Objects.GetStream(new PdfReference(1, 0));
        Assert.Equal(new PdfReference(1, 0), target.Category("Pattern")["P1"]);
        Assert.Equal(new PdfName("Pattern"), stream.Dictionary["Type"]);
        Assert.Equal(1, TestImageCollector.GetInteger(stream.Dictionary, "PatternType"));
        Assert.Equal(1, TestImageCollector.GetInteger(stream.Dictionary, "PaintType"));
        Assert.Equal(1, TestImageCollector.GetInteger(stream.Dictionary, "TilingType"));
        Assert.Equal([0, 0, 10, 20], TestImageCollector.GetIntegers(stream.Dictionary["BBox"]));
        Assert.Equal(10, ((PdfNumber)stream.Dictionary["XStep"]).ToDouble());
        Assert.Equal(20, ((PdfNumber)stream.Dictionary["YStep"]).ToDouble());
        Assert.IsType<PdfDictionary>(stream.Dictionary["Resources"]);
        Assert.Equal("1 0 0 rg\n0 0 5 5 re\nf\n", Encoding.Latin1.GetString(stream.EncodedData.ToArray()));
    }

    /// <summary>
    ///     Proves that the steps default to the size of the cell and that the options replace them.
    /// </summary>
    [Fact]
    public void PdfTilingPattern_Colored_Steps_DefaultToCellSizeAndTakeOptions()
    {
        // Arrange / Act
        var defaults = PdfTilingPattern.Colored(Cell, _ => { });
        var custom = PdfTilingPattern.Colored(Cell, _ => { }, new PdfTilingPatternOptions { XStep = 12, YStep = 25.5 });
        var stream = Apply(custom).Objects.GetStream(new PdfReference(1, 0));

        // Assert
        Assert.Equal(10, defaults.XStep);
        Assert.Equal(20, defaults.YStep);
        Assert.Equal(Cell, defaults.BoundingBox);
        Assert.Equal(PdfMatrix.Identity, defaults.Matrix);
        Assert.Equal(12, custom.XStep);
        Assert.Equal(25.5, custom.YStep);
        Assert.Equal(12, ((PdfNumber)stream.Dictionary["XStep"]).ToDouble());
        Assert.Equal(25.5, ((PdfNumber)stream.Dictionary["YStep"]).ToDouble());
    }

    /// <summary>
    ///     Proves that the matrix is written only when it is not the identity, and that the pattern's own matrix is
    ///     applied before the matrix given when the pattern is used.
    /// </summary>
    [Fact]
    public void PdfTilingPattern_Colored_Matrix_WrittenWhenNotIdentityAndConcatenated()
    {
        // Arrange: a pattern without a matrix and one scaled by 2
        var plain = PdfTilingPattern.Colored(Cell, _ => { });
        var scaled = PdfTilingPattern.Colored(Cell, _ => { }, new PdfTilingPatternOptions { Matrix = PdfMatrix.Scaling(2, 2) });

        // Act
        var plainTarget = Apply(plain);
        var scaledTarget = Apply(scaled);
        var movedTarget = Apply(scaled, PdfMatrix.Translation(5, 7));

        // Assert: none for the identity, the pattern matrix, and the pattern matrix followed by the translation
        Assert.False(plainTarget.Objects.GetStream(new PdfReference(1, 0)).Dictionary.ContainsKey("Matrix"));
        Assert.Equal([2.0, 0, 0, 2, 0, 0], Matrix(scaledTarget.Objects.GetStream(new PdfReference(1, 0))));
        Assert.Equal([2.0, 0, 0, 2, 5, 7], Matrix(movedTarget.Objects.GetStream(new PdfReference(1, 0))));
    }

    /// <summary>
    ///     Proves that fonts, images, shadings, and nested patterns that a cell uses are registered in the pattern's own
    ///     resources and not in those of the target.
    /// </summary>
    [Fact]
    public void PdfTilingPattern_Colored_CellUsesResources_RegisteredInPatternResources()
    {
        // Arrange: a cell with text, an image, a gradient, and another pattern
        var image = PdfImage.FromPixels([0, 255], 2, 1, PdfPixelFormat.Gray8);
        var gradient = PdfShading.Axial((0, 0), (10, 0), [new PdfGradientStop(0, PdfColor.FromGray(0)), new PdfGradientStop(1, PdfColor.FromGray(1))]);
        var inner = PdfTilingPattern.Colored(PdfRectangle.FromSize(0, 0, 2, 2), c => c.Rectangle(0, 0, 1, 1).Fill());
        var pattern = PdfTilingPattern.Colored(
            Cell,
            cell => cell.DrawImage(image, 0, 0, 5, 5)
                .BeginText().SetFont(PdfStandardFont.Courier, 8).ShowText("x").EndText()
                .SaveState().Rectangle(0, 10, 10, 10).Clip().EndPath().PaintShading(gradient).RestoreState()
                .SetFillPattern(inner)
                .Rectangle(0, 0, 3, 3)
                .Fill());

        // Act
        var target = Apply(pattern);

        // Assert: the resources of the outer stream hold all four kinds; the target only the outer pattern
        var stream = target.Objects.Objects.OfType<PdfStream>().Last();
        var resources = Assert.IsType<PdfDictionary>(stream.Dictionary["Resources"]);
        Assert.Single(Assert.IsType<PdfDictionary>(resources["XObject"]));
        Assert.Single(Assert.IsType<PdfDictionary>(resources["Font"]));
        Assert.Single(Assert.IsType<PdfDictionary>(resources["Shading"]));
        Assert.Single(Assert.IsType<PdfDictionary>(resources["Pattern"]));
        Assert.Equal(["Pattern"], target.Resources.Keys.Select(key => key.Value));
        Assert.Contains("/Pattern cs\n/P1 scn\n", Encoding.Latin1.GetString(stream.EncodedData.ToArray()), StringComparison.Ordinal);
    }

    /// <summary>
    ///     Proves that a cell without resources still has an (empty) resource dictionary, so that no reader has to
    ///     inherit one.
    /// </summary>
    [Fact]
    public void PdfTilingPattern_Colored_CellUsesNoResources_WritesEmptyResources()
    {
        // Arrange / Act
        var target = Apply(PdfTilingPattern.Colored(Cell, cell => cell.Rectangle(0, 0, 1, 1).Fill()));

        // Assert
        Assert.Empty(Assert.IsType<PdfDictionary>(target.Objects.GetStream(new PdfReference(1, 0)).Dictionary["Resources"]));
    }

    /// <summary>
    ///     Proves that invalid arguments are refused: a null callback, an empty cell, and steps that are not positive
    ///     finite numbers.
    /// </summary>
    [Fact]
    public void PdfTilingPattern_Colored_InvalidArguments_Throw()
    {
        // Act / Assert
        Assert.Throws<ArgumentNullException>(() => PdfTilingPattern.Colored(Cell, null!));
        Assert.Throws<ArgumentException>(() => PdfTilingPattern.Colored(PdfRectangle.FromSize(0, 0, 0, 5), _ => { }));
        Assert.Throws<ArgumentException>(() => PdfTilingPattern.Colored(PdfRectangle.FromSize(0, 0, 5, 0), _ => { }));
        Assert.Throws<ArgumentException>(() => PdfTilingPattern.Colored(default, _ => { }));
    }

    /// <summary>
    ///     Proves that the step options refuse zero, negative, and non-finite values and accept null.
    /// </summary>
    /// <param name="step">The invalid step.</param>
    [Theory]
    [InlineData(0.0)]
    [InlineData(-1.0)]
    [InlineData(double.NaN)]
    [InlineData(double.PositiveInfinity)]
    public void PdfTilingPatternOptions_Steps_InvalidValues_ThrowArgumentOutOfRangeException(double step)
    {
        // Act / Assert
        Assert.Throws<ArgumentOutOfRangeException>(() => new PdfTilingPatternOptions { XStep = step });
        Assert.Throws<ArgumentOutOfRangeException>(() => new PdfTilingPatternOptions { YStep = step });
        Assert.Null(new PdfTilingPatternOptions { XStep = null }.XStep);
        Assert.Null(PdfTilingPatternOptions.Default.YStep);
        Assert.Equal(PdfMatrix.Identity, PdfTilingPatternOptions.Default.Matrix);
    }

    /// <summary>
    ///     Proves that equal options are equal and that different options are not.
    /// </summary>
    [Fact]
    public void PdfTilingPatternOptions_Equality_ValueBased()
    {
        // Arrange / Act / Assert
        Assert.Equal(new PdfTilingPatternOptions { XStep = 3 }, new PdfTilingPatternOptions { XStep = 3 });
        Assert.NotEqual(new PdfTilingPatternOptions { XStep = 3 }, new PdfTilingPatternOptions { XStep = 4 });
        Assert.NotEqual(PdfTilingPatternOptions.Default, new PdfTilingPatternOptions { Matrix = PdfMatrix.Scaling(2, 2) });
    }

    /// <summary>
    ///     Proves that a pattern used twice with the same matrix is one stream with one drawn cell, and that the cell
    ///     is drawn once however many matrices the pattern is used with.
    /// </summary>
    [Fact]
    public void PdfTilingPattern_DrawCallback_SameMatrixTwiceAndOtherMatrix_OneCallAndOneStreamPerMatrix()
    {
        // Arrange: a counting cell
        var calls = 0;
        var pattern = PdfTilingPattern.Colored(Cell, cell =>
        {
            calls++;
            cell.Rectangle(0, 0, 1, 1).Fill();
        });
        var target = new RecordingContentTarget();

        // Act
        new PdfContentBuilder(target)
            .SetFillPattern(pattern)
            .SetStrokePattern(pattern, PdfMatrix.Identity)
            .SetFillPattern(pattern, PdfMatrix.Translation(3, 4))
            .Finish();

        // Assert: one call, two streams that share the drawn content and the resource dictionary
        Assert.Equal(1, calls);
        Assert.Equal(2, target.Objects.Objects.Count);
        Assert.Equal("/Pattern cs\n/P1 scn\n/Pattern CS\n/P1 SCN\n/Pattern cs\n/P2 scn\n", target.Text);
        var first = target.Objects.GetStream(new PdfReference(1, 0));
        var second = target.Objects.GetStream(new PdfReference(2, 0));
        Assert.Equal(first.EncodedData.ToArray(), second.EncodedData.ToArray());
        Assert.Same(first.Dictionary["Resources"], second.Dictionary["Resources"]);
    }

    /// <summary>
    ///     Proves that the same pattern used in two documents is drawn into each.
    /// </summary>
    [Fact]
    public void PdfTilingPattern_DrawCallback_SamePatternInTwoDocuments_DrawnPerDocument()
    {
        // Arrange
        var calls = 0;
        var pattern = PdfTilingPattern.Colored(Cell, _ => calls++);

        // Act
        var first = Apply(pattern);
        var second = Apply(pattern);

        // Assert
        Assert.Equal(2, calls);
        Assert.Single(first.Objects.Objects);
        Assert.Single(second.Objects.Objects);
    }

    /// <summary>
    ///     Proves that a cell that uses its own pattern is refused instead of recursing, that two patterns that use
    ///     each other are refused, and that nothing is cached.
    /// </summary>
    [Fact]
    public void PdfTilingPattern_DrawCallback_UsesOwnPattern_ThrowsInvalidOperationException()
    {
        // Arrange: a pattern whose cell fills with itself, and two patterns that fill with each other
        PdfTilingPattern? self = null;
        self = PdfTilingPattern.Colored(Cell, cell => cell.SetFillPattern(self!));
        PdfTilingPattern? b = null;
        var a = PdfTilingPattern.Colored(Cell, cell => cell.SetFillPattern(b!));
        b = PdfTilingPattern.Colored(Cell, cell => cell.SetFillPattern(a));
        var target = new RecordingContentTarget();
        var builder = new PdfContentBuilder(target);

        // Act / Assert: refused every time, with nothing written
        Assert.Throws<InvalidOperationException>(() => builder.SetFillPattern(self));
        Assert.Throws<InvalidOperationException>(() => builder.SetFillPattern(self));
        Assert.Throws<InvalidOperationException>(() => builder.SetStrokePattern(a));
        Assert.Empty(target.Objects.Objects);
        builder.Finish();
        Assert.Equal(string.Empty, target.Text);
    }

    /// <summary>
    ///     Proves that a callback that finishes its builder itself is accepted.
    /// </summary>
    [Fact]
    public void PdfTilingPattern_DrawCallback_FinishesBuilder_IsAccepted()
    {
        // Arrange / Act
        var target = Apply(PdfTilingPattern.Colored(Cell, cell => cell.Rectangle(0, 0, 1, 1).Fill().Finish()));

        // Assert
        Assert.Equal("0 0 1 1 re\nf\n", Encoding.Latin1.GetString(target.Objects.GetStream(new PdfReference(1, 0)).EncodedData.ToArray()));
    }

    /// <summary>
    ///     Proves that a callback that leaves its builder in a state that cannot be finished is refused and that an
    ///     exception of the callback propagates unchanged, in both cases with nothing written.
    /// </summary>
    [Fact]
    public void PdfTilingPattern_DrawCallback_LeavesStateOpenOrThrows_PropagatesAndWritesNothing()
    {
        // Arrange
        var open = PdfTilingPattern.Colored(Cell, cell => cell.SaveState());
        var failing = PdfTilingPattern.Colored(Cell, _ => throw new FormatException("from the callback"));
        var target = new RecordingContentTarget();
        var builder = new PdfContentBuilder(target);

        // Act / Assert
        Assert.Throws<InvalidOperationException>(() => builder.SetFillPattern(open));
        var exception = Assert.Throws<FormatException>(() => builder.SetStrokePattern(failing));
        Assert.Equal("from the callback", exception.Message);
        builder.Rectangle(0, 0, 1, 1).Fill().Finish();
        Assert.Equal("0 0 1 1 re\nf\n", target.Text);
        Assert.Empty(target.Objects.Objects);
        Assert.False(target.Resources.ContainsKey("Pattern"));
    }

    /// <summary>
    ///     Proves that a callback that draws an image and a shading and then throws leaves no object in the document: the
    ///     exception propagates unchanged, the objects it added are discarded, no pattern resource is registered, and the
    ///     builder still draws.
    /// </summary>
    [Fact]
    public void PdfTilingPattern_DrawCallback_DrawsThenThrows_DiscardsWhatItAdded()
    {
        // Arrange: a cell that draws an image and a shading and then fails
        var failing = PdfTilingPattern.Colored(Cell, cell =>
        {
            cell.DrawImage(PdfImage.FromPixels([1], 1, 1, PdfPixelFormat.Gray8), 0, 0, 1, 1);
            cell.SetFillShading(PdfShading.Axial((0, 0), (4, 0), [new PdfGradientStop(0, PdfColor.FromRgb(1, 0, 0)), new PdfGradientStop(1, PdfColor.FromRgb(0, 0, 1))]));
            throw new FormatException("from the callback");
        });
        var target = new RecordingContentTarget();
        var builder = new PdfContentBuilder(target);

        // Act / Assert: the same exception, objects were added and all discarded, and the builder still draws
        var exception = Assert.Throws<FormatException>(() => builder.SetFillPattern(failing));
        Assert.Equal("from the callback", exception.Message);
        Assert.NotEmpty(target.Objects.Objects);
        Assert.Equal(0, target.Objects.LiveCount);
        Assert.False(target.Resources.ContainsKey("Pattern"));
        builder.Rectangle(0, 0, 1, 1).Fill().Finish();
        Assert.Equal("0 0 1 1 re\nf\n", target.Text);
    }

    /// <summary>
    ///     Proves that the content of a cell cannot be tagged, because the cell is neither a page nor a form of the
    ///     caller.
    /// </summary>
    [Fact]
    public void PdfTilingPattern_DrawCallback_TagInsideCallback_ThrowsInvalidOperationException()
    {
        // Arrange: a document with a structure element and a pattern whose cell tries to tag its content
        using var document = PdfDocument.Create();
        using var root = document.StructureBuilder.BeginElement(PdfStandardStructureType.Document);
        var pattern = PdfTilingPattern.Colored(Cell, cell => cell.Tag(root));
        var content = document.AddPage(PdfPageSize.Letter).BeginContent();

        // Act / Assert
        Assert.Throws<InvalidOperationException>(() => content.SetFillPattern(pattern));
    }

    /// <summary>
    ///     Proves that the resource cache returns one reference per pattern instance and matrix, draws the cell once,
    ///     and refuses null.
    /// </summary>
    [Fact]
    public void DocumentResourceCache_GetTilingPattern_RepeatedUse_ReferencesShared()
    {
        // Arrange
        var objects = new TestImageCollector();
        var cache = new DocumentResourceCache(objects.Add, new TestObjectResolver());
        var calls = 0;
        var pattern = PdfTilingPattern.Colored(Cell, _ => calls++);
        var twin = PdfTilingPattern.Colored(Cell, _ => calls++);

        // Act
        var first = cache.GetTilingPattern(pattern, PdfMatrix.Identity);
        var again = cache.GetTilingPattern(pattern, new PdfMatrix(1, 0, 0, 1, 0, 0));
        var moved = cache.GetTilingPattern(pattern, PdfMatrix.Translation(1, 1));
        var other = cache.GetTilingPattern(twin, PdfMatrix.Identity);

        // Assert: the pattern's cell is drawn once, the twin's once, and three streams exist
        Assert.Equal(first, again);
        Assert.NotEqual(first, moved);
        Assert.NotEqual(first, other);
        Assert.Equal(2, calls);
        Assert.Equal(3, objects.Objects.Count);
        Assert.Throws<ArgumentNullException>(() => cache.GetTilingPattern(null!, PdfMatrix.Identity));
    }

    /// <summary>
    ///     Proves that setting a pattern in a path, after a clip, or after Finish is refused with nothing registered,
    ///     that null is refused, and that a pattern color can be set in a text object.
    /// </summary>
    [Fact]
    public void PdfContentBuilder_SetFillPattern_InvalidStateOrNull_ThrowsAndRegistersNothing()
    {
        // Arrange
        var target = new RecordingContentTarget();
        var pattern = PdfTilingPattern.Colored(Cell, _ => { });
        var builder = new PdfContentBuilder(target);

        // Act / Assert: null, in a path, with a pending clip, after Finish
        Assert.Throws<ArgumentNullException>(() => builder.SetFillPattern(null!));
        Assert.Throws<ArgumentNullException>(() => builder.SetStrokePattern(null!));
        builder.Rectangle(0, 0, 1, 1);
        Assert.Throws<InvalidOperationException>(() => builder.SetFillPattern(pattern));
        Assert.Throws<InvalidOperationException>(() => builder.SetStrokePattern(pattern));
        builder.Clip();
        Assert.Throws<InvalidOperationException>(() => builder.SetFillPattern(pattern));
        builder.EndPath().Finish();
        Assert.Throws<InvalidOperationException>(() => builder.SetFillPattern(pattern));
        Assert.Empty(target.Objects.Objects);

        // Act / Assert: inside a text object it is allowed
        var textTarget = new RecordingContentTarget();
        new PdfContentBuilder(textTarget).BeginText().SetFillPattern(pattern).EndText().Finish();
        Assert.StartsWith("BT\n/Pattern cs\n/P1 scn\n", textTarget.Text, StringComparison.Ordinal);
    }

    /// <summary>
    ///     Proves that the pattern color is written with the pattern color space and the scn or SCN operator, that a
    ///     matrix lands in the stream dictionary, and that a pattern used in a form registers in the form's resources.
    /// </summary>
    [Fact]
    public void PdfContentBuilder_SetStrokePattern_WritesPatternColorSpaceAndSCN()
    {
        // Arrange
        var target = new RecordingContentTarget();
        var pattern = PdfTilingPattern.Colored(Cell, cell => cell.Rectangle(0, 0, 1, 1).Fill());
        var form = new PdfFormXObject(target.ResourceCache, new PdfRectangle(0, 0, 10, 10), PdfMatrix.Identity, null);

        // Act
        new PdfContentBuilder(target).SetStrokePattern(pattern, PdfMatrix.Scaling(2, 3)).Rectangle(0, 0, 10, 10).Stroke().Finish();
        form.BeginContent().SetFillPattern(pattern).Rectangle(0, 0, 5, 5).Fill().Finish();

        // Assert
        Assert.Equal("/Pattern CS\n/P1 SCN\n0 0 10 10 re\nS\n", target.Text);
        Assert.Equal([2.0, 0, 0, 3, 0, 0], Matrix(target.Objects.GetStream(new PdfReference(1, 0))));
        Assert.False(target.Objects.GetStream(new PdfReference(2, 0)).Dictionary.ContainsKey("Matrix"));
        var resources = Assert.IsType<PdfDictionary>(target.Objects.GetStream(form.Reference!).Dictionary["Resources"]);
        Assert.Equal(new PdfReference(2, 0), Assert.IsType<PdfDictionary>(resources["Pattern"])["P1"]);
    }

    /// <summary>
    ///     Applies a pattern as the fill color through a builder on a new recording target and finishes it.
    /// </summary>
    /// <param name="pattern">The pattern.</param>
    /// <param name="matrix">The matrix, or <see langword="null"/> for none.</param>
    /// <returns>The target.</returns>
    private static RecordingContentTarget Apply(PdfTilingPattern pattern, PdfMatrix? matrix = null)
    {
        var target = new RecordingContentTarget();
        new PdfContentBuilder(target).SetFillPattern(pattern, matrix).Finish();
        return target;
    }

    /// <summary>
    ///     Reads the matrix of a pattern stream.
    /// </summary>
    /// <param name="stream">The pattern stream.</param>
    /// <returns>The six elements.</returns>
    private static double[] Matrix(PdfStream stream) =>
        [.. Assert.IsType<PdfArray>(stream.Dictionary["Matrix"]).Select(item => ((PdfNumber)item).ToDouble())];
}
