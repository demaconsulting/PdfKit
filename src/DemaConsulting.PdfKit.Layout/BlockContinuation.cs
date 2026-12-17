using System.Collections.Frozen;

namespace DemaConsulting.PdfKit.Layout;

/// <summary>
///     Links the blocks of a paragraph that a column break or a page break cuts in two: each earlier part to the part
///     that continues it.
/// </summary>
/// <remarks>
///     <para>
///         The links are set once, after every analyzed page is laid out, because a break is only visible across two
///         blocks. Two sources decide, as documented for <see cref="PdfLayoutBlock.PreviousPart"/>:
///     </para>
///     <list type="number">
///         <item><description>
///             <b>Structure.</b> Blocks of the same <c>P</c>, <c>BlockQuote</c>, <c>Note</c>, or <c>FENote</c> element
///             on two pages with consecutive indexes are linked (the element is the same when it is the same object or
///             the same indirect object, or has the same position in the tree). When both blocks of a pair come from
///             the structure, nothing else links them.
///         </description></item>
///         <item><description>
///             <b>Heuristic.</b> For a pair of body blocks that follow each other in reading order across a column
///             break (the columns differ) or a page break (the last body block of a page and the first of the page
///             with the next index), the first must not end in terminal punctuation (or must end in a hyphen after a
///             letter, or a soft hyphen), the second must start with a lowercase letter (a letter after a hyphen), both
///             must be body-sized paragraphs (80 % to 125 % of their page's body font size, not entirely hidden), and
///             their dominant font size (within 10 %), bold, italic, monospace, and direction (within a degree) must
///             agree.
///         </description></item>
///     </list>
///     <para>
///         A block is linked to at most one earlier and one later block, so the links form chains and never cycles. The
///         work is linear in the number of blocks. Stateless and safe for concurrent use on different pages.
///     </para>
/// </remarks>
internal static class BlockContinuation
{
    /// <summary>
    ///     The largest difference of the dominant font sizes of two parts, as a ratio of the larger.
    /// </summary>
    internal const double MaxSizeDifference = 0.10;

    /// <summary>
    ///     The smallest dominant font size of a body paragraph, as a ratio of the body font size of its page.
    /// </summary>
    internal const double MinBodyRatio = 0.8;

    /// <summary>
    ///     The largest dominant font size of a body paragraph, as a ratio of the body font size of its page.
    /// </summary>
    internal const double MaxBodyRatio = 1.25;

    /// <summary>
    ///     The largest difference of the directions of two parts, in degrees.
    /// </summary>
    private const double DirectionTolerance = 1.0;

    /// <summary>
    ///     The characters that end a sentence (and a colon or semicolon, which ends what introduces a list or a clause).
    /// </summary>
    private const string Terminals = ".!?\u2026:;\u3002\uFF01\uFF1F\uFF1A\uFF1B";

    /// <summary>
    ///     The closing quotation marks and brackets that may follow the terminal punctuation of a sentence.
    /// </summary>
    private const string Closers = "\"'\u2019\u201D\u00BB\u203A)]}\u300D\u300F\uFF09";

    /// <summary>
    ///     The structure types of elements that are paragraphs a page break can cut.
    /// </summary>
    private static readonly FrozenSet<string> ParagraphTypes = FrozenSet.ToFrozenSet(["P", "BlockQuote", "Note", "FENote"], StringComparer.Ordinal);

    /// <summary>
    ///     How the text of a block ends.
    /// </summary>
    private enum Ending
    {
        /// <summary>The text ends a sentence.</summary>
        Closed,

        /// <summary>The text ends without terminal punctuation.</summary>
        Open,

        /// <summary>The text ends with a hyphen after a letter, or a soft hyphen.</summary>
        Hyphenated,
    }

    /// <summary>
    ///     Links the blocks of the analyzed pages that continue each other.
    /// </summary>
    /// <param name="pages">The analyzed pages, in any order; their page indexes are distinct.</param>
    /// <param name="cancellationToken">The token that cancels the linking; polled for each page.</param>
    /// <exception cref="OperationCanceledException">Thrown when <paramref name="cancellationToken"/> is cancelled.</exception>
    public static void Link(IReadOnlyList<PdfLayoutPage> pages, CancellationToken cancellationToken)
    {
        var byIndex = pages.ToDictionary(page => page.PageIndex);
        foreach (var page in pages)
        {
            cancellationToken.ThrowIfCancellationRequested();
            LinkColumns(page);
            if (byIndex.TryGetValue(page.PageIndex + 1, out var next))
            {
                LinkPages(page, next);
            }
        }
    }

