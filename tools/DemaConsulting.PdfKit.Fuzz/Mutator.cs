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

using System.Buffers.Binary;
using System.Text;

namespace DemaConsulting.PdfKit.Fuzz;

/// <summary>
///     Mutates inputs: generic byte-level mutations, number tweaks, and PDF-aware mutations of cross-reference
///     offsets, lengths, filter chains, references, and nesting.
/// </summary>
internal sealed class Mutator
{
    private static readonly long[] InterestingNumbers =
    [
        0, 1, -1, 2, 3, 7, 8, 15, 16, 31, 32, 63, 64, 100, 127, 128, 255, 256, 511, 512, 1000, 1023, 1024, 4095, 4096,
        32767, 32768, 65535, 65536, 65537, 1_000_000, 16_777_216, 0x7FFFFFFF, uint.MaxValue + 1L, uint.MaxValue, 0x100000000L,
        -2, -128, -32768, -2147483648L, long.MaxValue, long.MinValue, 99999999999L,
    ];

    private static readonly string[] InterestingText =
    [
        "0", "1", "-1", "2147483647", "2147483648", "-2147483648", "4294967295", "4294967296", "9223372036854775807",
        "-9223372036854775808", "99999999999999999999", "0.0", "-0.0", "1e308", "1e-308", "1E400", "NaN", "Infinity",
        ".", "-", "+", "00000000000", "0.0000000000000000000000001", "123456789012345678901234567890.5",
        "16777216", "65536", "1000000", "-1000000",
    ];

    private static readonly string[] FilterNames =
    [
        "FlateDecode", "LZWDecode", "ASCII85Decode", "ASCIIHexDecode", "RunLengthDecode", "DCTDecode", "JPXDecode",
        "CCITTFaxDecode", "JBIG2Decode", "Crypt", "Fl", "AHx", "A85", "LZW", "RL", "DCT", "CCF",
    ];

    private static readonly string[] PdfNames =
    [
        "Type", "Pages", "Page", "Kids", "Parent", "Count", "Catalog", "Contents", "Resources", "MediaBox", "CropBox",
        "Font", "XObject", "Image", "Form", "Subtype", "Filter", "DecodeParms", "Length", "Prev", "Size", "Root", "Info",
        "Encrypt", "ID", "XRef", "ObjStm", "N", "First", "Extends", "W", "Index", "Outlines", "First", "Last", "Next",
        "Names", "Nums", "Limits", "Dests", "PageLabels", "StructTreeRoot", "K", "P", "Pg", "ParentTree", "RoleMap",
        "OCProperties", "AcroForm", "Fields", "Annots", "Rect", "A", "S", "D", "Dest", "Predictor", "Columns", "Colors",
        "BitsPerComponent", "EarlyChange", "Width", "Height", "ColorSpace", "Indexed", "ICCBased", "Separation",
        "DeviceN", "Lab", "CalRGB", "Pattern", "Shading", "FunctionType", "Domain", "Range", "Functions", "Bounds",
        "Encode", "Decode", "Size", "BitsPerSample", "C0", "C1", "ToUnicode", "Encoding", "DescendantFonts", "CIDToGIDMap",
        "FontFile", "FontFile2", "FontFile3", "FontDescriptor", "Widths", "FirstChar", "LastChar", "W2", "DW",
        "CIDSystemInfo", "Type0", "Type1", "Type3", "TrueType", "CIDFontType0", "CIDFontType2", "Identity-H", "O", "U",
        "OE", "UE", "V", "R", "CF", "StmF", "StrF", "StdCF", "AESV2", "AESV3", "P", "Perms", "EncryptMetadata", "Sig",
        "ByteRange", "Contents", "Reference", "Cert", "SubFilter", "adbe.pkcs7.detached", "ETSI.CAdES.detached",
        "Linearized", "Pages", "Legal", "Extensions", "ExtGState", "SMask", "G", "BM", "OC", "OCGs", "Properties",
    ];

