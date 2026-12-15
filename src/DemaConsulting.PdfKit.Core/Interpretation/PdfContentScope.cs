using System.Diagnostics.CodeAnalysis;
using System.Globalization;
using System.Text;
using DemaConsulting.PdfKit.Interpretation;
using DemaConsulting.PdfKit.Objects;

namespace DemaConsulting.PdfKit;

/// <summary>
///     One piece of content being run by a <see cref="PdfContentInterpreter"/> — a page, a form XObject, a Type 3
///     glyph procedure, or an operation list — linked to the content that invoked it.
/// </summary>
/// <remarks>
///     <para>
///         Every event a <see cref="PdfContentDevice"/> receives carries a <see cref="PdfContentLocation"/>: this scope
///         and the index of the operation in it. The scope chain says where that operation list came from: a form drawn
///         by operation 12 of the page is a <see cref="PdfContentScopeKind.Form"/> scope whose <see cref="Parent"/> is
///         the page scope and whose <see cref="InvokingOperationIndex"/> is 12. <see cref="GetPath"/> returns those
///         invoking indexes from the root, so a caller can find the operation to edit: for a page, the root index is
///         an index into the list <see cref="PdfPage.GetContentOperations(long?)"/> returns.
///     </para>
///     <para>
///         The interpreter creates one scope per content run (one allocation per form or glyph drawn). Scopes are
///         immutable and safe to keep after the run; the objects they refer to belong to the document.
///         <see cref="Resources"/>, <see cref="Resolver"/>, and <see cref="GetResource"/> give a device the resources
///         the content runs with.
///     </para>
/// </remarks>
public sealed class PdfContentScope
{
    /// <summary>
    ///     Initializes a new instance of the <see cref="PdfContentScope"/> class.
    /// </summary>
    /// <param name="kind">The kind of content.</param>
    /// <param name="parent">The invoking scope, or null for the root.</param>
    /// <param name="invokingOperationIndex">The index of the invoking operation in the parent, or -1 for the root.</param>
    /// <param name="resourceName">The name that selected the content, or null.</param>
    /// <param name="objectId">The identifier of the content's object, or null.</param>
    /// <param name="stream">The content stream, or null.</param>
    /// <param name="resources">The effective resources of the content, or null for none.</param>
    /// <param name="resolver">The document that resolves the content's references, or null for none.</param>
    [SuppressMessage("Major Code Smell", "S107:Methods should not have too many parameters",
        Justification = "An internal constructor that takes the independent attributes of a content scope; grouping them would only add a type that the interpreter and tests build in the same way.")]
    internal PdfContentScope(
        PdfContentScopeKind kind,
        PdfContentScope? parent,
        int invokingOperationIndex,
        PdfName? resourceName,
        PdfObjectId? objectId,
        PdfStream? stream,
        PdfDictionary? resources = null,
        IPdfObjectResolver? resolver = null)
    {
        Kind = kind;
        Parent = parent;
        InvokingOperationIndex = parent is null ? -1 : invokingOperationIndex;
        Depth = parent is null ? 0 : parent.Depth + 1;
        ResourceName = resourceName;
        ObjectId = objectId;
        Stream = stream;
        Resources = resources;
        Resolver = resolver ?? parent?.Resolver ?? NoReferences.Instance;

        // Content drawn by hidden content is hidden with it
        IsOptionalContentHidden = parent?.IsOptionalContentHidden ?? false;
    }

    /// <summary>
    ///     Gets the kind of content.
    /// </summary>
    public PdfContentScopeKind Kind { get; }

    /// <summary>
    ///     Gets the scope whose operation invoked this content, or null for the content the run started with.
    /// </summary>
    public PdfContentScope? Parent { get; }

    /// <summary>
    ///     Gets the index of the invoking operation in <see cref="Parent"/> (the <c>Do</c> of a form, or the
    ///     text-showing operation of a Type 3 glyph); -1 for the root.
    /// </summary>
    public int InvokingOperationIndex { get; }

    /// <summary>
    ///     Gets the nesting depth: 0 for the root, one more than the parent otherwise.
    /// </summary>
    public int Depth { get; }

    /// <summary>
    ///     Gets the name that selected the content: the XObject resource name of a form drawn by <c>Do</c>, or the
    ///     glyph name (the <c>/CharProcs</c> key) of a Type 3 glyph; null for pages, operation lists, and forms run
    ///     directly.
    /// </summary>
    public PdfName? ResourceName { get; }

    /// <summary>
    ///     Gets the identifier of the content's object — the page, or the form or glyph procedure stream — or null
    ///     when it is a direct object or not known.
    /// </summary>
    public PdfObjectId? ObjectId { get; }

