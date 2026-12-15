using System.Text;
using DemaConsulting.PdfKit.Core.Tests.TestSupport;
using DemaConsulting.PdfKit.Objects;

namespace DemaConsulting.PdfKit.Core.Tests.Interpretation;

/// <summary>
///     Unit tests for the PdfInterpreterBudget and PdfRunStatistics types and the way PdfContentInterpreter charges them.
/// </summary>
/// <remarks>
///     <para>
///         Content is hand-written content-stream text with known counts: the expected statistics are counted from the
///         text in each test, not read back from the interpreter. Fonts carry a Flate ToUnicode CMap of 100,000 decoded
///         bytes, so the font bytes of a load are known exactly.
///     </para>
/// </remarks>
public class PdfInterpreterBudgetTests
{
    /// <summary>
    ///     The dictionary of a form XObject.
    /// </summary>
    private const string FormDictionary = "<< /Type /XObject /Subtype /Form /BBox [0 0 100 100] >>";

    /// <summary>
    ///     The decoded CMap of every test font: it maps A to X, and is padded to 100,000 bytes.
    /// </summary>
    private static readonly byte[] CMap = Encoding.Latin1.GetBytes(
        ("/CIDInit /ProcSet findresource begin 12 dict begin begincmap 1 begincodespacerange <00> <FF> " +
         "endcodespacerange 1 beginbfchar <41> <0058> endbfchar endcmap end end").PadRight(100_000));

    /// <summary>
    ///     Gets the decoded size of the CMap of every test font.
    /// </summary>
    private static int CMapBytes => CMap.Length;

    /// <summary>
    ///     A device that runs content with a second interpreter, from inside its first path painting, with the options
    ///     and cache it is given, and keeps that interpreter's statistics.
    /// </summary>
    /// <param name="options">The options of the nested interpreter.</param>
    /// <param name="cache">The cache of the nested interpreter.</param>
    /// <param name="world">The world with the resources.</param>
    /// <param name="nestedContent">The content of the nested run.</param>
    private sealed class NestedRunDevice(PdfInterpreterOptions options, PdfInterpreterCache cache, ContentTestWorld world, string nestedContent) : PdfContentDevice
    {
        /// <summary>
        ///     Gets the device of the nested run.
        /// </summary>
        public RecordingContentDevice Nested { get; } = new();

        /// <summary>
        ///     Gets the statistics of the nested run, or null when none ran.
        /// </summary>
        public PdfRunStatistics? NestedStatistics { get; private set; }

        /// <summary>
        ///     Gets the issues of the outer run.
        /// </summary>
        public List<PdfContentIssue> Issues { get; } = [];

        /// <inheritdoc />
        public override void ReportIssue(PdfContentIssue issue) => Issues.Add(issue);

        /// <inheritdoc />
        public override void PaintPath(in PdfPathEvent e)
        {
            if (NestedStatistics is not null)
            {
                return;
            }

            var nested = new PdfContentInterpreter(Nested, options, cache);
            nested.Run(PdfContentParser.Parse(Encoding.Latin1.GetBytes(nestedContent)), world.Resources, world.Resolver, PdfMatrix.Identity, TestContext.Current.CancellationToken);
            NestedStatistics = nested.Statistics;
        }
    }

    /// <summary>
    ///     Builds a world whose resources hold fonts <c>/D1</c> and <c>/D2</c>, each with its own Flate ToUnicode CMap
    ///     that maps A to X and decodes to <see cref="CMapBytes"/> bytes.
    /// </summary>
    /// <returns>The world.</returns>
    private static ContentTestWorld WorldWithCMapFonts()
    {
        var world = new ContentTestWorld();
        for (var index = 1; index <= 2; index++)
        {
            var font = ContentTestWorld.TestFont();
            font["ToUnicode"] = world.Add(new PdfStream(ContentTestWorld.Dictionary("<< /Filter /FlateDecode >>"), TestEncoders.ZlibCompress(CMap)));
            world.AddResource("Font", $"D{index}", font);
        }

        return world;
    }

