using DemaConsulting.PdfKit.Content;
using DemaConsulting.PdfKit.Objects;

namespace DemaConsulting.PdfKit;

/// <summary>
///     The shading and pattern members of <see cref="PdfContentBuilder"/>: gradients painted over the clipping path,
///     and gradients and tiling patterns used as a fill or stroke color.
/// </summary>
public sealed partial class PdfContentBuilder
{
    /// <summary>
    ///     The name of the pattern color space.
    /// </summary>
    private static readonly PdfName PatternColorSpace = new("Pattern");

    /// <summary>
    ///     Paints a gradient over the current clipping path (<c>sh</c>).
    /// </summary>
    /// <remarks>
    ///     <para>
    ///         The shading fills everything inside the clipping path, in the coordinate system in effect now (the
    ///         shading's coordinates are user space, so <see cref="Transform(PdfMatrix)"/> moves and scales the
    ///         gradient with the content). Clip first, for example with
    ///         <c>SaveState().Rectangle(...).Clip().EndPath().PaintShading(shading).RestoreState()</c>; without a
    ///         clip the gradient fills the whole page (or form), and an end that the shading does not extend leaves
    ///         that area unpainted.
    ///     </para>
    ///     <para>
    ///         A shading with stop opacity (<see cref="PdfShading.HasTransparency"/>) is written as
    ///         <c>q /GS1 gs /Sh1 sh Q</c>, where the graphics state holds a luminosity soft mask derived from the
    ///         opacities; the mask replaces any soft mask in effect while the gradient paints, and the state is
    ///         restored afterwards. An opaque shading is just <c>/Sh1 sh</c>. The shading is added to the document once
    ///         and named in the target's <c>/Shading</c> resources (<c>/Sh1</c>, <c>/Sh2</c>, …). The painting counts as
    ///         drawing for the tagging checks, like a path: put it inside an artifact or a tag in a tagged document.
    ///         Allowed at page level only.
    ///     </para>
    /// </remarks>
    /// <param name="shading">The shading; must not be null.</param>
    /// <returns>This builder.</returns>
    /// <exception cref="ArgumentNullException">Thrown when <paramref name="shading"/> is null.</exception>
    /// <exception cref="InvalidOperationException">
    ///     Thrown when not at page level, after <see cref="Finish"/>, or when the shading's own soft mask cannot be
    ///     drawn.
    /// </exception>
    /// <exception cref="ObjectDisposedException">Thrown when the document has been disposed.</exception>
    public PdfContentBuilder PaintShading(PdfShading shading)
    {
        ArgumentNullException.ThrowIfNull(shading);
        RequirePageLevel("sh");
        NoteDrawing();

        // Add everything the document needs first, so a failure writes nothing to the content
        var cache = _target.ResourceCache;
        var maskState = shading.AlphaMask is { } mask
            ? cache.GetGraphicsState(new PdfExtGState { SoftMask = mask })
            : null;
        var shadingReference = cache.GetShading(shading);
        var resources = _target.GetResources();
        var shadingName = resources.GetName(ResourceRegistry.ShadingCategory, "Sh", shadingReference);
        if (maskState is null)
        {
            _writer.Name(shadingName);
            _writer.Operator("sh");
            return this;
        }

        var stateName = resources.GetName(ResourceRegistry.ExtGStateCategory, "GS", maskState);
        _writer.Operator("q");
        _writer.Name(stateName);
        _writer.Operator("gs");
        _writer.Name(shadingName);
        _writer.Operator("sh");
        _writer.Operator("Q");
        return this;
    }

