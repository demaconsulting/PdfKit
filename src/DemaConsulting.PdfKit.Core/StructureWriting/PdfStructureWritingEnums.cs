namespace DemaConsulting.PdfKit;

/// <summary>
///     How a structure element is placed relative to its siblings (the <c>/Placement</c> layout attribute, ISO 32000-2
///     §14.8.5.4).
/// </summary>
public enum PdfStructurePlacement
{
    /// <summary>The element is stacked in the block-progression direction, like a paragraph (<c>/Block</c>).</summary>
    Block,

    /// <summary>The element flows within a line (<c>/Inline</c>).</summary>
    Inline,

    /// <summary>The element is placed before its parent's content (<c>/Before</c>).</summary>
    Before,

    /// <summary>The element is placed at the start of its parent's content (<c>/Start</c>).</summary>
    Start,

    /// <summary>The element is placed at the end of its parent's content (<c>/End</c>).</summary>
    End,
}

/// <summary>
///     The cells a table header cell labels (the <c>/Scope</c> table attribute, ISO 32000-2 §14.8.5.7).
/// </summary>
public enum PdfStructureTableScope
{
    /// <summary>The header labels the cells of its row (<c>/Row</c>).</summary>
    Row,

    /// <summary>The header labels the cells of its column (<c>/Column</c>).</summary>
    Column,

    /// <summary>The header labels both the cells of its row and of its column (<c>/Both</c>).</summary>
    Both,
}

/// <summary>
///     How the items of a list are numbered (the <c>/ListNumbering</c> list attribute, ISO 32000-2 §14.8.5.6).
/// </summary>
public enum PdfStructureListNumbering
{
    /// <summary>The items have no labels (<c>/None</c>).</summary>
    None,

    /// <summary>The items are labeled with unordered bullets (<c>/Unordered</c>).</summary>
    Unordered,

    /// <summary>The items are labeled in some order (<c>/Ordered</c>).</summary>
    Ordered,

    /// <summary>The items are labeled with solid circular bullets (<c>/Disc</c>).</summary>
    Disc,

    /// <summary>The items are labeled with open circular bullets (<c>/Circle</c>).</summary>
    Circle,

    /// <summary>The items are labeled with square bullets (<c>/Square</c>).</summary>
    Square,

    /// <summary>The items are labeled with decimal arabic numerals (<c>/Decimal</c>).</summary>
    Decimal,

    /// <summary>The items are labeled with uppercase roman numerals (<c>/UpperRoman</c>).</summary>
    UpperRoman,

    /// <summary>The items are labeled with lowercase roman numerals (<c>/LowerRoman</c>).</summary>
    LowerRoman,

    /// <summary>The items are labeled with uppercase letters (<c>/UpperAlpha</c>).</summary>
    UpperAlpha,

    /// <summary>The items are labeled with lowercase letters (<c>/LowerAlpha</c>).</summary>
    LowerAlpha,
}

/// <summary>
///     What the structure builder does when content is drawn on a page outside any tag or artifact.
/// </summary>
/// <remarks>
///     Applies to the content builders of pages only: the content of a form XObject is exempt, because a form is
///     normally painted inside a tag or artifact of the page that paints it.
/// </remarks>
public enum PdfUntaggedContentHandling
{
    /// <summary>The drawing is allowed and not reported (the default).</summary>
    Allow,

    /// <summary>
    ///     The drawing is allowed and recorded in <see cref="PdfStructureBuilder.UntaggedContentIssues"/>, once per
    ///     content builder.
    /// </summary>
    Report,

    /// <summary>The drawing method throws <see cref="InvalidOperationException"/> before anything is written.</summary>
    Throw,
}
