namespace DemaConsulting.PdfKit;

/// <summary>
///     The cipher family an encrypted document uses, summarized from its crypt filters (ISO 32000-2 §7.6).
/// </summary>
/// <remarks>
///     The key length of an RC4 document is reported separately by <see cref="PdfEncryptionInfo.KeyLengthBits"/>:
///     40 bits for <c>/V</c> 1, and 40 to 128 bits in steps of 8 for later versions.
/// </remarks>
public enum PdfEncryptionAlgorithm
{
    /// <summary>No cipher applies: every string and stream uses the identity crypt filter.</summary>
    None,

    /// <summary>RC4 with a 40-bit to 128-bit key (<c>/V</c> 1, 2, or 4 with the <c>/V2</c> method).</summary>
    Rc4,

    /// <summary>AES with a 128-bit key in CBC mode (<c>/V</c> 4, the <c>/AESV2</c> method).</summary>
    Aes128,

    /// <summary>AES with a 256-bit key in CBC mode (<c>/V</c> 5, the <c>/AESV3</c> method).</summary>
    Aes256,
}

/// <summary>
///     The cipher a crypt filter of an encrypted document applies to strings or streams.
/// </summary>
public enum PdfCryptMethod
{
    /// <summary>Not encrypted: the data is stored in the clear (the <c>/None</c> method or the <c>/Identity</c> filter).</summary>
    None,

    /// <summary>RC4 with a per-object key (the <c>/V2</c> method, and everything of <c>/V</c> 1 and 2).</summary>
    Rc4,

    /// <summary>AES-128 in CBC mode with a per-object key (the <c>/AESV2</c> method).</summary>
    AesV2,

    /// <summary>AES-256 in CBC mode with the file encryption key (the <c>/AESV3</c> method).</summary>
    AesV3,
}

/// <summary>
///     The user access permissions of an encrypted document, decoded from the <c>/P</c> entry (ISO 32000-2
///     Table 22). A set flag means the operation is allowed when the document is opened with the user password.
/// </summary>
/// <remarks>
///     The values are the bit masks of the <c>/P</c> bits, so a flag is the value <c>1 &lt;&lt; (bit - 1)</c>.
///     PdfKit reports the permissions and does not enforce them.
/// </remarks>
[Flags]
public enum PdfPermissions
{
    /// <summary>No operation is allowed.</summary>
    None = 0,

    /// <summary>Print the document (bit 3).</summary>
    Print = 1 << 2,

    /// <summary>Modify the contents of the document by operations other than those controlled by other flags (bit 4).</summary>
    Modify = 1 << 3,

    /// <summary>Copy or otherwise extract text and graphics (bit 5).</summary>
    Copy = 1 << 4,

    /// <summary>Add or modify text annotations and fill in interactive form fields (bit 6).</summary>
    Annotate = 1 << 5,

    /// <summary>Fill in existing interactive form fields, including signature fields (bit 9).</summary>
    FillForms = 1 << 8,

    /// <summary>Extract text and graphics in support of accessibility (bit 10).</summary>
    AccessibilityExtract = 1 << 9,

    /// <summary>Assemble the document: insert, rotate, or delete pages and create bookmarks (bit 11).</summary>
    Assemble = 1 << 10,

    /// <summary>Print a faithful, high-quality representation of the document (bit 12).</summary>
    HighQualityPrint = 1 << 11,
}

/// <summary>
///     The credential that opened an encrypted document.
/// </summary>
public enum PdfEncryptionCredential
{
    /// <summary>The document was opened with the empty password, which matched the user password.</summary>
    EmptyUserPassword,

    /// <summary>The document was opened with a non-empty password that matched the user password.</summary>
    UserPassword,

    /// <summary>The document was opened with the owner password (an empty password that matches the owner password counts as this too).</summary>
    OwnerPassword,
}
