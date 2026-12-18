using DemaConsulting.PdfKit.Objects;

namespace DemaConsulting.PdfKit.Core.Tests.TestSupport;

/// <summary>
///     Builds hand-written one-page documents with chosen catalog entries and extra objects for the tests of the viewer
///     preferences, the page layout, and the page mode.
/// </summary>
/// <remarks>
///     The file has a catalog (object 1, with the entries a test gives it, for example <c>/ViewerPreferences</c>), a page
///     tree (object 2), a page (object 3), and the objects a test adds from number 5 on, so that every entry that affects
///     the result is visible in the test. Everything is written in PDF syntax by the independent
///     <see cref="PdfTestFileBuilder"/>. Stateless; each call builds one file.
/// </remarks>
internal static class ViewerPreferencesTestFile
{
    /// <summary>
    ///     Writes the file.
    /// </summary>
    /// <param name="catalogEntries">The extra entries of the catalog in PDF syntax, for example <c>/PageMode /UseOutlines</c>.</param>
    /// <param name="objects">Further objects, numbered 5 or more, in PDF syntax.</param>
    /// <returns>The bytes of the document.</returns>
    public static byte[] ToBytes(string catalogEntries, params (int Number, string Body)[] objects)
    {
        var builder = new PdfTestFileBuilder()
            .Object(1, $"<< /Type /Catalog /Pages 2 0 R {catalogEntries} >>")
            .Object(2, "<< /Type /Pages /Kids [3 0 R] /Count 1 /MediaBox [0 0 612 792] >>")
            .Object(3, "<< /Type /Page /Parent 2 0 R >>");
        foreach (var (number, body) in objects)
        {
            builder.Object(number, body);
        }

        return builder.ClassicXref("/Root 1 0 R").Build();
    }

    /// <summary>
    ///     Writes the file and opens it.
    /// </summary>
    /// <param name="catalogEntries">The extra entries of the catalog in PDF syntax.</param>
    /// <param name="objects">Further objects, numbered 5 or more, in PDF syntax.</param>
    /// <returns>The opened document; the caller disposes it.</returns>
    public static PdfDocument Open(string catalogEntries, params (int Number, string Body)[] objects) =>
        PdfDocument.Open(ToBytes(catalogEntries, objects));

    /// <summary>
    ///     Writes the file with a <c>/ViewerPreferences</c> dictionary and opens it.
    /// </summary>
    /// <param name="entries">The entries of the dictionary in PDF syntax, without the brackets.</param>
    /// <param name="catalogEntries">Further extra entries of the catalog in PDF syntax.</param>
    /// <returns>The opened document; the caller disposes it.</returns>
    public static PdfDocument OpenWithPreferences(string entries, string catalogEntries = "") =>
        Open($"/ViewerPreferences << {entries} >> {catalogEntries}");

    /// <summary>
    ///     Gets the catalog's <c>/ViewerPreferences</c> dictionary of a document, resolving a reference.
    /// </summary>
    /// <param name="document">The document.</param>
    /// <returns>The dictionary.</returns>
    public static PdfDictionary Dictionary(PdfDocument document) =>
        Assert.IsType<PdfDictionary>(document.Resolve(document.Catalog.Get("ViewerPreferences")));
}
