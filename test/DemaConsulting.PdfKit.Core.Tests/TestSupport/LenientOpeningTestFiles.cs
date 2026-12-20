using System.Globalization;
using System.Text;

namespace DemaConsulting.PdfKit.Core.Tests.TestSupport;

/// <summary>
///     Builds minimal files with the defects that real-world documents have and that PdfKit tolerates when it opens
///     them: an object generation number out of range, and a trailer <c>/Root</c> that is not the catalog.
/// </summary>
/// <remarks>
///     Each file reproduces the structure of a public regression file of another reader, in a few lines of PDF text
///     written for these tests (the originals are not part of the repository).
/// </remarks>
internal static class LenientOpeningTestFiles
{
    /// <summary>
    ///     Builds a file with a wrong <c>/Count</c> and two objects whose generation numbers are out of range: the only
    ///     page is written <c>3 18446744073709551616 obj</c> (a generation past 2<sup>64</sup>) and its content stream
    ///     <c>4 233245 obj</c>, while a damaged object follows. There is no cross-reference data.
    /// </summary>
    /// <returns>The file bytes.</returns>
    public static byte[] BadCountAndOverflowingGeneration() =>
        Encoding.ASCII.GetBytes(
            "%PDF-1.4\n" +
            "1 0 obj\n<< /Type /Catalog /Pages 2 0 R >>\nendobj\n" +
            "2 0 obj\n<< /Type /Pages /Kids [3 0 R] /Count 213804087 >>\nendobj\n" +
            "3 18446744073709551616 obj\n<< /Type /Page /Parent 2 0 R /MediaBox [0 0 595 2147483647] /Contents 4 0 R >>\nendobj\n" +
            "4 233245 obj\n<< >>\nstream\nendstream\nendobj\n" +
            "5 0 obj\n>>\nendobj\n" +
            "trailer\n<< /Root 1 0 R >>\n%%EOF\n");

    /// <summary>
    ///     Builds a file with a correct classic cross-reference table in which the page, object 3, is written with the
    ///     generation number 65536 (the table says 0), and an extra string object, object 4, with the generation number
    ///     70000 that no page refers to.
    /// </summary>
    /// <returns>The file bytes.</returns>
    public static byte[] ClampedGenerationInSoundTable()
    {
        // Write the objects, recording each offset, then a table that gives every object the generation 0
        var text = new StringBuilder("%PDF-1.7\n");
        var offsets = new List<int>();
        foreach (var body in new[]
        {
            "1 0 obj\n<< /Type /Catalog /Pages 2 0 R >>\nendobj\n",
            "2 0 obj\n<< /Type /Pages /Kids [3 0 R] /Count 1 /MediaBox [0 0 10 10] >>\nendobj\n",
            "3 65536 obj\n<< /Type /Page /Parent 2 0 R >>\nendobj\n",
            "4 70000 obj\n(four)\nendobj\n",
        })
        {
            offsets.Add(text.Length);
            text.Append(body);
        }

        var table = text.Length;
        text.Append("xref\n0 5\n0000000000 65535 f \n");
        foreach (var offset in offsets)
        {
            text.Append(CultureInfo.InvariantCulture, $"{offset:D10} 00000 n \n");
        }

        text.Append(CultureInfo.InvariantCulture, $"trailer\n<< /Size 5 /Root 1 0 R >>\nstartxref\n{table}\n%%EOF\n");
        return Encoding.ASCII.GetBytes(text.ToString());
    }

    /// <summary>
    ///     Builds a file with a correct classic cross-reference table whose trailer <c>/Root</c>, object 1, is an
    ///     information-like dictionary; the catalog, with the page tree and one page, is object 2 (the shape of the
    ///     pdf.js file <c>issue9418.pdf</c>).
    /// </summary>
    /// <returns>The file bytes.</returns>
    public static byte[] RootIsNotTheCatalog() =>
        new PdfTestFileBuilder()
            .Object(1, "<< /Creator (Aspose Pty Ltd) /Producer (Aspose.Words) /CreationDate (D:20170101000000) >>")
            .Object(2, "<< /Type /Catalog /Pages 3 0 R >>")
            .Object(3, "<< /Type /Pages /Kids [4 0 R] /Count 1 /MediaBox [0 0 200 50] >>")
            .Object(4, "<< /Type /Page /Parent 3 0 R >>")
            .ClassicXref("/Root 1 0 R")
            .Build();

