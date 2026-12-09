using System.Globalization;
using System.Text;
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
///         an index into the list <see cref="PdfPage.GetContentOperations()"/> returns.
///     </para>
///     <para>
///         The interpreter creates one scope per content run (one allocation per form or glyph drawn). Scopes are
///         immutable and safe to keep after the run; the objects they refer to belong to the document.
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
    internal PdfContentScope(
        PdfContentScopeKind kind,
        PdfContentScope? parent,
        int invokingOperationIndex,
        PdfName? resourceName,
        PdfObjectId? objectId,
        PdfStream? stream)
    {
        Kind = kind;
        Parent = parent;
        InvokingOperationIndex = parent is null ? -1 : invokingOperationIndex;
        Depth = parent is null ? 0 : parent.Depth + 1;
        ResourceName = resourceName;
        ObjectId = objectId;
        Stream = stream;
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

        builder.Append(Kind.ToString());
        if (ResourceName is not null)
        {
            builder.Append(' ').Append(ResourceName);
        }

        if (Parent is not null)
        {
            builder.Append(CultureInfo.InvariantCulture, $" @{InvokingOperationIndex}");
        }
    }
}
