namespace DemaConsulting.PdfKit.Core.Tests.Document;

/// <summary>
///     Unit tests for the PdfAProfile unit: <see cref="PdfAProfile"/> (the per-level rule data) and the claim mapping of
///     <see cref="PdfAIdentification.TryGetConformance(out PdfAConformance)"/>.
/// </summary>
public class PdfAProfileTests
{
    /// <summary>
    ///     Proves that there is one profile per conformance level, in the order of the enumeration, and that the
    ///     identity of each (part, letter, name) follows the member name.
    /// </summary>
    [Fact]
    public void PdfAProfile_All_OneProfilePerLevel_IdentityFollowsName()
    {
        // Arrange and act
        var profiles = PdfAProfile.All();

        // Assert
        Assert.Equal(Enum.GetValues<PdfAConformance>().OrderBy(level => (int)level), profiles.Select(profile => profile.Level));
        foreach (var profile in profiles)
        {
            var name = profile.Level.ToString();
            Assert.Equal(int.Parse(name[1..2], System.Globalization.CultureInfo.InvariantCulture), profile.Part);
            Assert.Equal(name.Length > 2 ? name[2..].ToUpperInvariant() : null, profile.Letter);
            Assert.Equal($"PDF/A-{name[1..]}", profile.Name);
            Assert.Equal($"PDF/A-{name[1..2]}", profile.PartName);
            Assert.Same(profile, PdfAProfile.For(profile.Level));
        }
    }

    /// <summary>
    ///     Proves that an undefined level is refused.
    /// </summary>
    [Fact]
    public void PdfAProfile_For_UndefinedLevel_Throws() =>
        Assert.Throws<ArgumentOutOfRangeException>(() => PdfAProfile.For((PdfAConformance)99));

    /// <summary>
    ///     Proves what each supported level requires: tags and Unicode by letter, the language only for PDF/A-3a, and the
    ///     header range, the extension schemas, and the Info and XMP equivalence that PDF/A-2 and PDF/A-3 share.
    /// </summary>
    /// <param name="level">The level.</param>
    /// <param name="tags">Whether the level needs tags.</param>
    /// <param name="unicode">Whether the level needs Unicode.</param>
    /// <param name="language">Whether the level needs a language.</param>
    [Theory]
    [InlineData(PdfAConformance.A2a, true, true, false)]
    [InlineData(PdfAConformance.A2b, false, false, false)]
    [InlineData(PdfAConformance.A2u, false, true, false)]
    [InlineData(PdfAConformance.A3a, true, true, true)]
    [InlineData(PdfAConformance.A3b, false, false, false)]
    [InlineData(PdfAConformance.A3u, false, true, false)]
    public void PdfAProfile_For_SupportedLevels_RequirementsByLetter(PdfAConformance level, bool tags, bool unicode, bool language)
    {
        // Arrange and act
        var profile = PdfAProfile.For(level);

        // Assert
        Assert.Equal(tags, profile.RequiresTags);
        Assert.Equal(unicode, profile.RequiresUnicode);
        Assert.Equal(language, profile.RequiresLanguage);
        Assert.Equal(new Version(1, 0), profile.MinHeaderVersion);
        Assert.Equal(new Version(1, 7), profile.MaxHeaderVersion);
        Assert.Equal(4, profile.MaxIccMajorVersion);
        Assert.True(profile.RequiresExtensionSchemas);
        Assert.False(profile.RequiresInfoXmpEquivalence);
        Assert.True(profile.ForbidsCatalogAdditionalActions);
        Assert.True(profile.ForbidsPageAdditionalActions);
        Assert.True(profile.RequiresFileSpecificationNames);
        Assert.DoesNotContain("JavaScript", profile.AllowedActions);
        Assert.DoesNotContain("SetState", profile.AllowedActions);
        Assert.DoesNotContain("NoOp", profile.AllowedActions);
        Assert.DoesNotContain("RichMediaExecute", profile.AllowedActions);
        Assert.DoesNotContain("GoToDp", profile.AllowedActions);
        Assert.Contains("GoToE", profile.AllowedActions);
        Assert.Contains("Polygon", profile.AllowedAnnotations);
        Assert.DoesNotContain("Movie", profile.AllowedAnnotations);
    }

