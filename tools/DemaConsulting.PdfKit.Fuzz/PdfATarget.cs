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
    private const int MaxInput = 320 * 1024;

    /// <inheritdoc />
    public override string Name => "pdfa";

    /// <inheritdoc />
    public override string Description => "PdfAChecker for every level and the claimed level (attachments, device colors), PdfUaChecker";

    /// <inheritdoc />
    public override bool PdfAware => true;

    /// <inheritdoc />
    public override int MaxInputBytes => MaxInput;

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

        // Attachments that decode to more than the limits of the checker, which refuse them: the checker must say so
        foreach (var seed in BudgetSeeds(samples))
        {
            yield return seed;
        }
    }

    /// <summary>
    ///     Builds the seeds that reach the decode budget of the attachments: one attachment that decodes to more than the
    ///     64 MiB allowed for one attachment, and several that together decode to more than the 256 MiB allowed for one
    ///     check. Zeros compress about a thousand to one, so the files stay within the input limit. Each seed is checked
    ///     to make the checker report the refusal (the check fails closed), because a seed that does not reach the budget
    ///     tests nothing.
    /// </summary>
    /// <param name="samples">The sample files.</param>
    /// <returns>The seeds.</returns>
    private static IEnumerable<byte[]> BudgetSeeds(List<byte[]> samples)
    {
        var outer = samples
            .Where(s => ClaimsPartTwo(s))
            .OrderBy(s => s.Length)
            .FirstOrDefault();
        if (outer == null)
        {
            yield break;
        }

        const int MiB = 1024 * 1024;

        // One attachment of 80 MiB, over the 64 MiB limit of one attachment
        yield return BudgetSeed(outer, 1, 80 * MiB, "larger than the 67108864 bytes");

        // Five of 52 MiB: four fit into the 256 MiB, and the fifth is over what is left of it
        yield return BudgetSeed(outer, 5, 52 * MiB, "bytes that one check may still decode");
    }

    private static bool ClaimsPartTwo(byte[] sample)
    {
        try
        {
            using var document = PdfDocument.Open(sample);
            return document.GetXmpInfo()?.PdfA is { } claim && claim.TryGetConformance(out var level) && level == PdfAConformance.A2b;
        }
        catch (PdfException)
        {
            return false;
        }
    }

    private static byte[] BudgetSeed(byte[] outer, int count, int size, string expected)
    {
        var data = new byte[size];
        "%PDF-1.7\n"u8.CopyTo(data);
        using var document = PdfDocument.Open(outer);
        for (var i = 0; i < count; i++)
        {
            // The files differ in one byte, so that nothing can share their streams
            data[20] = (byte)i;
            document.EmbeddedFileBuilder.Add($"large-{i}.pdf", data, new PdfEmbeddedFileOptions { MediaType = "application/pdf" });
        }

        var bytes = document.ToArray();
        if (bytes.Length > MaxInput)
        {
            throw new InvalidOperationException($"The budget seed of {count} attachment(s) is {bytes.Length} bytes, over the input limit of {MaxInput}.");
        }

        using var saved = PdfDocument.Open(bytes);
        var issues = PdfAChecker.Check(saved, PdfAConformance.A2b);
        if (!issues.Any(i => i.Kind == PdfAIssueKind.EmbeddedFileNotPdfA && i.Message.Contains(expected, StringComparison.Ordinal)))
        {
            throw new InvalidOperationException($"The checker did not report the refusal '{expected}' for the budget seed of {count} attachment(s).");
        }

        return bytes;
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
