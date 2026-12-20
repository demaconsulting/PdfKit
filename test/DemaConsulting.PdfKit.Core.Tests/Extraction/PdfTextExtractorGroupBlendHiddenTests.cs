using DemaConsulting.PdfKit.Core.Tests.TestSupport;

namespace DemaConsulting.PdfKit.Core.Tests.Extraction;

/// <summary>
///     Unit tests of the transparency groups in the color heuristics of the PdfTextExtractor unit: a form with a
///     <c>/Group &lt;&lt; /S /Transparency &gt;&gt;</c> that is painted under a blend mode or a constant alpha is composited
///     as a whole, so the letters inside it show what they would show painted directly with that blend mode and alpha;
///     what cannot be evaluated (nested non-Normal blends, a knockout group, an unknown backdrop) is
///     <see cref="PdfHiddenReasons.BlendModeUnevaluated"/>.
/// </summary>
/// <remarks>
///     <para>
///         Each test opens a hand-written one-page document (<see cref="OptionalContentTestFile"/>; 612 by 792 points)
///         whose page paints one or more forms that show one letter at (72, 700). The forms are objects 12 to 23 (see
///         <see cref="AddObjects"/>); the graphics state parameters <c>/MMultiply</c>, <c>/MScreen</c>, <c>/GNormal</c>,
///         <c>/GDim</c> (alpha 0.01), <c>/GZero</c> (alpha 0), and <c>/GHalf</c> (alpha 0.5) are in the page's resources
///         and in the forms'.
///     </para>
/// </remarks>
public class PdfTextExtractorGroupBlendHiddenTests
{
    /// <summary>
    ///     The resources of the page and of every form: the test font, the graphics states, and the forms.
    /// </summary>
    private const string Resources =
        "/Font << /F1 5 0 R >> /ExtGState << /MMultiply << /BM /Multiply >> /MScreen << /BM /Screen >> /GNormal << /BM /Normal >> " +
        "/GDim << /ca 0.01 /CA 0.01 >> /GZero << /ca 0 /CA 0 >> /GHalf << /ca 0.5 /CA 0.5 >> /GBogus << /BM /Bogus >> >> " +
        "/XObject << /White 12 0 R /Red 13 0 R /Black 14 0 R /MultiplyThenWhite 15 0 R /NormalThenMultiply 16 0 R " +
        "/IsolatedThenMultiply 17 0 R /NormalThenWhite 18 0 R /Knockout 19 0 R /Isolated 20 0 R /Plain 21 0 R " +
        "/OwnMultiply 22 0 R /NormalGroup 23 0 R /OwnBogus 24 0 R >>";

    /// <summary>
    ///     Proves the repro of issue 82: white text in a transparency group painted under Multiply on the white page is
    ///     the color of the page, so it is hidden, not visible.
    /// </summary>
    [Fact]
    public void PdfTextExtractor_Extract_WhiteTextInMultiplyGroupOnWhite_SameColorAsBackground()
    {
        // Arrange: a form that shows white text, painted under Multiply
        using var document = Open("/MMultiply gs /White Do");

        // Act: extract with the default options
        var text = PdfTextExtractor.Extract(document.Pages[0], null, TestContext.Current.CancellationToken);

        // Assert: the text is hidden for a definite reason
        var letter = Assert.Single(text.Letters);
        Assert.Equal(PdfHiddenReasons.SameColorAsBackground, letter.HiddenReasons);
        Assert.True(letter.IsHidden);
    }

