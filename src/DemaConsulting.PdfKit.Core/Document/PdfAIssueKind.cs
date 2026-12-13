namespace DemaConsulting.PdfKit;

/// <summary>
///     The kinds of problems reported by <see cref="PdfAIssue"/>.
/// </summary>
public enum PdfAIssueKind
{
    /// <summary>The document has no XMP metadata, or it lacks the PDF/A identification (<c>pdfaid:part</c>), or cannot be read.</summary>
    MissingIdentification,

    /// <summary>The identification is not PDF/A-3 (<c>pdfaid:part</c> is not 3) or its conformance is not A, B, or U.</summary>
    IdentificationMismatch,

    /// <summary>The document claims level A conformance but is not tagged (no structure tree or no <c>/MarkInfo</c> <c>/Marked true</c>).</summary>
    NotTagged,

    /// <summary>The document claims level A conformance but the catalog has no <c>/Lang</c> entry.</summary>
    MissingLanguage,

    /// <summary>The catalog has no output intent of the subtype <c>GTS_PDFA1</c>.</summary>
    MissingOutputIntent,

    /// <summary>A <c>GTS_PDFA1</c> output intent has no identifier, no embedded ICC profile, an invalid profile, or a profile that differs from another intent's.</summary>
    InvalidOutputIntent,

    /// <summary>The XMP metadata uses a schema that PDF/A does not predefine without an extension schema description.</summary>
    MissingExtensionSchema,

    /// <summary>An entry of the information dictionary is missing from the XMP metadata or has a different value.</summary>
    InformationMismatch,

    /// <summary>The trailer of the file has no file identifier (<c>/ID</c>) of two strings.</summary>
    MissingFileIdentifier,

    /// <summary>The file header names a PDF version later than 1.7, which PDF/A-3 does not allow.</summary>
    VersionNotSupported,

    /// <summary>The document is encrypted, which PDF/A forbids.</summary>
    Encrypted,

    /// <summary>A font's font program is not embedded, such as one of the standard fonts.</summary>
    FontNotEmbedded,

    /// <summary>A font has no Unicode mapping (<c>/ToUnicode</c> or a standard encoding), which levels A and U require.</summary>
    MissingUnicodeMapping,

    /// <summary>A stream uses the <c>LZWDecode</c> or <c>Crypt</c> filter, which PDF/A forbids.</summary>
    ForbiddenFilter,

    /// <summary>An action that PDF/A forbids, such as JavaScript, Launch, or a named action other than the page navigation ones.</summary>
    ForbiddenAction,

    /// <summary>A stream refers to external content (<c>/F</c>, <c>/FFilter</c>, or <c>/FDecodeParms</c> in its dictionary).</summary>
    ExternalContent,

    /// <summary>A feature that PDF/A forbids: additional actions of the catalog, automatic optional content states (<c>/AS</c>), <c>/NeedAppearances</c>, XFA forms, transfer functions, and sound, movie, screen, 3D, and rich media annotations.</summary>
    ForbiddenFeature,

    /// <summary>An embedded file has no <c>/AFRelationship</c>, no media type, or is not an associated file listed in an <c>/AF</c> array.</summary>
    EmbeddedFileNotAssociated,
}
