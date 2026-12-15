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

    /// <summary>
    ///     Proves that no public type or member of the library carries <c>[Experimental]</c> or <c>[Obsolete]</c>: a
    ///     public member is stable and documented, anything else is internal, and there is no preview tier in between.
    /// </summary>
    [Fact]
    public void PdfKitLayout_PublicApi_NoExperimentalOrObsoleteTier_Found()
    {
        // Arrange and act: the public types and public members that carry one of the tier marks
        const System.Reflection.BindingFlags flags = System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.NonPublic
            | System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.Static | System.Reflection.BindingFlags.DeclaredOnly;
        var marked = typeof(PdfLayoutAnalyzer).Assembly.GetExportedTypes()
            .SelectMany(type => new System.Reflection.MemberInfo[] { type }.Concat(type.GetMembers(flags).Where(IsExposed)))
            .Where(member => member.GetCustomAttributes(typeof(System.Diagnostics.CodeAnalysis.ExperimentalAttribute), false).Length > 0
                || member.GetCustomAttributes(typeof(ObsoleteAttribute), false).Cast<ObsoleteAttribute>()
                    .Any(mark => !(member is System.Reflection.ConstructorInfo
                        && mark.Message == "Constructors of types with required members are not supported in this version of your compiler.")))
            .Select(member => $"{member.DeclaringType?.Name}.{member.Name}")
            .Order(StringComparer.Ordinal)
            .ToList();

        // Assert: none
        Assert.True(marked.Count == 0, "Public API marked experimental or obsolete: " + string.Join(", ", marked));
    }

    /// <summary>
    ///     Tells whether a member is visible outside the assembly (public, protected, or a property or event with such an
    ///     accessor).
    /// </summary>
    /// <param name="member">The member to test.</param>
    /// <returns>True for a public or protected member.</returns>
    private static bool IsExposed(System.Reflection.MemberInfo member) => member switch
    {
        System.Reflection.MethodBase method => method.IsPublic || method.IsFamily || method.IsFamilyOrAssembly,
        System.Reflection.FieldInfo field => field.IsPublic || field.IsFamily || field.IsFamilyOrAssembly,
        System.Reflection.PropertyInfo property => property.GetAccessors(true).Any(IsExposed),
        System.Reflection.EventInfo @event => @event.AddMethod is not null && IsExposed(@event.AddMethod),
        Type nested => nested.IsVisible || nested.IsNestedFamily,
        _ => false,
    };
}