    /// <summary>
    ///     Proves that the group's blend mode is the mode of the letters inside it, over the white page and over a solid
    ///     fill: the composite is compared with the backdrop, and colored text that does not match it stays visible.
    /// </summary>
    /// <param name="content">The page content.</param>
    /// <param name="expected">The expected reasons of the one letter.</param>
    [Theory]
    [InlineData("/MMultiply gs /Red Do", PdfHiddenReasons.None)]
    [InlineData("/MMultiply gs /Black Do", PdfHiddenReasons.None)]
    [InlineData("/MScreen gs /Black Do", PdfHiddenReasons.SameColorAsBackground)]
    [InlineData("/MScreen gs /Red Do", PdfHiddenReasons.SameColorAsBackground)]
    [InlineData("0 g 50 650 200 100 re f /MScreen gs /Black Do", PdfHiddenReasons.SameColorAsBackground)]
    [InlineData("0 g 50 650 200 100 re f /MScreen gs /White Do", PdfHiddenReasons.None)]
    [InlineData("0 g 50 650 200 100 re f /MMultiply gs /White Do", PdfHiddenReasons.SameColorAsBackground)]
    [InlineData("/MMultiply gs /Isolated Do", PdfHiddenReasons.SameColorAsBackground)]
    [InlineData("/MMultiply gs /NormalThenWhite Do", PdfHiddenReasons.SameColorAsBackground)]
    public void PdfTextExtractor_Extract_GroupUnderBlendMode_CompositeComparedWithBackdrop(string content, PdfHiddenReasons expected)
    {
        // Arrange: a form under the mode, over the white page or over a black rectangle
        using var document = Open(content);

        // Act: extract
        var text = PdfTextExtractor.Extract(document.Pages[0], null, TestContext.Current.CancellationToken);

        // Assert: the reasons follow from the composite
        Assert.Equal(expected, Assert.Single(text.Letters).HiddenReasons);
    }

    /// <summary>
    ///     Proves that a group painted with the Normal mode (or none) changes nothing: white text on white is the color
    ///     of the page and black text is visible, as for text outside a group; and that a non-group form is unchanged.
    /// </summary>
    /// <param name="content">The page content.</param>
    /// <param name="expected">The expected reasons of the one letter.</param>
    [Theory]
    [InlineData("/GNormal gs /White Do", PdfHiddenReasons.SameColorAsBackground)]
    [InlineData("/GNormal gs /Black Do", PdfHiddenReasons.None)]
    [InlineData("/White Do", PdfHiddenReasons.SameColorAsBackground)]
    [InlineData("/Black Do", PdfHiddenReasons.None)]
    [InlineData("/MMultiply gs /Plain Do", PdfHiddenReasons.SameColorAsBackground)]
    public void PdfTextExtractor_Extract_GroupUnderNormalOrNoGroup_Unchanged(string content, PdfHiddenReasons expected)
    {
        // Arrange: a form under Normal, under no mode, or a form that is not a group under Multiply (its letters carry it)
        using var document = Open(content);

        // Act: extract
        var text = PdfTextExtractor.Extract(document.Pages[0], null, TestContext.Current.CancellationToken);

        // Assert: as for direct text; the hidden ones are hidden for a definite reason
        var letter = Assert.Single(text.Letters);
        Assert.Equal(expected, letter.HiddenReasons);
        Assert.Equal(expected != PdfHiddenReasons.None, letter.IsHidden);
    }

    /// <summary>
    ///     Proves that the constant alpha the group is painted with is applied to its letters: black text in a group of
    ///     alpha 0.01 shows 0.99 on the white page (the same color), a group of alpha 0 shows nothing of what is in it, and
    ///     a group of alpha 0.5 shows a gray that stands out.
    /// </summary>
    /// <param name="content">The page content.</param>
    /// <param name="expected">The expected reasons of the one letter.</param>
    [Theory]
    [InlineData("/GDim gs /Black Do", PdfHiddenReasons.SameColorAsBackground)]
    [InlineData("/GZero gs /Red Do", PdfHiddenReasons.SameColorAsBackground)]
    [InlineData("/GHalf gs /Black Do", PdfHiddenReasons.None)]
    [InlineData("/GDim gs /MMultiply gs /Black Do", PdfHiddenReasons.SameColorAsBackground)]
    public void PdfTextExtractor_Extract_GroupUnderConstantAlpha_AlphaAppliedToLetters(string content, PdfHiddenReasons expected)
    {
        // Arrange: a form painted with the alpha (alone, or together with Multiply)
        using var document = Open(content);

        // Act: extract
        var text = PdfTextExtractor.Extract(document.Pages[0], null, TestContext.Current.CancellationToken);

        // Assert: the alpha decides, and nothing is left undetermined
        var letter = Assert.Single(text.Letters);
        Assert.Equal(expected, letter.HiddenReasons);
        Assert.False(letter.IsVisibilityUndetermined);
    }

