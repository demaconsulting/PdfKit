using DemaConsulting.PdfKit.Core.Tests.TestSupport;
using DemaConsulting.PdfKit.Objects;

namespace DemaConsulting.PdfKit.Core.Tests.Document;

/// <summary>
///     Unit tests for the PdfOptionalContent unit: <see cref="PdfOptionalContent"/>,
///     <see cref="PdfOptionalContentGroup"/>, <see cref="PdfOptionalContentUsage"/>,
///     <see cref="PdfOptionalContentConfiguration"/>, <see cref="PdfOptionalContentContext"/>, and the optional content
///     members of <see cref="PdfDocument"/> and <see cref="PdfAnnotation"/>.
/// </summary>
/// <remarks>
///     Each test opens a hand-written document (<see cref="OptionalContentTestFile"/>) whose groups are the objects
///     10, 11, 12, and so on, written in PDF syntax, and evaluates <c>/OC</c> values against it. In the standard
///     document object 10 is on and object 11 is off.
/// </remarks>
public class PdfOptionalContentTests
{
    /// <summary>
    ///     Proves that a document without <c>/OCProperties</c>, or with one that is not a dictionary, has no optional
    ///     content.
    /// </summary>
    [Fact]
    public void PdfOptionalContent_Document_NoProperties_IsNotPresentButNeverNull()
    {
        // Arrange: a catalog without the entry and one whose entry is an integer
        using var without = OptionalContentTestFile.Open(string.Empty, ocProperties: null);
        using var wrongType = OptionalContentTestFile.Open(string.Empty, ocProperties: "5");

        // Act / Assert: neither has optional content, and the model is not null: it is not present and shows everything
        Assert.False(without.OptionalContent.IsPresent);
        Assert.False(wrongType.OptionalContent.IsPresent);
        Assert.Empty(without.OptionalContent.Groups);
        Assert.Empty(without.OptionalContent.Issues);
        Assert.True(without.OptionalContent.IsVisible(new PdfDictionary { ["Type"] = new PdfName("OCMD") }));
        Assert.True(without.OptionalContent.IsVisible(null));
    }

    /// <summary>
    ///     Proves that the snapshot is read once, and that a disposed document throws instead of answering.
    /// </summary>
    [Fact]
    public void PdfOptionalContent_Document_CachedAndDisposed_ThrowsAfterDispose()
    {
        // Arrange: a document with optional content
        var document = OptionalContentTestFile.OpenModel(OptionalContentTestFile.StandardProperties, OptionalContentTestFile.StandardObjects);

        // Act: read the snapshot twice
        var first = document.OptionalContent;
        var second = document.OptionalContent;
        document.Dispose();

        // Assert: the same instance, and both the property and the evaluation throw once the document is disposed
        Assert.NotNull(first);
        Assert.Same(first, second);
        Assert.Throws<ObjectDisposedException>(() => document.OptionalContent);
        Assert.Throws<ObjectDisposedException>(() => first.IsVisible(new PdfReference(10, 0)));
    }

    /// <summary>
    ///     Proves that groups are read with their name, intents (default View), object identifier, and the typed and
    ///     raw usage entries.
    /// </summary>
    [Fact]
    public void PdfOptionalContent_Groups_NameIntentUsage_Read()
    {
        // Arrange: three groups: one with every usage entry, one with two intents, one with a bare dictionary
        using var document = OptionalContentTestFile.OpenModel(
            "<< /OCGs [10 0 R 11 0 R 12 0 R] >>",
            "<< /Type /OCG /Name (Full) /Usage << /View << /ViewState /OFF >> /Print << /Subtype /Watermark /PrintState /ON >> " +
            "/Export << /ExportState /OFF >> /Zoom << /min 0.5 /max 2 >> /Language << /Lang (en-US) /Preferred /ON >> " +
            "/CreatorInfo << /Creator (Acme) /Subtype /Artwork >> /User << /Type /Ind /Name [(Ann) (Bob)] >> " +
            "/PageElement << /Subtype /HF >> /Custom 7 >> >>",
            "<< /Type /OCG /Name (Both) /Intent [/View /Design] >>",
            "<< /Type /OCG >>");

        // Act: read the groups
        var groups = document.OptionalContent.Groups;

        // Assert: the full group's typed usage and the raw dictionary
        Assert.Equal(3, groups.Count);
        var full = groups[0];
        Assert.Equal("Full", full.Name);
        Assert.Equal(new PdfObjectId(10, 0), full.ObjectId);
        Assert.Equal(["View"], full.Intents);
        Assert.Equal((false, true, false), (full.Usage.ViewState, full.Usage.PrintState, full.Usage.ExportState));
        Assert.Equal(("Watermark", 0.5, 2.0), (full.Usage.PrintSubtype, full.Usage.ZoomMin, full.Usage.ZoomMax));
        Assert.Equal(("en-US", true), (full.Usage.LanguageCode, full.Usage.LanguagePreferred));
        Assert.Equal(("Acme", "Artwork"), (full.Usage.CreatorInfoCreator, full.Usage.CreatorInfoSubtype));
        Assert.Equal(("Ind", "HF"), (full.Usage.UserType, full.Usage.PageElementSubtype));
        Assert.Equal(["Ann", "Bob"], full.Usage.UserNames);
        Assert.Equal(7L, Assert.IsType<PdfInteger>(full.Usage.Raw.Get("Custom")).Value);
        Assert.Same(full.Dictionary.Get("Usage"), full.Usage.Raw);

        // Assert: the intents, and a group without a name or usage reads as empty values
        Assert.Equal(["View", "Design"], groups[1].Intents);
        Assert.True(groups[1].HasIntent("Design"));
        Assert.False(groups[1].HasIntent("Other"));
        Assert.Equal(string.Empty, groups[2].Name);
        Assert.Null(groups[2].Usage.ViewState);
        Assert.Empty(groups[2].Usage.Raw);
        Assert.Empty(groups[2].Usage.UserNames);
        Assert.Contains("Full", full.ToString(), StringComparison.Ordinal);
    }

