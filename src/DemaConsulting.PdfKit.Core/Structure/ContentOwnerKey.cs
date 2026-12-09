using DemaConsulting.PdfKit.Objects;

namespace DemaConsulting.PdfKit.Structure;

/// <summary>
///     Identifies a marked-content sequence that structure can refer to: a marked-content identifier (MCID) within the
///     content stream that owns it, the page's own content or a form XObject.
/// </summary>
/// <remarks>
///     <para>
///         MCIDs are unique only within one content stream: the page's content and each form XObject number their
///         sequences independently. Structure therefore refers to a page's content with an MCID alone and to a form's
///         content with an MCID and the form stream (<c>/Stm</c>). A key holds the form's object identifier when the
///         form is an indirect object (always, in valid files), and the stream itself otherwise; for the page's content
///         both are null.
///     </para>
///     <para>
///         <see cref="Decide"/> classifies one open marked-content sequence of extracted content: an <c>/Artifact</c>
///         sequence makes everything inside it an artifact, and a sequence with an MCID in a page or form content
///         stream makes it the content of that key. The innermost such sequence decides, so an artifact inside a
///         tagged sequence is an artifact, and tagged content inside an artifact is tagged. A form drawn inside a page
///         sequence with an MCID, whose own content has no MCIDs, therefore belongs to the page sequence.
///     </para>
///     <para>
///         Part of the <see cref="PdfStructureContent"/> unit. An immutable value; keys compare the stream by identity.
///     </para>
/// </remarks>
/// <param name="StreamId">The form's object identifier, or null for the page's content or a direct form.</param>
/// <param name="Stream">The form stream when it has no identifier, or null.</param>
/// <param name="Mcid">The marked-content identifier.</param>
internal readonly record struct ContentOwnerKey(PdfObjectId? StreamId, PdfStream? Stream, int Mcid)
{
    /// <summary>
    ///     The tag of artifact sequences.
    /// </summary>
    internal static readonly PdfName ArtifactTag = new("Artifact");

    /// <summary>
    ///     Decides what one marked-content sequence makes of the content inside it, when it decides at all.
    /// </summary>
    /// <param name="node">The sequence.</param>
    /// <returns>
    ///     The artifact or key the sequence gives, or null when the sequence neither is an artifact nor has an MCID in
    ///     a page or form content stream (the enclosing sequence then decides).
    /// </returns>
    internal static ContentOwner? Decide(PdfMarkedContent node)
    {
        if (node.Tag == ArtifactTag)
        {
            return new ContentOwner(null, node, node);
        }

        if (node.Mcid is not { } mcid || mcid < 0)
        {
            return null;
        }

        var scope = node.Location.Scope;
        return scope?.Kind switch
        {
            PdfContentScopeKind.Page => new ContentOwner(new ContentOwnerKey(null, null, mcid), null, node),
            PdfContentScopeKind.Form => new ContentOwner(new ContentOwnerKey(scope.ObjectId, scope.ObjectId is null ? scope.Stream : null, mcid), null, node),
            _ => null,
        };
    }

    /// <summary>
    ///     Classifies extracted content by its marked content, walking outward from the innermost sequence.
    /// </summary>
    /// <remarks>
    ///     Costs the nesting depth of the marked content; <see cref="PdfStructureContent"/> memoizes it per sequence
    ///     for whole pages, while single lookups use this directly.
    /// </remarks>
    /// <param name="node">The innermost open sequence, or null.</param>
    /// <returns>The deciding owner, or an empty owner when no sequence decides.</returns>
    internal static ContentOwner Classify(PdfMarkedContent? node)
    {
        for (; node is not null; node = node.Parent)
        {
            if (Decide(node) is { } owner)
            {
                return owner;
            }
        }

        return default;
    }
}

/// <summary>
///     What marked content makes of extracted content: the content of a key, an artifact, or neither.
/// </summary>
/// <remarks>
///     Part of the <see cref="PdfStructureContent"/> unit. An immutable value.
/// </remarks>
/// <param name="Key">The key of the deciding sequence with an MCID, or null.</param>
/// <param name="Artifact">The deciding <c>/Artifact</c> sequence, or null.</param>
/// <param name="Sequence">The deciding sequence, or null when none decides.</param>
internal readonly record struct ContentOwner(ContentOwnerKey? Key, PdfMarkedContent? Artifact, PdfMarkedContent? Sequence);
