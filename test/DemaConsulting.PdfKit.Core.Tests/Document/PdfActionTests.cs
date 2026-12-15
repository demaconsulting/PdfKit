using DemaConsulting.PdfKit.Core.Tests.TestSupport;
using DemaConsulting.PdfKit.Objects;

namespace DemaConsulting.PdfKit.Core.Tests.Document;

/// <summary>
///     Unit tests for the PdfAction unit: <see cref="PdfAction"/> and its subclasses, <see cref="PdfDestination"/>, and
///     <see cref="PdfDestinationKind"/>.
/// </summary>
/// <remarks>
///     Actions and destinations are read through link annotations written as low-level objects into a created
///     document, which supplies the page indexes and named destinations.
/// </remarks>
public class PdfActionTests
{
    /// <summary>
    ///     Proves that URI actions decode ASCII, UTF-8, and byte-order-marked URIs and read the map flag.
    /// </summary>
    /// <param name="hex">The URI bytes in hexadecimal.</param>
    /// <param name="expected">The expected URI.</param>
    [Theory]
    [InlineData("68747470733A2F2F612E6578616D706C652F", "https://a.example/")]
    [InlineData("68747470733A2F2F612E6578616D706C652FC3BC", "https://a.example/ü")]
    [InlineData("FEFF00680074007400700073003A002F002F0062", "https://b")]
    [InlineData("41FC", "Aü")]
    public void PdfAction_Uri_DecodedAndMapFlag(string hex, string expected)
    {
        // Arrange: a link whose URI action has the bytes and the map flag
        using var document = AnnotationTestFile.CreateDocument(1);
        var action = AnnotationTestFile.Action("URI");
        action["URI"] = new PdfString(Convert.FromHexString(hex), PdfStringFormat.Hexadecimal);
        action["IsMap"] = PdfBoolean.True;
        AnnotationTestFile.Add(document, document.Pages[0], AnnotationTestFile.LinkWithAction(action));

        // Act: read the action
        var uri = Assert.IsType<PdfUriAction>(Link(document).Action);

        // Assert: the decoded URI, the flag, the type, and the dictionary
        Assert.Equal(expected, uri.Uri);
        Assert.True(uri.IsMap);
        Assert.Equal(new PdfName("URI"), uri.Type);
        Assert.Same(action, uri.Dictionary);
        Assert.Null(uri.ObjectId);
        Assert.Equal("/URI action", uri.ToString());
    }

    /// <summary>
    ///     Proves that an indirect URI action without a URI keeps its object identifier and reads a null URI.
    /// </summary>
    [Fact]
    public void PdfAction_Uri_IndirectWithoutUri_NullUri()
    {
        // Arrange: an indirect URI action with no /URI
        using var document = AnnotationTestFile.CreateDocument(1);
        var reference = document.AddObject(AnnotationTestFile.Action("URI"));
        var link = AnnotationTestFile.Annotation("Link");
        link[PdfNames.A] = reference;
        AnnotationTestFile.Add(document, document.Pages[0], link);

        // Act: read the action
        var uri = Assert.IsType<PdfUriAction>(Link(document).Action);

        // Assert: the identifier, no URI, no map flag
        Assert.Equal(reference.Id, uri.ObjectId);
        Assert.Null(uri.Uri);
        Assert.False(uri.IsMap);
    }

