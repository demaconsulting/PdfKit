namespace DemaConsulting.PdfKit.Core.Tests.TestSupport;

/// <summary>
///     Builds and opens hand-written one-page documents for the extraction tests.
/// </summary>
/// <remarks>
///     The file has a catalog (object 1), a page tree (object 2) with a 612 by 792 point media box, the page (object
///     3), and its content stream (object 4); tests add their fonts, images, and forms from object 5 on and refer to
///     them in the page's resources. Writing the objects in PDF syntax keeps the expected effect of every entry
///     visible in the test, independent of PdfKit's writer. Stateless and thread-safe.
/// </remarks>
internal static class ExtractionTestFile
{
    /// <summary>
    ///     Builds and opens a one-page document.
    /// </summary>
    /// <param name="content">The page's content stream data.</param>
    /// <param name="resources">The entries of the page's resource dictionary in PDF syntax.</param>
    /// <param name="pageEntries">Further entries of the page dictionary, such as <c>/Rotate 90</c>.</param>
    /// <param name="objects">Adds objects from number 5 on, or null.</param>
    /// <param name="catalogEntries">Further entries of the catalog dictionary, such as <c>/OCProperties 10 0 R</c>.</param>
    /// <returns>The opened document; the caller disposes it.</returns>
    public static PdfDocument Open(byte[] content, string resources = "", string pageEntries = "", Action<PdfTestFileBuilder>? objects = null, string catalogEntries = "")
    {
        var builder = new PdfTestFileBuilder()
            .Object(1, $"<< /Type /Catalog /Pages 2 0 R {catalogEntries} >>")
            .Object(2, "<< /Type /Pages /Kids [3 0 R] /Count 1 /MediaBox [0 0 612 792] >>")
            .Object(3, $"<< /Type /Page /Parent 2 0 R /Contents 4 0 R /Resources << {resources} >> {pageEntries} >>")
            .Stream(4, string.Empty, content);
        objects?.Invoke(builder);
        return PdfDocument.Open(builder.ClassicXref("/Root 1 0 R").Build());
    }

    /// <summary>
    ///     Builds and opens a one-page document whose content is text.
    /// </summary>
    /// <param name="content">The content-stream text; each character one byte.</param>
    /// <param name="resources">The entries of the page's resource dictionary in PDF syntax.</param>
    /// <param name="pageEntries">Further entries of the page dictionary.</param>
    /// <param name="objects">Adds objects from number 5 on, or null.</param>
    /// <param name="catalogEntries">Further entries of the catalog dictionary.</param>
    /// <returns>The opened document; the caller disposes it.</returns>
    public static PdfDocument Open(string content, string resources = "", string pageEntries = "", Action<PdfTestFileBuilder>? objects = null, string catalogEntries = "") =>
        Open(PdfTestFileBuilder.Latin1(content), resources, pageEntries, objects, catalogEntries);

    /// <summary>
    ///     Gets a simple test font in PDF syntax: a Type 1 font named <c>TestFont</c> with WinAnsiEncoding, every code
    ///     the same width, and a descriptor with ascent 800 and descent −200.
    /// </summary>
    /// <param name="width">The width of every code in glyph space units.</param>
    /// <returns>The font dictionary.</returns>
    public static string TestFont(int width = 500) =>
        $"<< /Type /Font /Subtype /Type1 /BaseFont /TestFont /Encoding /WinAnsiEncoding /FirstChar 0 /LastChar 255 " +
        $"/Widths [{string.Join(' ', Enumerable.Repeat(width, 256))}] " +
        "/FontDescriptor << /Type /FontDescriptor /FontName /TestFont /Flags 32 /Ascent 800 /Descent -200 >> >>";
}
