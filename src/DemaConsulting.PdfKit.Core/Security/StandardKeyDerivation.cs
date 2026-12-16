using System.Buffers.Binary;
using System.Diagnostics.CodeAnalysis;
using System.Security.Cryptography;
using System.Text;
using DemaConsulting.PdfKit.Objects;

namespace DemaConsulting.PdfKit.Security;

/// <summary>
///     The key derivation and password algorithms of the PDF Standard security handler.
/// </summary>
/// <remarks>
///     <para>
///         ISO 32000-2 §7.6.4 defines how a password becomes the file encryption key and how a password is
///         checked against the <c>/O</c> and <c>/U</c> entries of the encryption dictionary. This class holds
///         those algorithms as pure functions over bytes, so that each can be verified against known values
///         independently of the dictionary handling in <see cref="StandardSecurityHandler"/>:
///     </para>
///     <list type="bullet">
///         <item>Revisions 2 to 4: Algorithm 1 (object key), 2 (file key), 3 (owner key), 4 and 5 (user value),
///             6 (user password check), and 7 (owner password check, which recovers the user password).</item>
///         <item>Revisions 5 and 6: Algorithm 2.A (file key from the user or owner password, using
///             <c>/UE</c> or <c>/OE</c>) and Algorithm 2.B (the password hash; a single SHA-256 for
///             revision 5).</item>
///         <item>Password encoding: PDFDocEncoding for revisions 2 to 4 and an approximation of SASLprep
///             followed by UTF-8 for revisions 5 and 6.</item>
///     </list>
///     <para>
///         MD5 and RC4 are cryptographically broken, but revisions 2 to 4 mandate them; PdfKit uses them only
///         to read documents that were encrypted that way and to write them on request (the legacy and AES-128 schemes of
///         <see cref="PdfEncryptionScheme"/>). The class is stateless and thread-safe.
///     </para>
/// </remarks>
internal static class StandardKeyDerivation
{
    /// <summary>
    ///     The length of a padded password and of the <c>/O</c> and <c>/U</c> values of revisions 2 to 4.
    /// </summary>
    public const int PaddedPasswordLength = 32;

    /// <summary>
    ///     The number of bytes of <c>/U</c> that Algorithm 6 compares for revisions 3 and 4.
    /// </summary>
    public const int UserValueCompareLength = 16;

    /// <summary>
    ///     The longest password, in bytes, that revisions 5 and 6 use; longer passwords are truncated.
    /// </summary>
    public const int MaxUnicodePasswordLength = 127;

    /// <summary>
    ///     The length of the hash part of <c>/O</c> and <c>/U</c> for revisions 5 and 6.
    /// </summary>
    public const int HashLength = 32;

    /// <summary>
    ///     The length of each salt (validation salt and key salt) of <c>/O</c> and <c>/U</c> for revisions 5
    ///     and 6.
    /// </summary>
    public const int SaltLength = 8;

    /// <summary>
    ///     The length of <c>/O</c> and <c>/U</c> for revisions 5 and 6: hash, validation salt, and key salt.
    /// </summary>
    public const int UnicodeValueLength = HashLength + SaltLength + SaltLength;

    /// <summary>
    ///     The length of the file encryption key for revisions 5 and 6 (AES-256) and of <c>/OE</c> and
    ///     <c>/UE</c>.
    /// </summary>
    public const int Aes256KeyLength = 32;

    /// <summary>
    ///     The largest key, in bytes, that Algorithm 1 produces.
    /// </summary>
    private const int MaxObjectKeyLength = 16;

    /// <summary>
    ///     The number of extra MD5 rounds of Algorithms 2 and 3 for revision 3 and later.
    /// </summary>
    private const int Md5Rounds = 50;

    /// <summary>
    ///     The number of extra RC4 rounds of Algorithms 3, 5, and 7 for revision 3 and later.
    /// </summary>
    private const int Rc4Rounds = 19;

    /// <summary>
    ///     The minimum number of rounds of Algorithm 2.B.
    /// </summary>
    private const int MinHashRounds = 64;

    /// <summary>
    ///     A defensive limit on the rounds of Algorithm 2.B. The loop stops once the last byte of the
    ///     intermediate value is at most the round number minus 32, which must happen by round 64 + 255.
    /// </summary>
    private const int MaxHashRounds = MinHashRounds + 256;

    /// <summary>
    ///     The number of times Algorithm 2.B repeats its input block before encrypting it.
    /// </summary>
    private const int HashBlockRepeats = 64;

    /// <summary>
    ///     The AES block and initialization vector length.
    /// </summary>
    private const int AesBlockLength = 16;

    /// <summary>
    ///     The 32-byte padding string of Algorithm 2 step (a), which completes every password of revisions 2
    ///     to 4 to 32 bytes.
    /// </summary>
    private static readonly byte[] Padding =
    [
        0x28, 0xBF, 0x4E, 0x5E, 0x4E, 0x75, 0x8A, 0x41, 0x64, 0x00, 0x4E, 0x56, 0xFF, 0xFA, 0x01, 0x08,
        0x2E, 0x2E, 0x00, 0xB6, 0xD0, 0x68, 0x3E, 0x80, 0x2F, 0x0C, 0xA9, 0xFE, 0x64, 0x53, 0x69, 0x7A,
    ];

    /// <summary>
    ///     The bytes <c>sAlT</c> that Algorithm 1 appends for AES-128 object keys.
    /// </summary>
    private static readonly byte[] AesSalt = "sAlT"u8.ToArray();

