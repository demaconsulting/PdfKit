using System.Text;
using DemaConsulting.PdfKit.Core.Tests.TestSupport;
using DemaConsulting.PdfKit.Objects;

namespace DemaConsulting.PdfKit.Core.Tests.Interpretation;

/// <summary>
///     Unit tests for the PdfContentInterpreter unit (PdfContentInterpreter, PdfInterpreterOptions, and the internal
///     OperatorTable).
/// </summary>
/// <remarks>
///     <para>
///         Content is written as content-stream text and run through <see cref="ContentTestWorld"/>, whose resources
///         and objects are hand-built in PDF syntax; the events are recorded by <see cref="RecordingContentDevice"/>.
///         Every expected position is computed by hand from ISO 32000-2 §8.3 and §9.4 and written out in the test.
///     </para>
///     <para>
///         The content parser, the decoded fonts, the graphics state, path, and text positioner units, and the page
///         and document types are documented dependencies and are used as they are.
///     </para>
/// </remarks>
public class PdfContentInterpreterTests
{
    /// <summary>
    ///     The precision, in decimal places, of position comparisons that involve inexact products.
    /// </summary>
    private const int Precision = 9;

    /// <summary>
    ///     Creates a test world whose resources hold the test font (every code 0.5 em wide) as <c>/F1</c>.
    /// </summary>
    /// <returns>The world.</returns>
    private static ContentTestWorld WorldWithFont()
    {
        var world = new ContentTestWorld();
        world.AddResource("Font", "F1", ContentTestWorld.TestFont());
        return world;
    }

    /// <summary>
    ///     Lists every point of a path's segments in order.
    /// </summary>
    /// <param name="path">The path.</param>
    /// <returns>The points.</returns>
    private static List<PdfPoint> Points(PdfPath path) =>
        path.Segments.SelectMany(segment => Enumerable.Range(0, segment.PointCount).Select(segment.GetPoint)).ToList();

    /// <summary>
    ///     Asserts that a point equals the expected point to <see cref="Precision"/> decimal places.
    /// </summary>
    /// <param name="expectedX">The expected x coordinate.</param>
    /// <param name="expectedY">The expected y coordinate.</param>
    /// <param name="actual">The point.</param>
    private static void AssertPoint(double expectedX, double expectedY, PdfPoint actual)
    {
        Assert.Equal(expectedX, actual.X, Precision);
        Assert.Equal(expectedY, actual.Y, Precision);
    }

    /// <summary>
    ///     Creates a reference-free operation of numbers.
    /// </summary>
    /// <param name="operator">The operator.</param>
    /// <param name="values">The operands.</param>
    /// <returns>The operation.</returns>
    private static PdfContentOperation Numbers(string @operator, params double[] values) =>
        new(@operator, values.Select(value => (PdfObject)new PdfReal(value)).ToArray());

    /// <summary>
    ///     Proves that an operation list runs as one scope, every operation is passed through before it executes with
    ///     its location, and unknown operators are reported.
    /// </summary>
    [Fact]
    public void PdfContentInterpreter_Run_Operations_EventsInOrderWithLocations()
    {
        // Arrange: content that moves, strokes a line, and uses an unknown operator
        var world = new ContentTestWorld();

        // Act: run it
        var device = world.Run("q 1 0 0 1 5 5 cm 0 0 m 10 0 l S Q xyz");

        // Assert: one operations scope; seven operations passed through, the last one unknown
        Assert.Equal(["begin Operations", "path s", "issue UnknownOperator", "end Operations"], device.Log);
        Assert.Equal(PdfContentScopeKind.Operations, device.ContentBegun[0].Scope.Kind);
        Assert.Equal(-1, device.ContentBegun[0].Location.OperationIndex);
        Assert.Equal(["q", "cm", "m", "l", "S", "Q", "xyz"], device.Operations.Select(operation => operation.Operation.Operator));
        Assert.Equal([true, true, true, true, true, true, false], device.Operations.Select(operation => operation.IsKnown));
        Assert.Equal([0, 1, 2, 3, 4, 5, 6], device.Operations.Select(operation => operation.Location.OperationIndex));

        // Assert: the path is in page space at the stroking operator; the issue names the unknown operation
        Assert.Equal([(5.0, 5.0), (15.0, 5.0)], Points(device.Paths[0].Path));
        Assert.Equal(4, device.Paths[0].Location.OperationIndex);
        var issue = Assert.Single(device.Issues);
        Assert.Equal(PdfContentIssueKind.UnknownOperator, issue.Kind);
        Assert.Equal(6, issue.OperationIndex);
        Assert.Equal(6, issue.Location?.OperationIndex);
        Assert.Same(device.ContentBegun[0].Scope, issue.Location?.Scope);
        Assert.True(issue.Offset > 0);
    }

    /// <summary>
    ///     Proves that operators the interpreter does not know are not reported inside a compatibility section, and
    ///     that <c>EX</c> without <c>BX</c> is.
    /// </summary>
    [Fact]
    public void PdfContentInterpreter_Run_CompatibilitySection_UnknownOperatorsSilent()
    {
        // Arrange: nested compatibility sections with unknown operators, and one EX too many
        var world = new ContentTestWorld();

        // Act: run it
        var device = world.Run("BX xyz BX abc EX def EX EX ghi");

        // Assert: only the extra EX and the unknown operator after the sections are reported
        Assert.Equal([PdfContentIssueKind.OperatorOutOfContext, PdfContentIssueKind.UnknownOperator], device.IssueKinds);
        Assert.Equal([7, 8], device.Issues.Select(issue => issue.OperationIndex));
        Assert.Equal(4, device.Operations.Count(operation => !operation.IsKnown));
    }

    /// <summary>
    ///     Proves the operand rules: extra operands are ignored with the last ones used, and too few or mistyped
    ///     operands skip the operation; each case is reported.
    /// </summary>
    [Fact]
    public void PdfContentInterpreter_Run_OperandRules_ExtraIgnoredMissingSkipped()
    {
        // Arrange: cm with seven numbers, cm with one, w with a name
        var world = new ContentTestWorld();

        // Act: run them, then stroke a line
        var device = world.Run("1 2 0 0 2 0 0 cm 5 cm /A w 0 0 m 1 1 l S");

        // Assert: the last six cm operands doubled the scale; the others were skipped
        Assert.Equal([(0.0, 0.0), (2.0, 2.0)], Points(device.Paths[0].Path));
        Assert.Equal(1.0, device.Paths[0].State.LineWidth);
        Assert.Equal(Enumerable.Repeat(PdfContentIssueKind.OperandMismatch, 3), device.IssueKinds);
        Assert.Equal([0, 1, 2], device.Issues.Select(issue => issue.OperationIndex));
    }

    /// <summary>
    ///     Proves that <c>q</c> and <c>Q</c> save and restore the graphics state, and that a <c>Q</c> without a
    ///     <c>q</c> is reported and ignored.
    /// </summary>
    [Fact]
    public void PdfContentInterpreter_Run_SaveRestore_StateRestoredUnderflowIgnored()
    {
        // Arrange: nested saves with line widths, and one restore too many
        var world = new ContentTestWorld();

        // Act: run it
        var device = world.Run("2 w q 5 w q 7 w Q 0 0 m 1 1 l S Q 0 0 m 1 1 l S Q 0 0 m S");

        // Assert: each restore brings back the saved width; the extra Q changes nothing
        Assert.Equal([5.0, 2.0, 2.0], device.Paths.Select(path => path.State.LineWidth));
        Assert.Equal([PdfContentIssueKind.UnbalancedRestore], device.IssueKinds);
    }

    /// <summary>
    ///     Proves that saves beyond the depth limit are counted but not stored, so their restores stay balanced, and the
    ///     limit is reported once.
    /// </summary>
    [Fact]
    public void PdfContentInterpreter_Run_StateDepthLimit_CountedAndReportedOnce()
    {
        // Arrange: a depth limit of 1 and three nested saves
        var world = new ContentTestWorld();
        var options = new PdfInterpreterOptions { MaxStateDepth = 1 };

        // Act: run it
        var device = world.Run("q q q 7 w Q 0 0 m S Q 0 0 m S Q 0 0 m S", options);

        // Assert: the restores of the excess saves keep the state; the stored save restores width 1
        Assert.Equal([7.0, 7.0, 1.0], device.Paths.Select(path => path.State.LineWidth));
        Assert.Equal([PdfContentIssueKind.StateDepthExceeded], device.IssueKinds);
        Assert.Equal((nameof(PdfInterpreterOptions.MaxStateDepth), 1L), Limit(device.Issues[0]));
    }

    /// <summary>
    ///     Proves that <c>cm</c> concatenates M × CTM and that a product out of range is reported and skipped.
    /// </summary>
    [Fact]
    public void PdfContentInterpreter_Run_Concatenate_MatrixTimesCtm()
    {
        // Arrange: two cm operations, and two huge scaling matrices whose product overflows
        var world = new ContentTestWorld();
        var huge = new List<PdfContentOperation>
        {
            Numbers("cm", 1e300, 0, 0, 1e300, 0, 0),
            Numbers("cm", 1e300, 0, 0, 1e300, 0, 0),
            Numbers("m", 0, 0),
            new("S"),
        };

        // Act: run both
        var device = world.Run("2 0 0 3 10 20 cm 1 0 0 1 5 5 cm 0 0 m 1 1 l S");
        var overflow = world.Run(huge);

        // Assert: [1 0 0 1 5 5] × [2 0 0 3 10 20] = [2 0 0 3 20 35]
        Assert.Equal(new PdfMatrix(2, 0, 0, 3, 20, 35), device.Paths[0].State.Transform);
        Assert.Equal([(20.0, 35.0), (22.0, 38.0)], Points(device.Paths[0].Path));

        // Assert: the overflowing cm is skipped with an issue
        var issue = Assert.Single(overflow.Issues);
        Assert.Equal((PdfContentIssueKind.OperandMismatch, 1), (issue.Kind, issue.OperationIndex));
        Assert.Equal(new PdfMatrix(1e300, 0, 0, 1e300, 0, 0), overflow.Paths[0].State.Transform);
    }

    /// <summary>
    ///     Proves that the line style operators set the state and that invalid styles and dash arrays are reported and
    ///     skipped.
    /// </summary>
    [Fact]
    public void PdfContentInterpreter_Run_LineStyle_StateSetInvalidSkipped()
    {
        // Arrange: every line style operator, then invalid cap, join, and dash operands
        var world = new ContentTestWorld();

        // Act: run them
        var device = world.Run("3 w 1 J 2 j 4 M [3 2] 1 d /Perceptual ri 5 i 9 J 0.5 j [(x)] 0 d 0 0 m S");

        // Assert: the valid values are in the state; the invalid ones are reported
        var state = device.Paths[0].State;
        Assert.Equal(3.0, state.LineWidth);
        Assert.Equal(PdfLineCap.Round, state.LineCap);
        Assert.Equal(PdfLineJoin.Bevel, state.LineJoin);
        Assert.Equal(4.0, state.MiterLimit);
        Assert.Equal(new PdfDashPattern([3, 2], 1), state.Dash);
        Assert.Equal("Perceptual", state.RenderingIntent.Value);
        Assert.Equal(5.0, state.Flatness);
        Assert.Equal(Enumerable.Repeat(PdfContentIssueKind.OperandMismatch, 3), device.IssueKinds);
    }

    /// <summary>
    ///     Proves that <c>gs</c> applies every tracked entry of a graphics state parameter dictionary, keeps the
    ///     dictionary, and reports a missing one.
    /// </summary>
    [Fact]
    public void PdfContentInterpreter_Run_ExtGState_TrackedEntriesApplied()
    {
        // Arrange: a parameter dictionary with every tracked entry, including a font, and one with a soft mask
        var world = new ContentTestWorld();
        var font = world.Add(ContentTestWorld.TestFont());
        var parameters = ContentTestWorld.Dictionary(
            "<< /Type /ExtGState /LW 4 /LC 1 /LJ 2 /ML 3 /D [[2 1] 5] /RI /Saturation /FL 2 /CA 0.5 /ca 0.25 " +
            $"/BM /Multiply /SMask /None /AIS true /TK false /SA true /OP true /OPM 1 /Font [{font.Id.Number} 0 R 9] >>");
        world.AddResource("ExtGState", "GS1", parameters);
        var maskGroup = world.Add(ContentTestWorld.Stream("<< /Subtype /Form /BBox [0 0 1 1] >>", string.Empty));
        world.AddResource("ExtGState", "GS3", ContentTestWorld.Dictionary($"<< /SMask << /S /Luminosity /G {maskGroup.Id.Number} 0 R >> /OP true /op false /BM [/Screen] >>"));

        // Act: apply the first, a missing one, then the second
        var device = world.Run("/GS1 gs /GS2 gs 0 0 m S BT (A) Tj ET /GS3 gs 0 0 m S");

        // Assert: every tracked entry of the first dictionary, which is kept
        var state = device.Paths[0].State;
        Assert.Same(parameters, state.LastExtGState);
        Assert.Equal((4.0, PdfLineCap.Round, PdfLineJoin.Bevel, 3.0), (state.LineWidth, state.LineCap, state.LineJoin, state.MiterLimit));
        Assert.Equal(new PdfDashPattern([2, 1], 5), state.Dash);
        Assert.Equal(("Saturation", 2.0), (state.RenderingIntent.Value, state.Flatness));
        Assert.Equal((0.5, 0.25, new PdfName("Multiply")), (state.StrokeAlpha, state.FillAlpha, (PdfName)state.RawBlendMode));
        Assert.Null(state.RawSoftMask);
        Assert.Equal((true, false, true), (state.AlphaIsShape, state.TextKnockout, state.StrokeAdjustment));
        Assert.Equal((true, true, 1), (state.StrokeOverprint, state.FillOverprint, state.OverprintMode));
        Assert.Equal(("TestFont", 9.0), (state.Font?.BaseFontName, state.FontSize));
        Assert.Null(state.FontResourceName);
        Assert.Equal("A", device.Glyphs[0].Unicode);

        // Assert: the second dictionary's soft mask, separate fill overprint, and blend mode array; the missing one
        var second = device.Paths[1].State;
        Assert.IsType<PdfDictionary>(second.RawSoftMask);
        Assert.Equal((true, false), (second.StrokeOverprint, second.FillOverprint));
        Assert.IsType<PdfArray>(second.RawBlendMode);
        Assert.Equal(4.0, second.LineWidth);
        Assert.Equal([PdfContentIssueKind.MissingResource], device.IssueKinds);
    }

    /// <summary>
    ///     Proves that the color space operators resolve the space and set its initial color, the color operators
    ///     replace the components (with a pattern name), and the device color operators set both.
    /// </summary>
    [Fact]
    public void PdfContentInterpreter_Run_Colors_PassedThroughWithInitialValues()
    {
        // Arrange: ICC-based, Separation, DeviceN, Pattern, and Indexed color space resources
        var world = new ContentTestWorld();
        var profile = world.Add(ContentTestWorld.Stream("<< /N 3 >>", string.Empty));
        world.AddResource("ColorSpace", "CS0", ContentTestWorld.Parse($"[/ICCBased {profile.Id.Number} 0 R]"));
        world.AddResource("ColorSpace", "CS1", ContentTestWorld.Parse("[/Separation /Spot /DeviceCMYK << >>]"));
        world.AddResource("ColorSpace", "CS2", ContentTestWorld.Parse("[/DeviceN [/A /B] /DeviceCMYK << >>]"));
        world.AddResource("ColorSpace", "CS3", ContentTestWorld.Parse("[/Pattern /DeviceRGB]"));
        world.AddResource("ColorSpace", "CS4", ContentTestWorld.Parse("[/Indexed /DeviceRGB 1 <000000FFFFFF>]"));
        world.AddResource("Pattern", "P1", ContentTestWorld.Dictionary("<< /PatternType 2 >>"));
        world.AddResource("Pattern", "P2", ContentTestWorld.Dictionary("<< /PatternType 2 >>"));

        // Act: select each space and paint
        var device = world.Run(
            "/CS0 cs 0 0 m f /CS1 CS 0 0 m S /CS2 cs 0 0 m f /DeviceCMYK cs 0 0 m f /CS4 cs 0 0 m f " +
            "/Pattern cs /P1 scn 0 0 m f /CS3 cs 0.1 0.2 0.3 /P2 scn 0 0 m f 0.1 0.2 0.3 rg 0.5 G 0 0 m B " +
            "1 0 0 1 k 0.2 SC 0 0 m B /Missing cs 0 0 m f 1 2 3 4 5 sc 0 0 m f sc");

        // Assert: the initial colors of each space, the components set, and the device colors
        Assert.Equal(
            ["/CS0 0 0 0", "/CS0 0 0 0", "/CS2 1 1", "/DeviceCMYK 0 0 0 1", "/CS4 0", "/Pattern /P1", "/CS3 0.1 0.2 0.3 /P2", "/DeviceRGB 0.1 0.2 0.3", "/DeviceCMYK 1 0 0 1", "/Missing", "/Missing 1 2 3 4 5"],
            device.Paths.Select(path => path.State.FillColor.ToString()));
        Assert.Equal("/CS1 1", device.Paths[1].State.StrokeColor.ToString());
        Assert.Equal(["/DeviceGray 0.5", "/DeviceGray 0.2"], device.Paths.Skip(7).Take(2).Select(path => path.State.StrokeColor.ToString()));
        Assert.IsType<PdfArray>(device.Paths[0].State.FillColor.RawColorSpace);
        Assert.Equal("P1", device.Paths[5].State.FillColor.PatternName?.Value);
        Assert.Equal(new PdfName("Pattern"), device.Paths[5].State.FillColor.RawColorSpace);
        Assert.Null(device.Paths[9].State.FillColor.RawColorSpace);

        // Assert: the missing space, then five sc operands in a space the resources do not define (all used, since the
        // component count is not known), and sc without operands
        Assert.Equal(
            [PdfContentIssueKind.MissingResource, PdfContentIssueKind.OperandMismatch],
            device.IssueKinds);
        Assert.IsType<PdfDictionary>(device.Paths[5].State.FillColor.Pattern);
    }

    /// <summary>
    ///     Proves that <c>scn</c> and <c>SCN</c> with a pattern name resolve the pattern — a stream for a tiling
    ///     pattern, a dictionary for a shading pattern — in the resources of the content that sets the color, that any
    ///     other color operator drops it, and that an undefined pattern is reported and leaves the pattern null.
    /// </summary>
    [Fact]
    public void PdfContentInterpreter_Run_PatternColor_PatternResolved()
    {
        // Arrange: a tiling and a shading pattern on the page, a different pattern of the same name in a form's own
        // resources, and a pattern color space with an underlying space
        var world = new ContentTestWorld();
        var tiling = ContentTestWorld.Stream("<< /PatternType 1 /PaintType 1 /TilingType 1 /BBox [0 0 1 1] /XStep 1 /YStep 1 >>", "0 0 1 1 re f");
        var shading = ContentTestWorld.Dictionary("<< /PatternType 2 /Shading << /ShadingType 2 >> >>");
        var formPattern = ContentTestWorld.Dictionary("<< /PatternType 2 /Shading << /ShadingType 3 >> >>");
        var formResources = new PdfDictionary();
        world.AddResource(formResources, "Pattern", "Tile", formPattern);
        var form = ContentTestWorld.Stream("<< /Subtype /Form /BBox [0 0 1 1] >>", "/Pattern cs /Tile scn 0 0 m f");
        form.Dictionary[PdfNames.Resources] = formResources;
        world.AddResource("Pattern", "Tile", tiling);
        world.AddResource("Pattern", "Shade", shading);
        world.AddResource("XObject", "Fm1", form);
        world.AddResource("ColorSpace", "CS3", ContentTestWorld.Parse("[/Pattern /DeviceRGB]"));

        // Act: set each pattern for filling and stroking, an undefined one, then colors that are not patterns
        var device = world.Run(
            "/Pattern cs /Tile scn 0 0 m f /Shade scn 0 0 m f /Pattern CS /Shade SCN 0 0 m S /Undefined scn 0 0 m f " +
            "/Tile scn 1 0 0 rg 0 0 m f /CS3 cs 0.1 0.2 0.3 /Tile scn 0 0 m f 0.5 sc 0 0 m f /Fm1 Do");

        // Assert: the tiling stream, the shading dictionary, and the stroking pattern, as the resources define them
        Assert.Same(tiling, device.Paths[0].State.FillColor.Pattern);
        Assert.Same(shading, device.Paths[1].State.FillColor.Pattern);
        Assert.Same(shading, device.Paths[2].State.StrokeColor.Pattern);
        Assert.Equal("Shade", device.Paths[2].State.StrokeColor.PatternName?.Value);

        // Assert: the undefined pattern keeps its name without an object and is reported once; the next scn recovers
        // sc in a pattern color space is reported once as outside what ISO 32000-2 defines for it
        Assert.Equal("Undefined", device.Paths[3].State.FillColor.PatternName?.Value);
        Assert.Null(device.Paths[3].State.FillColor.Pattern);
        Assert.Equal([PdfContentIssueKind.MissingResource, PdfContentIssueKind.OperatorOutOfContext], device.IssueKinds);

        // Assert: a device color drops the pattern; a pattern color space with components resolves it; sc drops it again
        Assert.Null(device.Paths[4].State.FillColor.Pattern);
        Assert.Same(tiling, device.Paths[5].State.FillColor.Pattern);
        Assert.Equal([0.1, 0.2, 0.3], device.Paths[5].State.FillColor.GetValues());
        Assert.Null(device.Paths[6].State.FillColor.Pattern);

        // Assert: a form's own resources decide which pattern a name selects inside it
        Assert.Same(formPattern, device.Paths[7].State.FillColor.Pattern);
    }

    /// <summary>
    ///     Proves that <c>sc</c> and <c>SC</c> take as many operands as the current color space has components: a five
    ///     colorant DeviceN space keeps all five, a surplus operand of a device space is reported and the last ones are
    ///     used, and the use of <c>sc</c> with a space ISO 32000-2 reserves for <c>scn</c> is reported once.
    /// </summary>
    [Fact]
    public void PdfContentInterpreter_Run_SimpleColorOperands_AsManyAsTheSpaceHasComponents()
    {
        // Arrange: a five colorant DeviceN space and an ICC-based RGB space
        var world = new ContentTestWorld();
        var profile = world.Add(ContentTestWorld.Stream("<< /N 3 >>", string.Empty));
        world.AddResource("ColorSpace", "CS0", ContentTestWorld.Parse("[/DeviceN [/A /B /C /D /E] /DeviceRGB << >>]"));
        world.AddResource("ColorSpace", "CS1", ContentTestWorld.Parse($"[/ICCBased {profile.Id.Number} 0 R]"));

        // Act: five operands in the DeviceN space (fill and stroke, twice), three in the ICC space, four in DeviceRGB,
        // and 33 in a DeviceN space with 40 colorants
        var names = string.Join(' ', Enumerable.Range(0, 40).Select(index => $"/N{index}"));
        world.AddResource("ColorSpace", "CS2", ContentTestWorld.Parse($"[/DeviceN [{names}] /DeviceRGB << >>]"));
        var device = world.Run(
            "/CS0 cs 0.1 0.2 0.3 0.4 0.5 sc 0 0 m f /CS0 CS 0.5 0.4 0.3 0.2 0.1 SC 0 0 m S 0.1 0.2 0.3 0.4 0.5 sc " +
            "/CS1 cs 0.1 0.2 0.3 sc 0 0 m f /DeviceRGB cs 1 0.1 0.2 0.3 sc 0 0 m f " +
            $"/CS2 cs {string.Join(' ', Enumerable.Repeat("0.5", 33))} sc 0 0 m f " +
            $"/Undefined cs {string.Join(' ', Enumerable.Range(1, 33).Select(index => index.ToString(System.Globalization.CultureInfo.InvariantCulture)))} sc 0 0 m f");

        // Assert: all five components are kept, the stroke too
        Assert.Equal([0.1, 0.2, 0.3, 0.4, 0.5], device.Paths[0].State.FillColor.GetValues());
        Assert.Equal([0.5, 0.4, 0.3, 0.2, 0.1], device.Paths[1].State.StrokeColor.GetValues());
        Assert.Equal([0.1, 0.2, 0.3], device.Paths[2].State.FillColor.GetValues());

        // Assert: the surplus operand of DeviceRGB is reported, the last three are used; 33 operands of a DeviceN space
        // with 40 colorants use the 32 the limit allows, with one surplus
        Assert.Equal([0.1, 0.2, 0.3], device.Paths[3].State.FillColor.GetValues());
        Assert.Equal(32, device.Paths[4].State.FillColor.GetValues().Length);

        // Assert: a space the resources do not define has no component count, so all 33 operands are kept with no
        // fixed limit, and only the missing space is reported besides
        Assert.Equal(Enumerable.Range(1, 33).Select(index => (double)index), device.Paths[5].State.FillColor.GetValues());
        Assert.Equal(
            [
                PdfContentIssueKind.OperatorOutOfContext,
                PdfContentIssueKind.OperandMismatch,
                PdfContentIssueKind.OperandMismatch,
                PdfContentIssueKind.MissingResource,
            ],
            device.IssueKinds);
        Assert.Contains("DeviceN", device.Issues[0].Message);
        Assert.Contains("1 more operands", device.Issues[1].Message);
    }

