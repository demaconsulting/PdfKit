using System.Security.Cryptography.X509Certificates;
using DemaConsulting.PdfKit.Signing.Tests.TestSupport;

namespace DemaConsulting.PdfKit.Signing.Tests;

/// <summary>
///     Unit tests for the PdfSignatureVerifier unit: the offline trust settings, the revocation modes, the
///     checked/not-checked summary, strict coverage, and the timestamp details and consistency.
/// </summary>
/// <remarks>
///     <para>
///         The network tests use a loopback <see cref="NetworkTouchGuard"/> that the test certificates name as their CRL
///         distribution point and certificate issuer. Every offline assertion is a connection count of zero; the online
///         cases are the positive control that proves the guard sees a touch. Each fixture has its own addresses,
///         because the platform caches CRLs by address. No external network is used.
///     </para>
/// </remarks>
public partial class PdfSignatureVerifierTests
{
    /// <summary>
    ///     Proves that trusted roots and intermediates make the verifier build the chain itself without the network: the
    ///     chain is valid, revocation is reported as not checked in revocation mode none, and nothing connects to the
    ///     listener that would serve the issuer and the CRLs.
    /// </summary>
    /// <returns>A task that completes when the test has run.</returns>
    [Fact]
    public async Task PdfSignatureVerifier_Verify_TrustedRootsOffline_ChainValidNoNetwork()
    {
        // Arrange: a hierarchy whose certificates name the guard, with everything served so that a touch would succeed
        using var fixture = new OfflineTrustFixture();
        fixture.ServeIssuer();
        fixture.ServeRevocationLists();
        var pdf = await SignWithAsync(fixture.Signer(embedIntermediate: false));
        var options = new PdfVerificationOptions { TrustedRoots = [fixture.Root], IntermediateCertificates = [fixture.Intermediate] };

        // Act: verify with the roots and the intermediate supplied
        var verification = PdfSignatureVerifier.Verify(pdf, options);

        // Assert: trusted through the supplied certificates, no revocation check, and the guard was never touched
        var signature = Assert.Single(verification.Signatures);
        Assert.True(signature.IsTrusted);
        Assert.True(signature.Chain!.IsValid);
        Assert.Equal(PdfRevocationMode.None, verification.RevocationMode);
        Assert.Equal(PdfCheckResult.Passed, ResultOf(signature, PdfVerificationCheckKind.Chain));
        Assert.Equal(PdfCheckResult.NotChecked, ResultOf(signature, PdfVerificationCheckKind.Revocation));
        Assert.Equal(0, fixture.Guard.Connections);
    }

    /// <summary>
    ///     Proves that a missing intermediate is never downloaded when roots are supplied: the chain stays incomplete
    ///     although the certificate's issuer address would serve the intermediate, and the guard is not touched; and, as
    ///     the positive control, a policy that allows downloads does fetch it.
    /// </summary>
    /// <returns>A task that completes when the test has run.</returns>
    [Fact]
    public async Task PdfSignatureVerifier_Verify_TrustedRoots_MissingIntermediate_PartialChainNoDownload()
    {
        // Arrange: a signature without the intermediate, whose issuer address serves it
        using var fixture = new OfflineTrustFixture();
        fixture.ServeIssuer();
        var pdf = await SignWithAsync(fixture.Signer(embedIntermediate: false));

        // Act: verify with the root only
        var verification = PdfSignatureVerifier.Verify(pdf, new PdfVerificationOptions { TrustedRoots = [fixture.Root] });

        // Assert: the chain is incomplete, so not trusted, and nothing was downloaded
        var signature = Assert.Single(verification.Signatures);
        Assert.False(signature.IsTrusted);
        Assert.False(signature.Chain!.IsValid);
        Assert.Equal(PdfCheckResult.Failed, ResultOf(signature, PdfVerificationCheckKind.Chain));
        Assert.Contains(signature.Issues, issue => issue.Kind == PdfSignatureIssueKind.UntrustedCertificate);
        Assert.Equal(0, fixture.Guard.Connections);

        // Positive control (not where the platform does not fetch from certificate addresses, as on macOS): a caller
        // policy that allows downloads fetches the intermediate from the guard
        if (OperatingSystem.IsMacOS())
        {
            return;
        }

        var downloading = new X509ChainPolicy { TrustMode = X509ChainTrustMode.CustomRootTrust, RevocationMode = X509RevocationMode.NoCheck };
        downloading.CustomTrustStore.Add(fixture.Root);
        var control = PdfSignatureVerifier.Verify(pdf, new PdfVerificationOptions { ChainPolicy = downloading });
        Assert.True(Assert.Single(control.Signatures).Chain!.IsValid);
        Assert.True(fixture.Guard.Connections >= 1, "The guard did not see the certificate download.");
    }

    /// <summary>
    ///     Proves that an explicit revocation mode none reports revocation as not checked and touches nothing, even when
    ///     the CRLs are served.
    /// </summary>
    /// <returns>A task that completes when the test has run.</returns>
    [Fact]
    public async Task PdfSignatureVerifier_Verify_RevocationModeNone_NotCheckedAndNoNetwork()
    {
        // Arrange: a hierarchy with served CRLs
        using var fixture = new OfflineTrustFixture();
        fixture.ServeRevocationLists();
        var pdf = await SignWithAsync(fixture.Signer());

        // Act: verify with revocation mode none
        var verification = PdfSignatureVerifier.Verify(
            pdf, new PdfVerificationOptions { TrustedRoots = [fixture.Root], RevocationMode = PdfRevocationMode.None });

        // Assert: trusted, revocation not checked, and no connection
        var signature = Assert.Single(verification.Signatures);
        Assert.True(signature.IsTrusted);
        Assert.Equal(PdfCheckResult.NotChecked, signature.Chain!.Revocation);
        Assert.Equal(PdfRevocationMode.None, verification.RevocationMode);
        Assert.Equal(0, fixture.Guard.Connections);
    }

