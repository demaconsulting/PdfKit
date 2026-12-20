using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using DemaConsulting.PdfKit.Objects;

namespace DemaConsulting.PdfKit.Core.Tests.TestSupport;

/// <summary>
///     A test-only encryptor for the PDF Standard security handler, independent of the production code.
/// </summary>
/// <remarks>
///     <para>
///         The security tests need encrypted data whose correctness does not depend on the code under test,
///         otherwise a defect shared by encryption and decryption would go unnoticed. This class implements the
///         encrypting direction of ISO 32000-2 §7.6 on its own: its RC4, the Algorithm 2 file key, the
///         Algorithm 3 <c>/O</c> value, the Algorithm 4 and 5 <c>/U</c> values, the Algorithm 1 object key, the
///         Algorithm 2.B hash, and the <c>/U</c>, <c>/UE</c>, <c>/O</c>, and <c>/OE</c> values of revisions 5
///         and 6 are written from the standard (ported from the CanvasNet test suite, same owner, MIT) and share
///         no code with <c>DemaConsulting.PdfKit.Security</c>. The pypdf-generated fixtures and the RFC 6229
///         vectors provide further, fully external evidence.
///     </para>
///     <para>
///         An instance describes one encryption dictionary: <see cref="EncryptDictionary"/> as an object and
///         <see cref="EncryptDictionaryText"/> as PDF syntax, plus the trailer <see cref="TrailerId"/>.
///         <see cref="EncryptString"/> and <see cref="EncryptStream"/> encrypt data the way a writer would for a
///         given object. Passwords are encoded as Latin-1 (revisions 2 to 4) or UTF-8 (revisions 5 and 6), so
///         tests use passwords whose encoding is unambiguous. Instances are immutable; the AES initialization
///         vectors are derived from the object number, so output is deterministic.
///     </para>
/// </remarks>
internal sealed class PdfTestEncryptor
{
    /// <summary>
    ///     The default permissions value: printing and copying allowed, as many writers produce.
    /// </summary>
    public const int DefaultPermissions = -3904;

    /// <summary>
    ///     The password padding string of ISO 32000-2 Algorithm 2 step (a), written out independently.
    /// </summary>
    private static readonly byte[] PasswordPadding =
    [
        0x28, 0xBF, 0x4E, 0x5E, 0x4E, 0x75, 0x8A, 0x41, 0x64, 0x00, 0x4E, 0x56, 0xFF, 0xFA, 0x01, 0x08,
        0x2E, 0x2E, 0x00, 0xB6, 0xD0, 0x68, 0x3E, 0x80, 0x2F, 0x0C, 0xA9, 0xFE, 0x64, 0x53, 0x69, 0x7A,
    ];

    /// <summary>
    ///     The cipher of each crypt filter name, including the predefined <c>Identity</c> filter.
    /// </summary>
    private readonly Dictionary<string, string> _methods;

    /// <summary>
    ///     The name of the crypt filter used for strings.
    /// </summary>
    private readonly string _stringFilter;

    /// <summary>
    ///     The name of the crypt filter used for streams.
    /// </summary>
    private readonly string _streamFilter;

    /// <summary>
    ///     Initializes a new instance of the <see cref="PdfTestEncryptor"/> class.
    /// </summary>
    /// <param name="encryptDictionary">The encryption dictionary.</param>
    /// <param name="fileKey">The file encryption key.</param>
    /// <param name="methods">The cipher of each crypt filter name.</param>
    /// <param name="stringFilter">The crypt filter name for strings.</param>
    /// <param name="streamFilter">The crypt filter name for streams.</param>
    private PdfTestEncryptor(
        PdfDictionary encryptDictionary,
        byte[] fileKey,
        Dictionary<string, string> methods,
        string stringFilter,
        string streamFilter)
    {
        EncryptDictionary = encryptDictionary;
        FileKey = fileKey;
        _methods = methods;
        _stringFilter = stringFilter;
        _streamFilter = streamFilter;
    }

    /// <summary>
    ///     Gets the first (and second) element of the trailer <c>/ID</c> that every test document uses.
    /// </summary>
    public static byte[] DocumentId { get; } = [.. Enumerable.Range(0, 16).Select(i => (byte)(0x10 + i))];

    /// <summary>
    ///     Gets the trailer <c>/ID</c> entry in PDF syntax, ready to add to a trailer.
    /// </summary>
    public static string TrailerId { get; } = $"/ID [{Hex(DocumentId)} {Hex(DocumentId)}]";

