using System.Security.Cryptography.X509Certificates;

namespace DemaConsulting.PdfKit.Signing;

/// <summary>
///     The choices for signature verification: the password of an encrypted document, the trust and revocation
///     policy, and the limits that keep hostile documents bounded.
/// </summary>
/// <remarks>
///     <para>
///         Trust is never implied: without <see cref="ChainPolicy"/> or <see cref="TrustedRoots"/> no certificate chain
///         is evaluated and <see cref="PdfSignatureInfo.IsTrusted"/> is false. There are two ways to state trust, which
///         exclude each other. <b><see cref="TrustedRoots"/></b> (with <see cref="IntermediateCertificates"/>) is the
///         offline way: PdfKit builds the policy itself, trusts only those roots, never downloads a missing
///         certificate, and reads no revocation data from the network unless <see cref="RevocationMode"/> is
///         <see cref="PdfRevocationMode.Online"/>. <b><see cref="ChainPolicy"/></b> is the general way: the policy
///         (including its verification time and revocation mode) is used as given on a copy that also holds the
///         certificates embedded in the signature, so a policy that is created with the defaults of
///         <see cref="X509ChainPolicy"/> is <i>online</i> (it checks revocation over the network and downloads missing
///         certificates); to keep such a policy offline, set <see cref="RevocationMode"/> as well. The exception is the
///         chain of a time-stamping authority that falls back to the signer policy, which is judged at the time its
///         token certifies and for the time-stamping purpose (see <see cref="TimestampChainPolicy"/>).
///     </para>
///     <para>
///         The network lock covers time-stamping authority chains too. When the signer policy is locked (trusted roots,
///         or a chain policy with an explicit <see cref="RevocationMode"/>), the same effective revocation mode and, for
///         <see cref="PdfRevocationMode.None"/> and <see cref="PdfRevocationMode.Offline"/>, the same disabling of
///         certificate downloads are applied to a copy of <see cref="TimestampChainPolicy"/> as well, so a timestamp
///         policy made with the defaults of <see cref="X509ChainPolicy"/> does not go online either. Only a chain
///         policy used without an explicit <see cref="RevocationMode"/> (and its timestamp policy) can reach the
///         network unless <see cref="PdfRevocationMode.Online"/> is chosen.
///     </para>
///     <para>
///         Unknown revocation fails closed: a chain whose revocation status cannot be determined is not valid, unless
///         <see cref="AcceptUnknownRevocation"/> is set. A chain policy's own <c>Ignore*RevocationUnknown</c>
///         verification flags are a different, explicit opt-in of the caller and are honored: the platform then builds
///         the chain without <see cref="AcceptUnknownRevocation"/>, and the revocation result is reported as
///         <see cref="PdfCheckResult.Inconclusive"/>, never as passed. Instances are immutable once initialized; the
///         policies are cloned and the certificate lists copied before use, so the options may be shared between
///         threads. The caller keeps the certificates of the lists alive while the options are used.
///     </para>
/// </remarks>
public sealed record PdfVerificationOptions
{
    /// <summary>
    ///     The value of <see cref="MaxInputSize"/>.
    /// </summary>
    private int _maxInputSize = 1_073_741_824;

    /// <summary>
    ///     The value of <see cref="MaxSignatureContentsSize"/>.
    /// </summary>
    private int _maxSignatureContentsSize = 1_048_576;

    /// <summary>
    ///     The value of <see cref="MaxRevisionsAnalyzed"/>.
    /// </summary>
    private int _maxRevisionsAnalyzed = 100;

    /// <summary>
    ///     The value of <see cref="MaxChangedObjects"/>.
    /// </summary>
    private int _maxChangedObjects = 10_000;

    /// <summary>
    ///     The value of <see cref="MaxSignatures"/>.
    /// </summary>
    private int _maxSignatures = 1000;

    /// <summary>
    ///     The value of <see cref="MaxTimestampClockSkew"/>.
    /// </summary>
    private TimeSpan _maxTimestampClockSkew = TimeSpan.FromMinutes(5);

    /// <summary>
    ///     The value of <see cref="TrustedRoots"/>.
    /// </summary>
    private IReadOnlyList<X509Certificate2>? _trustedRoots;

    /// <summary>
    ///     The value of <see cref="IntermediateCertificates"/>.
    /// </summary>
    private IReadOnlyList<X509Certificate2>? _intermediateCertificates;

    /// <summary>
    ///     The value of <see cref="RevocationMode"/>.
    /// </summary>
    private PdfRevocationMode? _revocationMode;

    /// <summary>
    ///     Gets the default options: no password, no trust evaluation, strict form-fill certification, and the default
    ///     limits.
    /// </summary>
    public static PdfVerificationOptions Default { get; } = new();