    /// <summary>
    ///     Proves that a group with the intent All applies to every intent.
    /// </summary>
    [Fact]
    public void PdfOptionalContentGroup_HasIntent_All_MatchesAnyIntent()
    {
        // Arrange: a group for all intents
        using var document = OptionalContentTestFile.OpenModel("<< /OCGs [10 0 R] >>", "<< /Type /OCG /Name (A) /Intent /All >>");

        // Act / Assert: it matches View, Design, and a null intent
        var group = document.OptionalContent.Groups[0];
        Assert.True(group.HasIntent("View"));
        Assert.True(group.HasIntent("Design"));
        Assert.True(group.HasIntent(null));
    }

    /// <summary>
    ///     Proves that groups are on or off as the default configuration's base state and lists say, and that
    ///     <see cref="PdfOptionalContentGroup.IsOnByDefault"/> follows.
    /// </summary>
    /// <param name="defaultConfiguration">The <c>/D</c> dictionary.</param>
    /// <param name="firstOn">Whether group 10 is expected on.</param>
    /// <param name="secondOn">Whether group 11 is expected on.</param>
    [Theory]
    [InlineData("<< >>", true, true)]
    [InlineData("<< /BaseState /ON /OFF [11 0 R] >>", true, false)]
    [InlineData("<< /BaseState /OFF >>", false, false)]
    [InlineData("<< /BaseState /OFF /ON [10 0 R] >>", true, false)]
    [InlineData("<< /BaseState /Unchanged /OFF [10 0 R] >>", false, true)]
    [InlineData("<< /BaseState /Unknown /OFF [11 0 R] >>", true, false)]
    public void PdfOptionalContent_DefaultConfiguration_BaseStateAndLists_GroupStates(string defaultConfiguration, bool firstOn, bool secondOn)
    {
        // Arrange: two groups and the configuration under test
        using var document = OptionalContentTestFile.OpenModel(
            $"<< /OCGs [10 0 R 11 0 R] /D {defaultConfiguration} >>",
            OptionalContentTestFile.StandardObjects);
        var optionalContent = document.OptionalContent;

        // Act: ask for the state of each group
        var states = optionalContent.Groups.Select(group => optionalContent.IsOn(group)).ToArray();

        // Assert: as the configuration says, in IsOn, in IsOnByDefault, and in the visibility of a reference to the group
        Assert.Equal([firstOn, secondOn], states);
        Assert.Equal([firstOn, secondOn], optionalContent.Groups.Select(group => group.IsOnByDefault).ToArray());
        Assert.Equal(firstOn, optionalContent.IsVisible(new PdfReference(10, 0)));
        Assert.Equal(secondOn, optionalContent.IsVisible(new PdfReference(11, 0)));
    }

