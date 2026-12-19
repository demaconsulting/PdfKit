using System.Globalization;
using System.Text;
using DemaConsulting.PdfKit.Objects;

namespace DemaConsulting.PdfKit;

/// <summary>
///     The embedded file rules of <see cref="PdfAChecker"/>: what the file specification and the stream of an
///     attachment need, and, for the parts that allow PDF/A attachments only, whether an attachment is one.
/// </summary>
public static partial class PdfAChecker
{
    /// <summary>
    ///     The deepest level of attachments inside attachments that is checked; an attachment nested deeper is reported as
    ///     one that cannot be verified.
    /// </summary>
    private const int MaxNestingDepth = 2;

    /// <summary>
    ///     The most bytes of an attachment that are decoded to check it.
    /// </summary>
    private const long MaxAttachmentBytes = 64L * 1024 * 1024;

    /// <summary>
    ///     The most bytes of attachments that are decoded in all by one call of the checker, counting the attachments
    ///     inside attachments; an attachment that does not fit is reported as one that was not verified.
    /// </summary>
    private const long MaxTotalAttachmentBytes = 256L * 1024 * 1024;

    /// <summary>
    ///     The most attachments that are examined (decoded and, when they are PDF files, checked) in all by one call of the
    ///     checker, counting the attachments inside attachments; the others are reported as ones that were not verified.
    /// </summary>
    private const int MaxExaminedAttachments = 1_000;

    /// <summary>
    ///     Checks a document against a level with explicit limits on the attachments that are examined, so that a test can
    ///     reach the limits with small documents.
    /// </summary>
    /// <param name="document">The document.</param>
    /// <param name="conformance">The level to check against, or null for the level the XMP metadata claims.</param>
    /// <param name="maxTotalBytes">The most bytes of attachments to decode in all.</param>
    /// <param name="maxAttachments">The most attachments to examine in all.</param>
    /// <param name="scanBudget">The budget of the device color scans of the document and of its attachments, or null for a new one with the default limits; a test passes a small one to reach it.</param>
    /// <returns>The problems found.</returns>
    internal static IReadOnlyList<PdfAIssue> CheckWithAttachmentBudget(
        PdfDocument document,
        PdfAConformance? conformance,
        long maxTotalBytes,
        int maxAttachments,
        PdfInterpreterBudget? scanBudget = null)
    {
        ArgumentNullException.ThrowIfNull(document);
        return CheckNested(document, conformance, 0, new AttachmentBudget(maxTotalBytes, maxAttachments, scanBudget));
    }

