namespace DemaConsulting.PdfKit;

/// <summary>
///     The kinds of problem that extraction reports in a <see cref="PdfIssue"/>.
/// </summary>
/// <remarks>
///     <para>
///         <b>This enumeration is not exhaustive.</b> Later versions add members (for example for hidden text,
///         optional content, form fields, or embedded files), so consumers must handle a value they do not know, for
///         instance with a <see langword="default"/> branch that treats it as <see cref="Other"/>. The numeric values
///         are explicit and are never renumbered or reused.
///     </para>
///     <para>
///         The kinds group the finer <see cref="PdfContentIssueKind"/> values and the defects of the structure tree
///         by what a consumer does about them: which part of the content is affected and whether information was
///         lost. The original kind is not lost: <see cref="PdfIssue.Context"/> carries it under the key
///         <c>source</c> for issues derived from a content issue or a structure defect, and
///         <see cref="PdfIssue.Code"/> is the finer, stable identifier. Each kind has one general code (see
///         <see cref="PdfErrorCodes"/>); an issue may carry a finer one. The kinds from
///         <see cref="PageTreeCycle"/> on are document-level: <see cref="PdfDocument.Issues"/> reports them (and
///         <see cref="PdfPage.ReadContentStreams"/> reports a page's <see cref="InvalidPageContents"/>).
///     </para>
/// </remarks>
public enum PdfIssueKind
{
    /// <summary>
    ///     A problem that no other kind describes.
    /// </summary>
    Other = 0,

    /// <summary>
    ///     A lexical defect of content-stream data that the parser recovered from (stray delimiters, unterminated
    ///     strings, operands without an operator, over-long operators, inline images without an end).
    /// </summary>
    ContentSyntax = 1,

    /// <summary>
    ///     A defect found while executing operations: an unknown operator, operands that do not fit the operator, an
    ///     operator out of context, an unbalanced <c>Q</c> or marked-content end, or state nested too deep. The
    ///     operation is skipped or tolerated.
    /// </summary>
    ContentOperation = 2,

    /// <summary>
    ///     A named resource (font, XObject, graphics state, and so on) that the resources do not define or that cannot
    ///     be read.
    /// </summary>
    MissingResource = 3,

    /// <summary>
    ///     A defect of a font (one of <see cref="PdfDocumentFont.Issues"/>): the text or the widths of the glyphs it
    ///     shows may be wrong. One issue is reported per warning, once per font and page. The font inventory
    ///     (<see cref="PdfFontInventory.Issues"/>) reports this kind too, for a resource entry that is not a font
    ///     dictionary, an unknown subtype, or a font descriptor that cannot be read.
    /// </summary>
    FontDefect = 4,

    /// <summary>
    ///     A stream whose data could not be read: a page, form XObject, or glyph-procedure content stream that cannot
    ///     be decoded (its content is lost), or a font stream refused because the font byte limit was spent.
    /// </summary>
    UnreadableStream = 5,

    /// <summary>
    ///     A form XObject or Type 3 glyph that draws itself, or forms nested deeper than the limit; the recursive
    ///     content is skipped.
    /// </summary>
    RecursiveContent = 6,

    /// <summary>
    ///     A limit cut work short, so the result is incomplete or approximate.
    ///     <see cref="PdfIssue.LimitName"/> names the limit and <see cref="PdfIssue.LimitValue"/>
    ///     gives its configured value. Whenever <see cref="PdfPageText.IsTruncated"/> is set, at least one issue of
    ///     this kind explains it.
    /// </summary>
    LimitReached = 7,

    /// <summary>
    ///     The budget of issues was spent (<see cref="PdfTextExtractionOptions.MaxIssues"/> or the interpreter's issue
    ///     limit): later issues are dropped, but the extraction continues. This does not mean the text is incomplete.
    /// </summary>
    IssueLimitReached = 8,

    /// <summary>
    ///     Glyphs without Unicode text (see <see cref="PdfLetter.HasUnicode"/>). One issue is reported per affected
    ///     font, with the number of its glyphs in <see cref="PdfIssue.Count"/>.
    /// </summary>
    UnmappedGlyphs = 9,

