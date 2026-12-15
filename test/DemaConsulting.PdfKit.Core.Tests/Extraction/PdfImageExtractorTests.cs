using DemaConsulting.PdfKit.Core.Tests.TestSupport;
using DemaConsulting.PdfKit.Objects;

namespace DemaConsulting.PdfKit.Core.Tests.Extraction;

/// <summary>
///     Unit tests for the PdfImageExtractor unit: <see cref="PdfImageExtractor"/>, <see cref="PdfPageImage"/>,
///     <see cref="PdfPageImageSource"/>, and <see cref="PdfImageExtractionOptions"/>.
/// </summary>
/// <remarks>
///     Each test opens a hand-written one-page document (<see cref="ExtractionTestFile"/>) with the images, forms, and
///     resources of its case, and runs it through the extractor with its documented dependency, the content
///     interpreter. Image data is compressed with the test encoders and JPEG data comes from
///     <see cref="TestJpegBuilder"/>, independently of PdfKit's writer.
/// </remarks>
public class PdfImageExtractorTests
{
    /// <summary>
    ///     The samples of a 2 by 2 RGB image: red, green, blue, and white.
    /// </summary>
    private static readonly byte[] Samples = [255, 0, 0, 0, 255, 0, 0, 0, 255, 255, 255, 255];

    /// <summary>
    ///     Proves that a drawn image XObject is listed with its resource name, object, parameters, placement, bounds in
    ///     page and display space, location, and data decoded through its Flate filter.
    /// </summary>
    [Fact]
    public void PdfImageExtractor_Extract_ImageXObject_PlacementParametersAndData()
    {
        // Arrange: a Flate-compressed 2 by 2 RGB image drawn 60 by 40 points at (10, 20)
        var compressed = TestEncoders.ZlibCompress(Samples);
        using var document = ExtractionTestFile.Open(
            "q 60 0 0 40 10 20 cm /Im0 Do Q",
            "/XObject << /Im0 5 0 R >>",
            objects: builder => builder.Stream(5, "/Type /XObject /Subtype /Image /Width 2 /Height 2 /ColorSpace /DeviceRGB /BitsPerComponent 8 /Interpolate true /Filter /FlateDecode", compressed));

        // Act: list the images and decode the one found
        var image = Assert.Single(PdfImageExtractor.Extract(document.Pages[0], null, TestContext.Current.CancellationToken));
        var decoded = image.Decode();

        // Assert: what the image is and where it is drawn
        Assert.Equal(PdfPageImageSource.XObject, image.Source);
        Assert.Equal("Im0", image.ResourceName!.Value);
        Assert.Equal(new PdfObjectId(5, 0), image.ObjectId);
        Assert.NotNull(image.Stream);
        Assert.Equal((2, 2, 8), (image.Width, image.Height, image.BitsPerComponent));
        Assert.Equal(new PdfName("DeviceRGB"), image.RawColorSpace);
        Assert.Equal("DeviceRGB", image.ColorSpaceName!.Value);
        Assert.Equal(["FlateDecode"], image.Filters.Select(filter => filter.Value));
        Assert.Null(image.DecodeParms);
        Assert.True(image.IsInterpolated);
        Assert.False(image.IsImageMask);
        Assert.True(image.IsDrawn);
        Assert.Equal(new PdfMatrix(60, 0, 0, 40, 10, 20), image.Placement);
        Assert.Equal(new PdfRectangle(10, 20, 70, 60), image.Bounds);
        Assert.Equal(new PdfDisplayRectangle(10, 732, 60, 40), image.DisplayBounds);
        Assert.Equal(2, image.Location!.Value.OperationIndex);
        Assert.Equal("XObject /Im0 2x2 /DeviceRGB", image.ToString());

        // Assert: the stored data and the raw samples after the Flate filter
        Assert.Equal(compressed, image.EncodedData.ToArray());
        Assert.True(decoded.IsComplete);
        Assert.Equal(Samples, decoded.Data.ToArray());
    }

