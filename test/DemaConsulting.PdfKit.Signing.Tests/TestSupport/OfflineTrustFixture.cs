using System.Numerics;
using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;

namespace DemaConsulting.PdfKit.Signing.Tests.TestSupport;

/// <summary>
///     A private certificate hierarchy (root, intermediate, signer leaf) whose certificates name a
///     <see cref="NetworkTouchGuard"/> as their revocation and issuer location, for the offline trust tests.
/// </summary>
/// <remarks>
///     <para>
///         The leaf names <c>intermediate.crl</c> as its CRL distribution point and the intermediate as its CA issuer
///         (<c>intermediate.cer</c>); the intermediate names <c>root.crl</c>. Nothing is served until
///         <see cref="ServeIssuer"/> or <see cref="ServeRevocationLists"/> is called, so a verification that reaches for the network
///         is either counted by the guard (a touch) or, when the resource is served, would succeed because of it: the
///         tests assert on the connection count as well as on the outcome. Keys live in memory only; each fixture uses a
///         new guard and so new addresses, because the platform caches CRLs by address.
///     </para>
/// </remarks>
internal sealed class OfflineTrustFixture : IDisposable
{
    /// <summary>
    ///     Initializes a new instance of the <see cref="OfflineTrustFixture"/> class.
    /// </summary>
    public OfflineTrustFixture()
    {
        Guard = new NetworkTouchGuard();
        var intermediateCrl = Guard.UrlFor("intermediate.crl").AbsoluteUri;
        var rootCrl = Guard.UrlFor("root.crl").AbsoluteUri;
        var issuer = Guard.UrlFor("intermediate.cer").AbsoluteUri;

        // Unique subject names: .NET on Linux keeps downloaded intermediates and CRLs in per-user stores keyed by name, so
        // a fixed name would let one fixture's stale issuer (different key) be picked for the next fixture's chain.
        var id = Guid.NewGuid().ToString("N")[..12];
        Root = CreateCa($"CN=Offline Test Root {id}", null, null);
        Intermediate = CreateCa($"CN=Offline Test Intermediate {id}", Root, rootCrl);
        Leaf = CreateLeaf(intermediateCrl, issuer, $"CN=Offline Test Signer {id}");
        Tsa = CreateLeaf(intermediateCrl, issuer, $"CN=Offline Test TSA {id}", timeStamping: true);
    }

    /// <summary>
    ///     Gets the guard that counts connections and serves the CRLs and the issuer.
    /// </summary>
    public NetworkTouchGuard Guard { get; }

    /// <summary>
    ///     Gets the self-signed root, with its private key.
    /// </summary>
    public X509Certificate2 Root { get; }

    /// <summary>
    ///     Gets the intermediate issued by the root, with its private key.
    /// </summary>
    public X509Certificate2 Intermediate { get; }

    /// <summary>
    ///     Gets the signer leaf issued by the intermediate, with its private key.
    /// </summary>
    public X509Certificate2 Leaf { get; }

    /// <summary>
    ///     Gets the time-stamping authority certificate issued by the intermediate (extended key usage time stamping,
    ///     critical), with its private key; it names the same CRL and issuer addresses as the signer leaf.
    /// </summary>
    public X509Certificate2 Tsa { get; }

    /// <summary>
    ///     Creates an in-process time-stamping authority whose tokens are signed by <see cref="Tsa"/>, so that the
    ///     authority's chain leads through the guard's addresses.
    /// </summary>
    /// <returns>The authority.</returns>
    public TestTimestampAuthority TimestampAuthority() => new() { Authority = Tsa };

    /// <summary>
    ///     Creates a signer for the leaf.
    /// </summary>
    /// <param name="embedIntermediate">Whether the signature embeds the intermediate certificate.</param>
    /// <returns>The signer.</returns>
    public PdfCertificateSigner Signer(bool embedIntermediate = true) =>
        new(Leaf, embedIntermediate ? [Intermediate] : []);

    /// <summary>
    ///     Serves the intermediate certificate at the address the leaf names as its CA issuer, so that a verification
    ///     that downloads missing certificates would find it (and be counted).
    /// </summary>
    public void ServeIssuer() => Guard.Serve("intermediate.cer", Intermediate.RawData);

    /// <summary>
    ///     Serves the CRL of the intermediate (for the leaf) and of the root (for the intermediate).
    /// </summary>
    /// <param name="revokeLeaf">Whether the intermediate's CRL lists the leaf as revoked.</param>
    public void ServeRevocationLists(bool revokeLeaf = false)
    {
        Guard.Serve("root.crl", BuildCrl(Root, null));
        Guard.Serve("intermediate.crl", BuildCrl(Intermediate, revokeLeaf ? Leaf : null));
    }

