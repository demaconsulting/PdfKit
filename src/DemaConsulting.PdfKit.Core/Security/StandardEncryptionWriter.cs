using System.Security.Cryptography;
using DemaConsulting.PdfKit.Objects;

namespace DemaConsulting.PdfKit.Security;

/// <summary>
///     Builds the encryption dictionary of a document that a save encrypts with the Standard security handler.
/// </summary>
/// <remarks>
///     <para>
///         The class writes the entries that <see cref="StandardSecurityHandler"/> reads, with the algorithms of
///         <see cref="StandardKeyDerivation"/> run in the writing direction (ISO 32000-2 §7.6.4.3 and §7.6.4.4):
///     </para>
///     <list type="bullet">
///         <item>AES-256 (<c>/V</c> 5, <c>/R</c> 6): a random 32-byte file key; <c>/U</c> and <c>/UE</c> from the user
///             password and <c>/O</c> and <c>/OE</c> from the owner password and <c>/U</c> (Algorithms 8 and 9, with random
///             salts); <c>/Perms</c> (Algorithm 10); the crypt filter <c>/StdCF</c> with the method <c>/AESV3</c> for
///             strings and streams.</item>
///         <item>AES-128 (<c>/V</c> 4, <c>/R</c> 4): <c>/O</c> (Algorithm 3), the file key (Algorithm 2, which takes the
///             first element of the file identifier, the permissions, and the metadata flag), and <c>/U</c> (Algorithm 5);
///             the crypt filter <c>/StdCF</c> with the method <c>/AESV2</c>.</item>
///         <item>RC4 with a 128-bit key (<c>/V</c> 2, <c>/R</c> 3) and a 40-bit key (<c>/V</c> 1, <c>/R</c> 2): the same
///             algorithms without crypt filters (Algorithm 4 for <c>/U</c> of revision 2).</item>
///     </list>
///     <para>
///         The permissions word <c>/P</c> sets the reserved bits as the standard requires: bits 1 and 2 are zero, bits 7
///         and 8 and bits 13 to 32 are one. When the owner password is absent the user password is used, as ISO
///         32000-2 says. The file key is not returned: <see cref="StandardSecurityHandler.Create"/> derives it from the
///         dictionary with the owner password, which also checks that what was written can be read. MD5 and RC4 are
///         broken; revisions 2 to 4 mandate them, and only the legacy schemes and AES-128 use them. The class is
///         stateless and thread-safe.
///     </para>
/// </remarks>
internal static class StandardEncryptionWriter
{
    /// <summary>
    ///     The reserved bits of <c>/P</c> that must be one: bits 7 and 8, and bits 13 to 32.
    /// </summary>
    private const uint ReservedPermissionBits = 0xFFFFF0C0;

    /// <summary>
    ///     The bits of <c>/P</c> that <see cref="PdfPermissions"/> has a flag for.
    /// </summary>
    private const uint DefinedPermissionBits = 0x00000F3C;

    /// <summary>
    ///     The length of the file key of the AES-256 scheme, in bytes.
    /// </summary>
    private const int Aes256KeyLength = 32;

    /// <summary>
    ///     The name of the crypt filter that the AES schemes define for strings and streams.
    /// </summary>
    private static readonly PdfName StandardCryptFilter = new("StdCF");

    /// <summary>
    ///     Creates the encryption dictionary for a scheme, with the passwords and permissions of the options.
    /// </summary>
    /// <param name="options">The validated encryption options.</param>
    /// <param name="documentId">The first element of the trailer <c>/ID</c> of the file that is written.</param>
    /// <returns>A new dictionary, written as an indirect object that stays in the clear.</returns>
    /// <exception cref="ArgumentNullException">Thrown when <paramref name="options"/> is null.</exception>
    /// <exception cref="ArgumentException">Thrown when a password cannot be encoded for the scheme.</exception>
    public static PdfDictionary CreateDictionary(PdfEncryptionOptions options, ReadOnlySpan<byte> documentId)
    {
        ArgumentNullException.ThrowIfNull(options);

        var permissions = ToPermissionsWord(options.Permissions);
        var ownerPassword = string.IsNullOrEmpty(options.OwnerPassword) ? options.UserPassword : options.OwnerPassword;
        return options.Scheme == PdfEncryptionScheme.Aes256
            ? CreateAes256Dictionary(options, ownerPassword, permissions)
            : CreateLegacyDictionary(options, ownerPassword, permissions, documentId);
    }

