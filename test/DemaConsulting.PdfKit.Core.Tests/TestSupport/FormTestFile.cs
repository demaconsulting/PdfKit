using System.Globalization;

namespace DemaConsulting.PdfKit.Core.Tests.TestSupport;

/// <summary>
///     Builds hand-written documents with interactive forms (AcroForms) for the tests of form reading.
/// </summary>
/// <remarks>
///     <para>
///         The file has a catalog (object 1) with the <c>/AcroForm</c> entry, a page tree (object 2), and the pages
///         (objects 3 and up, 612 by 792 points), then the tests' objects from number 10 on, all in PDF syntax so
///         that every entry that affects the result is visible in the test. A page lists the annotations a test names
///         for it in <c>/Annots</c>. Stateless and thread-safe.
///     </para>
/// </remarks>
internal static class FormTestFile
{
    /// <summary>
    ///     The number of the first object a test supplies.
    /// </summary>
    public const int FirstObject = 10;

    /// <summary>
    ///     Builds and opens a document with a form.
    /// </summary>
    /// <param name="acroForm">The <c>/AcroForm</c> value in PDF syntax, or null for a catalog without it.</param>
    /// <param name="objects">The objects numbered from 10 in PDF syntax.</param>
    /// <param name="pageAnnotations">
    ///     The content of each page's <c>/Annots</c> array (for example <c>"10 0 R 11 0 R"</c>), one entry per page, or
    ///     null for one page without annotations.
    /// </param>
    /// <param name="more">Adds further objects (streams, for example), or null.</param>
    /// <returns>The opened document; the caller disposes it.</returns>
    public static PdfDocument Open(string? acroForm, string[] objects, string[]? pageAnnotations = null, Action<PdfTestFileBuilder>? more = null)
    {
        pageAnnotations ??= [string.Empty];
        var kids = string.Join(' ', Enumerable.Range(0, pageAnnotations.Length).Select(index => $"{3 + index} 0 R"));
        var builder = new PdfTestFileBuilder()
            .Object(1, $"<< /Type /Catalog /Pages 2 0 R {(acroForm is null ? string.Empty : $"/AcroForm {acroForm}")} >>")
            .Object(2, $"<< /Type /Pages /Kids [{kids}] /Count {pageAnnotations.Length} /MediaBox [0 0 612 792] >>");
        for (var index = 0; index < pageAnnotations.Length; index++)
        {
            var annots = pageAnnotations[index].Length == 0 ? string.Empty : $"/Annots [{pageAnnotations[index]}]";
            builder.Object(3 + index, $"<< /Type /Page /Parent 2 0 R {annots} >>");
        }

        for (var index = 0; index < objects.Length; index++)
        {
            builder.Object(FirstObject + index, objects[index]);
        }

        more?.Invoke(builder);
        return PdfDocument.Open(builder.ClassicXref("/Root 1 0 R").Build());
    }

    /// <summary>
    ///     Builds and opens a one-page document whose form lists every object as a root field.
    /// </summary>
    /// <param name="objects">The field objects numbered from 10.</param>
    /// <param name="formEntries">Further entries of the <c>/AcroForm</c> dictionary.</param>
    /// <param name="pageAnnotations">The content of the page's <c>/Annots</c> array, or null for none.</param>
    /// <param name="more">Adds further objects, or null.</param>
    /// <returns>The opened document; the caller disposes it.</returns>
    public static PdfDocument OpenRoots(string[] objects, string formEntries = "", string? pageAnnotations = null, Action<PdfTestFileBuilder>? more = null) =>
        Open(
            $"<< /Fields [{Roots(objects.Length)}] {formEntries} >>",
            objects,
            pageAnnotations is null ? null : [pageAnnotations],
            more);

    /// <summary>
    ///     Builds the references of consecutive objects from number 10.
    /// </summary>
    /// <param name="count">The number of objects.</param>
    /// <returns>The references in PDF syntax, such as <c>10 0 R 11 0 R</c>.</returns>
    public static string Roots(int count) =>
        string.Join(' ', Enumerable.Range(FirstObject, count).Select(number => $"{number.ToString(CultureInfo.InvariantCulture)} 0 R"));
}
