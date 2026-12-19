using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;
using DemaConsulting.PdfKit.Core.Tests.TestSupport;
using DemaConsulting.PdfKit.Objects;
using static DemaConsulting.PdfKit.Core.Tests.Document.PdfACheckerDeviceColorsTests;

namespace DemaConsulting.PdfKit.Core.Tests.Document;

/// <summary>
///     Parity tests of the device color scan of <see cref="PdfAChecker"/> (ISO 19005-1, 6.2.3.3; ISO 19005-2 to 19005-4,
///     6.2.4.3): the lean scan that replaced the interpreter-based scan finds exactly the places the interpreter-based
///     scan found, which was validated against veraPDF 1.30.4.
/// </summary>
/// <remarks>
///     <para>
///         The interpreter-based scan is kept as an oracle (<see cref="DeviceColorsOracle"/>, a device of the public
///         <see cref="PdfContentInterpreter"/>). Each test builds a document, runs the oracle and the scan on it, and
///         compares the places where they found DeviceRGB and DeviceCMYK (what the color is used for and in what kind of
///         content, without page numbers), not only the verdict: every probe and sample of the other device color tests,
///         the probes that pin down where the two could differ (operand rules, <c>scn</c> with a name, Type 3 fonts that
///         <c>q</c> and <c>Q</c> restore, a form that inherits a font, inline image abbreviations, damaged content), and
///         randomly generated content, seeded so that a failure repeats.
///     </para>
/// </remarks>
public partial class PdfACheckerDeviceColorsParityTests
{
    /// <summary>
    ///     The pattern at the end of a place: the page where it was found.
    /// </summary>
    [GeneratedRegex(@" \(page \d+\)$", RegexOptions.CultureInvariant)]
    private static partial Regex PageSuffix();

