using System.Net;

namespace DemaConsulting.PdfKit.Signing;

/// <summary>
///     The exception thrown when a time-stamping authority, or the client that reaches it, fails while a signature
///     timestamp or document timestamp is requested.
/// </summary>
/// <remarks>
///     <para>
///         A <see cref="PdfSigningException"/> with the extra information an application needs to react to a
///         timestamp failure: <see cref="Kind"/> says what went wrong (unreachable, timed out, HTTP status, rejected,
///         oversized response, invalid token), <see cref="StatusCode"/> holds the HTTP status, and
///         <see cref="IsTransient"/> says whether trying again later is worthwhile. One handler for
///         <see cref="PdfSigningException"/> therefore still catches every seal failure, and a handler for this type
///         separates the failures of the authority from those of the signer or the document. The inner exception holds
///         the underlying cause (for example the <see cref="HttpRequestException"/>) when there is one.
///     </para>
///     <para>
///         <see cref="PdfDocumentSigner"/> raises it for every failure of the authority, including a failure of a
///         custom <see cref="IPdfTimestampClient"/> and a timeout that the caller did not cancel. Instances are
///         immutable once thrown and are safe to share between threads.
///     </para>
/// </remarks>
public class PdfTimestampException : PdfSigningException
{
    /// <summary>
    ///     Initializes a new instance of the <see cref="PdfTimestampException"/> class with a default message.
    /// </summary>
    /// <remarks>
    ///     Provided for the standard exception constructor pattern; the library always supplies a message.
    /// </remarks>
    public PdfTimestampException()
        : base("The time-stamping authority failed.")
    {
    }

    /// <summary>
    ///     Initializes a new instance of the <see cref="PdfTimestampException"/> class with a message.
    /// </summary>
    /// <param name="message">A description of the failure; may be <see langword="null"/>.</param>
    public PdfTimestampException(string? message)
        : base(message)
    {
    }

    /// <summary>
    ///     Initializes a new instance of the <see cref="PdfTimestampException"/> class with a message and the
    ///     exception that caused it.
    /// </summary>
    /// <param name="message">A description of the failure; may be <see langword="null"/>.</param>
    /// <param name="innerException">The underlying cause; may be <see langword="null"/>.</param>
    public PdfTimestampException(string? message, Exception? innerException)
        : base(message, innerException)
    {
    }

    /// <summary>
    ///     Gets what went wrong; <see cref="PdfTimestampFailureKind.Other"/> by default.
    /// </summary>
    public PdfTimestampFailureKind Kind { get; init; }

    /// <summary>
    ///     Gets the HTTP status the authority answered with, or null when the failure is not an HTTP status (set for
    ///     <see cref="PdfTimestampFailureKind.HttpStatus"/>).
    /// </summary>
    public HttpStatusCode? StatusCode { get; init; }

    /// <summary>
    ///     Gets a value indicating whether the failure may go away when the request is repeated: the authority could
    ///     not be reached, an attempt timed out, or it answered with HTTP status 408, 429, 500, 502, 503, or 504.
    /// </summary>
    /// <remarks>
    ///     A rejection, an invalid or oversized response, and any other HTTP error status are not transient: a repeated
    ///     request would be refused or answered the same way. This is the classification
    ///     <see cref="PdfHttpTimestampClient.MaxRetries"/> uses.
    /// </remarks>
    public bool IsTransient => Kind switch
    {
        PdfTimestampFailureKind.Unreachable or PdfTimestampFailureKind.TimedOut => true,
        PdfTimestampFailureKind.HttpStatus => StatusCode is HttpStatusCode.RequestTimeout
            or HttpStatusCode.TooManyRequests
            or HttpStatusCode.InternalServerError
            or HttpStatusCode.BadGateway
            or HttpStatusCode.ServiceUnavailable
            or HttpStatusCode.GatewayTimeout,
        _ => false,
    };

    /// <inheritdoc />
    protected override string DefaultCode => PdfErrorCodes.SigningTimestampFailed;
}
