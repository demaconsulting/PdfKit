using DemaConsulting.PdfKit.Core.Tests.TestSupport;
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
    ///     The embedded font the tests draw with: PDF/UA requires every font to be embedded.
    /// </summary>
    private static readonly PdfEmbeddedFont TestFont = PdfEmbeddedFont.Load(FontFixtures.OpenSans());

    /// <summary>
    ///     Builds a one-page tagged document with a tagged paragraph, optionally changed before saving.
    /// </summary>
    /// <param name="configure">Changes the document before it is saved, or null.</param>
    /// <param name="font">The font of the paragraph; the embedded test font when null.</param>
    /// <param name="text">The text of the paragraph.</param>
    /// <returns>The saved document, opened again.</returns>
    private static PdfDocument Build(Action<PdfDocument, PdfPage, PdfStructureElementBuilder>? configure = null, PdfFont? font = null, string text = "Text")
    {
        using var built = PdfDocument.Create();
        var page = built.AddPage(PdfPageSize.A4);
        var content = page.BeginContent();
        var element = built.StructureBuilder.BeginElement(PdfStandardStructureType.P);
        using (content.Tag(element))
        {
            content.BeginText().SetFont(font ?? TestFont, 12).MoveText(72, 700).ShowText(text).EndText();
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
    ///     Proves that the display-title check reads the value through <see cref="PdfDocument.ViewerPreferences"/>: it
    ///     follows a property set, a removal, and a raw edit of the catalog made after the view was first read, whether the
    ///     dictionary is direct or indirect, and a value that is not a boolean does not count.
    /// </summary>
    [Fact]
    public void PdfUaChecker_Check_DisplayTitle_ReadThroughViewerPreferences_FollowsTheApi()
    {
        // Arrange: a document that has the title preference, and the view read once
        using var document = Build((built, _, _) =>
        {
            built.Language = "en";
            built.StructureBuilder.EnablePdfUa("Title");
        });
        Assert.True(document.ViewerPreferences.DisplayDocTitle);
        bool NotSet() => PdfUaChecker.Check(document).Any(issue => issue.Kind == PdfUaIssueKind.DisplayTitleNotSet);

        // Act and assert: the preference is set, so nothing is reported
        Assert.False(NotSet());

        // Act and assert: false and a removed value are reported, and true is not
        document.ViewerPreferences.DisplayDocTitle = false;
        Assert.True(NotSet());
        document.ViewerPreferences.DisplayDocTitle = null;
        Assert.True(NotSet());
        document.ViewerPreferences.DisplayDocTitle = true;
        Assert.False(NotSet());

        // Act and assert: raw edits made after the view was read are seen, and a value that is not a boolean is reported
        document.Catalog["ViewerPreferences"] = new PdfDictionary { ["DisplayDocTitle"] = new PdfName("true") };
        Assert.True(NotSet());
        document.Catalog["ViewerPreferences"] = document.AddObject(new PdfDictionary { ["DisplayDocTitle"] = PdfBoolean.True });
        Assert.False(NotSet());
        document.Catalog.Remove("ViewerPreferences");
        Assert.True(NotSet());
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
            document.Language = "en";
            document.StructureBuilder.EnablePdfUa("Title");
        });
        using var noPreference = Build((document, _, _) =>
        {
            document.Language = "en";
            document.StructureBuilder.EnablePdfUa("Title");
            document.StructureBuilder.DisplayDocumentTitle = false;
        });
        using var infoTitleOnly = Build((document, _, _) =>
        {
            document.Language = "en";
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
    ///     Proves that an information dictionary that cannot be read (here a hexadecimal string with a character that
    ///     is not a digit) counts as absent instead of making the check throw (found by fuzzing).
    /// </summary>
    [Fact]
    public void PdfUaChecker_Check_UnreadableInformationDictionary_ReportsMissingTitle()
    {
        // Arrange: a document whose information dictionary is damaged
        using var document = PdfDocument.Open(new PdfTestFileBuilder()
            .Object(1, "<< /Producer <12zz> >>")
            .Object(2, "<< /Type /Pages /Count 1 /Kids [4 0 R] >>")
            .Object(3, "<< /Type /Catalog /Pages 2 0 R >>")
            .Object(4, "<< /Type /Page /Parent 2 0 R /MediaBox [0 0 100 100] >>")
            .ClassicXref("/Root 3 0 R /Info 1 0 R")
            .Build());

        // Act: check it
        var kinds = PdfUaChecker.Check(document).Select(issue => issue.Kind).ToList();

        // Assert: the title is missing, and the check completed
        Assert.Throws<PdfFormatException>(() => document.Info);
        Assert.Contains(PdfUaIssueKind.MissingTitle, kinds);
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
                built.Language = "en";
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
            page.AddLinkAnnotation(new PdfRectangle(0, 0, 10, 10), new Uri("https://example.com/"), "Example");
            document.StructureBuilder.TabOrderFollowsStructure = false;
        });
        using var structured = Build((_, page, element) =>
        {
            var link = page.AddLinkAnnotation(new PdfRectangle(0, 0, 10, 10), new Uri("https://example.com/"), "Example");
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
    ///     Proves that text in a font that is not embedded (a standard font) is reported once per font and page, and that
    ///     text in an embedded font is not.
    /// </summary>
    [Fact]
    public void PdfUaChecker_Check_Fonts_ReportsFontsThatAreNotEmbedded()
    {
        // Arrange: the same page drawn with a standard font and with an embedded font
        using var standard = Build(font: PdfStandardFont.Helvetica);
        using var embedded = Build();

        // Act
        var standardIssues = PdfUaChecker.Check(standard).Where(issue => issue.Kind == PdfUaIssueKind.FontNotEmbedded).ToList();
        var embeddedKinds = PdfUaChecker.Check(embedded).Select(issue => issue.Kind).ToList();

        // Assert
        var issue = Assert.Single(standardIssues);
        Assert.Equal(0, issue.PageIndex);
        Assert.Contains("Helvetica", issue.Message, StringComparison.Ordinal);
        Assert.DoesNotContain(PdfUaIssueKind.FontNotEmbedded, embeddedKinds);
    }

    /// <summary>
    ///     Proves that text that shows the <c>.notdef</c> glyph of an embedded font (a character the font lacks) is
    ///     reported, and that text the font can show is not.
    /// </summary>
    [Fact]
    public void PdfUaChecker_Check_MissingCharacter_ReportsNotdefGlyph()
    {
        // Arrange: a private use character that Open Sans lacks, and ordinary text
        using var missing = Build(text: "a \uE000 b");
        using var complete = Build(text: "a b");

        // Act
        var missingIssue = Assert.Single(PdfUaChecker.Check(missing), issue => issue.Kind == PdfUaIssueKind.NotdefGlyph);
        var completeKinds = PdfUaChecker.Check(complete).Select(issue => issue.Kind).ToList();

        // Assert
        Assert.Equal(0, missingIssue.PageIndex);
        Assert.DoesNotContain(PdfUaIssueKind.NotdefGlyph, completeKinds);
    }

    /// <summary>
    ///     Proves that a link annotation without <c>/Contents</c> is reported, and that a description in the annotation or
    ///     an alternate description of the link element satisfies the check.
    /// </summary>
    [Fact]
    public void PdfUaChecker_Check_LinkDescription_ReportedUnlessGiven()
    {
        // Arrange: a structured link without a description, with Contents, and with an alternate description on the element
        static PdfDocument LinkDocument(string? contents, string? alternateDescription) => Build((_, page, element) =>
        {
            var link = page.AddLinkAnnotation(new PdfRectangle(0, 0, 10, 10), new Uri("https://example.com/"), contents);
            var holder = element.Builder.BeginElement(PdfStandardStructureType.Link);
            holder.AlternateDescription = alternateDescription;
            holder.AddAnnotation(page, link);
            holder.End();
        });

        using var none = LinkDocument(null, null);
        using var withContents = LinkDocument("Example", null);
        using var withAlt = LinkDocument(null, "Example site");

        // Act and assert
        var issue = Assert.Single(PdfUaChecker.Check(none), item => item.Kind == PdfUaIssueKind.MissingAnnotationDescription);
        Assert.Equal(0, issue.PageIndex);
        Assert.DoesNotContain(PdfUaIssueKind.MissingAnnotationDescription, PdfUaChecker.Check(withContents).Select(item => item.Kind));
        Assert.DoesNotContain(PdfUaIssueKind.MissingAnnotationDescription, PdfUaChecker.Check(withAlt).Select(item => item.Kind));
    }

    /// <summary>
    ///     Proves that a list with a paragraph and a list item with a paragraph are reported, and that a list of items
    ///     with labels and bodies, a nested list, and a caption are not.
    /// </summary>
    [Fact]
    public void PdfUaChecker_Check_ListRules_ReportsMisplacedChildren()
    {
        // Arrange: a list holding a paragraph and a list item holding a paragraph, and a well-formed nested list
        using var bad = Build((document, _, _) =>
        {
            var builder = document.StructureBuilder;
            using var list = builder.BeginElement(PdfStandardStructureType.L);
            list.BeginChild(PdfStandardStructureType.P).End();
            using var item = list.BeginChild(PdfStandardStructureType.LI);
            item.BeginChild(PdfStandardStructureType.P).End();
        });
        using var good = Build((document, _, _) =>
        {
            var builder = document.StructureBuilder;
            using var list = builder.BeginElement(PdfStandardStructureType.L);
            list.BeginChild(PdfStandardStructureType.Caption).End();
            using var item = list.BeginChild(PdfStandardStructureType.LI);
            item.BeginChild(PdfStandardStructureType.Lbl).End();
            using var body = item.BeginChild(PdfStandardStructureType.LBody);
            body.BeginChild(PdfStandardStructureType.L).End();
        });

        // Act and assert
        Assert.Equal(2, PdfUaChecker.Check(bad).Count(issue => issue.Kind == PdfUaIssueKind.ListStructure));
        Assert.DoesNotContain(PdfUaIssueKind.ListStructure, PdfUaChecker.Check(good).Select(issue => issue.Kind));
    }

    /// <summary>
    ///     Proves that headings that start below H1, skip a level in a descending sequence, or mix plain H with numbered
    ///     headings are reported, and that repeating a level, restarting at a higher level, and a sequence from H1 are not.
    /// </summary>
    [Fact]
    public void PdfUaChecker_Check_HeadingRules_ReportsStartSkipAndMix()
    {
        // Arrange: H2 then H4 (wrong start, skipped levels); H1 H2 H2 H3 H1 H2 (fine); H1 then H (mixed)
        static PdfDocument Headings(params PdfStandardStructureType[] types) => Build((document, _, _) =>
        {
            foreach (var type in types)
            {
                document.StructureBuilder.BeginElement(type).End();
            }
        });

        using var bad = Headings(PdfStandardStructureType.H2, PdfStandardStructureType.H4);
        using var good = Headings(
            PdfStandardStructureType.H1,
            PdfStandardStructureType.H2,
            PdfStandardStructureType.H2,
            PdfStandardStructureType.H3,
            PdfStandardStructureType.H1,
            PdfStandardStructureType.H2);
        using var mixed = Headings(PdfStandardStructureType.H1, PdfStandardStructureType.H);

        // Act and assert
        Assert.Equal(2, PdfUaChecker.Check(bad).Count(issue => issue.Kind == PdfUaIssueKind.HeadingStructure));
        Assert.DoesNotContain(PdfUaIssueKind.HeadingStructure, PdfUaChecker.Check(good).Select(issue => issue.Kind));
        Assert.Single(PdfUaChecker.Check(mixed), issue => issue.Kind == PdfUaIssueKind.HeadingStructure);
    }

    /// <summary>
    ///     Proves that table rows with different numbers of columns are reported, counting column spans and the rows that
    ///     row spans occupy, and that regular tables are not.
    /// </summary>
    [Fact]
    public void PdfUaChecker_Check_TableColumns_ReportsIrregularRows()
    {
        // Arrange: a table with rows of 2 and 1 cells, a table whose first cell spans two rows, and one whose cell spans
        // two columns
        static PdfDocument Table(Action<PdfStructureElementBuilder> rows) => Build((document, _, _) =>
        {
            using var table = document.StructureBuilder.BeginElement(PdfStandardStructureType.Table);
            rows(table);
        });

        static void Row(PdfStructureElementBuilder parent, int cells, int rowSpan = 1, int colSpan = 1)
        {
            using var row = parent.BeginChild(PdfStandardStructureType.TR);
            for (var index = 0; index < cells; index++)
            {
                using var cell = row.BeginChild(PdfStandardStructureType.TD);
                if (index == 0 && (rowSpan > 1 || colSpan > 1))
                {
                    cell.SetCellSpan(rowSpan, colSpan);
                }
            }
        }

        using var irregular = Table(table =>
        {
            Row(table, 2);
            Row(table, 1);
        });
        using var rowSpanned = Table(table =>
        {
            Row(table, 2, rowSpan: 2);
            Row(table, 1);
        });
        using var colSpanned = Table(table =>
        {
            Row(table, 2);
            Row(table, 1, colSpan: 2);
        });
        using var badRowSpan = Table(table =>
        {
            Row(table, 2, rowSpan: 2);
            Row(table, 2);
        });

        // Act and assert
        Assert.Single(PdfUaChecker.Check(irregular), issue => issue.Kind == PdfUaIssueKind.TableStructure);
        Assert.DoesNotContain(PdfUaIssueKind.TableStructure, PdfUaChecker.Check(rowSpanned).Select(issue => issue.Kind));
        Assert.DoesNotContain(PdfUaIssueKind.TableStructure, PdfUaChecker.Check(colSpanned).Select(issue => issue.Kind));
        Assert.Single(PdfUaChecker.Check(badRowSpan), issue => issue.Kind == PdfUaIssueKind.TableStructure);
    }

    /// <summary>
    ///     Proves that a table whose header cells have no scope and whose data cells do not name their headers is
    ///     reported, and that a scope on the header cells or the headers of the data cells satisfy the check.
    /// </summary>
    [Fact]
    public void PdfUaChecker_Check_TableHeaders_ReportsHeadersWithoutScope()
    {
        // Arrange: a header cell and a data cell in one row, in three variations
        static PdfDocument Table(Action<PdfStructureElementBuilder, PdfStructureElementBuilder> configure) => Build((document, _, _) =>
        {
            using var table = document.StructureBuilder.BeginElement(PdfStandardStructureType.Table);
            using var row = table.BeginChild(PdfStandardStructureType.TR);
            using var header = row.BeginChild(PdfStandardStructureType.TH);
            using var data = row.BeginChild(PdfStandardStructureType.TD);
            header.Id = "h1";
            configure(header, data);
        });

        using var bare = Table((_, _) => { });
        using var scoped = Table((header, _) => header.TableScope = PdfStructureTableScope.Column);
        using var named = Table((_, data) => data.SetTableHeaders(["h1"]));
        using var unresolved = Table((_, data) => data.SetTableHeaders(["missing"]));
        using var partlyUnresolved = Table((_, data) => data.SetTableHeaders(["h1", "missing"]));
        using var pointsToCell = Table((_, data) =>
        {
            data.Id = "d1";
            data.SetTableHeaders(["d1"]);
        });
        using var pointsToParagraph = Table((_, data) =>
        {
            var paragraph = data.BeginChild(PdfStandardStructureType.P);
            paragraph.Id = "p1";
            paragraph.End();
            data.SetTableHeaders(["p1"]);
        });

        // Act and assert
        Assert.Single(PdfUaChecker.Check(bare), issue => issue.Kind == PdfUaIssueKind.TableStructure);
        Assert.DoesNotContain(PdfUaIssueKind.TableStructure, PdfUaChecker.Check(scoped).Select(issue => issue.Kind));
        Assert.DoesNotContain(PdfUaIssueKind.TableStructure, PdfUaChecker.Check(named).Select(issue => issue.Kind));
        Assert.Single(PdfUaChecker.Check(unresolved), issue => issue.Kind == PdfUaIssueKind.TableStructure);
        Assert.Single(PdfUaChecker.Check(partlyUnresolved), issue => issue.Kind == PdfUaIssueKind.TableStructure);
        Assert.Single(PdfUaChecker.Check(pointsToCell), issue => issue.Kind == PdfUaIssueKind.TableStructure);
        Assert.Single(PdfUaChecker.Check(pointsToParagraph), issue => issue.Kind == PdfUaIssueKind.TableStructure);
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

    /// <summary>
    ///     Proves that a parent tree larger than the read limit makes the structure unreliable: the cut is found when the
    ///     tree is read, before the checker decides on reliability.
    /// </summary>
    [Fact]
    public void PdfUaChecker_Check_TruncatedParentTree_ReportsUnreliable()
    {
        // Arrange: a good document, then a parent tree whose kid entries use up the default node limit
        using var document = Build();
        Assert.DoesNotContain(PdfUaIssueKind.UnreliableStructure, PdfUaChecker.Check(document).Select(issue => issue.Kind));
        var root = (PdfDictionary)document.Resolve(document.Catalog["StructTreeRoot"]);
        var kid = new PdfDictionary();
        var kids = new PdfArray();
        for (var index = 0; index <= PdfStructureReadOptions.Default.MaxNodes; index++)
        {
            kids.Add(kid);
        }

        root["ParentTree"] = new PdfDictionary { ["Kids"] = kids };

        // Act
        var kinds = PdfUaChecker.Check(document).Select(issue => issue.Kind);

        // Assert
        Assert.Contains(PdfUaIssueKind.UnreliableStructure, kinds);
    }
}
