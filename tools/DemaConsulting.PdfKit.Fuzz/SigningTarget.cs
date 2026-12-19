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

using System.Security.Cryptography.X509Certificates;
using System.Text;
using DemaConsulting.PdfKit.Objects;
using DemaConsulting.PdfKit.Signing;

namespace DemaConsulting.PdfKit.Fuzz;

/// <summary>
///     Target 7: the signature verifier over fuzzed signed documents and fuzzed CMS signatures.
/// </summary>
/// <remarks>
///     An input that starts with <c>%PDF</c> is a whole file. Any other input is a CMS signature that replaces the
///     signature value of a signed fixture, so that the DER reader is reached directly.
/// </remarks>
internal sealed class SigningTarget : FuzzTarget
{
    private byte[]? _signed;
    private X509Certificate2? _root;
    private bool _prepared;

    /// <inheritdoc />
    public override string Name => "signing";

    /// <inheritdoc />
    public override string Description => "PdfSignatureVerifier over fuzzed signed PDFs and CMS signatures";

    /// <inheritdoc />
    public override bool PdfAware => true;

    /// <inheritdoc />
    public override int MaxInputBytes => 128 * 1024;

    /// <inheritdoc />
    public override void Prepare(SeedContext context)
    {
        // The signed fixture that CMS inputs are embedded into, and its root certificate, come from the configured
        // repository root (--repo), like the seeds
        _signed = context.Fixture("pyhanko-signed.pdf");
        var root = context.Fixture("pyhanko-root.cer");
        _root = root == null ? null : X509CertificateLoader.LoadCertificate(root);
        _prepared = true;
    }

    /// <inheritdoc />
    public override IEnumerable<byte[]> Seeds(SeedContext context)
    {
        foreach (var pdf in context.Fixtures("pyhanko*.pdf"))
        {
            yield return pdf;
            var cms = ExtractContents(pdf);
            if (cms != null)
            {
                yield return cms;
            }
        }
    }

    /// <inheritdoc />
    public override void Run(byte[] input)
    {
        if (!_prepared)
        {
            Prepare(new SeedContext(string.Empty));
        }

        var isPdf = input.Length > 4 && input.AsSpan(0, 4).SequenceEqual("%PDF"u8);
        var pdf = isPdf ? input : Embed(input);
        if (pdf == null)
        {
            return;
        }

        var trusting = _root == null
            ? null
            : new PdfVerificationOptions { ChainPolicy = Policy(_root), Password = "owner" };
        foreach (var options in new[] { PdfVerificationOptions.Default, trusting, new PdfVerificationOptions { AnalyzeChanges = false } })
        {
            if (options == null)
            {
                continue;
            }

            var result = Guard.Strict("Verify", () => PdfSignatureVerifier.Verify(pdf, options));
            Touch.All(result, "verification", allowPdf: true, budget: 800);
        }

        using var stream = new MemoryStream(pdf);
        Guard.Strict("Verify(stream)", () => PdfSignatureVerifier.Verify(stream));
    }

    private static System.Security.Cryptography.X509Certificates.X509ChainPolicy Policy(X509Certificate2 root)
    {
        var policy = new X509ChainPolicy { TrustMode = X509ChainTrustMode.CustomRootTrust, RevocationMode = X509RevocationMode.NoCheck, VerificationFlags = X509VerificationFlags.AllowUnknownCertificateAuthority };
        policy.CustomTrustStore.Add(root);
        return policy;
    }

    private byte[]? Embed(byte[] cms)
    {
        var host = _signed;
        if (host == null)
        {
            return null;
        }

        var (start, length) = FindContents(host);
        if (start < 0 || cms.Length * 2 > length)
        {
            return null;
        }

        var result = (byte[])host.Clone();
        var hex = Encoding.ASCII.GetBytes(Convert.ToHexString(cms));
        for (var i = 0; i < length; i++)
        {
            result[start + i] = i < hex.Length ? hex[i] : (byte)'0';
        }

        return result;
    }

    private static byte[]? ExtractContents(byte[] pdf)
    {
        var (start, length) = FindContents(pdf);
        if (start < 0)
        {
            return null;
        }

        var bytes = Convert.FromHexString(Encoding.ASCII.GetString(pdf, start, length));
        var end = bytes.Length;
        while (end > 0 && bytes[end - 1] == 0)
        {
            end--;
        }

        return bytes[..end];
    }

    private static (int Start, int Length) FindContents(byte[] pdf)
    {
        var key = "/Contents <"u8;
        var at = pdf.AsSpan().IndexOf(key);
        if (at < 0)
        {
            return (-1, 0);
        }

        var start = at + key.Length;
        var end = Array.IndexOf(pdf, (byte)'>', start);
        return end < 0 ? (-1, 0) : (start, end - start);
    }
}

