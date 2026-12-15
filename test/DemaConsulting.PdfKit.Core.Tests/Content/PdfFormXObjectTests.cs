using System.Text;
using DemaConsulting.PdfKit.Core.Tests.TestSupport;
using DemaConsulting.PdfKit.Objects;

namespace DemaConsulting.PdfKit.Core.Tests.Content;

/// <summary>
///     Unit tests for the <see cref="PdfFormXObject"/> class and the <see cref="PdfTransparencyGroup"/> record.
/// </summary>
/// <remarks>
///     Forms are created with the resource cache of a <see cref="RecordingContentTarget"/>, whose collector receives
///     the form stream; the content builder, the resource cache, and the standard fonts are documented dependencies.
/// </remarks>
public class PdfFormXObjectTests
{
    /// <summary>
    ///     Proves that finishing a form's content adds a form XObject stream with its bounding box, matrix,
    ///     resources, group, and content, and reports its reference.
    /// </summary>
    [Fact]
    public void PdfFormXObject_Finish_FormWithMatrixAndGroup_AddsFormStream()
    {
        // Arrange: a form with a matrix and an isolated knockout RGB group
        var target = new RecordingContentTarget();
        var group = new PdfTransparencyGroup { ColorSpace = PdfDeviceColorSpace.DeviceRgb, IsIsolated = true, IsKnockout = true };
        var form = new PdfFormXObject(target.ResourceCache, new PdfRectangle(0, 0, 50, 20), PdfMatrix.Scaling(2, 2), group);

        // Act: draw text in it and finish
        var builder = form.BeginContent();
        builder.BeginText().SetFont(PdfStandardFont.Helvetica, 10).ShowText("Hi").EndText().Finish();

        // Assert: the stream and its dictionary
        Assert.True(form.IsFinished);
        var stream = target.Objects.GetStream(form.Reference!);
        var dictionary = stream.Dictionary;
        Assert.Equal(new PdfName("XObject"), dictionary["Type"]);
        Assert.Equal(new PdfName("Form"), dictionary["Subtype"]);
        Assert.Equal([0.0, 0, 50, 20], Assert.IsType<PdfArray>(dictionary["BBox"]).Select(item => ((PdfNumber)item).ToDouble()));
        Assert.Equal([2.0, 0, 0, 2, 0, 0], Assert.IsType<PdfArray>(dictionary["Matrix"]).Select(item => ((PdfNumber)item).ToDouble()));
        var fonts = Assert.IsType<PdfDictionary>(Assert.IsType<PdfDictionary>(dictionary["Resources"])["Font"]);
        Assert.IsType<PdfReference>(fonts["F1"]);
        var groupDictionary = Assert.IsType<PdfDictionary>(dictionary["Group"]);
        Assert.Equal(new PdfName("Group"), groupDictionary["Type"]);
        Assert.Equal(new PdfName("Transparency"), groupDictionary["S"]);
        Assert.Equal(new PdfName("DeviceRGB"), groupDictionary["CS"]);
        Assert.Equal(PdfBoolean.True, groupDictionary["I"]);
        Assert.Equal(PdfBoolean.True, groupDictionary["K"]);
        Assert.Equal("BT\n/F1 10 Tf\n(Hi) Tj\nET\n", Encoding.ASCII.GetString(stream.GetDecodedData()));
    }

    /// <summary>
    ///     Proves that the identity matrix and an absent group are left out of the form dictionary, and that a group
    ///     with default attributes writes only its type and subtype.
    /// </summary>
    [Fact]
    public void PdfFormXObject_Finish_Defaults_OmitsMatrixAndGroupEntries()
    {
        // Arrange: a plain form and a form with a default group
        var target = new RecordingContentTarget();
        var plain = new PdfFormXObject(target.ResourceCache, new PdfRectangle(0, 0, 1, 1), PdfMatrix.Identity, null);
        var grouped = new PdfFormXObject(target.ResourceCache, new PdfRectangle(0, 0, 1, 1), PdfMatrix.Identity, new PdfTransparencyGroup());

        // Act: finish both with empty content
        plain.BeginContent().Finish();
        grouped.BeginContent().Finish();

        // Assert: no /Matrix, no /Group on the plain form; /Type and /S only in the default group
        var plainDictionary = target.Objects.GetStream(plain.Reference!).Dictionary;
        Assert.False(plainDictionary.ContainsKey("Matrix"));
        Assert.False(plainDictionary.ContainsKey("Group"));
        Assert.Equal(2, Assert.IsType<PdfDictionary>(target.Objects.GetStream(grouped.Reference!).Dictionary["Group"]).Count);
    }

