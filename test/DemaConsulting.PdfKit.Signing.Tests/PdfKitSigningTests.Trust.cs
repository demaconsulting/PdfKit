using System.Net;
using DemaConsulting.PdfKit.Signing.Tests.TestSupport;

namespace DemaConsulting.PdfKit.Signing.Tests;

/// <summary>
///     System tests for PdfKitSigning: verification against caller-supplied trust without the network, and the failure
///     model of the time-stamping authority.
/// </summary>
public partial class PdfKitSigningTests
{
    /// <summary>
    ///     Proves offline verification end to end: a file signed with a private hierarchy is verified against the supplied
    ///     roots with the stated revocation mode, the summary lists what was and was not checked, and nothing connects to
    ///     the listener that the certificates name for their revocation data.
    /// </summary>
    /// <returns>A task that completes when the test has run.</returns>
    [Fact]
    public async Task PdfKitSigning_Verify_OfflineTrustedRoots_NoNetworkAndStatedRevocationMode()
    {
        // Arrange: a hierarchy whose certificates name the guard, with its revocation data served
        using var fixture = new OfflineTrustFixture();
        fixture.ServeRevocationLists();
        fixture.ServeIssuer();
        var signed = await PdfDocumentSigner.SignAsync(
            SigningTestDocuments.SimpleDocument(), fixture.Signer(embedIntermediate: false), null, TestContext.Current.CancellationToken);

        // Act: verify against the roots and intermediates, with revocation mode none, and offline with nothing cached
        var notChecked = PdfSignatureVerifier.Verify(
            signed,
            new PdfVerificationOptions { TrustedRoots = [fixture.Root], IntermediateCertificates = [fixture.Intermediate] });
        var offline = PdfSignatureVerifier.Verify(
            signed,
            new PdfVerificationOptions
            {
                TrustedRoots = [fixture.Root],
                IntermediateCertificates = [fixture.Intermediate],
                RevocationMode = PdfRevocationMode.Offline,
            });

        // Assert: trusted with revocation not checked, and failed closed when revocation must be checked offline
        var trusted = Assert.Single(notChecked.Signatures);
        Assert.True(trusted.IsTrusted);
        Assert.Equal(PdfRevocationMode.None, notChecked.RevocationMode);
        Assert.Equal(PdfCheckResult.NotChecked, trusted.Checks.Single(check => check.Kind == PdfVerificationCheckKind.Revocation).Result);
        var failedClosed = Assert.Single(offline.Signatures);
        Assert.False(failedClosed.IsTrusted);
        Assert.Equal(PdfRevocationMode.Offline, offline.RevocationMode);
        Assert.Equal(PdfCheckResult.Inconclusive, failedClosed.Checks.Single(check => check.Kind == PdfVerificationCheckKind.Revocation).Result);

        // Assert: neither verification touched the network
        Assert.Equal(0, fixture.Guard.Connections);
    }

    /// <summary>
    ///     Proves that a time-stamping authority that is down is one failure type: a handler for the signing exception
    ///     catches it, the timestamp exception says what went wrong, and the cause is kept.
    /// </summary>
    /// <returns>A task that completes when the test has run.</returns>
    [Fact]
    public async Task PdfKitSigning_Sign_TimestampAuthorityDown_SinglePdfSigningExceptionBaseCatchable()
    {
        // Arrange: a client over an HTTP handler that answers 503, and a client over a handler that cannot connect
        var pdf = SigningTestDocuments.SimpleDocument();
        using var unavailable = new HttpClient(new FixedStatusHandler(HttpStatusCode.ServiceUnavailable));
        using var unreachable = new HttpClient(new FailingHandler());
        var clients = new IPdfTimestampClient[]
        {
            new PdfHttpTimestampClient(new Uri("https://tsa.example.test/"), unavailable),
            new PdfHttpTimestampClient(new Uri("https://tsa.example.test/"), unreachable),
        };

        // Act: sign with each, catching the base type only
        var failures = new List<PdfSigningException>();
        foreach (var client in clients)
        {
            try
            {
                await PdfDocumentSigner.SignAsync(
                    pdf, TestCertificates.Signer(), new PdfSignatureOptions { TimestampClient = client }, TestContext.Current.CancellationToken);
            }
            catch (PdfSigningException ex)
            {
                failures.Add(ex);
            }
        }

        // Assert: both are timestamp failures with their kind, status, transience, and cause
        Assert.Equal(2, failures.Count);
        var status = Assert.IsType<PdfTimestampException>(failures[0]);
        Assert.Equal(PdfTimestampFailureKind.HttpStatus, status.Kind);
        Assert.Equal(HttpStatusCode.ServiceUnavailable, status.StatusCode);
        Assert.True(status.IsTransient);
        var connection = Assert.IsType<PdfTimestampException>(failures[1]);
        Assert.Equal(PdfTimestampFailureKind.Unreachable, connection.Kind);
        Assert.IsType<HttpRequestException>(connection.InnerException);
        Assert.All(failures, failure => Assert.Equal(PdfErrorCodes.SigningTimestampFailed, failure.Code));
    }

    /// <summary>
    ///     A message handler that answers every request with one status.
    /// </summary>
    /// <param name="status">The status.</param>
    private sealed class FixedStatusHandler(HttpStatusCode status) : HttpMessageHandler
    {
        /// <inheritdoc />
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken) =>
            Task.FromResult(new HttpResponseMessage(status));
    }

    /// <summary>
    ///     A message handler whose requests fail like an unreachable host.
    /// </summary>
    private sealed class FailingHandler : HttpMessageHandler
    {
        /// <inheritdoc />
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken) =>
            Task.FromException<HttpResponseMessage>(new HttpRequestException("No such host is known."));
    }
}
