using DemaConsulting.PdfKit.Core.Tests.TestSupport;

namespace DemaConsulting.PdfKit.Core.Tests.Extraction;

/// <summary>
///     Unit tests of the hidden image behavior of the PdfImageExtractor unit: <see cref="PdfPageImage.HiddenReasons"/>
///     and its derived members, and <see cref="PdfImageExtractionOptions.OptionalContent"/>.
/// </summary>
/// <remarks>
///     Each test opens a hand-written one-page document (<see cref="OptionalContentTestFile"/>: object 10 is a layer
///     that is on, object 11 a layer that is off, named <c>/On</c> and <c>/Off</c> in the page's properties) with a
///     one-sample image <c>/Im0</c> and the same image in the off layer as <c>/ImOff</c>.
/// </remarks>
public class PdfImageExtractorHiddenTests
{
    /// <summary>
    ///     The dictionary entries of the one-sample test image.
    /// </summary>
    private const string ImageEntries = "/Type /XObject /Subtype /Image /Width 1 /Height 1 /ColorSpace /DeviceGray /BitsPerComponent 8";

    /// <summary>
    ///     Proves that a visible image, and an image the content does not draw, have no hidden reasons.
    /// </summary>
    [Fact]
    public void PdfImageExtractor_Extract_VisibleAndUndrawnImages_NotHidden()
    {
        // Arrange: a visible image drawn on the page, and the images of the off layer and with a soft mask defined but
        // not drawn
        using var document = Open("100 0 0 100 10 10 cm /Im0 Do");

        // Act: list the images with the undrawn ones
        var images = PdfImageExtractor.Extract(document.Pages[0], new PdfImageExtractionOptions { IncludeUndrawnImages = true }, TestContext.Current.CancellationToken);

        // Assert: all are listed and none is hidden
        Assert.Equal(3, images.Count);
        Assert.All(images, image => Assert.Equal(PdfHiddenReasons.None, image.HiddenReasons));
        Assert.All(images, image => Assert.False(image.IsHidden));
        Assert.True(images[0].IsDrawn);
        Assert.False(images[1].IsDrawn);
        Assert.False(images[2].IsDrawn);
    }

    /// <summary>
    ///     Proves that an image whose own optional content entry is off, and an image drawn inside an off sequence or
    ///     form, are hidden, and that the context of the options decides.
    /// </summary>
    [Fact]
    public void PdfImageExtractor_Extract_OptionalContent_HiddenByEntrySequenceAndForm()
    {
        // Arrange: the image of the off layer, a visible image inside an off sequence, and one inside an on sequence
        using var document = Open("q 50 0 0 50 10 10 cm /ImOff Do Q /OC /Off BDC q 50 0 0 50 100 10 cm /Im0 Do Q EMC /OC /On BDC q 50 0 0 50 200 10 cm /Im0 Do Q EMC");

        // Act: list the images
        var images = PdfImageExtractor.Extract(document.Pages[0], null, TestContext.Current.CancellationToken);

        // Assert: the first two are hidden by optional content; the last is not
        Assert.Equal([true, true, false], images.Select(image => image.IsOptionalContentHidden).ToArray());
        Assert.Equal(PdfHiddenReasons.OptionalContentHidden, images[0].HiddenReasons);
        Assert.Equal([true, true, false], images.Select(image => image.IsHidden).ToArray());
    }

    /// <summary>
    ///     Proves that the context of the options is used: an off layer that prints is visible when printing.
    /// </summary>
    [Fact]
    public void PdfImageExtractor_Extract_PrintContext_LayerThatPrintsIsVisible()
    {
        // Arrange: an off layer that prints, and its image
        using var document = OptionalContentTestFile.Open(
            "/ImOff Do",
            "<< /OCGs [10 0 R 11 0 R] /D << /OFF [11 0 R] /AS [<< /Event /Print /Category [/Print] /OCGs [11 0 R] >>] >> >>",
            ["<< /Type /OCG /Name (On) >>", "<< /Type /OCG /Name (Off) /Usage << /Print << /PrintState /ON >> >> >>"],
            "/XObject << /ImOff 12 0 R >>",
            more: builder => builder.Stream(12, ImageEntries + " /OC 11 0 R", [0]));

        // Act: list the images for viewing and for printing
        var viewing = Assert.Single(PdfImageExtractor.Extract(document.Pages[0], null, TestContext.Current.CancellationToken));
        var printing = Assert.Single(PdfImageExtractor.Extract(
            document.Pages[0],
            new PdfImageExtractionOptions { OptionalContent = PdfOptionalContentContext.ForPrint },
            TestContext.Current.CancellationToken));

        // Assert: hidden when viewing only
        Assert.True(viewing.IsOptionalContentHidden);
        Assert.False(printing.IsHidden);
    }

