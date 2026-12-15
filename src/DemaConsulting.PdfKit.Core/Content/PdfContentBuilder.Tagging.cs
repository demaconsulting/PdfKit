using DemaConsulting.PdfKit.Objects;

namespace DemaConsulting.PdfKit;

/// <summary>
///     The tagging members of <see cref="PdfContentBuilder"/>: tagging content for a structure element, marking
///     artifacts, and the guard against untagged content.
/// </summary>
public sealed partial class PdfContentBuilder
{
    /// <summary>
    ///     The tag of artifact marked content.
    /// </summary>
    private static readonly PdfName ArtifactTag = new("Artifact");

    /// <summary>
    ///     The marked-content identifier entry of a property list.
    /// </summary>
    private static readonly PdfName McidKey = new("MCID");

    /// <summary>
    ///     Tags the content drawn until the returned scope is disposed as content of a structure element
    ///     (<c>/Type &lt;&lt;/MCID n&gt;&gt; BDC</c> … <c>EMC</c>).
    /// </summary>
    /// <remarks>
    ///     <para>
    ///         The marked-content identifier is the next one of the page or form this builder draws on, and the
    ///         element gets a kid for it, in the order of the calls: a marked-content identifier when the content is on the
    ///         element's own page, or a marked-content reference with <c>/Pg</c> (and <c>/Stm</c> for a form XObject)
    ///         otherwise. The tag written is the element's structure type, as readers expect. One element can be tagged
    ///         many times, also on several pages, which is how a table that continues on the next page stays one table.
    ///     </para>
    ///     <para>
    ///         Scopes nest and must be disposed in reverse order; a scope begun inside a text object must be disposed inside
    ///         it, like any marked-content sequence. Dispose the scope before <see cref="Finish"/>. Content tagged on a
    ///         builder that is never finished leaves an element kid without content.
    ///     </para>
    /// </remarks>
    /// <param name="element">The open element from <see cref="PdfDocument.StructureBuilder"/>; must not be null.</param>
    /// <returns>The scope; disposing it ends the marked-content sequence (<c>EMC</c>).</returns>
    /// <exception cref="ArgumentNullException">Thrown when <paramref name="element"/> is null.</exception>
    /// <exception cref="ArgumentException">Thrown when the element belongs to another document.</exception>
    /// <exception cref="InvalidOperationException">
    ///     Thrown when the element has ended, in a path, after a clip, after <see cref="Finish"/>, or when the page
    ///     cannot be numbered (see <see cref="PdfStructureBuilder"/>).
    /// </exception>
    public PdfMarkedContentScope Tag(PdfStructureElementBuilder element)
    {
        ArgumentNullException.ThrowIfNull(element);
        RequirePageOrText("BDC");
        var structure = _target.ResourceCache.Structure;
        if (structure is null || !ReferenceEquals(element.Builder, structure))
        {
            throw new ArgumentException("The element belongs to another document.", nameof(element));
        }

        var mcid = structure.AllocateMarkedContent(element, _target.Owner);
        BeginMarkedContent(element.Type, mcid);
        return new PdfMarkedContentScope(this, _markedContent.Count);
    }

