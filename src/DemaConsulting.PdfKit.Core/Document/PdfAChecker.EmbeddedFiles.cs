using System.Text;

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
    ///     Checks the embedded files against what the level requires of them.
    /// </summary>
    /// <param name="document">The document.</param>
    /// <param name="profile">The profile of the level.</param>
    /// <param name="depth">How deeply the document is nested inside attachments; 0 for the document that was passed to the checker.</param>
    /// <param name="issues">Receives the problems.</param>
    private static void CheckEmbeddedFiles(PdfDocument document, PdfAProfile profile, int depth, List<PdfAIssue> issues)
    {
        // A level that forbids embedded files reports them once, in the object scan
        if (profile.ForbidsEmbeddedFiles)
        {
            return;
        }

        // PDF/A-4f needs an /EmbeddedFiles name tree (veraPDF 6.9-5); PdfKit asks for at least one file in it
        if (profile.RequiresEmbeddedFile && document.EmbeddedFiles.Count == 0)
        {
            issues.Add(new PdfAIssue(PdfAIssueKind.EmbeddedFileNotAssociated, $"The document has no embedded file; {profile.Name} needs at least one (an /EmbeddedFiles name tree)."));
        }

        foreach (var file in document.EmbeddedFiles)
        {
            var name = file.Name ?? file.TreeName ?? "(unnamed)";
            var problems = new List<string>();
            if (profile.RequiresFileSpecificationNames && !(file.FileSpecification.ContainsKey("F") && file.FileSpecification.ContainsKey("UF")))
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

            if (profile.AttachmentParts is { } parts && CheckAttachment(file, parts, depth) is { } reason)
            {
                var names = parts.Select(part => $"PDF/A-{part}").ToList();
                var allowed = names.Count < 3 ? string.Join(" or ", names) : $"{string.Join(", ", names.Take(names.Count - 1))}, or {names[^1]}";
                issues.Add(new PdfAIssue(
                    PdfAIssueKind.EmbeddedFileNotPdfA,
                    $"The embedded file '{name}' {reason}; {profile.PartName} allows only {allowed} files as attachments (PdfKit checks only what it can see; veraPDF validates an attachment completely)."));
            }
        }
    }

    /// <summary>
    ///     Checks that an attachment is a PDF/A file of one of the allowed parts: a PDF file that claims such a part and
    ///     passes the check of the level it claims.
    /// </summary>
    /// <param name="file">The embedded file.</param>
    /// <param name="parts">The parts of PDF/A that an attachment may claim.</param>
    /// <param name="depth">How deeply the document that holds the attachment is nested.</param>
    /// <returns>A description of why the attachment is not acceptable, or null when it is.</returns>
    private static string? CheckAttachment(PdfEmbeddedFile file, IReadOnlyList<int> parts, int depth)
    {
        if (depth + 1 > MaxNestingDepth)
        {
            return $"is nested more than {MaxNestingDepth} levels deep and cannot be verified";
        }

        byte[] bytes;
        try
        {
            bytes = file.GetBytes(MaxAttachmentBytes);
        }
        catch (PdfException exception)
        {
            return $"cannot be verified because its data cannot be read ({exception.Message})";
        }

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

            var issues = CheckNested(nested, claimed.Level, depth + 1);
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
}
