namespace DemaConsulting.PdfKit;

/// <summary>
///     The stable, machine-readable codes that identify why a PdfKit exception was thrown or an issue was recorded.
/// </summary>
/// <remarks>
///     <para>
///         Messages are English text for people and may change in any release; a code is for programs. Every
///         <see cref="PdfException"/> has a <see cref="PdfException.Code"/>, and every <see cref="PdfContentIssue"/> and
///         <see cref="PdfExtractionIssue"/> has a <c>Code</c>, always one of the constants of this class. The enumeration
///         kinds of the issues (<see cref="PdfContentIssueKind"/>, <see cref="PdfExtractionIssueKind"/>) stay as they are;
///         the code adds the finer reason.
///     </para>
///     <para>
///         <b>Stability.</b> A code is a lowercase, dot-separated token: a family (<c>encryption</c>, <c>font</c>,
///         <c>format</c>, <c>limit</c>, …) and a reason in kebab case (<c>encryption.password-required</c>). The text of
///         a constant is never changed or reused for another meaning. New codes are added in later versions, and a
///         throw site or issue that is described by a coarse code today (such as <see cref="FormatMalformed"/>) may be
///         described by a finer one later, so match a code you know exactly, and fall back to its family (the text
///         before the first dot) or to the exception type or issue kind for codes you do not know.
///     </para>
///     <para>
///         The constants are <see langword="const"/> strings, so they can be used in <see langword="switch"/> statements
///         and attributes.
///     </para>
/// </remarks>
public static class PdfErrorCodes
{
    /// <summary>
    ///     A PDF failure that no more specific code describes (the default of a <see cref="PdfException"/> that is not
    ///     one of its derived types).
    /// </summary>
    public const string PdfFailure = "pdf.failure";
    /// <summary>
    ///     The file is malformed in a way no more specific code describes (the default of
    ///     <see cref="PdfFormatException"/>).
    /// </summary>
    public const string FormatMalformed = "format.malformed";

    /// <summary>
    ///     A token or object of the file cannot be parsed: bad syntax in the lexer or the object parser.
    /// </summary>
    public const string FormatSyntax = "format.syntax";

    /// <summary>
    ///     The cross-reference table or stream, the trailer, or the file structure that leads to them is invalid and
    ///     could not be repaired.
    /// </summary>
    public const string FormatXrefInvalid = "format.xref-invalid";

    /// <summary>
    ///     An object stream is malformed.
    /// </summary>
    public const string FormatObjectStreamInvalid = "format.object-stream-invalid";

    /// <summary>
    ///     The data of a stream is malformed for its filter (a bad ASCII85, hexadecimal, Flate, LZW, or predictor
    ///     encoding), or the stream dictionary is unusable.
    /// </summary>
    public const string FormatStreamInvalid = "format.stream-invalid";

    /// <summary>
    ///     JPEG or PNG image data is malformed.
    /// </summary>
    public const string FormatImageInvalid = "format.image-invalid";

    /// <summary>
    ///     The page tree is malformed in a way that stops the operation.
    /// </summary>
    public const string FormatPageTreeInvalid = "format.page-tree-invalid";

    /// <summary>
    ///     The trailers of a repaired file disagree on <c>/Encrypt</c> (a document issue).
    /// </summary>
    public const string FormatConflictingTrailers = "format.conflicting-trailers";

    /// <summary>
    ///     An object that a repaired file defines more than once, whose later definition replaces the earlier one (a
    ///     document issue).
    /// </summary>
    public const string FormatReplacedObject = "format.replaced-object";

    /// <summary>
    ///     A limit on size or count was exceeded (the decoded size of a stream, the number of operations, glyphs,
    ///     images, shadings, or path segments, the length of a value, …). For an issue, the
    ///     <c>LimitName</c> and <c>LimitValue</c> members name the limit.
    /// </summary>
    public const string LimitExceeded = "limit.exceeded";

    /// <summary>
    ///     Nested structures or content are deeper than the limit or than the stack allows (nested objects, saved
    ///     graphics states, marked content, forms, or Type 3 glyphs).
    /// </summary>
    public const string LimitNestingDepth = "limit.nesting-depth";

