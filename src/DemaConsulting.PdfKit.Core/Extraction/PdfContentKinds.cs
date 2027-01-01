namespace DemaConsulting.PdfKit;

/// <summary>
///     The kinds of page content that <see cref="PdfTextExtractor"/> tells apart by the marked content of each glyph:
///     the body of the page, and the kinds of artifacts (ISO 32000-2 §14.8.2.2) such as running headers, footers, and
///     watermarks.
/// </summary>
/// <remarks>
///     <para>
///         A tagging producer wraps what is not part of the document's content (page furniture) in a marked-content
///         sequence tagged <c>/Artifact</c>, whose property list says what it is with <c>/Type</c> and
///         <c>/Subtype</c>. Every letter reports its kind in <see cref="PdfLetter.ContentKind"/>, a single value of
///         this enumeration, and <see cref="PdfTextExtractionOptions.ContentKinds"/> chooses the kinds that an
///         extraction keeps. The kind is taken from the innermost <c>/Artifact</c> sequence that encloses the glyph,
///         in the page's content or in a form XObject it draws; a glyph outside every artifact sequence is
///         <see cref="Body"/>. The classification does not need a structure tree or <c>/MarkInfo</c>.
///     </para>
///     <para>
///         The kind of an artifact sequence follows its <c>/Type</c> and <c>/Subtype</c>:
///     </para>
///     <list type="table">
///         <listheader>
///             <term>Value</term>
///             <description>Content</description>
///         </listheader>
///         <item>
///             <term><see cref="Body"/></term>
///             <description>Content that is in no <c>/Artifact</c> sequence, whatever else it is tagged with.</description>
///         </item>
///         <item>
///             <term><see cref="Header"/>, <see cref="Footer"/>, <see cref="Watermark"/></term>
///             <description>
///                 <c>/Type /Pagination</c> with <c>/Subtype /Header</c>, <c>/Footer</c>, or <c>/Watermark</c>. A
///                 producer that writes only the <c>/Subtype</c> and no <c>/Type</c> is accepted too.
///             </description>
///         </item>
///         <item>
///             <term><see cref="OtherPagination"/></term>
///             <description>
///                 <c>/Type /Pagination</c> with another subtype (such as <c>/PageNum</c> or <c>/Bates</c>) or none.
///             </description>
///         </item>
///         <item>
///             <term><see cref="Layout"/></term>
///             <description><c>/Type /Layout</c>: rules, shading, and other decoration of the layout.</description>
///         </item>
///         <item>
///             <term><see cref="Background"/></term>
///             <description><c>/Type /Background</c>: the background of a page or a part of it.</description>
///         </item>
///         <item>
///             <term><see cref="OtherArtifact"/></term>
///             <description>
///                 Any other artifact: one without a type and subtype, of the type <c>/Page</c> or <c>/Inline</c>
///                 (ISO 32000-2 §14.8.2.2.2), or of an unknown type.
///             </description>
///         </item>
///     </list>
///     <para>
///         A file without any <c>/Artifact</c> sequence (an untagged file, or a tagged one that marks no artifacts)
///         has only <see cref="Body"/> letters: nothing is reported and nothing is dropped, and selecting an artifact
///         kind gives no text.
///     </para>
/// </remarks>
[Flags]
public enum PdfContentKinds
{
    /// <summary>
    ///     No kind. Not a valid value for <see cref="PdfTextExtractionOptions.ContentKinds"/>, since an extraction of
    ///     nothing is a mistake.
    /// </summary>
    None = 0,

    /// <summary>
    ///     Content that is not inside any <c>/Artifact</c> sequence: the body of the page.
    /// </summary>
    Body = 1,

    /// <summary>
    ///     A running header: an artifact of type <c>/Pagination</c> and subtype <c>/Header</c>.
    /// </summary>
    Header = 2,

    /// <summary>
    ///     A running footer: an artifact of type <c>/Pagination</c> and subtype <c>/Footer</c>.
    /// </summary>
    Footer = 4,

    /// <summary>
    ///     A watermark: an artifact of type <c>/Pagination</c> and subtype <c>/Watermark</c>.
    /// </summary>
    Watermark = 8,

    /// <summary>
    ///     Another pagination artifact: type <c>/Pagination</c> with another subtype (page numbers, Bates numbers) or
    ///     none.
    /// </summary>
    OtherPagination = 16,

    /// <summary>
    ///     A layout artifact: type <c>/Layout</c>.
    /// </summary>
    Layout = 32,

    /// <summary>
    ///     A background artifact: type <c>/Background</c>.
    /// </summary>
    Background = 64,

    /// <summary>
    ///     Any other artifact: without a type, of type <c>/Page</c> or <c>/Inline</c>, or of an unknown type.
    /// </summary>
    OtherArtifact = 128,

    /// <summary>
    ///     Every kind of artifact: <see cref="Header"/>, <see cref="Footer"/>, <see cref="Watermark"/>,
    ///     <see cref="OtherPagination"/>, <see cref="Layout"/>, <see cref="Background"/>, and
    ///     <see cref="OtherArtifact"/>.
    /// </summary>
    Artifacts = Header | Footer | Watermark | OtherPagination | Layout | Background | OtherArtifact,

    /// <summary>
    ///     Every kind: <see cref="Body"/> and <see cref="Artifacts"/>. The default of
    ///     <see cref="PdfTextExtractionOptions.ContentKinds"/>, which extracts all text of the page.
    /// </summary>
    All = Body | Artifacts,
}
