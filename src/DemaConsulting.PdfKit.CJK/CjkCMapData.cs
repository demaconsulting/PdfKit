using System.IO.Compression;

namespace DemaConsulting.PdfKit.CJK;

/// <summary>
///     Reads the Adobe CMap data files embedded in the package: the predefined encoding CMaps and the CID to Unicode
///     maps of the CJK character collections.
/// </summary>
/// <remarks>
///     <para>
///         The files live unmodified under <c>thirdparty/</c>. The build embeds a gzip-compressed copy of each with the
///         logical name <c>DemaConsulting.PdfKit.CJK.Data.{CMap name}.gz</c>, so a CMap is found by its name alone,
///         independent of the folder layout. Reading decompresses the copy, which gives back the original bytes
///         exactly: compression is only how the bytes are stored, not a change to the files, so the data the package
///         serves is Adobe's data as published. The class is stateless apart from the list of names and thread-safe;
///         every read decompresses the resource again, because Core parses each CMap once and keeps the result.
///     </para>
/// </remarks>
internal static class CjkCMapData
{
    /// <summary>
    ///     The prefix of the logical names of the embedded data files.
    /// </summary>
    public const string ResourcePrefix = "DemaConsulting.PdfKit.CJK.Data.";

    /// <summary>
    ///     The suffix of the logical names of the embedded data files, which are gzip-compressed.
    /// </summary>
    public const string ResourceSuffix = ".gz";

    /// <summary>
    ///     The names of the embedded CMaps, sorted; built on first use.
    /// </summary>
    private static readonly Lazy<string[]> Names = new(ReadNames);

    /// <summary>
    ///     Gets the names of all embedded CMaps, the encoding CMaps and the CID to Unicode maps, in ascending order.
    /// </summary>
    /// <returns>The names, such as <c>90ms-RKSJ-H</c> and <c>Adobe-Japan1-UCS2</c>; a new array on every call.</returns>
    public static string[] GetNames() => [.. Names.Value];

    /// <summary>
    ///     Determines whether a CMap is embedded.
    /// </summary>
    /// <param name="name">The CMap's name; must not be null.</param>
    /// <returns><see langword="true"/> when the package carries the CMap.</returns>
    public static bool Contains(string name) => Array.BinarySearch(Names.Value, name, StringComparer.Ordinal) >= 0;

    /// <summary>
    ///     Reads an embedded CMap file as the bytes of the original file.
    /// </summary>
    /// <param name="name">The CMap's name, such as <c>UniJIS-UCS2-H</c>; must not be null.</param>
    /// <returns>The decompressed file content, a new array on every call; null when no such CMap is embedded.</returns>
    /// <exception cref="ArgumentNullException">Thrown when <paramref name="name"/> is null.</exception>
    /// <exception cref="InvalidDataException">
    ///     Thrown when the embedded copy is not valid gzip data, which means the package was built incorrectly.
    /// </exception>
    public static byte[]? ReadBytes(string name)
    {
        ArgumentNullException.ThrowIfNull(name);

        // Only the embedded CMaps are served, whatever the (untrusted) name is
        if (!Contains(name))
        {
            return null;
        }

        using var stream = typeof(CjkCMapData).Assembly.GetManifestResourceStream(ResourcePrefix + name + ResourceSuffix);
        if (stream is null)
        {
            return null;
        }

        // Decompress it back to the original bytes
        using var gzip = new GZipStream(stream, CompressionMode.Decompress);
        using var content = new MemoryStream();
        gzip.CopyTo(content);
        return content.ToArray();
    }

    /// <summary>
    ///     Lists the CMap names from the manifest resource names.
    /// </summary>
    /// <returns>The names in ascending order.</returns>
    private static string[] ReadNames()
    {
        var names = typeof(CjkCMapData).Assembly.GetManifestResourceNames()
            .Where(resource => resource.StartsWith(ResourcePrefix, StringComparison.Ordinal) &&
                               resource.EndsWith(ResourceSuffix, StringComparison.Ordinal))
            .Select(resource => resource[ResourcePrefix.Length..^ResourceSuffix.Length])
            .ToArray();
        Array.Sort(names, StringComparer.Ordinal);
        return names;
    }
}
