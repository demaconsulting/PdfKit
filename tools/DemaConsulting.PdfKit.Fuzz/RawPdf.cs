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

using System.Globalization;
using System.Text;

namespace DemaConsulting.PdfKit.Fuzz;

/// <summary>
///     Writes a whole PDF file from object bodies given in PDF syntax, so that a seed can hold entries the library's
///     writer never produces (a hostile document in its raw form).
/// </summary>
internal sealed class RawPdf
{
    private readonly List<(int Number, byte[] Body)> _objects = [];

    /// <summary>
    ///     Adds an object, written in the order of the calls.
    /// </summary>
    /// <param name="number">The object number (1 or more); object 1 is the catalog.</param>
    /// <param name="body">The text of the object in PDF syntax.</param>
    /// <returns>This writer.</returns>
    public RawPdf Object(int number, string body)
    {
        _objects.Add((number, Encoding.Latin1.GetBytes(body)));
        return this;
    }

    /// <summary>
    ///     Adds a stream object.
    /// </summary>
    /// <param name="number">The object number.</param>
    /// <param name="entries">The dictionary entries other than <c>/Length</c>.</param>
    /// <param name="data">The stream data.</param>
    /// <returns>This writer.</returns>
    public RawPdf Stream(int number, string entries, string data)
    {
        var length = Encoding.Latin1.GetByteCount(data);
        return Object(number, $"<< {entries} /Length {length.ToString(CultureInfo.InvariantCulture)} >>\nstream\n{data}\nendstream");
    }

    /// <summary>
    ///     Writes the file with a cross-reference table.
    /// </summary>
    /// <returns>The bytes.</returns>
    public byte[] ToBytes()
    {
        using var output = new MemoryStream();
        Write(output, "%PDF-1.7\n%\u00e2\u00e3\u00cf\u00d3\n");
        var offsets = new Dictionary<int, long>();
        foreach (var (number, body) in _objects)
        {
            offsets[number] = output.Position;
            Write(output, $"{number.ToString(CultureInfo.InvariantCulture)} 0 obj\n");
            output.Write(body);
            Write(output, "\nendobj\n");
        }

        var size = (_objects.Count == 0 ? 0 : _objects.Max(o => o.Number)) + 1;
        var xref = output.Position;
        Write(output, $"xref\n0 {size.ToString(CultureInfo.InvariantCulture)}\n0000000000 65535 f \n");
        for (var number = 1; number < size; number++)
        {
            Write(output, offsets.TryGetValue(number, out var offset)
                ? $"{offset.ToString("D10", CultureInfo.InvariantCulture)} 00000 n \n"
                : "0000000000 65535 f \n");
        }

        Write(output, $"trailer\n<< /Size {size.ToString(CultureInfo.InvariantCulture)} /Root 1 0 R >>\nstartxref\n{xref.ToString(CultureInfo.InvariantCulture)}\n%%EOF\n");
        return output.ToArray();
    }

    private static void Write(Stream output, string text) => output.Write(Encoding.Latin1.GetBytes(text));
}

/// <summary>
///     Raw documents that exercise the inspection readers: fonts, JavaScript in every place, viewer preferences, and
///     a linearization parameter dictionary.
/// </summary>
internal static class InspectionSeeds
{
    /// <summary>
    ///     Builds the documents.
    /// </summary>
    /// <returns>The documents.</returns>
    public static IEnumerable<byte[]> Documents()
    {
        yield return JavaScript();
        yield return Fonts();
        yield return Linearized(0, true);
        yield return Linearized(37, false);
        yield return HostileLinearization();
        yield return Preferences("/PrintPageRange [1 3 5 7 9 9] /NumCopies 3 /Enforce [/PrintScaling] /Direction /R2L /ViewArea /CropBox /ViewClip /ArtBox /PrintArea /BleedBox /PrintClip /TrimBox /PrintScaling /None /Duplex /DuplexFlipLongEdge /PickTrayByPDFSize true /NonFullScreenPageMode /UseThumbs /DisplayDocTitle true /HideToolbar true /HideMenubar false /HideWindowUI true /FitWindow true /CenterWindow true", "/PageLayout /TwoColumnLeft /PageMode /UseOutlines");
        yield return Preferences("/PrintPageRange [5 1 -3 2147483647 0] /NumCopies -1 /Enforce /PrintScaling /Direction 7 /ViewArea (x) /PrintScaling [1] /Duplex null /HideToolbar 3 /NonFullScreenPageMode /FullScreen", "/PageLayout /Bogus /PageMode 4");
    }

