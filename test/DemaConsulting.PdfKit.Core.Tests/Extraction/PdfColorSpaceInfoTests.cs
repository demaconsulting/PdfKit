using DemaConsulting.PdfKit.Core.Tests.TestSupport;
using DemaConsulting.PdfKit.Objects;

namespace DemaConsulting.PdfKit.Core.Tests.Extraction;

/// <summary>
///     Unit tests for the typed image model of the PdfImageExtractor unit: <see cref="PdfPageImage.ColorSpaceInfo"/>
///     with <see cref="PdfColorSpaceInfo"/> and its subclasses, and the soft mask, stencil mask, color-key mask, and
///     matte members of <see cref="PdfPageImage"/>.
/// </summary>
/// <remarks>
///     Each test opens a hand-written one-page document (<see cref="ExtractionTestFile"/>) that draws image XObjects or
///     inline images with the color spaces and masks of its case, so the expected value of every member is visible in
///     the PDF syntax of the test, independent of PdfKit's writer.
/// </remarks>
public class PdfColorSpaceInfoTests
{
    /// <summary>
    ///     The entries of a 1 by 1 image XObject, without its color space.
    /// </summary>
    private const string Image = "/Type /XObject /Subtype /Image /Width 1 /Height 1 /BitsPerComponent 8";

    /// <summary>
    ///     Proves that the device spaces are typed with their number of components, that a pattern has none, and that a
    ///     color space without a definition has no information.
    /// </summary>
    [Fact]
    public void PdfPageImage_ColorSpaceInfo_DeviceSpacesAndPattern_FamilyAndComponents()
    {
        // Arrange: gray, RGB, and CMYK images, an image naming a pattern, a stencil mask, and an unknown family
        var data = new byte[] { 0, 0, 0, 0 };
        using var document = ExtractionTestFile.Open(
            "/Im0 Do /Im1 Do /Im2 Do /Im3 Do /Im4 Do /Im5 Do",
            "/XObject << /Im0 5 0 R /Im1 6 0 R /Im2 7 0 R /Im3 8 0 R /Im4 9 0 R /Im5 10 0 R >>",
            objects: builder => builder
                .Stream(5, $"{Image} /ColorSpace /DeviceGray", data)
                .Stream(6, $"{Image} /ColorSpace /DeviceRGB", data)
                .Stream(7, $"{Image} /ColorSpace /DeviceCMYK", data)
                .Stream(8, $"{Image} /ColorSpace /Pattern", data)
                .Stream(9, "/Type /XObject /Subtype /Image /Width 1 /Height 1 /ImageMask true", data)
                .Stream(10, $"{Image} /ColorSpace [/Spectral 1]", data));

        // Act: list the images
        var images = PdfImageExtractor.Extract(document.Pages[0], null, TestContext.Current.CancellationToken);

        // Assert: families and components, with the definition as found
        var families = images.Select(image => image.ColorSpaceInfo?.Family).ToArray();
        Assert.Equal(
            [PdfColorSpaceFamily.DeviceGray, PdfColorSpaceFamily.DeviceRgb, PdfColorSpaceFamily.DeviceCmyk, PdfColorSpaceFamily.Pattern, null, PdfColorSpaceFamily.Unknown],
            families);
        Assert.Equal([1, 3, 4], images.Take(3).Select(image => image.ColorSpaceInfo!.ComponentCount ?? -1).ToArray());
        Assert.Null(images[3].ColorSpaceInfo!.ComponentCount);
        Assert.Null(images[5].ColorSpaceInfo!.ComponentCount);
        Assert.Equal(new PdfName("DeviceRGB"), images[1].ColorSpaceInfo!.Definition);
        Assert.IsType<PdfArray>(images[5].ColorSpaceInfo!.Definition);
        Assert.Same(images[1].ColorSpaceInfo, images[1].ColorSpaceInfo);
        Assert.Equal("DeviceRgb (components: 3)", images[1].ColorSpaceInfo!.ToString());
        Assert.Equal("Pattern", images[3].ColorSpaceInfo!.ToString());
    }

    /// <summary>
    ///     Proves that an indexed color space gives its base space, highest index, and palette, from a string and from
    ///     a (compressed) stream, and that the base can be an ICC-based space.
    /// </summary>
    [Fact]
    public void PdfPageImage_ColorSpaceInfo_Indexed_BaseHighValueAndLookup()
    {
        // Arrange: an indexed space over RGB with a string palette, one over RGB with a Flate palette stream, and one
        // over an ICC-based space
        var palette = new byte[] { 255, 0, 0, 0, 255, 0, 0, 0, 255 };
        using var document = ExtractionTestFile.Open(
            "/Im0 Do /Im1 Do /Im2 Do",
            "/XObject << /Im0 5 0 R /Im1 6 0 R /Im2 7 0 R >>",
            objects: builder => builder
                .Stream(5, $"{Image} /ColorSpace [/Indexed /DeviceRGB 2 <FF000000FF000000FF>]", [0])
                .Stream(6, $"{Image} /ColorSpace [/Indexed /DeviceRGB 2 20 0 R]", [1])
                .Stream(7, $"{Image} /ColorSpace [/Indexed [/ICCBased 21 0 R] 0 (\u0001\u0002\u0003)]", [0])
                .Stream(20, "/Filter /FlateDecode", TestEncoders.ZlibCompress(palette))
                .Stream(21, "/N 3", [0]));

        // Act: list the images
        var images = PdfImageExtractor.Extract(document.Pages[0], null, TestContext.Current.CancellationToken);

        // Assert: the string palette
        var text = Assert.IsType<PdfIndexedColorSpace>(images[0].ColorSpaceInfo);
        Assert.Equal((PdfColorSpaceFamily.Indexed, 1), (text.Family, text.ComponentCount));
        Assert.Equal(PdfColorSpaceFamily.DeviceRgb, text.Base.Family);
        Assert.Equal(2, text.HighValue);
        Assert.Equal(palette, text.Lookup.ToArray());

        // Assert: the stream palette is decoded
        var stream = Assert.IsType<PdfIndexedColorSpace>(images[1].ColorSpaceInfo);
        Assert.Equal(palette, stream.Lookup.ToArray());

        // Assert: the base can be any color space
        var icc = Assert.IsType<PdfIndexedColorSpace>(images[2].ColorSpaceInfo);
        var profile = Assert.IsType<PdfIccBasedColorSpace>(icc.Base);
        Assert.Equal((3, 0), (profile.N, icc.HighValue));
        Assert.Equal(new byte[] { 1, 2, 3 }, icc.Lookup.ToArray());
    }

