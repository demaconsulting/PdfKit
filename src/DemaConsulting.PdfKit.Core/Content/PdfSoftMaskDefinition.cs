using DemaConsulting.PdfKit.Content;
using DemaConsulting.PdfKit.Objects;

namespace DemaConsulting.PdfKit;

/// <summary>
///     A soft mask for the graphics state: a mask drawn with a content callback that fades what is painted after it,
///     or <see cref="None"/> to clear the mask in effect.
/// </summary>
/// <remarks>
///     <para>
///         <strong>Use case.</strong> Fades, shadows, and masked pictures (the <c>mask</c> element of SVG): set the
///         mask with <see cref="PdfExtGState.SoftMask"/> and <see cref="PdfContentBuilder.SetGraphicsState"/>, then
///         paint; each painted pixel is multiplied by the mask value there (ISO 32000-2 §11.6.5.2). An
///         <see cref="Alpha"/> mask uses the opacity that its group paints, a <see cref="Luminosity"/> mask the
///         luminosity of the colors that its group paints over a backdrop. The mask stays in effect, like any other
///         graphics state parameter, until <see cref="PdfContentBuilder.RestoreState"/> or a state with
///         <see cref="None"/>.
///     </para>
///     <para>
///         <strong>The callback.</strong> The mask group is drawn with a <see cref="PdfContentBuilder"/> that PdfKit
///         passes to the callback. PdfKit guarantees that the callback is called at most once per document unless it
///         throws (the next use calls it again), on the
///         calling thread, when the mask is first used by <see cref="PdfContentBuilder.SetGraphicsState"/> and
///         before anything is written to the content; that the group is a separate content stream with its own
///         resources (it can use paths, text, images, forms, and nested masks); that its coordinate system is the
///         user space in effect when the state is applied (the current transformation matrix of the
///         <c>gs</c> operator); and that PdfKit finishes the builder if the callback did not. A mask that is used in
///         two documents is drawn into each. The caller owns what the callback does: it must not use objects of
///         another document, must not tag content (<see cref="PdfContentBuilder.Tag"/> throws), and must not use the
///         mask it draws (<see cref="InvalidOperationException"/>); an exception of the callback, or a builder it
///         leaves unfinished, propagates from <see cref="PdfContentBuilder.SetGraphicsState"/>, nothing is written to
///         the content, and every object and cache entry that the callback added through its builder (nested patterns
///         and masks that succeeded included) is discarded, so the document is as before the call. Not undone: the
///         object numbers that the failed attempt used (they are not reused, which is harmless), glyphs that the
///         callback showed with a font that was already in the document (they stay in the subset of that font), and
///         objects that the callback added to the document itself.
///     </para>
///     <para>
///         <strong>PDF/A.</strong> Soft masks are allowed in PDF/A-2 and later and forbidden in PDF/A-1, where
///         <see cref="PdfAChecker"/> reports a graphics state soft mask and the transparency group; <see cref="None"/>
///         is allowed everywhere. The colors the group paints are subject to the output intent like any other color.
///     </para>
///     <para>
///         Thread safety: immutable and thread-safe, as long as the callback is.
///     </para>
/// </remarks>
/// <example>
///     Fade a rectangle out to the right with a luminosity mask whose group paints a black-to-white horizontal
///     staircase, then clear the mask:
///     <code language="csharp">
///     using DemaConsulting.PdfKit;
///
///     using var document = PdfDocument.Create();
///     var content = document.AddPage(PdfPageSize.Letter).BeginContent();
///
///     var fade = PdfSoftMaskDefinition.Luminosity(
///         PdfRectangle.FromSize(72, 600, 200, 100),
///         group =>
///         {
///             for (var step = 0; step &lt; 10; step++)
///             {
///                 group.SetFillColor(PdfColor.FromGray(1 - step / 9.0))
///                     .Rectangle(72 + step * 20, 600, 20, 100)
///                     .Fill();
///             }
///         });
///
///     content.SaveState()
///         .SetGraphicsState(new PdfExtGState { SoftMask = fade })
///         .SetFillColor(PdfColor.FromRgb(0, 0.4, 0.8))
///         .Rectangle(72, 600, 200, 100)
///         .Fill()
///         .SetGraphicsState(new PdfExtGState { SoftMask = PdfSoftMaskDefinition.None })
///         .RestoreState();
///     content.Finish();
///     </code>
/// </example>
public sealed class PdfSoftMaskDefinition
{
    /// <summary>
    ///     The <c>/Type</c> value of a soft-mask dictionary.
    /// </summary>
    private static readonly PdfName MaskType = new("Mask");

    /// <summary>
    ///     The key of the mask subtype.
    /// </summary>
    private static readonly PdfName SubtypeKey = new("S");

