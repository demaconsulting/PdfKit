namespace DemaConsulting.PdfKit;

/// <summary>
///     The form member of <see cref="PdfDocument"/>: the snapshot of the document's interactive form that field
///     reading and extraction consult.
/// </summary>
public sealed partial class PdfDocument
{
    /// <summary>
    ///     The form snapshot, read on first access; not present when the document has none.
    /// </summary>
    private PdfForm? _form;

    /// <summary>
    ///     Whether <see cref="_form"/> has been read.
    /// </summary>
    private bool _formRead;

    /// <summary>
    ///     Gets the interactive form (AcroForm) of the document. It is never null: when the catalog has no
    ///     <c>/AcroForm</c> dictionary the form is not present (<see cref="PdfForm.IsPresent"/> is false) and has no
    ///     fields.
    /// </summary>
    /// <remarks>
    ///     <para>
    ///         Read on first access and cached: the snapshot does not follow later edits of the catalog. It lists the
    ///         fields, their values, and their widgets (see <see cref="PdfForm"/>), so a document without a form costs
    ///         nothing.
    ///     </para>
    ///     <para>
    ///         Reading never throws for malformed data; a catalog that cannot be loaded reads as no form. The defects
    ///         found are in <see cref="PdfForm.Issues"/>.
    ///     </para>
    /// </remarks>
    /// <exception cref="ObjectDisposedException">Thrown when the document has been disposed.</exception>
    public PdfForm Form
    {
        get
        {
            ThrowIfDisposed();
            if (!_formRead)
            {
                try
                {
                    _form = PdfForm.Read(Catalog, this);
                }
                catch (PdfException)
                {
                    // A catalog that cannot be loaded has no usable form
                    _form = PdfForm.CreateAbsent(this);
                }

                _formRead = true;
            }

            return _form!;
        }
    }
}