    /// <summary>
    ///     Proves that a JPEG image decodes to the JPEG file's bytes with <c>DCTDecode</c> left to apply, also when the
    ///     JPEG data is further compressed with Flate.
    /// </summary>
    [Fact]
    public void PdfImageExtractor_Decode_JpegImages_JpegBytesLeftEncoded()
    {
        // Arrange: a plain JPEG image and one compressed again with Flate
        var jpeg = TestJpegBuilder.Create(2, 2, 3);
        using var document = ExtractionTestFile.Open(
            "/Im0 Do /Im1 Do",
            "/XObject << /Im0 5 0 R /Im1 6 0 R >>",
            objects: builder => builder
                .Stream(5, "/Type /XObject /Subtype /Image /Width 2 /Height 2 /ColorSpace /DeviceRGB /BitsPerComponent 8 /Filter /DCTDecode", jpeg)
                .Stream(6, "/Type /XObject /Subtype /Image /Width 2 /Height 2 /ColorSpace /DeviceRGB /BitsPerComponent 8 /Filter [/FlateDecode /DCTDecode]", TestEncoders.ZlibCompress(jpeg)));

        // Act: list the images and decode both
        var images = PdfImageExtractor.Extract(document.Pages[0], null, cancellationToken: TestContext.Current.CancellationToken);
        var plain = images[0].Decode();
        var compressed = images[1].Decode();

        // Assert: the JPEG bytes, with DCTDecode remaining
        Assert.Equal(jpeg, plain.Data.ToArray());
        Assert.Equal(jpeg, images[0].EncodedData.ToArray());
        Assert.Equal(["DCTDecode"], plain.RemainingFilters.Select(filter => filter.Value));
        Assert.Equal(jpeg, compressed.Data.ToArray());
        Assert.Equal(["DCTDecode"], compressed.RemainingFilters.Select(filter => filter.Value));
        Assert.Equal(["FlateDecode", "DCTDecode"], images[1].Filters.Select(filter => filter.Value));
    }

    /// <summary>
    ///     Proves that an inline image is listed with its expanded parameters, its data decoded through its filter, and
    ///     its location.
    /// </summary>
    [Fact]
    public void PdfImageExtractor_Extract_InlineImage_ExpandedParametersAndData()
    {
        // Arrange: a 2 by 1 RGB inline image in ASCII hex, drawn 20 by 10 points
        using var document = ExtractionTestFile.Open("q 20 0 0 10 0 0 cm BI /W 2 /H 1 /CS /RGB /BPC 8 /F /AHx ID FF00000000FF> EI Q");

        // Act: list the images and decode the one found
        var image = Assert.Single(PdfImageExtractor.Extract(document.Pages[0], null, TestContext.Current.CancellationToken));
        var decoded = image.Decode();

        // Assert: an inline image with full keys and names, at the BI operation, decoded to its samples
        Assert.Equal(PdfPageImageSource.Inline, image.Source);
        Assert.Null(image.ResourceName);
        Assert.Null(image.ObjectId);
        Assert.Null(image.Stream);
        Assert.Equal((2, 1, 8), (image.Width, image.Height, image.BitsPerComponent));
        Assert.True(image.Dictionary.ContainsKey("Width"));
        Assert.Equal("DeviceRGB", image.ColorSpaceName!.Value);
        Assert.Equal(["ASCIIHexDecode"], image.Filters.Select(filter => filter.Value));
        Assert.Equal(new PdfRectangle(0, 0, 20, 10), image.Bounds);
        Assert.Equal(2, image.Location!.Value.OperationIndex);
        Assert.Equal(new byte[] { 0xFF, 0, 0, 0, 0, 0xFF }, decoded.Data.ToArray());
    }

    /// <summary>
    ///     Proves that an inline image's color space resource name is resolved through the resources of the content
    ///     that draws it — the page's, or a form's own — and that an undefined name is kept without a color space.
    /// </summary>
    [Fact]
    public void PdfImageExtractor_Extract_InlineColorSpaceNames_ResolvedThroughDrawingResources()
    {
        // Arrange: inline images naming /CS0 on the page and in a form whose resources define /CS0 differently, and
        // one naming an undefined /CS9
        var form = PdfTestFileBuilder.Latin1("BI /W 1 /H 1 /CS /CS0 /BPC 8 ID x EI");
        using var document = ExtractionTestFile.Open(
            "BI /W 1 /H 1 /CS /CS0 /BPC 8 ID x EI /Fm1 Do BI /W 1 /H 1 /CS /CS9 /BPC 8 ID x EI",
            "/ColorSpace << /CS0 [/Indexed /DeviceRGB 1 <FF000000FF00>] >> /XObject << /Fm1 5 0 R >>",
            objects: builder => builder
                .Stream(5, "/Type /XObject /Subtype /Form /BBox [0 0 1 1] /Resources << /ColorSpace << /CS0 6 0 R >> >>", form)
                .Object(6, "[/CalGray << /WhitePoint [0.9505 1 1.089] >>]"));

        // Act: list the images
        var images = PdfImageExtractor.Extract(document.Pages[0], null, cancellationToken: TestContext.Current.CancellationToken);

        // Assert: the page's Indexed space, the form's CalGray space, and the undefined name alone
        Assert.Equal(3, images.Count);
        Assert.Equal("Indexed", images[0].ColorSpaceName!.Value);
        Assert.IsType<PdfArray>(images[0].RawColorSpace);
        Assert.Equal("CalGray", images[1].ColorSpaceName!.Value);
        Assert.Equal(PdfContentScopeKind.Form, images[1].Location!.Value.Scope.Kind);
        Assert.Null(images[2].RawColorSpace);
        Assert.Equal("CS9", images[2].ColorSpaceName!.Value);
    }

