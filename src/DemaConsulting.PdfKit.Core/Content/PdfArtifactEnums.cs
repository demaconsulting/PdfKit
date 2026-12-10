namespace DemaConsulting.PdfKit;

/// <summary>
///     The type of an artifact (the <c>/Type</c> entry of its property list, ISO 32000-2 §14.8.2.2.2).
/// </summary>
public enum PdfArtifactType
{
    /// <summary>A page or section feature such as a running header, footer, or watermark (<c>/Pagination</c>).</summary>
    Pagination,

    /// <summary>A purely cosmetic typographic or design element such as a rule or box (<c>/Layout</c>).</summary>
    Layout,

    /// <summary>A production aid such as a cut mark or color bar (<c>/Page</c>).</summary>
    Page,

    /// <summary>A background pattern or image behind the page content (<c>/Background</c>).</summary>
    Background,
}

/// <summary>
///     The subtype of a pagination artifact (the <c>/Subtype</c> entry, ISO 32000-2 §14.8.2.2.2).
/// </summary>
public enum PdfArtifactSubtype
{
    /// <summary>A running header (<c>/Header</c>).</summary>
    Header,

    /// <summary>A running footer (<c>/Footer</c>).</summary>
    Footer,

    /// <summary>A watermark (<c>/Watermark</c>).</summary>
    Watermark,
}

/// <summary>
///     The edges of the page an artifact is attached to (the <c>/Attached</c> entry, ISO 32000-2 §14.8.2.2.2).
/// </summary>
[Flags]
public enum PdfArtifactEdges
{
    /// <summary>The artifact is not attached to an edge.</summary>
    None = 0,

    /// <summary>The artifact is attached to the top edge (<c>/Top</c>).</summary>
    Top = 1,

    /// <summary>The artifact is attached to the bottom edge (<c>/Bottom</c>).</summary>
    Bottom = 2,

    /// <summary>The artifact is attached to the left edge (<c>/Left</c>).</summary>
    Left = 4,

    /// <summary>The artifact is attached to the right edge (<c>/Right</c>).</summary>
    Right = 8,
}