/// <summary>
///     Target 8: the function loader and evaluator (sampled, exponential, stitching, and PostScript calculator
///     functions).
/// </summary>
/// <remarks>
///     Byte 0 modulo 4 chooses the function type (0 sampled, 1 exponential, 2 stitching, 3 PostScript calculator). Bytes 1 to 3
///     state the number of inputs, the number of outputs, and the bits per sample; bytes 4 to 7 choose sizes, bounds,
///     and exponents from tables of ordinary and extreme values. The rest is the sample data or the program text.
/// </remarks>
internal sealed class FunctionsTarget : FuzzTarget
{
    private const int HeaderLength = 8;

    private static readonly double[] Values = [0, 1, -1, 0.5, 2, 255, 1e10, -1e10, 1e308, 1e-308, 0.1, 3, 100, 2147483647, 1e30, -0.5, 4294967296, 65535];
    private static readonly int[] BitDepths = [8, 1, 2, 4, 12, 16, 24, 32, 0, 7, 64];
    private static readonly int[] SampleCounts = [2, 3, 1, 4, 16, 0, -1, 100, 65536, 1000000, int.MaxValue, 255];

    /// <inheritdoc />
    public override string Name => "functions";

    /// <inheritdoc />
    public override string Description => "PdfFunction.Load/TryLoad and TryEvaluate: sampled, exponential, stitching, PostScript";

    /// <inheritdoc />
    public override IReadOnlyList<byte[]> Tokens { get; } = new[]
    {
        "{", "}", "if", "ifelse", "dup", "exch", "pop", "copy", "index", "roll", "add", "sub", "mul", "div", "idiv", "mod",
        "neg", "abs", "ceiling", "floor", "round", "truncate", "sqrt", "sin", "cos", "atan", "exp", "ln", "log", "cvi",
        "cvr", "eq", "ne", "gt", "ge", "lt", "le", "and", "or", "xor", "not", "bitshift", "true", "false", "0", "1", "-1",
        "2147483647", "1000000", "1e30", "{ dup } if", "{ 1 } { 2 } ifelse",
    }.Select(Encoding.Latin1.GetBytes).ToArray();

    /// <inheritdoc />
    public override IEnumerable<byte[]> Seeds(SeedContext context)
    {
        yield return Spec(0, 1, 3, 3, 0, 0, 0, 0, Enumerable.Range(0, 3 * 3).Select(i => (byte)(i * 25)).ToArray());
        yield return Spec(0, 2, 3, 0, 0, 0, 0, 0, Enumerable.Range(0, 9 * 3).Select(i => (byte)(i * 7)).ToArray());
        yield return Spec(1, 1, 3, 0, 1, 2, 0, 0, []);
        yield return Spec(2, 1, 1, 0, 0, 0, 0, 0, []);
        foreach (var program in new[]
                 {
                     "{ dup mul 2 copy exch pop add }", "{ 360 mul sin 2 div 0.5 add }", "{ dup 0.5 gt { 1 exch sub } { 2 mul } ifelse }",
                     "{ 3 1 roll exch 2 index add cvi 255 and }", "{ 10 ln 2 exp sqrt neg abs ceiling floor round truncate }",
                 })
        {
            yield return Spec(3, 1, 1, 0, 0, 0, 0, 0, Encoding.ASCII.GetBytes(program));
        }
    }

    /// <inheritdoc />
    public override void Run(byte[] input)
    {
        if (input.Length < HeaderLength)
        {
            return;
        }

        var inputs = 1 + (input[1] % 4);
        var outputs = 1 + (input[2] % 4);
        var payload = input.AsMemory(HeaderLength);
        var domain = new PdfArray(Enumerable.Range(0, inputs).SelectMany(_ => new PdfObject[] { new PdfInteger(0), new PdfInteger(1) }));
        var range = new PdfArray(Enumerable.Range(0, outputs).SelectMany(_ => new PdfObject[] { new PdfInteger(0), new PdfInteger(1) }));
        PdfObject function;
        switch (input[0] % 4)
        {
            case 0:
                function = Sampled(input, inputs, outputs, domain, range, payload);
                break;
            case 1:
                function = Exponential(input, domain, outputs, range);
                break;
            case 2:
                function = Stitching(input, range, outputs);
                break;
            default:
                function = new PdfStream(
                    new PdfDictionary { { "FunctionType", new PdfInteger(4) }, { "Domain", domain }, { "Range", range } },
                    payload);
                break;
        }

        var loaded = Guard.Tolerant("TryLoad", () =>
        {
            var ok = PdfFunction.TryLoad(DirectResolver.Instance, function, out var result, out _);
            return ok ? result : null;
        });
        Guard.Strict("Load", () => PdfFunction.Load(DirectResolver.Instance, function));
        Guard.Tolerant("TryLoadAll", () => PdfFunction.TryLoadAll(DirectResolver.Instance, new PdfArray([function, function]), out _, out _));
        if (loaded == null)
        {
            return;
        }

        Touch.All(loaded, "function", allowPdf: false, budget: 60);
        foreach (var point in new[] { 0.0, 1.0, 0.5, -1.0, 2.0, double.NaN, double.PositiveInfinity, double.NegativeInfinity, 1e300, -1e300, double.Epsilon })
        {
            var value = point;
            Guard.Tolerant("TryEvaluate", () =>
            {
                var source = Enumerable.Repeat(value, inputs).ToArray();
                var target = new double[outputs];
                loaded.TryEvaluate(source, target, out _);
                loaded.TryEvaluate(source, new double[outputs + 2], out _);
                loaded.TryEvaluate(new double[inputs + 1], target, out _);
            });
        }
    }