    /// <summary>
    ///     More issues were found than the limit on issues allows; later issues are not reported.
    /// </summary>
    public const string LimitIssues = "limit.issues-exceeded";

    /// <summary>
    ///     The document is encrypted and no password was supplied (the default of
    ///     <see cref="PdfPasswordException"/>).
    /// </summary>
    public const string EncryptionPasswordRequired = "encryption.password-required";

    /// <summary>
    ///     The supplied password is neither the owner nor the user password of the document.
    /// </summary>
    public const string EncryptionPasswordIncorrect = "encryption.password-incorrect";

    /// <summary>
    ///     The encryption dictionary or the encrypted data is malformed.
    /// </summary>
    public const string EncryptionInvalid = "encryption.invalid";

    /// <summary>
    ///     The document uses a security handler other than the Standard handler (for example a public-key handler).
    /// </summary>
    public const string EncryptionUnsupportedHandler = "encryption.unsupported-handler";

    /// <summary>
    ///     The Standard security handler is used with an algorithm version (<c>/V</c>) and revision (<c>/R</c>) that
    ///     PdfKit does not support.
    /// </summary>
    public const string EncryptionUnsupportedVersion = "encryption.unsupported-version";

    /// <summary>
    ///     A crypt filter uses an encryption method that PdfKit does not support with the document's version.
    /// </summary>
    public const string EncryptionUnsupportedMethod = "encryption.unsupported-method";

    /// <summary>
    ///     Saving, updating, or signing an encrypted document is not supported, because writing encryption is not.
    /// </summary>
    public const string EncryptionUnsupportedWrite = "encryption.unsupported-write";

    /// <summary>
    ///     The file uses a feature that PdfKit does not support and no more specific code describes (the default of
    ///     <see cref="PdfUnsupportedFeatureException"/>).
    /// </summary>
    public const string FeatureUnsupported = "feature.unsupported";

    /// <summary>
    ///     A stream filter that PdfKit does not decode or encode (an image codec such as JBIG2, or an unknown filter).
    /// </summary>
    public const string FilterUnsupported = "filter.unsupported";

    /// <summary>
    ///     An image variant that PdfKit cannot embed without decoding its pixels no more specific code describes, or a
    ///     coding process it does not support (for example an unknown critical chunk of a PNG, or a JPEG that is not
    ///     baseline or progressive).
    /// </summary>
    public const string ImageUnsupported = "image.unsupported";

    /// <summary>
    ///     A PNG with an alpha channel (color type 4, gray with alpha, or 6, RGB with alpha), which
    ///     <see cref="PdfImage.FromPng(ReadOnlySpan{byte})"/> cannot embed; decode it and use
    ///     <see cref="PdfImage.FromPixels(ReadOnlySpan{byte}, int, int, PdfPixelFormat)"/>, which supports alpha. Thrown
    ///     with <see cref="PdfUnsupportedFeatureException"/>.
    /// </summary>
    public const string ImagePngAlpha = "image.png-alpha";

    /// <summary>
    ///     An Adam7-interlaced PNG, which <see cref="PdfImage.FromPng(ReadOnlySpan{byte})"/> cannot embed; decode it
    ///     and use <see cref="PdfImage.FromPixels(ReadOnlySpan{byte}, int, int, PdfPixelFormat)"/>. Thrown with
    ///     <see cref="PdfUnsupportedFeatureException"/>.
    /// </summary>
    public const string ImagePngInterlaced = "image.png-interlaced";

    /// <summary>
    ///     A palette PNG whose <c>tRNS</c> chunk cannot become one color key mask of palette indices: an entry with
    ///     partial transparency (alpha 1 to 254), or fully transparent entries that are not one consecutive range of
    ///     indices. Decode the image and use
    ///     <see cref="PdfImage.FromPixels(ReadOnlySpan{byte}, int, int, PdfPixelFormat, ReadOnlySpan{byte})"/> with
    ///     an alpha buffer. Thrown with <see cref="PdfUnsupportedFeatureException"/>.
    /// </summary>
    public const string ImagePngPaletteTransparency = "image.png-palette-transparency";

