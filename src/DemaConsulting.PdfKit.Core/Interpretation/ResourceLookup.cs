using DemaConsulting.PdfKit.Objects;

namespace DemaConsulting.PdfKit.Interpretation;

/// <summary>
///     Reads a named resource (<c>/Font</c>, <c>/XObject</c>, <c>/Pattern</c>, …) from a resource dictionary: the one
///     implementation the interpreter's own lookups and <see cref="PdfContentScope.GetResource"/> share.
/// </summary>
/// <remarks>
///     Stateless and thread-safe. Never throws for a damaged object: the reason a resource is missing or unreadable is
///     returned in the entry, so the caller decides whether to report it.
/// </remarks>
internal static class ResourceLookup
{
    /// <summary>
    ///     Reads a named resource.
    /// </summary>
    /// <param name="resources">The resource dictionary, or null for none (every lookup then finds nothing).</param>
    /// <param name="resolver">The document that resolves the references of the resources.</param>
    /// <param name="category">The resource category, such as <c>Font</c> or <c>XObject</c>.</param>
    /// <param name="name">The resource name.</param>
    /// <returns>The resource with its references resolved, or the reason it is missing.</returns>
    public static Entry Read(PdfDictionary? resources, IPdfObjectResolver resolver, string category, PdfName name)
    {
        try
        {
            var entry = resources?.Get<PdfDictionary>(category, resolver)?.Get(name);
            var objectId = (entry as PdfReference)?.Id;
            var value = resolver.Resolve(entry);
            return value is not PdfNull
                ? new Entry(value, objectId, null)
                : new Entry(null, objectId, $"The resources define no {category} named {name}.");
        }
        catch (PdfException ex)
        {
            return new Entry(null, null, $"The {category} resource {name} cannot be read: {ex.Message}") { Code = PdfErrorCodes.ResourceUnreadable };
        }
    }

    /// <summary>
    ///     A resource looked up: its value, or the reason it is missing.
    /// </summary>
    /// <param name="Value">The resolved resource, or null when it is missing.</param>
    /// <param name="ObjectId">The identifier of the resource object when the entry is a reference; otherwise null.</param>
    /// <param name="Problem">The description of a missing resource, or null.</param>
    public sealed record Entry(PdfObject? Value, PdfObjectId? ObjectId, string? Problem)
    {
        /// <summary>
        ///     Gets the code of the problem: <see cref="PdfErrorCodes.ResourceMissing"/> unless the resource is defined
        ///     but cannot be read.
        /// </summary>
        public string Code { get; init; } = PdfErrorCodes.ResourceMissing;
    }
}
