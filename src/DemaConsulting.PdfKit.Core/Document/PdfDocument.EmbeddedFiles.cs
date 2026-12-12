namespace DemaConsulting.PdfKit;

/// <summary>
///     The embedded files member of <see cref="PdfDocument"/>: the snapshot of the files the document embeds.
/// </summary>
public sealed partial class PdfDocument
{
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
    ///         data is decoded only when <see cref="PdfEmbeddedFile.GetBytes()"/> or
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
}
