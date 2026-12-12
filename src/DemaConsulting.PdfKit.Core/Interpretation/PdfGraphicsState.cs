using DemaConsulting.PdfKit.Objects;

namespace DemaConsulting.PdfKit;

/// <summary>
///     The device-independent graphics state in effect for an operation of content interpretation (ISO 32000-2
///     §8.4): transformation, line style, colors, text state, and the transparency and overprint parameters.
/// </summary>
/// <remarks>
///     <para>
///         Every event a <see cref="PdfContentDevice"/> receives carries the state in effect, so a device needs no
///         state tracking of its own: a text extractor reads the font, size, and fill color of each glyph, a renderer
///         the line width and dash pattern of each stroke. The interpreter changes the state with the graphics state,
///         color, and text state operators and with <c>gs</c>; <c>q</c> and <c>Q</c> save and restore it.
///     </para>
///     <para>
///         The state is an immutable record: each change creates a new instance (copy on write) and unchanged states
///         are shared, so a device may keep the instance it received. The text matrices are not part of the state
///         (ISO 32000-2 §9.4.2); events that need them carry them. The clipping path is not tracked: clipping is
///         reported as events instead.
///     </para>
/// </remarks>
public sealed record PdfGraphicsState
{
    /// <summary>
    ///     Gets the initial state of every content run (ISO 32000-2 Tables 51 and 52): identity transformation, line
    ///     width 1, butt caps, miter joins, miter limit 10, solid lines, DeviceGray black, no font, horizontal scaling
    ///     100 %, and opaque, normal blending.
    /// </summary>
    public static PdfGraphicsState Initial { get; } = new();

    /// <summary>
    ///     Gets the current transformation matrix (CTM), which maps user space to page space (the space the run's
    ///     initial transformation maps into; for a page run with the identity, the page's default user space).
    /// </summary>
    public PdfMatrix Transform { get; init; } = PdfMatrix.Identity;

    /// <summary>
    ///     Gets the line width in user space units (<c>w</c>, <c>/LW</c>).
    /// </summary>
    public double LineWidth { get; init; } = 1.0;

    /// <summary>
    ///     Gets the line cap style (<c>J</c>, <c>/LC</c>).
    /// </summary>
    public PdfLineCap LineCap { get; init; } = PdfLineCap.Butt;

    /// <summary>
    ///     Gets the line join style (<c>j</c>, <c>/LJ</c>).
    /// </summary>
    public PdfLineJoin LineJoin { get; init; } = PdfLineJoin.Miter;

    /// <summary>
    ///     Gets the miter limit (<c>M</c>, <c>/ML</c>).
    /// </summary>
    public double MiterLimit { get; init; } = 10.0;

    /// <summary>
    ///     Gets the dash pattern (<c>d</c>, <c>/D</c>).
    /// </summary>
    public PdfDashPattern Dash { get; init; } = PdfDashPattern.Solid;

    /// <summary>
    ///     Gets the rendering intent name (<c>ri</c>, <c>/RI</c>); <c>/RelativeColorimetric</c> initially.
    /// </summary>
    public PdfName RenderingIntent { get; init; } = new("RelativeColorimetric");

    /// <summary>
    ///     Gets the flatness tolerance (<c>i</c>, <c>/FL</c>).
    /// </summary>
    public double Flatness { get; init; } = 1.0;

    /// <summary>
    ///     Gets the color for filling, and for text in fill rendering modes.
    /// </summary>
    public PdfColorState FillColor { get; init; } = PdfColorState.Initial;

    /// <summary>
    ///     Gets the color for stroking.
    /// </summary>
    public PdfColorState StrokeColor { get; init; } = PdfColorState.Initial;

    /// <summary>
    ///     Gets the character spacing in unscaled text space units (<c>Tc</c>).
    /// </summary>
    public double CharacterSpacing { get; init; }

    /// <summary>
    ///     Gets the word spacing in unscaled text space units (<c>Tw</c>), added after each single-byte code 32.
    /// </summary>
    public double WordSpacing { get; init; }

    /// <summary>
    ///     Gets the horizontal scaling in percent (<c>Tz</c>); 100 is normal width.
    /// </summary>
    public double HorizontalScaling { get; init; } = 100.0;

    /// <summary>
    ///     Gets the leading in unscaled text space units (<c>TL</c>), the distance <c>T*</c> moves down.
    /// </summary>
    public double Leading { get; init; }

