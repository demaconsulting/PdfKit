using System.Collections.ObjectModel;

namespace DemaConsulting.PdfKit.Layout;

/// <summary>
///     Builds the <see cref="PdfExtractionIssue"/> values the layout analysis reports itself: the layout's own limits,
///     the defects of the structure tree, and the unmapped glyphs of letters it did not extract, and combines them
///     with the issues PdfKitCore reports for a page.
/// </summary>
/// <remarks>
///     <para>
///         PdfKitCore's extraction issues describe the page's content, fonts, and extraction limits; this class adds
///         what only the layout knows, so that every layout result that is truncated or approximate has an issue that
///         explains it. The structure tree's issues carry no page, so they are attributed to the pages whose
///         elements they name (see <see cref="StructureLayout.PagesOf"/>), and the rest are document-level.
///     </para>
///     <para>
///         All members are stateless and thread-safe.
///     </para>
/// </remarks>
internal static class LayoutIssues
{
    /// <summary>
    ///     The context key that names the original kind of a structure issue (the same key PdfKitCore uses).
    /// </summary>
    internal const string SourceKey = "source";

    /// <summary>
    ///     The name of the option that limits the letters of a page.
    /// </summary>
    internal const string MaxLettersName = "MaxLetters";

    /// <summary>
    ///     The name of the option that limits the items of the reading order graph.
    /// </summary>
    internal const string MaxGraphItemsName = "MaxGraphItems";

    /// <summary>
    ///     Creates the issue that says a page had more letters than the letter limit.
    /// </summary>
    /// <param name="limit">The letter limit.</param>
    /// <param name="pageIndex">The zero-based index of the page.</param>
    /// <returns>A <see cref="PdfExtractionIssueKind.LimitReached"/> error.</returns>
    internal static PdfExtractionIssue LetterLimit(int limit, int pageIndex) =>
        new(
            PdfExtractionIssueKind.LimitReached,
            PdfExtractionIssueSeverity.Error,
            $"The page has more than {limit} letters; only the first {limit} in content order were analyzed.")
        {
            PageIndex = pageIndex,
            LimitName = MaxLettersName,
            LimitValue = limit,
        };

    /// <summary>
    ///     Creates the issue that says the reading order of a page is approximate because of the graph limit.
    /// </summary>
    /// <param name="limit">The graph limit (<see cref="PdfReadingOrderOptions.MaxGraphItems"/>).</param>
    /// <param name="pageIndex">The zero-based index of the page.</param>
    /// <returns>A <see cref="PdfExtractionIssueKind.LimitReached"/> issue of severity information.</returns>
    internal static PdfExtractionIssue GraphLimit(int limit, int pageIndex) =>
        new(
            PdfExtractionIssueKind.LimitReached,
            PdfExtractionIssueSeverity.Information,
            $"The reading order has more than {limit} items to order; the order is approximate (by rows, then along the row).")
        {
            PageIndex = pageIndex,
            LimitName = MaxGraphItemsName,
            LimitValue = limit,
        };

    /// <summary>
    ///     Maps an issue of the structure tree.
    /// </summary>
    /// <remarks>
    ///     The limits of the tree reader become <see cref="PdfExtractionIssueKind.LimitReached"/> warnings that name
    ///     the option; the sharing and cycles the reader tolerates become information; every other defect is a
    ///     <see cref="PdfExtractionIssueKind.StructureDefect"/> warning.
    /// </remarks>
    /// <param name="issue">The structure issue.</param>
    /// <param name="options">The options the tree was read with, which hold the limit values.</param>
    /// <param name="pageIndex">The zero-based index of the page the issue is attributed to, or null for the document.</param>
    /// <returns>The extraction issue.</returns>
    internal static PdfExtractionIssue FromStructure(PdfStructureIssue issue, PdfStructureReadOptions options, int? pageIndex)
    {
        var (kind, severity, limitName, limitValue) = issue.Kind switch
        {
            PdfStructureIssueKind.NodeLimitReached =>
                (PdfExtractionIssueKind.LimitReached, PdfExtractionIssueSeverity.Warning, nameof(PdfStructureReadOptions.MaxNodes), (long?)options.MaxNodes),
            PdfStructureIssueKind.DepthExceeded =>
                (PdfExtractionIssueKind.LimitReached, PdfExtractionIssueSeverity.Warning, nameof(PdfStructureReadOptions.MaxDepth), (long?)options.MaxDepth),
            PdfStructureIssueKind.SharedElement or PdfStructureIssueKind.CyclicElement =>
                (PdfExtractionIssueKind.StructureDefect, PdfExtractionIssueSeverity.Information, null, null),
            _ => (PdfExtractionIssueKind.StructureDefect, PdfExtractionIssueSeverity.Warning, null, (long?)null),
        };

        return new PdfExtractionIssue(kind, severity, issue.Message)
        {
            PageIndex = pageIndex,
            ObjectId = issue.ObjectId,
            LimitName = limitName,
            LimitValue = limitValue,
            Context = new ReadOnlyDictionary<string, string>(new Dictionary<string, string> { [SourceKey] = issue.Kind.ToString() }),
        };
    }

