using DemaConsulting.PdfKit.Core.Tests.TestSupport;
using DemaConsulting.PdfKit.Objects;

namespace DemaConsulting.PdfKit.Core.Tests.Document;

/// <summary>
///     Unit tests of the appearance helper of the PdfAnnotation unit: <see cref="PdfAnnotation.GetAppearance(PdfAppearanceKind)"/>,
///     <see cref="PdfAppearance"/>, and <see cref="PdfAppearanceKind"/>.
/// </summary>
/// <remarks>
///     Each test opens a hand-written one-page document (<see cref="AppearanceTestFile"/>) whose annotations and
///     appearance streams state the case directly in PDF syntax, so the expected selection and mapping are visible in
///     the test. Annotation objects start at number 10.
/// </remarks>
public class PdfAnnotationAppearanceTests
{
    /// <summary>
    ///     The tolerance of comparisons of computed coordinates.
    /// </summary>
    private const double Tolerance = 1e-9;

    /// <summary>
    ///     Proves that an annotation without an appearance dictionary has no appearance and no problem to report.
    /// </summary>
    [Fact]
    public void PdfAnnotation_GetAppearance_NoAp_Null()
    {
        // Arrange: a square annotation without /AP
        using var document = Open("<< /Subtype /Square /Rect [100 600 200 620] >>");

        // Act: select the appearance
        var (appearance, problemIssues) = Single(document).ReadAppearance(PdfAppearanceKind.Normal);
        var problem = problemIssues.SingleOrDefault()?.Message;

        // Assert: none, and no defect
        Assert.Null(appearance);
        Assert.Null(problem);
        Assert.Null(Single(document).GetAppearance());
    }

    /// <summary>
    ///     Proves that a normal appearance that is a single stream is selected as it is, with no state.
    /// </summary>
    [Fact]
    public void PdfAnnotation_GetAppearance_NormalStream_Selected()
    {
        // Arrange: /N is a stream
        using var document = Open("<< /Subtype /Stamp /Rect [100 600 200 612] /AP << /N 11 0 R >> >>", "[0 0 100 12]");

        // Act: select the appearance
        var appearance = Single(document).GetAppearance();

        // Assert: the stream, its identifier, the kind, and no state
        Assert.NotNull(appearance);
        Assert.Equal(new PdfObjectId(11, 0), appearance.StreamId);
        Assert.Equal((PdfAppearanceKind.Normal, false, null), (appearance.Kind, appearance.IsFallback, appearance.State));
        Assert.Equal(new PdfRectangle(0, 0, 100, 12), appearance.BBox);
        Assert.Equal(new PdfRectangle(100, 600, 200, 612), appearance.Rectangle);
    }

    /// <summary>
    ///     Proves that a dictionary of states is indexed by the annotation's appearance state.
    /// </summary>
    [Fact]
    public void PdfAnnotation_GetAppearance_StateDictionary_SelectedByAs()
    {
        // Arrange: a check box widget in the state Yes, with a different stream for each state
        using var document = Open(
            "<< /Subtype /Widget /Rect [100 600 112 612] /AS /Yes /AP << /N << /Yes 11 0 R /Off 12 0 R >> >> >>",
            "[0 0 12 12]",
            following: ["[0 0 12 12]"]);

        // Act: select the appearance
        var appearance = Single(document).GetAppearance();

        // Assert: the stream of the state Yes
        Assert.NotNull(appearance);
        Assert.Equal(new PdfObjectId(11, 0), appearance.StreamId);
        Assert.Equal("Yes", appearance.State);
    }

