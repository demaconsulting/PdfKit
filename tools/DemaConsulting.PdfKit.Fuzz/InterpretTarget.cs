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
using DemaConsulting.PdfKit.Layout;

namespace DemaConsulting.PdfKit.Fuzz;

/// <summary>
///     A device that records what the interpreter reports and reads the lazily computed members of the first few
///     events of each kind.
/// </summary>
internal sealed class ProbeDevice : PdfContentDevice
{
    private int _glyphs;
    private int _paths;
    private int _images;
    private int _clips;
    private int _scopes;

    /// <summary>Gets the number of events received.</summary>
    public long Events { get; private set; }

    /// <inheritdoc />
    public override void ShowGlyph(in PdfGlyphEvent e)
    {
        Events++;
        if (_glyphs++ < 3)
        {
            Touch.All(e, "glyph event", allowPdf: false, budget: 60);
        }
    }

    /// <inheritdoc />
    public override void PaintPath(in PdfPathEvent e)
    {
        Events++;
        if (_paths++ < 3)
        {
            Touch.All(e, "path event", allowPdf: false, budget: 60);
        }
    }

    /// <inheritdoc />
    public override void PaintImage(in PdfImageEvent e)
    {
        Events++;
        if (_images++ < 3)
        {
            Touch.All(e, "image event", allowPdf: false, budget: 60);
        }
    }

    /// <inheritdoc />
    public override void Clip(in PdfClipEvent e)
    {
        Events++;
        if (_clips++ < 3)
        {
            Touch.All(e, "clip event", allowPdf: false, budget: 60);
        }
    }

    /// <inheritdoc />
    public override void BeginContent(in PdfContentScopeEvent e)
    {
        Events++;
        if (_scopes++ < 3)
        {
            Touch.All(e, "scope event", allowPdf: false, budget: 40);
        }
    }

    /// <inheritdoc />
    public override void PaintShading(in PdfShadingEvent e)
    {
        Events++;
        Touch.All(e, "shading event", allowPdf: false, budget: 60);
    }

    /// <inheritdoc />
    public override void BeginMarkedContent(in PdfMarkedContentEvent e) => Events++;

    /// <inheritdoc />
    public override void SaveState(in PdfStateEvent e) => Events++;

    /// <inheritdoc />
    public override void RestoreState(in PdfStateEvent e) => Events++;
}

/// <summary>
///     Target 6: the content-stream interpreter (with its budgets), text and image extraction, layout analysis of the
///     result, and the PDF/A and PDF/UA checkers, over fuzzed pages.
/// </summary>
/// <remarks>
///     An input that starts with <c>%PDF</c> is a whole file. Any other input is a content stream that replaces the
///     content of the first page of a generated document that has fonts, images, forms, and annotations.
/// </remarks>
internal sealed class InterpretTarget : FuzzTarget
{
    // The host has soft masks, gradients, patterns, blend-mode states, and hidden text, so that content streams reach the
    // paint tracker, the backdrop, and the definite and undetermined classification of hidden text
    private static readonly Lazy<byte[]> Host = new(PaintSeeds.Bytes);

    /// <inheritdoc />
    public override string Name => "interpret";

    /// <inheritdoc />
    public override string Description => "Content parser/interpreter with budgets, text and image extraction, Layout, PDF/A and PDF/UA checkers";

    /// <inheritdoc />
    public override bool PdfAware => true;

    /// <inheritdoc />
    /// <remarks>
    ///     Layout analysis takes about 30 microseconds per letter (up to its limit of 250,000 letters per page, a few
    ///     seconds), so larger inputs only find that documented, bounded cost.
    /// </remarks>
    public override int MaxInputBytes => 64 * 1024;

    /// <inheritdoc />
    public override IReadOnlyList<byte[]> Tokens => ContentTokens;

    internal static IReadOnlyList<byte[]> ContentTokens { get; } = new[]
    {
        "q", "Q", "cm", "BT", "ET", "Tf", "Td", "TD", "Tm", "T*", "Tj", "TJ", "'", "\"", "Tc", "Tw", "Tz", "TL", "Tr", "Ts",
        "m", "l", "c", "v", "y", "h", "re", "f", "F", "f*", "B", "B*", "b", "b*", "S", "s", "n", "W", "W*", "sh", "Do",
        "gs", "BI", "ID", "EI", "/W 2 /H 2 /BPC 8 /CS /G", "BDC", "BMC", "EMC", "MP", "DP", "d0", "d1", "cs", "CS", "sc",
        "SC", "scn", "SCN", "g", "G", "rg", "RG", "k", "K", "ri", "i", "j", "J", "M", "w", "d", "BX", "EX", "/F1", "/Im1",
        "/Fm1", "/GS1", "/OC", "/Artifact", "/Span", "<< /MCID 0 >>", "(text)", "<0041>", "[(A) -100 (B)]", "1e30", "-1e30",
        "0 0 0 0 0 0 cm", "1000000 0 0 1000000 0 0 cm", "0 0 0 0 0 0 Tm", "/FZ", "/GzBmArray", "/GzMultiply", "/GzDifference",
        "/GzAlphaZero", "/GzSoftBad", "/GzSoftNone", "/GzBadBm", "/Pattern cs", "/Pattern CS", "/Sh1", "/P1", "0.001 Tz",
        "-100 Tz", "0 Tz", "1e-9 w", "0 w", "1 1 1 rg", "0 0 0 rg", "0.5 g", "3 Tr", "7 Tr", "0 0 612 792 re f",
    }.Select(Encoding.Latin1.GetBytes).ToArray();

