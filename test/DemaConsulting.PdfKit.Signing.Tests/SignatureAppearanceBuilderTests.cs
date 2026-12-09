using System.Text;
using DemaConsulting.PdfKit.Objects;
using DemaConsulting.PdfKit.Signing.Tests.TestSupport;

namespace DemaConsulting.PdfKit.Signing.Tests;

/// <summary>
///     Unit tests for the SignatureAppearanceBuilder unit: the appearance forms of signature widgets.
/// </summary>
/// <remarks>
///     Forms are drawn into documents created with PdfKitCore and read back as streams (a documented dependency).
/// </remarks>
public class SignatureAppearanceBuilderTests
{
    /// <summary>
    ///     The signing time of the tests.
    /// </summary>
    private static readonly DateTimeOffset Time = new(2026, 9, 10, 11, 12, 13, TimeSpan.FromHours(2));

    /// <summary>
    ///     Proves that the default appearance lists the signer, the date and time, the meaning, and the location.
    /// </summary>
    [Fact]
    public void SignatureAppearanceBuilder_DefaultLines_AllDetails_ListsNameDateMeaningLocation()
    {
        // Arrange: details with every entry, and without the optional ones
        var full = Context(200, 60, "Approved", "Boston");
        var minimal = Context(200, 60, null, null);

        // Act: list the lines
        var fullLines = SignatureAppearanceBuilder.DefaultLines(full);
        var minimalLines = SignatureAppearanceBuilder.DefaultLines(minimal);

        // Assert: the manifestation lines
        Assert.Equal(
            ["Signed by: Alice Approver", "Date: 2026-09-10 11:12:13 +02:00", "Meaning: Approved", "Location: Boston"],
            fullLines);
        Assert.Equal(2, minimalLines.Count);
    }

    /// <summary>
    ///     Proves that the font size is the largest up to 12 points at which every line fits.
    /// </summary>
    [Fact]
    public void SignatureAppearanceBuilder_FitFontSize_RectangleSize_ShrinksAndCaps()
    {
        // Arrange: the default lines
        var font = PdfStandardFont.Helvetica;
        var lines = SignatureAppearanceBuilder.DefaultLines(Context(0, 0, "Approved", null));

        // Act: fit into a large and a narrow rectangle
        var large = SignatureAppearanceBuilder.FitFontSize(font, lines, 600, 300);
        var narrow = SignatureAppearanceBuilder.FitFontSize(font, lines, 120, 300);

        // Assert: capped at 12; the narrow size fits the widest line exactly within the padding
        Assert.Equal(12, large);
        Assert.True(narrow < 12);
        Assert.True(lines.Max(line => font.MeasureWidth(line, narrow)) <= 120 - 6 + 1e-9);
    }

    /// <summary>
    ///     Proves that the default appearance is a form of the displayed size showing the lines, and that on a rotated
    ///     page the form is turned back by the rotation.
    /// </summary>
    /// <param name="rotation">The page rotation.</param>
    /// <param name="matrix">The expected form matrix, or null for none.</param>
    [Theory]
    [InlineData(0, null)]
    [InlineData(90, "0 1 -1 0 0 0")]
    [InlineData(180, "-1 0 0 -1 0 0")]
    [InlineData(270, "0 -1 1 0 0 0")]
    public void SignatureAppearanceBuilder_Build_PageRotation_UprightForm(int rotation, string? matrix)
    {
        // Arrange: a widget rectangle 200 wide and 120 high in page space
        using var document = PdfDocument.Open(SigningTestDocuments.SimpleDocument());
        var rectangle = new PdfRectangle(100, 100, 300, 220);
        var (width, height) = SignatureAppearanceBuilder.DisplayedSize(rectangle, rotation);

        // Act: build the default appearance
        var reference = SignatureAppearanceBuilder.Build(
            document, rectangle, rotation, new PdfSignatureAppearance { Rectangle = rectangle }, Context(width, height, "Approved", null));
        var form = document.Resolve<PdfStream>(reference)!;

        // Assert: the bounding box as displayed, the matrix, and the text
        var expectedBox = rotation is 90 or 270 ? new[] { 0.0, 0, 120, 200 } : [0.0, 0, 200, 120];
        Assert.Equal(expectedBox, form.Dictionary.Get<PdfArray>("BBox")!.Select(item => ((PdfNumber)item).ToDouble()));
        var actualMatrix = form.Dictionary.Get<PdfArray>("Matrix")?.Select(item => (((PdfNumber)item).ToDouble() + 0.0).ToString(System.Globalization.CultureInfo.InvariantCulture));
        Assert.Equal(matrix, actualMatrix is null ? null : string.Join(' ', actualMatrix));
        Assert.Contains("Signed by: Alice Approver", Encoding.Latin1.GetString(form.GetDecodedData(document)), StringComparison.Ordinal);
    }

