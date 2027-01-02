namespace DemaConsulting.PdfKit.Signing;

/// <summary>
///     The kinds of failure of a time-stamping authority or of the client that reaches it, as reported by
///     <see cref="PdfTimestampException.Kind"/>.
/// </summary>
/// <remarks>
///     Values are only ever appended, so an application can switch on the kinds it knows and treat the others like
///     <see cref="Other"/>.
/// </remarks>
public enum PdfTimestampFailureKind
{
    /// <summary>
    ///     Any other failure of the authority or its client, including the failure of a custom
    ///     <see cref="IPdfTimestampClient"/>.
    /// </summary>
    Other = 0,

    /// <summary>
    ///     The request could not be sent or the connection failed (the inner exception is the transport exception).
    /// </summary>
    Unreachable,

    /// <summary>
    ///     An attempt timed out while the caller did not cancel the operation.
    /// </summary>
    TimedOut,

    /// <summary>
    ///     The authority answered with an HTTP error status (<see cref="PdfTimestampException.StatusCode"/> is set).
    /// </summary>
    HttpStatus,

    /// <summary>
    ///     The authority did not grant the request, or its response does not answer the request (imprint or nonce).
    /// </summary>
    Rejected,

    /// <summary>
    ///     The response is larger than <see cref="PdfHttpTimestampClient.MaxResponseSize"/>.
    /// </summary>
    ResponseTooLarge,

    /// <summary>
    ///     The token is malformed, does not cover the digest that was requested (or uses another algorithm), or its
    ///     signature does not verify.
    /// </summary>
    InvalidToken,
}
