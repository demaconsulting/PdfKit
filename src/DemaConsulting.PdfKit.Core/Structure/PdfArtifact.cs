using System.Collections.ObjectModel;
using DemaConsulting.PdfKit.Objects;
using DemaConsulting.PdfKit.Structure;

namespace DemaConsulting.PdfKit;

/// <summary>
///     One artifact of a page: the content of one <c>/Artifact</c> marked-content sequence, such as a running header,
///     a page number, or a watermark, which is not part of the document's logical content.
/// </summary>
/// <remarks>
///     <para>
///         Tagged documents mark content that is not real content (ISO 32000-2 §14.8.2.2) with <c>/Artifact</c>
///         sequences, optionally typed (<c>/Type /Pagination /Subtype /Header</c>), placed (<c>/BBox</c>), and attached
///         to page edges (<c>/Attached</c>). Logical reading leaves artifacts out; a consumer may still want them, for
///         example to keep page numbers or to drop a watermark knowingly.
///     </para>
///     <para>
///         Created by <see cref="PdfStructureContent"/>, one per sequence (a form drawn twice gives two). Immutable;
///         the letters and images belong to the page's extraction.
///     </para>
/// </remarks>
public sealed class PdfArtifact
{
    /// <summary>
    ///     The number of <c>/Attached</c> entries read: four edges with room for duplicates and damaged entries.
    /// </summary>
    internal const int MaxAttachedEntries = 16;

    /// <summary>
    ///     The entry naming the page edges the artifact is attached to.
    /// </summary>
    private static readonly PdfName AttachedKey = new("Attached");

    /// <summary>
    ///     The artifact bounding box entry.
    /// </summary>
    private static readonly PdfName BBoxKey = new("BBox");

    /// <summary>
    ///     The page edges an artifact can be attached to.
    /// </summary>
    private static readonly HashSet<PdfName> Edges = [new("Top"), new("Bottom"), new("Left"), new("Right")];

    /// <summary>
    ///     Initializes a new instance of the <see cref="PdfArtifact"/> class.
    /// </summary>
    /// <param name="sequence">The <c>/Artifact</c> sequence.</param>
    /// <param name="letters">The letters inside it, in content order.</param>
    /// <param name="images">The drawn images inside it, in content order.</param>
    /// <param name="resolver">The resolver for the property list's entries.</param>
    /// <param name="rules">The rules for the artifact's text.</param>
    /// <param name="attachedCache">
    ///     The edges read from each <c>/Attached</c> array of the page, by array identity, shared by the page's
    ///     artifacts so that an array is read once however many artifacts name it.
    /// </param>
    /// <exception cref="ObjectDisposedException">Thrown when the document has been disposed.</exception>
    internal PdfArtifact(
        PdfMarkedContent sequence,
        IReadOnlyList<PdfLetter> letters,
        IReadOnlyList<PdfPageImage> images,
        IPdfObjectResolver resolver,
        StructureTextRules rules,
        Dictionary<PdfArray, IReadOnlyList<PdfName>> attachedCache)
    {
        Sequence = sequence;
        Letters = letters;
        Images = images;
        var properties = sequence.Properties;
        Type = NameTreeReader.TryResolve(properties?.Get(PdfNames.Type), resolver) as PdfName;
        Subtype = NameTreeReader.TryResolve(properties?.Get(PdfNames.Subtype), resolver) as PdfName;
        BoundingBox = properties?.Get(BBoxKey) is { } box && PdfRectangle.TryRead(box, resolver, out var rectangle) ? rectangle : null;
        if (NameTreeReader.TryResolve(properties?.Get(AttachedKey), resolver) is PdfArray attached)
        {
            if (!attachedCache.TryGetValue(attached, out var edges))
            {
                edges = ReadAttached(attached, resolver);
                attachedCache[attached] = edges;
            }

            Attached = edges;
        }
        else
        {
            Attached = [];
        }

        // The text, with each replacement-text span written once
        var text = new StructureTextBuilder(rules.MaxTextLength);
        text.AppendLetters(letters, sequence.Location.Scope?.Page?.Index ?? 0, rules);
        Text = text.ToString();
    }