    private static PdfStream Sampled(byte[] input, int inputs, int outputs, PdfArray domain, PdfArray range, ReadOnlyMemory<byte> payload)
    {
        var size = new PdfArray(Enumerable.Range(0, inputs).Select(i => (PdfObject)new PdfInteger(SampleCounts[input[4 + (i % 4)] % SampleCounts.Length])));
        var dictionary = new PdfDictionary
        {
            { "FunctionType", new PdfInteger(0) },
            { "Domain", domain },
            { "Range", range },
            { "Size", size },
            { "BitsPerSample", new PdfInteger(BitDepths[input[3] % BitDepths.Length]) },
        };
        if ((input[7] & 1) != 0)
        {
            dictionary.Add("Order", new PdfInteger(3));
        }

        if ((input[7] & 2) != 0)
        {
            dictionary.Add("Encode", new PdfArray(Enumerable.Range(0, inputs * 2).Select(i => (PdfObject)new PdfReal(Values[input[4 + (i % 4)] % Values.Length]))));
        }

        if ((input[7] & 4) != 0)
        {
            dictionary.Add("Decode", new PdfArray(Enumerable.Range(0, outputs * 2).Select(i => (PdfObject)new PdfReal(Values[input[5 + (i % 3)] % Values.Length]))));
        }

        return new PdfStream(dictionary, payload);
    }

    private static PdfDictionary Exponential(byte[] input, PdfArray domain, int outputs, PdfArray range)
    {
        var dictionary = new PdfDictionary
        {
            { "FunctionType", new PdfInteger(2) },
            { "Domain", domain },
            { "Range", range },
            { "N", new PdfReal(Values[input[4] % Values.Length]) },
        };
        if ((input[7] & 1) == 0)
        {
            dictionary.Add("C0", new PdfArray(Enumerable.Range(0, outputs).Select(i => (PdfObject)new PdfReal(Values[input[5 + (i % 3)] % Values.Length]))));
        }

        if ((input[7] & 2) == 0)
        {
            dictionary.Add("C1", new PdfArray(Enumerable.Range(0, outputs + (input[7] >> 7)).Select(i => (PdfObject)new PdfReal(Values[input[6 + (i % 2)] % Values.Length]))));
        }

        return dictionary;
    }

    private static PdfDictionary Stitching(byte[] input, PdfArray range, int outputs)
    {
        var count = 1 + (input[4] % 4);
        PdfObject Child(int i) => new PdfDictionary
        {
            { "FunctionType", new PdfInteger(2) },
            { "Domain", new PdfArray([new PdfInteger(0), new PdfInteger(1)]) },
            { "N", new PdfReal(Values[input[5 + (i % 3)] % Values.Length]) },
            { "C0", new PdfArray(Enumerable.Range(0, outputs).Select(_ => (PdfObject)new PdfInteger(0))) },
            { "C1", new PdfArray(Enumerable.Range(0, outputs).Select(_ => (PdfObject)new PdfInteger(1))) },
        };
        return new PdfDictionary
        {
            { "FunctionType", new PdfInteger(3) },
            { "Domain", new PdfArray([new PdfInteger(0), new PdfInteger(1)]) },
            { "Range", range },
            { "Functions", new PdfArray(Enumerable.Range(0, count).Select(Child)) },
            { "Bounds", new PdfArray(Enumerable.Range(0, Math.Max(0, count - 1 + (input[7] >> 6) - 1)).Select(i => (PdfObject)new PdfReal(Values[input[6 + (i % 2)] % Values.Length]))) },
            { "Encode", new PdfArray(Enumerable.Range(0, count * 2).Select(i => (PdfObject)new PdfReal(Values[input[7 - (i % 3)] % Values.Length]))) },
        };
    }

    private static byte[] Spec(int type, int inputs, int outputs, int bits, int a, int b, int c, int flags, byte[] payload) =>
        [(byte)type, (byte)(inputs - 1), (byte)(outputs - 1), (byte)bits, (byte)a, (byte)b, (byte)c, (byte)flags, .. payload];
}
