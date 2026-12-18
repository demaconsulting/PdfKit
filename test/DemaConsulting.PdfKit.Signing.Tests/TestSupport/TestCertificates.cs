using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;

namespace DemaConsulting.PdfKit.Signing.Tests.TestSupport;

/// <summary>
///     Throwaway certificates for the signing tests, created in memory when first used and never written to disk.
/// </summary>
/// <remarks>
///     <para>
///         A test hierarchy of a self-signed RSA root, an RSA intermediate, and leaves for each supported key (RSA
///         2048 and 3072, ECDSA P-256, P-384, and P-521), plus a time-stamping authority certificate with the critical
///         timeStamping extended key usage, an unrelated root for negative trust tests, and a self-signed RSA 1024
///         certificate that the signer must refuse. Keys live only in memory, so no private key is ever committed.
///     </para>
///     <para>
///         Certificates are created once per test run and shared; their key objects are obtained per use, so sharing
///         between parallel tests is safe.
///     </para>
/// </remarks>
internal static class TestCertificates
{
    /// <summary>
    ///     The validity start of every test certificate.
    /// </summary>
    public static readonly DateTimeOffset NotBefore = new(2025, 1, 1, 0, 0, 0, TimeSpan.Zero);

    /// <summary>
    ///     The validity end of every test certificate.
    /// </summary>
    public static readonly DateTimeOffset NotAfter = new(2035, 1, 1, 0, 0, 0, TimeSpan.Zero);

    /// <summary>
    ///     A time inside the validity of every test certificate, used as the chain verification time.
    /// </summary>
    public static readonly DateTime VerificationTime = new(2026, 6, 1, 0, 0, 0, DateTimeKind.Utc);

    /// <summary>
    ///     The test root, created on first use.
    /// </summary>
    private static readonly Lazy<X509Certificate2> LazyRoot = new(() => CreateCa("CN=PdfKit Test Root", null));

    /// <summary>
    ///     The intermediate, created on first use.
    /// </summary>
    private static readonly Lazy<X509Certificate2> LazyIntermediate =
        new(() => CreateCa("CN=PdfKit Test Intermediate", Root));

    /// <summary>
    ///     The unrelated root, created on first use.
    /// </summary>
    private static readonly Lazy<X509Certificate2> LazyOtherRoot = new(() => CreateCa("CN=PdfKit Other Root", null));

    /// <summary>
    ///     The RSA 2048 leaf.
    /// </summary>
    private static readonly Lazy<X509Certificate2> LazyRsa2048 = new(() => CreateRsaLeaf("CN=Alice Approver", 2048));

    /// <summary>
    ///     The RSA 3072 leaf.
    /// </summary>
    private static readonly Lazy<X509Certificate2> LazyRsa3072 = new(() => CreateRsaLeaf("CN=Bob Reviewer", 3072));

    /// <summary>
    ///     The ECDSA P-256 leaf.
    /// </summary>
    private static readonly Lazy<X509Certificate2> LazyP256 =
        new(() => CreateEcLeaf("CN=Carol Quality", ECCurve.NamedCurves.nistP256));

    /// <summary>
    ///     The ECDSA P-384 leaf.
    /// </summary>
    private static readonly Lazy<X509Certificate2> LazyP384 =
        new(() => CreateEcLeaf("CN=Dave Director", ECCurve.NamedCurves.nistP384));

    /// <summary>
    ///     The ECDSA P-521 leaf.
    /// </summary>
    private static readonly Lazy<X509Certificate2> LazyP521 =
        new(() => CreateEcLeaf("CN=Erin Executive", ECCurve.NamedCurves.nistP521));

    /// <summary>
    ///     The time-stamping authority certificate.
    /// </summary>
    private static readonly Lazy<X509Certificate2> LazyTsa = new(CreateTsa);

    /// <summary>
    ///     The weak RSA 1024 certificate.
    /// </summary>
    private static readonly Lazy<X509Certificate2> LazyWeakRsa = new(() =>
    {
        using var key = RSA.Create(1024);
        var request = new CertificateRequest("CN=Weak Key", key, HashAlgorithmName.SHA256, RSASignaturePadding.Pkcs1);
        return request.CreateSelfSigned(NotBefore, NotAfter);
    });

    /// <summary>
    ///     Gets the self-signed RSA test root.
    /// </summary>
    public static X509Certificate2 Root => LazyRoot.Value;

    /// <summary>
    ///     Gets the RSA intermediate issued by the root.
    /// </summary>
    public static X509Certificate2 Intermediate => LazyIntermediate.Value;

    /// <summary>
    ///     Gets a self-signed root unrelated to the test hierarchy.
    /// </summary>
    public static X509Certificate2 OtherRoot => LazyOtherRoot.Value;