    /// <summary>
    ///     Gets the <c>/Artifact</c> marked-content sequence (<c>BMC</c> or <c>BDC</c>), with its property list.
    /// </summary>
    public PdfMarkedContent Sequence { get; }

    /// <summary>
    ///     Gets the artifact type (<c>/Type</c>): <c>/Pagination</c>, <c>/Layout</c>, <c>/Page</c>,
    ///     <c>/Background</c>, or <c>/Inline</c>; null when not declared.
    /// </summary>
    public PdfName? Type { get; }

    /// <summary>
    ///     Gets the artifact subtype (<c>/Subtype</c>): <c>/Header</c>, <c>/Footer</c>, <c>/Watermark</c>,
    ///     <c>/PageNum</c>, <c>/Bates</c>, <c>/LineNum</c>, or <c>/Redaction</c>; null when not declared.
    /// </summary>
    public PdfName? Subtype { get; }

    /// <summary>
    ///     Gets the bounding box (<c>/BBox</c>) in the coordinates of the content, or null.
    /// </summary>
    public PdfRectangle? BoundingBox { get; }

    /// <summary>
    ///     Gets the page edges the artifact is attached to (<c>/Attached</c>: <c>/Top</c>, <c>/Bottom</c>,
    ///     <c>/Left</c>, <c>/Right</c>), each once in the order first written; empty when not declared.
    /// </summary>
    /// <remarks>
    ///     Only the first 16 entries of the array are read, so a hostile array cannot make reading the page's
    ///     artifacts slow; entries that are not one of the four edges are skipped.
    /// </remarks>
    public IReadOnlyList<PdfName> Attached { get; }

    /// <summary>
    ///     Gets the letters inside the artifact, in content order.
    /// </summary>
    public IReadOnlyList<PdfLetter> Letters { get; }

    /// <summary>
    ///     Gets the drawn images inside the artifact, in content order.
    /// </summary>
    public IReadOnlyList<PdfPageImage> Images { get; }

    /// <summary>
    ///     Gets the text of the letters, with marked-content replacement text written once per span as the extraction
    ///     options say.
    /// </summary>
    public string Text { get; }

    /// <summary>
    ///     Describes the artifact, for diagnostics.
    /// </summary>
    /// <returns>The type, subtype, and text, for example <c>/Pagination /Header 'Page 1'</c>.</returns>
    public override string ToString() => $"{Type?.ToString() ?? "/Artifact"} {Subtype?.ToString() ?? string.Empty} '{Text}'".Replace("  ", " ", StringComparison.Ordinal);

    /// <summary>
    ///     Reads the edges of an <c>/Attached</c> array: the distinct valid edges among its first
    ///     <see cref="MaxAttachedEntries"/> entries, stopping when all four are found.
    /// </summary>
    /// <param name="attached">The resolved array.</param>
    /// <param name="resolver">The resolver for its entries.</param>
    /// <returns>The edges in the order first written; at most four.</returns>
    /// <exception cref="ObjectDisposedException">Thrown when the document has been disposed.</exception>
    private static ReadOnlyCollection<PdfName> ReadAttached(PdfArray attached, IPdfObjectResolver resolver)
    {
        var edges = new List<PdfName>(Edges.Count);
        var count = Math.Min(attached.Count, MaxAttachedEntries);
        for (var index = 0; index < count && edges.Count < Edges.Count; index++)
        {
            if (NameTreeReader.TryResolve(attached[index], resolver) is PdfName edge && Edges.Contains(edge) && !edges.Contains(edge))
            {
                edges.Add(edge);
            }
        }

        return edges.AsReadOnly();
    }
}
