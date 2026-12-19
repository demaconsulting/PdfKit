using DemaConsulting.PdfKit.Content;
using DemaConsulting.PdfKit.Core.Tests.TestSupport;
using DemaConsulting.PdfKit.Objects;

namespace DemaConsulting.PdfKit.Core.Tests.Document;

/// <summary>
///     Unit tests for the review members of the PdfPage unit: the typed builders of notes, free text, and text markup
///     annotations, read back with the typed annotation readers.
/// </summary>
/// <remarks>
///     Pages belong to real documents, their documented dependency; the tests add annotations, save, open the bytes
///     again, and compare what the readers report with what was added.
/// </remarks>
public class PdfPageReviewTests
{
    /// <summary>
    ///     The creation date used by the tests: whole seconds with a non-zero offset, so the round trip is exact.
    /// </summary>
    private static readonly DateTimeOffset Created = new(2026, 3, 4, 5, 6, 7, TimeSpan.FromHours(2));

    /// <summary>
    ///     The modification date used by the tests.
    /// </summary>
    private static readonly DateTimeOffset Modified = new(2026, 3, 5, 6, 7, 8, TimeSpan.FromHours(-5));

    /// <summary>
    ///     Creates a document with one page.
    /// </summary>
    /// <returns>The document.</returns>
    private static PdfDocument CreateDocument() => AnnotationTestFile.CreateDocument(1);

    /// <summary>
    ///     Saves a document, opens the bytes, and reads the annotations of the first page.
    /// </summary>
    /// <param name="document">The document.</param>
    /// <param name="reopened">Receives the reopened document, which the caller disposes.</param>
    /// <returns>The annotations.</returns>
    private static IReadOnlyList<PdfAnnotation> Reread(PdfDocument document, out PdfDocument reopened)
    {
        reopened = PdfDocument.Open(document.ToArray());
        return reopened.Pages[0].GetAnnotations();
    }

    /// <summary>
    ///     Gets the numbers of an array entry of an annotation dictionary.
    /// </summary>
    /// <param name="annotation">The annotation.</param>
    /// <param name="key">The entry name.</param>
    /// <returns>The numbers.</returns>
    private static double[] Numbers(PdfAnnotation annotation, string key) =>
        [.. Assert.IsType<PdfArray>(annotation.Dictionary[key]).Select(item => Assert.IsType<PdfNumber>(item, exactMatch: false).ToDouble())];

    /// <summary>
    ///     Gets the number of a number entry of an annotation dictionary.
    /// </summary>
    /// <param name="annotation">The annotation.</param>
    /// <param name="key">The entry name.</param>
    /// <returns>The number.</returns>
    private static double Number(PdfAnnotation annotation, string key) =>
        Assert.IsType<PdfNumber>(annotation.Dictionary[key], exactMatch: false).ToDouble();

    /// <summary>
    ///     Parses the normal appearance stream of an annotation.
    /// </summary>
    /// <param name="annotation">The annotation.</param>
    /// <param name="document">The document.</param>
    /// <returns>The operators of the content.</returns>
    private static List<string> Operators(PdfAnnotation annotation, PdfDocument document)
    {
        var appearance = Assert.IsType<PdfAppearance>(annotation.GetAppearance());
        return [.. PdfContentParser.Parse(appearance.Stream, document).Select(operation => operation.Operator)];
    }

    /// <summary>
    ///     Proves that a note with every option reads back through the typed reader with the same values, with the print,
    ///     no-zoom, and no-rotate flags, the page, and an appearance stream the interpreter can parse.
    /// </summary>
    [Fact]
    public void PdfPage_AddTextAnnotation_AllOptions_RoundTripsThroughTypedReader()
    {
        // Arrange
        using var document = CreateDocument();
        var page = document.Pages[0];
        var rectangle = new PdfRectangle(72, 700, 92, 720);
        var options = new PdfTextAnnotationOptions
        {
            Icon = "Comment",
            IsOpen = true,
            Markup = new PdfMarkupAnnotationOptions
            {
                Author = "Reviewer A",
                Subject = "Clarity",
                CreationDate = Created,
                ModificationDate = Modified,
                Name = "note-1",
                Color = PdfColor.FromRgb(0.25, 0.5, 0.75),
                Opacity = 0.5,
            },
        };

        // Act
        var returned = page.AddTextAnnotation(rectangle, "Please clarify \u00E9", options);
        var annotations = Reread(document, out var reopened);
        using var _ = reopened;
        var read = Assert.IsType<PdfTextAnnotation>(Assert.Single(annotations));

        // Assert: the returned object and the reread one agree and hold every value
        foreach (var annotation in new[] { returned, read })
        {
            Assert.Equal("Text", annotation.Subtype!.Value);
            Assert.Equal(rectangle, annotation.Rectangle);
            Assert.Equal("Please clarify \u00E9", annotation.Contents);
            Assert.Equal("Reviewer A", annotation.Title);
            Assert.Equal("Clarity", annotation.Subject);
            Assert.Equal(Created, annotation.CreationDate);
            Assert.Equal(Modified, annotation.ModificationDate);
            Assert.Equal("note-1", annotation.Name);
            Assert.Equal("Comment", annotation.Icon);
            Assert.True(annotation.IsOpen);
            Assert.Equal(PdfAnnotationFlags.Print | PdfAnnotationFlags.NoZoom | PdfAnnotationFlags.NoRotate, annotation.Flags);
            Assert.Null(annotation.InReplyTo);
            Assert.Null(annotation.ReplyType);
            Assert.Null(annotation.State);
            Assert.Null(annotation.Popup);
        }

        Assert.Equal([0.25, 0.5, 0.75], Numbers(read, "C"));
        Assert.Equal(0.5, Number(read, "CA"));
        Assert.Equal(reopened.Pages[0].ObjectId, ((PdfReference)read.Dictionary[PdfNames.P]).Id);
        Assert.Equal(0, returned.Index);
    }