    /// <summary>
    ///     Proves that content issues carry a stable code: the general code of their kind, a finer code where the
    ///     interpreter knows the reason (a missing resource with its category and name, text before a font, a line
    ///     without a current point, <c>sc</c> in a Separation space), and that the extraction issue made from one keeps
    ///     the code and names the resource.
    /// </summary>
    [Fact]
    public void PdfContentInterpreter_Run_IssueCodes_StableCodesWithResourceDetails()
    {
        // Arrange: a Separation space, an XObject that is not a stream, and a font resource that is not a font
        var world = new ContentTestWorld();
        world.AddResource("ColorSpace", "Sep", ContentTestWorld.Parse("[/Separation /Spot /DeviceCMYK << >>]"));
        world.AddResource("XObject", "NoStream", new PdfName("x"));
        world.AddResource("Font", "NotFont", new PdfName("x"));

        // Act: show text before a font, select a missing font, use an undefined XObject, draw with an invalid one, a
        // font that is not a font, a line without a current point, an unknown operator, and sc in the Separation space
        var device = world.Run("BT (a) Tj /F9 10 Tf ET /Nope Do /NoStream Do /NotFont 10 Tf 5 5 l xyz /Sep cs 1 sc");

        // Assert: the codes in order
        Assert.Equal(
            [
                PdfErrorCodes.TextNoFont,
                PdfErrorCodes.ResourceMissing,
                PdfErrorCodes.ResourceMissing,
                PdfErrorCodes.ResourceInvalid,
                PdfErrorCodes.ResourceInvalid,
                PdfErrorCodes.ContentNoCurrentPoint,
                PdfErrorCodes.ContentUnknownOperator,
                PdfErrorCodes.ContentColorOperatorSpace,
            ],
            device.Issues.Select(issue => issue.Code));

        // Assert: the missing resources name their category and name; other issues name none
        Assert.Equal(("Font", "F9"), (device.Issues[1].ResourceCategory, device.Issues[1].ResourceName!.Value));
        Assert.Equal(("XObject", "Nope"), (device.Issues[2].ResourceCategory, device.Issues[2].ResourceName!.Value));
        Assert.Equal(("XObject", "NoStream"), (device.Issues[3].ResourceCategory, device.Issues[3].ResourceName!.Value));
        Assert.Equal(("Font", "NotFont"), (device.Issues[4].ResourceCategory, device.Issues[4].ResourceName!.Value));
        Assert.Null(device.Issues[0].ResourceName);
        Assert.Null(device.Issues[6].ResourceCategory);

        // Assert: an issue without a more specific code has the general code of its kind, and a mapped one keeps the code
        // and the resource
        Assert.Equal(PdfErrorCodes.ContentSyntaxError, new PdfContentIssue(PdfContentIssueKind.SyntaxError, "m", 0, 0).Code);
        Assert.Equal(PdfErrorCodes.LimitNestingDepth, new PdfContentIssue(PdfContentIssueKind.StateDepthExceeded, "m", 0, 0).Code);
        var mapped = ExtractionIssueMapper.FromContent(device.Issues[2], 3)!;
        Assert.Equal((PdfIssueKind.MissingResource, PdfErrorCodes.ResourceMissing), (mapped.Kind, mapped.Code));
        Assert.Equal(("XObject", "Nope"), (mapped.Context["resourceCategory"], mapped.Context["resourceName"]));
    }

    /// <summary>
    ///     Proves that every kind of issue of the content parser, the interpreter, and extraction has a code that is one
    ///     of the catalog, and that a kind this version does not know has the code of other problems.
    /// </summary>
    [Fact]
    public void PdfContentInterpreter_IssueKinds_EveryKindHasCatalogCode()
    {
        // Arrange: the catalog and every kind
        var catalog = typeof(PdfErrorCodes).GetFields().Where(field => field.IsLiteral).Select(field => (string)field.GetRawConstantValue()!).ToHashSet();

        // Act: the code of each content kind and each extraction kind, and of a kind that does not exist
        var contentCodes = Enum.GetValues<PdfContentIssueKind>().Select(kind => new PdfContentIssue(kind, "m", 0, 0).Code).ToArray();
        var extractionCodes = Enum.GetValues<PdfIssueKind>()
            .Select(kind => new PdfIssue(kind, PdfIssueSeverity.Warning, "m").Code).ToArray();
        var unknown = new PdfIssue((PdfIssueKind)9999, PdfIssueSeverity.Warning, "m").Code;

        // Assert: all codes are catalog codes, the kinds that group several defects keep their codes distinct from other
        // problems, and the unknown kind is other
        Assert.All(contentCodes.Concat(extractionCodes), code => Assert.Contains(code, catalog));
        Assert.DoesNotContain(PdfErrorCodes.IssueOther, contentCodes);
        Assert.Equal(PdfErrorCodes.IssueOther, extractionCodes[0]);
        Assert.DoesNotContain(PdfErrorCodes.IssueOther, extractionCodes.Skip(1));
        Assert.Equal(PdfErrorCodes.IssueOther, unknown);
    }

    /// <summary>
    ///     Proves that path construction builds page-space segments with the implied control points of <c>v</c> and
    ///     <c>y</c>, and that a line without a current point begins a subpath with an issue.
    /// </summary>
    [Fact]
    public void PdfContentInterpreter_Run_PathConstruction_SegmentsInPageSpace()
    {
        // Arrange: every construction operator under a translation, and a line without a current point
        var world = new ContentTestWorld();

        // Act: run them
        var device = world.Run("1 0 0 1 1 1 cm 10 20 m 30 20 l 40 40 50 50 60 20 c 70 70 80 80 v 90 90 100 100 y h 1 2 3 4 re S 5 5 l S");

        // Assert: the segments, v starting at the current point and y ending at its control point
        var path = device.Paths[0].Path;
        Assert.Equal(
            [PdfPathSegmentKind.MoveTo, PdfPathSegmentKind.LineTo, PdfPathSegmentKind.CurveTo, PdfPathSegmentKind.CurveTo, PdfPathSegmentKind.CurveTo, PdfPathSegmentKind.ClosePath, PdfPathSegmentKind.Rectangle],
            path.Segments.Select(segment => segment.Kind));
        Assert.Equal(
            [(11.0, 21.0), (31.0, 21.0), (41.0, 41.0), (51.0, 51.0), (61.0, 21.0), (61.0, 21.0), (71.0, 71.0), (81.0, 81.0), (91.0, 91.0), (101.0, 101.0), (101.0, 101.0), (2.0, 3.0), (5.0, 3.0), (5.0, 7.0), (2.0, 7.0)],
            Points(path));

        // Assert: the line without a current point became a move
        Assert.Equal([PdfPathSegmentKind.MoveTo], device.Paths[1].Path.Segments.Select(segment => segment.Kind));
        Assert.Equal([PdfContentIssueKind.OperatorOutOfContext], device.IssueKinds);
    }

    /// <summary>
    ///     Proves that close-path without a subpath to close is skipped with an out-of-context issue, and that it
    ///     still closes a subpath when there is one.
    /// </summary>
    [Fact]
    public void PdfContentInterpreter_Run_ClosePathWithoutSubpath_ReportedAsOutOfContext()
    {
        // Arrange / Act: h on an empty path, then after a subpath was ended, then in a real subpath
        var world = new ContentTestWorld();
        var device = world.Run("h 0 0 m 5 5 l S h 0 0 m 5 0 l h S");

        // Assert: the two stray closes are reported, the one in a subpath is not
        Assert.Equal([PdfContentIssueKind.OperatorOutOfContext, PdfContentIssueKind.OperatorOutOfContext], device.IssueKinds);
        Assert.Equal(
            [PdfPathSegmentKind.MoveTo, PdfPathSegmentKind.LineTo, PdfPathSegmentKind.ClosePath],
            device.Paths[1].Path.Segments.Select(segment => segment.Kind));
    }

    /// <summary>
    ///     Proves what each painting operator reports: fill, stroke, close, and fill rule; <c>n</c> and painting an
    ///     empty path report nothing.
    /// </summary>
    [Fact]
    public void PdfContentInterpreter_Run_PathPainting_EachOperatorReported()
    {
        // Arrange: the same line painted with every operator, then painting with no path
        var world = new ContentTestWorld();
        var operators = new[] { "S", "s", "f", "F", "f*", "B", "B*", "b", "b*", "n" };

        // Act: run them
        var device = world.Run(string.Join(' ', operators.Select(op => $"0 0 m 1 1 l {op}")) + " f");

        // Assert: nine events with the expected fill, stroke, close, and rule
        Assert.Equal(
            [
                (false, true, false, PdfFillRule.NonZeroWinding),
                (false, true, true, PdfFillRule.NonZeroWinding),
                (true, false, false, PdfFillRule.NonZeroWinding),
                (true, false, false, PdfFillRule.NonZeroWinding),
                (true, false, false, PdfFillRule.EvenOdd),
                (true, true, false, PdfFillRule.NonZeroWinding),
                (true, true, false, PdfFillRule.EvenOdd),
                (true, true, true, PdfFillRule.NonZeroWinding),
                (true, true, true, PdfFillRule.EvenOdd),
            ],
            device.Paths.Select(path => (path.IsFilled, path.IsStroked, path.IsClosed, path.FillRule)));
        Assert.Equal(
            [2, 3, 2, 2, 2, 2, 2, 3, 3],
            device.Paths.Select(path => path.Path.Segments.Count));
        Assert.Empty(device.Issues);
    }

    /// <summary>
    ///     Proves that <c>W</c> and <c>W*</c> are applied at the next painting operator, after the path is painted.
    /// </summary>
    [Fact]
    public void PdfContentInterpreter_Run_Clipping_AppliedAtNextPaintingOperator()
    {
        // Arrange: a rectangle clip ended with n, and an even-odd clip ended with a fill
        var world = new ContentTestWorld();

        // Act: run them
        var device = world.Run("0 0 10 10 re W n 0 0 m 5 5 l W* f");

        // Assert: the clip events follow the painting, with their rules and paths
        Assert.Equal(["begin Operations", "clip Path", "path f", "clip Path", "end Operations"], device.Log);
        Assert.Equal([PdfFillRule.NonZeroWinding, PdfFillRule.EvenOdd], device.Clips.Select(clip => clip.FillRule));
        Assert.Equal(PdfPathSegmentKind.Rectangle, device.Clips[0].Path.Segments[0].Kind);
        Assert.Equal(PdfClipKind.Path, device.Clips[1].Kind);
        Assert.Equal(6, device.Clips[1].Location.OperationIndex);
    }

    /// <summary>
    ///     Proves glyph positions with <c>Td</c>: origin, advance, box, text rendering matrix, and the decoded code.
    /// </summary>
    [Fact]
    public void PdfContentInterpreter_Run_ShowText_GlyphsPositioned()
    {
        // Arrange: the test font, 0.5 em wide with ascent 0.8 and descent -0.2
        var world = WorldWithFont();

        // Act: show two glyphs at (100, 200) in 10 point
        var device = world.Run("BT /F1 10 Tf 100 200 Td (AB) Tj ET");

        // Assert: the glyphs advance by 5, with boxes from the descent to the ascent
        Assert.Equal("AB", device.Text);
        var first = device.Glyphs[0];
        Assert.Equal((65, 1, "A", 10.0, 0.5), (first.CharacterCode, first.CodeLength, first.GlyphName, first.FontSize, first.Width));
        Assert.Equal(new PdfMatrix(10, 0, 0, 10, 100, 200), first.TextRenderingMatrix);
        Assert.Equal(new PdfPoint(100.0, 200.0), first.Origin);
        Assert.Equal(new PdfPoint(5.0, 0.0), first.Advance);
        Assert.Equal(new PdfRectangle(100, 198, 105, 208), first.Bounds);
        Assert.Equal(new PdfPoint(100.0, 198.0), first.Quad.BottomLeft);
        Assert.Equal(new PdfPoint(105.0, 208.0), first.Quad.TopRight);
        Assert.Equal(new PdfPoint(105.0, 200.0), device.Glyphs[1].Origin);
        Assert.Equal([0, 1], device.Glyphs.Select(glyph => glyph.IndexInOperation));
        Assert.Equal(3, first.Location.OperationIndex);
        Assert.Equal("F1", first.State.FontResourceName?.Value);
        Assert.False(first.IsVertical || first.IsType3 || first.IsInvisible);
        Assert.Null(first.Cid);
        Assert.Empty(device.Issues);
    }

    /// <summary>
    ///     Proves character spacing, word spacing (only for the single-byte code 32), and horizontal scaling.
    /// </summary>
    [Fact]
    public void PdfContentInterpreter_Run_TextSpacing_CharacterWordAndScaling()
    {
        // Arrange: the test font
        var world = WorldWithFont();

        // Act: show "A B" with Tc 2, Tw 3, and Tz 50
        var device = world.Run("BT /F1 10 Tf 2 Tc 3 Tw 50 Tz (A B) Tj ET");

        // Assert: A advances (5 + 2) × 0.5, the space (5 + 2 + 3) × 0.5; the box is half as wide
        Assert.Equal([0.0, 3.5, 8.5], device.Glyphs.Select(glyph => glyph.Origin.X));
        Assert.Equal([(3.5, 0.0), (5.0, 0.0), (3.5, 0.0)], device.Glyphs.Select(glyph => glyph.Advance));
        Assert.Equal(2.5, device.Glyphs[0].Bounds.Right);
        Assert.Equal(new PdfMatrix(5, 0, 0, 10, 0, 0), device.Glyphs[0].TextRenderingMatrix);
    }

    /// <summary>
    ///     Proves the line operators: <c>TL</c>, <c>T*</c>, <c>TD</c> (which sets the leading), <c>'</c>, and
    ///     <c>"</c> (which sets word and character spacing).
    /// </summary>
    [Fact]
    public void PdfContentInterpreter_Run_TextLines_LeadingAndQuoteOperators()
    {
        // Arrange: the test font
        var world = WorldWithFont();

        // Act: lines with T*, TD, ', and "
        var device = world.Run("BT /F1 10 Tf 12 TL 0 100 Td (A) Tj T* (B) Tj 0 -20 TD (C) Tj (D) ' 1 2 (E) \" ET");

        // Assert: each line starts at x 0, moving down by the leading (12, then 20 after TD)
        Assert.Equal("ABCDE", device.Text);
        Assert.Equal([(0.0, 100.0), (0.0, 88.0), (0.0, 68.0), (0.0, 48.0), (0.0, 28.0)], device.Glyphs.Select(glyph => glyph.Origin));
        Assert.Equal((1.0, 2.0, 20.0), (device.Glyphs[4].State.WordSpacing, device.Glyphs[4].State.CharacterSpacing, device.Glyphs[4].State.Leading));
    }

    /// <summary>
    ///     Proves <c>Tm</c>, the adjustments of a <c>TJ</c> array, and the text rise.
    /// </summary>
    [Fact]
    public void PdfContentInterpreter_Run_TextMatrixAdjustmentsAndRise_Applied()
    {
        // Arrange: the test font
        var world = WorldWithFont();

        // Act: TJ with a backward and a forward adjustment, then text raised by 5, then a scaled text matrix
        var device = world.Run("BT /F1 10 Tf 1 0 0 1 50 60 Tm [(A) -1000 (B) 500 (C)] TJ 5 Ts (D) Tj 2 0 0 2 0 0 Tm 0 Ts (AB) Tj ET");

        // Assert: A at 50; B after 5 + 10; C after 5 - 5; D raised by 5
        Assert.Equal([(50.0, 60.0), (65.0, 60.0), (65.0, 60.0), (70.0, 65.0)], device.Glyphs.Take(4).Select(glyph => glyph.Origin));
        Assert.Equal([0, 1, 2], device.Glyphs.Take(3).Select(glyph => glyph.IndexInOperation));
        Assert.Equal(65.0, device.Glyphs[3].TextRenderingMatrix.F);

        // Assert: under a text matrix scaled by 2, glyphs are twice as far apart
        Assert.Equal([(0.0, 0.0), (10.0, 0.0)], device.Glyphs.Skip(4).Select(glyph => glyph.Origin));
        Assert.Equal(new PdfPoint(10.0, 0.0), device.Glyphs[4].Advance);
    }

    /// <summary>
    ///     Proves that word spacing does not apply to a two-byte code 32 of a composite font, and that composite glyphs
    ///     report their CID and glyph ID.
    /// </summary>
    [Fact]
    public void PdfContentInterpreter_Run_CompositeFont_NoWordSpacingForTwoByteCodes()
    {
        // Arrange: an Identity-H Type 0 font with default width 1000
        var world = new ContentTestWorld();
        world.AddResource("Font", "F2", ContentTestWorld.Dictionary(
            "<< /Type /Font /Subtype /Type0 /BaseFont /Test /Encoding /Identity-H " +
            "/DescendantFonts [<< /Type /Font /Subtype /CIDFontType2 /BaseFont /Test /DW 1000 /CIDToGIDMap /Identity " +
            "/CIDSystemInfo << /Registry (Adobe) /Ordering (Identity) /Supplement 0 >> >>] >>"));

        // Act: show two codes 0x0020 with word spacing 5
        var device = world.Run("BT /F2 10 Tf 5 Tw <00200020> Tj ET");

        // Assert: the second glyph is 10 to the right, without word spacing
        Assert.Equal([0.0, 10.0], device.Glyphs.Select(glyph => glyph.Origin.X));
        Assert.Equal((32, 2, 32, 32), (device.Glyphs[0].CharacterCode, device.Glyphs[0].CodeLength, device.Glyphs[0].Cid, device.Glyphs[0].GlyphId));
    }

    /// <summary>
    ///     Proves vertical writing: glyphs move down by w1, and their boxes hang from the vertical origin by the
    ///     position vector.
    /// </summary>
    [Fact]
    public void PdfContentInterpreter_Run_VerticalFont_MovesDownWithShiftedBoxes()
    {
        // Arrange: an Identity-V Type 0 font with default widths (1000) and vertical metrics ([880 -1000])
        var world = new ContentTestWorld();
        world.AddResource("Font", "V1", ContentTestWorld.Dictionary(
            "<< /Type /Font /Subtype /Type0 /BaseFont /Test /Encoding /Identity-V " +
            "/DescendantFonts [<< /Type /Font /Subtype /CIDFontType2 /BaseFont /Test " +
            "/CIDSystemInfo << /Registry (Adobe) /Ordering (Identity) /Supplement 0 >> >>] >>"));

        // Act: show two glyphs at (100, 200) in 10 point
        var device = world.Run("BT /V1 10 Tf 100 200 Td <00010002> Tj ET");

        // Assert: the second glyph is 10 lower; the box is centered on x and hangs 0.88 em below the origin
        Assert.True(device.Glyphs[0].IsVertical);
        Assert.Equal([(100.0, 200.0), (100.0, 190.0)], device.Glyphs.Select(glyph => glyph.Origin));
        Assert.Equal(new PdfPoint(0.0, -10.0), device.Glyphs[0].Advance);
        var bounds = device.Glyphs[0].Bounds;
        Assert.Equal(95.0, bounds.Left, Precision);
        Assert.Equal(105.0, bounds.Right, Precision);
        Assert.Equal(189.2, bounds.Bottom, Precision);
        Assert.Equal(199.2, bounds.Top, Precision);
    }

    /// <summary>
    ///     Proves that text operators outside a text object execute and are reported, as are <c>ET</c> without
    ///     <c>BT</c> and nested <c>BT</c>.
    /// </summary>
    [Fact]
    public void PdfContentInterpreter_Run_TextOutsideTextObject_ExecutedAndReported()
    {
        // Arrange: the test font
        var world = WorldWithFont();

        // Act: show text and move before any BT, end a text object that is not open, nest BT
        var device = world.Run("/F1 10 Tf (A) Tj 5 5 Td (B) Tj ET BT BT ET");

        // Assert: the glyphs are shown at the identity text matrix, moved by Td; four context issues
        Assert.Equal([(0.0, 0.0), (5.0, 5.0)], device.Glyphs.Select(glyph => glyph.Origin));
        Assert.Equal(Enumerable.Repeat(PdfContentIssueKind.OperatorOutOfContext, 5), device.IssueKinds);
        Assert.Equal([1, 2, 3, 4, 6], device.Issues.Select(issue => issue.OperationIndex));
    }

    /// <summary>
    ///     Proves that a missing font, a font resource that is not a dictionary, and text before any <c>Tf</c> use the
    ///     fallback font with an issue.
    /// </summary>
    [Fact]
    public void PdfContentInterpreter_Run_MissingFont_FallbackUsed()
    {
        // Arrange: a font resource that is a number
        var world = new ContentTestWorld();
        world.AddResource("Font", "Bad", new PdfInteger(5));

        // Act: show text with no font, a missing font, and the bad font
        var device = world.Run("BT (A) Tj /F9 10 Tf (B) Tj /Bad 10 Tf (C) Tj ET");

        // Assert: the fallback font decodes every glyph
        Assert.Equal("ABC", device.Text);
        Assert.All(device.Glyphs, glyph => Assert.Same(PdfDocumentFont.Fallback, glyph.Font));
        Assert.Equal([PdfContentIssueKind.FontError, PdfContentIssueKind.MissingResource, PdfContentIssueKind.FontError], device.IssueKinds);
    }

    /// <summary>
    ///     Proves that decoded fonts are cached by the interpreter across operations and runs, for indirect and direct
    ///     font dictionaries, and that a font's defects are reported once, when it is loaded.
    /// </summary>
    [Fact]
    public void PdfContentInterpreter_Run_FontCache_LoadedOncePerInterpreter()
    {
        // Arrange: an indirect font, a direct font, and a Type 3 font without glyph procedures (a defect)
        var world = WorldWithFont();
        ((PdfDictionary)world.Resources["Font"])["F2"] = ContentTestWorld.TestFont(250);
        world.AddResource("Font", "Bad", ContentTestWorld.Dictionary("<< /Type /Font /Subtype /Type3 /FontMatrix [0.001 0 0 0.001 0 0] >>"));
        var device = new RecordingContentDevice();
        var interpreter = new PdfContentInterpreter(device, new PdfInterpreterOptions { InterpretType3Glyphs = false });
        var operations = PdfContentParser.Parse("BT /F1 10 Tf (A) Tj /F2 10 Tf (B) Tj /Bad 10 Tf (C) Tj /Bad 10 Tf (D) Tj ET"u8.ToArray());

        // Act: run the same content twice with one interpreter
        interpreter.Run(operations, world.Resources, world.Resolver, PdfMatrix.Identity, TestContext.Current.CancellationToken);
        interpreter.Run(operations, world.Resources, world.Resolver, PdfMatrix.Identity, TestContext.Current.CancellationToken);

        // Assert: the same decoded font instances in both runs; the defective font reported once
        Assert.Equal(8, device.Glyphs.Count);
        Assert.Same(device.Glyphs[0].Font, device.Glyphs[4].Font);
        Assert.Same(device.Glyphs[1].Font, device.Glyphs[5].Font);
        Assert.Same(device.Glyphs[2].Font, device.Glyphs[7].Font);
        Assert.Equal(0.25, device.Glyphs[1].Width);
        Assert.Equal([PdfContentIssueKind.FontError], device.IssueKinds);
    }

    /// <summary>
    ///     Proves that invisible glyphs (rendering mode 3) are reported flagged by default and skipped (but still
    ///     advanced over) when the options ask for it.
    /// </summary>
    [Fact]
    public void PdfContentInterpreter_Run_InvisibleText_FlaggedOrSkipped()
    {
        // Arrange: an invisible glyph followed by a visible one
        var world = WorldWithFont();
        const string Content = "BT /F1 10 Tf 3 Tr (A) Tj 0 Tr (B) Tj ET";

        // Act: run with the default options and with invisible text skipped
        var flagged = world.Run(Content);
        var skipped = world.Run(Content, new PdfInterpreterOptions { SkipInvisibleText = true });

        // Assert: flagged reports both; skipped reports only B, still placed after A
        Assert.Equal([true, false], flagged.Glyphs.Select(glyph => glyph.IsInvisible));
        Assert.Equal(PdfTextRenderingMode.Invisible, flagged.Glyphs[0].RenderingMode);
        var visible = Assert.Single(skipped.Glyphs);
        Assert.Equal(("B", 5.0), (visible.Unicode, visible.Origin.X));
    }

    /// <summary>
    ///     Proves that text in a clipping rendering mode is reported as a text clip of its glyph boxes at <c>ET</c>, and
    ///     that a rendering mode out of range is reported.
    /// </summary>
    [Fact]
    public void PdfContentInterpreter_Run_TextClip_ReportedAtEndOfText()
    {
        // Arrange: the test font
        var world = WorldWithFont();

        // Act: show a glyph in clip mode 7, with an invalid mode before it
        var device = world.Run("BT /F1 10 Tf 9 Tr 7 Tr (A) Tj ET");

        // Assert: the glyph, then the clip of its box at ET
        Assert.Equal(["begin Operations", "issue OperandMismatch", "glyph 65", "clip Text", "end Operations"], device.Log);
        var clip = device.Clips[0];
        Assert.Equal(PdfClipKind.Text, clip.Kind);
        Assert.Equal([(0.0, -2.0), (5.0, -2.0), (5.0, 8.0), (0.0, 8.0)], Points(clip.Path));
        Assert.Equal(5, clip.Location.OperationIndex);
    }

