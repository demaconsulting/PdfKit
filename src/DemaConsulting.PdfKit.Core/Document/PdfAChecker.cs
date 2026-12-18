using System.Globalization;
using System.Xml.Linq;
using DemaConsulting.PdfKit.Objects;

namespace DemaConsulting.PdfKit;

/// <summary>
///     Looks for common problems that keep a document from conforming to PDF/A-3 (ISO 19005-3): a missing or wrong
///     identification, a missing output intent or profile, fonts that are not embedded or have no Unicode mapping,
///     encryption, content PDF/A forbids, embedded files that are not associated files, and information that differs
///     between the information dictionary and the XMP metadata.
/// </summary>
/// <remarks>
///     <para>
///         This is a checker, not a validator. It reports what it can see, as listed here; transparency is not checked,
///         because PDF/A-3 allows it:
///         <list type="bullet">
///             <item><description>the XMP metadata lacks <c>pdfaid:part</c>, or states a part other than 3 or a conformance other than A, B, or U;</description></item>
///             <item><description>for level A, the document is not tagged or has no <c>/Lang</c>;</description></item>
///             <item><description>there is no <c>GTS_PDFA1</c> output intent, or one has no identifier, no embedded ICC profile (<c>/DestOutputProfile</c> with <c>/N</c>), an invalid profile header, or a profile that differs from another intent's;</description></item>
///             <item><description>the XMP metadata uses a schema that PDF/A does not predefine without an extension schema description (for example <c>pdfuaid</c>);</description></item>
///             <item><description>an entry of the information dictionary (title, author, subject, keywords, creator, producer, creation date, modification date) is missing from the XMP metadata or differs;</description></item>
///             <item><description>an opened file has no <c>/ID</c>, a header version after 1.7, or encryption;</description></item>
///             <item><description>a font program is not embedded (such as a standard font), or, for levels A and U, a font has no <c>/ToUnicode</c> map and no standard encoding;</description></item>
///             <item><description>a stream uses the LZW or Crypt filter or refers to external content;</description></item>
///             <item><description>JavaScript, launch, sound, movie, reset-form, import-data, hide, set-OCG-state, rendition, transition, and 3D actions, and named actions other than page navigation;</description></item>
///             <item><description>additional actions of the catalog, automatic optional content states (<c>/AS</c>), <c>/NeedAppearances true</c>, XFA forms, transfer functions, and sound, movie, screen, 3D, and rich media annotations;</description></item>
///             <item><description>an embedded file without <c>/AFRelationship</c>, without a media type, or not listed in an <c>/AF</c> array.</description></item>
///         </list>
///         An empty result means that none of these was found, not that the document conforms: color spaces, glyph
///         widths, annotation appearances, the structure of the XMP packet, and most other PDF/A requirements are not
///         checked. Use a PDF/A validator such as veraPDF for conformance. Check the saved file, because saving writes
///         entries such as the file identifier and synchronizes the metadata. The checker is stateless and does not
///         change the document, except that reading the embedded files first writes the pending files of
///         <see cref="PdfDocument.EmbeddedFileBuilder"/> into the name tree, as every reader of them does.
///     </para>
/// </remarks>
public static class PdfAChecker
{
    /// <summary>
    ///     Checks a document.
    /// </summary>
    /// <param name="document">The document; must not be null.</param>
    /// <returns>The problems found, in the order of the list above; empty when none was found.</returns>
    /// <exception cref="ArgumentNullException">Thrown when <paramref name="document"/> is null.</exception>
    /// <exception cref="ObjectDisposedException">Thrown when the document has been disposed.</exception>
    /// <exception cref="PdfFormatException">Thrown when the catalog or the page tree cannot be loaded.</exception>
    public static IReadOnlyList<PdfAIssue> Check(PdfDocument document)
    {
        ArgumentNullException.ThrowIfNull(document);
        var issues = new List<PdfAIssue>();
        var info = document.GetXmpInfo();
        var level = CheckIdentification(document, info, issues);
        if (level == "A")
        {
            CheckLevelA(document, issues);
        }

        CheckFile(document, issues);
        CheckOutputIntents(document, issues);
        CheckMetadata(document, info, issues);
        CheckCatalog(document, issues);
        new PdfAObjectScan(document, level is "A" or "U", issues).Run();
        CheckEmbeddedFiles(document, issues);
        return issues;
    }

