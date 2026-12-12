using System.Text;
using DemaConsulting.PdfKit.Core.Tests.TestSupport;
using DemaConsulting.PdfKit.Objects;

namespace DemaConsulting.PdfKit.Core.Tests.Fonts;

/// <summary>
///     Unit tests for the PredefinedCMaps unit (<see cref="PdfPredefinedCMaps"/> and
///     <see cref="IPdfPredefinedCMapProvider"/>), and for how fonts use it: predefined encoding CMaps and the CID to
///     Unicode maps of the Adobe CJK character collections.
/// </summary>
/// <remarks>
///     The registry is process-wide, so every test resets it first and removes what it registered; the tests run in
///     the collection that serializes everything touching it. The providers are small in-memory test doubles that
///     serve hand-written CMaps, so each mapping and its expected effect is visible in the test; the CMap parser is a
///     documented dependency and is used for real. Discovery of the real CJK package is tested in its own test project.
/// </remarks>
[Collection(PredefinedCMapRegistry.CollectionName)]
public class PredefinedCMapsTests
{
    /// <summary>
    ///     A horizontal CMap with two-byte codes that maps <c>A</c> to <c>Z</c> (0x41 to 0x5A) to CIDs from 100.
    /// </summary>
    private const string HorizontalCMap =
        "/CIDInit /ProcSet findresource begin 12 dict begin begincmap\n" +
        "/CMapName /Test-H def\n" +
        "1 begincodespacerange <0000> <FFFF> endcodespacerange\n" +
        "1 begincidrange <0041> <005A> 100 endcidrange\n" +
        "endcmap CMapName currentdict /CMap defineresource pop end end";

    /// <summary>
    ///     The vertical CMap that uses <see cref="HorizontalCMap"/> and maps one more code.
    /// </summary>
    private const string VerticalCMap =
        "/CIDInit /ProcSet findresource begin 12 dict begin begincmap\n" +
        "/Test-H usecmap\n" +
        "/CMapName /Test-V def /WMode 1 def\n" +
        "1 begincidchar <0061> 500 endcidchar\n" +
        "endcmap CMapName currentdict /CMap defineresource pop end end";

    /// <summary>
    ///     A CID to Unicode map that maps CIDs 100 to 105 to the hiragana from A.
    /// </summary>
    private const string JapaneseUnicode =
        "/CIDInit /ProcSet findresource begin 12 dict begin begincmap\n" +
        "1 begincodespacerange <0000> <FFFF> endcodespacerange\n" +
        "1 beginbfrange <0064> <0069> <3042> endbfrange\n" +
        "endcmap CMapName currentdict /CMap defineresource pop end end";

    /// <summary>
    ///     A CID to Unicode map for Simplified Chinese that maps CID 100 to one ideograph.
    /// </summary>
    private const string ChineseUnicode =
        "/CIDInit /ProcSet findresource begin 12 dict begin begincmap\n" +
        "1 begincodespacerange <0000> <FFFF> endcodespacerange\n" +
        "1 beginbfchar <0064> <4E2D> endbfchar\n" +
        "endcmap CMapName currentdict /CMap defineresource pop end end";

    /// <summary>
    ///     Proves that without a provider, and without the CJK package (which this test project does not reference),
    ///     a predefined CJK CMap is not available, asking never fails, and the built-in Identity CMaps are always
    ///     available.
    /// </summary>
    [Fact]
    public void PredefinedCMaps_IsAvailable_NoProvider_OnlyIdentity()
    {
        // Arrange: a registry in the state of a new process
        PdfPredefinedCMaps.Reset();

        // Act and assert: discovery finds nothing and is harmless; the Identity CMaps need no data; null is rejected
        Assert.False(PdfPredefinedCMaps.IsAvailable("UniJIS-UCS2-H"));
        Assert.False(PdfPredefinedCMaps.IsAvailable("UniJIS-UCS2-H"));
        Assert.True(PdfPredefinedCMaps.IsAvailable("Identity-H"));
        Assert.True(PdfPredefinedCMaps.IsAvailable("Identity-V"));
        Assert.Throws<ArgumentNullException>(() => PdfPredefinedCMaps.IsAvailable(null!));
    }