    /// <summary>
    ///     Checks the embedded files against what the level requires of them.
    /// </summary>
    /// <param name="document">The document.</param>
    /// <param name="profile">The profile of the level.</param>
    /// <param name="depth">How deeply the document is nested inside attachments; 0 for the document that was passed to the checker.</param>
    /// <param name="budget">What is left of the limits on the attachments that are examined, shared by the whole call.</param>
    /// <param name="issues">Receives the problems.</param>
    private static void CheckEmbeddedFiles(PdfDocument document, PdfAProfile profile, int depth, AttachmentBudget budget, List<PdfAIssue> issues)
    {
        // A level that forbids embedded files reports them once, in the object scan
        if (profile.ForbidsEmbeddedFiles)
        {
            return;
        }

        // Reading the snapshot first writes the files of the embedded file builder into the name tree, which the next check looks at
        var files = document.EmbeddedFiles;

        // PDF/A-4f needs an /EmbeddedFiles entry in the name dictionary (veraPDF 6.9-5); veraPDF does not count a file that is
        // only associated (/AF) or attached by an annotation, and it does not ask for a file in the tree
        if (profile.RequiresEmbeddedFile && !HasEmbeddedFilesTree(document))
        {
            issues.Add(new PdfAIssue(PdfAIssueKind.EmbeddedFileNotAssociated, $"The catalog has no /EmbeddedFiles name tree in its name dictionary; {profile.Name} needs one."));
        }

        ReportIncompleteList(files, profile, issues);
        var unverified = new List<string>();
        foreach (var file in files)
        {
            var name = file.Name ?? file.TreeName ?? "(unnamed)";
            var problems = new List<string>();
            if (profile.RequiresFileSpecificationNames && !(HasString(document, file.FileSpecification, "F") && HasString(document, file.FileSpecification, "UF")))
            {
                problems.Add("has no /F and /UF in its file specification");
            }

            if (profile.RequiresRelationship && file.Relationship is null)
            {
                problems.Add("has no /AFRelationship");
            }

            if (profile.RequiresMediaType && string.IsNullOrEmpty(file.MediaType))
            {
                problems.Add("has no media type (/Subtype of its stream)");
            }

            if (profile.RequiresAssociation && !file.Source.HasFlag(PdfEmbeddedFileSources.Associated))
            {
                problems.Add("is not listed in an /AF array");
            }

            if (problems.Count > 0)
            {
                var need = profile.RequiresAssociation ? "associated files" : "file specifications with /F and /UF";
                issues.Add(new PdfAIssue(PdfAIssueKind.EmbeddedFileNotAssociated, $"The embedded file '{name}' {string.Join(", ", problems)}; {profile.PartName} needs {need}."));
            }

            if (profile.AttachmentParts is not { } parts)
            {
                continue;
            }

            string? reason = null;
            if (depth + 1 > MaxNestingDepth)
            {
                reason = $"is nested more than {MaxNestingDepth} levels deep and cannot be verified";
            }
            else if (!budget.TryStart())
            {
                unverified.Add(name);
            }
            else
            {
                reason = CheckAttachment(file, parts, depth, budget);
            }

            if (reason is not null)
            {
                var names = parts.Select(part => $"PDF/A-{part}").ToList();
                var allowed = names.Count < 3 ? string.Join(" or ", names) : $"{string.Join(", ", names.Take(names.Count - 1))}, or {names[^1]}";
                issues.Add(new PdfAIssue(
                    PdfAIssueKind.EmbeddedFileNotPdfA,
                    $"The embedded file '{name}' {reason}; {profile.PartName} allows only {allowed} files as attachments (PdfKit checks only what it can see; veraPDF validates an attachment completely)."));
            }
        }

        if (unverified.Count > 0)
        {
            var count = unverified.Count == 1 ? "1 embedded file was" : $"{unverified.Count.ToString(CultureInfo.InvariantCulture)} embedded files were";
            issues.Add(new PdfAIssue(
                PdfAIssueKind.EmbeddedFileNotPdfA,
                $"{count} not verified, because the limits on the attachments that one check examines are used up ({budget.MaxBytes.ToString(CultureInfo.InvariantCulture)} decoded bytes and {budget.MaxAttachments.ToString(CultureInfo.InvariantCulture)} attachments, counting attachments inside attachments); the first is '{unverified[0]}'. {profile.PartName} allows only PDF/A files as attachments, so the document is not reported as clean."));
        }
    }

    /// <summary>
    ///     Determines whether the name dictionary of the catalog has an <c>/EmbeddedFiles</c> entry with a value (the test of
    ///     veraPDF: an entry whose value is null counts as missing).
    /// </summary>
    /// <param name="document">The document.</param>
    /// <returns><see langword="true"/> when the entry is there.</returns>
    private static bool HasEmbeddedFilesTree(PdfDocument document) =>
        Resolved(document, document.Catalog.Get("Names")) is PdfDictionary names && Resolved(document, names.Get("EmbeddedFiles")) is not (null or PdfNull);

    /// <summary>
    ///     Determines whether a dictionary has an entry whose resolved value is a string (<c>/F</c> and <c>/UF</c> of a
    ///     file specification; an entry that is null or of another type counts as missing, as in veraPDF).
    /// </summary>
    /// <param name="document">The document.</param>
    /// <param name="dictionary">The dictionary.</param>
    /// <param name="key">The key.</param>
    /// <returns><see langword="true"/> when the entry is a string.</returns>
    private static bool HasString(PdfDocument document, PdfDictionary dictionary, string key) =>
        Resolved(document, dictionary.Get(key)) is PdfString;

