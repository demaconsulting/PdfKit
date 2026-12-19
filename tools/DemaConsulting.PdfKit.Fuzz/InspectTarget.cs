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

namespace DemaConsulting.PdfKit.Fuzz;

/// <summary>
///     Target 11: the document inspection readers (the ones <c>pdfkit info</c> uses): the font inventory, the
///     JavaScript inventory (name trees, <c>/Next</c> action chains, annotation and field actions), the
///     linearization parameters, the viewer preferences (every property and the print page ranges), the page layout
///     and page mode, and the document-level properties, with the default budgets and with small ones.
/// </summary>
internal sealed class InspectTarget : FuzzTarget
{
    private static readonly PdfFontInventoryOptions[] FontOptions =
    [
        PdfFontInventoryOptions.Default,
        new() { MaxFonts = 1, MaxNodes = 1 },
        new() { MaxFonts = 2, MaxNodes = 12 },
        new() { MaxFonts = 100, MaxNodes = 60 },
    ];

    private static readonly PdfJavaScriptInventoryOptions[] ScriptOptions =
    [
        PdfJavaScriptInventoryOptions.Default,
        new() { MaxScripts = 1, MaxSourceLength = 0, MaxNodes = 1 },
        new() { MaxScripts = 3, MaxSourceLength = 5, MaxNodes = 12 },
        new() { MaxScripts = 100, MaxSourceLength = 3, MaxNodes = 60 },
    ];

    /// <inheritdoc />
    public override string Name => "inspect";

    /// <inheritdoc />
    public override string Description => "Font and JavaScript inventories, linearization, viewer preferences, page layout/mode, info reads";

    /// <inheritdoc />
    public override bool PdfAware => true;

    /// <inheritdoc />
    public override int MaxInputBytes => 96 * 1024;

    /// <inheritdoc />
    public override IEnumerable<byte[]> Seeds(SeedContext context)
    {
        foreach (var raw in InspectionSeeds.Documents())
        {
            yield return raw;
        }

        foreach (var document in SeedContext.SamplePdfs().Where(f => f.Length < 60_000)
                     .Concat(context.Fixtures("*.pdf").Where(f => f.Length < 60_000))
                     .Concat(SeedDocuments.Documents(context, includeEncrypted: false)))
        {
            yield return document;
        }

        yield return PaintSeeds.Bytes();
    }

    /// <inheritdoc />
    public override void Run(byte[] input)
    {
        var document = Guard.Strict("open", () => PdfDocument.Open(input));
        if (document == null)
        {
            return;
        }

        using (document)
        {
            Fonts(document);
            Scripts(document);
            Display(document);
            Info(document);
        }
    }

    private static void Fonts(PdfDocument document)
    {
        foreach (var options in FontOptions)
        {
            var inventory = Guard.Tolerant("PdfFontInventory.Read", () => PdfFontInventory.Read(document, options));
            Touch.All(inventory, "fonts", allowPdf: false, budget: 500);
            if (inventory != null)
            {
                Guard.Check(inventory.Count <= options.MaxFonts, "font count", "The font inventory lists at most MaxFonts fonts.");
            }
        }

        // A cancelled read is documented to throw
        using var cancelled = new CancellationTokenSource();
        cancelled.Cancel();
        Guard.Strict("PdfFontInventory.Read(cancelled)", () => PdfFontInventory.Read(document, null, cancelled.Token), typeof(OperationCanceledException));
    }

    private static void Scripts(PdfDocument document)
    {
        foreach (var options in ScriptOptions)
        {
            var inventory = Guard.Tolerant("PdfJavaScriptInventory.Read", () => PdfJavaScriptInventory.Read(document, options));
            Touch.All(inventory, "scripts", allowPdf: false, budget: 500);
            if (inventory == null)
            {
                continue;
            }

            Guard.Check(inventory.Count <= options.MaxScripts, "script count", "The JavaScript inventory lists at most MaxScripts scripts.");
            foreach (var script in inventory.Take(2000))
            {
                Guard.Check(script.Source.Length <= options.MaxSourceLength, "script source", "The source of a script is at most MaxSourceLength characters.");
            }
        }

        using var cancelled = new CancellationTokenSource();
        cancelled.Cancel();
        Guard.Strict("PdfJavaScriptInventory.Read(cancelled)", () => PdfJavaScriptInventory.Read(document, null, cancelled.Token), typeof(OperationCanceledException));
    }

    private static void Display(PdfDocument document)
    {
        Touch.All(Guard.Tolerant("Linearization", () => document.Linearization), "linearization", allowPdf: false);
        var preferences = Guard.Tolerant("ViewerPreferences", () => document.ViewerPreferences);
        Touch.All(preferences, "viewer-preferences", allowPdf: false);
        if (preferences != null)
        {
            Guard.Strict("GetPrintPageRanges", () => preferences.GetPrintPageRanges());
            Touch.All(Guard.Strict("GetPrintPageRanges", () => preferences.GetPrintPageRanges()), "print-ranges", allowPdf: false);
        }

        Guard.Tolerant("PageLayout", () => document.PageLayout);
        Guard.Tolerant("PageMode", () => document.PageMode);
    }

    private static void Info(PdfDocument document)
    {
        Guard.Tolerant("Version", () => document.Version);
        Guard.Tolerant("IsRepaired", () => document.IsRepaired);
        Guard.Tolerant("IsEncrypted", () => document.IsEncrypted);
        Touch.All(Guard.Tolerant("Encryption", () => document.Encryption), "encryption", allowPdf: false, budget: 100);
        Touch.All(Guard.Tolerant("Revisions", () => document.Revisions), "revisions", allowPdf: false, budget: 200);
        // The information dictionary is documented to throw a PdfFormatException when it cannot be loaded
        Touch.All(Guard.Strict("Info", () => document.Info), "info", allowPdf: false, budget: 100);
        Touch.All(Guard.Tolerant("GetXmpInfo", () => document.GetXmpInfo()), "xmp", allowPdf: false, budget: 300);
        Guard.Strict("PageCount", () => document.PageCount);
        Guard.Tolerant("Language", () => document.Language);
        var pages = Guard.Strict("Pages", () => document.Pages.Take(20).ToList());
        foreach (var page in pages ?? [])
        {
            Guard.Tolerant("MediaBox", () => (page.MediaBox, page.CropBox, page.Rotation));
        }

        Touch.All(Guard.Tolerant("OptionalContent", () => document.OptionalContent), "optional-content", allowPdf: false, budget: 300);
        Touch.All(Guard.Tolerant("Form", () => document.Form), "form", allowPdf: false, budget: 300);
        Touch.All(Guard.Tolerant("EmbeddedFiles", () => document.EmbeddedFiles), "embedded-files", allowPdf: false, budget: 300);
        Touch.All(Guard.Tolerant("Outline", () => document.Outline), "outline", allowPdf: false, budget: 300);
    }
}
