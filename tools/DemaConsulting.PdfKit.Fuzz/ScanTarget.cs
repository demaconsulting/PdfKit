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

using System.Reflection;
using System.Runtime.ExceptionServices;
using System.Text;
using DemaConsulting.PdfKit.Objects;

namespace DemaConsulting.PdfKit.Fuzz;

/// <summary>
///     Target 9: the lean scan mode of <see cref="PdfContentParser"/> (the newest parser path, used by the PDF/A device
///     color check), on fuzzed content-stream bytes, and the device color scan of the PDF/A checker over a document
///     whose page content is the same bytes (or a whole fuzzed file, with fuzzed resources).
/// </summary>
/// <remarks>
///     The scan mode is internal to the library, and the harness uses only the public API, so it reaches the scan with
///     reflection (a missing member stops the target at its first input). An input that starts with <c>%PDF</c> is a
///     whole file that goes to the checker. Any other input is a content stream whose first byte chooses the budget of
///     values of the scan, and whether the checker also runs.
/// </remarks>
internal sealed class ScanTarget : FuzzTarget
{
    private static readonly ConstructorInfo Constructor = typeof(PdfContentParser).GetConstructor(
        BindingFlags.NonPublic | BindingFlags.Instance,
        null,
        [typeof(ReadOnlyMemory<byte>), typeof(long)],
        null) ?? throw new InvalidOperationException("The internal constructor of the content parser was not found.");

    private static readonly MethodInfo TryReadScan = typeof(PdfContentParser).GetMethod("TryReadScan", BindingFlags.NonPublic | BindingFlags.Instance)
        ?? throw new InvalidOperationException("The internal TryReadScan method was not found.");

    private static readonly Lazy<byte[]> Host = new(() =>
    {
        var document = PaintSeeds.Document();
        document.EnablePdfA(PdfAConformance.A3b);
        return SeedDocuments.Save(document, new PdfSaveOptions { CompressStreams = false });
    });

    private static readonly long[] Budgets = [16L * 1024 * 1024, 64, 5_000, 1_000_000];

    /// <inheritdoc />
    public override string Name => "scan";

    /// <inheritdoc />
    public override string Description => "Lean content-scan mode of PdfContentParser and the PDF/A device color scan";

    /// <inheritdoc />
    public override bool PdfAware => false;

    /// <inheritdoc />
    public override int MaxInputBytes => 64 * 1024;

    /// <inheritdoc />
    public override IReadOnlyList<byte[]> Tokens => ScanTokens;

    private static IReadOnlyList<byte[]> ScanTokens { get; } = InterpretTarget.ContentTokens
        .Concat(new[]
        {
            "[[[[[[[[[[[[[[[[", "<<<<<<<<<<<<<<<<", "((((((((((((((((", "BI /W 1 /H 1 /BPC 8 /CS /RGB ID x EI", "BI /W 1 /H 1 /BPC 8 /CS /Indexed ID", "EI",
            "/DeviceRGB cs", "/DeviceCMYK CS", "/Pattern cs", "1 0 0 rg", "1 0 0 0 k", "/P1 scn", "0 0 0 /P1 SCN", "/Sh1 sh", "/Fm1 Do", "q q q q", "Q Q Q Q",
            "/F1 12 Tf", "[(a) 1 (b)] TJ", "(x) '", "1 2 (x) \"", "/A 1 /B 2 >>", ">>", "]", "{", "}", "1e999", "-.5", "+.", "--5", "0000000000000000000000000000000001",
        }.Select(Encoding.Latin1.GetBytes))
        .ToArray();

