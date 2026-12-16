using DemaConsulting.PdfKit.Core.Tests.TestSupport;
using DemaConsulting.PdfKit.Objects;

namespace DemaConsulting.PdfKit.Core.Tests.Document;

/// <summary>
///     Unit tests for the ReviewAnnotationWriter unit: the annotation dictionaries, popups, appearance streams, text
///     layout, and options that the review members of <see cref="PdfPage"/> use.
/// </summary>
/// <remarks>
///     The unit has no state of its own, so the tests run it against pages of real documents, its documented
///     dependency, and inspect the dictionaries and streams it produces; the public methods of the page are verified in
///     <c>PdfPageReviewTests</c>.
/// </remarks>
public class ReviewAnnotationWriterTests
{
    /// <summary>
    ///     Proves that text is broken at spaces and line feeds, that a word wider than the line is broken between
    ///     characters, and that an empty paragraph is kept as an empty line.
    /// </summary>
    [Fact]
    public void ReviewAnnotationWriter_Wrap_BreaksAtSpacesLineFeedsAndLongWords()
    {
        // Arrange: Helvetica at 10 points is 5.56 points for "a" and 2.78 for a space
        var font = PdfStandardFont.Helvetica;
        var width = font.MeasureWidth("aaaa aaaa", 10);

        // Act
        var fitting = FreeTextAppearance.Wrap(font, 10, "aaaa aaaa aaaa", width);
        var paragraphs = FreeTextAppearance.Wrap(font, 10, "aa\r\n\r\nbb\rcc", 1000);
        var longWord = FreeTextAppearance.Wrap(font, 10, "aaaaaaaaaaaa", font.MeasureWidth("aaaa", 10));
        var none = FreeTextAppearance.Wrap(font, 10, string.Empty, 100);

        // Assert
        Assert.Equal(["aaaa aaaa", "aaaa"], fitting);
        Assert.Equal(["aa", string.Empty, "bb", "cc"], paragraphs);
        Assert.Equal(["aaaa", "aaaa", "aaaa"], longWord);
        Assert.Equal([string.Empty], none);
    }

    /// <summary>
    ///     Proves that the common entries are written with the values of the options, the defaults of a generated name
    ///     and a modification date equal to the creation date, no opacity entry for a fully opaque annotation, and the
    ///     color of the option over the default color.
    /// </summary>
    [Fact]
    public void ReviewAnnotationWriter_CreateMarkup_CommonEntries_WrittenWithDefaults()
    {
        // Arrange
        using var document = AnnotationTestFile.CreateDocument(1);
        var page = document.Pages[0];
        var rectangle = new PdfRectangle(1, 2, 31, 22);
        var created = new DateTimeOffset(2026, 1, 2, 3, 4, 5, TimeSpan.Zero);

        // Act
        var plain = new ReviewAnnotationWriter(page, new PdfMarkupAnnotationOptions { CreationDate = created })
            .CreateMarkup("Text", rectangle, null, PdfAnnotationFlags.Print, PdfColor.FromGray(0.5));
        var full = new ReviewAnnotationWriter(page, new PdfMarkupAnnotationOptions { Name = "n", Author = "A", Subject = "S", Opacity = 0.25, Color = PdfColor.FromGray(1) })
            .CreateMarkup("Text", rectangle, "Body", PdfAnnotationFlags.Print, null);

        // Assert
        Assert.Equal("D:20260102030405Z", ((PdfString)plain["CreationDate"]).ToText());
        Assert.Equal("D:20260102030405Z", ((PdfString)plain["M"]).ToText());
        Assert.True(Guid.TryParse(((PdfString)plain["NM"]).ToText(), out _));
        Assert.Equal(4, ((PdfInteger)plain["F"]).Value);
        Assert.Equal(page.ObjectId, ((PdfReference)plain["P"]).Id);
        Assert.Equal([0.5], ((PdfArray)plain["C"]).Select(item => ((PdfNumber)item).ToDouble()));
        Assert.All(new[] { "CA", "T", "Subj", "Contents", "IRT", "RT" }, key => Assert.False(plain.ContainsKey(key)));
        Assert.Equal("n", ((PdfString)full["NM"]).ToText());
        Assert.Equal(("A", "S", "Body"), (((PdfString)full["T"]).ToText(), ((PdfString)full["Subj"]).ToText(), ((PdfString)full["Contents"]).ToText()));
        Assert.Equal(0.25, ((PdfNumber)full["CA"]).ToDouble());
        Assert.Equal([1.0], ((PdfArray)full["C"]).Select(item => ((PdfNumber)item).ToDouble()));
    }

