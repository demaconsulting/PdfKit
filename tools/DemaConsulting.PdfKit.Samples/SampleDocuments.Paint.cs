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
///     <see cref="PdfContentBuilder"/> paints beyond flat colors (soft masks today), and the negative control that
///     PDF/A-1 rejects.
/// </summary>
/// <remarks>
///     Like the other samples, they are the untagged PDF/A-3 document that <see cref="PdfDocument.EnablePdfA"/> writes
///     (made for PDF 1.4 for PDF/A-1) with the paint added to the first page, so that veraPDF validates the structure
///     that the builder writes. PDF/A-2 and PDF/A-3 allow soft masks and need no transparency group on the page,
///     because the document has the sRGB output intent; PDF/A-1 forbids a soft mask other than <c>/None</c>, so its
///     compliant sample clears the mask only and the negative control sets one.
/// </remarks>
internal static partial class SampleDocuments
{
    /// <summary>
    ///     Creates the PDF/A-3b paint sample: the untagged sample with luminosity and alpha soft masks and a cleared mask.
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
    ///     Creates the PDF/A-1b paint sample: only the paint that PDF/A-1 allows, which is the cleared soft mask
    ///     (<c>/SMask /None</c>).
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
        content.Finish();
    }
}