    /// <summary>
    ///     Proves that a budget made from options takes their limits as totals, that explicit totals default to
    ///     unlimited, that it starts unspent, and that a negative total or a null option is refused.
    /// </summary>
    [Fact]
    public void PdfInterpreterBudget_Create_FromOptionsOrExplicitTotals_StartsUnspent()
    {
        // Arrange: options with distinct limits
        var options = new PdfInterpreterOptions
        {
            MaxContentBytes = 1,
            MaxContentValues = 2,
            MaxFontBytes = 3,
            MaxOperations = 4,
            MaxGlyphs = 5,
            MaxImages = 6,
            MaxShadings = 7,
            MaxPathSegments = 8,
        };

        // Act: create from the options, from two explicit totals, and without arguments
        var fromOptions = new PdfInterpreterBudget(options);
        var explicitTotals = new PdfInterpreterBudget(maxOperations: 10, maxGlyphs: 20);
        var unlimited = new PdfInterpreterBudget();

        // Assert: the totals are the limits, everything is left, and nothing is consumed
        var expected = new PdfRunStatistics(1, 2, 3, 4, 5, 6, 7, 8);
        Assert.Equal(expected, fromOptions.Limits);
        Assert.Equal(expected, fromOptions.Remaining);
        Assert.Equal(default, fromOptions.Consumed);
        Assert.Equal((10L, 20L, long.MaxValue), (explicitTotals.Limits.Operations, explicitTotals.Limits.Glyphs, explicitTotals.Limits.PathSegments));
        Assert.Equal(long.MaxValue, unlimited.Limits.ContentBytes);

        // Assert: a negative total and a null option are refused
        Assert.Throws<ArgumentOutOfRangeException>(() => new PdfInterpreterBudget(maxFontBytes: -1));
        Assert.Throws<ArgumentNullException>(() => new PdfInterpreterBudget((PdfInterpreterOptions)null!));
    }

    /// <summary>
    ///     Proves that a nested run and the run it started from draw on one budget and stop at its total: the outer
    ///     run stops with the issue of its operation limit, naming the option and the total of the budget.
    /// </summary>
    [Fact]
    public void PdfInterpreterBudget_NestedRuns_StopAtSharedTotal()
    {
        // Arrange: a budget of 10 operations; the outer content has 8 operations (re f four times) and runs the nested
        // content of 6 operations (q Q three times) when the first f paints, after 2 operations
        var budget = new PdfInterpreterBudget(maxOperations: 10);
        var options = new PdfInterpreterOptions { SharedBudget = budget };
        var cache = new PdfInterpreterCache();
        var world = new ContentTestWorld();
        var device = new NestedRunDevice(options, cache, world, "q Q q Q q Q");
        var outer = new PdfContentInterpreter(device, options, cache);

        // Act: run the outer content
        outer.Run(PdfContentParser.Parse("0 0 1 1 re f 0 0 1 1 re f 0 0 1 1 re f 0 0 1 1 re f"u8.ToArray()), world.Resources, world.Resolver, PdfMatrix.Identity, TestContext.Current.CancellationToken);

        // Assert: the nested run did its 6 operations and the outer run 2 + 2 before the budget was spent
        Assert.Equal(6, device.NestedStatistics!.Value.Operations);
        Assert.Equal(4, outer.Statistics.Operations);
        Assert.Equal((10L, 0L), (budget.Consumed.Operations, budget.Remaining.Operations));

        // Assert: the outer run stopped with the issue of the operation limit, naming the budget's total
        var issue = Assert.Single(device.Issues);
        Assert.Equal((PdfContentIssueKind.OperationLimitReached, "MaxOperations", 10L), (issue.Kind, issue.LimitName, issue.LimitValue));
        Assert.Contains("shared budget", issue.Message, StringComparison.Ordinal);
    }