    /// <summary>
    ///     Proves that a document without <c>/D</c> has a synthesized default configuration with every group on.
    /// </summary>
    [Fact]
    public void PdfOptionalContent_DefaultConfiguration_Missing_AllGroupsOn()
    {
        // Arrange: groups and no /D
        using var document = OptionalContentTestFile.OpenModel("<< /OCGs [10 0 R 11 0 R] >>", OptionalContentTestFile.StandardObjects);

        // Act: read the default configuration
        var configuration = document.OptionalContent.DefaultConfiguration;

        // Assert: base state ON with nothing listed, and no issue (an absent /D is allowed)
        Assert.Equal(PdfOptionalContentBaseState.On, configuration.BaseState);
        Assert.Empty(configuration.OffGroups);
        Assert.All(document.OptionalContent.Groups, group => Assert.True(group.IsOnByDefault));
        Assert.Empty(document.OptionalContent.Issues);
    }

    /// <summary>
    ///     Proves that an alternate configuration chosen in the context decides the states, including the base state
    ///     Unchanged, which starts from the default configuration.
    /// </summary>
    [Fact]
    public void PdfOptionalContent_AlternateConfigurations_Context_SelectsStates()
    {
        // Arrange: default 10 on, 11 off; alternates: base OFF with 10 on, and Unchanged with 11 on
        using var document = OptionalContentTestFile.OpenModel(
            "<< /OCGs [10 0 R 11 0 R] /D << /OFF [11 0 R] >> /Configs [ << /Name (Only10) /Creator (Tool) /BaseState /OFF /ON [10 0 R] >> " +
            "<< /BaseState /Unchanged /ON [11 0 R] >> 5 ] >>",
            OptionalContentTestFile.StandardObjects);
        var optionalContent = document.OptionalContent;
        var group10 = optionalContent.Groups[0];
        var group11 = optionalContent.Groups[1];

        // Act: evaluate in each alternate configuration
        var only10 = new PdfOptionalContentContext { Configuration = optionalContent.AlternateConfigurations[0] };
        var unchanged = new PdfOptionalContentContext { Configuration = optionalContent.AlternateConfigurations[1] };

        // Assert: the two configurations (the non-dictionary entry is skipped and reported), and their states
        Assert.Equal(2, optionalContent.AlternateConfigurations.Count);
        Assert.Equal(("Only10", "Tool"), (optionalContent.AlternateConfigurations[0].Name, optionalContent.AlternateConfigurations[0].Creator));
        Assert.Contains(optionalContent.Issues, issue => issue.Message.Contains("/Configs", StringComparison.Ordinal));
        Assert.Equal((true, false), (optionalContent.IsOn(group10, only10), optionalContent.IsOn(group11, only10)));
        Assert.Equal((true, true), (optionalContent.IsOn(group10, unchanged), optionalContent.IsOn(group11, unchanged)));
        Assert.Equal((true, false), (optionalContent.IsOn(group10), optionalContent.IsOn(group11)));
    }

    /// <summary>
    ///     Proves that a group the document does not list is visible, and that a null or unreadable value is visible.
    /// </summary>
    [Fact]
    public void PdfOptionalContent_IsVisible_UnknownOrMissingValue_Visible()
    {
        // Arrange: the standard document and an OCG dictionary it does not list
        using var document = OptionalContentTestFile.OpenModel(OptionalContentTestFile.StandardProperties, OptionalContentTestFile.StandardObjects);
        var optionalContent = document.OptionalContent;

        // Act / Assert: all visible
        Assert.True(optionalContent.IsVisible(null));
        Assert.True(optionalContent.IsVisible(new PdfInteger(3)));
        Assert.True(optionalContent.IsVisible(new PdfReference(99, 0)));
        Assert.True(optionalContent.IsVisible(ContentTestWorld.Parse("<< /Type /OCG /Name (Unlisted) >>")));
        Assert.True(optionalContent.IsVisible(ContentTestWorld.Parse("<< /Foo /Bar >>")));
    }

    /// <summary>
    ///     Proves that groups are found by reference and by the document's dictionary instance, and that anything
    ///     else is not found.
    /// </summary>
    [Fact]
    public void PdfOptionalContent_FindGroup_ReferenceAndDictionary_FindsListedGroups()
    {
        // Arrange: the standard document
        using var document = OptionalContentTestFile.OpenModel(OptionalContentTestFile.StandardProperties, OptionalContentTestFile.StandardObjects);
        var optionalContent = document.OptionalContent;

        // Act: look groups up in the ways content names them
        var byReference = optionalContent.FindGroup(new PdfReference(11, 0));
        var byDictionary = optionalContent.FindGroup(document.Resolve(new PdfReference(11, 0)));

        // Assert: the same group, and nothing for null, an unknown reference, or a copy of the dictionary
        Assert.Same(optionalContent.Groups[1], byReference);
        Assert.Same(byReference, byDictionary);
        Assert.Null(optionalContent.FindGroup(null));
        Assert.Null(optionalContent.FindGroup(new PdfReference(40, 0)));
        Assert.Null(optionalContent.FindGroup(ContentTestWorld.Parse("<< /Type /OCG /Name (Off) >>")));
        Assert.Throws<ArgumentNullException>(() => optionalContent.IsOn(null!));
    }

