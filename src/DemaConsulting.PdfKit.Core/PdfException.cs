namespace DemaConsulting.PdfKit;

/// <summary>
///     The base class of every exception that PdfKit throws for a problem with a PDF file or its use.
/// </summary>
/// <remarks>
///     Consumers can catch this one type to handle every PDF-specific failure (malformed input, a wrong
///     password, or an unsupported feature) while letting programming errors such as
///     <see cref="ArgumentNullException"/> propagate. The derived types let callers react to a specific
///     failure, for example by prompting for a password on <see cref="PdfPasswordException"/>. The
///     <see cref="Code"/> says why, in a form that programs can match (see <see cref="PdfErrorCodes"/>).
///     Instances are immutable once thrown and are safe to share between threads.
/// </remarks>
public class PdfException : Exception
{
    /// <summary>
    ///     The code set when the exception was created, or null for the default of the type.
    /// </summary>
    private string? _code;

    /// <summary>
    ///     Gets the stable, machine-readable code that says why the exception was thrown, one of the constants of
    ///     <see cref="PdfErrorCodes"/> (for example <see cref="PdfErrorCodes.EncryptionPasswordRequired"/>).
    /// </summary>
    /// <remarks>
    ///     The code of an exception the library throws is more specific than its type where the library knows the
    ///     reason; otherwise it is the default of the type (<see cref="PdfErrorCodes.FormatMalformed"/> for a
    ///     <see cref="PdfFormatException"/>). It is never null or empty. Unlike <see cref="Exception.Message"/>, it is
    ///     stable across versions.
    /// </remarks>
    public string Code
    {
        get => _code ?? DefaultCode;
        init
        {
            ArgumentException.ThrowIfNullOrEmpty(value);
            _code = value;
        }
    }

    /// <summary>
    ///     Gets the code of an exception of this type that has no more specific one.
    /// </summary>
    /// <remarks>
    ///     Derived types override it with the general code of their failure.
    /// </remarks>
    protected virtual string DefaultCode => PdfErrorCodes.PdfFailure;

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