    /// <summary>
    ///     The key of the transparency group form of the mask.
    /// </summary>
    private static readonly PdfName GroupFormKey = new("G");

    /// <summary>
    ///     The key of the backdrop color of a luminosity mask.
    /// </summary>
    private static readonly PdfName BackdropKey = new("BC");

    /// <summary>
    ///     The value that clears the soft mask.
    /// </summary>
    private static readonly PdfName NoneName = new("None");

    /// <summary>
    ///     The callback that draws the mask group, or <see langword="null"/> for <see cref="None"/>.
    /// </summary>
    private readonly Action<PdfContentBuilder>? _draw;

    /// <summary>
    ///     Initializes a new instance of the <see cref="PdfSoftMaskDefinition"/> class.
    /// </summary>
    /// <param name="subtype">The subtype, or <see langword="null"/> for the clearing mask.</param>
    /// <param name="boundingBox">The bounding box of the group.</param>
    /// <param name="draw">The callback that draws the group, or <see langword="null"/> for the clearing mask.</param>
    /// <param name="options">The options.</param>
    private PdfSoftMaskDefinition(
        PdfSoftMaskSubtype? subtype,
        PdfRectangle boundingBox,
        Action<PdfContentBuilder>? draw,
        PdfSoftMaskOptions options)
    {
        Subtype = subtype;
        BoundingBox = boundingBox;
        _draw = draw;
        Options = options;
    }

    /// <summary>
    ///     Gets the soft mask that clears the mask in effect, written as <c>/SMask /None</c>.
    /// </summary>
    public static PdfSoftMaskDefinition None { get; } = new(null, default, null, PdfSoftMaskOptions.Default);

    /// <summary>
    ///     Gets a value indicating whether this is <see cref="None"/>, which clears the mask in effect.
    /// </summary>
    public bool IsNone => _draw is null;

    /// <summary>
    ///     Gets the kind of the mask, <see cref="PdfSoftMaskSubtype.Alpha"/> or
    ///     <see cref="PdfSoftMaskSubtype.Luminosity"/>; <see langword="null"/> for <see cref="None"/>.
    /// </summary>
    public PdfSoftMaskSubtype? Subtype { get; }

    /// <summary>
    ///     Gets the bounding box of the mask group in the user space that is in effect when the mask is applied: what
    ///     the group paints is clipped to it, and outside it the mask value is that of an empty group (the
    ///     backdrop's luminosity, or fully transparent for an alpha mask). The empty rectangle for
    ///     <see cref="None"/>.
    /// </summary>
    public PdfRectangle BoundingBox { get; }

    /// <summary>
    ///     Gets the options of the mask: the group color space and backdrop of a luminosity mask;
    ///     <see cref="PdfSoftMaskOptions.Default"/> for an alpha mask and for <see cref="None"/>.
    /// </summary>
    public PdfSoftMaskOptions Options { get; }

    /// <summary>
    ///     Creates an alpha mask: the mask value is the opacity that the group paints.
    /// </summary>
    /// <remarks>
    ///     Where the group paints nothing the mask is 0, so only what is painted over the group's shapes shows. The
    ///     callback contract is described in the remarks of the type.
    /// </remarks>
    /// <param name="boundingBox">The bounding box of the mask group, which must not be empty.</param>
    /// <param name="draw">The callback that draws the group; must not be null.</param>
    /// <returns>The mask definition.</returns>
    /// <exception cref="ArgumentNullException">Thrown when <paramref name="draw"/> is null.</exception>
    /// <exception cref="ArgumentException">Thrown when <paramref name="boundingBox"/> is empty.</exception>
    public static PdfSoftMaskDefinition Alpha(PdfRectangle boundingBox, Action<PdfContentBuilder> draw)
    {
        ArgumentNullException.ThrowIfNull(draw);
        RequireArea(boundingBox);
        return new PdfSoftMaskDefinition(PdfSoftMaskSubtype.Alpha, boundingBox, draw, PdfSoftMaskOptions.Default);
    }