    /// <summary>
    ///     Gets the user or owner password of an encrypted document, or null (the default) for none.
    /// </summary>
    public string? Password { get; init; }

    /// <summary>
    ///     Gets the chain policy for signer certificates, or null (the default) for no trust evaluation through a
    ///     policy. Exclusive with <see cref="TrustedRoots"/>.
    /// </summary>
    /// <remarks>
    ///     Used as given (on a copy), including its trust mode, verification time, flags, and network settings. A
    ///     policy made with the defaults of <see cref="X509ChainPolicy"/> checks revocation online and may download
    ///     certificates; the result reports the effective mode in <see cref="PdfSignatureVerification.RevocationMode"/>.
    ///     Setting <see cref="RevocationMode"/> overrides the policy's revocation mode and, for
    ///     <see cref="PdfRevocationMode.None"/> and <see cref="PdfRevocationMode.Offline"/>, disables certificate
    ///     downloads on the copy.
    /// </remarks>
    public X509ChainPolicy? ChainPolicy { get; init; }

    /// <summary>
    ///     Gets the root certificates to trust, or null (the default) for none. Exclusive with
    ///     <see cref="ChainPolicy"/>. The list is copied when set.
    /// </summary>
    /// <remarks>
    ///     PdfKit builds the policy: only these roots are trusted (the system roots are not), the embedded certificates
    ///     and <see cref="IntermediateCertificates"/> can only serve as intermediates, and nothing is downloaded: a
    ///     missing intermediate leaves the chain incomplete instead of being fetched. Revocation is checked as
    ///     <see cref="RevocationMode"/> says, <see cref="PdfRevocationMode.None"/> by default. An empty list trusts
    ///     nothing. The chain of a time-stamping authority uses the same roots and intermediates unless
    ///     <see cref="TimestampChainPolicy"/> is set; a timestamp policy given next to trusted roots keeps its own trust
    ///     anchors but gets the same revocation mode and download lock as the signer policy.
    /// </remarks>
    /// <exception cref="ArgumentNullException">Thrown on init when an item is null.</exception>
    public IReadOnlyList<X509Certificate2>? TrustedRoots
    {
        get => _trustedRoots;
        init => _trustedRoots = CopyCertificates(value);
    }

    /// <summary>
    ///     Gets intermediate certificates that help build chains to <see cref="TrustedRoots"/>, or null (the default)
    ///     for none. Only valid together with <see cref="TrustedRoots"/>. The list is copied when set.
    /// </summary>
    /// <exception cref="ArgumentNullException">Thrown on init when an item is null.</exception>
    public IReadOnlyList<X509Certificate2>? IntermediateCertificates
    {
        get => _intermediateCertificates;
        init => _intermediateCertificates = CopyCertificates(value);
    }

    /// <summary>
    ///     Gets how revocation is checked, or null (the default) for the mode of <see cref="ChainPolicy"/> as given
    ///     (and <see cref="PdfRevocationMode.None"/> with <see cref="TrustedRoots"/>). Requires a chain policy or
    ///     trusted roots.
    /// </summary>
    /// <remarks>
    ///     The effective mode is reported in <see cref="PdfSignatureVerification.RevocationMode"/>. It applies to the
    ///     signer chain and to the chain of time-stamping authorities alike (a given <see cref="TimestampChainPolicy"/>
    ///     is overridden the same way), and <see cref="PdfRevocationMode.None"/> and <see cref="PdfRevocationMode.Offline"/>
    ///     also disable certificate downloads, so only <see cref="PdfRevocationMode.Online"/> can reach the network.
    ///     Revocation that cannot be determined fails closed (see <see cref="AcceptUnknownRevocation"/>).
    /// </remarks>
    /// <exception cref="ArgumentOutOfRangeException">Thrown on init when the value is not defined.</exception>
    public PdfRevocationMode? RevocationMode
    {
        get => _revocationMode;
        init => _revocationMode = value is null || Enum.IsDefined(value.Value)
            ? value
            : throw new ArgumentOutOfRangeException(nameof(value), value, "The revocation mode is not defined.");
    }

    /// <summary>
    ///     Gets a value indicating whether a chain whose revocation status cannot be determined is accepted;
    ///     <see langword="false"/> by default, which fails closed.
    /// </summary>
    /// <remarks>
    ///     <para>
    ///         <b>This is a weaker policy; set it only when a chain that cannot be checked for revocation is
    ///         acceptable.</b> It applies only when the unknown revocation status is the <i>only</i> problem of the chain
    ///         (every other status keeps the chain invalid), and a revoked certificate is never accepted. The
    ///         result stays visible: <see cref="PdfChainValidation.Revocation"/> is
    ///         <see cref="PdfCheckResult.Inconclusive"/> and the status flags are kept. It does not clear the
    ///         <c>Ignore*RevocationUnknown</c> flags of a caller's <see cref="ChainPolicy"/>, which are honored
    ///         independently as the caller's own explicit choice (the result is then inconclusive as well).
    ///     </para>
    /// </remarks>
    public bool AcceptUnknownRevocation { get; init; }