    private readonly Random _random;
    private readonly bool _pdfAware;
    private readonly IReadOnlyList<byte[]> _tokens;
    private readonly int _maxSize;

    /// <summary>
    ///     Initializes a new instance of the <see cref="Mutator"/> class.
    /// </summary>
    /// <param name="random">The random source.</param>
    /// <param name="pdfAware">Whether to apply the PDF-aware mutations.</param>
    /// <param name="tokens">Target-specific tokens that may be inserted.</param>
    /// <param name="maxSize">The largest input to produce.</param>
    public Mutator(Random random, bool pdfAware, IReadOnlyList<byte[]> tokens, int maxSize)
    {
        _random = random;
        _pdfAware = pdfAware;
        _tokens = tokens;
        _maxSize = maxSize;
    }

    /// <summary>
    ///     Produces a mutated copy of an input.
    /// </summary>
    /// <param name="source">The input to mutate.</param>
    /// <param name="corpus">The corpus, for splicing.</param>
    /// <returns>The mutated input.</returns>
    public byte[] Mutate(byte[] source, IReadOnlyList<byte[]> corpus)
    {
        var data = new List<byte>(source);
        var rounds = 1 + (int)Math.Pow(_random.NextDouble(), 2.5) * 6;
        rounds = 1 + _random.Next(rounds);
        for (var i = 0; i < rounds; i++)
        {
            ApplyOne(data, corpus);
        }

        if (data.Count > _maxSize)
        {
            data.RemoveRange(_maxSize, data.Count - _maxSize);
        }

        return [.. data];
    }

    private void ApplyOne(List<byte> data, IReadOnlyList<byte[]> corpus)
    {
        var choices = _pdfAware ? 26 : 14;
        if (data.Count == 0)
        {
            InsertRandom(data);
            return;
        }

        switch (_random.Next(choices))
        {
            case 0: FlipBits(data); break;
            case 1: data[_random.Next(data.Count)] = (byte)_random.Next(256); break;
            case 2: OverwriteInteger(data); break;
            case 3: AddToInteger(data); break;
            case 4: DeleteRange(data); break;
            case 5: DuplicateRange(data); break;
            case 6: InsertRandom(data); break;
            case 7: Splice(data, corpus); break;
            case 8: Truncate(data); break;
            case 9: SwapRanges(data); break;
            case 10: InsertToken(data); break;
            case 11: TweakDecimal(data); break;
            case 12: FillRange(data); break;
            case 13: ShiftRange(data); break;
            case 14: TweakStartXref(data); break;
            case 15: TweakXrefEntry(data); break;
            case 16: TweakLength(data); break;
            case 17: TweakFilter(data); break;
            case 18: RedirectReference(data); break;
            case 19: InsertNesting(data); break;
            case 20: TweakKeyedNumber(data); break;
            case 21: DeleteToken(data); break;
            case 22: DuplicateToken(data); break;
            case 23: SwapName(data); break;
            case 24: SelfReferenceKids(data); break;
            default: TweakDecimal(data); break;
        }
    }

    private void FlipBits(List<byte> data)
    {
        var count = 1 + _random.Next(4);
        for (var i = 0; i < count; i++)
        {
            data[_random.Next(data.Count)] ^= (byte)(1 << _random.Next(8));
        }
    }

    private void OverwriteInteger(List<byte> data)
    {
        var width = 1 << _random.Next(4);
        if (data.Count < width)
        {
            return;
        }

        var value = InterestingNumbers[_random.Next(InterestingNumbers.Length)];
        var offset = _random.Next(data.Count - width + 1);
        var buffer = new byte[8];
        BinaryPrimitives.WriteInt64LittleEndian(buffer, value);
        var bytes = buffer.AsSpan(0, width).ToArray();
        if (_random.Next(2) == 0)
        {
            Array.Reverse(bytes);
        }

        for (var i = 0; i < width; i++)
        {
            data[offset + i] = bytes[i];
        }
    }

