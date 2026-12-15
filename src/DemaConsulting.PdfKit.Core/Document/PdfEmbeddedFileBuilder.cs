using System.Diagnostics.CodeAnalysis;
using System.Security.Cryptography;
using System.Text;
using DemaConsulting.PdfKit.Objects;

namespace DemaConsulting.PdfKit;

/// <summary>
///     Embeds files in a document: document-level attachments in the catalog's <c>/Names /EmbeddedFiles</c> name tree,
///     with the associated file entries (<c>/AF</c> and <c>/AFRelationship</c>) that PDF/A-3 requires. Obtain it from
///     <see cref="PdfDocument.EmbeddedFileBuilder"/>.
/// </summary>
/// <remarks>
///     <para>
///         <b>What <see cref="Add(string, ReadOnlyMemory{byte}, PdfEmbeddedFileOptions?)"/> writes.</b> An embedded file
///         stream (<c>/Type /EmbeddedFile</c>) with the data compressed with <c>FlateDecode</c> and, when given, the media
///         type as <c>/Subtype</c> (written as a name, with the slash as <c>#2F</c>); its <c>/Params</c> dictionary with
///         <c>/Size</c> (the size of the uncompressed data), <c>/CreationDate</c> and <c>/ModDate</c> when given, and
///         <c>/CheckSum</c>, the MD5 digest of the uncompressed data (ISO 32000-2 §7.11.4; omitted only on a platform
///         without MD5); and a file specification (<c>/Type /Filespec</c>) with the name as <c>/UF</c> (a text string) and
///         <c>/F</c> (the same name in ASCII, with a character outside ASCII replaced by an underscore), <c>/Desc</c> when
///         given, and <c>/EF</c> naming the stream. The method returns the reference of the file specification.
///     </para>
///     <para>
///         <b>Where the file is listed.</b> The file specification is listed in the <c>/Names /EmbeddedFiles</c> name tree
///         under the file name, which is what viewers show as the document's attachments. The tree is written when the
///         document is saved, or when <see cref="PdfDocument.EmbeddedFiles"/> is read (which then includes the written
///         files): existing attachments are kept and the keys are in strictly ascending byte order, as one node for up to
///         32 files and otherwise as a balanced tree of nodes of at most 32 files, with the objects of an earlier write
///         reused. When <see cref="PdfEmbeddedFileOptions.Relationship"/> is set, the file specification also gets
///         <c>/AFRelationship</c> and is added at once to the <c>/AF</c> array of the catalog, or of
///         <see cref="PdfEmbeddedFileOptions.AssociatedPage"/>; an existing <c>/AF</c> array is extended. It works the
///         same for a new document and for a document opened for an incremental update.
///     </para>
///     <para>
///         The builder does not change the PDF version; associated files are a PDF 2.0 feature that PDF/A-3 uses on a
///         PDF 1.7 base. File names are untrusted text for readers, so the builder only checks that a name is not empty,
///         not longer than the reader keeps, and has no control characters. Not thread-safe, like the document.
///     </para>
/// </remarks>
public sealed class PdfEmbeddedFileBuilder
{
    /// <summary>
    ///     The <c>/Type</c> of an embedded file stream.
    /// </summary>
    private static readonly PdfName EmbeddedFileType = new("EmbeddedFile");

    /// <summary>
    ///     The <c>/Type</c> of a file specification.
    /// </summary>
    private static readonly PdfName FilespecType = new("Filespec");

    /// <summary>
    ///     The entry of the associated files array of the catalog and of a page.
    /// </summary>
    private static readonly PdfName AssociatedFilesKey = new("AF");

    /// <summary>
    ///     The document the files are embedded in.
    /// </summary>
    private readonly PdfDocument _document;

    /// <summary>
    ///     Merges the file specifications into the catalog's name tree.
    /// </summary>
    private readonly NameTreeEditor _editor;

