namespace DemaConsulting.PdfKit.Signing;

/// <summary>
///     The exception thrown when a signature or document timestamp cannot be created.
/// </summary>
/// <remarks>
///     Raised for problems of the signing operation rather than of the caller's arguments: the document's
///     permissions forbid another signature, the field to fill is already signed, the reserved space is too small,
///     the appearance text cannot be shown with the chosen font, the signer or the time-stamping authority failed or
///     returned an unusable result. The inner exception holds the underlying cause when there is one. Derives from
///     <see cref="PdfException"/>, so one handler catches every PdfKit failure. Instances are immutable once thrown and
///     are safe to share between threads.
/// </remarks>
public class PdfSigningException : PdfException
{
    /// <summary>
    ///     Initializes a new instance of the <see cref="PdfSigningException"/> class with a default message.
    /// </summary>
    /// <remarks>
    ///     Provided for the standard exception constructor pattern; the library always supplies a message.
    /// </remarks>
    public PdfSigningException()
        : base("The PDF could not be signed.")
    {
    }

    /// <summary>
    ///     Initializes a new instance of the <see cref="PdfSigningException"/> class with a message.
    /// </summary>
    /// <param name="message">A description of the failure; may be <see langword="null"/>.</param>
    public PdfSigningException(string? message)
        : base(message)
    {
    }

    /// <summary>
    ///     Initializes a new instance of the <see cref="PdfSigningException"/> class with a message and the exception
    ///     that caused it.
    /// </summary>
    /// <param name="message">A description of the failure; may be <see langword="null"/>.</param>
    /// <param name="innerException">The underlying cause; may be <see langword="null"/>.</param>
    public PdfSigningException(string? message, Exception? innerException)
        : base(message, innerException)
    {
    }

    /// <inheritdoc />
    protected override string DefaultCode => PdfErrorCodes.SigningFailed;
}