    /// <summary>
    ///     The probes about the operand rules, the text state, forms, inline images, and damaged content, by name: the
    ///     content of the page, and the builder of the resources it uses.
    /// </summary>
    private static readonly Dictionary<string, string> Probes = new()
    {
        ["scn-name-without-pattern-space"] = "/DeviceRGB cs /P0 scn " + Rectangle,
        ["scn-two-names"] = "/P0 /P1 scn " + Rectangle,
        ["scn-numbers-then-name"] = "0.5 0.5 /P0 scn " + Rectangle,
        ["scn-name-before-numbers-and-name"] = "/X 0.5 /P0 scn " + Rectangle,
        ["scn-without-operands"] = "scn " + Rectangle,
        ["scn-stroke"] = "/P1 SCN " + Rectangle,
        ["sc-with-name"] = "/P0 sc " + Rectangle,
        ["sc-numbers"] = "0.5 sc " + Rectangle,
        ["cmyk-three-numbers"] = "0 0 1 k " + Rectangle,
        ["cmyk-five-numbers"] = "1 0 0 0 0 k " + Rectangle,
        ["cmyk-with-name-between"] = "0 0 /X 1 k " + Rectangle,
        ["cmyk-stroke"] = "0 0 0 1 K " + Rectangle,
        ["rgb-with-extra-leading-operands"] = "9 9 1 0 0 rg " + Rectangle,
        ["flat-color-in-text-object"] = "BT 0 0 0 1 k ET",
        ["color-space-with-extra-operands"] = "1 2 3 4 5 /Cs0 cs " + Rectangle,
        ["color-space-without-name"] = "cs " + Rectangle,
        ["color-space-two-names"] = "/Cs0 /Cs1 cs " + Rectangle,
        ["color-space-hash-escape"] = "/Cs#30 cs " + Rectangle,
        ["color-space-direct-names"] = "/DeviceCMYK cs /DeviceRGB CS /DeviceGray cs /Pattern cs",
        ["color-space-long-name"] = "/" + new string('A', 300) + " cs " + Rectangle,
        ["comment-hides-the-operator"] = "% 0 0 0 1 k\n0.5 g " + Rectangle,
        ["comment-then-operator"] = "% remark\n0 0 0 1 k " + Rectangle,
        ["type3-shown"] = "BT /F1 12 Tf (a) Tj ET",
        ["type3-restored-by-q-before-showing"] = "BT /F1 12 Tf ET q BT /F2 12 Tf ET Q BT (a) Tj ET",
        ["type3-set-inside-q-and-restored-away"] = "q BT /F1 12 Tf ET Q BT (a) Tj ET",
        ["type3-set-inside-q-and-shown-inside"] = "q BT /F1 12 Tf (a) Tj ET Q",
        ["type3-hex-string"] = "BT /F1 12 Tf <61> Tj ET",
        ["type3-escaped-string"] = "BT /F1 12 Tf (\\() Tj ET",
        ["type3-array-with-string"] = "BT /F1 12 Tf [(a) -20] TJ ET",
        ["type3-quote-operator"] = "BT /F1 12 Tf (a) ' ET",
        ["type3-double-quote-operator"] = "BT /F1 12 Tf 1 2 (a) \" ET",
        ["type3-string-without-font"] = "BT (a) Tj ET",
        ["type3-font-selected-twice"] = "BT /F1 12 Tf /F2 12 Tf (a) Tj ET",
        ["type3-save-deeper-than-the-limit"] = "BT /F1 12 Tf ET " + Repeat("q ", 300) + "BT /F2 12 Tf ET " + Repeat("Q ", 300) + "BT (a) Tj ET",
        ["type3-restore-without-save"] = "Q Q BT /F1 12 Tf ET Q BT (a) Tj ET",
        ["type3-inherited-by-form"] = "BT /F1 12 Tf ET /Fm0 Do",
        ["type3-form-sets-its-own"] = "/Fm1 Do",
        ["type3-form-drawn-with-and-without-font"] = "/Fm0 Do BT /F1 12 Tf ET /Fm0 Do",
        ["type3-form-drawn-after-restore"] = "q BT /F1 12 Tf ET Q /Fm0 Do",
        ["inline-image-rgb"] = "BI /W 1 /H 1 /CS /RGB /BPC 8 ID \0\0\0 EI " + RgbFill,
        ["inline-image-cmyk"] = "BI /W 1 /H 1 /CS /CMYK /BPC 8 ID \0\0\0\0 EI",
        ["inline-image-device-cmyk"] = "BI /W 1 /H 1 /ColorSpace /DeviceCMYK /BitsPerComponent 8 ID \0\0\0\0 EI",
        ["inline-image-gray"] = "BI /W 1 /H 1 /CS /G /BPC 8 ID \0 EI",
        ["inline-image-indexed-cmyk"] = "BI /W 1 /H 1 /CS [/I /CMYK 0 <00000000>] /BPC 8 ID \0 EI",
        ["inline-image-mask"] = "BI /W 1 /H 1 /IM true /BPC 1 ID \0 EI",
        ["inline-image-resource-color-space"] = "BI /W 1 /H 1 /CS /Cs0 /BPC 8 ID \0\0\0\0 EI",
        ["inline-image-without-id"] = "BI /W 1 /H 1 /CS /CMYK 0 0 0 1 k " + Rectangle,
        ["xobject-image"] = "/Im0 Do",
        ["xobject-image-twice"] = "/Im0 Do /Im0 Do",
        ["xobject-missing"] = "/Missing Do " + RgbFill,
        ["xobject-without-name"] = "Do " + RgbFill,
        ["shading-operator"] = "/Sh0 sh",
        ["shading-operator-missing"] = "/Missing sh",
        ["form-without-resources-takes-names-of-the-page"] = "/Fm2 Do",
        ["form-with-resources-does-not-take-names-of-the-page"] = "/Fm3 Do",
        ["form-draws-itself"] = "/Fm4 Do",
        ["uncolored-cell-ignores-color-spaces"] = "/Pattern cs 0.5 /P2 scn " + Rectangle,
        ["colored-cell-uses-color-spaces"] = "/Pattern cs /P3 scn " + Rectangle,
        ["comment-in-array"] = "BT /F1 12 Tf [(a) % ]\n -20] TJ ET",
        ["unterminated-string"] = "( 0 0 0 1 k " + Rectangle,
        ["stray-closing-parenthesis"] = ") 0 0 0 1 k " + Rectangle,
        ["stray-greater-than"] = "> 0 0 0 1 k " + Rectangle,
        ["invalid-hex-string"] = "<zz> 0 0 0 1 k " + Rectangle,
        ["unterminated-hex-string"] = "<00 0 0 0 1 k",
        ["stray-array-end"] = "] 0 0 0 1 k " + Rectangle,
        ["stray-dictionary-end"] = ">> 0 0 0 1 k " + Rectangle,
        ["unterminated-array"] = "[ 1 2 0 0 0 1 k " + Rectangle,
        ["unterminated-dictionary"] = "<< /A 1 0 0 0 1 k " + Rectangle,
        ["mismatched-containers"] = "[ << ] >> 0 0 0 1 k " + Rectangle,
        ["array-openers"] = Repeat("[", 100) + " 0 0 0 1 k " + Rectangle,
        ["deeply-nested-array"] = Repeat("[", 70) + Repeat("]", 70) + " 0 0 0 1 k " + Rectangle,
        ["operand-array-then-operator"] = "[1 2 3] 0 0 0 1 k " + Rectangle,
        ["dictionary-operand-then-operator"] = "<< /A (x) /B [1 2] >> 0 0 0 1 k " + Rectangle,
        ["operator-longer-than-64-bytes"] = new string('A', 70) + " 0 0 0 1 k " + Rectangle,
        ["very-long-number"] = new string('9', 400) + " 0 0 1 k " + Rectangle,
        ["huge-real"] = new string('9', 320) + ".5 0 0 0 1 k " + Rectangle,
        ["number-run-with-signs"] = "--5 +.5 -.5 . - 1 k " + Rectangle,
        ["number-glued-to-keyword"] = "0 0 0 1k " + Rectangle,
        ["number-glued-to-name"] = "0 0 0 1/Cs0 cs " + Rectangle,
        ["operand-keywords"] = "true false null 0 0 0 1 k " + Rectangle,
        ["operand-keyword-among-numbers"] = "0 0 true 1 k " + Rectangle,
        ["braces"] = "{ 0 0 0 1 k } " + Rectangle,
        ["unknown-operators"] = "foo 0 0 0 1 k bar " + Rectangle,
        ["compatibility-section"] = "BX 0 0 0 1 k EX " + Rectangle,
        ["more-than-4096-operands"] = Repeat("1 ", 5000) + "0 0 0 1 k",
        ["no-operator-at-the-end"] = RgbFill + " 0 0 0 1",
        ["null-bytes-and-form-feeds"] = "\0\f 0 0 0 1\0k \f" + Rectangle,
        ["escaped-name-with-delimiters"] = "/Cs#2F0 cs " + Rectangle,
    };

