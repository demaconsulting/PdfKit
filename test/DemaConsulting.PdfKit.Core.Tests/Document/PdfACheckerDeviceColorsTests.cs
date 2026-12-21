using System.Text;
using DemaConsulting.PdfKit.Core.Tests.TestSupport;
using DemaConsulting.PdfKit.Objects;

namespace DemaConsulting.PdfKit.Core.Tests.Document;

/// <summary>
///     Unit tests for the PdfAChecker unit that concern the rule about device colors (ISO 19005-1, 6.2.3.3; ISO 19005-2
///     to 19005-4, 6.2.4.3): which uses of <c>DeviceRGB</c> and <c>DeviceCMYK</c> the checker reports for an output intent
///     of another color space, which it does not, how default color spaces and the page rules of PDF/A-4 change that, and
///     that damaged or looping content never makes it throw.
/// </summary>
/// <remarks>
///     <para>
///         The documents are PDF/A-3b documents (or PDF/A-1b, PDF/A-4 where a test says so) that PdfKit wrote, saved, and read
///         back, with one construct drawn with the public API or, where the public API cannot write it (a default color
///         space, an inline image, a color space array), with objects. Each scenario mirrors a probe that was validated with
///         veraPDF 1.30.4 (<c>--flavour 3b</c>, <c>4</c>, and <c>1b</c>): the scenarios of the first test are the ones
///         veraPDF fails with rule 6.2.4.3 test 3, and the scenarios of the second are the ones it passes. All scenarios
///         agree with veraPDF 1.30.4, the soft-mask group scenarios included (veraPDF passes them, and so does the checker).
///     </para>
/// </remarks>
public class PdfACheckerDeviceColorsTests
{
    /// <summary>
    ///     The rectangle that the raw content scenarios paint.
    /// </summary>
    internal const string Rectangle = "72 600 100 50 re f";

    /// <summary>
    ///     A flat DeviceCMYK fill followed by the rectangle.
    /// </summary>
    internal const string CmykFill = "0 0 0 1 k " + Rectangle;

    /// <summary>
    ///     A flat DeviceRGB fill followed by the rectangle.
    /// </summary>
    internal const string RgbFill = "1 0 0 rg " + Rectangle;

    /// <summary>
    ///     A flat DeviceGray fill followed by the rectangle.
    /// </summary>
    internal const string GrayFill = "0.5 g " + Rectangle;

    /// <summary>
    ///     The ICC profile signature of an RGB profile.
    /// </summary>
    internal const string RgbProfile = "RGB ";

    /// <summary>
    ///     The ICC profile signature of a CMYK profile.
    /// </summary>
    internal const string CmykProfile = "CMYK";

    /// <summary>
    ///     A CMYK color.
    /// </summary>
    internal static readonly PdfColor Cmyk = PdfColor.FromCmyk(0.1, 0.8, 0.2, 0.1);

    /// <summary>
    ///     Another CMYK color.
    /// </summary>
    internal static readonly PdfColor OtherCmyk = PdfColor.FromCmyk(0.9, 0.1, 0.1, 0);

    /// <summary>
    ///     The names of the scenarios about default color spaces (see <see cref="ApplyDefault"/>), which the parity tests
    ///     run as well.
    /// </summary>
    internal static readonly string[] DefaultScenarios =
    [
        "page-default", "page-default-calibrated", "page-default-shading", "page-default-image", "page-default-group-color-space",
        "form-own-default", "cell-own-default", "annotation-own-default", "form-only-default-used-on-page",
        "page-default-form-with-own-resources", "page-default-form-without-resources", "page-default-cell", "default-is-device-space",
        "default-is-device-n", "default-is-separation", "default-rgb-under-cmyk-intent", "default-rgb-does-not-serve-cmyk",
    ];

    /// <summary>
    ///     The names of the scenarios about the page rules of PDF/A-4 (see <see cref="ApplyPart4Scenario"/>), which the parity
    ///     tests run as well.
    /// </summary>
    internal static readonly string[] Part4Scenarios =
    [
        "page-intent-cmyk-draws-cmyk", "page-intent-cmyk-draws-rgb", "page-intent-rgb-over-cmyk-document-draws-cmyk",
        "page-intent-rgb-over-cmyk-document-draws-rgb", "blending-icc-cmyk-draws-cmyk", "blending-icc-rgb-over-cmyk-intent-draws-rgb",
        "blending-cal-rgb-over-cmyk-intent-draws-rgb", "blending-device-cmyk-draws-cmyk", "blending-device-rgb-over-cmyk-intent-draws-rgb",
        "form-blending-icc-cmyk-draws-cmyk", "page-blending-icc-cmyk-form-draws-cmyk",
    ];

    /// <summary>
    ///     The scenarios that use DeviceCMYK under the sRGB output intent, by name.
    /// </summary>
    internal static readonly Dictionary<string, Action<PdfDocument>> Reported = new()
    {
        ["flat-fill"] = document => document.Pages[0].BeginContent().SetFillColor(Cmyk).Rectangle(72, 600, 100, 50).Fill().Finish(),
        ["flat-stroke"] = document => document.Pages[0].BeginContent().SetStrokeColor(Cmyk).Rectangle(72, 600, 100, 50).Stroke().Finish(),
        ["color-space-name"] = document => SetContent(document, "/DeviceCMYK cs 0 0 0 1 sc " + Rectangle),
        ["sh-operator"] = document => document.Pages[0].BeginContent().SaveState().Rectangle(72, 600, 200, 50).Clip().EndPath().PaintShading(CmykAxial(0, 8)).RestoreState().Finish(),
        ["shading-pattern"] = document => document.Pages[0].BeginContent().SetFillShading(CmykAxial(72, 272)).Rectangle(72, 600, 200, 50).Fill().Finish(),
        ["shading-pattern-not-painted"] = document => SetContent(document, "/Pattern cs /P0 scn", resources: res => Sub(document, res, "Pattern")["P0"] = ShadingPattern(document, "DeviceCMYK", 4)),
        ["tile-cell-flat"] = document => FillWithTile(document, PdfTilingPattern.Colored(PdfRectangle.FromSize(0, 0, 8, 8), cell => cell.SetFillColor(Cmyk).Rectangle(0, 0, 4, 4).Fill())),
        ["tile-cell-shading"] = document => FillWithTile(document, PdfTilingPattern.Colored(PdfRectangle.FromSize(0, 0, 8, 8), cell => cell.SaveState().Rectangle(0, 0, 8, 8).Clip().EndPath().PaintShading(CmykAxial(0, 8)).RestoreState())),
        ["tile-cell-nested"] = document => FillWithTile(document, NestedTile(1)),
        ["tile-cell-two-deep"] = document => FillWithTile(document, NestedTile(2)),
        ["tile-cell-not-painted"] = document => SetContent(document, "/Pattern cs /P0 scn", resources: res => Sub(document, res, "Pattern")["P0"] = Tile(document, "0 0 0 1 k 0 0 4 4 re f")),
        ["form-content"] = document =>
        {
            var form = document.CreateFormXObject(PdfRectangle.FromSize(0, 0, 100, 50));
            form.BeginContent().SetFillColor(Cmyk).Rectangle(0, 0, 100, 50).Fill().Finish();
            document.Pages[0].BeginContent().DrawForm(form, 72, 600).Finish();
        },
        ["form-group-color-space"] = document =>
        {
            var form = document.CreateFormXObject(PdfRectangle.FromSize(0, 0, 100, 50), null, new PdfTransparencyGroup { ColorSpace = PdfDeviceColorSpace.DeviceCmyk, IsIsolated = true });
            form.BeginContent().SetFillColor(PdfColor.FromRgb(0.1, 0.3, 0.7)).Rectangle(0, 0, 100, 50).Fill().Finish();
            document.Pages[0].BeginContent().DrawForm(form, 72, 600).Finish();
        },
        ["page-group-color-space"] = document =>
        {
            SetContent(document, RgbFill);
            document.Pages[0].Dictionary["Group"] = new PdfDictionary { ["S"] = new PdfName("Transparency"), ["CS"] = new PdfName("DeviceCMYK") };
        },
        ["image-xobject"] = document => SetContent(document, "q 50 0 0 50 72 600 cm /Im0 Do Q", resources: res => Sub(document, res, "XObject")["Im0"] = Image(document, new PdfName("DeviceCMYK"), 4)),
        ["image-inline"] = document => SetContent(document, "q 50 0 0 50 72 600 cm BI /W 1 /H 1 /CS /CMYK /BPC 8 ID \0\0\0\0 EI Q"),
        ["image-inline-abbreviation-beats-resource"] = document => SetContent(document, "q 50 0 0 50 72 600 cm BI /W 1 /H 1 /CS /CMYK /BPC 8 ID \0\0\0\0 EI Q", resources: res =>
            Sub(document, res, "ColorSpace")["CMYK"] = new PdfArray([new PdfName("ICCBased"), Profile(document, RgbProfile, 3)])),
        ["abbreviated-name-cs-resource-is-device-cmyk"] = document => SetContent(document, "/CMYK cs 0 0 0 1 sc " + Rectangle, resources: res => Sub(document, res, "ColorSpace")["CMYK"] = new PdfName("DeviceCMYK")),
        ["image-in-form"] = document =>
        {
            var form = Form(document, "q 50 0 0 50 0 0 cm /Im0 Do Q", new PdfDictionary { ["XObject"] = new PdfDictionary { ["Im0"] = Image(document, new PdfName("DeviceCMYK"), 4) } });
            SetContent(document, "/Fm0 Do", resources: res => Sub(document, res, "XObject")["Fm0"] = form);
        },
        ["indexed-base"] = document => SetContent(document, "/Cs0 cs 0 sc " + Rectangle, resources: res =>
            Sub(document, res, "ColorSpace")["Cs0"] = new PdfArray([new PdfName("Indexed"), new PdfName("DeviceCMYK"), new PdfInteger(0), new PdfString(new byte[] { 0, 0, 0, 255 })])),
        ["separation-alternate"] = document => SetContent(document, "/Cs0 cs 1 sc " + Rectangle, resources: res =>
            Sub(document, res, "ColorSpace")["Cs0"] = new PdfArray([new PdfName("Separation"), new PdfName("Spot"), new PdfName("DeviceCMYK"), Function(4)])),
        ["device-n-alternate"] = document => SetContent(document, "/Cs0 cs 1 1 1 1 sc " + Rectangle, resources: res =>
            Sub(document, res, "ColorSpace")["Cs0"] = new PdfArray([new PdfName("DeviceN"), new PdfArray([new PdfName("C"), new PdfName("M"), new PdfName("Y"), new PdfName("K")]), new PdfName("DeviceCMYK"), Function(4)])),
        ["annotation-appearance"] = document => SetAnnotations(document, Annotation(document, new PdfDictionary { ["N"] = Form(document, CmykFill) })),
        ["annotation-appearance-state"] = document => SetAnnotations(document, Annotation(document, new PdfDictionary
        {
            ["N"] = new PdfDictionary { ["On"] = Form(document, CmykFill), ["Off"] = Form(document, GrayFill) },
        }, new PdfDictionary { ["AS"] = new PdfName("Off") })),
        ["annotation-appearance-down"] = document => SetAnnotations(document, Annotation(document, new PdfDictionary { ["N"] = Form(document, GrayFill), ["D"] = Form(document, CmykFill) })),
        ["annotation-appearance-hidden"] = document => SetAnnotations(document, Annotation(document, new PdfDictionary { ["N"] = Form(document, CmykFill) }, new PdfDictionary { ["F"] = new PdfInteger(2) })),
        ["annotation-appearance-group"] = document => SetAnnotations(document, Annotation(document, new PdfDictionary
        {
            ["N"] = Form(document, GrayFill, null, new PdfDictionary { ["S"] = new PdfName("Transparency"), ["CS"] = new PdfName("DeviceCMYK") }),
        })),
        ["type3-glyph-that-is-not-shown"] = document => SetContent(document, "BT /F1 12 Tf 72 700 Td (b) Tj ET", resources: res =>
            Sub(document, res, "Font")["F1"] = Type3Font(document, "1000 0 d0 0 0 0 1 k 0 0 500 500 re f", "1000 0 d0 0 0 500 500 re f")),
        ["type3-font-restored-by-q"] = document => SetContent(document, "BT /F1 12 Tf ET q BT /F2 12 Tf ET Q BT 72 700 Td (a) Tj ET", resources: res =>
        {
            Sub(document, res, "Font")["F1"] = Type3Font(document, "1000 0 d0 0 0 0 1 k 0 0 500 500 re f", "1000 0 d0 0 0 500 500 re f");
            Sub(document, res, "Font")["F2"] = Type3Font(document, "1000 0 d0 0 0 500 500 re f", "1000 0 d0 0 0 500 500 re f");
        }),
        ["type3-font-inherited-by-form"] = document => SetContent(document, "BT /F1 12 Tf ET /Fm0 Do", resources: res =>
        {
            Sub(document, res, "Font")["F1"] = Type3Font(document, "1000 0 d0 0 0 0 1 k 0 0 500 500 re f", "1000 0 d0 0 0 500 500 re f");
            Sub(document, res, "XObject")["Fm0"] = Form(document, "BT 72 700 Td (a) Tj ET");
        }),
    };

