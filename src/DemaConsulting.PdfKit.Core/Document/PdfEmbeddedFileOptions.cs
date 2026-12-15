namespace DemaConsulting.PdfKit;

/// <summary>
///     The optional descriptive entries of a file embedded with <see cref="PdfEmbeddedFileBuilder"/>.
/// </summary>
/// <remarks>
///     <para>
///         Every property is optional. The values are what <see cref="PdfEmbeddedFile"/> reads back:
///         <see cref="MediaType"/> as <see cref="PdfEmbeddedFile.MediaType"/>, <see cref="Description"/> as
///         <see cref="PdfEmbeddedFile.Description"/>, <see cref="CreationDate"/> and <see cref="ModificationDate"/> as
///         <see cref="PdfEmbeddedFile.CreationDate"/> and <see cref="PdfEmbeddedFile.ModificationDate"/>, and
///         <see cref="Relationship"/> as <see cref="PdfEmbeddedFile.Relationship"/>.
///     </para>
///     <para>
///         <b>Associated files (PDF/A-3).</b> Setting <see cref="Relationship"/> makes the file an associated file: the
///         file specification gets <c>/AFRelationship</c> and is also listed in the <c>/AF</c> array of the catalog, or of
///         <see cref="AssociatedPage"/> when one is given. PDF/A-3 requires each embedded file to be associated, and an
///         embedded file stream to have a <c>/Subtype</c> and a modification date, so give <see cref="MediaType"/> and
///         <see cref="ModificationDate"/> for such files. An immutable record, thread-safe to read; use <see langword="with"/> to change a copy.
///     </para>
/// </remarks>
public sealed record PdfEmbeddedFileOptions
{
    /// <summary>
    ///     The relationship of the file.
    /// </summary>
    private PdfAssociatedFileRelationship? _relationship;

    /// <summary>
    ///     Gets the default options: no descriptive entry.
    /// </summary>
    public static PdfEmbeddedFileOptions Default { get; } = new();

    /// <summary>
    ///     Gets the media (MIME) type of the file, such as <c>text/markdown</c> or <c>application/pdf</c>, written as the
    ///     <c>/Subtype</c> of the embedded file stream (the slash is escaped in the name); <see langword="null"/> for none.
    /// </summary>
    public string? MediaType { get; init; }

    /// <summary>
    ///     Gets the description of the file, shown by viewers (<c>/Desc</c>); <see langword="null"/> for none.
    /// </summary>
    public string? Description { get; init; }

    /// <summary>
    ///     Gets the creation date of the file (<c>/Params /CreationDate</c>); <see langword="null"/> for none. Fractions of
    ///     a second are dropped.
    /// </summary>
    public DateTimeOffset? CreationDate { get; init; }

    /// <summary>
    ///     Gets the modification date of the file (<c>/Params /ModDate</c>); <see langword="null"/> for none. Fractions of
    ///     a second are dropped.
    /// </summary>
    public DateTimeOffset? ModificationDate { get; init; }

    /// <summary>
    ///     Gets the relationship of the file to the document or page, which makes it an associated file;
    ///     <see langword="null"/> for a file that is only an attachment.
    /// </summary>
    /// <exception cref="ArgumentOutOfRangeException">Thrown when set to a value that is not defined.</exception>
    public PdfAssociatedFileRelationship? Relationship
    {
        get => _relationship;
        init => _relationship = value is { } relationship && !Enum.IsDefined(relationship)
            ? throw new ArgumentOutOfRangeException(nameof(value), value, "The relationship is not defined.")
            : value;
    }

    /// <summary>
    ///     Gets the page the file is associated with (listed in the page's <c>/AF</c> array); <see langword="null"/> for
    ///     the document (the catalog's <c>/AF</c> array). Requires <see cref="Relationship"/>.
    /// </summary>
    public PdfPage? AssociatedPage { get; init; }
}