    /// <summary>
    ///     The four 0xFF bytes that Algorithm 2 step (f) appends when revision 4 leaves metadata unencrypted.
    /// </summary>
    private static readonly byte[] MetadataMarker = [0xFF, 0xFF, 0xFF, 0xFF];

    /// <summary>
    ///     The PDFDocEncoding code of every character that PDFDocEncoding can represent, built once from the
    ///     decoding table so that encoding and decoding cannot disagree.
    /// </summary>
    private static readonly Dictionary<char, byte> PdfDocEncodingCodes = CreatePdfDocEncodingCodes();

    /// <summary>
    ///     Gets the 32-byte padding string of Algorithm 2 step (a).
    /// </summary>
    public static ReadOnlySpan<byte> PasswordPadding => Padding;

    /// <summary>
    ///     Encodes a password for revisions 2 to 4, which use PDFDocEncoding.
    /// </summary>
    /// <remarks>
    ///     ISO 32000-2 §7.6.4.3.2 requires the password in PDFDocEncoding. A character that PDFDocEncoding
    ///     cannot represent cannot be part of a password set by a conforming writer, so such a password is
    ///     reported as not encodable rather than replaced by another character. The result is not padded or truncated; see
    ///     <see cref="PadPassword"/>.
    /// </remarks>
    /// <param name="password">The password; null is the empty password.</param>
    /// <param name="bytes">The encoded password when the method returns true; otherwise null.</param>
    /// <returns>True when every character could be encoded; otherwise false.</returns>
    public static bool TryEncodeLegacyPassword(string? password, [NotNullWhen(true)] out byte[]? bytes)
    {
        // Encode one byte per character, giving up at the first character PDFDocEncoding lacks
        password ??= string.Empty;
        var encoded = new byte[password.Length];
        for (var i = 0; i < password.Length; i++)
        {
            if (!PdfDocEncodingCodes.TryGetValue(password[i], out encoded[i]))
            {
                bytes = null;
                return false;
            }
        }

        bytes = encoded;
        return true;
    }

    /// <summary>
    ///     Encodes a password for revisions 5 and 6, which use UTF-8 after SASLprep.
    /// </summary>
    /// <remarks>
    ///     <para>
    ///         ISO 32000-2 §7.6.4.3.3 requires the SASLprep profile of stringprep (RFC 4013). PdfKit applies its
    ///         mapping and normalization steps, which decide the bytes of every valid password: non-ASCII space
    ///         characters become U+0020, characters "commonly mapped to nothing" are removed, and the result is
    ///         normalized to Unicode form NFKC. The prohibited-character and bidirectional checks are not applied,
    ///         because they only reject passwords; a password they would reject simply fails to authenticate.
    ///     </para>
    ///     <para>
    ///         The UTF-8 bytes are truncated to <see cref="MaxUnicodePasswordLength"/> bytes, as the standard
    ///         requires. A string that cannot be normalized (it holds an unpaired surrogate) is used without
    ///         normalization.
    ///     </para>
    /// </remarks>
    /// <param name="password">The password; null is the empty password.</param>
    /// <returns>The encoded password, at most 127 bytes.</returns>
    public static byte[] EncodeUnicodePassword(string? password)
    {
        // SASLprep mapping step (RFC 4013 §2.1): map non-ASCII spaces to a space, drop invisible characters
        var mapped = new StringBuilder(password?.Length ?? 0);
        foreach (var c in password ?? string.Empty)
        {
            if (IsNonAsciiSpace(c))
            {
                mapped.Append(' ');
            }
            else if (!IsMappedToNothing(c))
            {
                mapped.Append(c);
            }
        }

        // SASLprep normalization step (RFC 4013 §2.2): Unicode normalization form KC
        var text = mapped.ToString();
        try
        {
            text = text.Normalize(NormalizationForm.FormKC);
        }
        catch (ArgumentException)
        {
            // An unpaired surrogate cannot be normalized; the text is used as given
        }

        // Encode as UTF-8 and truncate to the 127 bytes the standard allows
        var bytes = Encoding.UTF8.GetBytes(text);
        return bytes.Length > MaxUnicodePasswordLength ? bytes[..MaxUnicodePasswordLength] : bytes;
    }

    /// <summary>
    ///     Pads or truncates an encoded password of revisions 2 to 4 to 32 bytes (Algorithm 2 step (a)).
    /// </summary>
    /// <param name="password">The encoded password; may be empty.</param>
    /// <returns>
    ///     A new 32-byte array: the first 32 bytes of the password, completed with the start of
    ///     <see cref="PasswordPadding"/>.
    /// </returns>
    public static byte[] PadPassword(ReadOnlySpan<byte> password)
    {
        var padded = new byte[PaddedPasswordLength];
        var length = Math.Min(password.Length, PaddedPasswordLength);
        password[..length].CopyTo(padded);
        Padding.AsSpan(0, PaddedPasswordLength - length).CopyTo(padded.AsSpan(length));
        return padded;
    }