    /// <summary>
    ///     A defect of the document's logical structure tree that is not a limit.
    /// </summary>
    StructureDefect = 10,

    /// <summary>
    ///     A page tree node that the walk reached a second time: a cycle, or a node listed under more than one parent
    ///     (or twice under one). The repeated node is skipped, so no page appears twice. Reported in
    ///     <see cref="PdfDocument.Issues"/>.
    /// </summary>
    PageTreeCycle = 11,

    /// <summary>
    ///     Page tree kids that are skipped: entries that are not dictionaries (including references to missing
    ///     objects) or that cannot be loaded. One issue is reported per parent node, with the number of kids it
    ///     skipped in <see cref="PdfIssue.Count"/>. Reported in <see cref="PdfDocument.Issues"/>.
    /// </summary>
    SkippedPageTreeNode = 12,

    /// <summary>
    ///     An entry of a page's <c>/Contents</c> that is not a readable stream: a reference to a missing object, a
    ///     value of another type, or an object that cannot be loaded. The entry is skipped and the rest of the content
    ///     is used. Reported by <see cref="PdfDocument.ValidatePages"/> and
    ///     <see cref="PdfPage.ReadContentStreams"/>.
    /// </summary>
    InvalidPageContents = 13,

    /// <summary>
    ///     An object that a damaged file defines more than once, which was found while repairing the file: the later
    ///     definition replaces the earlier one. <see cref="PdfIssue.ObjectId"/> names the object and the
    ///     context keys <c>earlierOffset</c> and <c>laterOffset</c> give the offsets of the definitions. Reported in
    ///     <see cref="PdfDocument.Issues"/>; an issue with <see cref="PdfIssue.Count"/> summarizes the
    ///     replacements beyond the number that is recorded individually.
    /// </summary>
    ReplacedObject = 14,

    /// <summary>
    ///     The pages of a document cannot be accessed as they should be: the catalog has no page tree, or the tree or a
    ///     node of it cannot be loaded. Whatever pages could be read are still returned. Reported in
    ///     <see cref="PdfDocument.Issues"/>.
    /// </summary>
    PageAccessFailure = 15,

    /// <summary>
    ///     Text found hidden on a page: glyphs that a reader does not see (invisible render mode, zero opacity or size,
    ///     clipped away, outside the crop box, or in optional content that is off). One issue is reported per page
    ///     when <see cref="PdfTextExtractionOptions.HiddenText"/> is not <see cref="PdfHiddenTextHandling.Include"/>
    ///     and the page has hidden glyphs; <see cref="PdfIssue.Count"/> is their number and
    ///     <see cref="PdfIssue.Context"/> has the count of each reason.
    /// </summary>
    HiddenText = 16,

    /// <summary>
    ///     A defect of the document's optional content (layers): an <c>/OCProperties</c> entry that cannot be read, a
    ///     group that is missing or listed twice, a visibility expression that is malformed or too deep, or a limit
    ///     that cut the reading short. Evaluation treats the damaged part as visible. Reported in
    ///     <see cref="PdfOptionalContent.Issues"/>.
    /// </summary>
    OptionalContent = 17,

    /// <summary>
    ///     A defect of the document's interactive form (AcroForm): a field or kid entry that cannot be read, a field
    ///     listed twice (a cycle or a shared kid), or a value that cannot be decoded. The damaged part is skipped. A
    ///     limit that cut the reading short (nesting depth, number of fields, widgets, options, or value length) is
    ///     reported as <see cref="LimitReached"/> instead. Reported in <see cref="PdfForm.Issues"/>.
    /// </summary>
    FormDefect = 18,

