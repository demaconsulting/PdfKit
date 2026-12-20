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

    /// <summary>
    ///     Every operation above is allowed (the value PdfKit writes when no restriction is chosen, see
    ///     <see cref="PdfEncryptionOptions"/>).
    /// </summary>
    All = Print | Modify | Copy | Annotate | FillForms | AccessibilityExtract | Assemble | HighQualityPrint,
}

/// <summary>
///     The encryption scheme of the Standard security handler that a save writes (see <see cref="PdfEncryptionOptions"/>).
/// </summary>
/// <remarks>
///     <para>
///         Choose <see cref="Aes256"/> unless a reader that must open the file cannot handle it. <see cref="Aes128"/>
///         is the scheme of PDF 1.6 readers. The two <c>Legacy</c> RC4 schemes exist for compatibility with very old
///         readers and for building test fixtures: RC4 and the MD5-based key derivation of revisions 2 to 4 are
///         cryptographically broken, and a 40-bit key can be searched exhaustively in seconds, so a file written with
///         them gives no real protection.
///     </para>
/// </remarks>
public enum PdfEncryptionScheme
{
    /// <summary>
    ///     AES with a 256-bit key in CBC mode, and the SHA-2 based password hash of ISO 32000-2 (<c>/V</c> 5,
    ///     <c>/R</c> 6, <c>/AESV3</c>). PDF 2.0; read by every current PDF reader.
    /// </summary>
    Aes256,

    /// <summary>
    ///     AES with a 128-bit key in CBC mode (<c>/V</c> 4, <c>/R</c> 4, <c>/AESV2</c>); PDF 1.6. The password
    ///     algorithms use MD5.
    /// </summary>
    Aes128,

    /// <summary>
    ///     <b>Legacy and insecure:</b> RC4 with a 128-bit key (<c>/V</c> 2, <c>/R</c> 3); PDF 1.4. For compatibility
    ///     and test fixtures only.
    /// </summary>
    LegacyRc4Key128,

    /// <summary>
    ///     <b>Legacy and insecure:</b> RC4 with a 40-bit key (<c>/V</c> 1, <c>/R</c> 2); PDF 1.1. For compatibility
    ///     and test fixtures only.
    /// </summary>
    LegacyRc4Key40,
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

    /// <summary>
    ///     No password was accepted: the document was opened without one because only its embedded files are encrypted
    ///     with a crypt filter that asks for authorization only when an embedded file is accessed (<c>/AuthEvent
    ///     /EFOpen</c>, ISO 32000-2 §7.6.5). The pages, strings, and other streams are in the clear; the contents of the
    ///     embedded files need the password, and open the document with it to read them.
    /// </summary>
    NotAuthenticated,
}
