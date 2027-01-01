namespace DemaConsulting.PdfKit;

/// <summary>
///     Looks for common problems that keep a document from conforming to the PDF/A level it claims or is checked
///     against (ISO 19005): a missing or wrong identification, a missing output intent or profile, fonts that are not
///     embedded or have no Unicode mapping, encryption, content PDF/A forbids, and embedded files that do not meet the
///     requirements of the level.
/// </summary>
/// <remarks>
///     <para>
///         <b>What is checked.</b> This is a checker, not a validator. It reports what it can see, for the level of
///         <see cref="Check(PdfDocument, PdfAConformance?)"/> (see <see cref="PdfAConformance"/>). This version checks
///         PDF/A-1 (<see cref="PdfAConformance.A1a"/> and <see cref="PdfAConformance.A1b"/>), PDF/A-2
///         (<see cref="PdfAConformance.A2a"/>, <see cref="PdfAConformance.A2b"/>, and
///         <see cref="PdfAConformance.A2u"/>), PDF/A-3 (<see cref="PdfAConformance.A3a"/>,
///         <see cref="PdfAConformance.A3b"/>, and <see cref="PdfAConformance.A3u"/>), and PDF/A-4
///         (<see cref="PdfAConformance.A4"/>, <see cref="PdfAConformance.A4e"/>, and
///         <see cref="PdfAConformance.A4f"/>). A claim of another part gives a
///         <see cref="PdfAIssueKind.UnsupportedConformance"/> issue and nothing else.
///     </para>
///     <para>
///         The rules the levels of PDF/A-1, PDF/A-2, PDF/A-3, and PDF/A-4 share:
///         <list type="bullet">
///             <item><description>the XMP metadata lacks <c>pdfaid:part</c>, or claims another part or level than the one that is checked, or states a conformance letter the part does not have (or, for PDF/A-4, lacks <c>pdfaid:rev</c> 2020);</description></item>
///             <item><description>for level A, the document is not tagged, and for PDF/A-3a also has no <c>/Lang</c> (a rule of PdfKit that veraPDF does not apply);</description></item>
///             <item><description>there is no <c>GTS_PDFA1</c> output intent, or one has no identifier, no embedded ICC profile (<c>/DestOutputProfile</c> with <c>/N</c>), an invalid profile header (version 2, or for PDF/A-2 to PDF/A-4 also 4, class <c>mntr</c> or <c>prtr</c>), or a profile that differs from another intent's;</description></item>
///             <item><description>except in PDF/A-4, the XMP metadata uses a schema that PDF/A does not predefine without an extension schema description (for example <c>pdfuaid</c>), or a property of a described schema (custom properties written with <see cref="PdfDocument.SetXmpProperty"/>, for example) that its description does not declare (the individual properties of the predefined schemas are not checked);</description></item>
///             <item><description>an opened file has no <c>/ID</c>, a header version outside the range of the part (1.0 to 1.7 for PDF/A-2 and PDF/A-3, 2.0 to 2.9 for PDF/A-4), or encryption;</description></item>
///             <item><description>a font program is not embedded (such as a standard font), or, for levels A and U, a font has no <c>/ToUnicode</c> map and no standard encoding;</description></item>
///             <item><description>a stream uses the LZW or Crypt filter or refers to external content;</description></item>
///             <item><description>an action type that the part does not allow (the types of each part are an allow-list, as in veraPDF, so an unknown type and an action without <c>/S</c> are reported as well as launch, sound, movie, reset-form, import-data, hide, rendition, transition, and (except in PDF/A-4e) set-OCG-state and 3D actions, and JavaScript (except in PDF/A-4)), and named actions other than page navigation;</description></item>
///             <item><description>additional actions of the catalog or (except in PDF/A-1) of a page (in PDF/A-4 only the keys E, X, D, U, Fo, and Bl are allowed), automatic optional content states (<c>/AS</c>), <c>/NeedAppearances true</c>, XFA forms, transfer functions, and annotation types that ISO 32000 does not define or that the part forbids (sound, movie, screen, and, except in PDF/A-4e, 3D and rich media; file attachments in PDF/A-1 and in PDF/A-4 except 4f);</description></item>
///             <item><description>for PDF/A-2 to PDF/A-4, an embedded file without the strings <c>/F</c> and <c>/UF</c> in its file specification (a null or another type of value counts as missing);</description></item>
///             <item><description>content uses <c>DeviceRGB</c> or <c>DeviceCMYK</c> (flat colors, shadings, tiling patterns, images, the color space of a transparency group, annotation appearances, Type 3 glyphs) although the output intent has no color space of that kind and no device-independent <c>DefaultRGB</c> or <c>DefaultCMYK</c> color space is in the resources of the content (ISO 19005-1, 6.2.3.3; ISO 19005-2 to 19005-4, 6.2.4.3; in PDF/A-4 also an output intent of the page and a blending space of the page count). The scan follows what the content uses, as veraPDF does; the group of a soft mask is not scanned, as in veraPDF.</description></item>
///         </list>
///         PDF/A-1 (ISO 19005-1) is based on PDF 1.4, which states the features it allows and is not a rule about the header (any header
///         from <c>%PDF-1.0</c> to <c>%PDF-1.7</c> is accepted), and it additionally forbids what PDF 1.4 does not have or what needs
///         the later parts: transparency (an image soft mask, a graphics state soft mask, a blend mode other than
///         Normal or Compatible, a constant alpha other than 1.0, and a transparency group on a page or a form), optional
///         content (<c>/OCProperties</c>), embedded files, cross-reference streams, object streams, and the
///         <c>JPXDecode</c> filter (the last two are rules of PdfKit that veraPDF does not report on their own); it
///         allows only the action types GoTo, GoToR, Thread, URI, Named, and SubmitForm, forbids actions of widget
///         annotations and form fields and additional actions of the catalog, allows the annotation types of PDF 1.4
///         except file attachments, sound, and movie, needs an ICC output profile of version 2, and needs the
///         information dictionary and the XMP metadata to agree (title, author with exactly one <c>dc:creator</c>,
///         subject, keywords, creator, producer, and both dates). PDF/A-3 additionally needs every embedded file to be
///         an associated file with a relationship, a media type, and a place in an <c>/AF</c> array. PDF/A-2 allows only
///         PDF/A-1 and PDF/A-2 files as attachments: each attachment must be a PDF file that claims such a part and
///         passes the check of the level it claims (attachments inside attachments are checked to a depth of 2).
///         PDF/A-4 (ISO 19005-4, based on PDF 2.0) needs the header <c>%PDF-2.n</c> and <c>pdfaid:rev</c> 2020 and has no
///         conformance letter in its base level (<c>E</c> and <c>F</c> in PDF/A-4e and PDF/A-4f); it has no information
///         dictionary (allowed only with <c>/PieceInfo</c>, and then only <c>/ModDate</c>) and no extension schema
///         rules, and it allows JavaScript, transparency, and optional content. Its base level allows only PDF/A-1,
///         PDF/A-2, and PDF/A-4 files as attachments, PDF/A-4e and PDF/A-4f allow files of any format, and PDF/A-4f needs
///         an <c>/EmbeddedFiles</c> name tree in the name dictionary of the catalog (a file that is only associated or
///         attached by an annotation does not satisfy it); 3D and rich media content is allowed in PDF/A-4e only.
///     </para>
///     <para>
///         <b>Never a silent pass.</b> An empty result means that no rule of the level that was resolved was found
///         broken, not that the document conforms: other color rules (<c>DeviceGray</c>, overprint, rendering intents,
///         the validity of the ICC profiles of color spaces), glyph widths, annotation appearances, the structure
///         of the XMP packet, and most other PDF/A requirements are not checked. Use a PDF/A validator such as veraPDF
///         for conformance. A document for which no level could be resolved is never reported as clean: a missing claim
///         gives <see cref="PdfAIssueKind.MissingIdentification"/> (and the document is also checked as PDF/A-3b, the
///         level PdfKit writes), and a claim of a part that this version does not check (not 1 to 4) gives
///         <see cref="PdfAIssueKind.UnsupportedConformance"/> alone. Check the saved file, because saving writes entries
///         such as the file identifier and synchronizes the metadata.
///     </para>
///     <para>
///         <b>Thread safety.</b> The checker is stateless, so concurrent calls are safe, but a document is not
///         thread-safe: no other thread may use it during the call. The checker does not change the document, except
///         that reading the embedded files first writes the pending files of <see cref="PdfDocument.EmbeddedFileBuilder"/>
///         into the name tree, as every reader of them does.
///     </para>
/// </remarks>
public static partial class PdfAChecker
{
    /// <summary>
    ///     Checks a document against the PDF/A level it claims, or against a level you name.
    /// </summary>
    /// <remarks>
    ///     <para>
    ///         <b>Without <paramref name="conformance"/></b> the level comes from the XMP metadata
    ///         (<see cref="PdfXmpInfo.PdfA"/>): a valid claim of a level this version checks is checked as that level. A
    ///         document with no claim gets <see cref="PdfAIssueKind.MissingIdentification"/> and is also checked as
    ///         PDF/A-3b. A claim of a known part that is not a valid level of it (a conformance letter the part does not
    ///         have) gets <see cref="PdfAIssueKind.IdentificationMismatch"/> and is checked as the base level of the part.
    ///         A claim of a part this version does not check (not 1 to 4) gets <see cref="PdfAIssueKind.UnsupportedConformance"/>
    ///         and nothing else, because the rules of an unknown part cannot be applied.
    ///     </para>
    ///     <para>
    ///         <b>With <paramref name="conformance"/></b> the rules of that level apply. Otherwise a document without a claim
    ///         gets <see cref="PdfAIssueKind.MissingIdentification"/>, and a claim that does not satisfy the level gets
    ///         <see cref="PdfAIssueKind.IdentificationMismatch"/> that names both (a claim of the same part with a
    ///         stronger letter satisfies the level: A satisfies U satisfies B). Read the level a call without
    ///         <paramref name="conformance"/> uses with <see cref="PdfAIdentification.TryGetConformance(out PdfAConformance)"/>
    ///         on <c>document.GetXmpInfo()?.PdfA</c>.
    ///     </para>
    /// </remarks>
    /// <example>
    ///     Check a saved file against the level it claims, then against PDF/A-2b, and tell "not checked" from "valid":
    ///     <code language="csharp">
    ///     using var document = PdfDocument.Open("report.pdf");
    ///
    ///     // The level the XMP metadata claims
    ///     var issues = PdfAChecker.Check(document);
    ///     if (issues.Any(issue => issue.Kind == PdfAIssueKind.UnsupportedConformance))
    ///     {
    ///         Console.WriteLine("Not checked: " + issues[0].Message); // an empty list would be wrong to read as valid
    ///     }
    ///     else if (issues.Count == 0)
    ///     {
    ///         Console.WriteLine("No common violations found (use veraPDF for conformance).");
    ///     }
    ///
    ///     // A level you name
    ///     foreach (var issue in PdfAChecker.Check(document, PdfAConformance.A2b))
    ///     {
    ///         Console.WriteLine($"{issue.Code}: {issue.Message}");
    ///     }
    ///     </code>
    /// </example>
    /// <param name="document">The document; must not be null.</param>
    /// <param name="conformance">The level to check against, or <see langword="null"/> for the level the XMP metadata claims.</param>
    /// <returns>The problems found, in the order of the rules above; empty when none was found.</returns>
    /// <exception cref="ArgumentNullException">Thrown when <paramref name="document"/> is null.</exception>
    /// <exception cref="ArgumentOutOfRangeException">Thrown when <paramref name="conformance"/> is not a defined member.</exception>
    /// <exception cref="ObjectDisposedException">Thrown when the document has been disposed.</exception>
    /// <exception cref="PdfFormatException">Thrown when the catalog or the page tree cannot be loaded.</exception>
    public static IReadOnlyList<PdfAIssue> Check(PdfDocument document, PdfAConformance? conformance = null)
    {
        ArgumentNullException.ThrowIfNull(document);
        if (conformance is { } level && !Enum.IsDefined(level))
        {
            throw new ArgumentOutOfRangeException(nameof(conformance), level, "The PDF/A conformance level is not defined.");
        }

        return CheckNested(document, conformance, 0, AttachmentBudget.Default());
    }