    /// <summary>
    ///     The scenarios that the sRGB output intent allows or that use no device space, by name.
    /// </summary>
    internal static readonly Dictionary<string, Action<PdfDocument>> Allowed = new()
    {
        ["flat-rgb"] = document => SetContent(document, RgbFill),
        ["flat-gray"] = document => SetContent(document, GrayFill),
        ["rgb-image"] = document => SetContent(document, "q 50 0 0 50 72 600 cm /Im0 Do Q", resources: res => Sub(document, res, "XObject")["Im0"] = Image(document, new PdfName("DeviceRGB"), 3)),
        ["rgb-shading"] = document => document.Pages[0].BeginContent().SetFillShading(PdfShading.Axial((72, 0), (272, 0), [new PdfGradientStop(0, PdfColor.FromRgb(1, 0, 0)), new PdfGradientStop(1, PdfColor.FromRgb(0, 0, 1))])).Rectangle(72, 600, 200, 50).Fill().Finish(),
        ["rgb-tile-cell"] = document => FillWithTile(document, PdfTilingPattern.Colored(PdfRectangle.FromSize(0, 0, 8, 8), cell => cell.SetFillColor(PdfColor.FromRgb(1, 0, 0)).Rectangle(0, 0, 4, 4).Fill())),
        ["unused-color-space-resource"] = document => SetContent(document, GrayFill, resources: res => Sub(document, res, "ColorSpace")["Cs0"] = new PdfName("DeviceCMYK")),
        ["unused-shading-resource"] = document => SetContent(document, GrayFill, resources: res => Sub(document, res, "Shading")["Sh0"] = Shading("DeviceCMYK", 4)),
        ["unused-image"] = document => SetContent(document, GrayFill, resources: res => Sub(document, res, "XObject")["Im0"] = Image(document, new PdfName("DeviceCMYK"), 4)),
        ["unused-pattern"] = document => SetContent(document, GrayFill, resources: res => Sub(document, res, "Pattern")["P0"] = Tile(document, "0 0 0 1 k 0 0 4 4 re f")),
        ["unused-form"] = document => SetContent(document, GrayFill, resources: res => Sub(document, res, "XObject")["Fm0"] = Form(document, CmykFill)),
        ["abbreviated-name-cs-no-resource"] = document => SetContent(document, "/CMYK cs 0 0 0 1 sc " + Rectangle),
        ["abbreviated-name-CS-no-resource"] = document => SetContent(document, "/CMYK CS 0 0 0 1 SC 72 600 100 50 re S"),
        ["abbreviated-name-cs-resource-is-icc-rgb"] = document => SetContent(document, "/CMYK cs 1 0 0 sc " + Rectangle, resources: res =>
            Sub(document, res, "ColorSpace")["CMYK"] = new PdfArray([new PdfName("ICCBased"), Profile(document, RgbProfile, 3)])),
        ["missing-color-space-resource"] = document => SetContent(document, "/Nope cs 0 0 0 1 sc " + Rectangle),
        ["icc-alternate"] = document => SetContent(document, "/Cs0 cs 0 0 0 1 sc " + Rectangle, resources: res =>
            Sub(document, res, "ColorSpace")["Cs0"] = new PdfArray([new PdfName("ICCBased"), Profile(document, CmykProfile, 4, new PdfName("DeviceCMYK"))])),
        ["icc-image"] = document => SetContent(document, "q 50 0 0 50 72 600 cm /Im0 Do Q", resources: res =>
            Sub(document, res, "XObject")["Im0"] = Image(document, new PdfArray([new PdfName("ICCBased"), Profile(document, CmykProfile, 4)]), 4)),
        ["indexed-icc-base"] = document => SetContent(document, "/Cs0 cs 0 sc " + Rectangle, resources: res =>
            Sub(document, res, "ColorSpace")["Cs0"] = new PdfArray([new PdfName("Indexed"), new PdfArray([new PdfName("ICCBased"), Profile(document, CmykProfile, 4)]), new PdfInteger(0), new PdfString(new byte[] { 255, 0, 0, 0 })])),
        ["uncolored-pattern-cmyk-base"] = document => SetContent(document, "/Cs0 cs 0 0 0 1 /P0 scn " + Rectangle, resources: res =>
        {
            Sub(document, res, "ColorSpace")["Cs0"] = new PdfArray([new PdfName("Pattern"), new PdfName("DeviceCMYK")]);
            Sub(document, res, "Pattern")["P0"] = Tile(document, "0 0 4 4 re f", 2);
        }),
        ["annotation-color-array"] = document => SetAnnotations(document, Annotation(document, new PdfDictionary { ["N"] = Form(document, RgbFill) }, new PdfDictionary
        {
            ["C"] = new PdfArray([new PdfInteger(0), new PdfInteger(0), new PdfInteger(0), new PdfInteger(1)]),
        })),
        ["type3-font-selected-without-text"] = document => SetContent(document, "BT /F1 12 Tf ET " + GrayFill, resources: res =>
            Sub(document, res, "Font")["F1"] = Type3Font(document, "1000 0 d0 0 0 0 1 k 0 0 500 500 re f", "1000 0 d0 0 0 500 500 re f")),
        ["type3-font-restored-away-by-q"] = document => SetContent(document, "q BT /F1 12 Tf ET Q BT 72 700 Td (a) Tj ET", resources: res =>
            Sub(document, res, "Font")["F1"] = Type3Font(document, "1000 0 d0 0 0 0 1 k 0 0 500 500 re f", "1000 0 d0 0 0 500 500 re f")),
        ["type3-uncolored-glyph"] = document => SetContent(document, "BT /F1 12 Tf 72 700 Td (b) Tj ET", resources: res =>
            Sub(document, res, "Font")["F1"] = Type3Font(document, "1000 0 d0 0 0 500 500 re f", "1000 0 0 0 500 500 d1 0 0 500 500 re f")),
        ["image-soft-mask"] = document => SetContent(document, "q 50 0 0 50 72 600 cm /Im0 Do Q", resources: res =>
            Sub(document, res, "XObject")["Im0"] = Image(document, new PdfName("DeviceRGB"), 3, Image(document, new PdfName("DeviceGray"), 1))),
        ["soft-mask-group-rgb"] = document =>
        {
            var mask = PdfSoftMaskDefinition.Luminosity(
                PdfRectangle.FromSize(72, 600, 100, 50),
                group => group.SetFillColor(PdfColor.FromRgb(0.5, 0.5, 0.5)).Rectangle(72, 600, 100, 50).Fill(),
                new PdfSoftMaskOptions { ColorSpace = PdfDeviceColorSpace.DeviceRgb });
            document.Pages[0].BeginContent().SaveState().SetGraphicsState(new PdfExtGState { SoftMask = mask }).SetFillColor(PdfColor.FromRgb(0.1, 0.3, 0.7)).Rectangle(72, 600, 100, 50).Fill().RestoreState().Finish();
        },
        ["soft-mask-group-content"] = document =>
        {
            var mask = PdfSoftMaskDefinition.Luminosity(PdfRectangle.FromSize(72, 600, 100, 50), group => group.SetFillColor(PdfColor.FromCmyk(0, 0, 0, 0.5)).Rectangle(72, 600, 100, 50).Fill());
            document.Pages[0].BeginContent().SaveState().SetGraphicsState(new PdfExtGState { SoftMask = mask }).SetFillColor(PdfColor.FromRgb(0.1, 0.3, 0.7)).Rectangle(72, 600, 100, 50).Fill().RestoreState().Finish();
        },
        ["soft-mask-group-color-space"] = document =>
        {
            var mask = PdfSoftMaskDefinition.Luminosity(
                PdfRectangle.FromSize(72, 600, 100, 50),
                group => group.SetFillColor(PdfColor.FromGray(0.5)).Rectangle(72, 600, 100, 50).Fill(),
                new PdfSoftMaskOptions { ColorSpace = PdfDeviceColorSpace.DeviceCmyk });
            document.Pages[0].BeginContent().SaveState().SetGraphicsState(new PdfExtGState { SoftMask = mask }).SetFillColor(PdfColor.FromRgb(0.1, 0.3, 0.7)).Rectangle(72, 600, 100, 50).Fill().RestoreState().Finish();
        },
    };

    /// <summary>
    ///     Gets the issues of a PDF/A document of a part after a scenario changed it before it was saved.
    /// </summary>
    /// <param name="scenario">Changes the created document.</param>
    /// <param name="part">The part: 1, 2, 3 (the default), or 4.</param>
    /// <returns>The issues.</returns>
    internal static IReadOnlyList<PdfAIssue> Issues(Action<PdfDocument> scenario, int part = 3)
    {
        using var document = part == 4 ? PdfATestDocuments.ClaimingPart4(null, scenario) : PdfATestDocuments.Claiming(part, "B", configure: scenario);
        return PdfAChecker.Check(document);
    }

    /// <summary>
    ///     Gets the kinds of a list of issues.
    /// </summary>
    /// <param name="issues">The issues.</param>
    /// <returns>The kinds in report order.</returns>
    internal static List<PdfAIssueKind> Kinds(IReadOnlyList<PdfAIssue> issues) => [.. issues.Select(issue => issue.Kind)];

