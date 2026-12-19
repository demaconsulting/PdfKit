using DemaConsulting.PdfKit.Core.Tests.TestSupport;
using DemaConsulting.PdfKit.Objects;

namespace DemaConsulting.PdfKit.Core.Tests.Document;

/// <summary>
///     Unit tests for the PdfAChecker unit that concern how completely the embedded files are checked: the
///     <c>/EmbeddedFiles</c> name tree that PDF/A-4f needs, the types of <c>/F</c> and <c>/UF</c>, an embedded file list
///     that is cut short or lacks files, and the limits on the attachments that one check examines.
/// </summary>
/// <remarks>
///     PdfKit writes PDF/A-3 only, so a document of another part is the saved PDF/A-3 document with its XMP identification
///     changed (see <see cref="PdfATestDocuments"/>); each test changes one thing on the reopened document, and the rules
///     match what veraPDF 1.30 reports for the same change (6.9-5 for PDF/A-4f, 6.8-2 and 6.9-2 for the file names).
/// </remarks>
public class PdfACheckerEmbeddedFilesTests
{
    /// <summary>
    ///     Adds a text attachment to a created document.
    /// </summary>
    /// <param name="document">The document.</param>
    private static void AttachText(PdfDocument document) =>
        document.EmbeddedFileBuilder.Add("notes.txt", "notes"u8.ToArray(), new PdfEmbeddedFileOptions { MediaType = "text/plain", Relationship = PdfAssociatedFileRelationship.Data });

    /// <summary>
    ///     Adds a PDF attachment to a created document.
    /// </summary>
    /// <param name="document">The document.</param>
    /// <param name="bytes">The attachment.</param>
    /// <param name="name">The file name.</param>
    private static void AttachPdf(PdfDocument document, byte[] bytes, string name = "attachment.pdf") =>
        document.EmbeddedFileBuilder.Add(name, bytes, new PdfEmbeddedFileOptions { MediaType = "application/pdf", Relationship = PdfAssociatedFileRelationship.Alternative });

    /// <summary>
    ///     Gets the issues of a PDF/A-4f document with a text attachment that was changed after it was reopened.
    /// </summary>
    /// <param name="reopened">Changes the reopened document.</param>
    /// <param name="attach">Whether the document has an attachment.</param>
    /// <returns>The issues.</returns>
    private static IReadOnlyList<PdfAIssue> Part4fIssues(Action<PdfDocument> reopened, bool attach = true)
    {
        using var document = PdfATestDocuments.ClaimingPart4("F", attach ? AttachText : null, reopened);
        return PdfAChecker.Check(document);
    }

    /// <summary>
    ///     Gets the file specification of the first associated file of the catalog.
    /// </summary>
    /// <param name="document">The reopened document.</param>
    /// <returns>The file specification dictionary.</returns>
    private static PdfDictionary FirstSpecification(PdfDocument document)
    {
        var array = Assert.IsType<PdfArray>(document.Resolve(document.Catalog.Get("AF")));
        return Assert.IsType<PdfDictionary>(document.Resolve(array[0]));
    }

    /// <summary>
    ///     Removes the <c>/EmbeddedFiles</c> entry of the name dictionary of the catalog.
    /// </summary>
    /// <param name="document">The reopened document.</param>
    private static void RemoveNameTree(PdfDocument document) =>
        Assert.IsType<PdfDictionary>(document.Resolve(document.Catalog.Get("Names"))).Remove("EmbeddedFiles");

    /// <summary>
    ///     Proves that PDF/A-4f needs only the <c>/EmbeddedFiles</c> entry in the name dictionary, as veraPDF rule 6.9-5
    ///     does: an empty name tree is enough, and a file that is only associated (<c>/AF</c>), only attached by a file
    ///     attachment annotation, or in a name tree entry whose value is null does not count.
    /// </summary>
    [Fact]
    public void PdfAChecker_Check_Part4fEmbeddedFilesTree_OnlyTheNameTreeEntryCounts()
    {
        // Arrange and act
        var emptyTree = Part4fIssues(built => built.Catalog["Names"] = new PdfDictionary { ["EmbeddedFiles"] = new PdfDictionary { ["Names"] = new PdfArray() } }, attach: false);
        var withTree = Part4fIssues(_ => { });
        var associatedOnly = Part4fIssues(RemoveNameTree);
        var annotationOnly = Part4fIssues(built =>
        {
            var specification = Assert.IsType<PdfArray>(built.Resolve(built.Catalog.Get("AF")))[0];
            RemoveNameTree(built);
            built.Catalog.Remove("AF");
            built.Pages[0].Dictionary["Annots"] = new PdfArray
            {
                new PdfDictionary
                {
                    ["Type"] = new PdfName("Annot"),
                    ["Subtype"] = new PdfName("FileAttachment"),
                    ["Rect"] = new PdfArray { new PdfInteger(10), new PdfInteger(10), new PdfInteger(50), new PdfInteger(30) },
                    ["FS"] = specification,
                },
            };
        });
        var nullTree = Part4fIssues(built => built.Catalog["Names"] = new PdfDictionary { ["EmbeddedFiles"] = PdfNull.Instance }, attach: false);
        var noNames = Part4fIssues(built => built.Catalog.Remove("Names"), attach: false);

        // Assert: the rule asks for the entry, not for a file in it
        Assert.Empty(emptyTree);
        Assert.Empty(withTree);
        foreach (var issues in new[] { associatedOnly, annotationOnly, nullTree, noNames })
        {
            var issue = Assert.Single(issues);
            Assert.Equal(PdfAIssueKind.EmbeddedFileNotAssociated, issue.Kind);
            Assert.Equal("The catalog has no /EmbeddedFiles name tree in its name dictionary; PDF/A-4f needs one.", issue.Message);
        }
    }