    /// <inheritdoc />
    public override IEnumerable<byte[]> Seeds(SeedContext context)
    {
        // Raw content streams: the content of the generated pages and of the fixtures.
        var sources = new List<byte[]> { Host.Value };
        sources.AddRange(SeedDocuments.Documents(context, includeEncrypted: false));
        sources.AddRange(context.Fixtures("*.pdf").Where(f => f.Length < 100_000));
        foreach (var pdf in sources)
        {
            if (pdf.Length < 60_000)
            {
                yield return pdf;
            }

            foreach (var content in PageContents(pdf))
            {
                yield return content;
            }
        }

        yield return Encoding.ASCII.GetBytes("q 1 0 0 1 10 10 cm BT /F1 12 Tf 72 700 Td (Hello) Tj [(A) -120 (B)] TJ ET Q 10 10 m 50 50 l 90 10 80 80 h f* /Im1 Do /Fm1 Do BI /W 2 /H 2 /BPC 8 /CS /G ID abcd EI");
        yield return Encoding.ASCII.GetBytes("/OC /MC0 BDC q 0 0 100 100 re W n /GS1 gs 0.5 g 0 0 50 50 re f Q EMC /Artifact BMC 1 0 0 RG 5 w 10 10 m 20 20 l S EMC BT /F1 1 Tf 0 Tr (x) Tj 3 Tr (y) Tj ET");

        // Content that uses the soft masks, gradients, patterns, blend modes, and hidden text of the host by name
        using var host = PdfDocument.Open(Host.Value);
        foreach (var content in PaintSeeds.Contents(host))
        {
            yield return content;
        }
    }

    /// <inheritdoc />
    public override void Run(byte[] input)
    {
        var isPdf = input.Length > 4 && input.AsSpan(0, 4).SequenceEqual("%PDF"u8);
        var bytes = isPdf ? input : Host.Value;
        var document = Guard.Strict("open", () => PdfDocument.Open(bytes));
        if (document == null)
        {
            return;
        }

        using (document)
        {
            var pages = Guard.Strict("Pages", () => document.Pages.Take(3).ToList());
            if (pages == null)
            {
                return;
            }

            if (!isPdf && pages.Count > 0)
            {
                Guard.Strict("SetContent", () => pages[0].SetContent(input));
            }

            var variant = input.Length > 0 ? input[^1] % 5 : 0;

            // A content stream only changes the first page, so the others of the host are not run again
            foreach (var page in isPdf ? pages : pages.Take(1))
            {
                RunPage(page, variant);
            }

            // Layout analysis and the checkers cost far more than everything above, so one input in eight runs them
            if (pages.Count > 0 && input.Length > 1 && input[^2] % 8 == 0)
            {
                Layout(document, variant);
                Checkers(document);
            }
        }
    }

    internal static IEnumerable<byte[]> PageContents(byte[] pdf)
    {
        var contents = new List<byte[]>();
        try
        {
            using var document = PdfDocument.Open(pdf, SeedDocuments.UserPassword);
            foreach (var page in document.Pages.Take(3))
            {
                contents.Add(page.GetContentData());
            }
        }
        catch (PdfException)
        {
            // A fixture that cannot be read yields no content seeds.
        }

        return contents.Where(c => c.Length is > 0 and < 60_000);
    }

