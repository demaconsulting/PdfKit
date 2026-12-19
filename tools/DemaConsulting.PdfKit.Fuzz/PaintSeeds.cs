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

using System.Text;
using DemaConsulting.PdfKit.Objects;

namespace DemaConsulting.PdfKit.Fuzz;

/// <summary>
///     Builds the seeds of the paint and hidden-text paths: a document drawn with soft masks, gradients, tiling
///     patterns, blend modes, and text that is hidden in several ways, and raw content streams that use the resources
///     of that document by name.
/// </summary>
internal static class PaintSeeds
{
    /// <summary>The resource names that <see cref="AddResources"/> adds, which the raw content seeds use.</summary>
    private static readonly string[] ExtraStates = ["GzBmArray", "GzMultiply", "GzDifference", "GzAlphaZero", "GzStrokeAlpha", "GzSoftBad", "GzSoftNone", "GzBadBm"];

    /// <summary>
    ///     Builds the document: the rich seed document, with paint and hidden text appended to the first page and
    ///     extra graphics states and a font added to its resources.
    /// </summary>
    /// <returns>The document.</returns>
    public static PdfDocument Document()
    {
        var document = SeedDocuments.Rich(null, null);
        var content = document.Pages[0].BeginContent();
        DrawPaint(content);
        DrawHiddenText(content);
        content.Finish();
        AddResources(document, document.Pages[0]);
        return document;
    }

    /// <summary>
    ///     Builds the saved document, without stream compression, so that mutations reach the content.
    /// </summary>
    /// <returns>The bytes.</returns>
    public static byte[] Bytes() => SeedDocuments.Save(Document(), new PdfSaveOptions { CompressStreams = false });

    /// <summary>
    ///     Builds raw content streams that use the resources of the document by name.
    /// </summary>
    /// <param name="document">The document, read for the names of its graphics states, shadings, and patterns.</param>
    /// <returns>The content streams.</returns>
    public static IEnumerable<byte[]> Contents(PdfDocument document)
    {
        var resources = document.Pages[0].Resources;
        var states = ExtraStates.Concat(NamesOf(document, resources, "ExtGState")).Distinct().ToList();
        var shadings = NamesOf(document, resources, "Shading").ToList();
        var patterns = NamesOf(document, resources, "Pattern").ToList();
        const string text = "BT /FZ 12 Tf 72 600 Td (Hidden words) Tj ET";
        foreach (var state in states)
        {
            yield return Encoding.ASCII.GetBytes($"0.5 g 50 560 200 60 re f q /{state} gs 1 g 60 570 100 30 re f 1 g {text} Q 0 g {text}");
            yield return Encoding.ASCII.GetBytes($"1 1 1 rg 0 0 612 792 re f q /{state} gs 1 1 1 rg {text} Q q /{state} gs 0 0 0 rg 80 Tz {text} Q");
        }

        foreach (var shading in shadings)
        {
            yield return Encoding.ASCII.GetBytes($"q 0 0 612 792 re W n /{shading} sh Q 0.9 g {text} q 100 0 0 100 0 0 cm /{shading} sh Q");
        }

        foreach (var pattern in patterns)
        {
            yield return Encoding.ASCII.GetBytes($"/Pattern cs /{pattern} scn 50 500 300 200 re f /Pattern CS /{pattern} SCN 10 w 50 500 300 200 re S {text}");
            yield return Encoding.ASCII.GetBytes($"/Pattern cs 0.2 0.4 0.6 /{pattern} scn BT /FZ 40 Tf 72 400 Td (Painted by a pattern) Tj ET");
        }

        yield return Encoding.ASCII.GetBytes("1 1 1 rg 0 0 612 792 re f 1 1 1 rg 1 Tr BT /FZ 12 Tf 10 Tz 72 700 Td (squeezed) Tj 0.001 Tz (tiny) Tj -50 Tz (negative) Tj 0 Tz (zero) Tj ET");
        yield return Encoding.ASCII.GetBytes("0 g 0 w 72 600 m 300 600 l S 0.0001 w 72 610 m 300 610 l S BT /FZ 12 Tf 72 604 Td (under a hairline) Tj ET");
        yield return Encoding.ASCII.GetBytes("BT /FZ 12 Tf 72 700 Td (covered) Tj ET 0.5 g 0 0 612 792 re f 1 0 0 rg 60 690 200 40 re f");
        yield return Encoding.ASCII.GetBytes("q 100 0 0 100 50 50 cm /Im1 Do Q BT /FZ 12 Tf 60 60 Td (over an image) Tj ET q /GzMultiply gs 100 0 0 100 50 50 cm /Im1 Do Q");
        yield return Encoding.ASCII.GetBytes("/Fm1 Do q /GzDifference gs /Fm1 Do Q BT /FZ 12 Tf 210 410 Td (over a form) Tj ET");
    }