    /// <summary>
    ///     Proves that DeviceCMYK that content uses under the sRGB output intent is reported once, as the only issue, with
    ///     the stable code, the space, and the clause: flat colors, shadings (<c>sh</c> and as a pattern), the cells of
    ///     tiling patterns (also nested ones, and one that is set but never painted), forms, the color space of a
    ///     transparency group of a form and a page, images (used and inline), the base and alternate of an indexed,
    ///     separation, and DeviceN space, every appearance stream of an annotation (also a state that is not selected, the
    ///     down appearance, and a hidden annotation), a Type 3 glyph procedure of a font that shows text (also a glyph that
    ///     is not shown, a font that <c>Q</c> restores before the text is shown, and a font that a form that is drawn
    ///     inherits).
    /// </summary>
    /// <param name="scenario">The name of the scenario.</param>
    [Theory]
    [InlineData("flat-fill")]
    [InlineData("flat-stroke")]
    [InlineData("color-space-name")]
    [InlineData("sh-operator")]
    [InlineData("shading-pattern")]
    [InlineData("shading-pattern-not-painted")]
    [InlineData("tile-cell-flat")]
    [InlineData("tile-cell-shading")]
    [InlineData("tile-cell-nested")]
    [InlineData("tile-cell-two-deep")]
    [InlineData("tile-cell-not-painted")]
    [InlineData("form-content")]
    [InlineData("form-group-color-space")]
    [InlineData("page-group-color-space")]
    [InlineData("image-xobject")]
    [InlineData("image-inline")]
    [InlineData("image-inline-abbreviation-beats-resource")]
    [InlineData("abbreviated-name-cs-resource-is-device-cmyk")]
    [InlineData("image-in-form")]
    [InlineData("indexed-base")]
    [InlineData("separation-alternate")]
    [InlineData("device-n-alternate")]
    [InlineData("annotation-appearance")]
    [InlineData("annotation-appearance-state")]
    [InlineData("annotation-appearance-down")]
    [InlineData("annotation-appearance-hidden")]
    [InlineData("annotation-appearance-group")]
    [InlineData("type3-glyph-that-is-not-shown")]
    [InlineData("type3-font-restored-by-q")]
    [InlineData("type3-font-inherited-by-form")]
    public void PdfACheckerDeviceColors_CmykUnderRgbIntent_ReportedOnce(string scenario)
    {
        // Arrange and act
        var issues = Issues(Reported[scenario]);

        // Assert: one issue for DeviceCMYK, with the code and the clause of PDF/A-3
        var issue = Assert.Single(issues);
        Assert.Equal(PdfAIssueKind.DeviceColorSpace, issue.Kind);
        Assert.Equal("pdfa.device-color-space", issue.Code);
        Assert.Equal(PdfIssueSeverity.Error, issue.Severity);
        Assert.Contains("DeviceCMYK", issue.Message);
        Assert.Contains("RGB", issue.Message);
        Assert.Contains("ISO 19005-3, 6.2.4.3", issue.Message);
        Assert.Contains("page 1", issue.Message);
    }

    /// <summary>
    ///     Proves that the checker reports only what content uses, as veraPDF does: RGB and gray under the RGB intent, a
    ///     CMYK space that no operator reaches (a color space, shading, image, pattern, or form that resources hold and
    ///     nothing uses), an ICC-based space with a DeviceCMYK alternate, an ICC-based image, an indexed space over an
    ///     ICC-based space, the base of an uncolored pattern, a CMYK color array of an annotation, a Type 3 font that is
    ///     selected and shows no text, one that <c>Q</c> restores away before text is shown, an uncolored Type 3 glyph, the soft mask of an image, and soft-mask groups in any color space
    ///     (veraPDF does not examine them).
    /// </summary>
    /// <param name="scenario">The name of the scenario.</param>
    [Theory]
    [InlineData("flat-rgb")]
    [InlineData("flat-gray")]
    [InlineData("rgb-image")]
    [InlineData("rgb-shading")]
    [InlineData("rgb-tile-cell")]
    [InlineData("unused-color-space-resource")]
    [InlineData("unused-shading-resource")]
    [InlineData("unused-image")]
    [InlineData("unused-pattern")]
    [InlineData("unused-form")]
    [InlineData("abbreviated-name-cs-no-resource")]
    [InlineData("abbreviated-name-CS-no-resource")]
    [InlineData("abbreviated-name-cs-resource-is-icc-rgb")]
    [InlineData("missing-color-space-resource")]
    [InlineData("icc-alternate")]
    [InlineData("icc-image")]
    [InlineData("indexed-icc-base")]
    [InlineData("uncolored-pattern-cmyk-base")]
    [InlineData("annotation-color-array")]
    [InlineData("type3-font-selected-without-text")]
    [InlineData("type3-font-restored-away-by-q")]
    [InlineData("type3-uncolored-glyph")]
    [InlineData("image-soft-mask")]
    [InlineData("soft-mask-group-rgb")]
    [InlineData("soft-mask-group-content")]
    [InlineData("soft-mask-group-color-space")]
    public void PdfACheckerDeviceColors_UnusedOrAllowed_NotReported(string scenario)
    {
        // Arrange and act
        var issues = Issues(Allowed[scenario]);

        // Assert
        Assert.Empty(issues);
    }

    /// <summary>
    ///     Proves that a CMYK output intent allows DeviceCMYK (flat, shading, and gray content stay clean too) and makes
    ///     DeviceRGB the reported space, that a gray output intent reports both, and that a document with both spaces under
    ///     an intent that allows neither gets the issues in the order RGB, CMYK.
    /// </summary>
    [Fact]
    public void PdfACheckerDeviceColors_OutputIntentOfAnotherColorSpace_AllowsItsOwnSpaceOnly()
    {
        // Arrange: content with CMYK, RGB, and gray; a CMYK shading
        static void Draw(PdfDocument document) =>
            document.Pages[0].BeginContent()
                .SetFillColor(Cmyk).Rectangle(72, 600, 100, 50).Fill()
                .SaveState().Rectangle(72, 500, 200, 50).Clip().EndPath().PaintShading(CmykAxial(0, 8)).RestoreState()
                .SetFillColor(PdfColor.FromGray(0.5)).Rectangle(72, 400, 100, 50).Fill()
                .Finish();
        static void DrawRgb(PdfDocument document)
        {
            Draw(document);
            document.Pages[0].BeginContent().SetFillColor(PdfColor.FromRgb(1, 0, 0)).Rectangle(72, 300, 100, 50).Fill().Finish();
        }

        // Act
        using var cmykIntent = PdfATestDocuments.Claiming(3, "B", configure: Draw, reopened: document => PdfATestDocuments.SetOutputIntent(document, CmykProfile));
        using var cmykIntentWithRgb = PdfATestDocuments.Claiming(3, "B", configure: DrawRgb, reopened: document => PdfATestDocuments.SetOutputIntent(document, CmykProfile));
        using var grayIntent = PdfATestDocuments.Claiming(3, "B", configure: DrawRgb, reopened: document => PdfATestDocuments.SetOutputIntent(document, "GRAY"));
        var allowed = PdfAChecker.Check(cmykIntent);
        var rgbOnly = PdfAChecker.Check(cmykIntentWithRgb);
        var neither = PdfAChecker.Check(grayIntent);

        // Assert
        Assert.Empty(allowed);
        var rgb = Assert.Single(rgbOnly);
        Assert.Contains("DeviceRGB", rgb.Message);
        Assert.Contains("CMYK", rgb.Message);
        Assert.Equal([PdfAIssueKind.DeviceColorSpace, PdfAIssueKind.DeviceColorSpace], Kinds(neither));
        Assert.Contains("DeviceRGB", neither[0].Message);
        Assert.Contains("DeviceCMYK", neither[1].Message);
        Assert.Contains("gray", neither[0].Message);
    }

    /// <summary>
    ///     Proves that the color space operators read the names as veraPDF does (ISO 32000-1, 8.6.3): <c>RGB</c>,
    ///     <c>CMYK</c>, and <c>G</c> are abbreviations of inline images and no direct names for <c>cs</c> and <c>CS</c>, so
    ///     <c>/RGB cs</c> under a CMYK output intent looks up a resource called <c>RGB</c> and uses no device space when
    ///     there is none (veraPDF 1.30.4 passes it, as it passes <c>/CMYK cs</c> without a resource), whereas the full name
    ///     <c>/DeviceRGB cs</c> is a use. The scenarios of the other abbreviations are in the lists of reported and allowed
    ///     scenarios.
    /// </summary>
    [Fact]
    public void PdfACheckerDeviceColors_RgbAbbreviationUnderCmykIntent_IsAResourceNameForTheOperators()
    {
        // Arrange: RGB colors set with the abbreviation and with the full name, under a CMYK output intent
        static void Abbreviated(PdfDocument document) => SetContent(document, "/RGB cs 1 0 0 sc " + Rectangle);
        static void FullName(PdfDocument document) => SetContent(document, "/DeviceRGB cs 1 0 0 sc " + Rectangle);
        static void CmykIntent(PdfDocument document) => PdfATestDocuments.SetOutputIntent(document, CmykProfile);
        using var abbreviated = PdfATestDocuments.Claiming(3, "B", configure: Abbreviated, reopened: CmykIntent);
        using var fullName = PdfATestDocuments.Claiming(3, "B", configure: FullName, reopened: CmykIntent);

        // Act
        var abbreviatedIssues = PdfAChecker.Check(abbreviated);
        var fullNameIssues = PdfAChecker.Check(fullName);

        // Assert
        Assert.Empty(abbreviatedIssues);
        var issue = Assert.Single(fullNameIssues);
        Assert.Contains("DeviceRGB", issue.Message);
    }

    /// <summary>
    ///     Proves that a default color space exempts the device space only when it is device independent (ICC-based or
    ///     calibrated) and in the resources of the content that uses the color: the page's resources serve the page, a form
    ///     or a pattern cell has to carry its own (it does not take those of the page, as veraPDF reads them), a default
    ///     that is a device space or a DeviceN or separation space does not count, and a <c>DefaultRGB</c> serves a CMYK
    ///     output intent.
    /// </summary>
    /// <param name="scenario">The name of the scenario.</param>
    /// <param name="reported">Whether DeviceCMYK or DeviceRGB is reported.</param>
    [Theory]
    [InlineData("page-default", false)]
    [InlineData("page-default-calibrated", false)]
    [InlineData("page-default-shading", false)]
    [InlineData("page-default-image", false)]
    [InlineData("page-default-group-color-space", false)]
    [InlineData("form-own-default", false)]
    [InlineData("cell-own-default", false)]
    [InlineData("annotation-own-default", false)]
    [InlineData("form-only-default-used-on-page", true)]
    [InlineData("page-default-form-with-own-resources", true)]
    [InlineData("page-default-form-without-resources", true)]
    [InlineData("page-default-cell", true)]
    [InlineData("default-is-device-space", true)]
    [InlineData("default-is-device-n", true)]
    [InlineData("default-is-separation", true)]
    [InlineData("default-rgb-under-cmyk-intent", false)]
    [InlineData("default-rgb-does-not-serve-cmyk", true)]
    public void PdfACheckerDeviceColors_DefaultColorSpaces_ExemptInTheResourcesOfTheContent(string scenario, bool reported)
    {
        // Arrange and act
        using var document = PdfATestDocuments.Claiming(3, "B", configure: built => ApplyDefault(built, scenario), reopened: built =>
        {
            if (scenario == "default-rgb-under-cmyk-intent")
            {
                PdfATestDocuments.SetOutputIntent(built, CmykProfile);
            }
        });
        var issues = PdfAChecker.Check(document);

        // Assert
        if (reported)
        {
            Assert.Equal(PdfAIssueKind.DeviceColorSpace, Assert.Single(issues).Kind);
        }
        else
        {
            Assert.Empty(issues);
        }
    }