    /// <summary>
    ///     Proves that the properties report the creation values and that an unfinished form has no reference.
    /// </summary>
    [Fact]
    public void PdfFormXObject_Properties_BeforeFinish_ReportValuesWithoutReference()
    {
        // Arrange / Act: a form that has not been drawn
        var target = new RecordingContentTarget();
        var group = new PdfTransparencyGroup { IsIsolated = true };
        var form = new PdfFormXObject(target.ResourceCache, new PdfRectangle(5, 5, 15, 25), PdfMatrix.Translation(1, 2), group);

        // Assert: the values and no reference yet
        Assert.Equal(new PdfRectangle(5, 5, 15, 25), form.BoundingBox);
        Assert.Equal(PdfMatrix.Translation(1, 2), form.Matrix);
        Assert.Same(group, form.Group);
        Assert.False(form.IsFinished);
        Assert.Null(form.Reference);
        Assert.Empty(target.Objects.Objects);
    }

    /// <summary>
    ///     Proves that the content can be begun only once and that a form cannot draw itself.
    /// </summary>
    [Fact]
    public void PdfFormXObject_BeginContent_TwiceOrDrawingItself_ThrowsInvalidOperationException()
    {
        // Arrange: a form whose content has been begun
        var target = new RecordingContentTarget();
        var form = new PdfFormXObject(target.ResourceCache, new PdfRectangle(0, 0, 1, 1), PdfMatrix.Identity, null);
        var builder = form.BeginContent();

        // Act / Assert: a second builder and drawing the unfinished form in itself are refused
        Assert.Throws<InvalidOperationException>(() => form.BeginContent());
        Assert.Throws<InvalidOperationException>(() => builder.DrawForm(form));
        builder.Finish();
        Assert.Throws<InvalidOperationException>(() => form.BeginContent());
    }

    /// <summary>
    ///     Proves that a form can draw another finished form of the same document, which it names in its own
    ///     resources.
    /// </summary>
    [Fact]
    public void PdfFormXObject_BeginContent_NestedForm_RegisteredInFormResources()
    {
        // Arrange: a finished inner form
        var target = new RecordingContentTarget();
        var inner = new PdfFormXObject(target.ResourceCache, new PdfRectangle(0, 0, 1, 1), PdfMatrix.Identity, null);
        inner.BeginContent().Rectangle(0, 0, 1, 1).Fill().Finish();
        var outer = new PdfFormXObject(target.ResourceCache, new PdfRectangle(0, 0, 2, 2), PdfMatrix.Identity, null);

        // Act: draw the inner form in the outer one
        outer.BeginContent().DrawForm(inner).Finish();

        // Assert: the outer form's resources name the inner form
        var resources = Assert.IsType<PdfDictionary>(target.Objects.GetStream(outer.Reference!).Dictionary["Resources"]);
        Assert.Equal(inner.Reference, Assert.IsType<PdfDictionary>(resources["XObject"])["Fm1"]);
    }

    /// <summary>
    ///     Proves that a transparency group refuses an undefined color space and compares by value.
    /// </summary>
    [Fact]
    public void PdfTransparencyGroup_Init_Values_CheckedAndCompared()
    {
        // Act / Assert: an undefined color space is refused; equal groups are equal
        Assert.Throws<ArgumentOutOfRangeException>(() => new PdfTransparencyGroup { ColorSpace = (PdfDeviceColorSpace)7 });
        Assert.Equal(new PdfTransparencyGroup { IsIsolated = true }, new PdfTransparencyGroup { IsIsolated = true });
        Assert.Throws<ArgumentNullException>(() => new PdfFormXObject(null!, new PdfRectangle(0, 0, 1, 1), PdfMatrix.Identity, null));
    }
}