    private void AddToInteger(List<byte> data)
    {
        var width = 1 << _random.Next(3);
        if (data.Count < width)
        {
            return;
        }

        var offset = _random.Next(data.Count - width + 1);
        var delta = _random.Next(-35, 36);
        var big = _random.Next(2) == 0;
        long value = 0;
        for (var i = 0; i < width; i++)
        {
            var index = big ? offset + i : offset + width - 1 - i;
            value = (value << 8) | data[index];
        }

        value += delta;
        for (var i = 0; i < width; i++)
        {
            var index = big ? offset + width - 1 - i : offset + i;
            data[index] = (byte)value;
            value >>= 8;
        }
    }

    private void DeleteRange(List<byte> data)
    {
        var length = Math.Min(data.Count, 1 + _random.Next(Math.Max(1, Math.Min(data.Count, 64))) * (_random.Next(8) == 0 ? 16 : 1));
        data.RemoveRange(_random.Next(data.Count - length + 1), length);
    }

    private void DuplicateRange(List<byte> data)
    {
        var length = Math.Min(data.Count, 1 + _random.Next(Math.Min(data.Count, 256)));
        var start = _random.Next(data.Count - length + 1);
        var copy = data.GetRange(start, length);
        var repeat = _random.Next(6) == 0 ? 2 + _random.Next(200) : 1;
        for (var i = 0; i < repeat && data.Count < _maxSize; i++)
        {
            data.InsertRange(_random.Next(data.Count + 1), copy);
        }
    }

    private void InsertRandom(List<byte> data)
    {
        var length = 1 + _random.Next(32);
        var bytes = new byte[length];
        _random.NextBytes(bytes);
        data.InsertRange(_random.Next(data.Count + 1), bytes);
    }

    private void Splice(List<byte> data, IReadOnlyList<byte[]> corpus)
    {
        if (corpus.Count == 0)
        {
            return;
        }

        var other = corpus[_random.Next(corpus.Count)];
        if (other.Length == 0)
        {
            return;
        }

        var length = 1 + _random.Next(Math.Min(other.Length, 4096));
        var from = _random.Next(other.Length - length + 1);
        var chunk = other.AsSpan(from, length).ToArray();
        if (_random.Next(2) == 0)
        {
            var at = _random.Next(data.Count + 1);
            data.InsertRange(at, chunk);
        }
        else
        {
            var at = _random.Next(data.Count);
            var overwrite = Math.Min(length, data.Count - at);
            data.RemoveRange(at, overwrite);
            data.InsertRange(at, chunk);
        }
    }

    private void Truncate(List<byte> data)
    {
        if (data.Count < 2)
        {
            return;
        }

        var keep = _random.Next(data.Count);
        data.RemoveRange(keep, data.Count - keep);
    }

    private void SwapRanges(List<byte> data)
    {
        if (data.Count < 4)
        {
            return;
        }

        var length = 1 + _random.Next(Math.Min(data.Count / 2, 64));
        var a = _random.Next(data.Count - length + 1);
        var b = _random.Next(data.Count - length + 1);
        for (var i = 0; i < length; i++)
        {
            (data[a + i], data[b + i]) = (data[b + i], data[a + i]);
        }
    }

    private void InsertToken(List<byte> data)
    {
        if (_tokens.Count == 0)
        {
            InsertRandom(data);
            return;
        }

        var token = _tokens[_random.Next(_tokens.Count)];
        var at = _random.Next(data.Count + 1);
        if (_random.Next(2) == 0)
        {
            var overwrite = Math.Min(token.Length, data.Count - at);
            data.RemoveRange(at, overwrite);
        }

        data.InsertRange(at, token);
    }

    private void FillRange(List<byte> data)
    {
        var length = Math.Min(data.Count, 1 + _random.Next(64));
        var at = _random.Next(data.Count - length + 1);
        var value = (byte)(_random.Next(3) switch { 0 => 0, 1 => 0xFF, _ => _random.Next(256) });
        for (var i = 0; i < length; i++)
        {
            data[at + i] = value;
        }
    }