    /// <summary>
    ///     Proves that every explicit destination kind is read with its parameters and resolved to the page index.
    /// </summary>
    /// <param name="kind">The view type written.</param>
    /// <param name="parameters">The parameters written, separated by spaces, with "null" for a null object.</param>
    /// <param name="expected">The expected kind.</param>
    /// <param name="left">The expected left, NaN for null.</param>
    /// <param name="top">The expected top, NaN for null.</param>
    /// <param name="right">The expected right, NaN for null.</param>
    /// <param name="bottom">The expected bottom, NaN for null.</param>
    /// <param name="zoom">The expected zoom, NaN for null.</param>
    [Theory]
    [InlineData("XYZ", "72 700 1.5", PdfDestinationKind.XYZ, 72.0, 700.0, double.NaN, double.NaN, 1.5)]
    [InlineData("XYZ", "null 500 null", PdfDestinationKind.XYZ, double.NaN, 500.0, double.NaN, double.NaN, double.NaN)]
    [InlineData("Fit", "", PdfDestinationKind.Fit, double.NaN, double.NaN, double.NaN, double.NaN, double.NaN)]
    [InlineData("FitH", "650", PdfDestinationKind.FitH, double.NaN, 650.0, double.NaN, double.NaN, double.NaN)]
    [InlineData("FitV", "30", PdfDestinationKind.FitV, 30.0, double.NaN, double.NaN, double.NaN, double.NaN)]
    [InlineData("FitR", "10 20 300 400", PdfDestinationKind.FitR, 10.0, 400.0, 300.0, 20.0, double.NaN)]
    [InlineData("FitB", "", PdfDestinationKind.FitB, double.NaN, double.NaN, double.NaN, double.NaN, double.NaN)]
    [InlineData("FitBH", "600", PdfDestinationKind.FitBH, double.NaN, 600.0, double.NaN, double.NaN, double.NaN)]
    [InlineData("FitBV", "40", PdfDestinationKind.FitBV, 40.0, double.NaN, double.NaN, double.NaN, double.NaN)]
    [InlineData("Zoom", "1", PdfDestinationKind.Unknown, double.NaN, double.NaN, double.NaN, double.NaN, double.NaN)]
    public void PdfAction_GoTo_ExplicitDestinationKinds_ParametersAndPage(
        string kind, string parameters, PdfDestinationKind expected, double left, double top, double right, double bottom, double zoom)
    {
        // Arrange: a GoTo action to page 2 with the view type and parameters
        using var document = AnnotationTestFile.CreateDocument(2);
        var array = new PdfArray([AnnotationTestFile.PageReference(document, 1), new PdfName(kind)]);
        foreach (var parameter in parameters.Split(' ', StringSplitOptions.RemoveEmptyEntries))
        {
            array.Add(parameter == "null" ? PdfNull.Instance : new PdfReal(double.Parse(parameter, System.Globalization.CultureInfo.InvariantCulture)));
        }

        var action = AnnotationTestFile.Action("GoTo");
        action[PdfNames.D] = array;
        AnnotationTestFile.Add(document, document.Pages[0], AnnotationTestFile.LinkWithAction(action));

        // Act: read the destination
        var destination = Assert.IsType<PdfGoToAction>(Link(document).Action).Destination!;

        // Assert: the page, the kind, and each parameter
        Assert.True(destination.IsResolved);
        Assert.Equal(1, destination.PageIndex);
        Assert.Equal(document.Pages[1].ObjectId, destination.PageObjectId);
        Assert.Null(destination.Name);
        Assert.Same(array, destination.ExplicitDestination);
        Assert.Equal(expected, destination.Kind);
        Assert.Equal(Nullable(left), destination.Left);
        Assert.Equal(Nullable(top), destination.Top);
        Assert.Equal(Nullable(right), destination.Right);
        Assert.Equal(Nullable(bottom), destination.Bottom);
        Assert.Equal(Nullable(zoom), destination.Zoom);
    }

    /// <summary>
    ///     Proves that a name looked up in the catalog's /Dests dictionary, as a name or a string, and a value that is a
    ///     dictionary with /D, resolve to the page.
    /// </summary>
    [Fact]
    public void PdfAction_NamedDestination_DestsDictionary_Resolved()
    {
        // Arrange: /Dests with "chapter" (array) and "appendix" (dictionary with /D); links by name and by string
        using var document = AnnotationTestFile.CreateDocument(3);
        document.Catalog["Dests"] = new PdfDictionary
        {
            ["chapter"] = new PdfArray([AnnotationTestFile.PageReference(document, 1), new PdfName("Fit")]),
            ["appendix"] = new PdfDictionary
            {
                [PdfNames.D] = new PdfArray([AnnotationTestFile.PageReference(document, 2), new PdfName("FitH"), new PdfInteger(500)]),
            },
        };
        AnnotationTestFile.Add(document, document.Pages[0], AnnotationTestFile.LinkWithDestination(new PdfName("chapter")));
        AnnotationTestFile.Add(document, document.Pages[0], AnnotationTestFile.LinkWithDestination(PdfString.FromText("appendix")));

        // Act: read the destinations
        var destinations = document.Pages[0].GetAnnotations().Cast<PdfLinkAnnotation>().Select(link => link.Destination!).ToList();

        // Assert: both resolved, with their names and view types
        Assert.Equal("chapter", destinations[0].Name);
        Assert.Equal(1, destinations[0].PageIndex);
        Assert.Equal(PdfDestinationKind.Fit, destinations[0].Kind);
        Assert.Equal("appendix", destinations[1].Name);
        Assert.Equal(2, destinations[1].PageIndex);
        Assert.Equal(500, destinations[1].Top);
        Assert.Contains("'appendix' FitH page 2", destinations[1].ToString(), StringComparison.Ordinal);
    }

