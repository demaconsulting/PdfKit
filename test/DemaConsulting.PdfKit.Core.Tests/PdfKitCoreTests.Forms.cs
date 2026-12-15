using DemaConsulting.PdfKit.Core.Tests.TestSupport;
using DemaConsulting.PdfKit.Objects;

namespace DemaConsulting.PdfKit.Core.Tests;

/// <summary>
///     System-level tests of the interactive form (AcroForm) read API.
/// </summary>
/// <remarks>
///     Like the other system tests, each test uses only the public API on a whole PDF file written by the independent
///     <see cref="PdfTestFileBuilder"/> in PDF syntax and opened with <see cref="PdfDocument"/>: a filled application
///     form with a text field, check boxes, a radio group, a combo box, a multiple-selection list, a push button, and a
///     signature field, spread over two pages.
/// </remarks>
public partial class PdfKitCoreTests
{
    /// <summary>
    ///     Proves that a filled form file is read end to end: the fields with their types and values, the export values
    ///     of buttons, the selections of lists, and the widgets with their pages and rectangles; and that a file without
    ///     a form has none.
    /// </summary>
    [Fact]
    public void PdfKitCore_Form_FilledFile_FieldsValuesAndWidgets()
    {
        // Arrange: the filled application form, and a file without a form
        const string widget = "/Subtype /Widget /Rect [72 700 272 720]";
        const string yesAppearance = "/AP << /N << /Yes 99 0 R /Off 99 0 R >> >>";
        using var document = FormTestFile.Open(
            "<< /Fields [10 0 R 11 0 R 12 0 R 13 0 R 14 0 R 17 0 R 18 0 R 19 0 R] /DA (/Helv 0 Tf 0 g) /DR << /Font << /Helv 99 0 R >> >> /SigFlags 3 >>",
            [
                $"<< /T (name) /FT /Tx /V (Ann Lee) /MaxLen 40 /P 3 0 R {widget} >>",
                $"<< /T (newsletter) /FT /Btn /V /Yes /AS /Yes {yesAppearance} /P 3 0 R {widget} >>",
                $"<< /T (terms) /FT /Btn /V /Off /AS /Off {yesAppearance} /P 3 0 R {widget} >>",
                $"<< /T (country) /FT /Ch /Ff 131072 /Opt [[(NO) (Norway)] [(SE) (Sweden)]] /V (NO) /P 4 0 R {widget} >>",
                "<< /T (plan) /FT /Btn /Ff 32768 /Opt [(Basic) (Pro)] /V /1 /Kids [15 0 R 16 0 R] >>",
                "<< /Parent 14 0 R /P 4 0 R /Subtype /Widget /Rect [72 600 92 620] /AS /Off /AP << /N << /0 99 0 R /Off 99 0 R >> >> >>",
                "<< /Parent 14 0 R /P 4 0 R /Subtype /Widget /Rect [102 600 122 620] /AS /1 /AP << /N << /1 99 0 R /Off 99 0 R >> >> >>",
                $"<< /T (interests) /FT /Ch /Ff 2097152 /Opt [(Art) (Music) (Sport)] /V [(Art) (Sport)] /P 4 0 R {widget} >>",
                $"<< /T (submit) /FT /Btn /Ff 65536 /MK << /CA (Send) >> /P 4 0 R {widget} >>",
                $"<< /T (signature) /FT /Sig /V << /Type /Sig /Filter /Adobe.PPKLite >> /P 4 0 R {widget} >>",
            ],
            ["10 0 R 11 0 R 12 0 R", "13 0 R 15 0 R 16 0 R 17 0 R 18 0 R 19 0 R"]);
        using var plain = FormTestFile.Open(null, []);

        // Act: read the form
        var form = document.Form;

        // Assert: the fields in tree order, with the counts and form-level entries
        Assert.Equal(
            ["name", "newsletter", "terms", "country", "plan", "interests", "submit", "signature"],
            form.Fields.Select(field => field.FullName).ToArray());
        Assert.Equal((5, 1, 3), (form.FilledFieldCount, form.SignedFieldCount, form.SignatureFlags));
        Assert.Equal("/Helv 0 Tf 0 g", form.DefaultAppearance);
        Assert.Empty(form.Issues);

        // Assert: text and button values
        Assert.Equal(("Ann Lee", 40), (form.FindField("name")!.Value, form.FindField("name")!.MaxLength));
        Assert.Equal("Yes", form.FindField("newsletter")!.ExportValue);
        Assert.False(form.FindField("terms")!.IsChecked);
        Assert.Equal("Pro", form.FindField("plan")!.ExportValue);

        // Assert: choice values
        Assert.Equal(["NO"], form.FindField("country")!.SelectedValues);
        Assert.Equal(["Norway"], form.FindField("country")!.SelectedDisplayValues);
        Assert.Equal(["Art", "Sport"], form.FindField("interests")!.SelectedValues);

        // Assert: widgets with pages and rectangles, and the signature
        Assert.Equal(0, form.FindField("name")!.Widgets[0].PageIndex);
        Assert.Equal([1, 1], form.FindField("plan")!.Widgets.Select(item => item.PageIndex).ToArray());
        Assert.Equal(new PdfRectangle(72, 700, 272, 720), form.FindField("interests")!.Widgets[0].Rectangle);
        Assert.Equal("Send", form.FindField("submit")!.Widgets[0].NormalCaption);
        Assert.True(form.FindField("signature")!.HasValue);
        Assert.False(plain.Form.IsPresent);
        Assert.Empty(plain.Form.Fields);
    }

