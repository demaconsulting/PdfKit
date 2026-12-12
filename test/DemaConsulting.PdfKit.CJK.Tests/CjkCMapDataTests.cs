using System.Security.Cryptography;

namespace DemaConsulting.PdfKit.CJK.Tests;

/// <summary>
///     Unit tests of the CjkCMapData unit: the embedded Adobe CMap files that the package serves.
/// </summary>
public class CjkCMapDataTests
{
    /// <summary>
    ///     The ToUnicode mapping resources of the character collections.
    /// </summary>
    private static readonly string[] CollectionMaps =
        ["Adobe-CNS1-UCS2", "Adobe-GB1-UCS2", "Adobe-Japan1-UCS2", "Adobe-KR-UCS2", "Adobe-Korea1-UCS2"];

    /// <summary>
    ///     The predefined CMaps ISO 32000-2 table 118 lists for the CJK character collections.
    /// </summary>
    private static readonly string[] PdfPredefined =
    [
        "GB-EUC-H", "GB-EUC-V", "GBpc-EUC-H", "GBpc-EUC-V", "GBK-EUC-H", "GBK-EUC-V", "GBKp-EUC-H", "GBKp-EUC-V",
        "GBK2K-H", "GBK2K-V", "UniGB-UCS2-H", "UniGB-UCS2-V", "UniGB-UTF16-H", "UniGB-UTF16-V",
        "B5pc-H", "B5pc-V", "HKscs-B5-H", "HKscs-B5-V", "ETen-B5-H", "ETen-B5-V", "ETenms-B5-H", "ETenms-B5-V",
        "CNS-EUC-H", "CNS-EUC-V", "UniCNS-UCS2-H", "UniCNS-UCS2-V", "UniCNS-UTF16-H", "UniCNS-UTF16-V",
        "83pv-RKSJ-H", "90ms-RKSJ-H", "90ms-RKSJ-V", "90msp-RKSJ-H", "90msp-RKSJ-V", "90pv-RKSJ-H", "Add-RKSJ-H",
        "Add-RKSJ-V", "EUC-H", "EUC-V", "Ext-RKSJ-H", "Ext-RKSJ-V", "H", "V", "UniJIS-UCS2-H", "UniJIS-UCS2-V",
        "UniJIS-UCS2-HW-H", "UniJIS-UCS2-HW-V", "UniJIS-UTF16-H", "UniJIS-UTF16-V",
        "KSC-EUC-H", "KSC-EUC-V", "KSCms-UHC-H", "KSCms-UHC-V", "KSCms-UHC-HW-H", "KSCms-UHC-HW-V", "KSCpc-EUC-H",
        "UniKS-UCS2-H", "UniKS-UCS2-V", "UniKS-UTF16-H", "UniKS-UTF16-V",
    ];

    /// <summary>
    ///     Proves that the package carries every predefined CJK CMap PDF lists and the CID to Unicode maps, sorted, and
    ///     nothing else (no license files).
    /// </summary>
    [Fact]
    public void CjkCMapData_GetNames_ListsEveryCMapAndNothingElse()
    {
        // Act: list the names
        var names = CjkCMapData.GetNames();

        // Assert: the PDF list and the collection maps, sorted by ordinal comparison, and nothing else
        Assert.Equal([.. PdfPredefined.Concat(CollectionMaps).Order(StringComparer.Ordinal)], names);
        Assert.All(PdfPredefined.Concat(CollectionMaps), name => Assert.True(CjkCMapData.Contains(name)));
        Assert.False(CjkCMapData.Contains("LICENSE"));
        Assert.False(CjkCMapData.Contains("Identity-H"));
    }

    /// <summary>
    ///     Proves that the bytes served for every name are exactly the imported Adobe file: equal to the file in the
    ///     repository and to the SHA-256 checksum recorded for it, which also proves the gzip storage is lossless.
    /// </summary>
    [Fact]
    public void CjkCMapData_ReadBytes_EveryCMap_RoundTripsSourceFileAndChecksum()
    {
        // Arrange: the imported files and their recorded checksums
        var folder = FindThirdPartyFolder();
        var checksums = File.ReadAllLines(Path.Combine(folder, "SHA256SUMS"))
            .Select(line => line.Split("  ", 2))
            .ToDictionary(parts => parts[1], parts => parts[0], StringComparer.Ordinal);

        foreach (var name in CjkCMapData.GetNames())
        {
            // Act: read the CMap and find its imported file
            var bytes = CjkCMapData.ReadBytes(name);
            var path = Directory.GetFiles(folder, name, SearchOption.AllDirectories).Single();
            var key = Path.GetRelativePath(folder, path).Replace('\\', '/');

            // Assert: the bytes equal the file and its recorded checksum
            Assert.NotNull(bytes);
            Assert.Equal(File.ReadAllBytes(path), bytes);
            Assert.Equal(checksums[key], Convert.ToHexString(SHA256.HashData(bytes)).ToLowerInvariant());
        }
    }