    /// <summary>
    ///     Proves that without an appearance state a widget takes the state its field's value names, that any
    ///     annotation then falls back to Off, and that an annotation with neither has no usable appearance and says why.
    /// </summary>
    [Fact]
    public void PdfAnnotation_GetAppearance_StateDictionary_NoAs_UsesFieldValueThenOff()
    {
        // Arrange: a widget whose field value is /Yes, a widget whose field value is /Off, and a stamp; none has /AS
        using var document = Open(
            "<< /Subtype /Widget /Rect [100 600 112 612] /FT /Btn /T (a) /V /Yes /AP << /N << /Yes 11 0 R /Off 12 0 R >> >> >>",
            "[0 0 12 12]",
            following:
            [
                "[0 0 12 12]",
                "<< /Subtype /Widget /Rect [100 580 112 592] /FT /Btn /T (b) /V /Maybe /AP << /N << /Yes 11 0 R /Off 12 0 R >> >> >>",
                "<< /Subtype /Stamp /Rect [100 560 112 572] /AP << /N << /Yes 11 0 R >> >> >>",
            ],
            annots: "10 0 R 13 0 R 14 0 R",
            catalogEntries: "/AcroForm << /Fields [10 0 R 13 0 R] >>");
        var annotations = document.Pages[0].GetAnnotations();

        // Act: select the appearances
        var byValue = annotations[0].GetAppearance();
        var byOff = annotations[1].GetAppearance();
        var (none, problemIssues) = annotations[2].ReadAppearance(PdfAppearanceKind.Normal);
        var problem = problemIssues.SingleOrDefault()?.Message;

        // Assert: the field's state, then Off, then nothing with a reason
        Assert.Equal("Yes", byValue?.State);
        Assert.Equal("Off", byOff?.State);
        Assert.Null(none);
        Assert.Contains("no /AS", problem);
    }

    /// <summary>
    ///     Proves that a rollover or down appearance that is missing is replaced by the normal one and flagged, and
    ///     that one that exists is used and is not a fallback.
    /// </summary>
    [Fact]
    public void PdfAnnotation_GetAppearance_DownAndRollover_FallBackToNormal_Flagged()
    {
        // Arrange: a stamp with normal and down appearances only
        using var document = Open("<< /Subtype /Stamp /Rect [100 600 200 612] /AP << /N 11 0 R /D 12 0 R >> >>", "[0 0 100 12]", following: ["[0 0 100 12]"]);
        var annotation = Single(document);

        // Act: select each kind
        var normal = annotation.GetAppearance(PdfAppearanceKind.Normal);
        var rollover = annotation.GetAppearance(PdfAppearanceKind.Rollover);
        var down = annotation.GetAppearance(PdfAppearanceKind.Down);

        // Assert: rollover is the normal stream flagged as a fallback; down is its own stream
        Assert.Equal(new PdfObjectId(11, 0), normal?.StreamId);
        Assert.Equal((new PdfObjectId(11, 0), PdfAppearanceKind.Normal, true), (rollover?.StreamId, rollover?.Kind, rollover?.IsFallback));
        Assert.Equal((new PdfObjectId(12, 0), PdfAppearanceKind.Down, false), (down?.StreamId, down?.Kind, down?.IsFallback));
    }

    /// <summary>
    ///     Proves that a dictionary of down states is indexed by the appearance state too, and that a state it lacks
    ///     falls back to the normal appearance.
    /// </summary>
    [Fact]
    public void PdfAnnotation_GetAppearance_DownDictionary_SelectedByAs()
    {
        // Arrange: a button in the state Yes whose down appearance has the state Yes only; and one in Off
        using var document = Open(
            "<< /Subtype /Widget /Rect [100 600 112 612] /AS /Yes /AP << /N << /Yes 11 0 R /Off 12 0 R >> /D << /Yes 13 0 R >> >> >>",
            "[0 0 12 12]",
            following:
            [
                "[0 0 12 12]",
                "[0 0 12 12]",
                "<< /Subtype /Widget /Rect [100 580 112 592] /AS /Off /AP << /N << /Yes 11 0 R /Off 12 0 R >> /D << /Yes 13 0 R >> >> >>",
            ],
            annots: "10 0 R 14 0 R");
        var annotations = document.Pages[0].GetAnnotations();

        // Act: select the down appearances
        var yes = annotations[0].GetAppearance(PdfAppearanceKind.Down);
        var off = annotations[1].GetAppearance(PdfAppearanceKind.Down);

        // Assert: the down state Yes; for Off the normal Off stream stands in
        Assert.Equal((new PdfObjectId(13, 0), PdfAppearanceKind.Down, false), (yes?.StreamId, yes?.Kind, yes?.IsFallback));
        Assert.Equal((new PdfObjectId(12, 0), PdfAppearanceKind.Normal, true), (off?.StreamId, off?.Kind, off?.IsFallback));
    }