    /// <summary>
    ///     Gets a value indicating whether the last signature of the file must cover the whole file;
    ///     <see langword="false"/> by default.
    /// </summary>
    /// <remarks>
    ///     <para>
    ///         When set, the signature that reaches furthest (covers the latest revision) must cover the whole file;
    ///         when bytes follow it, it gets an issue of kind <see cref="PdfSignatureIssueKind.IncompleteCoverage"/> and
    ///         is not intact, so <see cref="PdfSignatureVerification.AreAllIntact"/> is false. Earlier signatures are
    ///         not affected: a signature followed by a second signature or by a document timestamp is the normal
    ///         workflow. Nothing is thrown: the verifier reports problems of signatures, it does not throw for them.
    ///         The change analysis still runs, so the issues say what followed.
    ///     </para>
    /// </remarks>
    public bool RequireWholeFileCoverage { get; init; }

    /// <summary>
    ///     Gets how much earlier than the signing time the signature claims the time of its timestamp may be before
    ///     it is reported as inconsistent (<see cref="PdfSignatureIssueKind.InconsistentTimestamp"/>); 5 minutes by
    ///     default. Must be between zero and 1 day.
    /// </summary>
    /// <exception cref="ArgumentOutOfRangeException">Thrown on init when the value is outside the range.</exception>
    public TimeSpan MaxTimestampClockSkew
    {
        get => _maxTimestampClockSkew;
        init => _maxTimestampClockSkew = value >= TimeSpan.Zero && value <= TimeSpan.FromDays(1)
            ? value
            : throw new ArgumentOutOfRangeException(nameof(value), value, "The clock skew must be between zero and 1 day.");
    }

    /// <summary>
    ///     Gets the chain policy for time-stamping authority certificates, or null (the default) to use
    ///     the signer policy (<see cref="ChainPolicy"/> or the policy built from <see cref="TrustedRoots"/>).
    /// </summary>
    /// <remarks>
    ///     A policy given here is used as given, including its verification time, which decides the time the authority's
    ///     chain is judged at, its trust anchors, and its other settings. When the signer policy is locked (trusted
    ///     roots, or a chain policy with an explicit <see cref="RevocationMode"/>), the effective revocation mode and,
    ///     for <see cref="PdfRevocationMode.None"/> and <see cref="PdfRevocationMode.Offline"/>, the disabling of
    ///     certificate downloads are applied to the copy, so a policy made with the platform defaults does not reach the
    ///     network; its trust anchors are not replaced by <see cref="TrustedRoots"/>. A timestamp policy next to a chain
    ///     policy without an explicit mode is used entirely as given, and can go online. When it is null, the signer
    ///     policy is used with its verification time replaced by
    ///     the time the token certifies (<see cref="PdfTimestampInfo.Time"/>), since a signature timestamp proves what
    ///     was true then. In both cases the chain is built for the time-stamping purpose (id-kp-timeStamping) unless the
    ///     policy names application policies of its own.
    /// </remarks>
    public X509ChainPolicy? TimestampChainPolicy { get; init; }

    /// <summary>
    ///     Gets a value indicating whether the revisions after each signature are analyzed and classified;
    ///     <see langword="true"/> by default.
    /// </summary>
    /// <remarks>
    ///     Turning the analysis off saves work but leaves later revisions without a verdict:
    ///     <see cref="PdfSignatureInfo.IsIntact"/> then covers the signed revision and the signature's own dictionary
    ///     and field only. The binding of each signature to its signed revision, and the descriptive entries read from
    ///     that revision, do not depend on this option.
    /// </remarks>
    public bool AnalyzeChanges { get; init; } = true;

    /// <summary>
    ///     Gets a value indicating whether creating new signature fields (new widget annotations) after a certification
    ///     that permits form filling and signing (<see cref="PdfCertificationLevel.FormFilling"/>, DocMDP
    ///     <c>/P 2</c>) is accepted; <see langword="false"/> by default.
    /// </summary>
    /// <remarks>
    ///     <para>
    ///         By default the verifier is strict, like Acrobat and pyHanko: under <c>/P 2</c> only filling existing form
    ///         fields and signing existing signature fields are permitted, and a later revision that creates a new
    ///         signature field is a disallowed change. Set this option for the lenient reading, which treats creating
    ///         a signature field as part of signing. Levels 1 and 3 are not affected: level 3 permits annotations
    ///         (which include widgets) and level 1 permits no signature changes at all.
    ///     </para>
    /// </remarks>
    public bool AllowNewSignatureFieldsUnderFormFillCertification { get; init; }

