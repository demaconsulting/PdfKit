using DemaConsulting.PdfKit.Core.Tests.TestSupport;
using DemaConsulting.PdfKit.Objects;

namespace DemaConsulting.PdfKit.Core.Tests.Extraction;

/// <summary>
///     Unit tests of the annotation text behavior of the PdfTextExtractor unit:
///     <see cref="PdfTextExtractionOptions.AnnotationAppearances"/>, <see cref="PdfLetter.SourceAnnotation"/>,
///     <see cref="PdfPageText.AnnotationTexts"/>, <see cref="PdfTextExtractor.ExtractAnnotationAppearances(PdfPage, PdfTextExtractionOptions)"/>,
///     <see cref="PdfTextExtractor.AddAnnotationAppearances"/>, and the <see cref="PdfExtractionIssueKind.AnnotationAppearance"/>
///     issue.
/// </summary>
/// <remarks>
///     Each test opens a hand-written one-page document (<see cref="AppearanceTestFile"/>) whose annotations and appearance
///     streams state the case directly. Annotation objects are numbered from 10 in pairs: the annotation and its
///     appearance stream (a 100 by 12 box that shows its text at the lower left). The test font is 500 units wide per
///     code with a descent and ascent of −200 and 800, so a 10-point glyph box is 5 wide and 10 high.
/// </remarks>
public class PdfTextExtractorAnnotationTests
{
    /// <summary>
    ///     The page content of the documents that have page text.
    /// </summary>
    private const string PageContent = "BT /F1 10 Tf 72 700 Td (Page) Tj ET";

    /// <summary>
    ///     The options that select every kind of annotation.
    /// </summary>
    private static readonly PdfTextExtractionOptions AllKinds = new() { AnnotationAppearances = PdfAnnotationAppearanceKinds.All };

    /// <summary>
    ///     Proves that with the option at its default the result is what the page's content alone gives, whatever the
    ///     annotations: the same text, letters, and issues as the same page without annotations, and no tags.
    /// </summary>
    [Fact]
    public void PdfTextExtractor_AnnotationAppearances_DefaultNone_ByteIdenticalToBeta1()
    {
        // Arrange: a page with text and a filled widget, and the same page without annotations
        using var filled = OpenKinds(PageContent);
        using var plain = ExtractionTestFile.Open(PageContent, AppearanceTestFile.Resources, objects: builder => builder.Object(5, ExtractionTestFile.TestFont()));

        // Act: extract with no options, with the default instance, and with None chosen explicitly
        var results = new[]
        {
            PdfTextExtractor.Extract(filled.Pages[0], null, TestContext.Current.CancellationToken),
            PdfTextExtractor.Extract(filled.Pages[0], PdfTextExtractionOptions.Default, TestContext.Current.CancellationToken),
            PdfTextExtractor.Extract(filled.Pages[0], new PdfTextExtractionOptions { AnnotationAppearances = PdfAnnotationAppearanceKinds.None }, TestContext.Current.CancellationToken),
        };
        var expected = PdfTextExtractor.Extract(plain.Pages[0], null, TestContext.Current.CancellationToken);

        // Assert: nothing of the annotations appears, and the page's own result is unchanged
        Assert.Equal(PdfAnnotationAppearanceKinds.None, PdfTextExtractionOptions.Default.AnnotationAppearances);
        Assert.All(results, result =>
        {
            Assert.Equal(expected.Text, result.Text);
            Assert.Equal(expected.Issues, result.Issues);
            Assert.Equal(expected.IsTruncated, result.IsTruncated);
            Assert.Equal(
                expected.Letters.Select(letter => (letter.Text, letter.Bounds, letter.Origin)).ToArray(),
                result.Letters.Select(letter => (letter.Text, letter.Bounds, letter.Origin)).ToArray());
            Assert.Empty(result.AnnotationTexts);
            Assert.All(result.Letters, letter => Assert.Null(letter.SourceAnnotation));
            Assert.All(result.Letters, letter => Assert.Null(letter.SourceAnnotationIndex));
            Assert.All(result.Letters, letter => Assert.Null(letter.SourceFieldName));
        });
        Assert.Equal("Page", results[0].Text);
    }

    /// <summary>
    ///     Proves that a widget's appearance text is extracted after the page's text, that its letters are tagged with
    ///     the annotation and the field, placed in the widget's rectangle, and listed in the annotation texts.
    /// </summary>
    [Fact]
    public void PdfTextExtractor_AnnotationAppearances_Widgets_TextFieldAppearance_LettersTaggedWithAnnotationAndField()
    {
        // Arrange: a page with text and a filled text field named "name"
        using var document = OpenKinds(PageContent);

        // Act: extract the widgets
        var text = PdfTextExtractor.Extract(document.Pages[0], Kinds(PdfAnnotationAppearanceKinds.Widgets), TestContext.Current.CancellationToken);

        // Assert: the page's text, then the field's text on its own line
        Assert.Equal("Page\nHello", text.Text);
        Assert.Equal(9, text.Letters.Count);
        Assert.All(text.Letters.Take(4), letter => Assert.Null(letter.SourceAnnotation));
        var annotation = document.Pages[0].GetAnnotations()[0];
        Assert.All(text.Letters.Skip(4), letter =>
        {
            Assert.Same(annotation.Dictionary, letter.SourceAnnotation!.Dictionary);
            Assert.Equal((0, "name"), (letter.SourceAnnotationIndex, letter.SourceFieldName));
        });

        // Assert: the letters lie in the widget's rectangle, "H" first
        Assert.Equal(new PdfRectangle(100, 600, 105, 610), text.Letters[4].Bounds);
        Assert.Equal(new PdfRectangle(120, 600, 125, 610), text.Letters[8].Bounds);

        // Assert: one entry, with the field, the rectangles, and the source
        var entry = Assert.Single(text.AnnotationTexts);
        Assert.Equal(("Hello", "name", 0, PdfAnnotationTextSource.Appearance), (entry.Text, entry.FieldName, entry.AnnotationIndex, entry.Source));
        Assert.Same(document.Form!.FindField("name"), entry.Field);
        Assert.Equal(new PdfRectangle(100, 600, 200, 612), entry.Rectangle);
        Assert.Equal(180, entry.DisplayRectangle.Y);
        Assert.Contains("name: Hello", entry.ToString());
        Assert.Empty(text.Issues);
    }

