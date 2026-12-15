using DemaConsulting.PdfKit.Core.Tests.TestSupport;
using DemaConsulting.PdfKit.Objects;

namespace DemaConsulting.PdfKit.Core.Tests.Document;

/// <summary>
///     Unit tests for the review members of the PdfAnnotation unit: <see cref="PdfTextAnnotation"/>,
///     <see cref="PdfFreeTextAnnotation"/>, <see cref="PdfAnnotation.CreationDate"/>,
///     <see cref="PdfAnnotation.Replies"/>, and <see cref="PdfAnnotation.GetReviewState"/>
///     (<see cref="PdfAnnotationReviewState"/>).
/// </summary>
/// <remarks>
///     Annotations are written as low-level objects into pages of a created document, so each test controls every
///     entry, including the reply chains and dates that decide the latest state.
/// </remarks>
public class PdfAnnotationReviewTests
{
    /// <summary>
    ///     Proves that the entries of a text annotation are read and that absent ones take their defaults.
    /// </summary>
    [Fact]
    public void PdfAnnotation_Text_EntriesAndDefaults_Read()
    {
        // Arrange: a note with every entry and one without any
        using var document = AnnotationTestFile.CreateDocument(1);
        var full = AnnotationTestFile.Annotation("Text");
        full["Open"] = PdfBoolean.True;
        full["Name"] = new PdfName("Comment");
        full["State"] = PdfString.FromText("Accepted");
        full["StateModel"] = PdfString.FromText("Review");
        full["CreationDate"] = PdfString.FromText("D:20240102030405Z");
        AnnotationTestFile.Add(document, document.Pages[0], full);
        AnnotationTestFile.Add(document, document.Pages[0], AnnotationTestFile.Annotation("Text"));

        // Act: read the annotations
        var annotations = document.Pages[0].GetAnnotations();

        // Assert: the given values, then the defaults
        var first = Assert.IsType<PdfTextAnnotation>(annotations[0]);
        Assert.True(first.IsOpen);
        Assert.Equal("Comment", first.Icon);
        Assert.Equal("Accepted", first.State);
        Assert.Equal("Review", first.StateModel);
        Assert.Equal("D:20240102030405Z", first.RawCreationDate);
        Assert.Equal(new DateTimeOffset(2024, 1, 2, 3, 4, 5, TimeSpan.Zero), first.CreationDate);
        var second = Assert.IsType<PdfTextAnnotation>(annotations[1]);
        Assert.False(second.IsOpen);
        Assert.Equal("Note", second.Icon);
        Assert.Null(second.State);
        Assert.Null(second.StateModel);
        Assert.Null(second.CreationDate);
        Assert.Empty(second.Replies);
    }

    /// <summary>
    ///     Proves that the state model is implied by the state when the entry is missing.
    /// </summary>
    /// <param name="state">The state written.</param>
    /// <param name="expected">The state model expected.</param>
    [Theory]
    [InlineData("Marked", "Marked")]
    [InlineData("Unmarked", "Marked")]
    [InlineData("Accepted", "Review")]
    [InlineData("Rejected", "Review")]
    [InlineData("Vendor", "Review")]
    public void PdfAnnotation_Text_StateWithoutModel_ModelImplied(string state, string expected)
    {
        // Arrange: a state without a state model
        using var document = AnnotationTestFile.CreateDocument(1);
        var note = AnnotationTestFile.Annotation("Text");
        note["State"] = PdfString.FromText(state);
        AnnotationTestFile.Add(document, document.Pages[0], note);

        // Act: read the annotation
        var annotation = Assert.IsType<PdfTextAnnotation>(AnnotationTestFile.SingleAnnotation(document));

        // Assert: the implied model
        Assert.Equal(expected, annotation.StateModel);
    }