    /// <summary>
    ///     Proves that a popup is placed to the right of the annotation with its top edge aligned unless a rectangle is
    ///     given, links back to its parent, takes the open state, follows its parent in the page's annotations, and
    ///     that no popup is added without the option.
    /// </summary>
    [Fact]
    public void ReviewAnnotationWriter_Append_Popup_PlacedAfterParentWithBackLink()
    {
        // Arrange
        using var document = AnnotationTestFile.CreateDocument(1);
        var page = document.Pages[0];
        var rectangle = new PdfRectangle(100, 500, 120, 520);
        var form = document.CreateFormXObject(rectangle);
        form.BeginContent().Finish();

        // Act
        var with = new ReviewAnnotationWriter(page, new PdfMarkupAnnotationOptions { IncludePopup = true });
        var added = with.Append(with.CreateMarkup("Text", rectangle, null, PdfAnnotationFlags.Print, null), form.Reference!, rectangle, true);
        var without = new ReviewAnnotationWriter(page, PdfMarkupAnnotationOptions.Default);
        var plain = without.Append(without.CreateMarkup("Text", rectangle, null, PdfAnnotationFlags.Print, null), form.Reference!, rectangle, false);

        // Assert
        Assert.Equal((0, 1), (added.Index, added.PopupIndex));
        var popup = Assert.IsType<PdfDictionary>(document.Resolve(added.PopupReference!));
        Assert.Equal("Popup", ((PdfName)popup[PdfNames.Subtype]).Value);
        Assert.Equal(added.Reference, popup[PdfNames.Parent]);
        Assert.True(((PdfBoolean)popup["Open"]).Value);
        Assert.Equal(
            [124.0, 420.0, 324.0, 520.0],
            ((PdfArray)popup["Rect"]).Select(item => ((PdfNumber)item).ToDouble()));
        Assert.Equal(added.PopupReference, ((PdfDictionary)document.Resolve(added.Reference))["Popup"]);
        Assert.Equal((2, -1, null), (plain.Index, plain.PopupIndex, plain.PopupReference));
        Assert.Equal(3, Assert.IsType<PdfArray>(page.Dictionary["Annots"]).Count);
    }

    /// <summary>
    ///     Proves that the options check the values that depend on one another (a group needs its target, a state needs
    ///     its target and a state of its model), derive the state model as the standard says, and are copied by
    ///     <see langword="with"/> without sharing changes.
    /// </summary>
    [Fact]
    public void ReviewAnnotationWriter_Options_Validate_ChecksDependentValuesAndDerivesStateModel()
    {
        // Arrange
        using var document = AnnotationTestFile.CreateDocument(1);
        var target = document.Pages[0].AddTextAnnotation(new PdfRectangle(0, 0, 10, 10));
        var reply = new PdfMarkupAnnotationOptions { InReplyTo = target };

        // Act and assert: the dependent checks
        Assert.Throws<ArgumentException>(new PdfMarkupAnnotationOptions { ReplyType = PdfAnnotationReplyType.Group }.Validate);
        new PdfMarkupAnnotationOptions { ReplyType = PdfAnnotationReplyType.Group, InReplyTo = target }.Validate();
        Assert.Throws<ArgumentException>(new PdfTextAnnotationOptions { State = "None" }.Validate);
        Assert.Throws<ArgumentException>(new PdfTextAnnotationOptions { State = "Marked", StateModel = "Review", Markup = reply }.Validate);
        new PdfTextAnnotationOptions { State = "Cancelled", Markup = reply }.Validate();

        // Assert: the derived model, and copies that are independent
        Assert.Equal("Review", new PdfTextAnnotationOptions { State = "None" }.EffectiveStateModel);
        Assert.Equal("Marked", new PdfTextAnnotationOptions { State = "Unmarked" }.EffectiveStateModel);
        Assert.Equal("Review", new PdfTextAnnotationOptions { State = "Accepted", StateModel = "Review" }.EffectiveStateModel);
        Assert.Null(PdfTextAnnotationOptions.Default.EffectiveStateModel);
        var copy = PdfMarkupAnnotationOptions.Default with { Author = "Copy" };
        Assert.Null(PdfMarkupAnnotationOptions.Default.Author);
        Assert.Equal("Copy", copy.Author);
    }

    /// <summary>
    ///     Proves that a quadrilateral without an area draws nothing for a line markup and that the appearance is still a
    ///     form the content parser reads, so degenerate input never breaks the document.
    /// </summary>
    [Fact]
    public void ReviewAnnotationWriter_Appearance_DegenerateQuadrilateral_DrawsNoLines()
    {
        // Arrange: a quadrilateral that is a point (refused), and one along a diagonal that has no height of its own
        using var document = AnnotationTestFile.CreateDocument(1);
        var page = document.Pages[0];
        var point = new PdfPoint(50, 50);
        var flat = new PdfQuadrilateral(point, point, point, point);
        var diagonal = new PdfQuadrilateral(new PdfPoint(0, 0), new PdfPoint(10, 10), new PdfPoint(10, 10), new PdfPoint(0, 0));

        // Act
        var squiggly = page.AddSquigglyAnnotation([diagonal]);
        var underline = page.AddUnderlineAnnotation([diagonal]);
        var appearance = Assert.IsType<PdfAppearance>(squiggly.GetAppearance());
        var operators = PdfContentParser.Parse(appearance.Stream, document).Select(operation => operation.Operator).ToList();

        // Assert: no line was drawn by the zigzag, and the annotations are written
        Assert.Throws<ArgumentException>(() => page.AddHighlightAnnotation([flat]));
        Assert.DoesNotContain("S", operators);
        Assert.DoesNotContain("l", operators);
        Assert.NotNull(underline.GetAppearance());
        Assert.Equal(2, Assert.IsType<PdfArray>(page.Dictionary["Annots"]).Count);
    }
}
