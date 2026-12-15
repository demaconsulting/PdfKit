namespace DemaConsulting.PdfKit.Signing.Tests;

/// <summary>
///     System-level test of the public surface of the signing library.
/// </summary>
public partial class PdfKitSigningTests
{
    /// <summary>
    ///     Proves that every public type of the library is in the one public namespace.
    /// </summary>
    [Fact]
    public void PdfKitSigning_PublicNamespaces_AllPublicTypes_InTheSigningNamespace()
    {
        // Arrange and act: the public types in another namespace
        var misplaced = typeof(PdfDocumentSigner).Assembly.GetExportedTypes()
            .Where(type => type.Namespace != "DemaConsulting.PdfKit.Signing")
            .Select(type => type.FullName)
            .Order(StringComparer.Ordinal)
            .ToList();

        // Assert: the public API is flat
        Assert.True(misplaced.Count == 0, "Public types outside DemaConsulting.PdfKit.Signing: " + string.Join(", ", misplaced));
    }
}
