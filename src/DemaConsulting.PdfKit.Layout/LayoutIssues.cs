using System.Collections.ObjectModel;
using System.Globalization;

namespace DemaConsulting.PdfKit.Layout;

/// <summary>
///     Builds the <see cref="PdfIssue"/> values the layout analysis reports itself: the layout's own limits
///     and the unmapped glyphs of letters it did not extract, and combines them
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
    ///     The name of the option that limits the letters of a page.
    /// </summary>
    internal const string MaxLettersName = "MaxLetters";

    /// <summary>
    ///     The name of the option that limits the items of the reading order graph.
    /// </summary>
    internal const string MaxGraphItemsName = "MaxGraphItems";

    /// <summary>
    ///     The single flags of <see cref="PdfHiddenReasons"/>, in order, that the tallies iterate.
    /// </summary>
    private static readonly PdfHiddenReasons[] SingleReasons =
    [
        PdfHiddenReasons.InvisibleRenderMode,
        PdfHiddenReasons.Transparent,
        PdfHiddenReasons.ClippedOut,
        PdfHiddenReasons.OutsideCropBox,
        PdfHiddenReasons.OptionalContentHidden,
        PdfHiddenReasons.ZeroSize,
        PdfHiddenReasons.SameColorAsBackground,
        PdfHiddenReasons.Occluded,
        PdfHiddenReasons.SoftMasked,
        PdfHiddenReasons.BelowMinimumSize,
        PdfHiddenReasons.LowContrast,
        PdfHiddenReasons.GlyphDrawsNothing,
        PdfHiddenReasons.BlendModeUnevaluated,
        PdfHiddenReasons.BackdropUnknown,
    ];

    /// <summary>
    ///     Creates the issue that says a page had more letters than the letter limit.
    /// </summary>
    /// <param name="limit">The letter limit.</param>
    /// <param name="pageIndex">The zero-based index of the page.</param>
    /// <returns>A <see cref="PdfIssueKind.LimitReached"/> error.</returns>
    internal static PdfIssue LetterLimit(int limit, int pageIndex) =>
        new(
            PdfIssueKind.LimitReached,
            PdfIssueSeverity.Error,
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
    /// <returns>A <see cref="PdfIssueKind.LimitReached"/> issue of severity information.</returns>
    internal static PdfIssue GraphLimit(int limit, int pageIndex) =>
        new(
            PdfIssueKind.LimitReached,
            PdfIssueSeverity.Information,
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
    /// <returns>A <see cref="PdfIssueKind.LimitReached"/> issue of severity information.</returns>
    internal static PdfIssue RegionLimit(string limitName, int limit, int pageIndex) =>
        new(
            PdfIssueKind.LimitReached,
            PdfIssueSeverity.Information,
            $"Geometric region detection reached its limit {limitName} ({limit}); the tables of the page may be incomplete.")
        {
            PageIndex = pageIndex,
            LimitName = limitName,
            LimitValue = limit,
        };

    /// <summary>
    ///     Combines the issues of the text pass with the issues only the image pass reported (the text pass can stop
    ///     early at its text limit), so that a defect the two passes both find is reported once.
    /// </summary>
    /// <param name="textIssues">The issues of the text pass.</param>
    /// <param name="imageIssues">The issues of the image pass.</param>
    /// <returns>The text issues followed by the image-pass issues the text pass did not report.</returns>
    internal static IReadOnlyList<PdfIssue> CombineImageIssues(
        IReadOnlyList<PdfIssue> textIssues,
        IReadOnlyList<PdfIssue> imageIssues)
    {
        if (imageIssues.Count == 0)
        {
            return textIssues;
        }

        // The text pass can stop early (at its text limit) while the image pass runs on, so an issue only the image pass
        // found is kept
        var combined = new List<PdfIssue>(textIssues);
        var reported = new HashSet<(PdfIssueKind, string?, object?, object?, object?, string?)>(textIssues.Select(IdentityOf));
        combined.AddRange(imageIssues.Where(issue => reported.Add(IdentityOf(issue))));

        return combined;
    }

    /// <summary>
    ///     Gets what makes two issues the same defect: a limit is identified by its name, any other issue by its kind,
    ///     message, location, font, and object.
    /// </summary>
    /// <param name="issue">The issue.</param>
    /// <returns>The identity.</returns>
    private static (PdfIssueKind, string?, object?, object?, object?, string?) IdentityOf(PdfIssue issue)
    {
        if (issue.Kind == PdfIssueKind.LimitReached)
        {
            return (issue.Kind, null, null, null, null, issue.LimitName);
        }

        // The location is a structure of a scope and an index: its path and text give the same place the same key
        var place = issue.Location is { } location ? $"{location}/{string.Join(',', location.GetPath())}" : null;
        return (issue.Kind, issue.Message, place, issue.FontResourceName, issue.ObjectId, null);
    }

    /// <summary>
    ///     Restricts the glyph diagnostics of a page to the letters the letter limit kept: the unmapped, private use,
    ///     and hidden counts and the issues that report them.
    /// </summary>
    /// <remarks>
    ///     The extraction counts over every letter of the page, but only the first letters up to the limit are
    ///     analyzed, so the counts and the issues about glyphs beyond the limit would describe content the page result
    ///     does not hold (and the hidden count would feed the content kind from letters never analyzed). The unmapped,
    ///     private use, and hidden-text diagnostics are therefore counted again over the kept letters, and every other
    ///     issue is kept. With <see cref="PdfHiddenTextHandling.Exclude"/> the hidden letters are not among the letters
    ///     at all (the extraction dropped them, as <see cref="PdfTextStatistics.HiddenGlyphCount"/> says), so their
    ///     count and issue stay as the extraction made them.
    /// </remarks>
    /// <param name="kept">The letters that were kept.</param>
    /// <param name="issues">The issues of the page's extraction.</param>
    /// <param name="hidden">The hidden count and reasons the extraction found.</param>
    /// <param name="settings">The settings of the analysis.</param>
    /// <param name="pageIndex">The zero-based index of the page.</param>
    /// <returns>The counts and the issues over the kept letters.</returns>
    internal static (int Unmapped, int PrivateUse, HiddenTally Hidden, IReadOnlyList<PdfIssue> Issues) Retain(
        IReadOnlyList<PdfLetter> kept,
        IReadOnlyList<PdfIssue> issues,
        HiddenTally hidden,
        LayoutSettings settings,
        int pageIndex)
    {
        var excluded = settings.HiddenText == PdfHiddenTextHandling.Exclude;
        var (unmapped, unmappedIssues) = Unmapped(kept, settings.Words.ApplyActualText, pageIndex);
        var (privateUse, privateUseIssues) = PrivateUse(kept, settings.Words.ApplyActualText, pageIndex);
        var recounted = CountHidden(kept);

        // Letters excluded as hidden are not among the kept ones, so their count stays; undetermined letters are
        // never excluded, so they are counted again over the kept letters
        var retainedHidden = excluded
            ? hidden with { Undetermined = recounted.Undetermined, UndeterminedReasons = recounted.UndeterminedReasons }
            : recounted;

        // Every other issue stays; the glyph issues are rebuilt from the kept letters
        var retained = new List<PdfIssue>(issues.Where(issue =>
            issue.Kind is not (PdfIssueKind.UnmappedGlyphs or PdfIssueKind.PrivateUseCharacters)
            && (excluded || issue.Kind != PdfIssueKind.HiddenText)));
        retained.AddRange(unmappedIssues);
        retained.AddRange(privateUseIssues);
        if (!excluded && settings.HiddenText != PdfHiddenTextHandling.Include && retainedHidden.Count > 0)
        {
            retained.Add(HiddenText(pageIndex, retainedHidden.Count, retainedHidden.Reasons, kept.Count, false));
        }

        return (unmapped, privateUse, retainedHidden, retained);
    }

    /// <summary>
    ///     Counts the hidden letters (those with a definite reason) and the letters whose visibility is undetermined
    ///     (no definite reason, at least one undetermined one) and, per single reason, how many letters of each kind
    ///     have it (a letter counts once per reason; a hidden letter's reasons include its undetermined flags).
    /// </summary>
    /// <param name="letters">The letters.</param>
    /// <returns>The tallies.</returns>
    internal static HiddenTally CountHidden(IReadOnlyList<PdfLetter> letters)
    {
        var count = 0;
        var undetermined = 0;
        var tallies = new Dictionary<PdfHiddenReasons, int>();
        var undeterminedTallies = new Dictionary<PdfHiddenReasons, int>();
        foreach (var reasons in letters.Select(letter => letter.HiddenReasons))
        {
            if (reasons == PdfHiddenReasons.None)
            {
                continue;
            }

            var isHidden = (reasons & PdfHiddenReasons.Definite) != 0;
            var target = isHidden ? tallies : undeterminedTallies;
            if (isHidden)
            {
                count++;
            }
            else
            {
                undetermined++;
            }

            foreach (var reason in SingleReasons.Where(reason => (reasons & reason) != 0))
            {
                target[reason] = target.GetValueOrDefault(reason) + 1;
            }
        }

        return new HiddenTally(
            count,
            new ReadOnlyDictionary<PdfHiddenReasons, int>(tallies),
            undetermined,
            new ReadOnlyDictionary<PdfHiddenReasons, int>(undeterminedTallies));
    }

    /// <summary>
    ///     The glyph tallies of a page that concern visibility.
    /// </summary>
    /// <param name="Count">The number of hidden letters (with a definite reason).</param>
    /// <param name="Reasons">The count per single reason over the hidden letters.</param>
    /// <param name="Undetermined">The number of letters whose visibility is undetermined.</param>
    /// <param name="UndeterminedReasons">The count per single reason over those letters.</param>
    internal sealed record HiddenTally(
        int Count,
        IReadOnlyDictionary<PdfHiddenReasons, int> Reasons,
        int Undetermined,
        IReadOnlyDictionary<PdfHiddenReasons, int> UndeterminedReasons)
    {
        /// <summary>
        ///     Gets the tallies of a statistics value.
        /// </summary>
        /// <param name="statistics">The statistics.</param>
        /// <returns>The tallies.</returns>
        internal static HiddenTally From(PdfTextStatistics statistics) =>
            new(statistics.HiddenGlyphCount, statistics.HiddenGlyphReasonCounts, statistics.UndeterminedGlyphCount, statistics.UndeterminedGlyphReasonCounts);

        /// <summary>
        ///     Applies the tallies to statistics.
        /// </summary>
        /// <param name="statistics">The statistics.</param>
        /// <returns>The statistics with the visibility tallies replaced.</returns>
        internal PdfTextStatistics ApplyTo(PdfTextStatistics statistics) =>
            statistics with
            {
                HiddenGlyphCount = Count,
                HiddenGlyphReasonCounts = Reasons,
                UndeterminedGlyphCount = Undetermined,
                UndeterminedGlyphReasonCounts = UndeterminedReasons,
            };
    }

    /// <summary>
    ///     Creates the issue that summarizes the hidden letters of a page the layout counted itself (the letters of
    ///     <see cref="PdfLayoutAnalyzer.AnalyzeLetters(PdfPage, IReadOnlyList{PdfLetter}, IReadOnlyList{PdfPageImage}, PdfLayoutOptions, CancellationToken)"/>),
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
    /// <returns>A <see cref="PdfIssueKind.HiddenText"/> warning with <see cref="PdfIssue.Count"/>.</returns>
    internal static PdfIssue HiddenText(
        int pageIndex,
        int count,
        IReadOnlyDictionary<PdfHiddenReasons, int> reasons,
        int lettersSeen,
        bool excluded)
    {
        var invisible = reasons.GetValueOrDefault(PdfHiddenReasons.InvisibleRenderMode);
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

        return new PdfIssue(PdfIssueKind.HiddenText, PdfIssueSeverity.Warning, message)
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
    private static string DescribeReason(PdfHiddenReasons reason) => reason switch
    {
        PdfHiddenReasons.InvisibleRenderMode => "invisible render mode",
        PdfHiddenReasons.Transparent => "transparent",
        PdfHiddenReasons.ClippedOut => "clipped out",
        PdfHiddenReasons.OutsideCropBox => "outside the crop box",
        PdfHiddenReasons.OptionalContentHidden => "in hidden optional content",
        PdfHiddenReasons.ZeroSize => "zero size",
        PdfHiddenReasons.SameColorAsBackground => "same color as the background",
        PdfHiddenReasons.Occluded => "covered by later content",
        PdfHiddenReasons.SoftMasked => "soft masked",
        PdfHiddenReasons.BelowMinimumSize => "below the minimum size",
        PdfHiddenReasons.LowContrast => "low contrast with the background",
        PdfHiddenReasons.GlyphDrawsNothing => "glyph draws nothing",
        PdfHiddenReasons.BlendModeUnevaluated => "blend mode not evaluated",
        PdfHiddenReasons.BackdropUnknown => "backdrop not known",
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
    /// <returns>The number of unmapped letters, and one <see cref="PdfIssueKind.UnmappedGlyphs"/> warning per font.</returns>
    internal static (int Count, IReadOnlyList<PdfIssue> Issues) Unmapped(IReadOnlyList<PdfLetter> letters, bool applyActualText, int pageIndex) =>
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
    ///     <see cref="PdfIssueKind.PrivateUseCharacters"/> with severity information.
    /// </remarks>
    /// <param name="letters">The letters.</param>
    /// <param name="applyActualText">Whether replacement text is applied.</param>
    /// <param name="pageIndex">The zero-based index of the page.</param>
    /// <returns>The number of such letters, and one issue per font.</returns>
    internal static (int Count, IReadOnlyList<PdfIssue> Issues) PrivateUse(IReadOnlyList<PdfLetter> letters, bool applyActualText, int pageIndex) =>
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
    private static (int Count, IReadOnlyList<PdfIssue> Issues) TallyByFont(
        IReadOnlyList<PdfLetter> letters,
        Func<PdfLetter, bool> counts,
        Func<PdfLetter, int, PdfIssue> summarize)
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
    private static PdfIssue SummarizePrivateUse(PdfLetter first, int count, int pageIndex)
    {
        var name = first.Font.BaseFontName.Length == 0 ? null : first.Font.BaseFontName;
        var glyphs = count == 1 ? "1 glyph maps" : $"{count} glyphs map";
        return new PdfIssue(
            PdfIssueKind.PrivateUseCharacters,
            PdfIssueSeverity.Information,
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
    private static PdfIssue Summarize(PdfLetter first, int count, int pageIndex)
    {
        var name = first.Font.BaseFontName.Length == 0 ? null : first.Font.BaseFontName;
        var glyphs = count == 1 ? "1 glyph had" : $"{count} glyphs had";
        return new PdfIssue(
            PdfIssueKind.UnmappedGlyphs,
            PdfIssueSeverity.Warning,
            $"font{(name is null ? string.Empty : $" ({name})")}: {glyphs} no Unicode mapping ({first.Font.GetUnmappedReason()})")
        {
            PageIndex = pageIndex,
            Location = first.Location,
            FontName = name,
            Count = count,
        };
    }
}