    /// <summary>
    ///     Gets the encryption dictionary. Tests must not modify it.
    /// </summary>
    public PdfDictionary EncryptDictionary { get; }

    /// <summary>
    ///     Gets the encryption dictionary in PDF syntax, ready to write as an indirect object.
    /// </summary>
    public string EncryptDictionaryText => ToPdfText(EncryptDictionary);

    /// <summary>
    ///     Gets the file encryption key.
    /// </summary>
    public byte[] FileKey { get; }

    /// <summary>
    ///     Creates an RC4 encryptor of revision 2 (<c>/V 1</c>, 40-bit key) or revision 3 (<c>/V 2</c>).
    /// </summary>
    /// <param name="revision">The revision, 2 or 3.</param>
    /// <param name="keyBits">The key length in bits; 40 for revision 2, a multiple of 8 up to 128 otherwise.</param>
    /// <param name="userPassword">The user password (ASCII).</param>
    /// <param name="ownerPassword">The owner password (ASCII); empty means the same as the user password.</param>
    /// <param name="permissions">The <c>/P</c> value.</param>
    /// <returns>The encryptor.</returns>
    public static PdfTestEncryptor CreateRc4(
        int revision,
        int keyBits,
        string userPassword,
        string ownerPassword,
        int permissions = DefaultPermissions)
    {
        // Version 1 is the 40-bit form; version 2 states the key length
        var keyLength = keyBits / 8;
        var (owner, user, fileKey) = ComputeLegacyValues(revision, keyLength, userPassword, ownerPassword, permissions, encryptMetadata: true);
        var dictionary = new PdfDictionary
        {
            { "Filter", new PdfName("Standard") },
            { "V", new PdfInteger(revision == 2 ? 1 : 2) },
            { "R", new PdfInteger(revision) },
            { "Length", new PdfInteger(keyBits) },
            { "O", HexString(owner) },
            { "U", HexString(user) },
            { "P", new PdfInteger(permissions) },
        };

        var methods = new Dictionary<string, string> { ["Identity"] = "None", ["RC4"] = "V2" };
        return new PdfTestEncryptor(dictionary, fileKey, methods, "RC4", "RC4");
    }

    /// <summary>
    ///     Creates a version 4 (revision 4) encryptor with named crypt filters.
    /// </summary>
    /// <param name="method">The crypt filter method, <c>V2</c> (RC4) or <c>AESV2</c>.</param>
    /// <param name="userPassword">The user password (ASCII).</param>
    /// <param name="ownerPassword">The owner password (ASCII); empty means the same as the user password.</param>
    /// <param name="encryptMetadata">The <c>/EncryptMetadata</c> value; written only when false.</param>
    /// <param name="filterName">The name of the defined crypt filter.</param>
    /// <param name="stringFilter">The <c>/StrF</c> filter name; defaults to <paramref name="filterName"/>.</param>
    /// <param name="streamFilter">The <c>/StmF</c> filter name; defaults to <paramref name="filterName"/>.</param>
    /// <param name="embeddedFileFilter">The <c>/EFF</c> filter name; omitted when null.</param>
    /// <param name="keyBits">The key length in bits; 128 for AESV2.</param>
    /// <param name="padShortKey">
    ///     Whether a file key shorter than 16 bytes is zero-padded to 16 bytes after the passwords are computed, as
    ///     Acrobat does for an RC4 <c>/V 4</c> document (the key the objects are encrypted with); the passwords
    ///     themselves always use the short key.
    /// </param>
    /// <param name="authEvent">The <c>/AuthEvent</c> of the defined crypt filter, <c>DocOpen</c> or <c>EFOpen</c>.</param>
    /// <returns>The encryptor.</returns>
    public static PdfTestEncryptor CreateVersion4(
        string method,
        string userPassword,
        string ownerPassword,
        bool encryptMetadata = true,
        string filterName = "StdCF",
        string? stringFilter = null,
        string? streamFilter = null,
        string? embeddedFileFilter = null,
        int keyBits = 128,
        bool padShortKey = true,
        string authEvent = "DocOpen")
    {
        const int permissions = DefaultPermissions;
        var (owner, user, fileKey) = ComputeLegacyValues(4, keyBits / 8, userPassword, ownerPassword, permissions, encryptMetadata);
        if (padShortKey && fileKey.Length < 16)
        {
            // The authentication values above used the short key; the object keys use the padded one
            fileKey = [.. fileKey, .. new byte[16 - fileKey.Length]];
        }

        stringFilter ??= filterName;
        streamFilter ??= filterName;

        // One defined crypt filter, selected for strings, streams, and optionally embedded files
        var dictionary = new PdfDictionary
        {
            { "Filter", new PdfName("Standard") },
            { "V", new PdfInteger(4) },
            { "R", new PdfInteger(4) },
            { "Length", new PdfInteger(keyBits) },
            { "O", HexString(owner) },
            { "U", HexString(user) },
            { "P", new PdfInteger(permissions) },
            {
                "CF", new PdfDictionary
                {
                    {
                        filterName, new PdfDictionary
                        {
                            { "CFM", new PdfName(method) },
                            { "AuthEvent", new PdfName(authEvent) },
                            { "Length", new PdfInteger(keyBits / 8) },
                        }
                    },
                }
            },
            { "StmF", new PdfName(streamFilter) },
            { "StrF", new PdfName(stringFilter) },
        };
        if (embeddedFileFilter is not null)
        {
            dictionary.Add("EFF", new PdfName(embeddedFileFilter));
        }

        if (!encryptMetadata)
        {
            dictionary.Add("EncryptMetadata", PdfBoolean.False);
        }

        var methods = new Dictionary<string, string> { ["Identity"] = "None", [filterName] = method };
        return new PdfTestEncryptor(dictionary, fileKey, methods, stringFilter, streamFilter);
    }

