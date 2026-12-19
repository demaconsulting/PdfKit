using System.Globalization;

namespace DemaConsulting.PdfKit;

/// <summary>
///     The outcome of mapping an XMP identification to a PDF/A profile: the profile to check against, and the problem
///     with the claim when it is not a valid level of its part.
/// </summary>
/// <param name="Profile">The profile of the claim, or of the base level of its part when the claim is invalid; null when the part is not 1 to 4.</param>
/// <param name="Problem">A description of what is wrong with the claim, or null when it is a valid level.</param>
internal readonly record struct PdfAClaimResolution(PdfAProfile? Profile, string? Problem);

/// <summary>
///     Describes one PDF/A conformance level as data: what the level requires, which constructs it allows, and which
///     profile-dependent limits the shared rules of <see cref="PdfAChecker"/> apply.
/// </summary>
/// <remarks>
///     <para>
///         The checker has one rule set. A level differs from another only in the values of its profile, so adding the
///         rules of another part means adding its profile data and, where the part brings a new kind of rule, one
///         flag and its check, not a copy of the checker. Every level of <see cref="PdfAConformance"/> has a profile; a
///         claim of a part that has none gives <see cref="PdfAIssueKind.UnsupportedConformance"/> and no rule is applied.
///     </para>
///     <para>
///         Instances are immutable records, created by <see cref="For"/> or <see cref="Resolve"/>, and thread-safe.
///     </para>
/// </remarks>
internal sealed record PdfAProfile
{
    /// <summary>
    ///     The conformance letters in the order of how much each satisfies: a level A file satisfies level U and level B.
    /// </summary>
    private const string Letters = "BUA";

    /// <summary>
    ///     The profiles of all levels, by level.
    /// </summary>
    private static readonly Dictionary<PdfAConformance, PdfAProfile> Profiles = Build();

    /// <summary>
    ///     Gets the conformance level.
    /// </summary>
    public required PdfAConformance Level { get; init; }

    /// <summary>
    ///     Gets the part of the standard: 1, 2, 3, or 4.
    /// </summary>
    public required int Part { get; init; }

    /// <summary>
    ///     Gets the conformance letter in upper case (<c>A</c>, <c>B</c>, <c>U</c>, <c>E</c>, or <c>F</c>), or null for the base level of part 4.
    /// </summary>
    public string? Letter { get; init; }

    /// <summary>
    ///     Gets the name of the part used in messages, such as <c>PDF/A-2</c>.
    /// </summary>
    public string PartName => $"PDF/A-{Part.ToString(CultureInfo.InvariantCulture)}";

    /// <summary>
    ///     Gets the name of the level used in messages, such as <c>PDF/A-2b</c>.
    /// </summary>
    public string Name => PartName + Letter?.ToLowerInvariant();

    /// <summary>
    ///     Gets a value indicating whether the document must be tagged (level A).
    /// </summary>
    public bool RequiresTags { get; init; }

    /// <summary>
    ///     Gets a value indicating whether every font needs a mapping to Unicode (levels A and U).
    /// </summary>
    public bool RequiresUnicode { get; init; }

    /// <summary>
    ///     Gets a value indicating whether the catalog needs <c>/Lang</c>; a PdfKit rule of PDF/A-3a that veraPDF does not apply.
    /// </summary>
    public bool RequiresLanguage { get; init; }

    /// <summary>
    ///     Gets the lowest PDF version the file header may name.
    /// </summary>
    /// <remarks>
    ///     This is a rule about the form of the header, not about the feature set of a part. PDF/A-1 is based on PDF 1.4
    ///     (a statement of which features it may use, enforced by the rules for transparency, optional content, and so
    ///     on), but ISO 19005-1, 6.1.2 only requires the form <c>%PDF-1.n</c> with <c>n</c> from 0 to 7, and veraPDF
    ///     1.30 checks only that the header matches <c>%PDF-n.m</c> (rule 6.1.2-1), so a PDF/A-1 file may have
    ///     any header from <c>%PDF-1.0</c> to <c>%PDF-1.7</c>.
    /// </remarks>
    public Version MinHeaderVersion { get; init; } = new(1, 0);