    /// <summary>
    ///     Proves that <c>/F</c> and <c>/UF</c> of a file specification must be strings (veraPDF 6.8-2 and 6.9-2: the
    ///     value must not be null; a null, a missing entry, and a value of another type are all reported, and an empty
    ///     string or a reference to a string is accepted), in PDF/A-3 and in PDF/A-4f.
    /// </summary>
    /// <param name="part">The part: 3 or 4 (level F).</param>
    /// <param name="change">What is done to the file specification.</param>
    /// <param name="reported">Whether the checker reports it.</param>
    [Theory]
    [InlineData(3, "none", false)]
    [InlineData(3, "f-empty-string", false)]
    [InlineData(3, "uf-indirect-string", false)]
    [InlineData(3, "f-null", true)]
    [InlineData(3, "uf-null", true)]
    [InlineData(3, "f-missing", true)]
    [InlineData(3, "uf-missing", true)]
    [InlineData(3, "f-integer", true)]
    [InlineData(3, "uf-name", true)]
    [InlineData(3, "uf-indirect-null", true)]
    [InlineData(4, "none", false)]
    [InlineData(4, "f-empty-string", false)]
    [InlineData(4, "uf-indirect-string", false)]
    [InlineData(4, "f-null", true)]
    [InlineData(4, "uf-null", true)]
    [InlineData(4, "f-missing", true)]
    [InlineData(4, "uf-missing", true)]
    [InlineData(4, "f-integer", true)]
    [InlineData(4, "uf-name", true)]
    [InlineData(4, "uf-indirect-null", true)]
    public void PdfAChecker_Check_FileSpecificationNames_MustBeStrings(int part, string change, bool reported)
    {
        // Arrange
        void Change(PdfDocument built)
        {
            var specification = FirstSpecification(built);
            switch (change)
            {
                case "f-empty-string":
                    specification["F"] = PdfString.FromText(string.Empty);
                    break;
                case "uf-indirect-string":
                    specification["UF"] = built.AddObject(PdfString.FromText("notes.txt"));
                    break;
                case "f-null":
                    specification["F"] = PdfNull.Instance;
                    break;
                case "uf-null":
                    specification["UF"] = PdfNull.Instance;
                    break;
                case "f-missing":
                    specification.Remove("F");
                    break;
                case "uf-missing":
                    specification.Remove("UF");
                    break;
                case "f-integer":
                    specification["F"] = new PdfInteger(5);
                    break;
                case "uf-name":
                    specification["UF"] = new PdfName("notes");
                    break;
                case "uf-indirect-null":
                    specification["UF"] = built.AddObject(PdfNull.Instance);
                    break;
                default:
                    break;
            }
        }

        using var document = part == 3
            ? PdfATestDocuments.Claiming(3, "B", configure: AttachText, reopened: Change)
            : PdfATestDocuments.ClaimingPart4("F", AttachText, Change);

        // Act
        var issues = PdfAChecker.Check(document);

        // Assert
        if (reported)
        {
            var issue = Assert.Single(issues);
            Assert.Equal(PdfAIssueKind.EmbeddedFileNotAssociated, issue.Kind);
            Assert.Contains("'notes.txt' has no /F and /UF in its file specification", issue.Message);
        }
        else
        {
            Assert.Empty(issues);
        }
    }

