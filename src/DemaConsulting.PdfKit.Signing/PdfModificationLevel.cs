namespace DemaConsulting.PdfKit.Signing;

/// <summary>
///     The kinds of change an incremental update made after a signature, ordered from the most to the least benign.
/// </summary>
/// <remarks>
///     The order matches the DocMDP permission levels (ISO 32000-2 §12.8.2.2): a certification with
///     <see cref="PdfCertificationLevel.NoChanges"/> permits up to <see cref="DocumentSecurity"/>,
///     <see cref="PdfCertificationLevel.FormFilling"/> up to <see cref="FormFilling"/> (which includes signing), and
///     <see cref="PdfCertificationLevel.FormFillingAndAnnotations"/> up to <see cref="Annotations"/>. A revision's
///     level is the highest of its changes.
/// </remarks>
public enum PdfModificationLevel
{
    /// <summary>
    ///     Nothing changed (an update that only rewrote objects identically).
    /// </summary>
    None,

    /// <summary>
    ///     Document security only: a document timestamp, or long-term validation data in the document security store.
    /// </summary>
    DocumentSecurity,

    /// <summary>
    ///     Signatures: new or filled signature fields with their widgets, appearances, and signature dictionaries.
    /// </summary>
    Signatures,

    /// <summary>
    ///     Form filling: changed values and appearances of form fields other than signature fields.
    /// </summary>
    FormFilling,

    /// <summary>
    ///     Annotations: added or changed annotations other than form widgets.
    /// </summary>
    Annotations,

    /// <summary>
    ///     Any other change, such as page content, resources, the page tree, deleted objects, document information, or
    ///     a change that could not be analyzed.
    /// </summary>
    Other,
}