    /// <summary>
    ///     Combines the issues of the text pass with the issues only the image pass reported (the text pass can stop
    ///     early at its text limit), so that a defect the two passes both find is reported once.
    /// </summary>
    /// <param name="textIssues">The issues of the text pass.</param>
    /// <param name="imageIssues">The issues of the image pass.</param>
    /// <returns>The text issues followed by the image-pass issues the text pass did not report.</returns>
    internal static IReadOnlyList<PdfExtractionIssue> CombineImageIssues(
        IReadOnlyList<PdfExtractionIssue> textIssues,
        IReadOnlyList<PdfExtractionIssue> imageIssues)
    {
        if (imageIssues.Count == 0)
        {
            return textIssues;
        }

        // The text pass can stop early (at its text limit) while the image pass runs on, so an issue only the image pass
        // found is kept
        var combined = new List<PdfExtractionIssue>(textIssues);
        var reported = new HashSet<(PdfExtractionIssueKind, string?, object?, object?, object?, string?)>(textIssues.Select(IdentityOf));
        combined.AddRange(imageIssues.Where(issue => reported.Add(IdentityOf(issue))));

        return combined;
    }

    /// <summary>
    ///     Gets what makes two issues the same defect: a limit is identified by its name, any other issue by its kind,
    ///     message, location, font, and object.
    /// </summary>
    /// <param name="issue">The issue.</param>
    /// <returns>The identity.</returns>
    private static (PdfExtractionIssueKind, string?, object?, object?, object?, string?) IdentityOf(PdfExtractionIssue issue)
    {
        if (issue.Kind == PdfExtractionIssueKind.LimitReached)
        {
            return (issue.Kind, null, null, null, null, issue.LimitName);
        }

        // The location is a structure of a scope and an index: its path and text give the same place the same key
        var place = issue.Location is { } location ? $"{location}/{string.Join(',', location.GetPath())}" : null;
        return (issue.Kind, issue.Message, place, issue.FontResourceName, issue.ObjectId, null);
    }

    /// <summary>
    ///     Counts the letters that have no Unicode text, and creates one issue per font that has some.
    /// </summary>
    /// <remarks>
    ///     A letter is unmapped when <see cref="PdfLetter.HasUnicode"/> is false and no applied replacement text
    ///     supplies its text (<paramref name="applyActualText"/> and an <see cref="PdfLetter.ActualTextSpan"/>), the
    ///     rule the text extractor uses. The issues are in the order the fonts first occur and use
    ///     <see cref="PdfDocumentFont.GetUnmappedReason"/> for their message.
    /// </remarks>
    /// <param name="letters">The letters.</param>
    /// <param name="applyActualText">Whether replacement text is applied.</param>
    /// <param name="pageIndex">The zero-based index of the page.</param>
    /// <returns>The number of unmapped letters, and one <see cref="PdfExtractionIssueKind.UnmappedGlyphs"/> warning per font.</returns>
    internal static (int Count, IReadOnlyList<PdfExtractionIssue> Issues) Unmapped(IReadOnlyList<PdfLetter> letters, bool applyActualText, int pageIndex)
    {
        var count = 0;
        var tallies = new List<(PdfLetter First, int Count)>();
        var byFont = new Dictionary<PdfDocumentFont, int>(ReferenceEqualityComparer.Instance);
        foreach (var letter in letters)
        {
            if (letter.HasUnicode || (applyActualText && letter.ActualTextSpan is not null))
            {
                continue;
            }

            count++;
            if (byFont.TryGetValue(letter.Font, out var slot))
            {
                tallies[slot] = (tallies[slot].First, tallies[slot].Count + 1);
            }
            else
            {
                byFont[letter.Font] = tallies.Count;
                tallies.Add((letter, 1));
            }
        }

        return (count, [.. tallies.Select(tally => Summarize(tally.First, tally.Count, pageIndex))]);
    }

    /// <summary>
    ///     Creates the unmapped-glyph issue of one font.
    /// </summary>
    /// <param name="first">The first unmapped letter of the font.</param>
    /// <param name="count">The number of unmapped letters of the font.</param>
    /// <param name="pageIndex">The zero-based index of the page.</param>
    /// <returns>The issue.</returns>
    private static PdfExtractionIssue Summarize(PdfLetter first, int count, int pageIndex)
    {
        var name = first.Font.BaseFontName.Length == 0 ? null : first.Font.BaseFontName;
        var glyphs = count == 1 ? "1 glyph had" : $"{count} glyphs had";
        return new PdfExtractionIssue(
            PdfExtractionIssueKind.UnmappedGlyphs,
            PdfExtractionIssueSeverity.Warning,
            $"font{(name is null ? string.Empty : $" ({name})")}: {glyphs} no Unicode mapping ({first.Font.GetUnmappedReason()})")
        {
            PageIndex = pageIndex,
            Location = first.Location,
            FontName = name,
            Count = count,
        };
    }
}
