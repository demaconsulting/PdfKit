using DemaConsulting.PdfKit.Objects;

namespace DemaConsulting.PdfKit;

/// <summary>
///     An item of the document outline (the bookmarks): a title that leads to a place in the document, with the items
///     nested under it.
/// </summary>
/// <remarks>
///     <para>
///         The outline is the author's own table of contents, so for an untagged document it is the best evidence of
///         where headings are: <see cref="Title"/> is the heading, <see cref="Level"/> its depth (0 for the top level),
///         and <see cref="PageIndex"/> the page it leads to. <see cref="Children"/> are the items nested under this one
///         in the order the document lists them; <see cref="Descendants"/> walks all of them.
///     </para>
///     <para>
///         <b>Where the item leads.</b> <see cref="Destination"/> is the resolved destination of the item: its
///         <c>/Dest</c> (explicit or named) or, when it has none, the destination of a go-to action in its <c>/A</c>;
///         it is <see langword="null"/> when the item leads nowhere in the document (for example a URI action).
///         <see cref="Action"/> is the item's <c>/A</c> action as the library reads actions elsewhere (see
///         <see cref="PdfAction"/>), whether or not it is a go-to action. Named destinations that are not found give an
///         unresolved destination (<see cref="PdfDestination.IsResolved"/> is <see langword="false"/>).
///     </para>
///     <para>
///         Thread-safe snapshot of the item when the outline was read; <see cref="Dictionary"/> is the document's own
///         mutable dictionary. Instances are created only by the library.
///     </para>
/// </remarks>
public sealed class PdfOutlineItem
{
    /// <summary>
    ///     Initializes a new instance of the <see cref="PdfOutlineItem"/> class.
    /// </summary>
    /// <param name="dictionary">The outline item dictionary.</param>
    /// <param name="level">The depth of the item; 0 for a top-level item.</param>
    /// <param name="values">The values read from the dictionary.</param>
    /// <param name="children">The items nested under this one.</param>
    internal PdfOutlineItem(PdfDictionary dictionary, int level, Values values, IReadOnlyList<PdfOutlineItem> children)
    {
        Dictionary = dictionary;
        Level = level;
        Title = values.Title;
        Destination = values.Destination;
        Action = values.Action;
        IsOpen = values.IsOpen;
        Color = values.Color;
        Style = values.Style;
        Children = children;
    }

    /// <summary>
    ///     Gets the text shown for the item (<c>/Title</c>, decoded as a PDF text string); empty when the item has none.
    /// </summary>
    public string Title { get; }

    /// <summary>
    ///     Gets the depth of the item: 0 for a top-level item, 1 for its children, and so on.
    /// </summary>
    public int Level { get; }

    /// <summary>
    ///     Gets the items nested under this one, in order; empty when it has none.
    /// </summary>
    public IReadOnlyList<PdfOutlineItem> Children { get; }

    /// <summary>
    ///     Gets the resolved destination of the item (<c>/Dest</c>, else the destination of a go-to action in
    ///     <c>/A</c>), or <see langword="null"/> when it has neither.
    /// </summary>
    public PdfDestination? Destination { get; }

    /// <summary>
    ///     Gets the action of the item (<c>/A</c>), or <see langword="null"/> when it has none (or it is not a
    ///     dictionary).
    /// </summary>
    public PdfAction? Action { get; }

    /// <summary>
    ///     Gets a value indicating whether the item is shown open, with its children visible (<c>/Count</c> is
    ///     positive).
    /// </summary>
    public bool IsOpen { get; }

    /// <summary>
    ///     Gets the color of the title (<c>/C</c>) as its red, green, and blue components from 0 to 1, or
    ///     <see langword="null"/> when absent or not three numbers (black by default).
    /// </summary>
    public IReadOnlyList<double>? Color { get; }

    /// <summary>
    ///     Gets the text style of the title (<c>/F</c>).
    /// </summary>
    public PdfOutlineItemStyles Style { get; }

    /// <summary>
    ///     Gets a value indicating whether the title is shown in bold.
    /// </summary>
    public bool IsBold => (Style & PdfOutlineItemStyles.Bold) != 0;

    /// <summary>
    ///     Gets a value indicating whether the title is shown in italics.
    /// </summary>
    public bool IsItalic => (Style & PdfOutlineItemStyles.Italic) != 0;

    /// <summary>
    ///     Gets the zero-based index of the page <see cref="Destination"/> leads to, or <see langword="null"/> when the
    ///     item has no resolved destination.
    /// </summary>
    public int? PageIndex => Destination?.PageIndex;

    /// <summary>
    ///     Gets the outline item dictionary as stored in the document.
    /// </summary>
    /// <remarks>
    ///     The document's live dictionary: a direct edit is saved, and the properties of this item, a snapshot read
    ///     once, do not change with it. Once an <see cref="PdfOutlineBuilder"/> has been used, the outline entries
    ///     belong to it.
    /// </remarks>
    public PdfDictionary Dictionary { get; }

    /// <summary>
    ///     Enumerates all the items nested under this one, at every depth, depth first in pre-order: each item comes
    ///     before its own children, and a subtree is complete before the next sibling.
    /// </summary>
    /// <returns>The descendants; empty when the item has no children. The item itself is not included.</returns>
    public IEnumerable<PdfOutlineItem> Descendants() => Enumerate(Children);

    /// <summary>
    ///     Describes the item, for diagnostics.
    /// </summary>
    /// <returns>The level, the title, and the page when known.</returns>
    public override string ToString() =>
        $"{new string(' ', Level * 2)}{Title}{(PageIndex is { } page ? $" (page {page + 1})" : string.Empty)}";

    /// <summary>
    ///     Enumerates items and everything nested under them, depth first in pre-order, without recursion.
    /// </summary>
    /// <param name="roots">The items to start from, in order.</param>
    /// <returns>The items.</returns>
    internal static IEnumerable<PdfOutlineItem> Enumerate(IReadOnlyList<PdfOutlineItem> roots)
    {
        // A stack of the lists being walked and the position in each, so a deep outline needs no deep call stack
        var stack = new Stack<(IReadOnlyList<PdfOutlineItem> Items, int Next)>();
        stack.Push((roots, 0));
        while (stack.Count > 0)
        {
            var (items, next) = stack.Pop();
            if (next >= items.Count)
            {
                continue;
            }

            stack.Push((items, next + 1));
            var item = items[next];
            yield return item;
            if (item.Children.Count > 0)
            {
                stack.Push((item.Children, 0));
            }
        }
    }

    /// <summary>
    ///     The values of an outline item read from its dictionary.
    /// </summary>
    /// <param name="Title">The title.</param>
    /// <param name="Destination">The resolved destination, or <see langword="null"/>.</param>
    /// <param name="Action">The action, or <see langword="null"/>.</param>
    /// <param name="IsOpen">Whether the item is shown open.</param>
    /// <param name="Color">The title color, or <see langword="null"/>.</param>
    /// <param name="Style">The text style.</param>
    internal readonly record struct Values(
        string Title,
        PdfDestination? Destination,
        PdfAction? Action,
        bool IsOpen,
        IReadOnlyList<double>? Color,
        PdfOutlineItemStyles Style);
}