    private void ShiftRange(List<byte> data)
    {
        // Insert or remove one byte, which shifts every offset after it and so breaks cross-reference tables.
        var at = _random.Next(data.Count);
        if (_random.Next(2) == 0)
        {
            data.Insert(at, (byte)_random.Next(256));
        }
        else
        {
            data.RemoveAt(at);
        }
    }

    // ---- decimal numbers -------------------------------------------------------------------------------------

    private void TweakDecimal(List<byte> data)
    {
        var runs = FindDigitRuns(data, 6);
        if (runs.Count == 0)
        {
            OverwriteInteger(data);
            return;
        }

        var (start, length) = runs[_random.Next(runs.Count)];
        ReplaceRange(data, start, length, NextNumberText(data, start, length));
    }

    private string NextNumberText(List<byte> data, int start, int length)
    {
        if (_random.Next(3) == 0 && length < 15)
        {
            var current = long.Parse(Encoding.ASCII.GetString(data.GetRange(start, length).ToArray()), System.Globalization.CultureInfo.InvariantCulture);
            return (current + _random.Next(-5, 6)).ToString(System.Globalization.CultureInfo.InvariantCulture);
        }

        return InterestingText[_random.Next(InterestingText.Length)];
    }

    private List<(int Start, int Length)> FindDigitRuns(List<byte> data, int sample)
    {
        // Sample a few random positions instead of scanning the whole input.
        var result = new List<(int, int)>();
        var random = _random;
        for (var tries = 0; tries < sample * 8 && result.Count < sample && data.Count > 0; tries++)
        {
            var at = random.Next(data.Count);
            if (!IsDigit(data[at]))
            {
                continue;
            }

            var start = at;
            while (start > 0 && IsDigit(data[start - 1]))
            {
                start--;
            }

            var end = at;
            while (end + 1 < data.Count && IsDigit(data[end + 1]))
            {
                end++;
            }

            result.Add((start, end - start + 1));
        }

        return result;
    }

    private static bool IsDigit(byte b) => b is >= (byte)'0' and <= (byte)'9';

    private static void ReplaceRange(List<byte> data, int start, int length, string text)
    {
        data.RemoveRange(start, length);
        data.InsertRange(start, Encoding.ASCII.GetBytes(text));
    }

    // ---- PDF-aware mutations ---------------------------------------------------------------------------------

    private int FindRandom(List<byte> data, string pattern)
    {
        // Find a random occurrence of the pattern, or -1.
        var bytes = Encoding.ASCII.GetBytes(pattern);
        var span = System.Runtime.InteropServices.CollectionsMarshal.AsSpan(data);
        var positions = new List<int>();
        var offset = 0;
        while (positions.Count < 64)
        {
            var at = span[offset..].IndexOf(bytes);
            if (at < 0)
            {
                break;
            }

            positions.Add(offset + at);
            offset += at + bytes.Length;
        }

        return positions.Count == 0 ? -1 : positions[_random.Next(positions.Count)];
    }

    private string PickNumber() => _random.Next(4) switch
    {
        0 => InterestingText[_random.Next(InterestingText.Length)],
        1 => _random.Next(0, 4000).ToString(System.Globalization.CultureInfo.InvariantCulture),
        2 => "0",
        _ => InterestingNumbers[_random.Next(InterestingNumbers.Length)].ToString(System.Globalization.CultureInfo.InvariantCulture),
    };

    private void ReplaceNumberAfter(List<byte> data, string keyword)
    {
        var at = FindRandom(data, keyword);
        if (at < 0)
        {
            TweakDecimal(data);
            return;
        }

        var start = at + keyword.Length;
        while (start < data.Count && data[start] is (byte)' ' or (byte)'\r' or (byte)'\n')
        {
            start++;
        }

        var end = start;
        while (end < data.Count && (IsDigit(data[end]) || data[end] is (byte)'-' or (byte)'+' or (byte)'.'))
        {
            end++;
        }

        ReplaceRange(data, start, end - start, PickNumber());
    }

