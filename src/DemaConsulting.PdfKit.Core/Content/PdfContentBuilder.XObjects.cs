using DemaConsulting.PdfKit.Content;
using DemaConsulting.PdfKit.Objects;

namespace DemaConsulting.PdfKit;

/// <summary>
///     The image and form XObject members of <see cref="PdfContentBuilder"/>.
/// </summary>
public sealed partial class PdfContentBuilder
{
    /// <summary>
    ///     Draws an image into the unit square of the current coordinate system (<c>Do</c>).
    /// </summary>
    /// <remarks>
    ///     An image occupies the square from (0, 0) to (1, 1) in user space, so the transformation in effect decides
    ///     its position and size; <see cref="DrawImage(PdfImage, double, double, double, double)"/> sets it for you.
    ///     The image XObject (with its soft mask) is added to the document once and named in the target's
    ///     <c>/XObject</c> resources (<c>/Im1</c>, <c>/Im2</c>, …). Allowed at page level only.
    /// </remarks>
    /// <param name="image">The image; must not be null.</param>
    /// <returns>This builder.</returns>
    /// <exception cref="ArgumentNullException">Thrown when <paramref name="image"/> is null.</exception>
    /// <exception cref="InvalidOperationException">Thrown when not at page level or after <see cref="Finish"/>.</exception>
    /// <exception cref="ObjectDisposedException">Thrown when the document has been disposed.</exception>
    public PdfContentBuilder DrawImage(PdfImage image)
    {
        ArgumentNullException.ThrowIfNull(image);
        RequirePageLevel("Do");
        NoteDrawing();
        var name = RegisterImage(image);
        _writer.Name(name);
        _writer.Operator("Do");
        return this;
    }

    /// <summary>
    ///     Draws an image into a rectangle (<c>q width 0 0 height x y cm /Im1 Do Q</c>).
    /// </summary>
    /// <remarks>
    ///     The image is stretched to the rectangle; to keep its aspect ratio, compute the width and height from
    ///     <see cref="PdfImage.Width"/> and <see cref="PdfImage.Height"/>. A negative width or height mirrors it.
    /// </remarks>
    /// <param name="image">The image; must not be null.</param>
    /// <param name="x">The x coordinate of the lower-left corner; must be finite.</param>
    /// <param name="y">The y coordinate of the lower-left corner; must be finite.</param>
    /// <param name="width">The width; must be finite.</param>
    /// <param name="height">The height; must be finite.</param>
    /// <returns>This builder.</returns>
    /// <exception cref="ArgumentNullException">Thrown when <paramref name="image"/> is null.</exception>
    /// <exception cref="ArgumentOutOfRangeException">Thrown when a value is not finite.</exception>
    /// <exception cref="InvalidOperationException">Thrown when not at page level or after <see cref="Finish"/>.</exception>
    /// <exception cref="ObjectDisposedException">Thrown when the document has been disposed.</exception>
    public PdfContentBuilder DrawImage(PdfImage image, double x, double y, double width, double height)
    {
        ArgumentNullException.ThrowIfNull(image);
        RequireFinite(x);
        RequireFinite(y);
        RequireFinite(width);
        RequireFinite(height);
        RequirePageLevel("Do");
        NoteDrawing();
        var name = RegisterImage(image);
        return WritePlaced(name, new PdfMatrix(width, 0, 0, height, x, y));
    }

    /// <summary>
    ///     Draws a finished form XObject in the current coordinate system (<c>Do</c>).
    /// </summary>
    /// <remarks>
    ///     The form's own matrix maps its bounding box into the current coordinate system. The form is named in the
    ///     target's <c>/XObject</c> resources (<c>/Fm1</c>, <c>/Fm2</c>, …). Allowed at page level only.
    /// </remarks>
    /// <param name="form">The form; must not be null, finished, and created by the same document.</param>
    /// <returns>This builder.</returns>
    /// <exception cref="ArgumentNullException">Thrown when <paramref name="form"/> is null.</exception>
    /// <exception cref="ArgumentException">Thrown when the form belongs to another document.</exception>
    /// <exception cref="InvalidOperationException">
    ///     Thrown when the form is not finished (including a form drawing itself), when not at page level, or after
    ///     <see cref="Finish"/>.
    /// </exception>
    public PdfContentBuilder DrawForm(PdfFormXObject form)
    {
        ArgumentNullException.ThrowIfNull(form);
        RequirePageLevel("Do");
        var reference = CheckForm(form);

        // A form that carries tagged content is its own tag, so it is not untagged drawing; the guard runs before
        // the form is named in the resources, so a refused drawing changes nothing
        if (!NoteFormDrawn(form))
        {
            NoteDrawing();
        }

        var name = RegisterForm(reference);
        _writer.Name(name);
        _writer.Operator("Do");
        return this;
    }