    /// <summary>
    ///     Proves that the scan, like veraPDF 1.30.4, does not check that a default color space has the number of
    ///     components of the device space it replaces: veraPDF accepts every default of an ICC-based, <c>CalGray</c>,
    ///     <c>CalRGB</c>, or <c>Lab</c> family (sixteen probes, <c>--flavour 3b</c>: a <c>DefaultCMYK</c> under the sRGB
    ///     intent drawing CMYK, a <c>DefaultRGB</c> under a CMYK intent drawing RGB), whatever its <c>/N</c> or its header
    ///     says, and the checker agrees with it by default. ISO 32000-1, 8.6.5.6 requires the same count, so an author has
    ///     to make sure of it; the documents here are therefore clean for both.
    /// </summary>
    /// <param name="space">What the default is: <c>icc-n4-cmyk</c>, <c>icc-n3-rgb</c>, <c>icc-n3-rgb-header-cmyk</c> and the like (the signature of the header and <c>/N</c>), <c>icc-no-n-cmyk</c>, <c>CalGray</c>, <c>CalRGB</c>, or <c>Lab</c>.</param>
    /// <param name="defaultRgb">Whether the default is the <c>DefaultRGB</c> space (under a CMYK intent, drawing RGB), or the <c>DefaultCMYK</c> space (under the sRGB intent, drawing CMYK).</param>
    [Theory]
    [InlineData("icc-n4-cmyk", false)]
    [InlineData("icc-n3-rgb", false)]
    [InlineData("icc-n1-gray", false)]
    [InlineData("icc-n3-cmyk", false)]
    [InlineData("icc-n4-rgb", false)]
    [InlineData("icc-no-n-cmyk", false)]
    [InlineData("CalGray", false)]
    [InlineData("CalRGB", false)]
    [InlineData("Lab", false)]
    [InlineData("icc-n3-rgb", true)]
    [InlineData("icc-n4-cmyk", true)]
    [InlineData("icc-n1-gray", true)]
    [InlineData("icc-n4-rgb", true)]
    [InlineData("CalGray", true)]
    [InlineData("CalRGB", true)]
    [InlineData("Lab", true)]
    public void PdfACheckerDeviceColors_DefaultColorSpaceComponentCount_NotVerifiedAsVeraPdfDoesNot(string space, bool defaultRgb)
    {
        // Arrange: the default in the resources of the page, which draws the space the default replaces
        PdfObject Space(PdfDocument built)
        {
            var whitePoint = new PdfDictionary { ["WhitePoint"] = new PdfArray([new PdfReal(0.95), new PdfInteger(1), new PdfReal(1.09)]) };
            return space switch
            {
                "icc-n4-cmyk" => new PdfArray([new PdfName("ICCBased"), Profile(built, CmykProfile, 4)]),
                "icc-n3-rgb" => new PdfArray([new PdfName("ICCBased"), Profile(built, RgbProfile, 3)]),
                "icc-n1-gray" => new PdfArray([new PdfName("ICCBased"), Profile(built, "GRAY", 1)]),
                "icc-n3-cmyk" => new PdfArray([new PdfName("ICCBased"), Profile(built, CmykProfile, 3)]),
                "icc-n4-rgb" => new PdfArray([new PdfName("ICCBased"), Profile(built, RgbProfile, 4)]),
                "icc-no-n-cmyk" => new PdfArray([new PdfName("ICCBased"), NoCount(built)]),
                "CalGray" => new PdfArray([new PdfName("CalGray"), whitePoint]),
                "CalRGB" => new PdfArray([new PdfName("CalRGB"), whitePoint]),
                "Lab" => new PdfArray([new PdfName("Lab"), whitePoint]),
                _ => throw new InvalidOperationException($"Unknown space {space}."),
            };
        }

        static PdfObject NoCount(PdfDocument built)
        {
            var bytes = PdfIccProfiles.SRgb.ToArray();
            Encoding.ASCII.GetBytes(CmykProfile).CopyTo(bytes, 16);
            return built.AddObject(new PdfStream(new PdfDictionary(), bytes));
        }

        using var document = PdfATestDocuments.Claiming(
            3,
            "B",
            configure: built => SetContent(built, defaultRgb ? RgbFill : CmykFill, res => Sub(built, res, "ColorSpace")[defaultRgb ? "DefaultRGB" : "DefaultCMYK"] = Space(built)),
            reopened: built =>
            {
                if (defaultRgb)
                {
                    PdfATestDocuments.SetOutputIntent(built, CmykProfile);
                }
            });

        // Act
        var issues = PdfAChecker.Check(document);

        // Assert: accepted, as veraPDF accepts it
        Assert.Empty(issues);
    }

    /// <summary>
    ///     Proves that the message names the clause of the part: ISO 19005-1, 6.2.3.3 for PDF/A-1, and 6.2.4.3 of the
    ///     part for PDF/A-2, PDF/A-3, and PDF/A-4 (whose message also names the page and the blending space).
    /// </summary>
    /// <param name="part">The part.</param>
    /// <param name="clause">The clause the message names.</param>
    [Theory]
    [InlineData(1, "ISO 19005-1, 6.2.3.3")]
    [InlineData(2, "ISO 19005-2, 6.2.4.3")]
    [InlineData(3, "ISO 19005-3, 6.2.4.3")]
    [InlineData(4, "ISO 19005-4, 6.2.4.3")]
    public void PdfACheckerDeviceColors_EveryPart_MessageNamesTheClause(int part, string clause)
    {
        // Arrange and act
        var issues = Issues(Reported["flat-fill"], part);

        // Assert
        var issue = Assert.Single(issues);
        Assert.Equal(PdfAIssueKind.DeviceColorSpace, issue.Kind);
        Assert.Contains(clause, issue.Message);
        Assert.Contains($"PDF/A-{part}", issue.Message);
        if (part == 4)
        {
            Assert.Contains("transparency blending space", issue.Message);
        }
    }

    /// <summary>
    ///     Proves the rules that only PDF/A-4 has, as veraPDF applies them: an output intent of the page replaces the
    ///     one of the document (in either direction), a blending space of the page that is an ICC-based space of the
    ///     right color space or a <c>CalRGB</c> space allows the device space of that kind, a device space as blending
    ///     space does not, and the blending space of a form does not count. PDF/A-3 ignores all of it.
    /// </summary>
    /// <param name="scenario">The name of the scenario.</param>
    /// <param name="reportedInPart3">Whether PDF/A-3 reports the document.</param>
    /// <param name="reportedInPart4">Whether PDF/A-4 reports the document.</param>
    [Theory]
    [InlineData("page-intent-cmyk-draws-cmyk", true, false)]
    [InlineData("page-intent-cmyk-draws-rgb", false, true)]
    [InlineData("page-intent-rgb-over-cmyk-document-draws-cmyk", false, true)]
    [InlineData("page-intent-rgb-over-cmyk-document-draws-rgb", true, false)]
    [InlineData("blending-icc-cmyk-draws-cmyk", true, false)]
    [InlineData("blending-icc-rgb-over-cmyk-intent-draws-rgb", true, false)]
    [InlineData("blending-cal-rgb-over-cmyk-intent-draws-rgb", true, false)]
    [InlineData("blending-device-cmyk-draws-cmyk", true, true)]
    [InlineData("blending-device-rgb-over-cmyk-intent-draws-rgb", true, true)]
    [InlineData("form-blending-icc-cmyk-draws-cmyk", true, true)]
    [InlineData("page-blending-icc-cmyk-form-draws-cmyk", true, false)]
    public void PdfACheckerDeviceColors_Part4PageRules_PageIntentAndBlendingSpace(string scenario, bool reportedInPart3, bool reportedInPart4)
    {
        // Arrange and act: the same drawing as PDF/A-3 and as PDF/A-4
        var part3 = Issues(built => ApplyPart4Scenario(built, scenario), 3);
        var part4 = Issues(built => ApplyPart4Scenario(built, scenario), 4);

        // Assert
        Assert.Equal(reportedInPart3, part3.Any(issue => issue.Kind == PdfAIssueKind.DeviceColorSpace));
        Assert.Equal(reportedInPart4, part4.Any(issue => issue.Kind == PdfAIssueKind.DeviceColorSpace));
    }

    /// <summary>
    ///     Proves that a document without a usable output intent gets no device color issue, only the output intent issue
    ///     that fails it already: a missing intent, an intent without a profile, and an intent with a profile whose header
    ///     cannot be read.
    /// </summary>
    [Fact]
    public void PdfACheckerDeviceColors_NoUsableOutputIntent_OnlyTheOutputIntentIssue()
    {
        // Arrange: CMYK content, then no intent, an intent without a profile, and an intent with a truncated profile
        using var missing = PdfATestDocuments.Claiming(3, "B", configure: Reported["flat-fill"], reopened: document => document.Catalog.Remove("OutputIntents"));
        using var withoutProfile = PdfATestDocuments.Claiming(3, "B", configure: Reported["flat-fill"], reopened: document =>
            document.Catalog["OutputIntents"] = new PdfArray { new PdfDictionary { ["S"] = new PdfName("GTS_PDFA1"), ["OutputConditionIdentifier"] = PdfString.FromText("none") } });
        using var truncated = PdfATestDocuments.Claiming(3, "B", configure: Reported["flat-fill"], reopened: document =>
            document.Catalog["OutputIntents"] = new PdfArray
            {
                new PdfDictionary
                {
                    ["S"] = new PdfName("GTS_PDFA1"),
                    ["OutputConditionIdentifier"] = PdfString.FromText("short"),
                    ["DestOutputProfile"] = document.AddObject(new PdfStream(new PdfDictionary { ["N"] = new PdfInteger(4) }, new byte[10])),
                },
            });

        // Act and assert
        Assert.Equal([PdfAIssueKind.MissingOutputIntent], Kinds(PdfAChecker.Check(missing)));
        Assert.Equal([PdfAIssueKind.InvalidOutputIntent], Kinds(PdfAChecker.Check(withoutProfile)));
        Assert.Equal([PdfAIssueKind.InvalidOutputIntent], Kinds(PdfAChecker.Check(truncated)));
    }

    /// <summary>
    ///     Proves that a PDF/A-4 document without any output intent gets only the output intent issue, also when the content
    ///     uses device colors. veraPDF also fails the device colors of such a document (rule 6.2.4.3, tests 2 and 3), which
    ///     the checker leaves to the output intent issue, as it does for the other parts.
    /// </summary>
    [Fact]
    public void PdfACheckerDeviceColors_Part4NoOutputIntentAnywhere_OnlyTheOutputIntentIssue()
    {
        // Arrange: CMYK content, no output intent in the catalog and none on the page
        using var document = PdfATestDocuments.ClaimingPart4(null, Reported["flat-fill"], reopened: built => built.Catalog.Remove("OutputIntents"));

        // Act and assert
        Assert.Equal([PdfAIssueKind.MissingOutputIntent], Kinds(PdfAChecker.Check(document)));
    }

    /// <summary>
    ///     Proves that a PDF/A-4 document whose catalog has no output intent is still scanned for the pages that have one
    ///     of their own, with the intent of the page, as veraPDF does (rule 6.2.4.3, tests 2 and 3, verified with veraPDF
    ///     1.30.4, <c>--flavour 4</c>): device colors that the intent of the page does not allow are reported, the ones it
    ///     allows are not, a page without an intent of its own (and without one in the catalog) is not scanned, and the
    ///     output intent issue of the catalog stays. PDF/A-3 ignores the intents of pages.
    /// </summary>
    /// <param name="intent">The color space signature of the output intent of the first page.</param>
    /// <param name="draws">What every page draws: <c>rgb</c>, <c>cmyk</c>, or <c>gray</c>.</param>
    /// <param name="pages">The number of pages; only the first one has an output intent.</param>
    /// <param name="reported">Whether the checker reports a device color issue, which names page 1 only.</param>
    [Theory]
    [InlineData(CmykProfile, "rgb", 1, true)]
    [InlineData(CmykProfile, "cmyk", 1, false)]
    [InlineData(RgbProfile, "cmyk", 1, true)]
    [InlineData(RgbProfile, "rgb", 1, false)]
    [InlineData(CmykProfile, "gray", 1, false)]
    [InlineData(CmykProfile, "rgb", 2, true)]
    [InlineData(CmykProfile, "cmyk", 2, false)]
    public void PdfACheckerDeviceColors_Part4PageOnlyIntents_ScansEachPageWithItsOwnIntent(string intent, string draws, int pages, bool reported)
    {
        // Arrange: the content is drawn on the created document, and the catalog intent is replaced by an intent of the
        // first page on the reopened one
        var content = draws switch { "rgb" => RgbFill, "cmyk" => CmykFill, _ => GrayFill };
        void Draw(PdfDocument built)
        {
            SetContent(built, content);
            for (var index = 1; index < pages; index++)
            {
                built.AddPage(PdfPageSize.A4).Dictionary["Contents"] = built.AddObject(new PdfStream(new PdfDictionary(), Encoding.ASCII.GetBytes(content)));
            }
        }

        void PageOnly(PdfDocument reopened)
        {
            reopened.Catalog.Remove("OutputIntents");
            PdfATestDocuments.SetOutputIntent(reopened, intent, reopened.Pages[0].Dictionary);
        }

        using var part4 = PdfATestDocuments.ClaimingPart4(null, Draw, PageOnly);
        using var part3 = PdfATestDocuments.Claiming(3, "B", configure: Draw, reopened: PageOnly);

        // Act
        var issues = PdfAChecker.Check(part4);
        var part3Issues = PdfAChecker.Check(part3);

        // Assert: the catalog still has no output intent; the device colors are reported as the page intent decides
        Assert.Contains(PdfAIssueKind.MissingOutputIntent, Kinds(issues));
        var colors = issues.Where(issue => issue.Kind == PdfAIssueKind.DeviceColorSpace).ToList();
        if (!reported)
        {
            Assert.Empty(colors);
        }
        else
        {
            var found = Assert.Single(colors);
            Assert.Contains("page 1", found.Message);
            Assert.DoesNotContain("page 2", found.Message);
            Assert.Contains(intent == CmykProfile ? "its output intent has a CMYK color space" : "its output intent has an RGB color space", found.Message);
        }

        // PDF/A-3 has no page rules: no output intent of the catalog means no device color issue
        Assert.DoesNotContain(PdfAIssueKind.DeviceColorSpace, Kinds(part3Issues));
    }

