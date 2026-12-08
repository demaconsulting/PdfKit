namespace DemaConsulting.PdfKit;

/// <summary>
///     The base class of every exception that PdfKit throws for a problem with a PDF file or its use.
/// </summary>
/// <remarks>
///     Consumers can catch this one type to handle every PDF-specific failure (malformed input, a wrong
///     password, or an unsupported feature) while letting programming errors such as
///     <see cref="ArgumentNullException"/> propagate. The derived types let callers react to a specific
///     failure, for example by prompting for a password on <see cref="PdfPasswordException"/>.
///     Instances are immutable once thrown and are safe to share between threads.
/// </remarks>
public class PdfException : Exception
{
    /// <summary>
    ///     Initializes a new instance of the <see cref="PdfException"/> class with a default message.
    /// </summary>
    /// <remarks>
    ///     Provided for the standard exception constructor pattern; PdfKit itself always supplies a message.
    /// </remarks>
    public PdfException()
        : base("A PDF processing error occurred.")
    {
    }

    /// <summary>
    ///     Initializes a new instance of the <see cref="PdfException"/> class with a message.
    /// </summary>
    /// <param name="message">A description of the failure; may be <see langword="null"/>.</param>
    public PdfException(string? message)
        : base(message)
    {
    }

    /// <summary>
    ///     Initializes a new instance of the <see cref="PdfException"/> class with a message and the
    ///     exception that caused it.
    /// </summary>
    /// <param name="message">A description of the failure; may be <see langword="null"/>.</param>
    /// <param name="innerException">The underlying cause; may be <see langword="null"/>.</param>
    public PdfException(string? message, Exception? innerException)
        : base(message, innerException)
    {
    }
}
