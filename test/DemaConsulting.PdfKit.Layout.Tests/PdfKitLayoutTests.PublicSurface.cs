namespace DemaConsulting.PdfKit.Layout.Tests;

/// <summary>
///     System-level test of the public surface of the layout library.
/// </summary>
public partial class PdfKitLayoutTests
{
    /// <summary>
    ///     Proves that every public type of the library is in the one public namespace.
    /// </summary>
    [Fact]
    public void PdfKitLayout_PublicNamespaces_AllPublicTypes_InTheLayoutNamespace()
    {
        // Arrange and act: the public types in another namespace
        var misplaced = typeof(PdfLayoutAnalyzer).Assembly.GetExportedTypes()
            .Where(type => type.Namespace != "DemaConsulting.PdfKit.Layout")
            .Select(type => type.FullName)
            .Order(StringComparer.Ordinal)
            .ToList();

        // Assert: the public API is flat
        Assert.True(misplaced.Count == 0, "Public types outside DemaConsulting.PdfKit.Layout: " + string.Join(", ", misplaced));
    }
}
