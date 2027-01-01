using System.Globalization;
using System.Xml.Linq;
using DemaConsulting.PdfKit.Objects;

namespace DemaConsulting.PdfKit;

/// <summary>
///     The rules of <see cref="PdfAChecker"/> that apply to a document once its level is known: the level A
///     requirements, the file structure, the output intents, the metadata, and the catalog. Each rule reads the
///     <see cref="PdfAProfile"/> of the level instead of testing for a part.
/// </summary>
public static partial class PdfAChecker
{
    /// <summary>
    ///     Checks what level A adds: a tagged structure and, for PDF/A-3a, a language.
    /// </summary>
    /// <param name="document">The document.</param>
    /// <param name="profile">The profile of the level.</param>
    /// <param name="issues">Receives the problems.</param>
    private static void CheckLevelA(PdfDocument document, PdfAProfile profile, List<PdfAIssue> issues)
    {
        if (profile.RequiresTags && !PdfStructureTree.Read(document).IsTagged)
        {
            issues.Add(new PdfAIssue(PdfAIssueKind.NotTagged, "Level A conformance needs a tagged document (a structure tree and /MarkInfo /Marked true)."));
        }

        if (profile.RequiresLanguage && document.Language is null)
        {
            issues.Add(new PdfAIssue(PdfAIssueKind.MissingLanguage, "Level A conformance needs the natural language of the document (/Lang in the catalog)."));
        }
    }

    /// <summary>
    ///     Checks the file-level entries: the header version, the file identifier, and encryption.
    /// </summary>
    /// <param name="document">The document.</param>
    /// <param name="profile">The profile of the level.</param>
    /// <param name="issues">Receives the problems.</param>
    private static void CheckFile(PdfDocument document, PdfAProfile profile, List<PdfAIssue> issues)
    {
        if (document.IsEncrypted || document.Trailer.ContainsKey("Encrypt"))
        {
            issues.Add(new PdfAIssue(PdfAIssueKind.Encrypted, "The document is encrypted, which PDF/A forbids."));
        }

        // PDF/A-4 has no information dictionary: it may be present only with /PieceInfo, and then holds only /ModDate
        CheckInformationDictionary(document, profile, issues);

        // A file with no valid header was opened with an assumed version, which must not pass for a conforming header
        if (!document.HasValidHeader)
        {
            issues.Add(new PdfAIssue(PdfAIssueKind.VersionNotSupported, $"The file has no valid %PDF- header (a version is assumed to be {document.HeaderVersion.ToString(2)}); {profile.PartName} needs {profile.HeaderVersionText}."));
        }

        // A created document has no file yet; a full save writes the header, the identifier, and the binary comment
        if (document.Revisions.Count == 0)
        {
            return;
        }

        if (document.HasValidHeader && (document.HeaderVersion < profile.MinHeaderVersion || document.HeaderVersion > profile.MaxHeaderVersion))
        {
            issues.Add(new PdfAIssue(PdfAIssueKind.VersionNotSupported, $"The file header names PDF {document.HeaderVersion.ToString(2)}; {profile.PartName} needs {profile.HeaderVersionText}."));
        }

        if (document.Resolve(document.Trailer.Get(PdfNames.ID)) is not PdfArray { Count: 2 } id || id[0] is not PdfString || id[1] is not PdfString)
        {
            issues.Add(new PdfAIssue(PdfAIssueKind.MissingFileIdentifier, "The trailer has no file identifier (/ID) of two strings."));
        }

        // PDF/A-1 is based on PDF 1.4, which has neither cross-reference streams nor object streams
        if (profile.ForbidsCrossReferenceStreams && document.Revisions.Any(revision => revision.IsCrossReferenceStream || revision.HybridStreamOffset is not null))
        {
            issues.Add(new PdfAIssue(PdfAIssueKind.ForbiddenFeature, $"The file uses a cross-reference stream, which {profile.PartName} forbids (it is based on PDF 1.4)."));
        }

        if (profile.ForbidsObjectStreams && document.HasObjectStreams)
        {
            issues.Add(new PdfAIssue(PdfAIssueKind.ForbiddenFeature, $"The file packs objects into object streams, which {profile.PartName} forbids (it is based on PDF 1.4)."));
        }
    }

