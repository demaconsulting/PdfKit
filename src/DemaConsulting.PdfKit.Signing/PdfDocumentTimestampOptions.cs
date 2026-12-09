namespace DemaConsulting.PdfKit.Signing;

/// <summary>
///     The choices for a document timestamp: its field, digest, and reserved space.
/// </summary>
/// <remarks>
///     A document timestamp (<c>/Type /DocTimeStamp</c>, <c>/SubFilter /ETSI.RFC3161</c>, ISO 32000-2 §12.8.5) proves
///     that the whole document, including its earlier signatures, existed at the authority's time; it is permitted
///     after every certification level. Instances are immutable once initialized and thread-safe.
/// </remarks>
public sealed class PdfDocumentTimestampOptions
{
    /// <summary>
    ///     Gets the name of an existing empty signature field to fill, or of the new field to create; null (the
    ///     default) for a new invisible field named <c>TimestampN</c> with the first free number.
    /// </summary>
    public string? FieldName { get; init; }

    /// <summary>
    ///     Gets the digest algorithm of the timestamp imprint; <see cref="PdfDigestAlgorithm.Sha256"/> by default.
    /// </summary>
    public PdfDigestAlgorithm DigestAlgorithm { get; init; } = PdfDigestAlgorithm.Sha256;

    /// <summary>
    ///     Gets the number of bytes to reserve for the token, or null (the default) for the client's estimate with
    ///     one retry; between <see cref="PdfSignatureOptions.MinContentsSize"/> and
    ///     <see cref="PdfSignatureOptions.MaxContentsSize"/> when set.
    /// </summary>
    public int? ContentsSize { get; init; }

    /// <summary>
    ///     Checks that the options are valid.
    /// </summary>
    /// <exception cref="ArgumentException">Thrown when the digest algorithm is undefined or the reserved size is out of range.</exception>
    internal void Validate()
    {
        if (!Enum.IsDefined(DigestAlgorithm))
        {
            throw new ArgumentException("The digest algorithm is not defined.");
        }

        if (ContentsSize is < PdfSignatureOptions.MinContentsSize or > PdfSignatureOptions.MaxContentsSize)
        {
            throw new ArgumentException(
                $"The reserved size must be between {PdfSignatureOptions.MinContentsSize} and {PdfSignatureOptions.MaxContentsSize} bytes.");
        }
    }
}
