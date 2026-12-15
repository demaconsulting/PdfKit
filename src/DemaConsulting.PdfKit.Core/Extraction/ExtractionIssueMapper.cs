using System.Collections.ObjectModel;
using DemaConsulting.PdfKit.Objects;

namespace DemaConsulting.PdfKit;

/// <summary>
///     Turns the defects the content interpreter reports into <see cref="PdfIssue"/> values, and builds the
///     issues the extractors create themselves (font defects, unmapped glyphs, limits), so that the text extractor and
///     the image extractor describe the same defect in the same way.
/// </summary>
/// <remarks>
///     Keeping the mapping in one place makes the grouping of <see cref="PdfContentIssueKind"/> into
///     <see cref="PdfIssueKind"/> reviewable as one table (see the design of the text extractor) and
///     guarantees that the image pass of a page does not describe a defect differently from the text pass. All
///     members are stateless and thread-safe.
/// </remarks>
internal static class ExtractionIssueMapper
{
    /// <summary>
    ///     The context key that names the original kind of a content or structure issue.
    /// </summary>
    internal const string SourceKey = "source";

    /// <summary>
    ///     Maps an issue reported by the content interpreter.
    /// </summary>
    /// <remarks>
    ///     The "font has defects" summary the interpreter reports once per font load (an issue that carries
    ///     <see cref="PdfContentIssue.Font"/>) names only the first warning and is not reported again by the
    ///     interpreter on later pages, so extractors report every warning of the font themselves (see
    ///     <see cref="FromFontIssue"/>) and this method returns null for the summary.
    /// </remarks>
    /// <param name="issue">The interpreter's issue.</param>
    /// <param name="pageIndex">The zero-based index of the page that was run.</param>
    /// <returns>The extraction issue, or null for the interpreter's font summary.</returns>
    internal static PdfIssue? FromContent(PdfContentIssue issue, int pageIndex)
    {
        // The font summary is replaced by one issue per font warning
        if (issue.Font is not null)
        {
            return null;
        }

        // Group the fine-grained kinds by what the consumer can do about them
        var (kind, severity) = issue.Kind switch
        {
            PdfContentIssueKind.SyntaxError or PdfContentIssueKind.UnexpectedToken or PdfContentIssueKind.OperandsWithoutOperator
                or PdfContentIssueKind.TooManyOperands or PdfContentIssueKind.OperatorTooLong or PdfContentIssueKind.InlineImageEndNotFound =>
                (PdfIssueKind.ContentSyntax, PdfIssueSeverity.Warning),
            PdfContentIssueKind.UnknownOperator or PdfContentIssueKind.OperandMismatch or PdfContentIssueKind.OperatorOutOfContext
                or PdfContentIssueKind.UnbalancedRestore or PdfContentIssueKind.StateDepthExceeded or PdfContentIssueKind.UnbalancedMarkedContent =>
                (PdfIssueKind.ContentOperation, PdfIssueSeverity.Warning),
            PdfContentIssueKind.MissingResource => (PdfIssueKind.MissingResource, PdfIssueSeverity.Warning),
            PdfContentIssueKind.FontError when issue.LimitName is not null => (PdfIssueKind.UnreadableStream, PdfIssueSeverity.Warning),
            PdfContentIssueKind.FontError => (PdfIssueKind.FontDefect, PdfIssueSeverity.Warning),
            PdfContentIssueKind.RecursiveForm or PdfContentIssueKind.RecursionDepthExceeded =>
                (PdfIssueKind.RecursiveContent, PdfIssueSeverity.Warning),
            PdfContentIssueKind.OperationLimitReached => (PdfIssueKind.LimitReached, PdfIssueSeverity.Error),
            PdfContentIssueKind.UnreadableContent => (PdfIssueKind.UnreadableStream, PdfIssueSeverity.Error),
            PdfContentIssueKind.IssueLimitReached => (PdfIssueKind.IssueLimitReached, PdfIssueSeverity.Warning),
            _ => (PdfIssueKind.Other, PdfIssueSeverity.Warning),
        };

        return new PdfIssue(kind, severity, issue.Message)
        {
            Code = issue.Code,
            PageIndex = pageIndex,
            Location = issue.Location,
            ObjectId = issue.Location?.Scope.ObjectId,
            FontResourceName = issue.FontResourceName,
            LimitName = issue.LimitName,
            LimitValue = issue.LimitValue,
            Context = issue.ResourceCategory is not null && issue.ResourceName is not null
                ? CreateContext((SourceKey, issue.Kind.ToString()), ("resourceCategory", issue.ResourceCategory), ("resourceName", issue.ResourceName.Value))
                : CreateContext(SourceKey, issue.Kind.ToString()),
        };
    }