    /// <summary>
    ///     The content of the form <c>Fm0</c> for the probes that need text in it (the form shows text without a font of its
    ///     own), by name of the probe; the other probes use a form that paints CMYK flat.
    /// </summary>
    private static readonly Dictionary<string, string> FormContents = new()
    {
        ["type3-inherited-by-form"] = "BT (a) Tj ET",
        ["type3-form-drawn-with-and-without-font"] = "BT (a) Tj ET",
        ["type3-form-drawn-after-restore"] = "BT (a) Tj ET",
    };

    /// <summary>
    ///     The names of the samples of the build, which the checker tests mirror (see the sample verdicts of the system
    ///     tests).
    /// </summary>
    private static readonly string[] Samples =
    [
        "pdfa-1b", "pdfa-1a", "pdfa-1a-untagged", "pdfa-1b-soft-mask", "pdfa-1b-alpha", "pdfa-1b-group", "pdfa-1b-ocg",
        "pdfa-1b-attachment", "pdfa-1b-info", "pdfa-1b-cross-reference-stream", "pdfa-1b-lzw", "pdfa-2b", "pdfa-2u", "pdfa-2a",
        "pdfa-2b-attachment-pdfa", "pdfa-2b-attachment-pdfa1", "pdfa-2b-attachment", "pdfa-2b-javascript", "pdfa-2b-pdf20",
        "pdfa-3b", "pdfa-3u", "pdfa-3a-ua1", "pdfa-3b-paint", "pdfa-3b-paint-cmyk-shading", "pdfa-2b-paint", "pdfa-1b-paint",
        "pdfa-1b-paint-soft-mask", "pdfa-3b-broken", "pdfa-4", "pdfa-4e", "pdfa-4f", "pdfa-4-javascript", "pdfa-4-attachment-pdfa",
        "pdfa-4-info", "pdfa-4-rev-missing", "pdfa-4-header-17", "pdfa-4-attachment", "pdfa-4f-attachment-missing",
        "pdfa-4-additional-actions", "pdfa-4f-empty-tree", "pdfa-4f-associated-only", "pdfa-4f-uf-null", "pdfa-4-action-unknown",
        "pdfa-2b-action-unknown",
    ];

    /// <summary>
    ///     The statements that the random content is made of: operators with the operands they take, with variants
    ///     that break the operand rules of the color operators, and defects of the syntax. The text operators and
    ///     <c>Tf</c> only have well-formed operands, and no operand is left to stand before a <c>Tf</c>, because the oracle
    ///     drops text operations whose operands do not match where the scan (as veraPDF does) does not; explicit tests
    ///     pin those operand rules.
    /// </summary>
    private static readonly string[] Statements =
    [
        "0 0 0 1 k", "1 0 0 rg", "0.5 g", "0 0 0 1 K", "1 0 0 RG", "/Cs0 cs", "/Cs1 cs", "/Cs2 CS", "/Pattern cs", "/DeviceCMYK cs", "/DeviceRGB CS",
        "/P0 scn", "/P1 scn", "/P2 scn", "0.5 /P2 scn", "/P3 SCN", "/P0 sc", "0.5 sc", "1 0 0 0 scn", "/Sh0 sh", "/Im0 Do", "/Fm0 Do", "/Fm1 Do",
        "q", "Q", "q", "Q", "BT", "ET", "/F1 12 Tf", "/F2 12 Tf", "(a) Tj", "[(a) -20] TJ", "(a) '", "0 0 (a) \"", "<61> Tj",
        "BI /W 1 /H 1 /CS /CMYK /BPC 8 ID \0\0\0\0 EI", "BI /W 1 /H 1 /CS /RGB /BPC 8 ID \0\0\0 EI", "BI /W 1 /H 1 /IM true /BPC 1 ID \0 EI",
        "BI /W 1 /H 1 /CS /Cs0 /BPC 8 ID \0\0\0\0 EI", "0 0 10 10 re f", "S", "0 0 m 1 1 l", "1 0 0 1 0 0 cm",
        "0 1 k", "1 2 3 4 5 k", "0 0 /X 1 k", "cs", "/Cs0 /Cs1 cs", "scn", "Do", "/P0 /P1 scn", "/Missing Do",
        "(", ")", "[", "]", "<<", ">>", "<zz>", "% comment 0 0 0 1 k\n", "1e5 k", "true k", "null /P0 scn", "BX", "EX", "foo", "{", "}", "BDC", "/Tag BDC", "EMC",
    ];

