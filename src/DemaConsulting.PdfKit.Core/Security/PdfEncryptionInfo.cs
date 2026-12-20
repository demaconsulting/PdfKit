namespace DemaConsulting.PdfKit;

/// <summary>
///     The encryption details of an opened, encrypted document: the security handler and algorithm, the crypt
///     filters, the decoded permissions, and the credential that opened the document.
/// </summary>
/// <remarks>
///     <para>
///         The values come from the <c>/Encrypt</c> dictionary of the trailer (ISO 32000-2 §7.6.2 and §7.6.4) and
///         from the password authentication done when the document was opened; <see cref="PdfDocument.Encryption"/>
///         is <see langword="null"/> for a document that is not encrypted. The type reports what was found and
///         never exposes keys or password data. Permissions are reported and not enforced; applications decide
///         whether to honor them. <see cref="Credential"/> is <see cref="PdfEncryptionCredential.NotAuthenticated"/>
///         for a document that opened without a password because only its embedded files are encrypted, with a crypt
///         filter whose <c>/AuthEvent</c> is <c>/EFOpen</c> (ISO 32000-2 §7.6.5): its contents need the password.
///     </para>
///     <para>
///         Instances are immutable and thread-safe.
///     </para>
/// </remarks>
public sealed class PdfEncryptionInfo
{
    /// <summary>
    ///     The bits of <c>/P</c> that <see cref="PdfPermissions"/> has a flag for.
    /// </summary>
    private const int KnownPermissionBits =
        (int)(PdfPermissions.Print | PdfPermissions.Modify | PdfPermissions.Copy | PdfPermissions.Annotate |
              PdfPermissions.FillForms | PdfPermissions.AccessibilityExtract | PdfPermissions.Assemble |
              PdfPermissions.HighQualityPrint);

    /// <summary>
    ///     Initializes a new instance of the <see cref="PdfEncryptionInfo"/> class.
    /// </summary>
    /// <remarks>
    ///     The values read from the encryption dictionary arrive as one <see cref="Details"/> object, because passing
    ///     eleven positional values of similar types invites argument mix-ups.
    /// </remarks>
    /// <param name="details">The values read from the encryption dictionary; must not be null.</param>
    /// <param name="credential">The credential that opened the document.</param>
    /// <exception cref="ArgumentNullException">
    ///     Thrown when <paramref name="details"/> or its <see cref="Details.Filter"/> is null.
    /// </exception>
    internal PdfEncryptionInfo(Details details, PdfEncryptionCredential credential)
    {
        ArgumentNullException.ThrowIfNull(details);
        ArgumentNullException.ThrowIfNull(details.Filter);

        Filter = details.Filter;
        SubFilter = details.SubFilter;
        Version = details.Version;
        Revision = details.Revision;
        KeyLengthBits = details.KeyLengthBits;
        StringMethod = details.StringMethod;
        StreamMethod = details.StreamMethod;
        EmbeddedFileMethod = details.EmbeddedFileMethod;
        EncryptMetadata = details.EncryptMetadata;
        RawPermissions = details.RawPermissions;
        Permissions = (PdfPermissions)(details.RawPermissions & KnownPermissionBits);
        Credential = credential;
        Algorithm = SummarizeAlgorithm(details.StringMethod, details.StreamMethod, details.EmbeddedFileMethod);
    }

    /// <summary>
    ///     The values read from an encryption dictionary, which <see cref="PdfEncryptionInfo"/> reports.
    /// </summary>
    internal sealed class Details
    {
        /// <summary>
        ///     Gets the security handler name (<c>/Filter</c>), without the slash; must not be null.
        /// </summary>
        public required string Filter { get; init; }

        /// <summary>
        ///     Gets the <c>/SubFilter</c> name, without the slash; null when absent.
        /// </summary>
        public string? SubFilter { get; init; }

        /// <summary>
        ///     Gets the algorithm version (<c>/V</c>).
        /// </summary>
        public required int Version { get; init; }

        /// <summary>
        ///     Gets the security handler revision (<c>/R</c>).
        /// </summary>
        public required int Revision { get; init; }

        /// <summary>
        ///     Gets the file encryption key length in bits.
        /// </summary>
        public required int KeyLengthBits { get; init; }

        /// <summary>
        ///     Gets the cipher applied to strings.
        /// </summary>
        public required PdfCryptMethod StringMethod { get; init; }

        /// <summary>
        ///     Gets the cipher applied to streams by default.
        /// </summary>
        public required PdfCryptMethod StreamMethod { get; init; }