    /// <summary>
    ///     Proves that the checksum list covers exactly the imported data files and licenses, with matching checksums.
    /// </summary>
    [Fact]
    public void CjkCMapData_Checksums_CoverImportedFiles()
    {
        // Arrange: every file of the folder except the README and the checksum list itself
        var folder = FindThirdPartyFolder();
        var files = Directory.GetFiles(folder, "*", SearchOption.AllDirectories)
            .Select(path => Path.GetRelativePath(folder, path).Replace('\\', '/'))
            .Where(path => path is not ("README.md" or "SHA256SUMS"))
            .Order(StringComparer.Ordinal)
            .ToArray();

        // Act: read the recorded checksums
        var recorded = File.ReadAllLines(Path.Combine(folder, "SHA256SUMS")).Select(line => line.Split("  ", 2)).ToArray();

        // Assert: the same files, each with its checksum, and the two licenses beside the data
        Assert.Equal(files, recorded.Select(parts => parts[1]).Order(StringComparer.Ordinal));
        Assert.Equal(CjkCMapData.GetNames().Length + 2, files.Length);
        foreach (var parts in recorded)
        {
            var actual = Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(Path.Combine(folder, parts[1])))).ToLowerInvariant();
            Assert.Equal(parts[0], actual);
        }
    }

    /// <summary>
    ///     Proves that a name the package does not carry, whatever it looks like, gives nothing, and that a null name
    ///     is rejected.
    /// </summary>
    [Fact]
    public void CjkCMapData_ReadBytes_UnknownOrNullName_ReturnsNullOrThrows()
    {
        // Act and assert: unknown, empty, path-like, and differently cased names are not served
        Assert.Null(CjkCMapData.ReadBytes("UniJIS2004-UTF16-H"));
        Assert.Null(CjkCMapData.ReadBytes(string.Empty));
        Assert.Null(CjkCMapData.ReadBytes("../thirdparty/H"));
        Assert.Null(CjkCMapData.ReadBytes("UniJIS-UCS2-H".ToLowerInvariant()));
        Assert.False(CjkCMapData.Contains("UniJIS2004-UTF16-H"));
        Assert.Throws<ArgumentNullException>(() => CjkCMapData.ReadBytes(null!));
    }

    /// <summary>
    ///     Proves that every CMap of the package parses with Core without a defect, with the mappings that belong to
    ///     it: CIDs for the encoding CMaps (their vertical ones using the horizontal one), Unicode text for the
    ///     collection maps.
    /// </summary>
    [Fact]
    public void CjkCMapData_ReadBytes_EveryCMap_ParsesWithoutWarnings()
    {
        // Arrange: the package registered
        PdfKitCjk.Register();

        foreach (var name in CjkCMapData.GetNames())
        {
            // Act: have Core parse the CMap, with its used CMaps
            Assert.True(PdfPredefinedCMaps.TryGetCMap(name, out var cmap), name);

            // Assert: no defect, and the mappings the kind of CMap has
            Assert.Empty(cmap.Warnings);
            if (CollectionMaps.Contains(name))
            {
                Assert.True(cmap.HasUnicodeMappings, name);
            }
            else
            {
                Assert.True(cmap.HasCidMappings, name);
                Assert.NotEmpty(cmap.CodespaceRanges);
                Assert.Equal(name.EndsWith("-V", StringComparison.Ordinal) || name == "V", cmap.IsVertical);
            }
        }
    }

    /// <summary>
    ///     Finds the folder of the imported data files by walking up from the test's output folder.
    /// </summary>
    /// <returns>The path of <c>src/DemaConsulting.PdfKit.CJK/thirdparty</c>.</returns>
    private static string FindThirdPartyFolder()
    {
        for (var folder = new DirectoryInfo(AppContext.BaseDirectory); folder is not null; folder = folder.Parent)
        {
            var candidate = Path.Combine(folder.FullName, "src", "DemaConsulting.PdfKit.CJK", "thirdparty");
            if (Directory.Exists(candidate))
            {
                return candidate;
            }
        }

        throw new DirectoryNotFoundException("The imported data folder src/DemaConsulting.PdfKit.CJK/thirdparty was not found above the test output.");
    }
}