    /// <summary>
    ///     Proves that an inline image written with every abbreviation of ISO 32000-2 Tables 91 and 92 is listed with
    ///     the full keys and names: its parameters, color space, and filters all read as for an image XObject.
    /// </summary>
    [Fact]
    public void PdfImageExtractor_Extract_InlineImage_AllAbbreviationsExpanded()
    {
        // Arrange: an inline image with every abbreviated key, an abbreviated Indexed color space, and a filter array
        using var document = ExtractionTestFile.Open(
            "BI /W 2 /H 1 /BPC 8 /CS [/I /CMYK 1 <00000000 FFFFFFFF>] /F [/AHx /Fl] /D [0 1] /DP [null << /Predictor 1 >>] " +
            "/IM false /I true /L 5 /Intent /Perceptual ID 00FF> EI");

        // Act: list the images
        var image = Assert.Single(PdfImageExtractor.Extract(document.Pages[0], null, TestContext.Current.CancellationToken));

        // Assert: no abbreviated key remains in the dictionary
        Assert.Equal(
            ["BitsPerComponent", "ColorSpace", "Decode", "DecodeParms", "Filter", "Height", "ImageMask", "Intent", "Interpolate", "Length", "Width"],
            image.Dictionary.Keys.Select(key => key.Value).Order(StringComparer.Ordinal));

        // Assert: the parameters read as the full keys: size, depth, Indexed space over DeviceCMYK, filters, parameters
        Assert.Equal((2, 1, 8), (image.Width, image.Height, image.BitsPerComponent));
        Assert.Equal("Indexed", image.ColorSpaceName!.Value);
        Assert.Equal("DeviceCMYK", Assert.IsType<PdfName>(Assert.IsType<PdfArray>(image.RawColorSpace)[1]).Value);
        Assert.Equal(["ASCIIHexDecode", "FlateDecode"], image.Filters.Select(filter => filter.Value));
        Assert.Equal(2, Assert.IsType<PdfArray>(image.DecodeParms).Count);
        Assert.False(image.IsImageMask);
        Assert.True(image.IsInterpolated);
        Assert.Equal("Perceptual", Assert.IsType<PdfName>(image.Dictionary["Intent"]).Value);
    }

    /// <summary>
    ///     Proves that every abbreviated inline image filter and color space name is expanded in the listed image.
    /// </summary>
    /// <param name="key">The key whose value is abbreviated.</param>
    /// <param name="abbreviation">The abbreviated name.</param>
    /// <param name="full">The full name.</param>
    [Theory]
    [InlineData("CS", "G", "DeviceGray")]
    [InlineData("CS", "RGB", "DeviceRGB")]
    [InlineData("CS", "CMYK", "DeviceCMYK")]
    [InlineData("F", "AHx", "ASCIIHexDecode")]
    [InlineData("F", "A85", "ASCII85Decode")]
    [InlineData("F", "LZW", "LZWDecode")]
    [InlineData("F", "Fl", "FlateDecode")]
    [InlineData("F", "RL", "RunLengthDecode")]
    [InlineData("F", "CCF", "CCITTFaxDecode")]
    [InlineData("F", "DCT", "DCTDecode")]
    public void PdfImageExtractor_Extract_InlineImageNames_AbbreviationsExpanded(string key, string abbreviation, string full)
    {
        // Arrange: an inline image with the abbreviation, with a declared length so that the data ends regardless of
        // the filter
        using var document = ExtractionTestFile.Open($"BI /W 1 /H 1 /BPC 8 /L 1 /{key} /{abbreviation} ID x\nEI");

        // Act: list the images
        var image = Assert.Single(PdfImageExtractor.Extract(document.Pages[0], null, TestContext.Current.CancellationToken));

        // Assert: the family name or the filter list holds the full name
        if (key == "CS")
        {
            Assert.Equal(full, image.ColorSpaceName!.Value);
            Assert.Equal(full, Assert.IsType<PdfName>(image.RawColorSpace).Value);
        }
        else
        {
            Assert.Equal([full], image.Filters.Select(filter => filter.Value));
        }
    }