    /// <summary>
    ///     Proves that offline revocation with nothing cached fails closed: the chain is not valid, revocation is
    ///     inconclusive, the result is not trusted, and the network was not touched.
    /// </summary>
    /// <returns>A task that completes when the test has run.</returns>
    [Fact]
    public async Task PdfSignatureVerifier_Verify_RevocationModeOffline_NothingCached_FailsClosedNoNetwork()
    {
        // Arrange: a hierarchy whose CRLs are served (and would be found online) but were never fetched
        using var fixture = new OfflineTrustFixture();
        fixture.ServeRevocationLists();
        var pdf = await SignWithAsync(fixture.Signer());

        // Act: verify offline
        var verification = PdfSignatureVerifier.Verify(
            pdf, new PdfVerificationOptions { TrustedRoots = [fixture.Root], RevocationMode = PdfRevocationMode.Offline });

        // Assert: fails closed with a stated reason, and the guard was not touched
        var signature = Assert.Single(verification.Signatures);
        Assert.False(signature.IsTrusted);
        Assert.False(signature.Chain!.IsValid);
        Assert.Equal(PdfCheckResult.Inconclusive, signature.Chain.Revocation);
        Assert.Contains(signature.Chain.Status, status => (status.Status & (X509ChainStatusFlags.RevocationStatusUnknown | X509ChainStatusFlags.OfflineRevocation)) != 0);
        Assert.Equal(PdfRevocationMode.Offline, verification.RevocationMode);
        Assert.Equal(PdfCheckResult.Failed, ResultOf(signature, PdfVerificationCheckKind.Chain));
        Assert.Equal(PdfCheckResult.Inconclusive, ResultOf(signature, PdfVerificationCheckKind.Revocation));
        Assert.Contains(signature.Issues, issue => issue.Kind == PdfSignatureIssueKind.UntrustedCertificate && issue.Message.Contains("revocation", StringComparison.Ordinal));
        Assert.Equal(0, fixture.Guard.Connections);
    }

    /// <summary>
    ///     Proves that the explicit weaker policy accepts a chain whose only problem is unknown revocation, and that the
    ///     result stays visible: the chain is valid, revocation is still inconclusive, the status flags are kept, and the
    ///     network was not touched.
    /// </summary>
    /// <returns>A task that completes when the test has run.</returns>
    [Fact]
    public async Task PdfSignatureVerifier_Verify_RevocationModeOffline_AcceptUnknown_ChainValidButInconclusive()
    {
        // Arrange: a hierarchy with nothing cached
        using var fixture = new OfflineTrustFixture();
        var pdf = await SignWithAsync(fixture.Signer());

        // Act: verify offline, accepting unknown revocation
        var verification = PdfSignatureVerifier.Verify(
            pdf,
            new PdfVerificationOptions
            {
                TrustedRoots = [fixture.Root],
                RevocationMode = PdfRevocationMode.Offline,
                AcceptUnknownRevocation = true,
            });

        // Assert: accepted, but the unknown revocation is reported, not hidden
        var signature = Assert.Single(verification.Signatures);
        Assert.True(signature.IsTrusted);
        Assert.True(signature.Chain!.IsValid);
        Assert.Equal(PdfCheckResult.Inconclusive, signature.Chain.Revocation);
        Assert.NotEmpty(signature.Chain.Status);
        Assert.Equal(PdfCheckResult.Passed, ResultOf(signature, PdfVerificationCheckKind.Chain));
        Assert.Equal(PdfCheckResult.Inconclusive, ResultOf(signature, PdfVerificationCheckKind.Revocation));
        Assert.Equal(0, fixture.Guard.Connections);
    }

    /// <summary>
    ///     Proves online revocation (the only mode that reaches the network, and the positive control of the guard):
    ///     the CRLs are fetched, a good chain validates with revocation passed, a revoked certificate invalidates the
    ///     chain with revocation failed, and the weaker unknown-revocation policy never overrides a revocation.
    /// </summary>
    /// <returns>A task that completes when the test has run.</returns>
    [Fact]
    public async Task PdfSignatureVerifier_Verify_RevocationModeOnline_FetchesCrl_GoodAndRevoked()
    {
        // Arrange: macOS does not fetch CRLs from the addresses in the certificates (so there is no positive control)
        Assert.SkipWhen(OperatingSystem.IsMacOS(), "The platform does not fetch CRLs from certificate addresses on macOS.");
        using var good = new OfflineTrustFixture();
        good.ServeRevocationLists();
        using var revoked = new OfflineTrustFixture();
        revoked.ServeRevocationLists(revokeLeaf: true);
        var goodPdf = await SignWithAsync(good.Signer());
        var revokedPdf = await SignWithAsync(revoked.Signer());

        // Act: verify both online, and the revoked one again with the weaker policy
        var goodResult = PdfSignatureVerifier.Verify(
            goodPdf, new PdfVerificationOptions { TrustedRoots = [good.Root], RevocationMode = PdfRevocationMode.Online });
        var revokedResult = PdfSignatureVerifier.Verify(
            revokedPdf, new PdfVerificationOptions { TrustedRoots = [revoked.Root], RevocationMode = PdfRevocationMode.Online });
        var revokedAccepting = PdfSignatureVerifier.Verify(
            revokedPdf,
            new PdfVerificationOptions
            {
                TrustedRoots = [revoked.Root],
                RevocationMode = PdfRevocationMode.Online,
                AcceptUnknownRevocation = true,
            });

        // Assert: the guard saw the fetches, and the outcomes
        Assert.True(good.Guard.Connections >= 1, "The guard did not see the CRL fetch.");
        Assert.Equal(PdfRevocationMode.Online, goodResult.RevocationMode);
        var goodSignature = Assert.Single(goodResult.Signatures);
        Assert.True(goodSignature.IsTrusted);
        Assert.Equal(PdfCheckResult.Passed, goodSignature.Chain!.Revocation);
        Assert.Equal(PdfCheckResult.Passed, ResultOf(goodSignature, PdfVerificationCheckKind.Revocation));
        foreach (var result in new[] { revokedResult, revokedAccepting })
        {
            var signature = Assert.Single(result.Signatures);
            Assert.False(signature.IsTrusted);
            Assert.False(signature.Chain!.IsValid);
            Assert.Equal(PdfCheckResult.Failed, signature.Chain.Revocation);
            Assert.Contains(signature.Chain.Status, status => status.Status.HasFlag(X509ChainStatusFlags.Revoked));
        }
    }