    /// <summary>
    ///     Gets the highest PDF version the file header may name.
    /// </summary>
    /// <remarks>
    ///     See <see cref="MinHeaderVersion"/>: the PDF 1.4 basis of PDF/A-1 does not limit the header to <c>%PDF-1.4</c>.
    /// </remarks>
    public Version MaxHeaderVersion { get; init; } = new(1, 7);

    /// <summary>
    ///     Gets the text that follows "needs" in the message about a header version that is out of range, such as <c>PDF 1.0 to 1.7</c>.
    /// </summary>
    public string HeaderVersionText { get; init; } = "PDF 1.0 to 1.7";

    /// <summary>
    ///     Gets the highest major version of an ICC profile that an output intent may use.
    /// </summary>
    public int MaxIccMajorVersion { get; init; } = 4;

    /// <summary>
    ///     Gets a value indicating whether the XMP metadata must describe the schemas that PDF/A does not predefine.
    /// </summary>
    public bool RequiresExtensionSchemas { get; init; }

    /// <summary>
    ///     Gets a value indicating whether the information dictionary and the XMP metadata must agree (PDF/A-1 only).
    /// </summary>
    public bool RequiresInfoXmpEquivalence { get; init; }

    /// <summary>
    ///     Gets a value indicating whether the file may not use transparency (PDF/A-1): a soft mask, a blend mode other
    ///     than Normal or Compatible, a constant alpha other than 1.0, or a transparency group on a page or a form.
    /// </summary>
    public bool ForbidsTransparency { get; init; }

    /// <summary>
    ///     Gets a value indicating whether the file may not use a cross-reference stream (PDF/A-1; ISO 19005-1 is based on PDF 1.4).
    /// </summary>
    public bool ForbidsCrossReferenceStreams { get; init; }

    /// <summary>
    ///     Gets a value indicating whether the file may not pack objects into object streams (PDF/A-1; a PdfKit rule that
    ///     veraPDF does not apply separately, because a file with object streams also has a cross-reference stream).
    /// </summary>
    public bool ForbidsObjectStreams { get; init; }

    /// <summary>
    ///     Gets a value indicating whether a stream may not use the <c>JPXDecode</c> filter (PDF/A-1; a PdfKit rule that
    ///     veraPDF does not apply, because PDF 1.4 has no JPEG 2000 compression).
    /// </summary>
    public bool ForbidsJpx { get; init; }

    /// <summary>
    ///     Gets a value indicating whether the catalog may not have <c>/OCProperties</c> (optional content; PDF/A-1).
    /// </summary>
    public bool ForbidsOptionalContent { get; init; }

    /// <summary>
    ///     Gets a value indicating whether the file may not have embedded files (PDF/A-1): no <c>/EmbeddedFiles</c> name
    ///     tree and no file specification with <c>/EF</c>.
    /// </summary>
    public bool ForbidsEmbeddedFiles { get; init; }

    /// <summary>
    ///     Gets a value indicating whether a widget annotation or a form field may not have actions (<c>/A</c>, <c>/AA</c>; PDF/A-1).
    /// </summary>
    public bool ForbidsFormFieldActions { get; init; }

    /// <summary>
    ///     Gets a value indicating whether the catalog may not have additional actions (<c>/AA</c>).
    /// </summary>
    public bool ForbidsCatalogAdditionalActions { get; init; }

    /// <summary>
    ///     Gets a value indicating whether a page may not have additional actions (<c>/AA</c>).
    /// </summary>
    public bool ForbidsPageAdditionalActions { get; init; }

    /// <summary>
    ///     Gets the keys that the additional-actions dictionary (<c>/AA</c>) of the catalog, a page, or an annotation other
    ///     than a widget may have (PDF/A-4: E, X, D, U, Fo, and Bl), or null when the level does not limit the keys.
    /// </summary>
    public IReadOnlyList<string>? AllowedAdditionalActionKeys { get; init; }

    /// <summary>
    ///     Gets a value indicating whether the trailer may have an information dictionary only when the catalog has
    ///     <c>/PieceInfo</c>, and the dictionary may then hold only <c>/ModDate</c> (PDF/A-4).
    /// </summary>
    public bool RestrictsInformationDictionary { get; init; }