    /// <summary>
    ///     Resolves a value, treating one that cannot be loaded as missing.
    /// </summary>
    /// <param name="document">The document.</param>
    /// <param name="value">The object or reference, or null.</param>
    /// <returns>The object, or null when there is none or it cannot be loaded.</returns>
    private static PdfObject? Resolved(PdfDocument document, PdfObject? value)
    {
        try
        {
            return document.Resolve(value);
        }
        catch (PdfException)
        {
            return null;
        }
    }

    /// <summary>
    ///     Reports an embedded file list that is not complete, because the files that were left out are not checked: a
    ///     file specification that could not be listed, or a limit of the reader that cut the list short.
    /// </summary>
    /// <param name="files">The embedded files of the document.</param>
    /// <param name="profile">The profile of the level.</param>
    /// <param name="issues">Receives the problem.</param>
    private static void ReportIncompleteList(PdfEmbeddedFiles files, PdfAProfile profile, List<PdfAIssue> issues)
    {
        var reasons = new List<string>();
        if (files.SkippedCount > 0)
        {
            reasons.Add($"{files.SkippedCount.ToString(CultureInfo.InvariantCulture)} file specification(s) or place(s) could not be listed (the first: {files.FirstSkipped})");
        }

        if (files.IsTruncated)
        {
            reasons.Add($"the list was cut short ({files.FirstLimit ?? "a limit was reached"})");
        }

        if (reasons.Count == 0)
        {
            return;
        }

        // The kind follows what the level asks of an attachment, as the other messages of the file do
        var kind = profile.AttachmentParts is null ? PdfAIssueKind.EmbeddedFileNotAssociated : PdfAIssueKind.EmbeddedFileNotPdfA;
        issues.Add(new PdfAIssue(
            kind,
            $"The embedded files could not be checked completely: {string.Join("; ", reasons)}. The files that were left out are not checked against {profile.PartName}, so the document is not reported as clean."));
    }

    /// <summary>
    ///     Checks that an attachment is a PDF/A file of one of the allowed parts: a PDF file that claims such a part and
    ///     passes the check of the level it claims.
    /// </summary>
    /// <param name="file">The embedded file.</param>
    /// <param name="parts">The parts of PDF/A that an attachment may claim.</param>
    /// <param name="depth">How deeply the document that holds the attachment is nested.</param>
    /// <param name="budget">What is left of the limits on the attachments that are examined; the data of the attachment is charged to it.</param>
    /// <returns>A description of why the attachment is not acceptable, or null when it is.</returns>
    private static string? CheckAttachment(PdfEmbeddedFile file, IReadOnlyList<int> parts, int depth, AttachmentBudget budget)
    {
        // An attachment may not use more than what is left of the total, and never more than the limit for one file
        var limit = Math.Min(MaxAttachmentBytes, budget.BytesLeft);
        byte[] bytes;
        try
        {
            bytes = file.GetBytes(limit);
        }
        catch (PdfException exception)
        {
            // An attachment that is larger than what is left of the total uses it up, so that the rest are not decoded either
            if (limit < MaxAttachmentBytes)
            {
                budget.Exhaust();
            }

            return $"cannot be verified because its data cannot be read or is larger than the {limit.ToString(CultureInfo.InvariantCulture)} bytes that one check may still decode ({exception.Message})";
        }

        budget.Charge(bytes.Length);
        // A PDF file has its header within the first 1024 bytes
        if (Encoding.Latin1.GetString(bytes, 0, Math.Min(bytes.Length, 1024)).IndexOf("%PDF-", StringComparison.Ordinal) < 0)
        {
            return "is not a PDF file";
        }

        try
        {
            using var nested = PdfDocument.Open(bytes);
            if (nested.GetXmpInfo()?.PdfA is not { } claim)
            {
                return "does not claim a PDF/A level in its XMP metadata";
            }

            var resolution = PdfAProfile.Resolve(claim);
            if (resolution.Profile is not { } claimed || resolution.Problem is not null)
            {
                return $"claims {claim}, which is not a PDF/A level";
            }

            if (!parts.Contains(claimed.Part))
            {
                return $"claims {claimed.Name}";
            }

            var issues = CheckNested(nested, claimed.Level, depth + 1, budget);
            if (issues.Count == 0)
            {
                return null;
            }

            var count = issues.Count == 1 ? "1 issue" : $"{issues.Count} issues";
            return $"claims {claimed.Name} but fails its check ({count}; the first: {issues[0].Message})";
        }
        catch (PdfException exception)
        {
            return $"cannot be verified because it cannot be opened as a PDF file ({exception.Message})";
        }
    }

