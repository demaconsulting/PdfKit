namespace DemaConsulting.PdfKit;

/// <summary>
///     How an associated file relates to the document or the page it is associated with (the <c>/AFRelationship</c> entry
///     of a file specification, ISO 32000-2 §7.11.3, Table 43), which PDF/A-3 requires for every associated file.
/// </summary>
/// <remarks>
///     The names are the values of the standard, so <see cref="object.ToString"/> of a member is what is written and what
///     <see cref="PdfEmbeddedFile.Relationship"/> reads back.
/// </remarks>
public enum PdfAssociatedFileRelationship
{
    /// <summary>
    ///     The file is the original source material of the content (for example the Markdown a PDF was compiled from).
    /// </summary>
    Source,

    /// <summary>
    ///     The file represents information used to derive a visual presentation, such as the data of a table or a graph.
    /// </summary>
    Data,

    /// <summary>
    ///     The file is an alternative representation of the content, for example an audio or text alternative.
    /// </summary>
    Alternative,

    /// <summary>
    ///     The file represents a supplemental representation of the original source or data that may be more easily
    ///     consumable.
    /// </summary>
    Supplement,

    /// <summary>
    ///     The file is an encrypted payload document that should be displayed to the user if the PDF processor has the
    ///     cryptographic filter needed to decrypt it.
    /// </summary>
    EncryptedPayload,

    /// <summary>
    ///     The file is the data associated with the form fields of the document.
    /// </summary>
    FormData,

    /// <summary>
    ///     The file is a schema definition for the associated object.
    /// </summary>
    Schema,

    /// <summary>
    ///     The relationship is not known or cannot be described with the other values.
    /// </summary>
    Unspecified,
}