    private static byte[] Preferences(string entries, string catalog) => new RawPdf()
        .Object(1, $"<< /Type /Catalog /Pages 2 0 R {catalog} /ViewerPreferences << {entries} >> >>")
        .Object(2, "<< /Type /Pages /Kids [3 0 R] /Count 1 >>")
        .Object(3, "<< /Type /Page /Parent 2 0 R /MediaBox [0 0 612 792] >>")
        .ToBytes();

    /// <summary>
    ///     A first object whose parameters are all hostile; the file reads as not linearized (a negative length).
    /// </summary>
    private static byte[] HostileLinearization() => new RawPdf()
        .Object(4, "<< /Linearized 1.5 /L -5 /H [1 2 3 4 5] /O 999999 /E 0 /N 2147483647 /T 1e30 >>")
        .Object(1, "<< /Type /Catalog /Pages 2 0 R >>")
        .Object(2, "<< /Type /Pages /Kids [6 0 R] /Count 1 >>")
        .Object(6, "<< /Type /Page /Parent 2 0 R /MediaBox [0 0 612 792] >>")
        .Stream(7, "/S 20", "hint")
        .ToBytes();

    /// <summary>
    ///     Builds a linearized file with the two cross-reference sections of the layout of the specification: the
    ///     first-page section right after the parameter dictionary (ending with <c>startxref 0</c>, and naming the main
    ///     section with <c>/Prev</c>), and the main section at the end (whose <c>startxref</c> points at the first one).
    ///     The numbers have a fixed width, so that the offsets are known after one pass.
    /// </summary>
    /// <param name="lengthError">What is added to the recorded <c>/L</c>, so that it differs from the length of the file.</param>
    /// <param name="expectedValid">Whether <see cref="PdfLinearization.IsValid"/> must be true (the seed is checked).</param>
    /// <returns>The bytes.</returns>
    private static byte[] Linearized(long lengthError, bool expectedValid)
    {
        long[] layout = new long[8];
        var text = string.Empty;
        for (var pass = 0; pass < 3; pass++)
        {
            (text, layout) = AssembleLinearized(layout, text.Length + lengthError);
        }

        var bytes = Encoding.Latin1.GetBytes(text);
        using var document = PdfDocument.Open(bytes);
        var linearization = document.Linearization;
        if (linearization is null || linearization.IsValid != expectedValid || linearization.HasMatchingFileLength != (lengthError == 0))
        {
            throw new InvalidOperationException($"The linearized seed (length error {lengthError}) does not read as the linearization it is meant to be: {linearization}.");
        }

        return bytes;
    }