    /// <summary>
    ///     Proves how nested groups combine: a non-Normal group inside another non-Normal group, a non-Normal group inside
    ///     an isolated group, a knockout group under a non-Normal mode, and a group mode with a mode of the letter's own
    ///     cannot be evaluated, but a non-Normal group inside a Normal group that is neither isolated nor knockout can,
    ///     and so can a Normal group inside a non-Normal one. Text whose own mode has no known name is unevaluated in a
    ///     group of alpha 0.5, but is the color of the page in a group of alpha 0, which paints nothing whatever the mode.
    /// </summary>
    /// <param name="content">The page content.</param>
    /// <param name="expected">The expected reasons of the one letter.</param>
    [Theory]
    [InlineData("/MMultiply gs /MultiplyThenWhite Do", PdfHiddenReasons.BlendModeUnevaluated)]
    [InlineData("/GNormal gs /IsolatedThenMultiply Do", PdfHiddenReasons.BlendModeUnevaluated)]
    [InlineData("/MMultiply gs /Knockout Do", PdfHiddenReasons.BlendModeUnevaluated)]
    [InlineData("/MMultiply gs /OwnMultiply Do", PdfHiddenReasons.BlendModeUnevaluated)]
    [InlineData("/GNormal gs /NormalThenMultiply Do", PdfHiddenReasons.SameColorAsBackground)]
    [InlineData("/GNormal gs /NormalGroup Do", PdfHiddenReasons.SameColorAsBackground)]
    [InlineData("/GZero gs /OwnBogus Do", PdfHiddenReasons.SameColorAsBackground)]
    [InlineData("/GHalf gs /OwnBogus Do", PdfHiddenReasons.BlendModeUnevaluated)]
    public void PdfTextExtractor_Extract_NestedAndSpecialGroups_EvaluatedOrUnevaluated(string content, PdfHiddenReasons expected)
    {
        // Arrange: the nesting under test
        using var document = Open(content);

        // Act: extract
        var text = PdfTextExtractor.Extract(document.Pages[0], null, TestContext.Current.CancellationToken);

        // Assert: the reason, which is undetermined (not hidden) when it cannot be evaluated
        var letter = Assert.Single(text.Letters);
        Assert.Equal(expected, letter.HiddenReasons);
        Assert.Equal(expected == PdfHiddenReasons.BlendModeUnevaluated, letter.IsVisibilityUndetermined);
    }

    /// <summary>
    ///     Proves that a group blend mode over a backdrop that is not known (a translucent fill) and a group blend mode
    ///     that is not recognized cannot be evaluated, as for direct text.
    /// </summary>
    /// <param name="content">The page content.</param>
    [Theory]
    [InlineData("q /GHalf gs 0 g 50 650 200 100 re f Q /MMultiply gs /Red Do")]
    [InlineData("/GBogus gs /Red Do")]
    public void PdfTextExtractor_Extract_GroupBlendModeUnknownBackdropOrName_BlendModeUnevaluated(string content)
    {
        // Arrange: a form under Multiply over a translucent rectangle; a form under a mode that has no known name
        using var document = Open(content);

        // Act: extract
        var text = PdfTextExtractor.Extract(document.Pages[0], null, TestContext.Current.CancellationToken);

        // Assert: undetermined, and counted in the statistics
        var letter = Assert.Single(text.Letters);
        Assert.Equal(PdfHiddenReasons.BlendModeUnevaluated, letter.HiddenReasons);
        Assert.True(letter.IsVisibilityUndetermined);
        Assert.Equal(1, text.Statistics.UndeterminedGlyphCount);
    }