    private void TweakStartXref(List<byte> data) => ReplaceNumberAfter(data, "startxref");

    private void TweakLength(List<byte> data) => ReplaceNumberAfter(data, "/Length ");

    private void TweakKeyedNumber(List<byte> data)
    {
        string[] keys = ["/N ", "/First ", "/Size ", "/Count ", "/Prev ", "/W ", "/Index ", "/Columns ", "/Predictor ", "/Colors ", "/BitsPerComponent ", "/Width ", "/Height ", "/V ", "/R ", "/Length1 ", "/FirstChar ", "/LastChar ", "/EarlyChange ", "/Extends "];
        ReplaceNumberAfter(data, keys[_random.Next(keys.Length)]);
    }

    private void TweakXrefEntry(List<byte> data)
    {
        // A classic cross-reference entry is "nnnnnnnnnn ggggg n"; change its offset.
        var at = FindRandom(data, " 00000 n");
        if (at < 10)
        {
            at = FindRandom(data, " 00000 f");
        }

        if (at < 10)
        {
            TweakDecimal(data);
            return;
        }

        var text = _random.Next(4) switch
        {
            0 => "0000000000",
            1 => "9999999999",
            2 => (_random.Next(0, 4000)).ToString("D10", System.Globalization.CultureInfo.InvariantCulture),
            _ => "2147483647",
        };
        for (var i = 0; i < 10; i++)
        {
            data[at - 10 + i] = (byte)text[i];
        }
    }

    private void TweakFilter(List<byte> data)
    {
        var at = FindRandom(data, "/Filter");
        if (at < 0)
        {
            InsertKeyIntoDictionary(data, "/Filter " + FilterChain());
            return;
        }

        // Replace the value that follows /Filter (a name or an array) with a random chain.
        var start = at + "/Filter".Length;
        var end = start;
        while (end < data.Count && data[end] is (byte)' ' or (byte)'\r' or (byte)'\n')
        {
            end++;
        }

        var valueStart = end;
        if (end < data.Count && data[end] == (byte)'[')
        {
            while (end < data.Count && data[end] != (byte)']')
            {
                end++;
            }

            end = Math.Min(data.Count, end + 1);
        }
        else if (end < data.Count && data[end] == (byte)'/')
        {
            end++;
            while (end < data.Count && !IsDelimiter(data[end]))
            {
                end++;
            }
        }

        ReplaceRange(data, valueStart, end - valueStart, FilterChain());
    }

    private string FilterChain()
    {
        var count = _random.Next(4) == 0 ? 2 + _random.Next(40) : 1 + _random.Next(3);
        var names = Enumerable.Range(0, count).Select(_ => "/" + FilterNames[_random.Next(FilterNames.Length)]);
        return count == 1 && _random.Next(2) == 0 ? names.First() : "[" + string.Join(' ', names) + "]";
    }

    private void InsertKeyIntoDictionary(List<byte> data, string text)
    {
        var at = FindRandom(data, "<<");
        if (at < 0)
        {
            return;
        }

        data.InsertRange(at + 2, Encoding.ASCII.GetBytes(" " + text + " "));
    }

    private static bool IsDelimiter(byte b) => b is (byte)' ' or (byte)'\r' or (byte)'\n' or (byte)'\t' or (byte)'/' or (byte)'[' or (byte)']' or (byte)'<' or (byte)'>' or (byte)'(' or (byte)')';

    private void RedirectReference(List<byte> data)
    {
        // Find " g R" and replace the object number before it with another small object number.
        var at = FindRandom(data, " 0 R");
        if (at < 1)
        {
            TweakDecimal(data);
            return;
        }

        var end = at;
        var start = end;
        while (start > 0 && IsDigit(data[start - 1]))
        {
            start--;
        }

        if (start == end)
        {
            return;
        }

        var number = _random.Next(3) == 0 ? InterestingNumbers[_random.Next(InterestingNumbers.Length)].ToString(System.Globalization.CultureInfo.InvariantCulture) : _random.Next(0, 40).ToString(System.Globalization.CultureInfo.InvariantCulture);
        ReplaceRange(data, start, end - start, number);
    }

