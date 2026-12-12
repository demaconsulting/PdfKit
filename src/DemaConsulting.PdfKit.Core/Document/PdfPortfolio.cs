using DemaConsulting.PdfKit.Objects;

namespace DemaConsulting.PdfKit;

/// <summary>
///     The portfolio (collection) description of a document: how a PDF reader presents the embedded files as a
///     portfolio, read from the catalog's <c>/Collection</c> dictionary (ISO 32000-2 §7.11.6).
/// </summary>
/// <remarks>
///     <para>
///         A PDF portfolio is a document whose embedded files are the point: the reader shows them as a list or tiles
///         with the columns of the schema. This type gives the basics of that description: the initial document, the
///         view, the schema fields, and the sort keys. Its presence (<see cref="PdfEmbeddedFiles.Portfolio"/> is not
///         null) is how a program recognizes a portfolio. The per-file values of the columns are the
///         <see cref="PdfEmbeddedFile.CollectionItem"/> entries.
///     </para>
///     <para>
///         The reading never throws for malformed data: a damaged entry reads as absent and is reported in
///         <see cref="PdfEmbeddedFiles.Issues"/>, and at most 1,000 schema fields are read. Instances are created only
///         by the library.
///     </para>
/// </remarks>
public sealed class PdfPortfolio
{
    /// <summary>
    ///     The largest number of schema fields read.
    /// </summary>
    internal const int MaxSchemaFields = 1_000;

    /// <summary>
    ///     The largest number of sort keys read.
    /// </summary>
    internal const int MaxSortKeys = 100;

    /// <summary>
    ///     Initializes a new instance of the <see cref="PdfPortfolio"/> class.
    /// </summary>
    /// <param name="dictionary">The <c>/Collection</c> dictionary.</param>
    /// <param name="initialDocument">The name of the initial document, or null.</param>
    /// <param name="view">The view code.</param>
    /// <param name="schema">The schema fields.</param>
    /// <param name="sortKeys">The sort keys.</param>
    private PdfPortfolio(PdfDictionary dictionary, string? initialDocument, string view, IReadOnlyList<PdfPortfolioField> schema, IReadOnlyList<string> sortKeys)
    {
        Dictionary = dictionary;
        InitialDocument = initialDocument;
        View = view;
        Schema = schema;
        SortKeys = sortKeys;
    }

    /// <summary>
    ///     Gets the <c>/Collection</c> dictionary, the document's own mutable dictionary.
    /// </summary>
    public PdfDictionary Dictionary { get; }

    /// <summary>
    ///     Gets the name (a name-tree key) of the file the reader shows first (<c>/D</c>), or null when none is named.
    /// </summary>
    public string? InitialDocument { get; }

    /// <summary>
    ///     Gets the initial view (<c>/View</c>): <c>D</c> for details, <c>T</c> for tiles, or <c>H</c> for hidden; the
    ///     default is <c>D</c>. Another value is returned as written.
    /// </summary>
    public string View { get; }

    /// <summary>
    ///     Gets the schema fields (the columns), those with an order (<c>/O</c>) first in that order, then the others in
    ///     the dictionary's order; empty when the collection has no schema.
    /// </summary>
    public IReadOnlyList<PdfPortfolioField> Schema { get; }

    /// <summary>
    ///     Gets the keys of the schema fields the files are sorted by (<c>/Sort /S</c>), in order; empty when the
    ///     collection has no sort.
    /// </summary>
    public IReadOnlyList<string> SortKeys { get; }

    /// <summary>
    ///     Reads a collection dictionary.
    /// </summary>
    /// <param name="dictionary">The <c>/Collection</c> dictionary.</param>
    /// <param name="resolver">The resolver.</param>
    /// <param name="log">The log that receives defects and limits.</param>
    /// <returns>The portfolio.</returns>
    /// <exception cref="ObjectDisposedException">Thrown when the resolver's document has been disposed.</exception>
    internal static PdfPortfolio Read(PdfDictionary dictionary, IPdfObjectResolver resolver, ExtractionIssueLog log)
    {
        var initial = PdfForm.ReadEntry(dictionary, "D", resolver) switch
        {
            PdfString text => PdfEmbeddedFiles.Truncate(text.ToText(), PdfEmbeddedFiles.MaxNameLength, "portfolio initial document name", log),
            PdfName name => PdfEmbeddedFiles.Truncate(name.Value, PdfEmbeddedFiles.MaxNameLength, "portfolio initial document name", log),
            _ => null,
        };
        var view = PdfForm.ReadEntry(dictionary, "View", resolver) is PdfName viewName ? viewName.Value : "D";
        return new PdfPortfolio(dictionary, initial, view, ReadSchema(dictionary, resolver, log), ReadSortKeys(dictionary, resolver, log));
    }

