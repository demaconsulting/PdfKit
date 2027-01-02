using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;

namespace DemaConsulting.PdfKit.Signing;

/// <summary>
///     The effective certificate chain policy of one verification: builds it from the caller's options, locks it
///     against the network where the options say offline, and evaluates chains so that revocation that cannot be
///     determined fails closed.
/// </summary>
/// <remarks>
///     <para>
///         Three cases. With neither <see cref="PdfVerificationOptions.ChainPolicy"/> nor
///         <see cref="PdfVerificationOptions.TrustedRoots"/> no chain is evaluated. With a
///         <see cref="PdfVerificationOptions.ChainPolicy"/> the policy is used as given (a copy), except that an explicit
///         <see cref="PdfVerificationOptions.RevocationMode"/> replaces its revocation mode and, for the modes that
///         must not reach the network, disables certificate downloads. With
///         <see cref="PdfVerificationOptions.TrustedRoots"/> the policy is built here: custom root trust with only those
///         roots, the intermediates as extra certificates, the requested revocation mode (none by default), and
///         certificate downloads disabled unless the mode is online. The platform retrieves certificates (authority
///         information access) only when downloads are enabled, and CRLs and OCSP responses only in the online
///         revocation mode, so with downloads disabled and a mode other than online the verification never touches the
///         network. The same effective mode and download lock are applied to a copy of the caller's
///         <see cref="PdfVerificationOptions.TimestampChainPolicy"/>, whenever the signer policy is locked (trusted roots,
///         or a chain policy with an explicit revocation mode); a timestamp policy next to a chain policy without an
///         explicit mode is used as given, like the chain policy itself.
///     </para>
///     <para>
///         Unknown revocation fails closed: when the platform cannot build the chain because it could not determine
///         the revocation status (<see cref="X509ChainStatusFlags.RevocationStatusUnknown"/> or
///         <see cref="X509ChainStatusFlags.OfflineRevocation"/>) the chain is not valid. Only when the caller set
///         <see cref="PdfVerificationOptions.AcceptUnknownRevocation"/> and those are the only statuses is the chain
///         accepted, and it is then still reported as inconclusive for revocation with the statuses kept. A revoked
///         certificate is never accepted. Immutable after creation and thread-safe.
///     </para>
/// </remarks>
internal sealed class VerificationChainPolicy
{
    /// <summary>
    ///     The statuses that mean revocation could not be determined.
    /// </summary>
    private const X509ChainStatusFlags UnknownRevocation =
        X509ChainStatusFlags.RevocationStatusUnknown | X509ChainStatusFlags.OfflineRevocation;

    /// <summary>
    ///     The flags with which a caller's policy ignores unknown revocation.
    /// </summary>
    private const X509VerificationFlags IgnoresUnknownRevocation =
        X509VerificationFlags.IgnoreCertificateAuthorityRevocationUnknown |
        X509VerificationFlags.IgnoreEndRevocationUnknown |
        X509VerificationFlags.IgnoreRootRevocationUnknown;

    /// <summary>
    ///     The policy for signer certificates, or null when no chain is evaluated.
    /// </summary>
    private readonly X509ChainPolicy? _signer;

    /// <summary>
    ///     The caller's own policy for time-stamping authorities, or null to fall back to the signer policy.
    /// </summary>
    private readonly X509ChainPolicy? _timestamp;

    /// <summary>
    ///     Whether an unknown revocation status is accepted.
    /// </summary>
    private readonly bool _acceptUnknown;

    /// <summary>
    ///     Initializes a new instance of the <see cref="VerificationChainPolicy"/> class.
    /// </summary>
    /// <param name="signer">The signer policy, or null.</param>
    /// <param name="timestamp">The caller's timestamp policy, or null.</param>
    /// <param name="acceptUnknown">Whether an unknown revocation status is accepted.</param>
    private VerificationChainPolicy(X509ChainPolicy? signer, X509ChainPolicy? timestamp, bool acceptUnknown)
    {
        _signer = signer;
        _timestamp = timestamp;
        _acceptUnknown = acceptUnknown;
    }

    /// <summary>
    ///     Gets a value indicating whether signer chains are evaluated.
    /// </summary>
    public bool IsEvaluated => _signer is not null;

    /// <summary>
    ///     Gets a value indicating whether time-stamping authority chains are evaluated.
    /// </summary>
    public bool IsTimestampEvaluated => (_timestamp ?? _signer) is not null;

