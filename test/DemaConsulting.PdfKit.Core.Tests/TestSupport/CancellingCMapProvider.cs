namespace DemaConsulting.PdfKit.Core.Tests.TestSupport;

/// <summary>
///     A provider of predefined CMaps that has none and cancels a token the first time it is asked, so that a test can
///     cancel an operation deterministically in the middle of it: the provider is asked when a CJK font that names a
///     predefined CMap is used by the content being read.
/// </summary>
/// <remarks>
///     Register it with <see cref="PdfPredefinedCMaps.Register"/> in a test of the collection
///     <see cref="PredefinedCMapRegistry.CollectionName"/>, and reset the registry when the test ends. The font of
///     <see cref="CjkFontResource"/> asks for the predefined CMap <c>UniJIS-UCS2-H</c>.
/// </remarks>
/// <param name="source">The source of the token to cancel.</param>
internal sealed class CancellingCMapProvider(CancellationTokenSource source) : IPdfPredefinedCMapProvider
{
    /// <summary>
    ///     A font resource entry (for the page resources) of a CID font that names the predefined CMap
    ///     <c>UniJIS-UCS2-H</c> and has no ToUnicode map, as <c>/Font</c> dictionary entry text.
    /// </summary>
    public const string CjkFontResource =
        "/Cjk << /Type /Font /Subtype /Type0 /BaseFont /CjkTest /Encoding /UniJIS-UCS2-H /DescendantFonts [<< /Type /Font /Subtype /CIDFontType2 " +
        "/BaseFont /CjkTest /CIDSystemInfo << /Registry (Adobe) /Ordering (Japan1) /Supplement 2 >> >>] >>";

    /// <summary>
    ///     Gets the number of times the provider was asked for a CMap.
    /// </summary>
    public int Requests { get; private set; }

    /// <inheritdoc />
    public bool TryGetCMap(string name, out ReadOnlyMemory<byte> data)
    {
        Requests++;
        source.Cancel();
        data = default;
        return false;
    }
}