    /// <summary>
    ///     Checks a document that is at a given depth of attachments inside attachments.
    /// </summary>
    /// <param name="document">The document.</param>
    /// <param name="conformance">The level to check against, or null for the level the XMP metadata claims.</param>
    /// <param name="depth">How deeply the document is nested inside attachments; 0 for the document that was passed to <see cref="Check"/>.</param>
    /// <param name="budget">What is left of the limits on the attachments that are examined, shared by the whole call.</param>
    /// <returns>The problems found.</returns>
    private static List<PdfAIssue> CheckNested(PdfDocument document, PdfAConformance? conformance, int depth, AttachmentBudget budget)
    {
        var issues = new List<PdfAIssue>();
        var info = document.GetXmpInfo();
        var profile = ResolveProfile(document, info, conformance, issues);
        if (profile is not null)
        {
            Run(document, info, profile, depth, budget, issues);
        }

        return issues;
    }

    /// <summary>
    ///     Applies the rules of a profile to a document, without resolving or checking the identification.
    /// </summary>
    /// <param name="document">The document.</param>
    /// <param name="profile">The profile whose rules are applied.</param>
    /// <returns>The problems found.</returns>
    internal static IReadOnlyList<PdfAIssue> CheckRules(PdfDocument document, PdfAProfile profile)
    {
        ArgumentNullException.ThrowIfNull(document);
        ArgumentNullException.ThrowIfNull(profile);
        var issues = new List<PdfAIssue>();
        Run(document, document.GetXmpInfo(), profile, 0, AttachmentBudget.Default(), issues);
        return issues;
    }

