namespace DemaConsulting.PdfKit.Signing.Tests.TestSupport;

/// <summary>
///     Loads the fixtures embedded in the test assembly.
/// </summary>
/// <remarks>
///     The files in <c>Fixtures/</c> are embedded resources (see <c>Fixtures/README.md</c> for their provenance), so
///     tests read them from the assembly instead of depending on the working directory. Stateless and thread-safe;
///     each call returns a new array the caller may modify.
/// </remarks>
internal static class Fixtures
{
    /// <summary>
    ///     The manifest resource name prefix of the fixtures.
    /// </summary>
    private const string ResourcePrefix = "DemaConsulting.PdfKit.Signing.Tests.Fixtures.";

    /// <summary>
    ///     Loads a fixture by file name.
    /// </summary>
    /// <param name="fileName">The fixture file name, for example <c>pyhanko-signed.pdf</c>.</param>
    /// <returns>The fixture bytes.</returns>
    /// <exception cref="FileNotFoundException">Thrown when no fixture has that name.</exception>
    public static byte[] Load(string fileName)
    {
        using var resource = typeof(Fixtures).Assembly.GetManifestResourceStream(ResourcePrefix + fileName)
            ?? throw new FileNotFoundException($"The fixture '{fileName}' is not embedded in the test assembly.", fileName);
        using var buffer = new MemoryStream();
        resource.CopyTo(buffer);
        return buffer.ToArray();
    }
}