    /// <summary>
    ///     Proves that a registered provider supplies a CMap, that a CMap that uses another gets its parent from the
    ///     providers too, that registering the same provider twice is harmless, and that removing it removes the CMaps.
    /// </summary>
    [Fact]
    public void PredefinedCMaps_Register_Provider_SuppliesCMapsAndParents()
    {
        // Arrange: a provider with a horizontal CMap and a vertical one that uses it
        PdfPredefinedCMaps.Reset();
        var provider = new TestCMapProvider { ["Test-H"] = HorizontalCMap, ["Test-V"] = VerticalCMap };

        // Act: register twice and ask for the vertical CMap
        PdfPredefinedCMaps.Register(provider);
        PdfPredefinedCMaps.Register(provider);
        var found = PdfPredefinedCMaps.TryGetCMap("Test-V", out var vertical);

        // Assert: the vertical CMap has its own mapping, the parent's, and the vertical writing mode
        Assert.True(found);
        Assert.True(vertical!.IsVertical);
        Assert.Equal(500, vertical.GetCid(0x61));
        Assert.Equal(100, vertical.GetCid(0x41));
        Assert.Equal("Test-V", vertical.Name);
        Assert.Same(vertical, PdfPredefinedCMaps.TryGetCMap("Test-V", out var again) ? again : null);

        // Act: remove the provider
        Assert.True(PdfPredefinedCMaps.Unregister(provider));
        Assert.False(PdfPredefinedCMaps.Unregister(provider));

        // Assert: the CMaps are gone
        Assert.False(PdfPredefinedCMaps.IsAvailable("Test-H"));
        Assert.Throws<ArgumentNullException>(() => PdfPredefinedCMaps.Register(null!));
        Assert.Throws<ArgumentNullException>(() => PdfPredefinedCMaps.Unregister(null!));
    }

    /// <summary>
    ///     Proves that providers are asked in the order of registration, that a provider that returns empty data or
    ///     nothing is passed over, and that a CMap whose used CMap is missing is not available.
    /// </summary>
    [Fact]
    public void PredefinedCMaps_TryGetCMap_ProviderOrderEmptyDataAndMissingParent()
    {
        // Arrange: three providers: one with empty data for a name, then one with the CMap, then another with a
        // different CMap of the same name, and a vertical CMap whose horizontal CMap nobody has
        PdfPredefinedCMaps.Reset();
        var empty = new TestCMapProvider { ["Test-H"] = string.Empty };
        var first = new TestCMapProvider { ["Test-H"] = HorizontalCMap, ["Orphan-V"] = VerticalCMap.Replace("/Test-H usecmap", "/Missing-H usecmap", StringComparison.Ordinal) };
        var second = new TestCMapProvider { ["Test-H"] = HorizontalCMap.Replace("100 endcidrange", "200 endcidrange", StringComparison.Ordinal) };
        PdfPredefinedCMaps.Register(empty);
        PdfPredefinedCMaps.Register(first);
        PdfPredefinedCMaps.Register(second);

        // Act and assert: the first provider with data wins; the orphan is not available
        Assert.True(PdfPredefinedCMaps.TryGetCMap("Test-H", out var horizontal));
        Assert.Equal(100, horizontal.GetCid(0x41));
        Assert.False(PdfPredefinedCMaps.TryGetCMap("Orphan-V", out _));
        Assert.False(PdfPredefinedCMaps.IsAvailable("Orphan-V"));

        // Cleanup
        PdfPredefinedCMaps.Reset();
    }

    /// <summary>
    ///     Proves that concurrent first use of a CMap by several threads is safe, gives every thread the same shared
    ///     instance, and asks the providers for the CMap once.
    /// </summary>
    [Fact]
    public void PredefinedCMaps_TryGetCMap_ConcurrentUse_SharesOneInstance()
    {
        // Arrange: a provider with the CMap that records what it is asked for
        PdfPredefinedCMaps.Reset();
        var provider = new TestCMapProvider { ["Test-H"] = HorizontalCMap };
        PdfPredefinedCMaps.Register(provider);

        // Act: ask from many threads at once
        var results = new object?[64];
        Parallel.For(0, results.Length, index =>
        {
            results[index] = PdfPredefinedCMaps.TryGetCMap("Test-H", out var cmap) ? cmap : null;
        });

        // Assert: every thread got the same CMap, which was requested and parsed once
        Assert.NotNull(results[0]);
        Assert.All(results, result => Assert.Same(results[0], result));
        Assert.Equal(["Test-H"], provider.Requests);

        // Cleanup
        PdfPredefinedCMaps.Reset();
    }