    /// <summary>
    ///     Builds a file with a correct classic cross-reference table whose trailer <c>/Root</c>, object 1, is an
    ///     information-like dictionary, and that has no catalog at all: only the top of a page tree (object 3, a
    ///     <c>/Type /Pages</c> node without a <c>/Parent</c>) with one page.
    /// </summary>
    /// <returns>The file bytes.</returns>
    public static byte[] OnlyThePageTreeTop() =>
        new PdfTestFileBuilder()
            .Object(1, "<< /Creator (Aspose Pty Ltd) >>")
            .Object(3, "<< /Type /Pages /Kids [4 0 R] /Count 1 /MediaBox [0 0 200 50] >>")
            .Object(4, "<< /Type /Page /Parent 3 0 R >>")
            .ClassicXref("/Root 1 0 R")
            .Build();

    /// <summary>
    ///     Builds a file with a cross-reference stream whose trailer <c>/Root</c>, object 1, is an information-like
    ///     dictionary, and whose only page tree top, object 3, and its page, object 4, are stored in an object stream.
    /// </summary>
    /// <returns>The file bytes.</returns>
    public static byte[] CompressedPageTreeTop() =>
        new PdfTestFileBuilder()
            .Object(1, "<< /Creator (Aspose Pty Ltd) >>")
            .ObjectStream(
                5,
                (3, "<< /Type /Pages /Kids [4 0 R] /Count 1 /MediaBox [0 0 200 50] >>"),
                (4, "<< /Type /Page /Parent 3 0 R >>"))
            .StreamXref(6, "/Root 1 0 R")
            .Build();

    /// <summary>
    ///     Builds a file with a cross-reference stream whose trailer <c>/Root</c>, object 1, is an information-like
    ///     dictionary, and whose catalog, page tree, and page, objects 2 to 4, are stored in an object stream.
    /// </summary>
    /// <returns>The file bytes.</returns>
    public static byte[] CompressedCatalog() =>
        new PdfTestFileBuilder()
            .Object(1, "<< /Creator (Aspose Pty Ltd) >>")
            .ObjectStream(
                5,
                (2, "<< /Type /Catalog /Pages 3 0 R >>"),
                (3, "<< /Type /Pages /Kids [4 0 R] /Count 1 /MediaBox [0 0 200 50] >>"),
                (4, "<< /Type /Page /Parent 3 0 R >>"))
            .StreamXref(6, "/Root 1 0 R")
            .Build();

    /// <summary>
    ///     Builds a file shaped like the pdf.js file <c>issue9105_other.pdf</c>: the header <c>%PDF-1.</c>, no
    ///     cross-reference data, a trailer whose <c>/Root</c> is a direct dictionary naming the page tree, and a page
    ///     dictionary written directly inside <c>/Kids</c>.
    /// </summary>
    /// <returns>The file bytes.</returns>
    public static byte[] DirectRootDictionary() =>
        Encoding.ASCII.GetBytes(
            "%PDF-1.\n" +
            "1 0 obj\n<</Kids[<</Parent 1 0 R/Contents[2 0 R]>>]/Resources<<>>>>\n" +
            "2 0 obj\n<<>>\nstream\nBT\n/F1 105 Tf\n0 400 Td\n(Adobe tweet) Tj\nET\nendstream\nendobj\n" +
            "trailer<</Root<</Pages 1 0 R>>>>\n");

    /// <summary>
    ///     Builds a file with a correct classic cross-reference table whose catalog has no <c>/Pages</c>, and which has
    ///     no other catalog and no page tree.
    /// </summary>
    /// <returns>The file bytes.</returns>
    public static byte[] CatalogWithoutPagesAndNoAlternative() =>
        new PdfTestFileBuilder()
            .Object(1, "<< /Type /Catalog >>")
            .Object(2, "(a string)")
            .ClassicXref("/Root 1 0 R")
            .Build();
}
