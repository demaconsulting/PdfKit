// Copyright (c) DEMA Consulting
// 
// Permission is hereby granted, free of charge, to any person obtaining a copy
// of this software and associated documentation files (the "Software"), to deal
// in the Software without restriction, including without limitation the rights
// to use, copy, modify, merge, publish, distribute, sublicense, and/or sell
// copies of the Software, and to permit persons to whom the Software is
// furnished to do so, subject to the following conditions:
// 
// The above copyright notice and this permission notice shall be included in all
// copies or substantial portions of the Software.
// 
// THE SOFTWARE IS PROVIDED "AS IS", WITHOUT WARRANTY OF ANY KIND, EXPRESS OR
// IMPLIED, INCLUDING BUT NOT LIMITED TO THE WARRANTIES OF MERCHANTABILITY,
// FITNESS FOR A PARTICULAR PURPOSE AND NONINFRINGEMENT. IN NO EVENT SHALL THE
// AUTHORS OR COPYRIGHT HOLDERS BE LIABLE FOR ANY CLAIM, DAMAGES OR OTHER
// LIABILITY, WHETHER IN AN ACTION OF CONTRACT, TORT OR OTHERWISE, ARISING FROM,
// OUT OF OR IN CONNECTION WITH THE SOFTWARE OR THE USE OR OTHER DEALINGS IN THE
// SOFTWARE.

namespace DemaConsulting.PdfKit.Samples;

/// <summary>
///     The paint samples: documents of PDF/A-3b, PDF/A-2b, and PDF/A-1b that are drawn with what
///     <see cref="PdfContentBuilder"/> paints beyond flat colors (soft masks, gradients, and tiling patterns), and the
///     negative control that PDF/A-1 rejects.
/// </summary>
/// <remarks>
///     Like the other samples, they are the untagged PDF/A-3 document that <see cref="PdfDocument.EnablePdfA"/> writes
///     (made for PDF 1.4 for PDF/A-1) with the paint added to the first page, so that veraPDF validates the structure
///     that the builder writes. PDF/A-2 and PDF/A-3 allow soft masks (also the one under a gradient with stop opacity)
///     and need no transparency group on the page, because the document has the sRGB output intent; PDF/A-1 forbids a
///     soft mask other than <c>/None</c>, so its compliant sample has opaque gradients and clears the mask only, and the
///     negative control sets masks. The gradients are in DeviceRGB and DeviceGray, which the sRGB output intent allows;
///     a DeviceCMYK gradient needs a CMYK output intent (rule 6.2.4.3), so the negative control for the device color
///     rule draws one under the sRGB intent. Tiling patterns are allowed in every part, so all samples have them.
/// </remarks>
internal static partial class SampleDocuments
{
    /// <summary>
    ///     Creates the PDF/A-3b paint sample: the untagged sample with luminosity and alpha soft masks, a cleared mask,
    ///     and gradients (also one with stop opacity).
    /// </summary>
    /// <returns>The bytes of the document.</returns>
    public static byte[] CreatePdfA3Paint() =>
        BuildUntagged(PdfAConformance.A3b, false, true, "PdfKit PDF/A-3b paint sample", document => DrawPaint(document, true));

    /// <summary>
    ///     Creates the PDF/A-2b paint sample: the paint of <see cref="CreatePdfA3Paint"/> in a PDF/A-2b document.
    /// </summary>
    /// <returns>The bytes of the document.</returns>
    public static byte[] CreatePdfA2Paint() =>
        SamplePdfARetargeting.Apply(
            BuildUntagged(PdfAConformance.A3b, false, false, "PdfKit PDF/A-2b paint sample", document => DrawPaint(document, true)),
            2,
            "B");

    /// <summary>
    ///     Creates the PDF/A-1b paint sample: only the paint that PDF/A-1 allows, which is opaque gradients and the
    ///     cleared soft mask (<c>/SMask /None</c>).
    /// </summary>
    /// <returns>The bytes of the document.</returns>
    public static byte[] CreatePdfA1Paint() =>
        BuildPdfA1("B", "PdfKit PDF/A-1b paint sample", document => DrawPaint(document, false), null, null);

    /// <summary>
    ///     Creates the negative control for the soft mask rule of PDF/A-1 with builder-written masks: a graphics state
    ///     whose soft mask is a luminosity mask (veraPDF rule 6.4 test 1).
    /// </summary>
    /// <returns>The bytes of the document.</returns>
    public static byte[] CreatePdfA1WithPaintSoftMask() =>
        BuildPdfA1("B", "PdfKit PDF/A-1b negative control: paint soft mask", document => DrawPaint(document, true), null, null);