    /// <summary>
    ///     Proves that the per-run limits still apply under a budget: the effective limit is the smaller of the run's
    ///     limit and what the budget has left, and work a run limit refuses is not taken from the budget.
    /// </summary>
    [Fact]
    public void PdfInterpreterBudget_PerRunLimit_StillAppliesAndTakesNothingWhenRefused()
    {
        // Arrange: a roomy budget and a run limit of 3 operations
        var budget = new PdfInterpreterBudget(maxOperations: 1_000);
        var world = new ContentTestWorld();
        var options = new PdfInterpreterOptions { SharedBudget = budget, MaxOperations = 3 };

        // Act: run 5 operations
        var device = new RecordingContentDevice();
        var interpreter = new PdfContentInterpreter(device, options);
        interpreter.Run(PdfContentParser.Parse("q Q q Q q"u8.ToArray()), world.Resources, world.Resolver, PdfMatrix.Identity, TestContext.Current.CancellationToken);

        // Assert: the run stopped at its own limit, naming it, and only the 3 operations done were taken
        var issue = Assert.Single(device.Issues);
        Assert.Equal(("MaxOperations", 3L), (issue.LimitName, issue.LimitValue));
        Assert.DoesNotContain("shared budget", issue.Message, StringComparison.Ordinal);
        Assert.Equal(3, interpreter.Statistics.Operations);
        Assert.Equal(3, budget.Consumed.Operations);
    }

    /// <summary>
    ///     Proves that glyphs, path segments, and images are charged to the budget and stop a run with the codes and
    ///     limit names of the run limits.
    /// </summary>
    [Fact]
    public void PdfInterpreterBudget_GlyphsPathSegmentsAndImages_StopAtSharedTotals()
    {
        // Arrange: a budget of 2 glyphs, 1 path segment, and 1 image
        var budget = new PdfInterpreterBudget(maxGlyphs: 2, maxPathSegments: 1, maxImages: 1);
        var world = new ContentTestWorld();
        world.AddResource("Font", "F1", ContentTestWorld.TestFont());
        var options = new PdfInterpreterOptions { SharedBudget = budget };

        // Act: show 3 glyphs, then paint two rectangles (a rectangle is one path segment), then paint two inline
        // images, each in a run of its own
        var glyphs = new RecordingContentDevice();
        new PdfContentInterpreter(glyphs, options).Run(PdfContentParser.Parse("BT /F1 10 Tf (ABC) Tj ET"u8.ToArray()), world.Resources, world.Resolver, PdfMatrix.Identity, TestContext.Current.CancellationToken);
        var paths = new RecordingContentDevice();
        var pathInterpreter = new PdfContentInterpreter(paths, options);
        pathInterpreter.Run(PdfContentParser.Parse("0 0 1 1 re f 0 0 1 1 re f"u8.ToArray()), world.Resources, world.Resolver, PdfMatrix.Identity, TestContext.Current.CancellationToken);
        var images = new RecordingContentDevice();
        new PdfContentInterpreter(images, options).Run(
            PdfContentParser.Parse("BI /W 1 /H 1 /CS /G /BPC 8 ID \0 EI q BI /W 1 /H 1 /CS /G /BPC 8 ID \0 EI Q"u8.ToArray()),
            world.Resources,
            world.Resolver,
            PdfMatrix.Identity,
            TestContext.Current.CancellationToken);

        // Assert: each run stopped at the shared total of its limit, with that limit's name
        Assert.Equal(2, glyphs.Glyphs.Count);
        Assert.Equal(("MaxGlyphs", 2L), (glyphs.Issues[^1].LimitName, glyphs.Issues[^1].LimitValue));
        Assert.Single(paths.Paths);
        Assert.Equal(("MaxPathSegments", 1L), (paths.Issues[^1].LimitName, paths.Issues[^1].LimitValue));
        Assert.Single(images.Images);
        Assert.Equal(("MaxImages", 1L), (images.Issues[^1].LimitName, images.Issues[^1].LimitValue));

        // Assert: the budget holds what was done, never more than its totals
        Assert.Equal((2L, 1L, 1L), (budget.Consumed.Glyphs, budget.Consumed.PathSegments, budget.Consumed.Images));
        Assert.Equal(paths.Paths.Sum(path => path.Path.Segments.Count), pathInterpreter.Statistics.PathSegments);
    }