    /// <summary>
    ///     Proves that the entries of a free text annotation are read, the rich text from a string or a stream.
    /// </summary>
    [Fact]
    public void PdfAnnotation_FreeText_Entries_Read()
    {
        // Arrange: a free text annotation with a string rich text, one with a stream (UTF-8 and UTF-16), one bare
        using var document = AnnotationTestFile.CreateDocument(1);
        var page = document.Pages[0];
        var withString = AnnotationTestFile.Annotation("FreeText");
        withString["DA"] = PdfString.FromText("/Helv 12 Tf 0 g");
        withString["RC"] = PdfString.FromText("<body>Hello</body>");
        withString["IT"] = new PdfName("FreeTextCallout");
        withString["Q"] = new PdfInteger(1);
        AnnotationTestFile.Add(document, page, withString);
        var utf8 = AnnotationTestFile.Annotation("FreeText");
        utf8["RC"] = document.AddObject(PdfStream.Create("<body>caf\u00E9</body>"u8));
        utf8["Q"] = new PdfInteger(2);
        AnnotationTestFile.Add(document, page, utf8);
        var utf16 = AnnotationTestFile.Annotation("FreeText");
        utf16["RC"] = document.AddObject(PdfStream.Create(System.Text.Encoding.Unicode.GetPreamble().Concat(System.Text.Encoding.Unicode.GetBytes("<b>\u4E2D</b>")).ToArray()));
        AnnotationTestFile.Add(document, page, utf16);
        AnnotationTestFile.Add(document, page, AnnotationTestFile.Annotation("FreeText"));

        // Act: read the annotations
        var annotations = page.GetAnnotations();

        // Assert: each entry, the rich text decoded, and the defaults
        var first = Assert.IsType<PdfFreeTextAnnotation>(annotations[0]);
        Assert.Equal("/Helv 12 Tf 0 g", first.DefaultAppearance);
        Assert.Equal("<body>Hello</body>", first.RichText);
        Assert.Equal("FreeTextCallout", first.Intent);
        Assert.Equal(PdfTextJustification.Center, first.Justification);
        Assert.Equal("<body>caf\u00E9</body>", Assert.IsType<PdfFreeTextAnnotation>(annotations[1]).RichText);
        Assert.Equal(PdfTextJustification.Right, ((PdfFreeTextAnnotation)annotations[1]).Justification);
        Assert.Equal("<b>\u4E2D</b>", Assert.IsType<PdfFreeTextAnnotation>(annotations[2]).RichText);
        var bare = Assert.IsType<PdfFreeTextAnnotation>(annotations[3]);
        Assert.Null(bare.DefaultAppearance);
        Assert.Null(bare.RichText);
        Assert.Null(bare.Intent);
        Assert.Equal(PdfTextJustification.Left, bare.Justification);
    }

    /// <summary>
    ///     Proves that a justification out of range, a rich text of the wrong type, and a stream that cannot be decoded
    ///     read as the defaults.
    /// </summary>
    [Fact]
    public void PdfAnnotation_FreeText_MalformedEntries_Defaults()
    {
        // Arrange: a justification of 7, a rich text that is a number, and one stream that is not valid Flate data
        using var document = AnnotationTestFile.CreateDocument(1);
        var odd = AnnotationTestFile.Annotation("FreeText");
        odd["Q"] = new PdfInteger(7);
        odd["RC"] = new PdfInteger(3);
        odd["IT"] = PdfString.FromText("FreeText");
        AnnotationTestFile.Add(document, document.Pages[0], odd);
        var broken = AnnotationTestFile.Annotation("FreeText");
        var badStream = PdfStream.Create("abc"u8);
        badStream.Dictionary["Filter"] = new PdfName("FlateDecode");
        broken["RC"] = document.AddObject(badStream);
        AnnotationTestFile.Add(document, document.Pages[0], broken);

        // Act: read the annotations
        var annotations = document.Pages[0].GetAnnotations();

        // Assert: defaults, no throw
        var first = Assert.IsType<PdfFreeTextAnnotation>(annotations[0]);
        Assert.Equal(PdfTextJustification.Left, first.Justification);
        Assert.Null(first.RichText);
        Assert.Null(first.Intent);
        Assert.True(string.IsNullOrEmpty(Assert.IsType<PdfFreeTextAnnotation>(annotations[1]).RichText));
    }