    /// <summary>
    ///     Proves that each listed image carries the resources of the content stream it came from: the page's for
    ///     images drawn by the page or by a form without resources, a form's own for images drawn inside it, and the
    ///     dictionary an undrawn image was listed from.
    /// </summary>
    [Fact]
    public void PdfImageExtractor_Extract_Images_ResourcesOfSourceContent()
    {
        // Arrange: the page draws an inline image and an image XObject, form 6 (own resources) draws an inline image,
        // form 7 (no resources) draws the page's image XObject, and form 8 (own resources) only lists an undrawn image
        var image = "/Type /XObject /Subtype /Image /Width 2 /Height 2 /ColorSpace /DeviceRGB /BitsPerComponent 8";
        using var document = ExtractionTestFile.Open(
            "BI /W 1 /H 1 /CS /G /BPC 8 ID x EI /Im0 Do /Fm1 Do /Fm2 Do /Fm3 Do",
            "/XObject << /Im0 5 0 R /Fm1 6 0 R /Fm2 7 0 R /Fm3 8 0 R >>",
            objects: builder => builder
                .Stream(5, image, Samples)
                .Stream(6, "/Type /XObject /Subtype /Form /BBox [0 0 1 1] /Resources << /ColorSpace << /CS0 /DeviceGray >> >>", PdfTestFileBuilder.Latin1("BI /W 1 /H 1 /CS /CS0 /BPC 8 ID x EI"))
                .Stream(7, "/Type /XObject /Subtype /Form /BBox [0 0 1 1]", PdfTestFileBuilder.Latin1("/Im0 Do"))
                .Stream(8, "/Type /XObject /Subtype /Form /BBox [0 0 1 1] /Resources << /XObject << /ImU 9 0 R >> >>", PdfTestFileBuilder.Latin1("0 0 m"))
                .Stream(9, image, Samples));
        var page = document.Pages[0];

        // Act: list the images including the undrawn one
        var images = PdfImageExtractor.Extract(page, new PdfImageExtractionOptions { IncludeUndrawnImages = true }, TestContext.Current.CancellationToken);

        // Assert: five images: the page's inline image and XObject, the form's inline image, the XObject drawn by the
        // form without resources, and the undrawn one
        Assert.Equal(5, images.Count);
        Assert.Equal([true, true, true, true, false], images.Select(item => item.IsDrawn));

        // Assert: the page's resources for what the page and the resource-less form draw
        Assert.Same(page.Resources, images[0].Resources);
        Assert.Same(page.Resources, images[1].Resources);
        Assert.Same(page.Resources, images[3].Resources);

        // Assert: the form's own resources, which define the color space name the inline image uses
        Assert.NotSame(page.Resources, images[2].Resources);
        Assert.True(images[2].Resources!.Get<PdfDictionary>("ColorSpace", document)!.ContainsKey("CS0"));
        Assert.Equal("DeviceGray", images[2].ColorSpaceName!.Value);

        // Assert: the undrawn image comes from the resources of the form that lists it
        Assert.Equal("ImU", images[4].ResourceName!.Value);
        Assert.NotSame(page.Resources, images[4].Resources);
        Assert.True(images[4].Resources!.Get<PdfDictionary>("XObject", document)!.ContainsKey("ImU"));
    }

    /// <summary>
    ///     Proves that soft masks, color-key and stencil masks, and stencil mask images are reported.
    /// </summary>
    [Fact]
    public void PdfImageExtractor_Extract_Masks_Reported()
    {
        // Arrange: an image with a soft mask and a color-key mask, an image with a stencil mask, and a stencil mask
        // image without bits per component or color space
        using var document = ExtractionTestFile.Open(
            "/Im0 Do /Im1 Do /Im2 Do",
            "/XObject << /Im0 5 0 R /Im1 7 0 R /Im2 8 0 R >>",
            objects: builder => builder
                .Stream(5, "/Type /XObject /Subtype /Image /Width 2 /Height 2 /ColorSpace /DeviceRGB /BitsPerComponent 8 /SMask 6 0 R /Mask [0 10 0 10 0 10]", Samples)
                .Stream(6, "/Type /XObject /Subtype /Image /Width 2 /Height 2 /ColorSpace /DeviceGray /BitsPerComponent 8", [0, 85, 170, 255])
                .Stream(7, "/Type /XObject /Subtype /Image /Width 2 /Height 2 /ColorSpace /DeviceRGB /BitsPerComponent 8 /Mask 8 0 R", Samples)
                .Stream(8, "/Type /XObject /Subtype /Image /Width 2 /Height 2 /ImageMask true", [0x40, 0x80]));

        // Act: list the images
        var images = PdfImageExtractor.Extract(document.Pages[0], null, cancellationToken: TestContext.Current.CancellationToken);

        // Assert: the soft mask stream and color-key array, the stencil mask stream, and the stencil mask image
        Assert.Equal(3, images.Count);
        Assert.Equal(2, images[0].SoftMask!.Dictionary.Get<PdfInteger>("Width")!.Value);
        Assert.Equal(6, Assert.IsType<PdfArray>(images[0].Mask).Count);
        Assert.Null(images[1].SoftMask);
        Assert.IsType<PdfStream>(images[1].Mask);
        Assert.True(images[2].IsImageMask);
        Assert.Equal(1, images[2].BitsPerComponent);
        Assert.Null(images[2].RawColorSpace);
        Assert.Null(images[2].ColorSpaceName);
        Assert.Null(images[0].SoftMask!.Dictionary.Get("SMask"));
    }

