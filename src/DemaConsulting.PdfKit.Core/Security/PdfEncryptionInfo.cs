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
///         whether to honor them.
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
    /// <param name="filter">The security handler name (<c>/Filter</c>), without the slash; must not be null.</param>
    /// <param name="subFilter">The <c>/SubFilter</c> name, without the slash; null when absent.</param>
    /// <param name="version">The algorithm version (<c>/V</c>).</param>
    /// <param name="revision">The security handler revision (<c>/R</c>).</param>
    /// <param name="keyLengthBits">The file encryption key length in bits.</param>
    /// <param name="stringMethod">The cipher applied to strings.</param>
    /// <param name="streamMethod">The cipher applied to streams by default.</param>
    /// <param name="embeddedFileMethod">The cipher applied to embedded file streams.</param>
    /// <param name="encryptMetadata">Whether metadata streams are encrypted.</param>
    /// <param name="rawPermissions">The <c>/P</c> value as a signed 32-bit integer.</param>
    /// <param name="credential">The credential that opened the document.</param>
    /// <exception cref="ArgumentNullException">Thrown when <paramref name="filter"/> is null.</exception>
    internal PdfEncryptionInfo(
        string filter,
        string? subFilter,
        int version,
        int revision,
        int keyLengthBits,
        PdfCryptMethod stringMethod,
        PdfCryptMethod streamMethod,
        PdfCryptMethod embeddedFileMethod,
        bool encryptMetadata,
        int rawPermissions,
        PdfEncryptionCredential credential)
    {
        ArgumentNullException.ThrowIfNull(filter);

        Filter = filter;
        SubFilter = subFilter;
        Version = version;
        Revision = revision;
        KeyLengthBits = keyLengthBits;
        StringMethod = stringMethod;
        StreamMethod = streamMethod;
        EmbeddedFileMethod = embeddedFileMethod;
        EncryptMetadata = encryptMetadata;
        RawPermissions = rawPermissions;
        Permissions = (PdfPermissions)(rawPermissions & KnownPermissionBits);
        Credential = credential;
        Algorithm = SummarizeAlgorithm(stringMethod, streamMethod, embeddedFileMethod);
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