    /// <summary>
    ///     A font format or font outline type that PdfKit does not support (web fonts, CFF2, bitmap-only fonts).
    /// </summary>
    public const string FontUnsupported = "font.unsupported";

    /// <summary>
    ///     A page tree edit that PdfKit cannot make because of how the tree is written.
    /// </summary>
    public const string PageTreeUnsupported = "page-tree.unsupported";

    /// <summary>
    ///     A font program (TrueType, OpenType, CFF, or Type 1), an AFM file, or an encoding is malformed or unusable.
    /// </summary>
    public const string FontProgramInvalid = "font.program-invalid";

    /// <summary>
    ///     A font of the content cannot be used or has parts that are unusable (a content issue; the font's
    ///     <see cref="PdfDocumentFont.Warnings"/> list the defects).
    /// </summary>
    public const string FontInvalid = "font.invalid";

    /// <summary>
    ///     A defect of a font reported by text extraction (one of <see cref="PdfDocumentFont.Warnings"/>).
    /// </summary>
    public const string FontDefect = "font.defect";

    /// <summary>
    ///     The font's license (<c>OS/2.fsType</c>) does not permit embedding it (the default of
    ///     <see cref="PdfFontLicenseException"/>).
    /// </summary>
    public const string FontLicenseRestricted = "font.license-restricted";

    /// <summary>
    ///     The font's license permits only bitmap embedding, and PdfKit embeds outlines.
    /// </summary>
    public const string FontLicenseBitmapOnly = "font.license-bitmap-only";

    /// <summary>
    ///     A signature or document timestamp could not be created (the default of the signing library's
    ///     <c>PdfSigningException</c>).
    /// </summary>
    public const string SigningFailed = "signing.failed";

    /// <summary>
    ///     A named resource (font, XObject, graphics state, color space, pattern, shading, or property list) is not
    ///     defined by the resources. For a content issue, <see cref="PdfContentIssue.ResourceCategory"/> and
    ///     <see cref="PdfContentIssue.ResourceName"/> name it.
    /// </summary>
    public const string ResourceMissing = "resource.missing";

    /// <summary>
    ///     A named resource is defined but has the wrong type or content for its use (an XObject that is not a stream,
    ///     a property list that is not a dictionary).
    /// </summary>
    public const string ResourceInvalid = "resource.invalid";

    /// <summary>
    ///     A named resource is defined but cannot be read (a damaged object).
    /// </summary>
    public const string ResourceUnreadable = "resource.unreadable";

    /// <summary>
    ///     Bytes of the content stream that do not form a valid token or operand.
    /// </summary>
    public const string ContentSyntaxError = "content.syntax-error";

    /// <summary>
    ///     A token of the content stream that is valid but out of place.
    /// </summary>
    public const string ContentUnexpectedToken = "content.unexpected-token";

    /// <summary>
    ///     Operands that no operator follows.
    /// </summary>
    public const string ContentOperandsWithoutOperator = "content.operands-without-operator";

    /// <summary>
    ///     More operands before one operator than the parser keeps.
    /// </summary>
    public const string ContentTooManyOperands = "content.too-many-operands";

    /// <summary>
    ///     An operator longer than the parser allows.
    /// </summary>
    public const string ContentOperatorTooLong = "content.operator-too-long";

    /// <summary>
    ///     An inline image whose data has no recognizable end.
    /// </summary>
    public const string ContentInlineImageEndNotFound = "content.inline-image-end-not-found";

    /// <summary>
    ///     An operator that ISO 32000-2 does not define.
    /// </summary>
    public const string ContentUnknownOperator = "content.unknown-operator";

    /// <summary>
    ///     Operands that do not match the operator's signature in number, type, or range.
    /// </summary>
    public const string ContentOperandMismatch = "content.operand-mismatch";

    /// <summary>
    ///     An operator used where it is not allowed (text showing outside a text object, <c>ET</c> without <c>BT</c>).
    /// </summary>
    public const string ContentOperatorOutOfContext = "content.operator-out-of-context";

