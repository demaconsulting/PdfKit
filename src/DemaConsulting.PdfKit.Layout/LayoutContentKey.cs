namespace DemaConsulting.PdfKit.Layout;

/// <summary>
///     The position of a layout item's first content (a letter or a drawn image) in the content order of its page, so
///     that text blocks and image figures share one comparable content-order key.
/// </summary>
/// <remarks>
///     <para>
///         Letters are numbered in content order by their glyph content index. An image is drawn between two letters
///         of that order, so its key is the content index of the first letter drawn after it (its <see cref="Slot"/>)
///         and its <see cref="Rank"/> among the images of the page in content order. A text item takes the content
///         index of its first letter as its slot and <see cref="int.MaxValue"/> as its rank, so an image drawn just
///         before a letter sorts before the text that starts with that letter, and images drawn between the same two
///         letters keep their content order.
///     </para>
///     <para>
///         Keys order by slot and then by rank. An immutable value, safe to share between threads.
///     </para>
/// </remarks>
/// <param name="Slot">The content index of the first letter at or after the content (the letter itself for text).</param>
/// <param name="Rank">The rank of an image among the page's images in content order, or <see cref="int.MaxValue"/> for text.</param>
internal readonly record struct LayoutContentKey(int Slot, int Rank) : IComparable<LayoutContentKey>
{
    /// <summary>
    ///     Creates the key of a text item whose first letter has a content index.
    /// </summary>
    /// <param name="contentIndex">The content index of the item's first letter.</param>
    /// <returns>The key.</returns>
    public static LayoutContentKey ForText(int contentIndex) => new(contentIndex, int.MaxValue);

    /// <summary>
    ///     Creates the key of an image drawn before the letter with content index <paramref name="slot"/>.
    /// </summary>
    /// <param name="slot">The content index of the first letter drawn after the image.</param>
    /// <param name="rank">The rank of the image among the page's images in content order.</param>
    /// <returns>The key.</returns>
    public static LayoutContentKey ForImage(int slot, int rank) => new(slot, rank);

    /// <summary>
    ///     Compares this key with another by slot and then by rank.
    /// </summary>
    /// <param name="other">The other key.</param>
    /// <returns>A negative value when this key comes first, 0 when equal, a positive value otherwise.</returns>
    public int CompareTo(LayoutContentKey other)
    {
        var result = Slot.CompareTo(other.Slot);
        return result != 0 ? result : Rank.CompareTo(other.Rank);
    }

    /// <summary>
    ///     Decides whether one key comes before another.
    /// </summary>
    /// <param name="left">The first key.</param>
    /// <param name="right">The second key.</param>
    /// <returns>True when <paramref name="left"/> comes first.</returns>
    public static bool operator <(LayoutContentKey left, LayoutContentKey right) => left.CompareTo(right) < 0;

    /// <summary>
    ///     Decides whether one key comes after another.
    /// </summary>
    /// <param name="left">The first key.</param>
    /// <param name="right">The second key.</param>
    /// <returns>True when <paramref name="left"/> comes after.</returns>
    public static bool operator >(LayoutContentKey left, LayoutContentKey right) => left.CompareTo(right) > 0;

    /// <summary>
    ///     Decides whether one key comes before or equals another.
    /// </summary>
    /// <param name="left">The first key.</param>
    /// <param name="right">The second key.</param>
    /// <returns>True when <paramref name="left"/> does not come after.</returns>
    public static bool operator <=(LayoutContentKey left, LayoutContentKey right) => left.CompareTo(right) <= 0;

    /// <summary>
    ///     Decides whether one key comes after or equals another.
    /// </summary>
    /// <param name="left">The first key.</param>
    /// <param name="right">The second key.</param>
    /// <returns>True when <paramref name="left"/> does not come first.</returns>
    public static bool operator >=(LayoutContentKey left, LayoutContentKey right) => left.CompareTo(right) >= 0;
}
