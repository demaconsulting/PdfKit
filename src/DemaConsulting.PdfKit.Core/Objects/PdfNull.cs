namespace DemaConsulting.PdfKit.Objects;

/// <summary>
///     The PDF <c>null</c> object.
/// </summary>
/// <remarks>
///     ISO 32000-2 §7.3.9 makes every <c>null</c> equal, so a single shared <see cref="Instance"/> exists.
///     PdfKit also returns it for a reference to a missing or free object (§7.3.10), which lets callers
///     treat "absent" and "null" alike. The instance is immutable and thread-safe.
/// </remarks>
public sealed class PdfNull : PdfObject
{
    /// <summary>
    ///     Initializes a new instance of the <see cref="PdfNull"/> class.
    /// </summary>
    /// <remarks>
    ///     Private so that <see cref="Instance"/> is the only instance.
    /// </remarks>
    private PdfNull()
    {
    }

    /// <summary>
    ///     Gets the single shared <c>null</c> object.
    /// </summary>
    public static PdfNull Instance { get; } = new();

    /// <summary>
    ///     Returns the PDF keyword <c>null</c>.
    /// </summary>
    /// <returns>The text <c>null</c>.</returns>
    public override string ToString() => "null";
}