    /// <summary>
    ///     Proves that an image entirely outside the clip is clipped out, and one that overlaps the clip is not.
    /// </summary>
    [Fact]
    public void PdfImageExtractor_Extract_ClippedImage_EntirelyOutsideOnly()
    {
        // Arrange: a clip to [0 0 100 100]; an image at (200, 200), and one overlapping the clip
        using var document = Open("q 0 0 100 100 re W n q 100 0 0 100 200 200 cm /Im0 Do Q q 100 0 0 100 50 50 cm /Im0 Do Q Q");

        // Act: list the images
        var images = PdfImageExtractor.Extract(document.Pages[0], null, TestContext.Current.CancellationToken);

        // Assert: only the first is clipped out
        Assert.Equal([true, false], images.Select(image => image.IsClippedOut).ToArray());
        Assert.Equal(PdfHiddenReasons.ClippedOut, images[0].HiddenReasons);
        Assert.Equal(PdfHiddenReasons.None, images[1].HiddenReasons);
    }

    /// <summary>
    ///     Proves that an image entirely outside the crop box is flagged, and one straddling its edge is not.
    /// </summary>
    [Fact]
    public void PdfImageExtractor_Extract_OffCropBoxImage_OutsideOnly()
    {
        // Arrange: a crop box of [0 0 200 200]; images inside, straddling the edge, and outside
        using var document = Open(
            "q 50 0 0 50 10 10 cm /Im0 Do Q q 50 0 0 50 180 10 cm /Im0 Do Q q 50 0 0 50 300 300 cm /Im0 Do Q",
            pageEntries: "/CropBox [0 0 200 200]");

        // Act: list the images
        var images = PdfImageExtractor.Extract(document.Pages[0], null, TestContext.Current.CancellationToken);

        // Assert: only the last is outside
        Assert.Equal([false, false, true], images.Select(image => image.IsOutsideCropBox).ToArray());
        Assert.Equal(PdfHiddenReasons.OutsideCropBox, images[2].HiddenReasons);
    }

    /// <summary>
    ///     Proves that <see cref="PdfPageImage.VisibleFraction"/> is the share of the image bounds inside the clip and
    ///     the crop box: 1 inside, a fraction when partly clipped or off the page, 0 when entirely outside.
    /// </summary>
    [Fact]
    public void PdfImageExtractor_Extract_PartlyClippedAndOffPage_VisibleFraction()
    {
        // Arrange: a crop box of [0 0 200 200]; an image fully inside, one with a quarter inside (the corner at
        // (150, 150) of a 100 x 100 image reaches past the crop box on two sides), one half clipped by a clip to
        // [0 0 50 200], and one entirely outside
        using var document = Open(
            "q 50 0 0 50 10 10 cm /Im0 Do Q " +
            "q 100 0 0 100 150 150 cm /Im0 Do Q " +
            "q 0 0 50 200 re W n 100 0 0 100 0 0 cm /Im0 Do Q " +
            "q 50 0 0 50 300 300 cm /Im0 Do Q",
            pageEntries: "/CropBox [0 0 200 200]");

        // Act: list the images
        var images = PdfImageExtractor.Extract(document.Pages[0], null, TestContext.Current.CancellationToken);

        // Assert: the fractions, and that only the image with nothing inside is hidden
        Assert.Equal(4, images.Count);
        Assert.Equal(1.0, images[0].VisibleFraction, 6);
        Assert.Equal(0.25, images[1].VisibleFraction, 6);
        Assert.Equal(0.5, images[2].VisibleFraction, 6);
        Assert.Equal(0.0, images[3].VisibleFraction, 6);
        Assert.Equal([false, false, false, true], images.Select(image => image.IsHidden).ToArray());
    }

    /// <summary>
    ///     Proves that an image the content does not draw has no geometry and a visible fraction of 1.
    /// </summary>
    [Fact]
    public void PdfImageExtractor_Extract_UndrawnImage_VisibleFractionIsOne()
    {
        // Arrange: a page that draws nothing, and the images it defines
        using var document = Open(string.Empty);

        // Act: list the undrawn images
        var images = PdfImageExtractor.Extract(document.Pages[0], new PdfImageExtractionOptions { IncludeUndrawnImages = true }, TestContext.Current.CancellationToken);

        // Assert: they are not drawn and count as fully visible
        Assert.NotEmpty(images);
        Assert.All(images, image => Assert.False(image.IsDrawn));
        Assert.All(images, image => Assert.Equal(1.0, image.VisibleFraction));
    }

    /// <summary>
    ///     Proves that an image painted with fill alpha zero is transparent, and one placed with no area is flagged
    ///     as zero size.
    /// </summary>
    [Fact]
    public void PdfImageExtractor_Extract_ZeroAlphaAndDegeneratePlacement_Flagged()
    {
        // Arrange: an image with fill alpha 0, one flattened to a line, and an opaque one
        using var document = Open(
            "q /Z gs 50 0 0 50 10 10 cm /Im0 Do Q q 50 0 0 0 10 10 cm /Im0 Do Q q 50 0 0 50 100 10 cm /Im0 Do Q",
            "/ExtGState << /Z << /ca 0 >> >>");

        // Act: list the images
        var images = PdfImageExtractor.Extract(document.Pages[0], null, TestContext.Current.CancellationToken);

        // Assert: transparent, zero-sized, visible
        Assert.Equal(
            [PdfHiddenReasons.Transparent, PdfHiddenReasons.ZeroSize, PdfHiddenReasons.None],
            images.Select(image => image.HiddenReasons).ToArray());
    }

