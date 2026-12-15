namespace DemaConsulting.PdfKit;

/// <summary>
///     The optional content member of <see cref="PdfDocument"/>: the snapshot of the document's layers that content
///     reading, extraction, and annotation evaluation consult.
/// </summary>
public sealed partial class PdfDocument
{
    /// <summary>
    ///     The optional content snapshot, read on first access; not present when the document has none.
    /// </summary>
    private PdfOptionalContent? _optionalContent;

    /// <summary>
    ///     Whether <see cref="_optionalContent"/> has been read.
    /// </summary>
    private bool _optionalContentRead;

    /// <summary>
    ///     Gets the optional content (layers) of the document. It is never null: when the catalog has no
    ///     <c>/OCProperties</c> dictionary the optional content is not present (<see cref="PdfOptionalContent.IsPresent"/> is
    ///     false), has no groups, and shows all content.
    /// </summary>
    /// <remarks>
    ///     <para>
    ///         Read on first access and cached: the snapshot does not follow later edits of the catalog. It lists the
    ///         groups and configurations and evaluates whether content is visible (see
    ///         <see cref="PdfOptionalContent"/>). The content interpreter and the extractors read it from the document
    ///         the page belongs to, so a document without optional content costs nothing.
    ///     </para>
    ///     <para>
    ///         Reading never throws for malformed data; a catalog that cannot be loaded reads as no optional content.
    ///         The defects found are in <see cref="PdfOptionalContent.Issues"/>.
    ///     </para>
    /// </remarks>
    /// <exception cref="ObjectDisposedException">Thrown when the document has been disposed.</exception>
    public PdfOptionalContent OptionalContent
    {
        get
        {
            ThrowIfDisposed();
            if (!_optionalContentRead)
            {
                try
                {
                    _optionalContent = PdfOptionalContent.Read(Catalog, this);
                }
                catch (PdfException)
                {
                    // A catalog that cannot be loaded has no usable optional content properties
                    _optionalContent = PdfOptionalContent.CreateAbsent(this);
                }

                _optionalContentRead = true;
            }

            return _optionalContent!;
        }
    }
}
