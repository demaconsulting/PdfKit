namespace DemaConsulting.PdfKit.Objects;

/// <summary>
///     The <see cref="DemaConsulting.PdfKit.Objects"/> namespace is the low-level PDF object model: the value types a
///     PDF file is made of. <see cref="PdfObject"/> is the closed base type of <see cref="PdfNull"/>,
///     <see cref="PdfBoolean"/>, <see cref="PdfInteger"/>, <see cref="PdfReal"/>, <see cref="PdfString"/>,
///     <see cref="PdfName"/>, <see cref="PdfArray"/>, <see cref="PdfDictionary"/>, <see cref="PdfStream"/>, and
///     <see cref="PdfReference"/>, so a <c>switch</c> over the concrete types covers every value.
/// </summary>
/// <remarks>
///     <para>
///         A dictionary value may be stored directly or as an indirect <see cref="PdfReference"/>. Read values with the
///         typed accessors that take an <see cref="IPdfObjectResolver"/> (a <see cref="PdfDocument"/> is one), such as
///         <see cref="PdfDictionary.Get{T}(string, IPdfObjectResolver)"/>, which follow references and return
///         <see langword="null"/> when the entry is missing or has another type. A <see cref="PdfObjectId"/> names an
///         indirect object by number and generation, and <see cref="PdfStream.Decode(IPdfObjectResolver)"/> decodes a
///         stream through the general-purpose filters; image data such as JPEG is handed back undecoded.
///     </para>
///     <para>
///         The objects a <see cref="PdfDocument"/> returns are its own cached, mutable instances: changing an array or
///         dictionary edits the document, and saving writes the change. Most applications use the higher-level types of
///         the <see cref="DemaConsulting.PdfKit"/> namespace (pages, content, text extraction, structure) and reach for
///         these types only for entries the library does not model.
///     </para>
/// </remarks>
/// <example>
///     Create a document, set and read typed entries of its catalog, and describe any object by its type:
///     <code language="csharp">
///     using DemaConsulting.PdfKit;
///     using DemaConsulting.PdfKit.Objects;
///
///     using var document = PdfDocument.Create();
///     document.AddPage(PdfPageSize.Letter);
///     document.Catalog["Lang"] = PdfString.FromText("en-US");
///
///     var language = document.Catalog.Get&lt;PdfString&gt;("Lang", document)?.ToText();
///     var pages = document.Catalog.Get&lt;PdfDictionary&gt;("Pages", document);
///     Console.WriteLine($"{language}: {Describe(pages!)}");
///
///     static string Describe(PdfObject value) => value switch
///     {
///         PdfNull => "null",
///         PdfBoolean boolean => boolean.Value ? "true" : "false",
///         PdfInteger integer => $"integer {integer.Value}",
///         PdfReal real => $"real {real.Value}",
///         PdfString text => $"string \"{text.ToText()}\"",
///         PdfName name => $"name /{name.Value}",
///         PdfArray array => $"array of {array.Count}",
///         PdfStream stream => $"stream of {stream.EncodedData.Length} bytes",
///         PdfDictionary dictionary => $"dictionary of {dictionary.Count}",
///         PdfReference reference => $"reference to {reference.Id}",
///         _ => value.GetType().Name,
///     };
///     </code>
/// </example>
internal static class NamespaceDoc
{
}