    /// <summary>
    ///     Proves that the defaults give a closed note icon with a creation date of the time of the call, the same
    ///     modification date, a generated name that differs between annotations, the default yellow, and no opacity entry.
    /// </summary>
    [Fact]
    public void PdfPage_AddTextAnnotation_Defaults_UseNowGeneratedNameAndYellow()
    {
        // Arrange
        using var document = CreateDocument();
        var page = document.Pages[0];
        var before = DateTimeOffset.UtcNow.AddSeconds(-2);

        // Act
        var first = page.AddTextAnnotation(new PdfRectangle(10, 10, 30, 30));
        var second = page.AddTextAnnotation(new PdfRectangle(10, 40, 30, 60), "Text");
        var annotations = Reread(document, out var reopened);
        using var _ = reopened;
        var read = Assert.IsType<PdfTextAnnotation>(annotations[0]);

        // Assert
        Assert.Equal("Note", read.Icon);
        Assert.False(read.IsOpen);
        Assert.Null(read.Contents);
        Assert.Null(read.Title);
        Assert.InRange(read.CreationDate!.Value, before, DateTimeOffset.UtcNow.AddSeconds(2));
        Assert.Equal(read.CreationDate, read.ModificationDate);
        Assert.False(string.IsNullOrEmpty(first.Name));
        Assert.NotEqual(first.Name, second.Name);
        Assert.Equal([1.0, 1.0, 0.0], Numbers(read, "C"));
        Assert.False(read.Dictionary.ContainsKey("CA"));
    }

    /// <summary>
    ///     Proves that every icon has a normal appearance stream with the annotation rectangle as its box that the
    ///     content parser reads, and that the comment icon differs from the page icon.
    /// </summary>
    [Fact]
    public void PdfPage_AddTextAnnotation_Appearance_IsFormWithParseableIcon()
    {
        // Arrange
        using var document = CreateDocument();
        var page = document.Pages[0];
        var rectangle = new PdfRectangle(100, 100, 130, 120);

        // Act
        page.AddTextAnnotation(rectangle, "Note", new PdfTextAnnotationOptions { Icon = "Note", Markup = new PdfMarkupAnnotationOptions { Opacity = 0.8 } });
        page.AddTextAnnotation(rectangle, "Comment", new PdfTextAnnotationOptions { Icon = "Comment" });
        page.AddTextAnnotation(rectangle, "Other", new PdfTextAnnotationOptions { Icon = "Help" });
        var annotations = Reread(document, out var reopened);
        using var _ = reopened;

        // Assert: a form per annotation with the rectangle as box, and operators for shapes
        foreach (var annotation in annotations)
        {
            var appearance = Assert.IsType<PdfAppearance>(annotation.GetAppearance());
            Assert.Equal(PdfAppearanceKind.Normal, appearance.Kind);
            Assert.False(appearance.IsFallback);
            Assert.Equal(rectangle, appearance.BBox);
            Assert.Equal("Form", ((PdfName)appearance.Stream.Dictionary[PdfNames.Subtype]).Value);
            Assert.Contains("S", Operators(annotation, reopened));
        }

        Assert.Contains("gs", Operators(annotations[0], reopened));
        Assert.DoesNotContain("gs", Operators(annotations[1], reopened));
        Assert.Contains("h", Operators(annotations[1], reopened));
        Assert.Equal(Operators(annotations[0], reopened).Where(name => name != "gs"), Operators(annotations[2], reopened));
        Assert.NotEqual(Operators(annotations[0], reopened).Count, Operators(annotations[1], reopened).Count);
    }

    /// <summary>
    ///     Proves that a reply and a grouped annotation read back with the annotation they refer to, the reply type, and
    ///     the replies of the target, and that the returned object refers to the target it was given.
    /// </summary>
    [Fact]
    public void PdfPage_AddTextAnnotation_Reply_RoundTripsInReplyToAndReplyType()
    {
        // Arrange
        using var document = CreateDocument();
        var page = document.Pages[0];
        var rectangle = new PdfRectangle(72, 700, 92, 720);
        var note = page.AddTextAnnotation(rectangle, "Please clarify", new PdfTextAnnotationOptions { Markup = new PdfMarkupAnnotationOptions { Author = "Reviewer A" } });

        // Act
        var reply = page.AddTextAnnotation(rectangle, "Done", new PdfTextAnnotationOptions { Markup = new PdfMarkupAnnotationOptions { Author = "Author", InReplyTo = note } });
        var grouped = page.AddFreeTextAnnotation(rectangle, "Group", new PdfFreeTextAnnotationOptions
        {
            Markup = new PdfMarkupAnnotationOptions { InReplyTo = note, ReplyType = PdfAnnotationReplyType.Group },
        });
        var annotations = Reread(document, out var reopened);
        using var _ = reopened;

        // Assert
        Assert.Same(note, reply.InReplyTo);
        Assert.Equal(note.ObjectId, reply.InReplyToId);
        Assert.Equal("R", reply.ReplyType!.Value);
        Assert.Equal("Group", grouped.ReplyType!.Value);
        Assert.Same(annotations[0], annotations[1].InReplyTo);
        Assert.Equal("R", annotations[1].ReplyType!.Value);
        Assert.Equal("Group", annotations[2].ReplyType!.Value);
        Assert.Equal([1, 2], annotations[0].Replies.Select(item => item.Index));
        Assert.Equal("Done", annotations[0].Replies[0].Contents);
    }