    /// <summary>
    ///     Proves that an image drawn twice is listed twice, that an image drawn by a form is located in the form's
    ///     scope, and that the marked-content identifier of an image is reported.
    /// </summary>
    [Fact]
    public void PdfImageExtractor_Extract_RepeatedAndFormImages_ListedPerDraw()
    {
        // Arrange: the image drawn twice on the page, once inside /Figure with MCID 3, and once by a form
        using var document = ExtractionTestFile.Open(
            "/Im0 Do /Figure <</MCID 3>> BDC 1 0 0 1 5 0 cm /Im0 Do EMC /Fm1 Do",
            "/XObject << /Im0 5 0 R /Fm1 6 0 R >>",
            objects: builder => builder
                .Stream(5, "/Type /XObject /Subtype /Image /Width 2 /Height 2 /ColorSpace /DeviceRGB /BitsPerComponent 8", Samples)
                .Stream(6, "/Type /XObject /Subtype /Form /BBox [0 0 10 10] /Resources << /XObject << /Im0 5 0 R >> >>", PdfTestFileBuilder.Latin1("q /Im0 Do Q")));

        // Act: list the images
        var images = PdfImageExtractor.Extract(document.Pages[0], null, cancellationToken: TestContext.Current.CancellationToken);

        // Assert: three draws of the same object; the second has MCID 3; the third is operation 1 of the form drawn by
        // page operation 5
        Assert.Equal(3, images.Count);
        Assert.All(images, image => Assert.Equal(new PdfObjectId(5, 0), image.ObjectId));
        Assert.Null(images[0].Mcid);
        Assert.Equal(3, images[1].Mcid);
        Assert.Equal("Figure", images[1].MarkedContent!.Tag.Value);
        Assert.Equal(5, images[1].Placement!.Value.E);
        Assert.Equal([5, 1], images[2].Location!.Value.GetPath());
    }

    /// <summary>
    ///     Proves that the parameters of an image drawn many times — an XObject with a long filter chain and an inline
    ///     image with many parameters, each drawn by a fan-out of forms — are read once and shared by every draw.
    /// </summary>
    [Fact]
    public void PdfImageExtractor_Extract_ImageFanOut_ParametersShared()
    {
        // Arrange: form 6, drawn ten times, draws an XObject whose /Filter names 20 filters and an inline image of 103
        // parameters, ten times each
        var entries = string.Concat(Enumerable.Range(0, 100).Select(index => $"/K{index} {index} "));
        var leaf = string.Concat(Enumerable.Repeat($"/Im0 Do BI /W 1 /H 1 /IM true {entries}ID \u0080 EI ", 10));
        using var document = ExtractionTestFile.Open(
            string.Concat(Enumerable.Repeat("/Fm1 Do ", 10)),
            "/XObject << /Fm1 6 0 R >>",
            objects: builder => builder
                .Stream(5, $"/Type /XObject /Subtype /Image /Width 1 /Height 1 /ImageMask true /Filter [{string.Concat(Enumerable.Repeat("/AHx ", 20))}]", PdfTestFileBuilder.Latin1("80>"))
                .Stream(6, "/Type /XObject /Subtype /Form /BBox [0 0 10 10] /Resources << /XObject << /Im0 5 0 R >> >>", PdfTestFileBuilder.Latin1(leaf)));

        // Act: list the images
        var images = PdfImageExtractor.Extract(document.Pages[0], null, cancellationToken: TestContext.Current.CancellationToken);

        // Assert: 100 XObject draws sharing one filter list of 20 names, whose decoding is refused, and 100 inline
        // draws sharing one parameter dictionary per inline image operation
        var xObjects = images.Where(image => image.Source == PdfPageImageSource.XObject).ToList();
        var inline = images.Where(image => image.Source == PdfPageImageSource.Inline).ToList();
        Assert.Equal((100, 100), (xObjects.Count, inline.Count));
        Assert.Single(xObjects.Select(image => image.Filters).Distinct(ReferenceEqualityComparer.Instance));
        Assert.Equal(20, xObjects[0].Filters.Count);
        Assert.Throws<PdfFormatException>(() => xObjects[0].Decode());
        Assert.Equal(10, inline.Select(image => image.Dictionary).Distinct(ReferenceEqualityComparer.Instance).Count());
        Assert.All(inline, image => Assert.Equal((1, 1, 1), (image.Width, image.Height, image.BitsPerComponent)));
    }