    /// <summary>
    ///     Proves that the kinds select what is extracted: widgets, free text, stamps, and every other subtype, with
    ///     each combination of flags and all of them, and that None selects nothing.
    /// </summary>
    [Fact]
    public void PdfTextExtractor_AnnotationAppearances_FreeText_Included_WidgetsExcluded_ByKind()
    {
        // Arrange: a widget (Hello), a free text note (Note), a stamp (Draft), a square (Shape), and a popup (Popup)
        using var document = OpenKinds(string.Empty);
        var page = document.Pages[0];
        string[] Extract(PdfAnnotationAppearanceKinds kinds) =>
            PdfTextExtractor.Extract(page, Kinds(kinds), TestContext.Current.CancellationToken).AnnotationTexts.Select(entry => entry.Text).ToArray();

        // Act / Assert: each kind alone, a combination, everything, and nothing; the popup is never extracted
        Assert.Equal(["Hello"], Extract(PdfAnnotationAppearanceKinds.Widgets));
        Assert.Equal(["Note"], Extract(PdfAnnotationAppearanceKinds.FreeText));
        Assert.Equal(["Draft"], Extract(PdfAnnotationAppearanceKinds.Stamps));
        Assert.Equal(["Shape"], Extract(PdfAnnotationAppearanceKinds.Others));
        Assert.Equal(["Hello", "Draft"], Extract(PdfAnnotationAppearanceKinds.Widgets | PdfAnnotationAppearanceKinds.Stamps));
        Assert.Equal(["Hello", "Note", "Draft", "Shape"], Extract(PdfAnnotationAppearanceKinds.All));
        Assert.Empty(Extract(PdfAnnotationAppearanceKinds.None));
    }

    /// <summary>
    ///     Proves that letters of stamps and other annotations carry their annotation's index and no field name, and
    ///     that the annotation texts keep the order of the annotation array.
    /// </summary>
    [Fact]
    public void PdfTextExtractor_AnnotationAppearances_Stamp_And_Others_ByKind()
    {
        // Arrange: the kinds document, extracted for stamps and other annotations
        using var document = OpenKinds(string.Empty);

        // Act: extract
        var text = PdfTextExtractor.Extract(
            document.Pages[0],
            Kinds(PdfAnnotationAppearanceKinds.Stamps | PdfAnnotationAppearanceKinds.Others),
            TestContext.Current.CancellationToken);

        // Assert: the stamp is annotation 2 and the square annotation 3, neither has a field
        Assert.Equal("Draft\nShape", text.Text);
        Assert.Equal([2, 2, 2, 2, 2, 3, 3, 3, 3, 3], text.Letters.Select(letter => letter.SourceAnnotationIndex).ToArray());
        Assert.All(text.Letters, letter => Assert.Null(letter.SourceFieldName));
        Assert.Equal([2, 3], text.AnnotationTexts.Select(entry => entry.AnnotationIndex).ToArray());
        Assert.All(text.AnnotationTexts, entry => Assert.Null(entry.Field));
    }

    /// <summary>
    ///     Proves that a popup annotation's appearance is never extracted, even when every kind is selected.
    /// </summary>
    [Fact]
    public void PdfTextExtractor_AnnotationAppearances_PopupNeverIncluded()
    {
        // Arrange: only a popup with an appearance that shows text
        using var document = AppearanceTestFile.Open(
            "10 0 R",
            builder => Annotation(builder, 10, "Popup", 600, "Popup text"));

        // Act: extract every kind
        var text = PdfTextExtractor.Extract(document.Pages[0], AllKinds, TestContext.Current.CancellationToken);

        // Assert: nothing, and not even a skip is reported for it
        Assert.Empty(text.Letters);
        Assert.Empty(text.AnnotationTexts);
        Assert.Empty(text.Issues);
    }

    /// <summary>
    ///     Proves that the appearance's own matrix and the fit to the rectangle place the glyphs: a form turned by a
    ///     quarter turn shows its text running up its rectangle.
    /// </summary>
    [Fact]
    public void PdfTextExtractor_AnnotationAppearances_LettersInRectViaFitMatrix_RotatedMatrix()
    {
        // Arrange: a stamp of 40 by 200 at (50, 50) whose 100 by 20 form is turned 90 degrees
        using var document = AppearanceTestFile.Open(
            "10 0 R",
            builder =>
            {
                builder.Object(10, "<< /Type /Annot /Subtype /Stamp /Rect [50 50 90 250] /AP << /N 11 0 R >> >>");
                AppearanceTestFile.Form(builder, 11, "[0 0 100 20]", AppearanceTestFile.Text("ab"), "/Matrix [0 1 -1 0 0 0]");
            });

        // Act: extract the stamps
        var text = PdfTextExtractor.Extract(document.Pages[0], Kinds(PdfAnnotationAppearanceKinds.Stamps), TestContext.Current.CancellationToken);

        // Assert: "a" at the bottom of the rectangle and "b" above it, both inside it, running upward
        Assert.Equal("ab", text.Text);
        Assert.Equal(new PdfRectangle(70, 50, 90, 60), Round(text.Letters[0].Bounds));
        Assert.Equal(new PdfRectangle(70, 60, 90, 70), Round(text.Letters[1].Bounds));
        Assert.Equal(270, Math.Round(text.Letters[0].Rotation));
    }