    /// <summary>
    ///     Proves that an ICC-based color space gives its number of components, alternate space, range, and the
    ///     decoded profile bytes on request, and that the profile is decoded afresh on each call.
    /// </summary>
    [Fact]
    public void PdfPageImage_ColorSpaceInfo_IccBased_ComponentsAlternateRangeAndProfile()
    {
        // Arrange: an ICC-based image with a Flate-compressed profile, an alternate space, and a range; and one whose
        // profile states only its components
        var profileBytes = new byte[] { 1, 2, 3, 4, 5, 6, 7, 8 };
        using var document = ExtractionTestFile.Open(
            "/Im0 Do /Im1 Do",
            "/XObject << /Im0 5 0 R /Im1 6 0 R >>",
            objects: builder => builder
                .Stream(5, $"{Image} /ColorSpace [/ICCBased 20 0 R]", [0, 0, 0])
                .Stream(6, $"{Image} /ColorSpace [/ICCBased 21 0 R]", [0])
                .Stream(20, "/N 3 /Alternate /DeviceRGB /Range [0 1 0 1 0 1] /Filter /FlateDecode", TestEncoders.ZlibCompress(profileBytes))
                .Stream(21, "/N 1", [9]));

        // Act: list the images
        var images = PdfImageExtractor.Extract(document.Pages[0], null, TestContext.Current.CancellationToken);

        // Assert: the full profile description
        var icc = Assert.IsType<PdfIccBasedColorSpace>(images[0].ColorSpaceInfo);
        Assert.Equal((PdfColorSpaceFamily.IccBased, 3, 3), (icc.Family, icc.ComponentCount, icc.N));
        Assert.Equal(PdfColorSpaceFamily.DeviceRgb, icc.Alternate!.Family);
        Assert.Equal([0.0, 1, 0, 1, 0, 1], icc.Range);
        Assert.Equal(profileBytes, icc.GetProfileBytes());
        Assert.NotSame(icc.GetProfileBytes(), icc.GetProfileBytes());
        Assert.Same(icc.Profile, Assert.IsType<PdfStream>(document.Resolve(((PdfArray)icc.Definition)[1])));

        // Assert: nothing is invented for a profile without an alternate or a range
        var plain = Assert.IsType<PdfIccBasedColorSpace>(images[1].ColorSpaceInfo);
        Assert.Null(plain.Alternate);
        Assert.Null(plain.Range);
        Assert.Equal(new byte[] { 9 }, plain.GetProfileBytes());
    }

    /// <summary>
    ///     Proves that separation and DeviceN color spaces give their colorants, alternate space, and the tint
    ///     transform function as stored.
    /// </summary>
    [Fact]
    public void PdfPageImage_ColorSpaceInfo_SeparationAndDeviceN_ColorantsAlternateAndTint()
    {
        // Arrange: a separation space with a function dictionary, and a DeviceN space with a function stream
        using var document = ExtractionTestFile.Open(
            "/Im0 Do /Im1 Do",
            "/XObject << /Im0 5 0 R /Im1 6 0 R >>",
            objects: builder => builder
                .Stream(5, $"{Image} /ColorSpace [/Separation /Spot#20Red#201 /DeviceCMYK << /FunctionType 2 /Domain [0 1] /C0 [0 0 0 0] /C1 [0 1 0.5 0] /N 1 >>]", [0])
                .Stream(6, $"{Image} /ColorSpace [/DeviceN [/Cyan /Black] [/CalGray << /WhitePoint [1 1 1] >>] 20 0 R << /Subtype /DeviceN >>]", [0, 0])
                .Stream(20, "/FunctionType 4 /Domain [0 1 0 1] /Range [0 1]", "{ pop }"u8.ToArray()));

        // Act: list the images
        var images = PdfImageExtractor.Extract(document.Pages[0], null, TestContext.Current.CancellationToken);

        // Assert: the separation space
        var separation = Assert.IsType<PdfSeparationColorSpace>(images[0].ColorSpaceInfo);
        Assert.Equal((PdfColorSpaceFamily.Separation, 1), (separation.Family, separation.ComponentCount));
        Assert.Equal(["Spot Red 1"], separation.Colorants.Select(name => name.Value));
        Assert.Equal(PdfColorSpaceFamily.DeviceCmyk, separation.Alternate.Family);
        Assert.Equal(2, Assert.IsType<PdfDictionary>(separation.TintTransform).Get<PdfInteger>("FunctionType")!.Value);

        // Assert: the DeviceN space, whose tint transform is a stream
        var deviceN = Assert.IsType<PdfSeparationColorSpace>(images[1].ColorSpaceInfo);
        Assert.Equal((PdfColorSpaceFamily.DeviceN, 2), (deviceN.Family, deviceN.ComponentCount));
        Assert.Equal(["Cyan", "Black"], deviceN.Colorants.Select(name => name.Value));
        Assert.Equal(PdfColorSpaceFamily.CalGray, deviceN.Alternate.Family);
        Assert.Equal("{ pop }", System.Text.Encoding.Latin1.GetString(Assert.IsType<PdfStream>(deviceN.TintTransform).GetDecodedData()));
    }