    /// <summary>
    ///     Gets the content stream of a form XObject or Type 3 glyph procedure; null for pages and operation lists.
    /// </summary>
    public PdfStream? Stream { get; }

    /// <summary>
    ///     Gets the page whose content the scope runs, for <see cref="PdfContentScopeKind.Page"/> scopes; null
    ///     otherwise.
    /// </summary>
    public PdfPage? Page { get; internal init; }

    /// <summary>
    ///     Gets the Type 3 font whose glyph the scope runs, for <see cref="PdfContentScopeKind.Type3Glyph"/> scopes;
    ///     null otherwise.
    /// </summary>
    public PdfDocumentFont? Font { get; internal init; }

    /// <summary>
    ///     Gets a value indicating whether the content is a transparency group: a page or form whose <c>/Group</c>
    ///     entry has the subtype <c>/Transparency</c> (ISO 32000-2 §11.6.6).
    /// </summary>
    /// <remarks>
    ///     Forms of this kind start with the transparency parameters of the invoking state reset (see
    ///     <see cref="PdfInterpreterOptions.ResetGroupTransparency"/> and
    ///     <see cref="PdfContentScopeEvent.InvokingState"/>). A <c>/Group</c> dictionary of another subtype does not
    ///     make a transparency group. Type 3 glyph procedures and operation lists are never groups.
    /// </remarks>
    public bool IsTransparencyGroup { get; internal init; }

    /// <summary>
    ///     Gets a value indicating whether the content is optional content that is off: a form XObject whose
    ///     <c>/OC</c> entry is hidden in <see cref="PdfInterpreterOptions.OptionalContent"/>, or content drawn by such
    ///     a form (the flag is inherited from <see cref="Parent"/>). Everything the scope paints is not visible to a
    ///     reader.
    /// </summary>
    public bool IsOptionalContentHidden { get; internal init; }

    /// <summary>
    ///     Gets a value indicating whether the transparency group is isolated (<c>/I</c>); false when absent and for
    ///     scopes that are not transparency groups.
    /// </summary>
    public bool IsIsolated { get; internal init; }

    /// <summary>
    ///     Gets a value indicating whether the transparency group is a knockout group (<c>/K</c>); false when absent
    ///     and for scopes that are not transparency groups.
    /// </summary>
    public bool IsKnockout { get; internal init; }

    /// <summary>
    ///     Gets the group color space (<c>/CS</c>) of the transparency group, resolved; null when absent and for
    ///     scopes that are not transparency groups.
    /// </summary>
    public PdfObject? RawGroupColorSpace { get; internal init; }

    /// <summary>
    ///     Gets the resources the content names its resources in, with inheritance applied: the page's resources for a
    ///     page, the <c>resources</c> argument for an operation list run by
    ///     <see cref="PdfContentInterpreter.Run(IReadOnlyList{PdfContentOperation}, PdfDictionary, IPdfObjectResolver, PdfMatrix?, CancellationToken)"/>,
    ///     a form's own <c>/Resources</c> else those of the invoking content (none for a form run directly by
    ///     <see cref="PdfContentInterpreter.RunForm(PdfStream, IPdfObjectResolver, PdfMatrix?, PdfDictionary?, CancellationToken)"/> that has none), and a
    ///     Type 3 font's <c>/Resources</c> else those of the invoking content for a glyph procedure. Null when the
    ///     content has no resources.
    /// </summary>
    /// <remarks>
    ///     This is the dictionary the interpreter itself looks fonts, XObjects, color spaces, patterns, and graphics
    ///     state parameters up in, so a device never has to replicate which dictionary is active. Use
    ///     <see cref="GetResource"/> to read one entry.
    /// </remarks>
    public PdfDictionary? Resources { get; }

    /// <summary>
    ///     Gets the document that resolves the references of <see cref="Resources"/> and of what it holds.
    /// </summary>
    /// <remarks>
    ///     A scope created without a document (only tests do that) resolves no references.
    /// </remarks>
    public IPdfObjectResolver Resolver { get; }