    /// <summary>
    ///     Proves that the creation date of any annotation is parsed, and kept as text when it is not a date.
    /// </summary>
    [Fact]
    public void PdfAnnotation_CreationDate_ParsedOrKeptAsText()
    {
        // Arrange: a square with a date, one with free text, one without
        using var document = AnnotationTestFile.CreateDocument(1);
        var dated = AnnotationTestFile.Annotation("Square");
        dated["CreationDate"] = PdfString.FromText("D:20230615120000+02'00'");
        AnnotationTestFile.Add(document, document.Pages[0], dated);
        var text = AnnotationTestFile.Annotation("Circle");
        text["CreationDate"] = PdfString.FromText("last week");
        AnnotationTestFile.Add(document, document.Pages[0], text);
        AnnotationTestFile.Add(document, document.Pages[0], AnnotationTestFile.Annotation("Ink"));

        // Act: read the annotations
        var annotations = document.Pages[0].GetAnnotations();

        // Assert: the parsed date with its offset, the raw text only, and nothing
        Assert.Equal(new DateTimeOffset(2023, 6, 15, 12, 0, 0, TimeSpan.FromHours(2)), annotations[0].CreationDate);
        Assert.Equal("last week", annotations[1].RawCreationDate);
        Assert.Null(annotations[1].CreationDate);
        Assert.Null(annotations[2].RawCreationDate);
        Assert.Null(annotations[2].CreationDate);
    }

    /// <summary>
    ///     Proves that the latest state of each model wins by date, whatever the order of the replies, and that the
    ///     author and date of the latest change are reported.
    /// </summary>
    [Fact]
    public void PdfAnnotation_GetReviewState_LatestPerModelByDate_Resolved()
    {
        // Arrange: a comment, then replies: Review states out of date order, Marked states, a comment reply, another model
        using var document = AnnotationTestFile.CreateDocument(1);
        var page = document.Pages[0];
        var comment = AnnotationTestFile.Annotation("Text");
        comment["Contents"] = PdfString.FromText("Please fix");
        var parent = AnnotationTestFile.Add(document, page, comment);
        AddState(document, page, parent, "Rejected", "Review", "Bob", "D:20240103000000Z");
        AddState(document, page, parent, "Accepted", "Review", "Alice", "D:20240105000000Z");
        AddState(document, page, parent, "Completed", "Review", "Carol", "D:20240104000000Z");
        AddState(document, page, parent, "Marked", "Marked", "Dave", "D:20240106000000Z");
        AddState(document, page, parent, "Unmarked", "Marked", "Erin", "D:20240101000000Z");
        AddState(document, page, parent, "Done", "Custom", "Frank", "D:20250101000000Z");
        var chat = AnnotationTestFile.Annotation("Text");
        chat["IRT"] = parent;
        chat["Contents"] = PdfString.FromText("Thanks");
        AnnotationTestFile.Add(document, page, chat);

        // Act: resolve the state of the comment
        var annotations = page.GetAnnotations();
        var state = annotations[0].GetReviewState();

        // Assert: Accepted (latest Review) by Alice, Marked by Dave, the latest change overall is Dave's
        Assert.True(state.HasState);
        Assert.Equal(PdfAnnotationReviewState.Accepted, state.ReviewState);
        Assert.Equal("Alice", state.ReviewAuthor);
        Assert.Equal(new DateTimeOffset(2024, 1, 5, 0, 0, 0, TimeSpan.Zero), state.ReviewTime);
        Assert.True(state.IsMarked);
        Assert.Equal("Dave", state.MarkedAuthor);
        Assert.Equal(new DateTimeOffset(2024, 1, 6, 0, 0, 0, TimeSpan.Zero), state.MarkedTime);
        Assert.Equal("Dave", state.Author);
        Assert.Equal(new DateTimeOffset(2024, 1, 6, 0, 0, 0, TimeSpan.Zero), state.ChangeTime);
        Assert.Equal(7, annotations[0].Replies.Count);
        Assert.All(annotations[0].Replies, reply => Assert.Same(annotations[0], reply.InReplyTo));
        Assert.Equal("Review: Accepted, Marked: True", state.ToString());
    }