    /// <summary>
    ///     Proves marked content: sequences nest, property lists are inline or resolved from <c>/Properties</c>, glyphs
    ///     carry the innermost sequence and nearest MCID, and marked points are reported.
    /// </summary>
    [Fact]
    public void PdfContentInterpreter_Run_MarkedContent_NestedWithProperties()
    {
        // Arrange: a property list resource and the test font
        var world = WorldWithFont();
        var properties = ContentTestWorld.Dictionary("<< /Type /OCG /Name (Layer) >>");
        world.AddResource("Properties", "MC0", properties);

        // Act: P with MCID 3 around Span around text; OC by name; X with a missing name; points
        var device = world.Run(
            "/P <</MCID 3>> BDC /Span BMC BT /F1 10 Tf (A) Tj ET EMC /OC /MC0 BDC /X /MC9 BDC EMC EMC /Pt MP /Pt2 <</MCID 9>> DP EMC");

        // Assert: the sequences begin and end in order
        Assert.Equal(["P", "Span", "OC", "X"], device.MarkedContentBegun.Select(begun => begun.Tag.Value));
        Assert.Equal(["Span", "X", "OC", "P"], device.MarkedContentEnded.Select(ended => ended.Tag.Value));
        Assert.Equal(3, device.MarkedContentBegun[0].Mcid);
        Assert.Same(properties, device.MarkedContentBegun[2].Properties);
        Assert.Equal("MC0", device.MarkedContentBegun[2].PropertiesName?.Value);
        Assert.Null(device.MarkedContentBegun[3].Properties);

        // Assert: the glyph is inside Span inside P
        var glyph = device.Glyphs[0];
        Assert.Equal("Span", glyph.MarkedContent?.Tag.Value);
        Assert.Equal(3, glyph.MarkedContent?.NearestMcid);
        Assert.Equal("P", glyph.MarkedContent?.Parent?.Tag.Value);

        // Assert: the points, inside P, and the missing property list
        Assert.Equal(["Pt", "Pt2"], device.MarkedPoints.Select(point => point.Tag.Value));
        Assert.Equal(9, device.MarkedPoints[1].Mcid);
        Assert.Equal("P", device.MarkedPoints[0].MarkedContent?.Tag.Value);
        Assert.Equal([PdfContentIssueKind.MissingResource], device.IssueKinds);
    }

    /// <summary>
    ///     Proves that an <c>EMC</c> without a beginning is reported and ignored, and a sequence left open is reported
    ///     and ended at the end of its content.
    /// </summary>
    [Fact]
    public void PdfContentInterpreter_Run_UnbalancedMarkedContent_ReportedAndClosed()
    {
        // Arrange: an EMC first, and a BMC never ended
        var world = new ContentTestWorld();

        // Act: run it
        var device = world.Run("EMC /A BMC");

        // Assert: both are reported; the open sequence ends at the end of the content
        Assert.Equal(["begin Operations", "issue UnbalancedMarkedContent", "bmc A", "issue UnbalancedMarkedContent", "emc A", "end Operations"], device.Log);
        Assert.Equal(-1, device.MarkedContentEnded[0].Location.OperationIndex);
    }

    /// <summary>
    ///     Proves that marked content nested beyond the depth limit is counted but not tracked, and reported once.
    /// </summary>
    [Fact]
    public void PdfContentInterpreter_Run_MarkedContentDepthLimit_CountedAndReportedOnce()
    {
        // Arrange: a depth limit of 1 and two nested sequences
        var world = new ContentTestWorld();

        // Act: run it
        var device = world.Run("/A BMC /B BMC /C BMC EMC EMC EMC", new PdfInterpreterOptions { MaxStateDepth = 1 });

        // Assert: only the outer sequence is tracked; the EMCs stay balanced
        Assert.Equal(["A"], device.MarkedContentBegun.Select(begun => begun.Tag.Value));
        Assert.Equal(["A"], device.MarkedContentEnded.Select(ended => ended.Tag.Value));
        Assert.Equal([PdfContentIssueKind.StateDepthExceeded], device.IssueKinds);
        Assert.Equal((nameof(PdfInterpreterOptions.MaxStateDepth), 1L), Limit(device.Issues[0]));
    }

    /// <summary>
    ///     Proves that a form XObject runs with CTM = <c>/Matrix</c> × CTM, is clipped to its <c>/BBox</c>, has its own
    ///     scope and locations, and cannot change the invoking graphics state.
    /// </summary>
    [Fact]
    public void PdfContentInterpreter_Run_FormXObject_MatrixBoundingBoxAndScope()
    {
        // Arrange: a form scaled by 2 at (10, 10) with bounding box 5 by 5, whose content saves without restoring
        var world = new ContentTestWorld();
        var form = world.AddResource("XObject", "Fm1", ContentTestWorld.Stream(
            "<< /Type /XObject /Subtype /Form /BBox [0 0 5 5] /Matrix [2 0 0 2 10 10] >>",
            "q 3 w 0 0 m 1 1 l S"));

        // Act: draw it moved by 100, then stroke on the page
        var device = world.Run("q 1 0 0 1 100 0 cm /Fm1 Do Q 0 0 m 1 1 l S");

        // Assert: the form's scope, matrix, and bounding box
        Assert.Equal(["begin Operations", "begin Form", "clip FormBoundingBox", "path s", "end Form", "path s", "end Operations"], device.Log);
        var begun = device.ContentBegun[1];
        Assert.Equal(("Fm1", form.Id, 2), (begun.Scope.ResourceName?.Value, begun.Scope.ObjectId, begun.Scope.InvokingOperationIndex));
        Assert.Same(device.ContentBegun[0].Scope, begun.Scope.Parent);
        Assert.Equal(new PdfMatrix(2, 0, 0, 2, 10, 10), begun.Matrix);
        Assert.Equal(new PdfRectangle(0, 0, 5, 5), begun.BoundingBox);
        Assert.Equal(new PdfMatrix(2, 0, 0, 2, 110, 10), begun.State.Transform);

        // Assert: the clip is the bounding box in page space, at the Do
        Assert.Equal([(110.0, 10.0), (120.0, 10.0), (120.0, 20.0), (110.0, 20.0)], Points(device.Clips[0].Path));
        Assert.Equal(2, device.Clips[0].Location.OperationIndex);

        // Assert: the form's path in page space, located inside the form; the page state is unchanged afterwards
        Assert.Equal([(110.0, 10.0), (112.0, 12.0)], Points(device.Paths[0].Path));
        Assert.Equal([2, 4], device.Paths[0].Location.GetPath());
        Assert.Equal(3.0, device.Paths[0].State.LineWidth);
        Assert.Equal([(0.0, 0.0), (1.0, 1.0)], Points(device.Paths[1].Path));
        Assert.Equal(1.0, device.Paths[1].State.LineWidth);
        Assert.Empty(device.Issues);
    }

    /// <summary>
    ///     Proves that a form uses its own resources, or the invoking content's when it has none, and inherits the
    ///     invoking marked content.
    /// </summary>
    [Fact]
    public void PdfContentInterpreter_Run_FormXObject_OwnOrInvokingResources()
    {
        // Arrange: a form with its own font F2, and a form without resources that uses F1 of the page
        var world = WorldWithFont();
        var formResources = new PdfDictionary();
        world.AddResource(formResources, "Font", "F2", ContentTestWorld.TestFont(250));
        var own = ContentTestWorld.Stream("<< /Subtype /Form /BBox [0 0 100 100] >>", "BT /F2 10 Tf (A) Tj ET");
        own.Dictionary[PdfNames.Resources] = formResources;
        world.AddResource("XObject", "Own", own);
        world.AddResource("XObject", "Inherit", ContentTestWorld.Stream("<< /Subtype /Form /BBox [0 0 100 100] >>", "BT /F1 10 Tf (B) Tj ET"));

        // Act: draw both inside marked content
        var device = world.Run("/P <</MCID 1>> BDC /Own Do /Inherit Do EMC");

        // Assert: each form found its font; both glyphs are inside the page's marked content
        Assert.Equal("AB", device.Text);
        Assert.Equal([0.25, 0.5], device.Glyphs.Select(glyph => glyph.Width));
        Assert.All(device.Glyphs, glyph => Assert.Equal(1, glyph.MarkedContent?.Mcid));
        Assert.Empty(device.Issues);
    }

    /// <summary>
    ///     Proves that a form that draws itself, directly or through another form, is reported and not drawn again.
    /// </summary>
    [Fact]
    public void PdfContentInterpreter_Run_FormCycle_ReportedNotRepeated()
    {
        // Arrange: Self draws itself; A draws B, which draws A
        var world = new ContentTestWorld();
        world.AddResource("XObject", "Self", ContentTestWorld.Stream("<< /Subtype /Form /BBox [0 0 1 1] >>", "/Self Do"));
        world.AddResource("XObject", "A", ContentTestWorld.Stream("<< /Subtype /Form /BBox [0 0 1 1] >>", "/B Do"));
        world.AddResource("XObject", "B", ContentTestWorld.Stream("<< /Subtype /Form /BBox [0 0 1 1] >>", "/A Do"));

        // Act: draw both
        var device = world.Run("/Self Do /A Do");

        // Assert: Self ran once, A and B once each, with two cycle issues
        Assert.Equal(["Self", "A", "B"], device.ContentBegun.Skip(1).Select(begun => begun.Scope.ResourceName?.Value));
        Assert.Equal([PdfContentIssueKind.RecursiveForm, PdfContentIssueKind.RecursiveForm], device.IssueKinds);
        Assert.Equal(device.ContentBegun.Count, device.ContentEnded.Count);
    }

    /// <summary>
    ///     Proves that forms nested deeper than the limit are not drawn.
    /// </summary>
    [Fact]
    public void PdfContentInterpreter_Run_FormDepthLimit_DeeperFormsSkipped()
    {
        // Arrange: a chain of three forms and a limit of two
        var world = new ContentTestWorld();
        world.AddResource("XObject", "F1", ContentTestWorld.Stream("<< /Subtype /Form /BBox [0 0 1 1] >>", "/F2 Do"));
        world.AddResource("XObject", "F2", ContentTestWorld.Stream("<< /Subtype /Form /BBox [0 0 1 1] >>", "/F3 Do"));
        world.AddResource("XObject", "F3", ContentTestWorld.Stream("<< /Subtype /Form /BBox [0 0 1 1] >>", "0 0 m S"));

        // Act: draw the first
        var device = world.Run("/F1 Do", new PdfInterpreterOptions { MaxFormDepth = 2 });

        // Assert: F1 and F2 ran; F3 was refused
        Assert.Equal(["F1", "F2"], device.ContentBegun.Skip(1).Select(begun => begun.Scope.ResourceName?.Value));
        Assert.Empty(device.Paths);
        Assert.Equal([PdfContentIssueKind.RecursionDepthExceeded], device.IssueKinds);
        Assert.Equal((nameof(PdfInterpreterOptions.MaxFormDepth), 2L), Limit(device.Issues[0]));
    }

    /// <summary>
    ///     Proves that the operation limit stops a fan-out of forms (each drawing the next ten times) with one issue,
    ///     ending every open content run.
    /// </summary>
    [Fact]
    public void PdfContentInterpreter_Run_OperationLimit_FanOutStopped()
    {
        // Arrange: four levels of forms, each drawing the next ten times (10,000 paths), and a limit of 500 operations
        var world = new ContentTestWorld();
        var drawTen = (string name) => string.Concat(Enumerable.Repeat($"/{name} Do ", 10));
        world.AddResource("XObject", "L1", ContentTestWorld.Stream("<< /Subtype /Form /BBox [0 0 1 1] >>", drawTen("L2")));
        world.AddResource("XObject", "L2", ContentTestWorld.Stream("<< /Subtype /Form /BBox [0 0 1 1] >>", drawTen("L3")));
        world.AddResource("XObject", "L3", ContentTestWorld.Stream("<< /Subtype /Form /BBox [0 0 1 1] >>", drawTen("L4")));
        world.AddResource("XObject", "L4", ContentTestWorld.Stream("<< /Subtype /Form /BBox [0 0 1 1] >>", "0 0 m S"));

        // Act: draw the top level ten times
        var device = world.Run(drawTen("L1"), new PdfInterpreterOptions { MaxOperations = 500 });

        // Assert: 500 operations ran, the limit was reported once, and every begun run ended
        Assert.Equal(500, device.Operations.Count);
        Assert.Equal([PdfContentIssueKind.OperationLimitReached], device.IssueKinds);
        Assert.Equal(device.ContentBegun.Count, device.ContentEnded.Count);
    }

    /// <summary>
    ///     Proves that the glyph limit stops a fan-out of forms whose leaf shows a long string — few operations but
    ///     many glyphs — with one issue, ending every open content run.
    /// </summary>
    [Fact]
    public void PdfContentInterpreter_Run_GlyphFanOut_Stopped()
    {
        // Arrange: three levels of forms, each drawing the next ten times, whose leaf shows 2,000 glyphs (2,000,000
        // glyphs from about 1,100 operations), and a glyph limit of 5,000
        var world = new ContentTestWorld();
        world.AddResource("Font", "F1", ContentTestWorld.TestFont());
        var drawTen = (string name) => string.Concat(Enumerable.Repeat($"/{name} Do ", 10));
        world.AddResource("XObject", "L1", ContentTestWorld.Stream("<< /Subtype /Form /BBox [0 0 1 1] >>", drawTen("L2")));
        world.AddResource("XObject", "L2", ContentTestWorld.Stream("<< /Subtype /Form /BBox [0 0 1 1] >>", drawTen("L3")));
        world.AddResource("XObject", "L3", ContentTestWorld.Stream(
            "<< /Subtype /Form /BBox [0 0 1 1] >>", $"BT /F1 1 Tf ({new string('A', 2000)}) Tj ET"));

        // Act: draw the top level ten times
        var device = world.Run(drawTen("L1"), new PdfInterpreterOptions { MaxGlyphs = 5_000 });

        // Assert: 5,000 glyphs were shown, the limit was reported once with the glyph count, and every begun run
        // ended; far fewer operations ran than the operation limit allows
        Assert.Equal(5_000, device.Glyphs.Count);
        var issue = Assert.Single(device.Issues);
        Assert.Equal(PdfContentIssueKind.OperationLimitReached, issue.Kind);
        Assert.Contains("5000 glyphs", issue.Message, StringComparison.Ordinal);
        Assert.Equal(device.ContentBegun.Count, device.ContentEnded.Count);
        Assert.True(device.Operations.Count < 100);
    }

    /// <summary>
    ///     Proves that every element of a <c>TJ</c> array, string or number, counts against the operation limit, and
    ///     that the glyphs of its strings count against the glyph limit.
    /// </summary>
    [Fact]
    public void PdfContentInterpreter_Run_TextArrayElements_CountedAgainstLimits()
    {
        // Arrange: a TJ array of 100 adjustments and 100 one-glyph strings, after BT and Tf (2 operations)
        var world = new ContentTestWorld();
        world.AddResource("Font", "F1", ContentTestWorld.TestFont());
        var content = $"BT /F1 1 Tf [{string.Concat(Enumerable.Repeat("-10 (A) ", 100))}] TJ ET";

        // Act: run it with an operation limit of 53 (BT, Tf, TJ, and 50 elements) and with a glyph limit of 30
        var byOperations = world.Run(content, new PdfInterpreterOptions { MaxOperations = 53 });
        var byGlyphs = world.Run(content, new PdfInterpreterOptions { MaxGlyphs = 30 });

        // Assert: the operation limit stopped the array after 50 elements (25 glyphs); the glyph limit after 30
        // glyphs; each reported once, with ET never run
        Assert.Equal(25, byOperations.Glyphs.Count);
        Assert.Equal([PdfContentIssueKind.OperationLimitReached], byOperations.IssueKinds);
        Assert.Equal(3, byOperations.Operations.Count);
        Assert.Equal(30, byGlyphs.Glyphs.Count);
        Assert.Equal([PdfContentIssueKind.OperationLimitReached], byGlyphs.IssueKinds);
        Assert.Equal(3, byGlyphs.Operations.Count);
    }

    /// <summary>
    ///     Proves that the image limit stops a fan-out of forms that paint image XObjects and inline images, with one
    ///     issue naming the limit, ending every open content run.
    /// </summary>
    [Fact]
    public void PdfContentInterpreter_Run_ImageFanOut_Stopped()
    {
        // Arrange: form L1 drawn ten times draws L2 ten times, which paints an image XObject and an inline image (200
        // images from 131 operations), and an image limit of 50
        var world = new ContentTestWorld();
        world.AddResource("XObject", "Im", ContentTestWorld.Stream("<< /Subtype /Image /Width 1 /Height 1 /ImageMask true >>", "\u0080"));
        var drawTen = (string name) => string.Concat(Enumerable.Repeat($"/{name} Do ", 10));
        world.AddResource("XObject", "L1", ContentTestWorld.Stream("<< /Subtype /Form /BBox [0 0 1 1] >>", drawTen("L2")));
        world.AddResource("XObject", "L2", ContentTestWorld.Stream(
            "<< /Subtype /Form /BBox [0 0 1 1] >>", "/Im Do BI /W 1 /H 1 /IM true ID \u0080 EI"));

        // Act: draw the top level ten times
        var device = world.Run(drawTen("L1"), new PdfInterpreterOptions { MaxImages = 50 });

        // Assert: 50 images, half of them inline; the limit reported once with the image count; every run ended
        Assert.Equal(50, device.Images.Count);
        Assert.Equal(25, device.Images.Count(image => image.Stream is null));
        var issue = Assert.Single(device.Issues);
        Assert.Equal(PdfContentIssueKind.OperationLimitReached, issue.Kind);
        Assert.Contains("50 images", issue.Message, StringComparison.Ordinal);
        Assert.Equal(device.ContentBegun.Count, device.ContentEnded.Count);
    }

    /// <summary>
    ///     Proves that the shading limit stops a fan-out of forms that paint shadings, with one issue naming the limit.
    /// </summary>
    [Fact]
    public void PdfContentInterpreter_Run_ShadingFanOut_Stopped()
    {
        // Arrange: form L1 drawn ten times paints a shading ten times (100 shadings), and a shading limit of 20
        var world = new ContentTestWorld();
        world.AddResource("Shading", "Sh", ContentTestWorld.Dictionary("<< /ShadingType 2 /ColorSpace /DeviceGray /Coords [0 0 1 0] >>"));
        world.AddResource("XObject", "L1", ContentTestWorld.Stream(
            "<< /Subtype /Form /BBox [0 0 1 1] >>", string.Concat(Enumerable.Repeat("/Sh sh ", 10))));

        // Act: draw the form ten times
        var device = world.Run(string.Concat(Enumerable.Repeat("/L1 Do ", 10)), new PdfInterpreterOptions { MaxShadings = 20 });

        // Assert: 20 shadings; the limit reported once with the shading count
        Assert.Equal(20, device.Shadings.Count);
        var issue = Assert.Single(device.Issues);
        Assert.Equal(PdfContentIssueKind.OperationLimitReached, issue.Kind);
        Assert.Contains("20 shadings", issue.Message, StringComparison.Ordinal);
    }

    /// <summary>
    ///     Proves that the segments of every painted path and every clipping path, form bounding boxes included, count
    ///     against the path segment limit, and that a fan-out of forms painting long paths stops at it.
    /// </summary>
    [Fact]
    public void PdfContentInterpreter_Run_PathSegmentFanOut_Stopped()
    {
        // Arrange: a form, drawn ten times, that paints a path of 100 rectangles ten times (one segment each, 10,010
        // segments with the forms' bounding boxes), and a path segment limit of 1,000
        var world = new ContentTestWorld();
        var paint = string.Concat(Enumerable.Repeat("0 0 1 1 re ", 100)) + "f ";
        world.AddResource("XObject", "L1", ContentTestWorld.Stream(
            "<< /Subtype /Form /BBox [0 0 1 1] >>", string.Concat(Enumerable.Repeat(paint, 10))));

        // Act: draw the form ten times; separately, clip with two rectangles and paint one, with a limit of 2
        var fanOut = world.Run(string.Concat(Enumerable.Repeat("/L1 Do ", 10)), new PdfInterpreterOptions { MaxPathSegments = 1_000 });
        var clipped = world.Run("0 0 1 1 re 0 0 2 2 re W n 0 0 3 3 re f", new PdfInterpreterOptions { MaxPathSegments = 2 });

        // Assert: the fan-out stopped before the path that would exceed the limit, after the first form's bounding box
        // and 9 paths (901 segments), with one issue naming the limit; the clip used the whole limit, so the paint
        // stopped
        Assert.Equal(9, fanOut.Paths.Count);
        Assert.Single(fanOut.Clips);
        Assert.Equal(901, fanOut.Paths.Sum(path => path.Path.Segments.Count) + fanOut.Clips.Sum(clip => clip.Path.Segments.Count));
        var issue = Assert.Single(fanOut.Issues);
        Assert.Equal(PdfContentIssueKind.OperationLimitReached, issue.Kind);
        Assert.Contains("1000 path segments", issue.Message, StringComparison.Ordinal);
        Assert.Equal(fanOut.ContentBegun.Count, fanOut.ContentEnded.Count);
        Assert.Equal(2, Assert.Single(clipped.Clips).Path.Segments.Count);
        Assert.Empty(clipped.Paths);
        Assert.Equal([PdfContentIssueKind.OperationLimitReached], clipped.IssueKinds);
    }

    /// <summary>
    ///     Proves that the parser's issues in a form are reported once however often the form is drawn, and that the
    ///     issue limit stops reporting issues with one issue of its own while the run continues, the stop of the run
    ///     still being reported past it.
    /// </summary>
    [Fact]
    public void PdfContentInterpreter_Run_IssueFanOut_ReportedOnceAndLimited()
    {
        // Arrange: a form with two stray parentheses (parser issues) and an unknown operator, drawn 100 times
        var world = new ContentTestWorld();
        world.AddResource("XObject", "L1", ContentTestWorld.Stream("<< /Subtype /Form /BBox [0 0 1 1] >>", ") ) foo 0 0 m 1 1 l S"));
        var content = string.Concat(Enumerable.Repeat("/L1 Do ", 100));

        // Act: run with the default options, with an issue limit of 10, and with an issue limit of 0 and an operation
        // limit that stops the run
        var all = world.Run(content);
        var limited = world.Run(content, new PdfInterpreterOptions { MaxIssues = 10 });
        var stopped = world.Run(content, new PdfInterpreterOptions { MaxIssues = 0, MaxOperations = 50 });

        // Assert: the parser's two issues once, the unknown operator on each of the 100 runs
        Assert.Equal(2, all.IssueKinds.Count(kind => kind == PdfContentIssueKind.SyntaxError));
        Assert.Equal(100, all.IssueKinds.Count(kind => kind == PdfContentIssueKind.UnknownOperator));
        Assert.Equal(10_000, PdfInterpreterOptions.Default.MaxIssues);

        // Assert: ten issues, then the limit once; the run still painted all 100 paths
        Assert.Equal(11, limited.Issues.Count);
        Assert.Equal(PdfContentIssueKind.IssueLimitReached, limited.IssueKinds.Last());
        Assert.Contains("10 issues", limited.Issues[^1].Message, StringComparison.Ordinal);
        Assert.Equal(100, limited.Paths.Count);

        // Assert: with no issues allowed, the limit once and then the stop of the run
        Assert.Equal([PdfContentIssueKind.IssueLimitReached, PdfContentIssueKind.OperationLimitReached], stopped.IssueKinds);
    }

