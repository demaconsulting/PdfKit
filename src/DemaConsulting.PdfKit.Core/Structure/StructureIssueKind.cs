namespace DemaConsulting.PdfKit;

/// <summary>
///     The kinds of defects the structure tree reader finds. They are reported as <see cref="PdfIssue"/> values (the
///     coarse kind is <see cref="PdfIssueKind.StructureDefect"/> or <see cref="PdfIssueKind.LimitReached"/>); the
///     name of the kind is the <c>source</c> context entry and each kind has its own <see cref="PdfIssue.Code"/>.
/// </summary>
internal enum StructureIssueKind
{
    /// <summary>
    ///     An element lists one of its own ancestors as a kid; the kid is skipped so the walk ends.
    /// </summary>
    CyclicElement,

    /// <summary>
    ///     An element is a kid of more than one parent; only its first occurrence in tree order is read, so the result
    ///     stays a tree.
    /// </summary>
    SharedElement,

    /// <summary>
    ///     An element is nested deeper than <see cref="PdfStructureReadOptions.MaxDepth"/>; it is skipped with its
    ///     subtree.
    /// </summary>
    DepthExceeded,

    /// <summary>
    ///     The parent tree (a number tree) is nested deeper than the fixed depth limit of the tree readers; the nodes
    ///     below it are not read.
    /// </summary>
    ParentTreeDepthExceeded,

    /// <summary>
    ///     The tree, or its parent tree, has more nodes than
    ///     <see cref="PdfStructureReadOptions.MaxNodes"/>; the read stopped there.
    /// </summary>
    NodeLimitReached,

    /// <summary>
    ///     A kid is neither an element, a marked-content identifier, a marked-content reference, nor an object
    ///     reference (or one with an invalid identifier); it is skipped.
    /// </summary>
    InvalidKid,

    /// <summary>
    ///     An element has no valid structure type (<c>/S</c>); it is read as <c>/NonStruct</c> so its content is kept.
    /// </summary>
    MissingType,

    /// <summary>
    ///     The role map of a structure type forms a cycle or a chain too long to follow; the type has no standard type.
    /// </summary>
    RoleMapCycle,

    /// <summary>
    ///     A <c>/Pg</c> entry is not one of the document's pages, or a content reference has no page at all; the
    ///     reference cannot be linked to page content.
    /// </summary>
    MissingPage,

    /// <summary>
    ///     An attribute object or a standard attribute value is malformed; it is skipped or its default is used.
    /// </summary>
    InvalidAttribute,

    /// <summary>
    ///     An object of the tree cannot be loaded; it is treated as absent.
    /// </summary>
    UnresolvedObject,
}
