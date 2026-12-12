using System.Text;

namespace DemaConsulting.PdfKit.Core.Tests.TestSupport;

/// <summary>
///     A provider of predefined CMaps backed by a dictionary of CMap texts, which records the names it was asked for.
/// </summary>
/// <remarks>
///     Add the CMaps with a collection initializer (<c>new TestCMapProvider { ["Test-H"] = text }</c>), register it with
///     <see cref="PdfPredefinedCMaps.Register"/>, and remove it again (or reset the registry) when the test ends.
/// </remarks>
internal sealed class TestCMapProvider : Dictionary<string, string>, IPdfPredefinedCMapProvider
{
    /// <summary>
    ///     Gets the names asked for, in order.
    /// </summary>
    public List<string> Requests { get; } = [];

    /// <inheritdoc />
    public bool TryGetCMap(string name, out ReadOnlyMemory<byte> data)
    {
        lock (Requests)
        {
            Requests.Add(name);
        }

        if (TryGetValue(name, out var text))
        {
            data = Encoding.Latin1.GetBytes(text);
            return true;
        }

        data = default;
        return false;
    }
}
