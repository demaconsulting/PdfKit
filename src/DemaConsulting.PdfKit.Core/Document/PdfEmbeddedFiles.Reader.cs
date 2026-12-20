using System.Globalization;
using DemaConsulting.PdfKit.Objects;

namespace DemaConsulting.PdfKit;

/// <summary>
///     The reader of <see cref="PdfEmbeddedFiles"/>: finds the file specifications of the name tree, the file
///     attachment annotations, and the associated files, and reads their descriptive entries without decoding any data.
/// </summary>
public sealed partial class PdfEmbeddedFiles
{
    /// <summary>
    ///     The largest number of <c>/EF</c> entries tried when neither <c>/UF</c> nor <c>/F</c> holds a stream.
    /// </summary>
    private const int MaxEmbeddedEntriesTried = 16;

    /// <summary>
    ///     The <c>/EF</c> entries tried first, in order of preference.
    /// </summary>
    private static readonly string[] PreferredEntryKeys = ["UF", "F"];

    /// <summary>
    ///     The document the files belong to, which resolves references and lists pages; null for an unreadable snapshot.
    /// </summary>
    private readonly PdfDocument? _document;

    /// <summary>
    ///     The files by their embedded file stream (compared by reference), so that a file found twice is listed once.
    /// </summary>
    private readonly Dictionary<PdfStream, PdfEmbeddedFile> _byStream = new(ReferenceEqualityComparer.Instance);

    /// <summary>
    ///     Whether the limit on the number of files was reached.
    /// </summary>
    private bool _filesFull;

    /// <summary>
    ///     Initializes a new instance of the <see cref="PdfEmbeddedFiles"/> class without files, for a document whose
    ///     catalog cannot be read.
    /// </summary>
    private PdfEmbeddedFiles()
    {
    }

    /// <summary>
    ///     Initializes a new instance of the <see cref="PdfEmbeddedFiles"/> class by reading the files of a catalog.
    /// </summary>
    /// <param name="catalog">The catalog.</param>
    /// <param name="document">The document the catalog belongs to.</param>
    /// <exception cref="ObjectDisposedException">Thrown when the document has been disposed.</exception>
    private PdfEmbeddedFiles(PdfDictionary catalog, PdfDocument document)
    {
        _document = document;

        // The collection description first; it does not depend on the files
        if (PdfForm.ReadEntry(catalog, "Collection", document) is PdfDictionary collection)
        {
            Portfolio = PdfPortfolio.Read(collection, document, _log);
        }

        ReadNameTree(catalog);
        var pageFiles = ReadPages();
        ReadAssociated(PdfForm.ReadEntry(catalog, "AF", document), null, "the catalog's associated files");
        foreach (var (pageIndex, array) in pageFiles)
        {
            ReadAssociated(array, pageIndex, $"the associated files of page {(pageIndex + 1).ToString(CultureInfo.InvariantCulture)}");
        }
    }

    /// <summary>
    ///     Reads the embedded files of a catalog.
    /// </summary>
    /// <param name="catalog">The catalog.</param>
    /// <param name="document">The document the catalog belongs to.</param>
    /// <returns>The snapshot; empty when the document embeds nothing.</returns>
    /// <exception cref="ObjectDisposedException">Thrown when the document has been disposed.</exception>
    internal static PdfEmbeddedFiles Read(PdfDictionary catalog, PdfDocument document) => new(catalog, document);

    /// <summary>
    ///     Gets the resolver of the document's references.
    /// </summary>
    private IPdfObjectResolver Resolver => _document!;