    /// <summary>
    ///     Creates the issue for a defect of the structure tree.
    /// </summary>
    /// <remarks>
    ///     The limits of the tree reader become <see cref="PdfIssueKind.LimitReached"/> warnings that name the option
    ///     (and carry its value); the sharing and cycles the reader tolerates become information; every other defect is a
    ///     <see cref="PdfIssueKind.StructureDefect"/> warning. Each kind has its own code; the name of the kind is
    ///     the context entry <see cref="SourceKey"/>.
    /// </remarks>
    /// <param name="kind">The kind of defect.</param>
    /// <param name="objectId">The object concerned, or null.</param>
    /// <param name="message">The description.</param>
    /// <param name="options">The options the tree is read with, which hold the limit values.</param>
    /// <returns>The issue; its page index is null, because the tree belongs to the document.</returns>
    internal static PdfIssue FromStructure(StructureIssueKind kind, PdfObjectId? objectId, string message, PdfStructureReadOptions options)
    {
        var (issueKind, severity, code, limitName, limitValue) = kind switch
        {
            StructureIssueKind.NodeLimitReached =>
                (PdfIssueKind.LimitReached, PdfIssueSeverity.Warning, PdfErrorCodes.LimitExceeded, nameof(PdfStructureReadOptions.MaxNodes), (long?)options.MaxNodes),
            StructureIssueKind.DepthExceeded =>
                (PdfIssueKind.LimitReached, PdfIssueSeverity.Warning, PdfErrorCodes.LimitExceeded, nameof(PdfStructureReadOptions.MaxDepth), (long?)options.MaxDepth),
            StructureIssueKind.SharedElement =>
                (PdfIssueKind.StructureDefect, PdfIssueSeverity.Information, PdfErrorCodes.StructureSharedElement, null, null),
            StructureIssueKind.CyclicElement =>
                (PdfIssueKind.StructureDefect, PdfIssueSeverity.Information, PdfErrorCodes.StructureCyclicElement, null, null),
            StructureIssueKind.InvalidKid =>
                (PdfIssueKind.StructureDefect, PdfIssueSeverity.Warning, PdfErrorCodes.StructureInvalidKid, null, null),
            StructureIssueKind.MissingType =>
                (PdfIssueKind.StructureDefect, PdfIssueSeverity.Warning, PdfErrorCodes.StructureMissingType, null, null),
            StructureIssueKind.RoleMapCycle =>
                (PdfIssueKind.StructureDefect, PdfIssueSeverity.Warning, PdfErrorCodes.StructureRoleMapCycle, null, null),
            StructureIssueKind.MissingPage =>
                (PdfIssueKind.StructureDefect, PdfIssueSeverity.Warning, PdfErrorCodes.StructureMissingPage, null, null),
            StructureIssueKind.InvalidAttribute =>
                (PdfIssueKind.StructureDefect, PdfIssueSeverity.Warning, PdfErrorCodes.StructureInvalidAttribute, null, null),
            StructureIssueKind.UnresolvedObject =>
                (PdfIssueKind.StructureDefect, PdfIssueSeverity.Warning, PdfErrorCodes.StructureUnresolvedObject, null, null),
            _ => (PdfIssueKind.StructureDefect, PdfIssueSeverity.Warning, PdfErrorCodes.StructureDefect, null, null),
        };

        return new PdfIssue(issueKind, severity, message)
        {
            Code = code,
            ObjectId = objectId,
            LimitName = limitName,
            LimitValue = limitValue,
            Context = CreateContext(SourceKey, kind.ToString()),
        };
    }

