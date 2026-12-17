using System.Text;
using DemaConsulting.PdfKit.Security;

namespace DemaConsulting.PdfKit;

/// <summary>
///     How a full save encrypts the document with the Standard security handler (ISO 32000-2 §7.6.4): the scheme, the
///     user and owner passwords, the permissions, and whether the metadata is encrypted.
/// </summary>
/// <remarks>
///     <para>
///         Set <see cref="PdfSaveOptions.Encryption"/> to encrypt the strings and streams of the saved file; the document
///         in memory is not changed, and the file opens with PdfKit (<see cref="PdfDocument.Open(string, string?, PdfOpenOptions?)"/>
///         with a password) and every other PDF reader. Create the options with <see cref="Aes256"/> (the choice for new
///         files), <see cref="Aes128"/>, or the legacy schemes, and change a copy with <see langword="with"/>.
///         <see cref="Default"/> is AES-256 with empty passwords, which encrypts the file but lets everyone open it, so
///         it protects nothing until a password is set; encryption is never implied, because
///         <see langword="null"/> in <see cref="PdfSaveOptions.Encryption"/> means that the file is not encrypted.
///     </para>
///     <para>
///         <b>Passwords.</b> The <em>user password</em> is needed to open the file; the empty password makes the file
///         open for everyone (the encryption then only restricts what <see cref="Permissions"/> allow, and the
///         restrictions are advice that conforming readers follow, not protection). The <em>owner password</em> opens the
///         file with every permission; when it is <see langword="null"/> or empty, the user password is also the owner
///         password. Choose different, long, and random passwords when the file must be protected, and keep them out of
///         logs. The record's text form (<c>ToString</c>) never shows a password. For <see cref="PdfEncryptionScheme.Aes256"/>
///         a password is any text, normalized and truncated to 127 UTF-8 bytes; for the other schemes it must consist of
///         characters that PDFDocEncoding can represent (checked when the options are used), and only its first 32
///         bytes count, as the standard says.
///     </para>
///     <para>
///         <b>Legacy schemes.</b> <see cref="LegacyRc4Key128"/> and <see cref="LegacyRc4Key40"/> write RC4, which is
///         cryptographically broken, with the MD5-based key derivation of revisions 2 to 4. They exist for compatibility
///         with very old readers and for building test fixtures, and do not protect the content; do not use them for
///         anything that must stay secret. <see cref="Aes128"/> uses MD5 for its password algorithms too, but encrypts
///         with AES.
///     </para>
///     <para>
///         <b>What is encrypted.</b> Every string and stream, except what the standard leaves in the clear: the
///         encryption dictionary, the trailer's <c>/ID</c>, cross-reference streams, the <c>/Contents</c> of a
///         signature dictionary, and the metadata streams when <see cref="EncryptMetadata"/> is
///         <see langword="false"/> (available for the AES schemes; such a stream is written with the <c>/Identity</c>
///         crypt filter). Every AES string and stream gets a random 16-byte initialization vector, the file key of
///         <see cref="PdfEncryptionScheme.Aes256"/> is random, and so is the new <c>/ID</c> when the document has none,
///         so two saves of the same document differ. Encryption applies to full saves only. It cannot be combined with
///         PDF/A (<see cref="PdfDocument.EnablePdfA(PdfAConformance)"/>), which forbids it, and a signature made afterwards
///         with the signing library does not cover an encrypted file correctly.
///     </para>
///     <para>
///         An immutable record, safe to share between threads. Each property is validated when it is set; the
///         combination of scheme, passwords, and options is checked when the options are used.
///     </para>
/// </remarks>
public sealed record PdfEncryptionOptions
{
    /// <summary>
    ///     Gets the default options: <see cref="PdfEncryptionScheme.Aes256"/> with empty passwords, every permission, and
    ///     encrypted metadata. The file opens without a password, so it is not protected until a password is set with
    ///     <see langword="with"/>; a <see langword="null"/> <see cref="PdfSaveOptions.Encryption"/> still means no encryption.
    /// </summary>
    public static PdfEncryptionOptions Default { get; } = new();

    /// <summary>
    ///     The value of <see cref="Scheme"/>.
    /// </summary>
    private PdfEncryptionScheme _scheme = PdfEncryptionScheme.Aes256;

    /// <summary>
    ///     The value of <see cref="UserPassword"/>.
    /// </summary>
    private string _userPassword = string.Empty;

    /// <summary>
    ///     The value of <see cref="Permissions"/>.
    /// </summary>
    private PdfPermissions _permissions = PdfPermissions.All;

    /// <summary>
    ///     Gets the encryption scheme; <see cref="PdfEncryptionScheme.Aes256"/> by default.
    /// </summary>
    /// <exception cref="ArgumentOutOfRangeException">Thrown when set to a value that is not defined.</exception>
    public PdfEncryptionScheme Scheme
    {
        get => _scheme;
        init
        {
            if (!Enum.IsDefined(value))
            {
                throw new ArgumentOutOfRangeException(nameof(value), value, "The encryption scheme is not a defined value.");
            }

            _scheme = value;
        }
    }

