using System.Diagnostics.CodeAnalysis;
using DemaConsulting.PdfKit.Objects;

namespace DemaConsulting.PdfKit;

/// <summary>
///     A structure namespace of a PDF 2.0 tagged document (ISO 32000-2 §14.7.4): the namespace an element's structure
///     type belongs to, with its role map to other namespaces.
/// </summary>
/// <remarks>
///     <para>
///         PDF 2.0 qualifies structure types by namespace: an element with an <c>/NS</c> entry has its type defined by
///         that namespace, and an element without one is in the PDF 1.7 standard structure namespace. Two namespaces
///         are standard: <c>http://iso.org/pdf/ssn</c> (PDF 1.7) and <c>http://iso.org/pdf2/ssn</c> (PDF 2.0). Any other
///         namespace (for example MathML) maps its types to standard ones through its <c>/RoleMapNS</c>, which
///         <see cref="PdfStructureTree.GetStandardType"/> follows.
///     </para>
///     <para>
///         The namespace is exposed, not modeled: <c>/Schema</c> and <c>/RoleMapNS</c> are available through
///         <see cref="Dictionary"/>. Instances are created by <see cref="PdfStructureTree.Read(PdfDocument, PdfStructureReadOptions, CancellationToken)"/>, one per namespace
///         dictionary, so they compare by identity. Immutable once read; the dictionary belongs to the document.
///     </para>
/// </remarks>
public sealed class PdfStructureNamespace
{
    /// <summary>
    ///     The URI of the PDF 1.7 standard structure namespace.
    /// </summary>
    [SuppressMessage("Security", "S5332:Using clear-text protocols is security-sensitive",
        Justification = "A namespace name defined by ISO 32000-2, compared as text and never fetched.")]
    [SuppressMessage("Major Code Smell", "S1075:URIs should not be hardcoded",
        Justification = "A fixed namespace name defined by ISO 32000-2, not a configurable location.")]
    internal const string Pdf17Uri = "http://iso.org/pdf/ssn";

    /// <summary>
    ///     The URI of the PDF 2.0 standard structure namespace.
    /// </summary>
    [SuppressMessage("Security", "S5332:Using clear-text protocols is security-sensitive",
        Justification = "A namespace name defined by ISO 32000-2, compared as text and never fetched.")]
    [SuppressMessage("Major Code Smell", "S1075:URIs should not be hardcoded",
        Justification = "A fixed namespace name defined by ISO 32000-2, not a configurable location.")]
    internal const string Pdf2Uri = "http://iso.org/pdf2/ssn";

    /// <summary>
    ///     Initializes a new instance of the <see cref="PdfStructureNamespace"/> class.
    /// </summary>
    /// <param name="dictionary">The namespace dictionary.</param>
    /// <param name="uri">The namespace URI read from <c>/NS</c>, or null.</param>
    /// <param name="roleMap">The resolved <c>/RoleMapNS</c> dictionary, or null.</param>
    internal PdfStructureNamespace(PdfDictionary dictionary, string? uri, PdfDictionary? roleMap)
    {
        Dictionary = dictionary;
        Uri = uri;
        RoleMap = roleMap;
        IsPdf2 = uri == Pdf2Uri;
        IsStandard = IsPdf2 || uri == Pdf17Uri;
    }

    /// <summary>
    ///     Gets the namespace URI (<c>/NS</c>), or null when the dictionary has none.
    /// </summary>
    public string? Uri { get; }

    /// <summary>
    ///     Gets the namespace dictionary, including <c>/Schema</c> and <c>/RoleMapNS</c>.
    /// </summary>
    /// <remarks>
    ///     The document's live dictionary: a direct edit is saved, and this snapshot, read once, does not change with
    ///     it.
    /// </remarks>
    public PdfDictionary Dictionary { get; }

    /// <summary>
    ///     Gets a value indicating whether this is the PDF 1.7 or the PDF 2.0 standard structure namespace.
    /// </summary>
    public bool IsStandard { get; }

    /// <summary>
    ///     Gets a value indicating whether this is the PDF 2.0 standard structure namespace.
    /// </summary>
    internal bool IsPdf2 { get; }

    /// <summary>
    ///     Gets the resolved <c>/RoleMapNS</c> dictionary, or null.
    /// </summary>
    internal PdfDictionary? RoleMap { get; }

    /// <summary>
    ///     Describes the namespace, for diagnostics.
    /// </summary>
    /// <returns>The URI, or <c>(no URI)</c>.</returns>
    public override string ToString() => Uri ?? "(no URI)";
}