    /// <summary>
    ///     Proves that content bytes and parsed content values are charged to the budget: a form that no longer fits is
    ///     skipped with the decoded-size code and <c>MaxContentBytes</c>, or the exceeded-limit code and
    ///     <c>MaxContentValues</c>, naming the budget's total.
    /// </summary>
    [Fact]
    public void PdfInterpreterBudget_ContentBytesAndValues_SkipFormsThatDoNotFit()
    {
        // Arrange: a form of 100 bytes and its parsed units, and a budget with room for one form and a half
        var world = new ContentTestWorld();
        var content = "q Q ".PadRight(100, ' ');
        var form = ContentTestWorld.Stream(FormDictionary, content);
        var parser = new PdfContentParser(Encoding.Latin1.GetBytes(content), long.MaxValue);
        parser.ReadAll();
        var units = parser.ValuesUsed;
        var byBytes = new PdfInterpreterBudget(maxContentBytes: 150);
        var byValues = new PdfInterpreterBudget(maxContentValues: units + 1);

        // Act: run the form twice against each budget
        var bytesDevice = new RecordingContentDevice();
        var byteInterpreter = new PdfContentInterpreter(bytesDevice, new PdfInterpreterOptions { SharedBudget = byBytes });
        byteInterpreter.RunForm(form, world.Resolver, PdfMatrix.Identity, cancellationToken: TestContext.Current.CancellationToken);
        var firstBytes = byteInterpreter.Statistics;
        byteInterpreter.RunForm(form, world.Resolver, PdfMatrix.Identity, cancellationToken: TestContext.Current.CancellationToken);
        var valuesDevice = new RecordingContentDevice();
        var valueInterpreter = new PdfContentInterpreter(valuesDevice, new PdfInterpreterOptions { SharedBudget = byValues });
        valueInterpreter.RunForm(form, world.Resolver, PdfMatrix.Identity, cancellationToken: TestContext.Current.CancellationToken);
        valueInterpreter.RunForm(form, world.Resolver, PdfMatrix.Identity, cancellationToken: TestContext.Current.CancellationToken);

        // Assert: the first run decoded 100 bytes; the second found 50 left and skipped the form naming the total
        Assert.Equal(100, firstBytes.ContentBytes);
        var bytesIssue = Assert.Single(bytesDevice.Issues);
        Assert.Equal((PdfErrorCodes.LimitDecodedSize, "MaxContentBytes", 150L), (bytesIssue.Code, bytesIssue.LimitName, bytesIssue.LimitValue));
        Assert.Equal(150, byBytes.Consumed.ContentBytes);

        // Assert: the second form needed more value units than the one left over and was skipped naming the total
        var valuesIssue = Assert.Single(valuesDevice.Issues);
        Assert.Equal((PdfErrorCodes.LimitExceeded, "MaxContentValues", units + 1), (valuesIssue.Code, valuesIssue.LimitName, valuesIssue.LimitValue));
        Assert.Equal(units + 1, byValues.Consumed.ContentValues);
    }

