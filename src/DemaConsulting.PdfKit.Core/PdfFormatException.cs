using System.Runtime.CompilerServices;

namespace DemaConsulting.PdfKit;

/// <summary>
///     The exception thrown when PDF input is malformed in a way that PdfKit cannot recover from.
/// </summary>
/// <remarks>
///     PdfKit tolerates many common defects (wrong offsets, wrong stream lengths, missing end-of-data
///     markers). This exception reports the defects that remain: for example a structure that cannot be
///     parsed, a reference cycle, or nesting deeper than the documented limits. When the failure can be
///     tied to a position in the file, <see cref="Offset"/> gives the byte offset so the problem can be
///     located with a hex viewer. The exception also reports malformed JPEG or PNG data passed to
///     <see cref="PdfImage"/>; its <see cref="Offset"/> is then the position in that image data. Instances
///     are immutable once thrown and are safe to share between threads.
/// </remarks>
public class PdfFormatException : PdfException
{
    /// <summary>
    ///     Initializes a new instance of the <see cref="PdfFormatException"/> class with a default message
    ///     and no offset.
    /// </summary>
    /// <remarks>
    ///     Provided for the standard exception constructor pattern; PdfKit itself always supplies a message.
    /// </remarks>
    public PdfFormatException()
        : base("The PDF data is malformed.")
    {
    }

    /// <summary>
    ///     Initializes a new instance of the <see cref="PdfFormatException"/> class with a message and no
    ///     offset.
    /// </summary>
    /// <param name="message">A description of the defect; may be <see langword="null"/>.</param>
    public PdfFormatException(string? message)
        : base(message)
    {
    }

    /// <summary>
    ///     Initializes a new instance of the <see cref="PdfFormatException"/> class with a message, no
    ///     offset, and the exception that caused it.
    /// </summary>
    /// <param name="message">A description of the defect; may be <see langword="null"/>.</param>
    /// <param name="innerException">The underlying cause; may be <see langword="null"/>.</param>
    public PdfFormatException(string? message, Exception? innerException)
        : base(message, innerException)
    {
    }

    /// <summary>
    ///     Initializes a new instance of the <see cref="PdfFormatException"/> class with a message and the
    ///     byte offset of the defect.
    /// </summary>
    /// <param name="message">A description of the defect; may be <see langword="null"/>.</param>
    /// <param name="offset">The zero-based byte offset of the defect in the PDF data; must not be negative.</param>
    /// <exception cref="ArgumentOutOfRangeException">Thrown when <paramref name="offset"/> is negative.</exception>
    public PdfFormatException(string? message, long offset)
        : base(message)
    {
        // Reject a negative offset because it cannot identify a position in the file
        ArgumentOutOfRangeException.ThrowIfNegative(offset);
        Offset = offset;
    }

    /// <summary>
    ///     Initializes a new instance of the <see cref="PdfFormatException"/> class with a message, the byte
    ///     offset of the defect, and the exception that caused it.
    /// </summary>
    /// <param name="message">A description of the defect; may be <see langword="null"/>.</param>
    /// <param name="offset">The zero-based byte offset of the defect in the PDF data; must not be negative.</param>
    /// <param name="innerException">The underlying cause; may be <see langword="null"/>.</param>
    /// <exception cref="ArgumentOutOfRangeException">Thrown when <paramref name="offset"/> is negative.</exception>
    public PdfFormatException(string? message, long offset, Exception? innerException)
        : base(message, innerException)
    {
        // Reject a negative offset because it cannot identify a position in the file
        ArgumentOutOfRangeException.ThrowIfNegative(offset);
        Offset = offset;
    }

    /// <summary>
    ///     Gets the zero-based byte offset of the defect in the PDF data (or, for malformed image data, in the image
    ///     data), or <see langword="null"/> when the defect is not tied to a single position.
    /// </summary>
    public long? Offset { get; }

    /// <summary>
    ///     Gets a value indicating whether the exception reports a refusal rather than damage in the file.
    /// </summary>
    /// <remarks>
    ///     A refusal depends on how the input was reached, not only on its bytes: an object needed while it is
    ///     itself being loaded, loads nested beyond the library's limit, or too little stack space left on the
    ///     calling thread. The same input may read when it is reached another way, so the library never
    ///     remembers a failure caused by a refusal as a permanent property of an object.
    /// </remarks>
    internal bool IsRefusal { get; private init; }

    /// <inheritdoc />
    protected override string DefaultCode => PdfErrorCodes.FormatMalformed;

    /// <summary>
    ///     Creates an exception that reports a refusal (see <see cref="IsRefusal"/>).
    /// </summary>
    /// <param name="message">A description of the refusal.</param>
    /// <returns>A new exception with <see cref="IsRefusal"/> set, the code <see cref="PdfErrorCodes.LimitNestingDepth"/>, and no offset.</returns>
    internal static PdfFormatException Refusal(string message) => new(message) { IsRefusal = true, Code = PdfErrorCodes.LimitNestingDepth };

    /// <summary>
    ///     Refuses to go deeper into nested input when the calling thread is running out of stack space.
    /// </summary>
    /// <remarks>
    ///     Every recursive walk of the library (nested objects, nested loads, the page tree, and decryption of
    ///     nested containers) calls this at each level in addition to its own fixed depth limit. The fixed limits
    ///     keep the work bounded; this check makes stack exhaustion, which terminates the process and cannot be
    ///     caught in .NET, impossible on any thread whatever its stack size, because the runtime reports the stack
    ///     as insufficient while a safe margin for the exception dispatch is still left.
    /// </remarks>
    /// <exception cref="PdfFormatException">
    ///     Thrown, as a refusal, when the remaining stack space is below the runtime's safe minimum.
    /// </exception>
    internal static void EnsureSufficientStack()
    {
        if (!RuntimeHelpers.TryEnsureSufficientExecutionStack())
        {
            throw Refusal("The input is nested too deeply for the stack space left on the calling thread.");
        }
    }
}