    /// <summary>
    ///     Proves that an appearance state without a stream is a defect (null with a reason), except Off, which means
    ///     the annotation is drawn as nothing.
    /// </summary>
    [Fact]
    public void PdfAnnotation_GetAppearance_AsNamesMissingState_Null()
    {
        // Arrange: a widget in the state Maybe, and a widget in the state Off whose appearance has only Yes
        using var document = Open(
            "<< /Subtype /Widget /Rect [100 600 112 612] /AS /Maybe /AP << /N << /Yes 11 0 R >> >> >>",
            "[0 0 12 12]",
            following: ["<< /Subtype /Widget /Rect [100 580 112 592] /AS /Off /AP << /N << /Yes 11 0 R >> >> >>"],
            annots: "10 0 R 12 0 R");
        var annotations = document.Pages[0].GetAnnotations();

        // Act: select the appearances
        var (maybe, maybeProblemIssues) = annotations[0].ReadAppearance(PdfAppearanceKind.Normal);
        var maybeProblem = maybeProblemIssues.SingleOrDefault()?.Message;
        var (off, offProblemIssues) = annotations[1].ReadAppearance(PdfAppearanceKind.Normal);
        var offProblem = offProblemIssues.SingleOrDefault()?.Message;

        // Assert: no appearance for both; a reason only for the unknown state
        Assert.Null(maybe);
        Assert.Contains("/Maybe", maybeProblem);
        Assert.Null(off);
        Assert.Null(offProblem);
    }

    /// <summary>
    ///     Proves that an undefined appearance kind is refused.
    /// </summary>
    [Fact]
    public void PdfAnnotation_GetAppearance_UndefinedKind_ThrowsArgumentOutOfRangeException()
    {
        // Arrange: an annotation
        using var document = Open("<< /Subtype /Square /Rect [100 600 200 620] >>");

        // Act / Assert: refused by both methods
        Assert.Throws<ArgumentOutOfRangeException>(() => Single(document).GetAppearance((PdfAppearanceKind)9));
        Assert.Throws<ArgumentOutOfRangeException>(() => Single(document).ReadAppearance((PdfAppearanceKind)9));
    }

    /// <summary>
    ///     Proves that an appearance disposed with its document cannot be selected.
    /// </summary>
    [Fact]
    public void PdfAnnotation_GetAppearance_DisposedDocument_ThrowsObjectDisposedException()
    {
        // Arrange: an annotation of a document that is then disposed
        using var document = Open("<< /Subtype /Stamp /Rect [100 600 200 612] /AP << /N 11 0 R >> >>", "[0 0 100 12]");
        var annotation = Single(document);
        document.Dispose();

        // Act / Assert: the lookup of the appearance dictionary needs the document
        Assert.Throws<ObjectDisposedException>(() => annotation.GetAppearance());
    }

    /// <summary>
    ///     Proves that a bounding box of the size of the rectangle and an identity matrix give a pure translation.
    /// </summary>
    [Fact]
    public void PdfAnnotation_Appearance_IdentityMatrix_FitsBBoxToRect()
    {
        // Arrange: a 100 by 12 box and the same-size rectangle at (100, 600)
        using var document = Open("<< /Subtype /Stamp /Rect [100 600 200 612] /AP << /N 11 0 R >> >>", "[0 0 100 12]");

        // Act: select the appearance
        var appearance = Single(document).GetAppearance()!;

        // Assert: translate by the rectangle's corner; the matrix is the identity so the page map is the fit
        Assert.Equal(new PdfMatrix(1, 0, 0, 1, 100, 600), appearance.FitMatrix);
        Assert.Equal(PdfMatrix.Identity, appearance.Matrix);
        Assert.Equal(appearance.FitMatrix, appearance.FormToPageMatrix);
        Assert.Equal(new PdfRectangle(0, 0, 100, 12), appearance.TransformedBox.GetBounds());
    }

