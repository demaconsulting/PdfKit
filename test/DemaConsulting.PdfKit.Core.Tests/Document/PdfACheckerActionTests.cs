using DemaConsulting.PdfKit.Core.Tests.TestSupport;
using DemaConsulting.PdfKit.Objects;

namespace DemaConsulting.PdfKit.Core.Tests.Document;

/// <summary>
///     Unit tests for the PdfAChecker unit that concern the action types: they are an allow-list in every part, as in
///     veraPDF 1.30 (rule 6.6.1-1 of PDF/A-1 and PDF/A-4, 6.5.1-1 of PDF/A-2 and PDF/A-3), so an action type that is not
///     on the list of the part, one that ISO 32000 does not define, and an action dictionary without <c>/S</c> are
///     reported, wherever the action is (the open action, the action of an annotation, a chained action, and an
///     additional action).
/// </summary>
/// <remarks>
///     PdfKit writes PDF/A-3 only, so a document of another part is the saved PDF/A-3 document with its XMP identification
///     changed (see <see cref="PdfATestDocuments"/>); each test adds the action to the reopened document through the
///     public object model. Only the issues of kind <see cref="PdfAIssueKind.ForbiddenAction"/> are looked at, because
///     other rules (such as the additional actions of the catalog) report the same construct in some parts.
/// </remarks>
public class PdfACheckerActionTests
{
    /// <summary>
    ///     Gets the issues of kind <see cref="PdfAIssueKind.ForbiddenAction"/> of a document of a level that was changed after
    ///     it was reopened.
    /// </summary>
    /// <param name="level">The level: <c>1b</c>, <c>2b</c>, <c>3b</c>, <c>4</c>, <c>4e</c>, or <c>4f</c>.</param>
    /// <param name="reopened">Changes the reopened document.</param>
    /// <returns>The messages of the issues.</returns>
    private static List<string> ActionMessages(string level, Action<PdfDocument> reopened)
    {
        using var document = level switch
        {
            "1b" => PdfATestDocuments.Claiming(1, "B", reopened: reopened),
            "2b" => PdfATestDocuments.Claiming(2, "B", reopened: reopened),
            "3b" => PdfATestDocuments.Claiming(3, "B", reopened: reopened),
            "4" => PdfATestDocuments.ClaimingPart4(null, null, reopened),
            "4e" => PdfATestDocuments.ClaimingPart4("E", null, reopened),
            _ => PdfATestDocuments.ClaimingPart4("F", null, reopened),
        };
        return PdfAChecker.Check(document).Where(issue => issue.Kind == PdfAIssueKind.ForbiddenAction).Select(issue => issue.Message).ToList();
    }

    /// <summary>
    ///     Gets the profile of a level that a test names with the text of its part and letter.
    /// </summary>
    /// <param name="level">The level: <c>1b</c>, <c>2b</c>, <c>3b</c>, <c>4</c>, <c>4e</c>, or <c>4f</c>.</param>
    /// <returns>The profile.</returns>
    private static PdfAProfile ProfileOf(string level) => PdfAProfile.For(level switch
    {
        "1b" => PdfAConformance.A1b,
        "2b" => PdfAConformance.A2b,
        "3b" => PdfAConformance.A3b,
        "4" => PdfAConformance.A4,
        "4e" => PdfAConformance.A4e,
        _ => PdfAConformance.A4f,
    });

    /// <summary>
    ///     Gets the allowed action types of a profile as a message lists them.
    /// </summary>
    /// <param name="profile">The profile.</param>
    /// <returns>The list, in order.</returns>
    private static string AllowedList(PdfAProfile profile) => string.Join(", ", profile.AllowedActions.Order(StringComparer.Ordinal));

    /// <summary>
    ///     Makes an action dictionary.
    /// </summary>
    /// <param name="type">The action type.</param>
    /// <returns>The dictionary.</returns>
    private static PdfDictionary ActionOf(string type) => new() { ["S"] = new PdfName(type) };

