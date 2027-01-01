using DemaConsulting.PdfKit.Objects;

namespace DemaConsulting.PdfKit;

/// <summary>
///     Classifies the content of a glyph by the <c>/Artifact</c> marked-content sequences that enclose it, for
///     <see cref="PdfLetter.ContentKind"/> and <see cref="PdfTextExtractionOptions.ContentKinds"/>.
/// </summary>
/// <remarks>
///     <para>
///         The innermost <c>/Artifact</c> sequence decides (see <see cref="PdfContentKinds"/> for the mapping); a glyph
///         in no such sequence is body content. The <c>/Type</c> and <c>/Subtype</c> entries are read through the
///         document's resolver, since a property list that comes from the page's resources may hold indirect values.
///         A value that cannot be loaded counts as absent. The classification does not use the structure tree.
///     </para>
///     <para>
///         Part of the PdfTextExtractor unit. Stateless; the extractor caches the result per marked-content sequence.
///     </para>
/// </remarks>
internal static class ExtractionContentKind
{
    /// <summary>
    ///     The tag of artifact sequences.
    /// </summary>
    internal static readonly PdfName ArtifactTag = new("Artifact");

    /// <summary>
    ///     Classifies the content inside a marked-content sequence, walking outward from it.
    /// </summary>
    /// <param name="node">The innermost open sequence of the content, or null.</param>
    /// <param name="resolver">The resolver of the document that holds the content.</param>
    /// <returns>A single kind: <see cref="PdfContentKinds.Body"/> when no enclosing sequence is an artifact.</returns>
    internal static PdfContentKinds Classify(PdfMarkedContent? node, IPdfObjectResolver resolver)
    {
        for (; node is not null; node = node.Parent)
        {
            if (node.Tag == ArtifactTag)
            {
                return ClassifyArtifact(node, resolver);
            }
        }

        return PdfContentKinds.Body;
    }

    /// <summary>
    ///     Classifies the content of one <c>/Artifact</c> sequence by its type and subtype.
    /// </summary>
    /// <param name="artifact">The artifact sequence.</param>
    /// <param name="resolver">The resolver of the document that holds the content.</param>
    /// <returns>The kind of artifact.</returns>
    internal static PdfContentKinds ClassifyArtifact(PdfMarkedContent artifact, IPdfObjectResolver resolver)
    {
        var properties = artifact.Properties;
        var type = NameTreeReader.TryResolve(properties?.Get("Type"), resolver) as PdfName;
        var subtype = NameTreeReader.TryResolve(properties?.Get("Subtype"), resolver) as PdfName;

        // A type other than Pagination decides alone; a missing type is accepted when the subtype names a pagination
        // artifact, since some producers write only the subtype
        if (type is not null && type.Value != "Pagination")
        {
            return type.Value switch
            {
                "Layout" => PdfContentKinds.Layout,
                "Background" => PdfContentKinds.Background,
                _ => PdfContentKinds.OtherArtifact,
            };
        }

        var kind = subtype?.Value switch
        {
            "Header" => PdfContentKinds.Header,
            "Footer" => PdfContentKinds.Footer,
            "Watermark" => PdfContentKinds.Watermark,
            _ => PdfContentKinds.None,
        };
        if (kind != PdfContentKinds.None)
        {
            return kind;
        }

        return type is null ? PdfContentKinds.OtherArtifact : PdfContentKinds.OtherPagination;
    }
}