    /// <summary>
    ///     Checks the trailer's information dictionary against a level that restricts it (PDF/A-4, 6.1.3-4 and 6.1.3-5).
    /// </summary>
    /// <param name="document">The document.</param>
    /// <param name="profile">The profile of the level.</param>
    /// <param name="issues">Receives the problems.</param>
    private static void CheckInformationDictionary(PdfDocument document, PdfAProfile profile, List<PdfAIssue> issues)
    {
        if (!profile.RestrictsInformationDictionary || !document.Trailer.ContainsKey(PdfNames.Info))
        {
            return;
        }

        if (!document.Catalog.ContainsKey("PieceInfo"))
        {
            issues.Add(new PdfAIssue(PdfAIssueKind.ForbiddenFeature, $"The trailer has an information dictionary (/Info), which {profile.PartName} forbids unless the catalog has /PieceInfo (use XMP metadata instead)."));
        }

        PdfDictionary? information;
        try
        {
            information = document.Resolve(document.Trailer.Get(PdfNames.Info)) as PdfDictionary;
        }
        catch (Exception exception) when (exception is PdfFormatException or PdfUnsupportedFeatureException)
        {
            // An information dictionary that cannot be read is reported by the entry above
            return;
        }

        var others = information?.Keys.Select(key => key.Value).Where(key => key != "ModDate").Order(StringComparer.Ordinal).ToList() ?? [];
        if (others.Count > 0)
        {
            var entries = string.Join(", ", others.Select(key => "/" + key));
            issues.Add(new PdfAIssue(PdfAIssueKind.ForbiddenFeature, $"The information dictionary has the entries {entries}; {profile.PartName} allows only /ModDate."));
        }
    }

    /// <summary>
    ///     Checks the <c>GTS_PDFA1</c> output intents and their ICC profiles.
    /// </summary>
    /// <param name="document">The document.</param>
    /// <param name="profile">The profile of the level.</param>
    /// <param name="issues">Receives the problems.</param>
    private static void CheckOutputIntents(PdfDocument document, PdfAProfile profile, List<PdfAIssue> issues)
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
            if (CheckOutputIntent(document, intent, profile) is { } problem)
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
            if (document.Resolve(raw) is not PdfStream stream)
            {
                continue;
            }