    /// <summary>
    ///     Gets the user password; empty by default, which opens the file without a password.
    /// </summary>
    /// <exception cref="ArgumentNullException">Thrown when set to null.</exception>
    public string UserPassword
    {
        get => _userPassword;
        init
        {
            ArgumentNullException.ThrowIfNull(value);
            _userPassword = value;
        }
    }

    /// <summary>
    ///     Gets the owner password; <see langword="null"/> or empty means that the user password is also the owner
    ///     password.
    /// </summary>
    public string? OwnerPassword { get; init; }

    /// <summary>
    ///     Gets the operations that the user password allows; <see cref="PdfPermissions.All"/> by default. A reader
    ///     opened with the owner password is not restricted. PdfKit writes the permissions and does not enforce them
    ///     when it opens a file.
    /// </summary>
    /// <exception cref="ArgumentOutOfRangeException">Thrown when set to a value with a bit that is not a defined flag.</exception>
    public PdfPermissions Permissions
    {
        get => _permissions;
        init
        {
            if ((value & ~PdfPermissions.All) != 0)
            {
                throw new ArgumentOutOfRangeException(nameof(value), value, "The permissions contain a bit that is not a defined flag.");
            }

            _permissions = value;
        }
    }

    /// <summary>
    ///     Gets a value indicating whether the document's metadata streams (XMP) are encrypted; <see langword="true"/> by
    ///     default. Set it to <see langword="false"/> so that search and indexing tools can read the metadata without a
    ///     password; available for the AES schemes only.
    /// </summary>
    public bool EncryptMetadata { get; init; } = true;

    /// <summary>
    ///     Creates options for AES with a 256-bit key (<see cref="PdfEncryptionScheme.Aes256"/>), the choice for new files.
    /// </summary>
    /// <example>
    ///     Save a document protected with AES-256, see that the file refuses the empty password, and open it with the user
    ///     password:
    ///     <code language="csharp">
    ///     using DemaConsulting.PdfKit;
    ///
    ///     using var document = PdfDocument.Create();
    ///     document.AddPage(PdfPageSize.A4);
    ///
    ///     // Protect with AES-256: the user password opens the file, the owner password changes the permissions; a full save only
    ///     var encrypted = document.ToArray(new PdfSaveOptions
    ///     {
    ///         Encryption = PdfEncryptionOptions.Aes256("open-sesame", ownerPassword: "owner-secret", permissions: PdfPermissions.Print),
    ///     });
    ///
    ///     try
    ///     {
    ///         using var denied = PdfDocument.Open(encrypted); // the empty password
    ///     }
    ///     catch (PdfPasswordException exception)
    ///     {
    ///         Console.WriteLine($"Without the password: {exception.Code}"); // encryption.password-required
    ///     }
    ///
    ///     using var reopened = PdfDocument.Open(encrypted, password: "open-sesame");
    ///     Console.WriteLine($"{reopened.Encryption?.Algorithm}, {reopened.Encryption?.KeyLengthBits}-bit key, printing allowed: " +
    ///         $"{reopened.Encryption?.Permissions.HasFlag(PdfPermissions.Print)}");
    ///     </code>
    /// </example>
    /// <param name="userPassword">The password that opens the file; empty to open it without a password.</param>
    /// <param name="ownerPassword">The password that opens the file with every permission; null or empty for the user password.</param>
    /// <param name="permissions">The operations that the user password allows.</param>
    /// <param name="encryptMetadata">Whether the metadata streams are encrypted.</param>
    /// <returns>The options.</returns>
    /// <exception cref="ArgumentNullException">Thrown when <paramref name="userPassword"/> is null.</exception>
    /// <exception cref="ArgumentOutOfRangeException">Thrown when <paramref name="permissions"/> has an undefined bit.</exception>
    public static PdfEncryptionOptions Aes256(
        string userPassword,
        string? ownerPassword = null,
        PdfPermissions permissions = PdfPermissions.All,
        bool encryptMetadata = true) =>
        new()
        {
            Scheme = PdfEncryptionScheme.Aes256,
            UserPassword = userPassword,
            OwnerPassword = ownerPassword,
            Permissions = permissions,
            EncryptMetadata = encryptMetadata,
        };

    /// <summary>
    ///     Creates options for AES with a 128-bit key (<see cref="PdfEncryptionScheme.Aes128"/>), for readers that
    ///     predate AES-256.
    /// </summary>
    /// <param name="userPassword">The password that opens the file; empty to open it without a password.</param>
    /// <param name="ownerPassword">The password that opens the file with every permission; null or empty for the user password.</param>
    /// <param name="permissions">The operations that the user password allows.</param>
    /// <param name="encryptMetadata">Whether the metadata streams are encrypted.</param>
    /// <returns>The options.</returns>
    /// <exception cref="ArgumentNullException">Thrown when <paramref name="userPassword"/> is null.</exception>
    /// <exception cref="ArgumentOutOfRangeException">Thrown when <paramref name="permissions"/> has an undefined bit.</exception>
    public static PdfEncryptionOptions Aes128(
        string userPassword,
        string? ownerPassword = null,
        PdfPermissions permissions = PdfPermissions.All,
        bool encryptMetadata = true) =>
        new()
        {
            Scheme = PdfEncryptionScheme.Aes128,
            UserPassword = userPassword,
            OwnerPassword = ownerPassword,
            Permissions = permissions,
            EncryptMetadata = encryptMetadata,
        };