    /// <summary>
    ///     The file specifications added through this builder, by file name.
    /// </summary>
    private readonly Dictionary<string, PdfReference> _entries = new(StringComparer.Ordinal);

    /// <summary>
    ///     Whether files were added since the name tree was last written.
    /// </summary>
    private bool _changed;

    /// <summary>
    ///     The number of files the document embedded before this builder added any, counted when the first file is added.
    /// </summary>
    private int? _existingCount;

    /// <summary>
    ///     Initializes a new instance of the <see cref="PdfEmbeddedFileBuilder"/> class.
    /// </summary>
    /// <param name="document">The document the files are embedded in.</param>
    /// <param name="editor">The editor that writes the name tree.</param>
    internal PdfEmbeddedFileBuilder(PdfDocument document, NameTreeEditor editor)
    {
        _document = document;
        _editor = editor;
    }

    /// <summary>
    ///     Gets the number of files added through this builder.
    /// </summary>
    public int Count => _entries.Count;

    /// <summary>
    ///     Gets the names of the files added through this builder, in no particular order.
    /// </summary>
    public IReadOnlyCollection<string> Names => _entries.Keys;

    /// <summary>
    ///     Determines whether an attachment with a name exists, added through this builder or in the name tree the
    ///     document already has.
    /// </summary>
    /// <param name="fileName">The file name; must not be null.</param>
    /// <returns><see langword="true"/> when the document has an attachment under the name.</returns>
    /// <exception cref="ArgumentNullException">Thrown when <paramref name="fileName"/> is null.</exception>
    /// <exception cref="ObjectDisposedException">Thrown when the document has been disposed.</exception>
    /// <exception cref="PdfFormatException">Thrown when the catalog cannot be loaded.</exception>
    public bool Contains(string fileName)
    {
        ArgumentNullException.ThrowIfNull(fileName);
        return _entries.ContainsKey(fileName) || _document.HasEmbeddedFileInTree(PdfString.FromText(fileName).Bytes.ToArray());
    }

    /// <summary>
    ///     Embeds a file in the document as an attachment, and as an associated file when its options give a
    ///     relationship.
    /// </summary>
    /// <param name="fileName">
    ///     The file name, which is also its key in the name tree; must not be empty, longer than 4096 characters, or
    ///     have control characters, and must not be the name of an attachment the document already has.
    /// </param>
    /// <param name="data">The bytes of the file; may be empty. They are copied (compressed) at once.</param>
    /// <param name="options">The descriptive entries and the relationship, or <see langword="null"/> for none.</param>
    /// <returns>The reference of the file specification, for example to attach it to an annotation.</returns>
    /// <exception cref="ArgumentNullException">Thrown when <paramref name="fileName"/> is null.</exception>
    /// <exception cref="ArgumentException">
    ///     Thrown when <paramref name="fileName"/> is invalid or already used, the media type is not of the form
    ///     <c>type/subtype</c>, a description is longer than 65536 characters, an undefined relationship is given, the
    ///     associated page is not a page of the document, or an associated page is given without a relationship.
    /// </exception>
    /// <exception cref="InvalidOperationException">
    ///     Thrown when the document would embed more than 10000 files, counting the files it already has, or have more
    ///     than 1000 associated files in one array (the limits the reader applies), or no object number is left.
    /// </exception>
    /// <exception cref="ObjectDisposedException">Thrown when the document has been disposed.</exception>
    /// <exception cref="PdfFormatException">Thrown when the catalog cannot be loaded.</exception>
    public PdfReference Add(string fileName, ReadOnlyMemory<byte> data, PdfEmbeddedFileOptions? options = null)
    {
        RequireName(fileName);
        options ??= PdfEmbeddedFileOptions.Default;
        var associations = RequireOptions(options);
        if (Contains(fileName))
        {
            throw new ArgumentException($"The document already has an attachment named '{fileName}'.", nameof(fileName));
        }

        if (ExistingCount() + _entries.Count >= PdfEmbeddedFiles.MaxFiles)
        {
            throw new InvalidOperationException($"The document cannot embed more than {PdfEmbeddedFiles.MaxFiles} files.");
        }

        var array = associations ? FindAssociatedFiles(options) : null;
        if (array is { Count: >= PdfEmbeddedFiles.MaxAssociatedEntries })
        {
            throw new InvalidOperationException($"An associated files array cannot have more than {PdfEmbeddedFiles.MaxAssociatedEntries} entries.");
        }

        var stream = _document.AddObject(CreateStream(data.Span, options));
        var specification = _document.AddObject(CreateSpecification(fileName, stream, options));
        array?.Add(specification);
        _entries.Add(fileName, specification);
        _changed = true;
        _document.InvalidateEmbeddedFiles();
        return specification;
    }