    /// <summary>
    ///     Computes the file encryption key of revisions 2 to 4 from a padded password (Algorithm 2).
    /// </summary>
    /// <remarks>
    ///     The algorithm always produces a key; only Algorithm 6 (<see cref="IsUserPasswordKey"/>) can tell
    ///     whether the password was right.
    /// </remarks>
    /// <param name="paddedPassword">The 32-byte padded user password.</param>
    /// <param name="ownerValue">The first 32 bytes of the <c>/O</c> entry.</param>
    /// <param name="permissions">The <c>/P</c> entry as a signed 32-bit value.</param>
    /// <param name="documentId">The first element of the trailer <c>/ID</c>; may be empty.</param>
    /// <param name="keyLength">The key length in bytes, from 5 to 16 (always 5 for revision 2).</param>
    /// <param name="revision">The revision, from 2 to 4.</param>
    /// <param name="encryptMetadata">The <c>/EncryptMetadata</c> entry; only revision 4 uses it.</param>
    /// <returns>A new array of <paramref name="keyLength"/> bytes holding the file encryption key.</returns>
    /// <exception cref="ArgumentException">
    ///     Thrown when <paramref name="paddedPassword"/> or <paramref name="ownerValue"/> is not 32 bytes.
    /// </exception>
    /// <exception cref="ArgumentOutOfRangeException">
    ///     Thrown when <paramref name="keyLength"/> or <paramref name="revision"/> is out of range.
    /// </exception>
    [SuppressMessage("Major Code Smell", "S4790:Using weak hashing algorithms is security-sensitive",
        Justification = "ISO 32000-2 Algorithm 2 mandates MD5 for reading and writing revision 2-4 documents.")]
    public static byte[] ComputeFileKey(
        ReadOnlySpan<byte> paddedPassword,
        ReadOnlySpan<byte> ownerValue,
        int permissions,
        ReadOnlySpan<byte> documentId,
        int keyLength,
        int revision,
        bool encryptMetadata)
    {
        RequireLength(paddedPassword, PaddedPasswordLength, nameof(paddedPassword));
        RequireLength(ownerValue, PaddedPasswordLength, nameof(ownerValue));
        RequireLegacyParameters(keyLength, revision);

        // Steps (b) to (f): hash the password, /O, /P (little-endian), the document identifier, and, for
        // revision 4 documents that leave metadata in the clear, four 0xFF bytes
        Span<byte> permissionBytes = stackalloc byte[4];
        BinaryPrimitives.WriteInt32LittleEndian(permissionBytes, permissions);
        var input = new List<byte>(PaddedPasswordLength * 2 + 4 + documentId.Length + 4);
        input.AddRange(paddedPassword);
        input.AddRange(ownerValue);
        input.AddRange(permissionBytes);
        input.AddRange(documentId);
        if (revision >= 4 && !encryptMetadata)
        {
            input.AddRange(MetadataMarker);
        }

        // Step (g): revision 3 and later rehash the first n bytes 50 times; step (h): the key is n bytes
        var digest = MD5.HashData(input.ToArray());
        digest = RehashForRevision(digest, keyLength, revision);
        return digest[..keyLength];
    }

    /// <summary>
    ///     Computes the user password value of revisions 2 to 4 from a file encryption key (Algorithms 4 and
    ///     5).
    /// </summary>
    /// <remarks>
    ///     A writer stores this value in <c>/U</c>; a reader recomputes it to check a password. Revision 2
    ///     produces 32 bytes; revisions 3 and 4 produce the 16 bytes that are significant, which a writer
    ///     completes with arbitrary padding.
    /// </remarks>
    /// <param name="fileKey">The file encryption key, from 5 to 16 bytes.</param>
    /// <param name="documentId">The first element of the trailer <c>/ID</c>; may be empty.</param>
    /// <param name="revision">The revision, from 2 to 4.</param>
    /// <returns>A new array of 32 bytes (revision 2) or 16 bytes (revisions 3 and 4).</returns>
    /// <exception cref="ArgumentOutOfRangeException">
    ///     Thrown when the key length or <paramref name="revision"/> is out of range.
    /// </exception>
    [SuppressMessage("Major Code Smell", "S4790:Using weak hashing algorithms is security-sensitive",
        Justification = "ISO 32000-2 Algorithm 5 mandates MD5 for reading and writing revision 3-4 documents.")]
    public static byte[] ComputeUserValue(ReadOnlySpan<byte> fileKey, ReadOnlySpan<byte> documentId, int revision)
    {
        RequireLegacyParameters(fileKey.Length, revision);

        // Algorithm 4 (revision 2): encrypt the padding string with the file key
        if (revision == 2)
        {
            return Rc4.Transform(fileKey, Padding);
        }

        // Algorithm 5 (revisions 3 and 4): hash the padding string and the document identifier, then
        // encrypt with the file key and with 19 variants of it
        byte[] input = [.. Padding, .. documentId];
        var digest = MD5.HashData(input);
        return ApplyRoundKeys(fileKey, digest, descending: false);
    }