    /// <summary>
    ///     Gets the chunks of seeds of the random test, so that a run is made of a few rows and a failure names its seed.
    /// </summary>
    public static TheoryData<int> SeedChunks => [.. Enumerable.Range(0, 40)];

    /// <summary>
    ///     Gets the names of the probes of this class.
    /// </summary>
    public static TheoryData<string> ProbeNames => [.. Probes.Keys];

    /// <summary>
    ///     Gets the names of the scenarios of the device color tests that use DeviceCMYK under the sRGB output intent.
    /// </summary>
    public static TheoryData<string> ReportedNames => [.. Reported.Keys];

    /// <summary>
    ///     Gets the names of the scenarios of the device color tests that the output intent allows or that use nothing.
    /// </summary>
    public static TheoryData<string> AllowedNames => [.. Allowed.Keys];

    /// <summary>
    ///     Gets the names of the scenarios about default color spaces.
    /// </summary>
    public static TheoryData<string> DefaultNames => [.. DefaultScenarios];

    /// <summary>
    ///     Gets the names of the scenarios about the page rules of PDF/A-4.
    /// </summary>
    public static TheoryData<string> Part4Names => [.. Part4Scenarios];

    /// <summary>
    ///     Gets the names of the samples.
    /// </summary>
    public static TheoryData<string> SampleNames => [.. Samples];

    /// <summary>
    ///     Proves that the scan finds the places the oracle finds in every scenario of the device color tests that
    ///     uses DeviceCMYK under the sRGB output intent, and that it finds each of them, so that this test cannot pass
    ///     with two scans that both find nothing.
    /// </summary>
    /// <param name="scenario">The name of the scenario.</param>
    [Theory]
    [MemberData(nameof(ReportedNames))]
    public void PdfACheckerDeviceColorsParity_ReportedScenarios_SamePlacesAsTheOracle(string scenario)
    {
        // Arrange and act
        using var document = PdfATestDocuments.Claiming(3, "B", configure: Reported[scenario]);
        var places = AssertParity(document, usePageContext: false);

        // Assert: the scenario does use a space
        Assert.NotEmpty(places);
    }

    /// <summary>
    ///     Proves that the scan finds the places the oracle finds in every scenario that the output intent allows or that
    ///     uses nothing, which is none.
    /// </summary>
    /// <param name="scenario">The name of the scenario.</param>
    [Theory]
    [MemberData(nameof(AllowedNames))]
    public void PdfACheckerDeviceColorsParity_AllowedScenarios_SamePlacesAsTheOracle(string scenario)
    {
        // Arrange and act
        using var document = PdfATestDocuments.Claiming(3, "B", configure: Allowed[scenario]);
        var places = AssertParity(document, usePageContext: false);

        // Assert
        Assert.Empty(places);
    }

    /// <summary>
    ///     Proves that the scan finds the places the oracle finds in every scenario about default color spaces, which
    ///     covers the resources a Default space counts in (the page's, and the own resources of a form, cell, or
    ///     annotation).
    /// </summary>
    /// <param name="scenario">The name of the scenario.</param>
    [Theory]
    [MemberData(nameof(DefaultNames))]
    public void PdfACheckerDeviceColorsParity_DefaultColorSpaces_SamePlacesAsTheOracle(string scenario)
    {
        // Arrange and act
        using var document = PdfATestDocuments.Claiming(3, "B", configure: built => ApplyDefault(built, scenario), reopened: built =>
        {
            if (scenario == "default-rgb-under-cmyk-intent")
            {
                PdfATestDocuments.SetOutputIntent(built, CmykProfile);
            }
        });

        // Assert
        AssertParity(document, usePageContext: false);
    }