    /// <summary>
    ///     Proves what the levels of PDF/A-1 require and forbid, which differs from PDF/A-2 and PDF/A-3 in what PDF 1.4
    ///     does not have (transparency, optional content, embedded files, cross-reference and object streams, JPEG 2000),
    ///     in the action and annotation allow-lists, in the ICC version, and in the Info and XMP equivalence.
    /// </summary>
    /// <param name="level">The level.</param>
    /// <param name="tags">Whether the level needs tags.</param>
    [Theory]
    [InlineData(PdfAConformance.A1a, true)]
    [InlineData(PdfAConformance.A1b, false)]
    public void PdfAProfile_For_Part1_RulesOfPdf14(PdfAConformance level, bool tags)
    {
        // Arrange and act
        var profile = PdfAProfile.For(level);

        // Assert
        Assert.Equal(tags, profile.RequiresTags);
        Assert.Equal(tags, profile.RequiresUnicode);
        Assert.False(profile.RequiresLanguage);
        Assert.Equal(2, profile.MaxIccMajorVersion);
        Assert.True(profile.RequiresInfoXmpEquivalence);
        Assert.True(profile.RequiresExtensionSchemas);
        Assert.True(profile.ForbidsTransparency);
        Assert.True(profile.ForbidsCrossReferenceStreams);
        Assert.True(profile.ForbidsObjectStreams);
        Assert.True(profile.ForbidsJpx);
        Assert.True(profile.ForbidsOptionalContent);
        Assert.True(profile.ForbidsEmbeddedFiles);
        Assert.True(profile.ForbidsFormFieldActions);
        Assert.True(profile.ForbidsCatalogAdditionalActions);
        Assert.False(profile.ForbidsPageAdditionalActions);
        Assert.False(profile.RequiresFileSpecificationNames);
        Assert.Null(profile.AttachmentParts);
        Assert.DoesNotContain("GoToE", profile.AllowedActions);
        Assert.DoesNotContain("JavaScript", profile.AllowedActions);
        Assert.Contains("GoTo", profile.AllowedActions);
        Assert.Contains("Text", profile.AllowedAnnotations);
        Assert.DoesNotContain("FileAttachment", profile.AllowedAnnotations);
        Assert.DoesNotContain("Polygon", profile.AllowedAnnotations);
    }

    /// <summary>
    ///     Proves that the rules of PDF/A-1 are off in PDF/A-2 and PDF/A-3: they allow transparency, optional content,
    ///     cross-reference streams, object streams, and JPEG 2000, and need no Info and XMP equivalence.
    /// </summary>
    /// <param name="level">The level.</param>
    [Theory]
    [InlineData(PdfAConformance.A2b)]
    [InlineData(PdfAConformance.A3b)]
    public void PdfAProfile_For_LaterParts_AllowWhatPart1Forbids(PdfAConformance level)
    {
        // Arrange and act
        var profile = PdfAProfile.For(level);

        // Assert
        Assert.False(profile.ForbidsTransparency);
        Assert.False(profile.ForbidsCrossReferenceStreams);
        Assert.False(profile.ForbidsObjectStreams);
        Assert.False(profile.ForbidsJpx);
        Assert.False(profile.ForbidsOptionalContent);
        Assert.False(profile.ForbidsEmbeddedFiles);
        Assert.False(profile.ForbidsFormFieldActions);
        Assert.False(profile.RequiresInfoXmpEquivalence);
        Assert.Contains("GoToE", profile.AllowedActions);
    }

    /// <summary>
    ///     Proves that the embedded file rules differ by part: PDF/A-3 needs associated files and allows any format, and
    ///     PDF/A-2 needs only the file names and allows PDF/A-1 and PDF/A-2 attachments only.
    /// </summary>
    [Fact]
    public void PdfAProfile_For_EmbeddedFileRules_DifferByPart()
    {
        // Arrange and act
        var part2 = PdfAProfile.For(PdfAConformance.A2b);
        var part3 = PdfAProfile.For(PdfAConformance.A3b);

        // Assert
        Assert.Equal([1, 2], part2.AttachmentParts);
        Assert.False(part2.RequiresAssociation);
        Assert.False(part2.RequiresRelationship);
        Assert.False(part2.RequiresMediaType);
        Assert.Null(part3.AttachmentParts);
        Assert.True(part3.RequiresAssociation);
        Assert.True(part3.RequiresRelationship);
        Assert.True(part3.RequiresMediaType);
    }