    /// <summary>
    ///     Checks the PDF/A identification.
    /// </summary>
    /// <param name="document">The document.</param>
    /// <param name="info">The typed XMP metadata, or null when there is none.</param>
    /// <param name="issues">Receives the problems.</param>
    /// <returns>The conformance letter the document claims or is enabled for: A, B, or U (B when unknown).</returns>
    private static string CheckIdentification(PdfDocument document, PdfXmpInfo? info, List<PdfAIssue> issues)
    {
        var enabled = document.PdfA is { } conformance ? conformance.ToString()[^1..].ToUpperInvariant() : "B";
        if (info is not { IsWellFormed: true, PdfA: { } identification })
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

            issues.Add(new PdfAIssue(PdfAIssueKind.MissingIdentification, $"The document {reason}; PDF/A requires the identification pdfaid:part and pdfaid:conformance."));
            return enabled;
        }

        if (identification.Part != 3)
        {
            issues.Add(new PdfAIssue(PdfAIssueKind.IdentificationMismatch, $"The XMP metadata identifies PDF/A part {identification.Part}; PDF/A-3 needs pdfaid:part 3."));
        }

        if (identification.Conformance is not ("A" or "B" or "U"))
        {
            issues.Add(new PdfAIssue(PdfAIssueKind.IdentificationMismatch, $"The XMP metadata states the conformance '{identification.Conformance}'; it must be A, B, or U."));
            return enabled;
        }

