using System.Text;
using DemaConsulting.PdfKit.Content;
using DemaConsulting.PdfKit.Core.Tests.TestSupport;
using DemaConsulting.PdfKit.Objects;

namespace DemaConsulting.PdfKit.Core.Tests.Content;

/// <summary>
///     Unit tests for the <see cref="PdfSoftMaskDefinition"/> and <see cref="PdfSoftMaskOptions"/> classes.
/// </summary>
/// <remarks>
///     A soft mask is written when a graphics state that holds it is applied, so the tests apply states through
///     <see cref="PdfContentBuilder"/> on a <see cref="RecordingContentTarget"/> and inspect the objects that its
///     resource cache adds (the group form first, then the graphics state). The builder, the resource cache, the
///     stream content target, and the graphics state are documented dependencies used as they are.
/// </remarks>
public class PdfSoftMaskDefinitionTests
{
    /// <summary>
    ///     Proves that an alpha mask writes a /Mask dictionary of subtype /Alpha that refers to an isolated transparency
    ///     group form with the mask's bounding box, the content the callback drew, and resources of its own.
    /// </summary>
    [Fact]
    public void PdfSoftMaskDefinition_Alpha_WritesAlphaMaskDictionaryAndGroupForm()
    {
        // Arrange: an alpha mask whose group paints a red rectangle
        var mask = PdfSoftMaskDefinition.Alpha(
            new PdfRectangle(10, 20, 110, 70),
            group => group.SetFillColor(PdfColor.FromRgb(1, 0, 0)).Rectangle(10, 20, 100, 50).Fill());

        // Act: apply a state with the mask
        var target = Apply(mask);

        // Assert: the group form is object 1 and the state object 2, whose /SMask refers to the form
        Assert.Equal(2, target.Objects.Objects.Count);
        var state = Assert.IsType<PdfDictionary>(target.Objects.Objects[1]);
        var softMask = Assert.IsType<PdfDictionary>(state["SMask"]);
        Assert.Equal(new PdfName("Mask"), softMask["Type"]);
        Assert.Equal(new PdfName("Alpha"), softMask["S"]);
        Assert.Equal(new PdfReference(1, 0), softMask["G"]);
        Assert.False(softMask.ContainsKey("BC"));

        // Assert: the form is a transparency group with the box, an isolated group without a color space, and the content
        var form = target.Objects.GetStream(softMask["G"]);
        Assert.Equal(new PdfName("XObject"), form.Dictionary["Type"]);
        Assert.Equal(new PdfName("Form"), form.Dictionary["Subtype"]);
        Assert.Equal([10, 20, 110, 70], TestImageCollector.GetIntegers(form.Dictionary["BBox"]));
        var group = Assert.IsType<PdfDictionary>(form.Dictionary["Group"]);
        Assert.Equal(new PdfName("Group"), group["Type"]);
        Assert.Equal(new PdfName("Transparency"), group["S"]);
        Assert.Equal(PdfBoolean.True, group["I"]);
        Assert.False(group.ContainsKey("CS"));
        Assert.Equal("1 0 0 rg\n10 20 100 50 re\nf\n", Encoding.Latin1.GetString(form.EncodedData.ToArray()));
        Assert.Equal(PdfSoftMaskSubtype.Alpha, mask.Subtype);
        Assert.False(mask.IsNone);
    }

    /// <summary>
    ///     Proves that a luminosity mask writes the color space of its group as /CS and its backdrop color as /BC.
    /// </summary>
    [Fact]
    public void PdfSoftMaskDefinition_Luminosity_WritesGroupColorSpaceAndBackdrop()
    {
        // Arrange: a luminosity mask in DeviceRGB with an orange backdrop
        var options = new PdfSoftMaskOptions { ColorSpace = PdfDeviceColorSpace.DeviceRgb, Backdrop = PdfColor.FromRgb(1, 0.5, 0) };
        var mask = PdfSoftMaskDefinition.Luminosity(PdfRectangle.FromSize(0, 0, 50, 50), group => group.Rectangle(0, 0, 10, 10).Fill(), options);

        // Act
        var target = Apply(mask);

        // Assert: /S /Luminosity with /BC in the group color space, and the group's /CS
        var softMask = Assert.IsType<PdfDictionary>(Assert.IsType<PdfDictionary>(target.Objects.Objects[1])["SMask"]);
        Assert.Equal(new PdfName("Luminosity"), softMask["S"]);
        var backdrop = Assert.IsType<PdfArray>(softMask["BC"]);
        Assert.Equal([1.0, 0.5, 0.0], backdrop.Select(item => Assert.IsType<PdfNumber>(item, exactMatch: false).ToDouble()));
        var group = Assert.IsType<PdfDictionary>(target.Objects.GetStream(softMask["G"]).Dictionary["Group"]);
        Assert.Equal(new PdfName("DeviceRGB"), group["CS"]);
        Assert.Equal(PdfBoolean.True, group["I"]);
        Assert.Equal(PdfSoftMaskSubtype.Luminosity, mask.Subtype);
        Assert.Equal(options, mask.Options);
    }