    /// <summary>
    ///     Proves that a group whose intent does not match the context is ignored (visible), and that it is evaluated
    ///     in a context with its intent.
    /// </summary>
    [Fact]
    public void PdfOptionalContent_IsVisible_IntentMismatch_IgnoredUnlessContextHasIntent()
    {
        // Arrange: a design-only group that the default configuration turns off
        using var document = OptionalContentTestFile.OpenModel(
            "<< /OCGs [10 0 R] /D << /OFF [10 0 R] >> >>",
            "<< /Type /OCG /Name (Design layer) /Intent /Design >>");
        var optionalContent = document.OptionalContent;
        var reference = new PdfReference(10, 0);

        // Act: evaluate for viewing and for design
        var viewing = optionalContent.IsVisible(reference);
        var designing = optionalContent.IsVisible(reference, new PdfOptionalContentContext { Intent = "Design" });

        // Assert: ignored when viewing, hidden when the context asks for the group's intent
        Assert.True(viewing);
        Assert.False(designing);
    }

    /// <summary>
    ///     Proves the four membership policies against hand-evaluated truth tables, including the default AnyOn.
    /// </summary>
    /// <param name="policy">The <c>/P</c> entry text, or empty for none.</param>
    /// <param name="groups">The <c>/OCGs</c> value.</param>
    /// <param name="expected">Whether the content is expected visible.</param>
    [Theory]
    [InlineData("", "[10 0 R 11 0 R]", true)]
    [InlineData("", "[11 0 R]", false)]
    [InlineData("/P /AnyOn", "[11 0 R 11 0 R]", false)]
    [InlineData("/P /AllOn", "[10 0 R 11 0 R]", false)]
    [InlineData("/P /AllOn", "[10 0 R 10 0 R]", true)]
    [InlineData("/P /AnyOff", "[10 0 R 11 0 R]", true)]
    [InlineData("/P /AnyOff", "[10 0 R]", false)]
    [InlineData("/P /AllOff", "[11 0 R 11 0 R]", true)]
    [InlineData("/P /AllOff", "[10 0 R 11 0 R]", false)]
    [InlineData("/P /AllOn", "10 0 R", true)]
    [InlineData("/P /AllOff", "11 0 R", true)]
    [InlineData("/P /AllOff", "[]", true)]
    [InlineData("/P /AllOn", "[10 0 R 7 (x)]", true)]
    public void PdfOptionalContent_IsVisible_MembershipPolicy_TruthTable(string policy, string groups, bool expected)
    {
        // Arrange: the standard document and a membership dictionary over its groups
        using var document = OptionalContentTestFile.OpenModel(OptionalContentTestFile.StandardProperties, OptionalContentTestFile.StandardObjects);
        var membership = ContentTestWorld.Parse($"<< /Type /OCMD /OCGs {groups} {policy} >>");

        // Act: evaluate
        var visible = document.OptionalContent.IsVisible(membership);

        // Assert: as the truth table says
        Assert.Equal(expected, visible);
    }

    /// <summary>
    ///     Proves that a membership dictionary without groups is visible, and that a group the document does not list
    ///     counts as on.
    /// </summary>
    [Fact]
    public void PdfOptionalContent_IsVisible_MembershipWithoutListedGroups_Visible()
    {
        // Arrange: the standard document
        using var document = OptionalContentTestFile.OpenModel(OptionalContentTestFile.StandardProperties, OptionalContentTestFile.StandardObjects);
        var optionalContent = document.OptionalContent;

        // Act / Assert: no groups, and an unlisted group under the policy AllOn, are visible
        Assert.True(optionalContent.IsVisible(ContentTestWorld.Parse("<< /Type /OCMD >>")));
        Assert.True(optionalContent.IsVisible(ContentTestWorld.Parse("<< /Type /OCMD /OCGs [<< /Type /OCG /Name (Unlisted) >>] /P /AllOn >>")));

        // A membership dictionary with no type but a groups entry is recognized by its entries
        Assert.False(optionalContent.IsVisible(ContentTestWorld.Parse("<< /OCGs [11 0 R] >>")));
    }