    /// <summary>
    ///     Proves that images the page's resources and its drawn forms' resources define but the content never draws
    ///     are listed after the drawn ones, once each and without placement, only when the options ask for them.
    /// </summary>
    [Fact]
    public void PdfImageExtractor_Extract_UndrawnImages_ListedOnlyWhenAsked()
    {
        // Arrange: the page draws Im0 and a form; Im1 is never drawn; the drawn form defines the drawn Im0 and the
        // undrawn Im2; an undrawn form defines Im3, which is not listed because the form is not drawn
        var image = "/Type /XObject /Subtype /Image /Width 2 /Height 2 /ColorSpace /DeviceRGB /BitsPerComponent 8";
        using var document = ExtractionTestFile.Open(
            "/Im0 Do /Fm1 Do",
            "/XObject << /Im0 5 0 R /Im1 6 0 R /Fm1 7 0 R /Fm2 9 0 R >>",
            objects: builder => builder
                .Stream(5, image, Samples)
                .Stream(6, image, Samples)
                .Stream(7, "/Type /XObject /Subtype /Form /BBox [0 0 1 1] /Resources << /XObject << /Im0 5 0 R /Im2 8 0 R >> >>", PdfTestFileBuilder.Latin1("0 0 m"))
                .Stream(8, image, Samples)
                .Stream(9, "/Type /XObject /Subtype /Form /BBox [0 0 1 1] /Resources << /XObject << /Im3 10 0 R >> >>", PdfTestFileBuilder.Latin1("0 0 m"))
                .Stream(10, image, Samples));
        var page = document.Pages[0];

        // Act: list the images without and with the undrawn ones
        var drawn = PdfImageExtractor.Extract(page, null, cancellationToken: TestContext.Current.CancellationToken);
        var all = PdfImageExtractor.Extract(page, new PdfImageExtractionOptions { IncludeUndrawnImages = true }, TestContext.Current.CancellationToken);

        // Assert: only Im0 by default; with the option, Im0 then the undrawn Im1 and Im2 without placement
        Assert.Equal("Im0", Assert.Single(drawn).ResourceName!.Value);
        Assert.Equal(["Im0", "Im1", "Im2"], all.Select(item => item.ResourceName!.Value));
        Assert.Equal([true, false, false], all.Select(item => item.IsDrawn));
        var undrawn = all[1];
        Assert.Null(undrawn.Placement);
        Assert.Null(undrawn.Quad);
        Assert.Null(undrawn.Bounds);
        Assert.Null(undrawn.DisplayBounds);
        Assert.Null(undrawn.Location);
        Assert.Null(undrawn.Mcid);
        Assert.Equal(new PdfObjectId(6, 0), undrawn.ObjectId);
        Assert.Equal(Samples, undrawn.Decode().Data.ToArray());
    }

    /// <summary>
    ///     Proves that the typed image parameters are read: the <c>/Decode</c> numbers exactly as stored (including a CMYK
    ///     inverted array and real numbers), the number of color components of each color space family (stencil mask,
    ///     ICC profile, DeviceN, indexed, and unknown), and the rendering intent.
    /// </summary>
    [Fact]
    public void PdfImageExtractor_Extract_DecodeIntentAndComponents_TypedValues()
    {
        // Arrange: eight images with different color spaces, decode arrays, and intents, and one ICC profile
        var data = new byte[] { 0, 0, 0 };
        const string Image = "/Type /XObject /Subtype /Image /Width 1 /Height 1 /BitsPerComponent 8";
        using var document = ExtractionTestFile.Open(
            "/Im0 Do /Im1 Do /Im2 Do /Im3 Do /Im4 Do /Im5 Do /Im6 Do /Im7 Do",
            "/XObject << /Im0 5 0 R /Im1 6 0 R /Im2 7 0 R /Im3 8 0 R /Im4 9 0 R /Im5 10 0 R /Im6 11 0 R /Im7 12 0 R >>",
            objects: builder => builder
                .Stream(5, $"{Image} /ColorSpace /DeviceRGB /Decode [1 0 1 0 1 0] /Intent /Perceptual", data)
                .Stream(6, $"{Image} /ColorSpace /DeviceCMYK /Decode [1 0 1 0 1 0 1 0] /Filter /DCTDecode", data)
                .Stream(7, "/Type /XObject /Subtype /Image /Width 1 /Height 1 /ImageMask true /Decode [1 0]", data)
                .Stream(8, $"{Image} /ColorSpace [/ICCBased 20 0 R] /Decode [0 0.5 0 1 0 1]", data)
                .Stream(9, $"{Image} /ColorSpace [/DeviceN [/A /B] /DeviceRGB << /FunctionType 2 /Domain [0 1] /N 1 >>] /Decode [0 1 0 1]", data)
                .Stream(10, $"{Image} /ColorSpace [/Indexed /DeviceRGB 1 <000000FFFFFF>]", data)
                .Stream(11, "/Type /XObject /Subtype /Image /Width 1 /Height 1 /Filter /JPXDecode", data)
                .Stream(12, $"{Image} /ColorSpace [/ICCBased 21 0 R] /Decode [0 1 0 1]", data)
                .Stream(20, "/N 3", data)
                .Stream(21, "/N 2", data));

        // Act: list the images
        var extractor = new PdfImageExtractor(document.Pages[0]);
        new PdfContentInterpreter(extractor).Run(document.Pages[0], cancellationToken: TestContext.Current.CancellationToken);
        var images = extractor.GetResult();

        // Assert: the decode arrays as stored, the component counts, and the intents
        Assert.Equal(8, images.Count);
        Assert.Equal([1.0, 0, 1, 0, 1, 0], images[0].DecodeArray);
        Assert.Equal([1.0, 0, 1, 0, 1, 0, 1, 0], images[1].DecodeArray);
        Assert.Equal([1.0, 0], images[2].DecodeArray);
        Assert.Equal([0.0, 0.5, 0, 1, 0, 1], images[3].DecodeArray);
        Assert.Equal([0.0, 1, 0, 1], images[4].DecodeArray);
        Assert.Null(images[5].DecodeArray);
        Assert.Null(images[6].DecodeArray);
        Assert.Equal([0.0, 1, 0, 1], images[7].DecodeArray);
        Assert.Equal([3, 4, 1, 3, 2, 1], images.Take(6).Select(image => image.ComponentCount ?? -1).ToArray());
        Assert.Null(images[6].ComponentCount);
        Assert.Null(images[7].ComponentCount);
        Assert.True(images[2].IsImageMask);
        Assert.Equal(new PdfName("Perceptual"), images[0].Intent);
        Assert.All(images.Skip(1), image => Assert.Null(image.Intent));
        Assert.Empty(extractor.Issues);
    }