    /// <summary>
    ///     Proves that a luminosity mask with the default options blends its group in DeviceGray over the default
    ///     backdrop, which is left out.
    /// </summary>
    [Fact]
    public void PdfSoftMaskDefinition_Luminosity_DefaultOptions_GrayGroupAndNoBackdrop()
    {
        // Arrange / Act
        var mask = PdfSoftMaskDefinition.Luminosity(PdfRectangle.FromSize(0, 0, 50, 50), group => group.Rectangle(0, 0, 10, 10).Fill());
        var target = Apply(mask);

        // Assert
        var softMask = Assert.IsType<PdfDictionary>(Assert.IsType<PdfDictionary>(target.Objects.Objects[1])["SMask"]);
        Assert.False(softMask.ContainsKey("BC"));
        var group = Assert.IsType<PdfDictionary>(target.Objects.GetStream(softMask["G"]).Dictionary["Group"]);
        Assert.Equal(new PdfName("DeviceGray"), group["CS"]);
        Assert.Equal(PdfSoftMaskOptions.Default, mask.Options);
        Assert.Equal(new PdfRectangle(0, 0, 50, 50), mask.BoundingBox);
    }

    /// <summary>
    ///     Proves that the clearing mask writes the name /None and adds no group form.
    /// </summary>
    [Fact]
    public void PdfSoftMaskDefinition_None_WritesNameNone()
    {
        // Act
        var target = Apply(PdfSoftMaskDefinition.None);

        // Assert: only the graphics state, whose /SMask is the name /None
        var state = Assert.IsType<PdfDictionary>(Assert.Single(target.Objects.Objects));
        Assert.Equal(new PdfName("None"), state["SMask"]);
        Assert.True(PdfSoftMaskDefinition.None.IsNone);
        Assert.Null(PdfSoftMaskDefinition.None.Subtype);
        Assert.Same(PdfSoftMaskDefinition.None, PdfSoftMaskDefinition.None);
    }

    /// <summary>
    ///     Proves that a backdrop in another color space than the group is refused.
    /// </summary>
    [Fact]
    public void PdfSoftMaskDefinition_Luminosity_BackdropOfOtherColorSpace_ThrowsArgumentException()
    {
        // Arrange: a DeviceGray group (the default) with an RGB backdrop
        var options = new PdfSoftMaskOptions { Backdrop = PdfColor.FromRgb(1, 1, 1) };

        // Act / Assert
        var exception = Assert.Throws<ArgumentException>(() => PdfSoftMaskDefinition.Luminosity(PdfRectangle.FromSize(0, 0, 5, 5), _ => { }, options));
        Assert.Equal("options", exception.ParamName);
    }

    /// <summary>
    ///     Proves that a null callback and an empty bounding box are refused, and that an undefined color space is
    ///     refused when the option is set.
    /// </summary>
    [Fact]
    public void PdfSoftMaskDefinition_Factories_InvalidArguments_Throw()
    {
        // Arrange
        var box = PdfRectangle.FromSize(0, 0, 5, 5);

        // Act / Assert
        Assert.Throws<ArgumentNullException>(() => PdfSoftMaskDefinition.Alpha(box, null!));
        Assert.Throws<ArgumentNullException>(() => PdfSoftMaskDefinition.Luminosity(box, null!));
        Assert.Throws<ArgumentException>(() => PdfSoftMaskDefinition.Alpha(default, _ => { }));
        Assert.Throws<ArgumentException>(() => PdfSoftMaskDefinition.Alpha(PdfRectangle.FromSize(0, 0, 0, 5), _ => { }));
        Assert.Throws<ArgumentException>(() => PdfSoftMaskDefinition.Luminosity(PdfRectangle.FromSize(0, 0, 5, 0), _ => { }));
        Assert.Throws<ArgumentOutOfRangeException>(() => new PdfSoftMaskOptions { ColorSpace = (PdfDeviceColorSpace)9 });
    }