    /// <summary>
    ///     Checks whether a file encryption key derived from a candidate user password matches the
    ///     <c>/U</c> entry (Algorithm 6, the comparison part).
    /// </summary>
    /// <remarks>
    ///     Revision 2 compares all 32 bytes; revisions 3 and 4 compare only the first 16 bytes, because the
    ///     rest is arbitrary padding.
    /// </remarks>
    /// <param name="fileKey">The candidate file encryption key from <see cref="ComputeFileKey"/>.</param>
    /// <param name="userValue">The <c>/U</c> entry; at least 32 bytes (revision 2) or 16 bytes (revisions 3 and 4).</param>
    /// <param name="documentId">The first element of the trailer <c>/ID</c>; may be empty.</param>
    /// <param name="revision">The revision, from 2 to 4.</param>
    /// <returns>True when the key is the document's file encryption key; otherwise false.</returns>
    /// <exception cref="ArgumentException">Thrown when <paramref name="userValue"/> is too short.</exception>
    /// <exception cref="ArgumentOutOfRangeException">
    ///     Thrown when the key length or <paramref name="revision"/> is out of range.
    /// </exception>
    public static bool IsUserPasswordKey(
        ReadOnlySpan<byte> fileKey,
        ReadOnlySpan<byte> userValue,
        ReadOnlySpan<byte> documentId,
        int revision)
    {
        // Compare the significant part of the recomputed value with the stored one
        var expected = ComputeUserValue(fileKey, documentId, revision);
        if (userValue.Length < expected.Length)
        {
            throw new ArgumentException("The /U value is too short for the revision.", nameof(userValue));
        }

        return CryptographicOperations.FixedTimeEquals(expected, userValue[..expected.Length]);
    }

    /// <summary>
    ///     Computes the <c>/O</c> value of revisions 2 to 4 from the padded owner and user passwords (Algorithm
    ///     3).
    /// </summary>
    /// <remarks>
    ///     A reader does not need this to open a document; a writer stores it in <c>/O</c>, and the owner password
    ///     algorithms are verified in both directions with it.
    /// </remarks>
    /// <param name="paddedOwnerPassword">The 32-byte padded owner password.</param>
    /// <param name="paddedUserPassword">The 32-byte padded user password.</param>
    /// <param name="keyLength">The key length in bytes, from 5 to 16 (always 5 for revision 2).</param>
    /// <param name="revision">The revision, from 2 to 4.</param>
    /// <returns>A new 32-byte array holding the <c>/O</c> value.</returns>
    /// <exception cref="ArgumentException">Thrown when a padded password is not 32 bytes.</exception>
    /// <exception cref="ArgumentOutOfRangeException">
    ///     Thrown when <paramref name="keyLength"/> or <paramref name="revision"/> is out of range.
    /// </exception>
    public static byte[] ComputeOwnerValue(
        ReadOnlySpan<byte> paddedOwnerPassword,
        ReadOnlySpan<byte> paddedUserPassword,
        int keyLength,
        int revision)
    {
        RequireLength(paddedUserPassword, PaddedPasswordLength, nameof(paddedUserPassword));

        // Steps (a) to (d) give the owner key; steps (e) to (g) encrypt the user password with it
        var ownerKey = ComputeOwnerKey(paddedOwnerPassword, keyLength, revision);
        return revision == 2
            ? Rc4.Transform(ownerKey, paddedUserPassword)
            : ApplyRoundKeys(ownerKey, paddedUserPassword, descending: false);
    }

    /// <summary>
    ///     Recovers the padded user password from the <c>/O</c> entry with a candidate owner password
    ///     (Algorithm 7 step (b)).
    /// </summary>
    /// <remarks>
    ///     The result is the user password only if the owner password was right; the caller checks it with
    ///     <see cref="ComputeFileKey"/> and <see cref="IsUserPasswordKey"/>. The result is already 32 bytes and
    ///     must not be padded again.
    /// </remarks>
    /// <param name="paddedOwnerPassword">The 32-byte padded candidate owner password.</param>
    /// <param name="ownerValue">The first 32 bytes of the <c>/O</c> entry.</param>
    /// <param name="keyLength">The key length in bytes, from 5 to 16 (always 5 for revision 2).</param>
    /// <param name="revision">The revision, from 2 to 4.</param>
    /// <returns>A new 32-byte array holding the candidate padded user password.</returns>
    /// <exception cref="ArgumentException">
    ///     Thrown when <paramref name="paddedOwnerPassword"/> or <paramref name="ownerValue"/> is not 32 bytes.
    /// </exception>
    /// <exception cref="ArgumentOutOfRangeException">
    ///     Thrown when <paramref name="keyLength"/> or <paramref name="revision"/> is out of range.
    /// </exception>
    public static byte[] RecoverUserPassword(
        ReadOnlySpan<byte> paddedOwnerPassword,
        ReadOnlySpan<byte> ownerValue,
        int keyLength,
        int revision)
    {
        RequireLength(ownerValue, PaddedPasswordLength, nameof(ownerValue));

        // Decrypt /O with the owner key: once for revision 2, with round keys 19 down to 0 otherwise
        var ownerKey = ComputeOwnerKey(paddedOwnerPassword, keyLength, revision);
        return revision == 2
            ? Rc4.Transform(ownerKey, ownerValue)
            : ApplyRoundKeys(ownerKey, ownerValue, descending: true);
    }

