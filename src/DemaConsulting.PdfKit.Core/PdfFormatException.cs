namespace DemaConsulting.PdfKit;

/// <summary>
///     The exception thrown when PDF input is malformed in a way that PdfKit cannot recover from.
/// </summary>
/// <remarks>
///     PdfKit tolerates many common defects (wrong offsets, wrong stream lengths, missing end-of-data
///     markers). This exception reports the defects that remain: for example a structure that cannot be
///     parsed, a reference cycle, or nesting deeper than the documented limits. When the failure can be
///     tied to a position in the file, <see cref="Offset"/> gives the byte offset so the problem can be
///     located with a hex viewer. Instances are immutable once thrown and are safe to share between threads.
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
    ///     Gets the zero-based byte offset of the defect in the PDF data, or <see langword="null"/> when the
    ///     defect is not tied to a single position.
    /// </summary>
    public long? Offset { get; }
}