    /// <summary>
    ///     Proves that a box away from the origin is translated to the origin first and then scaled to the rectangle.
    /// </summary>
    [Fact]
    public void PdfAnnotation_Appearance_ScaleAndTranslate_BBoxOffset()
    {
        // Arrange: a box at (10, 10) of 100 by 20 shown in a rectangle of 50 by 10 at the origin
        using var document = Open("<< /Subtype /Stamp /Rect [0 0 50 10] /AP << /N 11 0 R >> >>", "[10 10 110 30]");

        // Act: select the appearance
        var appearance = Single(document).GetAppearance()!;

        // Assert: scale one half, and the translation that moves the box's corner to the rectangle's corner
        Assert.Equal(new PdfMatrix(0.5, 0, 0, 0.5, -5, -5), appearance.FitMatrix);
        Assert.Equal(new PdfPoint(0, 0), Map(appearance.FormToPageMatrix, 10, 10));
        Assert.Equal(new PdfPoint(50, 10), Map(appearance.FormToPageMatrix, 110, 30));
    }

    /// <summary>
    ///     Proves that a matrix that turns the form by a quarter turn is accounted for: the box is rotated first, and
    ///     the upright box around it is fitted to the rectangle.
    /// </summary>
    [Fact]
    public void PdfAnnotation_Appearance_RotatedMatrix90_BoundingBoxMapped()
    {
        // Arrange: a 100 by 20 box turned 90 degrees counterclockwise gives a 20 by 100 box at x from -20 to 0; the
        // rectangle is 40 by 200
        using var document = Open("<< /Subtype /Stamp /Rect [50 50 90 250] /AP << /N 11 0 R >> >>", "[0 0 100 20]", "/Matrix [0 1 -1 0 0 0]");

        // Act: select the appearance
        var appearance = Single(document).GetAppearance()!;

        // Assert: the transformed box, the fit (scale 2), and that the form's right end lands at the rectangle's top
        Assert.Equal(new PdfRectangle(-20, 0, 0, 100), appearance.TransformedBox.GetBounds());
        Assert.Equal(new PdfMatrix(2, 0, 0, 2, 90, 50), appearance.FitMatrix);
        Assert.Equal(new PdfMatrix(0, 2, -2, 0, 90, 50), appearance.FormToPageMatrix);
        Assert.Equal(new PdfPoint(90, 250), Map(appearance.FormToPageMatrix, 100, 0));
        Assert.Equal(new PdfPoint(50, 50), Map(appearance.FormToPageMatrix, 0, 20));
    }

    /// <summary>
    ///     Proves that a matrix rotating by 45 degrees gives a tilted box, that the upright box around it is what is
    ///     fitted to the rectangle, and that the whole form then lies in the rectangle.
    /// </summary>
    [Fact]
    public void PdfAnnotation_Appearance_RotatedMatrix45_UprightBoundingBoxMapped()
    {
        // Arrange: a 100 by 100 box turned 45 degrees; the upright box is 141.42 wide and high; the rectangle 200 by 200
        var cos = Math.Sqrt(0.5);
        using var document = Open(
            "<< /Subtype /Stamp /Rect [0 0 200 200] /AP << /N 11 0 R >> >>",
            "[0 0 100 100]",
            string.Create(System.Globalization.CultureInfo.InvariantCulture, $"/Matrix [{cos} {cos} {-cos} {cos} 0 0]"));

        // Act: select the appearance
        var appearance = Single(document).GetAppearance()!;

        // Assert: the tilted quadrilateral has its corners on the sides of the upright box ...
        var side = 100 * cos;
        var box = appearance.TransformedBox;
        Assert.Equal(side, box.BottomRight.X, Tolerance);
        Assert.Equal(side, box.BottomRight.Y, Tolerance);
        Assert.Equal(-side, box.TopLeft.X, Tolerance);
        Assert.Equal(side, box.TopLeft.Y, Tolerance);
        var bounds = box.GetBounds();
        Assert.Equal(2 * side, bounds.Width, Tolerance);
        Assert.Equal(2 * side, bounds.Height, Tolerance);

        // ... and the page map puts those four corners on the four sides of the rectangle
        var scale = 200 / (2 * side);
        Assert.Equal(scale, appearance.FitMatrix.A, Tolerance);
        Assert.Equal(scale, appearance.FitMatrix.D, Tolerance);
        var corners = new[] { (0.0, 0.0), (100.0, 0.0), (100.0, 100.0), (0.0, 100.0) }
            .Select(corner => appearance.FormToPageMatrix.Transform(corner.Item1, corner.Item2))
            .ToArray();
        Assert.Equal(0, corners.Min(corner => corner.X), 6);
        Assert.Equal(200, corners.Max(corner => corner.X), 6);
        Assert.Equal(0, corners.Min(corner => corner.Y), 6);
        Assert.Equal(200, corners.Max(corner => corner.Y), 6);
    }