    /// <summary>
    ///     Proves that a string looked up in the /Names /Dests name tree with kids and limits resolves to the page, from
    ///     a GoTo action and from a link's /Dest.
    /// </summary>
    [Fact]
    public void PdfAction_NamedDestination_NameTreeWithKids_Resolved()
    {
        // Arrange: a two-level name tree whose second kid holds "sec.2"
        using var document = AnnotationTestFile.CreateDocument(3);
        var firstKid = new PdfDictionary
        {
            ["Limits"] = new PdfArray([PdfString.FromText("a"), PdfString.FromText("m")]),
            ["Names"] = new PdfArray([PdfString.FromText("intro"), new PdfArray([AnnotationTestFile.PageReference(document, 0), new PdfName("Fit")])]),
        };
        var secondKid = new PdfDictionary
        {
            ["Limits"] = new PdfArray([PdfString.FromText("n"), PdfString.FromText("z")]),
            ["Names"] = new PdfArray([PdfString.FromText("sec.2"), new PdfArray([AnnotationTestFile.PageReference(document, 2), new PdfName("XYZ"), new PdfInteger(0), new PdfInteger(792), PdfNull.Instance])]),
        };
        var tree = new PdfDictionary { [PdfNames.Kids] = new PdfArray([document.AddObject(firstKid), document.AddObject(secondKid)]) };
        document.Catalog["Names"] = new PdfDictionary { ["Dests"] = document.AddObject(tree) };
        var action = AnnotationTestFile.Action("GoTo");
        action[PdfNames.D] = PdfString.FromText("sec.2");
        AnnotationTestFile.Add(document, document.Pages[0], AnnotationTestFile.LinkWithAction(action));
        AnnotationTestFile.Add(document, document.Pages[0], AnnotationTestFile.LinkWithDestination(new PdfName("sec.2")));

        // Act: read both links
        var links = document.Pages[0].GetAnnotations().Cast<PdfLinkAnnotation>().ToList();

        // Assert: both resolve to page 3 at the top
        var fromAction = Assert.IsType<PdfGoToAction>(links[0].Action).Destination!;
        Assert.Equal("sec.2", fromAction.Name);
        Assert.Equal(2, fromAction.PageIndex);
        Assert.Equal(792, fromAction.Top);
        Assert.Null(fromAction.Zoom);
        Assert.Equal(2, links[1].Destination!.PageIndex);
    }

    /// <summary>
    ///     Proves that destinations that cannot be resolved are reported unresolved rather than thrown.
    /// </summary>
    [Fact]
    public void PdfAction_Destinations_Unresolvable_ReportedUnresolved()
    {
        // Arrange: an unknown name, a page that is not in the document, an empty array, a number, and a name whose
        // value is not a destination
        using var document = AnnotationTestFile.CreateDocument(1);
        var stray = document.AddObject(new PdfDictionary { [PdfNames.Type] = PdfNames.Page });
        document.Catalog["Dests"] = new PdfDictionary { ["broken"] = new PdfInteger(3) };
        AnnotationTestFile.Add(document, document.Pages[0], AnnotationTestFile.LinkWithDestination(PdfString.FromText("missing")));
        AnnotationTestFile.Add(document, document.Pages[0], AnnotationTestFile.LinkWithDestination(new PdfArray([stray, new PdfName("Fit")])));
        AnnotationTestFile.Add(document, document.Pages[0], AnnotationTestFile.LinkWithDestination(new PdfArray()));
        AnnotationTestFile.Add(document, document.Pages[0], AnnotationTestFile.LinkWithDestination(new PdfInteger(1)));
        AnnotationTestFile.Add(document, document.Pages[0], AnnotationTestFile.LinkWithDestination(new PdfName("broken")));

        // Act: read the destinations
        var destinations = document.Pages[0].GetAnnotations().Cast<PdfLinkAnnotation>().Select(link => link.Destination!).ToList();

        // Assert: all unresolved; the name, the stray page's identifier, and the kinds are kept
        Assert.All(destinations, destination => Assert.False(destination.IsResolved));
        Assert.Equal("missing", destinations[0].Name);
        Assert.Null(destinations[0].ExplicitDestination);
        Assert.Equal(PdfDestinationKind.Unknown, destinations[0].Kind);
        Assert.Equal(stray.Id, destinations[1].PageObjectId);
        Assert.Equal(PdfDestinationKind.Fit, destinations[1].Kind);
        Assert.Equal(PdfDestinationKind.Unknown, destinations[2].Kind);
        Assert.Equal(PdfDestinationKind.Unknown, destinations[3].Kind);
        Assert.Equal("broken", destinations[4].Name);
        Assert.Contains("unresolved", destinations[4].ToString(), StringComparison.Ordinal);
    }