    /// <summary>
    ///     Proves that the CIE-based color spaces give their white and black points, gamma, matrix, and range, with the
    ///     defaults of the specification for absent entries, and only the members that exist for the family.
    /// </summary>
    [Fact]
    public void PdfPageImage_ColorSpaceInfo_CieBased_ParametersAndDefaults()
    {
        // Arrange: a CalGray space with everything, a CalRGB space with only a white point, and a Lab space with a range
        using var document = ExtractionTestFile.Open(
            "/Im0 Do /Im1 Do /Im2 Do",
            "/XObject << /Im0 5 0 R /Im1 6 0 R /Im2 7 0 R >>",
            objects: builder => builder
                .Stream(5, $"{Image} /ColorSpace [/CalGray << /WhitePoint [0.9505 1 1.089] /BlackPoint [0.01 0.02 0.03] /Gamma 2.2 >>]", [0])
                .Stream(6, $"{Image} /ColorSpace [/CalRGB << /WhitePoint [0.9505 1 1.089] >>]", [0, 0, 0])
                .Stream(7, $"{Image} /ColorSpace [/Lab << /WhitePoint [0.9642 1 0.8249] /Range [-128 127 -64 63] >>]", [0, 0, 0]));

        // Act: list the images
        var images = PdfImageExtractor.Extract(document.Pages[0], null, TestContext.Current.CancellationToken);

        // Assert: CalGray
        var gray = Assert.IsType<PdfCalibratedColorSpace>(images[0].ColorSpaceInfo);
        Assert.Equal((PdfColorSpaceFamily.CalGray, 1), (gray.Family, gray.ComponentCount));
        Assert.Equal([0.9505, 1, 1.089], gray.WhitePoint);
        Assert.Equal([0.01, 0.02, 0.03], gray.BlackPoint);
        Assert.Equal([2.2], gray.Gamma);
        Assert.Null(gray.Matrix);
        Assert.Null(gray.Range);

        // Assert: CalRGB with the defaults
        var rgb = Assert.IsType<PdfCalibratedColorSpace>(images[1].ColorSpaceInfo);
        Assert.Equal((PdfColorSpaceFamily.CalRgb, 3), (rgb.Family, rgb.ComponentCount));
        Assert.Equal([0.0, 0, 0], rgb.BlackPoint);
        Assert.Equal([1.0, 1, 1], rgb.Gamma);
        Assert.Equal([1.0, 0, 0, 0, 1, 0, 0, 0, 1], rgb.Matrix);
        Assert.Null(rgb.Range);

        // Assert: Lab
        var lab = Assert.IsType<PdfCalibratedColorSpace>(images[2].ColorSpaceInfo);
        Assert.Equal((PdfColorSpaceFamily.Lab, 3), (lab.Family, lab.ComponentCount));
        Assert.Equal([-128.0, 127, -64, 63], lab.Range);
        Assert.Null(lab.Gamma);
        Assert.Null(lab.Matrix);
    }

    /// <summary>
    ///     Proves that an inline image's color space is typed with its abbreviations expanded and its names resolved
    ///     through the resources of the content that draws it, also where the name is nested in an indexed space.
    /// </summary>
    [Fact]
    public void PdfPageImage_ColorSpaceInfo_InlineImages_AbbreviationsAndResourceNames()
    {
        // Arrange: an abbreviated indexed space, a named space of the page, an indexed space over a named space, and an
        // undefined name
        using var document = ExtractionTestFile.Open(
            "BI /W 1 /H 1 /CS [/I /RGB 1 <FF000000FF00>] /BPC 8 ID x EI " +
            "BI /W 1 /H 1 /CS /Sep /BPC 8 ID x EI " +
            "BI /W 1 /H 1 /CS [/I /Sep 1 <0080>] /BPC 8 ID x EI " +
            "BI /W 1 /H 1 /CS /Nope /BPC 8 ID x EI",
            "/ColorSpace << /Sep [/Separation /Spot /DeviceGray << /FunctionType 2 /Domain [0 1] /N 1 >>] >>");

        // Act: list the images
        var images = PdfImageExtractor.Extract(document.Pages[0], null, TestContext.Current.CancellationToken);

        // Assert: the abbreviations are expanded
        var indexed = Assert.IsType<PdfIndexedColorSpace>(images[0].ColorSpaceInfo);
        Assert.Equal(PdfColorSpaceFamily.DeviceRgb, indexed.Base.Family);
        Assert.Equal(6, indexed.Lookup.Length);

        // Assert: the resource name and the name nested in an indexed space are resolved
        Assert.Equal(PdfColorSpaceFamily.Separation, images[1].ColorSpaceInfo!.Family);
        var nested = Assert.IsType<PdfIndexedColorSpace>(images[2].ColorSpaceInfo);
        Assert.Equal(PdfColorSpaceFamily.Separation, nested.Base.Family);

        // Assert: an undefined name has no color space
        Assert.Null(images[3].ColorSpaceInfo);
    }

    /// <summary>
    ///     Proves that damaged color spaces are reported as unknown instead of failing: a missing required entry, a
    ///     color space that contains itself, a name that names itself, and nesting beyond the depth limit.
    /// </summary>
    [Fact]
    public void PdfPageImage_ColorSpaceInfo_DamagedAndCyclicSpaces_UnknownWithoutThrowing()
    {
        // Arrange: an indexed space without its palette, a CalRGB space without a white point, an indexed space over
        // itself, an indexed space over a resource name that is itself, a chain of 12 indexed spaces, and an
        // ICC-based space whose alternate is the space itself
        using var document = ExtractionTestFile.Open(
            "/Im0 Do /Im1 Do /Im2 Do /Im3 Do /Im4 Do /Im5 Do",
            "/ColorSpace << /Loop /Loop >> /XObject << /Im0 5 0 R /Im1 6 0 R /Im2 7 0 R /Im3 8 0 R /Im4 9 0 R /Im5 10 0 R >>",
            objects: builder => builder
                .Stream(5, $"{Image} /ColorSpace [/Indexed /DeviceRGB 1]", [0])
                .Stream(6, $"{Image} /ColorSpace [/CalRGB << /Gamma [1 1 1] >>]", [0, 0, 0])
                .Stream(7, $"{Image} /ColorSpace 20 0 R", [0])
                .Stream(8, $"{Image} /ColorSpace [/Indexed /Loop 1 <00FF>]", [0])
                .Stream(9, $"{Image} /ColorSpace 21 0 R", [0])
                .Stream(10, $"{Image} /ColorSpace 22 0 R", [0])
                .Object(20, "[/Indexed 20 0 R 1 <00FF>]")
                .Object(21, BuildChain(12))
                .Object(22, "[/ICCBased 23 0 R]")
                .Stream(23, "/N 3 /Alternate 22 0 R", [0]));

        // Act: list the images and read every color space
        var images = PdfImageExtractor.Extract(document.Pages[0], null, TestContext.Current.CancellationToken);
        var spaces = images.Select(image => image.ColorSpaceInfo!).ToArray();

        // Assert: a damaged definition is unknown, with its definition kept
        Assert.Equal(PdfColorSpaceFamily.Unknown, spaces[0].Family);
        Assert.Null(spaces[0].ComponentCount);
        Assert.IsType<PdfArray>(spaces[0].Definition);
        Assert.Equal(PdfColorSpaceFamily.Unknown, spaces[1].Family);

        // Assert: the indexed space over itself is read, its base is unknown
        var selfIndexed = Assert.IsType<PdfIndexedColorSpace>(spaces[2]);
        Assert.Equal(PdfColorSpaceFamily.Unknown, selfIndexed.Base.Family);

        // Assert: the self-naming resource is unknown
        var loop = Assert.IsType<PdfIndexedColorSpace>(spaces[3]);
        Assert.Equal(PdfColorSpaceFamily.Unknown, loop.Base.Family);

        // Assert: a deep chain is cut off at the depth limit
        var depth = 0;
        PdfColorSpaceInfo current = spaces[4];
        while (current is PdfIndexedColorSpace nested)
        {
            depth++;
            current = nested.Base;
        }

        Assert.Equal(PdfColorSpaceFamily.Unknown, current.Family);
        Assert.InRange(depth, 1, ColorSpaceReader.MaxDepth + 1);

        // Assert: an alternate that is the space itself ends in an unknown space
        var icc = Assert.IsType<PdfIccBasedColorSpace>(spaces[5]);
        Assert.Equal(PdfColorSpaceFamily.Unknown, icc.Alternate!.Family);
    }