    /// <summary>
    ///     Computes the per-object key that revisions 2 to 4 use to encrypt one object's strings and streams
    ///     (Algorithm 1).
    /// </summary>
    /// <param name="fileKey">The file encryption key, from 5 to 16 bytes.</param>
    /// <param name="id">The identifier of the indirect object that holds the string or stream.</param>
    /// <param name="aes">True for the AES-128 crypt filter, which adds the <c>sAlT</c> bytes; false for RC4.</param>
    /// <returns>A new array of <c>min(fileKey.Length + 5, 16)</c> bytes holding the object key.</returns>
    /// <exception cref="ArgumentException">Thrown when <paramref name="fileKey"/> is empty.</exception>
    [SuppressMessage("Major Code Smell", "S4790:Using weak hashing algorithms is security-sensitive",
        Justification = "ISO 32000-2 Algorithm 1 mandates MD5 for reading and writing revision 2-4 documents.")]
    public static byte[] ComputeObjectKey(ReadOnlySpan<byte> fileKey, PdfObjectId id, bool aes)
    {
        if (fileKey.IsEmpty)
        {
            throw new ArgumentException("The file encryption key must not be empty.", nameof(fileKey));
        }

        // Steps (a) and (b): the key, the low 3 bytes of the object number and the low 2 bytes of the
        // generation (little-endian), and "sAlT" for AES
        var input = new List<byte>(fileKey.Length + 5 + AesSalt.Length);
        input.AddRange(fileKey);
        input.Add((byte)id.Number);
        input.Add((byte)(id.Number >> 8));
        input.Add((byte)(id.Number >> 16));
        input.Add((byte)id.Generation);
        input.Add((byte)(id.Generation >> 8));
        if (aes)
        {
            input.AddRange(AesSalt);
        }

        // Steps (c) and (d): hash, and use the first n + 5 bytes (at most 16) as the key
        var digest = MD5.HashData(input.ToArray());
        return digest[..Math.Min(fileKey.Length + 5, MaxObjectKeyLength)];
    }

    /// <summary>
    ///     Computes the password hash of revisions 5 and 6 (Algorithm 2.B; a single SHA-256 for revision 5).
    /// </summary>
    /// <remarks>
    ///     The same hash serves to validate a password and to derive the intermediate key that unwraps
    ///     <c>/UE</c> or <c>/OE</c>; the salt selects which. For the owner password, the 48-byte <c>/U</c>
    ///     value takes part in the hash.
    /// </remarks>
    /// <param name="password">The encoded password from <see cref="EncodeUnicodePassword"/>.</param>
    /// <param name="salt">The 8-byte validation salt or key salt.</param>
    /// <param name="userValue">The 48-byte <c>/U</c> value for the owner password; empty for the user password.</param>
    /// <param name="revision">The revision, 5 or 6.</param>
    /// <returns>A new 32-byte array holding the hash.</returns>
    /// <exception cref="ArgumentOutOfRangeException">Thrown when <paramref name="revision"/> is not 5 or 6.</exception>
    /// <exception cref="PdfFormatException">
    ///     Thrown when the revision 6 loop does not end within its limit, which a correct implementation of
    ///     AES makes impossible.
    /// </exception>
    public static byte[] ComputeHash(
        ReadOnlySpan<byte> password,
        ReadOnlySpan<byte> salt,
        ReadOnlySpan<byte> userValue,
        int revision)
    {
        if (revision is not (5 or 6))
        {
            throw new ArgumentOutOfRangeException(nameof(revision), revision, "The revision must be 5 or 6.");
        }

        // Revision 5, and the start of revision 6: SHA-256 of the password, the salt, and the user value
        byte[] input = [.. password, .. salt, .. userValue];
        var k = SHA256.HashData(input);
        if (revision == 5)
        {
            return k;
        }

        // Revision 6: repeatedly encrypt 64 copies of (password, K, user value) with AES-128-CBC, keyed by
        // the first 16 bytes of K with the next 16 bytes as initialization vector, and hash the result with
        // the SHA-2 function that the first 16 encrypted bytes select. K is the whole previous hash (32, 48,
        // or 64 bytes); only the final hash is truncated to 32 bytes
        using var aes = Aes.Create();
        for (var round = 0; round < MaxHashRounds; round++)
        {
            byte[] block = [.. password, .. k, .. userValue];
            var repeated = new byte[block.Length * HashBlockRepeats];
            for (var i = 0; i < HashBlockRepeats; i++)
            {
                block.CopyTo(repeated, i * block.Length);
            }

            aes.Key = k[..AesBlockLength];
            var e = aes.EncryptCbc(repeated, k.AsSpan(AesBlockLength, AesBlockLength), PaddingMode.None);

            // The sum of the first 16 bytes modulo 3 equals the 128-bit big-endian number modulo 3
            var selector = 0;
            for (var i = 0; i < AesBlockLength; i++)
            {
                selector += e[i];
            }

            k = (selector % 3) switch
            {
                0 => SHA256.HashData(e),
                1 => SHA384.HashData(e),
                _ => SHA512.HashData(e),
            };

            // Stop after at least 64 rounds once the last encrypted byte is small enough
            if (round >= MinHashRounds - 1 && e[^1] <= round + 1 - 32)
            {
                return k[..HashLength];
            }
        }

        throw new PdfFormatException("The revision 6 password hash did not terminate.") { Code = PdfErrorCodes.EncryptionInvalid };
    }