    /// <summary>
    ///     Proves that an annotation of another document is refused as a reply target, even when its object
    ///     identifier equals that of an annotation of the page, and that nothing is added.
    /// </summary>
    [Fact]
    public void PdfPage_AddTextAnnotation_ReplyTargetOfOtherDocument_Throws()
    {
        // Arrange: two documents whose first annotation has the same object identifier
        using var document = AnnotationTestFile.CreateDocument(1);
        using var other = AnnotationTestFile.CreateDocument(1);
        var page = document.Pages[0];
        var rectangle = new PdfRectangle(0, 0, 10, 10);
        var own = page.AddTextAnnotation(rectangle);
        var foreign = other.Pages[0].AddTextAnnotation(rectangle);
        Assert.Equal(own.ObjectId, foreign.ObjectId);
        var objectCount = document.ToArray().Length;

        // Act and assert: the same-numbered foreign annotation is refused, the page's own annotation is accepted
        var exception = Assert.Throws<ArgumentException>(() => page.AddTextAnnotation(rectangle, null, new PdfTextAnnotationOptions { Markup = new PdfMarkupAnnotationOptions { InReplyTo = foreign } }));
        Assert.Contains("different document", exception.Message, StringComparison.Ordinal);
        Assert.Single(Assert.IsType<PdfArray>(page.Dictionary["Annots"]));
        Assert.Equal(objectCount, document.ToArray().Length);
        var reply = page.AddTextAnnotation(rectangle, null, new PdfTextAnnotationOptions { Markup = new PdfMarkupAnnotationOptions { InReplyTo = own } });
        Assert.Equal(own.ObjectId, reply.InReplyToId);
    }

    /// <summary>
    ///     Proves that an annotation to reply to that is not an indirect annotation of the page, and a group without a
    ///     target, are refused before anything is added.
    /// </summary>
    [Fact]
    public void PdfPage_AddTextAnnotation_InvalidReplyTarget_Throws()
    {
        // Arrange: a note on page one, a second page, and a read annotation without identity
        using var document = AnnotationTestFile.CreateDocument(2);
        var first = document.Pages[0];
        var second = document.Pages[1];
        var note = first.AddTextAnnotation(new PdfRectangle(0, 0, 10, 10));
        var rectangle = new PdfRectangle(0, 0, 10, 10);
        var direct = AnnotationTestFile.Annotation("Text");
        second.Dictionary["Annots"] = new PdfArray([direct]);
        var withoutIdentity = Assert.Single(second.GetAnnotations());
        var objectCount = document.ToArray().Length;

        // Act and assert
        Assert.Throws<ArgumentException>(() => second.AddTextAnnotation(rectangle, null, new PdfTextAnnotationOptions { Markup = new PdfMarkupAnnotationOptions { InReplyTo = note } }));
        Assert.Throws<ArgumentException>(() => second.AddTextAnnotation(rectangle, null, new PdfTextAnnotationOptions { Markup = new PdfMarkupAnnotationOptions { InReplyTo = withoutIdentity } }));
        Assert.Throws<ArgumentException>(() => first.AddTextAnnotation(rectangle, null, new PdfTextAnnotationOptions { Markup = new PdfMarkupAnnotationOptions { ReplyType = PdfAnnotationReplyType.Group } }));
        Assert.Single(Assert.IsType<PdfArray>(first.Dictionary["Annots"]));
        Assert.Equal(objectCount, document.ToArray().Length);
    }

    /// <summary>
    ///     Proves that review-state replies read back through <c>GetReviewState</c>: the latest of each model wins by
    ///     date, the state and model are written, and the reply is hidden but printable.
    /// </summary>
    [Fact]
    public void PdfPage_AddTextAnnotation_StateReplies_RoundTripThroughGetReviewState()
    {
        // Arrange: a comment to review
        using var document = CreateDocument();
        var page = document.Pages[0];
        var rectangle = new PdfRectangle(72, 700, 92, 720);
        var comment = page.AddTextAnnotation(rectangle, "Fix this", new PdfTextAnnotationOptions { Markup = new PdfMarkupAnnotationOptions { Author = "Reviewer" } });
        PdfMarkupAnnotationOptions Markup(string author, int day) => new() { Author = author, InReplyTo = comment, CreationDate = Created.AddDays(day) };

        // Act: accepted, then completed later, a marked state, and an older rejection added last
        page.AddTextAnnotation(rectangle, null, new PdfTextAnnotationOptions { State = "Accepted", Markup = Markup("Lead", 1) });
        var completed = page.AddTextAnnotation(rectangle, null, new PdfTextAnnotationOptions { State = "Completed", Markup = Markup("Author", 3) });
        page.AddTextAnnotation(rectangle, null, new PdfTextAnnotationOptions { State = "Marked", Markup = Markup("Lead", 2) });
        page.AddTextAnnotation(rectangle, null, new PdfTextAnnotationOptions { State = "Rejected", StateModel = "Review", Markup = Markup("Old", 0) });
        var annotations = Reread(document, out var reopened);
        using var _ = reopened;
        var state = annotations[0].GetReviewState();

        // Assert
        Assert.Equal("Completed", completed.State);
        Assert.Equal("Review", completed.StateModel);
        Assert.Equal(PdfAnnotationFlags.Print | PdfAnnotationFlags.Hidden, completed.Flags);
        Assert.True(state.HasState);
        Assert.Equal("Completed", state.ReviewState);
        Assert.Equal("Author", state.ReviewAuthor);
        Assert.True(state.IsMarked);
        Assert.Equal("Lead", state.MarkedAuthor);
        Assert.Equal(4, annotations[0].Replies.Count);
        Assert.False(annotations[1].GetReviewState().HasState);
    }

