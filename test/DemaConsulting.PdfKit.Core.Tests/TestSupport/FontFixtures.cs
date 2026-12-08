namespace DemaConsulting.PdfKit.Core.Tests.TestSupport;

/// <summary>
///     Provides the real font fixtures and a collection assembled from them.
/// </summary>
/// <remarks>
///     The fonts are the unmodified OFL fonts embedded in the test assembly (see <c>Fixtures/README.md</c>):
///     Open Sans Regular with TrueType outlines and Source Sans 3 Regular with CFF outlines. The two-face collection is
///     assembled at run time with <see cref="SyntheticFontBuilder.Ttc"/>, so no collection file is committed. Each
///     call returns a new array the caller may modify; the class is thread-safe.
/// </remarks>
internal static class FontFixtures
{
    /// <summary>
    ///     The PostScript name of Open Sans Regular.
    /// </summary>
    public const string OpenSansName = "OpenSans-Regular";

    /// <summary>
    ///     The PostScript name of Source Sans 3 Regular.
    /// </summary>
    public const string SourceSans3Name = "SourceSans3-Regular";

    /// <summary>
    ///     Loads Open Sans Regular, a TrueType font with 1140 glyphs and 2048 units per em.
    /// </summary>
    /// <returns>The font bytes.</returns>
    public static byte[] OpenSans() => FixtureLoader.Load("Fonts.OpenSans-Regular.ttf");

    /// <summary>
    ///     Loads Source Sans 3 Regular, an OpenType font with CFF outlines, 2478 glyphs, and 1000 units per em.
    /// </summary>
    /// <returns>The font bytes.</returns>
    public static byte[] SourceSans3() => FixtureLoader.Load("Fonts.SourceSans3-Regular.otf");

    /// <summary>
    ///     Assembles a two-face collection: face 0 is Open Sans and face 1 is Source Sans 3.
    /// </summary>
    /// <returns>The collection bytes.</returns>
    public static byte[] Collection() => SyntheticFontBuilder.Ttc([OpenSans(), SourceSans3()]);
}