    /// <inheritdoc />
    public void Dispose()
    {
        Guard.Dispose();
        Tsa.Dispose();
        Leaf.Dispose();
        Intermediate.Dispose();
        Root.Dispose();
    }

    /// <summary>
    ///     Builds a CRL issued by a certificate authority.
    /// </summary>
    /// <param name="issuer">The issuer, with its private key.</param>
    /// <param name="revoked">The certificate to list as revoked, or null for an empty CRL.</param>
    /// <returns>The DER-encoded CRL.</returns>
    private static byte[] BuildCrl(X509Certificate2 issuer, X509Certificate2? revoked)
    {
        var builder = new CertificateRevocationListBuilder();
        if (revoked is not null)
        {
            builder.AddEntry(revoked, DateTimeOffset.UtcNow.AddHours(-2), X509RevocationReason.KeyCompromise);
        }

        return builder.Build(
            issuer,
            BigInteger.One,
            DateTimeOffset.UtcNow.AddDays(7),
            HashAlgorithmName.SHA256,
            RSASignaturePadding.Pkcs1,
            DateTimeOffset.UtcNow.AddHours(-1));
    }

    /// <summary>
    ///     Creates a certificate authority.
    /// </summary>
    /// <param name="subject">The subject name.</param>
    /// <param name="issuer">The issuer, or null for a self-signed root.</param>
    /// <param name="crlAddress">The CRL distribution point of the certificate, or null for none.</param>
    /// <returns>The certificate with its private key.</returns>
    private static X509Certificate2 CreateCa(string subject, X509Certificate2? issuer, string? crlAddress)
    {
        using var key = RSA.Create(2048);
        var request = new CertificateRequest(subject, key, HashAlgorithmName.SHA256, RSASignaturePadding.Pkcs1);
        request.CertificateExtensions.Add(new X509BasicConstraintsExtension(true, issuer is null, issuer is null ? 1 : 0, true));
        request.CertificateExtensions.Add(new X509KeyUsageExtension(
            X509KeyUsageFlags.KeyCertSign | X509KeyUsageFlags.CrlSign, true));
        request.CertificateExtensions.Add(new X509SubjectKeyIdentifierExtension(request.PublicKey, false));
        if (crlAddress is not null)
        {
            request.CertificateExtensions.Add(CertificateRevocationListBuilder.BuildCrlDistributionPointExtension([crlAddress]));
        }

        if (issuer is null)
        {
            return request.CreateSelfSigned(TestCertificates.NotBefore, TestCertificates.NotAfter);
        }

        using var issued = request.Create(issuer, TestCertificates.NotBefore, TestCertificates.NotAfter, RandomSerial());
        return issued.CopyWithPrivateKey(key);
    }

    /// <summary>
    ///     Creates a leaf, issued by the intermediate: the signer leaf, or the time-stamping authority.
    /// </summary>
    /// <param name="crlAddress">The CRL distribution point.</param>
    /// <param name="issuerAddress">The address of the CA issuer.</param>
    /// <param name="subject">The subject name.</param>
    /// <param name="timeStamping">Whether the leaf is a time-stamping authority (critical extended key usage).</param>
    /// <returns>The certificate with its private key.</returns>
    private X509Certificate2 CreateLeaf(
        string crlAddress,
        string issuerAddress,
        string subject = "CN=Offline Test Signer",
        bool timeStamping = false)
    {
        using var key = RSA.Create(2048);
        var request = new CertificateRequest(subject, key, HashAlgorithmName.SHA256, RSASignaturePadding.Pkcs1);
        if (timeStamping)
        {
            request.CertificateExtensions.Add(new X509EnhancedKeyUsageExtension([new Oid("1.3.6.1.5.5.7.3.8")], true));
        }

        request.CertificateExtensions.Add(new X509BasicConstraintsExtension(false, false, 0, true));
        request.CertificateExtensions.Add(new X509KeyUsageExtension(
            X509KeyUsageFlags.DigitalSignature | X509KeyUsageFlags.NonRepudiation, true));
        request.CertificateExtensions.Add(new X509SubjectKeyIdentifierExtension(request.PublicKey, false));
        request.CertificateExtensions.Add(CertificateRevocationListBuilder.BuildCrlDistributionPointExtension([crlAddress]));
        request.CertificateExtensions.Add(new X509AuthorityInformationAccessExtension(null, [issuerAddress]));
        using var issued = request.Create(Intermediate, TestCertificates.NotBefore, TestCertificates.NotAfter, RandomSerial());
        return issued.CopyWithPrivateKey(key);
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
