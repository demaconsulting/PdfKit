using System.Security.Cryptography.X509Certificates;

namespace DemaConsulting.PdfKit.Signing;

/// <summary>
///     The details a custom signature appearance can show, passed to <see cref="PdfSignatureAppearance.Draw"/>.
/// </summary>
/// <remarks>
///     Created by the library for one drawing; immutable and thread-safe.
/// </remarks>
public sealed class PdfSignatureAppearanceContext
{
    /// <summary>
    ///     Initializes a new instance of the <see cref="PdfSignatureAppearanceContext"/> class.
    /// </summary>
    /// <param name="width">The width of the appearance as displayed, in points.</param>
    /// <param name="height">The height of the appearance as displayed, in points.</param>
    /// <param name="signerName">The signer name.</param>
    /// <param name="signingTime">The signing time.</param>
    /// <param name="reason">The reason, or null.</param>
    /// <param name="location">The location, or null.</param>
    /// <param name="certificate">The signer certificate.</param>
    internal PdfSignatureAppearanceContext(
        double width,
        double height,
        string signerName,
        DateTimeOffset signingTime,
        string? reason,
        string? location,
        X509Certificate2 certificate)
    {
        Width = width;
        Height = height;
        SignerName = signerName;
        SigningTime = signingTime;
        Reason = reason;
        Location = location;
        Certificate = certificate;
    }

    /// <summary>
    ///     Gets the width of the appearance as displayed, in points.
    /// </summary>
    public double Width { get; }

    /// <summary>
    ///     Gets the height of the appearance as displayed, in points.
    /// </summary>
    public double Height { get; }

    /// <summary>
    ///     Gets the printed name of the signer (<c>/Name</c>).
    /// </summary>
    public string SignerName { get; }

    /// <summary>
    ///     Gets the signing time recorded in <c>/M</c>.
    /// </summary>
    public DateTimeOffset SigningTime { get; }

    /// <summary>
    ///     Gets the reason, the meaning of the signature (<c>/Reason</c>), or null.
    /// </summary>
    public string? Reason { get; }

    /// <summary>
    ///     Gets the location (<c>/Location</c>), or null.
    /// </summary>
    public string? Location { get; }

    /// <summary>
    ///     Gets the signer certificate.
    /// </summary>
    public X509Certificate2 Certificate { get; }
}
