namespace DemaConsulting.PdfKit.CJK.Tests;

/// <summary>
///     System-level test of the public surface of the CJK library.
/// </summary>
public partial class PdfKitCjkTests
{
    /// <summary>
    ///     Proves that every public type of the library is in the one public namespace.
    /// </summary>
    [Fact]
    public void PdfKitCjk_PublicNamespaces_AllPublicTypes_InTheCjkNamespace()
    {
        // Arrange and act: the public types in another namespace
        var misplaced = typeof(PdfKitCjk).Assembly.GetExportedTypes()
            .Where(type => type.Namespace != "DemaConsulting.PdfKit.CJK")
            .Select(type => type.FullName)
            .Order(StringComparer.Ordinal)
            .ToList();

        // Assert: the public API is flat
        Assert.True(misplaced.Count == 0, "Public types outside DemaConsulting.PdfKit.CJK: " + string.Join(", ", misplaced));
    }
}