    /// <summary>
    ///     Proves that a matrix that flips the form is accounted for: when the flip maps the box onto itself the fit is
    ///     the identity and the page map is the flip.
    /// </summary>
    [Fact]
    public void PdfAnnotation_Appearance_FlippingMatrix_Mapped()
    {
        // Arrange: a 100 by 100 box flipped vertically about its middle, in a rectangle of the same size and place
        using var document = Open("<< /Subtype /Stamp /Rect [0 0 100 100] /AP << /N 11 0 R >> >>", "[0 0 100 100]", "/Matrix [1 0 0 -1 0 100]");

        // Act: select the appearance
        var appearance = Single(document).GetAppearance()!;

        // Assert: the transformed box is the box, the fit is the identity, and the form's origin lands at the top
        Assert.Equal(PdfMatrix.Identity, appearance.FitMatrix);
        Assert.Equal(new PdfMatrix(1, 0, 0, -1, 0, 100), appearance.FormToPageMatrix);
        Assert.Equal(new PdfPoint(0, 100), Map(appearance.FormToPageMatrix, 0, 0));
    }

    /// <summary>
    ///     Proves that a bounding box or rectangle without area, a missing or invalid bounding box, and a singular
    ///     matrix make the appearance unusable with a reason, never a division by zero.
    /// </summary>
    /// <param name="rect">The annotation rectangle.</param>
    /// <param name="box">The bounding box value.</param>
    /// <param name="matrix">The matrix entry.</param>
    /// <param name="expected">What the reason says.</param>
    [Theory]
    [InlineData("[100 600 200 612]", "[0 0 0 12]", "", "no area")]
    [InlineData("[100 600 200 612]", "[0 0 100 0]", "", "no area")]
    [InlineData("[100 600 100 612]", "[0 0 100 12]", "", "rectangle has no area")]
    [InlineData("[100 600 200 600]", "[0 0 100 12]", "", "rectangle has no area")]
    [InlineData("[100 600 200 612]", "[0 0 100]", "", "/BBox")]
    [InlineData("[100 600 200 612]", "null", "", "/BBox")]
    [InlineData("[100 600 200 612]", "[0 0 100 12]", "/Matrix [0 0 0 0 0 0]", "no area")]
    [InlineData("[100 600 200 612]", "[0 0 100 12]", "/Matrix [1 0 0 0 0 0]", "no area")]
    public void PdfAnnotation_Appearance_ZeroSizeOrDegenerateBoxes_NullWithProblem(string rect, string box, string matrix, string expected)
    {
        // Arrange: an annotation whose appearance geometry is degenerate in one way
        using var document = Open($"<< /Subtype /Stamp /Rect {rect} /AP << /N 11 0 R >> >>", box, matrix);

        // Act: select the appearance
        var (appearance, problemIssues) = Single(document).ReadAppearance(PdfAppearanceKind.Normal);
        var problem = problemIssues.SingleOrDefault()?.Message;

        // Assert: unusable, with a reason, instead of an exception
        Assert.Null(appearance);
        Assert.Contains(expected, problem);
    }