    /// <summary>
    ///     Links the blocks of a page that follow each other in reading order across a column break.
    /// </summary>
    /// <param name="page">The page.</param>
    private static void LinkColumns(PdfLayoutPage page)
    {
        var blocks = page.Blocks;
        for (var index = 1; index < blocks.Count; index++)
        {
            var (first, second) = (blocks[index - 1], blocks[index]);
            if (first.Column is { } before && second.Column is { } after && before != after && IsHeuristicPair(first, page, second, page))
            {
                Connect(first, second);
            }
        }
    }

    /// <summary>
    ///     Links the last body block of a page to the first body block of the next page.
    /// </summary>
    /// <param name="page">The page.</param>
    /// <param name="next">The page with the next index.</param>
    private static void LinkPages(PdfLayoutPage page, PdfLayoutPage next)
    {
        LinkElements(page, next);
        if (page.Blocks.Count > 0 && next.Blocks.Count > 0 && IsHeuristicPair(page.Blocks[^1], page, next.Blocks[0], next))
        {
            Connect(page.Blocks[^1], next.Blocks[0]);
        }
    }

    /// <summary>
    ///     Links the blocks of structure elements that have content on both pages.
    /// </summary>
    /// <param name="page">The page.</param>
    /// <param name="next">The page with the next index.</param>
    private static void LinkElements(PdfLayoutPage page, PdfLayoutPage next)
    {
        // The first block of each paragraph element on the next page
        var starts = new Dictionary<string, PdfLayoutBlock>(StringComparer.Ordinal);
        foreach (var block in next.Blocks.Where(IsParagraphElement))
        {
            starts.TryAdd(KeyOf(block.StructureElement!), block);
        }

        // The last block of the same element on this page continues into it
        foreach (var (block, following) in page.Blocks
                     .Where(IsParagraphElement)
                     .Select(block => (Block: block, Following: starts.GetValueOrDefault(KeyOf(block.StructureElement!))))
                     .Where(pair => pair.Following is not null))
        {
            Connect(block, following!);
        }
    }

    /// <summary>
    ///     Decides whether a block comes from a paragraph element of the tagged structure.
    /// </summary>
    /// <param name="block">The block.</param>
    /// <returns>True for a block of a <c>P</c>, <c>BlockQuote</c>, <c>Note</c>, or <c>FENote</c> element.</returns>
    private static bool IsParagraphElement(PdfLayoutBlock block) =>
        block.StructureElement is { StandardType: { } type } && ParagraphTypes.Contains(type.Value);

    /// <summary>
    ///     Gives the key that tells whether two blocks come from the same structure element: its object, or its place
    ///     in the tree.
    /// </summary>
    /// <param name="element">The element.</param>
    /// <returns>The key.</returns>
    private static string KeyOf(PdfLogicalElement element)
    {
        if (element.Element.ObjectId is { } id)
        {
            return string.Create(System.Globalization.CultureInfo.InvariantCulture, $"object {id.Number} {id.Generation}");
        }

        var indexes = new List<string>();
        for (PdfStructureElement? node = element.Element; node is not null; node = node.Parent)
        {
            indexes.Add(node.IndexInParent.ToString(System.Globalization.CultureInfo.InvariantCulture));
        }

        indexes.Reverse();
        return "path " + string.Join('/', indexes);
    }

    /// <summary>
    ///     Joins two blocks as the two parts of a paragraph, unless either is already joined on that side.
    /// </summary>
    /// <param name="first">The earlier part.</param>
    /// <param name="second">The later part.</param>
    private static void Connect(PdfLayoutBlock first, PdfLayoutBlock second)
    {
        if (first.NextPart is null && second.PreviousPart is null)
        {
            first.NextPart = second;
            second.PreviousPart = first;
        }
    }