    /// <summary>
    ///     <c>sc</c> or <c>SC</c> used with a Separation, DeviceN, ICC-based, or Pattern color space, for which
    ///     ISO 32000-2 defines only <c>scn</c> and <c>SCN</c>; the operands are used anyway (informational).
    /// </summary>
    public const string ContentColorOperatorSpace = "content.color-operator-space";

    /// <summary>
    ///     A path segment operator without a current point; a subpath begins at its end point.
    /// </summary>
    public const string ContentNoCurrentPoint = "content.no-current-point";

    /// <summary>
    ///     A <c>Q</c> without a matching <c>q</c>.
    /// </summary>
    public const string ContentUnbalancedRestore = "content.unbalanced-restore";

    /// <summary>
    ///     A marked-content end without a beginning, or a beginning that is never ended.
    /// </summary>
    public const string ContentUnbalancedMarkedContent = "content.unbalanced-marked-content";

    /// <summary>
    ///     A form XObject or Type 3 glyph that draws itself.
    /// </summary>
    public const string ContentRecursiveForm = "content.recursive-form";

    /// <summary>
    ///     A content stream that cannot be loaded or decoded; it is skipped.
    /// </summary>
    public const string ContentUnreadable = "content.unreadable";

    /// <summary>
    ///     Text is shown before a font is selected; the fallback font is used.
    /// </summary>
    public const string TextNoFont = "text.no-font";

    /// <summary>
    ///     Glyphs without Unicode text (an extraction issue).
    /// </summary>
    public const string TextUnmappedGlyphs = "text.unmapped-glyphs";

    /// <summary>
    ///     Text found hidden on a page (an extraction issue).
    /// </summary>
    public const string TextHidden = "text.hidden";

    /// <summary>
    ///     Glyphs whose Unicode text is a private use character (an extraction issue).
    /// </summary>
    public const string TextPrivateUse = "text.private-use";

    /// <summary>
    ///     A problem that no other code describes (the code of <see cref="PdfExtractionIssueKind.Other"/> and of kinds
    ///     added after this version that a consumer does not know).
    /// </summary>
    public const string IssueOther = "issue.other";

    /// <summary>
    ///     An entry of a page's <c>/Contents</c> that is not a readable stream (a document issue).
    /// </summary>
    public const string PageInvalidContents = "page.invalid-contents";

    /// <summary>
    ///     The pages of a document cannot be accessed as they should be (a document issue).
    /// </summary>
    public const string PageAccessFailure = "page.access-failure";

    /// <summary>
    ///     A page tree node that the walk reached a second time (a document issue).
    /// </summary>
    public const string PageTreeCycle = "page-tree.cycle";

    /// <summary>
    ///     Page tree kids that are skipped because they are not readable dictionaries (a document issue).
    /// </summary>
    public const string PageTreeSkippedNode = "page-tree.skipped-node";

    /// <summary>
    ///     A defect of the document's logical structure tree (an extraction issue).
    /// </summary>
    public const string StructureDefect = "structure.defect";

    /// <summary>
    ///     A defect of the document's optional content (an extraction issue).
    /// </summary>
    public const string OptionalContentDefect = "optional-content.defect";

    /// <summary>
    ///     A defect of the document's interactive form (an extraction issue).
    /// </summary>
    public const string FormDefect = "form.defect";

    /// <summary>
    ///     A summary or defect of annotation appearance text extraction (an extraction issue).
    /// </summary>
    public const string AnnotationAppearance = "annotation.appearance";

    /// <summary>
    ///     A defect of the document's embedded files (an extraction issue).
    /// </summary>
    public const string EmbeddedFileDefect = "embedded-file.defect";

    /// <summary>
    ///     A defect of document-level metadata (an extraction issue).
    /// </summary>
    public const string MetadataDefect = "metadata.defect";

    /// <summary>
    ///     A defect of an image's description (an extraction issue).
    /// </summary>
    public const string ImageDefect = "image.defect";
}
