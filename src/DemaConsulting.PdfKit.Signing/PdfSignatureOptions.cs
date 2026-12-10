namespace DemaConsulting.PdfKit.Signing;

/// <summary>
///     The choices for one signature: its field and appearance, encoding, digest, descriptive entries, time,
///     permissions, timestamp, and reserved space.
/// </summary>
/// <remarks>
///     The defaults create an invisible PAdES B-B signature (<see cref="PdfSubFilter.CadesDetached"/>, SHA-256) in a
///     new field named <c>Signature1</c> (or the next free number) on the first page, signed now. Instances are
///     immutable once initialized and may be shared between threads, provided the appearance and timestamp client are.
/// </remarks>
public sealed class PdfSignatureOptions
{
    /// <summary>
    ///     The smallest explicit reservation, in bytes.
    /// </summary>
    public const int MinContentsSize = 1024;

    /// <summary>
    ///     The largest reservation, in bytes.
    /// </summary>
    public const int MaxContentsSize = 4 * 1024 * 1024;

    /// <summary>
    ///     Gets the name of an existing empty signature field to fill, or of the new field to create; null (the
    ///     default) for a new field named <c>SignatureN</c> with the first free number. A new name must not contain a
    ///     period.
    /// </summary>
    public string? FieldName { get; init; }

    /// <summary>
    ///     Gets the zero-based index of the page that receives a new field's widget; 0 by default. Ignored when an
    ///     existing field is filled.
    /// </summary>
    public int PageIndex { get; init; }

    /// <summary>
    ///     Gets the visible appearance, or null (the default) for an invisible signature.
    /// </summary>
    public PdfSignatureAppearance? Appearance { get; init; }

    /// <summary>
    ///     Gets the signature encoding; <see cref="PdfSubFilter.CadesDetached"/> by default.
    /// </summary>
    public PdfSubFilter SubFilter { get; init; } = PdfSubFilter.CadesDetached;

    /// <summary>
    ///     Gets the digest algorithm; <see cref="PdfDigestAlgorithm.Sha256"/> by default.
    /// </summary>
    public PdfDigestAlgorithm DigestAlgorithm { get; init; } = PdfDigestAlgorithm.Sha256;

    /// <summary>
    ///     Gets the printed name of the signer (<c>/Name</c> and the appearance), or null (the default) for the simple
    ///     name of the signer certificate.
    /// </summary>
    public string? SignerName { get; init; }

    /// <summary>
    ///     Gets the reason for signing (<c>/Reason</c>), which records the meaning of the signature (for example
    ///     "Approved" or "Reviewed", 21 CFR 11.50), or null.
    /// </summary>
    public string? Reason { get; init; }

    /// <summary>
    ///     Gets the location of signing (<c>/Location</c>), or null.
    /// </summary>
    public string? Location { get; init; }

    /// <summary>
    ///     Gets the signer's contact information (<c>/ContactInfo</c>), or null.
    /// </summary>
    public string? ContactInfo { get; init; }

    /// <summary>
    ///     Gets the signing time recorded in <c>/M</c> (whole seconds), or null (the default) for the current time.
    /// </summary>
    /// <remarks>
    ///     The time is the signer's claim; a signature timestamp (<see cref="TimestampClient"/>) proves it.
    /// </remarks>
    public DateTimeOffset? SigningTime { get; init; }

    /// <summary>
    ///     Gets the certification level, making this the document's certification (DocMDP) signature, or null (the
    ///     default) for an approval signature. Only the first signature of a document can certify it.
    /// </summary>
    public PdfCertificationLevel? Certification { get; init; }

    /// <summary>
    ///     Gets the fields whose values this signature locks (FieldMDP), or null (the default) for none. When an existing
    ///     field with a <c>/Lock</c> dictionary is filled, the field's own lock is always applied; a lock given here must
    ///     then be the same, or signing fails with a <see cref="PdfSigningException"/> before the signer is called.
    /// </summary>
    public PdfFieldLock? FieldLock { get; init; }

    /// <summary>
    ///     Gets the time-stamping authority for a signature timestamp (PAdES B-T), or null (the default) for none.
    /// </summary>
    public IPdfTimestampClient? TimestampClient { get; init; }

    /// <summary>
    ///     Gets the number of bytes to reserve for the CMS signature, or null (the default) to estimate it and, if the
    ///     estimate is too small, build the update once more with the required size (calling the signer and the
    ///     authority again). Must be between <see cref="MinContentsSize"/> and <see cref="MaxContentsSize"/> when set;
    ///     an explicit size that is too small fails without a second attempt.
    /// </summary>
    public int? ContentsSize { get; init; }

    /// <summary>
    ///     Gets a value indicating whether the signer may create a new signature field in a document certified with
    ///     <see cref="PdfCertificationLevel.FormFilling"/> (DocMDP <c>/P 2</c>); <see langword="false"/> by default.
    /// </summary>
    /// <remarks>
    ///     Under <c>/P 2</c> only filling form fields and signing existing signature fields are permitted, so by default
    ///     signing a name that is not an existing field throws <see cref="PdfSigningException"/> before the signer is
    ///     called. Set this to create the field anyway; the verifier then reports the certification as not intact unless
    ///     <see cref="PdfVerificationOptions.AllowNewSignatureFieldsUnderFormFillCertification"/> is set.
    /// </remarks>
    public bool AllowNewSignatureFieldsUnderFormFillCertification { get; init; }

    /// <summary>
    ///     Checks that the options form a valid combination.
    /// </summary>
    /// <exception cref="ArgumentException">
    ///     Thrown when an enumeration value is undefined, the page index is negative, the field lock is invalid, the
    ///     appearance font size is outside 1 to 72 points or its font is null, or the reserved size is out of range.
    /// </exception>
    internal void Validate()
    {
        if (!Enum.IsDefined(SubFilter) || !Enum.IsDefined(DigestAlgorithm) ||
            (Certification is { } level && !Enum.IsDefined(level)))
        {
            throw new ArgumentException("The signature options contain an undefined enumeration value.");
        }

        if (PageIndex < 0)
        {
            throw new ArgumentException("The page index must not be negative.");
        }

        FieldLock?.Validate(nameof(FieldLock));
        if (Appearance is not null &&
            (Appearance.Font is null || Appearance.FontSize is < 1 or > 72 || Appearance.FontSize is double.NaN))
        {
            throw new ArgumentException("The appearance needs a font and a font size between 1 and 72 points.");
        }

        if (Appearance?.Rectangle is { } rectangle &&
            (!double.IsFinite(rectangle.Width) || !double.IsFinite(rectangle.Height) ||
             Math.Abs(rectangle.Width) < 1 || Math.Abs(rectangle.Height) < 1))
        {
            throw new ArgumentException("The appearance rectangle must be at least one point wide and high.");
        }

        if (ContentsSize is < MinContentsSize or > MaxContentsSize)
        {
            throw new ArgumentException(
                $"The reserved signature size must be between {MinContentsSize} and {MaxContentsSize} bytes.");
        }
    }
}