    /// <summary>
    ///     Proves visibility expressions with And, Or, and Not, nested, against hand-evaluated truth tables; group 10
    ///     is on and group 11 is off.
    /// </summary>
    /// <param name="expression">The <c>/VE</c> array.</param>
    /// <param name="expected">Whether the content is expected visible.</param>
    [Theory]
    [InlineData("[/And 10 0 R 11 0 R]", false)]
    [InlineData("[/And 10 0 R 10 0 R]", true)]
    [InlineData("[/Or 10 0 R 11 0 R]", true)]
    [InlineData("[/Or 11 0 R 11 0 R]", false)]
    [InlineData("[/Not 11 0 R]", true)]
    [InlineData("[/Not 10 0 R]", false)]
    [InlineData("[/And 10 0 R [/Not 11 0 R]]", true)]
    [InlineData("[/Or 11 0 R [/And 10 0 R [/Not 10 0 R]]]", false)]
    [InlineData("[/And [/Or 11 0 R 10 0 R] [/Not [/And 11 0 R 10 0 R]] 10 0 R]", true)]
    public void PdfOptionalContent_IsVisible_VisibilityExpression_TruthTable(string expression, bool expected)
    {
        // Arrange: the standard document and a membership dictionary whose /VE is the expression
        using var document = OptionalContentTestFile.OpenModel(OptionalContentTestFile.StandardProperties, OptionalContentTestFile.StandardObjects);
        var membership = ContentTestWorld.Parse($"<< /Type /OCMD /VE {expression} >>");

        // Act: evaluate
        var visible = document.OptionalContent.IsVisible(membership);

        // Assert: as the truth table says, with no issue
        Assert.Equal(expected, visible);
        Assert.Empty(document.OptionalContent.Issues);
    }

    /// <summary>
    ///     Proves that a visibility expression decides and the groups and policy of the same dictionary are ignored.
    /// </summary>
    [Fact]
    public void PdfOptionalContent_IsVisible_VisibilityExpressionAndGroups_ExpressionWins()
    {
        // Arrange: groups and policy that alone would be visible (AnyOn over group 10), and an expression that is not
        using var document = OptionalContentTestFile.OpenModel(OptionalContentTestFile.StandardProperties, OptionalContentTestFile.StandardObjects);
        var membership = ContentTestWorld.Parse("<< /Type /OCMD /OCGs [10 0 R] /P /AnyOn /VE [/Not 10 0 R] >>");

        // Act / Assert: the expression wins
        Assert.False(document.OptionalContent.IsVisible(membership));
    }

    /// <summary>
    ///     Proves that a malformed visibility expression is visible and is reported, never thrown.
    /// </summary>
    /// <param name="expression">The malformed <c>/VE</c> value.</param>
    [Theory]
    [InlineData("[/Xor 10 0 R 11 0 R]")]
    [InlineData("[/Not 10 0 R 11 0 R]")]
    [InlineData("[/And]")]
    [InlineData("[10 0 R 11 0 R]")]
    [InlineData("[/And 10 0 R 5]")]
    [InlineData("[/And 10 0 R << /Foo /Bar >>]")]
    [InlineData("5")]
    public void PdfOptionalContent_IsVisible_MalformedExpression_VisibleAndReported(string expression)
    {
        // Arrange: the standard document and a membership dictionary with the malformed expression
        using var document = OptionalContentTestFile.OpenModel(OptionalContentTestFile.StandardProperties, OptionalContentTestFile.StandardObjects);
        var optionalContent = document.OptionalContent;
        var membership = ContentTestWorld.Parse($"<< /Type /OCMD /VE {expression} >>");

        // Act: evaluate twice
        var first = optionalContent.IsVisible(membership);
        var second = optionalContent.IsVisible(membership);

        // Assert: visible, and one issue of the optional content kind (the same defect is not reported twice)
        Assert.True(first);
        Assert.True(second);
        var issue = Assert.Single(optionalContent.Issues);
        Assert.Equal(PdfIssueKind.OptionalContent, issue.Kind);
    }

