namespace DemaConsulting.PdfKit;

/// <summary>
///     The exception thrown when a PDF is well formed but uses a feature that PdfKit does not support.
/// </summary>
/// <remarks>
///     Examples are a security handler other than the Standard handler, or a stream filter that PdfKit
///     cannot decode. A distinct type lets an application tell "this file is broken" apart from "this file
///     needs a capability PdfKit lacks", for example to fall back to another tool. Instances are immutable
///     once thrown and are safe to share between threads.
/// </remarks>
public class PdfUnsupportedFeatureException : PdfException
{
    /// <summary>
    ///     Initializes a new instance of the <see cref="PdfUnsupportedFeatureException"/> class with a default
    ///     message.
    /// </summary>
    /// <remarks>
    ///     Provided for the standard exception constructor pattern; PdfKit itself always supplies a message.
    /// </remarks>
    public PdfUnsupportedFeatureException()
        : base("The PDF uses a feature that is not supported.")
    {
    }

    /// <summary>
    ///     Initializes a new instance of the <see cref="PdfUnsupportedFeatureException"/> class with a message.
    /// </summary>
    /// <param name="message">A description of the unsupported feature; may be <see langword="null"/>.</param>
    public PdfUnsupportedFeatureException(string? message)
        : base(message)
    {
    }

    /// <summary>
    ///     Initializes a new instance of the <see cref="PdfUnsupportedFeatureException"/> class with a message
    ///     and the exception that caused it.
    /// </summary>
    /// <param name="message">A description of the unsupported feature; may be <see langword="null"/>.</param>
    /// <param name="innerException">The underlying cause; may be <see langword="null"/>.</param>
    public PdfUnsupportedFeatureException(string? message, Exception? innerException)
        : base(message, innerException)
    {
    }
}