    private static IEnumerable<string> NamesOf(PdfDocument document, PdfDictionary resources, string category) =>
        document.Resolve(resources.Get(category)) is PdfDictionary dictionary
            ? dictionary.Keys.Select(k => k.Value).ToList()
            : [];

    private static void DrawPaint(PdfContentBuilder content)
    {
        var blue = PdfColor.FromRgb(0, 0.3, 0.7);
        var fade = PdfSoftMaskDefinition.Luminosity(
            PdfRectangle.FromSize(72, 440, 200, 80),
            group => group.SetFillColor(PdfColor.FromGray(0.5)).Rectangle(72, 440, 100, 80).Fill());
        content.SaveState().SetGraphicsState(new PdfExtGState { SoftMask = fade }).SetFillColor(blue).Rectangle(72, 440, 200, 80).Fill().RestoreState();
        var circle = PdfSoftMaskDefinition.Alpha(PdfRectangle.FromSize(300, 440, 200, 80), group => group.SetFillColor(PdfColor.FromGray(0.1)).Circle(400, 480, 38).Fill());
        content.SaveState().SetGraphicsState(new PdfExtGState { SoftMask = circle, FillAlpha = 0.5, StrokeAlpha = 0.25 }).SetFillColor(blue).Rectangle(300, 440, 200, 80).Fill().RestoreState();
        content.SaveState().SetGraphicsState(new PdfExtGState { SoftMask = PdfSoftMaskDefinition.None }).Rectangle(10, 10, 20, 20).Fill().RestoreState();

        var red = PdfColor.FromRgb(0.85, 0.1, 0.1);
        var axial = PdfShading.Axial((72, 0), (272, 0), [new PdfGradientStop(0, red), new PdfGradientStop(1, blue)]);
        content.SaveState().Rectangle(72, 240, 200, 80).Clip().EndPath().PaintShading(axial).RestoreState();
        var radial = PdfShading.Radial((385, 280), 0, (400, 280), 40, [new PdfGradientStop(0, PdfColor.FromRgb(1, 0.95, 0.5)), new PdfGradientStop(1, PdfColor.FromRgb(0.4, 0.05, 0.05))]);
        content.SaveState().Circle(400, 280, 40).Clip().EndPath().PaintShading(radial).RestoreState();
        var fadeOut = PdfShading.Axial((330, 0), (500, 0), [new PdfGradientStop(0, red), new PdfGradientStop(1, red, 0)]);
        content.SaveState().Rectangle(330, 130, 170, 90).Clip().EndPath().PaintShading(fadeOut).RestoreState();
        var unit = PdfShading.Axial((0, 0), (1, 0), [new PdfGradientStop(0, PdfColor.FromGray(0.9)), new PdfGradientStop(1, PdfColor.FromGray(0.1))]);
        content.SaveState().SetFillShading(unit, new PdfMatrix(100, 0, 0, 90, 180, 130)).SetStrokeShading(axial).SetLineWidth(6).Rectangle(183, 133, 94, 84).FillAndStroke().RestoreState();

        var hatch = PdfTilingPattern.Colored(
            PdfRectangle.FromSize(0, 0, 8, 8),
            cell => cell.SetStrokeColor(PdfColor.FromRgb(0.1, 0.3, 0.6)).SetLineWidth(1).MoveTo(0, 0).LineTo(8, 8).Stroke());
        content.SaveState().SetFillPattern(hatch).SetStrokePattern(hatch).SetLineWidth(8).Rectangle(80, 48, 112, 54).FillAndStroke().RestoreState();
        var dots = PdfTilingPattern.Colored(
            PdfRectangle.FromSize(0, 0, 12, 12),
            cell => cell.SaveState().Circle(6, 6, 5).Clip().EndPath().PaintShading(radial).RestoreState(),
            new PdfTilingPatternOptions { XStep = 14, YStep = 14, Matrix = PdfMatrix.Rotation(15) });
        content.SaveState().SetFillPattern(dots, PdfMatrix.Translation(40, 0)).Rectangle(230, 40, 150, 70).Fill().RestoreState();

        foreach (var mode in new[] { PdfBlendMode.Multiply, PdfBlendMode.Screen, PdfBlendMode.Difference, PdfBlendMode.Hue, PdfBlendMode.Luminosity, PdfBlendMode.ColorDodge })
        {
            content.SaveState().SetGraphicsState(new PdfExtGState { BlendMode = mode }).SetFillColor(PdfColor.FromRgb(0.9, 0.9, 0.2)).Rectangle(300, 20, 40, 40).Fill().RestoreState();
        }
    }