    /// <summary>
    ///     Proves that offline revocation uses what the platform already cached: after an online verification fetched
    ///     the CRLs, an offline verification of the same file gives the same good answer without a new connection.
    ///     The cache belongs to the platform, so the test does not run where it is not available.
    /// </summary>
    /// <returns>A task that completes when the test has run.</returns>
    [Fact]
    public async Task PdfSignatureVerifier_Verify_RevocationModeOffline_AfterOnline_UsesCacheNoNetwork()
    {
        // Arrange: macOS keeps no CRL cache that a later offline check reads
        Assert.SkipWhen(OperatingSystem.IsMacOS(), "The platform CRL cache is not available on macOS.");
        using var fixture = new OfflineTrustFixture();
        fixture.ServeRevocationLists();
        var pdf = await SignWithAsync(fixture.Signer());
        var online = PdfSignatureVerifier.Verify(
            pdf, new PdfVerificationOptions { TrustedRoots = [fixture.Root], RevocationMode = PdfRevocationMode.Online });
        var connections = fixture.Guard.Connections;

        // Act: verify offline afterwards
        var offline = PdfSignatureVerifier.Verify(
            pdf, new PdfVerificationOptions { TrustedRoots = [fixture.Root], RevocationMode = PdfRevocationMode.Offline });

        // Assert: the online run fetched, the offline run answered from the cache without connecting
        Assert.True(connections >= 1, "The guard did not see the CRL fetch.");
        Assert.True(Assert.Single(online.Signatures).IsTrusted);
        var signature = Assert.Single(offline.Signatures);
        Assert.True(signature.IsTrusted);
        Assert.Equal(PdfCheckResult.Passed, signature.Chain!.Revocation);
        Assert.Equal(connections, fixture.Guard.Connections);
    }

    /// <summary>
    ///     Proves that a chain policy alone is used as given (it keeps its own trust, time, and network settings) and
    ///     that its effective revocation mode is reported: an unchecked policy reports none, an offline policy reports
    ///     offline and fails closed, and the default online policy reports online and does reach the network.
    /// </summary>
    /// <returns>A task that completes when the test has run.</returns>
    [Fact]
    public async Task PdfSignatureVerifier_Verify_LegacyChainPolicy_UsedAsGiven_ModeReported()
    {
        // Arrange: a hierarchy with served CRLs and one policy per revocation mode
        using var fixture = new OfflineTrustFixture();
        fixture.ServeRevocationLists();
        var pdf = await SignWithAsync(fixture.Signer());
        X509ChainPolicy PolicyFor(X509RevocationMode mode)
        {
            var policy = new X509ChainPolicy { TrustMode = X509ChainTrustMode.CustomRootTrust, RevocationMode = mode };
            policy.CustomTrustStore.Add(fixture.Root);
            return policy;
        }

        // Act: verify with each
        var none = PdfSignatureVerifier.Verify(pdf, new PdfVerificationOptions { ChainPolicy = PolicyFor(X509RevocationMode.NoCheck) });
        var connectionsAfterNone = fixture.Guard.Connections;
        var offline = PdfSignatureVerifier.Verify(pdf, new PdfVerificationOptions { ChainPolicy = PolicyFor(X509RevocationMode.Offline) });
        var connectionsAfterOffline = fixture.Guard.Connections;
        var online = PdfSignatureVerifier.Verify(pdf, new PdfVerificationOptions { ChainPolicy = PolicyFor(X509RevocationMode.Online) });

        // Assert: the modes are reported; only the online policy touched the guard, and offline failed closed
        Assert.Equal(PdfRevocationMode.None, none.RevocationMode);
        Assert.True(Assert.Single(none.Signatures).IsTrusted);
        Assert.Equal(0, connectionsAfterNone);
        Assert.Equal(PdfRevocationMode.Offline, offline.RevocationMode);
        Assert.False(Assert.Single(offline.Signatures).IsTrusted);
        Assert.Equal(0, connectionsAfterOffline);
        Assert.Equal(PdfRevocationMode.Online, online.RevocationMode);

        // The online policy reaches the guard only where the platform fetches from certificate addresses (not on macOS)
        if (OperatingSystem.IsMacOS())
        {
            return;
        }

        Assert.True(Assert.Single(online.Signatures).IsTrusted);
        Assert.True(fixture.Guard.Connections >= 1, "The guard did not see the online policy's fetch.");
    }

    /// <summary>
    ///     Proves that an explicit revocation mode overrides the mode of a chain policy and locks the network for the
    ///     modes that must not reach it: a default (online, downloading) policy with the offline or none mode touches
    ///     nothing, and the caller's policy object is not changed.
    /// </summary>
    /// <returns>A task that completes when the test has run.</returns>
    [Fact]
    public async Task PdfSignatureVerifier_Verify_RevocationModeOverridesLegacyPolicy_DownloadsDisabled()
    {
        // Arrange: a policy with the platform defaults (online, downloads allowed), a missing intermediate that the issuer
        // address would serve, and served CRLs
        using var fixture = new OfflineTrustFixture();
        fixture.ServeIssuer();
        fixture.ServeRevocationLists();
        var withoutIntermediate = await SignWithAsync(fixture.Signer(embedIntermediate: false));
        var withIntermediate = await SignWithAsync(fixture.Signer());
        var policy = new X509ChainPolicy { TrustMode = X509ChainTrustMode.CustomRootTrust };
        policy.CustomTrustStore.Add(fixture.Root);

        // Act: verify with the offline override (missing intermediate) and with the none override
        var offline = PdfSignatureVerifier.Verify(
            withoutIntermediate, new PdfVerificationOptions { ChainPolicy = policy, RevocationMode = PdfRevocationMode.Offline });
        var none = PdfSignatureVerifier.Verify(
            withIntermediate, new PdfVerificationOptions { ChainPolicy = policy, RevocationMode = PdfRevocationMode.None });

        // Assert: nothing was downloaded or fetched, the offline chain failed closed, the none chain is valid
        Assert.Equal(0, fixture.Guard.Connections);
        Assert.False(Assert.Single(offline.Signatures).Chain!.IsValid);
        Assert.Equal(PdfRevocationMode.Offline, offline.RevocationMode);
        Assert.True(Assert.Single(none.Signatures).Chain!.IsValid);
        Assert.Equal(PdfRevocationMode.None, none.RevocationMode);

        // Assert: the caller's policy is untouched
        Assert.Equal(X509RevocationMode.Online, policy.RevocationMode);
        Assert.False(policy.DisableCertificateDownloads);
    }

