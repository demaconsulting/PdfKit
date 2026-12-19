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
///     A resolver for documents that consist of direct objects only.
/// </summary>
internal sealed class DirectResolver : IPdfObjectResolver
{
    /// <summary>
    ///     Gets the shared instance.
    /// </summary>
    public static DirectResolver Instance { get; } = new();

    /// <inheritdoc />
    public PdfObject GetObject(PdfObjectId id) => PdfNull.Instance;

    /// <inheritdoc />
    public PdfObject Resolve(PdfObject? value) => value is null or PdfReference ? PdfNull.Instance : value;
}

/// <summary>
///     Target 4: font programs (TrueType and OpenType tables, CFF, Type 1), CMaps and ToUnicode maps, kerning (the
///     kern and GPOS readers), and the subsetting of a fuzzed font.
/// </summary>
/// <remarks>
///     The first input byte chooses how the rest is used: as a font file for <see cref="PdfEmbeddedFont"/> (0), as the
///     font program of a simple TrueType font (1), a CIDFontType2 font (2), a CIDFontType0 font (3), a Type 1 font (4), a
///     Type1C font (5), or as a CMap used both as ToUnicode map and as the encoding of a Type 0 font (6).
/// </remarks>
internal sealed class FontsTarget : FuzzTarget
{
    private const int Modes = 7;

    /// <inheritdoc />
    public override string Name => "fonts";

    /// <inheritdoc />
    public override string Description => "TrueType/OpenType, CFF, Type1, CMap/ToUnicode, kern/GPOS, subsetting";

    /// <inheritdoc />
    public override int MaxInputBytes => 512 * 1024;

    /// <inheritdoc />
    public override IReadOnlyList<byte[]> Tokens { get; } = new[]
    {
        "begincmap", "endcmap", "begincodespacerange", "endcodespacerange", "beginbfchar", "endbfchar", "beginbfrange",
        "endbfrange", "begincidrange", "endcidrange", "beginnotdefrange", "usecmap", "/CIDSystemInfo", "def", "dict",
        "begin", "end", "<0000>", "<FFFF>", "<FEFF>", "<D800DC00>", "<D800>", "100000 begincidrange", "cmap", "glyf", "loca",
        "head", "hhea", "hmtx", "maxp", "GPOS", "kern", "CFF ", "post", "OS/2", "name", "true", "OTTO", "ttcf",
        "eexec", "currentfile", "/CharStrings", "/Subrs", "RD", "-|", "readonly", "/lenIV", "dup",
    }.Select(Encoding.Latin1.GetBytes).ToArray();

    /// <inheritdoc />
    public override IEnumerable<byte[]> Seeds(SeedContext context)
    {
        var fonts = new List<byte[]>();
        foreach (var name in new[] { "OpenSans-Regular.ttf", "SourceSans3-Regular.otf" })
        {
            var data = context.Fixture(name);
            if (data != null)
            {
                fonts.Add(data);
            }
        }

        var sources = new List<byte[]>();
        sources.AddRange(SeedDocuments.Documents(context, includeEncrypted: false));
        sources.AddRange(context.Fixtures("*.pdf"));
        foreach (var pdf in sources)
        {
            foreach (var (mode, data) in ExtractPrograms(pdf))
            {
                yield return Prefix(mode, data);
            }
        }

        foreach (var font in fonts)
        {
            yield return Prefix(0, font);
            yield return Prefix(1, font);
            yield return Prefix(3, font);
        }

        yield return Prefix(6, Encoding.ASCII.GetBytes(
            "/CIDInit /ProcSet findresource begin 12 dict begin begincmap /CMapName /Seed def 1 begincodespacerange <0000> <FFFF> endcodespacerange " +
            "2 beginbfchar <0001> <0041> <0002> <D835DC00> endbfchar 1 beginbfrange <0010> <0020> <0061> endbfrange " +
            "1 begincidrange <0000> <00FF> 0 endcidrange endcmap CMapName currentdict /CMap defineresource pop end end"));
        yield return Prefix(6, Encoding.ASCII.GetBytes(
            "/CIDInit /ProcSet findresource begin 12 dict begin begincmap /CMapName /Seed2 def /Identity-H usecmap 1 begincodespacerange <00> <80> endcodespacerange " +
            "1 begincodespacerange <8140> <FEFF> endcodespacerange 2 beginnotdefrange <00> <1F> 1 endnotdefrange endcmap end end"));
    }