    /// <summary>
    ///     Gets a value indicating whether the catalog's name dictionary must have an <c>/EmbeddedFiles</c> entry (PDF/A-4f;
    ///     veraPDF rule 6.9-5). The name tree may be empty: a file that is only associated (<c>/AF</c>) or attached by an
    ///     annotation does not satisfy the rule.
    /// </summary>
    public bool RequiresEmbeddedFile { get; init; }

    /// <summary>
    ///     Gets the action types that the level allows. The list is an allow-list, as in veraPDF (the rule 6.6.1-1 of
    ///     PDF/A-1 and PDF/A-4, and 6.5.1-1 of PDF/A-2 and PDF/A-3): every other action type, one that PDF/A names as
    ///     forbidden, one that is unknown, and an action dictionary without <c>/S</c>, is not allowed.
    /// </summary>
    public IReadOnlySet<string> AllowedActions { get; init; } = new HashSet<string>(StringComparer.Ordinal);

    /// <summary>
    ///     Gets the clause that limits the action types, for messages, such as <c>ISO 19005-2, 6.5.1</c>.
    /// </summary>
    public string ActionClause { get; init; } = string.Empty;

    /// <summary>
    ///     Gets the action types that ISO 32000 defines, so that an action type that a level does not allow is told from
    ///     an unknown one.
    /// </summary>
    public static IReadOnlySet<string> KnownActions { get; } = new HashSet<string>(StringComparer.Ordinal)
    {
        "GoTo", "GoToR", "GoToE", "GoToDp", "Launch", "Thread", "URI", "Sound", "Movie", "Hide", "Named", "SubmitForm", "ResetForm",
        "ImportData", "SetOCGState", "Rendition", "Trans", "GoTo3DView", "JavaScript", "RichMediaExecute", "SetState", "NoOp",
    };

    /// <summary>
    ///     Gets the annotation types that the level allows.
    /// </summary>
    public IReadOnlySet<string> AllowedAnnotations { get; init; } = new HashSet<string>(StringComparer.Ordinal);

    /// <summary>
    ///     Gets a value indicating whether the file specification of an embedded file needs both <c>/F</c> and <c>/UF</c>.
    /// </summary>
    public bool RequiresFileSpecificationNames { get; init; }

    /// <summary>
    ///     Gets a value indicating whether an embedded file needs a media type (<c>/Subtype</c> of its stream).
    /// </summary>
    public bool RequiresMediaType { get; init; }

    /// <summary>
    ///     Gets a value indicating whether an embedded file needs <c>/AFRelationship</c>.
    /// </summary>
    public bool RequiresRelationship { get; init; }

    /// <summary>
    ///     Gets a value indicating whether an embedded file must be listed in an <c>/AF</c> array.
    /// </summary>
    public bool RequiresAssociation { get; init; }

    /// <summary>
    ///     Gets the parts of PDF/A that an embedded file must claim and pass, or null when an embedded file may be of any format.
    /// </summary>
    public IReadOnlyList<int>? AttachmentParts { get; init; }

    /// <summary>
    ///     Gets the clause that limits the device color spaces to those the output intent allows, for messages, such as
    ///     <c>ISO 19005-2, 6.2.4.3</c> (the clause of PDF/A-1 is 6.2.3.3).
    /// </summary>
    public string DeviceColorClause { get; init; } = string.Empty;

    /// <summary>
    ///     Gets a value indicating whether the rule for device colors also looks at the page (PDF/A-4, veraPDF rule
    ///     6.2.4.3 tests 2 and 3): an output intent of the page takes the place of the one of the document, and a
    ///     transparency blending space of the page (an ICC-based or calibrated space) allows the device space of the same
    ///     kind.
    /// </summary>
    public bool DeviceColorsUsePageContext { get; init; }

    /// <summary>
    ///     Gets the profile of a level.
    /// </summary>
    /// <param name="level">The level; must be a defined member.</param>
    /// <returns>The profile.</returns>
    /// <exception cref="ArgumentOutOfRangeException">Thrown when <paramref name="level"/> is not a defined member.</exception>
    public static PdfAProfile For(PdfAConformance level) =>
        Profiles.TryGetValue(level, out var profile)
            ? profile
            : throw new ArgumentOutOfRangeException(nameof(level), level, "The PDF/A conformance level is not defined.");