    /// <summary>
    ///     Makes a link annotation with an action.
    /// </summary>
    /// <param name="action">The action.</param>
    /// <returns>The annotation dictionary.</returns>
    private static PdfDictionary LinkWith(PdfObject action) => new()
    {
        ["Type"] = new PdfName("Annot"),
        ["Subtype"] = new PdfName("Link"),
        ["Rect"] = new PdfArray { new PdfInteger(10), new PdfInteger(10), new PdfInteger(50), new PdfInteger(30) },
        ["Border"] = new PdfArray { new PdfInteger(0), new PdfInteger(0), new PdfInteger(0) },
        ["A"] = action,
    };

    /// <summary>
    ///     Puts an action in each of the places where one can be, one document per place: the open action, the action of
    ///     a link annotation, the action that follows another (a chain), the action of an additional-actions entry, and an
    ///     action that is an indirect object.
    /// </summary>
    /// <param name="make">Makes the action.</param>
    /// <returns>The places and the changes that put the action there.</returns>
    private static IEnumerable<(string Place, Action<PdfDocument> Change)> Places(Func<PdfObject> make)
    {
        yield return ("the open action", built => built.Catalog["OpenAction"] = make());
        yield return ("a link annotation", built => built.Pages[0].Dictionary["Annots"] = new PdfArray { LinkWith(make()) });
        yield return ("a chained action", built => built.Catalog["OpenAction"] = new PdfDictionary
        {
            ["S"] = new PdfName("Named"),
            ["N"] = new PdfName("NextPage"),
            ["Next"] = new PdfArray { ActionOf("GoTo"), make() },
        });
        yield return ("an additional action", built => built.Catalog["AA"] = new PdfDictionary { ["WC"] = make() });
        yield return ("an indirect action", built => built.Catalog["OpenAction"] = built.AddObject(make()));
    }

    /// <summary>
    ///     Proves that an action type that ISO 32000 does not define is reported in every part and wherever the action is,
    ///     with the allowed types and the clause of the part (veraPDF reports it as 6.6.1-1 in PDF/A-1 and PDF/A-4 and as
    ///     6.5.1-1 in PDF/A-2 and PDF/A-3 for the open action, the action of a link, a chained action, and an additional
    ///     action).
    /// </summary>
    /// <param name="level">The level.</param>
    [Theory]
    [InlineData("1b")]
    [InlineData("2b")]
    [InlineData("3b")]
    [InlineData("4")]
    [InlineData("4e")]
    [InlineData("4f")]
    public void PdfAChecker_Check_UnknownActionType_ReportedWhereverTheActionIs(string level)
    {
        // Arrange
        var profile = ProfileOf(level);
        var expected = $"The document uses an action of the unknown type Bogus; {profile.PartName} allows only the action types {AllowedList(profile)} ({profile.ActionClause}).";

        foreach (var (place, change) in Places(() => ActionOf("Bogus")))
        {
            // Act
            var messages = ActionMessages(level, change);

            // Assert
            Assert.True(messages.SequenceEqual([expected]), $"{level}, {place}: {string.Join(" | ", messages)}");
        }
    }

    /// <summary>
    ///     Proves the message of an unknown action type for one level, with the clause of the part.
    /// </summary>
    [Fact]
    public void PdfAChecker_Check_UnknownActionType_MessageNamesTheTypeTheAllowedTypesAndTheClause()
    {
        // Arrange and act
        var part2 = ActionMessages("2b", built => built.Catalog["OpenAction"] = ActionOf("Bogus"));
        var part4 = ActionMessages("4", built => built.Catalog["OpenAction"] = ActionOf("Bogus"));

        // Assert
        Assert.Equal(
            ["The document uses an action of the unknown type Bogus; PDF/A-2 allows only the action types GoTo, GoToE, GoToR, Named, SubmitForm, Thread, URI (ISO 19005-2, 6.5.1)."],
            part2);
        Assert.Equal(
            ["The document uses an action of the unknown type Bogus; PDF/A-4 allows only the action types GoTo, GoToDp, GoToE, GoToR, JavaScript, Named, RichMediaExecute, SubmitForm, Thread, URI (ISO 19005-4, 6.6.1)."],
            part4);
    }