    /// <summary>
    ///     Proves that the effect of a group ends with it: text painted after a Multiply group is judged on its own.
    /// </summary>
    [Fact]
    public void PdfTextExtractor_Extract_TextAfterGroup_NotAffectedByGroup()
    {
        // Arrange: a Multiply group, then white text and black text directly on the page
        using var document = Open("/MMultiply gs /Red Do BT 1 g /F1 12 Tf 72 600 Td (w) Tj 0 g (k) Tj ET");

        // Act: extract
        var text = PdfTextExtractor.Extract(document.Pages[0], null, TestContext.Current.CancellationToken);

        // Assert: the red letter is visible; the direct text has the Multiply of the page state, white matching the page
        Assert.Equal(
            [PdfHiddenReasons.None, PdfHiddenReasons.SameColorAsBackground, PdfHiddenReasons.None],
            text.Letters.Select(letter => letter.HiddenReasons).ToArray());
    }

    /// <summary>
    ///     Opens a one-page document with the forms of <see cref="AddObjects"/>.
    /// </summary>
    /// <param name="content">The page content.</param>
    /// <returns>The opened document.</returns>
    private static PdfDocument Open(string content) =>
        OptionalContentTestFile.Open(content, resources: Resources, more: AddObjects);

    /// <summary>
    ///     Adds the forms: 12 white text, 13 red text, 14 black text, 15 a Multiply group that shows 12 under Multiply,
    ///     16 a Normal group that shows 12 under Multiply, 17 an isolated group that shows 12 under Multiply, 18 a group
    ///     that shows 12, 19 a knockout group with white text, 20 an isolated group with white text, 21 a form that is
    ///     not a group with white text, 22 a group with white text under a Multiply of its own, and 23 a group that shows
    ///     12 under Normal, and 24 a group with red text under a blend mode with no known name of its own. Every form is a
    ///     transparency group but 21.
    /// </summary>
    /// <param name="builder">The file builder.</param>
    private static void AddObjects(PdfTestFileBuilder builder)
    {
        const string Group = "/Type /XObject /Subtype /Form /BBox [0 0 612 792] /Group << /S /Transparency >> /Resources << " + Resources + " >>";
        const string Show = "BT /F1 12 Tf 72 700 Td (a) Tj ET";
        builder
            .Stream(12, Group, PdfTestFileBuilder.Latin1("1 g " + Show))
            .Stream(13, Group, PdfTestFileBuilder.Latin1("1 0 0 rg " + Show))
            .Stream(14, Group, PdfTestFileBuilder.Latin1("0 g " + Show))
            .Stream(15, Group, PdfTestFileBuilder.Latin1("/MMultiply gs /White Do"))
            .Stream(16, Group, PdfTestFileBuilder.Latin1("/MMultiply gs /White Do"))
            .Stream(17, Group.Replace("/S /Transparency", "/S /Transparency /I true", StringComparison.Ordinal), PdfTestFileBuilder.Latin1("/MMultiply gs /White Do"))
            .Stream(18, Group, PdfTestFileBuilder.Latin1("/White Do"))
            .Stream(19, Group.Replace("/S /Transparency", "/S /Transparency /K true", StringComparison.Ordinal), PdfTestFileBuilder.Latin1("1 g " + Show))
            .Stream(20, Group.Replace("/S /Transparency", "/S /Transparency /I true", StringComparison.Ordinal), PdfTestFileBuilder.Latin1("1 g " + Show))
            .Stream(21, "/Type /XObject /Subtype /Form /BBox [0 0 612 792] /Resources << " + Resources + " >>", PdfTestFileBuilder.Latin1("1 g " + Show))
            .Stream(22, Group, PdfTestFileBuilder.Latin1("/MMultiply gs 1 g " + Show))
            .Stream(23, Group, PdfTestFileBuilder.Latin1("/GNormal gs /White Do"))
            .Stream(24, Group, PdfTestFileBuilder.Latin1("/GBogus gs 1 0 0 rg " + Show));
    }
}