    /// <summary>
    ///     Proves that the message of PDF/A-4 names the output intent that applied to the reported places, not the one of the
    ///     catalog: the intent of the page when it has one (an RGB intent of the page over a CMYK intent of the document,
    ///     content that draws CMYK), the intent of the document for a page that has none (a CMYK intent of the first page
    ///     over an RGB intent of the document, and the second page draws CMYK), and all of them when the pages differ (an
    ///     RGB intent and a gray intent over a CMYK intent of the document). veraPDF fails the first two documents with
    ///     rule 6.2.4.3, test 3, as the message says.
    /// </summary>
    [Fact]
    public void PdfACheckerDeviceColors_Part4MessageNamesTheIntentThatApplied()
    {
        // Arrange: the three documents; each page draws CMYK
        static void AddCmykPage(PdfDocument document) =>
            document.AddPage(PdfPageSize.A4).Dictionary["Contents"] = document.AddObject(new PdfStream(new PdfDictionary(), Encoding.ASCII.GetBytes(CmykFill)));
        static void PageIntentOverDocument(PdfDocument document) => ApplyPart4Scenario(document, "page-intent-rgb-over-cmyk-document-draws-cmyk");
        static void SecondPageWithoutIntent(PdfDocument document)
        {
            SetContent(document, CmykFill);
            PdfATestDocuments.SetOutputIntent(document, CmykProfile, document.Pages[0].Dictionary);
            AddCmykPage(document);
        }

        static void DifferentPageIntents(PdfDocument document)
        {
            SetContent(document, CmykFill);
            PdfATestDocuments.SetOutputIntent(document, CmykProfile);
            PdfATestDocuments.SetOutputIntent(document, RgbProfile, document.Pages[0].Dictionary);
            AddCmykPage(document);
            PdfATestDocuments.SetOutputIntent(document, "GRAY", document.Pages[1].Dictionary);
        }

        // Act
        var pageIntent = Assert.Single(Issues(PageIntentOverDocument, 4)).Message;
        var documentIntent = Assert.Single(Issues(SecondPageWithoutIntent, 4)).Message;
        var severalIntents = Assert.Single(Issues(DifferentPageIntents, 4)).Message;

        // Assert
        Assert.Contains("but its output intent has an RGB color space;", pageIntent);
        Assert.DoesNotContain("a CMYK color space", pageIntent);
        Assert.Contains("page 2", documentIntent);
        Assert.DoesNotContain("page 1", documentIntent);
        Assert.Contains("but its output intent has an RGB color space;", documentIntent);
        Assert.Contains("but the output intents that apply (of the document and of its pages) have RGB and gray color spaces;", severalIntents);
    }

    /// <summary>
    ///     Proves that a document gets one issue per device space however often it is used, that the message names the page
    ///     and the place of the first uses, and that the others are counted.
    /// </summary>
    [Fact]
    public void PdfACheckerDeviceColors_ManyUses_OneIssuePerSpaceWithPlacesAndCount()
    {
        // Arrange: CMYK on six pages, and RGB on the first one under a CMYK intent
        static void Draw(PdfDocument document)
        {
            document.Pages[0].BeginContent().SetFillColor(Cmyk).Rectangle(72, 600, 100, 50).Fill().Finish();
            for (var index = 1; index < 6; index++)
            {
                document.AddPage(PdfPageSize.A4).BeginContent().SetFillColor(Cmyk).Rectangle(72, 600, 100, 50).Fill().SetStrokeColor(OtherCmyk).Rectangle(72, 500, 100, 50).Stroke().Finish();
            }
        }

        // Act
        var issues = Issues(Draw);

        // Assert: one issue; the message lists four places (page 1 to 4) and counts the other two
        var issue = Assert.Single(issues);
        Assert.Contains("page 1", issue.Message);
        Assert.Contains("page 4", issue.Message);
        Assert.DoesNotContain("page 5", issue.Message);
        Assert.Contains("and 2 more", issue.Message);
    }

    /// <summary>
    ///     Proves that the page of the first use is the page where it is: CMYK that only the second page draws is
    ///     reported for page 2.
    /// </summary>
    [Fact]
    public void PdfACheckerDeviceColors_UseOnLaterPage_NamesThatPage()
    {
        // Arrange and act
        var issues = Issues(document =>
        {
            SetContent(document, GrayFill);
            document.AddPage(PdfPageSize.A4).BeginContent().SetFillColor(Cmyk).Rectangle(72, 600, 100, 50).Fill().Finish();
        });

        // Assert
        var issue = Assert.Single(issues);
        Assert.Contains("page 2", issue.Message);
        Assert.DoesNotContain("page 1", issue.Message);
    }

    /// <summary>
    ///     Proves that a tiling pattern that uses itself and a form that draws itself end the scan, and that CMYK in them
    ///     is reported once.
    /// </summary>
    [Fact]
    public void PdfACheckerDeviceColors_LoopingPatternAndForm_TerminatesAndReportsOnce()
    {
        // Arrange: a cell that sets its own pattern and paints CMYK, and a form that draws itself and paints CMYK
        static void Loop(PdfDocument document)
        {
            var cellDictionary = new PdfDictionary
            {
                ["Type"] = new PdfName("Pattern"),
                ["PatternType"] = new PdfInteger(1),
                ["PaintType"] = new PdfInteger(1),
                ["TilingType"] = new PdfInteger(1),
                ["BBox"] = new PdfArray([new PdfInteger(0), new PdfInteger(0), new PdfInteger(8), new PdfInteger(8)]),
                ["XStep"] = new PdfInteger(8),
                ["YStep"] = new PdfInteger(8),
            };
            var cell = new PdfStream(cellDictionary, Encoding.ASCII.GetBytes("/Pattern cs /P0 scn 0 0 8 8 re f 0 0 0 1 k 0 0 4 4 re f"));
            var cellReference = document.AddObject(cell);
            cellDictionary["Resources"] = new PdfDictionary { ["Pattern"] = new PdfDictionary { ["P0"] = cellReference } };

            var formDictionary = new PdfDictionary
            {
                ["Type"] = new PdfName("XObject"),
                ["Subtype"] = new PdfName("Form"),
                ["BBox"] = new PdfArray([new PdfInteger(0), new PdfInteger(0), new PdfInteger(200), new PdfInteger(200)]),
            };
            var form = new PdfStream(formDictionary, Encoding.ASCII.GetBytes("/Fm0 Do 0 0 0 1 k 0 0 4 4 re f"));
            var formReference = document.AddObject(form);
            formDictionary["Resources"] = new PdfDictionary { ["XObject"] = new PdfDictionary { ["Fm0"] = formReference } };
            SetContent(document, "/Pattern cs /P0 scn " + Rectangle + " /Fm0 Do", resources: res =>
            {
                Sub(document, res, "Pattern")["P0"] = cellReference;
                Sub(document, res, "XObject")["Fm0"] = formReference;
            });
        }

        // Act
        var issues = Issues(Loop);

        // Assert
        var issue = Assert.Single(issues);
        Assert.Equal(PdfAIssueKind.DeviceColorSpace, issue.Kind);
        Assert.Contains("a tiling pattern cell", issue.Message);
        Assert.Contains("a form XObject", issue.Message);
    }

    /// <summary>
    ///     Proves that damaged and hostile content never makes the scan throw: content that does not parse, a stream
    ///     with a filter that cannot be decoded, resources and annotations of the wrong type, a reference that does not
    ///     exist, a chain of forms, and a fan-out of forms that no scan of every draw would finish.
    /// </summary>
    [Fact]
    public void PdfACheckerDeviceColors_DamagedAndHostileContent_NeverThrows()
    {
        // Arrange: each document breaks the content or its references in another way
        static Action<PdfDocument> Break(Action<PdfDocument> change) => change;
        var documents = new List<Action<PdfDocument>>
        {
            Break(document => SetContent(document, "[[[ q q q /X Do BI ID \0\0 << ( 0 0 0 1 k /Cs cs sc scn Q Q Q Q")),
            Break(document => document.Pages[0].Dictionary["Contents"] = document.AddObject(new PdfStream(new PdfDictionary { ["Filter"] = new PdfName("FlateDecode") }, new byte[] { 1, 2, 3, 4 }))),
            Break(document => document.Pages[0].Dictionary["Contents"] = new PdfReference(new PdfObjectId(9999, 0))),
            Break(document => document.Pages[0].Dictionary["Resources"] = new PdfName("NotResources")),
            Break(document => SetContent(document, "/Cs0 cs 0 sc /P0 scn /Sh0 sh /Im0 Do /Fm0 Do " + CmykFill, resources: res =>
            {
                Sub(document, res, "ColorSpace")["Cs0"] = new PdfArray([new PdfName("Indexed"), new PdfName("Cs0"), new PdfInteger(0), new PdfString(new byte[] { 0 })]);
                Sub(document, res, "Pattern")["P0"] = new PdfInteger(1);
                Sub(document, res, "Shading")["Sh0"] = new PdfName("Bad");
                Sub(document, res, "XObject")["Im0"] = new PdfReference(new PdfObjectId(8888, 0));
                Sub(document, res, "XObject")["Fm0"] = new PdfDictionary();
            })),
            Break(document => document.Pages[0].Dictionary["Annots"] = new PdfArray([PdfNull.Instance, new PdfInteger(1), new PdfReference(new PdfObjectId(7777, 0)), new PdfDictionary { ["AP"] = new PdfName("Bad") }, new PdfDictionary { ["AP"] = new PdfDictionary { ["N"] = new PdfDictionary { ["On"] = new PdfInteger(0) } } }])),
            Break(document => document.Pages[0].Dictionary["Group"] = new PdfDictionary { ["S"] = new PdfName("Transparency"), ["CS"] = new PdfArray([new PdfName("ICCBased")]) }),
            Break(document => SetContent(document, "/Fm0 Do", resources: res => Sub(document, res, "XObject")["Fm0"] = FormChain(document, 40))),
            Break(document => SetContent(document, "/Fm0 Do", resources: res => Sub(document, res, "XObject")["Fm0"] = FanOut(document, 6, 10))),
        };

        // Act and assert: every document is checked, and none throws
        foreach (var scenario in documents)
        {
            var issues = Issues(scenario);
            Assert.All(issues, issue => Assert.False(string.IsNullOrEmpty(issue.Message)));
        }
    }

