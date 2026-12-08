using System.IO.Compression;
using System.Text;

namespace DemaConsulting.PdfKit.Fonts;

/// <summary>
///     Reads the third-party font data files embedded in the library: the Adobe Core14 AFM files with their notice,
///     and the Adobe Glyph List files.
/// </summary>
/// <remarks>
///     <para>
///         The files live unmodified under <c>Fonts/thirdparty/</c>. The build embeds a gzip-compressed copy of each
///         (about a fifth of the original size) with the logical name
///         <c>DemaConsulting.PdfKit.Fonts.Data.{file name}.gz</c>, so the files are found by file name alone,
///         independent of the folder layout. Reading decompresses the copy, which gives back the original bytes
///         exactly: compression is only how the bytes are stored, not a change to the files, so the data the
///         library uses is Adobe's data as distributed. Adobe's notice (<c>MustRead.html</c>) is embedded with the
///         AFM files because its terms forbid distributing them without it.
///     </para>
///     <para>
///         All files are ASCII and read as Latin-1, which maps every byte to one character. The class is stateless
///         and thread-safe; every call reads and decompresses the resource again, so callers that need a file more
///         than once keep what they derive from it (each standard font loads its file once).
///     </para>
/// </remarks>
internal static class FontDataResources
{
    /// <summary>
    ///     The prefix of the logical names of the embedded font data files.
    /// </summary>
    public const string ResourcePrefix = "DemaConsulting.PdfKit.Fonts.Data.";

    /// <summary>
    ///     The suffix of the logical names of the embedded font data files, which are gzip-compressed.
    /// </summary>
    public const string ResourceSuffix = ".gz";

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
    /// <exception cref="InvalidDataException">
    ///     Thrown when the embedded copy is not valid gzip data, which also means the library was built incorrectly.
    /// </exception>
    public static string ReadText(string fileName) => Encoding.Latin1.GetString(ReadBytes(fileName));

    /// <summary>
    ///     Reads an embedded font data file as the bytes of the original file.
    /// </summary>
    /// <remarks>
    ///     Exists beside <see cref="ReadText"/> so that the exact bytes can be compared with the checksums recorded
    ///     when the files were imported.
    /// </remarks>
    /// <param name="fileName">The file name, such as <c>Helvetica.afm</c>; must not be null.</param>
    /// <returns>The decompressed file content, a new array on every call.</returns>
    /// <exception cref="ArgumentNullException">Thrown when <paramref name="fileName"/> is null.</exception>
    /// <exception cref="InvalidOperationException">
    ///     Thrown when no such file is embedded, which means the library was built incorrectly.
    /// </exception>
    /// <exception cref="InvalidDataException">
    ///     Thrown when the embedded copy is not valid gzip data, which also means the library was built incorrectly.
    /// </exception>
    public static byte[] ReadBytes(string fileName)
    {
        ArgumentNullException.ThrowIfNull(fileName);

        // Open the compressed copy by its logical name
        using var stream = typeof(FontDataResources).Assembly.GetManifestResourceStream(
                ResourcePrefix + fileName + ResourceSuffix)
            ?? throw new InvalidOperationException($"The font data file '{fileName}' is not embedded in the library.");

        // Decompress it back to the original bytes
        using var gzip = new GZipStream(stream, CompressionMode.Decompress);
        using var content = new MemoryStream();
        gzip.CopyTo(content);
        return content.ToArray();
    }
}