    private static void RunPage(PdfPage page, int variant)
    {
        Guard.Strict("GetContentData", () => page.GetContentData());
        Guard.Strict("ReadContentOperations", () => page.ReadContentOperations());
        var content = Guard.Strict("GetContentData", () => page.GetContentData());
        if (content != null)
        {
            Guard.Tolerant("ParseWithIssues", () => PdfContentParser.ParseWithIssues(content));
            Guard.Tolerant("Parse", () => PdfContentParser.Parse(content));
        }

        var options = variant switch
        {
            1 => new PdfInterpreterOptions { MaxOperations = 200, MaxGlyphs = 50, MaxPathSegments = 100, MaxImages = 2, MaxShadings = 1, MaxIssues = 5, MaxFormDepth = 2, MaxStateDepth = 4, MaxContentValues = 2000, MaxContentBytes = 4096, MaxType3Depth = 1 },
            2 => new PdfInterpreterOptions { ReportOperations = true, InterpretType3Glyphs = true, SkipInvisibleText = true, SkipHiddenOptionalContent = true },
            _ => new PdfInterpreterOptions(),
        };
        var device = new ProbeDevice();
        Guard.Tolerant("Interpreter.Run", () => new PdfContentInterpreter(device, options).Run(page));
        var textOptions = variant switch
        {
            1 => new PdfTextExtractionOptions { HiddenText = PdfHiddenTextHandling.Mark, MinimumContrast = 2, MinimumVisibleFontSize = 6, MaxTextLength = 5000 },
            3 => new PdfTextExtractionOptions { HiddenText = PdfHiddenTextHandling.Exclude, MinimumContrast = 1.01, MinimumVisibleFontSize = 0 },
            4 => new PdfTextExtractionOptions { HiddenText = PdfHiddenTextHandling.Mark, MinimumContrast = 1, IncludeInvisibleText = false },
            _ => null,
        };
        var pageText = Guard.Tolerant("PdfTextExtractor.Extract", () => PdfTextExtractor.Extract(page, textOptions));
        Touch.All(pageText, "page-text", allowPdf: false, budget: 600);
        CheckHidden(pageText, textOptions);
        Touch.All(Guard.Tolerant("ExtractAnnotationAppearances", () => PdfTextExtractor.ExtractAnnotationAppearances(page)), "annotation-text", allowPdf: false, budget: 300);
        var images = Guard.Tolerant("PdfImageExtractor.Extract", () => PdfImageExtractor.Extract(page));
        foreach (var image in (images ?? []).Take(5))
        {
            var item = image;
            Touch.All(item, "page-image", allowPdf: false, budget: 150);
            Guard.Tolerant("TryExportFile", () => item.TryExportFile(out _, out _));
        }

        Touch.All(Guard.Tolerant("PdfLogicalStructure.ReadPage", () => PdfLogicalStructure.ReadPage(page)), "logical-page", allowPdf: false, budget: 600);
    }

    private static void CheckHidden(PdfPageText? text, PdfTextExtractionOptions? options)
    {
        if (text == null)
        {
            return;
        }

        foreach (var letter in text.Letters.Take(2000))
        {
            Guard.Check(!double.IsNaN(letter.VisibleFraction) && letter.VisibleFraction is >= 0 and <= 1, "VisibleFraction", "The visible fraction of a letter is a number from 0 to 1.");
            Guard.Check(!(letter.IsHidden && letter.IsVisibilityUndetermined), "IsVisibilityUndetermined", "A letter is not both hidden and undetermined.");
            if (options?.HiddenText == PdfHiddenTextHandling.Exclude)
            {
                Guard.Check(!letter.IsHidden, "Exclude", "Hidden text is not extracted when it is excluded.");
            }
        }
    }

    private static void Layout(PdfDocument document, int variant)
    {
        // One analysis of the document with the options of the variant (hidden text handling, heading inference), and the first page alone
        var options = variant switch
        {
            1 or 4 => new PdfLayoutOptions { Text = new PdfTextExtractionOptions { HiddenText = PdfHiddenTextHandling.Mark } },
            3 => new PdfLayoutOptions { Text = new PdfTextExtractionOptions { HiddenText = PdfHiddenTextHandling.Exclude } },
            2 => new PdfLayoutOptions { InferHeadings = false },
            _ => PdfLayoutOptions.Default,
        };
        Touch.All(Guard.Tolerant("PdfLayoutAnalyzer.Analyze", () => PdfLayoutAnalyzer.Analyze(document, options)), "layout", allowPdf: false, budget: 3000);
        var text = Guard.Tolerant("PdfLayoutAnalyzer.AnalyzePage", () => PdfLayoutAnalyzer.AnalyzePage(document, 0, options));
        if (text != null)
        {
            Guard.Tolerant("LayoutPage.GetText", () => text.GetText());
        }
    }

    private static void Checkers(PdfDocument document)
    {
        Touch.All(Guard.Tolerant("PdfUaChecker.Check", () => PdfUaChecker.Check(document)), "pdfua", allowPdf: false, budget: 500);
        Touch.All(Guard.Tolerant("PdfAChecker.Check", () => PdfAChecker.Check(document)), "pdfa", allowPdf: false, budget: 500);
    }
}