    /// <summary>
    ///     Gets the profiles of all levels, in the order of the enumeration.
    /// </summary>
    /// <returns>The profiles.</returns>
    public static IReadOnlyList<PdfAProfile> All() => [.. Profiles.OrderBy(pair => (int)pair.Key).Select(pair => pair.Value)];

    /// <summary>
    ///     Maps an XMP identification to a profile.
    /// </summary>
    /// <remarks>
    ///     A claim that is a level of its part gives that level's profile and no problem. A claim of part 1 to 4 that is
    ///     not a level (a conformance letter the part does not have, or part 4 without <c>pdfaid:rev</c> 2020) gives the
    ///     profile of the base level of the part (level B; part 4 without a letter) and a description of the problem. A
    ///     part outside 1 to 4 gives no profile.
    /// </remarks>
    /// <param name="claim">The identification.</param>
    /// <returns>The resolution.</returns>
    public static PdfAClaimResolution Resolve(PdfAIdentification claim)
    {
        ArgumentNullException.ThrowIfNull(claim);
        var members = Profiles.Values.Where(profile => profile.Part == claim.Part).ToList();
        if (members.Count == 0)
        {
            return new PdfAClaimResolution(null, null);
        }

        var baseLevel = members.First(profile => profile.Letter is null or "B");
        var found = members.FirstOrDefault(profile => string.Equals(profile.Letter, claim.Conformance, StringComparison.Ordinal));
        if (found is null)
        {
            var allowed = string.Join(", ", members.Select(profile => profile.Letter ?? "no letter"));
            var stated = claim.Conformance is null ? "no conformance" : $"the conformance '{claim.Conformance}'";
            return new PdfAClaimResolution(baseLevel, $"The XMP metadata states {stated}; {baseLevel.PartName} allows {allowed}.");
        }

        if (claim.Part == 4 && claim.Revision != 2020)
        {
            var stated = claim.Revision is null ? "no pdfaid:rev" : $"pdfaid:rev {claim.Revision.Value.ToString(CultureInfo.InvariantCulture)}";
            return new PdfAClaimResolution(found, $"The XMP metadata states {stated}; PDF/A-4 needs pdfaid:rev 2020.");
        }

        return new PdfAClaimResolution(found, null);
    }

    /// <summary>
    ///     Determines whether a document that makes a claim meets the identification this level requires.
    /// </summary>
    /// <remarks>
    ///     The claim must be of the same part and a valid level of it. In parts 1 to 3 a stronger letter satisfies a
    ///     weaker one (A satisfies U satisfies B); in part 4 the letter must match exactly.
    /// </remarks>
    /// <param name="claim">The identification the document makes.</param>
    /// <returns><see langword="true"/> when the claim satisfies the level.</returns>
    public bool IsSatisfiedBy(PdfAIdentification claim)
    {
        ArgumentNullException.ThrowIfNull(claim);
        var resolution = Resolve(claim);
        if (resolution.Problem is not null || resolution.Profile is not { } claimed || claimed.Part != Part)
        {
            return false;
        }

        if (Part == 4)
        {
            return claimed.Level == Level;
        }

        return Letters.IndexOf(claimed.Letter!, StringComparison.Ordinal) >= Letters.IndexOf(Letter!, StringComparison.Ordinal);
    }

    /// <summary>
    ///     Builds the table of the profiles.
    /// </summary>
    /// <returns>The profiles by level.</returns>
    private static Dictionary<PdfAConformance, PdfAProfile> Build()
    {
        var profiles = new List<PdfAProfile>
        {
            Part1(PdfAConformance.A1a, "A"),
            Part1(PdfAConformance.A1b, "B"),
            Part2(PdfAConformance.A2a, "A"),
            Part2(PdfAConformance.A2b, "B"),
            Part2(PdfAConformance.A2u, "U"),
            Part3(PdfAConformance.A3a, "A"),
            Part3(PdfAConformance.A3b, "B"),
            Part3(PdfAConformance.A3u, "U"),
            Part4(PdfAConformance.A4, null),
            Part4(PdfAConformance.A4e, "E"),
            Part4(PdfAConformance.A4f, "F"),
        };
        return profiles.ToDictionary(profile => profile.Level);
    }

