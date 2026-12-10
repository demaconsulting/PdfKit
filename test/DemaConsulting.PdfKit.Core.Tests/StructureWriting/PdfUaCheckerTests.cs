using DemaConsulting.PdfKit.Objects;

namespace DemaConsulting.PdfKit.Core.Tests.StructureWriting;

/// <summary>
///     Unit tests for the PdfUaChecker unit, which also exercises the PDF/UA metadata helper it reads with.
/// </summary>
/// <remarks>
///     Documents are built and saved with the structure builder and reopened, so the checker reads what a consumer reads.
/// </remarks>
public class PdfUaCheckerTests
{
    /// <summary>
    ///     Builds a one-page tagged document with a tagged paragraph, optionally changed before saving.
    /// </summary>
    /// <param name="configure">Changes the document before it is saved, or null.</param>
    /// <returns>The saved document, opened again.</returns>
    private static PdfDocument Build(Action<PdfDocument, PdfPage, PdfStructureElementBuilder>? configure = null)
    {
        using var built = PdfDocument.Create();
        var page = built.AddPage(PdfPageSize.A4);
        var content = page.BeginContent();
        var element = built.StructureBuilder.BeginElement(PdfStandardStructureType.P);
        using (content.Tag(element))
        {
            content.BeginText().SetFont(PdfStandardFont.Helvetica, 12).MoveText(72, 700).ShowText("Text").EndText();
        }

        content.Finish();
        element.End();
        configure?.Invoke(built, page, element);
        return PdfDocument.Open(built.ToArray());
    }

    /// <summary>
    ///     Proves that a document that is not tagged is reported as such, together with the document-level problems, and
    ///     that a null document is refused.
    /// </summary>
    [Fact]
    public void PdfUaChecker_Check_UntaggedDocument_ReportsNotTagged()
    {
        // Arrange: a plain document with text
        using var built = PdfDocument.Create();
        built.AddPage(PdfPageSize.A4).BeginContent().BeginText().SetFont(PdfStandardFont.Helvetica, 12).MoveText(72, 700).ShowText("Plain").EndText().Finish();
        using var document = PdfDocument.Open(built.ToArray());

        // Act
        var kinds = PdfUaChecker.Check(document).Select(issue => issue.Kind).ToList();

        // Assert: not tagged and the document-level problems; no structural problems are reported
        Assert.Equal(
            [PdfUaIssueKind.MissingLanguage, PdfUaIssueKind.MissingTitle, PdfUaIssueKind.DisplayTitleNotSet, PdfUaIssueKind.MissingPdfUaIdentification, PdfUaIssueKind.NotTagged],
            kinds);
        Assert.Throws<ArgumentNullException>(() => PdfUaChecker.Check(null!));
    }

    /// <summary>
    ///     Proves that a document written with the PDF/UA helper, a language, and nothing else wrong reports nothing, and
    ///     that each document-level entry is checked on its own.
    /// </summary>
    [Fact]
    public void PdfUaChecker_Check_DocumentLevelEntries_ReportedOneByOne()
    {
        // Arrange and act: a clean document, then variations
        using var clean = Build((document, _, _) =>
        {
            document.StructureBuilder.Language = "en";
            document.StructureBuilder.EnablePdfUa("Title");
        });
        using var noPreference = Build((document, _, _) =>
        {
            document.StructureBuilder.Language = "en";
            document.StructureBuilder.EnablePdfUa("Title");
            document.StructureBuilder.DisplayDocumentTitle = false;
        });
        using var infoTitleOnly = Build((document, _, _) =>
        {
            document.StructureBuilder.Language = "en";
            document.Info.Title = "Only in the information dictionary";
        });

        // Assert
        Assert.Empty(PdfUaChecker.Check(clean));
        Assert.Equal([PdfUaIssueKind.DisplayTitleNotSet], PdfUaChecker.Check(noPreference).Select(issue => issue.Kind));
        var kinds = PdfUaChecker.Check(infoTitleOnly).Select(issue => issue.Kind).ToList();
        Assert.DoesNotContain(PdfUaIssueKind.MissingTitle, kinds);
        Assert.Contains(PdfUaIssueKind.MissingPdfUaIdentification, kinds);
    }

    /// <summary>
    ///     Proves that identification with a part other than 1 (an empty part, or part 2) is not PDF/UA-1 identification,
    ///     and that part 1 is, written as an element or as an attribute.
    /// </summary>
    [Fact]
    public void PdfUaChecker_Check_PdfUaPartNotOne_ReportsMissingIdentification()
    {
        // Arrange: documents whose XMP states part 2, an empty part, part 1 as an element, and part 1 as an attribute
        static string Packet(string description) =>
            "<x:xmpmeta xmlns:x=\"adobe:ns:meta/\"><rdf:RDF xmlns:rdf=\"http://www.w3.org/1999/02/22-rdf-syntax-ns#\">" +
            $"<rdf:Description rdf:about=\"\" xmlns:pdfuaid=\"http://www.aiim.org/pdfua/ns/id/\" {description}</rdf:Description></rdf:RDF></x:xmpmeta>";
        static List<PdfUaIssueKind> Kinds(string xmp)
        {
            using var document = Build((built, _, _) =>
            {
                built.StructureBuilder.Language = "en";
                built.Info.Title = "Title";
                built.SetXmpMetadata(xmp);
            });
            return [.. PdfUaChecker.Check(document).Select(issue => issue.Kind)];
        }

        // Act / Assert: only part 1 identifies the document as PDF/UA-1
        Assert.Contains(PdfUaIssueKind.MissingPdfUaIdentification, Kinds(Packet("><pdfuaid:part>2</pdfuaid:part>")));
        Assert.Contains(PdfUaIssueKind.MissingPdfUaIdentification, Kinds(Packet("><pdfuaid:part></pdfuaid:part>")));
        Assert.Contains(PdfUaIssueKind.MissingPdfUaIdentification, Kinds(Packet("pdfuaid:part=\"two\">")));
        Assert.DoesNotContain(PdfUaIssueKind.MissingPdfUaIdentification, Kinds(Packet("><pdfuaid:part>1</pdfuaid:part>")));
        Assert.DoesNotContain(PdfUaIssueKind.MissingPdfUaIdentification, Kinds(Packet("pdfuaid:part=\"1\">")));
    }

