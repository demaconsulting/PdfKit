using DemaConsulting.PdfKit.Content;
using DemaConsulting.PdfKit.Objects;

namespace DemaConsulting.PdfKit;

/// <summary>
///     A form XObject: a self-contained piece of content, drawn once with a <see cref="PdfContentBuilder"/> and then
///     painted on any number of pages or other forms of its document.
/// </summary>
/// <remarks>
///     <para>
///         A form XObject (ISO 32000-2 §8.10) is created by <see cref="PdfDocument.CreateFormXObject"/> with its
///         bounding box, optional matrix, and optional transparency group. Draw its content with
///         <see cref="BeginContent"/>; <see cref="PdfContentBuilder.Finish"/> adds the form to the document as a
///         stream object with <c>/Type /XObject /Subtype /Form</c>, <c>/BBox</c>, <c>/Matrix</c> (when not the
///         identity), <c>/Resources</c>, and <c>/Group</c> (when set). Afterwards <see cref="Reference"/> refers to
///         it and <see cref="PdfContentBuilder.DrawForm(PdfFormXObject)"/> paints it. Repeated content such as a
///         letterhead, a logo, or a watermark is stored once however often it is painted.
///     </para>
///     <para>
///         A form belongs to the document that created it and can only be painted in that document. It must be
///         finished before it is painted, so a form cannot paint itself. Not thread-safe, like its document.
///     </para>
/// </remarks>
public sealed class PdfFormXObject
{
    /// <summary>
    ///     The <c>/Type</c> value of an XObject.
    /// </summary>
    private static readonly PdfName XObjectType = new("XObject");

    /// <summary>
    ///     The <c>/Subtype</c> value of a form XObject.
    /// </summary>
    private static readonly PdfName FormSubtype = new("Form");

    /// <summary>
    ///     A value indicating whether <see cref="BeginContent"/> has been called.
    /// </summary>
    private bool _begun;

    /// <summary>
    ///     Initializes a new instance of the <see cref="PdfFormXObject"/> class.
    /// </summary>
    /// <param name="resourceCache">The resource cache of the document that owns the form; must not be null.</param>
    /// <param name="boundingBox">The bounding box in form space.</param>
    /// <param name="matrix">The form matrix.</param>
    /// <param name="group">The transparency group, or <see langword="null"/> for none.</param>
    /// <exception cref="ArgumentNullException">Thrown when <paramref name="resourceCache"/> is null.</exception>
    internal PdfFormXObject(
        DocumentResourceCache resourceCache,
        PdfRectangle boundingBox,
        PdfMatrix matrix,
        PdfTransparencyGroup? group)
    {
        ArgumentNullException.ThrowIfNull(resourceCache);
        ResourceCache = resourceCache;
        BoundingBox = boundingBox;
        Matrix = matrix;
        Group = group;
    }

    /// <summary>
    ///     Gets the bounding box in form space: the content is clipped to it.
    /// </summary>
    public PdfRectangle BoundingBox { get; }

    /// <summary>
    ///     Gets the form matrix, which maps form space into the coordinate system the form is painted in.
    /// </summary>
    public PdfMatrix Matrix { get; }

    /// <summary>
    ///     Gets the transparency group attributes, or <see langword="null"/> when the form is not a group.
    /// </summary>
    public PdfTransparencyGroup? Group { get; }

    /// <summary>
    ///     Gets a value indicating whether the form's content has been finished and the form added to the document.
    /// </summary>
    public bool IsFinished => Reference is not null;

    /// <summary>
    ///     Gets the reference to the form XObject in the document once it is finished; otherwise
    ///     <see langword="null"/>.
    /// </summary>
    public PdfReference? Reference { get; private set; }

    /// <summary>
    ///     Gets the resource cache of the document that owns the form, which also identifies that document.
    /// </summary>
    internal DocumentResourceCache ResourceCache { get; }

    /// <summary>
    ///     Begins drawing the form's content.
    /// </summary>
    /// <remarks>
    ///     The builder registers the form's fonts, images, nested forms, and graphics states in the form's own
    ///     <c>/Resources</c>. Calling <see cref="PdfContentBuilder.Finish"/> on it adds the form to the document. The
    ///     content of a form is drawn once.
    /// </remarks>
    /// <returns>A new builder for the form's content.</returns>
    /// <exception cref="InvalidOperationException">Thrown when the content has already been begun.</exception>
    public PdfContentBuilder BeginContent()
    {
        if (_begun)
        {
            throw new InvalidOperationException("The content of a form XObject can be begun only once.");
        }

        _begun = true;
        return new PdfContentBuilder(new FormContentTarget(this));
    }

    /// <summary>
    ///     Adds the form XObject stream to the document.
    /// </summary>
    /// <param name="resources">The form's resource dictionary.</param>
    /// <param name="content">The content-stream bytes.</param>
    /// <exception cref="ObjectDisposedException">Thrown when the document has been disposed.</exception>
    private void Store(PdfDictionary resources, byte[] content)
    {
        // The form dictionary: the identity matrix and an absent group are left out, as readers assume them
        var dictionary = new PdfDictionary
        {
            [PdfNames.Type] = XObjectType,
            [PdfNames.Subtype] = FormSubtype,
            [new PdfName("BBox")] = BoundingBox.ToPdfArray(),
        };
        if (Matrix != PdfMatrix.Identity)
        {
            dictionary[new PdfName("Matrix")] = new PdfArray(
            [
                new PdfReal(Matrix.A), new PdfReal(Matrix.B), new PdfReal(Matrix.C),
                new PdfReal(Matrix.D), new PdfReal(Matrix.E), new PdfReal(Matrix.F),
            ]);
        }

        dictionary[PdfNames.Resources] = resources;
        if (Group is not null)
        {
            dictionary[new PdfName("Group")] = Group.ToDictionary();
        }

        // Unfiltered content; a save compresses it
        Reference = ResourceCache.AddObject(PdfStream.Create(content, null, dictionary));
    }

    /// <summary>
    ///     The content target of a form: its own resource dictionary, and the form stream added on finish.
    /// </summary>
    /// <param name="form">The form.</param>
    private sealed class FormContentTarget(PdfFormXObject form) : IContentTarget
    {
        /// <summary>
        ///     The form's resource dictionary.
        /// </summary>
        private readonly PdfDictionary _resources = [];

        /// <summary>
        ///     The registry of the form's resources, created on first use.
        /// </summary>
        private ResourceRegistry? _registry;

        /// <inheritdoc />
        public DocumentResourceCache ResourceCache => form.ResourceCache;

        /// <inheritdoc />
        public object Owner => form;

        /// <inheritdoc />
        public ResourceRegistry GetResources() =>
            _registry ??= new ResourceRegistry(_resources, form.ResourceCache.Resolver);

        /// <inheritdoc />
        public void WriteContent(byte[] content) => form.Store(_resources, content);
    }
}
