namespace DemaConsulting.PdfKit;

/// <summary>
///     The linearization member of <see cref="PdfDocument"/>: whether the file is linearized ("fast web view") and
///     whether the linearization still holds.
/// </summary>
public sealed partial class PdfDocument
{
    /// <summary>
    ///     The linearization, read on first access; null when the file is not linearized.
    /// </summary>
    private PdfLinearization? _linearization;

    /// <summary>
    ///     Whether <see cref="_linearization"/> has been read.
    /// </summary>
    private bool _linearizationRead;

    /// <summary>
    ///     Gets the linearization ("fast web view") of the file, or <see langword="null"/> when the file is not
    ///     linearized.
    /// </summary>
    /// <remarks>
    ///     <para>
    ///         A file is linearized when its first indirect object is a linearization parameter dictionary (see
    ///         <see cref="PdfLinearization"/> for the exact rule). Whether the linearization still holds is
    ///         <see cref="PdfLinearization.IsValid"/>: it is false when the length the producer recorded no longer matches
    ///         the file, when an incremental update follows the linearized revision, and when the document was repaired.
    ///         "The document is a valid fast web view" is therefore <c>document.Linearization is { IsValid: true }</c>.
    ///     </para>
    ///     <para>
    ///         The value describes the file as it was opened, so it is read once on first access and cached, and it does
    ///         not change when the document is edited or saved in memory. A document created with
    ///         <see cref="Create"/> has no file and is never linearized. The library never writes a linearized file: an
    ///         incremental save of a linearized document gives a file whose linearization is not valid, and a full save
    ///         gives a file that is not linearized. Reading never throws for malformed data, and it is cheap: it parses
    ///         one object near the start of the file.
    ///     </para>
    /// </remarks>
    /// <exception cref="ObjectDisposedException">Thrown when the document has been disposed.</exception>
    public PdfLinearization? Linearization
    {
        get
        {
            ThrowIfDisposed();
            if (!_linearizationRead)
            {
                _linearization = _store is null ? null : PdfLinearization.Read(_store, _revisions);
                _linearizationRead = true;
            }

            return _linearization;
        }
    }
}