    /// <summary>
    ///     Reads the file specifications of the catalog's embedded-files name tree.
    /// </summary>
    /// <param name="catalog">The catalog.</param>
    /// <exception cref="ObjectDisposedException">Thrown when the document has been disposed.</exception>
    private void ReadNameTree(PdfDictionary catalog)
    {
        if (PdfForm.ReadEntry(catalog, "Names", Resolver) is not PdfDictionary names || names.Get("EmbeddedFiles") is not { } root)
        {
            return;
        }

        var pairs = NameTreeReader.ReadAll(root, Resolver, out var cutoff);
        if (cutoff.HasFlag(NameTreeReader.Cutoffs.Entries))
        {
            _log.AddLimit(
                $"The embedded files name tree has more than {NameTreeReader.MaxNodes.ToString(CultureInfo.InvariantCulture)} entries; later files are not listed.",
                "EmbeddedFileEntries",
                NameTreeReader.MaxNodes);
        }

        if (cutoff.HasFlag(NameTreeReader.Cutoffs.Depth))
        {
            _log.AddLimit(
                $"The embedded files name tree is nested deeper than {NameTreeReader.MaxDepth.ToString(CultureInfo.InvariantCulture)} levels; the files below that depth are not listed.",
                "EmbeddedFileTreeDepth",
                NameTreeReader.MaxDepth);
        }

        var seen = new HashSet<string>(StringComparer.Ordinal);
        var duplicates = 0;
        foreach (var (key, value) in pairs)
        {
            if (_filesFull)
            {
                break;
            }

            var text = Truncate(key is PdfString keyText ? keyText.ToText() : ((PdfName)key).Value, MaxNameLength, "an embedded file name tree key", _log);
            if (!seen.Add(text))
            {
                duplicates++;
            }

            AddFileSpecification(value, PdfEmbeddedFileSources.NameTree, text, null, null, $"name tree entry '{Shorten(text)}'");
        }

        if (duplicates > 0)
        {
            _log.AddDefect($"{duplicates.ToString(CultureInfo.InvariantCulture)} embedded file name tree key(s) occur more than once; each is listed");
        }
    }

    /// <summary>
    ///     Reads the file attachment annotations of the pages and collects the pages' associated files arrays.
    /// </summary>
    /// <returns>The associated files array of each page that has one, with its page index, in page order.</returns>
    /// <exception cref="ObjectDisposedException">Thrown when the document has been disposed.</exception>
    private List<(int PageIndex, PdfObject Array)> ReadPages()
    {
        var pageFiles = new List<(int PageIndex, PdfObject Array)>();
        IReadOnlyList<PdfPage> pages;
        try
        {
            pages = _document!.Pages;
        }
        catch (PdfException)
        {
            Skip("the pages could not be read, so file attachment annotations and the associated files of pages were not searched");
            return pageFiles;
        }

        var budget = MaxAnnotationScanEntries;
        var scanning = true;
        foreach (var page in pages)
        {
            if (scanning && PdfForm.ReadEntry(page.Dictionary, "Annots", Resolver) is PdfArray annotations)
            {
                scanning = ScanAnnotations(page, annotations, ref budget);
            }

            if (PdfForm.ReadEntry(page.Dictionary, "AF", Resolver) is PdfArray associated)
            {
                pageFiles.Add((page.Index, associated));
            }
        }

        return pageFiles;
    }

    /// <summary>
    ///     Reads the file attachment annotations of one page.
    /// </summary>
    /// <param name="page">The page.</param>
    /// <param name="annotations">The page's <c>/Annots</c> array.</param>
    /// <param name="budget">The remaining number of annotation entries that may be looked at, reduced by one per entry.</param>
    /// <returns><see langword="false"/> when the budget ran out, so that later pages are not scanned.</returns>
    /// <exception cref="ObjectDisposedException">Thrown when the document has been disposed.</exception>
    private bool ScanAnnotations(PdfPage page, PdfArray annotations, ref int budget)
    {
        // The raw entries are looked at first; the page's annotations are listed only when one is a file attachment
        List<PdfDictionary>? hits = null;
        var complete = true;
        for (var index = 0; index < annotations.Count; index++)
        {
            if (--budget < 0)
            {
                _log.AddLimit(
                    $"The pages list more than {MaxAnnotationScanEntries.ToString(CultureInfo.InvariantCulture)} annotation entries; later file attachment annotations are not listed.",
                    "EmbeddedFileAnnotationScan",
                    MaxAnnotationScanEntries);
                complete = false;
                break;
            }

            if (NameTreeReader.TryResolve(annotations[index], Resolver) is PdfDictionary annotation &&
                PdfForm.ReadEntry(annotation, "Subtype", Resolver) is PdfName { Value: "FileAttachment" })
            {
                (hits ??= []).Add(annotation);
            }
        }

        if (hits is null)
        {
            return complete;
        }

        // Match the raw entries to the page's annotation objects by dictionary identity
        var byDictionary = new Dictionary<PdfDictionary, PdfAnnotation>(ReferenceEqualityComparer.Instance);
        try
        {
            foreach (var annotation in page.GetAnnotations())
            {
                byDictionary.TryAdd(annotation.Dictionary, annotation);
            }
        }
        catch (PdfException)
        {
            // The annotations cannot be listed; the files are still listed, without their annotation objects
        }

        var where = $"file attachment annotation on page {(page.Index + 1).ToString(CultureInfo.InvariantCulture)}";
        foreach (var hit in hits)
        {
            AddFileSpecification(hit.Get("FS"), PdfEmbeddedFileSources.Annotation, null, page.Index, byDictionary.GetValueOrDefault(hit), where);
        }

        return complete;
    }