    /// <summary>
    ///     Proves that an inline image is counted against the image limit before its parameters are expanded, and that
    ///     its parameters are expanded once per operation in a run, their entries counted as work, and shared by every
    ///     paint of a fan-out of forms.
    /// </summary>
    [Fact]
    public void PdfContentInterpreter_Run_InlineImageFanOut_CountedFirstAndExpandedOnce()
    {
        // Arrange: a form, drawn ten times, that paints ten inline images of 103 parameters each (110 operations and
        // 1,030 parameter entries read once)
        var world = new ContentTestWorld();
        var entries = string.Concat(Enumerable.Range(0, 100).Select(index => $"/K{index} {index} "));
        world.AddResource("XObject", "L1", ContentTestWorld.Stream(
            "<< /Subtype /Form /BBox [0 0 1 1] >>", string.Concat(Enumerable.Repeat($"BI /W 1 /H 1 /IM true {entries}ID \u0080 EI ", 10))));
        var content = string.Concat(Enumerable.Repeat("/L1 Do ", 10));

        // Act: run with the defaults, with an image limit of 0 and room for the operations but not the expansion,
        // and with an operation limit one short of and equal to the work
        var device = world.Run(content);
        var noImages = world.Run(content, new PdfInterpreterOptions { MaxImages = 0, MaxOperations = 50 });
        var short1 = world.Run(content, new PdfInterpreterOptions { MaxOperations = 1_139 });
        var exact = world.Run(content, new PdfInterpreterOptions { MaxOperations = 1_140 });

        // Assert: 100 images sharing one expanded dictionary per operation (10), each with the full keys
        Assert.Equal(100, device.Images.Count);
        Assert.Equal(10, device.Images.Select(image => image.Dictionary).Distinct(ReferenceEqualityComparer.Instance).Count());
        Assert.All(device.Images, image => Assert.Equal(103, image.Dictionary.Count));
        Assert.NotNull(device.Images[0].Dictionary.Get("Width"));

        // Assert: the image limit stopped the run before any expansion work was counted
        Assert.Contains("0 images", Assert.Single(noImages.Issues).Message, StringComparison.Ordinal);

        // Assert: the expansion counts against the operation limit once per operation
        Assert.Equal([PdfContentIssueKind.OperationLimitReached], short1.IssueKinds);
        Assert.Empty(exact.Issues);
        Assert.Equal(100, exact.Images.Count);
    }

    /// <summary>
    ///     Proves that a dash array is read once per array in a run, its elements counted as work, and its pattern
    ///     shared by every execution, and that a dash array longer than the limit is skipped with an issue.
    /// </summary>
    [Fact]
    public void PdfContentInterpreter_Run_DashFanOut_ReadOnceCountedAndCapped()
    {
        // Arrange: a form, drawn ten times, that sets five dash arrays of 100 elements, stroking a line after each
        // (210 operations and 500 elements read once); and a dash array of 1,025 elements
        var world = new ContentTestWorld();
        var dash = $"[{string.Concat(Enumerable.Repeat("2 ", 100))}] 0 d 0 0 m 1 1 l S ";
        world.AddResource("XObject", "L1", ContentTestWorld.Stream("<< /Subtype /Form >>", string.Concat(Enumerable.Repeat(dash, 5))));
        var content = string.Concat(Enumerable.Repeat("/L1 Do ", 10));

        // Act: run with the defaults, with an operation limit one short of and equal to the work, and the long array
        var device = world.Run(content);
        var short1 = world.Run(content, new PdfInterpreterOptions { MaxOperations = 709 });
        var exact = world.Run(content, new PdfInterpreterOptions { MaxOperations = 710 });
        var tooLong = world.Run($"[{string.Concat(Enumerable.Repeat("1 ", PdfContentInterpreter.MaxDashLength + 1))}] 0 d 0 0 m 1 1 l S");

        // Assert: 50 paths, whose patterns are the five read, each of 100 lengths
        Assert.Equal(50, device.Paths.Count);
        Assert.Equal(5, device.Paths.Select(path => path.State.Dash).Distinct(ReferenceEqualityComparer.Instance).Count());
        Assert.All(device.Paths, path => Assert.Equal(100, path.State.Dash.Lengths.Count));

        // Assert: the elements count against the operation limit once per array
        Assert.Equal([PdfContentIssueKind.OperationLimitReached], short1.IssueKinds);
        Assert.Empty(exact.Issues);

        // Assert: the long array is skipped with an issue, and the line stays solid
        Assert.Contains("1025 elements", Assert.Single(tooLong.Issues, issue => issue.Kind == PdfContentIssueKind.OperandMismatch).Message, StringComparison.Ordinal);
        Assert.True(Assert.Single(tooLong.Paths).State.Dash.IsSolid);
    }

    /// <summary>
    ///     Proves that a graphics state parameter dictionary is read once per run, its dash pattern shared by every
    ///     application, and that a <c>/D</c> dash array longer than the limit is ignored with one issue.
    /// </summary>
    [Fact]
    public void PdfContentInterpreter_Run_ExtGStateFanOut_ReadOnceDashCapped()
    {
        // Arrange: a dictionary with a dash and a line width, and one with a long dash and another line width
        var world = new ContentTestWorld();
        world.AddResource("ExtGState", "G", ContentTestWorld.Dictionary("<< /D [[3 1] 0] /LW 2 >>"));
        world.AddResource("ExtGState", "Long", ContentTestWorld.Dictionary(
            $"<< /D [[{string.Concat(Enumerable.Repeat("1 ", PdfContentInterpreter.MaxDashLength + 1))}] 0] /LW 3 >>"));

        // Act: apply each, then both again, stroking after each step
        var device = world.Run("/G gs 0 0 m 1 1 l S /Long gs 0 0 m 1 1 l S /G gs /Long gs 0 0 m 1 1 l S");

        // Assert: the dash of /G stays through /Long, whose line width applies; one pattern instance throughout
        Assert.Equal([2.0, 3.0, 3.0], device.Paths.Select(path => path.State.LineWidth));
        Assert.Equal([3.0, 1.0], device.Paths[0].State.Dash.Lengths);
        Assert.Same(device.Paths[0].State.Dash, device.Paths[1].State.Dash);
        Assert.Same(device.Paths[0].State.Dash, device.Paths[2].State.Dash);

        // Assert: the long dash was reported once, when the dictionary was first read
        var issue = Assert.Single(device.Issues);
        Assert.Equal(PdfContentIssueKind.OperandMismatch, issue.Kind);
        Assert.Contains("1025 elements", issue.Message, StringComparison.Ordinal);
    }

    /// <summary>
    ///     Proves that out-of-range constant alphas of a graphics state parameter dictionary are clamped to 0 to 1 with
    ///     one issue each, and that in-range ones are untouched.
    /// </summary>
    [Fact]
    public void PdfContentInterpreter_Run_ExtGStateAlphaOutOfRange_ClampedWithIssue()
    {
        // Arrange: a dictionary with alphas above and below the range, and one with valid alphas
        var world = new ContentTestWorld();
        world.AddResource("ExtGState", "Wild", ContentTestWorld.Dictionary("<< /CA 2 /ca -1 >>"));
        world.AddResource("ExtGState", "Fine", ContentTestWorld.Dictionary("<< /CA 0 /ca 1 >>"));

        // Act: apply each twice, painting after each
        var device = world.Run("/Wild gs 0 0 m S /Wild gs 0 0 m S /Fine gs 0 0 m S");

        // Assert: the clamped values and the valid ones
        Assert.Equal([(1.0, 0.0), (1.0, 0.0), (0.0, 1.0)], device.Paths.Select(path => (path.State.StrokeAlpha, path.State.FillAlpha)));

        // Assert: one issue per entry, reported when the dictionary was first read
        Assert.Equal(2, device.Issues.Count);
        Assert.All(device.Issues, issue => Assert.Equal(PdfContentIssueKind.OperandMismatch, issue.Kind));
        Assert.Contains("/CA", device.Issues[0].Message, StringComparison.Ordinal);
        Assert.Contains("/ca", device.Issues[1].Message, StringComparison.Ordinal);
    }

    /// <summary>
    ///     Proves that the parsed content of every stream of a run is charged to the parsed content limit and the
    ///     decoded bytes to the decoded content limit, so that nested compressed forms and a decompression bomb beyond
    ///     them are skipped as unreadable, once each, and that a filter chain beyond its limit is unreadable.
    /// </summary>
    [Fact]
    public void PdfContentInterpreter_Run_ContentLimits_StreamsBeyondSkipped()
    {
        // Arrange: Flate forms N1, N2, N3, each drawing the next and holding 100 moves (about 405 value units each),
        // and a small form S; a Flate form B of 10,000 spaces; and a form C with a chain of 17 filters
        var world = new ContentTestWorld();
        var moves = string.Concat(Enumerable.Repeat("0 0 m ", 100));
        world.AddResource("XObject", "N3", Flate($"{moves}"));
        world.AddResource("XObject", "N2", Flate($"/N3 Do {moves}"));
        world.AddResource("XObject", "N1", Flate($"/N2 Do {moves}"));
        world.AddResource("XObject", "S", ContentTestWorld.Stream("<< /Subtype /Form >>", "0 0 m 1 1 l S"));
        world.AddResource("XObject", "B", Flate(new string(' ', 10_000)));
        world.AddResource("XObject", "C", new PdfStream(
            ContentTestWorld.Dictionary($"<< /Subtype /Form /Filter [{string.Concat(Enumerable.Repeat("/AHx ", 17))}] >>"),
            "3020>"u8.ToArray()));

        // Act: draw N1 twice and S with a parsed content limit of 1,000 units; B with a decoded content limit of 5,000
        // bytes; and C with the defaults
        var values = world.Run("/N1 Do /N1 Do /S Do", new PdfInterpreterOptions { MaxContentValues = 1_000 });
        var bytes = world.Run("/B Do /B Do", new PdfInterpreterOptions { MaxContentBytes = 5_000 });
        var chain = world.Run("/C Do");

        // Assert: N1 and N2 ran twice; N3 would exceed the limit, so it is skipped on each draw, and the spent limit
        // leaves S unreadable too
        Assert.Equal(2, values.ContentBegun.Count(begun => begun.Scope.ResourceName?.Value == "N2"));
        Assert.DoesNotContain(values.ContentBegun, begun => begun.Scope.ResourceName?.Value is "N3" or "S");
        var unreadable = values.Issues.Where(issue => issue.Kind == PdfContentIssueKind.UnreadableContent).ToList();
        Assert.Equal(3, unreadable.Count);
        Assert.Equal(unreadable[0].Message, unreadable[1].Message);
        Assert.Contains("MaxContentValues", unreadable[0].Message, StringComparison.Ordinal);
        Assert.Contains("MaxContentValues", unreadable[2].Message, StringComparison.Ordinal);

        // Assert: B exceeds the decoded content limit, reported on each draw, naming the limit
        var bomb = bytes.Issues.Where(issue => issue.Kind == PdfContentIssueKind.UnreadableContent).ToList();
        Assert.Equal(2, bomb.Count);
        Assert.Contains("MaxContentBytes", bomb[0].Message, StringComparison.Ordinal);

        // Assert: the long filter chain is unreadable
        Assert.Contains("17 filters", Assert.Single(chain.Issues).Message, StringComparison.Ordinal);
        Assert.Equal((67_108_864L, 8_388_608L), (PdfInterpreterOptions.Default.MaxContentBytes, PdfInterpreterOptions.Default.MaxContentValues));

        static PdfStream Flate(string content) =>
            new(ContentTestWorld.Dictionary("<< /Subtype /Form /Filter /FlateDecode >>"), TestEncoders.ZlibCompress(Encoding.Latin1.GetBytes(content)));
    }

    /// <summary>
    ///     Proves that a small Flate content stream that inflates past the default limit is skipped as unreadable,
    ///     naming <c>MaxContentBytes</c>, with no operation run.
    /// </summary>
    [Fact]
    public void PdfContentInterpreter_Run_HostileFlateContent_SkippedWithinDefaultLimit()
    {
        // Arrange: a form of 80 MiB of spaces, which compresses to about 80 KiB and exceeds the 64 MiB default
        var world = new ContentTestWorld();
        world.AddResource(
            "XObject",
            "Bomb",
            new PdfStream(
                ContentTestWorld.Dictionary("<< /Subtype /Form /Filter /FlateDecode >>"),
                TestEncoders.ZlibCompress(Encoding.Latin1.GetBytes(new string(' ', 80 * 1024 * 1024)))));

        // Act: draw the form with the default options
        var result = world.Run("/Bomb Do");

        // Assert: one unreadable-content issue naming the limit, and no content begun for the form
        var issue = Assert.Single(result.Issues);
        Assert.Equal(PdfContentIssueKind.UnreadableContent, issue.Kind);
        Assert.Contains("MaxContentBytes", issue.Message, StringComparison.Ordinal);
        Assert.DoesNotContain(result.ContentBegun, begun => begun.Scope.ResourceName?.Value == "Bomb");

        // Assert: the issue has the distinct decoded-size code and names the limit and the resource category, so a
        // caller never matches the message (GitHub issue 45, item 2a)
        Assert.Equal(PdfErrorCodes.LimitDecodedSize, issue.Code);
        Assert.Equal(nameof(PdfInterpreterOptions.MaxContentBytes), issue.LimitName);
        Assert.Equal(PdfInterpreterOptions.Default.MaxContentBytes, issue.LimitValue);
        Assert.Equal("XObject", issue.ResourceCategory);
        Assert.Equal(PdfIssueSeverity.Error, issue.Severity);
    }

    /// <summary>
    ///     Proves that content that is unreadable for a reason other than a spent limit keeps the generic unreadable
    ///     code with no limit name, and that a spent parsed-value budget has its own budget code and limit name.
    /// </summary>
    [Fact]
    public void PdfContentInterpreter_Run_UnreadableContent_CodeSaysWhetherALimitWasSpent()
    {
        // Arrange: a form with a filter PdfKit does not know, and a form whose parsed values exceed a small budget
        var world = new ContentTestWorld();
        world.AddResource("XObject", "Unknown", new PdfStream(ContentTestWorld.Dictionary("<< /Subtype /Form /Filter /NoSuchDecode >>"), "abc"u8.ToArray()));
        world.AddResource("XObject", "Many", ContentTestWorld.Stream("<< /Subtype /Form >>", string.Concat(Enumerable.Repeat("0 0 m ", 100))));

        // Act
        var unknown = world.Run("/Unknown Do");
        var many = world.Run("/Many Do", new PdfInterpreterOptions { MaxContentValues = 100 });

        // Assert: no limit for the unknown filter; the value budget for the other
        var unknownIssue = Assert.Single(unknown.Issues);
        Assert.Equal(PdfErrorCodes.ContentUnreadable, unknownIssue.Code);
        Assert.Null(unknownIssue.LimitName);
        var manyIssue = Assert.Single(many.Issues);
        Assert.Equal(PdfErrorCodes.LimitExceeded, manyIssue.Code);
        Assert.Equal(nameof(PdfInterpreterOptions.MaxContentValues), manyIssue.LimitName);
    }

    /// <summary>
    ///     Proves that a font stream shared by several fonts is decoded once per interpreter, that the font streams a
    ///     run decodes are charged to its font limit, that a font whose stream exceeds what is left is loaded without
    ///     it and reported naming the limit, and that such a font is loaded again in the next run.
    /// </summary>
    [Fact]
    public void PdfContentInterpreter_Run_FontLimits_SharedStreamsReadOnce()
    {
        // Arrange: fonts S1 to S3 sharing one Flate ToUnicode CMap that maps A to X and decodes to 100,000 bytes, and
        // fonts D1 to D3 with a copy each; a font limit of 150,000 bytes
        var world = new ContentTestWorld();
        var cmap = Encoding.Latin1.GetBytes(
            "/CIDInit /ProcSet findresource begin 12 dict begin begincmap 1 begincodespacerange <00> <FF> " +
            "endcodespacerange 1 beginbfchar <41> <0058> endbfchar endcmap end end".PadRight(100_000));
        var shared = world.Add(new PdfStream(ContentTestWorld.Dictionary("<< /Filter /FlateDecode >>"), TestEncoders.ZlibCompress(cmap)));
        for (var index = 1; index <= 3; index++)
        {
            var sharing = ContentTestWorld.TestFont();
            sharing["ToUnicode"] = shared;
            world.AddResource("Font", $"S{index}", sharing);
            var copy = ContentTestWorld.TestFont();
            copy["ToUnicode"] = world.Add(new PdfStream(ContentTestWorld.Dictionary("<< /Filter /FlateDecode >>"), TestEncoders.ZlibCompress(cmap)));
            world.AddResource("Font", $"D{index}", copy);
        }

        var options = new PdfInterpreterOptions { MaxFontBytes = 150_000 };
        var sharingDevice = new RecordingContentDevice();
        var copiesDevice = new RecordingContentDevice();
        var copies = new PdfContentInterpreter(copiesDevice, options);
        var showCopies = PdfContentParser.Parse("BT /D1 1 Tf (A) Tj /D2 1 Tf (A) Tj /D3 1 Tf (A) Tj ET"u8.ToArray());

        // Act: show A with each sharing font; show A with each copy twice in one run, then in a second run
        new PdfContentInterpreter(sharingDevice, options).Run(PdfContentParser.Parse("BT /S1 1 Tf (A) Tj /S2 1 Tf (A) Tj /S3 1 Tf (A) Tj ET"u8.ToArray()), world.Resources, world.Resolver, PdfMatrix.Identity, TestContext.Current.CancellationToken);
        copies.Run([.. showCopies, .. showCopies], world.Resources, world.Resolver, PdfMatrix.Identity, TestContext.Current.CancellationToken);
        var firstText = copiesDevice.Text;
        var firstLimitIssues = copiesDevice.Issues.Count(issue => issue.Message.Contains("MaxFontBytes", StringComparison.Ordinal));
        copiesDevice.Glyphs.Clear();
        copiesDevice.Issues.Clear();
        copies.Run(showCopies, world.Resources, world.Resolver, PdfMatrix.Identity, TestContext.Current.CancellationToken);

        // Assert: the shared CMap was decoded once, so every sharing font maps A to X within the limit
        Assert.Equal("XXX", sharingDevice.Text);
        Assert.Empty(sharingDevice.Issues);

        // Assert: in the first run only D1's copy fits; D2 and D3 fall back to their encoding and are reported once
        // each, naming the limit
        Assert.Equal("XAA" + "XAA", firstText);
        Assert.Equal(2, firstLimitIssues);

        // Assert: in the second run D1 is kept, D2 loads again within the new limit, and D3 again does not fit
        Assert.Equal("XXA", copiesDevice.Text);
        Assert.Single(copiesDevice.Issues, issue => issue.Message.Contains("MaxFontBytes", StringComparison.Ordinal));
        Assert.Equal(268_435_456L, PdfInterpreterOptions.Default.MaxFontBytes);
    }

    /// <summary>
    ///     Proves that an operation whose name operand is longer than the name limit is skipped with an issue, and that
    ///     a name at the limit is used.
    /// </summary>
    [Fact]
    public void PdfContentInterpreter_Run_LongNameOperand_Skipped()
    {
        // Arrange: a world without resources
        var world = new ContentTestWorld();

        // Act: draw an XObject named by 256 characters and one named by 255
        var device = world.Run($"/{new string('A', PdfContentInterpreter.MaxNameLength + 1)} Do /{new string('B', PdfContentInterpreter.MaxNameLength)} Do");

        // Assert: the long name is skipped as an operand mismatch, without the name in the message; the other is
        // looked up and reported missing
        Assert.Equal([PdfContentIssueKind.OperandMismatch, PdfContentIssueKind.MissingResource], device.IssueKinds);
        Assert.DoesNotContain("AAAA", device.Issues[0].Message, StringComparison.Ordinal);
    }

    /// <summary>
    ///     A device that asks the run to stop after a number of glyphs.
    /// </summary>
    /// <param name="glyphs">The number of glyphs after which to stop.</param>
    private sealed class StoppingDevice(int glyphs) : PdfContentDevice
    {
        /// <summary>
        ///     Gets the number of glyphs received.
        /// </summary>
        public int Glyphs { get; private set; }

        /// <summary>
        ///     Gets the number of content runs begun.
        /// </summary>
        public int Begun { get; private set; }

        /// <summary>
        ///     Gets the number of content runs ended.
        /// </summary>
        public int Ended { get; private set; }

        /// <summary>
        ///     Gets the number of issues received.
        /// </summary>
        public int Issues { get; private set; }

        /// <inheritdoc />
        public override void BeginContent(in PdfContentScopeEvent e) => Begun++;

        /// <inheritdoc />
        public override void EndContent(in PdfContentScopeEvent e) => Ended++;

        /// <inheritdoc />
        public override void ReportIssue(PdfContentIssue issue) => Issues++;

        /// <inheritdoc />
        public override void ShowGlyph(in PdfGlyphEvent e)
        {
            if (++Glyphs == glyphs)
            {
                RequestStop();
            }
        }
    }

    /// <summary>
    ///     Proves that a device that asks to stop ends the run before the next glyph or operation, with every content
    ///     run ended and no issue, and that the next run starts afresh.
    /// </summary>
    [Fact]
    public void PdfContentInterpreter_Run_DeviceRequestsStop_RunEnds()
    {
        // Arrange: a form, drawn ten times, that shows ten glyphs, and a device that stops after 15 glyphs
        var world = WorldWithFont();
        world.AddResource("XObject", "L1", ContentTestWorld.Stream("<< /Subtype /Form >>", "BT /F1 1 Tf (AAAAAAAAAA) Tj ET"));
        var operations = PdfContentParser.Parse(Encoding.Latin1.GetBytes(string.Concat(Enumerable.Repeat("/L1 Do ", 10))));
        var device = new StoppingDevice(15);
        var interpreter = new PdfContentInterpreter(device);

        // Act: run twice
        interpreter.Run(operations, world.Resources, world.Resolver, PdfMatrix.Identity, TestContext.Current.CancellationToken);
        var first = (device.Glyphs, device.Begun, device.Ended, device.Issues);
        interpreter.Run(operations, world.Resources, world.Resolver, PdfMatrix.Identity, TestContext.Current.CancellationToken);

        // Assert: the first run stopped at 15 glyphs within the second form, ending the page and both forms, without
        // an issue; the second run started afresh and, the device not asking again, showed all 100 glyphs
        Assert.Equal((15, 3, 3, 0), first);
        Assert.Equal(115, device.Glyphs);
    }

    /// <summary>
    ///     Proves that an image XObject and an inline image are reported with their dictionaries, still-encoded data,
    ///     and placement, and that unusable XObjects are reported.
    /// </summary>
    [Fact]
    public void PdfContentInterpreter_Run_Images_XObjectAndInline()
    {
        // Arrange: an image mask XObject, a PostScript XObject, a number, and an XObject of unknown subtype
        var world = new ContentTestWorld();
        var image = ContentTestWorld.Stream("<< /Type /XObject /Subtype /Image /Width 1 /Height 1 /ImageMask true >>", "\u0080");
        var reference = world.AddResource("XObject", "Im1", image);
        world.AddResource("XObject", "PS1", ContentTestWorld.Stream("<< /Subtype /PS >>", "0 0 m"));
        world.AddResource("XObject", "Num", new PdfInteger(1));
        world.AddResource("XObject", "Odd", ContentTestWorld.Stream("<< /Subtype /Foo >>", string.Empty));

        // Act: draw the image and an inline image in a 100 by 50 box at (10, 20), then the unusable XObjects
        var device = world.Run("100 0 0 50 10 20 cm /Im1 Do BI /W 2 /H 1 /CS /G /BPC 8 /F /AHx ID 00FF>\nEI /PS1 Do /Num Do /Odd Do");

        // Assert: the XObject with its stream, name, identifier, data, and placement
        var xobject = device.Images[0];
        Assert.Same(image, xobject.Stream);
        Assert.Null(xobject.Operation);
        Assert.Equal(("Im1", reference.Id, true), (xobject.ResourceName?.Value, xobject.ObjectId, xobject.IsImageMask));
        Assert.Equal([0x80], xobject.EncodedData.ToArray());
        Assert.Equal(new PdfMatrix(100, 0, 0, 50, 10, 20), xobject.Placement);
        Assert.Equal(new PdfPoint(10.0, 20.0), xobject.Quad.BottomLeft);
        Assert.Equal(new PdfPoint(110.0, 70.0), xobject.Quad.TopRight);
        Assert.Equal(new PdfRectangle(10, 20, 110, 70), xobject.Bounds);
        Assert.Equal(1, xobject.Location.OperationIndex);

        // Assert: the inline image with its expanded parameters and still-encoded data
        var inline = device.Images[1];
        Assert.Null(inline.Stream);
        Assert.NotNull(inline.Operation);
        Assert.Equal(new PdfName("DeviceGray"), inline.Dictionary["ColorSpace"]);
        Assert.Equal(new PdfName("ASCIIHexDecode"), inline.Dictionary["Filter"]);
        Assert.Equal("00FF>"u8.ToArray(), inline.EncodedData.ToArray());
        Assert.False(inline.IsImageMask);
        Assert.Null(inline.ResourceName);

        // Assert: the PostScript XObject is ignored silently; the others are reported
        Assert.Equal(2, device.Images.Count);
        Assert.Equal([PdfContentIssueKind.MissingResource, PdfContentIssueKind.MissingResource], device.IssueKinds);
    }