    /// <inheritdoc />
    public override void Run(byte[] input)
    {
        if (input.Length < 2)
        {
            return;
        }

        var data = input.AsMemory(1);
        switch (input[0] % Modes)
        {
            case 0:
                EmbeddedFont(data.ToArray());
                break;
            case 6:
                CMap(data);
                break;
            default:
                DocumentFont(input[0] % Modes, data);
                break;
        }
    }

    private static byte[] Prefix(int mode, byte[] data) => [(byte)mode, .. data];

    private static List<(int Mode, byte[] Data)> ExtractPrograms(byte[] pdf)
    {
        var results = new List<(int Mode, byte[] Data)>();
        try
        {
            using var document = PdfDocument.Open(pdf, SeedDocuments.UserPassword);
            foreach (var id in document.Revisions.SelectMany(r => r.DefinedObjects).Distinct())
            {
                if (document.GetObject(id) is not PdfDictionary dictionary)
                {
                    continue;
                }

                foreach (var (key, modes) in new[] { ("FontFile2", new[] { 1, 2, 0 }), ("FontFile3", new[] { 3, 5, 0 }), ("FontFile", new[] { 4 }), ("ToUnicode", new[] { 6 }) })
                {
                    if (document.Resolve(dictionary.Get(key)) is PdfStream stream)
                    {
                        var data = stream.GetDecodedData(document);
                        results.AddRange(modes.Select(mode => (mode, data)));
                    }
                }
            }
        }
        catch (PdfException)
        {
            // A fixture that cannot be read yields no seeds.
        }

        return results;
    }

    private static void EmbeddedFont(byte[] data)
    {
        Guard.Strict("GetFaceCount", () => PdfEmbeddedFont.GetFaceCount(data));
        var font = Guard.Strict("PdfEmbeddedFont.Load", () => PdfEmbeddedFont.Load(data));
        if (font == null)
        {
            return;
        }

        Touch.All(font, "embedded-font", allowPdf: true, budget: 200);
        const string sample = "Hello AVATAR To ffi fi \u00C5\u00E9 \u4E2D\u0627\u0928";
        Guard.Strict("MeasureWidth", () => font.MeasureWidth(sample, 12, true));
        Guard.Strict("GetAdvances", () => font.GetAdvances(sample, 12, true));
        Guard.Strict("CanEncode", () => font.CanEncode(sample));
        Guard.Strict("GetKerning", () => font.GetKerning('A', 'V', 12) + font.GetKerning('T', 'o', 12) + font.GetKerning(0x4E2D, 0x4E2D, 12));
        Guard.Strict("GetLineHeight", () => font.GetLineHeight(12));
        for (var codePoint = 0x20; codePoint < 0x80; codePoint += 7)
        {
            var cp = codePoint;
            Guard.Tolerant("TryGetGlyphId", () =>
            {
                if (font.TryGetGlyphId(cp, out var glyph))
                {
                    font.GetAdvanceWidth(glyph);
                    font.GetGlyphKerning(glyph, glyph, 12);
                }
            });
        }

        Guard.Strict("Subset", () =>
        {
            using var document = PdfDocument.Create();
            var content = document.AddPage(PdfPageSize.A4).BeginContent();
            content.BeginText().SetFont(font, 12).MoveText(72, 700).ShowText(sample, true).EndText();
            content.Finish();
            return document.ToArray();
        });
    }

    private static void DocumentFont(int mode, ReadOnlyMemory<byte> data)
    {
        var program = new PdfStream(new PdfDictionary(), data);
        var descriptor = new PdfDictionary
        {
            { "Type", PdfName.Of("FontDescriptor") },
            { "FontName", PdfName.Of("ABCDEF+Fuzz") },
            { "Flags", new PdfInteger(32) },
            { "FontBBox", new PdfArray([new PdfInteger(0), new PdfInteger(-200), new PdfInteger(1000), new PdfInteger(800)]) },
            { "ItalicAngle", new PdfInteger(0) },
            { "Ascent", new PdfInteger(800) },
            { "Descent", new PdfInteger(-200) },
            { "CapHeight", new PdfInteger(700) },
            { "StemV", new PdfInteger(80) },
        };
        PdfDictionary font;
        switch (mode)
        {
            case 1:
                descriptor.Add("FontFile2", program);
                font = SimpleFont("TrueType", descriptor);
                break;
            case 2:
                descriptor.Add("FontFile2", program);
                font = CompositeFont("CIDFontType2", descriptor);
                break;
            case 3:
                program.Dictionary.Add("Subtype", PdfName.Of("CIDFontType0C"));
                descriptor.Add("FontFile3", program);
                font = CompositeFont("CIDFontType0", descriptor);
                break;
            case 4:
                descriptor.Add("FontFile", program);
                font = SimpleFont("Type1", descriptor);
                break;
            default:
                program.Dictionary.Add("Subtype", PdfName.Of("Type1C"));
                descriptor.Add("FontFile3", program);
                font = SimpleFont("Type1", descriptor);
                break;
        }

        Exercise(font, "font" + mode);
    }