    /// <summary>
    ///     Reads the file specifications of an associated files (<c>/AF</c>) array.
    /// </summary>
    /// <param name="array">The resolved array, or null when the entry is absent or not an array.</param>
    /// <param name="pageIndex">The index of the page that has the array, or null for the catalog.</param>
    /// <param name="where">Where the array is, for messages.</param>
    /// <exception cref="ObjectDisposedException">Thrown when the document has been disposed.</exception>
    private void ReadAssociated(PdfObject? array, int? pageIndex, string where)
    {
        if (array is not PdfArray entries)
        {
            return;
        }

        var count = Math.Min(entries.Count, MaxAssociatedEntries);
        for (var index = 0; index < count; index++)
        {
            AddFileSpecification(entries[index], PdfEmbeddedFileSources.Associated, null, pageIndex, null, $"{where}, entry {(index + 1).ToString(CultureInfo.InvariantCulture)}");
        }

        if (entries.Count > MaxAssociatedEntries)
        {
            _log.AddLimit(
                $"{where} has more than {MaxAssociatedEntries.ToString(CultureInfo.InvariantCulture)} entries; later files are not listed.",
                "EmbeddedFileAssociated",
                MaxAssociatedEntries);
        }
    }

    /// <summary>
    ///     Reads a file specification and lists its embedded file, or adds this place to the file already listed.
    /// </summary>
    /// <param name="raw">The file specification value as written (a dictionary or a reference to one).</param>
    /// <param name="source">The place the specification was found.</param>
    /// <param name="treeName">The name-tree key, or null.</param>
    /// <param name="pageIndex">The page the specification is tied to, or null.</param>
    /// <param name="annotation">The file attachment annotation, or null.</param>
    /// <param name="where">Where the specification is, for messages.</param>
    /// <exception cref="ObjectDisposedException">Thrown when the document has been disposed.</exception>
    private void AddFileSpecification(PdfObject? raw, PdfEmbeddedFileSources source, string? treeName, int? pageIndex, PdfAnnotation? annotation, string where)
    {
        var resolved = NameTreeReader.TryResolve(raw, Resolver);
        if (resolved is PdfString)
        {
            Skip($"{where}: the file specification names an external file and embeds nothing");
            return;
        }

        if (resolved is not PdfDictionary specification)
        {
            // A missing value hides no file; anything else in its place may be a damaged attachment that is not listed
            if (resolved is null or PdfNull)
            {
                _log.AddDefect($"{where}: the file specification is missing or is not a dictionary");
            }
            else
            {
                Skip($"{where}: the file specification is missing or is not a dictionary");
            }

            return;
        }

        var name = ReadName(specification);
        if (!TryFindStream(specification, out var stream, out var id, out var isLocked))
        {
            if (isLocked)
            {
                // The document was opened without a password and only its embedded files are encrypted (/AuthEvent
                // /EFOpen), so the file's stream cannot be loaded; say so, with the code that asks for the password
                Skip(
                    $"{where}: file '{Shorten(name ?? treeName ?? string.Empty)}' is encrypted and the document was opened without a password; open it with the password to read the file",
                    PdfErrorCodes.EncryptionPasswordRequired);
                return;
            }

            Skip($"{where}: file specification '{Shorten(name ?? treeName ?? string.Empty)}' has no embedded file stream (external or broken)");
            return;
        }

        // A file reached again only gains the place it was found
        if (_byStream.TryGetValue(stream, out var existing))
        {
            existing.Source |= source;
            existing.PageIndex ??= pageIndex;
            existing.Annotation ??= annotation;
            existing.TreeName ??= treeName;
            return;
        }

        if (_files.Count >= MaxFiles)
        {
            _filesFull = true;
            _log.AddLimit(
                $"The document embeds more than {MaxFiles.ToString(CultureInfo.InvariantCulture)} files; later files are not listed.",
                "EmbeddedFiles",
                MaxFiles);
            return;
        }

        var label = Shorten(name ?? treeName ?? string.Empty);
        var parameters = PdfForm.ReadEntry(stream.Dictionary, "Params", Resolver) as PdfDictionary;
        var file = new PdfEmbeddedFile(specification, stream, Resolver, ReadCheckSum(parameters, label))
        {
            Source = source,
            Name = name ?? treeName,
            TreeName = treeName,
            PageIndex = pageIndex,
            Annotation = annotation,
            ObjectId = id,
            Description = PdfForm.ReadEntry(specification, "Desc", Resolver) is PdfString description
                ? Truncate(description.ToText(), MaxDescriptionLength, "a file description", _log)
                : null,
            MediaType = PdfForm.ReadEntry(stream.Dictionary, "Subtype", Resolver) is PdfName subtype ? subtype.Value : null,
            Relationship = PdfForm.ReadEntry(specification, "AFRelationship", Resolver) is PdfName relationship ? relationship.Value : null,
            Size = ReadSize(parameters, label),
            CreationDate = ReadDate(parameters, "CreationDate", label),
            ModificationDate = ReadDate(parameters, "ModDate", label),
            CollectionItem = ReadCollectionItem(specification),
        };
        _byStream.Add(stream, file);
        _files.Add(file);
    }