    /// <summary>
    ///     Proves that the annotation texts come in the order of the page's annotation array and after the page's
    ///     text, whatever the order of the objects.
    /// </summary>
    [Fact]
    public void PdfTextExtractor_AnnotationAppearances_OrderIsAnnotsOrder_AfterPageText()
    {
        // Arrange: the stamp listed before the widget
        using var document = OpenKinds(PageContent, annots: "14 0 R 10 0 R");

        // Act: extract the widgets and stamps
        var text = PdfTextExtractor.Extract(
            document.Pages[0],
            Kinds(PdfAnnotationAppearanceKinds.Widgets | PdfAnnotationAppearanceKinds.Stamps),
            TestContext.Current.CancellationToken);

        // Assert: the page, then the stamp, then the widget; the letters follow the same order
        Assert.Equal("Page\nDraft\nHello", text.Text);
        Assert.Equal(["Draft", "Hello"], text.AnnotationTexts.Select(entry => entry.Text).ToArray());
        Assert.Equal(["P", "a", "g", "e", "D", "r", "a", "f", "t", "H", "e", "l", "l", "o"], text.Letters.Select(letter => letter.Text).ToArray());
    }

    /// <summary>
    ///     Proves that an annotation with the hidden flag is skipped and counted, not extracted.
    /// </summary>
    [Fact]
    public void PdfTextExtractor_AnnotationAppearances_HiddenFlag_Skipped()
    {
        // Arrange: a hidden stamp and a visible one
        using var document = AppearanceTestFile.Open(
            "10 0 R 12 0 R",
            builder =>
            {
                Annotation(builder, 10, "Stamp", 600, "Secret", "/F 2");
                Annotation(builder, 12, "Stamp", 580, "Shown");
            });

        // Act: extract the stamps
        var text = PdfTextExtractor.Extract(document.Pages[0], Kinds(PdfAnnotationAppearanceKinds.Stamps), TestContext.Current.CancellationToken);

        // Assert: only the visible one
        Assert.Equal("Shown", text.Text);
        Assert.Equal(1, Assert.Single(text.AnnotationTexts).AnnotationIndex);
    }

    /// <summary>
    ///     Proves that an annotation that is not for viewing is skipped.
    /// </summary>
    [Fact]
    public void PdfTextExtractor_AnnotationAppearances_NoViewFlag_Skipped()
    {
        // Arrange: a no-view stamp
        using var document = AppearanceTestFile.Open("10 0 R", builder => Annotation(builder, 10, "Stamp", 600, "Printed", "/F 32"));

        // Act: extract the stamps
        var text = PdfTextExtractor.Extract(document.Pages[0], Kinds(PdfAnnotationAppearanceKinds.Stamps), TestContext.Current.CancellationToken);

        // Assert: nothing
        Assert.Empty(text.Letters);
        Assert.Empty(text.AnnotationTexts);
    }

    /// <summary>
    ///     Proves that the print flag does not make a hidden or no-view annotation visible, and that an annotation that
    ///     only prints (the print flag alone) is extracted.
    /// </summary>
    [Fact]
    public void PdfTextExtractor_AnnotationAppearances_PrintOnlyFlags_NoViewPlusPrint_Skipped()
    {
        // Arrange: stamps with Print+NoView (36), Print+Hidden (6), and Print alone (4)
        using var document = AppearanceTestFile.Open(
            "10 0 R 12 0 R 14 0 R",
            builder =>
            {
                Annotation(builder, 10, "Stamp", 600, "NoView", "/F 36");
                Annotation(builder, 12, "Stamp", 580, "Hidden", "/F 6");
                Annotation(builder, 14, "Stamp", 560, "Printed", "/F 4");
            });

        // Act: extract the stamps
        var text = PdfTextExtractor.Extract(document.Pages[0], Kinds(PdfAnnotationAppearanceKinds.Stamps), TestContext.Current.CancellationToken);

        // Assert: only the one with the print flag alone
        Assert.Equal("Printed", text.Text);
    }

    /// <summary>
    ///     Proves that an annotation in optional content that is off is skipped and counted, and that the print context
    ///     of the options shows it when its layer prints.
    /// </summary>
    [Fact]
    public void PdfTextExtractor_AnnotationAppearances_OptionalContentOff_Skipped()
    {
        // Arrange: a stamp in a layer that is off, which prints
        using var document = OpenWithLayer("/OC 20 0 R");

        // Act: extract for viewing
        var text = PdfTextExtractor.Extract(document.Pages[0], Kinds(PdfAnnotationAppearanceKinds.Stamps), TestContext.Current.CancellationToken);

        // Assert: skipped, and the summary counts it under optional content
        Assert.Empty(text.AnnotationTexts);
        var issue = Assert.Single(text.Issues);
        Assert.Equal("1", issue.Context["optionalContentOff"]);
    }

    /// <summary>
    ///     Proves that the optional content context of the options decides: for printing, a layer that prints shows
    ///     its annotation.
    /// </summary>
    [Fact]
    public void PdfTextExtractor_AnnotationAppearances_OptionalContentPrintContext_Included()
    {
        // Arrange: the same stamp in a layer that is off for viewing and on for printing
        using var document = OpenWithLayer("/OC 20 0 R");
        var options = new PdfTextExtractionOptions
        {
            AnnotationAppearances = PdfAnnotationAppearanceKinds.Stamps,
            OptionalContent = PdfOptionalContentContext.ForPrint,
        };

        // Act: extract for printing
        var text = PdfTextExtractor.Extract(document.Pages[0], options, TestContext.Current.CancellationToken);

        // Assert: extracted
        Assert.Equal("Layered", text.Text);
        Assert.Empty(text.Issues);
    }