    /// <summary>
    ///     Proves that a <c>/Decode</c> array that cannot be used is not returned and is reported once per image
    ///     dictionary as an image defect with the page and the image object: a wrong number of values, an entry that is
    ///     not an array, a value that is not a number, an odd number of values for an unknown color space, and an inline
    ///     image.
    /// </summary>
    [Fact]
    public void PdfImageExtractor_Issues_InvalidDecode_NullWithImageDefectPerImage()
    {
        // Arrange: four damaged XObjects (the first drawn twice) and a damaged inline image
        var data = new byte[] { 0, 0, 0 };
        const string Image = "/Type /XObject /Subtype /Image /Width 1 /Height 1 /BitsPerComponent 8";
        using var document = ExtractionTestFile.Open(
            "/Im0 Do /Im0 Do /Im1 Do /Im2 Do /Im3 Do BI /W 1 /H 1 /CS /G /BPC 8 /D [0 1 0 1] /F /AHx ID 00> EI",
            "/XObject << /Im0 5 0 R /Im1 6 0 R /Im2 7 0 R /Im3 8 0 R >>",
            objects: builder => builder
                .Stream(5, $"{Image} /ColorSpace /DeviceRGB /Decode [0 1]", data)
                .Stream(6, $"{Image} /ColorSpace /DeviceGray /Decode 5", data)
                .Stream(7, $"{Image} /ColorSpace /DeviceRGB /Decode [0 1 0 /a 0 1]", data)
                .Stream(8, "/Type /XObject /Subtype /Image /Width 1 /Height 1 /Filter /JPXDecode /Decode [0 1 0]", data));

        // Act: list the images
        var extractor = new PdfImageExtractor(document.Pages[0]);
        new PdfContentInterpreter(extractor).Run(document.Pages[0], cancellationToken: TestContext.Current.CancellationToken);
        var images = extractor.GetResult();
        var issues = extractor.Issues;

        // Assert: every image is listed, none with a decode array
        Assert.Equal(6, images.Count);
        Assert.All(images, image => Assert.Null(image.DecodeArray));

        // Assert: one defect per damaged image dictionary, with the page and the object
        Assert.Equal(5, issues.Count);
        Assert.All(issues, issue => Assert.Equal((PdfIssueKind.ImageDefect, PdfIssueSeverity.Warning, 0), (issue.Kind, issue.Severity, issue.PageIndex)));
        Assert.Equal(new PdfObjectId(5, 0), issues[0].ObjectId);
        Assert.Contains("image /Im0 has 2 values; 6 are needed for 3 component(s)", issues[0].Message, StringComparison.Ordinal);
        Assert.Contains("image /Im1 is not an array", issues[1].Message, StringComparison.Ordinal);
        Assert.Contains("image /Im2 has a value that is not a finite number", issues[2].Message, StringComparison.Ordinal);
        Assert.Contains("image /Im3 has 3 values, which is not an even number", issues[3].Message, StringComparison.Ordinal);
        Assert.Contains("the inline image has 4 values; 2 are needed for 1 component(s)", issues[4].Message, StringComparison.Ordinal);
        Assert.Null(issues[4].ObjectId);
    }

    /// <summary>
    ///     Proves that the extractor refuses a null page.
    /// </summary>
    [Fact]
    public void PdfImageExtractor_Constructor_NullPage_ThrowsArgumentNullException()
    {
        // Act / Assert: a null page is refused by the constructor and by Extract
        Assert.Throws<ArgumentNullException>(() => new PdfImageExtractor(null!));
        Assert.Throws<ArgumentNullException>(() => PdfImageExtractor.Extract(null!, null, cancellationToken: TestContext.Current.CancellationToken));
    }