    /// <summary>
    ///     Computes the file encryption key of revisions 5 and 6 from a candidate user password (Algorithm 2.A
    ///     with the user password, and Algorithm 11).
    /// </summary>
    /// <param name="password">The encoded password from <see cref="EncodeUnicodePassword"/>.</param>
    /// <param name="userValue">The first 48 bytes of the <c>/U</c> entry.</param>
    /// <param name="userEncryptedKey">The first 32 bytes of the <c>/UE</c> entry.</param>
    /// <param name="revision">The revision, 5 or 6.</param>
    /// <returns>A new 32-byte file encryption key, or null when the password is not the user password.</returns>
    /// <exception cref="ArgumentException">Thrown when a value has the wrong length.</exception>
    /// <exception cref="ArgumentOutOfRangeException">Thrown when <paramref name="revision"/> is not 5 or 6.</exception>
    public static byte[]? TryComputeFileKeyFromUserPassword(
        ReadOnlySpan<byte> password,
        ReadOnlySpan<byte> userValue,
        ReadOnlySpan<byte> userEncryptedKey,
        int revision)
    {
        RequireLength(userValue, UnicodeValueLength, nameof(userValue));
        RequireLength(userEncryptedKey, Aes256KeyLength, nameof(userEncryptedKey));
        return TryComputeUnicodeFileKey(password, userValue, userEncryptedKey, [], revision);
    }

    /// <summary>
    ///     Computes the file encryption key of revisions 5 and 6 from a candidate owner password (Algorithm 2.A
    ///     with the owner password, and Algorithm 12).
    /// </summary>
    /// <param name="password">The encoded password from <see cref="EncodeUnicodePassword"/>.</param>
    /// <param name="ownerValue">The first 48 bytes of the <c>/O</c> entry.</param>
    /// <param name="ownerEncryptedKey">The first 32 bytes of the <c>/OE</c> entry.</param>
    /// <param name="userValue">The first 48 bytes of the <c>/U</c> entry, which takes part in the owner hash.</param>
    /// <param name="revision">The revision, 5 or 6.</param>
    /// <returns>A new 32-byte file encryption key, or null when the password is not the owner password.</returns>
    /// <exception cref="ArgumentException">Thrown when a value has the wrong length.</exception>
    /// <exception cref="ArgumentOutOfRangeException">Thrown when <paramref name="revision"/> is not 5 or 6.</exception>
    public static byte[]? TryComputeFileKeyFromOwnerPassword(
        ReadOnlySpan<byte> password,
        ReadOnlySpan<byte> ownerValue,
        ReadOnlySpan<byte> ownerEncryptedKey,
        ReadOnlySpan<byte> userValue,
        int revision)
    {
        RequireLength(ownerValue, UnicodeValueLength, nameof(ownerValue));
        RequireLength(ownerEncryptedKey, Aes256KeyLength, nameof(ownerEncryptedKey));
        RequireLength(userValue, UnicodeValueLength, nameof(userValue));
        return TryComputeUnicodeFileKey(password, ownerValue, ownerEncryptedKey, userValue, revision);
    }

    /// <summary>
    ///     Computes the <c>/U</c> and <c>/UE</c> values of revisions 5 and 6 for a user password (Algorithm 8), or
    ///     the <c>/O</c> and <c>/OE</c> values for an owner password (Algorithm 9).
    /// </summary>
    /// <remarks>
    ///     <para>
    ///         The value is the password hash with a random validation salt, followed by the validation salt and a
    ///         random key salt; the encrypted key is the file encryption key encrypted with AES-256 (CBC, zero
    ///         initialization vector, no padding) under the hash of the password and the key salt. The salts come from
    ///         the cryptographic random number generator. This is the writing counterpart of
    ///         <see cref="TryComputeFileKeyFromUserPassword"/> and <see cref="TryComputeFileKeyFromOwnerPassword"/>,
    ///         which check it in the other direction.
    ///     </para>
    /// </remarks>
    /// <param name="password">The encoded password from <see cref="EncodeUnicodePassword"/>.</param>
    /// <param name="fileKey">The 32-byte file encryption key.</param>
    /// <param name="userValue">The 48-byte <c>/U</c> value for the owner password; empty for the user password.</param>
    /// <param name="revision">The revision, 5 or 6.</param>
    /// <returns>The 48-byte <c>/U</c> or <c>/O</c> value, and the 32-byte <c>/UE</c> or <c>/OE</c> value.</returns>
    /// <exception cref="ArgumentException">Thrown when the key or the user value has the wrong length.</exception>
    /// <exception cref="ArgumentOutOfRangeException">Thrown when <paramref name="revision"/> is not 5 or 6.</exception>
    public static (byte[] Value, byte[] EncryptedKey) ComputeUnicodePasswordValues(
        ReadOnlySpan<byte> password,
        ReadOnlySpan<byte> fileKey,
        ReadOnlySpan<byte> userValue,
        int revision)
    {
        RequireLength(fileKey, Aes256KeyLength, nameof(fileKey));
        if (!userValue.IsEmpty)
        {
            RequireLength(userValue, UnicodeValueLength, nameof(userValue));
        }

        // The hash with the validation salt proves a password; the hash with the key salt wraps the file key. The wrap
        // uses AES-256 in CBC mode with a zero initialization vector, as ISO 32000-2 Algorithms 8 and 9 prescribe: the
        // key is unique (it comes from a random salt) and only one key-sized message is ever encrypted under it, so the
        // fixed vector reveals nothing
        var validationSalt = RandomNumberGenerator.GetBytes(SaltLength);
        var keySalt = RandomNumberGenerator.GetBytes(SaltLength);
        byte[] value = [.. ComputeHash(password, validationSalt, userValue, revision), .. validationSalt, .. keySalt];
        using var aes = Aes.Create();
        aes.Key = ComputeHash(password, keySalt, userValue, revision);
        return (value, aes.EncryptCbc(fileKey, new byte[AesBlockLength], PaddingMode.None));
    }