    /// <summary>
    ///     Proves that a visibility expression nested deeper than 16 levels, or with more than 1,024 nodes, is
    ///     visible and reported, while one at the depth limit is evaluated.
    /// </summary>
    [Fact]
    public void PdfOptionalContent_IsVisible_ExpressionBounds_VisibleAndReported()
    {
        // Arrange: Not nested 15 times over the on group (evaluates to false at the depth limit), 16 times (too deep),
        // and an Or of 1,100 off groups (false, but too many nodes)
        using var document = OptionalContentTestFile.OpenModel(OptionalContentTestFile.StandardProperties, OptionalContentTestFile.StandardObjects);
        var optionalContent = document.OptionalContent;
        static string Nested(int depth) => string.Concat(Enumerable.Repeat("[/Not ", depth)) + "10 0 R" + new string(']', depth);
        var atLimit = ContentTestWorld.Parse($"<< /Type /OCMD /VE {Nested(15)} >>");
        var tooDeep = ContentTestWorld.Parse($"<< /Type /OCMD /VE {Nested(16)} >>");
        var tooWide = ContentTestWorld.Parse($"<< /Type /OCMD /VE [/Or {string.Concat(Enumerable.Repeat("11 0 R ", 1100))}] >>");

        // Act / Assert: the limit is evaluated (an odd number of Not over an on group is off), the others are visible
        Assert.False(optionalContent.IsVisible(atLimit));
        Assert.Empty(optionalContent.Issues);
        Assert.True(optionalContent.IsVisible(tooDeep));
        Assert.True(optionalContent.IsVisible(tooWide));
        Assert.Equal(2, optionalContent.Issues.Count);
        Assert.All(optionalContent.Issues, issue => Assert.Equal(PdfIssueKind.OptionalContent, issue.Kind));
        Assert.Equal(
            [(nameof(PdfOptionalContent.MaxExpressionDepth), (long?)PdfOptionalContent.MaxExpressionDepth), (nameof(PdfOptionalContent.MaxExpressionNodes), PdfOptionalContent.MaxExpressionNodes)],
            optionalContent.Issues.Select(issue => (issue.LimitName, issue.LimitValue)).ToArray());
    }

    /// <summary>
    ///     Proves that a membership dictionary over more than 1,024 groups is visible and reported, while one at the
    ///     bound is evaluated.
    /// </summary>
    [Fact]
    public void PdfOptionalContent_IsVisible_MembershipBounds_VisibleAndReported()
    {
        // Arrange: an AllOn membership over 1,024 references to the off group (false) and one over 1,025 (too many)
        using var document = OptionalContentTestFile.OpenModel(OptionalContentTestFile.StandardProperties, OptionalContentTestFile.StandardObjects);
        var optionalContent = document.OptionalContent;
        static PdfObject Membership(int count) =>
            ContentTestWorld.Parse($"<< /Type /OCMD /P /AllOn /OCGs [{string.Concat(Enumerable.Repeat("11 0 R ", count))}] >>");

        // Act / Assert: the bound is evaluated (the off group hides the content), over it the content is visible and reported
        Assert.False(optionalContent.IsVisible(Membership(PdfOptionalContent.MaxMembershipGroups)));
        Assert.Empty(optionalContent.Issues);
        Assert.True(optionalContent.IsVisible(Membership(PdfOptionalContent.MaxMembershipGroups + 1)));
        var issue = Assert.Single(optionalContent.Issues);
        Assert.Equal(PdfIssueKind.OptionalContent, issue.Kind);
        Assert.Equal(nameof(PdfOptionalContent.MaxMembershipGroups), issue.LimitName);
        Assert.Equal(PdfOptionalContent.MaxMembershipGroups, issue.LimitValue);
    }

    /// <summary>
    ///     Proves that a document with more than 100,000 groups has the first 100,000 read and one issue that names
    ///     the limit.
    /// </summary>
    [Fact]
    public void PdfOptionalContent_Reading_GroupBound_CutAndReported()
    {
        // Arrange: 100,001 distinct groups listed in /OCGs
        var count = PdfOptionalContent.MaxGroups + 1;
        var references = string.Join(' ', Enumerable.Range(10, count).Select(number => $"{number} 0 R"));
        var objects = Enumerable.Repeat("<< /Type /OCG >>", count).ToArray();
        using var document = OptionalContentTestFile.OpenModel($"<< /OCGs [{references}] >>", objects);

        // Act: read the groups and issues
        var optionalContent = document.OptionalContent;

        // Assert: the bound cuts the read with one issue that names it
        Assert.Equal(PdfOptionalContent.MaxGroups, optionalContent.Groups.Count);
        var issue = Assert.Single(optionalContent.Issues);
        Assert.Equal(nameof(PdfOptionalContent.MaxGroups), issue.LimitName);
        Assert.Equal(PdfOptionalContent.MaxGroups, issue.LimitValue);
    }