    /// <summary>
    ///     Proves that the scan finds the places the oracle finds in every scenario about the page rules of PDF/A-4, as
    ///     PDF/A-4 and as PDF/A-3 (which has no page rules).
    /// </summary>
    /// <param name="scenario">The name of the scenario.</param>
    [Theory]
    [MemberData(nameof(Part4Names))]
    public void PdfACheckerDeviceColorsParity_Part4PageRules_SamePlacesAsTheOracle(string scenario)
    {
        // Arrange and act
        using var part3 = PdfATestDocuments.Claiming(3, "B", configure: built => ApplyPart4Scenario(built, scenario));
        using var part4 = PdfATestDocuments.ClaimingPart4(null, built => ApplyPart4Scenario(built, scenario));

        // Assert
        AssertParity(part3, usePageContext: false);
        AssertParity(part4, usePageContext: true);
    }

    /// <summary>
    ///     Proves that the scan finds the places the oracle finds in PDF/A-4 documents whose catalog has no output intent and
    ///     whose first page has one: the page is scanned with the intent of the page, and a second page without an intent is
    ///     not scanned.
    /// </summary>
    /// <param name="intent">The color space signature of the output intent of the first page.</param>
    /// <param name="content">The content of every page.</param>
    /// <param name="pages">The number of pages.</param>
    [Theory]
    [InlineData(CmykProfile, RgbFill, 1)]
    [InlineData(CmykProfile, CmykFill, 1)]
    [InlineData(RgbProfile, CmykFill, 1)]
    [InlineData(RgbProfile, RgbFill, 1)]
    [InlineData(CmykProfile, RgbFill, 2)]
    [InlineData(CmykProfile, CmykFill, 2)]
    public void PdfACheckerDeviceColorsParity_Part4PageOnlyIntents_SamePlacesAsTheOracle(string intent, string content, int pages)
    {
        // Arrange and act
        using var part4 = PdfATestDocuments.ClaimingPart4(
            null,
            built =>
            {
                SetContent(built, content);
                for (var index = 1; index < pages; index++)
                {
                    built.AddPage(PdfPageSize.A4).Dictionary["Contents"] = built.AddObject(new PdfStream(new PdfDictionary(), Encoding.ASCII.GetBytes(content)));
                }
            },
            reopened: built =>
            {
                built.Catalog.Remove("OutputIntents");
                PdfATestDocuments.SetOutputIntent(built, intent, built.Pages[0].Dictionary);
            });

        // Assert
        AssertParity(part4, usePageContext: true);
    }

    /// <summary>
    ///     Proves that the scan finds the places the oracle finds in the probes about the operand rules, the text state,
    ///     forms, inline images, and damaged content.
    /// </summary>
    /// <param name="probe">The name of the probe.</param>
    [Theory]
    [MemberData(nameof(ProbeNames))]
    public void PdfACheckerDeviceColorsParity_Probes_SamePlacesAsTheOracle(string probe)
    {
        // Arrange and act
        using var document = PdfATestDocuments.Claiming(3, "B", configure: built => ProbeDocument(built, Probes[probe], FormContents.GetValueOrDefault(probe)));

        // Assert
        AssertParity(document, usePageContext: false, probe);
    }

    /// <summary>
    ///     Proves that the scan finds the places the oracle finds in the documents of the build: the samples that the
    ///     checker tests mirror, of every part.
    /// </summary>
    /// <param name="sample">The name of the sample.</param>
    [Theory]
    [MemberData(nameof(SampleNames))]
    public void PdfACheckerDeviceColorsParity_Samples_SamePlacesAsTheOracle(string sample)
    {
        // Arrange
        using var document = PdfKitCoreTests.SampleDocument(sample);

        // Act and assert: the part 4 samples have page rules
        AssertParity(document, usePageContext: sample.StartsWith("pdfa-4", StringComparison.Ordinal));
    }

    /// <summary>
    ///     Proves that the scan finds the places the oracle finds in randomly generated content: statements that use
    ///     colors, patterns, shadings, images, forms, and Type 3 fonts, mixed with statements that break the operand
    ///     rules and the syntax, in a page, a form that has or has not resources of its own, and a pattern cell, with
    ///     defaults, groups, and the page rules of PDF/A-4 added at random. Every seed repeats.
    /// </summary>
    /// <param name="chunk">The number of the chunk of seeds; each chunk is ten documents.</param>
    [Theory]
    [MemberData(nameof(SeedChunks))]
    public void PdfACheckerDeviceColorsParity_RandomContent_SamePlacesAsTheOracle(int chunk)
    {
        // Arrange, act, and assert: ten seeds per chunk
        for (var seed = chunk * 10; seed < (chunk * 10) + 10; seed++)
        {
            var random = new Random(seed);
            var page = RandomContent(random);
            // The form does not draw itself: the oracle stops a form that draws itself at the recursion, while the scan scans it once
            // more when a Type 3 font is current that it did not start with (a documented difference, pinned by a probe)
            var form = RandomContent(random).Replace("/Fm0 Do", "/Fm1 Do", StringComparison.Ordinal);
            var options = random.Next(64);
            var part4 = (options & 32) != 0;
            var description = string.Create(CultureInfo.InvariantCulture, $"seed {seed}, options {options}, page [{page}], form [{form}]");
            using var document = part4
                ? PdfATestDocuments.ClaimingPart4(null, built => ProbeDocument(built, page, form, options))
                : PdfATestDocuments.Claiming(3, "B", configure: built => ProbeDocument(built, page, form, options));
            AssertParity(document, part4, description);
        }
    }