    /// <summary>
    ///     Proves that the fallback time-stamping authority chain (no timestamp policy given) uses the trusted roots and
    ///     the intermediates and the same network lock as the signer chain: it is valid, built without a connection,
    ///     although the authority certificate names the guard.
    /// </summary>
    /// <returns>A task that completes when the test has run.</returns>
    [Fact]
    public async Task PdfSignatureVerifier_Verify_TrustedRoots_TimestampFallback_UsesRootsNoNetwork()
    {
        // Arrange: an authority certificate issued by the intermediate, with everything served so a touch would succeed
        using var fixture = new OfflineTrustFixture();
        fixture.ServeIssuer();
        fixture.ServeRevocationLists();
        var pdf = await SignWithAsync(
            fixture.Signer(), new PdfSignatureOptions { TimestampClient = fixture.TimestampAuthority() });

        // Act: verify with the root and the intermediate, and no timestamp policy
        var verification = PdfSignatureVerifier.Verify(
            pdf, new PdfVerificationOptions { TrustedRoots = [fixture.Root], IntermediateCertificates = [fixture.Intermediate] });

        // Assert: the authority chain is valid through the supplied certificates and nothing connected
        var signature = Assert.Single(verification.Signatures);
        Assert.True(signature.Timestamp!.Chain!.IsValid);
        Assert.Equal(PdfCheckResult.NotChecked, signature.Timestamp.Chain.Revocation);
        Assert.Equal(0, fixture.Guard.Connections);
    }

    /// <summary>
    ///     Proves that a timestamp chain policy made with the platform defaults (online, downloads allowed) is locked
    ///     together with trusted roots: the authority chain is built without a connection although the authority
    ///     certificate names the guard and the policy would go online, the caller's policy object is not changed, and the
    ///     chain still validates.
    /// </summary>
    /// <returns>A task that completes when the test has run.</returns>
    [Fact]
    public async Task PdfSignatureVerifier_Verify_TrustedRoots_DefaultTimestampPolicy_LockedNoNetwork()
    {
        // Arrange: a timestamp policy with the platform network defaults, and everything served
        using var fixture = new OfflineTrustFixture();
        fixture.ServeIssuer();
        fixture.ServeRevocationLists();
        var pdf = await SignWithAsync(
            fixture.Signer(), new PdfSignatureOptions { TimestampClient = fixture.TimestampAuthority() });
        var timestampPolicy = OnlineTimestampPolicy(fixture, withIntermediate: true);

        // Act: verify with trusted roots and that timestamp policy
        var verification = PdfSignatureVerifier.Verify(
            pdf,
            new PdfVerificationOptions
            {
                TrustedRoots = [fixture.Root],
                IntermediateCertificates = [fixture.Intermediate],
                TimestampChainPolicy = timestampPolicy,
            });

        // Assert: no connection, a valid authority chain without a revocation check, and the policy is untouched
        var signature = Assert.Single(verification.Signatures);
        Assert.Equal(0, fixture.Guard.Connections);
        Assert.True(signature.Timestamp!.Chain!.IsValid);
        Assert.Equal(PdfCheckResult.NotChecked, signature.Timestamp.Chain.Revocation);
        Assert.Equal(X509RevocationMode.Online, timestampPolicy.RevocationMode);
        Assert.False(timestampPolicy.DisableCertificateDownloads);
    }

    /// <summary>
    ///     Proves that an explicit none or offline revocation mode on a chain policy locks a default timestamp chain
    ///     policy too: a missing intermediate is not downloaded and no revocation data is fetched for the authority
    ///     chain, so it stays incomplete (it is not valid) and the guard is never touched.
    /// </summary>
    /// <param name="mode">The explicit revocation mode.</param>
    /// <returns>A task that completes when the test has run.</returns>
    [Theory]
    [InlineData(PdfRevocationMode.None)]
    [InlineData(PdfRevocationMode.Offline)]
    public async Task PdfSignatureVerifier_Verify_LegacyChainPolicyMode_DefaultTimestampPolicy_LockedNoNetwork(PdfRevocationMode mode)
    {
        // Arrange: an authority certificate whose issuer the guard would serve, and default (online) policies
        using var fixture = new OfflineTrustFixture();
        fixture.ServeIssuer();
        fixture.ServeRevocationLists();
        var pdf = await SignWithAsync(
            fixture.Signer(), new PdfSignatureOptions { TimestampClient = fixture.TimestampAuthority() });
        var chainPolicy = new X509ChainPolicy { TrustMode = X509ChainTrustMode.CustomRootTrust };
        chainPolicy.CustomTrustStore.Add(fixture.Root);
        var timestampPolicy = OnlineTimestampPolicy(fixture, withIntermediate: false);

        // Act: verify with the explicit mode
        var verification = PdfSignatureVerifier.Verify(
            pdf,
            new PdfVerificationOptions { ChainPolicy = chainPolicy, RevocationMode = mode, TimestampChainPolicy = timestampPolicy });

        // Assert: nothing connected, the authority chain is incomplete instead of downloading, the policies are untouched
        var signature = Assert.Single(verification.Signatures);
        Assert.Equal(0, fixture.Guard.Connections);
        Assert.False(signature.Timestamp!.Chain!.IsValid);
        Assert.Equal(X509RevocationMode.Online, timestampPolicy.RevocationMode);
        Assert.False(timestampPolicy.DisableCertificateDownloads);
        Assert.Equal(X509RevocationMode.Online, chainPolicy.RevocationMode);
    }

    /// <summary>
    ///     Proves that the authority chain follows the effective revocation mode and fails closed like the signer chain:
    ///     with offline revocation and nothing cached the chain is not valid and revocation is inconclusive, and only the
    ///     caller's explicit acceptance of unknown revocation makes it valid, still inconclusive, still without a
    ///     connection.
    /// </summary>
    /// <returns>A task that completes when the test has run.</returns>
    [Fact]
    public async Task PdfSignatureVerifier_Verify_OfflineMode_TimestampChain_FailsClosedUnlessAccepted()
    {
        // Arrange: a default timestamp policy that holds the intermediate, and CRLs that were never fetched
        using var fixture = new OfflineTrustFixture();
        fixture.ServeIssuer();
        fixture.ServeRevocationLists();
        var pdf = await SignWithAsync(
            fixture.Signer(), new PdfSignatureOptions { TimestampClient = fixture.TimestampAuthority() });

        // Act: verify offline without and with the acceptance
        var closed = PdfSignatureVerifier.Verify(
            pdf,
            new PdfVerificationOptions
            {
                TrustedRoots = [fixture.Root],
                IntermediateCertificates = [fixture.Intermediate],
                RevocationMode = PdfRevocationMode.Offline,
                TimestampChainPolicy = OnlineTimestampPolicy(fixture, withIntermediate: true),
            });
        var accepted = PdfSignatureVerifier.Verify(
            pdf,
            new PdfVerificationOptions
            {
                TrustedRoots = [fixture.Root],
                IntermediateCertificates = [fixture.Intermediate],
                RevocationMode = PdfRevocationMode.Offline,
                AcceptUnknownRevocation = true,
                TimestampChainPolicy = OnlineTimestampPolicy(fixture, withIntermediate: true),
            });

        // Assert: closed by default, accepted but inconclusive on request, and never a connection
        var closedChain = Assert.Single(closed.Signatures).Timestamp!.Chain!;
        Assert.False(closedChain.IsValid);
        Assert.Equal(PdfCheckResult.Inconclusive, closedChain.Revocation);
        var acceptedChain = Assert.Single(accepted.Signatures).Timestamp!.Chain!;
        Assert.True(acceptedChain.IsValid);
        Assert.Equal(PdfCheckResult.Inconclusive, acceptedChain.Revocation);
        Assert.Equal(0, fixture.Guard.Connections);
    }