    private static void DrawHiddenText(PdfContentBuilder content)
    {
        var font = PdfStandardFont.Helvetica;

        // White on white, then text under a later rectangle, then squeezed, invisible, and transparent text
        content.SaveState().SetFillColor(PdfColor.FromRgb(1, 1, 1)).BeginText().SetFont(font, 12).MoveText(300, 760).ShowText("white on white").EndText().RestoreState();
        content.BeginText().SetFont(font, 12).MoveText(300, 740).ShowText("covered later").EndText();
        content.SaveState().SetFillColor(PdfColor.FromGray(0.5)).Rectangle(295, 735, 120, 20).Fill().RestoreState();
        content.BeginText().SetFont(font, 12).SetHorizontalScaling(0.01).MoveText(300, 720).ShowText("squeezed by Tz").SetHorizontalScaling(100).EndText();
        content.BeginText().SetFont(font, 12).SetTextRenderingMode(PdfTextRenderingMode.Invisible).MoveText(300, 700).ShowText("invisible").EndText();
        content.SaveState().SetGraphicsState(new PdfExtGState { FillAlpha = 0 }).BeginText().SetFont(font, 12).MoveText(300, 680).ShowText("transparent").EndText().RestoreState();
        content.SaveState().SetGraphicsState(new PdfExtGState { BlendMode = PdfBlendMode.Multiply }).SetFillColor(PdfColor.FromRgb(1, 1, 1)).BeginText().SetFont(font, 12).MoveText(300, 660).ShowText("white multiply").EndText().RestoreState();
        content.SaveState().SetFillColor(PdfColor.FromRgb(0.5, 0.5, 0.5)).Rectangle(300, 600, 100, 40).Fill().SetFillColor(PdfColor.FromRgb(0.5, 0.5, 0.5)).BeginText().SetFont(font, 10).MoveText(305, 610).ShowText("same gray").EndText().RestoreState();
    }

    private static void AddResources(PdfDocument document, PdfPage page)
    {
        var resources = page.Resources;
        var states = document.Resolve(resources.Get("ExtGState")) as PdfDictionary;
        if (states == null && !resources.ContainsKey("ExtGState"))
        {
            states = new PdfDictionary();
            resources.Add("ExtGState", states);
        }

        states?.Add("GzBmArray", new PdfDictionary { ["BM"] = new PdfArray([new PdfName("Unknown"), new PdfName("Multiply"), new PdfName("Normal")]) });
        states?.Add("GzMultiply", new PdfDictionary { ["BM"] = new PdfName("Multiply"), ["ca"] = new PdfReal(0.6) });
        states?.Add("GzDifference", new PdfDictionary { ["BM"] = new PdfName("Difference"), ["CA"] = new PdfReal(0.4) });
        states?.Add("GzAlphaZero", new PdfDictionary { ["ca"] = new PdfInteger(0), ["CA"] = new PdfInteger(0) });
        states?.Add("GzStrokeAlpha", new PdfDictionary { ["CA"] = new PdfReal(0.3), ["AIS"] = PdfBoolean.True });
        states?.Add("GzSoftBad", new PdfDictionary { ["SMask"] = new PdfDictionary { ["S"] = new PdfName("Luminosity"), ["G"] = new PdfInteger(7), ["BC"] = new PdfArray([new PdfReal(1)]) } });
        states?.Add("GzSoftNone", new PdfDictionary { ["SMask"] = new PdfName("None") });
        states?.Add("GzBadBm", new PdfDictionary { ["BM"] = new PdfInteger(3) });

        var fonts = document.Resolve(resources.Get("Font")) as PdfDictionary;
        if (fonts == null && !resources.ContainsKey("Font"))
        {
            fonts = new PdfDictionary();
            resources.Add("Font", fonts);
        }

        fonts?.Add("FZ", new PdfDictionary { ["Type"] = new PdfName("Font"), ["Subtype"] = new PdfName("Type1"), ["BaseFont"] = new PdfName("Helvetica") });
    }
}