    /// <summary>
    ///     Proves that a Type 3 font that <c>Q</c> restores before text is shown is examined, and one that <c>Q</c> restores
    ///     away is not (the font is part of the graphics state that <c>q</c> and <c>Q</c> save and restore), as the
    ///     interpreter-based scan did.
    /// </summary>
    [Fact]
    public void PdfACheckerDeviceColorsParity_Type3FontRestoredByQ_ExaminedOnlyWhenCurrentAtShowing()
    {
        // Arrange and act
        var restored = PlacesOf("type3-restored-by-q-before-showing");
        var restoredAway = PlacesOf("type3-set-inside-q-and-restored-away");

        // Assert
        Assert.Contains("a flat color in a Type 3 glyph procedure", restored);
        Assert.Empty(restoredAway);
    }

    /// <summary>
    ///     Proves that a form that is drawn inherits the Type 3 font that is current, so that text it shows without a
    ///     font of its own is examined, and that a form drawn without such a font is scanned for it separately.
    /// </summary>
    [Fact]
    public void PdfACheckerDeviceColorsParity_FormWithoutFontOfItsOwn_InheritsTheCurrentType3Font()
    {
        // Arrange and act
        var inherited = PlacesOf("type3-inherited-by-form");
        var both = PlacesOf("type3-form-drawn-with-and-without-font");
        var without = PlacesOf("xobject-missing");

        // Assert
        Assert.Contains("a flat color in a Type 3 glyph procedure", inherited);
        Assert.Contains("a flat color in a Type 3 glyph procedure", both);
        Assert.Empty(without);
    }

    /// <summary>
    ///     Proves that a form that content draws a hundred thousand times is scanned once: the operations used are the
    ///     operators of the form once.
    /// </summary>
    [Fact]
    public void PdfACheckerDeviceColorsParity_FormDrawnManyTimes_ScannedOnce()
    {
        // Arrange: a page that draws one form 100,000 times, and the form
        var content = string.Concat(Enumerable.Repeat("/Fm0 Do ", 100_000));
        using var document = PdfATestDocuments.Claiming(3, "B", configure: built =>
            SetContent(built, content, resources: res => Sub(built, res, "XObject")["Fm0"] = Form(built, CmykFill)));
        var budget = new PdfInterpreterBudget(maxOperations: 120_000);
        var issues = new List<PdfAIssue>();

        // Act
        new PdfADeviceColors(document, PdfAProfile.For(PdfAConformance.A3b), issues, budget).Run();

        // Assert: the form is found, and its three operators are counted once on top of the 100,000 draws
        var found = Assert.Single(issues);
        Assert.Contains("uses DeviceCMYK", found.Message);
        Assert.Equal(100_003, budget.Consumed.Operations);
    }

    /// <summary>
    ///     Pins the one known difference to the oracle: a form that draws itself while a Type 3 font is current that it
    ///     did not start with is scanned once more with that font (the scan follows what the form would show), where the
    ///     oracle stopped at the recursion. Text that the form shows then reaches the glyph procedures of the font.
    /// </summary>
    [Fact]
    public void PdfACheckerDeviceColorsParity_SelfDrawingFormWithAnotherFont_ScannedAgainWithThatFont()
    {
        // Arrange: a form that shows text, selects a Type 3 font, and draws itself; the page draws it
        using var document = PdfATestDocuments.Claiming(3, "B", configure: built =>
            ProbeDocument(built, "/Fm0 Do", "BT (a) Tj ET /F1 12 Tf /Fm0 Do"));
        var issues = new List<PdfAIssue>();
        var scan = new PdfADeviceColors(document, PdfAProfile.For(PdfAConformance.A3b), issues);
        var oracle = new DeviceColorsOracle(document, false);

        // Act
        scan.Run();
        oracle.Run();

        // Assert: the scan finds the glyph procedure, and the oracle does not
        Assert.Contains(scan.GetPlaces(true), place => place.StartsWith("a flat color in a Type 3 glyph procedure", StringComparison.Ordinal));
        Assert.Empty(oracle.Cmyk);
    }

    /// <summary>
    ///     Gets the places where DeviceCMYK was found in a probe.
    /// </summary>
    /// <param name="probe">The name of the probe.</param>
    /// <returns>The places, as <c>what in context</c>.</returns>
    private static HashSet<string> PlacesOf(string probe)
    {
        using var document = PdfATestDocuments.Claiming(3, "B", configure: built => ProbeDocument(built, Probes[probe], FormContents.GetValueOrDefault(probe)));
        return AssertParity(document, usePageContext: false, probe);
    }