    private static (string Text, long[] Layout) AssembleLinearized(long[] previous, long recordedLength)
    {
        // The layout: 0 first-page section, 1 main section, 2 first entry of the main table, 3 end of the first page,
        // 4 hint offset, 5 hint length, 6 catalog, 7 page
        static string Number(long value) => value.ToString("D10", CultureInfo.InvariantCulture);
        static string Entry(long offset) => $"{Number(offset)} 00000 n \n";
        var text = new StringBuilder("%PDF-1.7\n%\u00e2\u00e3\u00cf\u00d3\n");
        var linearization = text.Length;
        text.Append($"2 0 obj\n<< /Linearized 1 /L {Number(recordedLength)} /H [{Number(previous[4])} {Number(previous[5])}] /O 4 /E {Number(previous[3])} /N 1 /T {Number(previous[2])} >>\nendobj\n");
        var firstXref = text.Length;
        text.Append($"xref\n2 4\n{Entry(linearization)}{Entry(previous[6])}{Entry(previous[7])}{Entry(previous[4])}");
        text.Append($"trailer\n<< /Size 6 /Root 3 0 R /Prev {Number(previous[1])} >>\nstartxref\n0\n%%EOF\n");
        var catalog = text.Length;
        text.Append("3 0 obj\n<< /Type /Catalog /Pages 1 0 R >>\nendobj\n");
        var page = text.Length;
        text.Append("4 0 obj\n<< /Type /Page /Parent 1 0 R >>\nendobj\n");
        var hint = text.Length;
        text.Append("5 0 obj\n<< /Length 4 >>\nstream\nhint\nendstream\nendobj\n");
        var hintLength = text.Length - hint;
        var endOfFirst = text.Length;
        var pagesRoot = text.Length;
        text.Append("1 0 obj\n<< /Type /Pages /Kids [4 0 R] /Count 1 /MediaBox [0 0 612 792] >>\nendobj\n");
        var mainXref = text.Length;
        const string MainHeader = "xref\n0 2\n";
        text.Append(MainHeader).Append("0000000000 65535 f \n").Append(Entry(pagesRoot));
        text.Append($"trailer\n<< /Size 6 >>\nstartxref\n{firstXref.ToString(CultureInfo.InvariantCulture)}\n%%EOF\n");
        return (text.ToString(), [firstXref, mainXref, mainXref + MainHeader.Length, endOfFirst, hint, hintLength, catalog, page]);
    }

    private static byte[] JavaScript() => new RawPdf()
        .Object(1, "<< /Type /Catalog /Pages 2 0 R /Names << /JavaScript 10 0 R >> /OpenAction 13 0 R /AA << /WC 14 0 R /WS 15 0 R /DS 16 0 R /WP 17 0 R /DP 18 0 R >> /AcroForm << /Fields [20 0 R 21 0 R 22 0 R] >> >>")
        .Object(2, "<< /Type /Pages /Kids [3 0 R] /Count 1 >>")
        .Object(3, "<< /Type /Page /Parent 2 0 R /MediaBox [0 0 612 792] /Annots [23 0 R 20 0 R] /AA << /O 24 0 R /C 25 0 R >> >>")
        .Object(10, "<< /Kids [11 0 R 12 0 R] /Limits [(a) (z)] >>")
        .Object(11, "<< /Names [(a) 30 0 R (b) 31 0 R (c) 32 0 R] /Limits [(a) (c)] >>")
        .Object(12, "<< /Names [(x) 33 0 R] /Kids [10 0 R] >>")
        .Object(13, "<< /Type /Action /S /JavaScript /JS (app.alert\\('open'\\);) /Next [30 0 R 31 0 R] >>")
        .Object(14, "<< /S /JavaScript /JS <FEFF0063006C006F00730065> >>")
        .Object(15, "<< /S /JavaScript /JS 35 0 R /Next 15 0 R >>")
        .Object(16, "<< /S /JavaScript /JS 99 0 R >>")
        .Object(17, "<< /S /JavaScript /JS [(a) (b)] >>")
        .Object(18, "<< /S /JavaScript >>")
        .Object(20, "<< /Type /Annot /Subtype /Widget /FT /Tx /T (total) /Rect [0 0 10 10] /AA << /K 30 0 R /F 31 0 R /V 32 0 R /C 33 0 R >> /A 34 0 R >>")
        .Object(21, "<< /FT /Tx /T (loose) /Kids [20 0 R 21 0 R] /AA << /C 30 0 R >> >>")
        .Object(22, "<< /FT /Btn /T (button) /A << /S /JavaScript /JS (x) /Next << /S /JavaScript /JS (y) /Next << /S /JavaScript /JS (z) >> >> >> >>")
        .Object(23, "<< /Type /Annot /Subtype /Link /Rect [0 0 10 10] /A 30 0 R /AA << /E 31 0 R /X 32 0 R >> >>")
        .Object(24, "<< /S /JavaScript /JS (pageOpened\\(\\)) >>")
        .Object(25, "<< /S /JavaScript /JS (pageClosed\\(\\)) >>")
        .Object(30, "<< /S /JavaScript /JS (one\\(\\);) /Next 31 0 R >>")
        .Object(31, "<< /S /JavaScript /JS (two\\(\\);) /Next [30 0 R 32 0 R 31 0 R] >>")
        .Object(32, "<< /S /JavaScript /JS 35 0 R /Next 30 0 R >>")
        .Object(33, "<< /S /GoTo /Next 30 0 R >>")
        .Object(34, "<< /S /JavaScript /JS (\\376\\377\\000a\\000b) >>")
        .Stream(35, "/Filter /ASCIIHexDecode", "6170702E616C657274282778272921203E")
        .ToBytes();