    /// <summary>
    ///     Proves that a custom drawing replaces the default content and receives the details.
    /// </summary>
    [Fact]
    public void SignatureAppearanceBuilder_Build_CustomDraw_UsesCallback()
    {
        // Arrange: a callback that draws a filled box and records the context
        using var document = PdfDocument.Open(SigningTestDocuments.SimpleDocument());
        PdfSignatureAppearanceContext? received = null;
        var appearance = new PdfSignatureAppearance
        {
            Draw = (builder, context) =>
            {
                received = context;
                builder.Rectangle(0, 0, context.Width, context.Height).Fill();
            },
        };

        // Act: build
        var reference = SignatureAppearanceBuilder.Build(
            document, new PdfRectangle(0, 0, 50, 20), 0, appearance, Context(50, 20, "Reviewed", null));
        var content = Encoding.Latin1.GetString(document.Resolve<PdfStream>(reference)!.GetDecodedData(document));

        // Assert: the callback's content only, with the details
        Assert.Equal("Reviewed", received!.Reason);
        Assert.Equal(50, received.Width);
        Assert.Contains("re", content, StringComparison.Ordinal);
        Assert.DoesNotContain("Signed by", content, StringComparison.Ordinal);
    }

    /// <summary>
    ///     Proves that text the font cannot encode, and text that does not fit at the smallest size, are refused.
    /// </summary>
    [Fact]
    public void SignatureAppearanceBuilder_Build_UnencodableOrTooLong_Throws()
    {
        // Arrange: a name outside WinAnsi, and a rectangle too small for the text
        using var document = PdfDocument.Open(SigningTestDocuments.SimpleDocument());
        var appearance = new PdfSignatureAppearance();
        var cjk = new PdfSignatureAppearanceContext(200, 60, "山田太郎", Time, null, null, TestCertificates.Rsa2048);

        // Act / Assert: both are refused
        Assert.Throws<PdfSigningException>(() => SignatureAppearanceBuilder.Build(document, new PdfRectangle(0, 0, 200, 60), 0, appearance, cjk));
        Assert.Throws<PdfSigningException>(() => SignatureAppearanceBuilder.Build(document, new PdfRectangle(0, 0, 20, 8), 0, appearance, Context(20, 8, "Approved", null)));
    }

    /// <summary>
    ///     Proves that the invisible appearance is an empty form with an empty bounding box.
    /// </summary>
    [Fact]
    public void SignatureAppearanceBuilder_BuildInvisible_EmptyForm()
    {
        // Arrange: a document
        using var document = PdfDocument.Open(SigningTestDocuments.SimpleDocument());

        // Act: build the invisible appearance
        var form = document.Resolve<PdfStream>(SignatureAppearanceBuilder.BuildInvisible(document))!;

        // Assert: an empty form
        Assert.Equal(new PdfName("Form"), form.Dictionary[PdfName.Subtype]);
        Assert.All(form.Dictionary.Get<PdfArray>("BBox")!, item => Assert.Equal(0, ((PdfNumber)item).ToDouble()));
        Assert.Empty(form.GetDecodedData(document));
    }

    /// <summary>
    ///     Creates the details of a signature by Alice.
    /// </summary>
    /// <param name="width">The displayed width.</param>
    /// <param name="height">The displayed height.</param>
    /// <param name="reason">The reason, or null.</param>
    /// <param name="location">The location, or null.</param>
    /// <returns>The details.</returns>
    private static PdfSignatureAppearanceContext Context(double width, double height, string? reason, string? location) =>
        new(width, height, "Alice Approver", Time, reason, location, TestCertificates.Rsa2048);
}