    /// <inheritdoc />
    public override IEnumerable<byte[]> Seeds(SeedContext context)
    {
        // The content of the page of every PDF/A sample and fixture, then the content the paint host is drawn with
        var sources = new List<byte[]> { Host.Value };
        sources.AddRange(SeedContext.SamplePdfs());
        sources.AddRange(context.Fixtures("*.pdf").Where(f => f.Length < 100_000));
        foreach (var pdf in sources)
        {
            foreach (var content in InterpretTarget.PageContents(pdf))
            {
                yield return Prefix((byte)(pdf.Length % 4), content);
            }
        }

        using var host = PdfDocument.Open(Host.Value);
        foreach (var content in PaintSeeds.Contents(host))
        {
            yield return Prefix(4, content);
        }

        yield return Prefix(0, Encoding.ASCII.GetBytes("/DeviceRGB cs 1 0 0 sc 0 1 0 rg 0 0 0 1 k /Cs1 CS 0.5 /P1 SCN /Sh1 sh /Fm1 Do q BT /F1 12 Tf (x) Tj ET Q BI /W 2 /H 2 /BPC 8 /CS /RGB /F /AHx ID 000000000000 > EI"));
        yield return Prefix(1, Encoding.ASCII.GetBytes("[[[[1 2 3] [4 5]] << /A [1] /B << /C (x) >> >>] (a\\)b) <4142> 1 2 3 4 5 6 7 8 9 10 rg BI /W 1 ID EI"));
        yield return Host.Value;
    }

    /// <inheritdoc />
    public override void Run(byte[] input)
    {
        if (input.Length > 4 && input.AsSpan(0, 4).SequenceEqual("%PDF"u8))
        {
            var document = Guard.Strict("open", () => PdfDocument.Open(input));
            if (document != null)
            {
                using (document)
                {
                    CheckDocument(document, input[^1]);
                }
            }

            return;
        }

        if (input.Length == 0)
        {
            return;
        }

        var variant = input[0];
        var content = input.AsMemory(1);
        Scan(content, Budgets[variant % Budgets.Length]);
        if ((variant & 4) != 0)
        {
            var document = Guard.Strict("open", () => PdfDocument.Open(Host.Value));
            if (document != null)
            {
                using (document)
                {
                    if (Guard.Strict("Pages", () => document.Pages.Count) > 0)
                    {
                        Guard.Strict("SetContent", () => document.Pages[0].SetContent(content.Span));
                        CheckDocument(document, variant);
                    }
                }
            }
        }
    }

    private static byte[] Prefix(byte variant, byte[] content)
    {
        var result = new byte[content.Length + 1];
        result[0] = variant;
        content.CopyTo(result, 1);
        return result;
    }

    private static void CheckDocument(PdfDocument document, byte variant)
    {
        var levels = Enum.GetValues<PdfAConformance>();
        Guard.Strict("PdfAChecker.Check", () => PdfAChecker.Check(document));
        Guard.Strict("PdfAChecker.Check(level)", () => PdfAChecker.Check(document, levels[variant % levels.Length]));
    }

    private static void Scan(ReadOnlyMemory<byte> content, long valueLimit)
    {
        var parser = Guard.Strict("new PdfContentParser", () => (PdfContentParser)Constructor.Invoke([content, valueLimit]));
        if (parser == null)
        {
            return;
        }

        var count = 0L;
        Guard.Strict("TryReadScan", () =>
        {
            while (true)
            {
                var arguments = new object?[1];
                bool more;
                try
                {
                    more = (bool)TryReadScan.Invoke(parser, arguments)!;
                }
                catch (TargetInvocationException ex) when (ex.InnerException is not null)
                {
                    ExceptionDispatchInfo.Capture(ex.InnerException).Throw();
                    throw;
                }

                if (!more)
                {
                    break;
                }

                count++;
                CheckOperation(arguments[0]!);
            }
        });
        Guard.Check(parser.Issues.Count <= 1001, "scan issues", "The scan keeps a bounded number of issues.");
        Guard.Check(count <= content.Length + 1, "scan operations", "Every operation of the scan takes at least one byte of the content.");
    }

    private static void CheckOperation(object operation)
    {
        var type = operation.GetType();
        var kind = type.GetProperty("Operator")!.GetValue(operation)!.ToString();
        var name = type.GetProperty("Name")!.GetValue(operation) as PdfName;
        var image = type.GetProperty("Image")!.GetValue(operation) as PdfDictionary;
        if (kind is "ColorSpace" or "PatternColor" or "Shading" or "XObject")
        {
            Guard.Check(name != null, "scan name", $"The operation {kind} holds a name.");
        }

        if (kind == "InlineImage")
        {
            Guard.Check(image != null, "scan image", "An inline image operation holds its parameters.");
        }
    }
}