    /// <summary>
    ///     Proves that a link annotation outside the structure and a page with annotations that does not follow the
    ///     structure for its tab order are reported, and that an annotation in the structure with the tab order is not.
    /// </summary>
    [Fact]
    public void PdfUaChecker_Check_Annotations_ReportedUnlessStructured()
    {
        // Arrange: one page with a link that is not in the structure and no tab order, one with the link in the structure
        using var loose = Build((document, page, _) =>
        {
            page.AddLinkAnnotation(new PdfRectangle(0, 0, 10, 10), "https://example.com/", "Example");
            document.StructureBuilder.TabOrderFollowsStructure = false;
        });
        using var structured = Build((_, page, element) =>
        {
            var link = page.AddLinkAnnotation(new PdfRectangle(0, 0, 10, 10), "https://example.com/", "Example");
            var holder = element.Builder.BeginElement(PdfStandardStructureType.Link);
            holder.AddAnnotation(page, link);
            holder.End();
        });

        // Act
        var looseKinds = PdfUaChecker.Check(loose).Select(issue => issue.Kind).ToList();
        var structuredKinds = PdfUaChecker.Check(structured).Select(issue => issue.Kind).ToList();

        // Assert
        Assert.Contains(PdfUaIssueKind.UnreferencedAnnotation, looseKinds);
        Assert.Contains(PdfUaIssueKind.TabOrderNotStructure, looseKinds);
        Assert.DoesNotContain(PdfUaIssueKind.UnreferencedAnnotation, structuredKinds);
        Assert.DoesNotContain(PdfUaIssueKind.TabOrderNotStructure, structuredKinds);
    }

    /// <summary>
    ///     Proves that table rows outside a table and cells outside a row are reported, nested properly they are not, and
    ///     that a figure or formula needs an alternate description or replacement text.
    /// </summary>
    [Fact]
    public void PdfUaChecker_Check_ElementRules_TablesFiguresFormulas()
    {
        // Arrange: a bad document (row under a paragraph, cell under a section, bare figure and formula) and a good one
        using var bad = Build((document, _, _) =>
        {
            var builder = document.StructureBuilder;
            builder.BeginElement(PdfStandardStructureType.TR).End();
            builder.BeginElement(PdfStandardStructureType.TH).End();
            builder.BeginElement(PdfStandardStructureType.Figure).End();
            builder.BeginElement(PdfStandardStructureType.Formula).End();
        });
        using var good = Build((document, _, _) =>
        {
            var builder = document.StructureBuilder;
            using var table = builder.BeginElement(PdfStandardStructureType.Table);
            using var section = table.BeginChild(PdfStandardStructureType.TBody);
            using var row = section.BeginChild(PdfStandardStructureType.TR);
            row.BeginChild(PdfStandardStructureType.TD).End();
            using var figure = builder.BeginElement(PdfStandardStructureType.Figure);
            figure.AlternateDescription = "A chart";
            using var formula = builder.BeginElement(PdfStandardStructureType.Formula);
            formula.ActualText = "x = 1";
        });

        // Act
        var badKinds = PdfUaChecker.Check(bad).Select(issue => issue.Kind).ToList();
        var goodKinds = PdfUaChecker.Check(good).Select(issue => issue.Kind).ToList();

        // Assert
        Assert.Equal(2, badKinds.Count(kind => kind == PdfUaIssueKind.TableStructure));
        Assert.Equal(2, badKinds.Count(kind => kind == PdfUaIssueKind.MissingAlternateDescription));
        Assert.DoesNotContain(PdfUaIssueKind.TableStructure, goodKinds);
        Assert.DoesNotContain(PdfUaIssueKind.MissingAlternateDescription, goodKinds);
    }

    /// <summary>
    ///     Proves that a structure tree marked as suspect is reported as unreliable.
    /// </summary>
    [Fact]
    public void PdfUaChecker_Check_SuspectStructure_ReportsUnreliable()
    {
        // Arrange: tagged content whose mark information says the tags are suspect
        using var suspect = Build((document, _, _) =>
            ((PdfDictionary)document.Catalog["MarkInfo"])["Suspects"] = PdfBoolean.True);

        // Act and assert
        Assert.Contains(PdfUaIssueKind.UnreliableStructure, PdfUaChecker.Check(suspect).Select(issue => issue.Kind));
    }
}