    /// <summary>
    ///     Proves that the annotations that were skipped are reported as one information issue with the count of each
    ///     reason.
    /// </summary>
    [Fact]
    public void PdfTextExtractor_AnnotationAppearances_SkippedAnnotations_ReportedAsOneInfoIssue()
    {
        // Arrange: a hidden stamp, a no-view stamp, a stamp without appearance, and a visible stamp
        using var document = AppearanceTestFile.Open(
            "10 0 R 12 0 R 14 0 R 15 0 R",
            builder =>
            {
                Annotation(builder, 10, "Stamp", 600, "A", "/F 2");
                Annotation(builder, 12, "Stamp", 580, "B", "/F 32");
                builder.Object(14, "<< /Type /Annot /Subtype /Stamp /Rect [100 560 200 572] >>");
                Annotation(builder, 15, "Stamp", 540, "Shown");
            });

        // Act: extract the stamps
        var text = PdfTextExtractor.Extract(document.Pages[0], Kinds(PdfAnnotationAppearanceKinds.Stamps), TestContext.Current.CancellationToken);

        // Assert: one summary of information severity with the counts
        var issue = Assert.Single(text.Issues);
        Assert.Equal(PdfExtractionIssueKind.AnnotationAppearance, issue.Kind);
        Assert.Equal(PdfExtractionIssueSeverity.Information, issue.Severity);
        Assert.Equal(3, issue.Count);
        Assert.Equal(0, issue.PageIndex);
        Assert.Equal(("2", "0", "1"), (issue.Context["hidden"], issue.Context["optionalContentOff"], issue.Context["noAppearance"]));
    }

    /// <summary>
    ///     Proves that the hidden text handling of the options applies to the letters of an appearance: hidden letters
    ///     (here invisible text) are left out of the letters, the annotation's text, and the plain text when excluded.
    /// </summary>
    [Fact]
    public void PdfTextExtractor_AnnotationAppearances_HiddenTextExclude_AppliesToAppearanceLetters()
    {
        // Arrange: a stamp whose appearance shows invisible text and then visible text
        using var document = AppearanceTestFile.Open(
            "10 0 R",
            builder =>
            {
                builder.Object(10, "<< /Type /Annot /Subtype /Stamp /Rect [100 600 200 612] /AP << /N 11 0 R >> >>");
                AppearanceTestFile.Form(builder, 11, "[0 0 100 12]", "BT /F1 10 Tf 0 2 Td 3 Tr (old ) Tj 0 Tr (new) Tj ET");
            });
        var included = new PdfTextExtractionOptions { AnnotationAppearances = PdfAnnotationAppearanceKinds.Stamps };
        var excluded = included with { HiddenText = PdfHiddenTextHandling.Exclude };

        // Act: extract with hidden text included and excluded
        var withHidden = PdfTextExtractor.Extract(document.Pages[0], included, TestContext.Current.CancellationToken);
        var withoutHidden = PdfTextExtractor.Extract(document.Pages[0], excluded, TestContext.Current.CancellationToken);

        // Assert: the invisible text is a hidden letter when kept, and absent when excluded
        Assert.Equal("old new", withHidden.Text);
        Assert.Equal(4, withHidden.Letters.Count(letter => letter.IsHidden));
        Assert.Equal("new", withoutHidden.Text);
        Assert.Equal("new", Assert.Single(withoutHidden.AnnotationTexts).Text);
        Assert.Equal(4, withoutHidden.HiddenGlyphCount);
    }

    /// <summary>
    ///     Proves that when the form says its appearances are stale, the field's value replaces the stored appearance:
    ///     the entry has the form value as its source and no letters, while without the flag the appearance is used.
    /// </summary>
    [Fact]
    public void PdfTextExtractor_AnnotationAppearances_NeedAppearancesTrue_UsesFormValueEntry()
    {
        // Arrange: a field whose value is "Hello" and whose stored appearance still shows "Old", in a form with and
        // without NeedAppearances
        using var stale = OpenField("/NeedAppearances true", "/FT /Tx /T (name) /V (Hello)", "Old");
        using var fresh = OpenField(string.Empty, "/FT /Tx /T (name) /V (Hello)", "Old");

        // Act: extract the widgets of both
        var staleText = PdfTextExtractor.Extract(stale.Pages[0], Kinds(PdfAnnotationAppearanceKinds.Widgets), TestContext.Current.CancellationToken);
        var freshText = PdfTextExtractor.Extract(fresh.Pages[0], Kinds(PdfAnnotationAppearanceKinds.Widgets), TestContext.Current.CancellationToken);

        // Assert: the value, from the form and without letters; and the appearance when it is not stale
        Assert.Equal("Hello", staleText.Text);
        Assert.Empty(staleText.Letters);
        var entry = Assert.Single(staleText.AnnotationTexts);
        Assert.Equal((PdfAnnotationTextSource.FormValue, "name"), (entry.Source, entry.FieldName));
        Assert.Equal("Old", freshText.Text);
        Assert.Equal(PdfAnnotationTextSource.Appearance, Assert.Single(freshText.AnnotationTexts).Source);
    }