    /// <summary>
    ///     Creates the issue for one warning of a font.
    /// </summary>
    /// <param name="font">The font.</param>
    /// <param name="resourceName">The font's resource name, or null when unknown.</param>
    /// <param name="issue">The font's issue, one of <see cref="PdfDocumentFont.Issues"/>.</param>
    /// <param name="pageIndex">The zero-based index of the page.</param>
    /// <param name="location">Where the font was first selected or used on the page, or null.</param>
    /// <returns>A <see cref="PdfIssueKind.FontDefect"/> warning.</returns>
    internal static PdfIssue FromFontIssue(
        PdfDocumentFont font,
        PdfName? resourceName,
        PdfIssue issue,
        int pageIndex,
        PdfContentLocation? location) =>
        new(issue.Kind, issue.Severity, $"{DescribeFont(font, resourceName)}: {issue.Message}")
        {
            Code = issue.Code,
            PageIndex = pageIndex,
            Location = location,
            FontResourceName = resourceName,
            FontName = GetFontName(font),
        };

    /// <summary>
    ///     Creates the issue that summarizes the glyphs of one font that have no Unicode text.
    /// </summary>
    /// <param name="font">The font.</param>
    /// <param name="resourceName">The font's resource name, or null when unknown.</param>
    /// <param name="count">The number of unmapped glyphs; at least 1.</param>
    /// <param name="pageIndex">The zero-based index of the page, or null for a document-level summary.</param>
    /// <param name="location">Where the first unmapped glyph was shown, or null.</param>
    /// <returns>An <see cref="PdfIssueKind.UnmappedGlyphs"/> warning with <see cref="PdfIssue.Count"/>.</returns>
    internal static PdfIssue CreateUnmappedGlyphs(
        PdfDocumentFont font,
        PdfName? resourceName,
        int count,
        int? pageIndex,
        PdfContentLocation? location)
    {
        var glyphs = count == 1 ? "1 glyph had" : $"{count} glyphs had";
        return new PdfIssue(
            PdfIssueKind.UnmappedGlyphs,
            PdfIssueSeverity.Warning,
            $"{DescribeFont(font, resourceName)}: {glyphs} no Unicode mapping ({font.GetUnmappedReason()})")
        {
            PageIndex = pageIndex,
            Location = location,
            FontResourceName = resourceName,
            FontName = GetFontName(font),
            Count = count,
        };
    }

    /// <summary>
    ///     Creates the issue that summarizes the glyphs of one font whose Unicode text is a private use character.
    /// </summary>
    /// <param name="font">The font.</param>
    /// <param name="resourceName">The font's resource name, or null when unknown.</param>
    /// <param name="count">The number of such glyphs; at least 1.</param>
    /// <param name="pageIndex">The zero-based index of the page.</param>
    /// <param name="location">Where the first such glyph was shown, or null.</param>
    /// <returns>A <see cref="PdfIssueKind.PrivateUseCharacters"/> information issue with <see cref="PdfIssue.Count"/>.</returns>
    internal static PdfIssue CreatePrivateUse(
        PdfDocumentFont font,
        PdfName? resourceName,
        int count,
        int? pageIndex,
        PdfContentLocation? location)
    {
        var glyphs = count == 1 ? "1 glyph maps" : $"{count} glyphs map";
        return new PdfIssue(
            PdfIssueKind.PrivateUseCharacters,
            PdfIssueSeverity.Information,
            $"{DescribeFont(font, resourceName)}: {glyphs} to private use characters, which have no standard meaning")
        {
            PageIndex = pageIndex,
            Location = location,
            FontResourceName = resourceName,
            FontName = GetFontName(font),
            Count = count,
        };
    }