    private static void CMap(ReadOnlyMemory<byte> data)
    {
        var cmap = new PdfStream(new PdfDictionary(), data);
        var simple = SimpleFont("Type1", null);
        simple.Add("ToUnicode", cmap);
        Exercise(simple, "tounicode");

        var composite = CompositeFont("CIDFontType2", null);
        composite.Remove("Encoding");
        composite.Add("Encoding", new PdfStream(new PdfDictionary { { "Type", PdfName.Of("CMap") }, { "CMapName", PdfName.Of("Fuzz") } }, data));
        composite.Add("ToUnicode", cmap);
        Exercise(composite, "cmap-encoding");
    }

    private static PdfDictionary SimpleFont(string subtype, PdfDictionary? descriptor)
    {
        var font = new PdfDictionary
        {
            { "Type", PdfName.Of("Font") },
            { "Subtype", PdfName.Of(subtype) },
            { "BaseFont", PdfName.Of(descriptor != null ? "ABCDEF+Fuzz" : "Helvetica") },
            { "FirstChar", new PdfInteger(32) },
            { "LastChar", new PdfInteger(40) },
            { "Widths", new PdfArray(Enumerable.Range(0, 9).Select(i => (PdfObject)new PdfInteger(500 + i))) },
            { "Encoding", PdfName.Of("WinAnsiEncoding") },
        };
        if (descriptor != null)
        {
            font.Add("FontDescriptor", descriptor);
        }

        return font;
    }

    private static PdfDictionary CompositeFont(string cidSubtype, PdfDictionary? descriptor)
    {
        var cid = new PdfDictionary
        {
            { "Type", PdfName.Of("Font") },
            { "Subtype", PdfName.Of(cidSubtype) },
            { "BaseFont", PdfName.Of("ABCDEF+Fuzz") },
            { "CIDSystemInfo", new PdfDictionary { { "Registry", PdfString.FromText("Adobe") }, { "Ordering", PdfString.FromText("Identity") }, { "Supplement", new PdfInteger(0) } } },
            { "DW", new PdfInteger(1000) },
            { "W", new PdfArray([new PdfInteger(1), new PdfArray([new PdfInteger(500), new PdfInteger(600)]), new PdfInteger(10), new PdfInteger(20), new PdfInteger(700)]) },
            { "CIDToGIDMap", PdfName.Of("Identity") },
        };
        if (descriptor != null)
        {
            cid.Add("FontDescriptor", descriptor);
        }

        return new PdfDictionary
        {
            { "Type", PdfName.Of("Font") },
            { "Subtype", PdfName.Of("Type0") },
            { "BaseFont", PdfName.Of("ABCDEF+Fuzz") },
            { "Encoding", PdfName.Of("Identity-H") },
            { "DescendantFonts", new PdfArray([cid]) },
        };
    }

    private static void Exercise(PdfDictionary dictionary, string site)
    {
        var font = Guard.Tolerant($"{site}:PdfDocumentFont.Load", () => PdfDocumentFont.Load(dictionary, DirectResolver.Instance));
        if (font == null)
        {
            return;
        }

        Guard.Tolerant($"{site}:codes", () =>
        {
            for (var code = 0; code < 300; code += 3)
            {
                font.GetUnicode(code);
                font.GetCid(code);
                font.GetGlyphId(code);
                font.GetGlyphName(code);
            }

            font.GetUnicode(0x1234);
            font.GetGlyphId(0xFFFF);
            font.GetUnmappedReason();
            font.ReadCodes([0x00, 0x41, 0x81, 0x40, 0xFF, 0xFE, 0x01]);
            font.ReadCode([0x81], out _);
        });
        Touch.All(font, $"{site}:font", allowPdf: false, budget: 300);
    }
}
