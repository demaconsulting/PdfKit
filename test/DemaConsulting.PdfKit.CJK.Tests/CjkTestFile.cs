using System.Text;

namespace DemaConsulting.PdfKit.CJK.Tests;

/// <summary>
///     Builds small PDF documents whose page shows text with a Type 0 font that names a predefined CMap and has no
///     ToUnicode map and no embedded program, which is what the CJK package decodes.
/// </summary>
internal static class CjkTestFile
{
    /// <summary>
    ///     The code pages that produce the bytes of the legacy CJK encodings; registered once.
    /// </summary>
    static CjkTestFile() => Encoding.RegisterProvider(CodePagesEncodingProvider.Instance);

    /// <summary>
    ///     Finds the folder of the imported data files by walking up from the test's output folder.
    /// </summary>
    /// <returns>The path of <c>src/DemaConsulting.PdfKit.CJK/thirdparty</c>.</returns>
    /// <exception cref="DirectoryNotFoundException">Thrown when the folder is not found above the test output.</exception>
    public static string FindThirdPartyFolder()
    {
        for (var folder = new DirectoryInfo(AppContext.BaseDirectory); folder is not null; folder = folder.Parent)
        {
            var candidate = Path.Combine(folder.FullName, "src", "DemaConsulting.PdfKit.CJK", "thirdparty");
            if (Directory.Exists(candidate))
            {
                return candidate;
            }
        }

        throw new DirectoryNotFoundException("The imported data folder src/DemaConsulting.PdfKit.CJK/thirdparty was not found above the test output.");
    }

    /// <summary>
    ///     Encodes text in an encoding by name.
    /// </summary>
    /// <param name="encoding">A code page number such as <c>932</c>, or <c>utf16be</c> for UTF-16 big-endian.</param>
    /// <param name="text">The text.</param>
    /// <returns>The string bytes.</returns>
    public static byte[] Encode(string encoding, string text) =>
        encoding == "utf16be" ? Encoding.BigEndianUnicode.GetBytes(text) : Encoding.GetEncoding(int.Parse(encoding, System.Globalization.CultureInfo.InvariantCulture)).GetBytes(text);

    /// <summary>
    ///     Builds a one-page document that shows a string with a CJK Type 0 font.
    /// </summary>
    /// <param name="encoding">The font's <c>/Encoding</c> entry, such as <c>/UniJIS-UCS2-H</c>.</param>
    /// <param name="ordering">The ordering of the CIDFont's character collection (registry Adobe), such as <c>Japan1</c>.</param>
    /// <param name="subtype">The CIDFont subtype, <c>CIDFontType0</c> or <c>CIDFontType2</c>.</param>
    /// <param name="shown">The bytes of the string the page shows.</param>
    /// <returns>The bytes of the document.</returns>
    public static byte[] Build(string encoding, string ordering, string subtype, byte[] shown)
    {
        var content = $"BT /F1 12 Tf 10 100 Td <{Convert.ToHexString(shown)}> Tj ET";
        var objects = new[]
        {
            "<< /Type /Catalog /Pages 2 0 R >>",
            "<< /Type /Pages /Kids [3 0 R] /Count 1 >>",
            "<< /Type /Page /Parent 2 0 R /MediaBox [0 0 200 200] /Contents 4 0 R /Resources << /Font << /F1 5 0 R >> >> >>",
            $"<< /Length {content.Length} >>\nstream\n{content}\nendstream",
            $"<< /Type /Font /Subtype /Type0 /BaseFont /TestCjk /Encoding {encoding} /DescendantFonts [6 0 R] >>",
            $"<< /Type /Font /Subtype /{subtype} /BaseFont /TestCjk /CIDSystemInfo << /Registry (Adobe) /Ordering ({ordering}) /Supplement 2 >> /DW 1000 >>",
        };

        // Write the objects, remembering where each starts for the cross-reference table
        var output = new StringBuilder("%PDF-1.7\n");
        var offsets = new List<int>();
        for (var index = 0; index < objects.Length; index++)
        {
            offsets.Add(output.Length);
            output.Append(index + 1).Append(" 0 obj\n").Append(objects[index]).Append("\nendobj\n");
        }

        var xref = output.Length;
        output.Append("xref\n0 ").Append(objects.Length + 1).Append("\n0000000000 65535 f \n");
        foreach (var offset in offsets)
        {
            output.Append(offset.ToString("D10", System.Globalization.CultureInfo.InvariantCulture)).Append(" 00000 n \n");
        }

        output.Append("trailer\n<< /Size ").Append(objects.Length + 1).Append(" /Root 1 0 R >>\nstartxref\n").Append(xref).Append("\n%%EOF\n");
        return Encoding.Latin1.GetBytes(output.ToString());
    }

    /// <summary>
    ///     Opens a one-page document that shows a string with a CJK Type 0 font.
    /// </summary>
    /// <param name="encoding">The font's <c>/Encoding</c> entry.</param>
    /// <param name="ordering">The ordering of the CIDFont's character collection.</param>
    /// <param name="subtype">The CIDFont subtype.</param>
    /// <param name="shown">The bytes of the string the page shows.</param>
    /// <returns>The document.</returns>
    public static PdfDocument Open(string encoding, string ordering, string subtype, byte[] shown) =>
        PdfDocument.Open(Build(encoding, ordering, subtype, shown));

    /// <summary>
    ///     Extracts the text of the first page.
    /// </summary>
    /// <param name="document">The document.</param>
    /// <returns>The page text.</returns>
    public static PdfPageText Extract(PdfDocument document) =>
        PdfTextExtractor.Extract(document.Pages[0], null, TestContext.Current.CancellationToken);
}