    /// <summary>
    ///     Proves that the automatic states of a configuration apply for their event: a group that says it does not
    ///     print is off when printing, and nothing changes when viewing or when automatic states are not applied.
    /// </summary>
    [Fact]
    public void PdfOptionalContent_AutoStates_PrintEvent_UsageOverridesBaseState()
    {
        // Arrange: group 10 is on by default but does not print; group 11 is off by default but prints; both listed
        // for the Print event with the category Print; group 12 says it views off and prints on
        using var document = OptionalContentTestFile.OpenModel(
            "<< /OCGs [10 0 R 11 0 R 12 0 R] /D << /OFF [11 0 R] /AS [ << /Event /Print /Category [/Print] /OCGs [10 0 R 11 0 R] >> " +
            "<< /Event /View /Category [/View] /OCGs [12 0 R] >> << /Event /Bogus /Category [/Print] /OCGs [12 0 R] >> 3 ] >> >>",
            "<< /Type /OCG /Name (NoPrint) /Usage << /Print << /PrintState /OFF >> >> >>",
            "<< /Type /OCG /Name (Prints) /Usage << /Print << /PrintState /ON >> >> >>",
            "<< /Type /OCG /Name (ViewOff) /Usage << /View << /ViewState /OFF >> /Print << /PrintState /ON >> >> >>");
        var optionalContent = document.OptionalContent;
        var groups = optionalContent.Groups;

        // Act: evaluate when viewing, printing, and printing without automatic states
        bool[] States(PdfOptionalContentContext? context) => groups.Select(group => optionalContent.IsOn(group, context)).ToArray();
        var viewing = States(null);
        var printing = States(PdfOptionalContentContext.ForPrint);
        var printingPlain = States(PdfOptionalContentContext.ForPrint with { ApplyAutoStates = false });

        // Assert: viewing applies the View entry (group 12 off); printing flips groups 10 and 11; plain printing does not
        Assert.Equal([true, false, false], viewing);
        Assert.Equal([false, true, true], printing);
        Assert.Equal([true, false, true], printingPlain);
        Assert.Equal(3, optionalContent.DefaultConfiguration.AutoStates.Count);
        Assert.Null(optionalContent.DefaultConfiguration.AutoStates[2].Event);
        Assert.Equal((PdfOptionalContentEvent?)PdfOptionalContentEvent.Print, optionalContent.DefaultConfiguration.AutoStates[0].Event);
    }

    /// <summary>
    ///     Proves that with several categories a group is on only when every category that states a value says on.
    /// </summary>
    [Fact]
    public void PdfOptionalContent_AutoStates_SeveralCategories_AllStatedMustBeOn()
    {
        // Arrange: a group that views on and prints off, listed for View with both categories; one with no states
        using var document = OptionalContentTestFile.OpenModel(
            "<< /OCGs [10 0 R 11 0 R] /D << /OFF [11 0 R] /AS [ << /Event /View /Category [/View /Print /Zoom] /OCGs [10 0 R 11 0 R] >> ] >> >>",
            "<< /Type /OCG /Name (Mixed) /Usage << /View << /ViewState /ON >> /Print << /PrintState /OFF >> >> >>",
            "<< /Type /OCG /Name (Silent) >>");
        var optionalContent = document.OptionalContent;

        // Act / Assert: the mixed group is off; the group without usage keeps its base state (off)
        Assert.False(optionalContent.IsOn(optionalContent.Groups[0]));
        Assert.False(optionalContent.IsOn(optionalContent.Groups[1]));
    }

    /// <summary>
    ///     Proves that the display order, radio button groups, locked groups, list mode, and intents of a
    ///     configuration are read, with labels and nesting.
    /// </summary>
    [Fact]
    public void PdfOptionalContent_Configuration_OrderRadioButtonsLocked_Read()
    {
        // Arrange: an order with a nested list under a group, a label, and a labeled list
        using var document = OptionalContentTestFile.OpenModel(
            "<< /OCGs [10 0 R 11 0 R] /D << /Name (Default) /Creator (Maker) /Intent [/View /Design] /ListMode /VisiblePages " +
            "/Order [10 0 R [11 0 R] (Label) [(Sub) 10 0 R] [11 0 R]] /RBGroups [[10 0 R 11 0 R] [11 0 R 99 0 R]] /Locked [11 0 R] >> >>",
            OptionalContentTestFile.StandardObjects);
        var optionalContent = document.OptionalContent;
        var configuration = optionalContent.DefaultConfiguration;

        // Act: read the order
        var order = configuration.Order;

        // Assert: the entries (the last array nests under the labeled list before it)
        Assert.Equal(("Default", "Maker", "VisiblePages"), (configuration.Name, configuration.Creator, configuration.ListMode));
        Assert.Equal(["View", "Design"], configuration.Intents);
        Assert.Equal(3, order.Count);
        Assert.Same(optionalContent.Groups[0], order[0].Group);
        Assert.Same(optionalContent.Groups[1], Assert.Single(order[0].Children).Group);
        Assert.Equal("Label", order[1].Label);
        Assert.Empty(order[1].Children);
        Assert.Equal("Sub", order[2].Label);
        Assert.Equal(2, order[2].Children.Count);
        Assert.Same(optionalContent.Groups[0], order[2].Children[0].Group);
        Assert.Equal(2, configuration.RadioButtonGroups.Count);
        Assert.Equal(2, configuration.RadioButtonGroups[0].Count);
        Assert.Single(configuration.RadioButtonGroups[1]);
        Assert.Same(optionalContent.Groups[1], Assert.Single(configuration.LockedGroups));
        Assert.Contains("Default", configuration.ToString(), StringComparison.Ordinal);

        // Assert: radio buttons and locks are reported, not enforced: both groups are on although a radio group lists both
        Assert.True(optionalContent.IsOn(optionalContent.Groups[0]));
        Assert.True(optionalContent.IsOn(optionalContent.Groups[1]));
    }

