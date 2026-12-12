namespace DemaConsulting.PdfKit.Core.Tests.TestSupport;

/// <summary>
///     Builds hand-written one-page documents whose annotations have appearance streams, for the tests of appearance
///     selection and of annotation text extraction.
/// </summary>
/// <remarks>
///     <para>
///         The file is <see cref="ExtractionTestFile"/> (page 612 by 792 points, content stream object 4) with the test
///         font as object 5 (500 units wide per code, ascent 800, descent −200, so a 10-point glyph box is 5 wide and 10
///         high), and the page's <c>/Annots</c> array. The tests supply the annotation and appearance objects from number
///         10 on in PDF syntax, so that every entry that affects the result is visible in the test. Stateless and
///         thread-safe.
///     </para>
/// </remarks>
internal static class AppearanceTestFile
{
    /// <summary>
    ///     The page resources: the test font as <c>/F1</c>.
    /// </summary>
    public const string Resources = "/Font << /F1 5 0 R >>";

    /// <summary>
    ///     Builds and opens a one-page document with annotations.
    /// </summary>
    /// <param name="annots">The content of the page's <c>/Annots</c> array, for example <c>"10 0 R 11 0 R"</c>.</param>
    /// <param name="objects">Adds the annotation and appearance objects from number 10 on.</param>
    /// <param name="pageContent">The page's content stream text; empty for a page without content.</param>
    /// <param name="catalogEntries">Further entries of the catalog, such as <c>/AcroForm</c> or <c>/OCProperties</c>.</param>
    /// <returns>The opened document; the caller disposes it.</returns>
    public static PdfDocument Open(string annots, Action<PdfTestFileBuilder> objects, string pageContent = "", string catalogEntries = "") =>
        ExtractionTestFile.Open(
            pageContent,
            Resources,
            $"/Annots [{annots}]",
            builder =>
            {
                builder.Object(5, ExtractionTestFile.TestFont());
                objects(builder);
            },
            catalogEntries);

    /// <summary>
    ///     Adds an appearance stream: a form XObject with the test font as <c>/F1</c>.
    /// </summary>
    /// <param name="builder">The file builder.</param>
    /// <param name="number">The object number.</param>
    /// <param name="box">The <c>/BBox</c> value in PDF syntax, for example <c>[0 0 100 12]</c>.</param>
    /// <param name="content">The content stream text.</param>
    /// <param name="extra">Further dictionary entries, such as <c>/Matrix [0 1 -1 0 0 0]</c>.</param>
    public static void Form(PdfTestFileBuilder builder, int number, string box, string content, string extra = "") =>
        builder.Stream(
            number,
            $"/Type /XObject /Subtype /Form /BBox {box} /Resources << /Font << /F1 5 0 R >> >> {extra}",
            PdfTestFileBuilder.Latin1(content));

    /// <summary>
    ///     Gets the content of an appearance that shows a text at the lower left, 2 points above the baseline of its
    ///     bounding box (so a 10-point glyph box lies inside a box 12 points high).
    /// </summary>
    /// <param name="text">The text, without parentheses or special characters.</param>
    /// <returns>The content stream text.</returns>
    public static string Text(string text) => $"BT /F1 10 Tf 0 2 Td ({text}) Tj ET";
}
