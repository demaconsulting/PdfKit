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
///     Target 10: <see cref="PdfAChecker"/> for every <see cref="PdfAConformance"/> level and for the claimed level (with
///     the embedded file paths: attachments opened as nested PDF files, the aggregate decode budget, and the
///     fail-closed truncation, and the device color scan), and <see cref="PdfUaChecker"/>.
/// </summary>
/// <remarks>
///     The seeds are the PDF/A and PDF/UA files of the Samples tool (see the README of the harness), the fixtures, the
///     documents the harness builds, and samples with other samples (and a compressed bomb) attached. The last byte of
///     an input chooses the level that is checked besides the claimed one; one input in eight is checked against every
///     level.
/// </remarks>
internal sealed class PdfATarget : FuzzTarget
{
    /// <inheritdoc />
    public override string Name => "pdfa";

    /// <inheritdoc />
    public override string Description => "PdfAChecker for every level and the claimed level (attachments, device colors), PdfUaChecker";

    /// <inheritdoc />
    public override bool PdfAware => true;

    /// <inheritdoc />
    public override int MaxInputBytes => 320 * 1024;

    /// <inheritdoc />
    public override IEnumerable<byte[]> Seeds(SeedContext context)
    {
        var samples = SeedContext.SamplePdfs().Where(s => s.Length < 100_000).ToList();
        foreach (var sample in samples)
        {
            yield return sample;
        }

        foreach (var nested in Nested(samples))
        {
            yield return nested;
        }

        foreach (var conformance in new[] { PdfAConformance.A3b, PdfAConformance.A3u })
        {
            var document = PaintSeeds.Document();
            document.EnablePdfA(conformance);
            yield return SeedDocuments.Save(document, new PdfSaveOptions { CompressStreams = false });
        }

        var tagged = SeedDocuments.Tagged(context.Fixture("OpenSans-Regular.ttf"));
        tagged.EnablePdfA(PdfAConformance.A3a);
        yield return SeedDocuments.Save(tagged, new PdfSaveOptions { CompressStreams = false });
        foreach (var document in context.Fixtures("*.pdf").Where(f => f.Length < 60_000).Concat(SeedDocuments.Documents(context, includeEncrypted: false)))
        {
            yield return document;
        }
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
            var levels = Enum.GetValues<PdfAConformance>();
            var last = input.Length > 0 ? input[^1] : (byte)0;
            Touch.All(Guard.Strict("PdfAChecker.Check", () => PdfAChecker.Check(document)), "pdfa", allowPdf: false, budget: 400);
            if (input.Length > 1 && input[^2] % 8 == 0)
            {
                foreach (var level in levels)
                {
                    var current = level;
                    Touch.All(Guard.Strict("PdfAChecker.Check(" + current + ")", () => PdfAChecker.Check(document, current)), "pdfa-level", allowPdf: false, budget: 200);
                }
            }
            else
            {
                var level = levels[last % levels.Length];
                Touch.All(Guard.Strict("PdfAChecker.Check(level)", () => PdfAChecker.Check(document, level)), "pdfa-level", allowPdf: false, budget: 400);
            }

            Touch.All(Guard.Strict("PdfUaChecker.Check", () => PdfUaChecker.Check(document)), "pdfua", allowPdf: false, budget: 400);
        }
    }

    private static IEnumerable<byte[]> Nested(List<byte[]> samples)
    {
        for (var i = 0; i < Math.Min(samples.Count, 12); i++)
        {
            var outer = samples[i];
            var inner = samples[(i + 1) % samples.Count];
            yield return Attach(outer, inner, "nested.pdf");
        }

        // An attachment that decodes to many megabytes of zeros after the PDF header: the decode budget cuts it off
        if (samples.Count > 0)
        {
            var bomb = new byte[8 * 1024 * 1024];
            "%PDF-1.7\n"u8.CopyTo(bomb);
            yield return Attach(samples[0], bomb, "bomb.pdf");
        }
    }

    private static byte[] Attach(byte[] outer, byte[] attachment, string name)
    {
        try
        {
            using var document = PdfDocument.Open(outer);
            document.EmbeddedFileBuilder.Add(name, attachment, new PdfEmbeddedFileOptions { MediaType = "application/pdf" });
            return document.ToArray();
        }
        catch (Exception ex) when (ex is PdfException or InvalidOperationException or ArgumentException or NotSupportedException)
        {
            // A sample that cannot take the attachment stays as it is
            return outer;
        }
    }
}
