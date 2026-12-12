namespace DemaConsulting.PdfKit.CJK.Tests;

/// <summary>
///     Unit tests of the CjkRegistration unit: <see cref="PdfKitCjk"/> and the provider it registers.
/// </summary>
public class CjkRegistrationTests
{
    /// <summary>
    ///     Proves that the provider returns the bytes of a CMap the package carries, and nothing for any other name,
    ///     and rejects a null name.
    /// </summary>
    [Fact]
    public void CjkRegistration_Provider_KnownUnknownAndNullNames()
    {
        // Act: ask for a carried CMap and for names the package does not carry
        var known = PdfKitCjk.Provider.TryGetCMap("UniJIS-UCS2-H", out var data);
        var unknown = PdfKitCjk.Provider.TryGetCMap("NoSuchCMap", out var none);
        var traversal = PdfKitCjk.Provider.TryGetCMap("..\\thirdparty\\H", out var path);

        // Assert: the resource text for the known name, nothing otherwise, and a null name is rejected
        Assert.True(known);
        Assert.Contains("%%BeginResource: CMap (UniJIS-UCS2-H)", System.Text.Encoding.Latin1.GetString(data.Span), StringComparison.Ordinal);
        Assert.False(unknown);
        Assert.True(none.IsEmpty);
        Assert.False(traversal);
        Assert.True(path.IsEmpty);
        Assert.Throws<ArgumentNullException>(() => PdfKitCjk.Provider.TryGetCMap(null!, out _));
    }

    /// <summary>
    ///     Proves that registering twice registers the single provider once, and that it can be removed.
    /// </summary>
    [Fact]
    public void CjkRegistration_Register_Twice_RegistersOnce()
    {
        // Arrange: a registry without the package
        PdfPredefinedCMaps.Reset();

        // Act: register twice
        PdfKitCjk.Register();
        PdfKitCjk.Register();

        // Assert: the CMaps are available, and one removal removes the provider
        Assert.True(PdfPredefinedCMaps.IsAvailable("90ms-RKSJ-V"));
        Assert.True(PdfPredefinedCMaps.Unregister(PdfKitCjk.Provider));
        Assert.False(PdfPredefinedCMaps.Unregister(PdfKitCjk.Provider));
        PdfKitCjk.Register();
    }

    /// <summary>
    ///     Proves that the provider is a single instance, and that the list of names is a copy that can be changed
    ///     without effect.
    /// </summary>
    [Fact]
    public void CjkRegistration_CMapNames_ListsNamesAsACopy()
    {
        // Act: read the names twice
        var first = PdfKitCjk.CMapNames;
        var second = PdfKitCjk.CMapNames;

        // Assert: 59 encoding CMaps and 5 CID to Unicode maps, equal lists that are not the same object
        Assert.Equal(64, first.Count);
        Assert.Equal(first, second);
        Assert.NotSame(first, second);
        Assert.Contains("Adobe-Korea1-UCS2", first);
        Assert.Same(PdfKitCjk.Provider, PdfKitCjk.Provider);
    }
}
