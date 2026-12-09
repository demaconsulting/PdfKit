namespace DemaConsulting.PdfKit.Core.Tests.TestSupport;

/// <summary>
///     Builds and opens hand-written tagged documents for the structure tests.
/// </summary>
/// <remarks>
///     <para>
///         The file has a catalog (object 1) holding the caller's entries (for example <c>/MarkInfo</c> and
///         <c>/StructTreeRoot</c>), a page tree (object 2) with a 612 by 792 point media box, and one page per content
///         string: page i is object 3 + 2i (see <see cref="PageRef"/>) and its content stream object 4 + 2i. Every page
///         has the simple test font of <see cref="ExtractionTestFile.TestFont"/> as <c>/F1</c> (object 99) in its
///         resources. Tests add the structure tree, forms, images, and annotations from object 100 on.
///     </para>
///     <para>
///         Writing the objects in PDF syntax keeps every structure entry visible in the test and independent of
///         PdfKit's writer. Stateless and thread-safe.
///     </para>
/// </remarks>
internal static class TaggedTestFile
{
    /// <summary>
    ///     The object number of the test font.
    /// </summary>
    public const int FontObject = 99;

    /// <summary>
    ///     Gets a reference to a page in PDF syntax.
    /// </summary>
    /// <param name="index">The zero-based page index.</param>
    /// <returns>The reference, for example <c>3 0 R</c> for the first page.</returns>
    public static string PageRef(int index) => $"{3 + (2 * index)} 0 R";

    /// <summary>
    ///     Builds and opens a tagged document.
    /// </summary>
    /// <param name="catalogEntries">Further entries of the catalog in PDF syntax.</param>
    /// <param name="pageContents">The content stream of each page, each character one byte.</param>
    /// <param name="objects">Adds objects from number 100 on, or null.</param>
    /// <param name="pageEntries">Further entries of each page dictionary (for example <c>/StructParents 0</c>), or null.</param>
    /// <param name="resources">Further entries of every page's resource dictionary, or an empty string.</param>
    /// <returns>The opened document; the caller disposes it.</returns>
    public static PdfDocument Open(
        string catalogEntries,
        IReadOnlyList<string> pageContents,
        Action<PdfTestFileBuilder>? objects = null,
        IReadOnlyList<string>? pageEntries = null,
        string resources = "")
    {
        var kids = string.Join(' ', Enumerable.Range(0, pageContents.Count).Select(PageRef));
        var builder = new PdfTestFileBuilder()
            .Object(1, $"<< /Type /Catalog /Pages 2 0 R {catalogEntries} >>")
            .Object(2, $"<< /Type /Pages /Kids [{kids}] /Count {pageContents.Count} /MediaBox [0 0 612 792] >>");
        for (var index = 0; index < pageContents.Count; index++)
        {
            var entries = pageEntries is not null && index < pageEntries.Count ? pageEntries[index] : string.Empty;
            builder
                .Object(3 + (2 * index), $"<< /Type /Page /Parent 2 0 R /Contents {4 + (2 * index)} 0 R /Resources << /Font << /F1 {FontObject} 0 R >> {resources} >> {entries} >>")
                .Stream(4 + (2 * index), string.Empty, PdfTestFileBuilder.Latin1(pageContents[index]));
        }

        builder.Object(FontObject, ExtractionTestFile.TestFont());
        objects?.Invoke(builder);
        return PdfDocument.Open(builder.ClassicXref("/Root 1 0 R").Build());
    }

    /// <summary>
    ///     Builds and opens a tagged document whose pages have no content, for tests of the structure alone.
    /// </summary>
    /// <param name="catalogEntries">Further entries of the catalog in PDF syntax.</param>
    /// <param name="pageCount">The number of pages.</param>
    /// <param name="objects">Adds objects from number 100 on, or null.</param>
    /// <returns>The opened document; the caller disposes it.</returns>
    public static PdfDocument Open(string catalogEntries, int pageCount, Action<PdfTestFileBuilder>? objects = null) =>
        Open(catalogEntries, Enumerable.Repeat(string.Empty, pageCount).ToList(), objects);

    /// <summary>
    ///     Gets content that shows text in the test font inside a marked-content sequence with an MCID.
    /// </summary>
    /// <param name="tag">The sequence's tag, such as <c>P</c>.</param>
    /// <param name="mcid">The marked-content identifier.</param>
    /// <param name="text">The text, ASCII without parentheses or backslashes.</param>
    /// <param name="y">The baseline height.</param>
    /// <returns>The content-stream text.</returns>
    public static string Tagged(string tag, int mcid, string text, int y = 700) =>
        $"/{tag} << /MCID {mcid} >> BDC BT /F1 12 Tf 72 {y} Td ({text}) Tj ET EMC\n";
}