    /// <summary>
    ///     Draws a finished form XObject with its origin moved to a point (<c>q 1 0 0 1 x y cm /Fm1 Do Q</c>).
    /// </summary>
    /// <param name="form">The form; must not be null, finished, and created by the same document.</param>
    /// <param name="x">The horizontal offset; must be finite.</param>
    /// <param name="y">The vertical offset; must be finite.</param>
    /// <returns>This builder.</returns>
    /// <exception cref="ArgumentNullException">Thrown when <paramref name="form"/> is null.</exception>
    /// <exception cref="ArgumentOutOfRangeException">Thrown when an offset is not finite.</exception>
    /// <exception cref="ArgumentException">Thrown when the form belongs to another document.</exception>
    /// <exception cref="InvalidOperationException">
    ///     Thrown when the form is not finished, when not at page level, or after <see cref="Finish"/>.
    /// </exception>
    public PdfContentBuilder DrawForm(PdfFormXObject form, double x, double y)
    {
        ArgumentNullException.ThrowIfNull(form);
        RequireFinite(x);
        RequireFinite(y);
        RequirePageLevel("Do");
        var reference = CheckForm(form);

        // A form that carries tagged content is its own tag, so it is not untagged drawing; the guard runs before
        // the form is named in the resources, so a refused drawing changes nothing
        if (!NoteFormDrawn(form))
        {
            NoteDrawing();
        }

        var name = RegisterForm(reference);
        return WritePlaced(name, PdfMatrix.Translation(x, y));
    }

    /// <summary>
    ///     Registers an image in the document and the target.
    /// </summary>
    /// <param name="image">The image.</param>
    /// <returns>The image's resource name.</returns>
    /// <exception cref="ObjectDisposedException">Thrown when the document has been disposed.</exception>
    private PdfName RegisterImage(PdfImage image) =>
        _target.GetResources().GetName(ResourceRegistry.XObjectCategory, "Im", _target.ResourceCache.GetImage(image));

    /// <summary>
    ///     Checks that a form can be drawn here, without changing anything.
    /// </summary>
    /// <param name="form">The form.</param>
    /// <returns>The form's reference.</returns>
    /// <exception cref="ArgumentException">Thrown when the form belongs to another document.</exception>
    /// <exception cref="InvalidOperationException">Thrown when the form is not finished.</exception>
    private PdfReference CheckForm(PdfFormXObject form)
    {
        // A form is an object of the document that created it, and exists only once it is finished
        if (!ReferenceEquals(form.ResourceCache, _target.ResourceCache))
        {
            throw new ArgumentException("The form XObject belongs to another document.", nameof(form));
        }

        return form.Reference
            ?? throw new InvalidOperationException("The form XObject must be finished before it is drawn.");
    }

    /// <summary>
    ///     Registers a checked form in the target.
    /// </summary>
    /// <param name="reference">The form's reference, from <see cref="CheckForm"/>.</param>
    /// <returns>The form's resource name.</returns>
    private PdfName RegisterForm(PdfReference reference) =>
        _target.GetResources().GetName(ResourceRegistry.XObjectCategory, "Fm", reference);

    /// <summary>
    ///     Writes <c>q matrix cm /name Do Q</c>, which draws an XObject under a transformation without changing the
    ///     graphics state that follows.
    /// </summary>
    /// <param name="name">The XObject's resource name.</param>
    /// <param name="matrix">The transformation.</param>
    /// <returns>This builder.</returns>
    private PdfContentBuilder WritePlaced(PdfName name, PdfMatrix matrix)
    {
        _writer.Operator("q");
        _writer.Matrix(matrix);
        _writer.Operator("cm");
        _writer.Name(name);
        _writer.Operator("Do");
        _writer.Operator("Q");
        return this;
    }
}
