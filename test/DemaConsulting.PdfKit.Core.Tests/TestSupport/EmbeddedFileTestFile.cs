using System.Globalization;
using System.Text;
using DemaConsulting.PdfKit.Objects;

namespace DemaConsulting.PdfKit.Core.Tests.TestSupport;

/// <summary>
///     Builds hand-written documents with embedded files for the tests of embedded file reading.
/// </summary>
/// <remarks>
///     <para>
///         The file has a catalog (object 1) with the entries a test supplies, a page tree (object 2), and the pages
///         (objects 3 and up, 612 by 792 points), then the tests' objects from number 10 on, all in PDF syntax so that
///         every entry that affects the result is visible in the test. File streams are added with
///         <see cref="Stream"/> and file specifications written with <see cref="Spec"/>. Stateless and thread-safe.
///     </para>
/// </remarks>
internal static class EmbeddedFileTestFile
{
    /// <summary>
    ///     The number of the first object a test supplies.
    /// </summary>
    public const int FirstObject = 10;

    /// <summary>
    ///     The escape of a slash in a name, as a media type is written in a <c>/Subtype</c> name.
    /// </summary>
    public const string EscapedSlash = "#2F";

    /// <summary>
    ///     Builds and opens a document.
    /// </summary>
    /// <param name="catalogEntries">Further catalog entries in PDF syntax (for example <c>/Names &lt;&lt; … &gt;&gt;</c>).</param>
    /// <param name="objects">The objects numbered from 10 in PDF syntax.</param>
    /// <param name="pageEntries">
    ///     The further entries of each page dictionary (for example <c>/Annots [10 0 R] /AF [11 0 R]</c>), one per page,
    ///     or null for one page without entries.
    /// </param>
    /// <param name="more">Adds further objects (streams, for example), or null.</param>
    /// <returns>The opened document; the caller disposes it.</returns>
    public static PdfDocument Open(string catalogEntries, string[] objects, string[]? pageEntries = null, Action<PdfTestFileBuilder>? more = null)
    {
        pageEntries ??= [string.Empty];
        var kids = string.Join(' ', Enumerable.Range(0, pageEntries.Length).Select(index => $"{3 + index} 0 R"));
        var builder = new PdfTestFileBuilder()
            .Object(1, $"<< /Type /Catalog /Pages 2 0 R {catalogEntries} >>")
            .Object(2, $"<< /Type /Pages /Kids [{kids}] /Count {pageEntries.Length} /MediaBox [0 0 612 792] >>");
        for (var index = 0; index < pageEntries.Length; index++)
        {
            builder.Object(3 + index, $"<< /Type /Page /Parent 2 0 R {pageEntries[index]} >>");
        }

        for (var index = 0; index < objects.Length; index++)
        {
            builder.Object(FirstObject + index, objects[index]);
        }

        more?.Invoke(builder);
        return PdfDocument.Open(builder.ClassicXref("/Root 1 0 R").Build());
    }

    /// <summary>
    ///     Adds an embedded file stream.
    /// </summary>
    /// <param name="builder">The builder.</param>
    /// <param name="number">The object number.</param>
    /// <param name="data">The file's own (decoded) bytes.</param>
    /// <param name="entries">Further stream dictionary entries (for example a <c>/Subtype</c> and a <c>/Params</c> dictionary).</param>
    /// <param name="flate">Whether the data is stored with <c>FlateDecode</c>.</param>
    /// <returns>The builder.</returns>
    public static PdfTestFileBuilder Stream(PdfTestFileBuilder builder, int number, byte[] data, string entries = "", bool flate = false)
    {
        if (!flate)
        {
            return builder.Stream(number, $"/Type /EmbeddedFile {entries}", data);
        }

        var stream = PdfStream.Create(data, [PdfNames.FlateDecode]);
        return builder.Stream(number, $"/Type /EmbeddedFile /Filter /FlateDecode {entries}", stream.EncodedData.ToArray());
    }

    /// <summary>
    ///     Writes a file specification.
    /// </summary>
    /// <param name="name">The file name as a PDF string in PDF syntax (for example <c>(a.txt)</c>), used as <c>/F</c> and <c>/UF</c>.</param>
    /// <param name="stream">The object number of the embedded file stream.</param>
    /// <param name="entries">Further entries (for example <c>/Desc (text) /AFRelationship /Data</c>).</param>
    /// <returns>The specification in PDF syntax.</returns>
    public static string Spec(string name, int stream, string entries = "") =>
        $"<< /Type /Filespec /F {name} /UF {name} /EF << /F {stream.ToString(CultureInfo.InvariantCulture)} 0 R /UF {stream.ToString(CultureInfo.InvariantCulture)} 0 R >> {entries} >>";

    /// <summary>
    ///     Writes text as a UTF-16 hexadecimal PDF string with a byte order mark.
    /// </summary>
    /// <param name="text">The text.</param>
    /// <returns>The string in PDF syntax.</returns>
    public static string Utf16(string text) => "<FEFF" + Convert.ToHexString(Encoding.BigEndianUnicode.GetBytes(text)) + ">";

    /// <summary>
    ///     Gets the bytes of ASCII text.
    /// </summary>
    /// <param name="text">The text.</param>
    /// <returns>The bytes.</returns>
    public static byte[] Bytes(string text) => Encoding.ASCII.GetBytes(text);
}
