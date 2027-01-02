namespace DemaConsulting.PdfKit.Signing.Tests.TestSupport;

/// <summary>
///     A timestamp client that always fails with an exception the test chooses, for the failure classification tests.
/// </summary>
/// <param name="failure">Creates the exception to throw; receives the token the signer passed.</param>
internal sealed class FailingTimestampClient(Func<CancellationToken, Exception> failure) : IPdfTimestampClient
{
    /// <summary>
    ///     The number of requests made.
    /// </summary>
    private int _calls;

    /// <summary>
    ///     Initializes a new instance of the <see cref="FailingTimestampClient"/> class that throws one exception.
    /// </summary>
    /// <param name="exception">The exception to throw.</param>
    public FailingTimestampClient(Exception exception)
        : this(_ => exception)
    {
    }

    /// <inheritdoc />
    public int EstimatedTokenSize => 4096;

    /// <summary>
    ///     Gets the number of requests made.
    /// </summary>
    public int Calls => Volatile.Read(ref _calls);

    /// <inheritdoc />
    public Task<byte[]> GetTimestampTokenAsync(
        ReadOnlyMemory<byte> hash,
        PdfDigestAlgorithm digestAlgorithm,
        CancellationToken cancellationToken)
    {
        Interlocked.Increment(ref _calls);
        return Task.FromException<byte[]>(failure(cancellationToken));
    }
}