    /// <summary>
    ///     Proves that the dictionary of an inline image event has every abbreviated key, color space name, and filter
    ///     name expanded — also inside arrays — while the operation keeps the parameters as written and unabbreviated
    ///     keys are untouched.
    /// </summary>
    [Fact]
    public void PdfContentInterpreter_Run_InlineImage_EventDictionaryFullKeysAndNames()
    {
        // Arrange: an inline image written with every abbreviated key of ISO 32000-2 Table 91, an Indexed color space
        // with an abbreviated base, a filter array, and /Intent, which has no abbreviation
        var world = new ContentTestWorld();
        var content =
            "BI /W 2 /H 1 /BPC 8 /CS [/I /RGB 1 <FF000000FF00>] /F [/AHx /Fl] /D [0 1] /DP [null << /Predictor 1 >>] " +
            "/IM false /I true /L 5 /Intent /Perceptual ID 00FF> EI";

        // Act: run it
        var device = world.Run(content);

        // Assert: one image event whose dictionary holds the full keys only
        var image = Assert.Single(device.Images);
        Assert.Equal(
            ["BitsPerComponent", "ColorSpace", "Decode", "DecodeParms", "Filter", "Height", "ImageMask", "Intent", "Interpolate", "Length", "Width"],
            image.Dictionary.Keys.Select(key => key.Value).Order(StringComparer.Ordinal));

        // Assert: the values, with the names in the arrays expanded and everything else as written
        Assert.Equal(2, Assert.IsType<PdfInteger>(image.Dictionary["Width"]).Value);
        Assert.Equal(1, Assert.IsType<PdfInteger>(image.Dictionary["Height"]).Value);
        Assert.Equal(8, Assert.IsType<PdfInteger>(image.Dictionary["BitsPerComponent"]).Value);
        var colorSpace = Assert.IsType<PdfArray>(image.Dictionary["ColorSpace"]);
        Assert.Equal(["Indexed", "DeviceRGB"], colorSpace.Take(2).Select(item => Assert.IsType<PdfName>(item).Value));
        Assert.Equal(["ASCIIHexDecode", "FlateDecode"], Assert.IsType<PdfArray>(image.Dictionary["Filter"]).Select(item => Assert.IsType<PdfName>(item).Value));
        Assert.Equal(2, Assert.IsType<PdfArray>(image.Dictionary["Decode"]).Count);
        Assert.IsType<PdfDictionary>(Assert.IsType<PdfArray>(image.Dictionary["DecodeParms"])[1]);
        Assert.False(Assert.IsType<PdfBoolean>(image.Dictionary["ImageMask"]).Value);
        Assert.True(Assert.IsType<PdfBoolean>(image.Dictionary["Interpolate"]).Value);
        Assert.Equal("Perceptual", Assert.IsType<PdfName>(image.Dictionary["Intent"]).Value);

        // Assert: the operation still has the parameters as written
        Assert.True(image.Operation!.InlineImageParameters!.ContainsKey("BPC"));
        Assert.False(image.Operation.InlineImageParameters.ContainsKey("BitsPerComponent"));
        Assert.Empty(device.Issues);
    }

    /// <summary>
    ///     Proves that every abbreviated inline image filter and color space name of ISO 32000-2 Table 92 is expanded in
    ///     the event dictionary.
    /// </summary>
    /// <param name="key">The key whose value is abbreviated.</param>
    /// <param name="abbreviation">The abbreviated name.</param>
    /// <param name="full">The full name.</param>
    [Theory]
    [InlineData("CS", "G", "DeviceGray")]
    [InlineData("CS", "RGB", "DeviceRGB")]
    [InlineData("CS", "CMYK", "DeviceCMYK")]
    [InlineData("CS", "I", "Indexed")]
    [InlineData("F", "AHx", "ASCIIHexDecode")]
    [InlineData("F", "A85", "ASCII85Decode")]
    [InlineData("F", "LZW", "LZWDecode")]
    [InlineData("F", "Fl", "FlateDecode")]
    [InlineData("F", "RL", "RunLengthDecode")]
    [InlineData("F", "CCF", "CCITTFaxDecode")]
    [InlineData("F", "DCT", "DCTDecode")]
    public void PdfContentInterpreter_Run_InlineImage_NameAbbreviationsExpanded(string key, string abbreviation, string full)
    {
        // Arrange: an inline image with the abbreviation alone and as the first element of an array, with a declared
        // length so that the data ends regardless of the filter
        var world = new ContentTestWorld();
        var content = $"BI /W 1 /H 1 /BPC 8 /L 1 /{key} /{abbreviation} ID x\nEI BI /W 1 /H 1 /BPC 8 /L 1 /{key} [/{abbreviation}] ID x\nEI";

        // Act: run it
        var device = world.Run(content);

        // Assert: both events hold the full name, the second inside its array
        Assert.Equal(2, device.Images.Count);
        var fullKey = key == "CS" ? "ColorSpace" : "Filter";
        Assert.Equal(full, Assert.IsType<PdfName>(device.Images[0].Dictionary[fullKey]).Value);
        Assert.Equal(full, Assert.IsType<PdfName>(Assert.Single(Assert.IsType<PdfArray>(device.Images[1].Dictionary[fullKey]))).Value);
    }

    /// <summary>
    ///     Proves that <c>sh</c> reports the shading as the resources define it, and a missing one as an issue.
    /// </summary>
    [Fact]
    public void PdfContentInterpreter_Run_Shading_ReportedWithResource()
    {
        // Arrange: an axial shading resource
        var world = new ContentTestWorld();
        var shading = ContentTestWorld.Dictionary("<< /ShadingType 2 /ColorSpace /DeviceRGB /Coords [0 0 1 0] >>");
        world.AddResource("Shading", "Sh1", shading);

        // Act: paint it and a missing one
        var device = world.Run("/Sh1 sh /Sh9 sh");

        // Assert: the shading event and the issue
        var painted = Assert.Single(device.Shadings);
        Assert.Same(shading, painted.Shading);
        Assert.Equal("Sh1", painted.ResourceName.Value);
        Assert.Equal([PdfContentIssueKind.MissingResource], device.IssueKinds);
    }

    /// <summary>
    ///     Creates a Type 3 font with glyphs <c>a</c> (code 97, 500 wide) and <c>b</c> (code 98, 600 wide), whose
    ///     glyph procedures are given, with font matrix [0.001 0 0 0.001 0 0] and bounding box [0 0 500 500].
    /// </summary>
    /// <param name="world">The world that stores the procedures.</param>
    /// <param name="procedureA">The content of glyph <c>a</c>.</param>
    /// <param name="procedureB">The content of glyph <c>b</c>.</param>
    /// <returns>The font dictionary.</returns>
    private static PdfDictionary Type3Font(ContentTestWorld world, string procedureA, string procedureB)
    {
        var a = world.Add(ContentTestWorld.Stream("<< >>", procedureA));
        var b = world.Add(ContentTestWorld.Stream("<< >>", procedureB));
        return ContentTestWorld.Dictionary(
            "<< /Type /Font /Subtype /Type3 /FontMatrix [0.001 0 0 0.001 0 0] /FontBBox [0 0 500 500] " +
            $"/CharProcs << /a {a.Id.Number} 0 R /b {b.Id.Number} 0 R >> /Encoding << /Type /Encoding /Differences [97 /a /b] >> " +
            "/FirstChar 97 /LastChar 98 /Widths [500 600] >>");
    }

    /// <summary>
    ///     Proves that a Type 3 glyph is reported, then its procedure runs with CTM = font matrix × text rendering
    ///     matrix in its own scope.
    /// </summary>
    [Fact]
    public void PdfContentInterpreter_Run_Type3Glyph_ProcedureRunWithFontMatrix()
    {
        // Arrange: a Type 3 font whose glyph a fills a 500 by 500 square
        var world = new ContentTestWorld();
        world.AddResource("Font", "T3", Type3Font(world, "500 0 d0 0 0 500 500 re f", "600 0 d0"));

        // Act: show a at (100, 100) in 10 point, then b
        var device = world.Run("BT /T3 10 Tf 100 100 Td (ab) Tj ET");

        // Assert: the glyph event, then the procedure's scope and its square, 5 by 5 at (100, 100)
        Assert.Equal(["begin Operations", "glyph 97", "begin Type3Glyph", "path f", "end Type3Glyph", "glyph 98", "begin Type3Glyph", "end Type3Glyph", "end Operations"], device.Log);
        var glyph = device.Glyphs[0];
        Assert.True(glyph.IsType3);
        Assert.Equal(("a", 0.5), (glyph.GlyphName, glyph.Width));
        Assert.Equal(100.0, glyph.Bounds.Bottom, Precision);
        Assert.Equal(105.0, glyph.Bounds.Top, Precision);
        Assert.Equal(105.0, device.Glyphs[1].Origin.X, Precision);
        var scope = device.ContentBegun[1].Scope;
        Assert.Equal((PdfContentScopeKind.Type3Glyph, "a", 3), (scope.Kind, scope.ResourceName?.Value, scope.InvokingOperationIndex));
        Assert.Same(glyph.Font, scope.Font);
        Assert.Equal(0.01, device.ContentBegun[1].Matrix.A, Precision);
        Assert.Equal(new PdfRectangle(0, 0, 500, 500), device.ContentBegun[1].BoundingBox);
        var points = Points(device.Paths[0].Path);
        AssertPoint(100, 100, points[0]);
        AssertPoint(105, 105, points[2]);
        Assert.Empty(device.Issues);
    }

    /// <summary>
    ///     Proves that a Type 3 glyph procedure that shows itself is not run again, and that nesting beyond the limit
    ///     is refused.
    /// </summary>
    [Fact]
    public void PdfContentInterpreter_Run_Type3Recursion_CycleAndDepthBounded()
    {
        // Arrange: glyph a shows a again (a cycle); glyph b shows a (one level of nesting)
        var world = new ContentTestWorld();
        var fontResources = new PdfDictionary();
        var font = Type3Font(world, "0 0 d0 BT /T3 1 Tf (a) Tj ET", "0 0 d0 BT /T3 1 Tf (a) Tj ET");
        font[PdfNames.Resources] = fontResources;
        var reference = world.AddResource("Font", "T3", font);
        fontResources["Font"] = new PdfDictionary { ["T3"] = reference };

        // Act: show a; show b with a nesting limit of 1
        var cycle = world.Run("BT /T3 10 Tf (a) Tj ET");
        var deep = world.Run("BT /T3 10 Tf (b) Tj ET", new PdfInterpreterOptions { MaxType3Depth = 1 });

        // Assert: the inner a is shown but its procedure does not run again
        Assert.Equal(2, cycle.Glyphs.Count);
        Assert.Equal([PdfContentIssueKind.RecursiveForm], cycle.IssueKinds);
        Assert.Equal(PdfContentScopeKind.Type3Glyph, cycle.Issues[0].Location?.Scope.Kind);

        // Assert: b's procedure runs, and the a it shows is not interpreted
        Assert.Equal(2, deep.Glyphs.Count);
        Assert.Equal([PdfContentIssueKind.RecursionDepthExceeded], deep.IssueKinds);
        Assert.Equal((nameof(PdfInterpreterOptions.MaxType3Depth), 1L), Limit(deep.Issues[0]));
    }

    /// <summary>
    ///     Proves that Type 3 glyph procedures are not run when the options turn them off or the glyph paints nothing,
    ///     that a code without a procedure is reported, and that <c>d0</c> outside a glyph procedure is reported.
    /// </summary>
    [Fact]
    public void PdfContentInterpreter_Run_Type3Options_ProceduresSkipped()
    {
        // Arrange: the Type 3 font
        var world = new ContentTestWorld();
        world.AddResource("Font", "T3", Type3Font(world, "0 0 m S", "0 0 m S"));

        // Act: with interpretation off; invisible; a code without a glyph; d0 on the page
        var off = world.Run("BT /T3 10 Tf (a) Tj ET", new PdfInterpreterOptions { InterpretType3Glyphs = false });
        var invisible = world.Run("BT /T3 10 Tf 3 Tr (a) Tj 7 Tr (b) Tj ET");
        var missing = world.Run("BT /T3 10 Tf (c) Tj ET 0 0 d0");

        // Assert: glyphs reported without procedures; the missing glyph and d0 reported
        Assert.Single(off.Glyphs);
        Assert.Single(off.ContentBegun);
        Assert.Equal(2, invisible.Glyphs.Count);
        Assert.Empty(invisible.Paths);
        Assert.Single(missing.Glyphs);
        Assert.Equal([PdfContentIssueKind.FontError, PdfContentIssueKind.OperatorOutOfContext], missing.IssueKinds);
    }

    /// <summary>
    ///     Proves that the parser's issues are reported with their location, and that a form whose content cannot be
    ///     decoded is reported and skipped.
    /// </summary>
    [Fact]
    public void PdfContentInterpreter_Run_ContentDefects_ReportedWithLocation()
    {
        // Arrange: content with a stray parenthesis, and a form with an unknown filter
        var world = new ContentTestWorld();
        world.AddResource("XObject", "Bad", ContentTestWorld.Stream("<< /Subtype /Form /BBox [0 0 1 1] /Filter /NoSuchFilter >>", "xx"));
        var form = ContentTestWorld.Stream("<< /Subtype /Form /BBox [0 0 1 1] >>", "q ) Q");
        world.AddResource("XObject", "Fm", form);

        // Act: run the page, which draws both forms
        var device = world.Run("/Bad Do /Fm Do");

        // Assert: the unreadable form is skipped; the form's syntax error is located in the form
        Assert.Equal([PdfContentIssueKind.UnreadableContent, PdfContentIssueKind.SyntaxError], device.IssueKinds);
        Assert.Equal(0, device.Issues[0].Location?.OperationIndex);
        Assert.Equal(PdfContentScopeKind.Form, device.Issues[1].Location?.Scope.Kind);
        Assert.Equal(device.Issues[1].OperationIndex, device.Issues[1].Location?.OperationIndex);
        Assert.Equal(["Fm"], device.ContentBegun.Skip(1).Select(begun => begun.Scope.ResourceName?.Value));
    }

    /// <summary>
    ///     Proves that a page whose <c>/Contents</c> lists a dangling reference and a non-stream entry runs the content
    ///     of its streams and reports one unreadable-content issue per bad entry, which extraction maps to an
    ///     unreadable stream.
    /// </summary>
    [Fact]
    public void PdfContentInterpreter_Run_DanglingContents_ReportsUnreadableContent()
    {
        // Arrange: a page with a stream, a dangling reference, and a dictionary in /Contents
        var data = new PdfTestFileBuilder()
            .Object(1, "<< /Type /Catalog /Pages 2 0 R >>")
            .Object(2, "<< /Type /Pages /Kids [3 0 R] /Count 1 >>")
            .Object(3, "<< /Type /Page /Parent 2 0 R /Contents [5 0 R 9 0 R 6 0 R] >>")
            .Stream(5, string.Empty, Encoding.ASCII.GetBytes("0 0 m 1 1 l S"))
            .Object(6, "<< /Not /AStream >>")
            .ClassicXref("/Root 1 0 R")
            .Build();
        using var document = PdfDocument.Open(data);
        var device = new RecordingContentDevice();

        // Act: run the page
        new PdfContentInterpreter(device).Run(document.Pages[0], cancellationToken: TestContext.Current.CancellationToken);

        // Assert: the stream's path is drawn; each bad entry is reported before the content, without an operation
        Assert.Single(device.Paths);
        Assert.Equal([PdfContentIssueKind.UnreadableContent, PdfContentIssueKind.UnreadableContent], device.IssueKinds);
        Assert.All(device.Issues, issue => Assert.Equal(-1, issue.OperationIndex));
        Assert.Contains("missing object", device.Issues[0].Message, StringComparison.Ordinal);
        Assert.Contains("not a stream", device.Issues[1].Message, StringComparison.Ordinal);
        var mapped = ExtractionIssueMapper.FromContent(device.Issues[0], 0);
        Assert.Equal(PdfIssueKind.UnreadableStream, mapped!.Kind);
        Assert.Equal(0, mapped.PageIndex);
    }

    /// <summary>
    ///     Proves that a page runs in its own scope with its crop box, object identifier, and operation indexes into
    ///     <see cref="PdfPage.GetContentOperations(long?)"/>, under an initial transformation.
    /// </summary>
    [Fact]
    public void PdfContentInterpreter_Run_Page_PageScopeAndInitialTransform()
    {
        // Arrange: a document with a page that fills a rectangle
        using var document = PdfDocument.Create();
        var page = document.AddPage(new PdfRectangle(0, 0, 200, 100));
        page.BeginContent().Rectangle(10, 10, 20, 20).Fill().Finish();
        var device = new RecordingContentDevice();

        // Act: run the page scaled by 2
        new PdfContentInterpreter(device).Run(page, PdfMatrix.Scaling(2, 2), TestContext.Current.CancellationToken);

        // Assert: the page scope and the scaled rectangle
        var begun = device.ContentBegun[0];
        Assert.Equal(PdfContentScopeKind.Page, begun.Scope.Kind);
        Assert.Same(page, begun.Scope.Page);
        Assert.Equal(page.ObjectId, begun.Scope.ObjectId);
        Assert.Equal(page.CropBox, begun.BoundingBox);
        Assert.Equal(PdfMatrix.Scaling(2, 2), begun.Matrix);
        Assert.Equal([(20.0, 20.0), (60.0, 20.0), (60.0, 60.0), (20.0, 60.0)], Points(device.Paths[0].Path));
        Assert.Equal("re", page.GetContentOperations()[device.Paths[0].Location.OperationIndex - 1].Operator);
        Assert.Empty(device.Issues);
    }

    /// <summary>
    ///     Proves that a form XObject can be run on its own as the root scope, with its matrix and bounding box clip.
    /// </summary>
    [Fact]
    public void PdfContentInterpreter_RunForm_FormOnItsOwn_RootScope()
    {
        // Arrange: a form with a matrix and a bounding box
        var world = new ContentTestWorld();
        var form = ContentTestWorld.Stream("<< /Subtype /Form /BBox [0 0 10 10] /Matrix [1 0 0 1 5 5] >>", "0 0 m 1 1 l S");
        var device = new RecordingContentDevice();

        // Act: run it with an initial translation
        new PdfContentInterpreter(device).RunForm(form, world.Resolver, PdfMatrix.Translation(100, 0), cancellationToken: TestContext.Current.CancellationToken);

        // Assert: the form is the root, clipped, and its path transformed by both matrices
        Assert.Equal(["begin Form", "clip FormBoundingBox", "path s", "end Form"], device.Log);
        Assert.Null(device.ContentBegun[0].Scope.Parent);
        Assert.Same(form, device.ContentBegun[0].Scope.Stream);
        Assert.Equal([(105.0, 5.0), (106.0, 6.0)], Points(device.Paths[0].Path));
        Assert.Equal([2], device.Paths[0].Location.GetPath());
    }

    /// <summary>
    ///     Proves that a token that is already cancelled stops every run method before any event is delivered, leaves the
    ///     interpreter idle, and that the same interpreter then runs normally with a token that is not cancelled.
    /// </summary>
    [Fact]
    public void PdfContentInterpreter_Run_PreCancelledToken_ThrowsBeforeAnyEvent()
    {
        // Arrange: a world with the test font, content that shows a glyph, a form, and a cancelled token
        var world = WorldWithFont();
        var form = ContentTestWorld.Stream("<< /Subtype /Form /BBox [0 0 1 1] >>", "0 0 m S");
        var operations = PdfContentParser.Parse("BT /F1 10 Tf (A) Tj ET"u8.ToArray());
        var device = new RecordingContentDevice();
        var interpreter = new PdfContentInterpreter(device);
        using var source = new CancellationTokenSource();
        source.Cancel();

        // Act / Assert: each run method throws the cancellation, without a single event
        Assert.Throws<OperationCanceledException>(() => interpreter.Run(operations, world.Resources, world.Resolver, PdfMatrix.Identity, source.Token));
        Assert.Throws<OperationCanceledException>(() => interpreter.RunForm(form, world.Resolver, PdfMatrix.Identity, cancellationToken: source.Token));
        Assert.Empty(device.Log);

        // Act: run again with a token that is not cancelled
        interpreter.Run(operations, world.Resources, world.Resolver, PdfMatrix.Identity, CancellationToken.None);

        // Assert: the interpreter was left idle and runs the content
        Assert.Equal("A", device.Text);
    }

    /// <summary>
    ///     Proves that a token cancelled by the device while a page's content runs raises the end of the content scope
    ///     before the exception leaves the run (the repro of the issue: 20,000 rectangles, cancelled after 100 paths).
    /// </summary>
    [Fact]
    public void PdfContentInterpreter_Run_CancelledAfterPaths_EndsContentScope()
    {
        // Arrange: content of 20,000 filled rectangles, and a device that cancels at the 100th path
        var world = new ContentTestWorld();
        var operations = PdfContentParser.Parse(Encoding.Latin1.GetBytes(string.Concat(Enumerable.Repeat("0 0 1 1 re f ", 20_000))));
        using var source = new CancellationTokenSource();
        var device = new ScopeTrackingDevice(source, 100);
        var interpreter = new PdfContentInterpreter(device);

        // Act: run the operations with the token
        Assert.Throws<OperationCanceledException>(() => interpreter.Run(operations, world.Resources, world.Resolver, PdfMatrix.Identity, source.Token));

        // Assert: the run stopped within the polling interval, and the one scope that began also ended
        Assert.InRange(device.Paths, 100, 100 + PdfContentInterpreter.CancellationCheckInterval);
        Assert.Equal(["begin Operations", "end Operations"], device.Scopes);
    }

    /// <summary>
    ///     Proves that a token cancelled inside forms nested in a page ends every open scope, innermost first, closes
    ///     the marked content and saved states each left open, and that the same interpreter runs again afterwards.
    /// </summary>
    [Fact]
    public void PdfContentInterpreter_Run_CancelledInsideNestedForms_EndsEveryScopeInnermostFirst()
    {
        // Arrange: a page that saves state, opens marked content, and draws form 1, which does the same and draws
        // form 2, which draws 20,000 rectangles; a device that cancels at the 100th path
        var world = new ContentTestWorld();
        world.AddResource("XObject", "Fm2", ContentTestWorld.Stream("<< /Subtype /Form /BBox [0 0 1 1] >>", string.Concat(Enumerable.Repeat("0 0 1 1 re f ", 20_000))));
        world.AddResource("XObject", "Fm1", ContentTestWorld.Stream("<< /Subtype /Form /BBox [0 0 1 1] >>", "q /Inner BMC /Fm2 Do"));
        var operations = PdfContentParser.Parse("q /Outer BMC /Fm1 Do"u8.ToArray());
        using var source = new CancellationTokenSource();
        var device = new ScopeTrackingDevice(source, 100);
        var interpreter = new PdfContentInterpreter(device);

        // Act: run the operations with the token
        Assert.Throws<OperationCanceledException>(() => interpreter.Run(operations, world.Resources, world.Resolver, PdfMatrix.Identity, source.Token));

        // Assert: three scopes began and ended in nesting order, and the two saves and two marked content sequences
        // that were open were closed too
        Assert.Equal(["begin Operations", "begin Form", "begin Form", "end Form", "end Form", "end Operations"], device.Scopes);
        Assert.Equal((2, 2), (device.Saves, device.Restores));
        Assert.Equal((2, 2), (device.MarkedBegun, device.MarkedEnded));

        // Act: run the same content to the end with a token that is not cancelled
        using var idle = new CancellationTokenSource();
        var complete = new ScopeTrackingDevice(idle, int.MaxValue);
        new PdfContentInterpreter(complete).Run(operations, world.Resources, world.Resolver, PdfMatrix.Identity, CancellationToken.None);

        // Assert: a complete run has the same balanced scopes
        Assert.Equal(["begin Operations", "begin Form", "begin Form", "end Form", "end Form", "end Operations"], complete.Scopes);
        Assert.Equal(20_000, complete.Paths);
    }

    /// <summary>
    ///     Proves that a form run on its own and cancelled inside a form it draws ends both scopes before the exception
    ///     leaves <see cref="PdfContentInterpreter.RunForm(PdfStream, IPdfObjectResolver, PdfMatrix?, PdfDictionary?, CancellationToken)"/>.
    /// </summary>
    [Fact]
    public void PdfContentInterpreter_RunForm_CancelledInsideNestedForm_EndsEveryScope()
    {
        // Arrange: a form that draws a form of 20,000 rectangles, and a device that cancels at the 100th path
        var world = new ContentTestWorld();
        world.AddResource("XObject", "Inner", ContentTestWorld.Stream("<< /Subtype /Form /BBox [0 0 1 1] >>", string.Concat(Enumerable.Repeat("0 0 1 1 re f ", 20_000))));
        var form = ContentTestWorld.Stream("<< /Subtype /Form /BBox [0 0 1 1] >>", "/Inner Do");
        form.Dictionary["Resources"] = world.Resources;
        using var source = new CancellationTokenSource();
        var device = new ScopeTrackingDevice(source, 100);

        // Act: run the form with the token
        Assert.Throws<OperationCanceledException>(() => new PdfContentInterpreter(device).RunForm(form, world.Resolver, PdfMatrix.Identity, cancellationToken: source.Token));

        // Assert: both scopes ended, innermost first
        Assert.Equal(["begin Form", "begin Form", "end Form", "end Form"], device.Scopes);
    }

    /// <summary>
    ///     A device that records the scopes, saved states, and marked content it is shown, and cancels a token after a
    ///     number of painted paths.
    /// </summary>
    /// <param name="source">The token source to cancel.</param>
    /// <param name="cancelAfterPaths">The number of paths after which the source is cancelled.</param>
    private sealed class ScopeTrackingDevice(CancellationTokenSource source, int cancelAfterPaths) : PdfContentDevice
    {
        /// <summary>
        ///     Gets the begin and end events of the scopes, as <c>begin Kind</c> and <c>end Kind</c>.
        /// </summary>
        public List<string> Scopes { get; } = [];

