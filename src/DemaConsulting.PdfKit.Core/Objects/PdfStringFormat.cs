namespace DemaConsulting.PdfKit.Objects;

/// <summary>
///     The syntax in which a PDF string was, or should be, written.
/// </summary>
/// <remarks>
///     ISO 32000-2 §7.3.4 allows a string to be written either as a literal in parentheses or as
///     hexadecimal digits in angle brackets; both denote the same bytes. Recording the form lets a writer
///     reproduce the original syntax.
/// </remarks>
public enum PdfStringFormat
{
    /// <summary>A literal string, written as <c>(text)</c>.</summary>
    Literal,

    /// <summary>A hexadecimal string, written as <c>&lt;48656C6C6F&gt;</c>.</summary>
    Hexadecimal,
}
