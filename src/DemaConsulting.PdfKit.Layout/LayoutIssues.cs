using System.Collections.ObjectModel;
using System.Globalization;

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
    ///     The single flags of <see cref="PdfHiddenReason"/>, in order, that the tallies iterate.
    /// </summary>
    private static readonly PdfHiddenReason[] SingleReasons =
    [
        PdfHiddenReason.InvisibleRenderMode,
        PdfHiddenReason.Transparent,
        PdfHiddenReason.ClippedOut,
        PdfHiddenReason.OutsideCropBox,
        PdfHiddenReason.OptionalContentHidden,
        PdfHiddenReason.ZeroSize,
        PdfHiddenReason.SameColorAsBackground,
        PdfHiddenReason.Occluded,
        PdfHiddenReason.SoftMasked,
        PdfHiddenReason.BelowMinimumSize,
    ];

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
    ///     Creates the issue that says geometric region detection hit a limit of its own.
    /// </summary>
    /// <param name="limitName">The name of the limit: an option name, or the name of an internal limit.</param>
    /// <param name="limit">The value of the limit.</param>
    /// <param name="pageIndex">The zero-based index of the page.</param>
    /// <returns>A <see cref="PdfExtractionIssueKind.LimitReached"/> issue of severity information.</returns>
    internal static PdfExtractionIssue RegionLimit(string limitName, int limit, int pageIndex) =>
        new(
            PdfExtractionIssueKind.LimitReached,
            PdfExtractionIssueSeverity.Information,
            $"Geometric region detection reached its limit {limitName} ({limit}); the tables of the page may be incomplete.")
        {
            PageIndex = pageIndex,
            LimitName = limitName,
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
            _ => (PdfExtractionIssueKind.StructureDefect, PdfExtractionIssueSeverity.Warning, null, null),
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
    ///     Counts the hidden letters and, per single reason, how many letters have it (a letter counts once per reason).
    /// </summary>
    /// <param name="letters">The letters.</param>
    /// <returns>The number of hidden letters, and the non-zero count per single <see cref="PdfHiddenReason"/>.</returns>
    internal static (int Count, IReadOnlyDictionary<PdfHiddenReason, int> Reasons) CountHidden(IReadOnlyList<PdfLetter> letters)
    {
        var count = 0;
        var tallies = new Dictionary<PdfHiddenReason, int>();
        foreach (var reasons in letters.Select(letter => letter.HiddenReasons))
        {
            if (reasons == PdfHiddenReason.None)
            {
                continue;
            }

            count++;
            foreach (var reason in SingleReasons.Where(reason => (reasons & reason) != 0))
            {
                tallies[reason] = tallies.GetValueOrDefault(reason) + 1;
            }
        }

        return (count, new ReadOnlyDictionary<PdfHiddenReason, int>(tallies));
    }

    /// <summary>
    ///     Creates the issue that summarizes the hidden letters of a page the layout counted itself (the letters of
    ///     <see cref="PdfLayoutAnalyzer.AnalyzeLetters(PdfPage, IReadOnlyList{PdfLetter}, IReadOnlyList{PdfPageImage}, PdfLayoutOptions)"/>),
    ///     worded as the one PdfKitCore's text extraction creates.
    /// </summary>
    /// <remarks>
    ///     The wording says the page "likely" has an OCR text layer when the letters hidden by the invisible render mode
    ///     are at least half of the letters seen: a documented heuristic, since the text layer of a scanned page is
    ///     hidden by that rendering mode while ordinary pages rarely hide most of their text that way.
    /// </remarks>
    /// <param name="pageIndex">The zero-based index of the page.</param>
    /// <param name="count">The number of hidden letters; at least 1.</param>
    /// <param name="reasons">The number of hidden letters per single reason.</param>
    /// <param name="lettersSeen">The number of letters classified, hidden or not.</param>
    /// <param name="excluded">Whether the hidden letters were left out of the layout.</param>
    /// <returns>A <see cref="PdfExtractionIssueKind.HiddenText"/> warning with <see cref="PdfExtractionIssue.Count"/>.</returns>
    internal static PdfExtractionIssue HiddenText(
        int pageIndex,
        int count,
        IReadOnlyDictionary<PdfHiddenReason, int> reasons,
        int lettersSeen,
        bool excluded)
    {
        var invisible = reasons.GetValueOrDefault(PdfHiddenReason.InvisibleRenderMode);
        var isTextLayer = PageContentClassifier.IsOcrTextLayer(invisible, lettersSeen);
        var characters = $"{count.ToString(CultureInfo.InvariantCulture)} {(isTextLayer ? "invisible" : "hidden")} character{(count == 1 ? string.Empty : "s")}";
        var message = isTextLayer
            ? $"page {pageIndex + 1} contains {characters} (likely an OCR text layer)"
            : $"page {pageIndex + 1} contains {characters} ({string.Join(", ", reasons.OrderBy(entry => entry.Key).Select(entry => $"{DescribeReason(entry.Key)}: {entry.Value}"))})";
        if (excluded)
        {
            message += "; they were excluded";
        }

        // One context entry per reason, plus whether the letters were kept
        var context = new Dictionary<string, string> { ["handling"] = excluded ? nameof(PdfHiddenTextHandling.Exclude) : nameof(PdfHiddenTextHandling.Mark) };
        foreach (var (reason, number) in reasons)
        {
            context[reason.ToString()] = number.ToString(CultureInfo.InvariantCulture);
        }

        return new PdfExtractionIssue(PdfExtractionIssueKind.HiddenText, PdfExtractionIssueSeverity.Warning, message)
        {
            PageIndex = pageIndex,
            Count = count,
            Context = new ReadOnlyDictionary<string, string>(context),
        };
    }

    /// <summary>
    ///     Describes one hidden-text reason for a message.
    /// </summary>
    /// <param name="reason">A single reason.</param>
    /// <returns>The description.</returns>
    private static string DescribeReason(PdfHiddenReason reason) => reason switch
    {
        PdfHiddenReason.InvisibleRenderMode => "invisible render mode",
        PdfHiddenReason.Transparent => "transparent",
        PdfHiddenReason.ClippedOut => "clipped out",
        PdfHiddenReason.OutsideCropBox => "outside the crop box",
        PdfHiddenReason.OptionalContentHidden => "in hidden optional content",
        PdfHiddenReason.ZeroSize => "zero size",
        PdfHiddenReason.SameColorAsBackground => "same color as the background",
        PdfHiddenReason.Occluded => "covered by later content",
        PdfHiddenReason.SoftMasked => "soft masked",
        PdfHiddenReason.BelowMinimumSize => "below the minimum size",
        _ => reason.ToString(),
    };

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
    internal static (int Count, IReadOnlyList<PdfExtractionIssue> Issues) Unmapped(IReadOnlyList<PdfLetter> letters, bool applyActualText, int pageIndex) =>
        TallyByFont(
            letters,
            letter => !(letter.HasUnicode || (applyActualText && letter.ActualTextSpan is not null)),
            (first, count) => Summarize(first, count, pageIndex));

    /// <summary>
    ///     Counts the letters whose text is a private use character, and creates one issue per font that has some.
    /// </summary>
    /// <remarks>
    ///     A letter counts when <see cref="PdfLetter.IsPrivateUse"/> is true and no applied replacement text supplies
    ///     its text (<paramref name="applyActualText"/> and an <see cref="PdfLetter.ActualTextSpan"/>), the rule of the
    ///     text extractor. The issues are in the order the fonts first occur and have the kind
    ///     <see cref="PdfExtractionIssueKind.PrivateUseCharacters"/> with severity information.
    /// </remarks>
    /// <param name="letters">The letters.</param>
    /// <param name="applyActualText">Whether replacement text is applied.</param>
    /// <param name="pageIndex">The zero-based index of the page.</param>
    /// <returns>The number of such letters, and one issue per font.</returns>
    internal static (int Count, IReadOnlyList<PdfExtractionIssue> Issues) PrivateUse(IReadOnlyList<PdfLetter> letters, bool applyActualText, int pageIndex) =>
        TallyByFont(
            letters,
            letter => !(applyActualText && letter.ActualTextSpan is not null) && letter.IsPrivateUse,
            (first, count) => SummarizePrivateUse(first, count, pageIndex));

    /// <summary>
    ///     Counts the letters a test selects and creates one issue per font that has some, in the order the fonts first
    ///     occur.
    /// </summary>
    /// <param name="letters">The letters.</param>
    /// <param name="counts">Decides whether a letter is counted.</param>
    /// <param name="summarize">Creates the issue of a font from its first counted letter and the number counted.</param>
    /// <returns>The number of letters counted, and the issues.</returns>
    private static (int Count, IReadOnlyList<PdfExtractionIssue> Issues) TallyByFont(
        IReadOnlyList<PdfLetter> letters,
        Func<PdfLetter, bool> counts,
        Func<PdfLetter, int, PdfExtractionIssue> summarize)
    {
        var count = 0;
        var tallies = new List<(PdfLetter First, int Count)>();
        var byFont = new Dictionary<PdfDocumentFont, int>(ReferenceEqualityComparer.Instance);
        foreach (var letter in letters.Where(counts))
        {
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

        return (count, [.. tallies.Select(tally => summarize(tally.First, tally.Count))]);
    }

    /// <summary>
    ///     Creates the private-use issue of one font.
    /// </summary>
    /// <param name="first">The first such letter of the font.</param>
    /// <param name="count">The number of such letters of the font.</param>
    /// <param name="pageIndex">The zero-based index of the page.</param>
    /// <returns>The issue.</returns>
    private static PdfExtractionIssue SummarizePrivateUse(PdfLetter first, int count, int pageIndex)
    {
        var name = first.Font.BaseFontName.Length == 0 ? null : first.Font.BaseFontName;
        var glyphs = count == 1 ? "1 glyph maps" : $"{count} glyphs map";
        return new PdfExtractionIssue(
            PdfExtractionIssueKind.PrivateUseCharacters,
            PdfExtractionIssueSeverity.Information,
            $"font{(name is null ? string.Empty : $" ({name})")}: {glyphs} to private use characters, which have no standard meaning")
        {
            PageIndex = pageIndex,
            Location = first.Location,
            FontName = name,
            Count = count,
        };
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
