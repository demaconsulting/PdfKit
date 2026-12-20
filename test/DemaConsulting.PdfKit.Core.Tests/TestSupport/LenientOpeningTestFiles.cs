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
}