    /// <summary>
    ///     Gets the current font (<c>Tf</c>, <c>/Font</c>), or null before one is set.
    /// </summary>
    public PdfDocumentFont? Font { get; init; }

    /// <summary>
    ///     Gets the font size (<c>Tf</c>, <c>/Font</c>), which scales text space; 0 before one is set.
    /// </summary>
    public double FontSize { get; init; }

    /// <summary>
    ///     Gets the resource name <c>Tf</c> selected the font with; null before <c>Tf</c> and after a <c>/Font</c>
    ///     entry of a graphics state parameter dictionary.
    /// </summary>
    public PdfName? FontResourceName { get; init; }

    /// <summary>
    ///     Gets the text rendering mode (<c>Tr</c>).
    /// </summary>
    public PdfTextRenderingMode TextRenderingMode { get; init; } = PdfTextRenderingMode.Fill;

    /// <summary>
    ///     Gets the text rise in unscaled text space units (<c>Ts</c>), which moves the baseline up.
    /// </summary>
    public double TextRise { get; init; }

    /// <summary>
    ///     Gets the constant alpha for stroking (<c>/CA</c>); 1 is opaque.
    /// </summary>
    public double StrokeAlpha { get; init; } = 1.0;

    /// <summary>
    ///     Gets the constant alpha for filling (<c>/ca</c>); 1 is opaque.
    /// </summary>
    public double FillAlpha { get; init; } = 1.0;

    /// <summary>
    ///     Gets the blend mode (<c>/BM</c>): a name such as <c>/Multiply</c>, or an array of names; <c>/Normal</c>
    ///     initially.
    /// </summary>
    public PdfObject BlendMode { get; init; } = new PdfName("Normal");

    /// <summary>
    ///     Gets the soft mask (<c>/SMask</c>): its dictionary as the parameter dictionary gives it, or null for
    ///     <c>/None</c> (the initial value).
    /// </summary>
    /// <remarks>
    ///     This is the raw dictionary only. A renderer should use <see cref="SoftMaskInfo"/>, which holds the same
    ///     dictionary with the typed entries and the transformation in effect when <c>gs</c> set the mask. The
    ///     interpreter sets both together; code that sets one with <see langword="with"/> must set the other too.
    /// </remarks>
    public PdfObject? SoftMask { get; init; }

    /// <summary>
    ///     Gets the soft mask (<c>/SMask</c>) with its typed entries and the transformation in effect when <c>gs</c>
    ///     set it, or null for <c>/None</c> (the initial value); its <see cref="PdfSoftMask.Dictionary"/> is the
    ///     instance <see cref="SoftMask"/> holds.
    /// </summary>
    /// <remarks>
    ///     Inside a transparency group form the interpreter starts with no soft mask (see
    ///     <see cref="PdfInterpreterOptions.ResetGroupTransparency"/>).
    /// </remarks>
    public PdfSoftMask? SoftMaskInfo { get; init; }

    /// <summary>
    ///     Gets the alpha source flag (<c>/AIS</c>).
    /// </summary>
    public bool AlphaIsShape { get; init; }

    /// <summary>
    ///     Gets the text knockout flag (<c>/TK</c>); true initially.
    /// </summary>
    public bool TextKnockout { get; init; } = true;

    /// <summary>
    ///     Gets the automatic stroke adjustment flag (<c>/SA</c>).
    /// </summary>
    public bool StrokeAdjustment { get; init; }

    /// <summary>
    ///     Gets the overprint flag for stroking (<c>/OP</c>).
    /// </summary>
    public bool StrokeOverprint { get; init; }

    /// <summary>
    ///     Gets the overprint flag for filling (<c>/op</c>, else <c>/OP</c>).
    /// </summary>
    public bool FillOverprint { get; init; }

    /// <summary>
    ///     Gets the overprint mode (<c>/OPM</c>), 0 or 1.
    /// </summary>
    public int OverprintMode { get; init; }

    /// <summary>
    ///     Gets the graphics state parameter dictionary the last <c>gs</c> applied, or null; entries the state does
    ///     not track (transfer functions, halftones, black generation, and others) are read from it.
    /// </summary>
    public PdfDictionary? LastExtGState { get; init; }

    /// <summary>
    ///     Gets a value indicating whether text shown in this state is invisible: rendering mode 3, neither filled
    ///     nor stroked.
    /// </summary>
    public bool IsTextInvisible => TextRenderingMode == PdfTextRenderingMode.Invisible;
}