    /// <summary>
    ///     Proves that a drawn image is occluded by a later opaque rectangle or opaque image that contains its bounds,
    ///     and not by one that covers it only partly, one painted before it, a later image with a soft mask, or a later
    ///     rectangle that is not opaque; and that reading the result again is repeatable.
    /// </summary>
    [Fact]
    public void PdfImageExtractor_Extract_LaterOpaquePaint_OccludesImage()
    {
        // Arrange: image 1 under a rectangle, image 2 under an opaque image, image 3 under half of a rectangle, image 4 under
        // an image with a soft mask, image 5 under a half transparent rectangle, and image 6 over a rectangle
        using var document = Open(
            "q 50 0 0 50 10 10 cm /Im0 Do Q 0.5 g 0 0 100 100 re f " +
            "q 50 0 0 50 110 10 cm /Im0 Do Q q 60 0 0 60 105 5 cm /Im0 Do Q " +
            "q 50 0 0 50 10 110 cm /Im0 Do Q 0.5 g 0 100 40 100 re f " +
            "q 50 0 0 50 110 110 cm /Im0 Do Q q 60 0 0 60 105 105 cm /ImM Do Q " +
            "q 50 0 0 50 210 10 cm /Im0 Do Q q /Half gs 0.5 g 200 0 100 100 re f Q " +
            "0.5 g 200 100 100 100 re f q 50 0 0 50 210 110 cm /Im0 Do Q",
            "/ExtGState << /Half << /ca 0.5 >> >>");
        var page = document.Pages[0];
        var extractor = new PdfImageExtractor(page);

        // Act: run the page and read the result twice
        new PdfContentInterpreter(extractor).Run(page, PdfMatrix.Identity, TestContext.Current.CancellationToken);
        var images = extractor.GetResult();
        var again = extractor.GetResult();

        // Assert: images 1 and 2 are occluded; the others are not; the second read gives the same
        Assert.Equal(
            [true, true, false, false, false, false, false, false],
            images.Select(image => image.HiddenReasons.HasFlag(PdfHiddenReasons.Occluded)).ToArray());
        Assert.Equal(images.Select(image => image.HiddenReasons).ToArray(), again.Select(image => image.HiddenReasons).ToArray());
        Assert.Equal(PdfHiddenReasons.Occluded, images[0].HiddenReasons);
    }

    /// <summary>
    ///     Proves that a cover painted after the tracker's 4,096 records is missed rather than guessed, and that an
    ///     occlusion found within the records stays.
    /// </summary>
    [Fact]
    public void PdfImageExtractor_Extract_MoreThanTheTrackedPaints_LaterCoverMissed()
    {
        // Arrange: an image under a rectangle within the cap, a second image, then 4,100 small fills (past the cap), then a
        // rectangle over the second image
        var content = new System.Text.StringBuilder();
        content.Append("q 50 0 0 50 10 10 cm /Im0 Do Q 0.5 g 0 0 100 100 re f q 50 0 0 50 300 400 cm /Im0 Do Q ");
        for (var index = 0; index < 4_100; index++)
        {
            content.Append(System.Globalization.CultureInfo.InvariantCulture, $"0.8 g {110 + ((index % 40) * 10)} {110 + ((index / 40) * 5)} 1 1 re f ");
        }

        content.Append("0.5 g 280 380 100 100 re f");
        using var document = Open(content.ToString());

        // Act: list the images
        var images = PdfImageExtractor.Extract(document.Pages[0], null, TestContext.Current.CancellationToken);

        // Assert: only the first image is occluded; the cover of the second was past the cap and is missed
        Assert.Equal([PdfHiddenReasons.Occluded, PdfHiddenReasons.None], images.Select(image => image.HiddenReasons).ToArray());
    }

    /// <summary>
    ///     Opens a one-page document with the standard layers, the visible image <c>/Im0</c>, the image of the
    ///     off layer <c>/ImOff</c>, and an image with a soft mask <c>/ImM</c>.
    /// </summary>
    /// <param name="content">The page's content.</param>
    /// <param name="extraResources">Further resource entries, such as an <c>/ExtGState</c>.</param>
    /// <param name="pageEntries">Further page entries, such as a crop box.</param>
    /// <returns>The opened document.</returns>
    private static PdfDocument Open(string content, string extraResources = "", string pageEntries = "") =>
        OptionalContentTestFile.Open(
            content,
            resources: $"/Properties << /On 10 0 R /Off 11 0 R >> /XObject << /Im0 12 0 R /ImOff 13 0 R /ImM 14 0 R >> {extraResources}",
            pageEntries: pageEntries,
            more: builder =>
            {
                builder.Stream(12, ImageEntries, [0]);
                builder.Stream(13, ImageEntries + " /OC 11 0 R", [0]);
                builder.Stream(14, ImageEntries + " /SMask 15 0 R", [0]);
                builder.Stream(15, ImageEntries, [255]);
            });
}