    /// <summary>
    ///     Creates the negative control for the device color rule: an axial gradient in DeviceCMYK, painted with
    ///     <c>sh</c> and used as a fill color, in a document whose output intent is the sRGB profile (veraPDF rule
    ///     6.2.4.3 test 3; <see cref="PdfAChecker"/> reports <see cref="PdfAIssueKind.DeviceColorSpace"/>).
    /// </summary>
    /// <returns>The bytes of the document.</returns>
    public static byte[] CreatePdfA3WithPaintCmykShading() =>
        BuildUntagged(PdfAConformance.A3b, false, true, "PdfKit PDF/A-3b negative control: CMYK shading", DrawCmykShading);

    /// <summary>
    ///     Draws the CMYK gradients of the negative control on the first page: nothing else breaks a rule, so the
    ///     device color rule is the only one that fails.
    /// </summary>
    /// <param name="document">The document.</param>
    private static void DrawCmykShading(PdfDocument document)
    {
        var content = document.Pages[0].BeginContent();
        var cyan = PdfColor.FromCmyk(1, 0.1, 0, 0.05);
        var magenta = PdfColor.FromCmyk(0.05, 0.9, 0.1, 0);
        var axial = PdfShading.Axial((72, 0), (272, 0), [new PdfGradientStop(0, cyan), new PdfGradientStop(1, magenta)]);

        // The gradient fills the clipping path (the sh operator)
        content.SaveState().Rectangle(72, 440, 200, 80).Clip().EndPath().PaintShading(axial).RestoreState();

        // The gradient as the fill color (a shading pattern)
        content.SaveState().SetFillShading(axial).Rectangle(72, 340, 200, 80).Fill().RestoreState();
        content.Finish();
    }

    /// <summary>
    ///     Draws the paint of the samples on the first page, below the images.
    /// </summary>
    /// <param name="document">The document.</param>
    /// <param name="softMasks">Whether the page is drawn with soft masks (false: only a cleared mask).</param>
    private static void DrawPaint(PdfDocument document, bool softMasks)
    {
        var content = document.Pages[0].BeginContent();
        var blue = PdfColor.FromRgb(0, 0.3, 0.7);
        var dark = PdfColor.FromRgb(0.1, 0.1, 0.1);
        if (softMasks)
        {
            // A luminosity mask whose group paints a white-to-black staircase: the fill fades out to the right
            var fade = PdfSoftMaskDefinition.Luminosity(
                PdfRectangle.FromSize(72, 440, 200, 80),
                group =>
                {
                    for (var step = 0; step < 10; step++)
                    {
                        group.SetFillColor(PdfColor.FromGray(1 - (step / 9.0))).Rectangle(72 + (step * 20), 440, 20, 80).Fill();
                    }
                });
            content.SaveState()
                .SetGraphicsState(new PdfExtGState { SoftMask = fade })
                .SetFillColor(blue).Rectangle(72, 440, 200, 80).Fill()
                .RestoreState();

            // An alpha mask whose group paints a circle: only the circle of the fill shows
            var circle = PdfSoftMaskDefinition.Alpha(
                PdfRectangle.FromSize(300, 440, 200, 80),
                group => group.SetFillColor(dark).Circle(400, 480, 38).Fill());
            content.SaveState()
                .SetGraphicsState(new PdfExtGState { SoftMask = circle })
                .SetFillColor(blue).Rectangle(300, 440, 200, 80).Fill()
                .RestoreState();

            // A luminosity mask in DeviceRGB with a white backdrop: everything outside the group's shape shows
            var hole = PdfSoftMaskDefinition.Luminosity(
                PdfRectangle.FromSize(72, 340, 200, 80),
                group => group.SetFillColor(PdfColor.FromRgb(0, 0, 0)).Rectangle(122, 360, 100, 40).Fill(),
                new PdfSoftMaskOptions { ColorSpace = PdfDeviceColorSpace.DeviceRgb, Backdrop = PdfColor.FromRgb(1, 1, 1) });
            content.SaveState()
                .SetGraphicsState(new PdfExtGState { SoftMask = hole })
                .SetFillColor(blue).Rectangle(72, 340, 200, 80).Fill()
                .RestoreState();
        }

        // A mask that is cleared again: the second rectangle is drawn without it (the only mask PDF/A-1 allows)
        var clear = new PdfExtGState { SoftMask = PdfSoftMaskDefinition.None };
        content.SaveState()
            .SetGraphicsState(clear)
            .SetFillColor(dark).Rectangle(300, 340, 200, 80).Fill()
            .RestoreState();
        DrawGradients(content, softMasks);
        DrawPatterns(content);
        content.Finish();
    }