    /// <summary>
    ///     Applies the rules of a profile, in the order the problems are reported.
    /// </summary>
    /// <param name="document">The document.</param>
    /// <param name="info">The typed XMP metadata, or null when there is none.</param>
    /// <param name="profile">The profile.</param>
    /// <param name="depth">How deeply the document is nested inside attachments.</param>
    /// <param name="budget">What is left of the limits on the attachments that are examined, shared by the whole call.</param>
    /// <param name="issues">Receives the problems.</param>
    private static void Run(PdfDocument document, PdfXmpInfo? info, PdfAProfile profile, int depth, AttachmentBudget budget, List<PdfAIssue> issues)
    {
        CheckLevelA(document, profile, issues);
        CheckFile(document, profile, issues);
        CheckOutputIntents(document, profile, issues);
        CheckMetadata(document, info, profile, issues);
        CheckCatalog(document, profile, issues);
        new PdfAObjectScan(document, profile, issues).Run();
        new PdfADeviceColors(document, profile, issues, budget.ScanBudget).Run();
        CheckEmbeddedFiles(document, profile, depth, budget, issues);
    }

    /// <summary>
    ///     Resolves the level to check from the request and the claim, and reports the identification problems.
    /// </summary>
    /// <param name="document">The document.</param>
    /// <param name="info">The typed XMP metadata, or null when there is none.</param>
    /// <param name="requested">The level that was asked for, or null for the claimed one.</param>
    /// <param name="issues">Receives the identification problems.</param>
    /// <returns>The profile to check against; null when the claim names a part that has no profile.</returns>
    private static PdfAProfile? ResolveProfile(PdfDocument document, PdfXmpInfo? info, PdfAConformance? requested, List<PdfAIssue> issues)
    {
        var claim = info is { IsWellFormed: true, PdfA: { } identification } ? identification : null;
        if (requested is { } target)
        {
            var profile = PdfAProfile.For(target);
            if (claim is null)
            {
                issues.Add(MissingIdentification(info));
            }
            else if (!profile.IsSatisfiedBy(claim))
            {
                issues.Add(new PdfAIssue(PdfAIssueKind.IdentificationMismatch, $"The XMP metadata claims {claim}; the document is checked as {profile.Name}."));
            }

            return profile;
        }

        if (claim is null)
        {
            issues.Add(MissingIdentification(info));

            // The document is checked as the level PdfKit writes, or the level it is enabled for
            return PdfAProfile.For(document.PdfA ?? PdfAConformance.A3b);
        }

        var resolution = PdfAProfile.Resolve(claim);
        if (resolution.Profile is not { } claimed)
        {
            issues.Add(Unsupported($"The XMP metadata claims {claim}"));
            return null;
        }

        if (resolution.Problem is not null)
        {
            issues.Add(new PdfAIssue(PdfAIssueKind.IdentificationMismatch, resolution.Problem));
        }

        return claimed;
    }