    /// <summary>
    ///     Creates options for <b>legacy, insecure</b> RC4 with a 128-bit key
    ///     (<see cref="PdfEncryptionScheme.LegacyRc4Key128"/>), for compatibility and test fixtures only.
    /// </summary>
    /// <remarks>RC4 is broken: the file is not protected. See <see cref="PdfEncryptionOptions"/>.</remarks>
    /// <param name="userPassword">The password that opens the file; empty to open it without a password.</param>
    /// <param name="ownerPassword">The password that opens the file with every permission; null or empty for the user password.</param>
    /// <param name="permissions">The operations that the user password allows.</param>
    /// <returns>The options.</returns>
    /// <exception cref="ArgumentNullException">Thrown when <paramref name="userPassword"/> is null.</exception>
    /// <exception cref="ArgumentOutOfRangeException">Thrown when <paramref name="permissions"/> has an undefined bit.</exception>
    public static PdfEncryptionOptions LegacyRc4Key128(
        string userPassword,
        string? ownerPassword = null,
        PdfPermissions permissions = PdfPermissions.All) =>
        new()
        {
            Scheme = PdfEncryptionScheme.LegacyRc4Key128,
            UserPassword = userPassword,
            OwnerPassword = ownerPassword,
            Permissions = permissions,
        };

    /// <summary>
    ///     Creates options for <b>legacy, insecure</b> RC4 with a 40-bit key
    ///     (<see cref="PdfEncryptionScheme.LegacyRc4Key40"/>), for compatibility and test fixtures only.
    /// </summary>
    /// <remarks>A 40-bit key can be searched exhaustively: the file is not protected. See <see cref="PdfEncryptionOptions"/>.</remarks>
    /// <param name="userPassword">The password that opens the file; empty to open it without a password.</param>
    /// <param name="ownerPassword">The password that opens the file with every permission; null or empty for the user password.</param>
    /// <param name="permissions">The operations that the user password allows.</param>
    /// <returns>The options.</returns>
    /// <exception cref="ArgumentNullException">Thrown when <paramref name="userPassword"/> is null.</exception>
    /// <exception cref="ArgumentOutOfRangeException">Thrown when <paramref name="permissions"/> has an undefined bit.</exception>
    public static PdfEncryptionOptions LegacyRc4Key40(
        string userPassword,
        string? ownerPassword = null,
        PdfPermissions permissions = PdfPermissions.All) =>
        new()
        {
            Scheme = PdfEncryptionScheme.LegacyRc4Key40,
            UserPassword = userPassword,
            OwnerPassword = ownerPassword,
            Permissions = permissions,
        };

    /// <summary>
    ///     Checks that the properties form a valid combination.
    /// </summary>
    /// <remarks>Called by the save before any byte is written, so invalid options never produce a partial file.</remarks>
    /// <exception cref="ArgumentException">
    ///     Thrown when <see cref="EncryptMetadata"/> is false for an RC4 scheme, or a password of a scheme other than
    ///     <see cref="PdfEncryptionScheme.Aes256"/> has a character that PDFDocEncoding cannot represent.
    /// </exception>
    internal void Validate()
    {
        // Only the crypt filters of the AES schemes can leave a metadata stream in the clear
        var isAes = Scheme is PdfEncryptionScheme.Aes256 or PdfEncryptionScheme.Aes128;
        if (!EncryptMetadata && !isAes)
        {
            throw new ArgumentException("Metadata can be left unencrypted only with an AES scheme.");
        }

        // Revisions 2 to 4 take the passwords in PDFDocEncoding
        if (Scheme != PdfEncryptionScheme.Aes256)
        {
            if (!StandardKeyDerivation.TryEncodeLegacyPassword(UserPassword, out _))
            {
                throw new ArgumentException("The user password has a character that PDFDocEncoding cannot represent; the scheme needs a password of such characters.");
            }

            if (!StandardKeyDerivation.TryEncodeLegacyPassword(OwnerPassword, out _))
            {
                throw new ArgumentException("The owner password has a character that PDFDocEncoding cannot represent; the scheme needs a password of such characters.");
            }
        }
    }

    /// <summary>
    ///     Prints the members for <c>ToString</c> without the passwords, which must not reach logs.
    /// </summary>
    /// <param name="builder">The builder that receives the text.</param>
    /// <returns><see langword="true"/> because members were printed.</returns>
    private bool PrintMembers(StringBuilder builder)
    {
        builder.Append("Scheme = ").Append(Scheme)
            .Append(", Permissions = ").Append(Permissions)
            .Append(", EncryptMetadata = ").Append(EncryptMetadata)
            .Append(", HasUserPassword = ").Append(UserPassword.Length > 0)
            .Append(", HasOwnerPassword = ").Append(!string.IsNullOrEmpty(OwnerPassword));
        return true;
    }
}