    /// <summary>
    ///     Proves that the soft mask of an image is an image of its own with its size, bits per component, decode array,
    ///     filters, and matte, and that the raw members stay.
    /// </summary>
    [Fact]
    public void PdfPageImage_SoftMaskImage_OwnParametersAndMatte()
    {
        // Arrange: an RGB image with a soft mask that is a smaller, inverted, Flate-compressed gray image with a matte
        var mask = new byte[] { 0, 85, 170, 255 };
        using var document = ExtractionTestFile.Open(
            "/Im0 Do /Im1 Do",
            "/XObject << /Im0 5 0 R /Im1 7 0 R >>",
            objects: builder => builder
                .Stream(5, "/Type /XObject /Subtype /Image /Width 4 /Height 4 /ColorSpace /DeviceRGB /BitsPerComponent 8 /SMask 6 0 R", new byte[48])
                .Stream(6, "/Type /XObject /Subtype /Image /Width 2 /Height 2 /ColorSpace /DeviceGray /BitsPerComponent 4 /Decode [1 0] /Matte [0.5 0.25 0] /SMask 6 0 R /Filter /FlateDecode", TestEncoders.ZlibCompress(mask))
                .Stream(7, $"{Image} /ColorSpace /DeviceGray", [0]));

        // Act: list the images
        var images = PdfImageExtractor.Extract(document.Pages[0], null, TestContext.Current.CancellationToken);

        // Assert: the soft mask is an undrawn image with its own parameters
        var soft = images[0].SoftMaskImage!;
        Assert.Same(images[0].SoftMask, soft.Stream);
        Assert.Equal(new PdfObjectId(6, 0), soft.ObjectId);
        Assert.Equal(PdfPageImageSource.XObject, soft.Source);
        Assert.False(soft.IsDrawn);
        Assert.Equal((2, 2, 4), (soft.Width, soft.Height, soft.BitsPerComponent));
        Assert.Equal(PdfColorSpaceFamily.DeviceGray, soft.ColorSpaceInfo!.Family);
        Assert.Equal([1.0, 0], soft.DecodeArray);
        Assert.Equal(["FlateDecode"], soft.Filters.Select(filter => filter.Value));
        Assert.Equal([0.5, 0.25, 0], soft.Matte);
        Assert.Equal(mask, soft.Decode().Data.ToArray());

        // Assert: the mask's own masks are not read, even where it refers to itself, and the parent has no matte
        Assert.Null(soft.SoftMaskImage);
        Assert.Null(soft.StencilMaskImage);
        Assert.Null(images[0].Matte);
        Assert.NotNull(images[0].SoftMask);

        // Assert: an image without masks has none
        Assert.Null(images[1].SoftMaskImage);
        Assert.Null(images[1].StencilMaskImage);
        Assert.Null(images[1].ColorKeyMask);
    }

    /// <summary>
    ///     Proves that an explicit mask stream is a stencil mask image of its own, also without <c>/ImageMask</c>, and
    ///     that a color-key mask array gives its integer ranges.
    /// </summary>
    [Fact]
    public void PdfPageImage_StencilMaskImageAndColorKeyMask_TypedMasks()
    {
        // Arrange: an image with an explicit mask, an image whose mask stream lacks /ImageMask, an image with a damaged
        // color-key mask, and an image with a usable one
        using var document = ExtractionTestFile.Open(
            "/Im0 Do /Im1 Do /Im2 Do /Im3 Do",
            "/XObject << /Im0 5 0 R /Im1 7 0 R /Im2 9 0 R /Im3 10 0 R >>",
            objects: builder => builder
                .Stream(5, $"{Image} /ColorSpace /DeviceRGB /Mask 6 0 R", [0, 0, 0])
                .Stream(6, "/Type /XObject /Subtype /Image /Width 8 /Height 8 /ImageMask true /Decode [1 0]", new byte[8])
                .Stream(7, $"{Image} /ColorSpace /DeviceRGB /Mask 8 0 R", [0, 0, 0])
                .Stream(8, "/Type /XObject /Subtype /Image /Width 2 /Height 2 /BitsPerComponent 1", [0, 0])
                .Stream(9, $"{Image} /ColorSpace /DeviceRGB /Mask [250 255 0 5 0 [6 0 R]]", [0, 0, 0])
                .Stream(10, $"{Image} /ColorSpace /DeviceRGB /Mask [250 255 0 5 0 5]", [0, 0, 0]));

        // Act: list the images
        var images = PdfImageExtractor.Extract(document.Pages[0], null, TestContext.Current.CancellationToken);

        // Assert: the stencil mask image
        var stencil = images[0].StencilMaskImage!;
        Assert.Equal((8, 8, 1), (stencil.Width, stencil.Height, stencil.BitsPerComponent));
        Assert.True(stencil.IsImageMask);
        Assert.Equal(1, stencil.ComponentCount);
        Assert.Equal([1.0, 0], stencil.DecodeArray);
        Assert.Null(stencil.ColorSpaceInfo);
        Assert.Null(images[0].SoftMaskImage);
        Assert.Null(images[0].ColorKeyMask);
        Assert.IsType<PdfStream>(images[0].Mask);

        // Assert: a mask stream that omits /ImageMask is a stencil mask all the same
        Assert.True(images[1].StencilMaskImage!.IsImageMask);

        // Assert: a color-key mask with a damaged element is not returned
        Assert.Null(images[2].ColorKeyMask);

        // Assert: a usable color-key mask is returned
        Assert.Equal([250, 255, 0, 5, 0, 5], images[3].ColorKeyMask);
        Assert.Null(images[3].StencilMaskImage);
    }