    /// <summary>
    ///     Counts the files the document embedded before this builder added any: what the reader lists, counted once
    ///     per embedded file stream wherever it is found (the name tree, file attachment annotations, and associated
    ///     files), taken when the first file is added and then kept, because only this builder adds files and each file it
    ///     adds has a stream of its own.
    /// </summary>
    /// <returns>The number of files, at most <see cref="PdfEmbeddedFiles.MaxFiles"/>.</returns>
    /// <exception cref="PdfFormatException">Thrown when the catalog cannot be loaded.</exception>
    private int ExistingCount() => _existingCount ??= PdfEmbeddedFiles.Read(_document.Catalog, _document).Count;

    /// <summary>
    ///     Writes the file specifications into the document's name tree when files were added since it was last written;
    ///     called before every save and before the document's embedded files are read.
    /// </summary>
    /// <exception cref="InvalidOperationException">Thrown when the existing tree is too large to merge or no object number is left.</exception>
    /// <exception cref="PdfFormatException">Thrown when the catalog cannot be loaded.</exception>
    internal void Complete()
    {
        if (!_changed)
        {
            return;
        }

        _editor.Write(_entries.Select(entry =>
            KeyValuePair.Create(PdfString.FromText(entry.Key).Bytes.ToArray(), (PdfObject)entry.Value)));

        // Only a completed write clears the pending state, so that a failed merge is retried by the next call
        _changed = false;
        _document.InvalidateEmbeddedFiles();
    }

    /// <summary>
    ///     Makes every file added through this builder an associated file with an embedded file stream that PDF/A-3
    ///     accepts: a file without a relationship gets <c>/AFRelationship /Unspecified</c> and is listed in the catalog's
    ///     <c>/AF</c> array, and its stream gets a media type and a modification date when it has none. Called when
    ///     PDF/A output is enabled and before every save.
    /// </summary>
    /// <param name="modified">The modification date given to an embedded file stream without one.</param>
    /// <exception cref="PdfFormatException">Thrown when the catalog cannot be loaded.</exception>
    internal void EnsureAssociated(DateTimeOffset modified)
    {
        foreach (var reference in _entries.Values)
        {
            if (_document.Resolve(reference) is not PdfDictionary specification)
            {
                continue;
            }

            if (!specification.ContainsKey("AFRelationship"))
            {
                specification["AFRelationship"] = new PdfName(PdfAssociatedFileRelationship.Unspecified.ToString());
                FindAssociatedFiles(new PdfEmbeddedFileOptions()).Add(reference);
            }

            if (_document.Resolve((_document.Resolve(specification.Get("EF")) as PdfDictionary)?.Get("F")) is PdfStream stream)
            {
                CompleteStream(stream.Dictionary, modified);
            }
        }
    }