    /// <summary>
    ///     Creates an AES-256 encryptor of revision 5 or 6 (<c>/V 5</c>, <c>/AESV3</c>).
    /// </summary>
    /// <param name="revision">The revision, 5 or 6.</param>
    /// <param name="userPassword">The user password (UTF-8 encoded as given).</param>
    /// <param name="ownerPassword">The owner password (UTF-8 encoded as given).</param>
    /// <param name="stringFilter">The <c>/StrF</c> filter name, <c>StdCF</c> or <c>Identity</c>; defaults to <c>StdCF</c>.</param>
    /// <param name="streamFilter">The <c>/StmF</c> filter name, <c>StdCF</c> or <c>Identity</c>; defaults to <c>StdCF</c>.</param>
    /// <param name="embeddedFileFilter">The <c>/EFF</c> filter name; omitted when null.</param>
    /// <param name="authEvent">
    ///     The <c>/AuthEvent</c> of the crypt filter, <c>DocOpen</c> or <c>EFOpen</c>; written only when it is not the
    ///     default <c>DocOpen</c>.
    /// </param>
    /// <returns>The encryptor.</returns>
    public static PdfTestEncryptor CreateAes256(
        int revision,
        string userPassword,
        string ownerPassword,
        string? stringFilter = null,
        string? streamFilter = null,
        string? embeddedFileFilter = null,
        string authEvent = "DocOpen")
    {
        const int permissions = DefaultPermissions;
        byte[] fileKey = [.. Enumerable.Range(0, 32).Select(i => (byte)(0x40 + i))];

        // /U and /UE: the user hash over the validation salt, and the file key wrapped with the key-salt hash
        var userBytes = Encoding.UTF8.GetBytes(userPassword);
        byte[] userValidationSalt = [.. Enumerable.Range(0, 8).Select(i => (byte)(0x50 + i))];
        byte[] userKeySalt = [.. Enumerable.Range(0, 8).Select(i => (byte)(0x60 + i))];
        byte[] user = [.. Hash(revision, userBytes, userValidationSalt, []), .. userValidationSalt, .. userKeySalt];
        var userEncrypted = AesEncryptNoPadding(Hash(revision, userBytes, userKeySalt, []), fileKey);

        // /O and /OE: the same with the owner password, hashing the 48-byte /U value as well
        var ownerBytes = Encoding.UTF8.GetBytes(ownerPassword);
        byte[] ownerValidationSalt = [.. Enumerable.Range(0, 8).Select(i => (byte)(0x80 + i))];
        byte[] ownerKeySalt = [.. Enumerable.Range(0, 8).Select(i => (byte)(0x90 + i))];
        byte[] owner = [.. Hash(revision, ownerBytes, ownerValidationSalt, user), .. ownerValidationSalt, .. ownerKeySalt];
        var ownerEncrypted = AesEncryptNoPadding(Hash(revision, ownerBytes, ownerKeySalt, user), fileKey);

        // /Perms: the permissions, the metadata flag, and "adb", encrypted with the file key
        byte[] perms = [.. BitConverter.GetBytes(permissions), 0xFF, 0xFF, 0xFF, 0xFF, (byte)'T', (byte)'a', (byte)'d', (byte)'b', 1, 2, 3, 4];
        using var aes = Aes.Create();
        aes.Key = fileKey;
        var encryptedPerms = aes.EncryptEcb(perms, PaddingMode.None);

        stringFilter ??= "StdCF";
        streamFilter ??= "StdCF";
        var cryptFilter = new PdfDictionary { { "CFM", new PdfName("AESV3") }, { "Length", new PdfInteger(32) } };
        if (authEvent != "DocOpen")
        {
            cryptFilter.Add("AuthEvent", new PdfName(authEvent));
        }

        var dictionary = new PdfDictionary
        {
            { "Filter", new PdfName("Standard") },
            { "V", new PdfInteger(5) },
            { "R", new PdfInteger(revision) },
            { "Length", new PdfInteger(256) },
            { "O", HexString(owner) },
            { "U", HexString(user) },
            { "OE", HexString(ownerEncrypted) },
            { "UE", HexString(userEncrypted) },
            { "P", new PdfInteger(permissions) },
            { "Perms", HexString(encryptedPerms) },
            { "CF", new PdfDictionary { { "StdCF", cryptFilter } } },
            { "StmF", new PdfName(streamFilter) },
            { "StrF", new PdfName(stringFilter) },
        };
        if (embeddedFileFilter is not null)
        {
            dictionary.Add("EFF", new PdfName(embeddedFileFilter));
        }

        var methods = new Dictionary<string, string> { ["Identity"] = "None", ["StdCF"] = "AESV3" };
        return new PdfTestEncryptor(dictionary, fileKey, methods, stringFilter, streamFilter);
    }