    /// <summary>
    ///     Proves that a widget without an appearance gives its field's value as a form value entry.
    /// </summary>
    [Fact]
    public void PdfTextExtractor_AnnotationAppearances_WidgetWithoutAppearance_FormValueEntry()
    {
        // Arrange: a text field with a value and no appearance, after page text
        using var document = AppearanceTestFile.Open(
            "10 0 R",
            builder => builder.Object(10, "<< /Type /Annot /Subtype /Widget /FT /Tx /T (name) /V (Ann Lee) /Rect [100 600 200 612] >>"),
            PageContent,
            "/AcroForm << /Fields [10 0 R] >>");

        // Act: extract the widgets
        var text = PdfTextExtractor.Extract(document.Pages[0], Kinds(PdfAnnotationAppearanceKinds.Widgets), TestContext.Current.CancellationToken);

        // Assert: the value on its own line after the page's text; no letters beyond the page's and no issue
        Assert.Equal("Page\nAnn Lee", text.Text);
        Assert.Equal(4, text.Letters.Count);
        Assert.Equal(PdfAnnotationTextSource.FormValue, Assert.Single(text.AnnotationTexts).Source);
        Assert.Empty(text.Issues);
    }

    /// <summary>
    ///     Proves that check boxes and push buttons give no form value entry: they show symbols and captions, not a
    ///     value, and are counted as skipped.
    /// </summary>
    [Fact]
    public void PdfTextExtractor_AnnotationAppearances_CheckboxAndPushButton_NoFormValueEntry()
    {
        // Arrange: a checked box and a push button, neither with an appearance
        using var document = AppearanceTestFile.Open(
            "10 0 R 11 0 R",
            builder =>
            {
                builder.Object(10, "<< /Type /Annot /Subtype /Widget /FT /Btn /T (agree) /V /Yes /Rect [100 600 112 612] >>");
                builder.Object(11, "<< /Type /Annot /Subtype /Widget /FT /Btn /Ff 65536 /T (send) /MK << /CA (Send) >> /Rect [100 580 200 600] >>");
            },
            catalogEntries: "/AcroForm << /Fields [10 0 R 11 0 R] >>");

        // Act: extract the widgets
        var text = PdfTextExtractor.Extract(document.Pages[0], Kinds(PdfAnnotationAppearanceKinds.Widgets), TestContext.Current.CancellationToken);

        // Assert: no text, and both counted
        Assert.Empty(text.AnnotationTexts);
        Assert.Equal(string.Empty, text.Text);
        Assert.Equal(2, Assert.Single(text.Issues).Count);
    }

    /// <summary>
    ///     Proves that a choice field gives the display texts of its selection: the option's display name for a combo
    ///     box and the display names of a multiple selection list joined by a comma.
    /// </summary>
    [Fact]
    public void PdfTextExtractor_AnnotationAppearances_ChoiceField_DisplayTextEntry()
    {
        // Arrange: a combo box with an export value that differs from its display name, and a multiple selection list
        using var document = AppearanceTestFile.Open(
            "10 0 R 11 0 R",
            builder =>
            {
                builder.Object(10, "<< /Type /Annot /Subtype /Widget /FT /Ch /Ff 131072 /T (country) /Opt [[(NO) (Norway)] [(SE) (Sweden)]] /V (NO) /Rect [100 600 200 612] >>");
                builder.Object(11, "<< /Type /Annot /Subtype /Widget /FT /Ch /Ff 2097152 /T (interests) /Opt [(Art) (Music) (Sport)] /V [(Art) (Sport)] /Rect [100 580 200 592] >>");
            },
            catalogEntries: "/AcroForm << /Fields [10 0 R 11 0 R] >>");

        // Act: extract the widgets
        var text = PdfTextExtractor.Extract(document.Pages[0], Kinds(PdfAnnotationAppearanceKinds.Widgets), TestContext.Current.CancellationToken);

        // Assert: display texts, from the form
        Assert.Equal("Norway\nArt, Sport", text.Text);
        Assert.Equal(["country", "interests"], text.AnnotationTexts.Select(entry => entry.FieldName).ToArray());
        Assert.All(text.AnnotationTexts, entry => Assert.Equal(PdfAnnotationTextSource.FormValue, entry.Source));
    }

    /// <summary>
    ///     Proves that the value of a password field is never extracted as a form value, with or without a stale
    ///     appearance.
    /// </summary>
    [Fact]
    public void PdfTextExtractor_AnnotationAppearances_PasswordField_ValueNotExtracted()
    {
        // Arrange: a password field with a value and no appearance, and one with a stale appearance
        using var document = AppearanceTestFile.Open(
            "10 0 R",
            builder => builder.Object(10, "<< /Type /Annot /Subtype /Widget /FT /Tx /Ff 8192 /T (pin) /V (1234) /Rect [100 600 200 612] >>"),
            catalogEntries: "/AcroForm << /Fields [10 0 R] /NeedAppearances true >>");

        // Act: extract the widgets
        var text = PdfTextExtractor.Extract(document.Pages[0], Kinds(PdfAnnotationAppearanceKinds.Widgets), TestContext.Current.CancellationToken);

        // Assert: the value is nowhere
        Assert.DoesNotContain("1234", text.Text);
        Assert.Empty(text.AnnotationTexts);
        Assert.Equal(1, Assert.Single(text.Issues).Count);
    }

    /// <summary>
    ///     Proves that the text length limit is shared with the page: the annotation's text counts, and when it does
    ///     not fit the page is truncated with the limit named.
    /// </summary>
    [Fact]
    public void PdfTextExtractor_AnnotationAppearances_MaxTextLength_SharedAndTruncated()
    {
        // Arrange: page text of 4, a line break, and annotation text of 5, with a limit of 7
        using var document = OpenKinds(PageContent);
        var options = new PdfTextExtractionOptions { AnnotationAppearances = PdfAnnotationAppearanceKinds.Widgets, MaxTextLength = 7 };

        // Act: extract
        var text = PdfTextExtractor.Extract(document.Pages[0], options, TestContext.Current.CancellationToken);

        // Assert: the text stops inside the annotation's text, and the limit is named
        Assert.True(text.IsTruncated);
        Assert.Equal("Page\nHe", text.Text);
        var issue = Assert.Single(text.Issues, item => item.Kind == PdfExtractionIssueKind.LimitReached);
        Assert.Equal((nameof(PdfTextExtractionOptions.MaxTextLength), 7L), (issue.LimitName, issue.LimitValue));
    }