    /// <summary>
    ///     Reads the name of a file specification: the Unicode name, else the name.
    /// </summary>
    /// <param name="specification">The file specification.</param>
    /// <returns>The name, or null when there is none.</returns>
    /// <exception cref="ObjectDisposedException">Thrown when the document has been disposed.</exception>
    private string? ReadName(PdfDictionary specification)
    {
        foreach (var key in new[] { "UF", "F" })
        {
            if (PdfForm.ReadEntry(specification, key, Resolver) is PdfString text)
            {
                return Truncate(text.ToText(), MaxNameLength, "a file name", _log);
            }
        }

        return null;
    }

    /// <summary>
    ///     Finds the embedded file stream of a file specification: the <c>/UF</c> entry of its <c>/EF</c> dictionary,
    ///     else <c>/F</c>, else the first entry that is a stream.
    /// </summary>
    /// <remarks>
    ///     A candidate that cannot be loaded is skipped like a missing one. The file is locked only when a candidate
    ///     failed because the document was opened without a password and only its embedded files are encrypted
    ///     (<see cref="PdfEncryptionCredential.NotAuthenticated"/>), which is what asks for the password; a dangling
    ///     reference, an external file specification, or another damage is not a locked file.
    /// </remarks>
    /// <param name="specification">The file specification.</param>
    /// <param name="stream">Receives the stream.</param>
    /// <param name="id">Receives the stream's identifier when it is an indirect object, else null.</param>
    /// <param name="isLocked">
    ///     Receives <see langword="true"/> when no stream was found and a candidate needs the password to be loaded.
    /// </param>
    /// <returns><see langword="true"/> when the specification embeds a stream.</returns>
    /// <exception cref="ObjectDisposedException">Thrown when the document has been disposed.</exception>
    private bool TryFindStream(PdfDictionary specification, out PdfStream stream, out PdfObjectId? id, out bool isLocked)
    {
        stream = null!;
        id = null;
        isLocked = false;
        if (PdfForm.ReadEntry(specification, "EF", Resolver) is not PdfDictionary embedded)
        {
            return false;
        }

        // The preferred entries first, then a bounded look at the others
        var candidates = PreferredEntryKeys.Select(key => embedded.Get(key)).OfType<PdfObject>().ToList();
        candidates.AddRange(embedded.Select(entry => entry.Value).Take(MaxEmbeddedEntriesTried));
        foreach (var candidate in candidates)
        {
            PdfObject? resolved;
            try
            {
                resolved = Resolver.Resolve(candidate);
            }
            catch (PdfPasswordException exception) when (
                exception.Code == PdfErrorCodes.EncryptionPasswordRequired &&
                _document?.Encryption is { Credential: PdfEncryptionCredential.NotAuthenticated })
            {
                // The deferred authentication: the stream is there, but only the password opens it
                isLocked = true;
                continue;
            }
            catch (PdfException)
            {
                // A damaged candidate is skipped like a missing one
                continue;
            }

            if (resolved is PdfStream found)
            {
                stream = found;
                id = (candidate as PdfReference)?.Id;
                isLocked = false;
                return true;
            }
        }

        return false;
    }

