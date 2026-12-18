using System.Globalization;
using System.Text;

namespace DemaConsulting.PdfKit.Core.Tests.TestSupport;

/// <summary>
///     Builds hand-written documents with chosen catalog entries, page entries, annotations, form fields, and action
///     dictionaries for the tests of the JavaScript inventory.
/// </summary>
/// <remarks>
///     <para>
///         The file has a catalog (object 1, with the entries a test gives it, for example <c>/OpenAction</c>), a page
///         tree (object 2, 612 by 792 points), the pages from object 100000 on, and the tests' objects, which a test
///         numbers from 3 to 99999, so that every entry that affects the inventory is visible in the test. Everything is
///         written in PDF syntax by the independent <see cref="PdfTestFileBuilder"/>. Not thread-safe; one instance
///         builds one file.
///     </para>
/// </remarks>
internal sealed class JavaScriptTestFile
{
    /// <summary>
    ///     The first object number of the pages.
    /// </summary>
    private const int FirstPageNumber = 100_000;

    /// <summary>
    ///     The page dictionaries' extra entries, in page order.
    /// </summary>
    private readonly List<string> _pages = [];

    /// <summary>
    ///     The objects the test wrote: a body in PDF syntax, or a stream's entries and data.
    /// </summary>
    private readonly SortedDictionary<int, (string Body, byte[]? Data)> _objects = [];

    /// <summary>
    ///     The extra entries of the catalog.
    /// </summary>
    private string _catalogEntries = string.Empty;

    /// <summary>
    ///     Sets entries of the catalog, such as <c>/OpenAction</c>, <c>/AA</c>, <c>/Names</c>, and <c>/AcroForm</c>.
    /// </summary>
    /// <param name="entries">The entries in PDF syntax.</param>
    /// <returns>This file.</returns>
    public JavaScriptTestFile Catalog(string entries)
    {
        _catalogEntries = entries;
        return this;
    }

    /// <summary>
    ///     Adds a page.
    /// </summary>
    /// <param name="entries">The entries of the page dictionary, for example <c>/AA &lt;&lt; ... &gt;&gt;</c>.</param>
    /// <returns>This file.</returns>
    public JavaScriptTestFile Page(string entries = "")
    {
        _pages.Add(entries);
        return this;
    }

    /// <summary>
    ///     Adds an object.
    /// </summary>
    /// <param name="number">The object number, from 3 to 99999.</param>
    /// <param name="body">The object in PDF syntax.</param>
    /// <returns>This file.</returns>
    public JavaScriptTestFile Object(int number, string body)
    {
        _objects[number] = (body, null);
        return this;
    }

    /// <summary>
    ///     Adds a stream object, such as the <c>/JS</c> stream of an action.
    /// </summary>
    /// <param name="number">The object number, from 3 to 99999.</param>
    /// <param name="entries">The entries of the stream dictionary.</param>
    /// <param name="data">The stream data, written as is.</param>
    /// <returns>This file.</returns>
    public JavaScriptTestFile Stream(int number, string entries, byte[] data)
    {
        _objects[number] = (entries, data);
        return this;
    }

    /// <summary>
    ///     Adds a stream object with text data in the encoding of Latin-1.
    /// </summary>
    /// <param name="number">The object number, from 3 to 99999.</param>
    /// <param name="entries">The entries of the stream dictionary.</param>
    /// <param name="content">The stream data, written as is.</param>
    /// <returns>This file.</returns>
    public JavaScriptTestFile Stream(int number, string entries, string content) =>
        Stream(number, entries, Encoding.Latin1.GetBytes(content));

    /// <summary>
    ///     Writes the file.
    /// </summary>
    /// <returns>The bytes of the document.</returns>
    public byte[] ToBytes()
    {
        var kids = string.Join(' ', Enumerable.Range(0, _pages.Count).Select(index => $"{FirstPageNumber + index} 0 R"));
        var builder = new PdfTestFileBuilder()
            .Object(1, $"<< /Type /Catalog /Pages 2 0 R {_catalogEntries} >>")
            .Object(2, $"<< /Type /Pages /Kids [{kids}] /Count {_pages.Count.ToString(CultureInfo.InvariantCulture)} /MediaBox [0 0 612 792] >>");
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
    ///     Writes a JavaScript action with a literal string source.
    /// </summary>
    /// <param name="source">The source in PDF string syntax without the parentheses (escape parentheses and backslashes).</param>
    /// <param name="extra">Further entries, for example <c>/Next 20 0 R</c>.</param>
    /// <returns>The dictionary in PDF syntax.</returns>
    public static string Script(string source, string extra = "") => $"<< /Type /Action /S /JavaScript /JS ({source}) {extra} >>";

    /// <summary>
    ///     Writes an action that is not JavaScript.
    /// </summary>
    /// <param name="extra">Further entries, for example <c>/Next 20 0 R</c>.</param>
    /// <returns>A URI action in PDF syntax.</returns>
    public static string Uri(string extra = "") => $"<< /Type /Action /S /URI /URI (https://example.com/) {extra} >>";

    /// <summary>
    ///     Writes a widget annotation merged with a text field.
    /// </summary>
    /// <param name="name">The partial field name.</param>
    /// <param name="extra">Further entries, for example <c>/AA &lt;&lt; /K 30 0 R &gt;&gt;</c>.</param>
    /// <returns>The dictionary in PDF syntax.</returns>
    public static string TextField(string name, string extra = "") =>
        $"<< /Type /Annot /Subtype /Widget /FT /Tx /T ({name}) /Rect [10 10 100 30] {extra} >>";
}