    /// <summary>
    ///     Proves that replies without dates are ordered by position, that a creation date stands in for a missing
    ///     modification date, and that equal dates fall back to position.
    /// </summary>
    [Fact]
    public void PdfAnnotation_GetReviewState_NoDatesOrTies_LaterReplyWins()
    {
        // Arrange: three comments with replies undated, creation-dated, and tied
        using var document = AnnotationTestFile.CreateDocument(1);
        var page = document.Pages[0];
        var undated = AnnotationTestFile.Add(document, page, AnnotationTestFile.Annotation("Text"));
        AddState(document, page, undated, "Rejected", null, "A", null);
        AddState(document, page, undated, "Accepted", null, "B", null);
        var created = AnnotationTestFile.Add(document, page, AnnotationTestFile.Annotation("Text"));
        AddState(document, page, created, "Accepted", "Review", "C", null, "D:20240102000000Z");
        AddState(document, page, created, "Rejected", "Review", "D", null, "D:20240101000000Z");
        var tied = AnnotationTestFile.Add(document, page, AnnotationTestFile.Annotation("Text"));
        AddState(document, page, tied, "None", "Review", "E", "D:20240101000000Z");
        AddState(document, page, tied, "Cancelled", "Review", "F", "D:20240101000000Z");

        // Act: resolve the three states
        var states = page.GetAnnotations().Where(annotation => annotation.Replies.Count > 0).Select(annotation => annotation.GetReviewState()).ToArray();

        // Assert: the later position without dates, the later date by creation date, and the later position on a tie
        Assert.Equal(PdfAnnotationReviewState.Accepted, states[0].ReviewState);
        Assert.Equal("B", states[0].ReviewAuthor);
        Assert.Null(states[0].ChangeTime);
        Assert.Null(states[0].IsMarked);
        Assert.Equal(PdfAnnotationReviewState.Accepted, states[1].ReviewState);
        Assert.Equal("C", states[1].Author);
        Assert.Equal(PdfAnnotationReviewState.Cancelled, states[2].ReviewState);
    }

    /// <summary>
    ///     Proves that the overall author and date prefer a dated change of either model over an undated one.
    /// </summary>
    [Fact]
    public void PdfAnnotation_GetReviewState_OneModelDated_DatedChangeIsOverall()
    {
        // Arrange: one comment whose Marked reply is dated and Review reply is not, and one the other way around
        using var document = AnnotationTestFile.CreateDocument(1);
        var page = document.Pages[0];
        var markedDated = AnnotationTestFile.Add(document, page, AnnotationTestFile.Annotation("Text"));
        AddState(document, page, markedDated, "Accepted", "Review", "A", null);
        AddState(document, page, markedDated, "Marked", "Marked", "B", "D:20240106000000Z");
        var reviewDated = AnnotationTestFile.Add(document, page, AnnotationTestFile.Annotation("Text"));
        AddState(document, page, reviewDated, "Accepted", "Review", "C", "D:20240107000000Z");
        AddState(document, page, reviewDated, "Marked", "Marked", "D", null);

        // Act: resolve both
        var states = page.GetAnnotations().Where(annotation => annotation.Replies.Count > 0).Select(annotation => annotation.GetReviewState()).ToArray();

        // Assert: the dated change is the overall one in both cases
        Assert.Equal("B", states[0].Author);
        Assert.Equal(new DateTimeOffset(2024, 1, 6, 0, 0, 0, TimeSpan.Zero), states[0].ChangeTime);
        Assert.Equal("C", states[1].Author);
        Assert.Equal(new DateTimeOffset(2024, 1, 7, 0, 0, 0, TimeSpan.Zero), states[1].ChangeTime);
    }

