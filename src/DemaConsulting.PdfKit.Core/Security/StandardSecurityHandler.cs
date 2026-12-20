using System.Security.Cryptography;
using DemaConsulting.PdfKit.Objects;

namespace DemaConsulting.PdfKit.Security;

/// <summary>
///     The ciphers a crypt filter of the Standard security handler can apply.
/// </summary>
internal enum CryptFilterMethod
{
    /// <summary>No encryption: the data is stored in the clear (<c>/None</c> or the <c>/Identity</c> filter).</summary>
    None,

    /// <summary>RC4 with a per-object key (<c>/V2</c>, and every string and stream of <c>/V</c> 1 and 2).</summary>
    Rc4,

    /// <summary>AES-128 in CBC mode with a per-object key (<c>/AESV2</c>).</summary>
    AesV2,

    /// <summary>AES-256 in CBC mode with the file encryption key (<c>/AESV3</c>).</summary>
    AesV3,
}

/// <summary>
///     The PDF Standard security handler: authenticates a password against the encryption dictionary and
///     decrypts the strings and streams of an encrypted document.
/// </summary>
/// <remarks>
///     <para>
///         The handler supports the Standard security handler of ISO 32000-2 §7.6.4 with revisions 2 to 6:
///         RC4 with 40-bit to 128-bit keys (<c>/V</c> 1, 2, and 4), AES-128 (<c>/V 4</c>, <c>/AESV2</c>), and
///         AES-256 (<c>/V 5</c>, <c>/AESV3</c>, revisions 5 and 6). For <c>/V</c> 4 and 5 it honors the named crypt
///         filters of <c>/CF</c>, the <c>/StmF</c>, <c>/StrF</c>, and <c>/EFF</c> selections, the built-in
///         <c>/Identity</c> filter, a <c>/Crypt</c> filter with a <c>/Name</c> on an individual stream, and
///         <c>/EncryptMetadata false</c>. Other security handlers, such as the public-key handlers, are reported
///         as unsupported.
///     </para>
///     <para>
///         <see cref="Create"/> and <see cref="FromTrailer"/> authenticate the password: it is tried as the
///         owner password, then as the user password. A null password is the empty password, which opens the
///         many documents that restrict only permissions. The permissions in <c>/P</c> are reported, not
///         enforced; PdfKit is a library and leaves that policy to the application.
///     </para>
///     <para>
///         The object store calls <see cref="DecryptObject"/> for every indirect object it loads from the file
///         body. The handler knows the objects the standard leaves in the clear: the encryption dictionary
///         itself (by its identifier), cross-reference streams and their dictionaries, the <c>/Contents</c>
///         string of a signature dictionary, metadata streams when <c>/EncryptMetadata</c> is false, and streams
///         whose crypt filter is <c>/Identity</c>. The caller must not pass objects read from inside an object
///         stream, or the trailer, because they are not encrypted individually.
///     </para>
///     <para>
///         An instance is immutable after creation. Decryption only reads its state, so concurrent calls are
///         safe as long as the objects and the resolver passed in are not used concurrently elsewhere.
///     </para>
/// </remarks>
internal sealed class StandardSecurityHandler
{
    /// <summary>
    ///     The deepest nesting of arrays and dictionaries <see cref="DecryptObject"/> walks; deeper (or cyclic)
    ///     structures are reported as malformed. It is twice the parser's nesting limit, so every parsed object
    ///     fits.
    /// </summary>
    public const int MaxNestingDepth = 128;

    /// <summary>
    ///     The AES block and initialization vector length.
    /// </summary>
    private const int AesBlockLength = 16;

    /// <summary>
    ///     The <c>/AuthEvent</c> value of a crypt filter that asks for authorization only when an embedded file is
    ///     accessed (ISO 32000-2 §7.6.5).
    /// </summary>
    private const string EmbeddedFileOpenEvent = "EFOpen";

    /// <summary>
    ///     The <c>/AuthEvent</c> value of a crypt filter that asks for authorization when the document is opened, which
    ///     is also the value of a filter that names none.
    /// </summary>
    private const string DocumentOpenEvent = "DocOpen";

    /// <summary>The <c>/Standard</c> security handler name.</summary>
    private static readonly PdfName StandardName = new("Standard");

    /// <summary>The <c>/V</c> (algorithm version) key.</summary>
    private static readonly PdfName VKey = new("V");

    /// <summary>The <c>/SubFilter</c> key.</summary>
    private static readonly PdfName SubFilterKey = new("SubFilter");

    /// <summary>The <c>/R</c> (revision) key.</summary>
    private static readonly PdfName RKey = new("R");

    /// <summary>The <c>/O</c> (owner password value) key.</summary>
    private static readonly PdfName OKey = new("O");

    /// <summary>The <c>/U</c> (user password value) key.</summary>
    private static readonly PdfName UKey = new("U");

    /// <summary>The <c>/OE</c> (owner-encrypted file key) key.</summary>
    private static readonly PdfName OEKey = new("OE");

    /// <summary>The <c>/UE</c> (user-encrypted file key) key.</summary>
    private static readonly PdfName UEKey = new("UE");

    /// <summary>The <c>/P</c> (permissions) key.</summary>
    private static readonly PdfName PKey = new("P");

    /// <summary>The <c>/CF</c> (crypt filters) key.</summary>
    private static readonly PdfName CFKey = new("CF");

    /// <summary>The <c>/CFM</c> (crypt filter method) key.</summary>
    private static readonly PdfName CfmKey = new("CFM");

    /// <summary>The <c>/AuthEvent</c> (when a crypt filter asks for authorization) key.</summary>
    private static readonly PdfName AuthEventKey = new("AuthEvent");

    /// <summary>The <c>/StmF</c> (stream filter) key.</summary>
    private static readonly PdfName StmFKey = new("StmF");

    /// <summary>The <c>/StrF</c> (string filter) key.</summary>
    private static readonly PdfName StrFKey = new("StrF");

    /// <summary>The <c>/EFF</c> (embedded file filter) key.</summary>
    private static readonly PdfName EffKey = new("EFF");

    /// <summary>The <c>/EncryptMetadata</c> key.</summary>
    private static readonly PdfName EncryptMetadataKey = new("EncryptMetadata");

    /// <summary>The <c>/Identity</c> crypt filter name.</summary>
    private static readonly PdfName IdentityName = new("Identity");

    /// <summary>The <c>/Crypt</c> stream filter name.</summary>
    private static readonly PdfName CryptName = new("Crypt");

    /// <summary>The <c>/Name</c> key of crypt filter decode parameters.</summary>
    private static readonly PdfName NameKey = new("Name");

    /// <summary>The <c>/EmbeddedFile</c> stream type.</summary>
    private static readonly PdfName EmbeddedFileName = new("EmbeddedFile");

    /// <summary>The <c>/Sig</c> signature dictionary type.</summary>
    private static readonly PdfName SigName = new("Sig");

    /// <summary>The <c>/DocTimeStamp</c> signature dictionary type.</summary>
    private static readonly PdfName DocTimeStampName = new("DocTimeStamp");

    /// <summary>The <c>/ByteRange</c> key of a signature dictionary.</summary>
    private static readonly PdfName ByteRangeKey = new("ByteRange");

    /// <summary>
    ///     The resolver that follows indirect references in the dictionaries the handler reads; may be null.
    /// </summary>
    private readonly IPdfObjectResolver? _resolver;

    /// <summary>
    ///     The file encryption key.
    /// </summary>
    private readonly byte[] _fileKey;

    /// <summary>
    ///     The crypt filters a stream may name, by name; empty for <c>/V</c> 1 and 2.
    /// </summary>
    private readonly Dictionary<PdfName, CryptFilterMethod> _cryptFilters;

    /// <summary>
    ///     Initializes a new instance of the <see cref="StandardSecurityHandler"/> class from authenticated
    ///     values.
    /// </summary>
    /// <param name="settings">The parsed encryption dictionary.</param>
    /// <param name="fileKey">The authenticated file encryption key; empty when authentication is deferred.</param>
    /// <param name="isOwnerAuthenticated">True when the password was the owner password.</param>
    /// <param name="isPasswordEmpty">True when the password that was tried was null or empty.</param>
    /// <param name="resolver">The resolver for indirect references; may be null.</param>
    /// <param name="encryptDictionaryId">The identifier of the encryption dictionary; null when it is direct.</param>
    /// <param name="isAuthenticationDeferred">
    ///     True when no password was accepted and only the embedded files need one (<c>/AuthEvent /EFOpen</c>).
    /// </param>
    private StandardSecurityHandler(
        EncryptionSettings settings,
        byte[] fileKey,
        bool isOwnerAuthenticated,
        bool isPasswordEmpty,
        IPdfObjectResolver? resolver,
        PdfObjectId? encryptDictionaryId,
        bool isAuthenticationDeferred = false)
    {
        Version = settings.Version;
        Revision = settings.Revision;
        Permissions = settings.Permissions;
        EncryptMetadata = settings.EncryptMetadata;
        StringMethod = settings.StringMethod;
        StreamMethod = settings.StreamMethod;
        EmbeddedFileMethod = settings.EmbeddedFileMethod;
        IsOwnerAuthenticated = isOwnerAuthenticated;
        IsAuthenticationDeferred = isAuthenticationDeferred;
        EncryptDictionaryId = encryptDictionaryId;
        _cryptFilters = settings.CryptFilters;
        Info = new PdfEncryptionInfo(
            new PdfEncryptionInfo.Details
            {
                Filter = settings.Filter,
                SubFilter = settings.SubFilter,
                Version = settings.Version,
                Revision = settings.Revision,
                KeyLengthBits = settings.KeyLength * 8,
                StringMethod = ToPublicMethod(settings.StringMethod),
                StreamMethod = ToPublicMethod(settings.StreamMethod),
                EmbeddedFileMethod = ToPublicMethod(settings.EmbeddedFileMethod),
                EncryptMetadata = settings.EncryptMetadata,
                RawPermissions = settings.Permissions,
            },
            isAuthenticationDeferred ? PdfEncryptionCredential.NotAuthenticated : ToCredential(isOwnerAuthenticated, isPasswordEmpty));
        _fileKey = fileKey;
        _resolver = resolver;
    }