    /// <summary>
    ///     Creates the issue that names a limit that was reached.
    /// </summary>
    /// <param name="message">The description.</param>
    /// <param name="limitName">The name of the option that configures the limit.</param>
    /// <param name="limitValue">The configured value.</param>
    /// <param name="pageIndex">The zero-based index of the page, or null for a document-level issue.</param>
    /// <param name="location">Where the limit was reached, or null.</param>
    /// <returns>A <see cref="PdfIssueKind.LimitReached"/> error.</returns>
    internal static PdfIssue CreateLimitReached(string message, string limitName, long limitValue, int? pageIndex, PdfContentLocation? location) =>
        new(PdfIssueKind.LimitReached, PdfIssueSeverity.Error, message)
        {
            PageIndex = pageIndex,
            Location = location,
            LimitName = limitName,
            LimitValue = limitValue,
        };

    /// <summary>
    ///     Creates the issue for a defect of the interactive form.
    /// </summary>
    /// <param name="message">The description.</param>
    /// <returns>A <see cref="PdfIssueKind.FormDefect"/> warning.</returns>
    internal static PdfIssue CreateFormDefect(string message) =>
        new(PdfIssueKind.FormDefect, PdfIssueSeverity.Warning, message);

    /// <summary>
    ///     Creates the issue for a defect of the embedded files.
    /// </summary>
    /// <param name="message">The description.</param>
    /// <returns>A <see cref="PdfIssueKind.EmbeddedFileDefect"/> warning.</returns>
    internal static PdfIssue CreateEmbeddedFileDefect(string message) =>
        new(PdfIssueKind.EmbeddedFileDefect, PdfIssueSeverity.Warning, message);

    /// <summary>
    ///     Creates the issue for a defect of document-level metadata (page labels, the language, or XMP).
    /// </summary>
    /// <param name="message">The description.</param>
    /// <returns>A <see cref="PdfIssueKind.MetadataDefect"/> warning.</returns>
    internal static PdfIssue CreateMetadataDefect(string message) =>
        new(PdfIssueKind.MetadataDefect, PdfIssueSeverity.Warning, message);

    /// <summary>
    ///     Creates the issue for a defect of an image's description.
    /// </summary>
    /// <param name="message">The description.</param>
    /// <returns>A <see cref="PdfIssueKind.ImageDefect"/> warning.</returns>
    internal static PdfIssue CreateImageDefect(string message) =>
        new(PdfIssueKind.ImageDefect, PdfIssueSeverity.Warning, message);

    /// <summary>
    ///     Creates the issue that summarizes the annotations of a page that were skipped when their appearance text was
    ///     extracted.
    /// </summary>
    /// <param name="pageIndex">The zero-based index of the page.</param>
    /// <param name="hidden">The number of annotations skipped for the hidden or no-view flag.</param>
    /// <param name="optionalContentOff">The number of annotations skipped because their optional content is off.</param>
    /// <param name="noAppearance">The number of annotations skipped for want of a usable appearance (or form value).</param>
    /// <returns>
    ///     An <see cref="PdfIssueKind.AnnotationAppearance"/> information issue with
    ///     <see cref="PdfIssue.Count"/>, which is at least 1 when the arguments are not all zero.
    /// </returns>
    internal static PdfIssue CreateAnnotationSkips(int pageIndex, int hidden, int optionalContentOff, int noAppearance)
    {
        // One part per reason that applied
        var parts = new List<string>();
        var invariant = System.Globalization.CultureInfo.InvariantCulture;
        if (hidden > 0)
        {
            parts.Add($"{hidden.ToString(invariant)} hidden by flags");
        }

        if (optionalContentOff > 0)
        {
            parts.Add($"{optionalContentOff.ToString(invariant)} in optional content that is off");
        }

        if (noAppearance > 0)
        {
            parts.Add($"{noAppearance.ToString(invariant)} without a usable appearance or form value");
        }

        var total = hidden + optionalContentOff + noAppearance;
        return new PdfIssue(
            PdfIssueKind.AnnotationAppearance,
            PdfIssueSeverity.Information,
            $"page {pageIndex + 1}: {total.ToString(invariant)} annotation{(total == 1 ? string.Empty : "s")} skipped for text extraction ({string.Join(", ", parts)})")
        {
            PageIndex = pageIndex,
            Count = total,
            Context = CreateContext(
                ("hidden", hidden.ToString(invariant)),
                ("optionalContentOff", optionalContentOff.ToString(invariant)),
                ("noAppearance", noAppearance.ToString(invariant))),
        };
    }

