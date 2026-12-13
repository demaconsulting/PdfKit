using DemaConsulting.PdfKit.Core.Tests.TestSupport;

namespace DemaConsulting.PdfKit.Core.Tests.Document;

/// <summary>
///     Unit tests for <see cref="PdfDestinationTarget"/>, the destination writer of the PdfAction unit.
/// </summary>
/// <remarks>
///     The destinations are written as outline items and read back with the independent destination reader of a
///     reopened document.
/// </remarks>
public class PdfDestinationTargetTests
{
    /// <summary>
    ///     Proves that every destination kind writes the array that the destination reader reads back with the same
    ///     kind and values, and that a coordinate that is not finite is refused.
    /// </summary>
    [Fact]
    public void PdfDestinationTarget_Factories_WriteArraysTheReaderReadsBack()
    {
        // Arrange: a destination of every kind
        using var document = AnnotationTestFile.CreateDocument(1);
        var page = document.Pages[0];
        var targets = new[]
        {
            PdfDestinationTarget.Fit(page),
            PdfDestinationTarget.FitBoundingBox(page),
            PdfDestinationTarget.Position(page, null, 300),
            PdfDestinationTarget.FitWidth(page, 400),
            PdfDestinationTarget.FitHeight(page, 50),
            PdfDestinationTarget.FitBoundingBoxWidth(page, 410),
            PdfDestinationTarget.FitBoundingBoxHeight(page, 60),
            PdfDestinationTarget.FitRectangle(page, new PdfRectangle(1, 2, 3, 4)),
        };

        // Act: write each as an outline item and read the outline of the saved document
        foreach (var target in targets)
        {
            document.OutlineBuilder.Add("Item", target);
        }

        using var reopened = PdfDocument.Open(document.ToArray());
        var read = reopened.Outline.Select(item => item.Destination!).ToList();

        // Assert: kinds, pages, and values
        Assert.Equal(
            [
                PdfDestinationKind.Fit, PdfDestinationKind.FitB, PdfDestinationKind.XYZ, PdfDestinationKind.FitH,
                PdfDestinationKind.FitV, PdfDestinationKind.FitBH, PdfDestinationKind.FitBV, PdfDestinationKind.FitR,
            ],
            read.Select(destination => destination.Kind));
        Assert.All(read, destination => Assert.Equal(0, destination.PageIndex));
        Assert.Equal(new double?[] { null, 300, null }, new[] { read[2].Left, read[2].Top, read[2].Zoom });
        Assert.Equal(400.0, read[3].Top);
        Assert.Equal(50.0, read[4].Left);
        Assert.Equal(410.0, read[5].Top);
        Assert.Equal(60.0, read[6].Left);
        Assert.Equal(new double?[] { 1, 2, 3, 4 }, new[] { read[7].Left, read[7].Bottom, read[7].Right, read[7].Top });
    }

    /// <summary>
    ///     Proves that a coordinate that is not finite, a negative magnification, a missing page, and a missing or empty
    ///     name are refused, and that a named destination has a name and no page.
    /// </summary>
    [Fact]
    public void PdfDestinationTarget_Factories_InvalidArguments_Throw()
    {
        // Arrange: a page
        using var document = AnnotationTestFile.CreateDocument(1);
        var page = document.Pages[0];

        // Act and assert: each invalid argument
        Assert.Throws<ArgumentNullException>(() => PdfDestinationTarget.Fit(null!));
        Assert.Throws<ArgumentOutOfRangeException>(() => PdfDestinationTarget.FitWidth(page, double.NaN));
        Assert.Throws<ArgumentOutOfRangeException>(() => PdfDestinationTarget.Position(page, 1, 1, -1));
        Assert.Throws<ArgumentOutOfRangeException>(() => PdfDestinationTarget.FitRectangle(page, new PdfRectangle(0, 0, double.PositiveInfinity, 1)));
        Assert.Throws<ArgumentException>(() => PdfDestinationTarget.Named(string.Empty));
        Assert.Throws<ArgumentException>(() => PdfDestinationTarget.Named(new string('n', PdfDestinationTarget.MaxNameLength + 1)));
        Assert.Throws<ArgumentNullException>(() => PdfDestinationTarget.Named(null!));
        var named = PdfDestinationTarget.Named("n");
        Assert.True(named.IsNamed);
        Assert.Equal("n", named.Name);
        Assert.Null(named.Page);
        Assert.Equal(PdfDestinationKind.Unknown, named.Kind);
        Assert.False(PdfDestinationTarget.Fit(page).IsNamed);
    }
}
