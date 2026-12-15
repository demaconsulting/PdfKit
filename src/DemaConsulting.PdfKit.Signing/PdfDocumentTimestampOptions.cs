namespace DemaConsulting.PdfKit.Signing;

/// <summary>
///     The choices for a document timestamp: its field, digest, and reserved space.
/// </summary>
/// <remarks>
///     A document timestamp (<c>/Type /DocTimeStamp</c>, <c>/SubFilter /ETSI.RFC3161</c>, ISO 32000-2 §12.8.5) proves
///     that the whole document, including its earlier signatures, existed at the authority's time; it is permitted
///     after every certification level. An immutable record, thread-safe; use <see langword="with"/> to change a copy. Each property is validated when it is set.
/// </remarks>
public sealed record PdfDocumentTimestampOptions
{
    /// <summary>
    ///     The value of <see cref="DigestAlgorithm"/>.
    /// </summary>
    private PdfDigestAlgorithm _digestAlgorithm = PdfDigestAlgorithm.Sha256;

    /// <summary>
    ///     The value of <see cref="ContentsSize"/>.
    /// </summary>
    private int? _contentsSize;

    /// <summary>
    ///     Gets the default options: an invisible field with a free name, SHA-256, and the client's estimate of the size.
    /// </summary>
    public static PdfDocumentTimestampOptions Default { get; } = new();

    /// <summary>
    ///     Gets the name of an existing empty signature field to fill, or of the new field to create; null (the
    ///     default) for a new invisible field named <c>TimestampN</c> with the first free number.
    /// </summary>
    public string? FieldName { get; init; }

    /// <summary>
    ///     Gets the digest algorithm of the timestamp imprint; <see cref="PdfDigestAlgorithm.Sha256"/> by default.
    /// </summary>
    /// <exception cref="ArgumentOutOfRangeException">Thrown when set to a value that is not defined.</exception>
    public PdfDigestAlgorithm DigestAlgorithm
    {
        get => _digestAlgorithm;
        init
        {
            if (!Enum.IsDefined(value))
            {
                throw new ArgumentOutOfRangeException(nameof(value), value, "The digest algorithm is not defined.");
            }

            _digestAlgorithm = value;
        }
    }

    /// <summary>
    ///     Gets the number of bytes to reserve for the token, or null (the default) for the client's estimate with
    ///     one retry; between <see cref="PdfSignatureOptions.MinContentsSize"/> and
    ///     <see cref="PdfSignatureOptions.MaxContentsSize"/> when set.
    /// </summary>
    /// <exception cref="ArgumentOutOfRangeException">Thrown when set outside the allowed range.</exception>
    public int? ContentsSize
    {
        get => _contentsSize;
        init
        {
            if (value is < PdfSignatureOptions.MinContentsSize or > PdfSignatureOptions.MaxContentsSize)
            {
                throw new ArgumentOutOfRangeException(
                    nameof(value),
                    value,
                    $"The reserved size must be between {PdfSignatureOptions.MinContentsSize} and {PdfSignatureOptions.MaxContentsSize} bytes.");
            }

            _contentsSize = value;
        }
    }
}