    /// <summary>
    ///     Proves that a color-key mask that cannot be used (a value that is not an integer, or a wrong number of values)
    ///     is not returned and is reported once per image as an image defect.
    /// </summary>
    [Fact]
    public void PdfPageImage_ColorKeyMask_Unusable_NullWithImageDefect()
    {
        // Arrange: an RGB image with too few ranges, one with a real number, and one with an empty array
        using var document = ExtractionTestFile.Open(
            "/Im0 Do /Im1 Do /Im2 Do",
            "/XObject << /Im0 5 0 R /Im1 6 0 R /Im2 7 0 R >>",
            objects: builder => builder
                .Stream(5, $"{Image} /ColorSpace /DeviceRGB /Mask [0 5 0 5]", [0, 0, 0])
                .Stream(6, $"{Image} /ColorSpace /DeviceRGB /Mask [0 5 0 5 0 0.5]", [0, 0, 0])
                .Stream(7, $"{Image} /ColorSpace /DeviceRGB /Mask []", [0, 0, 0]));

        // Act: list the images and read the issues
        var extractor = new PdfImageExtractor(document.Pages[0]);
        new PdfContentInterpreter(extractor).Run(document.Pages[0], cancellationToken: TestContext.Current.CancellationToken);
        var images = extractor.GetResult();

        // Assert: none returns a mask, and each is reported with its image
        Assert.All(images, image => Assert.Null(image.ColorKeyMask));
        Assert.Equal(3, extractor.Issues.Count);
        Assert.All(extractor.Issues, issue => Assert.Equal(PdfIssueKind.ImageDefect, issue.Kind));
        Assert.Contains("image /Im0", extractor.Issues[0].Message, StringComparison.Ordinal);
        Assert.Equal(new PdfObjectId(5, 0), extractor.Issues[0].ObjectId);
    }

    /// <summary>
    ///     Proves that a matte that is not an array of one finite number for each color component of the image the mask
    ///     belongs to is not returned and is reported as an image defect, and that an image that is not a soft mask has
    ///     no matte.
    /// </summary>
    [Fact]
    public void PdfPageImage_Matte_WrongCardinalityOrType_NullWithImageDefect()
    {
        // Arrange: an RGB image with a soft mask whose matte has two numbers, one whose matte is a name, and one whose
        // matte is right; the images themselves carry a matte too
        using var document = ExtractionTestFile.Open(
            "/Im0 Do /Im1 Do /Im2 Do",
            "/XObject << /Im0 5 0 R /Im1 7 0 R /Im2 9 0 R >>",
            objects: builder => builder
                .Stream(5, $"{Image} /ColorSpace /DeviceRGB /Matte [0 0 0] /SMask 6 0 R", [0, 0, 0])
                .Stream(6, $"{Image} /ColorSpace /DeviceGray /Matte [0 0]", [0])
                .Stream(7, $"{Image} /ColorSpace /DeviceRGB /SMask 8 0 R", [0, 0, 0])
                .Stream(8, $"{Image} /ColorSpace /DeviceGray /Matte /Black", [0])
                .Stream(9, $"{Image} /ColorSpace /DeviceRGB /SMask 10 0 R", [0, 0, 0])
                .Stream(10, $"{Image} /ColorSpace /DeviceGray /Matte [0 0.5 1]", [0]));

        // Act: list the images and read the issues
        var extractor = new PdfImageExtractor(document.Pages[0]);
        new PdfContentInterpreter(extractor).Run(document.Pages[0], cancellationToken: TestContext.Current.CancellationToken);
        var images = extractor.GetResult();

        // Assert: only the right matte is returned, the wrong ones are reported, and no image has a matte of its own
        Assert.Null(images[0].SoftMaskImage!.Matte);
        Assert.Null(images[1].SoftMaskImage!.Matte);
        Assert.Equal([0.0, 0.5, 1], images[2].SoftMaskImage!.Matte);
        Assert.All(images, image => Assert.Null(image.Matte));
        Assert.Equal(2, extractor.Issues.Count);
        Assert.All(extractor.Issues, issue => Assert.Equal(PdfIssueKind.ImageDefect, issue.Kind));
        Assert.Contains("/Matte", extractor.Issues[0].Message, StringComparison.Ordinal);
    }

    /// <summary>
    ///     Proves that concurrent first reads of the typed color space share one instance.
    /// </summary>
    [Fact]
    public void PdfPageImage_ColorSpaceInfo_ConcurrentFirstReads_ShareOneInstance()
    {
        // Arrange: an indexed image, whose typed color space is read on first use
        using var document = ExtractionTestFile.Open(
            "/Im0 Do",
            "/XObject << /Im0 5 0 R >>",
            objects: builder => builder
                .Stream(5, $"{Image} /ColorSpace [/Indexed /DeviceRGB 1 <000000FFFFFF>]", [1]));
        var image = PdfImageExtractor.Extract(document.Pages[0], null, TestContext.Current.CancellationToken)[0];

        // Act: read it from many threads at once
        var results = new PdfColorSpaceInfo?[16];
        Parallel.For(0, results.Length, index => results[index] = image.ColorSpaceInfo);

        // Assert: every read returns the same instance
        Assert.NotNull(results[0]);
        Assert.All(results, result => Assert.Same(results[0], result));
    }