    /// <summary>
    ///     Gets the RSA 2048 leaf "Alice Approver" with its private key, issued by the intermediate.
    /// </summary>
    public static X509Certificate2 Rsa2048 => LazyRsa2048.Value;

    /// <summary>
    ///     Gets the RSA 3072 leaf "Bob Reviewer" with its private key.
    /// </summary>
    public static X509Certificate2 Rsa3072 => LazyRsa3072.Value;

    /// <summary>
    ///     Gets the ECDSA P-256 leaf "Carol Quality" with its private key.
    /// </summary>
    public static X509Certificate2 EcP256 => LazyP256.Value;

    /// <summary>
    ///     Gets the ECDSA P-384 leaf "Dave Director" with its private key.
    /// </summary>
    public static X509Certificate2 EcP384 => LazyP384.Value;

    /// <summary>
    ///     Gets the ECDSA P-521 leaf "Erin Executive" with its private key.
    /// </summary>
    public static X509Certificate2 EcP521 => LazyP521.Value;

    /// <summary>
    ///     Gets the time-stamping authority certificate (ECDSA P-256, critical timeStamping usage) with its key.
    /// </summary>
    public static X509Certificate2 Tsa => LazyTsa.Value;

    /// <summary>
    ///     Gets a self-signed RSA 1024 certificate with its key, which is too weak to sign with.
    /// </summary>
    public static X509Certificate2 WeakRsa => LazyWeakRsa.Value;

    /// <summary>
    ///     Gets the intermediate as the chain a signer embeds.
    /// </summary>
    public static IReadOnlyList<X509Certificate2> Chain => [Intermediate];

    /// <summary>
    ///     Gets a leaf by key name.
    /// </summary>
    /// <param name="key">RSA2048, RSA3072, P256, P384, or P521.</param>
    /// <returns>The certificate with its private key.</returns>
    public static X509Certificate2 ByName(string key) => key switch
    {
        "RSA3072" => Rsa3072,
        "P256" => EcP256,
        "P384" => EcP384,
        "P521" => EcP521,
        _ => Rsa2048,
    };

    /// <summary>
    ///     Creates a chain policy that trusts only a given root, without revocation checks, at the verification time.
    /// </summary>
    /// <param name="root">The trusted root; the test root by default.</param>
    /// <returns>The policy.</returns>
    public static X509ChainPolicy TrustPolicy(X509Certificate2? root = null)
    {
        var policy = new X509ChainPolicy
        {
            TrustMode = X509ChainTrustMode.CustomRootTrust,
            RevocationMode = X509RevocationMode.NoCheck,
            VerificationTime = VerificationTime,
        };
        policy.CustomTrustStore.Add(root ?? Root);
        return policy;
    }

    /// <summary>
    ///     Creates a signer for a leaf with the intermediate as its chain.
    /// </summary>
    /// <param name="certificate">The leaf; Alice's RSA 2048 leaf by default.</param>
    /// <param name="algorithm">The algorithm, or null for the key's default.</param>
    /// <returns>The signer.</returns>
    public static PdfCertificateSigner Signer(X509Certificate2? certificate = null, PdfSignatureAlgorithm? algorithm = null) =>
        new(certificate ?? Rsa2048, Chain, algorithm);

    /// <summary>
    ///     Creates a certificate authority certificate.
    /// </summary>
    /// <param name="subject">The subject name.</param>
    /// <param name="issuer">The issuer, or null for a self-signed root.</param>
    /// <returns>The certificate with its private key.</returns>
    private static X509Certificate2 CreateCa(string subject, X509Certificate2? issuer)
    {
        using var key = RSA.Create(2048);
        var request = new CertificateRequest(subject, key, HashAlgorithmName.SHA256, RSASignaturePadding.Pkcs1);
        request.CertificateExtensions.Add(new X509BasicConstraintsExtension(true, false, 0, true));
        request.CertificateExtensions.Add(new X509KeyUsageExtension(
            X509KeyUsageFlags.KeyCertSign | X509KeyUsageFlags.CrlSign, true));
        request.CertificateExtensions.Add(new X509SubjectKeyIdentifierExtension(request.PublicKey, false));
        if (issuer is null)
        {
            return request.CreateSelfSigned(NotBefore, NotAfter);
        }

        using var issued = request.Create(issuer, NotBefore, NotAfter, RandomSerial());
        return issued.CopyWithPrivateKey(key);
    }