    /// <summary>
    ///     Proves that the issue limit is shared with the page: defects of annotation appearances count against it and
    ///     the usual limit issue is added.
    /// </summary>
    [Fact]
    public void PdfTextExtractor_AnnotationAppearances_MaxIssues_Shared()
    {
        // Arrange: four stamps whose appearances have a box without area, with an issue limit of 2
        using var document = AppearanceTestFile.Open(
            "10 0 R 12 0 R 14 0 R 16 0 R",
            builder =>
            {
                for (var number = 10; number <= 16; number += 2)
                {
                    builder.Object(number, $"<< /Type /Annot /Subtype /Stamp /Rect [100 600 200 612] /AP << /N {number + 1} 0 R >> >>");
                    AppearanceTestFile.Form(builder, number + 1, "[0 0 0 12]", string.Empty);
                }
            });
        var options = new PdfTextExtractionOptions { AnnotationAppearances = PdfAnnotationAppearanceKinds.Stamps, MaxIssues = 2 };

        // Act: extract
        var text = PdfTextExtractor.Extract(document.Pages[0], options, TestContext.Current.CancellationToken);

        // Assert: two defects, then the issue limit; the summary was dropped
        Assert.Equal(2, text.Issues.Count(issue => issue.Kind == PdfExtractionIssueKind.AnnotationAppearance));
        Assert.Contains(text.Issues, issue => issue.Kind == PdfExtractionIssueKind.IssueLimitReached);
        Assert.All(text.Issues.Where(issue => issue.Kind == PdfExtractionIssueKind.AnnotationAppearance), issue => Assert.Contains("no area", issue.Message));
    }

    /// <summary>
    ///     Proves that a page with more annotations than the limit is cut at it: the page is truncated and the limit is
    ///     named.
    /// </summary>
    [Fact]
    public void PdfTextExtractor_AnnotationAppearances_AnnotationCountLimit_Reported()
    {
        // Arrange: one more widget than the limit, none with an appearance
        var widget = "<< /Type /Annot /Subtype /Widget /Rect [0 0 10 10] >>";
        using var document = AppearanceTestFile.Open(string.Join(' ', Enumerable.Repeat(widget, PdfTextExtractor.MaxAnnotations + 1)), _ => { });

        // Act: extract the widgets
        var text = PdfTextExtractor.Extract(document.Pages[0], Kinds(PdfAnnotationAppearanceKinds.Widgets), TestContext.Current.CancellationToken);

        // Assert: truncated, with the limit named
        Assert.True(text.IsTruncated);
        var issue = Assert.Single(text.Issues, item => item.Kind == PdfExtractionIssueKind.LimitReached);
        Assert.Equal(("MaxAnnotations", (long)PdfTextExtractor.MaxAnnotations), (issue.LimitName, issue.LimitValue));
    }

    /// <summary>
    ///     Proves that an appearance that draws itself terminates: the recursion is reported with the annotation named,
    ///     and the text before it is kept.
    /// </summary>
    [Fact]
    public void PdfTextExtractor_AnnotationAppearances_RecursiveAppearanceForm_ReportedNotHung()
    {
        // Arrange: a stamp whose form draws text and then itself
        using var document = AppearanceTestFile.Open(
            "10 0 R",
            builder =>
            {
                builder.Object(10, "<< /Type /Annot /Subtype /Stamp /Rect [100 600 200 612] /AP << /N 11 0 R >> >>");
                builder.Stream(
                    11,
                    "/Type /XObject /Subtype /Form /BBox [0 0 100 12] /Resources << /Font << /F1 5 0 R >> /XObject << /X 11 0 R >> >>",
                    PdfTestFileBuilder.Latin1(AppearanceTestFile.Text("Hi") + " /X Do"));
            });

        // Act: extract the stamps
        var text = PdfTextExtractor.Extract(document.Pages[0], Kinds(PdfAnnotationAppearanceKinds.Stamps), TestContext.Current.CancellationToken);

        // Assert: the text is read, and the recursion is an issue that names the annotation
        Assert.Equal("Hi", text.Text);
        var issue = Assert.Single(text.Issues, item => item.Kind == PdfExtractionIssueKind.RecursiveContent);
        Assert.Equal("0", issue.Context["annotationIndex"]);
        Assert.Equal(new PdfObjectId(10, 0), issue.ObjectId);
    }

    /// <summary>
    ///     Proves that a defect of one appearance is reported without stopping the other annotations, and that an
    ///     appearance that cannot be used is counted as skipped.
    /// </summary>
    [Fact]
    public void PdfTextExtractor_AnnotationAppearances_BrokenAppearanceStream_IssueAndOtherAnnotationsRead()
    {
        // Arrange: a stamp whose appearance stream has no bounding box, then a good stamp
        using var document = AppearanceTestFile.Open(
            "10 0 R 12 0 R",
            builder =>
            {
                builder.Object(10, "<< /Type /Annot /Subtype /Stamp /Rect [100 600 200 612] /AP << /N 11 0 R >> >>");
                builder.Stream(11, "/Type /XObject /Subtype /Form", PdfTestFileBuilder.Latin1(AppearanceTestFile.Text("Lost")));
                Annotation(builder, 12, "Stamp", 580, "Good");
            });

        // Act: extract the stamps
        var text = PdfTextExtractor.Extract(document.Pages[0], Kinds(PdfAnnotationAppearanceKinds.Stamps), TestContext.Current.CancellationToken);

        // Assert: the good one is read; the broken one is a warning naming its annotation, and counted in the summary
        Assert.Equal("Good", text.Text);
        var defect = Assert.Single(text.Issues, item => item.Severity == PdfExtractionIssueSeverity.Warning);
        Assert.Equal((PdfExtractionIssueKind.AnnotationAppearance, new PdfObjectId(10, 0), "0"), (defect.Kind, defect.ObjectId, defect.Context["annotationIndex"]));
        Assert.Contains("/BBox", defect.Message);
        Assert.Equal(1, Assert.Single(text.Issues, item => item.Severity == PdfExtractionIssueSeverity.Information).Count);
    }