    /// <summary>
    ///     Sets a gradient as the color for filling shapes and text (<c>/Pattern cs /P1 scn</c>).
    /// </summary>
    /// <remarks>
    ///     <para>
    ///         The gradient is a shading pattern: it is the fill color until the next color is set, and every shape or
    ///         text filled meanwhile shows the part of the gradient under it. <strong>The coordinates of a pattern are
    ///         in the default coordinate system of the page or form, not in the user space in effect</strong>, so
    ///         <see cref="Transform(PdfMatrix)"/> does not move the gradient; <paramref name="matrix"/> maps the
    ///         shading's coordinates into that default system (pass the accumulated transformation of an SVG element
    ///         to place a gradient in <c>userSpaceOnUse</c> or <c>objectBoundingBox</c> units). Use
    ///         <see cref="PaintShading(PdfShading)"/> inside a clip when the gradient should follow
    ///         <see cref="Transform(PdfMatrix)"/>.
    ///     </para>
    ///     <para>
    ///         A shading with stop opacity cannot be a color, because the soft mask that carries the opacity would
    ///         also mask every later object and is in another coordinate system; paint it with
    ///         <see cref="PaintShading(PdfShading)"/> inside a clip. The shading and the pattern are added to the
    ///         document once per shading and matrix and named in the target's <c>/Pattern</c> resources
    ///         (<c>/P1</c>, <c>/P2</c>, …). Allowed at page level and in a text object.
    ///     </para>
    /// </remarks>
    /// <param name="shading">The shading; must not be null and must not have stop opacity.</param>
    /// <param name="matrix">
    ///     The matrix from the shading's coordinates to the default coordinate system of the page or form;
    ///     <see langword="null"/> for the identity.
    /// </param>
    /// <returns>This builder.</returns>
    /// <exception cref="ArgumentNullException">Thrown when <paramref name="shading"/> is null.</exception>
    /// <exception cref="ArgumentException">
    ///     Thrown when <paramref name="shading"/> has stop opacity (<see cref="PdfShading.HasTransparency"/>).
    /// </exception>
    /// <exception cref="InvalidOperationException">Thrown in a path, after a clip, or after <see cref="Finish"/>.</exception>
    /// <exception cref="ObjectDisposedException">Thrown when the document has been disposed.</exception>
    public PdfContentBuilder SetFillShading(PdfShading shading, PdfMatrix? matrix = null) =>
        WriteShadingColor(shading, matrix, false);

    /// <summary>
    ///     Sets a gradient as the color for stroking lines and outlines (<c>/Pattern CS /P1 SCN</c>).
    /// </summary>
    /// <remarks>
    ///     The same as <see cref="SetFillShading(PdfShading, PdfMatrix?)"/> for the stroke color, including the
    ///     coordinate system of the gradient (the default coordinate system of the page or form, mapped by
    ///     <paramref name="matrix"/>) and the refusal of stop opacity.
    /// </remarks>
    /// <param name="shading">The shading; must not be null and must not have stop opacity.</param>
    /// <param name="matrix">
    ///     The matrix from the shading's coordinates to the default coordinate system of the page or form;
    ///     <see langword="null"/> for the identity.
    /// </param>
    /// <returns>This builder.</returns>
    /// <exception cref="ArgumentNullException">Thrown when <paramref name="shading"/> is null.</exception>
    /// <exception cref="ArgumentException">
    ///     Thrown when <paramref name="shading"/> has stop opacity (<see cref="PdfShading.HasTransparency"/>).
    /// </exception>
    /// <exception cref="InvalidOperationException">Thrown in a path, after a clip, or after <see cref="Finish"/>.</exception>
    /// <exception cref="ObjectDisposedException">Thrown when the document has been disposed.</exception>
    public PdfContentBuilder SetStrokeShading(PdfShading shading, PdfMatrix? matrix = null) =>
        WriteShadingColor(shading, matrix, true);

    /// <summary>
    ///     Writes the pattern color space and color operators that select a shading pattern.
    /// </summary>
    /// <param name="shading">The shading.</param>
    /// <param name="matrix">The pattern matrix, or <see langword="null"/> for the identity.</param>
    /// <param name="stroke">Whether the stroke color is set (uppercase operators).</param>
    /// <returns>This builder.</returns>
    /// <exception cref="ArgumentNullException">Thrown when <paramref name="shading"/> is null.</exception>
    /// <exception cref="ArgumentException">Thrown when the shading has stop opacity.</exception>
    /// <exception cref="InvalidOperationException">Thrown in a path, after a clip, or after <see cref="Finish"/>.</exception>
    private PdfContentBuilder WriteShadingColor(PdfShading shading, PdfMatrix? matrix, bool stroke)
    {
        ArgumentNullException.ThrowIfNull(shading);
        if (shading.HasTransparency)
        {
            throw new ArgumentException(
                "A shading with stop opacity cannot be a fill or stroke color; paint it with PaintShading inside a clip.",
                nameof(shading));
        }

        RequirePageOrText(stroke ? "SCN" : "scn");
        var reference = _target.ResourceCache.GetShadingPattern(shading, matrix ?? PdfMatrix.Identity);
        return WritePatternColor(reference, stroke);
    }