    /// <summary>
    ///     Proves what the levels of PDF/A-4 require and allow: the PDF 2.0 header, no extension schemas, the restricted
    ///     information dictionary, the limited additional-actions keys, JavaScript, and the annotation, action, and
    ///     attachment rules of each of the base level, level E (3D and rich media, SetOCGState and GoTo3DView), and
    ///     level F (file attachments, a required embedded file, attachments of any format).
    /// </summary>
    /// <param name="level">The level.</param>
    /// <param name="letter">The conformance letter.</param>
    [Theory]
    [InlineData(PdfAConformance.A4, null)]
    [InlineData(PdfAConformance.A4e, "E")]
    [InlineData(PdfAConformance.A4f, "F")]
    public void PdfAProfile_For_Part4_RulesOfPdf20(PdfAConformance level, string? letter)
    {
        // Arrange and act
        var profile = PdfAProfile.For(level);

        // Assert: what the three levels share
        Assert.Equal(letter, profile.Letter);
        Assert.False(profile.RequiresTags);
        Assert.False(profile.RequiresUnicode);
        Assert.False(profile.RequiresLanguage);
        Assert.Equal(new Version(2, 0), profile.MinHeaderVersion);
        Assert.Equal(new Version(2, 9), profile.MaxHeaderVersion);
        Assert.Equal("PDF 2.0 (%PDF-2.n)", profile.HeaderVersionText);
        Assert.Equal(4, profile.MaxIccMajorVersion);
        Assert.False(profile.RequiresExtensionSchemas);
        Assert.False(profile.RequiresInfoXmpEquivalence);
        Assert.True(profile.RestrictsInformationDictionary);
        Assert.False(profile.ForbidsCatalogAdditionalActions);
        Assert.False(profile.ForbidsPageAdditionalActions);
        Assert.Equal(["E", "X", "D", "U", "Fo", "Bl"], profile.AllowedAdditionalActionKeys);
        Assert.False(profile.ForbidsTransparency);
        Assert.False(profile.ForbidsOptionalContent);
        Assert.False(profile.ForbidsEmbeddedFiles);
        Assert.True(profile.RequiresFileSpecificationNames);
        Assert.True(profile.RequiresMediaType);
        Assert.True(profile.RequiresRelationship);
        Assert.False(profile.RequiresAssociation);
        Assert.Contains("JavaScript", profile.AllowedActions);
        Assert.Contains("RichMediaExecute", profile.AllowedActions);
        Assert.DoesNotContain("Launch", profile.AllowedActions);
        Assert.Contains("Projection", profile.AllowedAnnotations);
        Assert.DoesNotContain("Sound", profile.AllowedAnnotations);

        // Assert: what differs by letter
        if (letter is null)
        {
            Assert.Equal([1, 2, 4], profile.AttachmentParts);
        }
        else
        {
            Assert.Null(profile.AttachmentParts);
        }
        Assert.Equal(letter == "F", profile.RequiresEmbeddedFile);
        Assert.Equal(letter == "F", profile.AllowedAnnotations.Contains("FileAttachment"));
        Assert.Equal(letter == "E", profile.AllowedAnnotations.Contains("3D"));
        Assert.Equal(letter == "E", profile.AllowedAnnotations.Contains("RichMedia"));
        Assert.Equal(letter == "E", profile.AllowedActions.Contains("SetOCGState"));
        Assert.Equal(letter == "E", profile.AllowedActions.Contains("GoTo3DView"));
    }

    /// <summary>
    ///     Proves that the rules that only PDF/A-4 has are off in the earlier parts: they have no limit on the keys of
    ///     additional actions, no restriction of the information dictionary, and no required embedded file.
    /// </summary>
    /// <param name="level">The level.</param>
    [Theory]
    [InlineData(PdfAConformance.A1b)]
    [InlineData(PdfAConformance.A2b)]
    [InlineData(PdfAConformance.A3b)]
    public void PdfAProfile_For_EarlierParts_HaveNoPart4Rules(PdfAConformance level)
    {
        // Arrange and act
        var profile = PdfAProfile.For(level);

        // Assert
        Assert.Null(profile.AllowedAdditionalActionKeys);
        Assert.False(profile.RestrictsInformationDictionary);
        Assert.False(profile.RequiresEmbeddedFile);
        Assert.Equal(new Version(1, 7), profile.MaxHeaderVersion);
    }