    /// <summary>
    ///     Proves that the group of a mask always has a resource dictionary of its own, empty when the callback uses no
    ///     resource, and that fonts and images it uses are registered there and not in the page's resources.
    /// </summary>
    [Fact]
    public void PdfSoftMaskDefinition_DrawCallback_Resources_RegisteredInGroupNotInPage()
    {
        // Arrange: one mask that draws nothing and one that draws an image and text
        var image = PdfImage.FromPixels([0, 255], 2, 1, PdfPixelFormat.Gray8);
        var empty = PdfSoftMaskDefinition.Alpha(PdfRectangle.FromSize(0, 0, 5, 5), _ => { });
        var busy = PdfSoftMaskDefinition.Alpha(
            PdfRectangle.FromSize(0, 0, 50, 50),
            group => group.DrawImage(image, 0, 0, 10, 10).BeginText().SetFont(PdfStandardFont.Courier, 8).ShowText("x").EndText());

        // Act
        var emptyTarget = Apply(empty);
        var busyTarget = Apply(busy);

        // Assert: the empty group has an empty /Resources, the busy one holds the image and font, the page none
        var emptyForm = emptyTarget.Objects.GetStream(new PdfReference(1, 0));
        Assert.Empty(Assert.IsType<PdfDictionary>(emptyForm.Dictionary["Resources"]));
        var resources = Assert.IsType<PdfDictionary>(busyTarget.Objects.GetStream(new PdfReference(3, 0)).Dictionary["Resources"]);
        Assert.Single(Assert.IsType<PdfDictionary>(resources["XObject"]));
        Assert.Single(Assert.IsType<PdfDictionary>(resources["Font"]));
        Assert.False(busyTarget.Resources.ContainsKey("XObject"));
        Assert.False(busyTarget.Resources.ContainsKey("Font"));
    }

    /// <summary>
    ///     Proves that a mask used by two graphics states of one document draws its group once and both states refer to
    ///     the same group form.
    /// </summary>
    [Fact]
    public void PdfSoftMaskDefinition_DrawCallback_UsedTwiceInDocument_RunsOnce()
    {
        // Arrange: a mask that counts its calls and two states that differ in opacity but share the mask
        var calls = 0;
        var mask = PdfSoftMaskDefinition.Alpha(PdfRectangle.FromSize(0, 0, 5, 5), group =>
        {
            calls++;
            group.Rectangle(0, 0, 1, 1).Fill();
        });
        var target = new RecordingContentTarget();

        // Act: apply both states, and the first again
        new PdfContentBuilder(target)
            .SetGraphicsState(new PdfExtGState { SoftMask = mask })
            .SetGraphicsState(new PdfExtGState { SoftMask = mask, FillAlpha = 0.5 })
            .SetGraphicsState(new PdfExtGState { SoftMask = mask })
            .Finish();

        // Assert: one call, one group form and two graphics states, with the same /G
        Assert.Equal(1, calls);
        Assert.Equal(3, target.Objects.Objects.Count);
        Assert.IsType<PdfStream>(target.Objects.Objects[0]);
        var first = Assert.IsType<PdfDictionary>(Assert.IsType<PdfDictionary>(target.Objects.Objects[1])["SMask"]);
        var second = Assert.IsType<PdfDictionary>(Assert.IsType<PdfDictionary>(target.Objects.Objects[2])["SMask"]);
        Assert.Equal(first["G"], second["G"]);
        Assert.Equal(2, target.Category("ExtGState").Count);
    }

