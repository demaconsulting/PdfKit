using DemaConsulting.PdfKit.Core.Tests.TestSupport;
using DemaConsulting.PdfKit.Objects;

namespace DemaConsulting.PdfKit.Core.Tests.Document;

/// <summary>
///     Unit tests for the link annotation members of the PdfPage unit.
/// </summary>
/// <remarks>
///     Pages belong to real documents, their documented dependency; the tests look at the annotation dictionaries and
///     read them back with the annotation reader.
/// </remarks>
public class PdfPageLinkTests
{
    /// <summary>
    ///     Proves that a URI link annotation has the rectangle, the action, the description, the print flag, and no
    ///     border, is appended to the page's annotations, and is read back as a link with a URI action.
    /// </summary>
    [Fact]
    public void PdfPage_AddLinkAnnotation_Uri_WritesLinkAndAppendsToAnnots()
    {
        // Arrange
        using var document = PdfDocument.Create();
        var page = document.AddPage(PdfPageSize.A4);

        // Act: add two links
        var first = page.AddLinkAnnotation(new PdfRectangle(10, 20, 110, 40), new Uri("https://example.com/a?b=1"), "Example");
        var second = page.AddLinkAnnotation(new PdfRectangle(10, 50, 110, 60), new Uri("https://example.com/b"));
        using var reopened = PdfDocument.Open(document.ToArray());
        var links = reopened.Pages[0].GetAnnotations().Cast<PdfLinkAnnotation>().ToList();

        // Assert: both in order, with the entries
        var dictionary = Assert.IsType<PdfDictionary>(document.GetObject(first.Id));
        Assert.Equal(("Annot", "Link", 4L), (((PdfName)dictionary[PdfNames.Type]).Value, ((PdfName)dictionary[PdfNames.Subtype]).Value, ((PdfInteger)dictionary["F"]).Value));
        Assert.Equal(3, Assert.IsType<PdfArray>(dictionary["Border"]).Count);
        Assert.Equal([first, second], Assert.IsType<PdfArray>(page.Dictionary["Annots"]));
        Assert.Equal(2, links.Count);
        Assert.Equal("https://example.com/a?b=1", Assert.IsType<PdfUriAction>(links[0].Action).Uri);
        Assert.Equal("Example", links[0].Contents);
        Assert.Equal(new PdfRectangle(10, 20, 110, 40), links[0].Rectangle);
        Assert.Null(links[1].Contents);
    }

    /// <summary>
    ///     Proves that quad points are written in the order viewers use and read back as the same areas, and that an
    ///     existing annotations array, direct or indirect, gains the link.
    /// </summary>
    [Fact]
    public void PdfPage_AddLinkAnnotation_QuadPointsAndExistingAnnots_Appended()
    {
        // Arrange: a page with an indirect annotations array, and a two-line link
        using var document = PdfDocument.Create();
        var page = document.AddPage(PdfPageSize.A4);
        var existing = new PdfArray();
        page.Dictionary["Annots"] = document.AddObject(existing);
        var quads = new[]
        {
            PdfQuadrilateral.FromRectangle(new PdfRectangle(10, 30, 100, 40), PdfMatrix.Identity),
            PdfQuadrilateral.FromRectangle(new PdfRectangle(10, 18, 60, 28), PdfMatrix.Identity),
        };

        // Act
        var reference = page.AddLinkAnnotation(new PdfRectangle(10, 18, 100, 40), new Uri("https://example.com/"), quadPoints: quads);
        using var reopened = PdfDocument.Open(document.ToArray());
        var link = Assert.IsType<PdfLinkAnnotation>(Assert.Single(reopened.Pages[0].GetAnnotations()));

        // Assert: appended to the indirect array; the areas survive
        Assert.Equal([reference], existing);
        Assert.Equal(16, Assert.IsType<PdfArray>(((PdfDictionary)document.GetObject(reference.Id))["QuadPoints"]).Count);
        Assert.Equal(quads.Select(quad => quad.GetBounds()), link.QuadPoints.Select(quad => quad.GetBounds()));
    }