    /// <summary>
    ///     Reads the schema fields.
    /// </summary>
    /// <param name="dictionary">The <c>/Collection</c> dictionary.</param>
    /// <param name="resolver">The resolver.</param>
    /// <param name="log">The log.</param>
    /// <returns>The fields, ordered.</returns>
    /// <exception cref="ObjectDisposedException">Thrown when the resolver's document has been disposed.</exception>
    private static List<PdfPortfolioField> ReadSchema(PdfDictionary dictionary, IPdfObjectResolver resolver, ExtractionIssueLog log)
    {
        var fields = new List<PdfPortfolioField>();
        if (PdfForm.ReadEntry(dictionary, "Schema", resolver) is not PdfDictionary schema)
        {
            return fields;
        }

        foreach (var (key, raw) in schema)
        {
            // The type entry of the schema dictionary is not a field
            if (key.Value == "Type")
            {
                continue;
            }

            if (fields.Count >= MaxSchemaFields)
            {
                log.AddLimit($"The portfolio schema has more than {MaxSchemaFields} fields; later fields are not read.", "PortfolioSchemaFields", MaxSchemaFields);
                break;
            }

            if (NameTreeReader.TryResolve(raw, resolver) is not PdfDictionary field)
            {
                log.AddDefect($"portfolio schema field '{PdfEmbeddedFiles.Shorten(key.Value)}' is not a dictionary");
                continue;
            }

            fields.Add(new PdfPortfolioField(
                PdfEmbeddedFiles.Truncate(key.Value, PdfEmbeddedFiles.MaxNameLength, "a portfolio schema field key", log),
                PdfForm.ReadEntry(field, "N", resolver) is PdfString fieldName ? PdfEmbeddedFiles.Truncate(fieldName.ToText(), PdfEmbeddedFiles.MaxNameLength, "portfolio field name", log) : null,
                PdfForm.ReadEntry(field, "Subtype", resolver) is PdfName type ? type.Value : null,
                PdfForm.ReadEntry(field, "O", resolver) is PdfInteger { Value: >= 0 and <= int.MaxValue } order ? (int)order.Value : null,
                PdfForm.ReadEntry(field, "V", resolver) is not PdfBoolean { Value: false },
                PdfForm.ReadEntry(field, "E", resolver) is PdfBoolean { Value: true }));
        }

        // Fields with an order first in that order; the sort is stable, so the others keep the dictionary's order
        return fields
            .Select((field, position) => (field, position))
            .OrderBy(item => item.field.Order.HasValue ? 0 : 1)
            .ThenBy(item => item.field.Order ?? 0)
            .ThenBy(item => item.position)
            .Select(item => item.field)
            .ToList();
    }

    /// <summary>
    ///     Reads the sort keys.
    /// </summary>
    /// <param name="dictionary">The <c>/Collection</c> dictionary.</param>
    /// <param name="resolver">The resolver.</param>
    /// <param name="log">The log.</param>
    /// <returns>The keys.</returns>
    /// <exception cref="ObjectDisposedException">Thrown when the resolver's document has been disposed.</exception>
    private static List<string> ReadSortKeys(PdfDictionary dictionary, IPdfObjectResolver resolver, ExtractionIssueLog log)
    {
        var keys = new List<string>();
        if (PdfForm.ReadEntry(dictionary, "Sort", resolver) is not PdfDictionary sort)
        {
            return keys;
        }

        // The sort key is one name, or an array of names (a multi-level sort)
        switch (PdfForm.ReadEntry(sort, "S", resolver))
        {
            case PdfName single:
                keys.Add(PdfEmbeddedFiles.Truncate(single.Value, PdfEmbeddedFiles.MaxNameLength, "a portfolio sort key", log));
                break;
            case PdfArray many:
                for (var index = 0; index < many.Count && keys.Count < MaxSortKeys; index++)
                {
                    if (NameTreeReader.TryResolve(many[index], resolver) is PdfName name)
                    {
                        keys.Add(PdfEmbeddedFiles.Truncate(name.Value, PdfEmbeddedFiles.MaxNameLength, "a portfolio sort key", log));
                    }
                }

                if (many.Count > MaxSortKeys)
                {
                    log.AddDefect($"the portfolio sort lists more than {MaxSortKeys} keys; later keys are not read");
                }

                break;
        }

        return keys;
    }
}

/// <summary>
///     One field (column) of a portfolio's schema.
/// </summary>
/// <param name="Key">The key of the field, as the files' <see cref="PdfEmbeddedFile.CollectionItem"/> entries use it.</param>
/// <param name="Name">The name shown as the column title (<c>/N</c>), or null.</param>
/// <param name="FieldType">
///     The type of the field's value (<c>/Subtype</c>) as written: <c>S</c> (text), <c>D</c> (date), <c>N</c> (number),
///     or one of the file's own properties (<c>F</c>, <c>Desc</c>, <c>ModDate</c>, <c>CreationDate</c>, <c>Size</c>,
///     <c>CompressedSize</c>); null when absent.
/// </param>
/// <param name="Order">The position of the column (<c>/O</c>), or null when none is given.</param>
/// <param name="IsVisible">Whether the column is shown (<c>/V</c>); true when not stated.</param>
/// <param name="IsEditable">Whether a user may edit the values (<c>/E</c>); false when not stated.</param>
public sealed record PdfPortfolioField(string Key, string? Name, string? FieldType, int? Order, bool IsVisible, bool IsEditable);