    /// <summary>
    ///     Proves that a state needs the annotation it replies to and a state of its model, that a model needs a state,
    ///     and that the model of the state is the one the standard implies.
    /// </summary>
    [Fact]
    public void PdfPage_AddTextAnnotation_InvalidState_Throws()
    {
        // Arrange
        using var document = CreateDocument();
        var page = document.Pages[0];
        var rectangle = new PdfRectangle(0, 0, 10, 10);
        var target = page.AddTextAnnotation(rectangle);
        var markup = new PdfMarkupAnnotationOptions { InReplyTo = target };

        // Act and assert
        Assert.Throws<ArgumentException>(() => page.AddTextAnnotation(rectangle, null, new PdfTextAnnotationOptions { State = "Accepted" }));
        Assert.Throws<ArgumentException>(() => page.AddTextAnnotation(rectangle, null, new PdfTextAnnotationOptions { State = "Bogus", Markup = markup }));
        Assert.Throws<ArgumentException>(() => page.AddTextAnnotation(rectangle, null, new PdfTextAnnotationOptions { State = "Marked", StateModel = "Review", Markup = markup }));
        Assert.Throws<ArgumentException>(() => page.AddTextAnnotation(rectangle, null, new PdfTextAnnotationOptions { State = "Accepted", StateModel = "Other", Markup = markup }));
        Assert.Throws<ArgumentException>(() => page.AddTextAnnotation(rectangle, null, new PdfTextAnnotationOptions { StateModel = "Review" }));
        Assert.Equal("Marked", page.AddTextAnnotation(rectangle, null, new PdfTextAnnotationOptions { State = "Unmarked", Markup = markup }).StateModel);
        Assert.Equal(2, Assert.IsType<PdfArray>(page.Dictionary["Annots"]).Count);
    }

    /// <summary>
    ///     Proves that a popup is added after its parent with the parent link, the open state, and the default or given
    ///     rectangle, and reads back as the popup of the annotation.
    /// </summary>
    [Fact]
    public void PdfPage_AddTextAnnotation_Popup_RoundTripsParentLink()
    {
        // Arrange
        using var document = CreateDocument();
        var page = document.Pages[0];
        var rectangle = new PdfRectangle(72, 700, 92, 720);

        // Act
        var defaulted = page.AddTextAnnotation(rectangle, "A", new PdfTextAnnotationOptions { IsOpen = true, Markup = new PdfMarkupAnnotationOptions { IncludePopup = true } });
        var placed = page.AddHighlightAnnotation([PdfQuadrilateral.FromRectangle(rectangle, PdfMatrix.Identity)], "B", new PdfMarkupAnnotationOptions { PopupRectangle = new PdfRectangle(300, 600, 400, 650) });
        var none = page.AddTextAnnotation(rectangle, "C");
        var annotations = Reread(document, out var reopened);
        using var _ = reopened;

        // Assert: parent, popup, parent, popup, plain
        Assert.Equal(5, annotations.Count);
        Assert.Same(defaulted.Popup, defaulted.Popup);
        Assert.Equal(new PdfRectangle(96, 620, 296, 720), defaulted.Popup!.Rectangle);
        Assert.True(defaulted.Popup.IsOpen);
        Assert.Same(defaulted, defaulted.Popup.Parent);
        Assert.Equal(new PdfRectangle(300, 600, 400, 650), placed.Popup!.Rectangle);
        Assert.False(placed.Popup.IsOpen);
        Assert.Null(none.Popup);
        var popup = Assert.IsType<PdfPopupAnnotation>(annotations[1]);
        Assert.Same(annotations[0], popup.Parent);
        Assert.Same(popup, annotations[0].Popup);
        Assert.Same(annotations[2].Popup, annotations[3]);
        Assert.Null(annotations[4].Popup);
    }

    /// <summary>
    ///     Proves that a free text annotation reads back with its text, justification, and a default appearance string
    ///     that holds the font size and the color, and has a border dictionary and a background color.
    /// </summary>
    [Fact]
    public void PdfPage_AddFreeTextAnnotation_AllOptions_RoundTripsThroughTypedReader()
    {
        // Arrange
        using var document = CreateDocument();
        var page = document.Pages[0];
        var rectangle = new PdfRectangle(72, 600, 272, 660);
        var options = new PdfFreeTextAnnotationOptions
        {
            FontSize = 10.5,
            TextColor = PdfColor.FromRgb(1, 0, 0),
            Justification = PdfTextJustification.Center,
            BorderWidth = 2,
            Font = PdfStandardFont.TimesRoman,
            Markup = new PdfMarkupAnnotationOptions { Author = "Typist", CreationDate = Created, Color = PdfColor.FromGray(0.9) },
        };

        // Act
        var returned = page.AddFreeTextAnnotation(rectangle, "Typewriter note", options);
        var annotations = Reread(document, out var reopened);
        using var _ = reopened;
        var read = Assert.IsType<PdfFreeTextAnnotation>(Assert.Single(annotations));

        // Assert
        foreach (var annotation in new[] { returned, read })
        {
            Assert.Equal("Typewriter note", annotation.Contents);
            Assert.Equal("Typist", annotation.Title);
            Assert.Equal(Created, annotation.CreationDate);
            Assert.Equal(PdfTextJustification.Center, annotation.Justification);
            Assert.Equal("/F1 10.5 Tf 1 0 0 rg", annotation.DefaultAppearance);
            Assert.Equal("FreeText", annotation.Intent);
            Assert.Equal(PdfAnnotationFlags.Print, annotation.Flags);
        }

        Assert.Equal([0.9], Numbers(read, "C"));
        var border = Assert.IsType<PdfDictionary>(read.Dictionary["BS"]);
        Assert.Equal(2.0, Assert.IsType<PdfNumber>(border["W"], exactMatch: false).ToDouble());
    }

