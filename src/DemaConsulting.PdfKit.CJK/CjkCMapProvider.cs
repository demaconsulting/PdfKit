namespace DemaConsulting.PdfKit.CJK;

/// <summary>
///     Provides the predefined CMaps the package embeds to <see cref="PdfPredefinedCMaps"/>.
/// </summary>
/// <remarks>
///     The provider is stateless and thread-safe; <see cref="PdfKitCjk.Provider"/> is its single instance.
/// </remarks>
internal sealed class CjkCMapProvider : IPdfPredefinedCMapProvider
{
    /// <inheritdoc />
    public bool TryGetCMap(string name, out ReadOnlyMemory<byte> data)
    {
        ArgumentNullException.ThrowIfNull(name);

        var bytes = CjkCMapData.ReadBytes(name);
        data = bytes ?? default;
        return bytes is not null;
    }
}