    /// <summary>
    ///     Computes the <c>/Perms</c> value of revisions 5 and 6 (Algorithm 10).
    /// </summary>
    /// <remarks>
    ///     The 16-byte block holds the permissions, a flag for <c>/EncryptMetadata</c>, the letters <c>adb</c>, and four
    ///     random bytes, and is encrypted with the file key in AES-256 ECB mode without padding, so that a reader can
    ///     check that <c>/P</c> and <c>/EncryptMetadata</c> were not changed. Readers do not need it to open a file.
    /// </remarks>
    /// <param name="permissions">The <c>/P</c> entry as a signed 32-bit value.</param>
    /// <param name="encryptMetadata">The <c>/EncryptMetadata</c> entry.</param>
    /// <param name="fileKey">The 32-byte file encryption key.</param>
    /// <returns>A new 16-byte array holding the <c>/Perms</c> value.</returns>
    /// <exception cref="ArgumentException">Thrown when the key is not 32 bytes.</exception>
    [SuppressMessage("Security", "S5542:Encryption algorithms should be used with secure mode and padding scheme",
        Justification = "ISO 32000-2 Algorithm 10 mandates AES-256 in ECB mode for the single 16-byte /Perms block, which holds no repeated data.")]
    [SuppressMessage("Major Code Smell", "S5547:Cipher algorithms should be robust",
        Justification = "AES-256 is a robust cipher; the ECB mode of the single /Perms block is mandated by ISO 32000-2 Algorithm 10.")]
    public static byte[] ComputePermsValue(int permissions, bool encryptMetadata, ReadOnlySpan<byte> fileKey)
    {
        RequireLength(fileKey, Aes256KeyLength, nameof(fileKey));

        // Bytes 0 to 3: P little-endian; 4 to 7: 0xFF; 8: T or F; 9 to 11: adb; 12 to 15: random
        var block = new byte[AesBlockLength];
        BinaryPrimitives.WriteInt32LittleEndian(block, permissions);
        block.AsSpan(4, 4).Fill(0xFF);
        block[8] = (byte)(encryptMetadata ? 'T' : 'F');
        "adb"u8.CopyTo(block.AsSpan(9));
        RandomNumberGenerator.Fill(block.AsSpan(12));
        using var aes = Aes.Create();
        aes.Key = fileKey.ToArray();
        return aes.EncryptEcb(block, PaddingMode.None);
    }

    /// <summary>
    ///     Validates a password against an <c>/O</c> or <c>/U</c> value of revisions 5 and 6 and, when it
    ///     matches, unwraps the file encryption key from the matching <c>/OE</c> or <c>/UE</c> value.
    /// </summary>
    /// <param name="password">The encoded password.</param>
    /// <param name="value">The 48-byte <c>/O</c> or <c>/U</c> value: hash, validation salt, key salt.</param>
    /// <param name="encryptedKey">The 32-byte <c>/OE</c> or <c>/UE</c> value.</param>
    /// <param name="userValue">The 48-byte <c>/U</c> value for the owner password; empty for the user password.</param>
    /// <param name="revision">The revision, 5 or 6.</param>
    /// <returns>A new 32-byte file encryption key, or null when the password does not match.</returns>
    private static byte[]? TryComputeUnicodeFileKey(
        ReadOnlySpan<byte> password,
        ReadOnlySpan<byte> value,
        ReadOnlySpan<byte> encryptedKey,
        ReadOnlySpan<byte> userValue,
        int revision)
    {
        // Validate: the hash with the validation salt must equal the stored hash
        var hash = value[..HashLength];
        var validationSalt = value.Slice(HashLength, SaltLength);
        var keySalt = value.Slice(HashLength + SaltLength, SaltLength);
        if (!CryptographicOperations.FixedTimeEquals(ComputeHash(password, validationSalt, userValue, revision), hash))
        {
            return null;
        }

        // Unwrap: the hash with the key salt is the AES-256 key that decrypts /UE or /OE (CBC, zero
        // initialization vector, no padding) into the file encryption key
        var intermediateKey = ComputeHash(password, keySalt, userValue, revision);
        using var aes = Aes.Create();
        aes.Key = intermediateKey;
        return aes.DecryptCbc(encryptedKey, new byte[AesBlockLength], PaddingMode.None);
    }

    /// <summary>
    ///     Computes the RC4 key that encrypts the user password into <c>/O</c> (Algorithm 3 steps (a) to (d)).
    /// </summary>
    /// <param name="paddedOwnerPassword">The 32-byte padded owner password.</param>
    /// <param name="keyLength">The key length in bytes.</param>
    /// <param name="revision">The revision, from 2 to 4.</param>
    /// <returns>A new array of <paramref name="keyLength"/> bytes holding the owner key.</returns>
    [SuppressMessage("Major Code Smell", "S4790:Using weak hashing algorithms is security-sensitive",
        Justification = "ISO 32000-2 Algorithm 3 mandates MD5 for reading and writing revision 2-4 documents.")]
    private static byte[] ComputeOwnerKey(ReadOnlySpan<byte> paddedOwnerPassword, int keyLength, int revision)
    {
        RequireLength(paddedOwnerPassword, PaddedPasswordLength, nameof(paddedOwnerPassword));
        RequireLegacyParameters(keyLength, revision);

        var digest = MD5.HashData(paddedOwnerPassword);
        digest = RehashForRevision(digest, keyLength, revision);
        return digest[..keyLength];
    }