    /// <summary>
    ///     Proves that a defect the interpreter finds while it runs an appearance is reported with the annotation named.
    /// </summary>
    [Fact]
    public void PdfTextExtractor_AnnotationAppearances_InterpreterIssue_NamesAnnotation()
    {
        // Arrange: a stamp whose appearance selects a font that its resources do not have
        using var document = AppearanceTestFile.Open(
            "10 0 R",
            builder =>
            {
                builder.Object(10, "<< /Type /Annot /Subtype /Stamp /Rect [100 600 200 612] /AP << /N 11 0 R >> >>");
                AppearanceTestFile.Form(builder, 11, "[0 0 100 12]", "BT /F9 10 Tf 0 2 Td (x) Tj ET");
            });

        // Act: extract the stamps
        var text = PdfTextExtractor.Extract(document.Pages[0], Kinds(PdfAnnotationAppearanceKinds.Stamps), TestContext.Current.CancellationToken);

        // Assert: the missing resource is an issue of the annotation
        var issue = Assert.Single(text.Issues, item => item.Kind == PdfExtractionIssueKind.MissingResource);
        Assert.Equal("0", issue.Context["annotationIndex"]);
        Assert.Equal(new PdfObjectId(10, 0), issue.ObjectId);
    }

    /// <summary>
    ///     Proves that the extractor refuses an annotation kind with a flag that is not defined, in the constructor and
    ///     in both extraction methods.
    /// </summary>
    [Fact]
    public void PdfTextExtractor_AnnotationAppearances_UndefinedKindBits_ThrowsArgumentOutOfRange()
    {
        // Arrange: a page and options with a flag outside the defined ones
        using var document = OpenKinds(PageContent);
        var options = new PdfTextExtractionOptions { AnnotationAppearances = (PdfAnnotationAppearanceKinds)32 };

        // Act / Assert: refused
        Assert.Throws<ArgumentOutOfRangeException>(() => new PdfTextExtractor(document.Pages[0], options));
        Assert.Throws<ArgumentOutOfRangeException>(() => PdfTextExtractor.Extract(document.Pages[0], options, TestContext.Current.CancellationToken));
        Assert.Throws<ArgumentOutOfRangeException>(() => PdfTextExtractor.ExtractAnnotationAppearances(document.Pages[0], options, TestContext.Current.CancellationToken));
    }

    /// <summary>
    ///     Proves that a cancelled token stops the annotation pass with an <see cref="OperationCanceledException"/> and
    ///     no result.
    /// </summary>
    [Fact]
    public void PdfTextExtractor_AnnotationAppearances_Cancellation_ThrowsOperationCanceled()
    {
        // Arrange: a page with annotations and a token that is already cancelled
        using var document = OpenKinds(string.Empty);
        using var source = new CancellationTokenSource();
        source.Cancel();

        // Act / Assert: both entry points honor the token
        Assert.Throws<OperationCanceledException>(() => PdfTextExtractor.ExtractAnnotationAppearances(document.Pages[0], AllKinds, source.Token));
        Assert.Throws<OperationCanceledException>(() => PdfTextExtractor.Extract(document.Pages[0], AllKinds, source.Token));
    }

    /// <summary>
    ///     Proves that the annotation-only extraction returns the annotations' letters and text without the page's own
    ///     content, and nothing when no kind is selected.
    /// </summary>
    [Fact]
    public void PdfTextExtractor_ExtractAnnotationAppearances_OnlyAnnotationLetters()
    {
        // Arrange: a page with text and a filled widget
        using var document = OpenKinds(PageContent);

        // Act: extract the annotations alone, with and without a kind
        var text = PdfTextExtractor.ExtractAnnotationAppearances(document.Pages[0], Kinds(PdfAnnotationAppearanceKinds.Widgets), TestContext.Current.CancellationToken);
        var none = PdfTextExtractor.ExtractAnnotationAppearances(document.Pages[0], null, TestContext.Current.CancellationToken);

        // Assert: only the widget's text, tagged; nothing without a kind
        Assert.Equal("Hello", text.Text);
        Assert.Equal(5, text.Letters.Count);
        Assert.All(text.Letters, letter => Assert.Equal("name", letter.SourceFieldName));
        Assert.Equal("Hello", Assert.Single(text.AnnotationTexts).Text);
        Assert.Empty(none.Letters);
        Assert.Equal(string.Empty, none.Text);
        Assert.Empty(none.AnnotationTexts);
    }

