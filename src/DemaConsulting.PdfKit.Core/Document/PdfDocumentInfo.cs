using DemaConsulting.PdfKit.Objects;

namespace DemaConsulting.PdfKit;

/// <summary>
///     The document information dictionary: title, author, and the other descriptive entries.
/// </summary>
/// <remarks>
///     <para>
///         The trailer's <c>/Info</c> entry names the document information dictionary (ISO 32000-2 §14.3.3). The
///         text entries are decoded with <see cref="PdfString.ToText"/>, so UTF-16, UTF-8, and PDFDocEncoding
///         strings all read correctly, and the dates are parsed with <see cref="PdfDate.TryParse"/>. An entry that
///         is missing, not a string, or not a valid date reads as <see langword="null"/>; a document without
///         <c>/Info</c> has an empty dictionary and every property null. PDF 2.0 deprecates the dictionary in favor
///         of XMP metadata, but most documents still carry it.
///     </para>
///     <para>
///         The values are read once when the instance is created and are immutable; the instance is thread-safe.
///         <see cref="Dictionary"/> is the document's own mutable dictionary and gives access to custom entries.
///     </para>
/// </remarks>
public sealed class PdfDocumentInfo
{
    /// <summary>
    ///     Initializes a new instance of the <see cref="PdfDocumentInfo"/> class by reading a document
    ///     information dictionary.
    /// </summary>
    /// <param name="dictionary">The document information dictionary; must not be null (empty when absent).</param>
    /// <param name="resolver">The resolver for entries written as indirect references; must not be null.</param>
    /// <exception cref="ArgumentNullException">Thrown when an argument is null.</exception>
    /// <exception cref="PdfFormatException">Thrown when loading an indirect entry fails.</exception>
    internal PdfDocumentInfo(PdfDictionary dictionary, IPdfObjectResolver resolver)
    {
        ArgumentNullException.ThrowIfNull(dictionary);
        ArgumentNullException.ThrowIfNull(resolver);
        Dictionary = dictionary;
        Title = ReadText(dictionary, PdfName.Title, resolver);
        Author = ReadText(dictionary, PdfName.Author, resolver);
        Subject = ReadText(dictionary, PdfName.Subject, resolver);
        Keywords = ReadText(dictionary, PdfName.Keywords, resolver);
        Creator = ReadText(dictionary, PdfName.Creator, resolver);
        Producer = ReadText(dictionary, PdfName.Producer, resolver);
        CreationDate = ReadDate(dictionary, PdfName.CreationDate, resolver);
        ModificationDate = ReadDate(dictionary, PdfName.ModDate, resolver);
    }

    /// <summary>
    ///     Gets the document's title (<c>/Title</c>), or <see langword="null"/>.
    /// </summary>
    public string? Title { get; }

    /// <summary>
    ///     Gets the name of the person who created the document (<c>/Author</c>), or <see langword="null"/>.
    /// </summary>
    public string? Author { get; }

    /// <summary>
    ///     Gets the subject of the document (<c>/Subject</c>), or <see langword="null"/>.
    /// </summary>
    public string? Subject { get; }

    /// <summary>
    ///     Gets the keywords associated with the document (<c>/Keywords</c>), or <see langword="null"/>.
    /// </summary>
    public string? Keywords { get; }

    /// <summary>
    ///     Gets the name of the application that created the original content (<c>/Creator</c>), or
    ///     <see langword="null"/>.
    /// </summary>
    public string? Creator { get; }

    /// <summary>
    ///     Gets the name of the application that wrote the PDF file (<c>/Producer</c>), or <see langword="null"/>.
    /// </summary>
    public string? Producer { get; }

    /// <summary>
    ///     Gets the date and time the document was created (<c>/CreationDate</c>), or <see langword="null"/>.
    /// </summary>
    public DateTimeOffset? CreationDate { get; }

    /// <summary>
    ///     Gets the date and time the document was most recently modified (<c>/ModDate</c>), or
    ///     <see langword="null"/>.
    /// </summary>
    public DateTimeOffset? ModificationDate { get; }

    /// <summary>
    ///     Gets the document information dictionary itself, for entries without a property.
    /// </summary>
    public PdfDictionary Dictionary { get; }

    /// <summary>
    ///     Reads a text string entry.
    /// </summary>
    /// <param name="dictionary">The document information dictionary.</param>
    /// <param name="key">The entry key.</param>
    /// <param name="resolver">The resolver for an indirect value.</param>
    /// <returns>The decoded text, or <see langword="null"/> when the entry is missing or not a string.</returns>
    private static string? ReadText(PdfDictionary dictionary, PdfName key, IPdfObjectResolver resolver) =>
        (resolver.Resolve(dictionary.Get(key)) as PdfString)?.ToText();

    /// <summary>
    ///     Reads a date entry.
    /// </summary>
    /// <param name="dictionary">The document information dictionary.</param>
    /// <param name="key">The entry key.</param>
    /// <param name="resolver">The resolver for an indirect value.</param>
    /// <returns>The date, or <see langword="null"/> when the entry is missing, not a string, or not a valid date.</returns>
    private static DateTimeOffset? ReadDate(PdfDictionary dictionary, PdfName key, IPdfObjectResolver resolver) =>
        PdfDate.TryParse(ReadText(dictionary, key, resolver), out var value) ? value : null;
}