    /// <summary>
    ///     Creates an RSA leaf issued by the intermediate.
    /// </summary>
    /// <param name="subject">The subject name.</param>
    /// <param name="bits">The key size.</param>
    /// <returns>The certificate with its private key.</returns>
    private static X509Certificate2 CreateRsaLeaf(string subject, int bits)
    {
        using var key = RSA.Create(bits);
        var request = new CertificateRequest(subject, key, HashAlgorithmName.SHA256, RSASignaturePadding.Pkcs1);
        AddLeafExtensions(request);
        using var issued = request.Create(Intermediate, NotBefore, NotAfter, RandomSerial());
        return issued.CopyWithPrivateKey(key);
    }

    /// <summary>
    ///     Creates an ECDSA leaf issued by the RSA intermediate (a mixed-algorithm chain).
    /// </summary>
    /// <param name="subject">The subject name.</param>
    /// <param name="curve">The curve.</param>
    /// <returns>The certificate with its private key.</returns>
    private static X509Certificate2 CreateEcLeaf(string subject, ECCurve curve)
    {
        using var key = ECDsa.Create(curve);
        var request = new CertificateRequest(subject, key, HashAlgorithmName.SHA256);
        AddLeafExtensions(request);

        // An RSA issuer needs an explicit signature generator for an EC request
        using var issuerKey = Intermediate.GetRSAPrivateKey()!;
        var generator = X509SignatureGenerator.CreateForRSA(issuerKey, RSASignaturePadding.Pkcs1);
        using var issued = request.Create(Intermediate.SubjectName, generator, NotBefore, NotAfter, RandomSerial());
        return issued.CopyWithPrivateKey(key);
    }

    /// <summary>
    ///     Creates the time-stamping authority certificate, issued by the root.
    /// </summary>
    /// <returns>The certificate with its private key.</returns>
    private static X509Certificate2 CreateTsa() => CreateAuthority("CN=PdfKit Test TSA", "1.3.6.1.5.5.7.3.8", true);

    /// <summary>
    ///     Creates an ECDSA certificate issued by the root with a time-stamping style key usage and an extended key
    ///     usage of the caller's choice, to test what makes a certificate fit to time stamp.
    /// </summary>
    /// <param name="subject">The subject name.</param>
    /// <param name="usage">The object identifier of the only extended key usage, or null for no such extension.</param>
    /// <param name="critical">Whether the extended key usage extension is critical.</param>
    /// <returns>The certificate with its private key.</returns>
    public static X509Certificate2 CreateAuthority(string subject, string? usage, bool critical) =>
        CreateAuthorityWithUsages(subject, usage is null ? [] : [usage], critical);

    /// <summary>
    ///     Creates an ECDSA certificate issued by the root with a time-stamping style key usage and an extended key
    ///     usage extension that lists the given purposes.
    /// </summary>
    /// <param name="subject">The subject name.</param>
    /// <param name="usages">The object identifiers of the extended key usages, or none for no such extension.</param>
    /// <param name="critical">Whether the extended key usage extension is critical.</param>
    /// <returns>The certificate with its private key.</returns>
    public static X509Certificate2 CreateAuthorityWithUsages(string subject, string[] usages, bool critical)
    {
        using var key = ECDsa.Create(ECCurve.NamedCurves.nistP256);
        var request = new CertificateRequest(subject, key, HashAlgorithmName.SHA256);
        request.CertificateExtensions.Add(new X509KeyUsageExtension(X509KeyUsageFlags.DigitalSignature, true));
        if (usages.Length > 0)
        {
            request.CertificateExtensions.Add(new X509EnhancedKeyUsageExtension([.. usages.Select(usage => new Oid(usage))], critical));
        }

        using var issuerKey = Root.GetRSAPrivateKey()!;
        var generator = X509SignatureGenerator.CreateForRSA(issuerKey, RSASignaturePadding.Pkcs1);
        using var issued = request.Create(Root.SubjectName, generator, NotBefore, NotAfter, RandomSerial());
        return issued.CopyWithPrivateKey(key);
    }

    /// <summary>
    ///     Adds the extensions of a signer leaf: not a CA, digital signature and non-repudiation.
    /// </summary>
    /// <param name="request">The request.</param>
    private static void AddLeafExtensions(CertificateRequest request)
    {
        request.CertificateExtensions.Add(new X509BasicConstraintsExtension(false, false, 0, true));
        request.CertificateExtensions.Add(new X509KeyUsageExtension(
            X509KeyUsageFlags.DigitalSignature | X509KeyUsageFlags.NonRepudiation, true));
        request.CertificateExtensions.Add(new X509SubjectKeyIdentifierExtension(request.PublicKey, false));
    }

    /// <summary>
    ///     Creates a random positive serial number.
    /// </summary>
    /// <returns>Eight random bytes with the sign bit clear.</returns>
    private static byte[] RandomSerial()
    {
        var serial = RandomNumberGenerator.GetBytes(8);
        serial[0] &= 0x7F;
        serial[0] |= 0x01;
        return serial;
    }
}