    /// <summary>
    ///     Proves that Type 3 text handling agrees with veraPDF 1.30.4, which examines the glyph procedures of a Type 3 font
    ///     for any text-showing operator whatever its operands (an empty string or array, an array of numbers only, a
    ///     missing operand, too few operands for <c>"</c>) and takes the font from the first operand of <c>Tf</c> (a
    ///     second operand of any kind, or one more, changes nothing; a first operand that is not a name, or none, clears
    ///     the font). The glyph procedure of the font fills in DeviceCMYK, as in the probes that were run with veraPDF.
    ///     The oracle of the parity tests drops operations whose operands do not match, so it cannot model these.
    /// </summary>
    /// <param name="content">The content of the page.</param>
    /// <param name="reported">Whether veraPDF fails the document, and so does the checker.</param>
    [Theory]
    [InlineData("BT /F1 12 Tf () Tj ET", true)]
    [InlineData("BT /F1 12 Tf <> Tj ET", true)]
    [InlineData("BT /F1 12 Tf (\\\n) Tj ET", true)]
    [InlineData("BT /F1 12 Tf [] TJ ET", true)]
    [InlineData("BT /F1 12 Tf [-20] TJ ET", true)]
    [InlineData("BT /F1 12 Tf [-20 30] TJ ET", true)]
    [InlineData("BT /F1 12 Tf [() -20] TJ ET", true)]
    [InlineData("BT /F1 12 Tf [[(a)]] TJ ET", true)]
    [InlineData("BT /F1 12 Tf Tj ET", true)]
    [InlineData("BT /F1 12 Tf 2 (a) \" ET", true)]
    [InlineData("BT /F1 12 13 Tf (a) Tj ET", true)]
    [InlineData("BT /F1 /F2 Tf (a) Tj ET", true)]
    [InlineData("BT /F1 Tf (a) Tj ET", true)]
    [InlineData("BT /F1 12 Tf Tf (a) Tj ET", false)]
    [InlineData("BT 5 /F1 12 Tf (a) Tj ET", false)]
    [InlineData("BT /F1 12 Tf ET", false)]
    public void PdfACheckerDeviceColors_Type3TextOperands_AgreeWithVeraPdf(string content, bool reported)
    {
        // Arrange and act
        var issues = Issues(document => SetContent(document, content + " " + GrayFill, resources: res =>
            Sub(document, res, "Font")["F1"] = Type3Font(document, "1000 0 d0 0 0 0 1 k 0 0 500 500 re f", "1000 0 d0 0 0 500 500 re f")));

        // Assert
        if (reported)
        {
            var found = Assert.Single(issues);
            Assert.Contains("a flat color in a Type 3 glyph procedure", found.Message);
        }
        else
        {
            Assert.Empty(issues);
        }
    }

    /// <summary>
    ///     Proves that the limit of content bytes of the budget is reported: 5 KB of content against a budget of 1,000
    ///     bytes gives one issue that says the device colors could not be checked completely and names the limit.
    /// </summary>
    [Fact]
    public void PdfACheckerDeviceColors_ContentBeyondTheByteBudget_ReportsAnIncompleteScan()
    {
        // Arrange: about 5 KB of content
        var content = string.Concat(Enumerable.Repeat("/Sh0 sh ", 640));
        using var document = PdfATestDocuments.Claiming(3, "B", configure: built =>
            SetContent(built, content, resources: res => Sub(built, res, "Shading")["Sh0"] = Shading("DeviceRGB", 3)));
        var issues = new List<PdfAIssue>();

        // Act
        new PdfADeviceColors(document, PdfAProfile.For(PdfAConformance.A3b), issues, new PdfInterpreterBudget(maxContentBytes: 1_000)).Run();

        // Assert
        var incomplete = Assert.Single(issues);
        Assert.Equal(PdfAIssueKind.DeviceColorSpace, incomplete.Kind);
        Assert.Contains("could not be checked completely", incomplete.Message);
        Assert.Contains("MaxContentBytes", incomplete.Message);
    }

    /// <summary>
    ///     Proves that the scan does not pass what a spent budget kept it from reaching: a page of 10,001 shadings and a
    ///     CMYK fill after them is scanned to the fill within the default budget, and with a budget of 10,000
    ///     operations the scan ends early, does not throw, and adds one issue that says the device colors could not be
    ///     checked completely.
    /// </summary>
    [Fact]
    public void PdfACheckerDeviceColors_SpentBudget_ReportsAnIncompleteScan()
    {
        // Arrange: more operators than the small budget allows, then a CMYK fill that only a scan that survived them reaches
        var content = string.Concat(Enumerable.Repeat("/Sh0 sh ", 10_001)) + CmykFill;
        using var document = PdfATestDocuments.Claiming(3, "B", configure: built =>
            SetContent(built, content, resources: res => Sub(built, res, "Shading")["Sh0"] = Shading("DeviceRGB", 3)));
        var limited = new List<PdfAIssue>();

        // Act
        var complete = PdfAChecker.Check(document);
        new PdfADeviceColors(document, PdfAProfile.For(PdfAConformance.A3b), limited, new PdfInterpreterBudget(maxOperations: 10_000)).Run();

        // Assert: the default budget reaches the fill, and the spent one says that it did not
        var found = Assert.Single(complete);
        Assert.Equal(PdfAIssueKind.DeviceColorSpace, found.Kind);
        Assert.Contains("uses DeviceCMYK", found.Message);
        var incomplete = Assert.Single(limited);
        Assert.Equal(PdfAIssueKind.DeviceColorSpace, incomplete.Kind);
        Assert.Equal(PdfErrorCodes.PdfADeviceColorSpace, incomplete.Code);
        Assert.Contains("could not be checked completely", incomplete.Message);
        Assert.Contains("MaxOperations", incomplete.Message);
        Assert.Contains("page 1", incomplete.Message);
        Assert.Contains("not reported as clean", incomplete.Message);
    }

    /// <summary>
    ///     Proves that a form that is drawn many times is scanned once: forms that draw each other ten times, six levels
    ///     deep (a million draws of the innermost), are scanned to the CMYK fill after them with a budget of 1,000
    ///     operations, which a scan that ran every draw would exceed a thousand times over.
    /// </summary>
    [Fact]
    public void PdfACheckerDeviceColors_FanOutOfForms_ScansEachFormOnce()
    {
        // Arrange: a fan-out of forms, then a CMYK fill
        using var document = PdfATestDocuments.Claiming(3, "B", configure: built =>
            SetContent(built, "/Fm0 Do " + CmykFill, resources: res => Sub(built, res, "XObject")["Fm0"] = FanOut(built, 6, 10)));
        var issues = new List<PdfAIssue>();
        var budget = new PdfInterpreterBudget(maxOperations: 1_000);

        // Act
        new PdfADeviceColors(document, PdfAProfile.For(PdfAConformance.A3b), issues, budget).Run();

        // Assert: the fill is found, the scan is complete, and the operations used are about the number of distinct operators
        var found = Assert.Single(issues);
        Assert.Contains("uses DeviceCMYK", found.Message);
        Assert.DoesNotContain("could not be checked completely", found.Message);
        Assert.InRange(budget.Consumed.Operations, 1, 200);
    }

    /// <summary>
    ///     Proves that a chain of forms of any depth is scanned to its end, as the scan nests nothing: 2,000 forms that
    ///     draw one another, with CMYK in the innermost, are found without an incomplete scan.
    /// </summary>
    [Fact]
    public void PdfACheckerDeviceColors_ChainOfForms_ScansToTheEnd()
    {
        // Arrange: a chain much deeper than any interpreter run allows
        using var document = PdfATestDocuments.Claiming(3, "B", configure: built =>
            SetContent(built, "/Fm0 Do", resources: res => Sub(built, res, "XObject")["Fm0"] = FormChain(built, 2_000)));

        // Act
        var issues = PdfAChecker.Check(document);

        // Assert
        var found = Assert.Single(issues);
        Assert.Contains("uses DeviceCMYK", found.Message);
        Assert.Contains("a form XObject", found.Message);
        Assert.DoesNotContain("could not be checked completely", found.Message);
    }

    /// <summary>
    ///     Proves that the limits of the scan are the totals of the budget and that an exceeded budget is reported: 100,001
    ///     shadings (more than the default limit of one interpreter run, which the scan does not have) are followed by a
    ///     CMYK fill that the scan reaches, and a budget that the content of the page exceeds is reported as an
    ///     incomplete scan.
    /// </summary>
    [Fact]
    public void PdfACheckerDeviceColors_ContentBeyondTheRunLimits_ReportsNoSilentPass()
    {
        // Arrange: 100,001 shadings, then a CMYK fill
        var content = string.Concat(Enumerable.Repeat("/Sh0 sh ", 100_001)) + CmykFill;
        using var document = PdfATestDocuments.Claiming(3, "B", configure: built =>
            SetContent(built, content, resources: res => Sub(built, res, "Shading")["Sh0"] = Shading("DeviceRGB", 3)));
        var profile = PdfAProfile.For(PdfAConformance.A3b);
        var found = new List<PdfAIssue>();
        var tooSmall = new List<PdfAIssue>();

        // Act
        new PdfADeviceColors(document, profile, found).Run();
        new PdfADeviceColors(document, profile, tooSmall, new PdfInterpreterBudget(maxContentValues: 1_000)).Run();

        // Assert: the fill after the long run of shadings is found, and a budget that the content exceeds is reported
        var issue = Assert.Single(found);
        Assert.Contains("uses DeviceCMYK", issue.Message);
        Assert.DoesNotContain("could not be checked completely", issue.Message);
        var incomplete = Assert.Single(tooSmall);
        Assert.Equal(PdfAIssueKind.DeviceColorSpace, incomplete.Kind);
        Assert.Contains("could not be checked completely", incomplete.Message);
        Assert.Contains("MaxContentValues", incomplete.Message);
    }

    /// <summary>
    ///     Proves that a full queue of content streams is reported: with the queue limit lowered to one, a page with three
    ///     appearance streams reports an incomplete scan, and with the default limit it is clean.
    /// </summary>
    [Fact]
    public void PdfACheckerDeviceColors_FullQueue_ReportsAnIncompleteScan()
    {
        // Arrange: three annotations, each with its own appearance stream
        using var document = PdfATestDocuments.Claiming(3, "B", configure: built =>
            built.Pages[0].Dictionary["Annots"] = new PdfArray(Enumerable.Range(0, 3).Select(_ => (PdfObject)new PdfDictionary
            {
                ["AP"] = new PdfDictionary { ["N"] = Form(built, GrayFill) },
            })));
        var profile = PdfAProfile.For(PdfAConformance.A3b);
        var roomy = new List<PdfAIssue>();
        var full = new List<PdfAIssue>();

        // Act
        new PdfADeviceColors(document, profile, roomy).Run();
        new PdfADeviceColors(document, profile, full, maxQueuedItems: 1).Run();

        // Assert
        Assert.Empty(roomy);
        var incomplete = Assert.Single(full);
        Assert.Equal(PdfAIssueKind.DeviceColorSpace, incomplete.Kind);
        Assert.Contains("could not be checked completely", incomplete.Message);
        Assert.Contains("more than 1 content streams waiting", incomplete.Message);
    }