    /// <summary>
    ///     Proves that an action dictionary without <c>/S</c> is reported in every part (veraPDF reports it as 6.6.1-1 or
    ///     6.5.1-1 for a dictionary with only <c>/Type /Action</c> and for one with unrelated keys), and that the
    ///     dictionaries are counted.
    /// </summary>
    /// <param name="level">The level.</param>
    [Theory]
    [InlineData("1b")]
    [InlineData("2b")]
    [InlineData("3b")]
    [InlineData("4")]
    [InlineData("4e")]
    [InlineData("4f")]
    public void PdfAChecker_Check_ActionWithoutType_Reported(string level)
    {
        // Arrange
        var profile = ProfileOf(level);
        var suffix = $"; {profile.PartName} allows only the action types {AllowedList(profile)} ({profile.ActionClause}).";
        var typeOnly = new PdfDictionary { ["Type"] = new PdfName("Action") };
        var unrelated = new PdfDictionary { ["Foo"] = new PdfName("Bar") };

        // Act
        var typeOnlyMessages = ActionMessages(level, built => built.Catalog["OpenAction"] = typeOnly);
        var unrelatedMessages = ActionMessages(level, built => built.Pages[0].Dictionary["Annots"] = new PdfArray { LinkWith(unrelated) });
        var bothMessages = ActionMessages(level, built =>
        {
            built.Catalog["OpenAction"] = new PdfDictionary { ["Type"] = new PdfName("Action") };
            built.Pages[0].Dictionary["Annots"] = new PdfArray { LinkWith(new PdfDictionary { ["Foo"] = new PdfName("Bar") }) };
        });

        // Assert
        Assert.Equal(["1 action dictionary(ies) have no action type (/S)" + suffix], typeOnlyMessages);
        Assert.Equal(["1 action dictionary(ies) have no action type (/S)" + suffix], unrelatedMessages);
        Assert.Equal(["2 action dictionary(ies) have no action type (/S)" + suffix], bothMessages);
    }

    /// <summary>
    ///     Proves that every action type on the list of a part is accepted (in a chain that holds them all), that a named
    ///     action needs a page navigation name, and that a type that PDF/A names as forbidden for the part keeps its message.
    /// </summary>
    /// <param name="level">The level.</param>
    [Theory]
    [InlineData("1b")]
    [InlineData("2b")]
    [InlineData("3b")]
    [InlineData("4")]
    [InlineData("4e")]
    [InlineData("4f")]
    public void PdfAChecker_Check_AllowedActionTypes_AcceptedAndForbiddenOnesKeepTheirMessage(string level)
    {
        // Arrange
        var profile = ProfileOf(level);
        var chain = new PdfArray();
        foreach (var type in profile.AllowedActions)
        {
            var action = ActionOf(type);
            if (type == "Named")
            {
                action["N"] = new PdfName("NextPage");
            }

            chain.Add(action);
        }

        var forbidden = PdfAProfile.KnownActions.Where(type => !profile.AllowedActions.Contains(type)).Order(StringComparer.Ordinal).ToList();

        // Act
        var allowed = ActionMessages(level, built => built.Catalog["OpenAction"] = new PdfDictionary { ["S"] = new PdfName("GoTo"), ["Next"] = chain });
        var navigation = ActionMessages(level, built => built.Catalog["OpenAction"] = new PdfDictionary { ["S"] = new PdfName("Named"), ["N"] = new PdfName("Print") });
        var all = ActionMessages(level, built => built.Catalog["OpenAction"] = new PdfDictionary { ["S"] = new PdfName("GoTo"), ["Next"] = new PdfArray(forbidden.Select(type => (PdfObject)ActionOf(type))) });

        // Assert
        Assert.Empty(allowed);
        Assert.Equal(["The document uses the Named Print action, which PDF/A forbids."], navigation);
        Assert.Equal(forbidden.Select(type => $"The document uses the {type} action, which PDF/A forbids."), all);
    }