    /// <summary>
    ///     Proves that the default free text options give 12 point black Helvetica with the gray default appearance,
    ///     and that no background is written without a color.
    /// </summary>
    [Fact]
    public void PdfPage_AddFreeTextAnnotation_Defaults_WriteGrayAppearanceString()
    {
        // Arrange
        using var document = CreateDocument();

        // Act
        var annotation = document.Pages[0].AddFreeTextAnnotation(new PdfRectangle(10, 10, 110, 40), string.Empty);

        // Assert
        Assert.Equal("/F1 12 Tf 0 g", annotation.DefaultAppearance);
        Assert.Equal(PdfTextJustification.Left, annotation.Justification);
        Assert.False(annotation.Dictionary.ContainsKey("C"));
    }

    /// <summary>
    ///     Proves that the free text appearance draws the wrapped text, which the text extractor finds in the annotation
    ///     appearance, and that CMYK and RGB text colors are written with their operators.
    /// </summary>
    [Fact]
    public void PdfPage_AddFreeTextAnnotation_Appearance_ShowsWrappedTextInEmbeddedFont()
    {
        // Arrange
        using var document = CreateDocument();
        var page = document.Pages[0];
        var font = PdfEmbeddedFont.Load(FontFixtures.OpenSans());
        var options = new PdfFreeTextAnnotationOptions { Font = font, FontSize = 12, TextColor = PdfColor.FromCmyk(0, 0, 0, 1), Markup = new PdfMarkupAnnotationOptions { Color = PdfColor.FromRgb(1, 1, 0.8), Opacity = 0.9 } };

        // Act
        var returned = page.AddFreeTextAnnotation(new PdfRectangle(72, 600, 172, 660), "Alpha beta gamma delta epsilon\nZeta", options);
        var annotations = Reread(document, out var reopened);
        using var _ = reopened;
        var text = PdfTextExtractor.ExtractAnnotationAppearances(
            reopened.Pages[0],
            new PdfTextExtractionOptions { AnnotationAppearances = PdfAnnotationAppearanceKinds.FreeText },
            TestContext.Current.CancellationToken).Text;
        var operators = Operators(annotations[0], reopened);

        // Assert: the words are in the appearance, wrapped over lines; the operators set the colors and clip
        Assert.Equal("/F1 12 Tf 0 0 0 1 k", returned.DefaultAppearance);
        Assert.Contains("Alpha", text, StringComparison.Ordinal);
        Assert.Contains("Zeta", text, StringComparison.Ordinal);
        Assert.Contains("epsilon", text, StringComparison.Ordinal);
        Assert.Contains("W", operators);
        Assert.Contains("Tj", operators);
        Assert.Contains("re", operators);
        Assert.True(operators.Count(name => name == "Tj") >= 3);
    }

    /// <summary>
    ///     Proves that each text markup kind reads back as a text markup annotation of its subtype with its quadrilaterals,
    ///     bounds, color, text, and author, and an appearance stream of the right kind of drawing.
    /// </summary>
    /// <param name="subtype">The subtype.</param>
    /// <param name="red">The red component of the default color.</param>
    /// <param name="green">The green component of the default color.</param>
    /// <param name="blue">The blue component of the default color.</param>
    [Theory]
    [InlineData("Highlight", 1.0, 1.0, 0.0)]
    [InlineData("Underline", 0.0, 0.6, 0.0)]
    [InlineData("StrikeOut", 1.0, 0.0, 0.0)]
    [InlineData("Squiggly", 1.0, 0.0, 0.0)]
    public void PdfPage_AddTextMarkupAnnotation_EachKind_RoundTripsQuadPointsAndAppearance(string subtype, double red, double green, double blue)
    {
        // Arrange: two lines of text and one rotated run
        using var document = CreateDocument();
        var page = document.Pages[0];
        var quads = new[]
        {
            PdfQuadrilateral.FromRectangle(new PdfRectangle(72, 700, 200, 712), PdfMatrix.Identity),
            PdfQuadrilateral.FromRectangle(new PdfRectangle(72, 686, 150, 698), PdfMatrix.Identity),
            new PdfQuadrilateral(new PdfPoint(300, 500), new PdfPoint(310, 510), new PdfPoint(300, 520), new PdfPoint(290, 510)),
        };
        var options = new PdfMarkupAnnotationOptions { Author = "Reviewer", Subject = "Marked", CreationDate = Created };

        // Act
        var returned = subtype switch
        {
            "Highlight" => page.AddHighlightAnnotation(quads, "Marked text", options),
            "Underline" => page.AddUnderlineAnnotation(quads, "Marked text", options),
            "StrikeOut" => page.AddStrikeOutAnnotation(quads, "Marked text", options),
            _ => page.AddSquigglyAnnotation(quads, "Marked text", options),
        };
        var annotations = Reread(document, out var reopened);
        using var _ = reopened;
        var read = Assert.IsType<PdfTextMarkupAnnotation>(Assert.Single(annotations));
        var operators = Operators(read, reopened);
        var appearance = Assert.IsType<PdfAppearance>(read.GetAppearance());

        // Assert
        foreach (var annotation in new[] { returned, read })
        {
            Assert.Equal(subtype, annotation.Subtype!.Value);
            Assert.Equal("Marked text", annotation.Contents);
            Assert.Equal("Reviewer", annotation.Title);
            Assert.Equal("Marked", annotation.Subject);
            Assert.Equal(Created, annotation.CreationDate);
            Assert.Equal(PdfAnnotationFlags.Print, annotation.Flags);
            Assert.Equal(quads.Select(quad => quad.GetBounds()), annotation.QuadPoints.Select(quad => quad.GetBounds()));
            Assert.Equal(new PdfRectangle(72, 500, 310, 712), annotation.Rectangle);
        }

        Assert.Equal(quads[2].TopLeft, read.QuadPoints[2].TopLeft);
        Assert.Equal([red, green, blue], Numbers(read, "C"));
        Assert.Equal(read.Rectangle, appearance.BBox);
        Assert.Equal(subtype == "Highlight", operators.Contains("f"));
        Assert.Equal(subtype != "Highlight", operators.Contains("S"));
        Assert.Equal(subtype == "Highlight", operators.Contains("gs"));
        Assert.Equal(subtype == "Squiggly", operators.Count(name => name == "l") > 3 * quads.Length);
    }

