namespace DemaConsulting.PdfKit;

/// <summary>
///     The options of reading a structure tree with <see cref="PdfStructureTree.Read"/>: the limits that keep hostile
///     trees from exhausting the reader.
/// </summary>
/// <remarks>
///     An immutable record; <see cref="Default"/> holds the default values, and <see langword="with"/> changes a copy.
///     Thread-safe.
/// </remarks>
public sealed record PdfStructureReadOptions
{
    /// <summary>
    ///     Gets the default options.
    /// </summary>
    public static PdfStructureReadOptions Default { get; } = new();

    /// <summary>
    ///     Gets the deepest nesting of structure elements that is read, counting the children of the structure tree
    ///     root as depth 1; 256 by default. Must be at least 1 (<see cref="PdfStructureTree.Read"/> refuses less).
    /// </summary>
    /// <remarks>
    ///     An element nested deeper is reported as <see cref="PdfStructureIssueKind.DepthExceeded"/> and left out with
    ///     its subtree, and the tree is marked truncated. Real documents nest some tens of levels.
    /// </remarks>
    public int MaxDepth { get; init; } = 256;

    /// <summary>
    ///     Gets the largest number of nodes read from the tree; 1,048,576 by default. Must be at least 1
    ///     (<see cref="PdfStructureTree.Read"/> refuses less).
    /// </summary>
    /// <remarks>
    ///     Every kid of the root and of an element (element, marked-content reference, object reference, or a kid that
    ///     is not valid), every own attribute object and class name of an element, and every attribute object of a
    ///     class read during the walk (once per class, when the class is first used, and shared by every element
    ///     naming it) counts as one node. When the budget runs out the read stops, keeps what it has, reports
    ///     <see cref="PdfStructureIssueKind.NodeLimitReached"/> once, and marks the tree truncated. The same budget,
    ///     counted separately, bounds the nodes and pairs of the parent tree read for reverse lookups; a cut there is
    ///     reported as <see cref="PdfStructureIssueKind.NodeLimitReached"/> too. The limit bounds the time and memory a
    ///     hostile tree can cost; real documents have far fewer nodes.
    /// </remarks>
    public int MaxNodes { get; init; } = 1_048_576;
}