    private void InsertNesting(List<byte> data)
    {
        var depth = _random.Next(5) switch { 0 => 100 + _random.Next(100), 1 => 1000 + _random.Next(2000), 2 => 20_000 + _random.Next(30_000), _ => 10 + _random.Next(60) };
        depth = Math.Min(depth, Math.Max(1, (_maxSize - data.Count) / 4));
        var open = _random.Next(5) switch { 0 => "<<", 1 => "[", 2 => "<< /K ", 3 => "<< /Kids [", _ => "[ " };
        var close = open switch { "<<" => ">>", "[" => "]", "<< /K " => " >>", "<< /Kids [" => "] >>", _ => " ]" };
        var builder = new StringBuilder();
        for (var i = 0; i < depth; i++)
        {
            builder.Append(open);
        }

        if (_random.Next(2) == 0)
        {
            for (var i = 0; i < depth; i++)
            {
                builder.Append(close);
            }
        }

        var at = _random.Next(data.Count + 1);
        data.InsertRange(at, Encoding.ASCII.GetBytes(builder.ToString()));
    }

    private void DeleteToken(List<byte> data)
    {
        var (start, end) = RandomToken(data);
        if (end > start)
        {
            data.RemoveRange(start, end - start);
        }
    }

    private void DuplicateToken(List<byte> data)
    {
        var (start, end) = RandomToken(data);
        if (end <= start)
        {
            return;
        }

        var token = data.GetRange(start, end - start);
        var repeat = 1 + _random.Next(_random.Next(8) == 0 ? 500 : 3);
        for (var i = 0; i < repeat && data.Count < _maxSize; i++)
        {
            data.InsertRange(end, [(byte)' ', .. token]);
        }
    }

    private (int Start, int End) RandomToken(List<byte> data)
    {
        var at = _random.Next(data.Count);
        var start = at;
        while (start > 0 && !IsWhite(data[start - 1]))
        {
            start--;
        }

        var end = at;
        while (end < data.Count && !IsWhite(data[end]))
        {
            end++;
        }

        return (start, Math.Min(end, start + 64));
    }

    private static bool IsWhite(byte b) => b is (byte)' ' or (byte)'\r' or (byte)'\n' or (byte)'\t' or 0 or 12;

    private void SwapName(List<byte> data)
    {
        // Replace a random /Name with another well-known PDF name.
        for (var tries = 0; tries < 8; tries++)
        {
            var at = FindRandom(data, "/");
            if (at < 0)
            {
                return;
            }

            var end = at + 1;
            while (end < data.Count && !IsDelimiter(data[end]))
            {
                end++;
            }

            if (end == at + 1)
            {
                continue;
            }

            ReplaceRange(data, at + 1, end - at - 1, PdfNames[_random.Next(PdfNames.Length)]);
            return;
        }
    }

    private void SelfReferenceKids(List<byte> data)
    {
        var at = FindRandom(data, "/Kids");
        if (at < 0)
        {
            at = FindRandom(data, "/K ");
        }

        if (at < 0)
        {
            InsertKeyIntoDictionary(data, "/Kids [" + string.Concat(Enumerable.Range(0, 1 + _random.Next(3)).Select(_ => $" {_random.Next(1, 12)} 0 R")) + " ]");
            return;
        }

        var text = _random.Next(3) switch
        {
            0 => "/Kids [1 0 R 2 0 R 3 0 R]",
            1 => "/Kids [" + string.Concat(Enumerable.Range(0, 1 + _random.Next(8)).Select(_ => $" {_random.Next(1, 12)} 0 R")) + " ]",
            _ => "/K [" + string.Concat(Enumerable.Range(0, 1 + _random.Next(8)).Select(_ => $" {_random.Next(1, 12)} 0 R")) + " ]",
        };
        data.InsertRange(at, Encoding.ASCII.GetBytes(text + " "));
    }
}