    /// <summary>
    ///     Creates a luminosity mask: the mask value is the luminosity of what the group paints over the backdrop.
    /// </summary>
    /// <remarks>
    ///     White (or the lightest color) lets everything through and black masks it, so the default backdrop masks
    ///     everything the group does not paint. The callback contract is described in the remarks of the type.
    /// </remarks>
    /// <param name="boundingBox">The bounding box of the mask group, which must not be empty.</param>
    /// <param name="draw">The callback that draws the group; must not be null.</param>
    /// <param name="options">The group color space and backdrop; <see langword="null"/> for the defaults.</param>
    /// <returns>The mask definition.</returns>
    /// <exception cref="ArgumentNullException">Thrown when <paramref name="draw"/> is null.</exception>
    /// <exception cref="ArgumentException">
    ///     Thrown when <paramref name="boundingBox"/> is empty or the backdrop color is not in the color space of the
    ///     group.
    /// </exception>
    public static PdfSoftMaskDefinition Luminosity(
        PdfRectangle boundingBox,
        Action<PdfContentBuilder> draw,
        PdfSoftMaskOptions? options = null)
    {
        ArgumentNullException.ThrowIfNull(draw);
        RequireArea(boundingBox);
        options ??= PdfSoftMaskOptions.Default;
        if (options.Backdrop is { } backdrop && backdrop.Space != options.ColorSpace)
        {
            throw new ArgumentException(
                $"The backdrop color is {backdrop.Space} but the mask group color space is {options.ColorSpace}.",
                nameof(options));
        }

        return new PdfSoftMaskDefinition(PdfSoftMaskSubtype.Luminosity, boundingBox, draw, options);
    }

    /// <summary>
    ///     Draws the mask group with a builder.
    /// </summary>
    /// <param name="builder">The builder of the group's content stream; must not be null.</param>
    /// <exception cref="InvalidOperationException">Thrown for <see cref="None"/>, which has no group.</exception>
    internal void Draw(PdfContentBuilder builder)
    {
        if (_draw is null)
        {
            throw new InvalidOperationException("The clearing soft mask has no group to draw.");
        }

        _draw(builder);
    }

    /// <summary>
    ///     Builds the transparency group form XObject of the mask from its drawn content.
    /// </summary>
    /// <param name="resources">The resource dictionary of the group, always written (possibly empty).</param>
    /// <param name="content">The content-stream bytes.</param>
    /// <returns>
    ///     The stream <c>&lt;&lt;/Type /XObject /Subtype /Form /BBox … /Resources … /Group &lt;&lt;/S /Transparency …&gt;&gt;&gt;&gt;</c>;
    ///     the group has <c>/CS</c> only for a luminosity mask and is isolated.
    /// </returns>
    internal PdfStream CreateGroupForm(PdfDictionary resources, byte[] content)
    {
        var group = new PdfTransparencyGroup
        {
            ColorSpace = Subtype == PdfSoftMaskSubtype.Luminosity ? Options.ColorSpace : null,
            IsIsolated = true,
        };
        var dictionary = new PdfDictionary
        {
            [PdfNames.Type] = new PdfName("XObject"),
            [PdfNames.Subtype] = new PdfName("Form"),
            [new PdfName("BBox")] = BoundingBox.ToPdfArray(),
            [PdfNames.Resources] = resources,
            [new PdfName("Group")] = group.ToDictionary(),
        };
        return PdfStream.Create(content, null, dictionary);
    }

    /// <summary>
    ///     Builds the value of the <c>/SMask</c> entry of a graphics state parameter dictionary.
    /// </summary>
    /// <param name="group">The reference to the group form added for this mask; null only for <see cref="None"/>.</param>
    /// <returns>
    ///     The name <c>/None</c> for the clearing mask, otherwise the soft-mask dictionary
    ///     <c>&lt;&lt;/Type /Mask /S /Alpha|/Luminosity /G … [/BC …]&gt;&gt;</c>.
    /// </returns>
    /// <exception cref="ArgumentNullException">Thrown when <paramref name="group"/> is null for a mask with a group.</exception>
    internal PdfObject CreateEntry(PdfReference? group)
    {
        if (IsNone)
        {
            return NoneName;
        }

        ArgumentNullException.ThrowIfNull(group);
        var dictionary = new PdfDictionary
        {
            [PdfNames.Type] = MaskType,
            [SubtypeKey] = new PdfName(Subtype == PdfSoftMaskSubtype.Alpha ? "Alpha" : "Luminosity"),
            [GroupFormKey] = group,
        };

        // The backdrop applies to luminosity masks only; black is the default and is left out
        if (Subtype == PdfSoftMaskSubtype.Luminosity && Options.Backdrop is { } backdrop)
        {
            dictionary[BackdropKey] = new PdfArray(backdrop.Components.Select(value => (PdfObject)new PdfReal(value)));
        }

        return dictionary;
    }

    /// <summary>
    ///     Throws when a bounding box has no area.
    /// </summary>
    /// <param name="boundingBox">The bounding box.</param>
    /// <exception cref="ArgumentException">Thrown when the width or the height is zero.</exception>
    private static void RequireArea(PdfRectangle boundingBox)
    {
        if (boundingBox.Width <= 0 || boundingBox.Height <= 0)
        {
            throw new ArgumentException("The bounding box of a soft mask must not be empty.", nameof(boundingBox));
        }
    }
}