    /// <summary>
    ///     Gets the effective revocation mode of the signer policy; <see cref="PdfRevocationMode.None"/> when no chain
    ///     is evaluated.
    /// </summary>
    public PdfRevocationMode RevocationMode => _signer is null ? PdfRevocationMode.None : ModeOf(_signer);

    /// <summary>
    ///     Creates the effective policy for validated options.
    /// </summary>
    /// <param name="options">The options, already validated by <see cref="PdfVerificationOptions.Validate"/>.</param>
    /// <returns>The effective policy.</returns>
    public static VerificationChainPolicy Create(PdfVerificationOptions options)
    {
        var timestamp = options.TimestampChainPolicy?.Clone();
        if (options.TrustedRoots is { } roots)
        {
            // Built here: only these roots are trusted, and nothing is downloaded unless online is requested; the
            // caller's own timestamp policy gets the same effective mode and network lock
            var mode = options.RevocationMode ?? PdfRevocationMode.None;
            if (timestamp is not null)
            {
                ApplyMode(timestamp, mode);
            }

            var policy = new X509ChainPolicy
            {
                TrustMode = X509ChainTrustMode.CustomRootTrust,
                RevocationMode = ToPlatform(mode),
                RevocationFlag = X509RevocationFlag.ExcludeRoot,
                DisableCertificateDownloads = mode != PdfRevocationMode.Online,
            };
            policy.CustomTrustStore.AddRange(roots.ToArray());
            if (options.IntermediateCertificates is { } intermediates)
            {
                policy.ExtraStore.AddRange(intermediates.ToArray());
            }

            return new VerificationChainPolicy(policy, timestamp, options.AcceptUnknownRevocation);
        }

        if (options.ChainPolicy is { } given)
        {
            // Used as given, except that an explicit mode replaces the policy's own and locks the network for the
            // modes that must not reach it
            var policy = given.Clone();
            if (options.RevocationMode is { } mode)
            {
                ApplyMode(policy, mode);
                if (timestamp is not null)
                {
                    ApplyMode(timestamp, mode);
                }
            }

            return new VerificationChainPolicy(policy, timestamp, options.AcceptUnknownRevocation);
        }

        return new VerificationChainPolicy(null, timestamp, options.AcceptUnknownRevocation);
    }

    /// <summary>
    ///     Applies an explicit revocation mode to a copy of a policy: the mode replaces the policy's own and, for the
    ///     modes that must not reach the network, certificate downloads are disabled.
    /// </summary>
    /// <param name="policy">The policy copy to change.</param>
    /// <param name="mode">The effective revocation mode.</param>
    private static void ApplyMode(X509ChainPolicy policy, PdfRevocationMode mode)
    {
        policy.RevocationMode = ToPlatform(mode);
        if (mode != PdfRevocationMode.Online)
        {
            policy.DisableCertificateDownloads = true;
        }
    }

    /// <summary>
    ///     Validates the chain of a signer certificate.
    /// </summary>
    /// <param name="certificate">The signer certificate.</param>
    /// <param name="extra">The certificates embedded in the signature.</param>
    /// <returns>The result, or null when no chain is evaluated.</returns>
    public PdfChainValidation? ValidateSigner(X509Certificate2 certificate, IEnumerable<X509Certificate2> extra) =>
        _signer is null ? null : Evaluate(certificate, extra, _signer, null, null, _acceptUnknown);

    /// <summary>
    ///     Validates the chain of a time-stamping authority: for the time-stamping purpose, and at the time the token
    ///     certifies unless the caller gave a policy of its own, which is used as given.
    /// </summary>
    /// <param name="certificate">The authority's certificate.</param>
    /// <param name="extra">The certificates embedded in the token.</param>
    /// <param name="certified">The time the token certifies, or null when not known.</param>
    /// <returns>The result, or null when no chain is evaluated.</returns>
    public PdfChainValidation? ValidateAuthority(
        X509Certificate2 certificate,
        IEnumerable<X509Certificate2> extra,
        DateTimeOffset? certified)
    {
        var policy = _timestamp ?? _signer;
        if (policy is null)
        {
            return null;
        }

        DateTime? atTime = _timestamp is null && certified is { } time ? time.UtcDateTime : null;
        return Evaluate(certificate, extra, policy, atTime, CmsObjectIdentifiers.TimeStamping, _acceptUnknown);
    }