        /// <summary>
        ///     Gets the number of paths painted.
        /// </summary>
        public int Paths { get; private set; }

        /// <summary>
        ///     Gets the number of saved states reported.
        /// </summary>
        public int Saves { get; private set; }

        /// <summary>
        ///     Gets the number of restored states reported.
        /// </summary>
        public int Restores { get; private set; }

        /// <summary>
        ///     Gets the number of marked content sequences begun.
        /// </summary>
        public int MarkedBegun { get; private set; }

        /// <summary>
        ///     Gets the number of marked content sequences ended.
        /// </summary>
        public int MarkedEnded { get; private set; }

        /// <inheritdoc />
        public override void BeginContent(in PdfContentScopeEvent e) => Scopes.Add($"begin {e.Scope.Kind}");

        /// <inheritdoc />
        public override void EndContent(in PdfContentScopeEvent e) => Scopes.Add($"end {e.Scope.Kind}");

        /// <inheritdoc />
        public override void SaveState(in PdfStateEvent e) => Saves++;

        /// <inheritdoc />
        public override void RestoreState(in PdfStateEvent e) => Restores++;

        /// <inheritdoc />
        public override void BeginMarkedContent(in PdfMarkedContentEvent e) => MarkedBegun++;

        /// <inheritdoc />
        public override void EndMarkedContent(in PdfMarkedContentEvent e) => MarkedEnded++;

        /// <inheritdoc />
        public override void PaintPath(in PdfPathEvent e)
        {
            if (++Paths == cancelAfterPaths)
            {
                source.Cancel();
            }
        }
    }

    /// <summary>
    ///     Proves that a token cancelled from the device inside nested forms ends the run within the polling interval,
    ///     ends every open content run, and that the interpreter can run again afterwards.
    /// </summary>
    [Fact]
    public void PdfContentInterpreter_Run_CancelledInsideForm_ThrowsAndInterpreterReusable()
    {
        // Arrange: four levels of forms, each drawing the next ten times (10,000 paths), and a device that cancels
        // after 100 operations, which happens inside the nested forms
        var world = new ContentTestWorld();
        var drawTen = (string name) => string.Concat(Enumerable.Repeat($"/{name} Do ", 10));
        world.AddResource("XObject", "L1", ContentTestWorld.Stream("<< /Subtype /Form /BBox [0 0 1 1] >>", drawTen("L2")));
        world.AddResource("XObject", "L2", ContentTestWorld.Stream("<< /Subtype /Form /BBox [0 0 1 1] >>", drawTen("L3")));
        world.AddResource("XObject", "L3", ContentTestWorld.Stream("<< /Subtype /Form /BBox [0 0 1 1] >>", drawTen("L4")));
        world.AddResource("XObject", "L4", ContentTestWorld.Stream("<< /Subtype /Form /BBox [0 0 1 1] >>", "0 0 m S"));
        var operations = PdfContentParser.Parse(Encoding.Latin1.GetBytes(drawTen("L1")));
        using var source = new CancellationTokenSource();
        var device = new CancelAfterContentDevice(source, 100);
        var interpreter = new PdfContentInterpreter(device);

        // Act: run the content with the token
        Assert.Throws<OperationCanceledException>(() => interpreter.Run(operations, world.Resources, world.Resolver, PdfMatrix.Identity, source.Token));

        // Assert: the run ended within the polling interval of the cancellation, and every run that was open when it
        // was noticed (the page and the forms being drawn) was ended before the exception left
        Assert.InRange(device.OperationCount, 100, 100 + PdfContentInterpreter.CancellationCheckInterval);
        Assert.True(device.ContentBegun > 1);
        Assert.Equal(device.ContentBegun, device.ContentEnded);
        var endedBefore = device.ContentEnded;

        // Act: run a simple content afterwards with a token that is not cancelled
        var before = device.OperationCount;
        interpreter.Run(PdfContentParser.Parse("0 0 m S"u8.ToArray()), world.Resources, world.Resolver, PdfMatrix.Identity, CancellationToken.None);

        // Assert: the interpreter ran it to the end
        Assert.Equal((before + 2, endedBefore + 1), (device.OperationCount, device.ContentEnded));
    }

    /// <summary>
    ///     Proves that a token cancelled while one long <c>TJ</c> array is shown ends the run within the polling
    ///     interval, although the array is a single operation.
    /// </summary>
    [Fact]
    public void PdfContentInterpreter_Run_CancelledInsideLongTjArray_Throws()
    {
        // Arrange: a TJ array of 10,000 one-glyph strings, and a device that cancels after the tenth glyph
        var world = WorldWithFont();
        var operations = PdfContentParser.Parse(Encoding.Latin1.GetBytes($"BT /F1 1 Tf [{string.Concat(Enumerable.Repeat("(A) ", 10_000))}] TJ ET"));
        using var source = new CancellationTokenSource();
        var device = new CancelAfterContentDevice(source, int.MaxValue, 10);

        // Act: run the content with the token
        Assert.Throws<OperationCanceledException>(() =>
            new PdfContentInterpreter(device).Run(operations, world.Resources, world.Resolver, PdfMatrix.Identity, source.Token));

        // Assert: far fewer glyphs than the array holds were shown, within the polling interval of the cancellation
        Assert.InRange(device.GlyphCount, 10, 10 + PdfContentInterpreter.CancellationCheckInterval);
    }

    /// <summary>
    ///     Proves that the issues of every run limit carry the name and the configured value of the limit, the issue
    ///     limit included.
    /// </summary>
    [Fact]
    public void PdfContentInterpreter_Run_LimitIssues_CarryLimitNameAndValue()
    {
        // Arrange: a world with a font, an image, and a shading
        var world = WorldWithFont();
        world.AddResource("XObject", "Im", ContentTestWorld.Stream("<< /Subtype /Image /Width 1 /Height 1 /ImageMask true >>", "\u0080"));
        world.AddResource("Shading", "Sh", ContentTestWorld.Dictionary("<< /ShadingType 2 /ColorSpace /DeviceGray /Coords [0 0 1 0] >>"));

        // Act: run content that exceeds each limit in turn
        var operations = world.Run("q q q q", new PdfInterpreterOptions { MaxOperations = 2 });
        var glyphs = world.Run("BT /F1 1 Tf (AB) Tj ET", new PdfInterpreterOptions { MaxGlyphs = 1 });
        var images = world.Run("/Im Do /Im Do", new PdfInterpreterOptions { MaxImages = 1 });
        var shadings = world.Run("/Sh sh /Sh sh", new PdfInterpreterOptions { MaxShadings = 1 });
        var paths = world.Run("0 0 1 1 re f", new PdfInterpreterOptions { MaxPathSegments = 0 });
        var issues = world.Run("foo foo", new PdfInterpreterOptions { MaxIssues = 1 });

        // Assert: each limit issue names its option and value
        Assert.Equal(("MaxOperations", 2L), Limit(operations.Issues.Single(issue => issue.Kind == PdfContentIssueKind.OperationLimitReached)));
        Assert.Equal(("MaxGlyphs", 1L), Limit(Assert.Single(glyphs.Issues)));
        Assert.Equal(("MaxImages", 1L), Limit(Assert.Single(images.Issues)));
        Assert.Equal(("MaxShadings", 1L), Limit(Assert.Single(shadings.Issues)));
        Assert.Equal(("MaxPathSegments", 0L), Limit(Assert.Single(paths.Issues)));
        Assert.Equal(("MaxIssues", 1L), Limit(issues.Issues.Single(issue => issue.Kind == PdfContentIssueKind.IssueLimitReached)));

        // Assert: an issue that is not about a limit carries none
        Assert.Null(issues.Issues[0].LimitName);
        Assert.Null(issues.Issues[0].LimitValue);
    }

    /// <summary>
    ///     Gets the limit name and value of an issue.
    /// </summary>
    /// <param name="issue">The issue.</param>
    /// <returns>The limit name and value, each null when the issue is not about a limit.</returns>
    private static (string? Name, long? Value) Limit(PdfContentIssue issue) => (issue.LimitName, issue.LimitValue);

    /// <summary>
    ///     Proves that the issue of a font loaded with defects carries the font and its resource name, so that a device
    ///     can read every warning, and that the issue of a font loaded without the streams the font limit refused names
    ///     the resource and the limit.
    /// </summary>
    [Fact]
    public void PdfContentInterpreter_Run_FontDefects_IssueCarriesFont()
    {
        // Arrange: a Type 3 font without glyph procedures (a defect) as /Bad, and a font with a Flate ToUnicode CMap
        // that decodes to 100,000 bytes as /Big, run with a font limit of 50,000 bytes
        var world = new ContentTestWorld();
        world.AddResource("Font", "Bad", ContentTestWorld.Dictionary("<< /Type /Font /Subtype /Type3 /FontMatrix [0.001 0 0 0.001 0 0] >>"));
        var cmap = Encoding.Latin1.GetBytes(
            "/CIDInit /ProcSet findresource begin 12 dict begin begincmap 1 begincodespacerange <00> <FF> " +
            "endcodespacerange 1 beginbfchar <41> <0058> endbfchar endcmap end end".PadRight(100_000));
        var big = ContentTestWorld.TestFont();
        big["ToUnicode"] = world.Add(new PdfStream(ContentTestWorld.Dictionary("<< /Filter /FlateDecode >>"), TestEncoders.ZlibCompress(cmap)));
        world.AddResource("Font", "Big", big);

        // Act: select each font
        var device = world.Run("BT /Bad 10 Tf (C) Tj /Big 10 Tf ET", new PdfInterpreterOptions { InterpretType3Glyphs = false, MaxFontBytes = 50_000 });

        // Assert: the defect issue carries the font the glyph is shown in and its resource name, and no limit
        var defects = device.Issues.Single(issue => issue.Font is not null && issue.FontResourceName == new PdfName("Bad"));
        Assert.Equal(PdfContentIssueKind.FontError, defects.Kind);
        Assert.Same(device.Glyphs[0].Font, defects.Font);
        Assert.Equal(new PdfName("Bad"), defects.FontResourceName);
        Assert.Null(defects.LimitName);
        Assert.NotEmpty(defects.Font!.Issues);

        // Assert: the font limit issue carries the resource and the limit, not the font
        var refused = device.Issues.Single(issue => issue.LimitName == "MaxFontBytes");
        Assert.Equal((new PdfName("Big"), 50_000L, null), (refused.FontResourceName, refused.LimitValue, refused.Font));
    }

    /// <summary>
    ///     Proves the argument checks of the constructor and the run methods.
    /// </summary>
    [Fact]
    public void PdfContentInterpreter_Arguments_Invalid_Throw()
    {
        // Arrange: a device, an interpreter, and a resolver
        var device = new RecordingContentDevice();
        var interpreter = new PdfContentInterpreter(device);
        var resolver = new TestObjectResolver();

        // Act / Assert: null and negative arguments are refused
        Assert.Throws<ArgumentNullException>(() => new PdfContentInterpreter(null!));
        Assert.Throws<ArgumentOutOfRangeException>(() => new PdfContentInterpreter(device, new PdfInterpreterOptions { MaxFormDepth = -1 }));
        Assert.Throws<ArgumentOutOfRangeException>(() => new PdfContentInterpreter(device, new PdfInterpreterOptions { MaxGlyphs = -1 }));
        Assert.Throws<ArgumentOutOfRangeException>(() => new PdfContentInterpreter(device, new PdfInterpreterOptions { MaxImages = -1 }));
        Assert.Throws<ArgumentOutOfRangeException>(() => new PdfContentInterpreter(device, new PdfInterpreterOptions { MaxShadings = -1 }));
        Assert.Throws<ArgumentOutOfRangeException>(() => new PdfContentInterpreter(device, new PdfInterpreterOptions { MaxPathSegments = -1 }));
        Assert.Throws<ArgumentOutOfRangeException>(() => new PdfContentInterpreter(device, new PdfInterpreterOptions { MaxIssues = -1 }));
        Assert.Throws<ArgumentOutOfRangeException>(() => new PdfContentInterpreter(device, new PdfInterpreterOptions { MaxContentBytes = -1 }));
        Assert.Throws<ArgumentOutOfRangeException>(() => new PdfContentInterpreter(device, new PdfInterpreterOptions { MaxContentValues = -1 }));
        Assert.Throws<ArgumentOutOfRangeException>(() => new PdfContentInterpreter(device, new PdfInterpreterOptions { MaxFontBytes = -1 }));
        Assert.Throws<ArgumentNullException>(() => interpreter.Run(null!, cancellationToken: TestContext.Current.CancellationToken));
        Assert.Throws<ArgumentNullException>(() => interpreter.Run(null!, null, resolver, PdfMatrix.Identity, TestContext.Current.CancellationToken));
        Assert.Throws<ArgumentNullException>(() => interpreter.Run([], null, null!, PdfMatrix.Identity, TestContext.Current.CancellationToken));
        Assert.Throws<ArgumentException>(() => interpreter.Run([null!], null, resolver, PdfMatrix.Identity, TestContext.Current.CancellationToken));
        Assert.Throws<ArgumentNullException>(() => interpreter.RunForm(null!, resolver, PdfMatrix.Identity, cancellationToken: TestContext.Current.CancellationToken));
        Assert.Throws<ArgumentNullException>(() => interpreter.RunForm(new PdfStream([], ReadOnlyMemory<byte>.Empty), null!, PdfMatrix.Identity, cancellationToken: TestContext.Current.CancellationToken));
        Assert.Same(PdfInterpreterOptions.Default, interpreter.Options);
        var options = interpreter.Options;
        Assert.Equal((50_000_000L, 1_000_000L), (options.MaxOperations, options.MaxGlyphs));
        Assert.Equal((100_000L, 100_000L, 10_000_000L, 10_000), (options.MaxImages, options.MaxShadings, options.MaxPathSegments, options.MaxIssues));
    }

    /// <summary>
    ///     A device that throws from its glyph event, or starts another run of its interpreter.
    /// </summary>
    private sealed class MisbehavingDevice : PdfContentDevice
    {
        /// <summary>
        ///     Gets or sets the interpreter to run again from the glyph event, or null to throw instead.
        /// </summary>
        public PdfContentInterpreter? Interpreter { get; set; }

        /// <inheritdoc />
        public override void ShowGlyph(in PdfGlyphEvent e)
        {
            if (Interpreter is null)
            {
                throw new InvalidDataException("device failure");
            }

            Interpreter.Run([], null, new TestObjectResolver(), PdfMatrix.Identity);
        }
    }

    /// <summary>
    ///     Creates a mask group form XObject and a world with a graphics state parameter dictionary <c>GS</c> whose soft
    ///     mask refers to it.
    /// </summary>
    /// <param name="world">The world that stores the objects.</param>
    /// <param name="maskEntries">The entries of the soft-mask dictionary after <c>/G</c>.</param>
    /// <param name="mask">The mask group form.</param>
    /// <returns>The graphics state parameter dictionary.</returns>
    private static PdfDictionary AddSoftMask(ContentTestWorld world, string maskEntries, out PdfStream mask)
    {
        mask = ContentTestWorld.Stream("<< /Type /XObject /Subtype /Form /BBox [0 0 10 10] /Group << /S /Transparency /CS /DeviceGray >> >>", "0.5 g 0 0 10 10 re f");
        var reference = world.Add(mask);
        var parameters = ContentTestWorld.Dictionary($"<< /Type /ExtGState /SMask << /Type /Mask /G {reference.Id.Number} 0 R {maskEntries} >> >>");
        world.AddResource("ExtGState", "GS", parameters);
        return parameters;
    }

    /// <summary>
    ///     Proves that the typed soft mask carries the CTM in effect when <c>gs</c> set it, not the one in effect when
    ///     the masked object is painted, and that applying a cached graphics state again later captures the new CTM.
    /// </summary>
    [Fact]
    public void PdfContentInterpreter_Run_SoftMask_TransformIsGsTimeCtm()
    {
        // Arrange: a soft mask applied at CTM [0.5 0 0 0.5 10 10], then a cm, a paint, and the same gs again
        var world = new ContentTestWorld();
        var parameters = AddSoftMask(world, "/S /Luminosity", out var mask);
        var content = "0.5 0 0 0.5 10 10 cm /GS gs 0 0 1 1 re f 2 0 0 2 0 0 cm 0 0 1 1 re f /GS gs 0 0 1 1 re f";

        // Act: run it
        var device = world.Run(content);

        // Assert: the first paint sees the mask at the gs-time CTM, which is the state's CTM then
        var gsTime = new PdfMatrix(0.5, 0, 0, 0.5, 10, 10);
        Assert.Equal(gsTime, device.Paths[0].State.SoftMask?.Transform);
        Assert.Equal(gsTime, device.Paths[0].State.Transform);

        // Assert: after the cm the CTM changed to [1 0 0 1 10 10] but the mask keeps the gs-time matrix
        Assert.Equal(new PdfMatrix(1, 0, 0, 1, 10, 10), device.Paths[1].State.Transform);
        Assert.Equal(gsTime, device.Paths[1].State.SoftMask?.Transform);
        Assert.Same(device.Paths[0].State.SoftMask, device.Paths[1].State.SoftMask);

        // Assert: applying the same dictionary again captures the CTM of that gs, with the same cached entries
        var again = device.Paths[2].State.SoftMask;
        Assert.Equal(new PdfMatrix(1, 0, 0, 1, 10, 10), again?.Transform);
        Assert.Same(mask, again?.Group);
        Assert.Same(parameters.Get("SMask"), again?.Dictionary);
        Assert.Empty(device.Issues);
    }

    /// <summary>
    ///     Proves that the typed soft mask carries the subtype, the resolved group form, the backdrop, and the raw
    ///     transfer function, and ignores what is malformed.
    /// </summary>
    [Fact]
    public void PdfContentInterpreter_Run_SoftMask_SubtypeGroupBackdropTransfer()
    {
        // Arrange: an alpha mask with a backdrop and /Identity, a luminosity mask with a function, one of an unknown
        // subtype with a malformed backdrop, and one with a backdrop that is too long
        var world = new ContentTestWorld();
        AddSoftMask(world, "/S /Alpha /BC [0.5 1] /TR /Identity", out var group);
        world.AddResource("ExtGState", "Lum", ContentTestWorld.Dictionary(
            $"<< /SMask << /S /Luminosity /G {world.Add(group).Id.Number} 0 R /TR << /FunctionType 2 /Domain [0 1] /N 1 >> >> >>"));
        world.AddResource("ExtGState", "Odd", ContentTestWorld.Dictionary(
            $"<< /SMask << /S /Other /G {world.Add(group).Id.Number} 0 R /BC [0 /A] >> >>"));
        world.AddResource("ExtGState", "Long", ContentTestWorld.Dictionary(
            $"<< /SMask << /S /Alpha /G {world.Add(group).Id.Number} 0 R /BC [{string.Join(' ', Enumerable.Repeat(0, 33))}] >> >>"));

        // Act: apply each and paint
        var device = world.Run("/GS gs 0 0 m f /Lum gs 0 0 m f /Odd gs 0 0 m f /Long gs 0 0 m f");

        // Assert: the alpha mask
        var alpha = device.Paths[0].State.SoftMask!;
        Assert.Equal(PdfSoftMaskSubtype.Alpha, alpha.Subtype);
        Assert.Same(group, alpha.Group);
        Assert.Equal([0.5, 1.0], alpha.Backdrop);
        Assert.Equal("Identity", Assert.IsType<PdfName>(alpha.TransferFunction).Value);

        // Assert: the luminosity mask without a backdrop, with the function dictionary resolved as given
        var luminosity = device.Paths[1].State.SoftMask!;
        Assert.Equal(PdfSoftMaskSubtype.Luminosity, luminosity.Subtype);
        Assert.Null(luminosity.Backdrop);
        Assert.Equal(2, Assert.IsType<PdfInteger>(Assert.IsType<PdfDictionary>(luminosity.TransferFunction)["FunctionType"]).Value);

        // Assert: an unknown subtype and malformed or oversized backdrops are reported as absent without an issue
        Assert.Equal(PdfSoftMaskSubtype.Unknown, device.Paths[2].State.SoftMask!.Subtype);
        Assert.Null(device.Paths[2].State.SoftMask!.Backdrop);
        Assert.Null(device.Paths[2].State.SoftMask!.TransferFunction);
        Assert.Null(device.Paths[3].State.SoftMask!.Backdrop);
        Assert.Empty(device.Issues);
    }

    /// <summary>
    ///     Proves that <c>/SMask /None</c> clears both the raw and the typed soft mask, and that <c>Q</c> restores them.
    /// </summary>
    [Fact]
    public void PdfContentInterpreter_Run_SoftMask_NoneClears()
    {
        // Arrange: a soft mask and a graphics state that turns it off
        var world = new ContentTestWorld();
        AddSoftMask(world, "/S /Alpha", out _);
        world.AddResource("ExtGState", "Off", ContentTestWorld.Dictionary("<< /SMask /None >>"));

        // Act: set it, clear it inside a q, and restore
        var device = world.Run("/GS gs 0 0 m f q /Off gs 0 0 m f Q 0 0 m f");

        // Assert: set, cleared in both properties, restored in both properties
        Assert.NotNull(device.Paths[0].State.SoftMask);
        Assert.Null(device.Paths[1].State.RawSoftMask);
        Assert.Null(device.Paths[1].State.SoftMask);
        Assert.NotNull(device.Paths[2].State.RawSoftMask);
        Assert.Same(device.Paths[0].State.SoftMask, device.Paths[2].State.SoftMask);
        Assert.Empty(device.Issues);
    }

    /// <summary>
    ///     Proves that <see cref="PdfGraphicsState.RawSoftMask"/> is unchanged — the raw dictionary of the parameter
    ///     dictionary — and is the same instance as <see cref="PdfSoftMask.Dictionary"/>.
    /// </summary>
    [Fact]
    public void PdfContentInterpreter_Run_SoftMask_RawDictionaryUnchanged()
    {
        // Arrange: a soft mask
        var world = new ContentTestWorld();
        var parameters = AddSoftMask(world, "/S /Luminosity", out _);

        // Act: apply it and paint
        var device = world.Run("/GS gs 0 0 m f");

        // Assert: the raw property is the dictionary of /SMask and the typed value wraps the same instance
        var state = device.Paths[0].State;
        Assert.Same(parameters.Get("SMask"), state.RawSoftMask);
        Assert.Same(state.RawSoftMask, state.SoftMask?.Dictionary);
    }

    /// <summary>
    ///     Proves that a soft mask without a usable <c>/G</c> is still set, with no group, and reported once however
    ///     often the parameter dictionary is applied.
    /// </summary>
    [Fact]
    public void PdfContentInterpreter_Run_SoftMask_MissingGroup_Reported()
    {
        // Arrange: a mask without /G and one whose /G is not a stream
        var world = new ContentTestWorld();
        world.AddResource("ExtGState", "NoG", ContentTestWorld.Dictionary("<< /SMask << /S /Alpha >> >>"));
        world.AddResource("ExtGState", "BadG", ContentTestWorld.Dictionary("<< /SMask << /S /Alpha /G 5 >> >>"));

        // Act: apply each twice
        var device = world.Run("/NoG gs 0 0 m f /NoG gs 0 0 m f /BadG gs 0 0 m f /BadG gs");

        // Assert: both masks are set without a group; one issue per dictionary
        Assert.All(device.Paths, path => Assert.Null(path.State.SoftMask!.Group));
        Assert.Equal(PdfSoftMaskSubtype.Alpha, device.Paths[0].State.SoftMask!.Subtype);
        Assert.Equal([PdfContentIssueKind.MissingResource, PdfContentIssueKind.MissingResource], device.IssueKinds);
    }

    /// <summary>
    ///     Creates a world with a transparency group form <c>Fm1</c> and a graphics state <c>GS</c> with alpha 0.5, blend
    ///     mode <c>/Multiply</c>, and a soft mask.
    /// </summary>
    /// <param name="formDictionary">The form's stream dictionary entries (the <c>/Subtype</c> and <c>/BBox</c> are added).</param>
    /// <param name="formContent">The form's content.</param>
    /// <returns>The world.</returns>
    private static ContentTestWorld WorldWithGroupForm(string formDictionary, string formContent)
    {
        var world = new ContentTestWorld();
        var mask = world.Add(ContentTestWorld.Stream("<< /Subtype /Form /BBox [0 0 10 10] >>", "0 0 10 10 re f"));
        world.AddResource("ExtGState", "GS", ContentTestWorld.Dictionary(
            $"<< /ca 0.5 /CA 0.4 /BM /Multiply /AIS true /SMask << /S /Alpha /G {mask.Id.Number} 0 R >> >>"));
        world.AddResource("ExtGState", "GS2", ContentTestWorld.Dictionary("<< /ca 0.25 /BM /Screen >>"));
        world.AddResource("XObject", "Fm1", ContentTestWorld.Stream($"<< /Type /XObject /Subtype /Form /BBox [0 0 100 100] {formDictionary} >>", formContent));
        return world;
    }