    /// <summary>
    ///     A summary or defect of annotation appearance text extraction
    ///     (<see cref="PdfTextExtractionOptions.AnnotationAppearances"/>): annotations that were skipped (hidden by their
    ///     flags or by optional content, or without a usable appearance), or an appearance that cannot be read. One
    ///     summary of severity information is reported per page with <see cref="PdfIssue.Count"/> the number
    ///     of annotations skipped and <see cref="PdfIssue.Context"/> the number for each reason; a defect of
    ///     one appearance is a warning that names the annotation in its context. A limit that cut the pass short is
    ///     reported as <see cref="LimitReached"/> instead. Reported in <see cref="PdfPageText.Issues"/>.
    /// </summary>
    AnnotationAppearance = 19,

    /// <summary>
    ///     A defect of the document's embedded files: a file specification that has no embedded file stream (an
    ///     external or broken one), an entry that cannot be read, a date or text that cannot be decoded, a name that
    ///     occurs twice in the name tree, or a damaged portfolio schema. The damaged part is skipped or read as absent.
    ///     A limit that cut the reading short (entries, files, annotation scan, associated files, or schema fields) is
    ///     reported as <see cref="LimitReached"/> instead. Reported in <see cref="PdfEmbeddedFiles.Issues"/>.
    /// </summary>
    EmbeddedFileDefect = 20,

    /// <summary>
    ///     A defect of document-level metadata that is not an embedded file: a page label range, an outline item or
    ///     link, the document language, or an XMP packet that cannot be read. The damaged part is skipped or read as absent. A limit that
    ///     cut the reading short is reported as <see cref="LimitReached"/> instead.
    /// </summary>
    MetadataDefect = 21,

    /// <summary>
    ///     A defect of an image's description (for example an unusable <c>/Decode</c> array or color space entry) that
    ///     does not stop the image from being listed. The damaged part is read as absent.
    /// </summary>
    ImageDefect = 22,

    /// <summary>
    ///     The trailers of a damaged file disagree on <c>/Encrypt</c>: some name an encryption dictionary and the
    ///     trailer that decides (the newest one naming the document's root) does not, or the reverse, so a
    ///     cross-reference table that was read but is wrong would have decrypted plain data. The document is read
    ///     with the decision of the repair scan. <see cref="PdfIssue.Context"/> has the key
    ///     <c>encrypt</c> with the value <c>applied</c> or <c>ignored</c> for the trailer that decided. Reported in
    ///     <see cref="PdfDocument.Issues"/>.
    /// </summary>
    ConflictingTrailers = 23,

    /// <summary>
    ///     Glyphs whose Unicode text is a private use character (see <see cref="PdfLetter.IsPrivateUse"/>): the text has
    ///     no standard meaning, so a reader without the font cannot tell what it stands for. One issue of severity
    ///     information is reported per affected font, with the number of its glyphs in
    ///     <see cref="PdfIssue.Count"/>; the total is <see cref="PdfTextStatistics.PrivateUseCount"/>. Glyphs whose
    ///     text an applied replacement text supplies are not counted.
    /// </summary>
    PrivateUseCharacters = 24,

    /// <summary>
    ///     A defect of the annotations of a page as a list: the page's <c>/Annots</c> entry is not an array or cannot be
    ///     loaded, or an entry of it is not an annotation dictionary or cannot be loaded. The damaged part is skipped.
    ///     <see cref="PdfIssue.PageIndex"/> names the page, <see cref="PdfIssue.ObjectId"/> the entry when it is an
    ///     indirect object, and <see cref="PdfIssue.Context"/> has the key <c>annotationIndex</c> (the position of the
    ///     entry in the array) for an issue about one entry, and the key <c>annotationSubtype</c> (the entry's
    ///     <c>/Subtype</c> name without the slash) when the entry is a dictionary that has one, so that a caller can
    ///     tell, for example, a skipped comment from a skipped link. Reported by <see cref="PdfPage.ReadAnnotations"/>. A defect
    ///     of one annotation's appearance is an <see cref="AnnotationAppearance"/> issue instead.
    /// </summary>
    AnnotationDefect = 25,

