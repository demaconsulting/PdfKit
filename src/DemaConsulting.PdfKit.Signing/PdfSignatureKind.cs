namespace DemaConsulting.PdfKit.Signing;

/// <summary>
///     The kind of a signature found in a document.
/// </summary>
public enum PdfSignatureKind
{
    /// <summary>
    ///     An approval signature: a signer's signature that does not restrict later changes by itself.
    /// </summary>
    Approval,

    /// <summary>
    ///     A certification signature: the document's DocMDP signature, which declares the changes permitted after it.
    /// </summary>
    Certification,

    /// <summary>
    ///     A document timestamp (<c>/Type /DocTimeStamp</c>): an RFC 3161 token over the document's bytes.
    /// </summary>
    DocumentTimestamp,
}