    /// <summary>
    ///     Encrypts the bytes of a string held by an indirect object, using the string crypt filter.
    /// </summary>
    /// <param name="number">The object number.</param>
    /// <param name="generation">The generation number.</param>
    /// <param name="plain">The plain bytes.</param>
    /// <returns>The encrypted bytes.</returns>
    public byte[] EncryptString(int number, int generation, byte[] plain) =>
        Encrypt(_methods[_stringFilter], number, generation, plain);

    /// <summary>
    ///     Encrypts the data of a stream object, using the stream crypt filter or a named one.
    /// </summary>
    /// <param name="number">The object number.</param>
    /// <param name="generation">The generation number.</param>
    /// <param name="plain">The plain data.</param>
    /// <param name="filterName">The crypt filter name; null for the stream crypt filter.</param>
    /// <returns>The encrypted data.</returns>
    public byte[] EncryptStream(int number, int generation, byte[] plain, string? filterName = null) =>
        Encrypt(_methods[filterName ?? _streamFilter], number, generation, plain);

    /// <summary>
    ///     Formats bytes as a PDF hexadecimal string.
    /// </summary>
    /// <param name="bytes">The bytes.</param>
    /// <returns>The string, for example <c>&lt;0A1B&gt;</c>.</returns>
    public static string Hex(byte[] bytes) => "<" + Convert.ToHexString(bytes) + ">";

    /// <summary>
    ///     Writes a simple object (names, numbers, booleans, strings, arrays, dictionaries) as PDF syntax.
    /// </summary>
    /// <param name="value">The object.</param>
    /// <returns>The PDF syntax; strings are written in hexadecimal.</returns>
    /// <exception cref="NotSupportedException">Thrown for an object type the tests do not need.</exception>
    public static string ToPdfText(PdfObject value) => value switch
    {
        PdfName name => "/" + name.Value,
        PdfInteger integer => integer.Value.ToString(CultureInfo.InvariantCulture),
        PdfBoolean boolean => boolean.Value ? "true" : "false",
        PdfString text => Hex(text.Bytes.ToArray()),
        PdfReference reference => $"{reference.Id.Number} {reference.Id.Generation} R",
        PdfArray array => "[" + string.Join(" ", array.Select(ToPdfText)) + "]",
        PdfDictionary dictionary => "<< " + string.Join(" ", dictionary.Select(e => $"/{e.Key.Value} {ToPdfText(e.Value)}")) + " >>",
        _ => throw new NotSupportedException($"The test serializer does not write {value.GetType().Name}."),
    };