    /// <summary>
    ///     Proves that the highlight appearance uses an extended graphics state with the Multiply blend mode and the
    ///     opacity, and that an underline with opacity gets the opacity only.
    /// </summary>
    [Fact]
    public void PdfPage_AddHighlightAnnotation_Appearance_UsesMultiplyBlendAndOpacity()
    {
        // Arrange
        using var document = CreateDocument();
        var page = document.Pages[0];
        PdfQuadrilateral[] quads = [PdfQuadrilateral.FromRectangle(new PdfRectangle(72, 700, 200, 712), PdfMatrix.Identity)];

        // Act
        page.AddHighlightAnnotation(quads, null, new PdfMarkupAnnotationOptions { Opacity = 0.4, Color = PdfColor.FromRgb(0, 1, 0) });
        page.AddUnderlineAnnotation(quads, null, new PdfMarkupAnnotationOptions { Opacity = 0.4 });
        var annotations = Reread(document, out var reopened);
        using var _ = reopened;
        PdfDictionary State(PdfAnnotation annotation)
        {
            var resources = Assert.IsType<PdfDictionary>(reopened.Resolve(Assert.IsType<PdfAppearance>(annotation.GetAppearance()).Stream.Dictionary[PdfNames.Resources]));
            var states = Assert.IsType<PdfDictionary>(reopened.Resolve(resources["ExtGState"]));
            return Assert.IsType<PdfDictionary>(reopened.Resolve(Assert.Single(states).Value));
        }

        // Assert
        var highlight = State(annotations[0]);
        Assert.Equal("Multiply", ((PdfName)highlight["BM"]).Value);
        Assert.Equal(0.4, ((PdfNumber)highlight["ca"]).ToDouble());
        Assert.Equal(0.4, ((PdfNumber)highlight["CA"]).ToDouble());
        Assert.Equal(0.4, Number(annotations[0], "CA"));
        Assert.False(State(annotations[1]).ContainsKey("BM"));
        Assert.Equal([0.0, 1.0, 0.0], Numbers(annotations[0], "C"));
    }

    /// <summary>
    ///     Proves that invalid arguments are refused: null and empty lists, rectangles without an area, and options values
    ///     that are out of range.
    /// </summary>
    [Fact]
    public void PdfPage_AddAnnotation_InvalidArguments_Throw()
    {
        // Arrange
        using var document = CreateDocument();
        var page = document.Pages[0];
        var flat = new PdfRectangle(0, 0, 10, 0);

        // Act and assert
        Assert.Throws<ArgumentNullException>(() => page.AddHighlightAnnotation(null!));
        Assert.Throws<ArgumentException>(() => page.AddUnderlineAnnotation([]));
        Assert.Throws<ArgumentException>(() => page.AddTextAnnotation(flat));
        Assert.Throws<ArgumentException>(() => page.AddFreeTextAnnotation(flat, "x"));
        Assert.Throws<ArgumentNullException>(() => page.AddFreeTextAnnotation(new PdfRectangle(0, 0, 10, 10), null!));
        Assert.Throws<ArgumentOutOfRangeException>(() => new PdfMarkupAnnotationOptions { Opacity = 1.5 });
        Assert.Throws<ArgumentOutOfRangeException>(() => new PdfMarkupAnnotationOptions { Opacity = double.NaN });
        Assert.Throws<ArgumentOutOfRangeException>(() => new PdfMarkupAnnotationOptions { ReplyType = (PdfAnnotationReplyType)7 });
        Assert.Throws<ArgumentNullException>(() => new PdfTextAnnotationOptions { Markup = null! });
        Assert.Throws<ArgumentNullException>(() => new PdfTextAnnotationOptions { Icon = null! });
        Assert.Throws<ArgumentException>(() => new PdfTextAnnotationOptions { Icon = string.Empty });
        Assert.Throws<ArgumentNullException>(() => new PdfFreeTextAnnotationOptions { Markup = null! });
        Assert.Throws<ArgumentNullException>(() => new PdfFreeTextAnnotationOptions { Font = null! });
        Assert.Throws<ArgumentOutOfRangeException>(() => new PdfFreeTextAnnotationOptions { FontSize = 0 });
        Assert.Throws<ArgumentOutOfRangeException>(() => new PdfFreeTextAnnotationOptions { FontSize = double.PositiveInfinity });
        Assert.Throws<ArgumentOutOfRangeException>(() => new PdfFreeTextAnnotationOptions { BorderWidth = -1 });
        Assert.Throws<ArgumentOutOfRangeException>(() => new PdfFreeTextAnnotationOptions { Justification = (PdfTextJustification)9 });
        Assert.Null(page.Dictionary.Get("Annots"));
    }