    /// <summary>
    ///     No page could be recovered from a document that is not empty on purpose: the page tree declared pages (a
    ///     <c>/Count</c> above zero) or listed kids, or the page access failed (the catalog or the <c>/Pages</c> root
    ///     cannot be read, or the walk failed before it found a page, which is also reported as
    ///     <see cref="PageAccessFailure"/>). The document has lost every page it had, which is different from a document
    ///     that has none (a readable empty tree has neither a count nor kids). Severity is
    ///     <see cref="PdfIssueSeverity.Error"/>, and the issue is recorded even when the issue limit of the page tree
    ///     was reached.
    ///     <see cref="PdfIssue.Count"/> is the declared count (null when <c>/Count</c> is absent, invalid, or
    ///     unreadable, as it is when the root cannot be read), and
    ///     <see cref="PdfIssue.Context"/> has the keys <c>declaredCount</c> (a number, or <c>absent</c>) and
    ///     <c>kidCount</c> (the number of kid entries the walk found). The kids that were skipped are reported as
    ///     <see cref="SkippedPageTreeNode"/> issues alongside. Reported in <see cref="PdfDocument.Issues"/>;
    ///     <see cref="PdfDocument.DeclaredPageCount"/> has the declared count.
    /// </summary>
    PagesNotRecoverable = 26,

    /// <summary>
    ///     A defect found while reading the JavaScript inventory of a document (<see cref="PdfJavaScriptInventory.Issues"/>):
    ///     an action entry that is not a dictionary, a <c>/Next</c> chain that returns to an action it already visited,
    ///     a script action without source, or a <c>/JS</c> stream that cannot be decoded. The damaged part is skipped;
    ///     an action that is JavaScript is still listed. The kind is a warning.
    /// </summary>
    JavaScriptDefect = 27,

    /// <summary>
    ///     The structure of the file was tolerated while it was opened, so that the document could be read although the
    ///     file is not well formed. The finer <see cref="PdfIssue.Code"/> says what was tolerated:
    ///     <see cref="PdfErrorCodes.FormatHeaderMissing"/> (no <c>%PDF-</c> header; the version is assumed to be 1.4),
    ///     <see cref="PdfErrorCodes.FormatHeaderVersionInvalid"/> (the header has no valid <c>major.minor</c> version; the
    ///     version is assumed to be 1.4), <see cref="PdfErrorCodes.FormatGenerationClamped"/> (an object's generation
    ///     number is out of range and is read as 0), and <see cref="PdfErrorCodes.FormatRootFallback"/> (the trailer's
    ///     <c>/Root</c> is not a catalog with a page tree, so another catalog, or the top of a page tree, is used). The issue is a warning; the document is
    ///     readable, but what it shows is what the repair chose, not necessarily what its producer wrote.
    ///     <see cref="PdfIssue.Context"/> names what was found and what was used. Reported in
    ///     <see cref="PdfDocument.Issues"/>.
    /// </summary>
    FileStructureRepaired = 28,

    /// <summary>
    ///     The <c>/Encrypt</c> entry of the trailer names an encryption dictionary that cannot be read (it is not a
    ///     dictionary, an object it needs is damaged, or a required entry is missing), so the document opened without
    ///     decryption. The strings and streams of such a document cannot be trusted: the strings are returned as
    ///     stored, which may be ciphertext, and a stream is not decrypted, so reading a stream that needs it fails and
    ///     is reported where the stream is read; the structure that is stored unencrypted (the page tree, the page
    ///     sizes) stays readable. <see cref="PdfDocument.IsEncrypted"/> is <see langword="true"/>,
    ///     <see cref="PdfDocument.Encryption"/> is <see langword="null"/>, and the document cannot be saved. The issue is an
    ///     <see cref="PdfIssueSeverity.Error"/>; <see cref="PdfIssue.Context"/> has the key <c>reason</c> with the
    ///     reason the dictionary could not be read. A document that names an encryption PdfKit does not support, or
    ///     whose password is wrong, still fails to open with an exception; this kind is only for a dictionary that
    ///     cannot be read. Reported in <see cref="PdfDocument.Issues"/>.
    /// </summary>
    EncryptionUnreadable = 29,
}