    /// <summary>
    ///     Proves that a CMap parsed from a provider while the registration changes is not served after the change:
    ///     the next lookup asks the providers of the new registration.
    /// </summary>
    [Fact]
    public async Task PredefinedCMaps_TryGetCMap_RegistrationChangedWhileParsing_StaleCMapNotServed()
    {
        // Arrange: a provider that waits inside its first request, and the CMap it would give (CIDs from 100)
        PdfPredefinedCMaps.Reset();
        using var entered = new ManualResetEventSlim();
        using var release = new ManualResetEventSlim();
        var slow = new BlockingProvider(HorizontalCMap, entered, release);
        var fresh = new TestCMapProvider { ["Test-H"] = HorizontalCMap.Replace("100 endcidrange", "200 endcidrange", StringComparison.Ordinal) };
        PdfPredefinedCMaps.Register(slow);
        var inFlight = Task.Run(() => PdfPredefinedCMaps.TryGetCMap("Test-H", out var cmap) ? cmap : null, TestContext.Current.CancellationToken);
        Assert.True(entered.Wait(TimeSpan.FromSeconds(30), TestContext.Current.CancellationToken));

        // Act: replace the provider while the first lookup is inside it, then let the first lookup finish
        Assert.True(PdfPredefinedCMaps.Unregister(slow));
        PdfPredefinedCMaps.Register(fresh);
        release.Set();
        var stale = await inFlight;
        var found = PdfPredefinedCMaps.TryGetCMap("Test-H", out var current);

        // Assert: the in-flight lookup used the provider it asked, and the next lookup has the new provider's CMap
        Assert.Equal(100, stale!.GetCid(0x41));
        Assert.True(found);
        Assert.Equal(200, current!.GetCid(0x41));
        Assert.NotSame(stale, current);

        // Cleanup
        PdfPredefinedCMaps.Reset();
    }

    /// <summary>
    ///     Proves that a composite font that names a predefined CMap a provider has gets CIDs from it, takes its
    ///     writing mode, and gets Unicode text through the CID to Unicode map of its Adobe character collection, and
    ///     that codes without a CID have no text.
    /// </summary>
    [Fact]
    public void PredefinedCMaps_FontDecoding_PredefinedCMapAndCollection_MapsCidsAndText()
    {
        // Arrange: a provider with the CMaps and the Adobe-Japan1 CID to Unicode map; two fonts that use them
        PdfPredefinedCMaps.Reset();
        PdfPredefinedCMaps.Register(new TestCMapProvider { ["Test-H"] = HorizontalCMap, ["Test-V"] = VerticalCMap, ["Adobe-Japan1-UCS2"] = JapaneseUnicode });
        var resolver = new TestObjectResolver();

        // Act: load the horizontal and the vertical font
        var horizontal = PdfDocumentFont.Load(CompositeFont(new PdfName("Test-H"), "Japan1"), resolver);
        var vertical = PdfDocumentFont.Load(CompositeFont(new PdfName("Test-V"), "Japan1"), resolver);

        // Assert: CIDs 100 and 101 come from the codes A and B, and their text from the collection's map
        Assert.Equal(100, horizontal.GetCid(0x41));
        Assert.Equal("あ", horizontal.GetUnicode(0x41));
        Assert.Equal("ぃ", horizontal.GetUnicode(0x42));
        Assert.False(horizontal.IsVertical);
        Assert.Empty(horizontal.Warnings);

        // Assert: a code without CID (CID 0) and a CID the map lacks (CID 500) have no text
        Assert.Null(horizontal.GetUnicode(0x61));
        Assert.Null(vertical.GetUnicode(0x61));
        Assert.Equal(500, vertical.GetCid(0x61));
        Assert.True(vertical.IsVertical);
    }

    /// <summary>
    ///     Proves that a font in an Adobe CJK character collection with Identity-H encoding, whose codes are CIDs,
    ///     gets text from the collection's CID to Unicode map, that a ToUnicode CMap takes precedence without the
    ///     collection's map being read, and that other collections are not mapped.
    /// </summary>
    [Fact]
    public void PredefinedCMaps_FontDecoding_IdentityEncodingInCollection_UsesCollectionMapOnlyWithoutToUnicode()
    {
        // Arrange: a provider that counts what it is asked for, with the Simplified Chinese CID to Unicode map
        PdfPredefinedCMaps.Reset();
        var provider = new TestCMapProvider { ["Adobe-GB1-UCS2"] = ChineseUnicode, ["Adobe-Japan1-UCS2"] = JapaneseUnicode };
        PdfPredefinedCMaps.Register(provider);
        var resolver = new TestObjectResolver();
        var withToUnicode = CompositeFont(new PdfName("Identity-H"), "GB1");
        withToUnicode["ToUnicode"] = resolver.Add(
            1,
            new PdfStream([], Encoding.Latin1.GetBytes("/CIDInit /ProcSet findresource begin 12 dict begin begincmap\n1 begincodespacerange <0000> <FFFF> endcodespacerange\n1 beginbfchar <0064> <0058> endbfchar\nendcmap CMapName currentdict /CMap defineresource pop end end")));

        // Act: load the fonts
        var gb = PdfDocumentFont.Load(CompositeFont(new PdfName("Identity-H"), "GB1"), resolver);
        var mapped = PdfDocumentFont.Load(withToUnicode, resolver);
        var requestsAfterMapped = provider.Requests.Count;
        var other = PdfDocumentFont.Load(CompositeFont(new PdfName("Identity-H"), "Identity"), resolver);

        // Assert: CID 100 is the ideograph; the ToUnicode font keeps its own text and never read the collection map
        Assert.Equal("中", gb.GetUnicode(100));
        Assert.Equal("X", mapped.GetUnicode(100));
        Assert.Equal(["Adobe-GB1-UCS2"], provider.Requests);
        Assert.Equal(1, requestsAfterMapped);

        // Assert: a font of no CJK collection has no text
        Assert.Null(other.GetUnicode(100));
        Assert.Single(provider.Requests);
    }

