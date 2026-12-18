using System.Globalization;
using System.Text;

namespace DemaConsulting.PdfKit.Core.Tests.TestSupport;

/// <summary>
///     Builds hand-written documents with chosen font dictionaries, resource dictionaries, form XObjects, and annotation
///     appearances for the tests of the font inventory.
/// </summary>
/// <remarks>
///     <para>
///         The file has a catalog (object 1), a page tree (object 2, 612 by 792 points, with the entries a test gives it,
///         for example inherited resources), the pages from object 100 on, and the tests' objects, which a test numbers
///         from 10 to 99, so that every entry that affects the inventory is visible in the test. Everything is written
///         in PDF syntax by the independent <see cref="PdfTestFileBuilder"/>. Not thread-safe; one instance builds one
///         file.
///     </para>
/// </remarks>
internal sealed class FontInventoryTestFile
{
    /// <summary>
    ///     The first object number of the pages.
    /// </summary>
    private const int FirstPageNumber = 100;

    /// <summary>
    ///     The page dictionaries' extra entries, in page order.
    /// </summary>
    private readonly List<string> _pages = [];

    /// <summary>
    ///     The objects the test wrote: a body in PDF syntax, or a stream's entries and data.
    /// </summary>
    private readonly SortedDictionary<int, (string Body, byte[]? Data)> _objects = [];

    /// <summary>
    ///     The extra entries of the page tree node.
    /// </summary>
    private string _treeEntries = string.Empty;

    /// <summary>
    ///     Adds a page.
    /// </summary>
    /// <param name="entries">The entries of the page dictionary, for example <c>/Resources &lt;&lt; ... &gt;&gt;</c>.</param>
    /// <returns>This file.</returns>
    public FontInventoryTestFile Page(string entries = "")
    {
        _pages.Add(entries);
        return this;
    }

    /// <summary>
    ///     Adds several pages with the same entries.
    /// </summary>
    /// <param name="count">The number of pages.</param>
    /// <param name="entries">The entries of each page dictionary.</param>
    /// <returns>This file.</returns>
    public FontInventoryTestFile Pages(int count, string entries)
    {
        for (var index = 0; index < count; index++)
        {
            _pages.Add(entries);
        }

        return this;
    }

    /// <summary>
    ///     Sets entries of the page tree node, which pages inherit (such as <c>/Resources</c>).
    /// </summary>
    /// <param name="entries">The entries.</param>
    /// <returns>This file.</returns>
    public FontInventoryTestFile Tree(string entries)
    {
        _treeEntries = entries;
        return this;
    }

    /// <summary>
    ///     Adds an object.
    /// </summary>
    /// <param name="number">The object number, from 10 to 99.</param>
    /// <param name="body">The object in PDF syntax.</param>
    /// <returns>This file.</returns>
    public FontInventoryTestFile Object(int number, string body)
    {
        _objects[number] = (body, null);
        return this;
    }

    /// <summary>
    ///     Adds a stream object, such as a form XObject or a font file.
    /// </summary>
    /// <param name="number">The object number, from 10 to 99.</param>
    /// <param name="entries">The entries of the stream dictionary.</param>
    /// <param name="content">The stream data, written as is.</param>
    /// <returns>This file.</returns>
    public FontInventoryTestFile Stream(int number, string entries, string content = "q Q")
    {
        _objects[number] = (entries, Encoding.Latin1.GetBytes(content));
        return this;
    }

    /// <summary>
    ///     Writes the file.
    /// </summary>
    /// <returns>The bytes of the document.</returns>
    public byte[] ToBytes()
    {
        var kids = string.Join(' ', Enumerable.Range(0, _pages.Count).Select(index => $"{FirstPageNumber + index} 0 R"));
        var builder = new PdfTestFileBuilder()
            .Object(1, "<< /Type /Catalog /Pages 2 0 R >>")
            .Object(2, $"<< /Type /Pages /Kids [{kids}] /Count {_pages.Count.ToString(CultureInfo.InvariantCulture)} /MediaBox [0 0 612 792] {_treeEntries} >>");
        foreach (var (number, (body, data)) in _objects)
        {
            if (data is null)
            {
                builder.Object(number, body);
            }
            else
            {
                builder.Stream(number, body, data);
            }
        }

        for (var index = 0; index < _pages.Count; index++)
        {
            builder.Object(FirstPageNumber + index, $"<< /Type /Page /Parent 2 0 R {_pages[index]} >>");
        }

        return builder.ClassicXref("/Root 1 0 R").Build();
    }

    /// <summary>
    ///     Writes the file and opens it.
    /// </summary>
    /// <returns>The opened document; the caller disposes it.</returns>
    public PdfDocument Open() => PdfDocument.Open(ToBytes());

    /// <summary>
    ///     Writes a font dictionary.
    /// </summary>
    /// <param name="subtype">The <c>/Subtype</c> without the slash.</param>
    /// <param name="baseFont">The <c>/BaseFont</c> without the slash.</param>
    /// <param name="extra">Further entries, for example <c>/FontDescriptor 20 0 R</c>.</param>
    /// <returns>The dictionary in PDF syntax.</returns>
    public static string Font(string subtype, string baseFont, string extra = "") =>
        $"<< /Type /Font /Subtype /{subtype} /BaseFont /{baseFont} {extra} >>";

    /// <summary>
    ///     Writes a font descriptor.
    /// </summary>
    /// <param name="baseFont">The <c>/FontName</c> without the slash.</param>
    /// <param name="fileEntry">The font file entry, for example <c>/FontFile2 21 0 R</c>; empty for none.</param>
    /// <returns>The dictionary in PDF syntax.</returns>
    public static string Descriptor(string baseFont, string fileEntry = "") =>
        $"<< /Type /FontDescriptor /FontName /{baseFont} /Flags 32 /FontBBox [0 0 1000 1000] /ItalicAngle 0 /Ascent 800 /Descent -200 /CapHeight 700 /StemV 80 {fileEntry} >>";
}
