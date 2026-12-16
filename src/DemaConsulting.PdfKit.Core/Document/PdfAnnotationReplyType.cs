namespace DemaConsulting.PdfKit;

/// <summary>
///     The relationship of a markup annotation to the annotation it refers to with <c>/IRT</c>
///     (<see cref="PdfAnnotation.ReplyType"/>, ISO 32000-2 §12.5.6.2).
/// </summary>
public enum PdfAnnotationReplyType
{
    /// <summary>
    ///     The annotation is a reply to the other one (<c>/RT /R</c>, also the meaning when the entry is absent).
    /// </summary>
    Reply = 0,

    /// <summary>
    ///     The annotation is grouped with the other one (<c>/RT /Group</c>): a viewer treats the two as one, so that they
    ///     are moved, deleted, and shown together.
    /// </summary>
    Group = 1,
}