    /// <summary>
    ///     Proves that a snapshot of the embedded files that is cut short by a limit of the reader is reported and not
    ///     passed silently, with the kind that fits the level: for a level that allows only PDF/A attachments the files
    ///     that were not listed cannot be verified, for the others their file specifications are not checked.
    /// </summary>
    /// <param name="part">The part: 2, 3, or 4 (level F).</param>
    /// <param name="kind">The kind of the issue.</param>
    [Theory]
    [InlineData(2, PdfAIssueKind.EmbeddedFileNotPdfA)]
    [InlineData(3, PdfAIssueKind.EmbeddedFileNotAssociated)]
    [InlineData(4, PdfAIssueKind.EmbeddedFileNotAssociated)]
    public void PdfAChecker_Check_TruncatedEmbeddedFileList_IsReported(int part, PdfAIssueKind kind)
    {
        // Arrange: an associated files array with more entries than the reader lists (1,000)
        static void Overflow(PdfDocument built)
        {
            var array = Assert.IsType<PdfArray>(built.Resolve(built.Catalog.Get("AF")));
            var first = array[0];
            var overflow = new PdfArray();
            for (var index = 0; index < PdfEmbeddedFiles.MaxAssociatedEntries + 1; index++)
            {
                overflow.Add(first);
            }

            built.Catalog["AF"] = overflow;
        }

        using var document = Open(part, Overflow);

        // Act
        var issue = Assert.Single(PdfAChecker.Check(document));

        // Assert
        Assert.Equal(kind, issue.Kind);
        Assert.Contains("The embedded files could not be checked completely", issue.Message);
        Assert.Contains("the list was cut short", issue.Message);
        Assert.Contains("later files are not listed", issue.Message);
        Assert.Contains("not reported as clean", issue.Message);
    }

    /// <summary>
    ///     Proves that a file specification that the reader skipped (it names an external file, is not a dictionary, or
    ///     has no embedded stream) is reported, and that a missing value is not (it hides no file).
    /// </summary>
    /// <param name="part">The part: 2, 3, or 4 (level F).</param>
    /// <param name="kind">The kind of the issue.</param>
    /// <param name="entry">The entry that is added to the associated files array.</param>
    /// <param name="reported">Whether the checker reports it.</param>
    [Theory]
    [InlineData(2, PdfAIssueKind.EmbeddedFileNotPdfA, "external", true)]
    [InlineData(3, PdfAIssueKind.EmbeddedFileNotAssociated, "external", true)]
    [InlineData(4, PdfAIssueKind.EmbeddedFileNotAssociated, "external", true)]
    [InlineData(3, PdfAIssueKind.EmbeddedFileNotAssociated, "no-stream", true)]
    [InlineData(4, PdfAIssueKind.EmbeddedFileNotAssociated, "no-stream", true)]
    [InlineData(2, PdfAIssueKind.EmbeddedFileNotPdfA, "no-stream", true)]
    [InlineData(3, PdfAIssueKind.EmbeddedFileNotAssociated, "integer", true)]
    [InlineData(3, PdfAIssueKind.EmbeddedFileNotAssociated, "null", false)]
    public void PdfAChecker_Check_SkippedFileSpecification_IsReported(int part, PdfAIssueKind kind, string entry, bool reported)
    {
        // Arrange
        void AddEntry(PdfDocument built)
        {
            var array = Assert.IsType<PdfArray>(built.Resolve(built.Catalog.Get("AF")));
            array.Add(entry switch
            {
                "external" => PdfString.FromText("external.txt"),
                "no-stream" => new PdfDictionary { ["Type"] = new PdfName("Filespec"), ["F"] = PdfString.FromText("broken.txt"), ["EF"] = new PdfDictionary() },
                "integer" => new PdfInteger(7),
                _ => PdfNull.Instance,
            });
        }

        using var document = Open(part, AddEntry);

        // Act
        var issues = PdfAChecker.Check(document);

        // Assert
        if (reported)
        {
            var issue = Assert.Single(issues);
            Assert.Equal(kind, issue.Kind);
            Assert.Contains("The embedded files could not be checked completely: 1 file specification(s) or place(s) could not be listed", issue.Message);
        }
        else
        {
            Assert.Empty(issues);
        }
    }

    /// <summary>
    ///     Proves that a document whose embedded files are all listed and well formed is not reported, so the checks of an
    ///     incomplete list do not affect an ordinary document.
    /// </summary>
    /// <param name="part">The part: 2, 3, or 4 (level F).</param>
    [Theory]
    [InlineData(2)]
    [InlineData(3)]
    [InlineData(4)]
    public void PdfAChecker_Check_CompleteEmbeddedFileList_IsNotReported(int part)
    {
        // Arrange and act
        using var document = Open(part, _ => { });

        // Assert
        Assert.Empty(PdfAChecker.Check(document));
    }