    /// <summary>
    ///     Gets the algorithm version (<c>/V</c>): 1, 2, 4, or 5.
    /// </summary>
    public int Version { get; }

    /// <summary>
    ///     Gets the security handler revision (<c>/R</c>): from 2 to 6.
    /// </summary>
    public int Revision { get; }

    /// <summary>
    ///     Gets the permission flags (<c>/P</c>) as a signed 32-bit value. PdfKit reports them and does not
    ///     enforce them.
    /// </summary>
    public int Permissions { get; }

    /// <summary>
    ///     Gets a value indicating whether metadata streams are encrypted. It is false only when a
    ///     <c>/V</c> 4 or 5 dictionary says <c>/EncryptMetadata false</c>.
    /// </summary>
    public bool EncryptMetadata { get; }

    /// <summary>
    ///     Gets a value indicating whether the password was the owner password rather than the user password.
    /// </summary>
    public bool IsOwnerAuthenticated { get; }

    /// <summary>
    ///     Gets a value indicating whether the document was opened without a password because only its embedded files
    ///     are encrypted, with a crypt filter whose <c>/AuthEvent</c> is <c>/EFOpen</c>: authentication is deferred to
    ///     the access of an embedded file, and decrypting anything that needs the key fails with a password exception.
    /// </summary>
    public bool IsAuthenticationDeferred { get; }

    /// <summary>
    ///     Gets the public description of the encryption: the dictionary values and the credential that opened the
    ///     document. It reports what was parsed and authenticated and never changes decryption.
    /// </summary>
    public PdfEncryptionInfo Info { get; }

    /// <summary>
    ///     Gets the identifier of the encryption dictionary, whose strings are never encrypted; null when the
    ///     trailer holds the dictionary directly.
    /// </summary>
    public PdfObjectId? EncryptDictionaryId { get; }

    /// <summary>
    ///     Gets the cipher applied to strings (<c>/StrF</c>).
    /// </summary>
    public CryptFilterMethod StringMethod { get; }

    /// <summary>
    ///     Gets the cipher applied to streams by default (<c>/StmF</c>).
    /// </summary>
    public CryptFilterMethod StreamMethod { get; }

    /// <summary>
    ///     Gets the cipher applied to embedded file streams (<c>/EFF</c>, which defaults to <c>/StmF</c>).
    /// </summary>
    public CryptFilterMethod EmbeddedFileMethod { get; }

    /// <summary>
    ///     Creates the security handler of a document from its trailer, when the document is encrypted.
    /// </summary>
    /// <remarks>
    ///     The trailer supplies the <c>/Encrypt</c> entry and the first element of <c>/ID</c>, which the key
    ///     derivation of revisions 2 to 4 uses. A missing or unusable <c>/ID</c> is tolerated as an empty
    ///     identifier, as other readers do. The resolver is used to load the encryption dictionary and any
    ///     indirect values in it; the caller must return those objects without decryption, because the handler
    ///     does not exist yet, and should discard any other object it cached while doing so. When no password is given
    ///     and the empty password is not accepted, a document that only encrypts its embedded files, with a crypt
    ///     filter whose <c>/AuthEvent</c> is <c>/EFOpen</c> (ISO 32000-2 §7.6.5), still gets a handler: its
    ///     <see cref="IsAuthenticationDeferred"/> is true, nothing is decrypted, and the data that needs the key fails
    ///     with a <see cref="PdfPasswordException"/> when it is accessed. A password that is given and wrong is
    ///     always refused.
    /// </remarks>
    /// <param name="trailer">The trailer dictionary (or cross-reference stream dictionary); must not be null.</param>
    /// <param name="password">The password; null or empty for the empty password.</param>
    /// <param name="resolver">
    ///     The resolver for indirect references; may be null when the trailer and the encryption dictionary
    ///     contain no references that need following.
    /// </param>
    /// <returns>The authenticated handler, or null when the trailer has no <c>/Encrypt</c> entry.</returns>
    /// <exception cref="ArgumentNullException">Thrown when <paramref name="trailer"/> is null.</exception>
    /// <exception cref="InvalidOperationException">
    ///     Thrown when an entry the handler needs is an indirect reference and <paramref name="resolver"/> is
    ///     null.
    /// </exception>
    /// <exception cref="PdfFormatException">
    ///     Thrown when <c>/Encrypt</c> is not a dictionary or the dictionary is malformed.
    /// </exception>
    /// <exception cref="PdfPasswordException">
    ///     Thrown when the password is neither the owner nor the user password.
    /// </exception>
    /// <exception cref="PdfUnsupportedFeatureException">
    ///     Thrown when the document uses a security handler other than the Standard one, or an unknown
    ///     algorithm version, revision, or crypt filter method.
    /// </exception>
    public static StandardSecurityHandler? FromTrailer(
        PdfDictionary trailer,
        string? password,
        IPdfObjectResolver? resolver)
    {
        ArgumentNullException.ThrowIfNull(trailer);

        // An absent or null /Encrypt means the document is not encrypted
        var entry = trailer.Get(PdfNames.Encrypt);
        if (entry is null or PdfNull)
        {
            return null;
        }

        // The dictionary may be direct or indirect; its identifier marks the object that stays in the clear
        var encryptDictionaryId = (entry as PdfReference)?.Id;
        if (Resolve(entry, resolver) is not PdfDictionary encryptDictionary)
        {
            throw new PdfFormatException("The trailer /Encrypt entry is not a dictionary.") { Code = PdfErrorCodes.EncryptionInvalid };
        }

        var documentId = GetDocumentId(trailer, resolver);
        return Create(encryptDictionary, documentId, password, resolver, encryptDictionaryId);
    }

    /// <summary>
    ///     Creates a security handler from an encryption dictionary and authenticates a password.
    /// </summary>
    /// <param name="encryptDictionary">The encryption dictionary; must not be null.</param>
    /// <param name="documentId">The first element of the trailer <c>/ID</c>; may be empty.</param>
    /// <param name="password">The password; null or empty for the empty password.</param>
    /// <param name="resolver">The resolver for indirect references in the dictionary; may be null.</param>
    /// <param name="encryptDictionaryId">The identifier of the encryption dictionary; null when it is direct.</param>
    /// <returns>The authenticated handler.</returns>
    /// <exception cref="ArgumentNullException">Thrown when <paramref name="encryptDictionary"/> is null.</exception>
    /// <exception cref="InvalidOperationException">
    ///     Thrown when an entry the handler needs is an indirect reference and <paramref name="resolver"/> is
    ///     null.
    /// </exception>
    /// <exception cref="PdfFormatException">Thrown when a required entry is missing or has the wrong type or size.</exception>
    /// <exception cref="PdfPasswordException">Thrown when the password is neither the owner nor the user password.</exception>
    /// <exception cref="PdfUnsupportedFeatureException">
    ///     Thrown when the dictionary names a security handler other than <c>/Standard</c>, or an algorithm
    ///     version, revision, or crypt filter method PdfKit does not support.
    /// </exception>
    public static StandardSecurityHandler Create(
        PdfDictionary encryptDictionary,
        ReadOnlySpan<byte> documentId,
        string? password,
        IPdfObjectResolver? resolver = null,
        PdfObjectId? encryptDictionaryId = null)
    {
        ArgumentNullException.ThrowIfNull(encryptDictionary);

        // Parse and validate the dictionary before any key derivation
        var settings = EncryptionSettings.Read(encryptDictionary, resolver);

        // Authenticate, owner password first, with the algorithms of the revision. A document that only encrypts its
        // embedded files, with a crypt filter whose /AuthEvent is /EFOpen, opens without a password: the password is
        // asked for when an embedded file is accessed
        byte[] fileKey;
        bool isOwner;
        try
        {
            (fileKey, isOwner) = settings.Revision <= 4
                ? AuthenticateLegacy(settings, documentId, password)
                : AuthenticateUnicode(settings, password);
        }
        catch (PdfPasswordException) when (CanDeferAuthentication(settings, password))
        {
            return new StandardSecurityHandler(
                settings, [], isOwnerAuthenticated: false, isPasswordEmpty: true, resolver, encryptDictionaryId, isAuthenticationDeferred: true);
        }

        // Acrobat and pdf.js zero-pad the file key of a /V 4 RC4 document to 16 bytes after authentication (the
        // authentication above used the short key, as the algorithms of the standard define it). The standard does
        // not describe this, but documents with a crypt filter /Length of 40 or 48 bits (an RC4 /V 4 file) are only
        // readable with the padded key. The key of every other version is used as derived, and AESV2 keys are
        // already 16 bytes
        if (settings.Version == 4 && fileKey.Length < 16)
        {
            var padded = new byte[16];
            fileKey.CopyTo(padded, 0);
            fileKey = padded;
        }
        return new StandardSecurityHandler(
            settings, fileKey, isOwner, string.IsNullOrEmpty(password), resolver, encryptDictionaryId);
    }