    /// <summary>
    ///     Gets the largest number of bytes read from a stream by
    ///     <see cref="PdfSignatureVerifier.Verify(Stream, PdfVerificationOptions)"/>; 1 073 741 824 (1 GiB) by default.
    ///     Must be at least 1024.
    /// </summary>
    /// <remarks>
    ///     The stream is read into memory, so this bounds the memory a stream of unknown or hostile length can take. A
    ///     stream that is longer is refused with a <see cref="PdfFormatException"/>. It does not apply to a file passed
    ///     as memory, whose size the caller has already paid for.
    /// </remarks>
    /// <exception cref="ArgumentOutOfRangeException">Thrown when set below 1024.</exception>
    public int MaxInputSize
    {
        get => _maxInputSize;
        init
        {
            ArgumentOutOfRangeException.ThrowIfLessThan(value, 1024);
            _maxInputSize = value;
        }
    }

    /// <summary>
    ///     Gets the largest signature contents accepted, in bytes; 1 048 576 by default. Must be at least 1024.
    /// </summary>
    /// <exception cref="ArgumentOutOfRangeException">Thrown when set below 1024.</exception>
    public int MaxSignatureContentsSize
    {
        get => _maxSignatureContentsSize;
        init
        {
            ArgumentOutOfRangeException.ThrowIfLessThan(value, 1024);
            _maxSignatureContentsSize = value;
        }
    }

    /// <summary>
    ///     Gets the largest number of later revisions analyzed per signature; 100 by default. Must be at least 1.
    /// </summary>
    /// <exception cref="ArgumentOutOfRangeException">Thrown when set below 1.</exception>
    public int MaxRevisionsAnalyzed
    {
        get => _maxRevisionsAnalyzed;
        init
        {
            ArgumentOutOfRangeException.ThrowIfLessThan(value, 1);
            _maxRevisionsAnalyzed = value;
        }
    }

    /// <summary>
    ///     Gets the largest number of objects compared per revision; 10 000 by default. Must be at least 1.
    /// </summary>
    /// <exception cref="ArgumentOutOfRangeException">Thrown when set below 1.</exception>
    public int MaxChangedObjects
    {
        get => _maxChangedObjects;
        init
        {
            ArgumentOutOfRangeException.ThrowIfLessThan(value, 1);
            _maxChangedObjects = value;
        }
    }

    /// <summary>
    ///     Gets the largest number of signatures verified; 1000 by default. Must be at least 1.
    /// </summary>
    /// <exception cref="ArgumentOutOfRangeException">Thrown when set below 1.</exception>
    public int MaxSignatures
    {
        get => _maxSignatures;
        init
        {
            ArgumentOutOfRangeException.ThrowIfLessThan(value, 1);
            _maxSignatures = value;
        }
    }

    /// <summary>
    ///     Checks the combinations of trust settings, which depend on several properties.
    /// </summary>
    /// <exception cref="ArgumentException">
    ///     Thrown when <see cref="ChainPolicy"/> and <see cref="TrustedRoots"/> are both set, when
    ///     <see cref="IntermediateCertificates"/> is set without <see cref="TrustedRoots"/>, or when
    ///     <see cref="RevocationMode"/> is set without a chain policy or trusted roots (a security setting must not be
    ///     ignored silently).
    /// </exception>
    internal void Validate()
    {
        if (ChainPolicy is not null && TrustedRoots is not null)
        {
            throw new ArgumentException("ChainPolicy and TrustedRoots are exclusive; use one of them.");
        }

        if (IntermediateCertificates is not null && TrustedRoots is null)
        {
            throw new ArgumentException("IntermediateCertificates require TrustedRoots.");
        }

        if (RevocationMode is not null && ChainPolicy is null && TrustedRoots is null)
        {
            throw new ArgumentException("RevocationMode requires a ChainPolicy or TrustedRoots; it would be ignored.");
        }
    }

    /// <summary>
    ///     Copies a certificate list, refusing null items.
    /// </summary>
    /// <param name="certificates">The list, or null.</param>
    /// <returns>A read-only copy, or null.</returns>
    private static IReadOnlyList<X509Certificate2>? CopyCertificates(IReadOnlyList<X509Certificate2>? certificates)
    {
        if (certificates is null)
        {
            return null;
        }

        var copy = new List<X509Certificate2>(certificates.Count);
        foreach (var certificate in certificates)
        {
            ArgumentNullException.ThrowIfNull(certificate);
            copy.Add(certificate);
        }

        return copy.AsReadOnly();
    }
}