    /// <summary>
    ///     Proves that the attachments of one check share a budget: once the number of attachments that may be examined
    ///     is used up, each further attachment is reported as not verified, and nothing is passed that was not checked.
    /// </summary>
    [Fact]
    public void PdfAChecker_Check_AttachmentCountBudget_ReportsTheAttachmentsNotVerified()
    {
        // Arrange: three PDF/A attachments
        var attachment = PdfATestDocuments.Bytes(2, "B");
        using var document = PdfATestDocuments.Claiming(2, "B", configure: built =>
        {
            AttachPdf(built, attachment, "first.pdf");
            AttachPdf(built, attachment, "second.pdf");
            AttachPdf(built, attachment, "third.pdf");
        });

        // Act
        var enough = PdfAChecker.CheckWithAttachmentBudget(document, null, long.MaxValue, 3);
        var tight = PdfAChecker.CheckWithAttachmentBudget(document, null, long.MaxValue, 1);
        var none = PdfAChecker.CheckWithAttachmentBudget(document, null, long.MaxValue, 0);

        // Assert
        Assert.Empty(enough);
        var issue = Assert.Single(tight);
        Assert.Equal(PdfAIssueKind.EmbeddedFileNotPdfA, issue.Kind);
        Assert.Contains("2 embedded files were not verified", issue.Message);
        Assert.Contains("the first is 'second.pdf'", issue.Message);
        Assert.Contains("and 1 attachments", issue.Message);
        Assert.Contains("so the document is not reported as clean", issue.Message);
        Assert.Contains("3 embedded files were not verified", Assert.Single(none).Message);
    }

    /// <summary>
    ///     Proves that the bytes that are decoded count in all: an attachment that fits is checked, the one that is larger
    ///     than what is left is reported as one that cannot be read within the budget and uses the rest up, and the
    ///     attachments after it are reported as not verified.
    /// </summary>
    [Fact]
    public void PdfAChecker_Check_AttachmentByteBudget_FailsClosed()
    {
        // Arrange: three PDF/A attachments
        var attachment = PdfATestDocuments.Bytes(2, "B");
        using var document = PdfATestDocuments.Claiming(2, "B", configure: built =>
        {
            AttachPdf(built, attachment, "first.pdf");
            AttachPdf(built, attachment, "second.pdf");
            AttachPdf(built, attachment, "third.pdf");
        });
        var fitsOnce = attachment.Length + 100L;

        // Act
        var once = PdfAChecker.CheckWithAttachmentBudget(document, null, fitsOnce, 100);
        var tiny = PdfAChecker.CheckWithAttachmentBudget(document, null, 10, 100);
        var everything = PdfAChecker.CheckWithAttachmentBudget(document, null, attachment.Length * 3L, 100);

        // Assert
        Assert.Empty(everything);
        Assert.Equal(2, once.Count);
        Assert.Contains("'second.pdf' cannot be verified because its data cannot be read or is larger than the 100 bytes that one check may still decode", once[0].Message);
        Assert.Contains("1 embedded file was not verified", once[1].Message);
        Assert.Contains("the first is 'third.pdf'", once[1].Message);
        Assert.Equal(2, tiny.Count);
        Assert.Contains("'first.pdf' cannot be verified because its data cannot be read or is larger than the 10 bytes", tiny[0].Message);
        Assert.Contains("2 embedded files were not verified", tiny[1].Message);
        Assert.All(once.Concat(tiny), issue => Assert.Equal(PdfAIssueKind.EmbeddedFileNotPdfA, issue.Kind));
    }

    /// <summary>
    ///     Proves that attachments inside attachments use the same budget as those of the document: with room for one
    ///     attachment, or for the bytes of one, the nested one is not verified, so the attachment that holds it fails its
    ///     check and the document is reported, and with room for two nothing is reported.
    /// </summary>
    [Fact]
    public void PdfAChecker_Check_NestedAttachments_ShareTheBudget()
    {
        // Arrange: a document that holds a PDF/A-2 file that holds another one
        var leaf = PdfATestDocuments.Bytes(2, "B");
        var middle = PdfATestDocuments.Bytes(2, "B", configure: built => AttachPdf(built, leaf, "leaf.pdf"));
        using var document = PdfATestDocuments.Claiming(2, "B", configure: built => AttachPdf(built, middle, "middle.pdf"));

        // Act
        var enough = PdfAChecker.CheckWithAttachmentBudget(document, null, long.MaxValue, 2);
        var tight = PdfAChecker.CheckWithAttachmentBudget(document, null, long.MaxValue, 1);
        var bytes = PdfAChecker.CheckWithAttachmentBudget(document, null, middle.Length + 10L, 10);

        // Assert
        Assert.Empty(enough);
        var issue = Assert.Single(tight);
        Assert.Equal(PdfAIssueKind.EmbeddedFileNotPdfA, issue.Kind);
        Assert.Contains("The embedded file 'middle.pdf' claims PDF/A-2b but fails its check (1 issue; the first: 1 embedded file was not verified", issue.Message);

        // Assert: the bytes that the attachment itself used are not left for the one inside it
        var byBytes = Assert.Single(bytes);
        Assert.Equal(PdfAIssueKind.EmbeddedFileNotPdfA, byBytes.Kind);
        Assert.Contains("The embedded file 'middle.pdf' claims PDF/A-2b but fails its check (1 issue; the first: The embedded file 'leaf.pdf' cannot be verified because its data cannot be read or is larger than the 10 bytes", byBytes.Message);
    }

