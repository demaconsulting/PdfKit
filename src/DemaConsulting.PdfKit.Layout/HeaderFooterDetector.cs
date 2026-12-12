using System.Text;
using System.Text.RegularExpressions;

namespace DemaConsulting.PdfKit.Layout;

/// <summary>
///     Finds the running headers, footers, page numbers, and margin texts that repeat across pages, and turns
///     artifact marked content into decorations.
/// </summary>
/// <remarks>
///     <para>
///         Repetition detection follows Déjean and Meunier (2006) as adapted by Klampfl et al. (2014, section 5.1):
///     </para>
///     <list type="number">
///         <item><description>
///             Each page's blocks are ordered four ways: top to bottom, bottom to top, left to right, and right to
///             left. The first <see cref="PdfHeaderFooterOptions.CandidatesPerEdge"/> blocks of each ordering are
///             candidates.
///         </description></item>
///         <item><description>
///             A candidate B of one ordering is scored against the same ordering of the next and the previous page
///             (circularly): score(B) = max over i of ½ (sim(B, next[i]) + sim(B, previous[i])), i ranging over the
///             candidates. With <see cref="PdfHeaderFooterOptions.UseParity"/> and more than three pages, the pages two
///             away are compared the same way and the larger score counts, so headers alternating between odd and
///             even pages are found too.
///         </description></item>
///         <item><description>
///             sim(A, B) = geometric similarity × content similarity. The geometric similarity is the area of the
///             intersection of the two display bounds over the larger of the two areas; the content similarity is
///             1 − Levenshtein distance / longer length over the first
///             <see cref="PdfHeaderFooterOptions.MaxCompareLength"/> characters of the two texts after every digit is
///             replaced by <c>@</c> and white space is collapsed, so "Page 3" and "Page 4" are equal.
///         </description></item>
///         <item><description>
///             A candidate whose score exceeds <see cref="PdfHeaderFooterOptions.Threshold"/> is a decoration: a page
///             number when its text is one ("3", "iv", "Page 3", "3 of 10", "- 3 -"); otherwise a margin text when it
///             lies entirely left or right of the page's body blocks (the blocks that are not decorations); otherwise
///             a header when its center is in the upper half of the page and a footer when it is in the lower half.
///         </description></item>
///     </list>
///     <para>
///         Repetition is necessary but not sufficient, because a line repeated at the same place on every page is not
///         always page furniture: in a short document the same body line may legitimately appear on each page. A
///         candidate is therefore kept as a decoration only when it also passes the position and page-count tests of
///         the private <c>Restrict</c> step: the document has at least three pages (two pages only for text that is a
///         page number), the candidate's center is in the top or bottom 15 percent of the page height and it lies
///         beyond the body's first or last block (or entirely beside the body, for margin texts), and the page keeps
///         at least one body block, so the only content of a page is never taken for decoration. Losing body text is
///         worse than keeping a decoration, so every test errs toward body.
///     </para>
///     <para>
///         With fewer than two pages nothing repeats and no decoration is found. The work per page is bounded by
///         4 × candidates × candidates × 4 comparisons of at most <see cref="PdfHeaderFooterOptions.MaxCompareLength"/>
///         squared steps. The result depends only on the pages and the options. Stateless and safe for concurrent use.
///     </para>
/// </remarks>
internal static partial class HeaderFooterDetector
{
    /// <summary>
    ///     The number of page edges a page's blocks are ordered from.
    /// </summary>
    private const int EdgeCount = 4;

    /// <summary>
    ///     The character every digit is replaced by before texts are compared.
    /// </summary>
    private const char DigitMark = '@';

    /// <summary>
    ///     The longest text that is tested against the page number pattern.
    /// </summary>
    private const int MaxPageNumberLength = 64;

    /// <summary>
    ///     The fewest pages from which any repeating block is a decoration. Repetition on two pages is ambiguous: a
    ///     block repeated on both pages of a two-page document may as well be body content that happens to repeat
    ///     (a form, a short notice, a table row). With three pages a block must repeat on two other pages.
    /// </summary>
    private const int MinPagesForRepetition = 3;