    /// <summary>
    ///     Creates the issue for an annotation whose appearance cannot be used or run.
    /// </summary>
    /// <param name="pageIndex">The zero-based index of the page, or null when the caller does not know it.</param>
    /// <param name="annotation">The annotation.</param>
    /// <param name="problem">What is wrong with its appearance.</param>
    /// <returns>An <see cref="PdfIssueKind.AnnotationAppearance"/> warning that names the annotation.</returns>
    internal static PdfIssue CreateAnnotationDefect(int? pageIndex, PdfAnnotation annotation, string problem) =>
        new(
            PdfIssueKind.AnnotationAppearance,
            PdfIssueSeverity.Warning,
            $"{annotation.Subtype?.Value ?? "untyped"} annotation {annotation.Index.ToString(System.Globalization.CultureInfo.InvariantCulture)}: {problem}")
        {
            PageIndex = pageIndex,
            ObjectId = annotation.ObjectId,
            Context = CreateContext("annotationIndex", annotation.Index.ToString(System.Globalization.CultureInfo.InvariantCulture)),
        };

    /// <summary>
    ///     Creates the issue for an entry of a page's <c>/Annots</c> array that is not an annotation, or for the array
    ///     itself.
    /// </summary>
    /// <param name="pageIndex">The zero-based index of the page.</param>
    /// <param name="annotationIndex">The position of the entry in the array, or null for the array itself.</param>
    /// <param name="objectId">The entry or array when it is an indirect object, or null.</param>
    /// <param name="message">What is wrong.</param>
    /// <returns>An <see cref="PdfIssueKind.AnnotationDefect"/> warning.</returns>
    internal static PdfIssue CreateAnnotationEntryDefect(int pageIndex, int? annotationIndex, PdfObjectId? objectId, string message) =>
        new(PdfIssueKind.AnnotationDefect, PdfIssueSeverity.Warning, message)
        {
            PageIndex = pageIndex,
            ObjectId = objectId,
            Context = annotationIndex is { } index
                ? CreateContext("annotationIndex", index.ToString(System.Globalization.CultureInfo.InvariantCulture))
                : new ReadOnlyDictionary<string, string>(new Dictionary<string, string>()),
        };

    /// <summary>
    ///     Creates the issue that says the budget of issues was spent.
    /// </summary>
    /// <param name="limit">The configured budget.</param>
    /// <param name="pageIndex">The zero-based index of the page.</param>
    /// <returns>An <see cref="PdfIssueKind.IssueLimitReached"/> warning.</returns>
    internal static PdfIssue CreateIssueLimitReached(int limit, int pageIndex) =>
        new(
            PdfIssueKind.IssueLimitReached,
            PdfIssueSeverity.Warning,
            $"More than {limit} issues were found; later issues are not reported.")
        {
            PageIndex = pageIndex,
            LimitName = nameof(PdfTextExtractionOptions.MaxIssues),
            LimitValue = limit,
        };