    /// <summary>
    ///     The RC4 stream cipher, written independently of the production implementation.
    /// </summary>
    /// <param name="key">The key.</param>
    /// <param name="data">The data.</param>
    /// <returns>The transformed data.</returns>
    public static byte[] Rc4(byte[] key, byte[] data)
    {
        var state = new byte[256];
        for (var i = 0; i < 256; i++)
        {
            state[i] = (byte)i;
        }

        var j = 0;
        for (var i = 0; i < 256; i++)
        {
            j = (j + state[i] + key[i % key.Length]) & 0xFF;
            (state[i], state[j]) = (state[j], state[i]);
        }

        var output = new byte[data.Length];
        var x = 0;
        j = 0;
        for (var n = 0; n < data.Length; n++)
        {
            x = (x + 1) & 0xFF;
            j = (j + state[x]) & 0xFF;
            (state[x], state[j]) = (state[j], state[x]);
            output[n] = (byte)(data[n] ^ state[(state[x] + state[j]) & 0xFF]);
        }

        return output;
    }

    /// <summary>
    ///     Encrypts data of one object with a crypt filter method.
    /// </summary>
    /// <param name="method">The method: <c>None</c>, <c>V2</c>, <c>AESV2</c>, or <c>AESV3</c>.</param>
    /// <param name="number">The object number.</param>
    /// <param name="generation">The generation number.</param>
    /// <param name="plain">The plain data.</param>
    /// <returns>The encrypted data.</returns>
    private byte[] Encrypt(string method, int number, int generation, byte[] plain)
    {
        byte[] iv = [.. Enumerable.Range(0, 16).Select(i => (byte)((number * 31) + i))];
        return method switch
        {
            "None" => plain,
            "V2" => Rc4(ObjectKey(number, generation, aes: false), plain),
            "AESV2" => AesEncryptWithIv(ObjectKey(number, generation, aes: true), iv, plain),
            "AESV3" => AesEncryptWithIv(FileKey, iv, plain),
            _ => throw new NotSupportedException($"The test encryptor does not support /{method}."),
        };
    }

    /// <summary>
    ///     Computes the Algorithm 1 object key.
    /// </summary>
    /// <param name="number">The object number.</param>
    /// <param name="generation">The generation number.</param>
    /// <param name="aes">True to append <c>sAlT</c>.</param>
    /// <returns>The object key.</returns>
    private byte[] ObjectKey(int number, int generation, bool aes)
    {
        byte[] input =
        [
            .. FileKey,
            (byte)number, (byte)(number >> 8), (byte)(number >> 16),
            (byte)generation, (byte)(generation >> 8),
            .. aes ? "sAlT"u8.ToArray() : Array.Empty<byte>(),
        ];
        return MD5.HashData(input).Take(Math.Min(FileKey.Length + 5, 16)).ToArray();
    }

    /// <summary>
    ///     Computes the <c>/O</c> value, <c>/U</c> value, and file key of revisions 2 to 4.
    /// </summary>
    /// <param name="revision">The revision.</param>
    /// <param name="keyLength">The key length in bytes.</param>
    /// <param name="userPassword">The user password.</param>
    /// <param name="ownerPassword">The owner password; empty means the user password.</param>
    /// <param name="permissions">The permissions.</param>
    /// <param name="encryptMetadata">The metadata flag.</param>
    /// <returns>The values.</returns>
    private static (byte[] Owner, byte[] User, byte[] FileKey) ComputeLegacyValues(
        int revision,
        int keyLength,
        string userPassword,
        string ownerPassword,
        int permissions,
        bool encryptMetadata)
    {
        var paddedUser = Pad(userPassword);
        var paddedOwner = Pad(ownerPassword.Length > 0 ? ownerPassword : userPassword);

        // Algorithm 3: the owner key encrypts the padded user password
        var ownerKey = Md5Rounds(MD5.HashData(paddedOwner), keyLength, revision);
        var owner = Rc4(ownerKey, paddedUser);
        if (revision >= 3)
        {
            for (var round = 1; round <= 19; round++)
            {
                owner = Rc4([.. ownerKey.Select(b => (byte)(b ^ round))], owner);
            }
        }

        // Algorithm 2: the file key from the padded user password and the other entries
        byte[] keyInput =
        [
            .. paddedUser, .. owner, .. BitConverter.GetBytes(permissions), .. DocumentId,
            .. revision >= 4 && !encryptMetadata ? new byte[] { 0xFF, 0xFF, 0xFF, 0xFF } : Array.Empty<byte>(),
        ];
        var fileKey = Md5Rounds(MD5.HashData(keyInput), keyLength, revision);

        // Algorithms 4 and 5: the user value, with arbitrary padding after the significant 16 bytes
        byte[] user;
        if (revision == 2)
        {
            user = Rc4(fileKey, PasswordPadding);
        }
        else
        {
            var value = Rc4(fileKey, MD5.HashData([.. PasswordPadding, .. DocumentId]));
            for (var round = 1; round <= 19; round++)
            {
                value = Rc4([.. fileKey.Select(b => (byte)(b ^ round))], value);
            }

            user = [.. value, .. Enumerable.Range(0, 16).Select(i => (byte)(0xAA + i))];
        }

        return (owner, user, fileKey);
    }