    /// <summary>
    ///     Proves that a free text annotation whose text color is CMYK (the likely hit in practice, with a CMYK JPEG) is
    ///     reported from its appearance stream, and one with an RGB text color is not.
    /// </summary>
    [Fact]
    public void PdfACheckerDeviceColors_FreeTextAnnotationWithCmykTextColor_ReportedFromItsAppearance()
    {
        // Arrange
        static void AddFreeText(PdfDocument document, PdfColor color) =>
            document.Pages[0].AddFreeTextAnnotation(
                new PdfRectangle(72, 600, 172, 660),
                "Alpha beta",
                new PdfFreeTextAnnotationOptions { Font = PdfEmbeddedFont.Load(FontFixtures.OpenSans()), FontSize = 12, TextColor = color });

        // Act
        var cmyk = Issues(document => AddFreeText(document, Cmyk));
        var rgb = Issues(document => AddFreeText(document, PdfColor.FromRgb(0, 0, 1)));

        // Assert
        var issue = Assert.Single(cmyk);
        Assert.Equal(PdfAIssueKind.DeviceColorSpace, issue.Kind);
        Assert.Contains("an annotation appearance", issue.Message);
        Assert.Empty(rgb);
    }

    /// <summary>
    ///     Draws a CMYK shading axis.
    /// </summary>
    /// <param name="start">The x of the start of the axis.</param>
    /// <param name="end">The x of the end of the axis.</param>
    /// <returns>The shading.</returns>
    internal static PdfShading CmykAxial(double start, double end) =>
        PdfShading.Axial((start, 0), (end, 0), [new PdfGradientStop(0, Cmyk), new PdfGradientStop(1, OtherCmyk)]);

    /// <summary>
    ///     Fills a rectangle of the first page with a tiling pattern.
    /// </summary>
    /// <param name="document">The document.</param>
    /// <param name="pattern">The pattern.</param>
    internal static void FillWithTile(PdfDocument document, PdfTilingPattern pattern) =>
        document.Pages[0].BeginContent().SetFillPattern(pattern).Rectangle(72, 600, 100, 50).Fill().Finish();

    /// <summary>
    ///     Creates a tiling pattern whose cell paints with a pattern, which paints with a pattern, down to a cell with a
    ///     CMYK fill.
    /// </summary>
    /// <param name="depth">How many patterns lie between the pattern and the cell with the CMYK fill.</param>
    /// <returns>The outermost pattern.</returns>
    internal static PdfTilingPattern NestedTile(int depth)
    {
        var pattern = PdfTilingPattern.Colored(PdfRectangle.FromSize(0, 0, 4, 4), cell => cell.SetFillColor(Cmyk).Rectangle(0, 0, 2, 2).Fill());
        for (var level = 0; level < depth; level++)
        {
            var inner = pattern;
            pattern = PdfTilingPattern.Colored(PdfRectangle.FromSize(0, 0, 16, 16), cell => cell.SetFillPattern(inner).Rectangle(0, 0, 16, 16).Fill());
        }

        return pattern;
    }

    /// <summary>
    ///     Replaces the content of the first page with raw operators.
    /// </summary>
    /// <param name="document">The document.</param>
    /// <param name="content">The content stream text.</param>
    /// <param name="resources">Adds to the resources of the page, or null.</param>
    internal static void SetContent(PdfDocument document, string content, Action<PdfDictionary>? resources = null)
    {
        var page = document.Pages[0];
        page.Dictionary["Contents"] = document.AddObject(new PdfStream(new PdfDictionary(), Encoding.ASCII.GetBytes(content)));
        resources?.Invoke(page.Resources);
    }

    /// <summary>
    ///     Gets a sub-dictionary of a resource dictionary, creating it when it is missing.
    /// </summary>
    /// <param name="document">The document.</param>
    /// <param name="resources">The resource dictionary.</param>
    /// <param name="key">The key of the category.</param>
    /// <returns>The sub-dictionary.</returns>
    internal static PdfDictionary Sub(PdfDocument document, PdfDictionary resources, string key)
    {
        var sub = document.Resolve(resources.Get(key)) as PdfDictionary ?? new PdfDictionary();
        resources[key] = sub;
        return sub;
    }

    /// <summary>
    ///     Creates a stream with an ICC profile whose header has the given color space.
    /// </summary>
    /// <param name="document">The document.</param>
    /// <param name="signature">The color space signature of the profile header.</param>
    /// <param name="components">The number of components (<c>/N</c>).</param>
    /// <param name="alternate">The <c>/Alternate</c> color space, or null.</param>
    /// <returns>The reference to the stream.</returns>
    internal static PdfObject Profile(PdfDocument document, string signature, int components, PdfObject? alternate = null)
    {
        var bytes = PdfIccProfiles.SRgb.ToArray();
        Encoding.ASCII.GetBytes(signature).CopyTo(bytes, 16);
        var dictionary = new PdfDictionary { ["N"] = new PdfInteger(components) };
        if (alternate is not null)
        {
            dictionary["Alternate"] = alternate;
        }

        return document.AddObject(new PdfStream(dictionary, bytes));
    }

    /// <summary>
    ///     Creates a 1 by 1 image XObject.
    /// </summary>
    /// <param name="document">The document.</param>
    /// <param name="colorSpace">The color space.</param>
    /// <param name="components">The number of components of the color space.</param>
    /// <param name="softMask">The image that is the soft mask, or null.</param>
    /// <returns>The reference to the image.</returns>
    internal static PdfObject Image(PdfDocument document, PdfObject colorSpace, int components, PdfObject? softMask = null)
    {
        var dictionary = new PdfDictionary
        {
            ["Type"] = new PdfName("XObject"),
            ["Subtype"] = new PdfName("Image"),
            ["Width"] = new PdfInteger(1),
            ["Height"] = new PdfInteger(1),
            ["ColorSpace"] = colorSpace,
            ["BitsPerComponent"] = new PdfInteger(8),
        };
        if (softMask is not null)
        {
            dictionary["SMask"] = softMask;
        }

        return document.AddObject(new PdfStream(dictionary, new byte[components]));
    }

    /// <summary>
    ///     Creates an exponential function from 0 to 1 with a number of outputs.
    /// </summary>
    /// <param name="outputs">The number of outputs.</param>
    /// <returns>The function dictionary.</returns>
    internal static PdfDictionary Function(int outputs) => new()
    {
        ["FunctionType"] = new PdfInteger(2),
        ["Domain"] = new PdfArray([new PdfInteger(0), new PdfInteger(1)]),
        ["C0"] = new PdfArray(Enumerable.Repeat<PdfObject>(new PdfInteger(0), outputs)),
        ["C1"] = new PdfArray(Enumerable.Repeat<PdfObject>(new PdfInteger(1), outputs)),
        ["N"] = new PdfInteger(1),
    };

    /// <summary>
    ///     Creates an axial shading dictionary.
    /// </summary>
    /// <param name="colorSpace">The name of the color space.</param>
    /// <param name="components">The number of components.</param>
    /// <returns>The dictionary.</returns>
    internal static PdfDictionary Shading(string colorSpace, int components) => new()
    {
        ["ShadingType"] = new PdfInteger(2),
        ["ColorSpace"] = new PdfName(colorSpace),
        ["Coords"] = new PdfArray([new PdfInteger(0), new PdfInteger(0), new PdfInteger(100), new PdfInteger(0)]),
        ["Function"] = Function(components),
    };

    /// <summary>
    ///     Creates a shading pattern dictionary.
    /// </summary>
    /// <param name="document">The document.</param>
    /// <param name="colorSpace">The name of the color space of the shading.</param>
    /// <param name="components">The number of components.</param>
    /// <returns>The pattern dictionary.</returns>
    internal static PdfObject ShadingPattern(PdfDocument document, string colorSpace, int components) =>
        document.AddObject(new PdfDictionary { ["PatternType"] = new PdfInteger(2), ["Shading"] = Shading(colorSpace, components) });

    /// <summary>
    ///     Creates a form XObject from raw operators.
    /// </summary>
    /// <param name="document">The document.</param>
    /// <param name="content">The content stream text.</param>
    /// <param name="resources">The resources of the form, or null for none.</param>
    /// <param name="group">The transparency group dictionary, or null.</param>
    /// <returns>The reference to the form.</returns>
    internal static PdfObject Form(PdfDocument document, string content, PdfDictionary? resources = null, PdfDictionary? group = null)
    {
        var dictionary = new PdfDictionary
        {
            ["Type"] = new PdfName("XObject"),
            ["Subtype"] = new PdfName("Form"),
            ["BBox"] = new PdfArray([new PdfInteger(0), new PdfInteger(0), new PdfInteger(200), new PdfInteger(200)]),
        };
        if (resources is not null)
        {
            dictionary["Resources"] = resources;
        }

        if (group is not null)
        {
            dictionary["Group"] = group;
        }

        return document.AddObject(new PdfStream(dictionary, Encoding.ASCII.GetBytes(content)));
    }

    /// <summary>
    ///     Creates a form that draws another form, which draws another, for a number of levels, with CMYK in the innermost.
    /// </summary>
    /// <param name="document">The document.</param>
    /// <param name="levels">The number of forms.</param>
    /// <returns>The reference to the outermost form.</returns>
    internal static PdfObject FormChain(PdfDocument document, int levels)
    {
        var inner = Form(document, CmykFill);
        for (var level = 1; level < levels; level++)
        {
            inner = Form(document, "/Fm0 Do", new PdfDictionary { ["XObject"] = new PdfDictionary { ["Fm0"] = inner } });
        }

        return inner;
    }

    /// <summary>
    ///     Creates forms where each draws the next one several times, so that the number of executions of the innermost
    ///     grows exponentially.
    /// </summary>
    /// <param name="document">The document.</param>
    /// <param name="levels">The number of forms.</param>
    /// <param name="fan">How many times each form draws the next.</param>
    /// <returns>The reference to the outermost form.</returns>
    internal static PdfObject FanOut(PdfDocument document, int levels, int fan)
    {
        var inner = Form(document, GrayFill);
        for (var level = 1; level < levels; level++)
        {
            inner = Form(document, string.Concat(Enumerable.Repeat("/Fm0 Do ", fan)), new PdfDictionary { ["XObject"] = new PdfDictionary { ["Fm0"] = inner } });
        }

        return inner;
    }

    /// <summary>
    ///     Creates a tiling pattern stream from raw operators.
    /// </summary>
    /// <param name="document">The document.</param>
    /// <param name="content">The cell content.</param>
    /// <param name="paintType">The paint type: 1 colored, 2 uncolored.</param>
    /// <param name="resources">The resources of the cell, or null for an empty dictionary.</param>
    /// <returns>The reference to the pattern.</returns>
    internal static PdfObject Tile(PdfDocument document, string content, int paintType = 1, PdfDictionary? resources = null) =>
        document.AddObject(new PdfStream(
            new PdfDictionary
            {
                ["Type"] = new PdfName("Pattern"),
                ["PatternType"] = new PdfInteger(1),
                ["PaintType"] = new PdfInteger(paintType),
                ["TilingType"] = new PdfInteger(1),
                ["BBox"] = new PdfArray([new PdfInteger(0), new PdfInteger(0), new PdfInteger(8), new PdfInteger(8)]),
                ["XStep"] = new PdfInteger(8),
                ["YStep"] = new PdfInteger(8),
                ["Resources"] = resources ?? new PdfDictionary(),
            },
            Encoding.ASCII.GetBytes(content)));