    /// <summary>
    ///     Determines whether a document whose password was not accepted may open without one, with its authentication
    ///     deferred to the access of an embedded file.
    /// </summary>
    /// <remarks>
    ///     ISO 32000-2 §7.6.5 lets a crypt filter dictionary ask for authorization only when an embedded file is accessed
    ///     (<c>/AuthEvent /EFOpen</c>); the entry is ignored for a filter that is the <c>/StmF</c> or <c>/StrF</c> of the
    ///     document. The document therefore opens without a password only when no password was given, the version has crypt
    ///     filters, the strings and the streams are not encrypted (<c>/Identity</c> or <c>/None</c>), and the filter that
    ///     <c>/EFF</c> selects, which encrypts the embedded files, has that event. A wrong password is still refused: the
    ///     caller asked for a particular document key.
    /// </remarks>
    /// <param name="settings">The parsed encryption dictionary.</param>
    /// <param name="password">The password that was tried.</param>
    /// <returns><see langword="true"/> when the failed authentication is deferred instead of reported.</returns>
    private static bool CanDeferAuthentication(EncryptionSettings settings, string? password) =>
        string.IsNullOrEmpty(password) &&
        settings.Version >= 4 &&
        settings.StringMethod == CryptFilterMethod.None &&
        settings.StreamMethod == CryptFilterMethod.None &&
        settings.EmbeddedFileMethod != CryptFilterMethod.None &&
        settings.EmbeddedFileAuthEvent == EmbeddedFileOpenEvent;

    /// <summary>
    ///     Decrypts the strings and stream data of an indirect object loaded from the file body.
    /// </summary>
    /// <remarks>
    ///     <para>
    ///         Every string is replaced by a new <see cref="PdfString"/> holding the decrypted bytes (with the
    ///         same format), and every stream by a new <see cref="PdfStream"/> with the same dictionary and the
    ///         decrypted data. Arrays and dictionaries, including stream dictionaries, are modified in place, so
    ///         the value must be freshly parsed and not yet shared. Referenced objects are not decrypted here:
    ///         each is decrypted when it is loaded. Only <c>/Type</c>, the crypt filter entries of a stream, and
    ///         a signature's <c>/ByteRange</c> are resolved through the resolver, to classify the value.
    ///     </para>
    ///     <para>
    ///         Values left unchanged, as ISO 32000-2 §7.6.2 requires: the encryption dictionary (recognized by
    ///         <see cref="EncryptDictionaryId"/>), a cross-reference stream (<c>/Type /XRef</c>) with its
    ///         dictionary, the direct <c>/Contents</c> string of a signature dictionary (<c>/Type /Sig</c> or
    ///         <c>/DocTimeStamp</c>, or a dictionary with a direct <c>/Contents</c> string and a direct or
    ///         indirect <c>/ByteRange</c> array), and stream data whose crypt filter is the identity (see
    ///         <see cref="DecryptStreamData"/>).
    ///     </para>
    ///     <para>
    ///         A signature's <c>/Contents</c> stored as a separate indirect string object is decrypted when that
    ///         object is loaded, because the object alone does not show that it is a signature value and it may
    ///         be loaded before the signature dictionary that refers to it. Signature values are direct in
    ///         practice, because the <c>/ByteRange</c> gap must cover the value inside the signature dictionary.
    ///     </para>
    /// </remarks>
    /// <param name="id">The identifier of the indirect object, which selects the per-object key.</param>
    /// <param name="value">The parsed value of the object; must not be null.</param>
    /// <returns>
    ///     The decrypted value: a new instance for a string or a stream whose data changed, otherwise
    ///     <paramref name="value"/> itself.
    /// </returns>
    /// <exception cref="ArgumentNullException">Thrown when <paramref name="value"/> is null.</exception>
    /// <exception cref="InvalidOperationException">
    ///     Thrown when a <c>/Type</c>, a signature's <c>/ByteRange</c>, or a stream's crypt filter entries are
    ///     indirect references and no resolver was given.
    /// </exception>
    /// <exception cref="PdfFormatException">
    ///     Thrown when the nesting exceeds <see cref="MaxNestingDepth"/> or the stack space left on the calling
    ///     thread, or a stream names a crypt filter that
    ///     the encryption dictionary does not define.
    /// </exception>
    /// <exception cref="PdfUnsupportedFeatureException">
    ///     Thrown when a stream names a crypt filter whose method PdfKit does not support.
    /// </exception>
    public PdfObject DecryptObject(PdfObjectId id, PdfObject value)
    {
        ArgumentNullException.ThrowIfNull(value);

        // The encryption dictionary is stored in the clear
        if (EncryptDictionaryId == id)
        {
            return value;
        }

        return DecryptValue(id, value, depth: 0);
    }

    /// <summary>
    ///     Decrypts the bytes of one string of an indirect object.
    /// </summary>
    /// <param name="id">The identifier of the indirect object that holds the string.</param>
    /// <param name="data">The encrypted bytes.</param>
    /// <returns>A new array holding the decrypted bytes (a copy when strings are not encrypted).</returns>
    public byte[] DecryptString(PdfObjectId id, ReadOnlySpan<byte> data) => Decrypt(StringMethod, id, data);

    /// <summary>
    ///     Decrypts the data of one stream of an indirect object, using the crypt filter that applies to it.
    /// </summary>
    /// <remarks>
    ///     The crypt filter is chosen as follows: none for a cross-reference stream; the filter named by the
    ///     <c>/Name</c> parameter (default <c>/Identity</c>) when the first <c>/Filter</c> is <c>/Crypt</c>; none
    ///     for a <c>/Type /Metadata</c> stream when <see cref="EncryptMetadata"/> is false; <c>/EFF</c> for a
    ///     <c>/Type /EmbeddedFile</c> stream; otherwise <c>/StmF</c>. The <c>/Crypt</c> filter stays in
    ///     <c>/Filter</c>; the stream filters pass it through.
    /// </remarks>
    /// <param name="id">The identifier of the stream object.</param>
    /// <param name="dictionary">The stream dictionary; must not be null.</param>
    /// <param name="data">The encrypted stream data.</param>
    /// <returns>The decrypted data; <paramref name="data"/> itself when no cipher applies.</returns>
    /// <exception cref="ArgumentNullException">Thrown when <paramref name="dictionary"/> is null.</exception>
    /// <exception cref="InvalidOperationException">
    ///     Thrown when the crypt filter entries are indirect references and no resolver was given.
    /// </exception>
    /// <exception cref="PdfFormatException">Thrown when the stream names a crypt filter that is not defined.</exception>
    /// <exception cref="PdfUnsupportedFeatureException">
    ///     Thrown when the named crypt filter uses a method PdfKit does not support.
    /// </exception>
    public ReadOnlyMemory<byte> DecryptStreamData(PdfObjectId id, PdfDictionary dictionary, ReadOnlyMemory<byte> data)
    {
        ArgumentNullException.ThrowIfNull(dictionary);

        var method = SelectStreamMethod(dictionary);
        return method == CryptFilterMethod.None ? data : Decrypt(method, id, data.Span);
    }

    /// <summary>
    ///     Encrypts the bytes of one string of an indirect object that is being written.
    /// </summary>
    /// <remarks>
    ///     The writing counterpart of <see cref="DecryptString"/>: the same per-object key, and for AES a new random
    ///     16-byte initialization vector in front of the PKCS #7 padded ciphertext.
    /// </remarks>
    /// <param name="id">The identifier of the indirect object as it is written, which selects the per-object key.</param>
    /// <param name="data">The plain bytes.</param>
    /// <returns>A new array holding the encrypted bytes (a copy when strings are not encrypted).</returns>
    public byte[] EncryptString(PdfObjectId id, ReadOnlySpan<byte> data) => Encrypt(StringMethod, id, data);

    /// <summary>
    ///     Encrypts the data of one stream of an indirect object that is being written, using the crypt filter of its
    ///     type.
    /// </summary>
    /// <remarks>
    ///     The writing counterpart of <see cref="DecryptStreamData"/>. A writer does not keep the crypt filters of the
    ///     stream it writes, so the cipher follows from the type alone: none for a cross-reference stream and for a
    ///     metadata stream when <see cref="EncryptMetadata"/> is false, <c>/EFF</c> for an embedded file, and
    ///     <c>/StmF</c> otherwise. The data is the stream data as it is written (after compression).
    /// </remarks>
    /// <param name="id">The identifier of the stream object as it is written.</param>
    /// <param name="dictionary">The stream dictionary; must not be null.</param>
    /// <param name="data">The stream data as it is written.</param>
    /// <returns>The encrypted data; <paramref name="data"/> itself when no cipher applies.</returns>
    /// <exception cref="ArgumentNullException">Thrown when <paramref name="dictionary"/> is null.</exception>
    /// <exception cref="InvalidOperationException">Thrown when <c>/Type</c> is an indirect reference and no resolver was given.</exception>
    public ReadOnlyMemory<byte> EncryptStreamData(PdfObjectId id, PdfDictionary dictionary, ReadOnlyMemory<byte> data)
    {
        ArgumentNullException.ThrowIfNull(dictionary);

        var method = SelectDefaultStreamMethod(dictionary);
        return method == CryptFilterMethod.None ? data : Encrypt(method, id, data.Span);
    }