    /// <summary>
    ///     Creates the profile of a PDF/A-4 level (ISO 19005-4, based on PDF 2.0).
    /// </summary>
    /// <remarks>
    ///     The rules are those of veraPDF 1.30 (<c>PDFA-4</c>, <c>PDFA-4E</c>, and <c>PDFA-4F</c>). PDF/A-4 has no
    ///     extension schemas, no conformance letter for the base level, no information dictionary (unless the catalog has
    ///     <c>/PieceInfo</c>), and allows JavaScript, transparency, and optional content. Embedded files must be PDF/A-1,
    ///     PDF/A-2, or PDF/A-4 files in the base level, and may be of any format in levels E and F; level F needs an
    ///     <c>/EmbeddedFiles</c> name tree.
    ///     Level E also allows 3D and rich media annotations and the SetOCGState and GoTo3DView actions; level F also
    ///     allows file attachment annotations.
    /// </remarks>
    /// <param name="level">The level.</param>
    /// <param name="letter">The conformance letter: <c>E</c> or <c>F</c>, or null for the base level.</param>
    /// <returns>The profile.</returns>
    private static PdfAProfile Part4(PdfAConformance level, string? letter)
    {
        var allowed = new HashSet<string>(StringComparer.Ordinal)
        {
            "GoTo", "GoToR", "GoToE", "Thread", "URI", "Named", "SubmitForm", "JavaScript", "RichMediaExecute", "GoToDp",
        };
        var annotations = new HashSet<string>(StringComparer.Ordinal)
        {
            "Text", "Link", "FreeText", "Line", "Square", "Circle", "Polygon", "PolyLine", "Highlight", "Underline", "Squiggly", "StrikeOut",
            "Stamp", "Caret", "Ink", "Popup", "Widget", "PrinterMark", "TrapNet", "Watermark", "Redact", "Projection",
        };
        if (letter == "E")
        {
            allowed.Add("SetOCGState");
            allowed.Add("GoTo3DView");
            annotations.Add("3D");
            annotations.Add("RichMedia");
        }

        if (letter == "F")
        {
            annotations.Add("FileAttachment");
        }

        return Supported(level, 4, letter) with
        {
            MinHeaderVersion = new Version(2, 0),
            MaxHeaderVersion = new Version(2, 9),
            HeaderVersionText = "PDF 2.0 (%PDF-2.n)",
            RequiresExtensionSchemas = false,
            RestrictsInformationDictionary = true,
            ForbidsCatalogAdditionalActions = false,
            ForbidsPageAdditionalActions = false,
            AllowedAdditionalActionKeys = ["E", "X", "D", "U", "Fo", "Bl"],
            AllowedActions = allowed,
            ActionClause = "ISO 19005-4, 6.6.1",
            DeviceColorClause = "ISO 19005-4, 6.2.4.3",
            DeviceColorsUsePageContext = true,
            AllowedAnnotations = annotations,
            RequiresAssociation = false,
            RequiresEmbeddedFile = letter == "F",
            AttachmentParts = letter is null ? [1, 2, 4] : null,
        };
    }