    /// <summary>
    ///     Draws the tiling patterns of the samples at the bottom of the page: a diagonal hatch as fill and stroke
    ///     color, and dots that are filled with a radial gradient inside the cell, scaled by the pattern matrix.
    /// </summary>
    /// <param name="content">The content of the first page.</param>
    private static void DrawPatterns(PdfContentBuilder content)
    {
        // A hatch: a diagonal line in an 8 by 8 cell, used for the fill and, as a thick line, for the outline
        var hatch = PdfTilingPattern.Colored(
            PdfRectangle.FromSize(0, 0, 8, 8),
            cell => cell.SetStrokeColor(PdfColor.FromRgb(0.1, 0.3, 0.6)).SetLineWidth(1).MoveTo(0, 0).LineTo(8, 8).Stroke());
        content.SaveState()
            .SetFillPattern(hatch)
            .SetStrokePattern(hatch)
            .SetLineWidth(8)
            .Rectangle(80, 48, 112, 54)
            .FillAndStroke()
            .RestoreState();

        // Dots with a gradient inside the cell (a nested shading), spaced wider than the cell and turned by the matrix
        var sphere = PdfShading.Radial(
            (4, 8),
            0,
            (5, 7),
            5,
            [new PdfGradientStop(0, PdfColor.FromRgb(1, 1, 0.8)), new PdfGradientStop(1, PdfColor.FromRgb(0.7, 0.2, 0.1))]);
        var dots = PdfTilingPattern.Colored(
            PdfRectangle.FromSize(0, 0, 12, 12),
            cell => cell.SaveState().Circle(6, 6, 5).Clip().EndPath().PaintShading(sphere).RestoreState(),
            new PdfTilingPatternOptions { XStep = 14, YStep = 14, Matrix = PdfMatrix.Rotation(15) });
        content.SaveState()
            .SetFillPattern(dots, PdfMatrix.Translation(40, 0))
            .Rectangle(230, 40, 150, 70)
            .Fill()
            .RestoreState();
    }

    /// <summary>
    ///     Draws the gradients of the samples below the soft masks: an axial gradient of two stops, a radial gradient
    ///     of three stops, a gray gradient, a shading as fill and stroke color, and, with soft masks, a gradient whose
    ///     stop opacity fades out (a stop opacity below 1 needs a soft mask, which PDF/A-1 forbids).
    /// </summary>
    /// <param name="content">The content of the first page.</param>
    /// <param name="stopOpacity">Whether the gradient with stop opacity is drawn.</param>
    private static void DrawGradients(PdfContentBuilder content, bool stopOpacity)
    {
        var red = PdfColor.FromRgb(0.85, 0.1, 0.1);
        var blue = PdfColor.FromRgb(0.1, 0.2, 0.8);

        // An axial gradient of two stops, clipped to a rectangle (the gradient fills the clipping path)
        var axial = PdfShading.Axial((72, 0), (272, 0), [new PdfGradientStop(0, red), new PdfGradientStop(1, blue)]);
        content.SaveState().Rectangle(72, 240, 200, 80).Clip().EndPath().PaintShading(axial).RestoreState();

        // A radial gradient of three stops with a focal point left of the center, clipped to a circle
        var radial = PdfShading.Radial(
            (385, 280),
            0,
            (400, 280),
            40,
            [
                new PdfGradientStop(0, PdfColor.FromRgb(1, 0.95, 0.5)),
                new PdfGradientStop(0.6, PdfColor.FromRgb(0.95, 0.5, 0.1)),
                new PdfGradientStop(1, PdfColor.FromRgb(0.4, 0.05, 0.05)),
            ]);
        content.SaveState().Circle(400, 280, 40).Clip().EndPath().PaintShading(radial).RestoreState();

        // A gray gradient along the vertical axis that does not extend, so only the part between the ends is painted
        var gray = PdfShading.Axial(
            (0, 130),
            (0, 220),
            [new PdfGradientStop(0, PdfColor.FromGray(0.1)), new PdfGradientStop(1, PdfColor.FromGray(0.95))],
            new PdfShadingOptions { ExtendStart = false, ExtendEnd = false });
        content.SaveState().Rectangle(72, 130, 80, 90).Clip().EndPath().PaintShading(gray).RestoreState();

        // A shading as the fill color (placed over the rectangle by its matrix) and as the stroke color
        var unit = PdfShading.Axial((0, 0), (1, 0), [new PdfGradientStop(0, PdfColor.FromRgb(0.1, 0.6, 0.3)), new PdfGradientStop(1, PdfColor.FromRgb(0.9, 0.9, 0.2))]);
        content.SaveState()
            .SetFillShading(unit, new PdfMatrix(100, 0, 0, 90, 180, 130))
            .SetStrokeShading(axial)
            .SetLineWidth(6)
            .Rectangle(183, 133, 94, 84)
            .FillAndStroke()
            .RestoreState();

        // A gradient that fades out: a stop opacity is painted through a soft mask that PdfKit derives from it
        if (stopOpacity)
        {
            var fade = PdfShading.Axial((330, 0), (500, 0), [new PdfGradientStop(0, red), new PdfGradientStop(1, red, 0)]);
            content.SaveState()
                .SetFillColor(PdfColor.FromRgb(0.1, 0.1, 0.1))
                .Rectangle(330, 130, 170, 90)
                .Fill()
                .Rectangle(330, 130, 170, 90)
                .Clip()
                .EndPath()
                .PaintShading(fade)
                .RestoreState();
        }
    }
}