    /// <summary>
    ///     Marks the content drawn until the returned scope is disposed as an artifact: content that is not part of the
    ///     document's logical structure, such as a running header or footer, a watermark, or decoration
    ///     (<c>/Artifact BMC</c>, or <c>/Artifact &lt;&lt;…&gt;&gt; BDC</c> with the properties given).
    /// </summary>
    /// <remarks>
    ///     A pagination artifact (<see cref="PdfArtifactType.Pagination"/>) may have a subtype, such as a header or a
    ///     footer. Readers that rebuild the logical text leave artifacts out, which is how a table header repeated on a
    ///     continuation page is not read twice. See <see cref="Tag"/> for how scopes nest.
    /// </remarks>
    /// <param name="type">The artifact type, or <see langword="null"/> for none.</param>
    /// <param name="subtype">The subtype, or <see langword="null"/> for none; only for pagination artifacts.</param>
    /// <param name="boundingBox">The bounding box of the artifact in default user space, or <see langword="null"/>.</param>
    /// <param name="attached">The page edges the artifact is attached to.</param>
    /// <returns>The scope; disposing it ends the marked-content sequence (<c>EMC</c>).</returns>
    /// <exception cref="ArgumentOutOfRangeException">Thrown when a value is not defined.</exception>
    /// <exception cref="ArgumentException">Thrown when a subtype is given for an artifact that is not a pagination artifact.</exception>
    /// <exception cref="InvalidOperationException">Thrown in a path, after a clip, or after <see cref="Finish"/>.</exception>
    public PdfMarkedContentScope Artifact(
        PdfArtifactType? type = null,
        PdfArtifactSubtype? subtype = null,
        PdfRectangle? boundingBox = null,
        PdfArtifactEdges attached = PdfArtifactEdges.None)
    {
        if (type is { } checkedType && !Enum.IsDefined(checkedType))
        {
            throw new ArgumentOutOfRangeException(nameof(type), type, "The artifact type is not defined.");
        }

        if (subtype is { } checkedSubtype)
        {
            if (!Enum.IsDefined(checkedSubtype))
            {
                throw new ArgumentOutOfRangeException(nameof(subtype), subtype, "The artifact subtype is not defined.");
            }

            if (type != PdfArtifactType.Pagination)
            {
                throw new ArgumentException("Only a pagination artifact can have a subtype.", nameof(subtype));
            }
        }

        if ((attached & ~(PdfArtifactEdges.Top | PdfArtifactEdges.Bottom | PdfArtifactEdges.Left | PdfArtifactEdges.Right)) != 0)
        {
            throw new ArgumentOutOfRangeException(nameof(attached), attached, "The attached edges are not defined.");
        }

        var properties = new PdfDictionary();
        if (type is { } artifactType)
        {
            properties[PdfNames.Type] = new PdfName(artifactType.ToString());
        }

        if (subtype is { } artifactSubtype)
        {
            properties[PdfNames.Subtype] = new PdfName(artifactSubtype.ToString());
        }

        if (boundingBox is { } box)
        {
            properties["BBox"] = box.ToPdfArray();
        }

        if (attached != PdfArtifactEdges.None)
        {
            properties["Attached"] = new PdfArray(
                Enum.GetValues<PdfArtifactEdges>().Where(edge => edge != PdfArtifactEdges.None && attached.HasFlag(edge)).Select(edge => (PdfObject)new PdfName(edge.ToString())));
        }

        if (properties.Count == 0)
        {
            BeginMarkedContent(ArtifactTag);
        }
        else
        {
            BeginMarkedContent(ArtifactTag, properties);
        }

        return new PdfMarkedContentScope(this, _markedContent.Count);
    }

    /// <summary>
    ///     Ends the marked-content sequence of a scope.
    /// </summary>
    /// <param name="depth">The number of open sequences right after the scope's sequence was begun.</param>
    /// <exception cref="InvalidOperationException">
    ///     Thrown when the scope's sequence is not the innermost open one, or <c>EMC</c> is not allowed here.
    /// </exception>
    internal void EndScope(int depth)
    {
        if (IsFinished)
        {
            return;
        }

        if (_markedContent.Count != depth)
        {
            throw new InvalidOperationException("Tag and artifact scopes must be disposed in the reverse order they were begun.");
        }

        EndMarkedContent();
    }

    /// <summary>
    ///     Notes that content is drawn: applies the structure builder's handling of untagged content when no tag or
    ///     artifact is open.
    /// </summary>
    /// <exception cref="InvalidOperationException">Thrown when the handling is <see cref="PdfUntaggedContentHandling.Throw"/>.</exception>
    private void NoteDrawing()
    {
        if (_coveringSequences > 0 || _untaggedNoted)
        {
            return;
        }

        var structure = _target.ResourceCache.Structure;
        if (structure is null || structure.UntaggedContent == PdfUntaggedContentHandling.Allow)
        {
            return;
        }

        structure.NoteUntaggedDrawing(_target.Owner);

        // Reaching here means the drawing was recorded; one record per builder is enough
        _untaggedNoted = true;
    }

    /// <summary>
    ///     Tells the structure builder that a form is painted here, so that a tagged form can name its page.
    /// </summary>
    /// <param name="form">The form.</param>
    /// <returns><see langword="true"/> when the form carries tagged content.</returns>
    /// <exception cref="InvalidOperationException">Thrown when the form has tagged content and cannot be painted here.</exception>
    private bool NoteFormDrawn(PdfFormXObject form) =>
        _target.ResourceCache.Structure?.NoteFormPainted(form, _target.Owner) ?? false;
}