    /// <summary>
    ///     Determines whether a stream is a metadata stream that this document leaves in the clear, which a writer
    ///     marks with the <c>/Identity</c> crypt filter.
    /// </summary>
    /// <param name="dictionary">The stream dictionary; must not be null.</param>
    /// <returns><see langword="true"/> for a <c>/Type /Metadata</c> stream when <see cref="EncryptMetadata"/> is false.</returns>
    /// <exception cref="ArgumentNullException">Thrown when <paramref name="dictionary"/> is null.</exception>
    /// <exception cref="InvalidOperationException">Thrown when <c>/Type</c> is an indirect reference and no resolver was given.</exception>
    public bool IsMetadataLeftInClear(PdfDictionary dictionary)
    {
        ArgumentNullException.ThrowIfNull(dictionary);
        return !EncryptMetadata && IsMetadataStream(dictionary, _resolver);
    }

    /// <summary>
    ///     Determines whether a stream dictionary describes an XMP metadata stream (ISO 32000-2 §14.3.2):
    ///     <c>/Type</c> is <c>/Metadata</c> and <c>/Subtype</c>, when present, is <c>/XML</c>. Either entry may be an
    ///     indirect reference, which is followed through the resolver.
    /// </summary>
    /// <remarks>
    ///     The single rule for "is a metadata stream", shared by the writer (which does not compress it and leaves it
    ///     in the clear when the metadata is not encrypted) and the handler, so that both always agree. An entry that is
    ///     a reference which cannot be followed because there is no resolver does not match.
    /// </remarks>
    /// <param name="dictionary">The stream dictionary; must not be null.</param>
    /// <param name="resolver">The resolver for indirect entries; may be null.</param>
    /// <returns><see langword="true"/> for a metadata stream; otherwise, <see langword="false"/>.</returns>
    /// <exception cref="ArgumentNullException">Thrown when <paramref name="dictionary"/> is null.</exception>
    public static bool IsMetadataStream(PdfDictionary dictionary, IPdfObjectResolver? resolver)
    {
        ArgumentNullException.ThrowIfNull(dictionary);

        var type = dictionary.Get(PdfNames.Type);
        var subtype = dictionary.Get(PdfNames.Subtype);
        if (resolver is null && (type is PdfReference || subtype is PdfReference))
        {
            return false;
        }

        return Resolve(type, resolver) is PdfName actualType && actualType == PdfNames.Metadata &&
               (subtype is null || Resolve(subtype, resolver) is PdfName { Value: "XML" });
    }

    /// <summary>
    ///     Decrypts one value of an object, recursing into arrays, dictionaries, and streams.
    /// </summary>
    /// <param name="id">The identifier of the indirect object.</param>
    /// <param name="value">The value.</param>
    /// <param name="depth">The current nesting depth.</param>
    /// <returns>The decrypted value.</returns>
    /// <exception cref="PdfFormatException">
    ///     Thrown when the nesting is too deep for the limit or (as a refusal) for the stack space left on the
    ///     calling thread.
    /// </exception>
    private PdfObject DecryptValue(PdfObjectId id, PdfObject value, int depth)
    {
        // Bound the walk: parsed objects are never this deep, so deeper structures are cyclic or hostile
        if (depth > MaxNestingDepth)
        {
            throw new PdfFormatException("The object is nested too deeply to decrypt.") { Code = PdfErrorCodes.LimitNestingDepth };
        }

        PdfFormatException.EnsureSufficientStack();

        switch (value)
        {
            case PdfString text when StringMethod != CryptFilterMethod.None:
                return new PdfString(DecryptString(id, text.Bytes.Span), text.Format);

            case PdfArray array:
                for (var i = 0; i < array.Count; i++)
                {
                    array[i] = DecryptValue(id, array[i], depth + 1);
                }

                return array;

            case PdfDictionary dictionary:
                DecryptDictionary(id, dictionary, depth);
                return dictionary;

            case PdfStream stream:
                return DecryptStream(id, stream, depth);

            default:
                // Names, numbers, booleans, null, references, and unencrypted strings carry nothing to decrypt
                return value;
        }
    }

    /// <summary>
    ///     Decrypts the strings of a dictionary in place, leaving a signature's <c>/Contents</c> in the clear.
    /// </summary>
    /// <param name="id">The identifier of the indirect object.</param>
    /// <param name="dictionary">The dictionary.</param>
    /// <param name="depth">The nesting depth of the dictionary.</param>
    private void DecryptDictionary(PdfObjectId id, PdfDictionary dictionary, int depth)
    {
        var isSignature = IsSignatureDictionary(dictionary);
        foreach (var key in dictionary.Keys.ToList())
        {
            // Only a direct /Contents string is exempt: a signature's value is the one string never encrypted
            if (isSignature && key == PdfNames.Contents && dictionary[key] is PdfString)
            {
                continue;
            }

            dictionary[key] = DecryptValue(id, dictionary[key], depth + 1);
        }
    }

    /// <summary>
    ///     Decrypts a stream's dictionary strings and data, leaving a cross-reference stream untouched.
    /// </summary>
    /// <param name="id">The identifier of the stream object.</param>
    /// <param name="stream">The stream.</param>
    /// <param name="depth">The nesting depth of the stream.</param>
    /// <returns>The stream itself when its data stays in the clear; otherwise a new stream.</returns>
    private PdfStream DecryptStream(PdfObjectId id, PdfStream stream, int depth)
    {
        // Cross-reference streams, dictionary included, are never encrypted
        if (IsType(stream.Dictionary, PdfNames.XRef))
        {
            return stream;
        }

        DecryptDictionary(id, stream.Dictionary, depth);
        var method = SelectStreamMethod(stream.Dictionary);
        return method == CryptFilterMethod.None
            ? stream
            : new PdfStream(stream.Dictionary, Decrypt(method, id, stream.EncodedData.Span));
    }

    /// <summary>
    ///     Chooses the cipher for a stream's data from its dictionary (see <see cref="DecryptStreamData"/>).
    /// </summary>
    /// <param name="dictionary">The stream dictionary.</param>
    /// <returns>The cipher to apply.</returns>
    private CryptFilterMethod SelectStreamMethod(PdfDictionary dictionary)
    {
        // A cross-reference stream is in the clear
        if (IsType(dictionary, PdfNames.XRef))
        {
            return CryptFilterMethod.None;
        }

        // An explicit /Crypt filter selects the named crypt filter for this stream
        if (TryGetCryptFilterName(dictionary, out var filterName))
        {
            return LookUpCryptFilter(filterName);
        }

        return SelectDefaultStreamMethod(dictionary);
    }

    /// <summary>
    ///     Chooses the cipher for a stream's data from its type alone, ignoring any <c>/Crypt</c> filter.
    /// </summary>
    /// <remarks>
    ///     The rule of a writer, which never keeps the crypt filters of the stream it writes (it adds its own
    ///     identity filter to a metadata stream it leaves in the clear), and the fallback of a reader.
    /// </remarks>
    /// <param name="dictionary">The stream dictionary.</param>
    /// <returns>The cipher to apply.</returns>
    private CryptFilterMethod SelectDefaultStreamMethod(PdfDictionary dictionary)
    {
        // A cross-reference stream is in the clear; metadata may be too; embedded files have their own filter
        if (IsType(dictionary, PdfNames.XRef) || (!EncryptMetadata && IsMetadataStream(dictionary, _resolver)))
        {
            return CryptFilterMethod.None;
        }

        return IsType(dictionary, EmbeddedFileName) ? EmbeddedFileMethod : StreamMethod;
    }

    /// <summary>
    ///     Finds the crypt filter a stream names through a leading <c>/Crypt</c> filter.
    /// </summary>
    /// <param name="dictionary">The stream dictionary.</param>
    /// <param name="name">The named crypt filter (default <c>/Identity</c>) when the method returns true.</param>
    /// <returns>True when the first filter of the stream is <c>/Crypt</c>.</returns>
    private bool TryGetCryptFilterName(PdfDictionary dictionary, out PdfName name)
    {
        name = IdentityName;

        // The /Crypt filter must be the first filter, given alone or as the first array element
        var filter = Resolve(dictionary.Get(PdfNames.Filter), _resolver);
        var first = filter is PdfArray filters && filters.Count > 0 ? Resolve(filters[0], _resolver) : filter;
        if (first is not PdfName firstName || firstName != CryptName)
        {
            return false;
        }

        // Its parameters are the decode parameter dictionary, alone or the first array element
        var parameters = Resolve(dictionary.Get(PdfNames.DecodeParms), _resolver);
        var firstParameters = parameters is PdfArray list && list.Count > 0 ? Resolve(list[0], _resolver) : parameters;
        if (firstParameters is PdfDictionary cryptParameters &&
            Resolve(cryptParameters.Get(NameKey), _resolver) is PdfName namedFilter)
        {
            name = namedFilter;
        }

        return true;
    }

