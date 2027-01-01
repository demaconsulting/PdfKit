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
///     The sample generator: writes the PDF/A and PDF/UA sample documents that the build validates with veraPDF.
/// </summary>
/// <remarks>
///     Usage: <c>DemaConsulting.PdfKit.Samples &lt;output-directory&gt;</c>. The directory is created when it does
///     not exist, and each sample replaces a file of the same name. The exit code is 0 when all samples were written,
///     2 for invalid arguments, and 1 when a sample could not be created.
/// </remarks>
internal static class Program
{
    /// <summary>
    ///     The samples: the file name and the function that creates the document.
    /// </summary>
    private static readonly (string FileName, Func<byte[]> Create)[] Samples =
    [
        ("pdfa-3a-ua1.pdf", SampleDocuments.CreateTaggedPdfA3aUa1),
        ("pdfa-3b.pdf", () => SampleDocuments.CreateUntagged(PdfAConformance.A3b, false)),
        ("pdfa-3u.pdf", () => SampleDocuments.CreateUntagged(PdfAConformance.A3u, false)),
        ("pdfa-3b-broken.pdf", () => SampleDocuments.CreateUntagged(PdfAConformance.A3b, true)),
        ("pdfa-2b.pdf", () => SampleDocuments.CreatePdfA2("B")),
        ("pdfa-2u.pdf", () => SampleDocuments.CreatePdfA2("U")),
        ("pdfa-2a.pdf", SampleDocuments.CreateTaggedPdfA2a),
        ("pdfa-2b-attachment-pdfa.pdf", SampleDocuments.CreatePdfA2WithPdfAAttachment),
        ("pdfa-2b-attachment.pdf", SampleDocuments.CreatePdfA2WithMarkdownAttachment),
        ("pdfa-2b-javascript.pdf", SampleDocuments.CreatePdfA2WithJavaScript),
        ("pdfa-2b-pdf20.pdf", SampleDocuments.CreatePdfA2WithHeader20),
        ("pdfa-2b-attachment-pdfa1.pdf", SampleDocuments.CreatePdfA2WithPdfA1Attachment),
        ("pdfa-1b.pdf", SampleDocuments.CreatePdfA1b),
        ("pdfa-1a.pdf", SampleDocuments.CreateTaggedPdfA1a),
        ("pdfa-1a-untagged.pdf", SampleDocuments.CreateUntaggedPdfA1a),
        ("pdfa-1b-soft-mask.pdf", SampleDocuments.CreatePdfA1WithSoftMask),
        ("pdfa-1b-alpha.pdf", SampleDocuments.CreatePdfA1WithAlpha),
        ("pdfa-1b-group.pdf", SampleDocuments.CreatePdfA1WithTransparencyGroup),
        ("pdfa-1b-ocg.pdf", SampleDocuments.CreatePdfA1WithOptionalContent),
        ("pdfa-1b-attachment.pdf", SampleDocuments.CreatePdfA1WithAttachment),
        ("pdfa-1b-info.pdf", SampleDocuments.CreatePdfA1WithInformationMismatch),
        ("pdfa-1b-cross-reference-stream.pdf", SampleDocuments.CreatePdfA1WithCrossReferenceStream),
        ("pdfa-1b-lzw.pdf", SampleDocuments.CreatePdfA1WithLzw),
        ("pdfa-4.pdf", SampleDocuments.CreatePdfA4),
        ("pdfa-4e.pdf", SampleDocuments.CreatePdfA4e),
        ("pdfa-4f.pdf", SampleDocuments.CreatePdfA4f),
        ("pdfa-4-javascript.pdf", SampleDocuments.CreatePdfA4WithJavaScript),
        ("pdfa-4-attachment-pdfa.pdf", SampleDocuments.CreatePdfA4WithPdfAAttachment),
        ("pdfa-4-info.pdf", SampleDocuments.CreatePdfA4WithInformation),
        ("pdfa-4-rev-missing.pdf", SampleDocuments.CreatePdfA4WithoutRevision),
        ("pdfa-4-header-17.pdf", SampleDocuments.CreatePdfA4WithHeader17),
        ("pdfa-4-attachment.pdf", SampleDocuments.CreatePdfA4WithMarkdownAttachment),
        ("pdfa-4f-attachment-missing.pdf", SampleDocuments.CreatePdfA4fWithoutAttachment),
        ("pdfa-4-additional-actions.pdf", SampleDocuments.CreatePdfA4WithPageOpenAction),
        ("pdfa-4f-empty-tree.pdf", SampleDocuments.CreatePdfA4fWithEmptyTree),
        ("pdfa-4f-associated-only.pdf", SampleDocuments.CreatePdfA4fWithAssociatedFileOnly),
        ("pdfa-4f-uf-null.pdf", SampleDocuments.CreatePdfA4fWithNullFileName),
        ("pdfa-4-action-unknown.pdf", SampleDocuments.CreatePdfA4WithUnknownAction),
        ("pdfa-2b-action-unknown.pdf", SampleDocuments.CreatePdfA2WithUnknownAction),
        ("pdfa-3b-paint.pdf", SampleDocuments.CreatePdfA3Paint),
        ("pdfa-2b-paint.pdf", SampleDocuments.CreatePdfA2Paint),
        ("pdfa-1b-paint.pdf", SampleDocuments.CreatePdfA1Paint),
        ("pdfa-1b-paint-soft-mask.pdf", SampleDocuments.CreatePdfA1WithPaintSoftMask),
        ("pdfa-3b-paint-cmyk-shading.pdf", SampleDocuments.CreatePdfA3WithPaintCmykShading),
        ("pdfa-3b-properties.pdf", SampleDocuments.CreatePdfA3Properties),
        ("pdfa-2b-properties.pdf", SampleDocuments.CreatePdfA2Properties),
        ("pdfa-1b-properties.pdf", SampleDocuments.CreatePdfA1Properties),
        ("pdfa-3b-undeclared-property.pdf", SampleDocuments.CreatePdfA3UndeclaredProperty),
    ];

    /// <summary>
    ///     The entry point.
    /// </summary>
    /// <param name="args">The command-line arguments: the output directory.</param>
    /// <returns>The exit code.</returns>
    public static int Main(string[] args)
    {
        if (args.Length != 1 || string.IsNullOrWhiteSpace(args[0]))
        {
            Console.Error.WriteLine("Usage: DemaConsulting.PdfKit.Samples <output-directory>");
            return 2;
        }

        try
        {
            Directory.CreateDirectory(args[0]);
            foreach (var (fileName, create) in Samples)
            {
                var path = Path.Join(args[0], fileName);
                File.WriteAllBytes(path, create());
                Console.WriteLine($"Wrote {path}");
            }

            return 0;
        }
        catch (Exception exception) when (exception is PdfFormatException or PdfUnsupportedFeatureException or InvalidOperationException or ArgumentException or IOException or UnauthorizedAccessException)
        {
            Console.Error.WriteLine($"Error: {exception.Message}");
            return 1;
        }
    }
}
