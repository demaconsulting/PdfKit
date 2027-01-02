namespace DemaConsulting.PdfKit;

/// <summary>
///     The stable, machine-readable codes that identify why a PdfKit exception was thrown or an issue was recorded.
/// </summary>
/// <remarks>
///     <para>
///         Messages are English text for people and may change in any release; a code is for programs. Every
///         <see cref="PdfException"/> has a <see cref="PdfException.Code"/>, and every <see cref="IPdfIssue"/> (<see cref="PdfContentIssue"/>, <see cref="PdfIssue"/>,
///         <see cref="PdfUaIssue"/>, <see cref="PdfAIssue"/>, and the signature issue) has a <c>Code</c>, always one of
///         the constants of this class. The enumeration
///         kinds of the issues (<see cref="PdfContentIssueKind"/>, <see cref="PdfIssueKind"/>) stay as they are;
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
///     <para>
///         <b>Choosing a behavior.</b> The family of a code says what kind of problem it is, which is what a consumer (a
///         renderer, an extractor, a converter) acts on. A bad file and a spent budget are different things: do not report
///         a budget as damage.
///     </para>
///     <list type="table">
///         <listheader>
///             <term>Code family (carried by)</term>
///             <description>What it means, and what to do</description>
///         </listheader>
///         <item>
///             <term><c>encryption.password-required</c>, <c>encryption.password-incorrect</c> (<see cref="PdfPasswordException"/>)</term>
///             <description>
///                 The file is valid but locked. Ask for a password and open it again; the file is not damaged.
///             </description>
///         </item>
///         <item>
///             <term><c>format.*</c>, <c>encryption.unreadable</c>, <c>page-tree.cycle</c>, <c>page-tree.skipped-node</c>, <c>page.*</c>, <c>pages.none-recoverable</c> (<see cref="PdfFormatException"/>, or an issue)</term>
///             <description>
///                 The input is malformed. As an exception, the operation cannot go on (an unreadable file, or none of
///                 its pages recoverable): report the file as damaged. As an issue, the reader repaired or skipped the
///                 defect and carried on: use the result and keep the issue for the user.
///             </description>
///         </item>
///         <item>
///             <term><c>feature.unsupported</c>, <c>filter.unsupported</c>, <c>page-tree.unsupported</c>, <c>encryption.unsupported-*</c>, <c>font.unsupported</c>, <c>image.*-unsupported</c> (<see cref="PdfUnsupportedFeatureException"/>, or an issue)</term>
///             <description>
///                 The input is valid but uses something PdfKit does not handle. Degrade that one feature (a
///                 placeholder, a substitute font, a skipped image) and say that it is unsupported, not damaged.
///             </description>
///         </item>
///         <item>
///             <term><c>content.*</c>, <c>resource.*</c>, <c>text.*</c>, <c>structure.*</c>, <c>font.defect</c>, <c>annotation.*</c>, <c>form.defect</c>, <c>embedded-file.defect</c>, <c>javascript.defect</c>, <c>metadata.defect</c>, <c>optional-content.defect</c> (issues)</term>
///             <description>
///                 A defect in content that is otherwise readable, tolerated by the reader. Keep going; log or count it.
///             </description>
///         </item>
///         <item>
///             <term><c>limit.*</c> (issues, and <see cref="PdfFormatException"/> for a document limit)</term>
///             <description>
///                 A budget was spent (see <see cref="LimitExceeded"/>): the input may be perfectly good. The result is
///                 partial: show what was produced and mark it incomplete, and name the budget from the issue's
///                 <c>LimitName</c> and <c>LimitValue</c>. Raise the matching limit (<see cref="PdfInterpreterOptions"/>,
///                 <see cref="PdfInterpreterBudget"/>, <see cref="PdfOpenOptions"/>) only for a document you trust.
///                 <see cref="LimitIssues"/> says that later issues were not recorded.
///             </description>
///         </item>
///         <item>
///             <term><c>export.*</c> (the <c>reason</c> of <see cref="PdfPageImage.TryExportFile(out PdfExportedImage?, out string?, CancellationToken)">PdfPageImage.TryExportFile</see>)</term>
///             <description>
///                 Not a failure: the image cannot be written as a file without decoding its pixels. Fall back to a
///                 decoder of your own, given the image's encoded data and parameters.
///             </description>
///         </item>
///         <item>
///             <term><c>pdfa.*</c>, <c>pdfua.*</c>, <c>signature.*</c> (checker and verifier issues), <c>signing.failed</c> and <c>signing.timestamp-failed</c> (exceptions)</term>
///             <description>
///                 Findings about conformance or signatures are never thrown: report them to the user. A signing attempt
///                 that cannot complete throws <c>PdfSigningException</c> with <c>signing.failed</c>, or its subtype
///                 <c>PdfTimestampException</c> with <c>signing.timestamp-failed</c> when the time-stamping authority
///                 failed (Signing package).
///             </description>
///         </item>
///     </list>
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
    ///     The row size a predictor parameter (<c>/Colors</c>, <c>/BitsPerComponent</c>, <c>/Columns</c>) implies is
    ///     beyond what can be decoded. It is a malformed parameter of one stream and no work was spent, so it is not a
    ///     <c>limit.*</c> code: an image with this code can be skipped.
    /// </summary>
    public const string FormatPredictorRowSize = "format.predictor-row-size";

    /// <summary>
    ///     JPEG, JPEG 2000, PNG, or TIFF image data is malformed.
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
    ///     The structure of the file was tolerated while it was opened (the general code of
    ///     <see cref="PdfIssueKind.FileStructureRepaired"/>; a document issue). The finer codes
    ///     <see cref="FormatHeaderMissing"/>, <see cref="FormatHeaderVersionInvalid"/>,
    ///     <see cref="FormatGenerationClamped"/>, and <see cref="FormatRootFallback"/> say what was tolerated.
    /// </summary>
    public const string FormatStructureRepaired = "format.structure-repaired";

    /// <summary>
    ///     The file has no <c>%PDF-</c> header in its first 1024 bytes, and was opened because its objects lead to a
    ///     catalog or a page tree; the version is assumed to be 1.4 (a document issue).
    /// </summary>
    public const string FormatHeaderMissing = "format.header-missing";

    /// <summary>
    ///     The <c>%PDF-</c> header has no valid <c>major.minor</c> version (for example <c>%PDF-1.</c>); the version is
    ///     assumed to be 1.4 (a document issue).
    /// </summary>
    public const string FormatHeaderVersionInvalid = "format.header-version-invalid";

    /// <summary>
    ///     An object's generation number in its header is out of range (above 65535, or too large for a number) and the
    ///     object is read as generation 0, so that references to it find it (a document issue).
    /// </summary>
    public const string FormatGenerationClamped = "format.generation-clamped";

    /// <summary>
    ///     The trailer's <c>/Root</c> is not a catalog with a page tree, so a catalog that has one (or, failing that, the
    ///     top of a page tree) is used instead; the context key <c>fallback</c> says which (a document issue).
    /// </summary>
    public const string FormatRootFallback = "format.root-fallback";

    /// <summary>
    ///     A budget was spent: a limit on a count or a size of work (the number of operations, glyphs, images,
    ///     shadings, or path segments, the parsed values of a document or of a run, the font data of a run, …) was
    ///     reached, and what exceeded it was cut or refused. For an issue, the <c>LimitName</c> and <c>LimitValue</c>
    ///     members name the limit. A decoded-size overflow has its own code, <see cref="LimitDecodedSize"/>.
    /// </summary>
    /// <remarks>
    ///     <b>Rule: every <c>limit.*</c> code means that a budget was exhausted.</b> A bound on the shape of one
    ///     input that is unreasonable on its face and costs nothing to refuse (a predictor row size, the number of
    ///     filters of a stream, the entries a cross-reference section declares) is a malformed input and has a
    ///     <c>format.*</c> code, such as <see cref="FormatPredictorRowSize"/>, so that a caller can skip a damaged
    ///     object without treating it as a render-wide resource failure.
    /// </remarks>
    public const string LimitExceeded = "limit.exceeded";

    /// <summary>
    ///     The decoded size of a stream (or of the data a decoding budget allows) was exceeded: a filter produced more
    ///     bytes than the limit, the decoded content of a page was too large, or the decoding budget of a run or a
    ///     document was spent. An exception and an issue carry the same code; the issue also has
    ///     <c>LimitName</c> <c>MaxContentBytes</c> (and the <c>ResourceCategory</c> of the stream, where there is
    ///     one). It is a budget, so the <c>limit.*</c> rule of <see cref="LimitExceeded"/> applies.
    /// </summary>
    public const string LimitDecodedSize = "limit.decoded-size";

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
    ///     The trailer's <c>/Encrypt</c> entry names an encryption dictionary that cannot be read, so the document was
    ///     opened without decryption: its strings may still be encrypted and its streams cannot be decrypted (the
    ///     general code of <see cref="PdfIssueKind.EncryptionUnreadable"/>; a document issue). A stream that is read
    ///     in such a document fails with a <see cref="PdfFormatException"/> that carries the same code.
    /// </summary>
    public const string EncryptionUnreadable = "encryption.unreadable";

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
    ///     Updating or signing an encrypted document incrementally is not supported, because an update appends to the
    ///     original file and would have to encrypt its new objects; a full save of an encrypted document that asks for
    ///     neither a decrypted copy (<see cref="PdfSaveOptions.RemoveEncryption"/>) nor new protection
    ///     (<see cref="PdfSaveOptions.Encryption"/>) is refused with it too, so that protection is never removed by
    ///     accident.
    /// </summary>
    public const string EncryptionUnsupportedWrite = "encryption.unsupported-write";

    /// <summary>
    ///     A save asked for encryption (<see cref="PdfSaveOptions.Encryption"/>) of a document that is written for
    ///     PDF/A, which forbids encryption.
    /// </summary>
    public const string EncryptionPdfAForbidden = "encryption.pdfa-forbidden";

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
    ///     A TIFF that <see cref="PdfImage.FromTiff(ReadOnlySpan{byte})"/> cannot embed without pixel processing: a
    ///     compression other than CCITT Group 3 or Group 4, several pages, BigTIFF, a pixel layout other than one
    ///     bilevel sample, a fill order other than 1, the uncompressed mode, or several strips that cannot be joined
    ///     unchanged. Decode the image and use
    ///     <see cref="PdfImage.FromPixels(ReadOnlySpan{byte}, int, int, PdfPixelFormat)"/>. Thrown with
    ///     <see cref="PdfUnsupportedFeatureException"/>.
    /// </summary>
    public const string ImageTiffUnsupported = "image.tiff-unsupported";

    /// <summary>
    ///     A JPEG 2000 image that <see cref="PdfImage.FromJpeg2000(ReadOnlySpan{byte})"/> cannot describe: a channel
    ///     layout that is not gray, RGB, or CMYK with at most one alpha channel, or a raw codestream whose component
    ///     count says nothing about its color (only 1, 3, or 4 components are accepted). Thrown with
    ///     <see cref="PdfUnsupportedFeatureException"/>.
    /// </summary>
    public const string ImageJpeg2000Unsupported = "image.jpeg2000-unsupported";

    /// <summary>
    ///     The image is stored as a stencil mask (<c>/ImageMask true</c>), which no image file represents; the reason
    ///     <see cref="PdfPageImage.TryExportFile(out PdfExportedImage?, out string?, CancellationToken)">PdfPageImage.TryExportFile</see> gives.
    /// </summary>
    public const string ExportImageMask = "export.image-mask";

    /// <summary>
    ///     The image has a soft mask (<c>/SMask</c>, or <c>/SMaskInData</c> on an image that is not JPEG 2000), which
    ///     the file would lose; the reason <see cref="PdfPageImage.TryExportFile(out PdfExportedImage?, out string?, CancellationToken)">PdfPageImage.TryExportFile</see>
    ///     gives.
    /// </summary>
    public const string ExportSoftMask = "export.soft-mask";

    /// <summary>
    ///     The image has an explicit mask stream, a color key mask the file format cannot express (a range of more than
    ///     one value for a gray or RGB image), or a color key mask on a lossy or CCITT image; the reason
    ///     <see cref="PdfPageImage.TryExportFile(out PdfExportedImage?, out string?, CancellationToken)">PdfPageImage.TryExportFile</see> gives.
    /// </summary>
    public const string ExportMask = "export.mask";

    /// <summary>
    ///     The image has a <c>/Decode</c> array other than the default (and other than the inversion of an Adobe CMYK
    ///     JPEG, or of a CCITT image), which the file would not carry; the reason
    ///     <see cref="PdfPageImage.TryExportFile(out PdfExportedImage?, out string?, CancellationToken)">PdfPageImage.TryExportFile</see> gives.
    /// </summary>
    public const string ExportDecodeArray = "export.decode-array";

    /// <summary>
    ///     The color space has no equivalent in the file format of the stream (for example CMYK, Lab, Separation,
    ///     DeviceN, or CalRGB for PNG, or an ICC profile that does not match the component count); the reason
    ///     <see cref="PdfPageImage.TryExportFile(out PdfExportedImage?, out string?, CancellationToken)">PdfPageImage.TryExportFile</see> gives.
    /// </summary>
    public const string ExportUnsupportedColorSpace = "export.unsupported-color-space";

    /// <summary>
    ///     The bit depth is absent or not one the file format can hold for the color space; the reason
    ///     <see cref="PdfPageImage.TryExportFile(out PdfExportedImage?, out string?, CancellationToken)">PdfPageImage.TryExportFile</see> gives.
    /// </summary>
    public const string ExportUnsupportedBitDepth = "export.unsupported-bit-depth";

    /// <summary>
    ///     The filter chain is not the image filter alone, preceded only by ASCII filters; the reason
    ///     <see cref="PdfPageImage.TryExportFile(out PdfExportedImage?, out string?, CancellationToken)">PdfPageImage.TryExportFile</see> gives.
    /// </summary>
    public const string ExportFilterChain = "export.filter-chain";

    /// <summary>
    ///     The image data needs decoding to become a file: unfiltered data, Flate without a PNG predictor, LZW, run
    ///     length, or JBIG2; the reason <see cref="PdfPageImage.TryExportFile(out PdfExportedImage?, out string?, CancellationToken)">PdfPageImage.TryExportFile</see>
    ///     gives, so the caller can fall back to an imaging library.
    /// </summary>
    public const string ExportNeedsDecode = "export.needs-decode";

    /// <summary>
    ///     The decode parameters do not match the image dictionary (<c>/Colors</c>, <c>/BitsPerComponent</c>, or
    ///     <c>/Columns</c> of a predictor, <c>/Columns</c> or <c>/Rows</c> of a CCITT image, or a JPEG color transform
    ///     that differs from what the JPEG data implies); the reason
    ///     <see cref="PdfPageImage.TryExportFile(out PdfExportedImage?, out string?, CancellationToken)">PdfPageImage.TryExportFile</see> gives.
    /// </summary>
    public const string ExportParameterMismatch = "export.parameter-mismatch";

    /// <summary>
    ///     The number of rows of a CCITT image is not known (neither <c>/Rows</c> nor <c>/Height</c>); the reason
    ///     <see cref="PdfPageImage.TryExportFile(out PdfExportedImage?, out string?, CancellationToken)">PdfPageImage.TryExportFile</see> gives.
    /// </summary>
    public const string ExportUnknownSize = "export.unknown-size";

    /// <summary>
    ///     The CCITT data cannot be described by a TIFF file: Group 4 with byte-aligned rows, or Group 3 without
    ///     end-of-line codes; the reason <see cref="PdfPageImage.TryExportFile(out PdfExportedImage?, out string?, CancellationToken)">PdfPageImage.TryExportFile</see>
    ///     gives.
    /// </summary>
    public const string ExportUnsupportedCcitt = "export.unsupported-ccitt";

    /// <summary>
    ///     The stream, its parameters, or a profile it needs is malformed or does not start like the file format it
    ///     claims (not a JPEG, JPEG 2000, or zlib stream); the reason
    ///     <see cref="PdfPageImage.TryExportFile(out PdfExportedImage?, out string?, CancellationToken)">PdfPageImage.TryExportFile</see> gives.
    /// </summary>
    public const string ExportInvalidData = "export.invalid-data";

    /// <summary>
    ///     The compressed data of a Flate image with a PNG predictor is damaged: the zlib stream is truncated, invalid,
    ///     or fails its Adler-32 checksum, has bytes after its end, or a row starts with a filter-type byte above 4; the
    ///     reason <see cref="PdfPageImage.TryExportFile(out PdfExportedImage?, out string?, CancellationToken)">PdfPageImage.TryExportFile</see> gives, so that the
    ///     caller can fall back to a decoder.
    /// </summary>
    public const string ExportCorruptData = "export.corrupt-data";

    /// <summary>
    ///     The compressed data of a Flate image with a PNG predictor is an intact zlib stream that inflates to a
    ///     different number of bytes than the rows of the image need (<c>Height × (1 + ceil(Width × Colors ×
    ///     BitsPerComponent / 8))</c>); the reason
    ///     <see cref="PdfPageImage.TryExportFile(out PdfExportedImage?, out string?, CancellationToken)">PdfPageImage.TryExportFile</see> gives.
    /// </summary>
    public const string ExportLengthMismatch = "export.length-mismatch";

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
    ///     <see cref="PdfDocumentFont.Issues"/> list the defects).
    /// </summary>
    public const string FontInvalid = "font.invalid";

    /// <summary>
    ///     A defect of a font reported by text extraction (one of <see cref="PdfDocumentFont.Issues"/>).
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
    ///     A time-stamping authority, or the client that reaches it, failed while a signature timestamp or document
    ///     timestamp was being requested (the default of the signing library's <c>PdfTimestampException</c>).
    /// </summary>
    public const string SigningTimestampFailed = "signing.timestamp-failed";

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
    ///     A problem that no other code describes (the code of <see cref="PdfIssueKind.Other"/> and of kinds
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
    ///     No page could be recovered from a document that is not empty on purpose: the page tree declared or listed
    ///     pages, or the page access failed (a document issue of severity <see cref="PdfIssueSeverity.Error"/>, recorded
    ///     next to <see cref="PageAccessFailure"/> when that is the cause; see <see cref="PdfIssueKind.PagesNotRecoverable"/>).
    /// </summary>
    public const string PagesNoneRecoverable = "pages.none-recoverable";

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
    ///     A defect found while reading the JavaScript inventory of a document: an action that is not a dictionary, a
    ///     <c>/Next</c> chain that returns to an action it already visited, or a script whose source cannot be read (an
    ///     inventory issue, <see cref="PdfIssueKind.JavaScriptDefect"/>).
    /// </summary>
    public const string JavaScriptDefect = "javascript.defect";

    /// <summary>
    ///     A defect of document-level metadata (an extraction issue).
    /// </summary>
    public const string MetadataDefect = "metadata.defect";

    /// <summary>
    ///     A defect of an image's description (an extraction issue).
    /// </summary>
    public const string ImageDefect = "image.defect";

    /// <summary>
    ///     A defect of the annotations of a page as a list: a damaged <c>/Annots</c> array or an entry that is not an
    ///     annotation (an annotation issue, <see cref="PdfIssueKind.AnnotationDefect"/>).
    /// </summary>
    public const string AnnotationDefect = "annotation.defect";

    /// <summary>
    ///     A predefined CMap that a font names (such as a CJK CMap) is not available because no provider has it, for
    ///     example because the CJK package is not referenced; the font's codes are read as two bytes and are not
    ///     mapped to CIDs (a font issue, <see cref="PdfIssueKind.FontDefect"/>).
    /// </summary>
    public const string FontCMapUnavailable = "font.cmap-unavailable";

    /// <summary>
    ///     An element of the structure tree lists one of its own ancestors as a kid; the kid is skipped (a structure
    ///     issue).
    /// </summary>
    public const string StructureCyclicElement = "structure.cyclic-element";

    /// <summary>
    ///     An element of the structure tree is a kid of more than one parent; only its first occurrence is read (a
    ///     structure issue).
    /// </summary>
    public const string StructureSharedElement = "structure.shared-element";

    /// <summary>
    ///     A kid in the structure tree is neither an element, a marked-content identifier, a marked-content reference,
    ///     nor an object reference (a structure issue).
    /// </summary>
    public const string StructureInvalidKid = "structure.invalid-kid";

    /// <summary>
    ///     An element of the structure tree has no valid structure type and is read as <c>NonStruct</c> (a structure
    ///     issue).
    /// </summary>
    public const string StructureMissingType = "structure.missing-type";

    /// <summary>
    ///     The role map of a structure type forms a cycle or a chain too long to follow (a structure issue).
    /// </summary>
    public const string StructureRoleMapCycle = "structure.role-map-cycle";

    /// <summary>
    ///     A <c>/Pg</c> entry of the structure tree is not a page of the document, or a content reference has no page
    ///     (a structure issue).
    /// </summary>
    public const string StructureMissingPage = "structure.missing-page";

    /// <summary>
    ///     An attribute object or a standard attribute value of the structure tree is malformed (a structure issue).
    /// </summary>
    public const string StructureInvalidAttribute = "structure.invalid-attribute";

    /// <summary>
    ///     An object of the structure tree cannot be loaded and is treated as absent (a structure issue).
    /// </summary>
    public const string StructureUnresolvedObject = "structure.unresolved-object";

    /// <summary>
    ///     The document has no structure tree or is not marked as tagged (a PDF/UA issue).
    /// </summary>
    public const string UaNotTagged = "pdfua.not-tagged";

    /// <summary>
    ///     Text or images of a page are neither tagged nor marked as artifacts (a PDF/UA issue).
    /// </summary>
    public const string UaUntaggedContent = "pdfua.untagged-content";

    /// <summary>
    ///     A figure or formula element has no alternate description (a PDF/UA issue).
    /// </summary>
    public const string UaMissingAlternateDescription = "pdfua.missing-alternate-description";

    /// <summary>
    ///     The catalog has no <c>/Lang</c> entry (a PDF/UA issue).
    /// </summary>
    public const string UaMissingLanguage = "pdfua.missing-language";

    /// <summary>
    ///     The document has no title (a PDF/UA issue).
    /// </summary>
    public const string UaMissingTitle = "pdfua.missing-title";

    /// <summary>
    ///     The viewer preferences do not ask readers to display the title (a PDF/UA issue).
    /// </summary>
    public const string UaDisplayTitleNotSet = "pdfua.display-title-not-set";

    /// <summary>
    ///     The XMP metadata does not identify the document as PDF/UA (a PDF/UA issue).
    /// </summary>
    public const string UaMissingIdentification = "pdfua.missing-identification";

    /// <summary>
    ///     A table cell or row is not nested as a table requires (a PDF/UA issue).
    /// </summary>
    public const string UaTableStructure = "pdfua.table-structure";

    /// <summary>
    ///     An annotation is not referenced by the structure tree (a PDF/UA issue).
    /// </summary>
    public const string UaUnreferencedAnnotation = "pdfua.unreferenced-annotation";

    /// <summary>
    ///     A page with annotations does not follow structure for its tab order (a PDF/UA issue).
    /// </summary>
    public const string UaTabOrderNotStructure = "pdfua.tab-order-not-structure";

    /// <summary>
    ///     The structure tree could not be read completely or is marked as unreliable (a PDF/UA issue).
    /// </summary>
    public const string UaUnreliableStructure = "pdfua.unreliable-structure";

    /// <summary>
    ///     A list or list item holds elements it may not hold (a PDF/UA issue).
    /// </summary>
    public const string UaListStructure = "pdfua.list-structure";

    /// <summary>
    ///     The headings skip a level or mix plain and numbered headings (a PDF/UA issue).
    /// </summary>
    public const string UaHeadingStructure = "pdfua.heading-structure";

    /// <summary>
    ///     The text of a page uses a font whose font program is not embedded (a PDF/UA issue).
    /// </summary>
    public const string UaFontNotEmbedded = "pdfua.font-not-embedded";

    /// <summary>
    ///     The text of a page shows the <c>.notdef</c> glyph of a font (a PDF/UA issue).
    /// </summary>
    public const string UaNotdefGlyph = "pdfua.notdef-glyph";

    /// <summary>
    ///     A visible annotation has no description (a PDF/UA issue).
    /// </summary>
    public const string UaMissingAnnotationDescription = "pdfua.missing-annotation-description";

    /// <summary>
    ///     The XMP metadata does not identify the document as PDF/A (a PDF/A issue).
    /// </summary>
    public const string PdfAMissingIdentification = "pdfa.missing-identification";

    /// <summary>
    ///     The PDF/A identification disagrees with the requested conformance (a PDF/A issue).
    /// </summary>
    public const string PdfAIdentificationMismatch = "pdfa.identification-mismatch";

    /// <summary>
    ///     The document is not tagged, which the conformance level requires (a PDF/A issue).
    /// </summary>
    public const string PdfANotTagged = "pdfa.not-tagged";

    /// <summary>
    ///     The catalog has no <c>/Lang</c> entry, which the conformance level requires (a PDF/A issue).
    /// </summary>
    public const string PdfAMissingLanguage = "pdfa.missing-language";

    /// <summary>
    ///     The document has no output intent (a PDF/A issue).
    /// </summary>
    public const string PdfAMissingOutputIntent = "pdfa.missing-output-intent";

    /// <summary>
    ///     An output intent is not valid (a PDF/A issue).
    /// </summary>
    public const string PdfAInvalidOutputIntent = "pdfa.invalid-output-intent";

    /// <summary>
    ///     A property the XMP metadata uses has no extension schema (a PDF/A issue).
    /// </summary>
    public const string PdfAMissingExtensionSchema = "pdfa.missing-extension-schema";

    /// <summary>
    ///     The information dictionary and the XMP metadata disagree (a PDF/A issue).
    /// </summary>
    public const string PdfAInformationMismatch = "pdfa.information-mismatch";

    /// <summary>
    ///     The trailer has no file identifier (a PDF/A issue).
    /// </summary>
    public const string PdfAMissingFileIdentifier = "pdfa.missing-file-identifier";

    /// <summary>
    ///     The PDF version is not supported by the conformance level (a PDF/A issue).
    /// </summary>
    public const string PdfAVersionNotSupported = "pdfa.version-not-supported";

    /// <summary>
    ///     The document is encrypted, which PDF/A forbids (a PDF/A issue).
    /// </summary>
    public const string PdfAEncrypted = "pdfa.encrypted";

    /// <summary>
    ///     A font program is not embedded (a PDF/A issue).
    /// </summary>
    public const string PdfAFontNotEmbedded = "pdfa.font-not-embedded";

    /// <summary>
    ///     A font has no mapping to Unicode (a PDF/A issue).
    /// </summary>
    public const string PdfAMissingUnicodeMapping = "pdfa.missing-unicode-mapping";

    /// <summary>
    ///     A stream uses a filter that PDF/A forbids (a PDF/A issue).
    /// </summary>
    public const string PdfAForbiddenFilter = "pdfa.forbidden-filter";

    /// <summary>
    ///     The document uses an action that PDF/A forbids (a PDF/A issue).
    /// </summary>
    public const string PdfAForbiddenAction = "pdfa.forbidden-action";

    /// <summary>
    ///     The document refers to external content (a PDF/A issue).
    /// </summary>
    public const string PdfAExternalContent = "pdfa.external-content";

    /// <summary>
    ///     The document uses a feature that PDF/A forbids (a PDF/A issue).
    /// </summary>
    public const string PdfAForbiddenFeature = "pdfa.forbidden-feature";

    /// <summary>
    ///     An embedded file is not associated with the document (a PDF/A issue).
    /// </summary>
    public const string PdfAEmbeddedFileNotAssociated = "pdfa.embedded-file-not-associated";

    /// <summary>
    ///     The claimed PDF/A part is not checked by this version (a part other than 1 to 4), so no verdict was reached (a
    ///     PDF/A issue).
    /// </summary>
    public const string PdfAUnsupportedConformance = "pdfa.unsupported-conformance";

    /// <summary>
    ///     An embedded file that the checked PDF/A level requires to be a PDF/A file is not one (a PDF/A issue).
    /// </summary>
    public const string PdfAEmbeddedFileNotPdfA = "pdfa.embedded-file-not-pdfa";

    /// <summary>
    ///     Content uses a device color space (<c>DeviceRGB</c> or <c>DeviceCMYK</c>) that the output intent and the
    ///     default color spaces in effect do not allow (a PDF/A issue).
    /// </summary>
    public const string PdfADeviceColorSpace = "pdfa.device-color-space";

    /// <summary>
    ///     The signature dictionary is malformed (a signature issue).
    /// </summary>
    public const string SignatureMalformed = "signature.malformed";

    /// <summary>
    ///     The byte range of a signature is invalid (a signature issue).
    /// </summary>
    public const string SignatureInvalidByteRange = "signature.invalid-byte-range";

    /// <summary>
    ///     The signature contents do not match the signed range (a signature issue).
    /// </summary>
    public const string SignatureContentsMismatch = "signature.contents-mismatch";

    /// <summary>
    ///     The CMS structure of a signature is malformed (a signature issue).
    /// </summary>
    public const string SignatureMalformedCms = "signature.malformed-cms";

    /// <summary>
    ///     The signature uses something this version cannot verify (a signature issue).
    /// </summary>
    public const string SignatureUnsupported = "signature.unsupported";

    /// <summary>
    ///     The signature uses a weak algorithm (a signature issue).
    /// </summary>
    public const string SignatureWeakAlgorithm = "signature.weak-algorithm";

    /// <summary>
    ///     The digest of the signed data does not match the signature (a signature issue).
    /// </summary>
    public const string SignatureDigestMismatch = "signature.digest-mismatch";

    /// <summary>
    ///     The signature value does not verify (a signature issue).
    /// </summary>
    public const string SignatureInvalid = "signature.invalid";

    /// <summary>
    ///     The signing certificate is not bound to the signature (a signature issue).
    /// </summary>
    public const string SignatureCertificateNotBound = "signature.certificate-not-bound";

    /// <summary>
    ///     The time-stamp of a signature is not valid (a signature issue).
    /// </summary>
    public const string SignatureInvalidTimestamp = "signature.invalid-timestamp";

    /// <summary>
    ///     The certificate chain of a signature is not trusted (a signature issue).
    /// </summary>
    public const string SignatureUntrustedCertificate = "signature.untrusted-certificate";

    /// <summary>
    ///     A change after the signature is not allowed by its certification level (a signature issue).
    /// </summary>
    public const string SignatureDisallowedChanges = "signature.disallowed-changes";

    /// <summary>
    ///     The changes made after the signature could not be analyzed completely (a signature issue).
    /// </summary>
    public const string SignatureChangeAnalysisIncomplete = "signature.change-analysis-incomplete";

    /// <summary>
    ///     A signature does not cover the revision it should (a signature issue).
    /// </summary>
    public const string SignatureNotCovered = "signature.not-covered";

    /// <summary>
    ///     A certification signature is not valid (a signature issue).
    /// </summary>
    public const string SignatureInvalidCertification = "signature.invalid-certification";

    /// <summary>
    ///     A signature does not cover the whole file although the caller required it to (a signature issue).
    /// </summary>
    public const string SignatureIncompleteCoverage = "signature.incomplete-coverage";

    /// <summary>
    ///     The time certified by a timestamp is not consistent with the signing time the signature claims (a signature
    ///     issue).
    /// </summary>
    public const string SignatureInconsistentTimestamp = "signature.inconsistent-timestamp";
}
