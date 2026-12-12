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
        // Arrange: a visible image drawn on the page, and the image of the off layer defined but not drawn
        using var document = Open("100 0 0 100 10 10 cm /Im0 Do");

        // Act: list the images with the undrawn ones
        var images = PdfImageExtractor.Extract(document.Pages[0], new PdfImageExtractionOptions { IncludeUndrawnImages = true }, TestContext.Current.CancellationToken);

        // Assert: both are listed and neither is hidden
        Assert.Equal(2, images.Count);
        Assert.All(images, image => Assert.Equal(PdfHiddenReason.None, image.HiddenReasons));
        Assert.All(images, image => Assert.False(image.IsHidden));
        Assert.True(images[0].IsDrawn);
        Assert.False(images[1].IsDrawn);
    }

    /// <summary>
    ///     Proves that an image whose own optional content entry is off, and an image drawn inside an off sequence or
    ///     form, are hidden, and that the context of the options decides.
    /// </summary>
    [Fact]
    public void PdfImageExtractor_Extract_OptionalContent_HiddenByEntrySequenceAndForm()
    {
        // Arrange: the image of the off layer, a visible image inside an off sequence, and one inside an on sequence
        using var document = Open("/ImOff Do /OC /Off BDC /Im0 Do EMC /OC /On BDC /Im0 Do EMC");

        // Act: list the images
        var images = PdfImageExtractor.Extract(document.Pages[0], null, TestContext.Current.CancellationToken);

        // Assert: the first two are hidden by optional content; the last is not
        Assert.Equal([true, true, false], images.Select(image => image.IsInHiddenOptionalContent).ToArray());
        Assert.Equal(PdfHiddenReason.OptionalContentHidden, images[0].HiddenReasons);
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
        Assert.True(viewing.IsInHiddenOptionalContent);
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
        Assert.Equal(PdfHiddenReason.ClippedOut, images[0].HiddenReasons);
        Assert.Equal(PdfHiddenReason.None, images[1].HiddenReasons);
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
        Assert.Equal(PdfHiddenReason.OutsideCropBox, images[2].HiddenReasons);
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
            "q /Z gs 50 0 0 50 10 10 cm /Im0 Do Q q 50 0 0 0 10 10 cm /Im0 Do Q q 50 0 0 50 10 10 cm /Im0 Do Q",
            "/ExtGState << /Z << /ca 0 >> >>");

        // Act: list the images
        var images = PdfImageExtractor.Extract(document.Pages[0], null, TestContext.Current.CancellationToken);

        // Assert: transparent, zero-sized, visible
        Assert.Equal(
            [PdfHiddenReason.Transparent, PdfHiddenReason.ZeroSize, PdfHiddenReason.None],
            images.Select(image => image.HiddenReasons).ToArray());
    }

    /// <summary>
    ///     Opens a one-page document with the standard layers, the visible image <c>/Im0</c>, and the image of the
    ///     off layer <c>/ImOff</c>.
    /// </summary>
    /// <param name="content">The page's content.</param>
    /// <param name="extraResources">Further resource entries, such as an <c>/ExtGState</c>.</param>
    /// <param name="pageEntries">Further page entries, such as a crop box.</param>
    /// <returns>The opened document.</returns>
    private static PdfDocument Open(string content, string extraResources = "", string pageEntries = "") =>
        OptionalContentTestFile.Open(
            content,
            resources: $"/Properties << /On 10 0 R /Off 11 0 R >> /XObject << /Im0 12 0 R /ImOff 13 0 R >> {extraResources}",
            pageEntries: pageEntries,
            more: builder =>
            {
                builder.Stream(12, ImageEntries, [0]);
                builder.Stream(13, ImageEntries + " /OC 11 0 R", [0]);
            });
}