    /// <summary>
    ///     Converts permission flags to the signed <c>/P</c> value, with the reserved bits set as the standard requires.
    /// </summary>
    /// <param name="permissions">The permission flags.</param>
    /// <returns>The 32-bit value that is written as the integer <c>/P</c>.</returns>
    public static int ToPermissionsWord(PdfPermissions permissions) =>
        unchecked((int)(ReservedPermissionBits | ((uint)permissions & DefinedPermissionBits)));

    /// <summary>
    ///     Creates the dictionary of revision 6 (AES-256).
    /// </summary>
    /// <param name="options">The encryption options.</param>
    /// <param name="ownerPassword">The owner password, which is the user password when none was given.</param>
    /// <param name="permissions">The <c>/P</c> value.</param>
    /// <returns>The dictionary.</returns>
    private static PdfDictionary CreateAes256Dictionary(PdfEncryptionOptions options, string ownerPassword, int permissions)
    {
        // The file key is random and stored twice, wrapped by a key from each password
        var fileKey = RandomNumberGenerator.GetBytes(Aes256KeyLength);
        var userPassword = StandardKeyDerivation.EncodeUnicodePassword(options.UserPassword);
        var (user, userEncryptedKey) = StandardKeyDerivation.ComputeUnicodePasswordValues(userPassword, fileKey, [], revision: 6);
        var (owner, ownerEncryptedKey) = StandardKeyDerivation.ComputeUnicodePasswordValues(
            StandardKeyDerivation.EncodeUnicodePassword(ownerPassword), fileKey, user, revision: 6);
        var perms = StandardKeyDerivation.ComputePermsValue(permissions, options.EncryptMetadata, fileKey);

        var dictionary = CreateCommonEntries(version: 5, revision: 6, length: 256, permissions);
        dictionary.Add("O", Hex(owner));
        dictionary.Add("U", Hex(user));
        dictionary.Add("OE", Hex(ownerEncryptedKey));
        dictionary.Add("UE", Hex(userEncryptedKey));
        dictionary.Add("Perms", Hex(perms));
        AddCryptFilters(dictionary, "AESV3", Aes256KeyLength, options.EncryptMetadata);
        return dictionary;
    }