        /// <summary>
        ///     Gets the cipher applied to embedded file streams.
        /// </summary>
        public required PdfCryptMethod EmbeddedFileMethod { get; init; }

        /// <summary>
        ///     Gets a value indicating whether metadata streams are encrypted.
        /// </summary>
        public required bool EncryptMetadata { get; init; }

        /// <summary>
        ///     Gets the <c>/P</c> value as a signed 32-bit integer.
        /// </summary>
        public required int RawPermissions { get; init; }
    }

    /// <summary>
    ///     Gets the name of the security handler (<c>/Filter</c>), without the slash; always <c>Standard</c> for
    ///     a document PdfKit opens.
    /// </summary>
    public string Filter { get; }

    /// <summary>
    ///     Gets the <c>/SubFilter</c> name, without the slash; <see langword="null"/> when the dictionary has none,
    ///     as the Standard handler normally has none.
    /// </summary>
    public string? SubFilter { get; }

    /// <summary>
    ///     Gets the algorithm version (<c>/V</c>): 1, 2, 4, or 5.
    /// </summary>
    public int Version { get; }

    /// <summary>
    ///     Gets the security handler revision (<c>/R</c>): from 2 to 6.
    /// </summary>
    public int Revision { get; }

    /// <summary>
    ///     Gets the file encryption key length in bits: 40 to 128 for RC4, 128 for AES-128, and 256 for AES-256.
    /// </summary>
    public int KeyLengthBits { get; }

    /// <summary>
    ///     Gets the cipher family summarized from the crypt filters of strings, streams, and embedded files.
    /// </summary>
    /// <remarks>
    ///     When the filters differ, the strongest cipher wins: AES-256, then AES-128, then RC4.
    /// </remarks>
    public PdfEncryptionAlgorithm Algorithm { get; }

    /// <summary>
    ///     Gets the cipher applied to strings (<c>/StrF</c>).
    /// </summary>
    public PdfCryptMethod StringMethod { get; }

    /// <summary>
    ///     Gets the cipher applied to streams by default (<c>/StmF</c>).
    /// </summary>
    public PdfCryptMethod StreamMethod { get; }

    /// <summary>
    ///     Gets the cipher applied to embedded file streams (<c>/EFF</c>, which defaults to <c>/StmF</c>).
    /// </summary>
    public PdfCryptMethod EmbeddedFileMethod { get; }

    /// <summary>
    ///     Gets a value indicating whether metadata streams are encrypted. It is <see langword="false"/> only when
    ///     the dictionary of <c>/V</c> 4 or 5 says <c>/EncryptMetadata false</c>.
    /// </summary>
    public bool EncryptMetadata { get; }

    /// <summary>
    ///     Gets the user access permissions decoded from <c>/P</c>; bits that have no flag are not reported (see
    ///     <see cref="RawPermissions"/>).
    /// </summary>
    public PdfPermissions Permissions { get; }

    /// <summary>
    ///     Gets the <c>/P</c> value as a signed 32-bit integer. Writers store it signed (typically negative,
    ///     because the reserved high bits are set); an unsigned value in the file is read as the same 32 bits.
    /// </summary>
    public int RawPermissions { get; }

    /// <summary>
    ///     Gets the credential that opened the document.
    /// </summary>
    public PdfEncryptionCredential Credential { get; }

    /// <summary>
    ///     Summarizes the cipher family of the three crypt filters.
    /// </summary>
    /// <param name="stringMethod">The cipher for strings.</param>
    /// <param name="streamMethod">The cipher for streams.</param>
    /// <param name="embeddedFileMethod">The cipher for embedded files.</param>
    /// <returns>The strongest cipher family among the three, or <see cref="PdfEncryptionAlgorithm.None"/>.</returns>
    private static PdfEncryptionAlgorithm SummarizeAlgorithm(
        PdfCryptMethod stringMethod,
        PdfCryptMethod streamMethod,
        PdfCryptMethod embeddedFileMethod)
    {
        PdfCryptMethod[] methods = [stringMethod, streamMethod, embeddedFileMethod];
        if (methods.Contains(PdfCryptMethod.AesV3))
        {
            return PdfEncryptionAlgorithm.Aes256;
        }

        if (methods.Contains(PdfCryptMethod.AesV2))
        {
            return PdfEncryptionAlgorithm.Aes128;
        }

        return methods.Contains(PdfCryptMethod.Rc4) ? PdfEncryptionAlgorithm.Rc4 : PdfEncryptionAlgorithm.None;
    }
}