    /// <summary>
    ///     Pads a Latin-1 password to 32 bytes.
    /// </summary>
    /// <param name="password">The password.</param>
    /// <returns>The padded password.</returns>
    private static byte[] Pad(string password) =>
        [.. Encoding.Latin1.GetBytes(password).Concat(PasswordPadding).Take(32)];

    /// <summary>
    ///     Truncates an MD5 digest to the key length, after 50 more rounds for revision 3 and later.
    /// </summary>
    /// <param name="digest">The first digest.</param>
    /// <param name="keyLength">The key length in bytes.</param>
    /// <param name="revision">The revision.</param>
    /// <returns>The key.</returns>
    private static byte[] Md5Rounds(byte[] digest, int keyLength, int revision)
    {
        if (revision >= 3)
        {
            for (var i = 0; i < 50; i++)
            {
                digest = MD5.HashData(digest.Take(keyLength).ToArray());
            }
        }

        return digest.Take(keyLength).ToArray();
    }

    /// <summary>
    ///     Computes the password hash of revision 5 (SHA-256) or revision 6 (Algorithm 2.B).
    /// </summary>
    /// <param name="revision">The revision.</param>
    /// <param name="password">The password bytes.</param>
    /// <param name="salt">The salt.</param>
    /// <param name="userValue">The 48-byte user value for the owner hash; empty otherwise.</param>
    /// <returns>The 32-byte hash.</returns>
    private static byte[] Hash(int revision, byte[] password, byte[] salt, byte[] userValue)
    {
        var k = SHA256.HashData([.. password, .. salt, .. userValue]);
        if (revision == 5)
        {
            return k;
        }

        var round = 0;
        while (true)
        {
            byte[] oneCopy = [.. password, .. k, .. userValue];
            var k1 = Enumerable.Repeat(oneCopy, 64).SelectMany(b => b).ToArray();

            using var aes = Aes.Create();
            aes.Key = k[..16];
            var e = aes.EncryptCbc(k1, k[16..32], PaddingMode.None);

            var sum = e.Take(16).Sum(b => b);
            k = (sum % 3) switch
            {
                0 => SHA256.HashData(e),
                1 => SHA384.HashData(e),
                _ => SHA512.HashData(e),
            };

            round++;
            if (round >= 64 && e[^1] <= round - 32)
            {
                return k[..32];
            }
        }
    }

    /// <summary>
    ///     Encrypts exactly whole blocks with AES-256-CBC, a zero initialization vector, and no padding.
    /// </summary>
    /// <param name="key">The key.</param>
    /// <param name="data">The data.</param>
    /// <returns>The encrypted data.</returns>
    private static byte[] AesEncryptNoPadding(byte[] key, byte[] data)
    {
        using var aes = Aes.Create();
        aes.Key = key;
        return aes.EncryptCbc(data, new byte[16], PaddingMode.None);
    }

    /// <summary>
    ///     Encrypts data with AES-CBC and PKCS #7 padding, prefixed by its initialization vector.
    /// </summary>
    /// <param name="key">The key.</param>
    /// <param name="iv">The initialization vector.</param>
    /// <param name="data">The data.</param>
    /// <returns>The initialization vector followed by the encrypted data.</returns>
    public static byte[] AesEncryptWithIv(byte[] key, byte[] iv, byte[] data)
    {
        using var aes = Aes.Create();
        aes.Key = key;
        return [.. iv, .. aes.EncryptCbc(data, iv, PaddingMode.PKCS7)];
    }

    /// <summary>
    ///     Creates a hexadecimal string object.
    /// </summary>
    /// <param name="bytes">The bytes.</param>
    /// <returns>The string.</returns>
    private static PdfString HexString(byte[] bytes) => new(bytes, PdfStringFormat.Hexadecimal);
}