    /// <summary>
    ///     Sets a tiling pattern as the color for filling shapes and text (<c>/Pattern cs /P1 scn</c>).
    /// </summary>
    /// <remarks>
    ///     <para>
    ///         The pattern is the fill color until the next color is set, and every shape or text filled meanwhile is
    ///         covered with copies of the pattern's cell. The first use draws the cell with the pattern's callback
    ///         (once per document; see <see cref="PdfTilingPattern"/> for the contract) and adds the pattern to the
    ///         document. <strong>The coordinates of a pattern are in the default coordinate system of the page or
    ///         form, not in the user space in effect</strong>, so <see cref="Transform(PdfMatrix)"/> does not move or
    ///         scale the tiles; <paramref name="matrix"/> maps the pattern's coordinates into that default system,
    ///         after the <see cref="PdfTilingPattern.Matrix"/> of the pattern itself (pass the accumulated
    ///         transformation of an SVG element to place a <c>pattern</c> in <c>userSpaceOnUse</c> units).
    ///     </para>
    ///     <para>
    ///         The pattern is added to the document once per pattern and matrix and named in the target's
    ///         <c>/Pattern</c> resources (<c>/P1</c>, <c>/P2</c>, …). Allowed at page level and in a text object.
    ///     </para>
    /// </remarks>
    /// <param name="pattern">The pattern; must not be null.</param>
    /// <param name="matrix">
    ///     The matrix from the pattern's coordinates to the default coordinate system of the page or form;
    ///     <see langword="null"/> for the identity.
    /// </param>
    /// <returns>This builder.</returns>
    /// <exception cref="ArgumentNullException">Thrown when <paramref name="pattern"/> is null.</exception>
    /// <exception cref="InvalidOperationException">
    ///     Thrown in a path, after a clip, or after <see cref="Finish"/>, when the pattern's cell cannot be drawn
    ///     (its callback uses the pattern itself or leaves a builder that cannot be finished), or whatever the callback
    ///     throws.
    /// </exception>
    /// <exception cref="ObjectDisposedException">Thrown when the document has been disposed.</exception>
    public PdfContentBuilder SetFillPattern(PdfTilingPattern pattern, PdfMatrix? matrix = null) =>
        WriteTilingColor(pattern, matrix, false);

    /// <summary>
    ///     Sets a tiling pattern as the color for stroking lines and outlines (<c>/Pattern CS /P1 SCN</c>).
    /// </summary>
    /// <remarks>
    ///     The same as <see cref="SetFillPattern(PdfTilingPattern, PdfMatrix?)"/> for the stroke color, including the
    ///     coordinate system of the pattern (the default coordinate system of the page or form, mapped by
    ///     <paramref name="matrix"/>).
    /// </remarks>
    /// <param name="pattern">The pattern; must not be null.</param>
    /// <param name="matrix">
    ///     The matrix from the pattern's coordinates to the default coordinate system of the page or form;
    ///     <see langword="null"/> for the identity.
    /// </param>
    /// <returns>This builder.</returns>
    /// <exception cref="ArgumentNullException">Thrown when <paramref name="pattern"/> is null.</exception>
    /// <exception cref="InvalidOperationException">
    ///     Thrown in a path, after a clip, or after <see cref="Finish"/>, when the pattern's cell cannot be drawn
    ///     (its callback uses the pattern itself or leaves a builder that cannot be finished), or whatever the callback
    ///     throws.
    /// </exception>
    /// <exception cref="ObjectDisposedException">Thrown when the document has been disposed.</exception>
    public PdfContentBuilder SetStrokePattern(PdfTilingPattern pattern, PdfMatrix? matrix = null) =>
        WriteTilingColor(pattern, matrix, true);

    /// <summary>
    ///     Writes the pattern color space and color operators that select a tiling pattern.
    /// </summary>
    /// <param name="pattern">The pattern.</param>
    /// <param name="matrix">The pattern matrix, or <see langword="null"/> for the identity.</param>
    /// <param name="stroke">Whether the stroke color is set (uppercase operators).</param>
    /// <returns>This builder.</returns>
    /// <exception cref="ArgumentNullException">Thrown when <paramref name="pattern"/> is null.</exception>
    /// <exception cref="InvalidOperationException">Thrown in a path, after a clip, or after <see cref="Finish"/>.</exception>
    private PdfContentBuilder WriteTilingColor(PdfTilingPattern pattern, PdfMatrix? matrix, bool stroke)
    {
        ArgumentNullException.ThrowIfNull(pattern);
        RequirePageOrText(stroke ? "SCN" : "scn");
        var reference = _target.ResourceCache.GetTilingPattern(pattern, matrix ?? PdfMatrix.Identity);
        return WritePatternColor(reference, stroke);
    }

    /// <summary>
    ///     Writes the pattern color space and color operators for a pattern object of the document.
    /// </summary>
    /// <param name="reference">The pattern object.</param>
    /// <param name="stroke">Whether the stroke color is set (uppercase operators).</param>
    /// <returns>This builder.</returns>
    private PdfContentBuilder WritePatternColor(PdfReference reference, bool stroke)
    {
        var name = _target.GetResources().GetName(ResourceRegistry.PatternCategory, "P", reference);
        _writer.Name(PatternColorSpace);
        _writer.Operator(stroke ? "CS" : "cs");
        _writer.Name(name);
        _writer.Operator(stroke ? "SCN" : "scn");
        return this;
    }
}