    /// <summary>
    ///     Creates the profile of a PDF/A-1 level (ISO 19005-1, based on PDF 1.4).
    /// </summary>
    /// <remarks>
    ///     "Based on PDF 1.4" states which features the part allows: it has the rules for what PDF 1.4 does not have
    ///     (transparency, optional content, JPEG 2000, cross-reference and object streams, embedded files). It is not a
    ///     rule about the header: ISO 19005-1, 6.1.2 asks for the form <c>%PDF-1.n</c> only, and veraPDF accepts any
    ///     <c>%PDF-n.m</c>, so the profile keeps the header range <c>1.0</c> to <c>1.7</c> that PDF/A-2 and PDF/A-3 have.
    /// </remarks>
    /// <param name="level">The level.</param>
    /// <param name="letter">The conformance letter: <c>A</c> or <c>B</c>.</param>
    /// <returns>The profile.</returns>
    private static PdfAProfile Part1(PdfAConformance level, string letter) =>
        Supported(level, 1, letter) with
        {
            RequiresUnicode = letter == "A",
            RequiresLanguage = false,
            RequiresInfoXmpEquivalence = true,
            MaxIccMajorVersion = 2,
            ForbidsPageAdditionalActions = false,
            ForbidsFormFieldActions = true,
            ForbidsTransparency = true,
            ForbidsCrossReferenceStreams = true,
            ForbidsObjectStreams = true,
            ForbidsJpx = true,
            ForbidsOptionalContent = true,
            ForbidsEmbeddedFiles = true,
            RequiresFileSpecificationNames = false,
            RequiresMediaType = false,
            RequiresRelationship = false,
            RequiresAssociation = false,
            AttachmentParts = null,
            AllowedActions = new HashSet<string>(StringComparer.Ordinal) { "GoTo", "GoToR", "Thread", "URI", "Named", "SubmitForm" },
            ActionClause = "ISO 19005-1, 6.6.1",
            DeviceColorClause = "ISO 19005-1, 6.2.3.3",
            AllowedAnnotations = new HashSet<string>(StringComparer.Ordinal)
            {
                "Text", "Link", "FreeText", "Line", "Square", "Circle", "Highlight", "Underline", "Squiggly", "StrikeOut",
                "Stamp", "Ink", "Popup", "Widget", "PrinterMark", "TrapNet",
            },
        };

    /// <summary>
    ///     Creates the profile of a PDF/A-2 level (ISO 19005-2).
    /// </summary>
    /// <param name="level">The level.</param>
    /// <param name="letter">The conformance letter.</param>
    /// <returns>The profile.</returns>
    private static PdfAProfile Part2(PdfAConformance level, string letter) =>
        Supported(level, 2, letter) with
        {
            RequiresLanguage = false,
            RequiresMediaType = false,
            RequiresRelationship = false,
            RequiresAssociation = false,
            AttachmentParts = [1, 2],
        };

    /// <summary>
    ///     Creates the profile of a PDF/A-3 level (ISO 19005-3).
    /// </summary>
    /// <param name="level">The level.</param>
    /// <param name="letter">The conformance letter.</param>
    /// <returns>The profile.</returns>
    private static PdfAProfile Part3(PdfAConformance level, string letter) => Supported(level, 3, letter);

    /// <summary>
    ///     Creates a profile with the values that PDF/A-2 and PDF/A-3 share; the profile of a part changes what differs.
    /// </summary>
    /// <param name="level">The level.</param>
    /// <param name="part">The part.</param>
    /// <param name="letter">The conformance letter.</param>
    /// <returns>The profile.</returns>
    private static PdfAProfile Supported(PdfAConformance level, int part, string? letter) => new()
    {
        Level = level,
        Part = part,
        Letter = letter,
        RequiresTags = letter == "A",
        RequiresUnicode = letter is "A" or "U",
        RequiresLanguage = letter == "A",
        RequiresExtensionSchemas = true,
        ForbidsCatalogAdditionalActions = true,
        ForbidsPageAdditionalActions = true,
        AllowedActions = new HashSet<string>(StringComparer.Ordinal) { "GoTo", "GoToR", "GoToE", "Thread", "URI", "Named", "SubmitForm" },
        ActionClause = $"ISO 19005-{part.ToString(CultureInfo.InvariantCulture)}, 6.5.1",
        DeviceColorClause = $"ISO 19005-{part.ToString(CultureInfo.InvariantCulture)}, 6.2.4.3",
        AllowedAnnotations = new HashSet<string>(StringComparer.Ordinal)
        {
            "Text", "Link", "FreeText", "Line", "Square", "Circle", "Polygon", "PolyLine", "Highlight", "Underline", "Squiggly", "StrikeOut",
            "Stamp", "Caret", "Ink", "Popup", "FileAttachment", "Widget", "PrinterMark", "TrapNet", "Watermark", "Redact",
        },
        RequiresFileSpecificationNames = true,
        RequiresMediaType = true,
        RequiresRelationship = true,
        RequiresAssociation = true,
    };
}