    /// <summary>
    ///     Proves that coordinates that overflow while the box is transformed make the appearance unusable.
    /// </summary>
    [Fact]
    public void PdfAnnotation_Appearance_NonFiniteValues_NullWithProblem()
    {
        // Arrange: a matrix with an element of 1e300 and a box of 1e11 make the transformed corners infinite
        var huge = "1" + new string('0', 300);
        using var document = Open(
            "<< /Subtype /Stamp /Rect [0 0 100 100] /AP << /N 11 0 R >> >>",
            "[0 0 100000000000 100]",
            $"/Matrix [{huge} 0 0 1 0 0]");

        // Act: select the appearance
        var (appearance, problemIssues) = Single(document).ReadAppearance(PdfAppearanceKind.Normal);
        var problem = problemIssues.SingleOrDefault()?.Message;

        // Assert: unusable with a reason
        Assert.Null(appearance);
        Assert.NotNull(problem);
    }

    /// <summary>
    ///     Proves that running the appearance with its fit matrix places the glyphs in the annotation's rectangle, also
    ///     for a form with a rotating matrix: the interpreter applies the form's own matrix before the fit.
    /// </summary>
    [Fact]
    public void PdfAnnotation_Appearance_FitMatrixWithRunForm_PlacesGlyphsInRect()
    {
        // Arrange: the form of the 90 degree test showing "ab" 2 points above its baseline, in a 40 by 200 rectangle
        using var document = Open(
            "<< /Subtype /Stamp /Rect [50 50 90 250] /AP << /N 11 0 R >> >>",
            "[0 0 100 20]",
            "/Matrix [0 1 -1 0 0 0]",
            content: AppearanceTestFile.Text("ab"));
        var annotation = Single(document);
        var appearance = annotation.GetAppearance()!;
        var extractor = new PdfTextExtractor(document.Pages[0]);

        // Act: run the appearance into an extractor with the fit matrix as the initial transformation
        new PdfContentInterpreter(extractor).RunForm(appearance.Stream, document, appearance.FitMatrix, TestContext.Current.CancellationToken);
        var letters = extractor.GetResult().Letters;

        // Assert: the glyphs run up the rectangle: "a" at the bottom (page y 50 to 60), "b" above it, 20 wide, inside
        Assert.Equal("ab", string.Concat(letters.Select(letter => letter.Text)));
        Assert.Equal((70.0, 50.0, 90.0, 60.0), Round(letters[0].Bounds));
        Assert.Equal((70.0, 60.0, 90.0, 70.0), Round(letters[1].Bounds));
        Assert.All(letters, letter => Assert.True(
            letter.Bounds.Left >= annotation.Rectangle.Left && letter.Bounds.Right <= annotation.Rectangle.Right &&
            letter.Bounds.Bottom >= annotation.Rectangle.Bottom && letter.Bounds.Top <= annotation.Rectangle.Top));
    }

    /// <summary>
    ///     Proves that the page map is the form's matrix followed by the fit.
    /// </summary>
    [Fact]
    public void PdfAnnotation_Appearance_FormToPageMatrix_EqualsMatrixTimesFit()
    {
        // Arrange: a form with a matrix that turns and moves it
        using var document = Open("<< /Subtype /Stamp /Rect [30 40 130 80] /AP << /N 11 0 R >> >>", "[0 0 50 100]", "/Matrix [0 1 -1 0 10 20]");

        // Act: select the appearance
        var appearance = Single(document).GetAppearance()!;

        // Assert: Matrix then FitMatrix
        Assert.Equal(appearance.Matrix.Multiply(appearance.FitMatrix), appearance.FormToPageMatrix);
        Assert.Equal(new PdfMatrix(0, 1, -1, 0, 10, 20), appearance.Matrix);
    }