    /// <summary>
    ///     Proves that the statistics of a run are exact counts of the work of a known document, and are final after the
    ///     run and restarted by the next run of the same interpreter.
    /// </summary>
    [Fact]
    public void PdfRunStatistics_KnownDocument_EqualsTheWorkDone()
    {
        // Arrange: a form whose content has 9 operations, 2 glyphs, and one rectangle
        var world = new ContentTestWorld();
        world.AddResource("Font", "F1", ContentTestWorld.TestFont());
        var content = "q 1 0 0 1 0 0 cm 0 0 10 10 re f BT /F1 10 Tf (AB) Tj ET Q";
        var dictionary = ContentTestWorld.Dictionary(FormDictionary);
        dictionary["Resources"] = world.Resources;
        var form = new PdfStream(dictionary, Encoding.Latin1.GetBytes(content));
        var parser = new PdfContentParser(Encoding.Latin1.GetBytes(content), long.MaxValue);
        parser.ReadAll();
        var device = new RecordingContentDevice();
        var interpreter = new PdfContentInterpreter(device);

        // Act: read the statistics before, after the first run, and after a second run
        var before = interpreter.Statistics;
        interpreter.RunForm(form, world.Resolver, PdfMatrix.Identity, cancellationToken: TestContext.Current.CancellationToken);
        var first = interpreter.Statistics;
        var segments = device.Paths.Sum(path => path.Path.Segments.Count) + device.Clips.Sum(clip => clip.Path.Segments.Count);
        var firstGlyphs = device.Glyphs.Count;
        interpreter.RunForm(form, world.Resolver, PdfMatrix.Identity, cancellationToken: TestContext.Current.CancellationToken);
        var second = interpreter.Statistics;
        var glyphs = device.Glyphs.Count;

        // Assert: nothing before a run
        Assert.Equal(default, before);

        // Assert: the counts equal the work: the content length, the parser's value units, the operations written in
        // the content, the glyphs the device received, the segments of the painted rectangle and of the clip of the
        // form's bounding box, and no image, shading, or font bytes
        var expected = new PdfRunStatistics(
            content.Length,
            parser.ValuesUsed,
            0,
            9,
            2,
            0,
            0,
            segments);
        Assert.Equal(expected, first);
        Assert.Equal((2, 4), (firstGlyphs, glyphs));
        Assert.True(segments > 0);

        // Assert: the second run starts from zero and counts the same work, not the sum of both runs
        Assert.Equal(first, second);
    }

    /// <summary>
    ///     Proves that a font is charged to the budget once, in the run that loads it: the exact decoded bytes of its
    ///     streams, not again when another run or interpreter that shares the cache uses it.
    /// </summary>
    [Fact]
    public void PdfInterpreterBudget_FontBytes_ChargedOnceAcrossRunsAndInterpreters()
    {
        // Arrange: a font whose CMap decodes to 100,000 bytes, a budget of 1,000,000 font bytes, and a shared cache
        var world = WorldWithCMapFonts();
        var budget = new PdfInterpreterBudget(maxFontBytes: 1_000_000);
        var options = new PdfInterpreterOptions { SharedBudget = budget };
        var cache = new PdfInterpreterCache();
        var content = PdfContentParser.Parse("BT /D1 1 Tf (A) Tj ET"u8.ToArray());
        var first = new PdfContentInterpreter(new RecordingContentDevice(), options, cache);
        var second = new PdfContentInterpreter(new RecordingContentDevice(), options, cache);

        // Act: use the font in a run, in another run of the same interpreter, and in a run of another interpreter
        first.Run(content, world.Resources, world.Resolver, PdfMatrix.Identity, TestContext.Current.CancellationToken);
        var firstRun = first.Statistics;
        first.Run(content, world.Resources, world.Resolver, PdfMatrix.Identity, TestContext.Current.CancellationToken);
        var secondRun = first.Statistics;
        second.Run(content, world.Resources, world.Resolver, PdfMatrix.Identity, TestContext.Current.CancellationToken);

        // Assert: the loading run is charged the exact decoded bytes; the later runs nothing; the budget once
        Assert.Equal(CMapBytes, firstRun.FontBytes);
        Assert.Equal(0, secondRun.FontBytes);
        Assert.Equal(0, second.Statistics.FontBytes);
        Assert.Equal(CMapBytes, budget.Consumed.FontBytes);
    }