    /// <summary>
    ///     Proves that the typed tint transform function of a separation or DeviceN space is loaded on first use,
    ///     evaluates to the alternate space, is shared by concurrent first reads, and is null when the transform is not
    ///     a supported function.
    /// </summary>
    [Fact]
    public void PdfPageImage_TintTransformFunction_SeparationDeviceNAndUnloadable_TypedAndShared()
    {
        // Arrange: a separation space with a type 2 function, a DeviceN space with a PostScript calculator function,
        // and a separation space whose function type is unknown
        using var document = ExtractionTestFile.Open(
            "/Im0 Do /Im1 Do /Im2 Do",
            "/XObject << /Im0 5 0 R /Im1 6 0 R /Im2 7 0 R >>",
            objects: builder => builder
                .Stream(5, $"{Image} /ColorSpace [/Separation /Spot /DeviceCMYK << /FunctionType 2 /Domain [0 1] /C0 [0 0 0 0] /C1 [0 1 0.5 0] /N 1 >>]", [0])
                .Stream(6, $"{Image} /ColorSpace [/DeviceN [/Cyan /Black] /DeviceRGB 20 0 R]", [0, 0])
                .Stream(7, $"{Image} /ColorSpace [/Separation /Odd /DeviceGray << /FunctionType 9 /Domain [0 1] >>]", [0])
                .Stream(20, "/FunctionType 4 /Domain [0 1 0 1] /Range [0 1 0 1 0 1]", "{ 1 exch sub exch 1 exch sub exch 0.5 }"u8.ToArray()));
        var images = PdfImageExtractor.Extract(document.Pages[0], null, TestContext.Current.CancellationToken);
        var separation = Assert.IsType<PdfSeparationColorSpace>(images[0].ColorSpaceInfo);
        var deviceN = Assert.IsType<PdfSeparationColorSpace>(images[1].ColorSpaceInfo);
        var unknown = Assert.IsType<PdfSeparationColorSpace>(images[2].ColorSpaceInfo);

        // Act: read the typed functions, concurrently for one of them, and evaluate them
        var shared = new PdfFunction?[16];
        Parallel.For(0, shared.Length, index => shared[index] = separation.TintTransformFunction);
        var cmyk = new double[4];
        var rgb = new double[3];
        var firstEvaluated = separation.TintTransformFunction!.Evaluate([0.75], cmyk);
        var secondEvaluated = deviceN.TintTransformFunction!.Evaluate([0.25, 0.75], rgb);

        // Assert: the types, the shared instance, the evaluated alternate components, and the unloadable transform
        Assert.Equal((2, 1, 4), (separation.TintTransformFunction.FunctionType, separation.TintTransformFunction.InputCount, separation.TintTransformFunction.OutputCount));
        Assert.All(shared, function => Assert.Same(shared[0], function));
        Assert.True(firstEvaluated);
        Assert.Equal([0.0, 0.75, 0.375, 0.0], cmyk);
        Assert.True(secondEvaluated);
        Assert.Equal([0.75, 0.25, 0.5], rgb);
        Assert.Equal((2, 3), (deviceN.TintTransformFunction.InputCount, deviceN.TintTransformFunction.OutputCount));
        Assert.Null(unknown.TintTransformFunction);
        Assert.Same(separation.TintTransformFunction, separation.TintTransformFunction);
    }

    /// <summary>
    ///     Proves that <see cref="PdfColorSpaceInfo.TryToAlternate"/> maps a separation or DeviceN sample through the
    ///     tint transform, and fails for a transform that does not fit the color space, an unloadable one, or a span that
    ///     is too short.
    /// </summary>
    [Fact]
    public void PdfColorSpaceInfo_TryToAlternate_SeparationAndDeviceN_TintTransform()
    {
        // Arrange: a separation space, a DeviceN space of two colorants, a separation space whose function has two
        // inputs, one whose function gives three outputs to a four-component alternate space, and an unloadable one
        using var document = ExtractionTestFile.Open(
            "/Im0 Do /Im1 Do /Im2 Do /Im3 Do /Im4 Do",
            "/XObject << /Im0 5 0 R /Im1 6 0 R /Im2 7 0 R /Im3 8 0 R /Im4 9 0 R >>",
            objects: builder => builder
                .Stream(5, $"{Image} /ColorSpace [/Separation /Spot /DeviceCMYK << /FunctionType 2 /Domain [0 1] /C0 [0 0 0 0] /C1 [0 1 0.5 0] /N 1 >>]", [0])
                .Stream(6, $"{Image} /ColorSpace [/DeviceN [/Cyan /Black] /DeviceRGB 20 0 R]", [0, 0])
                .Stream(7, $"{Image} /ColorSpace [/Separation /Spot /DeviceRGB 20 0 R]", [0])
                .Stream(8, $"{Image} /ColorSpace [/Separation /Spot /DeviceCMYK << /FunctionType 2 /Domain [0 1] /C0 [0 0 0] /C1 [1 1 1] /N 1 >>]", [0])
                .Stream(9, $"{Image} /ColorSpace [/Separation /Odd /DeviceGray << /FunctionType 9 /Domain [0 1] >>]", [0])
                .Stream(20, "/FunctionType 4 /Domain [0 1 0 1] /Range [0 1 0 1 0 1]", "{ 1 exch sub exch 1 exch sub exch 0.5 }"u8.ToArray()));
        var images = PdfImageExtractor.Extract(document.Pages[0], null, TestContext.Current.CancellationToken);
        var spaces = images.Select(image => image.ColorSpaceInfo!).ToArray();
        var cmyk = new double[4];
        var rgb = new double[3];

        // Act / Assert: the separation sample and the DeviceN sample are converted
        Assert.Equal(4, spaces[0].AlternateComponentCount);
        Assert.True(spaces[0].TryToAlternate([0.75], cmyk));
        Assert.Equal([0.0, 0.75, 0.375, 0.0], cmyk);
        Assert.Equal(3, spaces[1].AlternateComponentCount);
        Assert.True(spaces[1].TryToAlternate([0.25, 0.75], rgb));
        Assert.Equal([0.75, 0.25, 0.5], rgb);

        // Assert: a tint beyond the domain is clipped, and a NaN counts as 0
        Assert.True(spaces[0].TryToAlternate([5.0], cmyk));
        Assert.Equal([0.0, 1.0, 0.5, 0.0], cmyk);
        Assert.True(spaces[0].TryToAlternate([double.NaN], cmyk));
        Assert.Equal([0.0, 0.0, 0.0, 0.0], cmyk);

        // Assert: spans that are too short, a function with the wrong number of inputs or outputs, and an unloadable
        // function are failures that do not throw
        Assert.False(spaces[0].TryToAlternate([], cmyk));
        Assert.False(spaces[0].TryToAlternate([0.5], new double[3]));
        Assert.False(spaces[1].TryToAlternate([0.5], rgb));
        Assert.False(spaces[2].TryToAlternate([0.5], rgb));
        Assert.False(spaces[3].TryToAlternate([0.5], cmyk));
        Assert.False(spaces[4].TryToAlternate([0.5], new double[1]));
    }