    /// <summary>
    ///     Reads the size a file's parameters state.
    /// </summary>
    /// <param name="parameters">The <c>/Params</c> dictionary, or null.</param>
    /// <param name="label">The file's name for messages.</param>
    /// <returns>The size, or null when absent or not a non-negative integer.</returns>
    /// <exception cref="ObjectDisposedException">Thrown when the document has been disposed.</exception>
    private long? ReadSize(PdfDictionary? parameters, string label)
    {
        if (parameters is null || PdfForm.ReadEntry(parameters, "Size", Resolver) is not { } value)
        {
            return null;
        }

        if (value is PdfInteger { Value: >= 0 } size)
        {
            return size.Value;
        }

        _log.AddDefect($"file '{label}': /Size is not a non-negative integer");
        return null;
    }

    /// <summary>
    ///     Reads a date a file's parameters state.
    /// </summary>
    /// <param name="parameters">The <c>/Params</c> dictionary, or null.</param>
    /// <param name="key">The entry name.</param>
    /// <param name="label">The file's name for messages.</param>
    /// <returns>The date, or null when absent or not a valid date.</returns>
    /// <exception cref="ObjectDisposedException">Thrown when the document has been disposed.</exception>
    private DateTimeOffset? ReadDate(PdfDictionary? parameters, string key, string label)
    {
        if (parameters is null || PdfForm.ReadEntry(parameters, key, Resolver) is not { } value)
        {
            return null;
        }

        if (value is PdfString text && PdfDate.TryParse(text.ToText(), out var date))
        {
            return date;
        }

        _log.AddDefect($"file '{label}': /{key} is not a valid date");
        return null;
    }

    /// <summary>
    ///     Reads the checksum a file's parameters state.
    /// </summary>
    /// <param name="parameters">The <c>/Params</c> dictionary, or null.</param>
    /// <param name="label">The file's name for messages.</param>
    /// <returns>The checksum bytes, or null when absent or unusable.</returns>
    /// <exception cref="ObjectDisposedException">Thrown when the document has been disposed.</exception>
    private byte[]? ReadCheckSum(PdfDictionary? parameters, string label)
    {
        if (parameters is null || PdfForm.ReadEntry(parameters, "CheckSum", Resolver) is not { } value)
        {
            return null;
        }

        if (value is PdfString { Bytes.Length: <= MaxCheckSumLength } checkSum)
        {
            return checkSum.Bytes.ToArray();
        }

        _log.AddDefect($"file '{label}': /CheckSum is not a string of at most {MaxCheckSumLength.ToString(CultureInfo.InvariantCulture)} bytes");
        return null;
    }

    /// <summary>
    ///     Reads the collection item (<c>/CI</c>) of a file specification as text.
    /// </summary>
    /// <param name="specification">The file specification.</param>
    /// <returns>The values by key; empty when there are none.</returns>
    /// <exception cref="ObjectDisposedException">Thrown when the document has been disposed.</exception>
    private Dictionary<string, string> ReadCollectionItem(PdfDictionary specification)
    {
        var items = new Dictionary<string, string>(StringComparer.Ordinal);
        if (PdfForm.ReadEntry(specification, "CI", Resolver) is not PdfDictionary item)
        {
            return items;
        }

        foreach (var (key, raw) in item)
        {
            if (key.Value == "Type")
            {
                continue;
            }

            if (items.Count >= MaxCollectionItemEntries)
            {
                _log.AddDefect($"a collection item has more than {MaxCollectionItemEntries.ToString(CultureInfo.InvariantCulture)} entries; later entries are not read");
                break;
            }

            if (RenderItem(raw) is { } text)
            {
                items[Truncate(key.Value, MaxNameLength, "a collection item key", _log)] = text;
            }
        }

        return items;
    }

    /// <summary>
    ///     Renders the value of a collection item entry as text.
    /// </summary>
    /// <param name="raw">The value as written.</param>
    /// <returns>The text, or null when the value has no text form.</returns>
    /// <exception cref="ObjectDisposedException">Thrown when the document has been disposed.</exception>
    private string? RenderItem(PdfObject raw)
    {
        var text = NameTreeReader.TryResolve(raw, Resolver) switch
        {
            PdfString value => value.ToText(),
            PdfName name => name.Value,
            PdfNumber number => number.ToString(),
            PdfBoolean flag => flag.ToString(),

            // A nested item has the data and an optional prefix
            PdfDictionary nested when PdfForm.ReadEntry(nested, "D", Resolver) is { } data and not PdfDictionary =>
                (PdfForm.ReadEntry(nested, "P", Resolver) is PdfString prefix ? prefix.ToText() : string.Empty) + RenderItem(data),
            _ => null,
        };
        return text is null ? null : Truncate(text, MaxDescriptionLength, "a collection item value", _log);
    }
}
