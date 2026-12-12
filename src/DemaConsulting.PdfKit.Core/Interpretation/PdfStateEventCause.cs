namespace DemaConsulting.PdfKit;

/// <summary>
///     What caused a graphics state save or restore reported in a <see cref="PdfStateEvent"/>.
/// </summary>
/// <remarks>
///     The values are explicit and stable; new causes may be added in later versions, so a device should not assume
///     the list is complete.
/// </remarks>
public enum PdfStateEventCause
{
    /// <summary>
    ///     The operator <c>q</c> (a save) or <c>Q</c> (a restore) of the content.
    /// </summary>
    Operator = 0,

    /// <summary>
    ///     The end of a content stream (the page, a form XObject, or a Type 3 glyph procedure) that saved states it did
    ///     not restore: the interpreter restores each one, reported as a restore before the content run ends.
    /// </summary>
    FrameEnd = 1,
}