    /// <summary>
    ///     Proves that <see cref="PdfColorSpaceInfo.TryToAlternate"/> looks up the palette entry of an indexed space in
    ///     the base space (rounding and clipping the index, scaling the bytes to the range of the component), copies
    ///     the components of an ICC-based space, and fails for the color spaces that have no alternate.
    /// </summary>
    [Fact]
    public void PdfColorSpaceInfo_TryToAlternate_IndexedIccBasedAndOthers_LookupCopyOrFalse()
    {
        // Arrange: an indexed space over RGB, one over Lab, one with a palette that is too short, an ICC-based space,
        // a device space, and a pattern
        using var document = ExtractionTestFile.Open(
            "/Im0 Do /Im1 Do /Im2 Do /Im3 Do /Im4 Do /Im5 Do",
            "/XObject << /Im0 5 0 R /Im1 6 0 R /Im2 7 0 R /Im3 8 0 R /Im4 9 0 R /Im5 10 0 R >>",
            objects: builder => builder
                .Stream(5, $"{Image} /ColorSpace [/Indexed /DeviceRGB 2 <FF0000 00FF00 000080>]", [0])
                .Stream(6, $"{Image} /ColorSpace [/Indexed [/Lab << /WhitePoint [1 1 1] /Range [-50 50 -100 100] >>] 1 <FF00FF 000000>]", [0])
                .Stream(7, $"{Image} /ColorSpace [/Indexed /DeviceRGB 3 <FF0000 00FF00>]", [0])
                .Stream(8, $"{Image} /ColorSpace [/ICCBased 20 0 R]", [0, 0, 0])
                .Stream(9, $"{Image} /ColorSpace /DeviceRGB", [0, 0, 0])
                .Stream(10, $"{Image} /ColorSpace /Pattern", [0])
                .Stream(20, "/N 3", [0]));
        var images = PdfImageExtractor.Extract(document.Pages[0], null, TestContext.Current.CancellationToken);
        var spaces = images.Select(image => image.ColorSpaceInfo!).ToArray();
        var rgb = new double[3];

        // Act / Assert: the entry of the index, rounded, scaled to 0 to 1, and clipped to the palette
        Assert.Equal(3, spaces[0].AlternateComponentCount);
        Assert.True(spaces[0].TryToAlternate([1.0], rgb));
        Assert.Equal([0.0, 1.0, 0.0], rgb);
        Assert.True(spaces[0].TryToAlternate([2.0], rgb));
        Assert.Equal(128 / 255.0, rgb[2], 6);
        Assert.True(spaces[0].TryToAlternate([0.4], rgb));
        Assert.Equal([1.0, 0.0, 0.0], rgb);
        Assert.True(spaces[0].TryToAlternate([1.4], rgb));
        Assert.Equal([0.0, 1.0, 0.0], rgb);
        Assert.True(spaces[0].TryToAlternate([1.6], rgb));
        Assert.Equal(128 / 255.0, rgb[2], 6);
        Assert.True(spaces[0].TryToAlternate([9.0], rgb));
        Assert.Equal(128 / 255.0, rgb[2], 6);
        Assert.True(spaces[0].TryToAlternate([-3.0], rgb));
        Assert.Equal([1.0, 0.0, 0.0], rgb);

        // Assert: Lab scales L to 0 to 100 and a and b to their range
        Assert.True(spaces[1].TryToAlternate([0.0], rgb));
        Assert.Equal([100.0, -50.0, 100.0], rgb);

        // Assert: failures that do not throw: NaN, a palette that is too short, spans that are too short
        Assert.False(spaces[0].TryToAlternate([double.NaN], rgb));
        Assert.False(spaces[0].TryToAlternate([], rgb));
        Assert.False(spaces[0].TryToAlternate([0.0], new double[2]));
        Assert.True(spaces[2].TryToAlternate([1.0], rgb));
        Assert.False(spaces[2].TryToAlternate([2.0], rgb));

        // Assert: an ICC-based space copies its components, and the others have no alternate
        Assert.Equal(3, spaces[3].AlternateComponentCount);
        Assert.True(spaces[3].TryToAlternate([0.1, 0.2, 0.3], rgb));
        Assert.Equal([0.1, 0.2, 0.3], rgb);
        Assert.False(spaces[3].TryToAlternate([0.1, 0.2], rgb));
        Assert.False(spaces[3].TryToAlternate([0.1, 0.2, 0.3], new double[2]));
        Assert.Null(spaces[4].AlternateComponentCount);
        Assert.False(spaces[4].TryToAlternate([0.1, 0.2, 0.3], rgb));
        Assert.Null(spaces[5].AlternateComponentCount);
        Assert.False(spaces[5].TryToAlternate([0.1], rgb));
    }

    /// <summary>
    ///     Proves that the soft mask in data setting is read as 0, 1, or 2 and is 0 when it is absent, not a number, or
    ///     another number.
    /// </summary>
    [Fact]
    public void PdfPageImage_SMaskInData_ValuesAndDamage_TypedWithDefaultZero()
    {
        // Arrange: images with the entry 1, 2, a real 1.0 through a reference, absent, 5, and a string
        using var document = ExtractionTestFile.Open(
            "/Im0 Do /Im1 Do /Im2 Do /Im3 Do /Im4 Do /Im5 Do",
            "/XObject << /Im0 5 0 R /Im1 6 0 R /Im2 7 0 R /Im3 8 0 R /Im4 9 0 R /Im5 10 0 R >>",
            objects: builder => builder
                .Stream(5, $"{Image} /ColorSpace /DeviceGray /SMaskInData 1", [0])
                .Stream(6, $"{Image} /ColorSpace /DeviceGray /SMaskInData 2", [0])
                .Stream(7, $"{Image} /ColorSpace /DeviceGray /SMaskInData 11 0 R", [0])
                .Stream(8, $"{Image} /ColorSpace /DeviceGray", [0])
                .Stream(9, $"{Image} /ColorSpace /DeviceGray /SMaskInData 5", [0])
                .Stream(10, $"{Image} /ColorSpace /DeviceGray /SMaskInData (1)", [0])
                .Object(11, "1.0"));

        // Act: list the images
        var images = PdfImageExtractor.Extract(document.Pages[0], null, TestContext.Current.CancellationToken);

        // Assert: the typed value follows the entry
        Assert.Equal([1, 2, 1, 0, 0, 0], images.Select(image => image.SMaskInData));
    }

