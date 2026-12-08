using System.Text;

namespace DemaConsulting.PdfKit.Fonts;

/// <summary>
///     Reads the third-party font data files embedded in the library: the Adobe Core14 AFM files with their notice,
///     and the Adobe Glyph List files.
/// </summary>
/// <remarks>
///     The files live unmodified under <c>Fonts/thirdparty/</c> and are embedded with the logical name
///     <c>DemaConsulting.PdfKit.Fonts.Data.{file name}</c>, so they are found by file name alone, independent of the
///     folder layout. Adobe's notice (<c>MustRead.html</c>) is embedded with the AFM files because its terms forbid
///     distributing them without it. All files are ASCII and read as Latin-1, which maps every byte to one
///     character. The class is stateless and thread-safe.
/// </remarks>
internal static class FontDataResources
{
    /// <summary>
    ///     The prefix of the logical names of the embedded font data files.
    /// </summary>
    public const string ResourcePrefix = "DemaConsulting.PdfKit.Fonts.Data.";

    /// <summary>
    ///     The file name of Adobe's notice that accompanies the Core14 AFM files.
    /// </summary>
    public const string AdobeNoticeFileName = "MustRead.html";

    /// <summary>
    ///     The file name of the Adobe Glyph List.
    /// </summary>
    public const string GlyphListFileName = "glyphlist.txt";

    /// <summary>
    ///     The file name of the ITC Zapf Dingbats Glyph List.
    /// </summary>
    public const string ZapfDingbatsGlyphListFileName = "zapfdingbats.txt";

    /// <summary>
    ///     Reads an embedded font data file as text.
    /// </summary>
    /// <param name="fileName">The file name, such as <c>Helvetica.afm</c>; must not be null.</param>
    /// <returns>The file content.</returns>
    /// <exception cref="ArgumentNullException">Thrown when <paramref name="fileName"/> is null.</exception>
    /// <exception cref="InvalidOperationException">
    ///     Thrown when no such file is embedded, which means the library was built incorrectly.
    /// </exception>
    public static string ReadText(string fileName)
    {
        ArgumentNullException.ThrowIfNull(fileName);

        // Open the resource by its logical name and decode it byte for byte
        using var stream = typeof(FontDataResources).Assembly.GetManifestResourceStream(ResourcePrefix + fileName)
            ?? throw new InvalidOperationException($"The font data file '{fileName}' is not embedded in the library.");
        using var reader = new StreamReader(stream, Encoding.Latin1);
        return reader.ReadToEnd();
    }
}