    /// <summary>
    ///     Decides by the text and the style whether the second block continues the first, for blocks that the
    ///     structure does not decide.
    /// </summary>
    /// <param name="first">The earlier block.</param>
    /// <param name="firstPage">The page of the earlier block.</param>
    /// <param name="second">The later block.</param>
    /// <param name="secondPage">The page of the later block.</param>
    /// <returns>True when the blocks look like the two parts of a paragraph.</returns>
    private static bool IsHeuristicPair(PdfLayoutBlock first, PdfLayoutPage firstPage, PdfLayoutBlock second, PdfLayoutPage secondPage)
    {
        // Two blocks of the structure are separate paragraphs unless they are the same element
        if (first.StructureElement is not null && second.StructureElement is not null)
        {
            return false;
        }

        return IsBodyParagraph(first, firstPage) &&
               IsBodyParagraph(second, secondPage) &&
               StartsContinuation(EndingOf(first.Text), second.Text) &&
               HaveSameStyle(first, second);
    }

    /// <summary>
    ///     Decides whether a block is a paragraph of body text: visible, with body-sized letters.
    /// </summary>
    /// <param name="block">The block.</param>
    /// <param name="page">The page of the block.</param>
    /// <returns>True for a body paragraph.</returns>
    private static bool IsBodyParagraph(PdfLayoutBlock block, PdfLayoutPage page)
    {
        var size = block.Font.FontSize;
        if (block.IsEntirelyHidden || size <= 0.0 || block.Text.AsSpan().Trim().IsEmpty)
        {
            return false;
        }

        // The cells of a table and the items of a list are not paragraphs a break can cut
        if (page.GetRegionOf(block)?.Source == PdfLayoutSource.Geometry)
        {
            return false;
        }

        return page.BodyFontSize <= 0.0 || (size >= MinBodyRatio * page.BodyFontSize && size <= MaxBodyRatio * page.BodyFontSize);
    }

    /// <summary>
    ///     Decides whether the dominant font size, style, and direction of two blocks agree.
    /// </summary>
    /// <param name="first">The first block.</param>
    /// <param name="second">The second block.</param>
    /// <returns>True when the blocks are set alike.</returns>
    private static bool HaveSameStyle(PdfLayoutBlock first, PdfLayoutBlock second)
    {
        var (a, b) = (first.Font, second.Font);
        var difference = Math.Abs(a.FontSize - b.FontSize);
        var angle = Math.Abs(first.Rotation - second.Rotation) % 360.0;
        return difference <= MaxSizeDifference * Math.Max(a.FontSize, b.FontSize) &&
               a.IsBold == b.IsBold &&
               a.IsItalic == b.IsItalic &&
               a.IsMonospace == b.IsMonospace &&
               Math.Min(angle, 360.0 - angle) <= DirectionTolerance;
    }

    /// <summary>
    ///     Decides how the text of a block ends.
    /// </summary>
    /// <param name="text">The text of the block.</param>
    /// <returns>The ending.</returns>
    private static Ending EndingOf(string text)
    {
        var span = text.AsSpan().TrimEnd();
        if (span.IsEmpty)
        {
            return Ending.Closed;
        }

        // A word broken at a hyphen or a soft hyphen goes on in the next part
        var last = span[^1];
        if (last == HyphenatedBreak.SoftHyphen || (HyphenatedBreak.IsHyphen(last) && span.Length >= 2 && char.IsLetter(span[^2])))
        {
            return Ending.Hyphenated;
        }

        // Closing quotes and brackets may follow the full stop
        var end = span.Length;
        while (end > 0 && Closers.Contains(span[end - 1], StringComparison.Ordinal))
        {
            end--;
        }

        return end == 0 || Terminals.Contains(span[end - 1], StringComparison.Ordinal) ? Ending.Closed : Ending.Open;
    }

    /// <summary>
    ///     Decides whether a text goes on where a block ended.
    /// </summary>
    /// <param name="ending">How the earlier block ends.</param>
    /// <param name="text">The text of the later block.</param>
    /// <returns>True when the text starts like the rest of a sentence.</returns>
    private static bool StartsContinuation(Ending ending, string text)
    {
        var span = text.AsSpan().TrimStart();
        if (span.IsEmpty)
        {
            return false;
        }

        return ending switch
        {
            Ending.Hyphenated => char.IsLetter(span[0]),
            Ending.Open => char.IsLower(span[0]),
            _ => false,
        };
    }
}