    /// <summary>
    ///     Creates the issue that summarizes the hidden glyphs of a page.
    /// </summary>
    /// <remarks>
    ///     The wording says the page "likely" has an OCR text layer when invisible-render-mode glyphs are at least half
    ///     of the glyphs the extraction saw: a documented heuristic, since the text layer of a scanned page is hidden
    ///     by rendering mode 3 while ordinary pages rarely hide most of their text that way.
    /// </remarks>
    /// <param name="pageIndex">The zero-based index of the page.</param>
    /// <param name="count">The number of hidden glyphs; at least 1.</param>
    /// <param name="reasons">The number of hidden glyphs per single reason.</param>
    /// <param name="glyphsSeen">The number of glyphs the extraction classified, hidden or not.</param>
    /// <param name="excluded">Whether the hidden letters were left out of the result.</param>
    /// <returns>A <see cref="PdfIssueKind.HiddenText"/> warning with <see cref="PdfIssue.Count"/>.</returns>
    internal static PdfIssue CreateHiddenText(
        int pageIndex,
        int count,
        IReadOnlyDictionary<PdfHiddenReasons, int> reasons,
        int glyphsSeen,
        bool excluded)
    {
        // The characters of a scanned page's text layer are invisible by rendering mode
        var invisible = reasons.GetValueOrDefault(PdfHiddenReasons.InvisibleRenderMode);
        var isTextLayer = invisible > 0 && invisible * 2 >= glyphsSeen;
        var characters = $"{count.ToString(System.Globalization.CultureInfo.InvariantCulture)} {(isTextLayer ? "invisible" : "hidden")} character{(count == 1 ? string.Empty : "s")}";
        string message;
        if (isTextLayer)
        {
            message = $"page {pageIndex + 1} contains {characters} (likely an OCR text layer)";
        }
        else
        {
            var why = string.Join(", ", reasons.OrderBy(entry => entry.Key).Select(entry => $"{DescribeReason(entry.Key)}: {entry.Value}"));
            message = $"page {pageIndex + 1} contains {characters} ({why})";
        }

        if (excluded)
        {
            message += "; they were excluded";
        }

        // One context entry per reason, plus whether the letters were kept
        var context = new Dictionary<string, string> { ["handling"] = excluded ? nameof(PdfHiddenTextHandling.Exclude) : nameof(PdfHiddenTextHandling.Mark) };
        foreach (var (reason, number) in reasons)
        {
            context[reason.ToString()] = number.ToString(System.Globalization.CultureInfo.InvariantCulture);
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
        _ => reason.ToString(),
    };

    /// <summary>
    ///     Creates a context with one entry.
    /// </summary>
    /// <param name="key">The key.</param>
    /// <param name="value">The value.</param>
    /// <returns>A read-only dictionary holding the entry.</returns>
    internal static IReadOnlyDictionary<string, string> CreateContext(string key, string value) =>
        new ReadOnlyDictionary<string, string>(new Dictionary<string, string> { [key] = value });

    /// <summary>
    ///     Creates the context of an issue from several name and value pairs.
    /// </summary>
    /// <param name="entries">The pairs; names must be distinct.</param>
    /// <returns>A read-only dictionary holding the pairs.</returns>
    internal static IReadOnlyDictionary<string, string> CreateContext(params (string Key, string Value)[] entries) =>
        new ReadOnlyDictionary<string, string>(entries.ToDictionary(entry => entry.Key, entry => entry.Value));

    /// <summary>
    ///     Describes a font for the start of a message: <c>font F2 (ABCDEF+Arial)</c>.
    /// </summary>
    /// <param name="font">The font.</param>
    /// <param name="resourceName">The font's resource name, or null.</param>
    /// <returns>The description, with the parts that are known.</returns>
    internal static string DescribeFont(PdfDocumentFont font, PdfName? resourceName)
    {
        var name = GetFontName(font);
        var resource = resourceName is null ? string.Empty : $" {resourceName.Value}";
        var baseFont = name is null ? string.Empty : $" ({name})";
        return $"font{resource}{baseFont}";
    }

    /// <summary>
    ///     Gets the base font name of a font for <see cref="PdfIssue.FontName"/>.
    /// </summary>
    /// <param name="font">The font.</param>
    /// <returns>The base font name with its subset tag, or null when the font has none.</returns>
    internal static string? GetFontName(PdfDocumentFont font) => font.BaseFontName.Length == 0 ? null : font.BaseFontName;
}
