namespace DemaConsulting.PdfKit;

/// <summary>
///     The options of reading a structure tree with <see cref="PdfStructureTree.Read(PdfDocument, PdfStructureReadOptions, CancellationToken)"/>: the limits that keep hostile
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
    ///     The value of <see cref="MaxDepth"/>.
    /// </summary>
    private int _maxDepth = 256;

    /// <summary>
    ///     The value of <see cref="MaxNodes"/>.
    /// </summary>
    private int _maxNodes = 1_048_576;

    /// <summary>
    ///     Gets the deepest nesting of structure elements that is read, counting the children of the structure tree
    ///     root as depth 1; 256 by default. Must be at least 1.
    /// </summary>
    /// <remarks>
    ///     An element nested deeper is reported as a <see cref="PdfIssueKind.LimitReached"/> issue named <c>MaxDepth</c> and left out with
    ///     its subtree, and the tree is marked truncated. Real documents nest some tens of levels.
    /// </remarks>
    /// <exception cref="ArgumentOutOfRangeException">Thrown when set below 1.</exception>
    public int MaxDepth
    {
        get => _maxDepth;
        init
        {
            ArgumentOutOfRangeException.ThrowIfLessThan(value, 1);
            _maxDepth = value;
        }
    }

    /// <summary>
    ///     Gets the largest number of nodes read from the tree; 1,048,576 by default. Must be at least 1.
    /// </summary>
    /// <remarks>
    ///     Every kid of the root and of an element (element, marked-content reference, object reference, or a kid that
    ///     is not valid), every own attribute object and class name of an element, every attribute object of a
    ///     class read during the walk (once per class, when the class is first used, and shared by every element
    ///     naming it), and every header cell identifier entry of a <c>/Table /Headers</c> array (once per array
    ///     object) counts as one node. When the budget runs out the read stops, keeps what it has, reports
    ///     a <see cref="PdfIssueKind.LimitReached"/> issue named <c>MaxNodes</c> once, and marks the tree truncated. The same budget,
    ///     counted separately, bounds the entries of the parent tree read with the tree for reverse lookups (its root, each kid
    ///     entry, and each pair); a cut there is reported as a <c>MaxNodes</c> limit issue too.
    ///     The limit bounds the time and memory a hostile tree can cost; real documents have far fewer nodes.
    /// </remarks>
    /// <exception cref="ArgumentOutOfRangeException">Thrown when set below 1.</exception>
    public int MaxNodes
    {
        get => _maxNodes;
        init
        {
            ArgumentOutOfRangeException.ThrowIfLessThan(value, 1);
            _maxNodes = value;
        }
    }
}
