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

    /// <summary>
    ///     Proves that no public type or member of the library carries <c>[Experimental]</c> or <c>[Obsolete]</c>: a
    ///     public member is stable and documented, anything else is internal, and there is no preview tier in between.
    /// </summary>
    [Fact]
    public void PdfKitCjk_PublicApi_NoExperimentalOrObsoleteTier_Found()
    {
        // Arrange and act: the public types and public members that carry one of the tier marks
        const System.Reflection.BindingFlags flags = System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.Instance
            | System.Reflection.BindingFlags.Static | System.Reflection.BindingFlags.DeclaredOnly;
        var marked = typeof(PdfKitCjk).Assembly.GetExportedTypes()
            .SelectMany(type => new System.Reflection.MemberInfo[] { type }.Concat(type.GetMembers(flags)))
            .Where(member => member.GetCustomAttributes(typeof(System.Diagnostics.CodeAnalysis.ExperimentalAttribute), false).Length > 0
                || member.GetCustomAttributes(typeof(ObsoleteAttribute), false).Cast<ObsoleteAttribute>()
                    .Any(mark => mark.Message?.StartsWith("Constructors of types with required members", StringComparison.Ordinal) != true))
            .Select(member => $"{member.DeclaringType?.Name}.{member.Name}")
            .Order(StringComparer.Ordinal)
            .ToList();

        // Assert: none
        Assert.True(marked.Count == 0, "Public API marked experimental or obsolete: " + string.Join(", ", marked));
    }
}