    /// <summary>
    ///     Proves that annotations are added to a page that already has an annotations array, direct or indirect, and
    ///     after a link, in order, with the returned index of each.
    /// </summary>
    [Fact]
    public void PdfPage_AddTextAnnotation_ExistingAnnots_AppendsInOrder()
    {
        // Arrange
        using var document = CreateDocument();
        var page = document.Pages[0];
        var existing = new PdfArray();
        page.Dictionary["Annots"] = document.AddObject(existing);
        page.AddLinkAnnotation(new PdfRectangle(0, 0, 10, 10), new Uri("https://example.com/"));

        // Act
        var note = page.AddTextAnnotation(new PdfRectangle(20, 20, 40, 40), "N");
        var markup = page.AddHighlightAnnotation([PdfQuadrilateral.FromRectangle(new PdfRectangle(0, 50, 80, 60), PdfMatrix.Identity)]);
        var annotations = Reread(document, out var reopened);
        using var _ = reopened;

        // Assert
        Assert.Equal(3, existing.Count);
        Assert.Equal([0, 1, 2], annotations.Select(annotation => annotation.Index));
        Assert.Equal(1, note.Index);
        Assert.Equal(2, markup.Index);
        Assert.IsType<PdfLinkAnnotation>(annotations[0]);
        Assert.IsType<PdfTextMarkupAnnotation>(annotations[2]);
    }

    /// <summary>
    ///     Proves that annotations added to an opened document are written by an incremental save as a new revision that
    ///     keeps the original bytes and reads back, with their appearance streams, popups, and replies.
    /// </summary>
    [Fact]
    public void PdfPage_AddTextAnnotation_IncrementalSave_AppendsRevisionWithAnnotations()
    {
        // Arrange: a saved document with one existing note
        using var built = CreateDocument();
        built.Pages[0].AddTextAnnotation(new PdfRectangle(10, 10, 30, 30), "Existing");
        var original = built.ToArray();
        using var opened = PdfDocument.Open(original);
        var page = opened.Pages[0];
        var existing = Assert.Single(page.GetAnnotations());

        // Act: reply, mark up, and add free text with a standard font and a popup
        page.AddTextAnnotation(new PdfRectangle(10, 10, 30, 30), "Reply", new PdfTextAnnotationOptions { Markup = new PdfMarkupAnnotationOptions { InReplyTo = existing, IncludePopup = true } });
        page.AddHighlightAnnotation([PdfQuadrilateral.FromRectangle(new PdfRectangle(0, 50, 80, 60), PdfMatrix.Identity)], "Mark");
        page.AddFreeTextAnnotation(new PdfRectangle(0, 100, 100, 130), "Typed");
        var updated = opened.ToArray(new PdfSaveOptions { Mode = PdfSaveMode.Incremental });
        using var reopened = PdfDocument.Open(updated);
        var annotations = reopened.Pages[0].GetAnnotations();

        // Assert
        Assert.True(updated.AsSpan().StartsWith(original));
        Assert.Equal(2, reopened.Revisions.Count);
        Assert.Equal(5, annotations.Count);
        Assert.Equal("Existing", annotations[0].Contents);
        Assert.Equal(existing.ObjectId, annotations[1].InReplyTo!.ObjectId);
        Assert.IsType<PdfPopupAnnotation>(annotations[2]);
        Assert.Same(annotations[2], annotations[1].Popup);
        Assert.All(annotations.Where(annotation => annotation is not PdfPopupAnnotation), annotation => Assert.NotNull(annotation.GetAppearance()));
        Assert.Contains("Tj", Operators(annotations[4], reopened));
        Assert.Contains("f", Operators(annotations[3], reopened));
    }