    /// <summary>
    ///     Looks up the method of a crypt filter named by a stream.
    /// </summary>
    /// <param name="name">The crypt filter name.</param>
    /// <returns>The method of the filter.</returns>
    /// <exception cref="PdfFormatException">Thrown when the filter is not defined.</exception>
    private CryptFilterMethod LookUpCryptFilter(PdfName name)
    {
        if (name == IdentityName)
        {
            return CryptFilterMethod.None;
        }

        // Version 1 and 2 documents have no crypt filters; a /Crypt filter there uses the default cipher
        if (Version < 4)
        {
            return StreamMethod;
        }

        return _cryptFilters.TryGetValue(name, out var method)
            ? method
            : throw new PdfFormatException($"The stream names the crypt filter {name}, which /CF does not define.") { Code = PdfErrorCodes.EncryptionInvalid };
    }

    /// <summary>
    ///     Decrypts bytes with a cipher, deriving the per-object key where the cipher needs one.
    /// </summary>
    /// <param name="method">The cipher.</param>
    /// <param name="id">The identifier of the object that holds the bytes.</param>
    /// <param name="data">The encrypted bytes.</param>
    /// <returns>A new array holding the decrypted bytes.</returns>
    private byte[] Decrypt(CryptFilterMethod method, PdfObjectId id, ReadOnlySpan<byte> data) => method switch
    {
        CryptFilterMethod.None => data.ToArray(),
        _ when IsAuthenticationDeferred => throw CreateDeferredException(),
        CryptFilterMethod.Rc4 => Rc4.Transform(StandardKeyDerivation.ComputeObjectKey(_fileKey, id, aes: false), data),
        CryptFilterMethod.AesV2 => DecryptAes(StandardKeyDerivation.ComputeObjectKey(_fileKey, id, aes: true), data),
        CryptFilterMethod.AesV3 => DecryptAes(_fileKey, data),
        _ => data.ToArray(),
    };

    /// <summary>
    ///     Encrypts bytes with a cipher, deriving the per-object key where the cipher needs one.
    /// </summary>
    /// <param name="method">The cipher.</param>
    /// <param name="id">The identifier of the object that holds the bytes.</param>
    /// <param name="data">The plain bytes.</param>
    /// <returns>A new array holding the encrypted bytes; for AES the initialization vector comes first.</returns>
    private byte[] Encrypt(CryptFilterMethod method, PdfObjectId id, ReadOnlySpan<byte> data) => method switch
    {
        CryptFilterMethod.None => data.ToArray(),
        _ when IsAuthenticationDeferred => throw CreateDeferredException(),
        CryptFilterMethod.Rc4 => Rc4.Transform(StandardKeyDerivation.ComputeObjectKey(_fileKey, id, aes: false), data),
        CryptFilterMethod.AesV2 => EncryptAes(StandardKeyDerivation.ComputeObjectKey(_fileKey, id, aes: true), data),
        CryptFilterMethod.AesV3 => EncryptAes(_fileKey, data),
        _ => data.ToArray(),
    };

    /// <summary>
    ///     Creates the exception for data that needs the key of a document that was opened without a password.
    /// </summary>
    /// <returns>A password exception with the code <see cref="PdfErrorCodes.EncryptionPasswordRequired"/>.</returns>
    private PdfPasswordException CreateDeferredException() =>
        new("The embedded file is encrypted and the document was opened without a password; its contents need the password.")
        {
            Code = PdfErrorCodes.EncryptionPasswordRequired,
            Filter = Info.Filter,
            SubFilter = Info.SubFilter,
            Version = Info.Version,
            Revision = Info.Revision,
        };

    /// <summary>
    ///     Encrypts data with AES in CBC mode and PKCS #7 padding, with a new random initialization vector in front.
    /// </summary>
    /// <param name="key">The AES key (16 or 32 bytes).</param>
    /// <param name="data">The plain bytes.</param>
    /// <returns>The 16-byte initialization vector followed by the encrypted blocks.</returns>
    private static byte[] EncryptAes(byte[] key, ReadOnlySpan<byte> data)
    {
        using var aes = Aes.Create();
        aes.Key = key;

        // A fresh initialization vector for every string and stream, as the standard requires
        var iv = RandomNumberGenerator.GetBytes(AesBlockLength);
        var encrypted = aes.EncryptCbc(data, iv, PaddingMode.PKCS7);
        var result = new byte[AesBlockLength + encrypted.Length];
        iv.CopyTo(result, 0);
        encrypted.CopyTo(result, AesBlockLength);
        return result;
    }

    /// <summary>
    ///     Decrypts AES-CBC data that starts with its 16-byte initialization vector, tolerating damage.
    /// </summary>
    /// <remarks>
    ///     Damaged data is decrypted as far as it goes, in line with the tolerance of the stream filters: data
    ///     shorter than the initialization vector yields nothing, a final partial block is ignored, and invalid
    ///     PKCS #7 padding is left in place rather than rejected.
    /// </remarks>
    /// <param name="key">The AES key (16 or 32 bytes).</param>
    /// <param name="data">The initialization vector followed by the encrypted blocks.</param>
    /// <returns>A new array holding the decrypted bytes without padding.</returns>
    private static byte[] DecryptAes(byte[] key, ReadOnlySpan<byte> data)
    {
        // Only whole blocks after the initialization vector can be decrypted
        var blocksLength = data.Length < AesBlockLength ? 0 : (data.Length - AesBlockLength) / AesBlockLength * AesBlockLength;
        if (blocksLength == 0)
        {
            return [];
        }

        using var aes = Aes.Create();
        aes.Key = key;
        var plain = aes.DecryptCbc(data.Slice(AesBlockLength, blocksLength), data[..AesBlockLength], PaddingMode.None);

        // Remove valid PKCS #7 padding: 1 to 16 bytes that each hold the padding length
        var padding = plain[^1];
        if (padding is < 1 or > AesBlockLength || plain.AsSpan(plain.Length - padding).ContainsAnyExcept(padding))
        {
            return plain;
        }

        return plain[..^padding];
    }

    /// <summary>
    ///     Determines the public credential from the authentication result.
    /// </summary>
    /// <param name="isOwner">True when the password was the owner password.</param>
    /// <param name="isPasswordEmpty">True when the password that was tried was null or empty.</param>
    /// <returns>The credential that opened the document.</returns>
    private static PdfEncryptionCredential ToCredential(bool isOwner, bool isPasswordEmpty)
    {
        if (isOwner)
        {
            return PdfEncryptionCredential.OwnerPassword;
        }

        return isPasswordEmpty ? PdfEncryptionCredential.EmptyUserPassword : PdfEncryptionCredential.UserPassword;
    }

    /// <summary>
    ///     Converts an internal crypt filter method to the public one.
    /// </summary>
    /// <param name="method">The internal method.</param>
    /// <returns>The public method.</returns>
    private static PdfCryptMethod ToPublicMethod(CryptFilterMethod method) =>
        method switch
        {
            CryptFilterMethod.Rc4 => PdfCryptMethod.Rc4,
            CryptFilterMethod.AesV2 => PdfCryptMethod.AesV2,
            CryptFilterMethod.AesV3 => PdfCryptMethod.AesV3,
            _ => PdfCryptMethod.None,
        };

    /// <summary>
    ///     Authenticates a password for revisions 2 to 4 and derives the file encryption key.
    /// </summary>
    /// <param name="settings">The parsed encryption dictionary.</param>
    /// <param name="documentId">The first element of the trailer <c>/ID</c>.</param>
    /// <param name="password">The password; null for the empty password.</param>
    /// <returns>The file key and whether the password was the owner password.</returns>
    /// <exception cref="PdfPasswordException">Thrown when the password is neither the owner nor the user password.</exception>
    private static (byte[] FileKey, bool IsOwner) AuthenticateLegacy(
        EncryptionSettings settings,
        ReadOnlySpan<byte> documentId,
        string? password)
    {
        // Revisions 2 to 4 take the password in PDFDocEncoding
        if (!StandardKeyDerivation.TryEncodeLegacyPassword(password, out var encoded))
        {
            throw new PdfPasswordException(
                "The password contains characters that PDFDocEncoding cannot represent, so it cannot be the " +
                "password of this document.")
            {
                Code = PdfErrorCodes.EncryptionPasswordIncorrect,
                Filter = settings.Filter,
                SubFilter = settings.SubFilter,
                Version = settings.Version,
                Revision = settings.Revision,
            };
        }

        var padded = StandardKeyDerivation.PadPassword(encoded);
        var owner = settings.Owner.AsSpan(0, StandardKeyDerivation.PaddedPasswordLength);

        // Algorithm 7: as the owner password, decrypt /O to recover the user password and check that
        var recovered = StandardKeyDerivation.RecoverUserPassword(padded, owner, settings.KeyLength, settings.Revision);
        var ownerKey = ComputeLegacyFileKey(settings, recovered, documentId);
        if (StandardKeyDerivation.IsUserPasswordKey(ownerKey, settings.User, documentId, settings.Revision))
        {
            return (ownerKey, true);
        }

        // Algorithm 6: as the user password, derive the key and check it against /U
        var userKey = ComputeLegacyFileKey(settings, padded, documentId);
        if (StandardKeyDerivation.IsUserPasswordKey(userKey, settings.User, documentId, settings.Revision))
        {
            return (userKey, false);
        }

        throw CreatePasswordException(settings, password);
    }