    /// <summary>
    ///     The fewest pages from which a repeating block whose text is a page number ("3", "Page 3 of 10") is a
    ///     decoration. A page number pattern in an edge band is unambiguous enough for two pages.
    /// </summary>
    private const int MinPagesForPageNumbers = 2;

    /// <summary>
    ///     The fraction of the page height at each of the top and bottom edges that forms the header and footer band
    ///     (the center of a header or footer must be inside it). Running heads and feet sit in the page margin, which
    ///     is usually 6 to 12 percent of the height (about 1 inch of a letter page or 2 cm of an A4 page), so 15
    ///     percent leaves room for a tall header or a footer set well above the edge and still excludes body text in
    ///     the middle of the page.
    /// </summary>
    private const double EdgeBandFraction = 0.15;

    /// <summary>
    ///     Finds the decorations repeating across pages.
    /// </summary>
    /// <param name="pages">The pages analyzed by geometry, in page order; must not be null or hold null.</param>
    /// <param name="options">The header and footer options; must not be null and must be valid.</param>
    /// <param name="cancellationToken">The token that cancels the detection; polled before each page is scored.</param>
    /// <returns>One result per page, in the same order.</returns>
    /// <exception cref="ArgumentNullException">Thrown when an argument or a page is null.</exception>
    /// <exception cref="ArgumentOutOfRangeException">Thrown when an option is out of its documented range.</exception>
    /// <exception cref="OperationCanceledException">Thrown when <paramref name="cancellationToken"/> is cancelled.</exception>
    public static IReadOnlyList<HeaderFooterResult> Detect(
        IReadOnlyList<HeaderFooterPage> pages,
        PdfHeaderFooterOptions options,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(pages);
        ArgumentNullException.ThrowIfNull(options);
        options.Validate();
        cancellationToken.ThrowIfCancellationRequested();
        if (pages.Any(page => page is null || page.Blocks is null))
        {
            throw new ArgumentNullException(nameof(pages), "A page or its block list is null.");
        }

        // Order each page's blocks from the four edges and take the candidates
        var orderings = pages.Select(page => Orderings(page.Blocks, options.CandidatesPerEdge)).ToArray();
        var texts = new Dictionary<PdfLayoutBlock, string>(ReferenceEqualityComparer.Instance);

        // Score the candidates of every page against the comparison pages, then report its decorations
        var results = new List<HeaderFooterResult>(pages.Count);
        for (var page = 0; page < pages.Count; page++)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var best = ScorePage(page, pages.Count, orderings, texts, options);

            // Keep only the candidates that are decoration by position, then the other blocks as the body; their
            // extent tells margin texts from headers and footers
            best = Restrict(best, pages[page].Blocks, pages[page].Height, pages.Count);
            var body = pages[page].Blocks.Where(block => !best.ContainsKey(block)).ToList();
            var bodyLeft = body.Count == 0 ? double.NegativeInfinity : body.Min(block => block.DisplayBounds.X);
            var bodyRight = body.Count == 0 ? double.PositiveInfinity : body.Max(block => block.DisplayBounds.Right);

            // Report the decorations top to bottom
            var decorations = best
                .OrderBy(entry => entry.Key.DisplayBounds.Y)
                .ThenBy(entry => entry.Key.DisplayBounds.X)
                .ThenBy(entry => entry.Key.FirstContentIndex)
                .Select(entry => new PdfLayoutDecoration(Kind(entry.Key, pages[page].Height, bodyLeft, bodyRight), entry.Key, false, entry.Value))
                .ToList();
            results.Add(new HeaderFooterResult(body, decorations));
        }