    /// <summary>
    ///     Proves that the attachments of one check share one budget for the device color scans: the budget that three
    ///     attachments use in all is enough, and one operation less is not, so that the last attachment reports an
    ///     incomplete scan, as the document that holds it is not clean (every attachment used to get a fresh budget).
    /// </summary>
    [Fact]
    public void PdfAChecker_Check_AttachmentsShareOneScanBudget_ReportedWhenSpent()
    {
        // Arrange: three PDF/A attachments that draw something
        var attachment = PdfATestDocuments.Bytes(2, "B", configure: built =>
            built.Pages[0].BeginContent().SetFillColor(PdfColor.FromRgb(0, 0, 1)).Rectangle(72, 600, 100, 50).Fill().Finish());
        using var document = PdfATestDocuments.Claiming(2, "B", configure: built =>
        {
            AttachPdf(built, attachment, "first.pdf");
            AttachPdf(built, attachment, "second.pdf");
            AttachPdf(built, attachment, "third.pdf");
        });
        var measured = new PdfInterpreterBudget();
        Assert.Empty(PdfAChecker.CheckWithAttachmentBudget(document, null, long.MaxValue, 100, measured));
        var used = measured.Consumed.Operations;

        // Act
        var enough = PdfAChecker.CheckWithAttachmentBudget(document, null, long.MaxValue, 100, new PdfInterpreterBudget(maxOperations: used));
        var spent = PdfAChecker.CheckWithAttachmentBudget(document, null, long.MaxValue, 100, new PdfInterpreterBudget(maxOperations: used - 1));

        // Assert: three attachments cost three times what one costs, which a budget of a single scan would not notice
        Assert.True(used >= 3 * 3, $"The attachments used {used} operations.");
        Assert.Empty(enough);
        var issue = Assert.Single(spent);
        Assert.Equal(PdfAIssueKind.EmbeddedFileNotPdfA, issue.Kind);
        Assert.Contains("The embedded file 'third.pdf' claims PDF/A-2b but fails its check (1 issue; the first: The device colors of the document could not be checked completely", issue.Message);
    }

    /// <summary>
    ///     Proves that the documented limits apply to an ordinary call of the checker, which has no way to change them,
    ///     and that the call with explicit limits needs a document.
    /// </summary>
    [Fact]
    public void PdfAChecker_Check_DefaultBudget_IsLargeEnoughForOrdinaryAttachments()
    {
        // Arrange
        var attachment = PdfATestDocuments.Bytes(2, "B");
        using var document = PdfATestDocuments.Claiming(2, "B", configure: built =>
        {
            for (var index = 0; index < 20; index++)
            {
                AttachPdf(built, attachment, $"attachment-{index}.pdf");
            }
        });

        // Act and assert
        Assert.Empty(PdfAChecker.Check(document));
        Assert.Throws<ArgumentNullException>(() => PdfAChecker.CheckWithAttachmentBudget(null!, null, 1, 1));
    }

    /// <summary>
    ///     Opens a document that has an attachment that the level accepts and changes it after it was reopened.
    /// </summary>
    /// <param name="part">The part: 2, 3, or 4 (level F).</param>
    /// <param name="reopened">Changes the reopened document.</param>
    /// <returns>The reopened document.</returns>
    private static PdfDocument Open(int part, Action<PdfDocument> reopened) => part switch
    {
        2 => PdfATestDocuments.Claiming(2, "B", configure: built => AttachPdf(built, PdfATestDocuments.Bytes(2, "B")), reopened: reopened),
        3 => PdfATestDocuments.Claiming(3, "B", configure: AttachText, reopened: reopened),
        _ => PdfATestDocuments.ClaimingPart4("F", AttachText, reopened),
    };
}