    /// <summary>
    ///     Adds the media type and the modification date to an embedded file stream dictionary when they are missing.
    /// </summary>
    /// <param name="dictionary">The stream dictionary.</param>
    /// <param name="modified">The modification date.</param>
    private static void CompleteStream(PdfDictionary dictionary, DateTimeOffset modified)
    {
        if (!dictionary.ContainsKey(PdfNames.Subtype))
        {
            dictionary[PdfNames.Subtype] = new PdfName("application/octet-stream");
        }

        if (dictionary.Get("Params") is PdfDictionary parameters && !parameters.ContainsKey(PdfNames.ModDate))
        {
            parameters[PdfNames.ModDate] = new PdfString(Encoding.ASCII.GetBytes(PdfDate.Format(modified)));
        }
    }

    /// <summary>
    ///     Checks a file name.
    /// </summary>
    /// <param name="fileName">The file name.</param>
    /// <exception cref="ArgumentNullException">Thrown when the name is null.</exception>
    /// <exception cref="ArgumentException">Thrown when the name is empty, too long, or has a control character.</exception>
    private static void RequireName(string fileName)
    {
        ArgumentNullException.ThrowIfNull(fileName);
        if (fileName.Length is 0 or > PdfEmbeddedFiles.MaxNameLength || fileName.Any(char.IsControl))
        {
            throw new ArgumentException($"The file name must have between 1 and {PdfEmbeddedFiles.MaxNameLength} characters and no control characters.", nameof(fileName));
        }
    }

    /// <summary>
    ///     Checks the options.
    /// </summary>
    /// <param name="options">The options.</param>
    /// <returns><see langword="true"/> when the file is an associated file.</returns>
    /// <exception cref="ArgumentException">Thrown when an option is invalid.</exception>
    private bool RequireOptions(PdfEmbeddedFileOptions options)
    {
        if (options.MediaType is { } mediaType && !IsMediaType(mediaType))
        {
            throw new ArgumentException("The media type must have the form type/subtype with printable ASCII characters and no other delimiters.", nameof(options));
        }

        if (options.Description is { Length: > PdfEmbeddedFiles.MaxDescriptionLength })
        {
            throw new ArgumentException($"The description must not be longer than {PdfEmbeddedFiles.MaxDescriptionLength} characters.", nameof(options));
        }

        if (options.Relationship is { } relationship && !Enum.IsDefined(relationship))
        {
            throw new ArgumentException("The relationship is not defined.", nameof(options));
        }

        if (options.AssociatedPage is not null)
        {
            if (options.Relationship is null)
            {
                throw new ArgumentException("A page association needs a relationship.", nameof(options));
            }

            if (!ReferenceEquals(options.AssociatedPage.Document, _document))
            {
                throw new ArgumentException("The associated page must be a page of the document.", nameof(options));
            }
        }

        return options.Relationship is not null;
    }

    /// <summary>
    ///     Determines whether text has the form of a media type: a type and a subtype of token characters around one slash.
    /// </summary>
    /// <param name="text">The text.</param>
    /// <returns><see langword="true"/> when the text is a media type.</returns>
    private static bool IsMediaType(string text)
    {
        var slash = text.IndexOf('/', StringComparison.Ordinal);
        return slash > 0 &&
            slash < text.Length - 1 &&
            text.Length <= 255 &&
            text.IndexOf('/', slash + 1) < 0 &&
            text.All(character => character is > ' ' and < '\u007F' && "()<>@,;:\\\"[]?=%#{}".IndexOf(character, StringComparison.Ordinal) < 0);
    }

    /// <summary>
    ///     Finds the associated files array that receives the file: the catalog's or the page's, created when absent.
    /// </summary>
    /// <param name="options">The options.</param>
    /// <returns>The array, which is part of the document.</returns>
    /// <exception cref="PdfFormatException">Thrown when the catalog cannot be loaded.</exception>
    private PdfArray FindAssociatedFiles(PdfEmbeddedFileOptions options)
    {
        var owner = options.AssociatedPage?.Dictionary ?? _document.Catalog;
        if (_document.Resolve(owner.Get(AssociatedFilesKey)) is PdfArray existing)
        {
            return existing;
        }

        var created = new PdfArray();
        owner[AssociatedFilesKey] = created;
        return created;
    }