        return results;
    }

    /// <summary>
    ///     Scores the candidate blocks of one page against the comparison pages, keeping each candidate's best score.
    /// </summary>
    /// <remarks>
    ///     Separated from <see cref="Detect"/> so that the per-page scoring reads as one step: a candidate that
    ///     appears in several of the four edge orderings keeps the highest score, and only scores above the threshold
    ///     count. With fewer than two pages nothing repeats, so nothing is scored.
    /// </remarks>
    /// <param name="page">The index of the page.</param>
    /// <param name="pageCount">The number of pages.</param>
    /// <param name="orderings">The edge orderings of every page's candidates.</param>
    /// <param name="texts">The cache of normalized block texts; extended.</param>
    /// <param name="options">The header and footer options.</param>
    /// <returns>The best score above the threshold of each scoring candidate, by reference identity.</returns>
    private static Dictionary<PdfLayoutBlock, double> ScorePage(
        int page,
        int pageCount,
        List<PdfLayoutBlock>[][] orderings,
        Dictionary<PdfLayoutBlock, string> texts,
        PdfHeaderFooterOptions options)
    {
        var best = new Dictionary<PdfLayoutBlock, double>(ReferenceEqualityComparer.Instance);
        for (var edge = 0; edge < EdgeCount && pageCount >= 2; edge++)
        {
            foreach (var block in orderings[page][edge])
            {
                var score = Score(block, page, edge, orderings, texts, options);
                if (score > options.Threshold && score > best.GetValueOrDefault(block))
                {
                    best[block] = score;
                }
            }
        }

        return best;
    }
    /// <summary>
    ///     Turns the glyphs a page marks as artifacts into decorations, one per artifact sequence.
    /// </summary>
    /// <remarks>
    ///     The glyphs of each <c>/Artifact</c> sequence are grouped into words and lines and form one block. Its kind
    ///     is <see cref="PdfLayoutDecorationKind.Header"/> or <see cref="PdfLayoutDecorationKind.Footer"/> from the
    ///     artifact's <c>/Subtype</c>, else <see cref="PdfLayoutDecorationKind.PageNumber"/> when its text is a page
    ///     number, else <see cref="PdfLayoutDecorationKind.Artifact"/>. Glyphs that are not artifacts are ignored.
    /// </remarks>
    /// <param name="glyphs">The glyphs of a page; must not be null or hold null.</param>
    /// <param name="wordOptions">The word options; must not be null and must be valid.</param>
    /// <param name="lineOptions">The line options; must not be null and must be valid.</param>
    /// <param name="cancellationToken">The token that cancels the grouping; polled before each artifact sequence.</param>
    /// <returns>The artifact decorations, in artifact sequence order.</returns>
    /// <exception cref="ArgumentNullException">Thrown when an argument or a glyph is null.</exception>
    /// <exception cref="ArgumentOutOfRangeException">Thrown when an option is out of its documented range.</exception>
    /// <exception cref="OperationCanceledException">Thrown when <paramref name="cancellationToken"/> is cancelled.</exception>
    public static IReadOnlyList<PdfLayoutDecoration> Artifacts(
        IReadOnlyList<LayoutGlyph> glyphs,
        PdfWordOptions wordOptions,
        PdfLineOptions lineOptions,
        CancellationToken cancellationToken = default) =>
        Artifacts(glyphs, wordOptions, lineOptions, false, cancellationToken);

    /// <summary>
    ///     Turns the artifact sequences of a page into decorations, optionally splitting words where the hidden state of
    ///     the glyphs changes.
    /// </summary>
    /// <param name="glyphs">The glyphs of a page; must not be null or hold null.</param>
    /// <param name="wordOptions">The word options; must not be null and must be valid.</param>
    /// <param name="lineOptions">The line options; must not be null and must be valid.</param>
    /// <param name="splitHidden">Whether words are split where the hidden state of the glyphs changes (see <see cref="WordGrouper.Group(IReadOnlyList{LayoutGlyph}, PdfWordOptions, bool, CancellationToken)"/>).</param>
    /// <param name="cancellationToken">The token that cancels the grouping; polled before each artifact sequence.</param>
    /// <returns>The artifact decorations, in artifact sequence order.</returns>
    /// <exception cref="ArgumentNullException">Thrown when an argument or a glyph is null.</exception>
    /// <exception cref="ArgumentOutOfRangeException">Thrown when an option is out of its documented range.</exception>
    /// <exception cref="OperationCanceledException">Thrown when <paramref name="cancellationToken"/> is cancelled.</exception>
    public static IReadOnlyList<PdfLayoutDecoration> Artifacts(
        IReadOnlyList<LayoutGlyph> glyphs,
        PdfWordOptions wordOptions,
        PdfLineOptions lineOptions,
        bool splitHidden,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(glyphs);
        ArgumentNullException.ThrowIfNull(wordOptions);
        ArgumentNullException.ThrowIfNull(lineOptions);
        cancellationToken.ThrowIfCancellationRequested();
        if (glyphs.Any(glyph => glyph is null))
        {
            throw new ArgumentNullException(nameof(glyphs), "A glyph is null.");
        }

        // Group each artifact sequence into one block and classify it
        var decorations = new List<PdfLayoutDecoration>();
        var sequences = glyphs
            .Where(glyph => glyph.IsArtifact)
            .GroupBy(glyph => glyph.ArtifactSequence!.Value)
            .OrderBy(group => group.Key)
            .Select(group => group.ToList());
        foreach (var members in sequences)
        {
            var lines = LineGrouper.Group(WordGrouper.Group(members, wordOptions, splitHidden, cancellationToken), lineOptions, cancellationToken);
            var block = new PdfLayoutBlock(lines);
            var kind = members[0].ArtifactSubtype switch
            {
                "Header" => PdfLayoutDecorationKind.Header,
                "Footer" => PdfLayoutDecorationKind.Footer,
                _ => IsPageNumber(block.GetText(new PdfBlockTextOptions { LineBreaks = false }))
                    ? PdfLayoutDecorationKind.PageNumber
                    : PdfLayoutDecorationKind.Artifact,
            };
            decorations.Add(new PdfLayoutDecoration(kind, block, true, 1.0));
        }

        return decorations;
    }

    /// <summary>
    ///     Decides whether a text is a page number: a decimal or Roman number, optionally preceded by "page", followed
    ///     by "of n" or "/ n", or set between dashes, parentheses, or brackets.
    /// </summary>
    /// <param name="text">The text.</param>
    /// <returns>True for a page number.</returns>
    internal static bool IsPageNumber(string text)
    {
        // The number may be empty in the pattern (a Roman numeral of no letters), so a match needs a number
        var trimmed = text.Trim();
        if (trimmed.Length is 0 or > MaxPageNumberLength)
        {
            return false;
        }

        var match = PageNumberPattern().Match(trimmed);
        return match.Success && match.Groups["number"].Length > 0;
    }

    /// <summary>
    ///     Returns the similarity of two blocks: geometric similarity times content similarity.
    /// </summary>
    /// <param name="first">The first block.</param>
    /// <param name="second">The second block.</param>
    /// <param name="maxLength">The number of leading characters compared.</param>
    /// <returns>The similarity, in [0, 1].</returns>
    internal static double Similarity(PdfLayoutBlock first, PdfLayoutBlock second, int maxLength) =>
        Similarity(first, second, new Dictionary<PdfLayoutBlock, string>(ReferenceEqualityComparer.Instance), maxLength);

    /// <summary>
    ///     Normalizes a text for comparison: digits become <c>@</c>, white space runs become one space, and the result
    ///     is trimmed and cut to a maximum length.
    /// </summary>
    /// <param name="text">The text.</param>
    /// <param name="maxLength">The largest length of the result.</param>
    /// <returns>The normalized text.</returns>
    internal static string Normalize(string text, int maxLength)
    {
        var builder = new StringBuilder();
        var pendingSpace = false;
        foreach (var character in text)
        {
            if (char.IsWhiteSpace(character))
            {
                pendingSpace = builder.Length > 0;
                continue;
            }

            if (pendingSpace)
            {
                builder.Append(' ');
                pendingSpace = false;
            }

            builder.Append(char.IsDigit(character) ? DigitMark : character);
            if (builder.Length >= maxLength)
            {
                break;
            }
        }

        return builder.Length > maxLength ? builder.ToString(0, maxLength) : builder.ToString();
    }

    /// <summary>
    ///     Returns the Levenshtein distance of two texts: the fewest insertions, deletions, and substitutions of single
    ///     characters that turn one into the other.
    /// </summary>
    /// <param name="first">The first text.</param>
    /// <param name="second">The second text.</param>
    /// <returns>The distance.</returns>
    internal static int Levenshtein(string first, string second)
    {
        // Keep two rows of the distance table
        var previous = new int[second.Length + 1];
        var current = new int[second.Length + 1];
        for (var column = 0; column <= second.Length; column++)
        {
            previous[column] = column;
        }

        for (var row = 1; row <= first.Length; row++)
        {
            current[0] = row;
            for (var column = 1; column <= second.Length; column++)
            {
                var substitution = previous[column - 1] + (first[row - 1] == second[column - 1] ? 0 : 1);
                current[column] = Math.Min(Math.Min(previous[column] + 1, current[column - 1] + 1), substitution);
            }

            (previous, current) = (current, previous);
        }

        return previous[second.Length];
    }

    /// <summary>
    ///     Keeps only the repeating candidates that are decoration by position and that leave body content on the page.
    /// </summary>
    /// <remarks>
    ///     <para>
    ///         Repetition alone does not make a decoration: a line repeated on every page may be body content. A
    ///         candidate is kept only when (1) the document has at least <see cref="MinPagesForRepetition"/> pages, or
    ///         at least <see cref="MinPagesForPageNumbers"/> pages and the text is a page number; (2) it lies outside
    ///         the page's body extent: its center is in the top <see cref="EdgeBandFraction"/> of the page height and
    ///         it ends above the first body block, or its center is in the bottom band and it starts below the last
    ///         body block, or it lies entirely left or right of the body (margin text); and (3) the page keeps at
    ///         least one body block, so a page whose every block would be decoration keeps all of them as body.
    ///     </para>
    ///     <para>
    ///         The body is the page's blocks that are not kept, so a rejected candidate joins the body and the test is
    ///         repeated until it is stable; each round rejects at least one candidate, so it ends.
    ///     </para>
    /// </remarks>
    /// <param name="scored">The candidates above the threshold with their scores.</param>
    /// <param name="blocks">The blocks of the page.</param>
    /// <param name="pageHeight">The display height of the page.</param>
    /// <param name="pageCount">The number of pages of the document.</param>
    /// <returns>The candidates that are decorations.</returns>
    private static Dictionary<PdfLayoutBlock, double> Restrict(Dictionary<PdfLayoutBlock, double> scored, IReadOnlyList<PdfLayoutBlock> blocks, double pageHeight, int pageCount)
    {
        // Short documents keep only the page numbers
        var kept = new Dictionary<PdfLayoutBlock, double>(ReferenceEqualityComparer.Instance);
        foreach (var (block, score) in scored)
        {
            if (pageCount >= MinPagesForRepetition || (pageCount >= MinPagesForPageNumbers && IsPageNumber(block.GetText(new PdfBlockTextOptions { LineBreaks = false }))))
            {
                kept.Add(block, score);
            }
        }

        while (kept.Count > 0)
        {
            // Without body nothing is a decoration
            var body = blocks.Where(block => !kept.ContainsKey(block)).ToList();
            if (body.Count == 0)
            {
                return new Dictionary<PdfLayoutBlock, double>(ReferenceEqualityComparer.Instance);
            }

            // Reject the candidates inside the body's extent or outside the edge bands
            var top = body.Min(block => block.DisplayBounds.Y);
            var bottom = body.Max(block => block.DisplayBounds.Bottom);
            var left = body.Min(block => block.DisplayBounds.X);
            var right = body.Max(block => block.DisplayBounds.Right);
            var rejected = kept.Keys.Where(block => !IsOutsideBody(block.DisplayBounds, pageHeight, top, bottom, left, right)).ToList();
            if (rejected.Count == 0)
            {
                break;
            }

            foreach (var block in rejected)
            {
                kept.Remove(block);
            }
        }

        return kept;
    }

    /// <summary>
    ///     Decides whether bounds lie outside the body extent in a header band, a footer band, or a side margin.
    /// </summary>
    /// <param name="bounds">The bounds of the candidate.</param>
    /// <param name="pageHeight">The display height of the page.</param>
    /// <param name="bodyTop">The top of the body extent.</param>
    /// <param name="bodyBottom">The bottom of the body extent.</param>
    /// <param name="bodyLeft">The left edge of the body extent.</param>
    /// <param name="bodyRight">The right edge of the body extent.</param>
    /// <returns>True when the bounds are above the body in the top band, below it in the bottom band, or beside it.</returns>
    private static bool IsOutsideBody(PdfDisplayRectangle bounds, double pageHeight, double bodyTop, double bodyBottom, double bodyLeft, double bodyRight)
    {
        var center = bounds.Y + (bounds.Height / 2.0);
        var inTopBand = center < pageHeight * EdgeBandFraction && bounds.Bottom <= bodyTop;
        var inBottomBand = center > pageHeight * (1.0 - EdgeBandFraction) && bounds.Y >= bodyBottom;
        return inTopBand || inBottomBand || bounds.Right <= bodyLeft || bounds.X >= bodyRight;
    }

    /// <summary>
    ///     Orders a page's blocks from the four edges and keeps the first candidates of each ordering.
    /// </summary>
    /// <param name="blocks">The blocks of the page.</param>
    /// <param name="candidates">The number of candidates per edge.</param>
    /// <returns>The candidates of the top, bottom, left, and right orderings.</returns>
    private static List<PdfLayoutBlock>[] Orderings(IReadOnlyList<PdfLayoutBlock> blocks, int candidates) =>
    [
        [.. blocks.OrderBy(block => block.DisplayBounds.Y).ThenBy(block => block.DisplayBounds.X).ThenBy(block => block.FirstContentIndex).Take(candidates)],
        [.. blocks.OrderByDescending(block => block.DisplayBounds.Bottom).ThenBy(block => block.DisplayBounds.X).ThenBy(block => block.FirstContentIndex).Take(candidates)],
        [.. blocks.OrderBy(block => block.DisplayBounds.X).ThenBy(block => block.DisplayBounds.Y).ThenBy(block => block.FirstContentIndex).Take(candidates)],
        [.. blocks.OrderByDescending(block => block.DisplayBounds.Right).ThenBy(block => block.DisplayBounds.Y).ThenBy(block => block.FirstContentIndex).Take(candidates)],
    ];

    /// <summary>
    ///     Scores a candidate against the same ordering of its comparison pages.
    /// </summary>
    /// <param name="block">The candidate.</param>
    /// <param name="page">The index of its page.</param>
    /// <param name="edge">The index of its ordering.</param>
    /// <param name="orderings">The candidates of every page and ordering.</param>
    /// <param name="texts">The cache of normalized texts.</param>
    /// <param name="options">The options.</param>
    /// <returns>The score, in [0, 1].</returns>
    private static double Score(
        PdfLayoutBlock block,
        int page,
        int edge,
        List<PdfLayoutBlock>[][] orderings,
        Dictionary<PdfLayoutBlock, string> texts,
        PdfHeaderFooterOptions options)
    {
        // Compare with the neighbors, and with the pages two away for headers alternating by parity
        var count = orderings.Length;
        var best = 0.0;
        var distances = options.UseParity && count > 3 ? new[] { 1, 2 } : [1];
        foreach (var distance in distances)
        {
            var next = orderings[(page + distance) % count][edge];
            var previous = orderings[(page - distance + count) % count][edge];
            for (var index = 0; index < Math.Max(next.Count, previous.Count); index++)
            {
                var nextSimilarity = index < next.Count ? Similarity(block, next[index], texts, options.MaxCompareLength) : 0.0;
                var previousSimilarity = index < previous.Count ? Similarity(block, previous[index], texts, options.MaxCompareLength) : 0.0;
                best = Math.Max(best, (nextSimilarity + previousSimilarity) / 2.0);
            }
        }

        return best;
    }

    /// <summary>
    ///     Returns the similarity of two blocks, caching their normalized texts.
    /// </summary>
    /// <param name="first">The first block.</param>
    /// <param name="second">The second block.</param>
    /// <param name="texts">The cache of normalized texts.</param>
    /// <param name="maxLength">The number of leading characters compared.</param>
    /// <returns>The similarity, in [0, 1].</returns>
    private static double Similarity(PdfLayoutBlock first, PdfLayoutBlock second, Dictionary<PdfLayoutBlock, string> texts, int maxLength)
    {
        // The geometric similarity comes first; disjoint blocks are not compared by text
        var a = first.DisplayBounds;
        var b = second.DisplayBounds;
        var larger = Math.Max(a.Width * a.Height, b.Width * b.Height);
        var intersection = LayoutGeometry.Overlap(a.X, a.Right, b.X, b.Right) * LayoutGeometry.Overlap(a.Y, a.Bottom, b.Y, b.Bottom);
        // A NaN or zero area cannot be compared, so it is treated like disjoint blocks
        if (double.IsNaN(larger) || larger <= 0.0 || intersection <= 0.0)
        {
            return 0.0;
        }

        // The content similarity of the normalized texts
        var firstText = NormalizedText(first, texts, maxLength);
        var secondText = NormalizedText(second, texts, maxLength);
        var longer = Math.Max(firstText.Length, secondText.Length);
        var content = longer == 0 ? 1.0 : 1.0 - ((double)Levenshtein(firstText, secondText) / longer);
        return Math.Min(intersection / larger, 1.0) * content;
    }

    /// <summary>
    ///     Returns the normalized text of a block from the cache, normalizing it on first use.
    /// </summary>
    /// <param name="block">The block.</param>
    /// <param name="texts">The cache.</param>
    /// <param name="maxLength">The number of leading characters kept.</param>
    /// <returns>The normalized text.</returns>
    private static string NormalizedText(PdfLayoutBlock block, Dictionary<PdfLayoutBlock, string> texts, int maxLength)
    {
        if (!texts.TryGetValue(block, out var text))
        {
            text = Normalize(block.Text, maxLength);
            texts.Add(block, text);
        }

        return text;
    }

    /// <summary>
    ///     Classifies a decoration by its text and its position: a page number by its text, margin text when it lies
    ///     entirely left or right of the page's body blocks, otherwise a header or footer by its center.
    /// </summary>
    /// <param name="block">The block.</param>
    /// <param name="pageHeight">The display height of the page.</param>
    /// <param name="bodyLeft">The left edge of the page's body blocks, or negative infinity without body.</param>
    /// <param name="bodyRight">The right edge of the page's body blocks, or positive infinity without body.</param>
    /// <returns>The kind.</returns>
    private static PdfLayoutDecorationKind Kind(PdfLayoutBlock block, double pageHeight, double bodyLeft, double bodyRight)
    {
        if (IsPageNumber(block.GetText(new PdfBlockTextOptions { LineBreaks = false })))
        {
            return PdfLayoutDecorationKind.PageNumber;
        }

        if (block.DisplayBounds.Right <= bodyLeft || block.DisplayBounds.X >= bodyRight)
        {
            return PdfLayoutDecorationKind.Margin;
        }

        var center = block.DisplayBounds.Y + (block.DisplayBounds.Height / 2.0);
        return center < pageHeight / 2.0 ? PdfLayoutDecorationKind.Header : PdfLayoutDecorationKind.Footer;
    }

    /// <summary>
    ///     The page number pattern: an optional opening dash, parenthesis, or bracket, an optional "page", a decimal or
    ///     Roman number, an optional "of n" or "/ n", and an optional closing dash, parenthesis, or bracket.
    /// </summary>
    /// <remarks>
    ///     Hostile input is bounded by the caller, which matches only a trimmed text of at most
    ///     <see cref="MaxPageNumberLength"/> characters, so the work is small and fixed. The timeout is therefore only a
    ///     backstop and is generous: a short one made the match fail spuriously when the machine was busy (the source
    ///     generator does not support <see cref="RegexOptions.NonBacktracking"/>, which would be the alternative).
    /// </remarks>
    /// <returns>The compiled pattern.</returns>
    [GeneratedRegex(
        @"^[-\u2013\u2014(\[]?\s*(?:page\s+)?(?<number>[0-9]+|m{0,4}(?:cm|cd|d?c{0,3})(?:xc|xl|l?x{0,3})(?:ix|iv|v?i{0,3}))(?:\s*(?:of|/)\s*[0-9]+)?\s*[-\u2013\u2014)\]]?$",
        RegexOptions.IgnoreCase | RegexOptions.CultureInvariant,
        matchTimeoutMilliseconds: 2000)]
    private static partial Regex PageNumberPattern();
}