    /// <summary>
    ///     Runs the oracle and the scan on a document and compares the places they found.
    /// </summary>
    /// <param name="document">The document.</param>
    /// <param name="usePageContext">Whether the page rules of PDF/A-4 apply.</param>
    /// <param name="description">What the document is, for the message of a failure.</param>
    /// <returns>The places where DeviceCMYK was found, as <c>what in context</c>, which are the same for both.</returns>
    private static HashSet<string> AssertParity(PdfDocument document, bool usePageContext, string description = "")
    {
        // Act: the scan, and the oracle on the same document
        var issues = new List<PdfAIssue>();
        var scan = new PdfADeviceColors(document, PdfAProfile.For(usePageContext ? PdfAConformance.A4 : PdfAConformance.A3b), issues);
        scan.Run();
        var oracle = new DeviceColorsOracle(document, usePageContext);
        oracle.Run();

        // Assert: the same places for each space, and neither stopped at a limit
        AssertSamePlaces("DeviceRGB", oracle.Rgb, scan.GetPlaces(false), description);
        AssertSamePlaces("DeviceCMYK", oracle.Cmyk, scan.GetPlaces(true), description);
        Assert.False(oracle.IsIncomplete, description);
        Assert.DoesNotContain(issues, issue => issue.Message.Contains("could not be checked completely", StringComparison.Ordinal));
        return [.. oracle.Cmyk];
    }

    /// <summary>
    ///     Asserts that the oracle and the scan found the same places for a space.
    /// </summary>
    /// <param name="space">The space, for the message.</param>
    /// <param name="expected">The places the oracle found.</param>
    /// <param name="actual">The places the scan found, with pages.</param>
    /// <param name="description">What the document is, for the message.</param>
    private static void AssertSamePlaces(string space, IEnumerable<string> expected, IEnumerable<string> actual, string description)
    {
        var oracle = expected.Order(StringComparer.Ordinal).ToList();
        var scan = WithoutPages(actual);
        Assert.True(
            oracle.SequenceEqual(scan, StringComparer.Ordinal),
            $"{space} places differ ({description}).{Environment.NewLine}Oracle: {string.Join("; ", oracle)}{Environment.NewLine}Scan:   {string.Join("; ", scan)}");
    }

    /// <summary>
    ///     Removes the page numbers from places and sorts them.
    /// </summary>
    /// <param name="places">The places, as <c>what in context (page n)</c>.</param>
    /// <returns>The distinct places without the page, in order.</returns>
    private static List<string> WithoutPages(IEnumerable<string> places) =>
        [.. places.Select(place => PageSuffix().Replace(place, string.Empty)).Distinct(StringComparer.Ordinal).Order(StringComparer.Ordinal)];

    /// <summary>
    ///     Repeats a text.
    /// </summary>
    /// <param name="text">The text.</param>
    /// <param name="count">How often.</param>
    /// <returns>The repeated text.</returns>
    private static string Repeat(string text, int count) => string.Concat(Enumerable.Repeat(text, count));

    /// <summary>
    ///     Generates random content from the statements.
    /// </summary>
    /// <param name="random">The random generator.</param>
    /// <returns>Between 2 and 30 statements, separated by a space or a line feed.</returns>
    private static string RandomContent(Random random)
    {
        var count = random.Next(2, 31);
        var text = new StringBuilder();
        for (var index = 0; index < count; index++)
        {
            text.Append(Statements[random.Next(Statements.Length)]).Append(random.Next(8) == 0 ? '\n' : ' ');
        }

        return text.ToString();
    }