    /// <summary>
    ///     Validates a certificate chain under a copy of a policy, with the embedded certificates as extras.
    /// </summary>
    /// <param name="certificate">The end certificate.</param>
    /// <param name="extra">The certificates embedded in the signature or token.</param>
    /// <param name="policy">The policy; copied.</param>
    /// <param name="verificationTime">The time to validate the chain at, or null to keep the policy's own time.</param>
    /// <param name="applicationPolicy">
    ///     The extended key usage the chain must be valid for, or null for none; added to the copy only when the
    ///     policy names no application policy of its own.
    /// </param>
    /// <param name="acceptUnknown">Whether an unknown revocation status alone is accepted.</param>
    /// <returns>The chain result with independent certificate copies.</returns>
    public static PdfChainValidation Evaluate(
        X509Certificate2 certificate,
        IEnumerable<X509Certificate2> extra,
        X509ChainPolicy policy,
        DateTime? verificationTime,
        string? applicationPolicy,
        bool acceptUnknown)
    {
        using var chain = new X509Chain();
        chain.ChainPolicy = policy.Clone();
        chain.ChainPolicy.ExtraStore.AddRange(extra.ToArray());
        if (verificationTime is { } time)
        {
            chain.ChainPolicy.VerificationTime = time;
        }

        if (applicationPolicy is not null && chain.ChainPolicy.ApplicationPolicy.Count == 0)
        {
            chain.ChainPolicy.ApplicationPolicy.Add(new Oid(applicationPolicy));
        }

        var built = chain.Build(certificate);
        var status = chain.ChainStatus.ToList();

        // Copy the elements, so the result outlives the chain
        var elements = new List<X509Certificate2>();
        foreach (var elementCertificate in chain.ChainElements.Select(element => element.Certificate))
        {
            elements.Add(X509CertificateLoader.LoadCertificate(elementCertificate.RawData));
            elementCertificate.Dispose();
        }

        var flags = status.Aggregate(X509ChainStatusFlags.NoError, (all, item) => all | item.Status);
        var revocation = RevocationOf(chain.ChainPolicy, built, flags);

        // Fail closed: what the platform rejected stays rejected, and a revoked certificate is never accepted; the only
        // weaker policy is the caller's explicit one, for a chain whose sole problem is unknown revocation
        var isValid = built && (flags & X509ChainStatusFlags.Revoked) == 0;
        if (!built && acceptUnknown && flags != X509ChainStatusFlags.NoError && (flags & ~UnknownRevocation) == 0)
        {
            isValid = true;
        }

        return new PdfChainValidation(isValid, elements.AsReadOnly(), status.AsReadOnly(), revocation);
    }

    /// <summary>
    ///     Summarizes what the revocation check found.
    /// </summary>
    /// <param name="policy">The policy the chain was built with.</param>
    /// <param name="built">Whether the platform built and validated the chain.</param>
    /// <param name="flags">The combined status flags of the chain.</param>
    /// <returns>The revocation result.</returns>
    private static PdfCheckResult RevocationOf(X509ChainPolicy policy, bool built, X509ChainStatusFlags flags)
    {
        if (policy.RevocationMode == X509RevocationMode.NoCheck)
        {
            return PdfCheckResult.NotChecked;
        }

        if ((flags & X509ChainStatusFlags.Revoked) != 0)
        {
            return PdfCheckResult.Failed;
        }

        // A chain that did not build, or that the caller's flags let pass with unknown revocation ignored, has no
        // determined revocation status
        return built && (policy.VerificationFlags & IgnoresUnknownRevocation) == 0
            ? PdfCheckResult.Passed
            : PdfCheckResult.Inconclusive;
    }

    /// <summary>
    ///     Maps a platform revocation mode to the library's.
    /// </summary>
    /// <param name="policy">The policy.</param>
    /// <returns>The mode.</returns>
    private static PdfRevocationMode ModeOf(X509ChainPolicy policy) => policy.RevocationMode switch
    {
        X509RevocationMode.NoCheck => PdfRevocationMode.None,
        X509RevocationMode.Offline => PdfRevocationMode.Offline,
        _ => PdfRevocationMode.Online,
    };

    /// <summary>
    ///     Maps the library's revocation mode to the platform's.
    /// </summary>
    /// <param name="mode">The mode.</param>
    /// <returns>The platform mode.</returns>
    private static X509RevocationMode ToPlatform(PdfRevocationMode mode) => mode switch
    {
        PdfRevocationMode.None => X509RevocationMode.NoCheck,
        PdfRevocationMode.Offline => X509RevocationMode.Offline,
        _ => X509RevocationMode.Online,
    };
}
