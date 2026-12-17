using DemaConsulting.PdfKit.Objects;

namespace DemaConsulting.PdfKit;

/// <summary>
///     The embedded files members of <see cref="PdfDocument"/>: the snapshot of the files the document embeds and the
///     builder that embeds files.
/// </summary>
public sealed partial class PdfDocument
{
    /// <summary>
    ///     The name of the embedded files name tree in the catalog's names dictionary.
    /// </summary>
    private static readonly PdfName EmbeddedFilesKey = new("EmbeddedFiles");

    /// <summary>
    ///     The embedded file builder, created on first access.
    /// </summary>
    private PdfEmbeddedFileBuilder? _embeddedFileBuilder;

    /// <summary>
    ///     The embedded files snapshot, read on first access.
    /// </summary>
    private PdfEmbeddedFiles? _embeddedFiles;

    /// <summary>
    ///     Gets the files embedded in the document: the attachments of the catalog's name tree, the files attached to
    ///     pages by file attachment annotations, and the associated files (<c>/AF</c>) of the catalog and the pages,
    ///     with the portfolio description when the document is a PDF portfolio.
    /// </summary>
    /// <remarks>
    ///     <para>
    ///         Never null: a document that embeds nothing has an empty collection. Read on first access and cached: the
    ///         snapshot does not follow later edits of the document. Only the descriptive entries are read; a file's
    ///         data is decoded only when <see cref="PdfEmbeddedFile.GetBytes(long?)"/> or
    ///         <see cref="PdfEmbeddedFile.OpenRead"/> is called, so a document without embedded files costs nothing.
    ///     </para>
    ///     <para>
    ///         Reading never throws for malformed data; a catalog that cannot be loaded reads as no files with one
    ///         issue. The defects found are in <see cref="PdfEmbeddedFiles.Issues"/>.
    ///     </para>
    /// </remarks>
    /// <exception cref="ObjectDisposedException">Thrown when the document has been disposed.</exception>
    public PdfEmbeddedFiles EmbeddedFiles
    {
        get
        {
            ThrowIfDisposed();

            // Files added through the builder are listed in the name tree first, so that the snapshot includes them
            _embeddedFileBuilder?.Complete();
            if (_embeddedFiles is null)
            {
                try
                {
                    _embeddedFiles = PdfEmbeddedFiles.Read(Catalog, this);
                }
                catch (PdfException exception)
                {
                    // A catalog that cannot be loaded has no files
                    _embeddedFiles = PdfEmbeddedFiles.CreateUnreadable(exception.Message);
                }
            }

            return _embeddedFiles;
        }
    }

    /// <summary>
    ///     Gets the builder that embeds files in this document: attachments in the catalog's <c>/Names /EmbeddedFiles</c>
    ///     name tree, and the associated files (<c>/AF</c> and <c>/AFRelationship</c>) that PDF/A-3 requires.
    /// </summary>
    /// <remarks>
    ///     Created on first access. Nothing is added to the document until a file is added; see
    ///     <see cref="PdfEmbeddedFileBuilder"/> for what it writes, when, and how it merges with the attachments the
    ///     document already has.
    /// </remarks>
    /// <example>
    ///     Embed the Markdown source of a document as an associated file, and an attachment:
    ///     <code language="csharp">
    ///     using System.Text;
    ///     using DemaConsulting.PdfKit;
    ///
    ///     using var document = PdfDocument.Create();
    ///     document.AddPage(PdfPageSize.A4);
    ///
    ///     var source = Encoding.UTF8.GetBytes("# Guide\n\nText.\n");
    ///     document.EmbeddedFileBuilder.Add("guide.md", source, new PdfEmbeddedFileOptions
    ///     {
    ///         MediaType = "text/markdown",
    ///         Description = "Markdown source of this document",
    ///         ModificationDate = DateTimeOffset.UtcNow,
    ///         Relationship = PdfAssociatedFileRelationship.Source,
    ///     });
    ///     document.EmbeddedFileBuilder.Add("notes.txt", "Some notes"u8.ToArray());
    ///
    ///     document.Save("attached.pdf");
    ///     </code>
    /// </example>
    /// <exception cref="ObjectDisposedException">Thrown when the document has been disposed.</exception>
    public PdfEmbeddedFileBuilder EmbeddedFileBuilder
    {
        get
        {
            ThrowIfDisposed();
            return _embeddedFileBuilder ??= new PdfEmbeddedFileBuilder(
                this,
                new NameTreeEditor(this, EmbeddedFilesKey, new TreeNodePool(AddObject, _tracker.Set)));
        }
    }

    /// <summary>
    ///     Discards the embedded files snapshot, so that the next read of <see cref="EmbeddedFiles"/> reads the catalog
    ///     and the pages again.
    /// </summary>
    internal void InvalidateEmbeddedFiles() => _embeddedFiles = null;

    /// <summary>
    ///     Determines whether the <c>/Names /EmbeddedFiles</c> name tree has a key, without writing pending files first.
    /// </summary>
    /// <param name="key">The bytes of the name.</param>
    /// <returns><see langword="true"/> when the tree has the key.</returns>
    /// <exception cref="ObjectDisposedException">Thrown when the document has been disposed.</exception>
    /// <exception cref="PdfFormatException">Thrown when the catalog cannot be loaded.</exception>
    internal bool HasEmbeddedFileInTree(byte[] key) =>
        NameTreeReader.TryResolve(Catalog.Get(NamesKey), this) is PdfDictionary names &&
        NameTreeReader.Find(names.Get(EmbeddedFilesKey), key, this) is not (null or PdfNull);
}