    /// <summary>
    ///     Proves that a font whose stream no longer fits what is left of the budget is loaded without it and reported
    ///     naming <c>MaxFontBytes</c> and the budget's total, and is charged only what its decode produced.
    /// </summary>
    [Fact]
    public void PdfInterpreterBudget_FontBytes_RefusedFontIsChargedOnlyWhatWasDecoded()
    {
        // Arrange: a budget of 150,000 font bytes, which fits one 100,000 byte CMap and half of a second
        var world = WorldWithCMapFonts();
        var budget = new PdfInterpreterBudget(maxFontBytes: 150_000);
        var options = new PdfInterpreterOptions { SharedBudget = budget };
        var cache = new PdfInterpreterCache();
        var firstDevice = new RecordingContentDevice();
        var secondDevice = new RecordingContentDevice();
        var first = new PdfContentInterpreter(firstDevice, options, cache);
        var second = new PdfContentInterpreter(secondDevice, options, cache);

        // Act: load D1 in one interpreter and D2 in another
        first.Run(PdfContentParser.Parse("BT /D1 1 Tf (A) Tj ET"u8.ToArray()), world.Resources, world.Resolver, PdfMatrix.Identity, TestContext.Current.CancellationToken);
        second.Run(PdfContentParser.Parse("BT /D2 1 Tf (A) Tj ET"u8.ToArray()), world.Resources, world.Resolver, PdfMatrix.Identity, TestContext.Current.CancellationToken);

        // Assert: D1 maps A to X; D2 fell back to its encoding and was reported, naming the budget's total
        Assert.Equal(("X", "A"), (firstDevice.Text, secondDevice.Text));
        Assert.Empty(firstDevice.Issues);
        var issue = Assert.Single(secondDevice.Issues, item => item.LimitName == "MaxFontBytes");
        Assert.Equal((PdfErrorCodes.LimitExceeded, "MaxFontBytes", 150_000L), (issue.Code, issue.LimitName, issue.LimitValue));

        // Assert: the refused font was charged what was left, the budget is exactly spent, and no more
        Assert.Equal(CMapBytes, first.Statistics.FontBytes);
        Assert.Equal(150_000 - CMapBytes, second.Statistics.FontBytes);
        Assert.Equal((150_000L, 0L), (budget.Consumed.FontBytes, budget.Remaining.FontBytes));
    }

    /// <summary>
    ///     Proves that interpreters on several threads that share a budget never consume more than its totals, and that
    ///     what each run reports adds up to what the budget holds.
    /// </summary>
    [Fact]
    public void PdfInterpreterBudget_ConcurrentRuns_NeverExceedTotals()
    {
        // Arrange: a budget of 1,000 operations and 3,000 content bytes, and 16 interpreters that each run a form of
        // 50 operations in 100 bytes 20 times, each with a world and cache of its own
        var budget = new PdfInterpreterBudget(maxOperations: 1_000, maxContentBytes: 3_000);
        var options = new PdfInterpreterOptions { SharedBudget = budget };
        var content = string.Concat(Enumerable.Repeat("q Q ", 25));
        var operations = new long[16];
        var bytes = new long[16];

        // Act: run them in parallel
        Parallel.For(
            0,
            operations.Length,
            new ParallelOptions { MaxDegreeOfParallelism = 8, CancellationToken = TestContext.Current.CancellationToken },
            index =>
            {
                var world = new ContentTestWorld();
                var form = ContentTestWorld.Stream(FormDictionary, content);
                var interpreter = new PdfContentInterpreter(new RecordingContentDevice(), options, new PdfInterpreterCache());
                for (var repeat = 0; repeat < 20; repeat++)
                {
                    interpreter.RunForm(form, world.Resolver, PdfMatrix.Identity, cancellationToken: TestContext.Current.CancellationToken);
                    operations[index] += interpreter.Statistics.Operations;
                    bytes[index] += interpreter.Statistics.ContentBytes;
                }
            });

        // Assert: the budget never exceeds its totals, the operations are used up exactly, and the runs report what
        // the budget holds
        var consumed = budget.Consumed;
        Assert.Equal((1_000L, 0L), (consumed.Operations, budget.Remaining.Operations));
        Assert.InRange(consumed.ContentBytes, 1, 3_000);
        Assert.Equal(consumed.Operations, operations.Sum());
        Assert.Equal(consumed.ContentBytes, bytes.Sum());
    }
}