    /// <summary>
    ///     Positive control for the timestamp network tests: a chain policy without an explicit revocation mode, next to a
    ///     timestamp policy with the platform defaults, is used as given and does go online for the authority chain
    ///     (certificate download and CRL fetch), which proves that the guard sees an authority chain touch.
    /// </summary>
    /// <returns>A task that completes when the test has run.</returns>
    [Fact]
    public async Task PdfSignatureVerifier_Verify_LegacyPolicies_WithoutMode_TimestampChainGoesOnline()
    {
        // Arrange: macOS does not fetch certificates or CRLs from the addresses in the certificates (no positive control)
        Assert.SkipWhen(OperatingSystem.IsMacOS(), "The platform does not fetch from certificate addresses on macOS.");
        using var fixture = new OfflineTrustFixture();
        fixture.ServeIssuer();
        fixture.ServeRevocationLists();
        var pdf = await SignWithAsync(
            fixture.Signer(), new PdfSignatureOptions { TimestampClient = fixture.TimestampAuthority() });
        var chainPolicy = new X509ChainPolicy { TrustMode = X509ChainTrustMode.CustomRootTrust, RevocationMode = X509RevocationMode.NoCheck };
        chainPolicy.CustomTrustStore.Add(fixture.Root);

        // Act: verify with both policies as given
        var verification = PdfSignatureVerifier.Verify(
            pdf,
            new PdfVerificationOptions
            {
                ChainPolicy = chainPolicy,
                TimestampChainPolicy = OnlineTimestampPolicy(fixture, withIntermediate: false),
            });

        // Assert: the authority chain reached the guard and validated with revocation checked
        var signature = Assert.Single(verification.Signatures);
        Assert.True(fixture.Guard.Connections >= 1, "The guard did not see the authority chain's network use.");
        Assert.True(signature.Timestamp!.Chain!.IsValid);
        Assert.Equal(PdfCheckResult.Passed, signature.Timestamp.Chain.Revocation);
    }

    /// <summary>
    ///     Proves that unknown revocation is accepted only when it is the only problem: with an untrusted root and with a
    ///     missing intermediate (another chain status), offline revocation, and <c>AcceptUnknownRevocation</c>, the
    ///     chain stays invalid and the signature is not trusted; a revoked certificate stays rejected too (see
    ///     <see cref="PdfSignatureVerifier_Verify_RevocationModeOnline_FetchesCrl_GoodAndRevoked"/>).
    /// </summary>
    /// <returns>A task that completes when the test has run.</returns>
    [Fact]
    public async Task PdfSignatureVerifier_Verify_AcceptUnknownRevocation_OtherStatus_StaysInvalid()
    {
        // Arrange: a signature with and without the intermediate embedded
        using var fixture = new OfflineTrustFixture();
        var withIntermediate = await SignWithAsync(fixture.Signer());
        var withoutIntermediate = await SignWithAsync(fixture.Signer(embedIntermediate: false));

        // Act: verify offline, accepting unknown revocation, against another root, and with the intermediate missing
        var untrustedRoot = PdfSignatureVerifier.Verify(
            withIntermediate,
            new PdfVerificationOptions
            {
                TrustedRoots = [TestCertificates.OtherRoot],
                RevocationMode = PdfRevocationMode.Offline,
                AcceptUnknownRevocation = true,
            });
        var partialChain = PdfSignatureVerifier.Verify(
            withoutIntermediate,
            new PdfVerificationOptions
            {
                TrustedRoots = [fixture.Root],
                RevocationMode = PdfRevocationMode.Offline,
                AcceptUnknownRevocation = true,
            });

        // Assert: both stay invalid and untrusted, with a status other than unknown revocation, and nothing connected
        foreach (var verification in new[] { untrustedRoot, partialChain })
        {
            var signature = Assert.Single(verification.Signatures);
            Assert.False(signature.IsTrusted);
            Assert.False(signature.Chain!.IsValid);
            Assert.Equal(PdfCheckResult.Failed, ResultOf(signature, PdfVerificationCheckKind.Chain));
            Assert.Contains(
                signature.Chain.Status,
                status => (status.Status & ~(X509ChainStatusFlags.RevocationStatusUnknown | X509ChainStatusFlags.OfflineRevocation)) != 0);
        }

        Assert.Equal(0, fixture.Guard.Connections);
    }

    /// <summary>
    ///     Pins the documented behavior that a caller's own <c>Ignore*RevocationUnknown</c> verification flags on a chain
    ///     policy are honored as an explicit opt-in: the chain is valid without <c>AcceptUnknownRevocation</c> and
    ///     revocation is reported as inconclusive, never as passed.
    /// </summary>
    /// <returns>A task that completes when the test has run.</returns>
    [Fact]
    public async Task PdfSignatureVerifier_Verify_LegacyPolicyIgnoresUnknownRevocation_HonoredAndInconclusive()
    {
        // Arrange: an offline policy with nothing cached, whose own flags ignore unknown revocation
        using var fixture = new OfflineTrustFixture();
        var pdf = await SignWithAsync(fixture.Signer());
        X509ChainPolicy PolicyWith(X509VerificationFlags flags)
        {
            var policy = new X509ChainPolicy
            {
                TrustMode = X509ChainTrustMode.CustomRootTrust,
                RevocationMode = X509RevocationMode.Offline,
                VerificationFlags = flags,
            };
            policy.CustomTrustStore.Add(fixture.Root);
            return policy;
        }

        // Act: verify without and with the caller's flags, never accepting unknown revocation through the options
        var strict = PdfSignatureVerifier.Verify(pdf, new PdfVerificationOptions { ChainPolicy = PolicyWith(X509VerificationFlags.NoFlag) });
        var ignoring = PdfSignatureVerifier.Verify(
            pdf,
            new PdfVerificationOptions
            {
                ChainPolicy = PolicyWith(
                    X509VerificationFlags.IgnoreEndRevocationUnknown |
                    X509VerificationFlags.IgnoreCertificateAuthorityRevocationUnknown |
                    X509VerificationFlags.IgnoreRootRevocationUnknown),
            });

        // Assert: the strict policy fails closed; the caller's flags make the chain valid but inconclusive
        Assert.False(Assert.Single(strict.Signatures).Chain!.IsValid);
        var signature = Assert.Single(ignoring.Signatures);
        Assert.True(signature.Chain!.IsValid);
        Assert.True(signature.IsTrusted);
        Assert.Equal(PdfCheckResult.Inconclusive, signature.Chain.Revocation);
        Assert.Equal(PdfCheckResult.Inconclusive, ResultOf(signature, PdfVerificationCheckKind.Revocation));
        Assert.False(PdfVerificationOptions.Default.AcceptUnknownRevocation);
        Assert.Equal(0, fixture.Guard.Connections);
    }