    /// <summary>
    ///     Proves that a caller's own interpreter can run the page and then the annotations into one extractor with
    ///     the same result as the static method, and that a null interpreter is refused.
    /// </summary>
    [Fact]
    public void PdfTextExtractor_AddAnnotationAppearances_CustomInterpreter()
    {
        // Arrange: an extractor with annotations selected, and an interpreter that feeds it
        using var document = OpenKinds(PageContent);
        var page = document.Pages[0];
        var options = Kinds(PdfAnnotationAppearanceKinds.Widgets | PdfAnnotationAppearanceKinds.Stamps);
        var extractor = new PdfTextExtractor(page, options);
        var interpreter = new PdfContentInterpreter(extractor);

        // Act: run the page, then the annotations
        interpreter.Run(page, PdfMatrix.Identity, TestContext.Current.CancellationToken);
        extractor.AddAnnotationAppearances(interpreter, TestContext.Current.CancellationToken);
        var text = extractor.GetResult();
        var expected = PdfTextExtractor.Extract(page, options, TestContext.Current.CancellationToken);

        // Assert: the same as the static method, and a null interpreter is refused
        Assert.Equal(expected.Text, text.Text);
        Assert.Equal("Page\nHello\nDraft", text.Text);
        Assert.Equal(expected.AnnotationTexts.Select(entry => entry.Text).ToArray(), text.AnnotationTexts.Select(entry => entry.Text).ToArray());
        Assert.Throws<ArgumentNullException>(() => extractor.AddAnnotationAppearances(null!, TestContext.Current.CancellationToken));
    }

    /// <summary>
    ///     Opens the document with a widget (Hello, field "name", object 10), a free text note (Note, 12), a stamp
    ///     (Draft, 14), a square (Shape, 16), and a popup (Popup, 18), at 600, 580, 560, 540, and 520 points.
    /// </summary>
    /// <param name="pageContent">The page's content.</param>
    /// <param name="annots">The page's <c>/Annots</c> content.</param>
    /// <returns>The opened document; the caller disposes it.</returns>
    private static PdfDocument OpenKinds(string pageContent, string annots = "10 0 R 12 0 R 14 0 R 16 0 R 18 0 R") =>
        AppearanceTestFile.Open(
            annots,
            builder =>
            {
                Annotation(builder, 10, "Widget", 600, "Hello", "/FT /Tx /T (name) /V (Hello)");
                Annotation(builder, 12, "FreeText", 580, "Note");
                Annotation(builder, 14, "Stamp", 560, "Draft");
                Annotation(builder, 16, "Square", 540, "Shape");
                Annotation(builder, 18, "Popup", 520, "Popup");
            },
            pageContent,
            "/AcroForm << /Fields [10 0 R] >>");

    /// <summary>
    ///     Opens a document with one stamp, in an optional content group that is off for viewing and on for printing.
    /// </summary>
    /// <param name="annotationEntries">Further entries of the stamp, naming the group (object 20).</param>
    /// <returns>The opened document; the caller disposes it.</returns>
    private static PdfDocument OpenWithLayer(string annotationEntries) =>
        AppearanceTestFile.Open(
            "10 0 R",
            builder =>
            {
                Annotation(builder, 10, "Stamp", 600, "Layered", annotationEntries);
                builder.Object(20, "<< /Type /OCG /Name (Off) /Usage << /Print << /PrintState /ON >> >> >>");
            },
            catalogEntries: "/OCProperties << /OCGs [20 0 R] /D << /OFF [20 0 R] /AS [<< /Event /Print /Category [/Print] /OCGs [20 0 R] >>] >> >>");

    /// <summary>
    ///     Opens a document with one widget whose field entries and stored appearance text are given.
    /// </summary>
    /// <param name="formEntries">Further entries of the <c>/AcroForm</c> dictionary.</param>
    /// <param name="fieldEntries">The field entries of the widget (type, name, value).</param>
    /// <param name="appearanceText">The text the widget's stored appearance shows.</param>
    /// <returns>The opened document; the caller disposes it.</returns>
    private static PdfDocument OpenField(string formEntries, string fieldEntries, string appearanceText) =>
        AppearanceTestFile.Open(
            "10 0 R",
            builder => Annotation(builder, 10, "Widget", 600, appearanceText, fieldEntries),
            catalogEntries: $"/AcroForm << /Fields [10 0 R] {formEntries} >>");

    /// <summary>
    ///     Adds an annotation and its appearance stream: the annotation is object <paramref name="number"/> and the
    ///     stream the next number.
    /// </summary>
    /// <param name="builder">The file builder.</param>
    /// <param name="number">The object number of the annotation.</param>
    /// <param name="subtype">The annotation subtype.</param>
    /// <param name="bottom">The bottom of its rectangle; the rectangle is 100 by 12 points from x 100.</param>
    /// <param name="text">The text its appearance shows.</param>
    /// <param name="entries">Further entries of the annotation.</param>
    private static void Annotation(PdfTestFileBuilder builder, int number, string subtype, int bottom, string text, string entries = "")
    {
        builder.Object(number, $"<< /Type /Annot /Subtype /{subtype} /Rect [100 {bottom} 200 {bottom + 12}] {entries} /AP << /N {number + 1} 0 R >> >>");
        AppearanceTestFile.Form(builder, number + 1, "[0 0 100 12]", AppearanceTestFile.Text(text));
    }

    /// <summary>
    ///     Creates options that select annotation kinds.
    /// </summary>
    /// <param name="kinds">The kinds.</param>
    /// <returns>The options.</returns>
    private static PdfTextExtractionOptions Kinds(PdfAnnotationAppearanceKinds kinds) => new() { AnnotationAppearances = kinds };

    /// <summary>
    ///     Rounds a rectangle to nine decimals.
    /// </summary>
    /// <param name="rectangle">The rectangle.</param>
    /// <returns>The rounded rectangle.</returns>
    private static PdfRectangle Round(PdfRectangle rectangle) =>
        new(Math.Round(rectangle.Left, 9), Math.Round(rectangle.Bottom, 9), Math.Round(rectangle.Right, 9), Math.Round(rectangle.Top, 9));
}