    /// <summary>
    ///     Proves that a display order nested deeper than the bound is cut with an issue and does not recurse without
    ///     limit.
    /// </summary>
    [Fact]
    public void PdfOptionalContent_Configuration_DeepOrder_BoundedAndReported()
    {
        // Arrange: an order nested 40 levels deep
        var order = string.Concat(Enumerable.Repeat("[", 40)) + "10 0 R" + new string(']', 40);
        using var document = OptionalContentTestFile.OpenModel(
            $"<< /OCGs [10 0 R] /D << /Order {order} >> >>",
            "<< /Type /OCG /Name (A) >>");

        // Act: read
        var optionalContent = document.OptionalContent;

        // Assert: an issue names the depth limit, and the model still reads
        var issue = Assert.Single(optionalContent.Issues);
        Assert.Equal(PdfIssueKind.OptionalContent, issue.Kind);
        Assert.Equal("MaxOrderDepth", issue.LimitName);
        Assert.Single(optionalContent.Groups);
    }

    /// <summary>
    ///     Proves that damaged properties are read as far as possible, with each defect reported as an issue and
    ///     nothing thrown.
    /// </summary>
    [Fact]
    public void PdfOptionalContent_Reading_DamagedProperties_ReportedNotThrown()
    {
        // Arrange: groups with a missing object, an integer, and a duplicate; a /D that is not a dictionary
        using var damaged = OptionalContentTestFile.OpenModel(
            "<< /OCGs [10 0 R 99 0 R 7 10 0 R] /D 5 >>",
            "<< /Type /OCG /Name (A) >>");
        using var noArray = OptionalContentTestFile.OpenModel("<< /OCGs 5 >>");
        using var badLists = OptionalContentTestFile.OpenModel(
            "<< /OCGs [10 0 R] /D << /ON [10 0 R 40 0 R] /OFF 7 >> /Configs 5 >>",
            "<< /Type /OCG /Name (A) >>");

        // Act: read the issues of each
        var damagedIssues = damaged.OptionalContent.Issues;
        var noArrayIssues = noArray.OptionalContent.Issues;
        var badListIssues = badLists.OptionalContent.Issues;

        // Assert: the good group is kept; the defects are issues of the optional content kind
        Assert.Single(damaged.OptionalContent.Groups);
        Assert.Equal(4, damagedIssues.Count);
        Assert.All(damagedIssues, issue => Assert.Equal(PdfIssueKind.OptionalContent, issue.Kind));
        Assert.Contains(damagedIssues, issue => issue.Message.Contains("/D", StringComparison.Ordinal));
        Assert.Empty(noArray.OptionalContent.Groups);
        Assert.Single(noArrayIssues);
        Assert.Contains(badListIssues, issue => issue.Message.Contains("/ON", StringComparison.Ordinal));
        Assert.Contains(badListIssues, issue => issue.Message.Contains("/Configs", StringComparison.Ordinal));
    }

    /// <summary>
    ///     Proves that the issue list is bounded: after 100 issues one issue says later ones are not recorded.
    /// </summary>
    [Fact]
    public void PdfOptionalContent_Reading_ManyIssues_BoundedList()
    {
        // Arrange: 150 entries that are not groups
        using var document = OptionalContentTestFile.OpenModel($"<< /OCGs [{string.Join(' ', Enumerable.Range(1, 150))}] >>");

        // Act: read the issues
        var issues = document.OptionalContent.Issues;

        // Assert: 100 issues and the closing one
        Assert.Equal(101, issues.Count);
        Assert.Contains("More than 100", issues[^1].Message, StringComparison.Ordinal);
    }
}
