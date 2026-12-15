using DemaConsulting.PdfKit.Objects;

namespace DemaConsulting.PdfKit;

/// <summary>
///     An item of the outline (bookmarks) being built: a title that leads to a destination, with the items nested under
///     it. Created by <see cref="PdfOutlineBuilder.Add(string, PdfDestinationTarget, bool, PdfOutlineItemStyles)"/> and
///     <see cref="Add(string, PdfDestinationTarget, bool, PdfOutlineItemStyles)"/>.
/// </summary>
/// <remarks>
///     <para>
///         The writing counterpart of <see cref="PdfOutlineItem"/>: <see cref="Title"/>, <see cref="Destination"/>,
///         <see cref="IsOpen"/>, <see cref="Style"/>, and <see cref="Color"/> are what <see cref="PdfOutlineItem"/>
///         reads back, and <see cref="Children"/> are the items nested under this one. Nothing is written to the
///         document until the document is saved (or its outline is read), and changing a property before then changes
///         what is written.
///     </para>
///     <para>
///         <see cref="IsOpen"/> only has an effect on an item with children: the <c>/Count</c> entry that records the
///         state exists only for them, so a childless item reads back as closed. The item is not thread-safe, like the
///         document it belongs to.
///     </para>
/// </remarks>
public sealed class PdfOutlineItemBuilder
{
    /// <summary>
    ///     The builder the item belongs to, told about every change.
    /// </summary>
    private readonly PdfOutlineBuilder _owner;

    /// <summary>
    ///     The items nested under this one.
    /// </summary>
    private readonly List<PdfOutlineItemBuilder> _children = [];

    /// <summary>
    ///     Initializes a new instance of the <see cref="PdfOutlineItemBuilder"/> class.
    /// </summary>
    /// <param name="owner">The builder the item belongs to.</param>
    /// <param name="title">The checked title.</param>
    /// <param name="destination">The destination.</param>
    /// <param name="level">The depth of the item; 0 for a top-level item.</param>
    internal PdfOutlineItemBuilder(PdfOutlineBuilder owner, string title, PdfDestinationTarget destination, int level)
    {
        _owner = owner;
        Title = title;
        Destination = destination;
        Level = level;
    }

    /// <summary>
    ///     Gets the text shown for the item.
    /// </summary>
    public string Title { get; }

    /// <summary>
    ///     Gets the destination the item leads to.
    /// </summary>
    public PdfDestinationTarget Destination { get; }

    /// <summary>
    ///     Gets the depth of the item: 0 for a top-level item, 1 for its children, and so on.
    /// </summary>
    public int Level { get; }

    /// <summary>
    ///     Gets the items nested under this one, in order.
    /// </summary>
    public IReadOnlyList<PdfOutlineItemBuilder> Children => _children;

    /// <summary>
    ///     Gets or sets a value indicating whether the item is shown open, with its children visible.
    /// </summary>
    /// <remarks>
    ///     Written as the sign of <c>/Count</c> (ISO 32000-2 §12.3.3): positive when open, negative when closed. It has
    ///     an effect only for an item with children.
    /// </remarks>
    public bool IsOpen
    {
        get;
        set
        {
            field = value;
            _owner.MarkChanged();
        }
    }

    /// <summary>
    ///     Gets or sets the text style of the title.
    /// </summary>
    /// <exception cref="ArgumentOutOfRangeException">Thrown on set when the value has a bit the standard does not define.</exception>
    public PdfOutlineItemStyles Style
    {
        get;
        set
        {
            if ((value & ~(PdfOutlineItemStyles.Italic | PdfOutlineItemStyles.Bold)) != 0)
            {
                throw new ArgumentOutOfRangeException(nameof(value), value, "The style has a bit the standard does not define.");
            }

            field = value;
            _owner.MarkChanged();
        }
    }

    /// <summary>
    ///     Gets or sets the color of the title; <see langword="null"/> for the viewer's default (black).
    /// </summary>
    /// <remarks>
    ///     Written as <c>/C</c>, which the standard defines as an RGB color, so only <see cref="PdfDeviceColorSpace.DeviceRgb"/>
    ///     colors are accepted.
    /// </remarks>
    /// <exception cref="ArgumentException">Thrown on set when the color is not an RGB color.</exception>
    public PdfColor? Color
    {
        get;
        set
        {
            if (value is { Space: not PdfDeviceColorSpace.DeviceRgb })
            {
                throw new ArgumentException("The color of an outline item must be an RGB color.", nameof(value));
            }

            field = value;
            _owner.MarkChanged();
        }
    }

    /// <summary>
    ///     Gets the reference of the object the item is written to once the outline has been written.
    /// </summary>
    internal PdfReference? Reference { get; set; }

    /// <summary>
    ///     Adds an item nested under this one, after its existing children.
    /// </summary>
    /// <param name="title">The title; must not be null and must not be longer than 4096 characters.</param>
    /// <param name="destination">The destination; must not be null.</param>
    /// <param name="isOpen"><see langword="true"/> to show the new item open (see <see cref="IsOpen"/>).</param>
    /// <param name="style">The text style of the title.</param>
    /// <returns>The new item, which can have items of its own.</returns>
    /// <exception cref="ArgumentNullException">Thrown when <paramref name="title"/> or <paramref name="destination"/> is null.</exception>
    /// <exception cref="ArgumentException">Thrown when <paramref name="title"/> is too long or the destination's page is not a page of the document.</exception>
    /// <exception cref="ArgumentOutOfRangeException">Thrown when <paramref name="style"/> has a bit the standard does not define.</exception>
    /// <exception cref="InvalidOperationException">
    ///     Thrown when the outline would be nested deeper than 64 levels or have more than 100000 items, the limits the
    ///     outline reader applies.
    /// </exception>
    public PdfOutlineItemBuilder Add(
        string title,
        PdfDestinationTarget destination,
        bool isOpen = false,
        PdfOutlineItemStyles style = PdfOutlineItemStyles.None)
    {
        var child = _owner.CreateItem(title, destination, isOpen, style, Level + 1);
        _children.Add(child);
        return child;
    }
}