    /// <summary>
    ///     Proves that the reason a CJK font has no text suggests the CJK package only while no provider is
    ///     registered, for both an unavailable encoding CMap and an unavailable CID to Unicode map.
    /// </summary>
    [Fact]
    public void PredefinedCMaps_GetUnmappedReason_SuggestsPackageOnlyWithoutProviders()
    {
        // Arrange: no provider; fonts with an unavailable encoding CMap and with an unavailable collection map
        PdfPredefinedCMaps.Reset();
        var resolver = new TestObjectResolver();
        var encoding = PdfDocumentFont.Load(CompositeFont(new PdfName("GBK-EUC-H"), "GB1"), resolver);
        var collection = PdfDocumentFont.Load(CompositeFont(new PdfName("Identity-H"), "Korea1"), resolver);

        // Act and assert: both reasons name what is missing and suggest the package
        Assert.Equal(
            "CID font without ToUnicode; predefined CMap GBK-EUC-H (character collection Adobe-GB1) is not available; reference DemaConsulting.PdfKit.CJK",
            encoding.GetUnmappedReason());
        Assert.Equal(
            "CID font without ToUnicode; the CID to Unicode map Adobe-Korea1-UCS2 is not available; reference DemaConsulting.PdfKit.CJK",
            collection.GetUnmappedReason());
        Assert.Null(collection.GetUnicode(100));
        Assert.Null(encoding.GetCid(0x4142));

        // Act: register a provider that has neither CMap
        PdfPredefinedCMaps.Register(new TestCMapProvider());

        // Assert: the CMaps are still reported as not available, without the suggestion
        Assert.Equal(
            "CID font without ToUnicode; predefined CMap GBK-EUC-H (character collection Adobe-GB1) is not available",
            encoding.GetUnmappedReason());
        Assert.Equal(
            "CID font without ToUnicode; the CID to Unicode map Adobe-Korea1-UCS2 is not available",
            collection.GetUnmappedReason());

        // Cleanup
        PdfPredefinedCMaps.Reset();
    }

    /// <summary>
    ///     Creates a Type 0 font over a CIDFont of an Adobe character collection.
    /// </summary>
    /// <param name="encoding">The encoding name.</param>
    /// <param name="ordering">The ordering of the collection (registry Adobe).</param>
    /// <returns>The font dictionary.</returns>
    private static PdfDictionary CompositeFont(PdfName encoding, string ordering) => new()
    {
        ["Type"] = new PdfName("Font"),
        ["Subtype"] = new PdfName("Type0"),
        ["BaseFont"] = new PdfName("Test"),
        ["Encoding"] = encoding,
        ["DescendantFonts"] = new PdfArray(
        [
            new PdfDictionary
            {
                ["Type"] = new PdfName("Font"),
                ["Subtype"] = new PdfName("CIDFontType0"),
                ["BaseFont"] = new PdfName("Test"),
                ["CIDSystemInfo"] = new PdfDictionary
                {
                    ["Registry"] = new PdfString("Adobe"u8.ToArray()),
                    ["Ordering"] = new PdfString(Encoding.ASCII.GetBytes(ordering)),
                },
            },
        ]),
    };

    /// <summary>
    ///     A provider that serves one CMap named <c>Test-H</c> but waits inside its request until it is released, so
    ///     that a test can change the registration while a lookup is in flight.
    /// </summary>
    /// <param name="text">The CMap text it serves.</param>
    /// <param name="entered">Set when a request has entered the provider.</param>
    /// <param name="release">Set by the test to let the request finish.</param>
    private sealed class BlockingProvider(string text, ManualResetEventSlim entered, ManualResetEventSlim release) : IPdfPredefinedCMapProvider
    {
        /// <inheritdoc />
        public bool TryGetCMap(string name, out ReadOnlyMemory<byte> data)
        {
            entered.Set();
            release.Wait(TimeSpan.FromSeconds(30));
            data = name == "Test-H" ? Encoding.Latin1.GetBytes(text) : default;
            return name == "Test-H";
        }
    }
}