    /// <summary>
    ///     Computes a candidate file key of revisions 2 to 4 from a padded password.
    /// </summary>
    /// <param name="settings">The parsed encryption dictionary.</param>
    /// <param name="paddedPassword">The 32-byte padded user password.</param>
    /// <param name="documentId">The first element of the trailer <c>/ID</c>.</param>
    /// <returns>The candidate file key.</returns>
    private static byte[] ComputeLegacyFileKey(
        EncryptionSettings settings,
        ReadOnlySpan<byte> paddedPassword,
        ReadOnlySpan<byte> documentId) =>
        StandardKeyDerivation.ComputeFileKey(
            paddedPassword,
            settings.Owner.AsSpan(0, StandardKeyDerivation.PaddedPasswordLength),
            settings.Permissions,
            documentId,
            settings.KeyLength,
            settings.Revision,
            settings.EncryptMetadata);

    /// <summary>
    ///     Authenticates a password for revisions 5 and 6 and derives the file encryption key.
    /// </summary>
    /// <param name="settings">The parsed encryption dictionary.</param>
    /// <param name="password">The password; null for the empty password.</param>
    /// <returns>The file key and whether the password was the owner password.</returns>
    /// <exception cref="PdfPasswordException">Thrown when the password is neither the owner nor the user password.</exception>
    private static (byte[] FileKey, bool IsOwner) AuthenticateUnicode(EncryptionSettings settings, string? password)
    {
        var encoded = StandardKeyDerivation.EncodeUnicodePassword(password);
        var user = settings.User.AsSpan(0, StandardKeyDerivation.UnicodeValueLength);

        // Algorithm 2.A tests the owner password first, then the user password; a document whose /O or /OE is
        // absent or too short has no usable owner path (only the user path is needed to open it)
        if (settings.Owner.Length >= StandardKeyDerivation.UnicodeValueLength &&
            settings.OwnerEncryptedKey.Length >= StandardKeyDerivation.Aes256KeyLength)
        {
            var owner = settings.Owner.AsSpan(0, StandardKeyDerivation.UnicodeValueLength);
            var ownerKey = StandardKeyDerivation.TryComputeFileKeyFromOwnerPassword(
                encoded, owner, settings.OwnerEncryptedKey.AsSpan(0, StandardKeyDerivation.Aes256KeyLength), user, settings.Revision);
            if (ownerKey is not null)
            {
                return (ownerKey, true);
            }
        }
        var userKey = StandardKeyDerivation.TryComputeFileKeyFromUserPassword(
            encoded, user, settings.UserEncryptedKey.AsSpan(0, StandardKeyDerivation.Aes256KeyLength), settings.Revision);
        return userKey is not null ? (userKey, false) : throw CreatePasswordException(settings, password);
    }

    /// <summary>
    ///     Creates the exception for a password that does not open the document, without revealing it.
    /// </summary>
    /// <param name="settings">The parsed encryption dictionary, whose scheme the exception reports.</param>
    /// <param name="password">The password that was tried.</param>
    /// <returns>The exception to throw.</returns>
    private static PdfPasswordException CreatePasswordException(EncryptionSettings settings, string? password) =>
        string.IsNullOrEmpty(password)
            ? new("The document is encrypted and requires a password.")
            {
                Code = PdfErrorCodes.EncryptionPasswordRequired,
                Filter = settings.Filter,
                SubFilter = settings.SubFilter,
                Version = settings.Version,
                Revision = settings.Revision,
            }
            : new("The password is neither the owner password nor the user password of the document.")
            {
                Code = PdfErrorCodes.EncryptionPasswordIncorrect,
                Filter = settings.Filter,
                SubFilter = settings.SubFilter,
                Version = settings.Version,
                Revision = settings.Revision,
            };

    /// <summary>
    ///     Reads the first element of the trailer <c>/ID</c>, tolerating its absence.
    /// </summary>
    /// <param name="trailer">The trailer dictionary.</param>
    /// <param name="resolver">The resolver for indirect references; may be null.</param>
    /// <returns>The identifier bytes, or empty when there is no usable identifier.</returns>
    private static byte[] GetDocumentId(PdfDictionary trailer, IPdfObjectResolver? resolver)
    {
        if (Resolve(trailer.Get(PdfNames.ID), resolver) is PdfArray { Count: > 0 } ids &&
            Resolve(ids[0], resolver) is PdfString first)
        {
            return first.Bytes.ToArray();
        }

        return [];
    }

    /// <summary>
    ///     Tests whether a dictionary has a given <c>/Type</c>.
    /// </summary>
    /// <param name="dictionary">The dictionary.</param>
    /// <param name="type">The type name.</param>
    /// <returns>True when <c>/Type</c> is that name.</returns>
    private bool IsType(PdfDictionary dictionary, PdfName type) =>
        Resolve(dictionary.Get(PdfNames.Type), _resolver) is PdfName actual && actual == type;

    /// <summary>
    ///     Tests whether a dictionary is a signature dictionary, whose <c>/Contents</c> is never encrypted.
    /// </summary>
    /// <remarks>
    ///     <para>
    ///         <c>/Type</c> is optional in signature dictionaries, so a direct <c>/Contents</c> string together
    ///         with a <c>/ByteRange</c> array also identifies one. <c>/ByteRange</c> may be an indirect reference,
    ///         so it is resolved through the resolver.
    ///     </para>
    ///     <para>
    ///         The direct <c>/Contents</c> string is tested first: only that entry is ever left in the clear (an
    ///         indirect <c>/Contents</c> is a reference, which decryption leaves alone either way), and testing it
    ///         first keeps ordinary dictionaries with an indirect <c>/Contents</c>, such as every page, from
    ///         loading another object.
    ///     </para>
    /// </remarks>
    /// <param name="dictionary">The dictionary.</param>
    /// <returns>True for a signature or document time-stamp dictionary.</returns>
    /// <exception cref="InvalidOperationException">
    ///     Thrown when <c>/Type</c> or the needed <c>/ByteRange</c> is an indirect reference and no resolver was
    ///     given.
    /// </exception>
    public bool IsSignatureDictionary(PdfDictionary dictionary) =>
        IsType(dictionary, SigName) ||
        IsType(dictionary, DocTimeStampName) ||
        (dictionary.Get(PdfNames.Contents) is PdfString &&
         Resolve(dictionary.Get(ByteRangeKey), _resolver) is PdfArray);

    /// <summary>
    ///     Follows an indirect reference through a resolver.
    /// </summary>
    /// <param name="value">The value; may be null.</param>
    /// <param name="resolver">The resolver; may be null.</param>
    /// <returns>The referenced object, or the value itself when it is not a reference.</returns>
    /// <exception cref="InvalidOperationException">Thrown when the value is a reference and there is no resolver.</exception>
    private static PdfObject? Resolve(PdfObject? value, IPdfObjectResolver? resolver)
    {
        if (value is not PdfReference reference)
        {
            return value;
        }

        return resolver is not null
            ? resolver.Resolve(reference)
            : throw new InvalidOperationException(
                $"The encryption entries refer to object {reference.Id}, but no resolver was given.");
    }