    /// <summary>
    ///     Proves that a tagged PDF/UA document with the annotations added to structure elements, a described note, an
    ///     embedded font in the free text, and a hidden state change in the structure has no PDF/UA problem.
    /// </summary>
    [Fact]
    public void PdfPage_AddAnnotation_TaggedDocument_PassesPdfUaChecker()
    {
        // Arrange: a tagged page with a paragraph
        var font = PdfEmbeddedFont.Load(FontFixtures.OpenSans());
        using var built = PdfDocument.Create();
        built.Language = "en";
        built.StructureBuilder.EnablePdfUa("Reviewed");
        var page = built.AddPage(PdfPageSize.A4);
        var content = page.BeginContent();
        var paragraph = built.StructureBuilder.BeginElement(PdfStandardStructureType.P);
        using (content.Tag(paragraph))
        {
            content.BeginText().SetFont(font, 12).MoveText(72, 700).ShowText("Reviewed text").EndText();
        }

        content.Finish();
        paragraph.End();

        // Act: add every kind, each in an Annot element
        var rectangle = new PdfRectangle(72, 650, 92, 670);
        var quads = new[] { PdfQuadrilateral.FromRectangle(new PdfRectangle(72, 698, 150, 712), PdfMatrix.Identity) };
        var note = page.AddTextAnnotation(rectangle, "Please clarify", new PdfTextAnnotationOptions { Markup = new PdfMarkupAnnotationOptions { Author = "A", IncludePopup = true } });
        var reply = page.AddTextAnnotation(rectangle, "Accepted", new PdfTextAnnotationOptions { State = "Accepted", Markup = new PdfMarkupAnnotationOptions { InReplyTo = note } });
        PdfAnnotation[] annotations =
        [
            note,
            reply,
            page.AddFreeTextAnnotation(new PdfRectangle(72, 600, 272, 640), "Typed note", new PdfFreeTextAnnotationOptions { Font = font }),
            page.AddHighlightAnnotation(quads, "Highlighted"),
            page.AddUnderlineAnnotation(quads, "Underlined"),
            page.AddStrikeOutAnnotation(quads, "Struck out"),
            page.AddSquigglyAnnotation(quads, "Wavy"),
        ];
        foreach (var annotation in annotations)
        {
            using var holder = built.StructureBuilder.BeginElement(PdfStandardStructureType.Annot);
            holder.AddAnnotation(page, annotation);
        }

        using var document = PdfDocument.Open(built.ToArray());

        // Assert
        Assert.Empty(PdfUaChecker.Check(document));
        Assert.Equal(8, document.Pages[0].GetAnnotations().Count);
    }

    /// <summary>
    ///     Proves that an annotation outside the structure and a note without a description are reported by the PDF/UA
    ///     checker, so the builders do not hide those requirements.
    /// </summary>
    [Fact]
    public void PdfPage_AddAnnotation_UntaggedAnnotation_IsReportedByPdfUaChecker()
    {
        // Arrange: a PDF/UA document with a note that is not in the structure and has no contents
        using var built = PdfDocument.Create();
        built.Language = "en";
        built.StructureBuilder.EnablePdfUa("Title");
        var page = built.AddPage(PdfPageSize.A4);
        var note = page.AddTextAnnotation(new PdfRectangle(0, 0, 20, 20));
        using (var holder = built.StructureBuilder.BeginElement(PdfStandardStructureType.Annot))
        {
            holder.AddAnnotation(page, note);
        }

        page.AddHighlightAnnotation([PdfQuadrilateral.FromRectangle(new PdfRectangle(0, 50, 80, 60), PdfMatrix.Identity)], "Loose");
        using var document = PdfDocument.Open(built.ToArray());

        // Act
        var kinds = PdfUaChecker.Check(document).Select(issue => issue.Kind).ToList();

        // Assert
        Assert.Contains(PdfUaIssueKind.UnreferencedAnnotation, kinds);
        Assert.Contains(PdfUaIssueKind.MissingAnnotationDescription, kinds);
    }

    /// <summary>
    ///     Proves that a PDF/A document with a note, a free text annotation in an embedded font, and markups has no
    ///     PDF/A problem, with the appearance streams and the print flag the standard requires, and that a free text
    ///     annotation in a standard font is reported as a font that is not embedded.
    /// </summary>
    [Fact]
    public void PdfPage_AddAnnotation_PdfADocument_PassesPdfAChecker()
    {
        // Arrange
        static PdfDocument Build(PdfFont freeTextFont)
        {
            using var built = PdfDocument.Create();
            var page = built.AddPage(PdfPageSize.A4);
            page.BeginContent().BeginText().SetFont(PdfEmbeddedFont.Load(FontFixtures.OpenSans()), 12).MoveText(72, 700).ShowText("Text").EndText().Finish();
            built.Info.Title = "Report";
            var quads = new[] { PdfQuadrilateral.FromRectangle(new PdfRectangle(72, 698, 150, 712), PdfMatrix.Identity) };
            var note = page.AddTextAnnotation(new PdfRectangle(72, 650, 92, 670), "Note", new PdfTextAnnotationOptions { Markup = new PdfMarkupAnnotationOptions { IncludePopup = true } });
            page.AddTextAnnotation(new PdfRectangle(72, 650, 92, 670), "Reply", new PdfTextAnnotationOptions { Markup = new PdfMarkupAnnotationOptions { InReplyTo = note } });
            page.AddFreeTextAnnotation(new PdfRectangle(72, 600, 272, 640), "Typed", new PdfFreeTextAnnotationOptions { Font = freeTextFont });
            page.AddHighlightAnnotation(quads, "Highlight");
            page.AddSquigglyAnnotation(quads);
            built.EnablePdfA(PdfAConformance.A3b);
            return PdfDocument.Open(built.ToArray());
        }

        using var embedded = Build(PdfEmbeddedFont.Load(FontFixtures.OpenSans()));
        using var standard = Build(PdfStandardFont.Helvetica);

        // Act
        var embeddedIssues = PdfAChecker.Check(embedded).Select(issue => issue.Kind).ToList();
        var standardIssues = PdfAChecker.Check(standard).Select(issue => issue.Kind).ToList();

        // Assert: print flag and appearance on every annotation but the popup
        Assert.Empty(embeddedIssues);
        Assert.Contains(PdfAIssueKind.FontNotEmbedded, standardIssues);
        foreach (var annotation in embedded.Pages[0].GetAnnotations().Where(annotation => annotation is not PdfPopupAnnotation))
        {
            Assert.True(annotation.Flags.HasFlag(PdfAnnotationFlags.Print));
            Assert.False(annotation.Flags.HasFlag(PdfAnnotationFlags.Hidden));
            Assert.NotNull(annotation.GetAppearance());
        }
    }
}
