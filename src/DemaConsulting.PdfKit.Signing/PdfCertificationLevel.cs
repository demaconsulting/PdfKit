namespace DemaConsulting.PdfKit.Signing;

/// <summary>
///     The changes a certification signature permits after it (the DocMDP permissions <c>/P</c> of ISO 32000-2
///     §12.8.2.2).
/// </summary>
/// <remarks>
///     A certification signature is the first signature of a document and declares which later incremental updates
///     keep it valid. For a multi-step approval workflow use <see cref="FormFilling"/>, which still allows the later
///     approval signatures. Adding document timestamps (and, in future, validation data) is permitted at every level.
/// </remarks>
public enum PdfCertificationLevel
{
    /// <summary>
    ///     No changes: any later change except a document timestamp invalidates the certification (<c>/P 1</c>).
    /// </summary>
    NoChanges = 1,

    /// <summary>
    ///     Filling in form fields and signing permitted (<c>/P 2</c>).
    /// </summary>
    FormFilling = 2,

    /// <summary>
    ///     Filling in form fields, signing, and creating, changing, and deleting annotations permitted (<c>/P 3</c>).
    /// </summary>
    FormFillingAndAnnotations = 3,
}