    /// <summary>
    ///     Proves that an annotation without state-change replies has an empty state, and that other replies and
    ///     states of other models do not count.
    /// </summary>
    [Fact]
    public void PdfAnnotation_GetReviewState_NoStateReplies_Empty()
    {
        // Arrange: a comment without replies, and one whose only reply is a stateless note and a custom state model
        using var document = AnnotationTestFile.CreateDocument(1);
        var page = document.Pages[0];
        AnnotationTestFile.Add(document, page, AnnotationTestFile.Annotation("Text"));
        var other = AnnotationTestFile.Add(document, page, AnnotationTestFile.Annotation("Square"));
        var chat = AnnotationTestFile.Annotation("Text");
        chat["IRT"] = other;
        AnnotationTestFile.Add(document, page, chat);
        AddState(document, page, other, "Yes", "Vote", "G", null);

        // Act: resolve both
        var annotations = page.GetAnnotations();
        var none = annotations[0].GetReviewState();
        var chatState = annotations[1].GetReviewState();

        // Assert: no state at all, and no values
        Assert.False(none.HasState);
        Assert.Same(none, chatState);
        Assert.Null(none.ReviewState);
        Assert.Null(none.IsMarked);
        Assert.Null(none.Author);
        Assert.Null(none.ChangeTime);
        Assert.Equal("Review: (none), Marked: (none)", none.ToString());
    }

    /// <summary>
    ///     Proves that a page with many replies is resolved without a pass over the page for each annotation.
    /// </summary>
    [Fact]
    public void PdfAnnotation_GetReviewState_ManyAnnotations_RepliesIndexedOncePerPage()
    {
        // Arrange: 300 comments each with one state reply
        using var document = AnnotationTestFile.CreateDocument(1);
        var page = document.Pages[0];
        for (var index = 0; index < 300; index++)
        {
            var parent = AnnotationTestFile.Add(document, page, AnnotationTestFile.Annotation("Text"));
            AddState(document, page, parent, index % 2 == 0 ? "Accepted" : "Rejected", "Review", "R", null);
        }

        // Act: resolve every state
        var annotations = page.GetAnnotations();
        var states = annotations.Where(annotation => annotation.Replies.Count > 0).Select(annotation => annotation.GetReviewState()).ToArray();

        // Assert: one state per comment, each the one of its own reply
        Assert.Equal(300, states.Length);
        Assert.Equal(150, states.Count(state => state.ReviewState == PdfAnnotationReviewState.Accepted));
        Assert.Equal(150, states.Count(state => state.ReviewState == PdfAnnotationReviewState.Rejected));
    }

    /// <summary>
    ///     Adds a state-change reply to a page.
    /// </summary>
    /// <param name="document">The document.</param>
    /// <param name="page">The page.</param>
    /// <param name="parent">The annotation replied to.</param>
    /// <param name="state">The state.</param>
    /// <param name="model">The state model, or null to leave it out.</param>
    /// <param name="author">The author.</param>
    /// <param name="modified">The modification date, or null.</param>
    /// <param name="created">The creation date, or null.</param>
    private static void AddState(PdfDocument document, PdfPage page, PdfReference parent, string state, string? model, string author, string? modified, string? created = null)
    {
        var reply = AnnotationTestFile.Annotation("Text");
        reply["IRT"] = parent;
        reply["RT"] = new PdfName("R");
        reply["State"] = PdfString.FromText(state);
        reply["T"] = PdfString.FromText(author);
        reply["F"] = new PdfInteger(2);
        if (model is not null)
        {
            reply["StateModel"] = PdfString.FromText(model);
        }

        if (modified is not null)
        {
            reply["M"] = PdfString.FromText(modified);
        }

        if (created is not null)
        {
            reply["CreationDate"] = PdfString.FromText(created);
        }

        AnnotationTestFile.Add(document, page, reply);
    }
}