    /// <summary>
    ///     Proves that an image limit of the interpreter is reported by the extractor's issues as a limit issue that
    ///     names the option and its value, and that a clean page has no issues.
    /// </summary>
    [Fact]
    public void PdfImageExtractor_Issues_ImageLimit_ReportedAsLimitReached()
    {
        // Arrange: a page that draws one image three times, and an interpreter with an image limit of 2
        using var document = ExtractionTestFile.Open(
            "/Im0 Do /Im0 Do /Im0 Do",
            "/XObject << /Im0 5 0 R >>",
            objects: builder => builder.Stream(5, "/Type /XObject /Subtype /Image /Width 2 /Height 2 /ColorSpace /DeviceRGB /BitsPerComponent 8", Samples));
        var page = document.Pages[0];
        var limited = new PdfImageExtractor(page);
        var clean = new PdfImageExtractor(page);

        // Act: run the page into each extractor
        new PdfContentInterpreter(limited, new PdfInterpreterOptions { MaxImages = 2 }).Run(page, cancellationToken: TestContext.Current.CancellationToken);
        new PdfContentInterpreter(clean).Run(page, cancellationToken: TestContext.Current.CancellationToken);

        // Assert: two images listed, and one error issue naming the limit, the page, and the operation that hit it
        Assert.Equal(2, limited.GetResult().Count);
        var issue = Assert.Single(limited.Issues);
        Assert.Equal((PdfIssueKind.LimitReached, PdfIssueSeverity.Error, "MaxImages"), (issue.Kind, issue.Severity, issue.LimitName));
        Assert.Equal(2L, issue.LimitValue);
        Assert.Equal((0, 2), (issue.PageIndex, issue.Location!.Value.OperationIndex));

        // Assert: the page that is within the limits has no issues
        Assert.Equal(3, clean.GetResult().Count);
        Assert.Empty(clean.Issues);
    }

    /// <summary>
    ///     Proves that a content defect found while listing images is an issue of the extractor, with the page index
    ///     and its operation.
    /// </summary>
    [Fact]
    public void PdfImageExtractor_Issues_MissingResource_ReportedWithLocation()
    {
        // Arrange: a page that draws an image resource its resources do not define
        using var document = ExtractionTestFile.Open("/Missing Do");

        // Act: run the page into an extractor
        var extractor = new PdfImageExtractor(document.Pages[0]);
        new PdfContentInterpreter(extractor).Run(document.Pages[0], cancellationToken: TestContext.Current.CancellationToken);

        // Assert: no images, and one warning for the missing resource at operation 0
        Assert.Empty(extractor.GetResult());
        var issue = Assert.Single(extractor.Issues);
        Assert.Equal((PdfIssueKind.MissingResource, PdfIssueSeverity.Warning, 0), (issue.Kind, issue.Severity, issue.PageIndex));
        Assert.Equal(0, issue.Location!.Value.OperationIndex);
    }

    /// <summary>
    ///     Proves that a font the content selects but cannot be loaded is not an issue of the image pass, which
    ///     decodes no text, while the interpreter does report it.
    /// </summary>
    [Fact]
    public void PdfImageExtractor_Issues_FontError_NotReported()
    {
        // Arrange: a page whose font resource is damaged (a dictionary without a usable font type), selecting it and
        // showing text
        using var document = ExtractionTestFile.Open(
            "BT /F9 12 Tf (a) Tj ET",
            "/Font << /F9 6 0 R >>",
            objects: builder => builder.Object(6, "<< /Type /Font /Subtype /Bogus >>"));
        var recorder = new RecordingContentDevice();

        // Act: run the page into the recorder and into an image extractor
        new PdfContentInterpreter(recorder).Run(document.Pages[0], cancellationToken: TestContext.Current.CancellationToken);
        var extractor = new PdfImageExtractor(document.Pages[0]);
        new PdfContentInterpreter(extractor).Run(document.Pages[0], cancellationToken: TestContext.Current.CancellationToken);

        // Assert: the interpreter reports the font defect; the image pass does not
        Assert.Contains(recorder.Issues, issue => issue.Kind == PdfContentIssueKind.FontError);
        Assert.Empty(extractor.Issues);
    }

    /// <summary>
    ///     Proves that a token that is already cancelled stops listing before any image is found.
    /// </summary>
    [Fact]
    public void PdfImageExtractor_Extract_PreCancelledToken_Throws()
    {
        // Arrange: a page that draws an image, and a cancelled token
        using var document = ExtractionTestFile.Open(
            "/Im0 Do",
            "/XObject << /Im0 5 0 R >>",
            objects: builder => builder.Stream(5, "/Type /XObject /Subtype /Image /Width 2 /Height 2 /ColorSpace /DeviceRGB /BitsPerComponent 8", Samples));
        using var source = new CancellationTokenSource();
        source.Cancel();

        // Act / Assert: listing throws, and the overload with a live token still lists the image
        Assert.Throws<OperationCanceledException>(() => PdfImageExtractor.Extract(document.Pages[0], null, source.Token));
        Assert.Single(PdfImageExtractor.Extract(document.Pages[0], null, CancellationToken.None));
    }
}
