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
///     Target 2: the page tree and the page properties, the outline, the name, number, and page-label trees, named
///     destinations, forms, optional content, embedded files, annotations, and the structure tree.
/// </summary>
internal sealed class TreesTarget : FuzzTarget
{
    /// <inheritdoc />
    public override string Name => "trees";

    /// <inheritdoc />
    public override string Description => "Page tree and properties; outline, name, number, page-label trees; forms; structure tree";

    /// <inheritdoc />
    public override bool PdfAware => true;

    /// <inheritdoc />
    public override int MaxInputBytes => 96 * 1024;

    /// <inheritdoc />
    public override IEnumerable<byte[]> Seeds(SeedContext context) =>
        context.Fixtures("*.pdf").Where(f => f.Length < 60_000).Concat(SeedDocuments.Documents(context, includeEncrypted: false));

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
            Run(document);
        }
    }

    private static void Run(PdfDocument document)
    {
        // A damaged page tree throws from Pages (documented); the rest never throws.
        var pages = Guard.Strict("Pages", () => document.Pages.ToList());
        Guard.Strict("ValidatePages", () => document.ValidatePages());
        if (pages != null)
        {
            foreach (var page in pages.Take(25))
            {
                Touch.All(page, "page", allowPdf: false, budget: 120);
                Guard.Tolerant("page.ToDisplay", () => page.ToDisplay(10, 20));
                Guard.Tolerant("page.GetDisplayTransform", () => page.GetDisplayTransform(true));
                var annotations = Guard.Tolerant("page.ReadAnnotations", () => page.ReadAnnotations());
                Touch.All(annotations, "annotations", allowPdf: false, budget: 400);
                foreach (var annotation in (annotations?.Value ?? []).Take(15))
                {
                    var current = annotation;
                    Guard.Tolerant("annotation.ReadAppearance", () => current.ReadAppearance());
                    Guard.Tolerant("annotation.GetAppearance", () => current.GetAppearance());
                }

                Guard.Tolerant("page.ReadContentStreams", () => page.ReadContentStreams());
            }

            for (var i = 0; i < Math.Min(pages.Count, 25); i++)
            {
                var index = i;
                Guard.Tolerant("GetPageLabel", () => document.GetPageLabel(index));
            }
        }

        Guard.Tolerant("TryGetPageIndex", () => (document.TryGetPageIndex("1", out var a), document.TryGetPageIndex("ii", out var b), document.TryGetPageIndex(string.Empty, out var c), a, b, c));
        Touch.All(Guard.Tolerant("Outline", () => document.Outline), "outline", allowPdf: false);
        Touch.All(Guard.Tolerant("PageLabels", () => document.PageLabels), "page-labels", allowPdf: false);
        Touch.All(Guard.Tolerant("EmbeddedFiles", () => document.EmbeddedFiles), "embedded-files", allowPdf: false);
        Touch.All(Guard.Tolerant("Form", () => document.Form), "form", allowPdf: false);
        Touch.All(Guard.Tolerant("OptionalContent", () => document.OptionalContent), "optional-content", allowPdf: false);
        Touch.All(Guard.Tolerant("PdfStructureTree.Read", () => PdfStructureTree.Read(document)), "structure-tree", allowPdf: false, budget: 3000);
        Touch.All(Guard.Tolerant("PdfLogicalStructure.Read", () => PdfLogicalStructure.Read(document)), "logical-structure", allowPdf: false, budget: 3000);
        Guard.Strict("Save", () => document.ToArray(), typeof(InvalidOperationException));
    }
}
