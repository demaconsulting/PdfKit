using System.Globalization;
using System.Text;

namespace DemaConsulting.PdfKit.Layout.Tests.TestSupport;

/// <summary>
///     Builds and opens hand-written one-page documents for the diagnostics tests, whose content or objects are
///     deliberately malformed in ways the PdfKitCore writer would not produce.
/// </summary>
/// <remarks>
///     <para>
///         The file has a catalog (object 1), a page tree (object 2) with a 612 by 792 point media box, the page
///         (object 3), and its content stream (object 4); tests add objects from number 5 on (fonts, structure) and
///         refer to them in the page's resources and the catalog. Writing the objects in PDF syntax keeps the expected
///         effect of every entry visible in the test. Stateless; each call builds a new document.
///     </para>
/// </remarks>
internal static class RawPdfFile
{
    /// <summary>
    ///     The page resources that define a Helvetica font as <c>/F1</c> (object 5).
    /// </summary>
    public const string HelveticaResources = "/Font << /F1 5 0 R >>";

    /// <summary>
    ///     The Helvetica font object (object 5).
    /// </summary>
    public const string Helvetica = "<< /Type /Font /Subtype /Type1 /BaseFont /Helvetica /Encoding /WinAnsiEncoding >>";

    /// <summary>
    ///     Builds and opens a one-page document.
    /// </summary>
    /// <param name="content">The page's content stream text; each character one byte.</param>
    /// <param name="resources">The entries of the page's resource dictionary in PDF syntax.</param>
    /// <param name="objects">The objects from number 5 on, by object number, in PDF syntax.</param>
    /// <param name="catalogEntries">Further entries of the catalog.</param>
    /// <param name="pageEntries">Further entries of the page dictionary.</param>
    /// <returns>The opened document; the caller disposes it.</returns>
    public static PdfDocument Open(
        string content,
        string resources,
        IReadOnlyDictionary<int, string> objects,
        string catalogEntries = "",
        string pageEntries = "")
    {
        // Gather every object by number; the content stream gets its length
        var bodies = new SortedDictionary<int, string>
        {
            [1] = $"<< /Type /Catalog /Pages 2 0 R {catalogEntries} >>",
            [2] = "<< /Type /Pages /Kids [3 0 R] /Count 1 /MediaBox [0 0 612 792] >>",
            [3] = $"<< /Type /Page /Parent 2 0 R /Contents 4 0 R /Resources << {resources} >> {pageEntries} >>",
            [4] = $"<< /Length {content.Length} >>\nstream\n{content}\nendstream",
        };
        foreach (var (number, body) in objects)
        {
            bodies[number] = body;
        }

        // Write the objects and a classic cross-reference table of their offsets
        var file = new StringBuilder("%PDF-1.7\n");
        var offsets = new Dictionary<int, int>();
        foreach (var (number, body) in bodies)
        {
            offsets[number] = file.Length;
            file.Append(number.ToString(CultureInfo.InvariantCulture)).Append(" 0 obj\n").Append(body).Append("\nendobj\n");
        }

        var size = bodies.Keys.Max() + 1;
        var xref = file.Length;
        file.Append("xref\n0 ").Append(size.ToString(CultureInfo.InvariantCulture)).Append("\n0000000000 65535 f \n");
        for (var number = 1; number < size; number++)
        {
            file.Append(offsets.TryGetValue(number, out var offset)
                ? $"{offset:D10} 00000 n \n"
                : "0000000000 65535 f \n");
        }

        file.Append("trailer\n<< /Size ").Append(size.ToString(CultureInfo.InvariantCulture)).Append(" /Root 1 0 R >>\nstartxref\n")
            .Append(xref.ToString(CultureInfo.InvariantCulture)).Append("\n%%EOF\n");
        return PdfDocument.Open(Encoding.Latin1.GetBytes(file.ToString()));
    }

    /// <summary>
    ///     Builds and opens a one-page document whose font <c>/F1</c> has a ToUnicode map: the lowercase letters and the
    ///     space map to themselves, and the codes A, B, C, and D map to the ligature U+FB01, the private use character
    ///     U+F0B7, a letter e with a combining acute accent, and the ligature U+FB00.
    /// </summary>
    /// <param name="content">The page's content stream text.</param>
    /// <returns>The opened document; the caller disposes it.</returns>
    public static PdfDocument OpenMappedText(string content)
    {
        const string CMap = "/CIDInit /ProcSet findresource begin 12 dict begin begincmap 1 begincodespacerange <00> <FF> " +
                            "endcodespacerange 1 beginbfrange <61> <7A> <0061> endbfrange " +
                            "4 beginbfchar <20> <0020> <41> <FB01> <42> <F0B7> <43> <00650301> <44> <FB00> endbfchar endcmap end end";
        return Open(
            content,
            HelveticaResources,
            new Dictionary<int, string>
            {
                [5] = "<< /Type /Font /Subtype /Type1 /BaseFont /Helvetica /ToUnicode 6 0 R >>",
                [6] = $"<< /Length {CMap.Length} >>\nstream\n{CMap}\nendstream",
            });
    }

    /// <summary>
    ///     Builds and opens a one-page document that defines Helvetica as <c>/F1</c> and, optionally, a CID font
    ///     without a ToUnicode map as <c>/F2</c> (a Type 0 font with Identity-H encoding).
    /// </summary>
    /// <param name="content">The page's content stream text.</param>
    /// <param name="withCidFont">Whether to define the CID font <c>/F2</c>.</param>
    /// <param name="catalogEntries">Further entries of the catalog.</param>
    /// <param name="objects">Further objects from number 8 on, by object number, or null.</param>
    /// <returns>The opened document; the caller disposes it.</returns>
    public static PdfDocument OpenText(
        string content,
        bool withCidFont = false,
        string catalogEntries = "",
        IReadOnlyDictionary<int, string>? objects = null)
    {
        var all = new Dictionary<int, string> { [5] = Helvetica };
        if (withCidFont)
        {
            all[6] = "<< /Type /Font /Subtype /Type0 /BaseFont /CidFont /Encoding /Identity-H /DescendantFonts [7 0 R] >>";
            all[7] = "<< /Type /Font /Subtype /CIDFontType2 /BaseFont /CidFont /CIDSystemInfo << /Registry (Adobe) /Ordering (Identity) /Supplement 0 >> >>";
        }

        foreach (var (number, body) in objects ?? new Dictionary<int, string>())
        {
            all[number] = body;
        }

        var resources = withCidFont ? "/Font << /F1 5 0 R /F2 6 0 R >>" : HelveticaResources;
        return Open(content, resources, all, catalogEntries);
    }
}