    /// <summary>
    ///     Proves that a transparency group form starts with alpha 1, blend mode Normal, and no soft mask — the invoking
    ///     values are in the scope event's invoking state — and that the invoking values are back after the group.
    /// </summary>
    [Fact]
    public void PdfContentInterpreter_Run_GroupForm_ResetsTransparencyAndExposesInvokingState()
    {
        // Arrange: invoking ca 0.5, CA 0.4, Multiply, a soft mask, and /AIS true; a group form that scales by 2
        var world = WorldWithGroupForm("/Matrix [2 0 0 2 0 0] /Group << /S /Transparency >>", "0 0 1 1 re f 1 0 0 RG 0 0 m S");

        // Act: set the state, draw the group, and paint after it
        var device = world.Run("/GS gs 0 0 1 1 re f /Fm1 Do 0 0 1 1 re f");

        // Assert: inside the group the parameters are reset to their initial values; /AIS is inherited
        var inside = device.Paths[1].State;
        Assert.Equal((1.0, 1.0), (inside.FillAlpha, inside.StrokeAlpha));
        Assert.Equal(new PdfName("Normal"), inside.RawBlendMode);
        Assert.Null(inside.RawSoftMask);
        Assert.Null(inside.SoftMask);
        Assert.True(inside.AlphaIsShape);
        Assert.Equal(new PdfMatrix(2, 0, 0, 2, 0, 0), inside.Transform);

        // Assert: the begin event holds the reset state and the invoking state, as it was at the Do
        var begun = device.ContentBegun[1];
        Assert.True(begun.Scope.IsTransparencyGroup);
        Assert.Equal((1.0, 1.0), (begun.State.FillAlpha, begun.State.StrokeAlpha));
        var invoking = begun.InvokingState!;
        Assert.Equal((0.5, 0.4), (invoking.FillAlpha, invoking.StrokeAlpha));
        Assert.Equal(new PdfName("Multiply"), invoking.RawBlendMode);
        Assert.Same(device.Paths[0].State.SoftMask, invoking.SoftMask);
        Assert.Equal(PdfMatrix.Identity, invoking.Transform);
        Assert.Equal(invoking, device.ContentEnded[0].InvokingState);
        Assert.Null(device.ContentBegun[0].InvokingState);

        // Assert: after the group the outer state is restored, and the end event reports it
        var after = device.Paths[3].State;
        Assert.Equal((0.5, 0.4), (after.FillAlpha, after.StrokeAlpha));
        Assert.Equal(new PdfName("Multiply"), after.RawBlendMode);
        Assert.Same(device.Paths[0].State.SoftMask, after.SoftMask);
        Assert.Equal(0.5, device.ContentEnded[0].State.FillAlpha);
        Assert.Empty(device.Issues);
    }

    /// <summary>
    ///     Proves that a form without a transparency group — no <c>/Group</c>, or one of another subtype — inherits the
    ///     transparency parameters, while the scope event still reports the invoking state.
    /// </summary>
    [Fact]
    public void PdfContentInterpreter_Run_NonGroupForm_InheritsTransparency()
    {
        // Arrange: a form without a group and one whose group has another subtype
        var world = WorldWithGroupForm(string.Empty, "0 0 1 1 re f");
        world.AddResource("XObject", "Fm2", ContentTestWorld.Stream(
            "<< /Subtype /Form /BBox [0 0 100 100] /Group << /S /Other /I true /K true >> >>", "0 0 1 1 re f"));

        // Act: draw both with the transparency set
        var device = world.Run("/GS gs /Fm1 Do /Fm2 Do");

        // Assert: both forms see the invoking values, and neither is a group
        foreach (var path in device.Paths)
        {
            Assert.Equal((0.5, 0.4), (path.State.FillAlpha, path.State.StrokeAlpha));
            Assert.Equal(new PdfName("Multiply"), path.State.RawBlendMode);
            Assert.NotNull(path.State.SoftMask);
        }

        Assert.All(device.ContentBegun.Skip(1), begun =>
        {
            Assert.False(begun.Scope.IsTransparencyGroup);
            Assert.False(begun.Scope.IsIsolated || begun.Scope.IsKnockout);
            Assert.Null(begun.Scope.RawGroupColorSpace);
            Assert.Equal(0.5, begun.InvokingState!.FillAlpha);
        });
    }

    /// <summary>
    ///     Proves that a Type 3 glyph procedure inherits the transparency parameters, is not a transparency group, and
    ///     reports the invoking state.
    /// </summary>
    [Fact]
    public void PdfContentInterpreter_Run_Type3Glyph_InheritsTransparency()
    {
        // Arrange: a Type 3 font and the state with alpha 0.5 and a soft mask
        var world = WorldWithGroupForm(string.Empty, string.Empty);
        world.AddResource("Font", "T3", Type3Font(world, "500 0 d0 0 0 500 500 re f", "600 0 d0"));

        // Act: show a glyph
        var device = world.Run("/GS gs BT /T3 10 Tf (a) Tj ET");

        // Assert: the procedure's paint inherits the values, and the scope is not a group
        var state = device.Paths[0].State;
        Assert.Equal((0.5, 0.4), (state.FillAlpha, state.StrokeAlpha));
        Assert.NotNull(state.SoftMask);
        var begun = device.ContentBegun[1];
        Assert.Equal(PdfContentScopeKind.Type3Glyph, begun.Scope.Kind);
        Assert.False(begun.Scope.IsTransparencyGroup);
        Assert.Equal(0.5, begun.InvokingState!.FillAlpha);
    }

    /// <summary>
    ///     Proves that the scope reports the group's isolated and knockout flags and color space, with false and null
    ///     for the entries it does not have, for a form drawn by <c>Do</c> and one run directly.
    /// </summary>
    [Fact]
    public void PdfContentInterpreter_Run_GroupScope_Properties()
    {
        // Arrange: a form with every group entry, one with only the subtype, and a color space given by reference
        var world = WorldWithGroupForm("/Group << /S /Transparency /I true /K true /CS [/ICCBased 5 0 R] >>", string.Empty);
        world.AddResource("XObject", "Plain", ContentTestWorld.Stream("<< /Subtype /Form /BBox [0 0 1 1] /Group << /S /Transparency >> >>", string.Empty));
        var colorSpace = world.Add(ContentTestWorld.Parse("[/CalGray << /WhitePoint [1 1 1] >>]"));
        world.AddResource("XObject", "ByRef", ContentTestWorld.Stream(
            $"<< /Subtype /Form /BBox [0 0 1 1] /Group << /S /Transparency /K true /CS {colorSpace.Id.Number} 0 R >> >>", string.Empty));

        // Act: draw all three, and run the first form directly
        var device = world.Run("/Fm1 Do /Plain Do /ByRef Do");
        var direct = new RecordingContentDevice();
        var form = Assert.IsType<PdfStream>(world.Resolver.Resolve(((PdfDictionary)world.Resources.Get("XObject")!)["Fm1"]));
        new PdfContentInterpreter(direct).RunForm(form, world.Resolver, PdfMatrix.Identity, cancellationToken: TestContext.Current.CancellationToken);

        // Assert: the flags and the color space as written; absent entries are false and null
        var full = device.ContentBegun[1].Scope;
        Assert.True(full.IsTransparencyGroup && full.IsIsolated && full.IsKnockout);
        Assert.IsType<PdfArray>(full.RawGroupColorSpace);
        var plain = device.ContentBegun[2].Scope;
        Assert.True(plain.IsTransparencyGroup);
        Assert.False(plain.IsIsolated || plain.IsKnockout);
        Assert.Null(plain.RawGroupColorSpace);
        var byReference = device.ContentBegun[3].Scope;
        Assert.True(byReference.IsKnockout);
        Assert.False(byReference.IsIsolated);
        Assert.Equal("CalGray", Assert.IsType<PdfName>(Assert.IsType<PdfArray>(byReference.RawGroupColorSpace)[0]).Value);

        // Assert: a form run directly is a group scope without an invoking state
        Assert.True(direct.ContentBegun[0].Scope.IsTransparencyGroup);
        Assert.Null(direct.ContentBegun[0].InvokingState);
        Assert.Equal(1.0, direct.ContentBegun[0].State.FillAlpha);
        Assert.False(device.ContentBegun[0].Scope.IsTransparencyGroup);
    }

    /// <summary>
    ///     Proves that <see cref="PdfInterpreterOptions.ResetGroupTransparency"/> set to false gives a group form the
    ///     invoking values unchanged, as before the option existed, while the scope still identifies the group.
    /// </summary>
    [Fact]
    public void PdfContentInterpreter_Run_ResetGroupTransparencyOff_KeepsOuterValues()
    {
        // Arrange: a group form and the invoking transparency
        var world = WorldWithGroupForm("/Group << /S /Transparency >>", "0 0 1 1 re f");

        // Act: run with the reset off, and with the default options
        var off = world.Run("/GS gs /Fm1 Do", new PdfInterpreterOptions { ResetGroupTransparency = false });
        var on = world.Run("/GS gs /Fm1 Do");

        // Assert: with the option off the form sees the invoking values, the scope is still a group, and the invoking
        // state is still reported
        var state = off.Paths[0].State;
        Assert.Equal((0.5, 0.4, new PdfName("Multiply")), (state.FillAlpha, state.StrokeAlpha, (PdfName)state.RawBlendMode));
        Assert.NotNull(state.SoftMask);
        Assert.True(off.ContentBegun[1].Scope.IsTransparencyGroup);
        Assert.Equal(0.5, off.ContentBegun[1].InvokingState!.FillAlpha);
        Assert.Equal(0.5, off.ContentBegun[1].State.FillAlpha);

        // Assert: the default is on
        Assert.True(new PdfInterpreterOptions().ResetGroupTransparency);
        Assert.Equal(1.0, on.Paths[0].State.FillAlpha);
    }

    /// <summary>
    ///     Proves that every nested transparency group resets the parameters and reports the state of the group that
    ///     invoked it, and that each level restores its own values.
    /// </summary>
    [Fact]
    public void PdfContentInterpreter_Run_NestedGroups_EachResets()
    {
        // Arrange: an outer group that sets alpha 0.25 and Screen, draws an inner group, and paints after it
        var world = WorldWithGroupForm("/Group << /S /Transparency >>", "/GS2 gs 0 0 1 1 re f /Fm2 Do 0 0 1 1 re f");
        world.AddResource("XObject", "Fm2", ContentTestWorld.Stream("<< /Subtype /Form /BBox [0 0 100 100] /Group << /S /Transparency >> >>", "0 0 1 1 re f"));

        // Act: run it with the page's transparency set
        var device = world.Run("/GS gs /Fm1 Do");

        // Assert: the outer group's paint uses its own 0.25 / Screen, the inner group starts reset, then 0.25 returns
        Assert.Equal([0.25, 1.0, 0.25], device.Paths.Select(path => path.State.FillAlpha));
        Assert.Equal(["Screen", "Normal", "Screen"], device.Paths.Select(path => ((PdfName)path.State.RawBlendMode).Value));

        // Assert: each group reports the state of its invoker
        Assert.Equal(0.5, device.ContentBegun[1].InvokingState!.FillAlpha);
        Assert.Equal(0.25, device.ContentBegun[2].InvokingState!.FillAlpha);
        Assert.Equal("Screen", ((PdfName)device.ContentBegun[2].InvokingState!.RawBlendMode).Value);
        Assert.Empty(device.Issues);
    }

    /// <summary>
    ///     Proves that color operators after <c>d1</c> in a Type 3 glyph procedure are ignored without an issue, that
    ///     <c>d0</c> keeps them, and that color operators before <c>d1</c> and in a form the procedure draws still apply.
    /// </summary>
    [Fact]
    public void PdfContentInterpreter_Run_Type3D1_ColorOperatorsIgnored()
    {
        // Arrange: glyph a (d1) sets colors after the metrics; glyph b (d0) does too; both fill a square
        var world = new ContentTestWorld();
        world.AddResource("Font", "T3", Type3Font(
            world,
            "500 0 0 0 500 500 d1 1 0 0 rg 0 1 0 RG /DeviceCMYK cs 0 0 500 500 re f",
            "600 0 d0 1 0 0 rg 0 0 500 500 re f"));

        // Act: show both glyphs with a blue fill color
        var device = world.Run("0 0 1 rg BT /T3 10 Tf (ab) Tj ET 0 0 1 1 re f");

        // Assert: glyph a keeps the text color (blue) and the default stroke; glyph b (d0) takes its own red
        var colorless = device.Paths[0].State;
        Assert.Equal("DeviceRGB", colorless.FillColor.ColorSpaceName?.Value);
        Assert.Equal([0.0, 0.0, 1.0], colorless.FillColor.GetValues());
        Assert.Same(PdfColorState.Initial, colorless.StrokeColor);
        Assert.Equal([1.0, 0.0, 0.0], device.Paths[1].State.FillColor.GetValues());

        // Assert: the colors never leak out of the procedures, and ignoring is not reported
        Assert.Equal([0.0, 0.0, 1.0], device.Paths[2].State.FillColor.GetValues());
        Assert.Empty(device.Issues);
    }

    /// <summary>
    ///     Proves that the color lock of a <c>d1</c> glyph procedure covers its own content only: a color operator that
    ///     comes before <c>d1</c>, and a form the procedure draws, still apply.
    /// </summary>
    [Fact]
    public void PdfContentInterpreter_Run_Type3D1_LockCoversOwnContentOnly()
    {
        // Arrange: a glyph that sets a color, declares d1, and draws a form that sets another color
        var world = new ContentTestWorld();
        world.AddResource("XObject", "Fm1", ContentTestWorld.Stream("<< /Subtype /Form /BBox [0 0 1 1] >>", "0 1 0 rg 0 0 1 1 re f"));
        world.AddResource("Font", "T3", Type3Font(world, "1 0 0 rg 500 0 0 0 500 500 d1 0 0 1 rg /Fm1 Do 0 0 1 1 re f", "0 0 d0"));

        // Act: show the glyph
        var device = world.Run("BT /T3 10 Tf (a) Tj ET");

        // Assert: the form's own color applies; the procedure's color before d1 applied and the one after did not
        Assert.Equal([0.0, 1.0, 0.0], device.Paths[0].State.FillColor.GetValues());
        Assert.Equal([1.0, 0.0, 0.0], device.Paths[1].State.FillColor.GetValues());
        Assert.Empty(device.Issues);
    }

    /// <summary>
    ///     Proves that the root form run of an uncolored tiling pattern (<c>/PaintType 2</c>) ignores color operators
    ///     without an issue, and that a colored cell (<c>/PaintType 1</c>) and an ordinary form run directly do not.
    /// </summary>
    [Fact]
    public void PdfContentInterpreter_Run_RunForm_PaintType2Cell_ColorOperatorsIgnored()
    {
        // Arrange: an uncolored cell, a colored cell, and a plain form, all setting a fill color before painting
        var world = new ContentTestWorld();
        const string Content = "1 0 0 rg 0 0 1 1 re f";
        var uncolored = ContentTestWorld.Stream("<< /PatternType 1 /PaintType 2 /TilingType 1 /BBox [0 0 1 1] /XStep 1 /YStep 1 >>", Content);
        var colored = ContentTestWorld.Stream("<< /PatternType 1 /PaintType 1 /TilingType 1 /BBox [0 0 1 1] /XStep 1 /YStep 1 >>", Content);
        var plain = ContentTestWorld.Stream("<< /Subtype /Form /BBox [0 0 1 1] >>", Content);

        // Act: run each directly
        var results = new[] { uncolored, colored, plain }.Select(stream =>
        {
            var device = new RecordingContentDevice();
            new PdfContentInterpreter(device).RunForm(stream, world.Resolver, PdfMatrix.Identity, cancellationToken: TestContext.Current.CancellationToken);
            return device;
        }).ToArray();

        // Assert: only the uncolored cell keeps the initial color, and none reports an issue
        Assert.Same(PdfColorState.Initial, results[0].Paths[0].State.FillColor);
        Assert.Equal([1.0, 0.0, 0.0], results[1].Paths[0].State.FillColor.GetValues());
        Assert.Equal([1.0, 0.0, 0.0], results[2].Paths[0].State.FillColor.GetValues());
        Assert.All(results, device => Assert.Empty(device.Issues));
    }

    /// <summary>
    ///     Proves that exceptions of a device propagate, a device cannot start a nested run, and the interpreter stays
    ///     usable afterwards.
    /// </summary>
    [Fact]
    public void PdfContentInterpreter_Run_DeviceExceptions_PropagateAndInterpreterReusable()
    {
        // Arrange: a throwing device and a re-entering device, and content that shows a glyph
        var world = WorldWithFont();
        var operations = PdfContentParser.Parse("BT /F1 10 Tf (A) Tj ET"u8.ToArray());
        var throwing = new MisbehavingDevice();
        var throwingInterpreter = new PdfContentInterpreter(throwing);
        var reentering = new MisbehavingDevice();
        var reenteringInterpreter = new PdfContentInterpreter(reentering);
        reentering.Interpreter = reenteringInterpreter;

        // Act / Assert: the device's exception propagates; a nested run is refused
        Assert.Throws<InvalidDataException>(() => throwingInterpreter.Run(operations, world.Resources, world.Resolver, PdfMatrix.Identity, TestContext.Current.CancellationToken));
        Assert.Throws<InvalidOperationException>(() => reenteringInterpreter.Run(operations, world.Resources, world.Resolver, PdfMatrix.Identity, TestContext.Current.CancellationToken));

        // Act / Assert: after the failure, the interpreter runs again
        var exception = Record.Exception(() => throwingInterpreter.Run([], world.Resources, world.Resolver, PdfMatrix.Identity, TestContext.Current.CancellationToken));
        Assert.Null(exception);
    }

    /// <summary>
    ///     A device that records the state events and the end of every content run in one ordered log, and mirrors the
    ///     saved states the way a renderer would: once from the state events only, and once from the <c>q</c> and
    ///     <c>Q</c> operations, with the translation of the <c>cm</c> operations as its own state.
    /// </summary>
    private sealed class StateMirrorDevice : PdfContentDevice
    {
        /// <summary>
        ///     The mirror kept by the rule of <see cref="PdfStateEvent"/>: push when stored, pop when applied.
        /// </summary>
        private readonly Stack<double> _eventStack = new();

        /// <summary>
        ///     The mirror derived from the operations: push on every <c>q</c>, pop on every <c>Q</c>.
        /// </summary>
        private readonly Stack<double> _operationStack = new();

        /// <summary>
        ///     The translation the event mirror has.
        /// </summary>
        private double _eventTranslation;

        /// <summary>
        ///     The translation the operation mirror has.
        /// </summary>
        private double _operationTranslation;

        /// <summary>
        ///     Gets every save and restore event, and the begin and end of content runs, as short descriptions.
        /// </summary>
        public List<string> Log { get; } = [];

        /// <summary>
        ///     Gets the state events in order.
        /// </summary>
        public List<PdfStateEvent> Events { get; } = [];

        /// <summary>
        ///     Gets the number of paints where the event mirror differs from the interpreter's transformation.
        /// </summary>
        public int EventMismatches { get; private set; }

        /// <summary>
        ///     Gets the number of paints where the operation mirror differs from the interpreter's transformation.
        /// </summary>
        public int OperationMismatches { get; private set; }

        /// <summary>
        ///     Gets the number of events whose depth differs from the size of the event mirror.
        /// </summary>
        public int DepthMismatches { get; private set; }

        /// <summary>
        ///     Gets the number of paints.
        /// </summary>
        public int Paints { get; private set; }

        /// <summary>
        ///     Gets the number of saved states the event mirror holds.
        /// </summary>
        public int EventMirrorDepth => _eventStack.Count;

        /// <inheritdoc />
        public override void BeginContent(in PdfContentScopeEvent e) => Log.Add($"begin {e.Scope.Kind}");

        /// <inheritdoc />
        public override void EndContent(in PdfContentScopeEvent e)
        {
            Log.Add($"end {e.Scope.Kind}");
            EndTranslations.Add(e.State.Transform.E);
        }

        /// <summary>
        ///     Gets the translation of the state each end-of-content event carried, in order.
        /// </summary>
        public List<double> EndTranslations { get; } = [];

        /// <inheritdoc />
        public override void BeforeOperation(in PdfOperationEvent e)
        {
            switch (e.Operation.Operator)
            {
                case "cm":
                    var shift = ((PdfNumber)e.Operation.Operands[4]).ToDouble();
                    _eventTranslation += shift;
                    _operationTranslation += shift;
                    break;

                case "q":
                    _operationStack.Push(_operationTranslation);
                    break;

                case "Q":
                    if (_operationStack.Count > 0)
                    {
                        _operationTranslation = _operationStack.Pop();
                    }

                    break;
            }
        }

        /// <inheritdoc />
        public override void SaveState(in PdfStateEvent e)
        {
            Events.Add(e);
            if (e.IsStored)
            {
                _eventStack.Push(_eventTranslation);
            }

            CheckDepth(e);
            Log.Add($"save {e.Depth}{(e.IsStored ? " stored" : string.Empty)}");
        }

        /// <inheritdoc />
        public override void RestoreState(in PdfStateEvent e)
        {
            Events.Add(e);
            if (e.IsApplied)
            {
                _eventTranslation = _eventStack.Pop();
            }

            CheckDepth(e);
            Log.Add($"restore {e.Depth}{(e.IsApplied ? " applied" : string.Empty)}{(e.Cause == PdfStateEventCause.FrameEnd ? " frame-end" : string.Empty)}");
        }

        /// <inheritdoc />
        public override void PaintPath(in PdfPathEvent e)
        {
            Paints++;
            EventMismatches += Matches(e.State.Transform.E, _eventTranslation) ? 0 : 1;
            OperationMismatches += Matches(e.State.Transform.E, _operationTranslation) ? 0 : 1;
        }

        /// <summary>
        ///     Tells whether two translations are the same, to the tolerance of the sums the test makes.
        /// </summary>
        /// <param name="actual">The interpreter's translation.</param>
        /// <param name="mirrored">The device's translation.</param>
        /// <returns><see langword="true"/> when they agree.</returns>
        private static bool Matches(double actual, double mirrored) => Math.Abs(actual - mirrored) < 1e-9;

        /// <summary>
        ///     Counts an event whose depth is not the size of the event mirror.
        /// </summary>
        /// <param name="e">The event.</param>
        private void CheckDepth(in PdfStateEvent e) => DepthMismatches += e.Depth == _eventStack.Count ? 0 : 1;
    }

    /// <summary>
    ///     Proves that <c>q</c> and <c>Q</c> are reported as save and restore events with the stored depth, the saved
    ///     and restored state, the operator as the cause, and the location of the operation.
    /// </summary>
    [Fact]
    public void PdfContentInterpreter_Run_SaveRestore_EventsMirrorOperators()
    {
        // Arrange: a save, a translation, a nested save, and two restores
        var world = new ContentTestWorld();
        var device = new StateMirrorDevice();

        // Act: run the content
        new PdfContentInterpreter(device).Run(PdfContentParser.Parse("q 1 0 0 1 5 0 cm q Q Q"u8.ToArray()), world.Resources, world.Resolver, PdfMatrix.Identity, TestContext.Current.CancellationToken);

        // Assert: four events, in order, with the depth after each
        Assert.Equal(["begin Operations", "save 1 stored", "save 2 stored", "restore 1 applied", "restore 0 applied", "end Operations"], device.Log);

        // Assert: a save reports the state it saved (the translation of the second save is 5), a restore the state it
        // restored
        Assert.Equal([0.0, 5.0, 5.0, 0.0], device.Events.Select(e => e.State.Transform.E));
        Assert.All(device.Events, e => Assert.Equal(PdfStateEventCause.Operator, e.Cause));
        Assert.Equal([0, 2, 3, 4], device.Events.Select(e => e.Location.OperationIndex));
        Assert.Equal([true, true, false, false], device.Events.Select(e => e.IsStored));
        Assert.Equal([false, false, true, true], device.Events.Select(e => e.IsApplied));
        Assert.Equal(0, device.DepthMismatches);
    }

    /// <summary>
    ///     Proves that a <c>Q</c> without a <c>q</c> in the same content is an event that applies nothing, also when
    ///     the invoking content has states saved that the form's <c>Q</c> must not restore.
    /// </summary>
    [Fact]
    public void PdfContentInterpreter_Run_SaveRestore_UnbalancedRestore_AppliedFalse()
    {
        // Arrange: content that restores first, and a page that saves and draws a form that restores
        var world = new ContentTestWorld();
        world.AddResource("XObject", "Fm", ContentTestWorld.Stream("<< /Type /XObject /Subtype /Form /BBox [0 0 10 10] >>", "Q"));
        var device = new StateMirrorDevice();

        // Act: run both
        var interpreter = new PdfContentInterpreter(device);
        interpreter.Run(PdfContentParser.Parse("Q q Q"u8.ToArray()), world.Resources, world.Resolver, PdfMatrix.Identity, TestContext.Current.CancellationToken);
        var first = device.Log.ToArray();
        device.Log.Clear();
        interpreter.Run(PdfContentParser.Parse("q /Fm Do Q"u8.ToArray()), world.Resources, world.Resolver, PdfMatrix.Identity, TestContext.Current.CancellationToken);

        // Assert: the unbalanced Q is an event that applies nothing and leaves the depth at 0
        Assert.Equal(["begin Operations", "restore 0", "save 1 stored", "restore 0 applied", "end Operations"], first);

        // Assert: the form's Q cannot restore the page's state: it applies nothing and the depth stays 1
        Assert.Equal(["begin Operations", "save 1 stored", "begin Form", "restore 1", "end Form", "restore 0 applied", "end Operations"], device.Log);
        Assert.Equal(0, device.DepthMismatches);
    }

