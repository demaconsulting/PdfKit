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
    ///     The entry naming the page edges the artifact is attached to.
    /// </summary>
    private static readonly PdfName AttachedKey = new("Attached");

    /// <summary>
    ///     The artifact bounding box entry.
    /// </summary>
    private static readonly PdfName BBoxKey = new("BBox");

    /// <summary>
    ///     Initializes a new instance of the <see cref="PdfArtifact"/> class.
    /// </summary>
    /// <param name="sequence">The <c>/Artifact</c> sequence.</param>
    /// <param name="letters">The letters inside it, in content order.</param>
    /// <param name="images">The drawn images inside it, in content order.</param>
    /// <param name="resolver">The resolver for the property list's entries.</param>
    /// <param name="rules">The rules for the artifact's text.</param>
    /// <exception cref="ObjectDisposedException">Thrown when the document has been disposed.</exception>
    internal PdfArtifact(
        PdfMarkedContent sequence,
        IReadOnlyList<PdfLetter> letters,
        IReadOnlyList<PdfPageImage> images,
        IPdfObjectResolver resolver,
        StructureTextRules rules)
    {
        Sequence = sequence;
        Letters = letters;
        Images = images;
        var properties = sequence.Properties;
        Type = NameTreeReader.TryResolve(properties?.Get(PdfName.Type), resolver) as PdfName;
        Subtype = NameTreeReader.TryResolve(properties?.Get(PdfName.Subtype), resolver) as PdfName;
        BoundingBox = properties?.Get(BBoxKey) is { } box && PdfRectangle.TryRead(box, resolver, out var rectangle) ? rectangle : null;
        Attached = NameTreeReader.TryResolve(properties?.Get(AttachedKey), resolver) is PdfArray attached
            ? attached.Select(edge => NameTreeReader.TryResolve(edge, resolver)).OfType<PdfName>().ToList().AsReadOnly()
            : [];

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
    ///     <c>/Left</c>, <c>/Right</c>); empty when not declared.
    /// </summary>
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
}
