using DemaConsulting.PdfKit.Layout.Tests.TestSupport;

namespace DemaConsulting.PdfKit.Layout.Tests;

/// <summary>
///     System tests for the text of annotations in the layout: the opt-in option of the layout options and the
///     separate items of the layout page.
/// </summary>
public partial class PdfKitLayoutTests
{
    /// <summary>
    ///     Proves, through the public API, that a filled form is laid out as before by default, and that selecting
    ///     the annotation kinds reports the answers of its fields as separate items with their field names, while the
    ///     body text is the same either way.
    /// </summary>
    [Fact]
    public void PdfKitLayout_AnnotationText_FilledForm_SeparateItems()
    {
        // Arrange: a registration form with a filled text field, a field the form has no appearance for, and a stamp
        using var document = AnnotationTestFile.Open(
            new Dictionary<int, string>
            {
                [10] = AnnotationTestFile.TextWidget("name", "Ada Lovelace", "[72 600 272 640]", 11),
                [11] = AnnotationTestFile.TextAppearance("Ada Lovelace"),
                [12] = AnnotationTestFile.TextWidget("city", "London", "[72 540 272 560]", null),
                [13] = AnnotationTestFile.Annotation("Stamp", "[300 600 400 640]", 14),
                [14] = AnnotationTestFile.TextAppearance("PAID"),
            },
            [10, 12]);

        // Act: analyze with the defaults, with widgets, and with every kind
        var byDefault = PdfLayoutAnalyzer.Analyze(document, null, TestContext.Current.CancellationToken);
        var widgets = PdfLayoutAnalyzer.Analyze(document, new PdfLayoutOptions { Text = new PdfTextExtractionOptions { AnnotationAppearances = PdfAnnotationAppearanceKinds.Widgets } }, TestContext.Current.CancellationToken);
        var all = PdfLayoutAnalyzer.Analyze(document, new PdfLayoutOptions { Text = new PdfTextExtractionOptions { AnnotationAppearances = PdfAnnotationAppearanceKinds.All } }, TestContext.Current.CancellationToken);

        // Assert: by default there are no annotation items, and the body is the heading
        Assert.Empty(byDefault.Pages[0].AnnotationTexts);
        Assert.Equal("Registration form", byDefault.GetText());

        // Assert: the fields are items with their names and sources, in page order, apart from the body
        Assert.Equal([("name", "Ada Lovelace", PdfAnnotationTextSource.Appearance), ("city", "London", PdfAnnotationTextSource.FormValue)],
            widgets.Pages[0].AnnotationTexts.Select(item => (item.FieldName!, item.Text, item.Source)));
        Assert.Equal(["Ada Lovelace", "London", "PAID"], all.Pages[0].AnnotationTexts.Select(item => item.Text));
        Assert.Equal((string?)null, all.Pages[0].AnnotationTexts[2].FieldName);

        // Assert: the body, the structure verdict, and the issues do not change
        Assert.All(new[] { widgets, all }, layout =>
        {
            Assert.Equal(byDefault.GetText(), layout.GetText());
            Assert.Equal(byDefault.Pages[0].Items.Count, layout.Pages[0].Items.Count);
            Assert.Equal(byDefault.IsTagged, layout.IsTagged);
            Assert.Empty(layout.Issues);
        });
    }
}
