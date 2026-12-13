using DemaConsulting.PdfKit.Objects;

namespace DemaConsulting.PdfKit;

/// <summary>
///     An ICC-based color space (<c>[/ICCBased stream]</c>, ISO 32000-2 §8.6.5.5): the components are defined by an
///     embedded ICC profile.
/// </summary>
/// <remarks>
///     Immutable; the profile stream belongs to the document, so <see cref="GetProfileBytes"/> needs the document to be
///     open. PdfKit does not read the profile: it hands over its bytes.
/// </remarks>
public sealed class PdfIccBasedColorSpace : PdfColorSpaceInfo
{
    /// <summary>
    ///     The largest size of a decoded ICC profile read by <see cref="GetProfileBytes"/>: 64 MiB.
    /// </summary>
    private const long MaxProfileBytes = 64L * 1024 * 1024;

    /// <summary>
    ///     The document that resolves the references of the profile stream.
    /// </summary>
    private readonly IPdfObjectResolver _resolver;

    /// <summary>
    ///     Initializes a new instance of the <see cref="PdfIccBasedColorSpace"/> class.
    /// </summary>
    /// <param name="definition">The color space array.</param>
    /// <param name="profile">The profile stream.</param>
    /// <param name="components">The number of components (<c>/N</c>): 1, 3, or 4.</param>
    /// <param name="alternate">The alternate color space, or null.</param>
    /// <param name="range">The component ranges, or null.</param>
    /// <param name="resolver">The document of the profile.</param>
    internal PdfIccBasedColorSpace(
        PdfObject definition,
        PdfStream profile,
        int components,
        PdfColorSpaceInfo? alternate,
        IReadOnlyList<double>? range,
        IPdfObjectResolver resolver)
        : base(PdfColorSpaceFamily.IccBased, components, definition)
    {
        Profile = profile;
        N = components;
        Alternate = alternate;
        Range = range;
        _resolver = resolver;
    }

    /// <summary>
    ///     Gets the number of color components (<c>/N</c> of the profile stream): 1, 3, or 4.
    /// </summary>
    public int N { get; }

    /// <summary>
    ///     Gets the profile stream.
    /// </summary>
    public PdfStream Profile { get; }

    /// <summary>
    ///     Gets the alternate color space a consumer may use when it cannot read the profile (<c>/Alternate</c>), or
    ///     null when the profile stream names none (a consumer then uses the device space with <see cref="N"/>
    ///     components).
    /// </summary>
    public PdfColorSpaceInfo? Alternate { get; }

    /// <summary>
    ///     Gets the valid ranges of the components (<c>/Range</c>): a minimum and a maximum for each, <c>2 × N</c>
    ///     numbers; null when the profile stream has none or the array is not usable (the default range is 0 to 1 for
    ///     each component).
    /// </summary>
    public IReadOnlyList<double>? Range { get; }

    /// <summary>
    ///     Decodes the ICC profile: the profile stream's data after its filters.
    /// </summary>
    /// <remarks>
    ///     The profile is decoded on each call (nothing is kept), so a caller that needs it more than once keeps the
    ///     result. The result is limited to 64 MiB.
    /// </remarks>
    /// <returns>A new array holding the bytes of the ICC profile.</returns>
    /// <exception cref="PdfFormatException">
    ///     Thrown when the stream's filters are malformed, its data is not valid for a filter, or the decoded data
    ///     exceeds the limit.
    /// </exception>
    /// <exception cref="PdfUnsupportedFeatureException">Thrown when a filter of the stream is unknown.</exception>
    /// <exception cref="ObjectDisposedException">Thrown when the document has been disposed and a reference must be resolved.</exception>
    public byte[] GetProfileBytes() => Profile.GetDecodedData(_resolver, MaxProfileBytes);

    /// <inheritdoc/>
    internal override int? GetAlternateComponentCount() => N;

    /// <inheritdoc/>
    internal override bool ConvertToAlternate(ReadOnlySpan<double> components, Span<double> alternate)
    {
        // The components are the alternate space's as they are (the profile is not read)
        if (components.Length < N || alternate.Length < N)
        {
            return false;
        }

        components[..N].CopyTo(alternate);
        return true;
    }
}