    /// <summary>
    ///     The validated contents of an encryption dictionary.
    /// </summary>
    /// <param name="Filter">The security handler name (<c>/Filter</c>), without the slash.</param>
    /// <param name="SubFilter">The <c>/SubFilter</c> name, without the slash; null when absent.</param>
    /// <param name="Version">The algorithm version (<c>/V</c>).</param>
    /// <param name="Revision">The revision (<c>/R</c>).</param>
    /// <param name="KeyLength">The file key length in bytes.</param>
    /// <param name="Owner">
    ///     The <c>/O</c> value, at least as long as the revision needs; for revisions 5 and 6, empty when missing or
    ///     too short (there is then no owner password path).
    /// </param>
    /// <param name="User">The <c>/U</c> value, at least as long as the revision needs.</param>
    /// <param name="OwnerEncryptedKey">
    ///     The <c>/OE</c> value for revisions 5 and 6, empty when missing or too short; otherwise empty.
    /// </param>
    /// <param name="UserEncryptedKey">The <c>/UE</c> value for revisions 5 and 6; otherwise empty.</param>
    /// <param name="Permissions">The <c>/P</c> value as a signed 32-bit value.</param>
    /// <param name="EncryptMetadata">Whether metadata streams are encrypted.</param>
    /// <param name="StringMethod">The cipher for strings.</param>
    /// <param name="StreamMethod">The default cipher for streams.</param>
    /// <param name="EmbeddedFileMethod">The cipher for embedded file streams.</param>
    /// <param name="CryptFilters">The crypt filters by name.</param>
    /// <param name="EmbeddedFileAuthEvent">
    ///     The <c>/AuthEvent</c> of the crypt filter that <c>/EFF</c> selects (<c>DocOpen</c> or <c>EFOpen</c>);
    ///     <c>DocOpen</c> when the filter names none, there is no <c>/EFF</c>, or the version has no crypt filters.
    /// </param>
    private sealed record EncryptionSettings(
        string Filter,
        string? SubFilter,
        int Version,
        int Revision,
        int KeyLength,
        byte[] Owner,
        byte[] User,
        byte[] OwnerEncryptedKey,
        byte[] UserEncryptedKey,
        int Permissions,
        bool EncryptMetadata,
        CryptFilterMethod StringMethod,
        CryptFilterMethod StreamMethod,
        CryptFilterMethod EmbeddedFileMethod,
        Dictionary<PdfName, CryptFilterMethod> CryptFilters,
        string EmbeddedFileAuthEvent)
    {
        /// <summary>
        ///     Reads and validates an encryption dictionary.
        /// </summary>
        /// <param name="dictionary">The encryption dictionary.</param>
        /// <param name="resolver">The resolver for indirect references; may be null.</param>
        /// <returns>The validated settings.</returns>
        /// <exception cref="PdfFormatException">Thrown when a required entry is missing or malformed.</exception>
        /// <exception cref="PdfUnsupportedFeatureException">Thrown for an unsupported handler, version, revision, or method.</exception>
        public static EncryptionSettings Read(PdfDictionary dictionary, IPdfObjectResolver? resolver)
        {
            // Only the Standard security handler is supported; public-key handlers need certificates
            var filter = Resolve(dictionary.Get(PdfNames.Filter), resolver) as PdfName
                ?? throw new PdfFormatException("The encryption dictionary has no /Filter name.") { Code = PdfErrorCodes.EncryptionInvalid };
            if (filter != StandardName)
            {
                throw new PdfUnsupportedFeatureException(
                    $"The document uses the security handler {filter}; only /Standard is supported.")
                {
                    Code = PdfErrorCodes.EncryptionUnsupportedHandler,
                    Feature = filter.Value,
                };
            }

            var subFilter = (Resolve(dictionary.Get(SubFilterKey), resolver) as PdfName)?.Value;

            // /V selects the algorithm (absent means the undocumented version 0) and /R the revision
            var version = GetInt32(dictionary, VKey, resolver) ?? 0;
            var revision = GetInt32(dictionary, RKey, resolver)
                ?? throw new PdfFormatException("The encryption dictionary has no /R revision.") { Code = PdfErrorCodes.EncryptionInvalid };
            ValidateVersionAndRevision(version, revision);

            // The password values, the permissions, and the metadata flag (meaningful from version 4)
            var isUnicode = revision >= 5;
            var owner = isUnicode
                ? GetOptionalBytes(dictionary, OKey, resolver, StandardKeyDerivation.UnicodeValueLength)
                : GetBytes(dictionary, OKey, resolver, StandardKeyDerivation.PaddedPasswordLength);
            var user = GetBytes(dictionary, UKey, resolver, isUnicode ? StandardKeyDerivation.UnicodeValueLength : RequiredLegacyUserLength(revision));
            var ownerEncryptedKey = isUnicode ? GetOptionalBytes(dictionary, OEKey, resolver, StandardKeyDerivation.Aes256KeyLength) : [];
            var userEncryptedKey = isUnicode ? GetBytes(dictionary, UEKey, resolver, StandardKeyDerivation.Aes256KeyLength) : [];
            var permissions = GetPermissions(dictionary, resolver);
            var encryptMetadata = version < 4 || Resolve(dictionary.Get(EncryptMetadataKey), resolver) is not PdfBoolean { Value: false };

            // Versions 1 and 2 encrypt everything with RC4; versions 4 and 5 use named crypt filters
            if (version < 4)
            {
                return new EncryptionSettings(
                    filter.Value, subFilter, version, revision, GetLegacyKeyLength(dictionary, resolver, version, revision), owner, user,
                    ownerEncryptedKey, userEncryptedKey, permissions, encryptMetadata,
                    CryptFilterMethod.Rc4, CryptFilterMethod.Rc4, CryptFilterMethod.Rc4, [], DocumentOpenEvent);
            }

            var filters = ReadCryptFilters(dictionary, resolver, version);
            var stringMethod = SelectFilter(dictionary, StrFKey, filters, resolver, CryptFilterMethod.None);
            var streamMethod = SelectFilter(dictionary, StmFKey, filters, resolver, CryptFilterMethod.None);
            var embeddedFileMethod = SelectFilter(dictionary, EffKey, filters, resolver, streamMethod);
            var keyLength = version == 5
                ? StandardKeyDerivation.Aes256KeyLength
                : GetVersion4KeyLength(dictionary, resolver, revision, stringMethod, streamMethod, embeddedFileMethod);

            return new EncryptionSettings(
                filter.Value, subFilter, version, revision, keyLength, owner, user, ownerEncryptedKey, userEncryptedKey, permissions,
                encryptMetadata, stringMethod, streamMethod, embeddedFileMethod, filters, ReadEmbeddedFileAuthEvent(dictionary, resolver));
        }

        /// <summary>
        ///     Reads the <c>/AuthEvent</c> of the crypt filter that <c>/EFF</c> selects.
        /// </summary>
        /// <param name="dictionary">The encryption dictionary.</param>
        /// <param name="resolver">The resolver; may be null.</param>
        /// <returns>
        ///     The event name (<c>DocOpen</c> or <c>EFOpen</c>); <c>DocOpen</c>, the default of ISO 32000-2 §7.6.5, when
        ///     there is no <c>/EFF</c>, it names <c>/Identity</c> or a filter that <c>/CF</c> does not define, or the
        ///     filter has no <c>/AuthEvent</c>.
        /// </returns>
        private static string ReadEmbeddedFileAuthEvent(PdfDictionary dictionary, IPdfObjectResolver? resolver) =>
            Resolve(dictionary.Get(EffKey), resolver) is PdfName name &&
            name != IdentityName &&
            Resolve(dictionary.Get(CFKey), resolver) is PdfDictionary filters &&
            Resolve(filters.Get(name), resolver) is PdfDictionary definition &&
            Resolve(definition.Get(AuthEventKey), resolver) is PdfName authEvent
                ? authEvent.Value
                : DocumentOpenEvent;

        /// <summary>
        ///     Checks that the algorithm version and the revision are a supported combination.
        /// </summary>
        /// <param name="version">The algorithm version.</param>
        /// <param name="revision">The revision.</param>
        /// <exception cref="PdfUnsupportedFeatureException">Thrown for an unsupported combination.</exception>
        private static void ValidateVersionAndRevision(int version, int revision)
        {
            var supported = version switch
            {
                1 or 2 or 4 => revision is >= 2 and <= 4,
                5 => revision is 5 or 6,
                _ => false,
            };

            if (!supported)
            {
                throw new PdfUnsupportedFeatureException(
                    $"The Standard security handler with /V {version} and /R {revision} is not supported.")
                {
                    Code = PdfErrorCodes.EncryptionUnsupportedVersion,
                    Feature = $"V{version}R{revision}",
                };
            }
        }

        /// <summary>
        ///     Gives the number of <c>/U</c> bytes revisions 2 to 4 need.
        /// </summary>
        /// <param name="revision">The revision.</param>
        /// <returns>32 for revision 2; 16 for revisions 3 and 4.</returns>
        private static int RequiredLegacyUserLength(int revision) =>
            revision == 2 ? StandardKeyDerivation.PaddedPasswordLength : StandardKeyDerivation.UserValueCompareLength;

        /// <summary>
        ///     Determines the RC4 key length of versions 1 and 2.
        /// </summary>
        /// <param name="dictionary">The encryption dictionary.</param>
        /// <param name="resolver">The resolver; may be null.</param>
        /// <param name="version">The algorithm version.</param>
        /// <param name="revision">The revision.</param>
        /// <returns>The key length in bytes: 5 for version 1 or revision 2, otherwise <c>/Length</c> (default 40 bits).</returns>
        /// <exception cref="PdfFormatException">Thrown when <c>/Length</c> is not a multiple of 8 from 40 to 128.</exception>
        private static int GetLegacyKeyLength(PdfDictionary dictionary, IPdfObjectResolver? resolver, int version, int revision)
        {
            if (version == 1 || revision == 2)
            {
                return 5;
            }

            return ToKeyBytes(GetInteger(dictionary, PdfNames.Length, resolver) ?? 40);
        }

        /// <summary>
        ///     Determines the key length of version 4.
        /// </summary>
        /// <remarks>
        ///     AES-128 always uses a 16-byte key. For RC4 crypt filters the length comes from the <c>/Length</c>
        ///     of the stream filter (or string filter) definition, which writers give in bytes or in bits, then
        ///     from the dictionary's <c>/Length</c> in bits, and defaults to 128 bits; revision 2 always uses 5
        ///     bytes.
        /// </remarks>
        /// <param name="dictionary">The encryption dictionary.</param>
        /// <param name="resolver">The resolver; may be null.</param>
        /// <param name="revision">The revision.</param>
        /// <param name="methods">The methods of the selected string, stream, and embedded file filters.</param>
        /// <returns>The key length in bytes.</returns>
        /// <exception cref="PdfFormatException">Thrown when a length is out of range.</exception>
        private static int GetVersion4KeyLength(
            PdfDictionary dictionary,
            IPdfObjectResolver? resolver,
            int revision,
            params CryptFilterMethod[] methods)
        {
            if (methods.Contains(CryptFilterMethod.AesV2))
            {
                return 16;
            }

            if (revision == 2)
            {
                return 5;
            }

            // The /Length of the crypt filter that the streams or strings use, in bytes or bits
            foreach (var key in new[] { StmFKey, StrFKey })
            {
                if (Resolve(dictionary.Get(key), resolver) is PdfName name &&
                    Resolve(dictionary.Get(CFKey), resolver) is PdfDictionary filters &&
                    Resolve(filters.Get(name), resolver) is PdfDictionary definition &&
                    GetInteger(definition, PdfNames.Length, resolver) is { } length)
                {
                    return ToKeyBytes(length < 40 ? length * 8 : length);
                }
            }

            return ToKeyBytes(GetInteger(dictionary, PdfNames.Length, resolver) ?? 128);
        }

        /// <summary>
        ///     Converts a key length in bits to bytes, checking its range.
        /// </summary>
        /// <param name="bits">The key length in bits.</param>
        /// <returns>The key length in bytes.</returns>
        /// <exception cref="PdfFormatException">Thrown when the length is not a multiple of 8 from 40 to 128.</exception>
        private static int ToKeyBytes(long bits) =>
            bits is >= 40 and <= 128 && bits % 8 == 0
                ? (int)(bits / 8)
                : throw new PdfFormatException($"The encryption key length of {bits} bits is not a multiple of 8 from 40 to 128.") { Code = PdfErrorCodes.EncryptionInvalid };

        /// <summary>
        ///     Reads the crypt filter definitions of <c>/CF</c>.
        /// </summary>
        /// <param name="dictionary">The encryption dictionary.</param>
        /// <param name="resolver">The resolver; may be null.</param>
        /// <param name="version">The algorithm version, 4 or 5, which limits the methods.</param>
        /// <returns>The methods by filter name; <c>/Identity</c> is not included.</returns>
        /// <exception cref="PdfUnsupportedFeatureException">Thrown when a filter uses an unsupported method.</exception>
        private static Dictionary<PdfName, CryptFilterMethod> ReadCryptFilters(
            PdfDictionary dictionary,
            IPdfObjectResolver? resolver,
            int version)
        {
            var filters = new Dictionary<PdfName, CryptFilterMethod>();
            if (Resolve(dictionary.Get(CFKey), resolver) is not PdfDictionary definitions)
            {
                return filters;
            }

            foreach (var (name, value) in definitions)
            {
                // /Identity is predefined and cannot be redefined
                if (name == IdentityName || Resolve(value, resolver) is not PdfDictionary definition)
                {
                    continue;
                }

                var method = Resolve(definition.Get(CfmKey), resolver) is PdfName cfm ? cfm.Value : "None";
                filters[name] = (method, version) switch
                {
                    ("None", _) => CryptFilterMethod.None,
                    ("V2", 4) => CryptFilterMethod.Rc4,
                    ("AESV2", 4) => CryptFilterMethod.AesV2,
                    ("AESV3", 5) => CryptFilterMethod.AesV3,
                    _ => throw new PdfUnsupportedFeatureException(
                        $"The crypt filter {name} uses the method /{method}, which is not supported with /V {version}.")
                    {
                        Code = PdfErrorCodes.EncryptionUnsupportedMethod,
                        Feature = method,
                    },
                };
            }

            return filters;
        }

        /// <summary>
        ///     Resolves the crypt filter that a <c>/StmF</c>, <c>/StrF</c>, or <c>/EFF</c> entry selects.
        /// </summary>
        /// <param name="dictionary">The encryption dictionary.</param>
        /// <param name="key">The selecting key.</param>
        /// <param name="filters">The defined crypt filters.</param>
        /// <param name="resolver">The resolver; may be null.</param>
        /// <param name="defaultMethod">The method when the key is absent.</param>
        /// <returns>The method of the selected filter.</returns>
        /// <exception cref="PdfFormatException">Thrown when the key names a filter that is not defined.</exception>
        private static CryptFilterMethod SelectFilter(
            PdfDictionary dictionary,
            PdfName key,
            Dictionary<PdfName, CryptFilterMethod> filters,
            IPdfObjectResolver? resolver,
            CryptFilterMethod defaultMethod)
        {
            if (Resolve(dictionary.Get(key), resolver) is not PdfName name)
            {
                return defaultMethod;
            }

            if (name == IdentityName)
            {
                return CryptFilterMethod.None;
            }

            return filters.TryGetValue(name, out var method)
                ? method
                : throw new PdfFormatException($"The encryption dictionary selects the crypt filter {name}, which /CF does not define.") { Code = PdfErrorCodes.EncryptionInvalid };
        }

        /// <summary>
        ///     Reads an integer entry.
        /// </summary>
        /// <param name="dictionary">The dictionary.</param>
        /// <param name="key">The key.</param>
        /// <param name="resolver">The resolver; may be null.</param>
        /// <returns>The value, or null when the entry is absent; a real is accepted only when it is a whole number.</returns>
        /// <exception cref="PdfFormatException">
        ///     Thrown when the entry is present but not a number, or is a real with a fractional part or beyond the
        ///     64-bit range.
        /// </exception>
        private static long? GetInteger(PdfDictionary dictionary, PdfName key, IPdfObjectResolver? resolver) =>
            Resolve(dictionary.Get(key), resolver) switch
            {
                null => null,
                PdfInteger integer => integer.Value,
                PdfReal real when Math.Abs(real.Value) < long.MaxValue && double.IsInteger(real.Value) => (long)real.Value,
                PdfReal => throw new PdfFormatException($"The encryption dictionary entry {key} is not a whole number.") { Code = PdfErrorCodes.EncryptionInvalid },
                _ => throw new PdfFormatException($"The encryption dictionary entry {key} is not a number.") { Code = PdfErrorCodes.EncryptionInvalid },
            };

        /// <summary>
        ///     Reads an integer entry that must fit a 32-bit signed integer.
        /// </summary>
        /// <param name="dictionary">The dictionary.</param>
        /// <param name="key">The key.</param>
        /// <param name="resolver">The resolver; may be null.</param>
        /// <returns>The value, or null when the entry is absent.</returns>
        /// <exception cref="PdfFormatException">Thrown when the entry is malformed or out of range.</exception>
        private static int? GetInt32(PdfDictionary dictionary, PdfName key, IPdfObjectResolver? resolver) =>
            GetInteger(dictionary, key, resolver) switch
            {
                null => null,
                >= int.MinValue and <= int.MaxValue and var value => (int)value,
                _ => throw new PdfFormatException($"The encryption dictionary entry {key} is out of range.") { Code = PdfErrorCodes.EncryptionInvalid },
            };

        /// <summary>
        ///     Reads the <c>/P</c> permissions, accepted as a signed or an unsigned 32-bit value.
        /// </summary>
        /// <param name="dictionary">The encryption dictionary.</param>
        /// <param name="resolver">The resolver; may be null.</param>
        /// <returns>The 32 permission bits as a signed integer.</returns>
        /// <exception cref="PdfFormatException">Thrown when the entry is missing, malformed, or outside the 32-bit range.</exception>
        private static int GetPermissions(PdfDictionary dictionary, IPdfObjectResolver? resolver) =>
            GetInteger(dictionary, PKey, resolver) switch
            {
                null => throw new PdfFormatException("The encryption dictionary has no /P permissions.") { Code = PdfErrorCodes.EncryptionInvalid },
                >= int.MinValue and <= uint.MaxValue and var value => unchecked((int)value),
                _ => throw new PdfFormatException("The encryption dictionary /P permissions are outside the 32-bit range.") { Code = PdfErrorCodes.EncryptionInvalid },
            };

        /// <summary>
        ///     Reads a required string entry and checks its minimum length.
        /// </summary>
        /// <param name="dictionary">The dictionary.</param>
        /// <param name="key">The key.</param>
        /// <param name="resolver">The resolver; may be null.</param>
        /// <param name="minimumLength">The fewest bytes the algorithms need; longer values are accepted.</param>
        /// <returns>The string bytes.</returns>
        /// <exception cref="PdfFormatException">Thrown when the entry is missing, not a string, or too short.</exception>
        private static byte[] GetBytes(PdfDictionary dictionary, PdfName key, IPdfObjectResolver? resolver, int minimumLength)
        {
            var value = Resolve(dictionary.Get(key), resolver) as PdfString
                ?? throw new PdfFormatException($"The encryption dictionary has no {key} string.") { Code = PdfErrorCodes.EncryptionInvalid };
            return value.Bytes.Length >= minimumLength
                ? value.Bytes.ToArray()
                : throw new PdfFormatException(
                    $"The encryption dictionary entry {key} has {value.Bytes.Length} bytes; at least {minimumLength} are required.")
                {
                    Code = PdfErrorCodes.EncryptionInvalid,
                };
        }

        /// <summary>
        ///     Reads an optional string entry that only the owner password path of revisions 5 and 6 uses.
        /// </summary>
        /// <param name="dictionary">The encryption dictionary.</param>
        /// <param name="key">The entry name.</param>
        /// <param name="resolver">The resolver; may be null.</param>
        /// <param name="minimumLength">The length the owner path needs.</param>
        /// <returns>The bytes, or an empty array when the entry is missing, not a string, or shorter than needed.</returns>
        private static byte[] GetOptionalBytes(PdfDictionary dictionary, PdfName key, IPdfObjectResolver? resolver, int minimumLength) =>
            Resolve(dictionary.Get(key), resolver) is PdfString { Bytes.Length: var length } value && length >= minimumLength
                ? value.Bytes.ToArray()
                : [];
    }
}
