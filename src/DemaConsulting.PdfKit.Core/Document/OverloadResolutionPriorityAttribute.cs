#if !NET9_0_OR_GREATER
namespace System.Runtime.CompilerServices;

/// <summary>
///     Polyfill of <c>System.Runtime.CompilerServices.OverloadResolutionPriorityAttribute</c> (C# 13) for target
///     frameworks before .NET 9: the compiler honors an attribute of this name and namespace declared in the
///     compilation.
/// </summary>
/// <remarks>
///     Used by <see cref="DemaConsulting.PdfKit.PdfDocument"/> to keep the call shape
///     <c>Open(stream, password, default)</c> of an earlier release binding to the overload with the
///     <see cref="bool"/> parameter after the overload that takes <see cref="DemaConsulting.PdfKit.PdfOpenOptions"/>
///     was added. Internal, so that it adds nothing to the public surface.
/// </remarks>
/// <param name="priority">The priority of the overload; overloads with a higher priority are preferred.</param>
[AttributeUsage(AttributeTargets.Method | AttributeTargets.Constructor | AttributeTargets.Property, AllowMultiple = false, Inherited = false)]
internal sealed class OverloadResolutionPriorityAttribute(int priority) : Attribute
{
    /// <summary>
    ///     Gets the priority of the overload.
    /// </summary>
    public int Priority { get; } = priority;
}
#endif