    /// <summary>
    ///     Gets a named resource of the content, with its references resolved.
    /// </summary>
    /// <remarks>
    ///     Looks in the <paramref name="category"/> subdictionary of <see cref="Resources"/>. Never reports an issue
    ///     (the interpreter reports a missing resource when the content names one) and never throws for a damaged
    ///     document: a resource that is missing or cannot be read is null.
    /// </remarks>
    /// <param name="category">The resource category, such as <c>Font</c>, <c>XObject</c>, <c>Pattern</c>, or <c>ColorSpace</c>; must not be null.</param>
    /// <param name="name">The resource name; must not be null.</param>
    /// <returns>The resource (the top-level reference resolved), or null when it is missing or unreadable.</returns>
    /// <exception cref="ArgumentNullException">Thrown when an argument is null.</exception>
    /// <exception cref="ObjectDisposedException">Thrown when the document has been disposed.</exception>
    public PdfObject? GetResource(string category, PdfName name)
    {
        ArgumentNullException.ThrowIfNull(category);
        ArgumentNullException.ThrowIfNull(name);
        return ResourceLookup.Read(Resources, Resolver, category, name).Value;
    }

    /// <summary>
    ///     Gets the indexes of the invoking operations from the root scope down to this scope.
    /// </summary>
    /// <remarks>
    ///     Empty for the root. For a form drawn by operation 12 of a page, which draws another form with its
    ///     operation 3, the inner form's path is [12, 3]. Append an operation index to address one operation (see
    ///     <see cref="PdfContentLocation.GetPath"/>).
    /// </remarks>
    /// <returns>A new array of <see cref="Depth"/> indexes.</returns>
    public int[] GetPath()
    {
        var path = new int[Depth];
        for (var scope = this; scope.Parent is not null; scope = scope.Parent)
        {
            path[scope.Depth - 1] = scope.InvokingOperationIndex;
        }

        return path;
    }

    /// <summary>
    ///     Describes the scope chain from the root, for diagnostics.
    /// </summary>
    /// <returns>The kinds and invoking indexes, for example <c>Page &gt; Form /Fm1 @12</c>.</returns>
    public override string ToString()
    {
        var builder = new StringBuilder();
        Describe(builder);
        return builder.ToString();
    }

    /// <summary>
    ///     Gets a value indicating whether a stream is already being run by this scope or one of its ancestors.
    /// </summary>
    /// <remarks>
    ///     Detects a form or glyph procedure that draws itself, directly or through other content: the stream object
    ///     is compared by identity, and also by object identifier, because a document may load the same object twice.
    /// </remarks>
    /// <param name="stream">The stream about to be run.</param>
    /// <param name="objectId">Its object identifier, or null when it is a direct object.</param>
    /// <returns><see langword="true"/> when the stream is on the active chain.</returns>
    internal bool IsRunning(PdfStream stream, PdfObjectId? objectId)
    {
        for (var scope = this; scope is not null; scope = scope.Parent)
        {
            if (ReferenceEquals(scope.Stream, stream) || (objectId is not null && scope.Stream is not null && scope.ObjectId == objectId))
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>
    ///     Counts the scopes of one kind on the chain from this scope to the root.
    /// </summary>
    /// <param name="kind">The kind to count.</param>
    /// <returns>The number of scopes of that kind, this scope included.</returns>
    internal int Count(PdfContentScopeKind kind)
    {
        var count = 0;
        for (var scope = this; scope is not null; scope = scope.Parent)
        {
            if (scope.Kind == kind)
            {
                count++;
            }
        }

        return count;
    }

    /// <summary>
    ///     Appends the description of the chain to a builder, root first.
    /// </summary>
    /// <param name="builder">The builder.</param>
    private void Describe(StringBuilder builder)
    {
        if (Parent is not null)
        {
            Parent.Describe(builder);
            builder.Append(" > ");
        }

        builder.Append(Kind);
        if (ResourceName is not null)
        {
            builder.Append(' ').Append(ResourceName);
        }

        if (Parent is not null)
        {
            builder.Append(CultureInfo.InvariantCulture, $" @{InvokingOperationIndex}");
        }
    }

    /// <summary>
    ///     A resolver for direct objects only, used by a scope created without a document.
    /// </summary>
    /// <remarks>
    ///     Stateless and thread-safe.
    /// </remarks>
    internal sealed class NoReferences : IPdfObjectResolver
    {
        /// <summary>
        ///     The shared instance.
        /// </summary>
        public static readonly NoReferences Instance = new();

        /// <summary>
        ///     Returns the null object for every identity, since there are no indirect objects.
        /// </summary>
        /// <param name="id">The requested identity.</param>
        /// <returns><see cref="PdfNull.Instance"/>.</returns>
        public PdfObject GetObject(PdfObjectId id) => PdfNull.Instance;

        /// <summary>
        ///     Returns a direct value unchanged, and the null object for a reference or null.
        /// </summary>
        /// <param name="value">The value.</param>
        /// <returns>The value, or <see cref="PdfNull.Instance"/>.</returns>
        public PdfObject Resolve(PdfObject? value) => value is null or PdfReference ? PdfNull.Instance : value;
    }
}