    /// <summary>
    ///     Creates a timestamp chain policy with the platform network defaults (online revocation, certificate downloads
    ///     allowed) that trusts the fixture's root.
    /// </summary>
    /// <param name="fixture">The fixture.</param>
    /// <param name="withIntermediate">Whether the policy holds the intermediate as an extra certificate.</param>
    /// <returns>The policy.</returns>
    private static X509ChainPolicy OnlineTimestampPolicy(OfflineTrustFixture fixture, bool withIntermediate)
    {
        var policy = new X509ChainPolicy { TrustMode = X509ChainTrustMode.CustomRootTrust };
        policy.CustomTrustStore.Add(fixture.Root);
        if (withIntermediate)
        {
            policy.ExtraStore.Add(fixture.Intermediate);
        }

        return policy;
    }

    /// <summary>
    ///     Proves that inconsistent or invalid trust options are refused instead of being silently ignored, and that the
    ///     certificate lists are copied when set.
    /// </summary>
    /// <returns>A task that completes when the test has run.</returns>
    [Fact]
    public async Task PdfSignatureVerifier_Verify_InvalidTrustOptions_Throw()
    {
        // Arrange: a signed file and certificates
        var pdf = await SignWithAsync(TestCertificates.Signer());
        var root = TestCertificates.Root;
        var roots = new List<X509Certificate2> { root };

        // Act / Assert: the combinations that the verifier refuses when it is used
        Assert.Throws<ArgumentException>(() => PdfSignatureVerifier.Verify(
            pdf, new PdfVerificationOptions { ChainPolicy = TestCertificates.TrustPolicy(), TrustedRoots = [root] }));
        Assert.Throws<ArgumentException>(() => PdfSignatureVerifier.Verify(
            pdf, new PdfVerificationOptions { RevocationMode = PdfRevocationMode.Offline }));
        Assert.Throws<ArgumentException>(() => PdfSignatureVerifier.Verify(
            pdf, new PdfVerificationOptions { IntermediateCertificates = [TestCertificates.Intermediate] }));
        Assert.Throws<ArgumentException>(() => PdfSignatureVerifier.Verify(
            new MemoryStream(pdf), new PdfVerificationOptions { RevocationMode = PdfRevocationMode.Online }));

        // Act / Assert: the values that are refused when they are set
        Assert.Throws<ArgumentNullException>(() => new PdfVerificationOptions { TrustedRoots = [null!] });
        Assert.Throws<ArgumentNullException>(() => new PdfVerificationOptions { IntermediateCertificates = [null!] });
        Assert.Throws<ArgumentOutOfRangeException>(() => new PdfVerificationOptions { RevocationMode = (PdfRevocationMode)9 });
        Assert.Throws<ArgumentOutOfRangeException>(() => new PdfVerificationOptions { MaxTimestampClockSkew = TimeSpan.FromSeconds(-1) });
        Assert.Throws<ArgumentOutOfRangeException>(() => new PdfVerificationOptions { MaxTimestampClockSkew = TimeSpan.FromDays(2) });

        // Assert: a list the caller changes afterwards does not change the options, and the defaults are documented ones
        var options = new PdfVerificationOptions { TrustedRoots = roots };
        roots.Clear();
        Assert.Single(options.TrustedRoots);
        Assert.Null(PdfVerificationOptions.Default.RevocationMode);
        Assert.False(PdfVerificationOptions.Default.AcceptUnknownRevocation);
        Assert.False(PdfVerificationOptions.Default.RequireWholeFileCoverage);
        Assert.Equal(TimeSpan.FromMinutes(5), PdfVerificationOptions.Default.MaxTimestampClockSkew);
        Assert.True(PdfSignatureVerifier.Verify(pdf, new PdfVerificationOptions { TrustedRoots = options.TrustedRoots }).Signatures[0].IsTrusted);
    }

    /// <summary>
    ///     Proves that with trusted roots the chain of a time-stamping authority is built from the same roots, for the
    ///     time-stamping purpose, without the network, and reported in the timestamp and its summary check.
    /// </summary>
    /// <returns>A task that completes when the test has run.</returns>
    [Fact]
    public async Task PdfSignatureVerifier_Verify_TimestampChainUnderTrustedRoots_OfflineAtTokenTime()
    {
        // Arrange: a signature with a timestamp from the test authority, whose certificate the test root issued
        var pdf = await SignWithAsync(TestCertificates.Signer(), new PdfSignatureOptions { TimestampClient = new TestTimestampAuthority() });

        // Act: verify with the root only
        var verification = PdfSignatureVerifier.Verify(pdf, new PdfVerificationOptions { TrustedRoots = [TestCertificates.Root] });

        // Assert: the authority chain is valid, its revocation was not checked, and the summary passes the timestamp
        var signature = Assert.Single(verification.Signatures);
        Assert.True(signature.IsTrusted);
        Assert.True(signature.Timestamp!.Chain!.IsValid);
        Assert.Equal(PdfCheckResult.NotChecked, signature.Timestamp.Chain.Revocation);
        Assert.Equal(PdfCheckResult.Passed, ResultOf(signature, PdfVerificationCheckKind.Timestamp));
    }

