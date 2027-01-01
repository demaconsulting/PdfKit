namespace DemaConsulting.PdfKit;

/// <summary>
///     The kinds of problems reported by <see cref="PdfAIssue"/>.
/// </summary>
public enum PdfAIssueKind
{
    /// <summary>The document has no XMP metadata, or it lacks the PDF/A identification (<c>pdfaid:part</c>), or cannot be read.</summary>
    MissingIdentification,

    /// <summary>The identification does not match the level that is checked: the part or the letter differs from the requested level, or the claim is not a valid level of its part (for example a conformance letter the part does not have, or a missing <c>pdfaid:rev</c> in PDF/A-4).</summary>
    IdentificationMismatch,

    /// <summary>The document claims level A conformance but is not tagged (no structure tree or no <c>/MarkInfo</c> <c>/Marked true</c>).</summary>
    NotTagged,

    /// <summary>The document claims level A conformance but the catalog has no <c>/Lang</c> entry.</summary>
    MissingLanguage,

    /// <summary>The catalog has no output intent of the subtype <c>GTS_PDFA1</c>.</summary>
    MissingOutputIntent,

    /// <summary>A <c>GTS_PDFA1</c> output intent has no identifier, no embedded ICC profile, an invalid profile, or a profile that differs from another intent's.</summary>
    InvalidOutputIntent,

    /// <summary>The XMP metadata uses a schema that PDF/A does not predefine without an extension schema description, or a property its description does not declare.</summary>
    MissingExtensionSchema,

    /// <summary>An entry of the information dictionary is missing from the XMP metadata or has a different value.</summary>
    InformationMismatch,

    /// <summary>The trailer of the file has no file identifier (<c>/ID</c>) of two strings.</summary>
    MissingFileIdentifier,

    /// <summary>The file header names a PDF version that the checked part does not allow (for example later than 1.7 for PDF/A-2 and PDF/A-3).</summary>
    VersionNotSupported,

    /// <summary>The document is encrypted, which PDF/A forbids.</summary>
    Encrypted,

    /// <summary>A font's font program is not embedded, such as one of the standard fonts.</summary>
    FontNotEmbedded,

    /// <summary>A font has no Unicode mapping (<c>/ToUnicode</c> or a standard encoding), which levels A and U require.</summary>
    MissingUnicodeMapping,

    /// <summary>A stream uses the <c>LZWDecode</c>, <c>Crypt</c>, or <c>BrotliDecode</c> filter (or, in the parts that forbid it, <c>JPXDecode</c>), which PDF/A forbids.</summary>
    ForbiddenFilter,

    /// <summary>An action that the checked part does not allow: the action types of a part are an allow-list, so this is JavaScript (in the parts that forbid it), Launch, an action type that ISO 32000 does not define, an action dictionary without <c>/S</c>, or a named action other than the page navigation ones.</summary>
    ForbiddenAction,

    /// <summary>A stream refers to external content (<c>/F</c>, <c>/FFilter</c>, or <c>/FDecodeParms</c> in its dictionary).</summary>
    ExternalContent,

    /// <summary>A feature that PDF/A forbids: additional actions of the catalog or of a page, automatic optional content states (<c>/AS</c>), <c>/NeedAppearances</c>, XFA forms, transfer functions, and annotation types the checked part does not allow.</summary>
    ForbiddenFeature,

    /// <summary>An embedded file has no <c>/AFRelationship</c>, no media type, no <c>/F</c> and <c>/UF</c> names, or is not an associated file listed in an <c>/AF</c> array, as far as the checked level requires; also the list of embedded files is incomplete (a file specification that could not be listed, or a limit of the reader) in a level that does not require PDF/A attachments, and PDF/A-4f lacks an <c>/EmbeddedFiles</c> name tree. <c>/F</c> and <c>/UF</c> must be strings.</summary>
    EmbeddedFileNotAssociated,

    /// <summary>The claimed level is not checked: the XMP metadata names a part other than 1 to 4. Nothing else is reported, so the result is not a verdict.</summary>
    UnsupportedConformance,

    /// <summary>An embedded file that the checked level requires to be a PDF/A file is not: it is not a PDF, claims another part or level, fails the check of its own level, or cannot be verified (its data cannot be read, it is nested too deeply, or the limits on the attachments that one check examines are used up); also the list of embedded files is incomplete in a level that requires PDF/A attachments.</summary>
    EmbeddedFileNotPdfA,

    /// <summary>Content uses <c>DeviceRGB</c> or <c>DeviceCMYK</c> (flat colors, shadings, patterns, images, or the color space of a transparency group) although the output intent has no color space of that kind and no <c>DefaultRGB</c> or <c>DefaultCMYK</c> color space is in effect (ISO 19005-1, 6.2.3.3; ISO 19005-2 to 19005-4, 6.2.4.3).</summary>
    DeviceColorSpace,
}
