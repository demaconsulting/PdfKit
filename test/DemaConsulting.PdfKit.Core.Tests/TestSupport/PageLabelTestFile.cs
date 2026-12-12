using System.Globalization;

namespace DemaConsulting.PdfKit.Core.Tests.TestSupport;

/// <summary>
///     Builds hand-written documents with page label number trees for the tests of page label reading.
/// </summary>
/// <remarks>
///     The file has a catalog (object 1) with the entries a test supplies, a page tree (object 2), and the pages
///     (objects 3 and up, 612 by 792 points), then the tests' objects from number 10 on, all in PDF syntax so that
///     every entry that affects the result is visible in the test. Stateless and thread-safe.
/// </remarks>
internal static class PageLabelTestFile
{
    /// <summary>
    ///     Builds and opens a document.
    /// </summary>
    /// <param name="pageCount">The number of pages.</param>
    /// <param name="catalogEntries">Further catalog entries in PDF syntax (for example the result of <see cref="Labels"/>).</param>
    /// <param name="objects">The objects numbered from 10 in PDF syntax.</param>
    /// <returns>The opened document; the caller disposes it.</returns>
    public static PdfDocument Open(int pageCount, string catalogEntries, params string[] objects)
    {
        var kids = string.Join(' ', Enumerable.Range(0, pageCount).Select(index => $"{3 + index} 0 R"));
        var builder = new PdfTestFileBuilder()
            .Object(1, $"<< /Type /Catalog /Pages 2 0 R {catalogEntries} >>")
            .Object(2, $"<< /Type /Pages /Kids [{kids}] /Count {pageCount.ToString(CultureInfo.InvariantCulture)} /MediaBox [0 0 612 792] >>");
        for (var index = 0; index < pageCount; index++)
        {
            builder.Object(3 + index, "<< /Type /Page /Parent 2 0 R >>");
        }

        // The pages occupy objects 3 to pageCount + 2; the tests' objects start at 10 or after the pages
        var first = Math.Max(10, pageCount + 3);
        for (var index = 0; index < objects.Length; index++)
        {
            builder.Object(first + index, objects[index]);
        }

        return PdfDocument.Open(builder.ClassicXref("/Root 1 0 R").Build());
    }

    /// <summary>
    ///     Writes the <c>/PageLabels</c> catalog entry with a flat number tree.
    /// </summary>
    /// <param name="pairs">The key and label dictionary pairs in PDF syntax (for example <c>0 &lt;&lt; /S /r &gt;&gt; 4 &lt;&lt; /S /D &gt;&gt;</c>).</param>
    /// <returns>The catalog entry.</returns>
    public static string Labels(string pairs) => $"/PageLabels << /Nums [{pairs}] >>";
}