    /// <summary>
    ///     Creates the dictionary of revisions 2 to 4 (RC4 and AES-128).
    /// </summary>
    /// <param name="options">The encryption options.</param>
    /// <param name="ownerPassword">The owner password, which is the user password when none was given.</param>
    /// <param name="permissions">The <c>/P</c> value.</param>
    /// <param name="documentId">The first element of the trailer <c>/ID</c>.</param>
    /// <returns>The dictionary.</returns>
    /// <exception cref="ArgumentException">Thrown when a password has a character that PDFDocEncoding lacks.</exception>
    private static PdfDictionary CreateLegacyDictionary(
        PdfEncryptionOptions options,
        string ownerPassword,
        int permissions,
        ReadOnlySpan<byte> documentId)
    {
        var (version, revision, keyLength) = options.Scheme switch
        {
            PdfEncryptionScheme.Aes128 => (4, 4, 16),
            PdfEncryptionScheme.LegacyRc4Key128 => (2, 3, 16),
            _ => (1, 2, 5),
        };

        // Passwords are PDFDocEncoding bytes, padded or cut to 32 bytes
        if (!StandardKeyDerivation.TryEncodeLegacyPassword(options.UserPassword, out var userBytes) ||
            !StandardKeyDerivation.TryEncodeLegacyPassword(ownerPassword, out var ownerBytes))
        {
            throw new ArgumentException("A password has a character that PDFDocEncoding cannot represent.", nameof(options));
        }

        // Algorithm 3 gives /O, Algorithm 2 the file key from the user password, Algorithm 4 or 5 gives /U
        var paddedUser = StandardKeyDerivation.PadPassword(userBytes);
        var owner = StandardKeyDerivation.ComputeOwnerValue(StandardKeyDerivation.PadPassword(ownerBytes), paddedUser, keyLength, revision);
        var encryptMetadata = options.EncryptMetadata || revision < 4;
        var fileKey = StandardKeyDerivation.ComputeFileKey(paddedUser, owner, permissions, documentId, keyLength, revision, encryptMetadata);
        var user = StandardKeyDerivation.ComputeUserValue(fileKey, documentId, revision);

        // Revisions 3 and 4 compare 16 bytes of /U; the writer completes it to 32 with zeros
        var userValue = new byte[StandardKeyDerivation.PaddedPasswordLength];
        user.CopyTo(userValue, 0);

        var dictionary = CreateCommonEntries(version, revision, revision == 2 ? 40 : 128, permissions);
        dictionary.Add("O", Hex(owner));
        dictionary.Add("U", Hex(userValue));
        if (version == 4)
        {
            AddCryptFilters(dictionary, "AESV2", keyLength, options.EncryptMetadata);
        }

        return dictionary;
    }

    /// <summary>
    ///     Creates a dictionary with the entries every scheme has, in the order viewers show them.
    /// </summary>
    /// <param name="version">The <c>/V</c> value.</param>
    /// <param name="revision">The <c>/R</c> value.</param>
    /// <param name="length">The key length in bits, written as <c>/Length</c>.</param>
    /// <param name="permissions">The <c>/P</c> value.</param>
    /// <returns>The dictionary, to which the scheme adds its entries.</returns>
    private static PdfDictionary CreateCommonEntries(int version, int revision, int length, int permissions) =>
        new()
        {
            { "Filter", new PdfName("Standard") },
            { "V", new PdfInteger(version) },
            { "R", new PdfInteger(revision) },
            { "Length", new PdfInteger(length) },
            { "P", new PdfInteger(permissions) },
        };

    /// <summary>
    ///     Adds the crypt filter that strings and streams use, and the metadata flag.
    /// </summary>
    /// <param name="dictionary">The dictionary.</param>
    /// <param name="method">The crypt filter method, <c>AESV2</c> or <c>AESV3</c>.</param>
    /// <param name="keyLengthBytes">The key length in bytes, written as the filter's <c>/Length</c>.</param>
    /// <param name="encryptMetadata">Whether the metadata is encrypted; written only when it is not.</param>
    private static void AddCryptFilters(PdfDictionary dictionary, string method, int keyLengthBytes, bool encryptMetadata)
    {
        var filter = new PdfDictionary
        {
            { "Type", new PdfName("CryptFilter") },
            { "CFM", new PdfName(method) },
            { "AuthEvent", new PdfName("DocOpen") },
            { "Length", new PdfInteger(keyLengthBytes) },
        };
        dictionary.Add("CF", new PdfDictionary { { StandardCryptFilter, filter } });
        dictionary.Add("StmF", StandardCryptFilter);
        dictionary.Add("StrF", StandardCryptFilter);
        if (!encryptMetadata)
        {
            dictionary.Add("EncryptMetadata", PdfBoolean.False);
        }
    }

    /// <summary>
    ///     Wraps bytes in a hexadecimal string, which keeps binary values readable in the file.
    /// </summary>
    /// <param name="bytes">The bytes.</param>
    /// <returns>The string.</returns>
    private static PdfString Hex(byte[] bytes) => new(bytes, PdfStringFormat.Hexadecimal);
}
