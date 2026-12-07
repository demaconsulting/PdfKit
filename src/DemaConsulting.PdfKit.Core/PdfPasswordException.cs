namespace DemaConsulting.PdfKit;

/// <summary>
///     The exception thrown when an encrypted PDF cannot be opened because the supplied password is wrong or
///     a required password is missing.
/// </summary>
/// <remarks>
///     A distinct type lets an application prompt the user for a password and retry, which it cannot do for
///     a malformed file. The message never contains the password that was tried. Instances are immutable
///     once thrown and are safe to share between threads.
/// </remarks>
public class PdfPasswordException : PdfException
{
    /// <summary>
    ///     Initializes a new instance of the <see cref="PdfPasswordException"/> class with a default message.
    /// </summary>
    /// <remarks>
    ///     Provided for the standard exception constructor pattern; PdfKit itself always supplies a message.
    /// </remarks>
    public PdfPasswordException()
        : base("The password is incorrect or missing.")
    {
    }

    /// <summary>
    ///     Initializes a new instance of the <see cref="PdfPasswordException"/> class with a message.
    /// </summary>
    /// <param name="message">A description of the failure; may be <see langword="null"/>.</param>
    public PdfPasswordException(string? message)
        : base(message)
    {
    }

    /// <summary>
    ///     Initializes a new instance of the <see cref="PdfPasswordException"/> class with a message and the
    ///     exception that caused it.
    /// </summary>
    /// <param name="message">A description of the failure; may be <see langword="null"/>.</param>
    /// <param name="innerException">The underlying cause; may be <see langword="null"/>.</param>
    public PdfPasswordException(string? message, Exception? innerException)
        : base(message, innerException)
    {
    }
}
