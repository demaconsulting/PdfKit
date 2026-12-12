namespace DemaConsulting.PdfKit;

/// <summary>
///     One entry of the display order of an optional content configuration (<c>/Order</c>, ISO 32000-2 Table 98): a
///     group, a text label, or a label for a nested list, with its children.
/// </summary>
/// <remarks>
///     The order describes how a viewer lists the groups in its layer panel. It has no effect on which content is
///     visible. Entries nest to a bounded depth.
/// </remarks>
/// <param name="Group">The group the entry shows, or null for a label that has no group.</param>
/// <param name="Label">The text label (a text string in the order array), or null for a group.</param>
/// <param name="Children">The entries nested under this one; empty when there are none.</param>
public sealed record PdfOptionalContentOrderItem(PdfOptionalContentGroup? Group, string? Label, IReadOnlyList<PdfOptionalContentOrderItem> Children);
