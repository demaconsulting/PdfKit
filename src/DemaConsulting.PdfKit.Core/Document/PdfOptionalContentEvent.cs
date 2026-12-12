namespace DemaConsulting.PdfKit;

/// <summary>
///     The event an optional content evaluation is made for: what the consumer is doing with the document. It selects
///     the automatic state entries (<c>/AS</c>) of a configuration that apply (ISO 32000-2 §8.11.4.4).
/// </summary>
public enum PdfOptionalContentEvent
{
    /// <summary>
    ///     The document is viewed (shown or extracted for reading); the default.
    /// </summary>
    View = 0,

    /// <summary>
    ///     The document is printed.
    /// </summary>
    Print = 1,

    /// <summary>
    ///     The document is exported to another format.
    /// </summary>
    Export = 2,
}