    /// <summary>
    ///     Creates the embedded file stream.
    /// </summary>
    /// <param name="data">The uncompressed data.</param>
    /// <param name="options">The options.</param>
    /// <returns>The stream, compressed with Flate.</returns>
    private static PdfStream CreateStream(ReadOnlySpan<byte> data, PdfEmbeddedFileOptions options)
    {
        var parameters = new PdfDictionary { [PdfNames.Size] = new PdfInteger(data.Length) };
        if (options.CreationDate is { } created)
        {
            parameters[PdfNames.CreationDate] = new PdfString(Encoding.ASCII.GetBytes(PdfDate.Format(created)));
        }

        if (options.ModificationDate is { } modified)
        {
            parameters[PdfNames.ModDate] = new PdfString(Encoding.ASCII.GetBytes(PdfDate.Format(modified)));
        }

        if (TryComputeCheckSum(data) is { } checkSum)
        {
            parameters["CheckSum"] = new PdfString(checkSum, PdfStringFormat.Hexadecimal);
        }

        var dictionary = new PdfDictionary
        {
            [PdfNames.Type] = EmbeddedFileType,
            ["Params"] = parameters,
        };
        if (options.MediaType is { } mediaType)
        {
            dictionary[PdfNames.Subtype] = new PdfName(mediaType);
        }

        return PdfStream.Create(data, [PdfNames.FlateDecode], dictionary);
    }

    /// <summary>
    ///     Creates the file specification.
    /// </summary>
    /// <param name="fileName">The file name.</param>
    /// <param name="stream">The reference of the embedded file stream.</param>
    /// <param name="options">The options.</param>
    /// <returns>The file specification dictionary.</returns>
    private static PdfDictionary CreateSpecification(string fileName, PdfReference stream, PdfEmbeddedFileOptions options)
    {
        var specification = new PdfDictionary
        {
            [PdfNames.Type] = FilespecType,
            ["F"] = new PdfString(Encoding.ASCII.GetBytes(AsciiName(fileName))),
            ["UF"] = PdfString.FromText(fileName),
            ["EF"] = new PdfDictionary { ["F"] = stream, ["UF"] = stream },
        };
        if (options.Description is { } description)
        {
            specification["Desc"] = PdfString.FromText(description);
        }

        if (options.Relationship is { } relationship)
        {
            specification["AFRelationship"] = new PdfName(relationship.ToString());
        }

        return specification;
    }

    /// <summary>
    ///     Gives the file name in ASCII for the <c>/F</c> entry: a character outside printable ASCII becomes an underscore.
    /// </summary>
    /// <param name="fileName">The file name.</param>
    /// <returns>The ASCII name.</returns>
    private static string AsciiName(string fileName) =>
        string.Create(fileName.Length, fileName, (span, name) =>
        {
            for (var index = 0; index < name.Length; index++)
            {
                span[index] = name[index] is >= ' ' and < '\u007F' ? name[index] : '_';
            }
        });

    /// <summary>
    ///     Computes the checksum of the file: the MD5 digest of the uncompressed data (ISO 32000-2 §7.11.4).
    /// </summary>
    /// <param name="data">The data.</param>
    /// <returns>The 16-byte digest, or <see langword="null"/> when the platform does not provide MD5.</returns>
    [SuppressMessage("Major Code Smell", "S4790:Using weak hashing algorithms is security-sensitive",
        Justification = "ISO 32000-2 §7.11.4 defines the embedded file checksum as an MD5 digest; it only detects damage.")]
    private static byte[]? TryComputeCheckSum(ReadOnlySpan<byte> data)
    {
        try
        {
            return MD5.HashData(data);
        }
        catch (Exception exception) when (exception is CryptographicException or InvalidOperationException or PlatformNotSupportedException)
        {
            // A platform without MD5 (a FIPS-only configuration) writes no checksum
            return null;
        }
    }
}