    /// <summary>
    ///     Rehashes the first bytes of an MD5 digest 50 times for revision 3 and later (Algorithm 2 step (g)
    ///     and Algorithm 3 step (c)).
    /// </summary>
    /// <param name="digest">The 16-byte digest.</param>
    /// <param name="keyLength">The number of leading bytes hashed in each round.</param>
    /// <param name="revision">The revision; revision 2 does not rehash.</param>
    /// <returns>The final digest; the same array for revision 2.</returns>
    [SuppressMessage("Major Code Smell", "S4790:Using weak hashing algorithms is security-sensitive",
        Justification = "ISO 32000-2 Algorithms 2 and 3 mandate MD5 for reading and writing revision 3-4 documents.")]
    private static byte[] RehashForRevision(byte[] digest, int keyLength, int revision)
    {
        if (revision >= 3)
        {
            for (var i = 0; i < Md5Rounds; i++)
            {
                digest = MD5.HashData(digest.AsSpan(0, keyLength));
            }
        }

        return digest;
    }

    /// <summary>
    ///     Applies RC4 with a key and its 19 variants (each byte combined with the round number by exclusive
    ///     or), as Algorithms 3, 5, and 7 do for revision 3 and later.
    /// </summary>
    /// <param name="key">The base key; round 0 uses it unchanged.</param>
    /// <param name="data">The data to transform.</param>
    /// <param name="descending">
    ///     False to apply rounds 0 to 19 (encryption, Algorithms 3 and 5); true to apply rounds 19 down to 0
    ///     (decryption, Algorithm 7).
    /// </param>
    /// <returns>A new array holding the transformed data.</returns>
    private static byte[] ApplyRoundKeys(ReadOnlySpan<byte> key, ReadOnlySpan<byte> data, bool descending)
    {
        var result = data.ToArray();
        var roundKey = new byte[key.Length];
        for (var step = 0; step <= Rc4Rounds; step++)
        {
            var round = descending ? Rc4Rounds - step : step;
            for (var i = 0; i < key.Length; i++)
            {
                roundKey[i] = (byte)(key[i] ^ round);
            }

            result = Rc4.Transform(roundKey, result);
        }

        return result;
    }

    /// <summary>
    ///     Checks the key length and revision of the algorithms for revisions 2 to 4.
    /// </summary>
    /// <param name="keyLength">The key length in bytes; 5 for revision 2, from 5 to 16 otherwise.</param>
    /// <param name="revision">The revision, from 2 to 4.</param>
    /// <exception cref="ArgumentOutOfRangeException">Thrown when either value is out of range.</exception>
    private static void RequireLegacyParameters(int keyLength, int revision)
    {
        if (revision is < 2 or > 4)
        {
            throw new ArgumentOutOfRangeException(nameof(revision), revision, "The revision must be from 2 to 4.");
        }

        if (keyLength is < 5 or > 16)
        {
            throw new ArgumentOutOfRangeException(nameof(keyLength), keyLength, "The key length must be from 5 to 16 bytes.");
        }
    }

    /// <summary>
    ///     Checks that a value has exactly the length an algorithm requires.
    /// </summary>
    /// <param name="value">The value.</param>
    /// <param name="length">The required length in bytes.</param>
    /// <param name="name">The parameter name for the exception.</param>
    /// <exception cref="ArgumentException">Thrown when the length differs.</exception>
    private static void RequireLength(ReadOnlySpan<byte> value, int length, string name)
    {
        if (value.Length != length)
        {
            throw new ArgumentException($"The value must be {length} bytes long.", name);
        }
    }

    /// <summary>
    ///     Builds the reverse PDFDocEncoding table from the decoding table of <see cref="PdfString"/>.
    /// </summary>
    /// <returns>The code of every character PDFDocEncoding can represent.</returns>
    private static Dictionary<char, byte> CreatePdfDocEncodingCodes()
    {
        // Decode every code once; undefined codes decode to the replacement character and are skipped
        var codes = new Dictionary<char, byte>();
        Span<byte> code = stackalloc byte[1];
        for (var value = 0; value <= byte.MaxValue; value++)
        {
            code[0] = (byte)value;
            var c = PdfDocEncoding.Decode(code)[0];
            if (c != (char)Rune.ReplacementChar.Value)
            {
                codes.TryAdd(c, (byte)value);
            }
        }

        return codes;
    }

    /// <summary>
    ///     Tests whether a character is a non-ASCII space (RFC 3454 table C.1.2), which SASLprep maps to a
    ///     space.
    /// </summary>
    /// <param name="c">The character.</param>
    /// <returns>True for a non-ASCII space character.</returns>
    private static bool IsNonAsciiSpace(char c) =>
        c is '\u00A0' or '\u1680' or (>= '\u2000' and <= '\u200B') or '\u202F' or '\u205F' or '\u3000';

    /// <summary>
    ///     Tests whether a character is "commonly mapped to nothing" (RFC 3454 table B.1), which SASLprep
    ///     removes.
    /// </summary>
    /// <param name="c">The character.</param>
    /// <returns>True for a character that SASLprep removes.</returns>
    private static bool IsMappedToNothing(char c) =>
        c is '\u00AD' or '\u034F' or '\u1806' or (>= '\u180B' and <= '\u180D') or (>= '\u200C' and <= '\u200D')
            or '\u2060' or (>= '\uFE00' and <= '\uFE0F') or (char)0xFEFF;
}
