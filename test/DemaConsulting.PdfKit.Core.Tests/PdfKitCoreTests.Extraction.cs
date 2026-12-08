using DemaConsulting.PdfKit.Core.Tests.TestSupport;
using DemaConsulting.PdfKit.Objects;

namespace DemaConsulting.PdfKit.Core.Tests;

/// <summary>
///     System-level tests of reading and editing existing content: content operations.
/// </summary>
/// <remarks>
///     Like the other system tests, each test uses only the public API on whole PDF files: files built and saved
///     with PdfKit and files from the independent <see cref="PdfTestFileBuilder"/>, read back after saving.
///     Operations are compared value by value through <see cref="ContentOperationText"/>.
/// </remarks>
public partial class PdfKitCoreTests
{
    /// <summary>
    ///     Proves that the content of a saved page and of a form XObject it draws are read back as operations in
    ///     content order, with their operands.
    /// </summary>
    [Fact]
    public void PdfKitCore_ParseContent_BuiltPage_OperationsInContentOrder()
    {
        // Arrange: a saved document whose page draws a rectangle, text, and a form with a line
        using var built = PdfDocument.Create();
        var form = built.CreateFormXObject(new PdfRectangle(0, 0, 100, 10));
        form.BeginContent().MoveTo(0, 5).LineTo(100, 5).Stroke().Finish();
        built.AddPage(PdfPageSize.Letter).BeginContent()
            .SetFillColor(PdfColor.FromRgb(1, 0, 0)).Rectangle(10, 10, 50.5, 20).Fill()
            .BeginText().SetFont(PdfStandardFont.Helvetica, 12).MoveText(72, 700).ShowText("Hi").EndText()
            .DrawForm(form, 10, 100)
            .Finish();
        using var document = PdfDocument.Open(built.ToArray());
        var page = document.Pages[0];

        // Act: read the page's operations and those of the form it draws
        var operations = page.GetContentOperations(out var issues);
        var formName = Assert.IsType<PdfName>(operations.Single(operation => operation.Operator == "Do").Operands[0]);
        var formResources = Assert.IsType<PdfDictionary>(document.Resolve(page.Resources["XObject"]));
        var formOperations = PdfContentParser.Parse(Assert.IsType<PdfStream>(document.Resolve(formResources[formName])), document);

        // Assert: the operations in content order with their operands, and the form's own operations
        Assert.Equal(
            ["rg", "re", "f", "BT", "Tf", "Td", "Tj", "ET", "q", "cm", "Do", "Q"],
            operations.Select(operation => operation.Operator));
        Assert.Equal("re int:10 int:10 real:50.5000000000 int:20", ContentOperationText.Describe(operations[1]));
        Assert.Equal("Tj lit:4869", ContentOperationText.Describe(operations[6]));
        Assert.Empty(issues);
        Assert.Equal(["m int:0 int:5", "l int:100 int:5", "S"], ContentOperationText.Describe(formOperations));
    }

    /// <summary>
    ///     Proves that malformed page content from another producer, with an unknown operator and an inline image
    ///     whose data holds <c>EI</c>, is read around its defects, which are reported.
    /// </summary>
    [Fact]
    public void PdfKitCore_ParseContent_MalformedContent_IssuesReportedAndRestParsed()
    {
        // Arrange: a file whose content has a stray parenthesis, an unknown operator, an inline image, and
        // trailing operands
        var content = PdfTestFileBuilder.Latin1("q 1 0 0 1 0 0 cm ) 5 w 1 2 xyz BI /W 4 /H 1 /CS /G /BPC 8 ID 1 EI\nEI Q 7 8");
        using var document = PdfDocument.Open(new PdfTestFileBuilder()
            .Object(1, "<< /Type /Catalog /Pages 2 0 R >>")
            .Object(2, "<< /Type /Pages /Kids [3 0 R] /Count 1 /MediaBox [0 0 200 200] >>")
            .Object(3, "<< /Type /Page /Parent 2 0 R /Contents 4 0 R >>")
            .Stream(4, string.Empty, content)
            .ClassicXref("/Root 1 0 R")
            .Build());

        // Act: read the operations
        var operations = document.Pages[0].GetContentOperations(out var issues);

        // Assert: every valid operation, the unknown operator passed through, the image data, and the defects
        Assert.Equal(["q", "cm", "w", "xyz", "BI", "Q"], operations.Select(operation => operation.Operator));
        Assert.Equal("xyz int:1 int:2", ContentOperationText.Describe(operations[3]));
        Assert.Equal("1 EI"u8.ToArray(), operations[4].InlineImageData.ToArray());
        Assert.Equal(
            [PdfContentIssueKind.SyntaxError, PdfContentIssueKind.OperandsWithoutOperator],
            issues.Select(issue => issue.Kind));
    }

    /// <summary>
    ///     Proves that a page's content can be loaded as operations, edited by removing an operation, stored, saved,
    ///     and read back with the edit.
    /// </summary>
    [Fact]
    public void PdfKitCore_EditContentOperations_RemoveOperation_SavedAndReopened()
    {
        // Arrange: a saved document whose page fills two rectangles
        using var built = PdfDocument.Create();
        built.AddPage(PdfPageSize.Letter).BeginContent()
            .Rectangle(10, 10, 20, 20).Fill()
            .Rectangle(50, 50, 20, 20).Fill()
            .Finish();
        using var document = PdfDocument.Open(built.ToArray());
        var operations = document.Pages[0].GetContentOperations();

        // Act: remove the second rectangle and its fill, store the list, save, and reopen
        var second = operations.FindIndex(operation => operation.Operator == "re" && operation.Operands[0] is PdfInteger { Value: 50 });
        operations.RemoveRange(second, 2);
        document.Pages[0].SetContent(operations);
        using var saved = PdfDocument.Open(document.ToArray());

        // Assert: the saved page fills only the first rectangle
        Assert.Equal(
            ContentOperationText.Describe(operations),
            ContentOperationText.Describe(saved.Pages[0].GetContentOperations()));
        Assert.Single(saved.Pages[0].GetContentOperations(), operation => operation.Operator == "re");
        Assert.Contains("re int:10 int:10 int:20 int:20", ContentOperationText.Describe(operations));
    }
}