    /// <summary>
    ///     Proves that the appearance streams of an annotation file are selected and mapped end to end: a check box in
    ///     each state takes the stream its state names, a button without a state takes the one its field's value names,
    ///     a rollover that is missing is the normal appearance, and a rotated form is fitted to its rectangle.
    /// </summary>
    [Fact]
    public void PdfKitCore_AnnotationAppearance_WidgetStates_SelectedAndMapped()
    {
        // Arrange: a checked and an unchecked box with states, a box with only a field value, and a rotated stamp
        using var document = AppearanceTestFile.Open(
            "10 0 R 11 0 R 12 0 R 13 0 R",
            builder =>
            {
                const string states = "/AP << /N << /Yes 20 0 R /Off 21 0 R >> >>";
                builder.Object(10, $"<< /Type /Annot /Subtype /Widget /FT /Btn /T (a) /Rect [100 600 112 612] /AS /Yes {states} >>");
                builder.Object(11, $"<< /Type /Annot /Subtype /Widget /FT /Btn /T (b) /Rect [100 580 112 592] /AS /Off {states} >>");
                builder.Object(12, $"<< /Type /Annot /Subtype /Widget /FT /Btn /T (c) /V /Yes /Rect [100 560 112 572] {states} >>");
                builder.Object(13, "<< /Type /Annot /Subtype /Stamp /Rect [50 50 90 250] /AP << /N 22 0 R >> >>");
                AppearanceTestFile.Form(builder, 20, "[0 0 12 12]", string.Empty);
                AppearanceTestFile.Form(builder, 21, "[0 0 12 12]", string.Empty);
                AppearanceTestFile.Form(builder, 22, "[0 0 100 20]", string.Empty, "/Matrix [0 1 -1 0 0 0]");
            },
            catalogEntries: "/AcroForm << /Fields [10 0 R 11 0 R 12 0 R] >>");
        var annotations = document.Pages[0].GetAnnotations();

        // Act: select the appearances
        var selected = annotations.Take(3).Select(annotation => annotation.GetAppearance()).ToArray();
        var rollover = annotations[0].GetAppearance(PdfAppearanceKind.Rollover);
        var stamp = annotations[3].GetAppearance()!;

        // Assert: the stream of each state, and the fallback of the missing rollover
        Assert.Equal(["Yes", "Off", "Yes"], selected.Select(appearance => appearance?.State).ToArray());
        Assert.Equal((PdfAppearanceKind.Normal, true, "Yes"), (rollover!.Kind, rollover.IsFallback, rollover.State));

        // Assert: the stamp's turned form is fitted: the form's right end is at the top of the rectangle
        Assert.Equal(new PdfMatrix(0, 2, -2, 0, 90, 50), stamp.FormToPageMatrix);
    }

    /// <summary>
    ///     Proves that annotation text is extracted end to end only on request: by default the file's text is the
    ///     page's, and with the option on the filled form's text has its letters tagged with the annotation and the
    ///     field, in the widget's rectangle, listed in the annotation texts after the page text.
    /// </summary>
    [Fact]
    public void PdfKitCore_ExtractAnnotationText_FilledForm_OptInTaggedLetters()
    {
        // Arrange: a page of text and a filled text field named "applicant.name"
        using var document = AppearanceTestFile.Open(
            "10 0 R",
            builder =>
            {
                builder.Object(10, "<< /Type /Annot /Subtype /Widget /FT /Tx /T (name) /Parent 12 0 R /V (Ann) /Rect [100 600 200 612] /AP << /N 11 0 R >> >>");
                AppearanceTestFile.Form(builder, 11, "[0 0 100 12]", AppearanceTestFile.Text("Ann"));
                builder.Object(12, "<< /T (applicant) /Kids [10 0 R] >>");
            },
            "BT /F1 10 Tf 72 700 Td (Name:) Tj ET",
            "/AcroForm << /Fields [12 0 R] >>");
        var page = document.Pages[0];

        // Act: extract by default and with annotations selected
        var plain = PdfTextExtractor.Extract(page, null, TestContext.Current.CancellationToken);
        var tagged = PdfTextExtractor.Extract(page, new PdfTextExtractionOptions { AnnotationAppearances = PdfAnnotationAppearanceKinds.All }, TestContext.Current.CancellationToken);

        // Assert: by default only the page's text
        Assert.Equal("Name:", plain.Text);
        Assert.Empty(plain.AnnotationTexts);

        // Assert: with the option, the field's text follows, tagged and placed in the widget
        Assert.Equal("Name:\nAnn", tagged.Text);
        var letters = tagged.Letters.Where(letter => letter.SourceAnnotation is not null).ToArray();
        Assert.Equal("Ann", string.Concat(letters.Select(letter => letter.Text)));
        Assert.All(letters, letter => Assert.Equal("applicant.name", letter.SourceFieldName));
        Assert.Equal(new PdfRectangle(100, 600, 105, 610), letters[0].Bounds);
        var entry = Assert.Single(tagged.AnnotationTexts);
        Assert.Equal(("applicant.name", "Ann", PdfAnnotationTextSource.Appearance), (entry.FieldName, entry.Text, entry.Source));
    }
}