    /// <summary>
    ///     Proves that the same mask used in two documents is drawn into each.
    /// </summary>
    [Fact]
    public void PdfSoftMaskDefinition_DrawCallback_SameDefinitionInTwoDocuments_DrawnPerDocument()
    {
        // Arrange: a counting mask and two documents (two targets with separate caches)
        var calls = 0;
        var mask = PdfSoftMaskDefinition.Alpha(PdfRectangle.FromSize(0, 0, 5, 5), _ => calls++);

        // Act
        var first = Apply(mask);
        var second = Apply(mask);

        // Assert: each document has its own group form
        Assert.Equal(2, calls);
        Assert.Equal(2, first.Objects.Objects.Count);
        Assert.Equal(2, second.Objects.Objects.Count);
    }

    /// <summary>
    ///     Proves that a callback that uses the mask it draws is refused instead of recursing, and that nothing is
    ///     cached, so the refusal repeats.
    /// </summary>
    [Fact]
    public void PdfSoftMaskDefinition_DrawCallback_UsesOwnMask_ThrowsInvalidOperationException()
    {
        // Arrange: a mask whose group applies a state that holds the mask
        PdfSoftMaskDefinition? mask = null;
        mask = PdfSoftMaskDefinition.Alpha(
            PdfRectangle.FromSize(0, 0, 5, 5),
            group => group.SetGraphicsState(new PdfExtGState { SoftMask = mask }));
        var target = new RecordingContentTarget();
        var builder = new PdfContentBuilder(target);

        // Act / Assert: refused twice, with no object and no content written
        Assert.Throws<InvalidOperationException>(() => builder.SetGraphicsState(new PdfExtGState { SoftMask = mask }));
        Assert.Throws<InvalidOperationException>(() => builder.SetGraphicsState(new PdfExtGState { SoftMask = mask }));
        Assert.Empty(target.Objects.Objects);
        builder.Finish();
        Assert.Equal(string.Empty, target.Text);
    }

    /// <summary>
    ///     Proves that two masks that use each other are refused too.
    /// </summary>
    [Fact]
    public void PdfSoftMaskDefinition_DrawCallback_MasksUseEachOther_ThrowsInvalidOperationException()
    {
        // Arrange: A's group uses B and B's group uses A
        PdfSoftMaskDefinition? b = null;
        var a = PdfSoftMaskDefinition.Alpha(
            PdfRectangle.FromSize(0, 0, 5, 5),
            group => group.SetGraphicsState(new PdfExtGState { SoftMask = b }));
        b = PdfSoftMaskDefinition.Alpha(
            PdfRectangle.FromSize(0, 0, 5, 5),
            group => group.SetGraphicsState(new PdfExtGState { SoftMask = a }));

        // Act / Assert
        Assert.Throws<InvalidOperationException>(() => Apply(a));
    }

    /// <summary>
    ///     Proves that a callback that finishes its builder itself is accepted.
    /// </summary>
    [Fact]
    public void PdfSoftMaskDefinition_DrawCallback_FinishesBuilder_IsAccepted()
    {
        // Arrange: a callback that calls Finish
        var mask = PdfSoftMaskDefinition.Alpha(PdfRectangle.FromSize(0, 0, 5, 5), group => group.Rectangle(0, 0, 1, 1).Fill().Finish());

        // Act
        var target = Apply(mask);

        // Assert: the group form was added once, with the content drawn
        Assert.Equal(2, target.Objects.Objects.Count);
        Assert.Equal("0 0 1 1 re\nf\n", Encoding.Latin1.GetString(target.Objects.GetStream(new PdfReference(1, 0)).EncodedData.ToArray()));
    }

    /// <summary>
    ///     Proves that a callback that leaves its builder in a state that cannot be finished is refused, and that nothing
    ///     is written.
    /// </summary>
    [Fact]
    public void PdfSoftMaskDefinition_DrawCallback_LeavesStateOpen_ThrowsInvalidOperationException()
    {
        // Arrange: a callback that saves the state and never restores it
        var mask = PdfSoftMaskDefinition.Alpha(PdfRectangle.FromSize(0, 0, 5, 5), group => group.SaveState());
        var target = new RecordingContentTarget();

        // Act / Assert
        Assert.Throws<InvalidOperationException>(() =>
            new PdfContentBuilder(target).SetGraphicsState(new PdfExtGState { SoftMask = mask }));
        Assert.Empty(target.Objects.Objects);
        Assert.Empty(target.Writes);
    }

