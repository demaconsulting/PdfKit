namespace DemaConsulting.PdfKit.Core.Tests.TestSupport;

/// <summary>
///     Loads the PDF and font fixtures embedded in the test assembly.
/// </summary>
/// <remarks>
///     The fixtures in <c>Fixtures/*.pdf</c> and <c>Fixtures/Fonts/*.ttf|*.otf</c> are embedded resources (see
///     <c>Fixtures/README.md</c> for their provenance and licenses), so tests read them from the assembly instead of
///     depending on the working directory. A font fixture is named with its folder prefix, for example
///     <c>Fonts.OpenSans-Regular.ttf</c>. Stateless and thread-safe; each call returns a new array the caller may
///     modify.
/// </remarks>
internal static class FixtureLoader
{
    /// <summary>
    ///     The manifest resource name prefix of the fixtures.
    /// </summary>
    private const string ResourcePrefix = "DemaConsulting.PdfKit.Core.Tests.Fixtures.";

    /// <summary>
    ///     Loads a fixture by file name.
    /// </summary>
    /// <param name="fileName">
    ///     The fixture file name relative to <c>Fixtures/</c> with <c>.</c> as the folder separator, for example
    ///     <c>classic-xref-single-page.pdf</c> or <c>Fonts.OpenSans-Regular.ttf</c>.
    /// </param>
    /// <returns>The fixture bytes.</returns>
    /// <exception cref="FileNotFoundException">Thrown when no fixture has that name.</exception>
    public static byte[] Load(string fileName)
    {
        using var resource = typeof(FixtureLoader).Assembly.GetManifestResourceStream(ResourcePrefix + fileName)
            ?? throw new FileNotFoundException($"The fixture '{fileName}' is not embedded in the test assembly.", fileName);
        using var buffer = new MemoryStream();
        resource.CopyTo(buffer);
        return buffer.ToArray();
    }
}