    /// <summary>
    ///     Proves how a claim maps to a profile: a valid level gives its profile, an invalid letter or revision gives the
    ///     base level of the part with a problem, and a part outside 1 to 4 gives no profile.
    /// </summary>
    /// <param name="part">The claimed part.</param>
    /// <param name="conformance">The claimed letter.</param>
    /// <param name="revision">The claimed revision.</param>
    /// <param name="expected">The expected level, or null for no profile.</param>
    /// <param name="valid">Whether the claim is a valid level.</param>
    [Theory]
    [InlineData(1, "A", null, PdfAConformance.A1a, true)]
    [InlineData(1, "B", null, PdfAConformance.A1b, true)]
    [InlineData(1, "U", null, PdfAConformance.A1b, false)]
    [InlineData(2, "A", null, PdfAConformance.A2a, true)]
    [InlineData(2, "B", null, PdfAConformance.A2b, true)]
    [InlineData(2, "U", null, PdfAConformance.A2u, true)]
    [InlineData(2, "b", null, PdfAConformance.A2b, false)]
    [InlineData(2, null, null, PdfAConformance.A2b, false)]
    [InlineData(3, "A", 2012, PdfAConformance.A3a, true)]
    [InlineData(3, "B", null, PdfAConformance.A3b, true)]
    [InlineData(3, "U", null, PdfAConformance.A3u, true)]
    [InlineData(3, "x", null, PdfAConformance.A3b, false)]
    [InlineData(4, null, 2020, PdfAConformance.A4, true)]
    [InlineData(4, "E", 2020, PdfAConformance.A4e, true)]
    [InlineData(4, "F", 2020, PdfAConformance.A4f, true)]
    [InlineData(4, "F", null, PdfAConformance.A4f, false)]
    [InlineData(4, null, 2017, PdfAConformance.A4, false)]
    [InlineData(4, "B", 2020, PdfAConformance.A4, false)]
    [InlineData(0, "B", null, null, false)]
    [InlineData(5, "B", null, null, false)]
    public void PdfAProfile_Resolve_Claim_MapsToProfile(int part, string? conformance, int? revision, PdfAConformance? expected, bool valid)
    {
        // Arrange
        var claim = new PdfAIdentification(part, conformance, revision, null);

        // Act
        var resolution = PdfAProfile.Resolve(claim);

        // Assert
        Assert.Equal(expected, resolution.Profile?.Level);
        Assert.Equal(valid, resolution.Problem is null && resolution.Profile is not null);
        Assert.Equal(valid, claim.TryGetConformance(out var level));
        Assert.Equal(valid ? expected : default(PdfAConformance), level);
    }

    /// <summary>
    ///     Proves that the problem of an invalid claim names what the part allows.
    /// </summary>
    [Fact]
    public void PdfAProfile_Resolve_InvalidClaims_ProblemNamesWhatIsAllowed()
    {
        // Arrange and act
        var letter = PdfAProfile.Resolve(new PdfAIdentification(3, "x", null, null));
        var missing = PdfAProfile.Resolve(new PdfAIdentification(2, null, null, null));
        var revision = PdfAProfile.Resolve(new PdfAIdentification(4, "E", 2017, null));
        var noRevision = PdfAProfile.Resolve(new PdfAIdentification(4, null, null, null));

        // Assert
        Assert.Equal("The XMP metadata states the conformance 'x'; PDF/A-3 allows A, B, U.", letter.Problem);
        Assert.Equal("The XMP metadata states no conformance; PDF/A-2 allows A, B, U.", missing.Problem);
        Assert.Equal("The XMP metadata states pdfaid:rev 2017; PDF/A-4 needs pdfaid:rev 2020.", revision.Problem);
        Assert.Equal("The XMP metadata states no pdfaid:rev; PDF/A-4 needs pdfaid:rev 2020.", noRevision.Problem);
        Assert.Throws<ArgumentNullException>(() => PdfAProfile.Resolve(null!));
    }

    /// <summary>
    ///     Proves which claims satisfy a level: the same part with the same or a stronger letter in parts 1 to 3, an exact
    ///     match in part 4, and never an invalid claim or another part.
    /// </summary>
    /// <param name="level">The level that is checked.</param>
    /// <param name="part">The claimed part.</param>
    /// <param name="conformance">The claimed letter.</param>
    /// <param name="revision">The claimed revision.</param>
    /// <param name="expected">Whether the claim satisfies the level.</param>
    [Theory]
    [InlineData(PdfAConformance.A2b, 2, "B", null, true)]
    [InlineData(PdfAConformance.A2b, 2, "U", null, true)]
    [InlineData(PdfAConformance.A2b, 2, "A", null, true)]
    [InlineData(PdfAConformance.A2u, 2, "B", null, false)]
    [InlineData(PdfAConformance.A2u, 2, "A", null, true)]
    [InlineData(PdfAConformance.A2a, 2, "U", null, false)]
    [InlineData(PdfAConformance.A2b, 3, "B", null, false)]
    [InlineData(PdfAConformance.A2b, 2, "x", null, false)]
    [InlineData(PdfAConformance.A1b, 1, "A", null, true)]
    [InlineData(PdfAConformance.A3b, 5, "B", null, false)]
    [InlineData(PdfAConformance.A4, 4, null, 2020, true)]
    [InlineData(PdfAConformance.A4, 4, "F", 2020, false)]
    [InlineData(PdfAConformance.A4f, 4, "F", 2020, true)]
    [InlineData(PdfAConformance.A4f, 4, "F", 2017, false)]
    [InlineData(PdfAConformance.A4e, 4, "F", 2020, false)]
    public void PdfAProfile_IsSatisfiedBy_Claim_ByPartAndLetter(PdfAConformance level, int part, string? conformance, int? revision, bool expected)
    {
        // Arrange
        var profile = PdfAProfile.For(level);
        var claim = new PdfAIdentification(part, conformance, revision, null);

        // Act and assert
        Assert.Equal(expected, profile.IsSatisfiedBy(claim));
        Assert.Throws<ArgumentNullException>(() => profile.IsSatisfiedBy(null!));
    }

