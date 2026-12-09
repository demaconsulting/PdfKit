namespace DemaConsulting.PdfKit;

/// <summary>
///     The kinds of defect found in content-stream data while it is parsed or interpreted.
/// </summary>
/// <remarks>
///     Content streams in real files are often damaged or written by careless producers, and mainstream readers show
///     them as well as they can instead of refusing the page. PdfKit does the same: a defect is recorded as a
///     <see cref="PdfContentIssue"/> of one of these kinds and reading continues, so callers can audit what was
///     skipped. The first six kinds are reported by <see cref="PdfContentParser"/>; the others describe defects that
///     only show when the operations are executed (operand types, nesting, resources, and limits) and are reported by
///     content interpretation.
/// </remarks>
public enum PdfContentIssueKind
{
    /// <summary>
    ///     Bytes that do not form a valid token or operand: a stray <c>)</c> or <c>&gt;</c>, a character that is not
    ///     a hexadecimal digit inside <c>&lt;…&gt;</c>, an unterminated string, array, or dictionary, or an inline
    ///     image without <c>ID</c>.
    /// </summary>
    SyntaxError,

    /// <summary>
    ///     A token that is valid on its own but out of place: a stray <c>]</c> or <c>&gt;&gt;</c>, or an inline image
    ///     parameter key that is not a name.
    /// </summary>
    UnexpectedToken,

    /// <summary>
    ///     Operands that no operator follows (at the end of the content, or before <c>BI</c>); they are dropped.
    /// </summary>
    OperandsWithoutOperator,

    /// <summary>
    ///     More operands before one operator than the parser keeps (4,096); the oldest are dropped.
    /// </summary>
    TooManyOperands,

    /// <summary>
    ///     An operator longer than 64 bytes, which is binary garbage rather than an operator; it is skipped with its
    ///     operands.
    /// </summary>
    OperatorTooLong,

    /// <summary>
    ///     An inline image whose data has no recognizable end (<c>EI</c>); the rest of the content is its data.
    /// </summary>
    InlineImageEndNotFound,

    /// <summary>
    ///     An operator that is not defined by ISO 32000-2 (outside a <c>BX</c>/<c>EX</c> compatibility section).
    /// </summary>
    UnknownOperator,

    /// <summary>
    ///     Operands that do not match the operator's signature in number or type.
    /// </summary>
    OperandMismatch,

    /// <summary>
    ///     An operator used where it is not allowed, for example a text-showing operator outside <c>BT</c> and
    ///     <c>ET</c>.
    /// </summary>
    OperatorOutOfContext,

    /// <summary>
    ///     A <c>Q</c> without a matching <c>q</c>.
    /// </summary>
    UnbalancedRestore,

    /// <summary>
    ///     Graphics states saved, or marked-content sequences nested, deeper than the interpretation limit.
    /// </summary>
    StateDepthExceeded,

    /// <summary>
    ///     A marked-content end without a beginning, or a beginning that is never ended.
    /// </summary>
    UnbalancedMarkedContent,

    /// <summary>
    ///     A named resource (font, XObject, graphics state, color space, pattern, shading, or property list) that the
    ///     resources do not define.
    /// </summary>
    MissingResource,

    /// <summary>
    ///     A font that cannot be decoded, or parts of it that are unusable.
    /// </summary>
    FontError,

    /// <summary>
    ///     A form XObject or Type 3 glyph that draws itself, directly or indirectly.
    /// </summary>
    RecursiveForm,

    /// <summary>
    ///     Form XObjects or Type 3 glyphs nested deeper than the interpretation limit.
    /// </summary>
    RecursionDepthExceeded,

    /// <summary>
    ///     More operations executed, or more glyphs shown, images or shadings painted, or path segments reported, in
    ///     one run than the interpretation limits allow; the run stops. The message names the limit reached.
    /// </summary>
    OperationLimitReached,

    /// <summary>
    ///     A content stream (the page content, a form XObject, or a Type 3 glyph procedure) that cannot be loaded or
    ///     decoded; its content is skipped.
    /// </summary>
    UnreadableContent,

    /// <summary>
    ///     More issues found in one run than the interpretation limit allows; this issue is reported once and later
    ///     issues are not, but the run continues.
    /// </summary>
    IssueLimitReached,
}