    /// <summary>
    ///     Builds a document for a probe or a random case: a page with the content and resources that name CMYK sources
    ///     that tell apart in the places they give (a color space, a pattern of each kind, a shading, an image, forms with
    ///     and without resources of their own, a Type 3 font with CMYK glyphs, and a font that is not Type 3).
    /// </summary>
    /// <param name="document">The document.</param>
    /// <param name="page">The content of the page.</param>
    /// <param name="formContent">The content of the form <c>Fm0</c>, or null for a form that draws CMYK flat.</param>
    /// <param name="options">Random variations: bit 1 gives <c>Fm0</c> resources of its own, bit 2 a DeviceCMYK group, bit 4 a DefaultCMYK
    /// color space in the page, bit 8 a DefaultCMYK in the form, bit 16 a CMYK group on the page, bit 32 (PDF/A-4) a CMYK output intent on
    /// the page.</param>
    private static void ProbeDocument(PdfDocument document, string page, string? formContent = null, int options = 0)
    {
        var defaultCmyk = new PdfArray([new PdfName("ICCBased"), Profile(document, CmykProfile, 4)]);
        var ownResources = new PdfDictionary
        {
            ["ColorSpace"] = new PdfDictionary { ["Cs0"] = new PdfName("DeviceRGB") },
            ["Font"] = new PdfDictionary { ["F2"] = Helvetica() },
        };
        if ((options & 8) != 0)
        {
            ((PdfDictionary)ownResources.Get("ColorSpace")!)["DefaultCMYK"] = defaultCmyk;
        }

        var group = (options & 2) != 0 ? new PdfDictionary { ["S"] = new PdfName("Transparency"), ["CS"] = new PdfName("DeviceCMYK") } : null;
        var form = Form(document, formContent ?? CmykFill, (options & 1) != 0 ? ownResources : null, group);
        var type3 = Type3Font(document, "1000 0 d0 0 0 0 1 k 0 0 500 500 re f", "1000 0 d0 0 0 500 500 re f");
        SetContent(document, page, resources: res =>
        {
            Sub(document, res, "ColorSpace")["Cs0"] = new PdfName("DeviceCMYK");
            Sub(document, res, "ColorSpace")["Cs1"] = new PdfName("DeviceRGB");
            Sub(document, res, "ColorSpace")["Cs2"] = new PdfArray([new PdfName("Pattern"), new PdfName("DeviceCMYK")]);
            if ((options & 4) != 0)
            {
                Sub(document, res, "ColorSpace")["DefaultCMYK"] = defaultCmyk;
            }

            Sub(document, res, "Pattern")["P0"] = Tile(document, "0 0 0 1 k 0 0 4 4 re f");
            Sub(document, res, "Pattern")["P1"] = ShadingPattern(document, "DeviceCMYK", 4);
            Sub(document, res, "Pattern")["P2"] = Tile(document, "/Cs0 cs 0 sc 0 0 4 4 re f", 2, new PdfDictionary { ["ColorSpace"] = new PdfDictionary { ["Cs0"] = new PdfName("DeviceCMYK") } });
            Sub(document, res, "Pattern")["P3"] = Tile(document, "/Cs0 cs 0 sc 0 0 4 4 re f", 1, new PdfDictionary { ["ColorSpace"] = new PdfDictionary { ["Cs0"] = new PdfName("DeviceCMYK") } });
            Sub(document, res, "Shading")["Sh0"] = Shading("DeviceCMYK", 4);
            Sub(document, res, "XObject")["Im0"] = Image(document, new PdfName("DeviceCMYK"), 4);
            Sub(document, res, "XObject")["Fm0"] = form;
            Sub(document, res, "XObject")["Fm1"] = Form(
                document,
                "BT /F1 12 Tf (a) Tj ET",
                new PdfDictionary { ["Font"] = new PdfDictionary { ["F1"] = type3 } });
            Sub(document, res, "XObject")["Fm2"] = Form(document, "/Cs0 cs 0 0 0 1 sc " + Rectangle);
            Sub(document, res, "XObject")["Fm3"] = Form(document, "/Cs0 cs 0 0 0 1 sc " + Rectangle, new PdfDictionary());
            Sub(document, res, "XObject")["Fm4"] = SelfDrawingForm(document);
            Sub(document, res, "Font")["F1"] = type3;
            Sub(document, res, "Font")["F2"] = Helvetica();
        });
        if ((options & 16) != 0)
        {
            document.Pages[0].Dictionary["Group"] = new PdfDictionary { ["S"] = new PdfName("Transparency"), ["CS"] = new PdfName("DeviceCMYK") };
        }

        if ((options & 32) != 0)
        {
            PdfATestDocuments.SetOutputIntent(document, CmykProfile, document.Pages[0].Dictionary);
        }
    }

    /// <summary>
    ///     Creates a font dictionary of a standard font that is not Type 3.
    /// </summary>
    /// <returns>The dictionary.</returns>
    private static PdfDictionary Helvetica() => new()
    {
        ["Type"] = new PdfName("Font"),
        ["Subtype"] = new PdfName("Type1"),
        ["BaseFont"] = new PdfName("Helvetica"),
    };

    /// <summary>
    ///     Creates a form that draws itself and paints CMYK.
    /// </summary>
    /// <param name="document">The document.</param>
    /// <returns>The reference to the form.</returns>
    private static PdfReference SelfDrawingForm(PdfDocument document)
    {
        var dictionary = new PdfDictionary
        {
            ["Type"] = new PdfName("XObject"),
            ["Subtype"] = new PdfName("Form"),
            ["BBox"] = new PdfArray([new PdfInteger(0), new PdfInteger(0), new PdfInteger(200), new PdfInteger(200)]),
        };
        var reference = document.AddObject(new PdfStream(dictionary, Encoding.ASCII.GetBytes("/Fm4 Do " + CmykFill)));
        dictionary["Resources"] = new PdfDictionary { ["XObject"] = new PdfDictionary { ["Fm4"] = reference } };
        return reference;
    }
}