    /// <summary>
    ///     Proves that the action types of each level are the allow-list of veraPDF (1.30: rule 6.6.1-1 of PDF/A-1 and
    ///     PDF/A-4, 6.5.1-1 of PDF/A-2 and PDF/A-3, and the same of PDF/A-4e), not a list of forbidden types, and that
    ///     every type outside it is either a known type that the level forbids or one that ISO 32000 does not define.
    /// </summary>
    /// <param name="level">The level.</param>
    /// <param name="allowed">The allowed action types, in a comma-separated list.</param>
    /// <param name="clause">The clause that limits them.</param>
    [Theory]
    [InlineData(PdfAConformance.A1a, "GoTo,GoToR,Named,SubmitForm,Thread,URI", "ISO 19005-1, 6.6.1")]
    [InlineData(PdfAConformance.A1b, "GoTo,GoToR,Named,SubmitForm,Thread,URI", "ISO 19005-1, 6.6.1")]
    [InlineData(PdfAConformance.A2b, "GoTo,GoToE,GoToR,Named,SubmitForm,Thread,URI", "ISO 19005-2, 6.5.1")]
    [InlineData(PdfAConformance.A2u, "GoTo,GoToE,GoToR,Named,SubmitForm,Thread,URI", "ISO 19005-2, 6.5.1")]
    [InlineData(PdfAConformance.A2a, "GoTo,GoToE,GoToR,Named,SubmitForm,Thread,URI", "ISO 19005-2, 6.5.1")]
    [InlineData(PdfAConformance.A3b, "GoTo,GoToE,GoToR,Named,SubmitForm,Thread,URI", "ISO 19005-3, 6.5.1")]
    [InlineData(PdfAConformance.A3a, "GoTo,GoToE,GoToR,Named,SubmitForm,Thread,URI", "ISO 19005-3, 6.5.1")]
    [InlineData(PdfAConformance.A4, "GoTo,GoToDp,GoToE,GoToR,JavaScript,Named,RichMediaExecute,SubmitForm,Thread,URI", "ISO 19005-4, 6.6.1")]
    [InlineData(PdfAConformance.A4f, "GoTo,GoToDp,GoToE,GoToR,JavaScript,Named,RichMediaExecute,SubmitForm,Thread,URI", "ISO 19005-4, 6.6.1")]
    [InlineData(PdfAConformance.A4e, "GoTo,GoTo3DView,GoToDp,GoToE,GoToR,JavaScript,Named,RichMediaExecute,SetOCGState,SubmitForm,Thread,URI", "ISO 19005-4, 6.6.1")]
    public void PdfAProfile_For_AllowedActions_AreTheAllowListOfVeraPdf(PdfAConformance level, string allowed, string clause)
    {
        // Arrange and act
        var profile = PdfAProfile.For(level);

        // Assert: exactly the allow-list, whose members are all known types
        Assert.Equal(allowed.Split(','), profile.AllowedActions.Order(StringComparer.Ordinal));
        Assert.Equal(clause, profile.ActionClause);
        Assert.All(profile.AllowedActions, type => Assert.Contains(type, PdfAProfile.KnownActions));
        Assert.DoesNotContain("Bogus", PdfAProfile.KnownActions);
        foreach (var forbidden in new[] { "Launch", "Sound", "Movie", "ResetForm", "ImportData", "Hide", "SetState", "NoOp", "Rendition", "Trans" })
        {
            Assert.Contains(forbidden, PdfAProfile.KnownActions);
            Assert.DoesNotContain(forbidden, profile.AllowedActions);
        }
    }
}