    /// <summary>
    ///     Proves the issue's scenario beyond the depth limit: 300 nested saves with a paint at every level. A device
    ///     that mirrors only the state events agrees with the interpreter's transformation at every paint; a mirror
    ///     derived from the <c>q</c> and <c>Q</c> operations diverges at the 44 restores that only cancel a save that
    ///     was not stored.
    /// </summary>
    [Fact]
    public void PdfContentInterpreter_Run_SaveRestore_ExcessSavesBeyondLimit_StoredFalseAndExcessRestoresNotApplied()
    {
        // Arrange: a paint, then 300 times (q, a translation by 1, a paint), then 300 times (Q, a paint); the default
        // limit stores 256 states
        var world = new ContentTestWorld();
        var content = new StringBuilder("0 0 1 1 re f ");
        for (var index = 0; index < 300; index++)
        {
            content.Append("q 1 0 0 1 1 0 cm 0 0 1 1 re f ");
        }

        for (var index = 0; index < 300; index++)
        {
            content.Append("Q 0 0 1 1 re f ");
        }

        var device = new StateMirrorDevice();
        var issues = new RecordingContentDevice();

        // Act: run the content
        new PdfContentInterpreter(device).Run(PdfContentParser.Parse(Encoding.Latin1.GetBytes(content.ToString())), world.Resources, world.Resolver, PdfMatrix.Identity, TestContext.Current.CancellationToken);
        new PdfContentInterpreter(issues).Run(PdfContentParser.Parse(Encoding.Latin1.GetBytes(content.ToString())), world.Resources, world.Resolver, PdfMatrix.Identity, TestContext.Current.CancellationToken);

        // Assert: 601 paints; the event mirror matches the interpreter at every one and every depth, and holds nothing
        // at the end
        Assert.Equal(601, device.Paints);
        Assert.Equal(0, device.EventMismatches);
        Assert.Equal(0, device.DepthMismatches);
        Assert.Equal(0, device.EventMirrorDepth);

        // Assert: the operation mirror is wrong at the 44 restores of saves that were not stored
        Assert.Equal(44, device.OperationMismatches);

        // Assert: 256 saves stored and 44 not; 256 restores applied and 44 not; the depth never exceeds the limit
        Assert.Equal(256, device.Events.Count(e => e.IsStored));
        Assert.Equal(256, device.Events.Count(e => e.IsApplied));
        Assert.Equal(256, device.Events.Max(e => e.Depth));
        Assert.Equal(44, device.Log.Count(line => line == "save 256"));
        Assert.Equal(44, device.Log.Count(line => line == "restore 256"));
        // Assert: the excess saves are reported once
        Assert.Single(issues.Issues, issue => issue.Kind == PdfContentIssueKind.StateDepthExceeded);
    }

    /// <summary>
    ///     Proves that the states a content stream leaves saved are restored with one event each, of cause frame end,
    ///     innermost first, before the content run ends: in a form and at the end of a page's operations.
    /// </summary>
    [Fact]
    public void PdfContentInterpreter_Run_SaveRestore_FrameEnd_UnwindsEachSavedStateOnce()
    {
        // Arrange: a form that saves twice and scales between the saves without restoring, drawn from a page that
        // saves, and ends its own content with two saves left
        var world = new ContentTestWorld();
        world.AddResource("XObject", "Fm", ContentTestWorld.Stream("<< /Type /XObject /Subtype /Form /BBox [0 0 10 10] >>", "q 1 0 0 1 2 0 cm q 1 0 0 1 3 0 cm"));
        var device = new StateMirrorDevice();

        // Act: run the page content
        new PdfContentInterpreter(device).Run(PdfContentParser.Parse("q /Fm Do Q q 1 0 0 1 7 0 cm q"u8.ToArray()), world.Resources, world.Resolver, PdfMatrix.Identity, TestContext.Current.CancellationToken);

        // Assert: the form's two states are restored (innermost first) before the form ends, and the page's two before
        // the page ends
        Assert.Equal(
            [
                "begin Operations",
                "save 1 stored",
                "begin Form",
                "save 2 stored",
                "save 3 stored",
                "restore 2 applied frame-end",
                "restore 1 applied frame-end",
                "end Form",
                "restore 0 applied",
                "save 1 stored",
                "save 2 stored",
                "restore 1 applied frame-end",
                "restore 0 applied frame-end",
                "end Operations",
            ],
            device.Log);

        // Assert: a frame-end restore reports the saved state it popped (the innermost save held the translation 2),
        // at the end of the content (operation index -1) of the form
        var innermost = device.Events[3];
        Assert.Equal(PdfStateEventCause.FrameEnd, innermost.Cause);
        Assert.Equal(2.0, innermost.State.Transform.E);
        Assert.Equal((PdfContentScopeKind.Form, -1), (innermost.Location.Scope.Kind, innermost.Location.OperationIndex));
        Assert.Equal(0, device.DepthMismatches);
        Assert.Equal(0, device.EventMirrorDepth);
    }

    /// <summary>
    ///     Proves that the state a root run's end-of-content event carries is the restored state after the frame-end
    ///     restores of an unbalanced <c>q</c>, not the state the content left mutated.
    /// </summary>
    [Fact]
    public void PdfContentInterpreter_Run_SaveRestore_FrameEnd_EndEventCarriesRestoredState()
    {
        // Arrange: root content that translates, saves, translates again, and never restores
        var world = new ContentTestWorld();
        var device = new StateMirrorDevice();

        // Act: run the content
        new PdfContentInterpreter(device).Run(PdfContentParser.Parse("1 0 0 1 4 0 cm q 1 0 0 1 3 0 cm"u8.ToArray()), world.Resources, world.Resolver, PdfMatrix.Identity, TestContext.Current.CancellationToken);

        // Assert: the end event has the state of the save (translation 4), as the frame-end restore reported it
        Assert.Equal([4.0], device.EndTranslations);
        Assert.Equal(4.0, device.Events[^1].State.Transform.E);
    }

    /// <summary>
    ///     Proves that the state events are raised when the options do not report operations, which is when a device
    ///     most needs them.
    /// </summary>
    [Fact]
    public void PdfContentInterpreter_Run_SaveRestore_StateEventsRaisedWithReportOperationsOff()
    {
        // Arrange: content with a save and a restore, and options that report no operations
        var world = new ContentTestWorld();
        var device = new StateMirrorDevice();
        var options = new PdfInterpreterOptions { ReportOperations = false };

        // Act: run the content
        new PdfContentInterpreter(device, options).Run(PdfContentParser.Parse("q Q"u8.ToArray()), world.Resources, world.Resolver, PdfMatrix.Identity, TestContext.Current.CancellationToken);

        // Assert: both events arrive
        Assert.Equal(["begin Operations", "save 1 stored", "restore 0 applied", "end Operations"], device.Log);
    }

    /// <summary>
    ///     A device that runs content with a second interpreter that shares a cache, from inside its first paint.
    /// </summary>
    /// <param name="cache">The cache the second interpreter shares, or null to give it a cache of its own.</param>
    /// <param name="world">The world with the resources of the nested content.</param>
    /// <param name="nestedContent">The nested content.</param>
    /// <param name="nestedOptions">The options of the second interpreter, or null for the defaults.</param>
    private sealed class NestingDevice(PdfInterpreterCache? cache, ContentTestWorld world, string nestedContent, PdfInterpreterOptions? nestedOptions = null) : PdfContentDevice
    {
        /// <summary>
        ///     Gets the glyphs of the outer run.
        /// </summary>
        public List<PdfGlyphEvent> Glyphs { get; } = [];

        /// <summary>
        ///     Gets the issues of the outer run.
        /// </summary>
        public List<PdfContentIssue> Issues { get; } = [];

        /// <summary>
        ///     Gets the device of the nested run.
        /// </summary>
        public RecordingContentDevice Nested { get; } = new();

        /// <summary>
        ///     Gets the text of the outer run.
        /// </summary>
        public string Text => string.Concat(Glyphs.Select(glyph => glyph.Unicode ?? "?"));

        /// <inheritdoc />
        public override void ShowGlyph(in PdfGlyphEvent e) => Glyphs.Add(e);

        /// <inheritdoc />
        public override void ReportIssue(PdfContentIssue issue) => Issues.Add(issue);

        /// <inheritdoc />
        public override void PaintPath(in PdfPathEvent e)
        {
            if (Nested.ContentBegun.Count > 0)
            {
                return;
            }

            var interpreter = cache is null ? new PdfContentInterpreter(Nested, nestedOptions) : new PdfContentInterpreter(Nested, nestedOptions, cache);
            interpreter.Run(PdfContentParser.Parse(Encoding.Latin1.GetBytes(nestedContent)), world.Resources, world.Resolver, PdfMatrix.Identity);
        }
    }

    /// <summary>
    ///     Proves that a second interpreter created inside a device callback with the same cache reuses the fonts of
    ///     the run it was started from, and the run it was started from reuses the fonts the nested run loaded.
    /// </summary>
    [Fact]
    public void PdfContentInterpreter_Cache_NestedRun_SharesFontInstance()
    {
        // Arrange: two fonts; the outer run shows F1, paints (which starts the nested run, showing F1 and F2), then
        // shows F2
        var world = WorldWithFont();
        world.AddResource("Font", "F2", ContentTestWorld.TestFont(250));
        var cache = new PdfInterpreterCache();
        var device = new NestingDevice(cache, world, "BT /F1 10 Tf (A) Tj /F2 10 Tf (B) Tj ET");

        // Act: run the outer content
        new PdfContentInterpreter(device, null, cache).Run(
            PdfContentParser.Parse("BT /F1 10 Tf (A) Tj ET 0 0 1 1 re f BT /F2 10 Tf (B) Tj ET"u8.ToArray()),
            world.Resources,
            world.Resolver,
            PdfMatrix.Identity,
            TestContext.Current.CancellationToken);

        // Assert: the nested run found F1 loaded by the outer run, and the outer run found F2 loaded by the nested run
        Assert.Equal("AB", device.Text);
        Assert.Equal("AB", device.Nested.Text);
        Assert.Same(device.Glyphs[0].Font, device.Nested.Glyphs[0].Font);
        Assert.Same(device.Glyphs[1].Font, device.Nested.Glyphs[1].Font);
        Assert.NotSame(device.Glyphs[0].Font, device.Glyphs[1].Font);
        Assert.Empty(device.Issues);
    }

    /// <summary>
    ///     Proves that interpreters that do not share a cache each decode the fonts they use, also when one runs from
    ///     inside a callback of the other.
    /// </summary>
    [Fact]
    public void PdfContentInterpreter_Cache_SeparateInstancesWithoutCache_LoadSeparately()
    {
        // Arrange: one font and a nested run without a shared cache
        var world = WorldWithFont();
        var device = new NestingDevice(null, world, "BT /F1 10 Tf (A) Tj ET");

        // Act: run the outer content
        new PdfContentInterpreter(device).Run(
            PdfContentParser.Parse("BT /F1 10 Tf (A) Tj ET 0 0 1 1 re f"u8.ToArray()),
            world.Resources,
            world.Resolver,
            PdfMatrix.Identity,
            TestContext.Current.CancellationToken);

        // Assert: each interpreter decoded the font itself
        Assert.Equal(("A", "A"), (device.Text, device.Nested.Text));
        Assert.NotSame(device.Glyphs[0].Font, device.Nested.Glyphs[0].Font);
    }

    /// <summary>
    ///     Proves that a nested run with a larger font limit does not replace the font limit of the run it was
    ///     started from: the outer run still has only what its own limit leaves.
    /// </summary>
    [Fact]
    public void PdfContentInterpreter_Cache_NestedRun_DoesNotResetOuterFontBudget()
    {
        // Arrange: fonts D1 to D3 with a Flate ToUnicode CMap each that maps A to X and decodes to 100,000 bytes; the
        // outer limit of 150,000 bytes fits one of them, the nested run has the default limit
        var world = new ContentTestWorld();
        var cmap = Encoding.Latin1.GetBytes(
            "/CIDInit /ProcSet findresource begin 12 dict begin begincmap 1 begincodespacerange <00> <FF> " +
            "endcodespacerange 1 beginbfchar <41> <0058> endbfchar endcmap end end".PadRight(100_000));
        for (var index = 1; index <= 3; index++)
        {
            var font = ContentTestWorld.TestFont();
            font["ToUnicode"] = world.Add(new PdfStream(ContentTestWorld.Dictionary("<< /Filter /FlateDecode >>"), TestEncoders.ZlibCompress(cmap)));
            world.AddResource("Font", $"D{index}", font);
        }

        var cache = new PdfInterpreterCache();
        var device = new NestingDevice(cache, world, "BT /D3 1 Tf (A) Tj ET");

        // Act: the outer run loads D1, starts the nested run (which loads D3), then shows D2
        new PdfContentInterpreter(device, new PdfInterpreterOptions { MaxFontBytes = 150_000 }, cache).Run(
            PdfContentParser.Parse("BT /D1 1 Tf (A) Tj ET 0 0 1 1 re f BT /D2 1 Tf (A) Tj ET"u8.ToArray()),
            world.Resources,
            world.Resolver,
            PdfMatrix.Identity,
            TestContext.Current.CancellationToken);

        // Assert: the nested run had its own, ample budget; the outer run still had 50,000 bytes left, so D2 is loaded
        // without its CMap and reported naming the limit
        Assert.Equal("X", device.Nested.Text);
        Assert.Equal("XA", device.Text);
        Assert.Single(device.Issues, issue => issue.Message.Contains("MaxFontBytes", StringComparison.Ordinal));
        Assert.Empty(device.Nested.Issues);
    }

    /// <summary>
    ///     Proves that a null device is refused and a null cache means a cache of the interpreter's own.
    /// </summary>
    [Fact]
    public void PdfContentInterpreter_Cache_NullArgument_PrivateCacheAndNullDeviceThrows()
    {
        // Arrange: a device
        var device = new RecordingContentDevice();

        // Act / Assert: a null cache is allowed and a null device is refused
        Assert.NotNull(new PdfContentInterpreter(device, null, null));
        var missing = Assert.Throws<ArgumentNullException>(() => new PdfContentInterpreter(null!, null, new PdfInterpreterCache()));
        Assert.Equal("device", missing.ParamName);
    }

    /// <summary>
    ///     Proves that the constructor shapes that predate the cache parameter still compile and select the constructor
    ///     with a cache of its own: a device alone, and a device with null options.
    /// </summary>
    [Fact]
    public void PdfContentInterpreter_Cache_ExistingConstructorShapes_StillBind()
    {
        // Arrange: a device and content that shows a glyph
        var world = WorldWithFont();
        var operations = PdfContentParser.Parse("BT /F1 10 Tf (A) Tj ET"u8.ToArray());

        // Act: create interpreters the way callers did before the cache parameter existed
        var alone = new PdfContentInterpreter(new RecordingContentDevice());
        var nullOptions = new PdfContentInterpreter(new RecordingContentDevice(), null);
        var withOptions = new PdfContentInterpreter(new RecordingContentDevice(), new PdfInterpreterOptions { SkipInvisibleText = true });
        foreach (var interpreter in new[] { alone, nullOptions, withOptions })
        {
            interpreter.Run(operations, world.Resources, world.Resolver, PdfMatrix.Identity, TestContext.Current.CancellationToken);
        }

        // Assert: they use the default options, or the ones given
        Assert.Same(PdfInterpreterOptions.Default, alone.Options);
        Assert.Same(PdfInterpreterOptions.Default, nullOptions.Options);
        Assert.True(withOptions.Options.SkipInvisibleText);
    }

    /// <summary>
    ///     Proves that a device cannot start a run of the interpreter that is running it, and that the error points
    ///     to the shared cache as the way to run nested content.
    /// </summary>
    [Fact]
    public void PdfContentInterpreter_Run_SameInstanceFromDevice_ThrowsInvalidOperationNamingCache()
    {
        // Arrange: a device that runs its own interpreter again from the glyph event
        var world = WorldWithFont();
        var reentering = new MisbehavingDevice();
        var interpreter = new PdfContentInterpreter(reentering);
        reentering.Interpreter = interpreter;

        // Act: run content that shows a glyph
        var exception = Assert.Throws<InvalidOperationException>(() =>
            interpreter.Run(PdfContentParser.Parse("BT /F1 10 Tf (A) Tj ET"u8.ToArray()), world.Resources, world.Resolver, PdfMatrix.Identity, TestContext.Current.CancellationToken));

        // Assert: the message names the cache
        Assert.Contains(nameof(PdfInterpreterCache), exception.Message, StringComparison.Ordinal);
    }

    /// <summary>
    ///     Proves that text in each clipping rendering mode (4 to 7) is reported with its glyphs: the very events given
    ///     to the device, in order, per text object, while the path still holds the estimated boxes.
    /// </summary>
    [Theory]
    [InlineData(4)]
    [InlineData(5)]
    [InlineData(6)]
    [InlineData(7)]
    public void PdfContentInterpreter_Run_TextClipModes_ClipEventCarriesGlyphs(int mode)
    {
        // Arrange: the test font and two text objects in a clipping mode
        var world = WorldWithFont();

        // Act: show A in the first object and B and C in the second
        var device = world.Run($"BT /F1 10 Tf {mode} Tr (A) Tj ET BT {mode} Tr 20 0 Td (BC) Tj ET");

        // Assert: two text clips, each with the glyphs of its text object, equal to the glyph events shown
        Assert.Equal([PdfClipKind.Text, PdfClipKind.Text], device.Clips.Select(clip => clip.Kind));
        Assert.Equal(3, device.Glyphs.Count);
        Assert.Equal([device.Glyphs[0]], device.Clips[0].Glyphs);
        Assert.Equal([device.Glyphs[1], device.Glyphs[2]], device.Clips[1].Glyphs);
        Assert.All(device.Clips.SelectMany(clip => clip.Glyphs!), glyph => Assert.Equal((PdfTextRenderingMode)mode, glyph.RenderingMode));

        // Assert: the path keeps one estimated box per glyph, its quad
        var second = device.Clips[1];
        Assert.Equal(8, Points(second.Path).Count);
        Assert.Equal(
            [second.Glyphs![0].Quad.BottomLeft, second.Glyphs[0].Quad.BottomRight, second.Glyphs[0].Quad.TopRight, second.Glyphs[0].Quad.TopLeft],
            Points(second.Path).Take(4));
    }

    /// <summary>
    ///     Proves that clips that do not come from text carry no glyphs.
    /// </summary>
    [Fact]
    public void PdfContentInterpreter_Run_NonTextClip_GlyphsNull()
    {
        // Arrange: a path clip and a form whose bounding box clips
        var world = new ContentTestWorld();
        world.AddResource("XObject", "Fm", ContentTestWorld.Stream("<< /Type /XObject /Subtype /Form /BBox [0 0 10 10] >>", "0 0 1 1 re f"));

        // Act: clip to a path, then draw the form
        var device = world.Run("0 0 5 5 re W n /Fm Do");

        // Assert: both clips have no glyphs
        Assert.Equal([PdfClipKind.Path, PdfClipKind.FormBoundingBox], device.Clips.Select(clip => clip.Kind));
        Assert.All(device.Clips, clip => Assert.Null(clip.Glyphs));
    }

    /// <summary>
    ///     A device that overrides <see cref="PdfContentDevice.AfterOperation"/> and records, in order, the
    ///     operations before and after they run (with the fill color) and the ends of content runs.
    /// </summary>
    private sealed class ExecutedOperationDevice : PdfContentDevice
    {
        /// <summary>Gets the lines recorded, such as <c>before cs /DeviceGray 0</c> or <c>after cs /CS0 1 True</c>.</summary>
        public List<string> Lines { get; } = [];

        /// <inheritdoc />
        public override void BeforeOperation(in PdfOperationEvent e) =>
            Lines.Add($"before {e.Operation.Operator} {e.State.FillColor} {e.IsExecuted}");

        /// <inheritdoc />
        public override void AfterOperation(in PdfOperationEvent e) =>
            Lines.Add($"after {e.Operation.Operator} {e.State.FillColor} {e.IsExecuted}");

        /// <inheritdoc />
        public override void EndContent(in PdfContentScopeEvent e) => Lines.Add($"end {e.Scope.Kind}");
    }

    /// <summary>
    ///     Proves that <c>AfterOperation</c> reports every operation after it ran, with the state it produced (where
    ///     <c>Operation</c> has the state before), that skipped operations are reported as not executed with the state
    ///     unchanged, that a <c>Do</c> is reported after the form's content run, and that a device that does not
    ///     override the method is not asked.
    /// </summary>
    [Fact]
    public void PdfContentInterpreter_Run_AfterOperation_ReportsResultingStateAfterTheOperation()
    {
        // Arrange: a Separation space, a form that sets its own color, and a device that overrides the event
        var world = new ContentTestWorld();
        world.AddResource("ColorSpace", "CS0", ContentTestWorld.Parse("[/Separation /Spot /DeviceCMYK << >>]"));
        world.AddResource("XObject", "Fm1", ContentTestWorld.Stream("<< /Type /XObject /Subtype /Form /BBox [0 0 10 10] >>", "1 0 0 rg"));
        var device = new ExecutedOperationDevice();

        // Act: select the space, set a gray, draw the form, an unknown operator, and a width with a name operand
        new PdfContentInterpreter(device).Run(
            PdfContentParser.Parse(Encoding.Latin1.GetBytes("/CS0 cs 0.25 g /Fm1 Do xyz /Bad w")),
            world.Resources,
            world.Resolver,
            PdfMatrix.Identity,
            TestContext.Current.CancellationToken);

        // Assert: the state before and after each operation; the form's own color never shows after its Do
        Assert.Equal(
            [
                "before cs /DeviceGray 0 False",
                "after cs /CS0 1 True",
                "before g /CS0 1 False",
                "after g /DeviceGray 0.25 True",
                "before Do /DeviceGray 0.25 False",
                "before rg /DeviceGray 0.25 False",
                "after rg /DeviceRGB 1 0 0 True",
                "end Form",
                "after Do /DeviceGray 0.25 True",
                "before xyz /DeviceGray 0.25 False",
                "after xyz /DeviceGray 0.25 False",
                "before w /DeviceGray 0.25 False",
                "after w /DeviceGray 0.25 False",
                "end Operations",
            ],
            device.Lines);

        // Assert: only a device that overrides the method observes executed operations, and not when operations are
        // not reported
        Assert.True(device.ObservesExecutedOperations);
        Assert.False(new RecordingContentDevice().ObservesExecutedOperations);
        var silent = new ExecutedOperationDevice();
        new PdfContentInterpreter(silent, new PdfInterpreterOptions { ReportOperations = false }).Run(
            PdfContentParser.Parse("0 g"u8.ToArray()), world.Resources, world.Resolver, PdfMatrix.Identity, TestContext.Current.CancellationToken);
        Assert.DoesNotContain(silent.Lines, line => line.StartsWith("after", StringComparison.Ordinal));
    }

    /// <summary>
    ///     Proves that every limit of the interpreter options is validated when it is set: a negative value is refused
    ///     by the <c>init</c> accessor, zero is accepted, and the default options are one shared instance.
    /// </summary>
    [Fact]
    public void PdfInterpreterOptions_Limits_NegativeRefusedWhenSetZeroAccepted()
    {
        // Act / Assert: each limit refuses a negative value as it is set
        Assert.Throws<ArgumentOutOfRangeException>(() => new PdfInterpreterOptions { MaxStateDepth = -1 });
        Assert.Throws<ArgumentOutOfRangeException>(() => new PdfInterpreterOptions { MaxFormDepth = -1 });
        Assert.Throws<ArgumentOutOfRangeException>(() => new PdfInterpreterOptions { MaxType3Depth = -1 });
        Assert.Throws<ArgumentOutOfRangeException>(() => new PdfInterpreterOptions { MaxOperations = -1 });
        Assert.Throws<ArgumentOutOfRangeException>(() => new PdfInterpreterOptions { MaxGlyphs = -1 });

        // Assert: zero is a valid limit, the other values are kept, and the defaults are shared
        var zero = new PdfInterpreterOptions { MaxStateDepth = 0, MaxOperations = 0, MaxFontBytes = 0 };
        Assert.Equal((0, 0L, 0L, 32), (zero.MaxStateDepth, zero.MaxOperations, zero.MaxFontBytes, zero.MaxFormDepth));
        Assert.Same(PdfInterpreterOptions.Default, PdfInterpreterOptions.Default);
        Assert.Equal(256, PdfInterpreterOptions.Default.MaxStateDepth);
    }
}
