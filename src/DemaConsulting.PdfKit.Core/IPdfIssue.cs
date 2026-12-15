using DemaConsulting.PdfKit.Objects;

namespace DemaConsulting.PdfKit;

/// <summary>
///     The common shape of every diagnostic the PdfKit libraries report: a stable code, a severity, a message, and
///     the location of the problem when it has one.
/// </summary>
/// <remarks>
///     <para>
///         PdfKit reports problems as values instead of exceptions wherever it can carry on: a damaged page tree, a
///         content stream with a syntax error, a font that cannot be read, a document that does not conform to PDF/A,
///         a signature that does not verify. Each family has its own type, because each has its own detail:
///         <see cref="PdfIssue"/> (readers and extraction, also in the layout results),
///         <see cref="PdfContentIssue"/> (the content parser and interpreter, located by byte offset and operation),
///         <see cref="PdfUaIssue"/> (<see cref="PdfUaChecker"/>), <see cref="PdfAIssue"/> (<see cref="PdfAChecker"/>),
///         and <c>PdfSignatureIssue</c> in <c>DemaConsulting.PdfKit.Signing</c>. This interface is what they share, so
///         that a caller can log, count, filter, and map issues without a case for each family.
///     </para>
///     <para>
///         <b>Contract.</b> <see cref="Code"/>, <see cref="Severity"/>, and <see cref="Message"/> are never null. The
///         code is one of the constants of <see cref="PdfErrorCodes"/> and is stable across versions; the message is
///         English text for people and is not. <see cref="PageIndex"/> and <see cref="ObjectId"/> are null when the
///         family has no such location or the problem has none. Every family also has a <c>Kind</c> enumeration that
///         groups the problems coarsely and that a caller can switch on; each kind maps to exactly one code. Kinds and
///         severities are not exhaustive: later versions may add members, and a consumer must handle a value it does
///         not know.
///     </para>
///     <para>
///         Implementations are immutable and thread-safe.
///     </para>
/// </remarks>
public interface IPdfIssue
{
    /// <summary>
    ///     Gets the stable, machine-readable code that says why the issue was recorded, one of the constants of
    ///     <see cref="PdfErrorCodes"/>; never null or empty.
    /// </summary>
    string Code { get; }

    /// <summary>
    ///     Gets how much the issue matters.
    /// </summary>
    PdfIssueSeverity Severity { get; }

    /// <summary>
    ///     Gets a description in English, for diagnostics; never null. Do not parse it: use <see cref="Code"/>.
    /// </summary>
    string Message { get; }

    /// <summary>
    ///     Gets the zero-based index of the page the issue belongs to, or null when it belongs to the document, to no
    ///     particular page, or to a family that has no page location.
    /// </summary>
    int? PageIndex { get; }

    /// <summary>
    ///     Gets the indirect object the issue is about, or null when it is about no particular object or the family has
    ///     no object location.
    /// </summary>
    PdfObjectId? ObjectId { get; }
}
