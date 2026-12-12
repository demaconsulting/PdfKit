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
        var form = document.Form!;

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
        Assert.Null(plain.Form);
    }
}