    /// <summary>
    ///     Proves that a dictionary with an <c>/S</c> entry that is not an action is not reported: a structure element, a
    ///     transparency group, and the attributes in the <c>/A</c> entry of a structure element, which have no action type.
    /// </summary>
    /// <param name="level">The level.</param>
    [Theory]
    [InlineData("1b")]
    [InlineData("2b")]
    [InlineData("3b")]
    [InlineData("4")]
    [InlineData("4e")]
    [InlineData("4f")]
    public void PdfAChecker_Check_DictionariesThatAreNotActions_AreNotReported(string level)
    {
        // Arrange and act
        var messages = ActionMessages(level, built =>
        {
            built.Catalog["Element"] = built.AddObject(new PdfDictionary
            {
                ["Type"] = new PdfName("StructElem"),
                ["S"] = new PdfName("P"),
                ["A"] = new PdfDictionary { ["O"] = new PdfName("Layout"), ["Placement"] = new PdfName("Block") },
            });
            built.Catalog["Role"] = built.AddObject(new PdfDictionary { ["S"] = new PdfName("Document") });
            built.Pages[0].Dictionary["Group"] = new PdfDictionary { ["S"] = new PdfName("Transparency"), ["CS"] = new PdfName("DeviceRGB") };
            built.Pages[0].Dictionary["Annots"] = new PdfArray
            {
                new PdfDictionary { ["Type"] = new PdfName("Annot"), ["Subtype"] = new PdfName("Text"), ["Rect"] = new PdfArray { new PdfInteger(1), new PdfInteger(1), new PdfInteger(2), new PdfInteger(2) } },
            };
        });

        // Assert
        Assert.Empty(messages);
    }

    /// <summary>
    ///     Proves that a chain of actions that loops ends, and that a chain as long as a file does not overflow the stack
    ///     and still reports an action at its end.
    /// </summary>
    [Fact]
    public void PdfAChecker_Check_ActionChains_LoopsEndAndLongChainsAreFollowed()
    {
        // Arrange: an action that names itself as the next one, and a long chain of indirect actions that ends with an unknown type
        static void Loop(PdfDocument built)
        {
            var loop = ActionOf("GoTo");
            var reference = built.AddObject(loop);
            loop["Next"] = reference;
            built.Catalog["OpenAction"] = reference;
        }

        static void Long(PdfDocument built)
        {
            PdfObject next = built.AddObject(ActionOf("Bogus"));
            for (var index = 0; index < 20_000; index++)
            {
                var action = ActionOf("GoTo");
                action["Next"] = next;
                next = built.AddObject(action);
            }

            built.Catalog["OpenAction"] = next;
        }

        // Act
        var loop = ActionMessages("2b", Loop);
        var chain = ActionMessages("2b", Long);

        // Assert
        Assert.Empty(loop);
        Assert.Single(chain);
        Assert.Contains("an action of the unknown type Bogus", chain[0]);
    }

    /// <summary>
    ///     Proves the action types of a PDF/A-2 document that PDF/A-4 allows (JavaScript, rich media execution, and going
    ///     to a document part) are still reported in PDF/A-2 and PDF/A-3 as forbidden types, and not as unknown ones.
    /// </summary>
    [Fact]
    public void PdfAChecker_Check_TypesOfLaterParts_AreForbiddenNotUnknownInEarlierParts()
    {
        // Arrange and act
        var part1 = ActionMessages("1b", built => built.Catalog["OpenAction"] = ActionOf("GoToE"));
        var part2 = ActionMessages("2b", built => built.Catalog["OpenAction"] = ActionOf("GoToDp"));
        var part4 = ActionMessages("4", built => built.Catalog["OpenAction"] = ActionOf("GoToDp"));

        // Assert
        Assert.Equal(["The document uses the GoToE action, which PDF/A forbids."], part1);
        Assert.Equal(["The document uses the GoToDp action, which PDF/A forbids."], part2);
        Assert.Empty(part4);
    }
}