    /// <summary>
    ///     Proves that every signature lists one check for each kind, in the documented order, with results that state
    ///     what was and was not checked.
    /// </summary>
    /// <param name="scenario">The scenario.</param>
    /// <param name="chain">The expected chain result.</param>
    /// <param name="revocation">The expected revocation result.</param>
    /// <param name="timestamp">The expected timestamp result.</param>
    /// <param name="coverage">The expected coverage result.</param>
    /// <returns>A task that completes when the test has run.</returns>
    [Theory]
    [InlineData("NoPolicy", PdfCheckResult.NotChecked, PdfCheckResult.NotChecked, PdfCheckResult.NotChecked, PdfCheckResult.Passed)]
    [InlineData("Trusted", PdfCheckResult.Passed, PdfCheckResult.NotChecked, PdfCheckResult.NotChecked, PdfCheckResult.Passed)]
    [InlineData("Untrusted", PdfCheckResult.Failed, PdfCheckResult.Inconclusive, PdfCheckResult.NotChecked, PdfCheckResult.Passed)]
    [InlineData("TimestampNoPolicy", PdfCheckResult.NotChecked, PdfCheckResult.NotChecked, PdfCheckResult.Inconclusive, PdfCheckResult.Passed)]
    [InlineData("TimestampTrusted", PdfCheckResult.Passed, PdfCheckResult.NotChecked, PdfCheckResult.Passed, PdfCheckResult.Passed)]
    [InlineData("LaterRevision", PdfCheckResult.NotChecked, PdfCheckResult.NotChecked, PdfCheckResult.NotChecked, PdfCheckResult.Failed)]
    public async Task PdfSignatureVerifier_Verify_Checks_ReportsChainRevocationTimestampCoverage(
        string scenario,
        PdfCheckResult chain,
        PdfCheckResult revocation,
        PdfCheckResult timestamp,
        PdfCheckResult coverage)
    {
        // Arrange: the file and the options of the scenario
        var hasTimestamp = scenario.StartsWith("Timestamp", StringComparison.Ordinal);
        var signed = await SignWithAsync(
            TestCertificates.Signer(),
            new PdfSignatureOptions { TimestampClient = hasTimestamp ? new TestTimestampAuthority() : null });
        var pdf = scenario == "LaterRevision" ? SigningTestDocuments.AddAnnotation(signed) : signed;
        var options = scenario switch
        {
            "Trusted" or "TimestampTrusted" => new PdfVerificationOptions { TrustedRoots = [TestCertificates.Root] },
            "Untrusted" => new PdfVerificationOptions { TrustedRoots = [TestCertificates.OtherRoot], RevocationMode = PdfRevocationMode.Offline },
            _ => null,
        };

        // Act: verify
        var signature = Assert.Single(PdfSignatureVerifier.Verify(pdf, options).Signatures);

        // Assert: exactly the four checks in order, with the expected results and a message each
        Assert.Equal(
            [PdfVerificationCheckKind.Chain, PdfVerificationCheckKind.Revocation, PdfVerificationCheckKind.Timestamp, PdfVerificationCheckKind.Coverage],
            signature.Checks.Select(check => check.Kind));
        Assert.Equal([chain, revocation, timestamp, coverage], signature.Checks.Select(check => check.Result));
        Assert.All(signature.Checks, check => Assert.False(string.IsNullOrWhiteSpace(check.Message)));
    }

    /// <summary>
    ///     Proves strict coverage: when the last signature is followed by bytes (here a permitted annotation), it is not
    ///     intact and gets an incomplete-coverage issue, so that not all signatures are intact; by default the same
    ///     file stays intact and only reports that it does not cover the whole file.
    /// </summary>
    /// <returns>A task that completes when the test has run.</returns>
    [Fact]
    public async Task PdfSignatureVerifier_Verify_RequireWholeFileCoverage_LastSignatureFollowedByChange_NotIntact()
    {
        // Arrange: a signed file followed by a permitted change
        var pdf = SigningTestDocuments.AddAnnotation(await SignWithAsync(TestCertificates.Signer()));

        // Act: verify by default and strictly
        var lenient = PdfSignatureVerifier.Verify(pdf);
        var strict = PdfSignatureVerifier.Verify(pdf, new PdfVerificationOptions { RequireWholeFileCoverage = true });

        // Assert: by default intact without covering the whole file
        var defaultSignature = Assert.Single(lenient.Signatures);
        Assert.True(defaultSignature.IsIntact);
        Assert.False(defaultSignature.CoversWholeFile);
        Assert.DoesNotContain(defaultSignature.Issues, issue => issue.Kind == PdfSignatureIssueKind.IncompleteCoverage);
        Assert.True(lenient.AreAllIntact);

        // Assert: strictly not intact, with the issue, and the change analysis still ran
        var strictSignature = Assert.Single(strict.Signatures);
        Assert.False(strictSignature.IsIntact);
        Assert.False(strict.AreAllIntact);
        var issue = Assert.Single(strictSignature.Issues, item => item.Kind == PdfSignatureIssueKind.IncompleteCoverage);
        Assert.Equal(PdfIssueSeverity.Error, issue.Severity);
        Assert.Equal(PdfErrorCodes.SignatureIncompleteCoverage, issue.Code);
        Assert.NotEmpty(strictSignature.LaterRevisions);
        Assert.True(strictSignature.AreChangesPermitted);
    }

    /// <summary>
    ///     Proves that strict coverage does not penalize a signature that is followed by a document timestamp, the
    ///     normal workflow: the timestamp, which is the last signature, covers the whole file, and the earlier signature
    ///     stays intact.
    /// </summary>
    /// <returns>A task that completes when the test has run.</returns>
    [Fact]
    public async Task PdfSignatureVerifier_Verify_RequireWholeFileCoverage_SignatureFollowedByDocTimestamp_StillIntact()
    {
        // Arrange: a signed file with a document timestamp after the signature
        var signed = await SignWithAsync(TestCertificates.Signer());
        var pdf = await PdfDocumentSigner.AddDocumentTimestampAsync(
            signed, new TestTimestampAuthority(), null, TestContext.Current.CancellationToken);

        // Act: verify strictly
        var verification = PdfSignatureVerifier.Verify(pdf, new PdfVerificationOptions { RequireWholeFileCoverage = true });

        // Assert: both are intact, the signature does not cover the whole file, and the timestamp does
        Assert.Equal(2, verification.Signatures.Count);
        Assert.True(verification.AreAllIntact);
        var signature = verification.Signatures.Single(item => item.Kind != PdfSignatureKind.DocumentTimestamp);
        var timestamp = verification.Signatures.Single(item => item.Kind == PdfSignatureKind.DocumentTimestamp);
        Assert.False(signature.CoversWholeFile);
        Assert.True(signature.IsIntact);
        Assert.True(timestamp.CoversWholeFile);
        Assert.True(timestamp.IsIntact);
    }