    private static byte[] Fonts() => new RawPdf()
        .Object(1, "<< /Type /Catalog /Pages 2 0 R >>")
        .Object(2, "<< /Type /Pages /Kids [3 0 R 4 0 R] /Count 2 /Resources << /Font << /Fp 10 0 R >> >> >>")
        .Object(3, "<< /Type /Page /Parent 2 0 R /MediaBox [0 0 612 792] /Resources 5 0 R /Annots [6 0 R] >>")
        .Object(4, "<< /Type /Page /Parent 2 0 R /MediaBox [0 0 612 792] /Resources 5 0 R >>")
        .Object(5, "<< /Font << /F1 10 0 R /F2 11 0 R /F3 12 0 R /F4 13 0 R /F5 5 0 R >> /XObject << /Fm1 14 0 R /Fm2 14 0 R >> /Pattern << /P1 15 0 R >> /ExtGState << /G1 << /Font [10 0 R 11 0 R] >> >> >>")
        .Object(6, "<< /Type /Annot /Subtype /FreeText /Rect [0 0 10 10] /DA (/Helv 12 Tf 0 g) /AP << /N 14 0 R >> >>")
        .Object(10, "<< /Type /Font /Subtype /Type1 /BaseFont /ABCDEF+Helvetica /FontDescriptor 20 0 R >>")
        .Object(11, "<< /Type /Font /Subtype /TrueType /BaseFont /Arial /FirstChar 32 /LastChar 33 /Widths [1 2] /FontDescriptor << /FontFile2 21 0 R /Flags 32 >> >>")
        .Object(12, "<< /Type /Font /Subtype /Type0 /BaseFont /Cid /Encoding /Identity-H /DescendantFonts [ << /Type /Font /Subtype /CIDFontType2 /BaseFont /Cid /FontDescriptor 20 0 R >> ] >>")
        .Object(13, "<< /Type /Font /Subtype /Type3 /FontBBox [0 0 1 1] /FontMatrix [1 0 0 1 0 0] /CharProcs << /a 22 0 R >> /Encoding << /Differences [97 /a] >> /Resources << /Font << /Inner 10 0 R /Self 13 0 R >> >> >>")
        .Object(14, "<< /Type /XObject /Subtype /Form /BBox [0 0 10 10] /Resources << /Font << /Ff 10 0 R >> /XObject << /Fm1 14 0 R >> >> /Length 0 >>\nstream\n\nendstream")
        .Object(15, "<< /Type /Pattern /PatternType 1 /PaintType 1 /TilingType 1 /BBox [0 0 5 5] /XStep 5 /YStep 5 /Resources << /Font << /Fq 11 0 R >> >> /Length 0 >>\nstream\n\nendstream")
        .Object(20, "<< /Type /FontDescriptor /FontName /ABCDEF+Helvetica /Flags 32 /FontFile3 23 0 R >>")
        .Stream(21, "/Length1 4", "abcd")
        .Stream(22, "", "1000 0 d0")
        .Stream(23, "/Subtype /Type1C", "abcd")
        .ToBytes();
}
