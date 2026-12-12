using System.Globalization;

namespace DemaConsulting.PdfKit.Layout.Tests.TestSupport;

/// <summary>
///     Builds hand-written one-page documents whose annotations (form field widgets, free text, stamps) have appearance
///     streams, for the tests of annotation text in the layout.
/// </summary>
/// <remarks>
///     <para>
///         The documents are <see cref="RawPdfFile"/> documents: the page content is a heading line, the page lists the
///         annotations in <c>/Annots</c>, and the objects from number 10 on are the annotations and their appearance
///         streams, written in PDF syntax so that every entry that affects the result is visible in the test. The
///         appearance streams use Helvetica as <c>/F1</c> (object 5). Stateless and thread-safe.
///     </para>
/// </remarks>
internal static class AnnotationTestFile
{
    /// <summary>
    ///     The content of the page: a heading line at the top.
    /// </summary>
    public const string HeadingContent = "BT /F1 12 Tf 72 720 Td (Registration form) Tj ET";

    /// <summary>
    ///     Builds a form stream object (an appearance) in PDF syntax.
    /// </summary>
    /// <param name="box">The <c>/BBox</c> value, for example <c>[0 0 200 20]</c>.</param>
    /// <param name="content">The content stream text of the appearance.</param>
    /// <returns>The object body.</returns>
    public static string Appearance(string box, string content) =>
        $"<< /Type /XObject /Subtype /Form /BBox {box} /Resources << /Font << /F1 5 0 R >> >> /Length {content.Length.ToString(CultureInfo.InvariantCulture)} >>\nstream\n{content}\nendstream";

    /// <summary>
    ///     Builds an appearance that shows one or more lines of text at the lower left of its 200 by 40 point box.
    /// </summary>
    /// <param name="lines">The lines of text, without parentheses or special characters.</param>
    /// <returns>The object body.</returns>
    public static string TextAppearance(params string[] lines) =>
        Appearance("[0 0 200 40]", "BT /F1 12 Tf 14 TL 2 24 Td " + string.Join(" T* ", lines.Select(line => $"({line}) Tj")) + " ET");

    /// <summary>
    ///     Builds the dictionary of a text field widget (a field and its widget in one dictionary).
    /// </summary>
    /// <param name="name">The partial field name.</param>
    /// <param name="value">The value, or null for none.</param>
    /// <param name="rect">The <c>/Rect</c> value.</param>
    /// <param name="appearance">The object number of the normal appearance, or null for none.</param>
    /// <param name="flags">The annotation flags.</param>
    /// <returns>The object body.</returns>
    public static string TextWidget(string name, string? value, string rect, int? appearance, int flags = 4) =>
        $"<< /Type /Annot /Subtype /Widget /FT /Tx /T ({name}) {(value is null ? string.Empty : $"/V ({value})")} /Rect {rect} /F {flags.ToString(CultureInfo.InvariantCulture)} /P 3 0 R " +
        $"{(appearance is { } number ? $"/AP << /N {number.ToString(CultureInfo.InvariantCulture)} 0 R >>" : string.Empty)} >>";

    /// <summary>
    ///     Builds the dictionary of a non-widget annotation with an appearance.
    /// </summary>
    /// <param name="subtype">The annotation subtype, such as <c>FreeText</c> or <c>Stamp</c>.</param>
    /// <param name="rect">The <c>/Rect</c> value.</param>
    /// <param name="appearance">The object number of the normal appearance.</param>
    /// <returns>The object body.</returns>
    public static string Annotation(string subtype, string rect, int appearance) =>
        $"<< /Type /Annot /Subtype /{subtype} /Rect {rect} /F 4 /P 3 0 R /AP << /N {appearance.ToString(CultureInfo.InvariantCulture)} 0 R >> >>";

    /// <summary>
    ///     Opens a one-page document with the heading, annotations, and optionally an interactive form.
    /// </summary>
    /// <param name="annotations">The annotation objects by object number; each must be 10 or more.</param>
    /// <param name="fields">The object numbers of the form's root fields, or null for a document without a form.</param>
    /// <param name="content">The page content.</param>
    /// <param name="needAppearances">Whether the form sets <c>/NeedAppearances</c>.</param>
    /// <param name="structure">Whether the page is tagged: the content is one paragraph with MCID 0 and the structure objects are 6 and 7.</param>
    /// <returns>The opened document; the caller disposes it.</returns>
    public static PdfDocument Open(
        IReadOnlyDictionary<int, string> annotations,
        IReadOnlyList<int>? fields,
        string content = HeadingContent,
        bool needAppearances = false,
        bool structure = false)
    {
        var objects = new Dictionary<int, string> { [5] = RawPdfFile.Helvetica };
        var catalog = new List<string>();
        if (fields is not null)
        {
            var references = string.Join(' ', fields.Select(number => $"{number.ToString(CultureInfo.InvariantCulture)} 0 R"));
            catalog.Add($"/AcroForm << /Fields [{references}] /DA (/F1 12 Tf 0 g) {(needAppearances ? "/NeedAppearances true" : string.Empty)} >>");
        }

        if (structure)
        {
            objects[6] = "<< /Type /StructTreeRoot /K [7 0 R] >>";
            objects[7] = "<< /Type /StructElem /S /P /P 6 0 R /Pg 3 0 R /K 0 >>";
            catalog.Add("/StructTreeRoot 6 0 R /MarkInfo << /Marked true >>");
            content = $"/P << /MCID 0 >> BDC {content} EMC";
        }

        foreach (var (number, body) in annotations)
        {
            objects[number] = body;
        }

        var annots = string.Join(' ', annotations.Keys.Order().Where(number => annotations[number].Contains("/Type /Annot", StringComparison.Ordinal)).Select(number => $"{number.ToString(CultureInfo.InvariantCulture)} 0 R"));
        return RawPdfFile.Open(content, RawPdfFile.HelveticaResources, objects, string.Join(' ', catalog), $"/Annots [{annots}]");
    }
}