    /// <summary>
    ///     Creates the issue for a claim of a part that this version does not check.
    /// </summary>
    /// <param name="subject">The start of the message: what names the part, such as <c>The XMP metadata claims PDF/A-5</c>.</param>
    /// <returns>The issue.</returns>
    private static PdfAIssue Unsupported(string subject)
    {
        var parts = PdfAProfile.All().Select(profile => profile.Part).Distinct().Order().Select(part => $"PDF/A-{part}").ToList();
        var supported = parts.Count == 1 ? parts[0] : $"{string.Join(", ", parts.Take(parts.Count - 1))} and {parts[^1]}";
        return new PdfAIssue(
            PdfAIssueKind.UnsupportedConformance,
            $"{subject}; this version checks only {supported}, so no rule was applied and the document was not checked.");
    }

    /// <summary>
    ///     Creates the issue for a document without a usable PDF/A identification.
    /// </summary>
    /// <param name="info">The typed XMP metadata, or null when there is none.</param>
    /// <returns>The issue.</returns>
    private static PdfAIssue MissingIdentification(PdfXmpInfo? info)
    {
        var reason = "has XMP metadata that cannot be read";
        if (info is null)
        {
            reason = "has no XMP metadata";
        }
        else if (info.IsWellFormed)
        {
            reason = "has no pdfaid:part";
        }

        return new PdfAIssue(PdfAIssueKind.MissingIdentification, $"The document {reason}; PDF/A requires the identification pdfaid:part and pdfaid:conformance.");
    }
}