    /// <summary>
    ///     Proves that a matrix entry that is not six numbers reads as the identity, as the interpreter reads it.
    /// </summary>
    [Fact]
    public void PdfAnnotation_Appearance_MalformedMatrix_Identity()
    {
        // Arrange: a matrix of five numbers
        using var document = Open("<< /Subtype /Stamp /Rect [0 0 100 12] /AP << /N 11 0 R >> >>", "[0 0 100 12]", "/Matrix [1 0 0 1 0]");

        // Act: select the appearance
        var appearance = Single(document).GetAppearance()!;

        // Assert: the identity
        Assert.Equal(PdfMatrix.Identity, appearance.Matrix);
        Assert.Contains("Normal appearance", appearance.ToString());
    }

    /// <summary>
    ///     Opens a document whose first annotation is the given dictionary and whose object 11 (and following form
    ///     boxes) are appearance streams.
    /// </summary>
    /// <param name="annotation">The annotation dictionary (object 10) in PDF syntax.</param>
    /// <param name="box">The <c>/BBox</c> of the appearance stream object 11, or null for no stream.</param>
    /// <param name="matrix">Further entries of the stream object 11, such as a <c>/Matrix</c>.</param>
    /// <param name="following">
    ///     The objects from number 12 on: an entry starting with <c>[</c> is the <c>/BBox</c> of another appearance
    ///     stream, any other entry is an object (such as a further annotation) in PDF syntax.
    /// </param>
    /// <param name="annots">The page's <c>/Annots</c> content.</param>
    /// <param name="catalogEntries">Further catalog entries.</param>
    /// <param name="content">The content of the stream object 11.</param>
    /// <returns>The opened document; the caller disposes it.</returns>
    private static PdfDocument Open(
        string annotation,
        string? box = null,
        string matrix = "",
        string[]? following = null,
        string annots = "10 0 R",
        string catalogEntries = "",
        string content = "") =>
        AppearanceTestFile.Open(
            annots,
            builder =>
            {
                builder.Object(10, annotation);
                if (box is not null)
                {
                    AppearanceTestFile.Form(builder, 11, box, content, matrix);
                }

                var number = 12;
                foreach (var item in following ?? [])
                {
                    if (item.StartsWith('['))
                    {
                        AppearanceTestFile.Form(builder, number++, item, string.Empty);
                    }
                    else
                    {
                        builder.Object(number++, item);
                    }
                }
            },
            catalogEntries: catalogEntries);

    /// <summary>
    ///     Gets the only annotation of the first page.
    /// </summary>
    /// <param name="document">The document.</param>
    /// <returns>The annotation.</returns>
    private static PdfAnnotation Single(PdfDocument document) =>
        document.Pages[0].GetAnnotations()[0];

    /// <summary>
    ///     Maps a point and rounds it, for exact comparison.
    /// </summary>
    /// <param name="matrix">The matrix.</param>
    /// <param name="x">The x coordinate.</param>
    /// <param name="y">The y coordinate.</param>
    /// <returns>The point rounded to nine decimals.</returns>
    private static PdfPoint Map(PdfMatrix matrix, double x, double y)
    {
        var (mappedX, mappedY) = matrix.Transform(x, y);
        return new PdfPoint(Math.Round(mappedX, 9), Math.Round(mappedY, 9));
    }

    /// <summary>
    ///     Rounds a rectangle to nine decimals.
    /// </summary>
    /// <param name="rectangle">The rectangle.</param>
    /// <returns>The edges, rounded.</returns>
    private static (double, double, double, double) Round(PdfRectangle rectangle) =>
        (Math.Round(rectangle.Left, 9), Math.Round(rectangle.Bottom, 9), Math.Round(rectangle.Right, 9), Math.Round(rectangle.Top, 9));

    /// <summary>
    ///     A point, for exact comparison of rounded coordinates.
    /// </summary>
    /// <param name="X">The x coordinate.</param>
    /// <param name="Y">The y coordinate.</param>
    private readonly record struct PdfPoint(double X, double Y);
}