    /// <summary>
    ///     Proves that a go-to link names the target page, with a position or fit, and that a target of another
    ///     document, a non-finite position, and bad URIs are refused.
    /// </summary>
    [Fact]
    public void PdfPage_AddLinkAnnotation_PageDestination_WritesDestinationAndRefusesInvalid()
    {
        // Arrange: two pages
        using var document = PdfDocument.Create();
        using var other = PdfDocument.Create();
        var page = document.AddPage(PdfPageSize.A4);
        var target = document.AddPage(PdfPageSize.A4);
        var foreign = other.AddPage(PdfPageSize.A4);
        var area = new PdfRectangle(0, 0, 10, 10);

        // Act
        var positioned = page.AddLinkAnnotation(area, PdfDestinationTarget.Position(target, 12, 700), "To target");
        var fitted = page.AddLinkAnnotation(area, PdfDestinationTarget.Fit(target));
        using var reopened = PdfDocument.Open(document.ToArray());
        var links = reopened.Pages[0].GetAnnotations().Cast<PdfLinkAnnotation>().ToList();

        // Assert: destinations
        var goTo = Assert.IsType<PdfGoToAction>(links[0].Action);
        Assert.Equal((1, PdfDestinationKind.XYZ), (goTo.Destination?.PageIndex, goTo.Destination?.Kind));
        Assert.Equal((12.0, 700.0), (goTo.Destination?.Left, goTo.Destination?.Top));
        Assert.Equal(PdfDestinationKind.Fit, Assert.IsType<PdfGoToAction>(links[1].Action).Destination?.Kind);
        Assert.NotEqual(positioned, fitted);
        Assert.Throws<ArgumentException>(() => page.AddLinkAnnotation(area, PdfDestinationTarget.Fit(foreign)));
        Assert.Throws<ArgumentNullException>(() => page.AddLinkAnnotation(area, (PdfDestinationTarget)null!));
        Assert.Throws<ArgumentOutOfRangeException>(() => page.AddLinkAnnotation(area, PdfDestinationTarget.Position(target, double.NaN, 1)));
        Assert.Throws<ArgumentOutOfRangeException>(() => page.AddLinkAnnotation(area, PdfDestinationTarget.Position(target, 1, double.PositiveInfinity)));
        Assert.Throws<ArgumentNullException>(() => page.AddLinkAnnotation(area, (Uri)null!));
        Assert.Throws<ArgumentException>(() => page.AddLinkAnnotation(area, new Uri(string.Empty, UriKind.RelativeOrAbsolute)));
        Assert.Throws<ArgumentException>(() => page.AddLinkAnnotation(area, new Uri("https://exämple.com/")));
    }

    /// <summary>
    ///     Proves that a link to a named destination is a link annotation with a go-to action whose destination is the
    ///     name as a string, with the description, the print flag, no border, and quad points, appended to the page's
    ///     annotations, and that an empty or missing name is refused.
    /// </summary>
    [Fact]
    public void PdfPage_AddLinkAnnotation_NamedDestination_WritesGoToActionWithNameString()
    {
        // Arrange: a page, and a quadrilateral for a link over two lines
        using var document = AnnotationTestFile.CreateDocument(1);
        var page = document.Pages[0];
        var quad = PdfQuadrilateral.FromRectangle(new PdfRectangle(10, 20, 100, 40), PdfMatrix.Identity);

        // Act: add a plain link and one with a description and quad points
        var plain = page.AddLinkAnnotation(new PdfRectangle(10, 20, 100, 40), PdfDestinationTarget.Named("target"));
        var described = page.AddLinkAnnotation(new PdfRectangle(10, 50, 100, 60), PdfDestinationTarget.Named("Café"), "To the café", [quad]);
        var uri = page.AddLinkAnnotation(new PdfRectangle(10, 70, 100, 80), new Uri("https://example.com/"));

        // Assert: the plain link
        var dictionary = Assert.IsType<PdfDictionary>(document.GetObject(plain.Id));
        var action = Assert.IsType<PdfDictionary>(dictionary["A"]);
        Assert.Equal("GoTo", ((PdfName)action["S"]).Value);
        Assert.Equal("target", Assert.IsType<PdfString>(action["D"]).ToText());
        Assert.Equal(("Link", 4L), (((PdfName)dictionary[PdfNames.Subtype]).Value, ((PdfInteger)dictionary["F"]).Value));
        Assert.Equal(3, Assert.IsType<PdfArray>(dictionary["Border"]).Count);
        Assert.False(dictionary.ContainsKey(PdfNames.Contents));
        Assert.Equal([plain, described, uri], Assert.IsType<PdfArray>(page.Dictionary["Annots"]));

        // Assert: the described link, read back
        using var reopened = PdfDocument.Open(document.ToArray());
        var links = reopened.Pages[0].GetAnnotations().Cast<PdfLinkAnnotation>().ToList();
        Assert.Equal("Café", Assert.IsType<PdfGoToAction>(links[1].Action).Destination!.Name);
        Assert.Equal("To the café", links[1].Contents);
        Assert.Single(links[1].QuadPoints);
        Assert.IsType<PdfUriAction>(links[2].Action);
        Assert.Throws<ArgumentException>(() => page.AddLinkAnnotation(new PdfRectangle(0, 0, 1, 1), PdfDestinationTarget.Named(string.Empty)));
        Assert.Throws<ArgumentNullException>(() => page.AddLinkAnnotation(new PdfRectangle(0, 0, 1, 1), PdfDestinationTarget.Named(null!)));
    }
}