    /// <summary>
    ///     Creates a Type 3 font with two glyph procedures, <c>a</c> (code 97) and <c>b</c> (code 98).
    /// </summary>
    /// <param name="document">The document.</param>
    /// <param name="procedureA">The content of the glyph <c>a</c>.</param>
    /// <param name="procedureB">The content of the glyph <c>b</c>.</param>
    /// <returns>The reference to the font.</returns>
    internal static PdfObject Type3Font(PdfDocument document, string procedureA, string procedureB) =>
        document.AddObject(new PdfDictionary
        {
            ["Type"] = new PdfName("Font"),
            ["Subtype"] = new PdfName("Type3"),
            ["FontBBox"] = new PdfArray([new PdfInteger(0), new PdfInteger(0), new PdfInteger(1000), new PdfInteger(1000)]),
            ["FontMatrix"] = new PdfArray([new PdfReal(0.001), new PdfInteger(0), new PdfInteger(0), new PdfReal(0.001), new PdfInteger(0), new PdfInteger(0)]),
            ["CharProcs"] = new PdfDictionary
            {
                ["a"] = document.AddObject(new PdfStream(new PdfDictionary(), Encoding.ASCII.GetBytes(procedureA))),
                ["b"] = document.AddObject(new PdfStream(new PdfDictionary(), Encoding.ASCII.GetBytes(procedureB))),
            },
            ["Encoding"] = new PdfDictionary { ["Type"] = new PdfName("Encoding"), ["Differences"] = new PdfArray([new PdfInteger(97), new PdfName("a"), new PdfName("b")]) },
            ["FirstChar"] = new PdfInteger(97),
            ["LastChar"] = new PdfInteger(98),
            ["Widths"] = new PdfArray([new PdfInteger(1000), new PdfInteger(1000)]),
            ["Resources"] = new PdfDictionary(),
        });

    /// <summary>
    ///     Creates a square annotation with an appearance dictionary.
    /// </summary>
    /// <param name="document">The document.</param>
    /// <param name="appearance">The <c>/AP</c> dictionary.</param>
    /// <param name="extra">More entries of the annotation, or null.</param>
    /// <returns>The reference to the annotation.</returns>
    internal static PdfObject Annotation(PdfDocument document, PdfDictionary appearance, PdfDictionary? extra = null)
    {
        var annotation = new PdfDictionary
        {
            ["Type"] = new PdfName("Annot"),
            ["Subtype"] = new PdfName("Square"),
            ["Rect"] = new PdfArray([new PdfInteger(72), new PdfInteger(600), new PdfInteger(172), new PdfInteger(650)]),
            ["F"] = new PdfInteger(4),
            ["AP"] = appearance,
        };
        foreach (var key in extra?.Keys ?? [])
        {
            annotation[key] = extra!.Get(key)!;
        }

        return document.AddObject(annotation);
    }

    /// <summary>
    ///     Makes the first page draw gray and carry annotations.
    /// </summary>
    /// <param name="document">The document.</param>
    /// <param name="annotations">The annotations.</param>
    internal static void SetAnnotations(PdfDocument document, params PdfObject[] annotations)
    {
        SetContent(document, GrayFill);
        document.Pages[0].Dictionary["Annots"] = new PdfArray(annotations);
    }

    /// <summary>
    ///     Builds a scenario about default color spaces.
    /// </summary>
    /// <param name="document">The document.</param>
    /// <param name="scenario">The name of the scenario.</param>
    internal static void ApplyDefault(PdfDocument document, string scenario)
    {
        PdfObject DefaultCmyk() => new PdfArray([new PdfName("ICCBased"), Profile(document, CmykProfile, 4)]);
        static PdfDictionary WithDefault(string key, PdfObject value) => new() { ["ColorSpace"] = new PdfDictionary { [key] = value } };
        switch (scenario)
        {
            case "page-default":
                SetContent(document, CmykFill, res => Sub(document, res, "ColorSpace")["DefaultCMYK"] = DefaultCmyk());
                break;
            case "page-default-calibrated":
                SetContent(document, CmykFill, res => Sub(document, res, "ColorSpace")["DefaultCMYK"] = new PdfArray([new PdfName("CalGray"), new PdfDictionary { ["WhitePoint"] = new PdfArray([new PdfReal(0.95), new PdfInteger(1), new PdfReal(1.09)]) }]));
                break;
            case "page-default-shading":
                SetContent(document, "/Sh0 sh", res =>
                {
                    Sub(document, res, "ColorSpace")["DefaultCMYK"] = DefaultCmyk();
                    Sub(document, res, "Shading")["Sh0"] = Shading("DeviceCMYK", 4);
                });
                break;
            case "page-default-image":
                SetContent(document, "q 50 0 0 50 72 600 cm /Im0 Do Q", res =>
                {
                    Sub(document, res, "ColorSpace")["DefaultCMYK"] = DefaultCmyk();
                    Sub(document, res, "XObject")["Im0"] = Image(document, new PdfName("DeviceCMYK"), 4);
                });
                break;
            case "page-default-group-color-space":
                SetContent(document, GrayFill, res => Sub(document, res, "ColorSpace")["DefaultCMYK"] = DefaultCmyk());
                document.Pages[0].Dictionary["Group"] = new PdfDictionary { ["S"] = new PdfName("Transparency"), ["CS"] = new PdfName("DeviceCMYK") };
                break;
            case "form-own-default":
                SetContent(document, "/Fm0 Do", res => Sub(document, res, "XObject")["Fm0"] = Form(document, CmykFill, WithDefault("DefaultCMYK", DefaultCmyk())));
                break;
            case "cell-own-default":
                SetContent(document, "/Pattern cs /P0 scn " + Rectangle, res => Sub(document, res, "Pattern")["P0"] = Tile(document, "0 0 0 1 k 0 0 4 4 re f", 1, WithDefault("DefaultCMYK", DefaultCmyk())));
                break;
            case "annotation-own-default":
                SetAnnotations(document, Annotation(document, new PdfDictionary { ["N"] = Form(document, CmykFill, WithDefault("DefaultCMYK", DefaultCmyk())) }));
                break;
            case "form-only-default-used-on-page":
                SetContent(document, "/Fm0 Do " + CmykFill, res => Sub(document, res, "XObject")["Fm0"] = Form(document, GrayFill, WithDefault("DefaultCMYK", DefaultCmyk())));
                break;
            case "page-default-form-with-own-resources":
                SetContent(document, "/Fm0 Do", res =>
                {
                    Sub(document, res, "ColorSpace")["DefaultCMYK"] = DefaultCmyk();
                    Sub(document, res, "XObject")["Fm0"] = Form(document, CmykFill, new PdfDictionary());
                });
                break;
            case "page-default-form-without-resources":
                SetContent(document, "/Fm0 Do", res =>
                {
                    Sub(document, res, "ColorSpace")["DefaultCMYK"] = DefaultCmyk();
                    Sub(document, res, "XObject")["Fm0"] = Form(document, CmykFill);
                });
                break;
            case "page-default-cell":
                SetContent(document, "/Pattern cs /P0 scn " + Rectangle, res =>
                {
                    Sub(document, res, "ColorSpace")["DefaultCMYK"] = DefaultCmyk();
                    Sub(document, res, "Pattern")["P0"] = Tile(document, "0 0 0 1 k 0 0 4 4 re f");
                });
                break;
            case "default-is-device-space":
                SetContent(document, CmykFill, res => Sub(document, res, "ColorSpace")["DefaultCMYK"] = new PdfName("DeviceCMYK"));
                break;
            case "default-is-device-n":
                SetContent(document, CmykFill, res => Sub(document, res, "ColorSpace")["DefaultCMYK"] =
                    new PdfArray([new PdfName("DeviceN"), new PdfArray([new PdfName("C"), new PdfName("M"), new PdfName("Y"), new PdfName("K")]), new PdfName("DeviceCMYK"), Function(4)]));
                break;
            case "default-is-separation":
                SetContent(document, CmykFill, res => Sub(document, res, "ColorSpace")["DefaultCMYK"] =
                    new PdfArray([new PdfName("Separation"), new PdfName("Black"), new PdfName("DeviceCMYK"), Function(4)]));
                break;
            case "default-rgb-under-cmyk-intent":
                SetContent(document, RgbFill, res => Sub(document, res, "ColorSpace")["DefaultRGB"] = new PdfArray([new PdfName("ICCBased"), Profile(document, RgbProfile, 3)]));
                break;
            case "default-rgb-does-not-serve-cmyk":
                SetContent(document, CmykFill, res => Sub(document, res, "ColorSpace")["DefaultRGB"] = new PdfArray([new PdfName("ICCBased"), Profile(document, RgbProfile, 3)]));
                break;
            default:
                throw new ArgumentOutOfRangeException(nameof(scenario), scenario, "Unknown scenario.");
        }
    }

    /// <summary>
    ///     Builds a scenario about the page rules of PDF/A-4: a page that draws CMYK or RGB, with an output intent or a
    ///     blending space of the page.
    /// </summary>
    /// <param name="document">The document.</param>
    /// <param name="scenario">The name of the scenario.</param>
    internal static void ApplyPart4Scenario(PdfDocument document, string scenario)
    {
        var page = document.Pages[0];
        static PdfDictionary Group(PdfObject space) => new() { ["S"] = new PdfName("Transparency"), ["CS"] = space };
        PdfObject IccGroup(string signature, int components) => new PdfArray([new PdfName("ICCBased"), Profile(document, signature, components)]);
        switch (scenario)
        {
            case "page-intent-cmyk-draws-cmyk":
                SetContent(document, CmykFill);
                PdfATestDocuments.SetOutputIntent(document, CmykProfile, page.Dictionary);
                break;
            case "page-intent-cmyk-draws-rgb":
                SetContent(document, RgbFill);
                PdfATestDocuments.SetOutputIntent(document, CmykProfile, page.Dictionary);
                break;
            case "page-intent-rgb-over-cmyk-document-draws-cmyk":
                SetContent(document, CmykFill);
                PdfATestDocuments.SetOutputIntent(document, CmykProfile);
                PdfATestDocuments.SetOutputIntent(document, RgbProfile, page.Dictionary);
                break;
            case "page-intent-rgb-over-cmyk-document-draws-rgb":
                SetContent(document, RgbFill);
                PdfATestDocuments.SetOutputIntent(document, CmykProfile);
                PdfATestDocuments.SetOutputIntent(document, RgbProfile, page.Dictionary);
                break;
            case "blending-icc-cmyk-draws-cmyk":
                SetContent(document, CmykFill);
                page.Dictionary["Group"] = Group(IccGroup(CmykProfile, 4));
                break;
            case "blending-icc-rgb-over-cmyk-intent-draws-rgb":
                SetContent(document, RgbFill);
                PdfATestDocuments.SetOutputIntent(document, CmykProfile);
                page.Dictionary["Group"] = Group(IccGroup(RgbProfile, 3));
                break;
            case "blending-cal-rgb-over-cmyk-intent-draws-rgb":
                SetContent(document, RgbFill);
                PdfATestDocuments.SetOutputIntent(document, CmykProfile);
                page.Dictionary["Group"] = Group(new PdfArray([new PdfName("CalRGB"), new PdfDictionary { ["WhitePoint"] = new PdfArray([new PdfReal(0.95), new PdfInteger(1), new PdfReal(1.09)]) }]));
                break;
            case "blending-device-cmyk-draws-cmyk":
                SetContent(document, CmykFill);
                page.Dictionary["Group"] = Group(new PdfName("DeviceCMYK"));
                break;
            case "blending-device-rgb-over-cmyk-intent-draws-rgb":
                SetContent(document, RgbFill);
                PdfATestDocuments.SetOutputIntent(document, CmykProfile);
                page.Dictionary["Group"] = Group(new PdfName("DeviceRGB"));
                break;
            case "form-blending-icc-cmyk-draws-cmyk":
                SetContent(document, "/Fm0 Do", res => Sub(document, res, "XObject")["Fm0"] = Form(document, CmykFill, null, Group(IccGroup(CmykProfile, 4))));
                break;
            case "page-blending-icc-cmyk-form-draws-cmyk":
                SetContent(document, "/Fm0 Do", res => Sub(document, res, "XObject")["Fm0"] = Form(document, CmykFill, new PdfDictionary()));
                page.Dictionary["Group"] = Group(IccGroup(CmykProfile, 4));
                break;
            default:
                throw new ArgumentOutOfRangeException(nameof(scenario), scenario, "Unknown scenario.");
        }
    }
}
