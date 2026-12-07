namespace DemaConsulting.PdfKit.Objects;

/// <summary>
///     The root of the PDF object model: every value that can appear in a PDF file derives from this class.
/// </summary>
/// <remarks>
///     <para>
///         The model follows the eight basic object types of ISO 32000-2 §7.3 (null, boolean, number, string,
///         name, array, dictionary, and stream) plus indirect references. Numbers are split into
///         <see cref="PdfInteger"/> and <see cref="PdfReal"/> because PDF distinguishes them and a later
///         writer must reproduce them faithfully.
///     </para>
///     <para>
///         The hierarchy is closed: the constructor is <c>private protected</c>, so only PdfKit can add
///         object types. Consumers can therefore switch over the concrete types exhaustively with pattern
///         matching. Scalar objects are immutable; <see cref="PdfArray"/> and <see cref="PdfDictionary"/> are
///         mutable and not synchronized, so instances must not be modified concurrently.
///     </para>
/// </remarks>
public abstract class PdfObject
{
    /// <summary>
    ///     Initializes a new instance of the <see cref="PdfObject"/> class.
    /// </summary>
    /// <remarks>
    ///     <c>private protected</c> keeps the hierarchy closed to types declared in this assembly.
    /// </remarks>
    private protected PdfObject()
    {
    }
}