            if (raw is PdfReference reference)
            {
                indirectProfiles.Add(reference.Id);
            }
            else
            {
                directProfiles.Add(stream);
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
    /// <param name="profile">The profile of the level.</param>
    /// <returns>A description of the first problem, or null when the intent is acceptable.</returns>
    private static string? CheckOutputIntent(PdfDocument document, PdfDictionary intent, PdfAProfile profile)
    {
        if (document.Resolve(intent.Get("OutputConditionIdentifier")) is not PdfString { Bytes.Length: > 0 })
        {
            return "it has no /OutputConditionIdentifier";
        }

        if (document.Resolve(intent.Get("DestOutputProfile")) is not PdfStream icc)
        {
            return "it has no embedded ICC profile (/DestOutputProfile)";
        }

        if (document.Resolve(icc.Dictionary.Get("N")) is not PdfInteger { Value: var components })
        {
            return "its profile stream has no /N";
        }

        try
        {
            var header = PdfIccProfiles.CheckHeader(icc.GetDecodedData(document), (int)components, profile.MaxIccMajorVersion);
            return header is null ? null : $"its profile is not valid: {header}";
        }
        catch (PdfException exception)
        {
            return $"its profile cannot be decoded: {exception.Message}";
        }
    }

    /// <summary>
    ///     Checks that the XMP metadata describes its schemas and, where the level requires it, agrees with the
    ///     information dictionary.
    /// </summary>
    /// <param name="document">The document.</param>
    /// <param name="info">The typed XMP metadata, or null when there is none.</param>
    /// <param name="profile">The profile of the level.</param>
    /// <param name="issues">Receives the problems.</param>
    private static void CheckMetadata(PdfDocument document, PdfXmpInfo? info, PdfAProfile profile, List<PdfAIssue> issues)
    {
        if (info is not { IsWellFormed: true } || !(profile.RequiresExtensionSchemas || profile.RequiresInfoXmpEquivalence))
        {
            return;
        }

        XDocument? xmpDocument = null;
        try
        {
            if (document.GetXmpMetadataDocument() is { } xmp)
            {
                xmpDocument = xmp;
                var spaces = profile.RequiresExtensionSchemas ? PdfAMetadata.FindNamespacesWithoutDescription(xmp) : Array.Empty<string>();
                foreach (var space in spaces)
                {
                    issues.Add(new PdfAIssue(PdfAIssueKind.MissingExtensionSchema, $"The XMP metadata uses the schema {space}, which PDF/A does not predefine, without an extension schema description."));
                }

                // Every property of a described schema must be declared in its description as well (ISO 19005-2, 6.6.2.3.1)
                var properties = profile.RequiresExtensionSchemas ? PdfAMetadata.FindUndeclaredProperties(xmp) : [];
                foreach (var (prefix, space, name) in properties)
                {
                    var label = prefix.Length > 0 ? $"{prefix}:{name}" : name;
                    issues.Add(new PdfAIssue(PdfAIssueKind.MissingExtensionSchema, $"The XMP property {label} is not declared in the extension schema of {space}."));
                }
            }
        }
        catch (Exception exception) when (exception is PdfFormatException or PdfUnsupportedFeatureException)
        {
            // Unreadable metadata is reported as such by the identification check
        }

        if (!profile.RequiresInfoXmpEquivalence)
        {
            return;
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
            ("Author", "dc:creator", information.Author, creators.Count == 1 ? creators[0] : null),
            ("Subject", "dc:description", information.Subject, info.Description),
            ("Keywords", "pdf:Keywords", information.Keywords, info.Keywords),
            ("Creator", "xmp:CreatorTool", information.Creator, info.CreatorTool),
            ("Producer", "pdf:Producer", information.Producer, info.Producer),
            ("CreationDate", "xmp:CreateDate", Instant(information.CreationDate), Instant(info.CreationDate)),
            ("ModDate", "xmp:ModifyDate", Instant(information.ModificationDate), Instant(info.ModificationDate)),
        };
        foreach (var (entry, property, value, xmpValue) in pairs)
        {
            if (entry == "Author" && value is not null && creators.Count > 1)
            {
                issues.Add(new PdfAIssue(PdfAIssueKind.InformationMismatch, $"The XMP property dc:creator has {creators.Count.ToString(CultureInfo.InvariantCulture)} entries; {profile.PartName} needs exactly one, the same as the information entry /Author."));
                continue;
            }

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
    /// <param name="profile">The profile of the level.</param>
    /// <param name="issues">Receives the problems.</param>
    private static void CheckCatalog(PdfDocument document, PdfAProfile profile, List<PdfAIssue> issues)
    {
        var catalog = document.Catalog;
        if (profile.ForbidsCatalogAdditionalActions && catalog.ContainsKey("AA"))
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

        if (document.Resolve(catalog.Get("OCProperties")) is PdfDictionary properties)
        {
            if (profile.ForbidsOptionalContent)
            {
                issues.Add(new PdfAIssue(PdfAIssueKind.ForbiddenFeature, $"The catalog has optional content (/OCProperties), which {profile.PartName} forbids (it is based on PDF 1.4)."));
            }
            else if (HasAutomaticState(document, properties))
            {
                issues.Add(new PdfAIssue(PdfAIssueKind.ForbiddenFeature, "An optional content configuration has /AS (automatic states), which PDF/A forbids."));
            }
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
}