        return identification.Conformance;
    }

    /// <summary>
    ///     Checks what level A adds: a tagged structure and a language.
    /// </summary>
    /// <param name="document">The document.</param>
    /// <param name="issues">Receives the problems.</param>
    private static void CheckLevelA(PdfDocument document, List<PdfAIssue> issues)
    {
        if (!PdfStructureTree.Read(document).IsTagged)
        {
            issues.Add(new PdfAIssue(PdfAIssueKind.NotTagged, "Level A conformance needs a tagged document (a structure tree and /MarkInfo /Marked true)."));
        }

        if (document.Language is null)
        {
            issues.Add(new PdfAIssue(PdfAIssueKind.MissingLanguage, "Level A conformance needs the natural language of the document (/Lang in the catalog)."));
        }
    }

    /// <summary>
    ///     Checks the file-level entries: the header version, the file identifier, and encryption.
    /// </summary>
    /// <param name="document">The document.</param>
    /// <param name="issues">Receives the problems.</param>
    private static void CheckFile(PdfDocument document, List<PdfAIssue> issues)
    {
        if (document.IsEncrypted || document.Trailer.ContainsKey("Encrypt"))
        {
            issues.Add(new PdfAIssue(PdfAIssueKind.Encrypted, "The document is encrypted, which PDF/A forbids."));
        }

        // A created document has no file yet; a full save writes the header, the identifier, and the binary comment
        if (document.Revisions.Count == 0)
        {
            return;
        }

        if (document.HeaderVersion > new Version(1, 7))
        {
            issues.Add(new PdfAIssue(PdfAIssueKind.VersionNotSupported, $"The file header names PDF {document.HeaderVersion.ToString(2)}; PDF/A-3 is based on PDF 1.7."));
        }

        if (document.Resolve(document.Trailer.Get(PdfNames.ID)) is not PdfArray { Count: 2 } id || id[0] is not PdfString || id[1] is not PdfString)
        {
            issues.Add(new PdfAIssue(PdfAIssueKind.MissingFileIdentifier, "The trailer has no file identifier (/ID) of two strings."));
        }
    }

    /// <summary>
    ///     Checks the <c>GTS_PDFA1</c> output intents and their ICC profiles.
    /// </summary>
    /// <param name="document">The document.</param>
    /// <param name="issues">Receives the problems.</param>
    private static void CheckOutputIntents(PdfDocument document, List<PdfAIssue> issues)
    {
        var intents = (document.Resolve(document.Catalog.Get("OutputIntents")) as PdfArray ?? [])
            .Select(item => document.Resolve(item) as PdfDictionary)
            .OfType<PdfDictionary>()
            .Where(intent => document.Resolve(intent.Get("S")) is PdfName { Value: "GTS_PDFA1" })
            .ToList();
        if (intents.Count == 0)
        {
            issues.Add(new PdfAIssue(PdfAIssueKind.MissingOutputIntent, "The catalog has no output intent of the subtype GTS_PDFA1."));
            return;
        }

        foreach (var intent in intents)
        {
            if (CheckOutputIntent(document, intent) is { } problem)
            {
                issues.Add(new PdfAIssue(PdfAIssueKind.InvalidOutputIntent, $"A GTS_PDFA1 output intent is invalid: {problem}."));
            }
        }

        // PDF/A requires all intents to share one indirect profile object; compare by the object a reference names, and a
        // direct (in-memory) profile stream by identity, so that two different direct profiles are not taken as one.
        // An intent without a profile stream is already reported as invalid and takes no part in the comparison.
        var indirectProfiles = new HashSet<PdfObjectId>();
        var directProfiles = new HashSet<PdfObject>(ReferenceEqualityComparer.Instance);
        foreach (var intent in intents)
        {
            var raw = intent.Get("DestOutputProfile");
            if (document.Resolve(raw) is not PdfStream profile)
            {
                continue;
            }

            if (raw is PdfReference reference)
            {
                indirectProfiles.Add(reference.Id);
            }
            else
            {
                directProfiles.Add(profile);
            }
        }

        if (indirectProfiles.Count + directProfiles.Count > 1)
        {
            issues.Add(new PdfAIssue(PdfAIssueKind.InvalidOutputIntent, "The GTS_PDFA1 output intents refer to different ICC profiles; PDF/A allows one."));
        }
    }

    /// <summary>
    ///     Checks one output intent.
    /// </summary>
    /// <param name="document">The document.</param>
    /// <param name="intent">The output intent dictionary.</param>
    /// <returns>A description of the first problem, or null when the intent is acceptable.</returns>
    private static string? CheckOutputIntent(PdfDocument document, PdfDictionary intent)
    {
        if (document.Resolve(intent.Get("OutputConditionIdentifier")) is not PdfString { Bytes.Length: > 0 })
        {
            return "it has no /OutputConditionIdentifier";
        }

        if (document.Resolve(intent.Get("DestOutputProfile")) is not PdfStream profile)
        {
            return "it has no embedded ICC profile (/DestOutputProfile)";
        }

        if (document.Resolve(profile.Dictionary.Get("N")) is not PdfInteger { Value: var components })
        {
            return "its profile stream has no /N";
        }

        try
        {
            var header = PdfIccProfiles.CheckHeader(profile.GetDecodedData(document), (int)components);
            return header is null ? null : $"its profile is not valid: {header}";
        }
        catch (PdfException exception)
        {
            return $"its profile cannot be decoded: {exception.Message}";
        }
    }

    /// <summary>
    ///     Checks that the XMP metadata describes its schemas and agrees with the information dictionary.
    /// </summary>
    /// <param name="document">The document.</param>
    /// <param name="info">The typed XMP metadata, or null when there is none.</param>
    /// <param name="issues">Receives the problems.</param>
    private static void CheckMetadata(PdfDocument document, PdfXmpInfo? info, List<PdfAIssue> issues)
    {
        if (info is not { IsWellFormed: true })
        {
            return;
        }

        XDocument? xmpDocument = null;
        try
        {
            if (document.GetXmpMetadataDocument() is { } xmp)
            {
                xmpDocument = xmp;
                foreach (var space in PdfAMetadata.FindNamespacesWithoutDescription(xmp))
                {
                    issues.Add(new PdfAIssue(PdfAIssueKind.MissingExtensionSchema, $"The XMP metadata uses the schema {space}, which PDF/A does not predefine, without an extension schema description."));
                }
            }
        }
        catch (Exception exception) when (exception is PdfFormatException or PdfUnsupportedFeatureException)
        {
            // Unreadable metadata is reported as such by the identification check
        }

        PdfDocumentInfo information;
        try
        {
            information = document.Info;
        }
        catch (Exception exception) when (exception is PdfFormatException or PdfUnsupportedFeatureException)
        {
            // An unreadable information dictionary cannot be compared with the XMP metadata
            return;
        }

        var creators = info.Creators;
        var pairs = new (string Entry, string Property, string? Value, string? Xmp)[]
        {
            ("Title", "dc:title", information.Title, info.Title),
            ("Author", "dc:creator", information.Author, XmpAuthor(information.Author, creators)),
            ("Subject", "dc:description", information.Subject, info.Description),
            ("Keywords", "pdf:Keywords", information.Keywords, info.Keywords),
            ("Creator", "xmp:CreatorTool", information.Creator, info.CreatorTool),
            ("Producer", "pdf:Producer", information.Producer, info.Producer),
            ("CreationDate", "xmp:CreateDate", Instant(information.CreationDate), Instant(info.CreationDate)),
            ("ModDate", "xmp:ModifyDate", Instant(information.ModificationDate), Instant(info.ModificationDate)),
        };
        foreach (var (entry, property, value, xmpValue) in pairs)
        {
            // An entry that is present, even with an empty string, must agree with the XMP property. The typed
            // reader gives null for an absent property and for an explicitly empty one, so an empty entry agrees
            // only when the property is there, empty
            var xmpText = xmpValue ?? (xmpDocument is not null && PdfAMetadata.HasProperty(xmpDocument, property) ? string.Empty : null);
            if (value is not null && !string.Equals(value, xmpText, StringComparison.Ordinal))
            {
                issues.Add(new PdfAIssue(PdfAIssueKind.InformationMismatch, $"The information entry /{entry} is not the same as the XMP property {property}."));
            }
        }
    }

    /// <summary>
    ///     Gets the XMP counterpart of the information author: the matching creator, or the creators joined.
    /// </summary>
    /// <param name="author">The information author, or null.</param>
    /// <param name="creators">The XMP creators.</param>
    /// <returns>The text, or null when the XMP metadata has no creator.</returns>
    private static string? XmpAuthor(string? author, IReadOnlyList<string> creators)
    {
        if (creators.Count == 0)
        {
            return null;
        }

        return author is not null && creators.Contains(author) ? author : string.Join("; ", creators);
    }

    /// <summary>
    ///     Formats a date as an instant to the second, so that the same moment in different offsets compares equal.
    /// </summary>
    /// <param name="value">The date, or null.</param>
    /// <returns>The text, or null.</returns>
    private static string? Instant(DateTimeOffset? value) =>
        value?.ToUniversalTime().ToString("yyyy-MM-dd'T'HH:mm:ss", CultureInfo.InvariantCulture);

    /// <summary>
    ///     Checks the catalog for entries that PDF/A forbids.
    /// </summary>
    /// <param name="document">The document.</param>
    /// <param name="issues">Receives the problems.</param>
    private static void CheckCatalog(PdfDocument document, List<PdfAIssue> issues)
    {
        var catalog = document.Catalog;
        if (catalog.ContainsKey("AA"))
        {
            issues.Add(new PdfAIssue(PdfAIssueKind.ForbiddenFeature, "The catalog has additional actions (/AA), which PDF/A forbids."));
        }

        if (document.Resolve(catalog.Get("AcroForm")) is PdfDictionary form)
        {
            if (document.Resolve(form.Get("NeedAppearances")) is PdfBoolean { Value: true })
            {
                issues.Add(new PdfAIssue(PdfAIssueKind.ForbiddenFeature, "The form has /NeedAppearances true, which PDF/A forbids."));
            }

            if (form.ContainsKey("XFA"))
            {
                issues.Add(new PdfAIssue(PdfAIssueKind.ForbiddenFeature, "The form has XFA data, which PDF/A forbids."));
            }
        }

        if (document.Resolve(catalog.Get("OCProperties")) is PdfDictionary properties && HasAutomaticState(document, properties))
        {
            issues.Add(new PdfAIssue(PdfAIssueKind.ForbiddenFeature, "An optional content configuration has /AS (automatic states), which PDF/A forbids."));
        }
    }

    /// <summary>
    ///     Determines whether an optional content configuration, or the default one, has an <c>/AS</c> entry.
    /// </summary>
    /// <param name="document">The document.</param>
    /// <param name="properties">The <c>/OCProperties</c> dictionary.</param>
    /// <returns><see langword="true"/> when a configuration has <c>/AS</c>.</returns>
    private static bool HasAutomaticState(PdfDocument document, PdfDictionary properties)
    {
        var configurations = (document.Resolve(properties.Get("Configs")) as PdfArray ?? []).Select(item => document.Resolve(item)).ToList();
        configurations.Add(document.Resolve(properties.Get("D")));
        return configurations.OfType<PdfDictionary>().Any(configuration => configuration.ContainsKey("AS"));
    }

    /// <summary>
    ///     Checks that every embedded file is an associated file with a relationship and a media type.
    /// </summary>
    /// <param name="document">The document.</param>
    /// <param name="issues">Receives the problems.</param>
    private static void CheckEmbeddedFiles(PdfDocument document, List<PdfAIssue> issues)
    {
        foreach (var file in document.EmbeddedFiles)
        {
            var name = file.Name ?? file.TreeName ?? "(unnamed)";
            var problems = new List<string>();
            if (file.Relationship is null)
            {
                problems.Add("has no /AFRelationship");
            }

            if (string.IsNullOrEmpty(file.MediaType))
            {
                problems.Add("has no media type (/Subtype of its stream)");
            }

            if (!file.Source.HasFlag(PdfEmbeddedFileSources.Associated))
            {
                problems.Add("is not listed in an /AF array");
            }

            if (problems.Count > 0)
            {
                issues.Add(new PdfAIssue(PdfAIssueKind.EmbeddedFileNotAssociated, $"The embedded file '{name}' {string.Join(", ", problems)}; PDF/A-3 needs associated files."));
            }
        }
    }
}