    /// <summary>
    ///     Proves that a timestamp earlier than the signing time the signature claims (beyond the tolerance) is reported
    ///     as inconsistent with a warning, that this does not change whether the signature is intact, and that a
    ///     timestamp later than the claim or within the tolerance is consistent.
    /// </summary>
    /// <returns>A task that completes when the test has run.</returns>
    [Fact]
    public async Task PdfSignatureVerifier_Verify_TimestampBeforeClaimedSigningTime_InconsistentWarningIntactUnchanged()
    {
        // Arrange: files signed at a given time, with timestamps an hour before, a minute before, and an hour after
        var signingTime = new DateTimeOffset(2026, 6, 1, 12, 0, 0, TimeSpan.Zero);
        async Task<byte[]> SignedWithTimestampAtAsync(TimeSpan offset) => await SignWithAsync(
            TestCertificates.Signer(),
            new PdfSignatureOptions { SigningTime = signingTime, TimestampClient = new TestTimestampAuthority { Time = signingTime + offset } });
        var before = await SignedWithTimestampAtAsync(TimeSpan.FromHours(-1));
        var within = await SignedWithTimestampAtAsync(TimeSpan.FromMinutes(-1));
        var after = await SignedWithTimestampAtAsync(TimeSpan.FromHours(1));

        // Act: verify with the default tolerance, and the within case without tolerance
        var beforeSignature = Assert.Single(PdfSignatureVerifier.Verify(before).Signatures);
        var withinSignature = Assert.Single(PdfSignatureVerifier.Verify(within).Signatures);
        var afterSignature = Assert.Single(PdfSignatureVerifier.Verify(after).Signatures);
        var strictSkew = Assert.Single(PdfSignatureVerifier.Verify(
            within, new PdfVerificationOptions { MaxTimestampClockSkew = TimeSpan.Zero }).Signatures);

        // Assert: an hour before is inconsistent, with a warning, a failed timestamp check, and unchanged integrity
        Assert.False(beforeSignature.Timestamp!.IsTimeConsistent);
        var issue = Assert.Single(beforeSignature.Issues, item => item.Kind == PdfSignatureIssueKind.InconsistentTimestamp);
        Assert.Equal(PdfIssueSeverity.Warning, issue.Severity);
        Assert.Equal(PdfErrorCodes.SignatureInconsistentTimestamp, issue.Code);
        Assert.True(beforeSignature.IsIntact);
        Assert.True(beforeSignature.Timestamp.IsValid);
        Assert.Equal(PdfCheckResult.Failed, ResultOf(beforeSignature, PdfVerificationCheckKind.Timestamp));

        // Assert: a minute before is within the tolerance, later is the normal case, and no tolerance flags the minute
        Assert.True(withinSignature.Timestamp!.IsTimeConsistent);
        Assert.DoesNotContain(withinSignature.Issues, item => item.Kind == PdfSignatureIssueKind.InconsistentTimestamp);
        Assert.True(afterSignature.Timestamp!.IsTimeConsistent);
        Assert.False(strictSkew.Timestamp!.IsTimeConsistent);
        Assert.True(strictSkew.IsIntact);
    }

    /// <summary>
    ///     Proves that a document timestamp makes no consistency claim, because it timestamps the document and the
    ///     signer claims no time for it.
    /// </summary>
    /// <returns>A task that completes when the test has run.</returns>
    [Fact]
    public async Task PdfSignatureVerifier_Verify_TimestampBeforeClaimedSigningTime_DocumentTimestamp_NoConsistencyClaim()
    {
        // Arrange: a document timestamp
        var pdf = await PdfDocumentSigner.AddDocumentTimestampAsync(
            SigningTestDocuments.SimpleDocument(), new TestTimestampAuthority(), null, TestContext.Current.CancellationToken);

        // Act: verify
        var signature = Assert.Single(PdfSignatureVerifier.Verify(pdf).Signatures);

        // Assert: valid, with nothing to compare
        Assert.Equal(PdfSignatureKind.DocumentTimestamp, signature.Kind);
        Assert.True(signature.Timestamp!.IsValid);
        Assert.Null(signature.Timestamp.IsTimeConsistent);
        Assert.DoesNotContain(signature.Issues, issue => issue.Kind == PdfSignatureIssueKind.InconsistentTimestamp);
    }

    /// <summary>
    ///     Proves that a verified timestamp reports its RFC 3161 details: the time, the policy, the imprint algorithm,
    ///     the serial number, the authority, and the authority chain.
    /// </summary>
    /// <returns>A task that completes when the test has run.</returns>
    [Fact]
    public async Task PdfSignatureVerifier_Verify_TimestampDetails_ReportsImprintAlgorithmSerialGenTimeAuthorityChain()
    {
        // Arrange: a signature with a timestamp
        var authority = new TestTimestampAuthority();
        var pdf = await SignWithAsync(TestCertificates.Signer(), new PdfSignatureOptions { TimestampClient = authority });

        // Act: verify with the test root
        var signature = Assert.Single(PdfSignatureVerifier.Verify(
            pdf, new PdfVerificationOptions { TrustedRoots = [TestCertificates.Root] }).Signatures);
        var timestamp = signature.Timestamp!;

        // Assert: every detail
        Assert.Equal(authority.Time, timestamp.Time);
        Assert.Equal(TestTimestampAuthority.PolicyOid, timestamp.PolicyOid);
        Assert.Equal(TestTimestampAuthority.HashOid(PdfDigestAlgorithm.Sha256), timestamp.ImprintAlgorithmOid);
        Assert.Matches("^[0-9A-F]+$", timestamp.SerialNumber!);
        Assert.Equal(TestCertificates.Tsa.Thumbprint, timestamp.Authority!.Thumbprint);
        Assert.True(timestamp.Chain!.IsValid);
        Assert.True(timestamp.IsTimeConsistent);
        Assert.True(timestamp.IsValid);
    }

    /// <summary>
    ///     Signs the simple test document.
    /// </summary>
    /// <param name="signer">The signer.</param>
    /// <param name="options">The signature options, or null.</param>
    /// <returns>The signed file.</returns>
    private static async Task<byte[]> SignWithAsync(IPdfSigner signer, PdfSignatureOptions? options = null) =>
        await PdfDocumentSigner.SignAsync(
            SigningTestDocuments.SimpleDocument(), signer, options, TestContext.Current.CancellationToken);

    /// <summary>
    ///     Gets the result of one kind of check of a signature.
    /// </summary>
    /// <param name="signature">The signature.</param>
    /// <param name="kind">The kind of check.</param>
    /// <returns>The result.</returns>
    private static PdfCheckResult ResultOf(PdfSignatureInfo signature, PdfVerificationCheckKind kind) =>
        signature.Checks.Single(check => check.Kind == kind).Result;
}