    /// <summary>
    ///     Proves that an exception of the callback propagates unchanged and leaves the builder usable.
    /// </summary>
    [Fact]
    public void PdfSoftMaskDefinition_DrawCallback_Throws_PropagatesAndWritesNothing()
    {
        // Arrange: a callback that throws a custom exception
        var mask = PdfSoftMaskDefinition.Alpha(PdfRectangle.FromSize(0, 0, 5, 5), _ => throw new FormatException("from the callback"));
        var target = new RecordingContentTarget();
        var builder = new PdfContentBuilder(target);

        // Act / Assert: the same exception, no operator written, and the builder still draws
        var exception = Assert.Throws<FormatException>(() => builder.SetGraphicsState(new PdfExtGState { SoftMask = mask }));
        Assert.Equal("from the callback", exception.Message);
        builder.Rectangle(0, 0, 1, 1).Fill().Finish();
        Assert.Equal("0 0 1 1 re\nf\n", target.Text);
        Assert.Empty(target.Objects.Objects);
    }

    /// <summary>
    ///     Proves that a callback that draws an image and a shading and then throws leaves no object in the document: the
    ///     exception propagates unchanged, the objects it added are discarded, and the builder still draws.
    /// </summary>
    [Fact]
    public void PdfSoftMaskDefinition_DrawCallback_DrawsThenThrows_DiscardsWhatItAdded()
    {
        // Arrange: a callback that draws an image and a shading and then fails
        var mask = PdfSoftMaskDefinition.Alpha(PdfRectangle.FromSize(0, 0, 5, 5), group =>
        {
            group.DrawImage(PdfImage.FromPixels([1], 1, 1, PdfPixelFormat.Gray8), 0, 0, 1, 1);
            group.SetFillShading(PdfShading.Axial((0, 0), (4, 0), [new PdfGradientStop(0, PdfColor.FromRgb(1, 0, 0)), new PdfGradientStop(1, PdfColor.FromRgb(0, 0, 1))]));
            throw new FormatException("from the callback");
        });
        var target = new RecordingContentTarget();
        var builder = new PdfContentBuilder(target);

        // Act / Assert: the same exception, objects were added and all discarded, and the builder still draws
        var exception = Assert.Throws<FormatException>(() => builder.SetGraphicsState(new PdfExtGState { SoftMask = mask }));
        Assert.Equal("from the callback", exception.Message);
        Assert.NotEmpty(target.Objects.Objects);
        Assert.Equal(0, target.Objects.LiveCount);
        builder.Rectangle(0, 0, 1, 1).Fill().Finish();
        Assert.Equal("0 0 1 1 re\nf\n", target.Text);
    }

    /// <summary>
    ///     Proves that the content of a mask group cannot be tagged, because the group is neither a page nor a form of
    ///     the caller.
    /// </summary>
    [Fact]
    public void PdfSoftMaskDefinition_DrawCallback_TagInsideCallback_ThrowsInvalidOperationException()
    {
        // Arrange: a document with a structure element and a mask whose group tries to tag its content
        using var document = PdfDocument.Create();
        using var root = document.StructureBuilder.BeginElement(PdfStandardStructureType.Document);
        var mask = PdfSoftMaskDefinition.Alpha(PdfRectangle.FromSize(0, 0, 5, 5), group => group.Tag(root));
        var content = document.AddPage(PdfPageSize.Letter).BeginContent();

        // Act / Assert
        Assert.Throws<InvalidOperationException>(() => content.SetGraphicsState(new PdfExtGState { SoftMask = mask }));
    }

    /// <summary>
    ///     Applies a graphics state with a soft mask through a builder on a new recording target and finishes it.
    /// </summary>
    /// <param name="mask">The soft mask.</param>
    /// <returns>The target, whose objects are the group form (when the mask has one) and the graphics state.</returns>
    private static RecordingContentTarget Apply(PdfSoftMaskDefinition mask)
    {
        var target = new RecordingContentTarget();
        new PdfContentBuilder(target).SetGraphicsState(new PdfExtGState { SoftMask = mask }).Finish();
        return target;
    }
}