    /// <summary>
    ///     Proves that an integer page in a local destination is read as a page index when such a page exists.
    /// </summary>
    /// <param name="page">The integer written in place of the page.</param>
    /// <param name="expected">The expected page index, or -1 for none.</param>
    [Theory]
    [InlineData(1, 1)]
    [InlineData(2, -1)]
    [InlineData(-1, -1)]
    public void PdfAction_Destination_IntegerPage_IndexWhenInRange(int page, int expected)
    {
        // Arrange: a two-page document and a destination with an integer page
        using var document = AnnotationTestFile.CreateDocument(2);
        AnnotationTestFile.Add(document, document.Pages[0], AnnotationTestFile.LinkWithDestination(new PdfArray([new PdfInteger(page), new PdfName("Fit")])));

        // Act: read the destination
        var destination = Link(document).Destination!;

        // Assert: the index, or unresolved
        Assert.Equal(expected < 0 ? (int?)null : expected, destination.PageIndex);
        Assert.Null(destination.PageObjectId);
    }

    /// <summary>
    ///     Proves that remote go-to actions are reported raw: the file and the destination as written.
    /// </summary>
    [Fact]
    public void PdfAction_RemoteGoTo_ReportedRaw()
    {
        // Arrange: a GoToR action with a file specification dictionary, an explicit remote destination, and NewWindow
        using var document = AnnotationTestFile.CreateDocument(1);
        var action = AnnotationTestFile.Action("GoToR");
        action["F"] = new PdfDictionary { [PdfNames.Type] = new PdfName("Filespec"), ["F"] = PdfString.FromText("other.pdf"), ["UF"] = PdfString.FromText("oth\u00E9r.pdf") };
        var remoteDestination = new PdfArray([new PdfInteger(4), new PdfName("Fit")]);
        action[PdfNames.D] = remoteDestination;
        action["NewWindow"] = PdfBoolean.True;
        AnnotationTestFile.Add(document, document.Pages[0], AnnotationTestFile.LinkWithAction(action));

        // Act: read the action
        var remote = Assert.IsType<PdfRemoteGoToAction>(Link(document).Action);

        // Assert: the Unicode file name, the raw specification and destination, and the flag
        Assert.Equal("oth\u00E9r.pdf", remote.FileName);
        Assert.IsType<PdfDictionary>(remote.FileSpecification);
        Assert.Same(remoteDestination, remote.Destination);
        Assert.True(remote.NewWindow);
    }

    /// <summary>
    ///     Proves that a remote go-to action with a string file and no destination reads the string and nulls.
    /// </summary>
    [Fact]
    public void PdfAction_RemoteGoTo_StringFileNoDestination()
    {
        // Arrange: a GoToR action with a string file only
        using var document = AnnotationTestFile.CreateDocument(1);
        var action = AnnotationTestFile.Action("GoToR");
        action["F"] = PdfString.FromText("report.pdf");
        AnnotationTestFile.Add(document, document.Pages[0], AnnotationTestFile.LinkWithAction(action));

        // Act: read the action
        var remote = Assert.IsType<PdfRemoteGoToAction>(Link(document).Action);

        // Assert: the file name, no destination, no flag
        Assert.Equal("report.pdf", remote.FileName);
        Assert.Null(remote.Destination);
        Assert.Null(remote.NewWindow);
    }

    /// <summary>
    ///     Proves that the Windows-parameters file fallback applies to launch actions only: a remote go-to action
    ///     with <c>/Win</c> but no <c>/F</c> has no file.
    /// </summary>
    [Fact]
    public void PdfAction_RemoteGoTo_WinWithoutFile_HasNoFile()
    {
        // Arrange: a GoToR action with a Windows dictionary naming a file but no /F
        using var document = AnnotationTestFile.CreateDocument(1);
        var action = AnnotationTestFile.Action("GoToR");
        action["Win"] = new PdfDictionary { ["F"] = PdfString.FromText("setup.exe") };
        AnnotationTestFile.Add(document, document.Pages[0], AnnotationTestFile.LinkWithAction(action));

        // Act: read the action
        var remote = Assert.IsType<PdfRemoteGoToAction>(Link(document).Action);

        // Assert: the launch-only fallback is not applied
        Assert.Null(remote.FileSpecification);
        Assert.Null(remote.FileName);
    }