    /// <summary>
    ///     Proves that the JBIG2 globals are found in the parameters of the JBIG2 filter whether the filter and the
    ///     parameters are single entries or arrays, are null otherwise, and decode through the stream's own filters
    ///     with a limit.
    /// </summary>
    [Fact]
    public void PdfPageImage_JBIG2Globals_FilterShapes_ResolvedStreamAndDecodedBytes()
    {
        // Arrange: globals of 3 bytes stored with Flate; a single filter; a filter array with the parameters in an
        // array (null for the first filter) and one reached through a reference; and images with no globals
        byte[] globals = [1, 2, 3];
        using var document = ExtractionTestFile.Open(
            "/Im0 Do /Im1 Do /Im2 Do /Im3 Do /Im4 Do /Im5 Do",
            "/XObject << /Im0 5 0 R /Im1 7 0 R /Im2 8 0 R /Im3 9 0 R /Im4 10 0 R /Im5 11 0 R >>",
            objects: builder => builder
                .Stream(5, $"{Image} /ColorSpace /DeviceGray /Filter /JBIG2Decode /DecodeParms << /JBIG2Globals 6 0 R >>", [0])
                .Stream(6, "/Filter /FlateDecode", TestEncoders.ZlibCompress(globals))
                .Stream(7, $"{Image} /ColorSpace /DeviceGray /Filter [/FlateDecode /JBIG2Decode] /DecodeParms [null << /JBIG2Globals 6 0 R >>]", [0])
                .Stream(8, $"{Image} /ColorSpace /DeviceGray /Filter [/JBIG2Decode] /DecodeParms [12 0 R]", [0])
                .Stream(9, $"{Image} /ColorSpace /DeviceGray /Filter /JBIG2Decode", [0])
                .Stream(10, $"{Image} /ColorSpace /DeviceGray /Filter /FlateDecode /DecodeParms << /JBIG2Globals 6 0 R >>", [0])
                .Stream(11, $"{Image} /ColorSpace /DeviceGray /Filter /JBIG2Decode /DecodeParms << /JBIG2Globals 13 0 R >>", [0])
                .Object(12, "<< /JBIG2Globals 6 0 R >>")
                .Object(13, "(not a stream)"));

        // Act: list the images
        var images = PdfImageExtractor.Extract(document.Pages[0], null, TestContext.Current.CancellationToken);

        // Assert: the first three find the same globals stream; the others have none
        Assert.NotNull(images[0].JBIG2Globals);
        Assert.Same(images[0].JBIG2Globals, images[1].JBIG2Globals);
        Assert.Same(images[0].JBIG2Globals, images[2].JBIG2Globals);
        Assert.All(images.Skip(3), image => Assert.Null(image.JBIG2Globals));
        Assert.All(images.Skip(3), image => Assert.Null(image.GetJbig2GlobalsBytes()));
        Assert.Equal(globals, images[0].GetJbig2GlobalsBytes());
        Assert.Equal(globals, images[1].GetJbig2GlobalsBytes(1024));
        Assert.Throws<PdfFormatException>(() => images[2].GetJbig2GlobalsBytes(2));
        Assert.Throws<ArgumentOutOfRangeException>(() => images[0].GetJbig2GlobalsBytes(-1));
    }

    /// <summary>
    ///     Proves that the typed JBIG2 and soft mask in data members are read by concurrent first reads without
    ///     interference.
    /// </summary>
    [Fact]
    public void PdfPageImage_JBIG2GlobalsAndSMaskInData_ConcurrentReads_SameResults()
    {
        // Arrange: a JBIG2 image with globals and a soft mask in data setting
        using var document = ExtractionTestFile.Open(
            "/Im0 Do",
            "/XObject << /Im0 5 0 R >>",
            objects: builder => builder
                .Stream(5, $"{Image} /ColorSpace /DeviceGray /SMaskInData 2 /Filter /JBIG2Decode /DecodeParms << /JBIG2Globals 6 0 R >>", [0])
                .Stream(6, string.Empty, [9, 8]));
        var image = PdfImageExtractor.Extract(document.Pages[0], null, TestContext.Current.CancellationToken)[0];

        // Act: read from many threads at once
        var results = new (int Mode, byte[]? Bytes)[16];
        Parallel.For(0, results.Length, index => results[index] = (image.SMaskInData, image.GetJbig2GlobalsBytes()));

        // Assert: every read gives the same values
        Assert.All(results, result => Assert.Equal(2, result.Mode));
        Assert.All(results, result => Assert.Equal(new byte[] { 9, 8 }, result.Bytes));
    }

    /// <summary>
    ///     Proves that the mask image of an image that is drawn twice is shared by both draws.
    /// </summary>
    [Fact]
    public void PdfPageImage_TypedMembers_ImageDrawnTwice_SharedMasks()
    {
        // Arrange: an image with a soft mask, drawn twice
        using var document = ExtractionTestFile.Open(
            "/Im0 Do /Im0 Do",
            "/XObject << /Im0 5 0 R >>",
            objects: builder => builder
                .Stream(5, $"{Image} /ColorSpace /DeviceGray /SMask 6 0 R", [0])
                .Stream(6, $"{Image} /ColorSpace /DeviceGray", [0]));

        // Act: list the images
        var images = PdfImageExtractor.Extract(document.Pages[0], null, TestContext.Current.CancellationToken);

        // Assert: both draws share the mask image
        Assert.Equal(2, images.Count);
        Assert.Same(images[0].SoftMaskImage, images[1].SoftMaskImage);
    }

    /// <summary>
    ///     Builds a chain of indexed color spaces, each the base of the one before.
    /// </summary>
    /// <param name="depth">The number of indexed spaces.</param>
    /// <returns>The color space array in PDF syntax, ending in <c>/DeviceGray</c>.</returns>
    private static string BuildChain(int depth) =>
        string.Concat(Enumerable.Repeat("[/Indexed ", depth)) + "/DeviceGray" + string.Concat(Enumerable.Repeat(" 1 <00FF>]", depth));
}