    /// <summary>
    ///     What is left of the limits on the attachments that one call of the checker examines: the bytes decoded and the
    ///     number of attachments, shared by the document and the attachments inside attachments, and the budget of the
    ///     device color scans (operations, parsed content, and the like), which the document and every attachment that is
    ///     examined share too. Single use, not thread-safe (one call of the checker).
    /// </summary>
    private sealed class AttachmentBudget
    {
        /// <summary>
        ///     Initializes a new instance of the <see cref="AttachmentBudget"/> class.
        /// </summary>
        /// <param name="maxBytes">The most bytes to decode in all.</param>
        /// <param name="maxAttachments">The most attachments to examine in all.</param>
        /// <param name="scanBudget">The budget of the device color scans, or null for a new one with the default limits.</param>
        public AttachmentBudget(long maxBytes, int maxAttachments, PdfInterpreterBudget? scanBudget = null)
        {
            MaxBytes = maxBytes;
            MaxAttachments = maxAttachments;
            BytesLeft = maxBytes;
            AttachmentsLeft = maxAttachments;
            ScanBudget = scanBudget ?? PdfADeviceColors.CreateDefaultBudget();
        }

        /// <summary>
        ///     Gets the budget that every device color scan of the call charges, so that the attachments of a call cannot
        ///     each use a full budget.
        /// </summary>
        public PdfInterpreterBudget ScanBudget { get; }

        /// <summary>
        ///     Gets the most bytes that are decoded in all.
        /// </summary>
        public long MaxBytes { get; }

        /// <summary>
        ///     Gets the most attachments that are examined in all.
        /// </summary>
        public int MaxAttachments { get; }

        /// <summary>
        ///     Gets the number of bytes that may still be decoded.
        /// </summary>
        public long BytesLeft { get; private set; }

        /// <summary>
        ///     Gets the number of attachments that may still be examined.
        /// </summary>
        public int AttachmentsLeft { get; private set; }

        /// <summary>
        ///     Creates the budget of one call of the checker with the documented limits.
        /// </summary>
        /// <returns>The budget.</returns>
        public static AttachmentBudget Default() => new(MaxTotalAttachmentBytes, MaxExaminedAttachments);

        /// <summary>
        ///     Takes one attachment from the budget.
        /// </summary>
        /// <returns><see langword="false"/> when the budget is used up, so that the attachment is not examined.</returns>
        public bool TryStart()
        {
            if (AttachmentsLeft <= 0 || BytesLeft <= 0)
            {
                return false;
            }

            AttachmentsLeft--;
            return true;
        }

        /// <summary>
        ///     Takes the bytes of a decoded attachment from the budget.
        /// </summary>
        /// <param name="bytes">The number of bytes.</param>
        public void Charge(long bytes) => BytesLeft = Math.Max(0, BytesLeft - bytes);

        /// <summary>
        ///     Uses up the bytes that are left.
        /// </summary>
        public void Exhaust() => BytesLeft = 0;
    }
}