    /// <summary>
    ///     Proves that launch actions are reported raw, including a file given only in the Windows parameters.
    /// </summary>
    [Fact]
    public void PdfAction_Launch_ReportedRaw()
    {
        // Arrange: one launch action with /F and one with /Win /F only
        using var document = AnnotationTestFile.CreateDocument(1);
        var direct = AnnotationTestFile.Action("Launch");
        direct["F"] = PdfString.FromText("readme.txt");
        direct["NewWindow"] = PdfBoolean.False;
        var windows = AnnotationTestFile.Action("Launch");
        windows["Win"] = new PdfDictionary { ["F"] = PdfString.FromText("setup.exe") };
        AnnotationTestFile.Add(document, document.Pages[0], AnnotationTestFile.LinkWithAction(direct));
        AnnotationTestFile.Add(document, document.Pages[0], AnnotationTestFile.LinkWithAction(windows));

        // Act: read the actions
        var actions = document.Pages[0].GetAnnotations().Cast<PdfLinkAnnotation>().Select(link => Assert.IsType<PdfLaunchAction>(link.Action)).ToList();

        // Assert: the file names and the flag
        Assert.Equal("readme.txt", actions[0].FileName);
        Assert.False(actions[0].NewWindow);
        Assert.Equal("setup.exe", actions[1].FileName);
        Assert.IsType<PdfString>(actions[1].FileSpecification);
    }

    /// <summary>
    ///     Proves that named actions expose their command, and that other and untyped actions are generic.
    /// </summary>
    [Fact]
    public void PdfAction_NamedAndOtherTypes_ReadGenerically()
    {
        // Arrange: a named action, a JavaScript action, and an action without /S
        using var document = AnnotationTestFile.CreateDocument(1);
        var named = AnnotationTestFile.Action("Named");
        named[PdfNames.N] = new PdfName("NextPage");
        var script = AnnotationTestFile.Action("JavaScript");
        script["JS"] = PdfString.FromText("app.alert(1)");
        var untyped = new PdfDictionary();
        foreach (var action in new[] { named, script, untyped })
        {
            AnnotationTestFile.Add(document, document.Pages[0], AnnotationTestFile.LinkWithAction(action));
        }

        // Act: read the actions
        var actions = document.Pages[0].GetAnnotations().Cast<PdfLinkAnnotation>().Select(link => link.Action!).ToList();

        // Assert: the command; the generic types with their dictionary
        Assert.Equal(new PdfName("NextPage"), Assert.IsType<PdfNamedAction>(actions[0]).Name);
        Assert.Equal(typeof(PdfAction), actions[1].GetType());
        Assert.Equal(new PdfName("JavaScript"), actions[1].Type);
        Assert.Same(script, actions[1].Dictionary);
        Assert.Null(actions[2].Type);
        Assert.Equal("untyped action", actions[2].ToString());
    }

    /// <summary>
    ///     Proves that a page that does not belong to a document leaves destinations unresolved.
    /// </summary>
    [Fact]
    public void PdfAction_PageWithoutDocument_DestinationsUnresolved()
    {
        // Arrange: a page built directly over an in-memory resolver, with a link to a page object and to a name
        var resolver = new TestObjectResolver();
        var target = resolver.Add(5, new PdfDictionary { [PdfNames.Type] = PdfNames.Page });
        var annots = new PdfArray([
            AnnotationTestFile.LinkWithDestination(new PdfArray([target, new PdfName("Fit")])),
            AnnotationTestFile.LinkWithDestination(new PdfName("chapter")),
        ]);
        var box = new PdfRectangle(0, 0, 612, 792);
        var page = new PdfPage(resolver, 0, null, new PdfDictionary { [PdfNames.Annots] = annots }, box, box, 0, []);

        // Act: read the links
        var destinations = page.GetAnnotations().Cast<PdfLinkAnnotation>().Select(link => link.Destination!).ToList();

        // Assert: the page identifier is known but not its index; the name is kept unresolved
        Assert.Equal(target.Id, destinations[0].PageObjectId);
        Assert.Null(destinations[0].PageIndex);
        Assert.Equal("chapter", destinations[1].Name);
        Assert.False(destinations[1].IsResolved);
    }

    /// <summary>
    ///     Gets the single link annotation of the first page.
    /// </summary>
    /// <param name="document">The document.</param>
    /// <returns>The link.</returns>
    private static PdfLinkAnnotation Link(PdfDocument document) =>
        Assert.IsType<PdfLinkAnnotation>(AnnotationTestFile.SingleAnnotation(document));

    /// <summary>
    ///     Converts the NaN placeholder of theory data to null.
    /// </summary>
    /// <param name="value">The value.</param>
    /// <returns>The value, or null for NaN.</returns>
    private static double? Nullable(double value) => double.IsNaN(value) ? null : value;
}
