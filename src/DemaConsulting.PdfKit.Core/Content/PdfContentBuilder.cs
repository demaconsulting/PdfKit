using System.Runtime.CompilerServices;
using DemaConsulting.PdfKit.Content;
using DemaConsulting.PdfKit.Fonts;
using DemaConsulting.PdfKit.Objects;
using DemaConsulting.PdfKit.Writing;

namespace DemaConsulting.PdfKit;

/// <summary>
///     Builds the content stream of a page or form XObject with checked, fluent drawing methods: graphics state,
///     colors, paths, text, images, forms, transparency, gradients, patterns, and marked content.
/// </summary>
/// <remarks>
///     <para>
///         A builder is obtained from <see cref="PdfPage.BeginContent"/> or <see cref="PdfFormXObject.BeginContent"/>.
///         Each method writes one content-stream operator (ISO 32000-2 §8 and §9), or a short sequence for the
///         shape and placement helpers, and returns the builder so calls can be chained. Fonts, images, forms,
///         graphics states, shadings, and patterns are registered automatically: the first use adds the object to the document
///         (once per document) and gives it a unique name in the target's resource dictionary (once per page or form).
///         <see cref="Finish"/> checks that the content is complete and stores it in the target.
///     </para>
///     <para>
///         <strong>Validation.</strong> The builder tracks the graphics object it is in (page level, a path, a
///         pending clip, or a text object, ISO 32000-2 §8.2 Figure 9) and refuses an operator that is not allowed
///         there with <see cref="InvalidOperationException"/>, before anything is written: <c>q</c>, <c>Q</c>,
///         <c>cm</c>, and <c>Do</c> only at page level; path construction only at page level (starting a path) or
///         in a path; painting only in a path or after a clip; text positioning and showing only in a text object,
///         and showing only after a font has been set with <see cref="SetFont"/> (the font is part of the graphics
///         state, so <c>Q</c> restores the font in effect at the matching <c>q</c>; the builder tracks the text rise
///         the same way, for <see cref="ShowGlyphs"/>). <c>Q</c> without a matching
///         <c>q</c>, <c>BT</c> inside a text object, <c>EMC</c> without an open marked-content sequence, and
///         <c>ET</c> with a sequence still open in the text object are refused too. Invalid operands (numbers that
///         are not finite, a negative line width, a miter limit below 1, an invalid dash pattern, an undefined
///         enumeration value, a negative marked-content identifier) throw <see cref="ArgumentOutOfRangeException"/>
///         or <see cref="ArgumentException"/>, and null arguments throw <see cref="ArgumentNullException"/>.
///     </para>
///     <para>
///         <strong>Lifetime.</strong> The content is stored only by <see cref="Finish"/>, which refuses an open path,
///         an open text object, an unbalanced <c>q</c>, or an open marked-content sequence; afterwards every method
///         throws <see cref="InvalidOperationException"/>. A builder that is abandoned without <see cref="Finish"/>
///         stores no content; resources it registered stay in the resource dictionary, which is harmless because
///         unused names are ignored by readers. Registering a new resource or finishing after the document is
///         disposed throws <see cref="ObjectDisposedException"/>.
///     </para>
///     <para>
///         Numbers are written in invariant culture, plain decimal with at most ten decimal places, and whole
///         values as integers. A builder is not thread-safe; use it from one thread, like its document.
///     </para>
/// </remarks>
/// <example>
///     Draw a page with text in a standard font and in an embedded font, right-aligned text measured with the font, a
///     JPEG image that keeps its aspect ratio, and a semi-transparent fill:
///     <code language="csharp">
///     using DemaConsulting.PdfKit;
///
///     using var document = PdfDocument.Create();
///     var page = document.AddPage(PdfPageSize.A4);
///     var embedded = PdfEmbeddedFont.Load("OpenSans-Regular.ttf");
///     var logo = PdfImage.FromJpeg(File.ReadAllBytes("logo.jpg"));
///
///     var content = page.BeginContent();
///
///     // Text goes between BeginText and EndText; the font is set before the first ShowText. A standard font needs no
///     // embedding; an embedded font gets a subset of its glyphs written when the document is saved
///     content.BeginText()
///         .SetFont(PdfStandardFont.HelveticaBold, 24)
///         .MoveText(72, 760)
///         .ShowText("Quarterly report")
///         .SetFont(embedded, 11)
///         .MoveText(0, -28)
///         .ShowText("Text in an embedded font: A to Z")
///         .EndText();
///
///     // Measure a text with its font to align it: here right-aligned at the right margin (x = 523)
///     var stampFont = PdfStandardFont.Helvetica;
///     const string stamp = "Draft - 2026";
///     var stampWidth = stampFont.MeasureWidth(stamp, 10);
///     content.BeginText().SetFont(stampFont, 10).MoveText(523 - stampWidth, 800).ShowText(stamp).EndText();
///
///     // A JPEG fills the unit square, so DrawImage takes the rectangle; derive the height from the pixel aspect ratio
///     const double imageWidth = 120;
///     var imageHeight = imageWidth * logo.Height / logo.Width;
///     content.DrawImage(logo, 72, 640 - imageHeight, imageWidth, imageHeight);
///
///     // Transparency is graphics state: set it inside SaveState/RestoreState so that it ends with the shape
///     content.SaveState()
///         .SetGraphicsState(new PdfExtGState { FillAlpha = 0.4 })
///         .SetFillColor(PdfColor.FromRgb(0.1, 0.4, 0.8))
///         .Rectangle(60, 560, 220, 50)
///         .Fill()
///         .RestoreState();
///
///     // Finish checks that the content is complete and stores it in the page; a builder never finished stores nothing
///     content.Finish();
///     document.Save("report.pdf");
///     </code>
/// </example>
public sealed partial class PdfContentBuilder
{
    /// <summary>
    ///     The target that receives the resources and the finished content.
    /// </summary>
    private readonly IContentTarget _target;

    /// <summary>
    ///     The writer that holds the content written so far.
    /// </summary>
    private readonly ContentWriter _writer = new();

    /// <summary>
    ///     The tracked graphics state (the font and the text rise) of each open <c>q</c>, restored by the matching
    ///     <c>Q</c>; the count is the nesting depth.
    /// </summary>
    private readonly Stack<SavedState> _savedStates = new();

    /// <summary>
    ///     The open marked-content sequences, innermost on top: <see langword="true"/> for a sequence opened inside
    ///     the current text object.
    /// </summary>
    private readonly Stack<MarkedSequence> _markedContent = new();

    /// <summary>
    ///     The number of open marked-content sequences that tag the content they hold: an artifact, or a sequence
    ///     with a marked-content identifier.
    /// </summary>
    private int _coveringSequences;

    /// <summary>
    ///     A value indicating whether drawing outside any tag or artifact has already been noted for this builder, so
    ///     that it is reported once.
    /// </summary>
    private bool _untaggedNoted;

    /// <summary>
    ///     The graphics object the content is in.
    /// </summary>
    private GraphicsObject _object = GraphicsObject.PageLevel;

    /// <summary>
    ///     The font in effect (set by <c>Tf</c>), or <see langword="null"/> before any font is set.
    /// </summary>
    private FontState? _font;

    /// <summary>
    ///     The text rise in effect (set by <c>Ts</c>), in unscaled text space units.
    /// </summary>
    /// <remarks>
    ///     Starts at 0, the initial value of ISO 32000-2 §9.3.1: page content added by PdfKit is isolated from
    ///     earlier content with <c>q</c> and <c>Q</c>. Inside a form XObject the rise inherited from the content that
    ///     draws the form is unknown, so the builder assumes 0 there too (see <see cref="ShowGlyphs"/>).
    /// </remarks>
    private double _textRise;

    /// <summary>
    ///     The handling of characters the font cannot encode.
    /// </summary>
    private PdfUnmappableCharacterHandling _unmappableCharacters = PdfUnmappableCharacterHandling.Substitute;

    /// <summary>
    ///     Initializes a new instance of the <see cref="PdfContentBuilder"/> class.
    /// </summary>
    /// <param name="target">The page or form target; must not be null.</param>
    /// <exception cref="ArgumentNullException">Thrown when <paramref name="target"/> is null.</exception>
    internal PdfContentBuilder(IContentTarget target)
    {
        ArgumentNullException.ThrowIfNull(target);
        _target = target;
    }

    /// <summary>
    ///     The graphics objects of ISO 32000-2 §8.2 Figure 9 that decide which operators are allowed.
    /// </summary>
    private enum GraphicsObject
    {
        /// <summary>
        ///     Outside any path or text object.
        /// </summary>
        PageLevel,

        /// <summary>
        ///     Inside a path object: a path is being constructed.
        /// </summary>
        Path,

        /// <summary>
        ///     After <c>W</c> or <c>W*</c>: a painting operator must follow.
        /// </summary>
        ClipPending,

        /// <summary>
        ///     Inside a text object, between <c>BT</c> and <c>ET</c>.
        /// </summary>
        Text,
    }

    /// <summary>
    ///     Gets a value indicating whether <see cref="Finish"/> has stored the content; the builder then refuses
    ///     every drawing method.
    /// </summary>
    public bool IsFinished { get; private set; }

    /// <summary>
    ///     Gets the number of <c>q</c> operators not yet matched by <c>Q</c>.
    /// </summary>
    /// <remarks>
    ///     Lets callers that translate drawing commands (for example a canvas implementation) check their own
    ///     save and restore balance.
    /// </remarks>
    public int StateDepth => _savedStates.Count;

    /// <summary>
    ///     Gets a value indicating whether the builder is inside a text object (between <c>BT</c> and <c>ET</c>).
    /// </summary>
    public bool InTextObject => _object == GraphicsObject.Text;

    /// <summary>
    ///     Gets or sets what happens to a character that the current font cannot encode when text is shown:
    ///     substitution (the default) or an <see cref="ArgumentException"/>.
    /// </summary>
    /// <exception cref="ArgumentOutOfRangeException">Thrown on set when the value is not defined.</exception>
    public PdfUnmappableCharacterHandling UnmappableCharacters
    {
        get => _unmappableCharacters;
        set => _unmappableCharacters = Enum.IsDefined(value)
            ? value
            : throw new ArgumentOutOfRangeException(nameof(value), value, "The handling value is not defined.");
    }

    /// <summary>
    ///     Saves the graphics state on the graphics state stack (<c>q</c>).
    /// </summary>
    /// <remarks>
    ///     Every change made until the matching <see cref="RestoreState"/> (transformations, colors, line styles,
    ///     clipping, the font, the text rise) is undone by it. Allowed at page level only.
    /// </remarks>
    /// <returns>This builder.</returns>
    /// <exception cref="InvalidOperationException">Thrown when not at page level or after <see cref="Finish"/>.</exception>
    public PdfContentBuilder SaveState()
    {
        RequirePageLevel("q");
        _savedStates.Push(new SavedState(_font, _textRise));
        _writer.Operator("q");
        return this;
    }

    /// <summary>
    ///     Restores the graphics state saved by the matching <see cref="SaveState"/> (<c>Q</c>).
    /// </summary>
    /// <returns>This builder.</returns>
    /// <exception cref="InvalidOperationException">
    ///     Thrown when not at page level, when no <c>q</c> is open, or after <see cref="Finish"/>.
    /// </exception>
    public PdfContentBuilder RestoreState()
    {
        RequirePageLevel("Q");
        if (_savedStates.Count == 0)
        {
            throw new InvalidOperationException("The Q operator has no matching q operator.");
        }

        (_font, _textRise) = _savedStates.Pop();
        _writer.Operator("Q");
        return this;
    }

    /// <summary>
    ///     Concatenates a matrix to the current transformation matrix (<c>cm</c>).
    /// </summary>
    /// <remarks>
    ///     Subsequent drawing is transformed by <paramref name="matrix"/> first and then by the transformation
    ///     already in effect. Allowed at page level only; wrap it in <see cref="SaveState"/> and
    ///     <see cref="RestoreState"/> to limit its effect.
    /// </remarks>
    /// <param name="matrix">The matrix.</param>
    /// <returns>This builder.</returns>
    /// <exception cref="InvalidOperationException">Thrown when not at page level or after <see cref="Finish"/>.</exception>
    public PdfContentBuilder Transform(PdfMatrix matrix)
    {
        RequirePageLevel("cm");
        _writer.Matrix(matrix);
        _writer.Operator("cm");
        return this;
    }

    /// <summary>
    ///     Moves the coordinate system by an offset (<c>1 0 0 1 tx ty cm</c>).
    /// </summary>
    /// <param name="tx">The horizontal offset; must be finite.</param>
    /// <param name="ty">The vertical offset; must be finite.</param>
    /// <returns>This builder.</returns>
    /// <exception cref="ArgumentOutOfRangeException">Thrown when an offset is not finite.</exception>
    /// <exception cref="InvalidOperationException">Thrown when not at page level or after <see cref="Finish"/>.</exception>
    public PdfContentBuilder Translate(double tx, double ty)
    {
        RequirePageLevel("cm");
        return Transform(PdfMatrix.Translation(tx, ty));
    }

    /// <summary>
    ///     Scales the coordinate system about the origin (<c>sx 0 0 sy 0 0 cm</c>).
    /// </summary>
    /// <param name="sx">The horizontal factor; must be finite.</param>
    /// <param name="sy">The vertical factor; must be finite.</param>
    /// <returns>This builder.</returns>
    /// <exception cref="ArgumentOutOfRangeException">Thrown when a factor is not finite.</exception>
    /// <exception cref="InvalidOperationException">Thrown when not at page level or after <see cref="Finish"/>.</exception>
    public PdfContentBuilder Scale(double sx, double sy)
    {
        RequirePageLevel("cm");
        return Transform(PdfMatrix.Scaling(sx, sy));
    }

    /// <summary>
    ///     Rotates the coordinate system counterclockwise about the origin (see <see cref="PdfMatrix.Rotation"/>).
    /// </summary>
    /// <param name="degrees">The angle in degrees, counterclockwise; must be finite.</param>
    /// <returns>This builder.</returns>
    /// <exception cref="ArgumentOutOfRangeException">Thrown when the angle is not finite.</exception>
    /// <exception cref="InvalidOperationException">Thrown when not at page level or after <see cref="Finish"/>.</exception>
    public PdfContentBuilder Rotate(double degrees)
    {
        RequirePageLevel("cm");
        return Transform(PdfMatrix.Rotation(degrees));
    }

    /// <summary>
    ///     Sets the line width for stroking (<c>w</c>).
    /// </summary>
    /// <param name="width">The width in user space units; finite and not negative (0 is the thinnest line a device can draw).</param>
    /// <returns>This builder.</returns>
    /// <exception cref="ArgumentOutOfRangeException">Thrown when the width is negative or not finite.</exception>
    /// <exception cref="InvalidOperationException">Thrown in a path, after a clip, or after <see cref="Finish"/>.</exception>
    public PdfContentBuilder SetLineWidth(double width)
    {
        RequireFinite(width);
        ArgumentOutOfRangeException.ThrowIfNegative(width);
        return WriteState("w", width);
    }

    /// <summary>
    ///     Sets the shape of the ends of stroked open paths (<c>J</c>).
    /// </summary>
    /// <param name="cap">The line cap style.</param>
    /// <returns>This builder.</returns>
    /// <exception cref="ArgumentOutOfRangeException">Thrown when <paramref name="cap"/> is not defined.</exception>
    /// <exception cref="InvalidOperationException">Thrown in a path, after a clip, or after <see cref="Finish"/>.</exception>
    public PdfContentBuilder SetLineCap(PdfLineCap cap)
    {
        RequireDefined(cap);
        return WriteState("J", (int)cap);
    }

    /// <summary>
    ///     Sets the shape of the corners of stroked paths (<c>j</c>).
    /// </summary>
    /// <param name="join">The line join style.</param>
    /// <returns>This builder.</returns>
    /// <exception cref="ArgumentOutOfRangeException">Thrown when <paramref name="join"/> is not defined.</exception>
    /// <exception cref="InvalidOperationException">Thrown in a path, after a clip, or after <see cref="Finish"/>.</exception>
    public PdfContentBuilder SetLineJoin(PdfLineJoin join)
    {
        RequireDefined(join);
        return WriteState("j", (int)join);
    }

    /// <summary>
    ///     Sets the miter limit, which cuts off sharp mitered corners (<c>M</c>).
    /// </summary>
    /// <param name="limit">The ratio of miter length to line width; finite and at least 1.</param>
    /// <returns>This builder.</returns>
    /// <exception cref="ArgumentOutOfRangeException">Thrown when the limit is below 1 or not finite.</exception>
    /// <exception cref="InvalidOperationException">Thrown in a path, after a clip, or after <see cref="Finish"/>.</exception>
    public PdfContentBuilder SetMiterLimit(double limit)
    {
        RequireFinite(limit);
        ArgumentOutOfRangeException.ThrowIfLessThan(limit, 1.0);
        return WriteState("M", limit);
    }

    /// <summary>
    ///     Sets the dash pattern for stroking (<c>d</c>).
    /// </summary>
    /// <param name="dashes">
    ///     The alternating dash and gap lengths; each finite and not negative, and not all zero. Empty for a solid
    ///     line.
    /// </param>
    /// <param name="phase">The distance into the pattern at which the dashes start; finite and not negative.</param>
    /// <returns>This builder.</returns>
    /// <exception cref="ArgumentNullException">Thrown when <paramref name="dashes"/> is null.</exception>
    /// <exception cref="ArgumentOutOfRangeException">Thrown when a length or the phase is negative or not finite.</exception>
    /// <exception cref="ArgumentException">Thrown when every length is zero.</exception>
    /// <exception cref="InvalidOperationException">Thrown in a path, after a clip, or after <see cref="Finish"/>.</exception>
    public PdfContentBuilder SetDashPattern(IReadOnlyList<double> dashes, double phase)
    {
        // Check the pattern completely before writing: ISO 32000-2 §8.4.3.6 forbids negative and all-zero lengths
        ArgumentNullException.ThrowIfNull(dashes);
        if (dashes.Any(length => !double.IsFinite(length) || length < 0))
        {
            throw new ArgumentOutOfRangeException(nameof(dashes), "Every dash length must be finite and not negative.");
        }

        if (dashes.Count > 0 && dashes.All(length => length is 0))
        {
            throw new ArgumentException("The dash lengths must not all be zero.", nameof(dashes));
        }

        RequireFinite(phase);
        ArgumentOutOfRangeException.ThrowIfNegative(phase);
        RequirePageOrText("d");

        // [dash gap …] phase d
        _writer.BeginArray();
        foreach (var length in dashes)
        {
            _writer.Number(length);
        }

        _writer.EndArray();
        _writer.Number(phase);
        _writer.Operator("d");
        return this;
    }

    /// <summary>
    ///     Applies a graphics state parameter dictionary, for opacity, blend mode, and soft mask (<c>gs</c>).
    /// </summary>
    /// <remarks>
    ///     The state is added to the document once and named in the target's <c>/ExtGState</c> resources
    ///     (<c>/GS1</c>, <c>/GS2</c>, …); equal states share one dictionary and one name. A soft mask in the state
    ///     (<see cref="PdfExtGState.SoftMask"/>) is drawn the first time the document uses it, before anything is
    ///     written to this content; its callback runs on the calling thread (see
    ///     <see cref="PdfSoftMaskDefinition"/> for the contract), and an exception it throws propagates from this
    ///     method.
    /// </remarks>
    /// <param name="state">The state; must not be null.</param>
    /// <returns>This builder.</returns>
    /// <exception cref="ArgumentNullException">Thrown when <paramref name="state"/> is null.</exception>
    /// <exception cref="InvalidOperationException">
    ///     Thrown in a path, after a clip, or after <see cref="Finish"/>, and when the soft mask's callback uses the
    ///     mask it draws or leaves its builder in a state that cannot be finished.
    /// </exception>
    /// <exception cref="ObjectDisposedException">Thrown when the document has been disposed.</exception>
    public PdfContentBuilder SetGraphicsState(PdfExtGState state)
    {
        ArgumentNullException.ThrowIfNull(state);
        RequirePageOrText("gs");

        // Register the state (which may draw a soft mask), then refer to it by its resource name; the cache is asked
        // first, so a failing mask callback leaves the target's resources untouched
        var reference = _target.ResourceCache.GetGraphicsState(state);
        var name = _target.GetResources().GetName(ResourceRegistry.ExtGStateCategory, "GS", reference);
        _writer.Name(name);
        _writer.Operator("gs");
        return this;
    }

    /// <summary>
    ///     Sets the color for filling shapes and text (<c>g</c>, <c>rg</c>, or <c>k</c>, by color space).
    /// </summary>
    /// <param name="color">The color.</param>
    /// <returns>This builder.</returns>
    /// <exception cref="InvalidOperationException">Thrown in a path, after a clip, or after <see cref="Finish"/>.</exception>
    public PdfContentBuilder SetFillColor(PdfColor color) => WriteColor(color, false);

    /// <summary>
    ///     Sets the color for stroking lines and outlines (<c>G</c>, <c>RG</c>, or <c>K</c>, by color space).
    /// </summary>
    /// <param name="color">The color.</param>
    /// <returns>This builder.</returns>
    /// <exception cref="InvalidOperationException">Thrown in a path, after a clip, or after <see cref="Finish"/>.</exception>
    public PdfContentBuilder SetStrokeColor(PdfColor color) => WriteColor(color, true);

    /// <summary>
    ///     Begins a marked-content sequence with a tag (<c>BMC</c>).
    /// </summary>
    /// <remarks>
    ///     Marked content labels a part of the content, for example as an artifact or for tagged PDF. Every
    ///     sequence must be ended with <see cref="EndMarkedContent"/>; one begun inside a text object must also end
    ///     inside it. Allowed at page level and in a text object.
    /// </remarks>
    /// <param name="tag">The tag, for example <c>/Artifact</c>; must not be null.</param>
    /// <returns>This builder.</returns>
    /// <exception cref="ArgumentNullException">Thrown when <paramref name="tag"/> is null.</exception>
    /// <exception cref="InvalidOperationException">Thrown in a path, after a clip, or after <see cref="Finish"/>.</exception>
    public PdfContentBuilder BeginMarkedContent(PdfName tag)
    {
        ArgumentNullException.ThrowIfNull(tag);
        RequirePageOrText("BMC");
        _writer.Name(tag);
        _writer.Operator("BMC");
        OpenMarkedContent(tag == ArtifactTag);
        return this;
    }

    /// <summary>
    ///     Begins a marked-content sequence with a tag and an inline property list (<c>BDC</c>).
    /// </summary>
    /// <remarks>
    ///     The property list is written directly in the content stream, so it may hold only direct values: no
    ///     references and no streams. See <see cref="BeginMarkedContent(PdfName)"/> for the nesting rules.
    /// </remarks>
    /// <param name="tag">The tag; must not be null.</param>
    /// <param name="properties">The property list; must not be null. It is serialized immediately, not kept.</param>
    /// <returns>This builder.</returns>
    /// <exception cref="ArgumentNullException">Thrown when an argument is null.</exception>
    /// <exception cref="ArgumentException">Thrown when the property list holds a reference or a stream.</exception>
    /// <exception cref="InvalidOperationException">
    ///     Thrown in a path, after a clip, after <see cref="Finish"/>, or when the property list cannot be written
    ///     (a cycle, nesting deeper than 64 levels, or a NUL byte in a name).
    /// </exception>
    public PdfContentBuilder BeginMarkedContent(PdfName tag, PdfDictionary properties)
    {
        ArgumentNullException.ThrowIfNull(tag);
        ArgumentNullException.ThrowIfNull(properties);
        if (!IsDirect(properties, 0))
        {
            throw new ArgumentException("An inline property list may hold only direct values, not references or streams.", nameof(properties));
        }

        RequirePageOrText("BDC");
        return WritePropertyList(tag, properties);
    }

    /// <summary>
    ///     Begins a marked-content sequence with a tag and a marked-content identifier (<c>BDC</c> with
    ///     <c>&lt;&lt;/MCID n&gt;&gt;</c>), which connects the content to an element of the structure tree.
    /// </summary>
    /// <param name="tag">The tag, for example <c>/P</c>; must not be null.</param>
    /// <param name="mcid">The marked-content identifier; not negative, unique within the page.</param>
    /// <returns>This builder.</returns>
    /// <exception cref="ArgumentNullException">Thrown when <paramref name="tag"/> is null.</exception>
    /// <exception cref="ArgumentOutOfRangeException">Thrown when <paramref name="mcid"/> is negative.</exception>
    /// <exception cref="InvalidOperationException">Thrown in a path, after a clip, or after <see cref="Finish"/>.</exception>
    public PdfContentBuilder BeginMarkedContent(PdfName tag, int mcid)
    {
        ArgumentNullException.ThrowIfNull(tag);
        ArgumentOutOfRangeException.ThrowIfNegative(mcid);
        RequirePageOrText("BDC");
        return WritePropertyList(tag, new PdfDictionary { [new PdfName("MCID")] = new PdfInteger(mcid) });
    }

    /// <summary>
    ///     Ends the innermost marked-content sequence (<c>EMC</c>).
    /// </summary>
    /// <returns>This builder.</returns>
    /// <exception cref="InvalidOperationException">
    ///     Thrown when no sequence is open, when the innermost sequence was begun inside a text object and the
    ///     builder is no longer in it (or the reverse), in a path, after a clip, or after <see cref="Finish"/>.
    /// </exception>
    public PdfContentBuilder EndMarkedContent()
    {
        RequirePageOrText("EMC");
        if (_markedContent.Count == 0)
        {
            throw new InvalidOperationException("The EMC operator has no matching BMC or BDC operator.");
        }

        if (_markedContent.Peek().InText != InTextObject)
        {
            throw new InvalidOperationException("A marked-content sequence must begin and end in the same text object, or both outside text objects.");
        }

        if (_markedContent.Pop().Covering)
        {
            _coveringSequences--;
        }

        _writer.Operator("EMC");
        return this;
    }

    /// <summary>
    ///     Checks that the content is complete and stores it in the page or form.
    /// </summary>
    /// <remarks>
    ///     A page stores the content as the placement chosen in <see cref="PdfPage.BeginContent"/> selects; a form
    ///     adds its form XObject to the document. Nothing is stored when the check fails, and the builder can then
    ///     still be completed and finished. Can be called only once.
    /// </remarks>
    /// <exception cref="InvalidOperationException">
    ///     Thrown when a path or text object is open, a clip is pending, a <c>q</c> is not matched by <c>Q</c>, a
    ///     marked-content sequence is open, or the builder has already finished.
    /// </exception>
    /// <exception cref="ObjectDisposedException">Thrown when the document has been disposed.</exception>
    /// <exception cref="PdfFormatException">Thrown when the page's existing content cannot be read.</exception>
    public void Finish()
    {
        ThrowIfFinished();
        if (_object != GraphicsObject.PageLevel)
        {
            throw new InvalidOperationException($"The content cannot be finished {Describe(_object)}.");
        }

        if (_savedStates.Count > 0)
        {
            throw new InvalidOperationException($"The content cannot be finished with {_savedStates.Count} q operator(s) not matched by Q.");
        }

        if (_markedContent.Count > 0)
        {
            throw new InvalidOperationException($"The content cannot be finished with {_markedContent.Count} marked-content sequence(s) open.");
        }

        // Store the content; a failure (a disposed document) leaves the builder unfinished
        _target.WriteContent(_writer.ToArray());
        IsFinished = true;
    }

    /// <summary>
    ///     Throws when a number operand is not finite.
    /// </summary>
    /// <param name="value">The operand.</param>
    /// <param name="name">The parameter name, supplied by the compiler.</param>
    /// <exception cref="ArgumentOutOfRangeException">Thrown when <paramref name="value"/> is NaN or infinite.</exception>
    private static void RequireFinite(double value, [CallerArgumentExpression(nameof(value))] string? name = null)
    {
        if (!double.IsFinite(value))
        {
            throw new ArgumentOutOfRangeException(name, value, "The value must be a finite number.");
        }
    }

    /// <summary>
    ///     Throws when an enumeration value is not defined.
    /// </summary>
    /// <typeparam name="T">The enumeration type.</typeparam>
    /// <param name="value">The value.</param>
    /// <param name="name">The parameter name, supplied by the compiler.</param>
    /// <exception cref="ArgumentOutOfRangeException">Thrown when <paramref name="value"/> is not defined.</exception>
    private static void RequireDefined<T>(T value, [CallerArgumentExpression(nameof(value))] string? name = null)
        where T : struct, Enum
    {
        if (!Enum.IsDefined(value))
        {
            throw new ArgumentOutOfRangeException(name, value, "The value is not defined.");
        }
    }

    /// <summary>
    ///     Determines whether a value holds only direct objects, so it can be written inline in a content stream.
    /// </summary>
    /// <param name="value">The value.</param>
    /// <param name="depth">The nesting depth; values nested deeper than 64 levels are left to the serializer, which refuses them.</param>
    /// <returns><see langword="false"/> when the value is or contains a reference or a stream.</returns>
    private static bool IsDirect(PdfObject value, int depth) => value switch
    {
        PdfReference or PdfStream => false,
        _ when depth > 64 => true,
        PdfDictionary dictionary => dictionary.Values.All(item => IsDirect(item, depth + 1)),
        PdfArray array => array.All(item => IsDirect(item, depth + 1)),
        _ => true,
    };

    /// <summary>
    ///     Describes a graphics object for an error message.
    /// </summary>
    /// <param name="graphicsObject">The graphics object.</param>
    /// <returns>A phrase such as "inside a text object".</returns>
    private static string Describe(GraphicsObject graphicsObject) => graphicsObject switch
    {
        GraphicsObject.Path => "while a path is being constructed (end it with a painting operator)",
        GraphicsObject.ClipPending => "after a clipping operator (a painting operator must follow)",
        GraphicsObject.Text => "inside a text object (end it with ET)",
        _ => "at page level",
    };

    /// <summary>
    ///     Writes a general graphics state operator with one number operand.
    /// </summary>
    /// <param name="name">The operator.</param>
    /// <param name="operand">The operand; already checked.</param>
    /// <returns>This builder.</returns>
    /// <exception cref="InvalidOperationException">Thrown in a path, after a clip, or after <see cref="Finish"/>.</exception>
    private PdfContentBuilder WriteState(string name, double operand)
    {
        RequirePageOrText(name);
        _writer.Number(operand);
        _writer.Operator(name);
        return this;
    }

    /// <summary>
    ///     Writes a color operator for the fill or stroke color.
    /// </summary>
    /// <param name="color">The color.</param>
    /// <param name="stroke">Whether the stroke color is set (uppercase operators).</param>
    /// <returns>This builder.</returns>
    /// <exception cref="InvalidOperationException">Thrown in a path, after a clip, or after <see cref="Finish"/>.</exception>
    private PdfContentBuilder WriteColor(PdfColor color, bool stroke)
    {
        // g/rg/k set the fill color; their uppercase forms the stroke color
        var name = color.Space switch
        {
            PdfDeviceColorSpace.DeviceRgb => "rg",
            PdfDeviceColorSpace.DeviceCmyk => "k",
            _ => "g",
        };
        if (stroke)
        {
            name = name.ToUpperInvariant();
        }

        RequirePageOrText(name);
        foreach (var component in color.Components)
        {
            _writer.Number(component);
        }

        _writer.Operator(name);
        return this;
    }

    /// <summary>
    ///     Writes a <c>BDC</c> operator with an inline property list and opens the sequence.
    /// </summary>
    /// <param name="tag">The tag.</param>
    /// <param name="properties">The property list; already checked to be direct.</param>
    /// <returns>This builder.</returns>
    /// <exception cref="InvalidOperationException">Thrown when the property list cannot be serialized.</exception>
    private PdfContentBuilder WritePropertyList(PdfName tag, PdfDictionary properties)
    {
        var covering = tag == ArtifactTag || properties.ContainsKey(McidKey);
        // Serialize the property list first, so a list that cannot be written leaves the content unchanged
        var bytes = ObjectSerializer.ToBytes(properties, SerializerSettings.Plain);
        _writer.Name(tag);
        _writer.Raw(bytes);
        _writer.Operator("BDC");
        OpenMarkedContent(covering);
        return this;
    }

    /// <summary>
    ///     Records a newly opened marked-content sequence.
    /// </summary>
    /// <param name="covering">Whether the sequence tags the content it holds (an artifact, or a marked-content identifier).</param>
    private void OpenMarkedContent(bool covering)
    {
        _markedContent.Push(new MarkedSequence(InTextObject, covering));
        if (covering)
        {
            _coveringSequences++;
        }
    }

    /// <summary>
    ///     Throws when the builder has finished.
    /// </summary>
    /// <exception cref="InvalidOperationException">Thrown after <see cref="Finish"/>.</exception>
    private void ThrowIfFinished()
    {
        if (IsFinished)
        {
            throw new InvalidOperationException("The content builder has finished; begin new content to draw more.");
        }
    }

    /// <summary>
    ///     Throws unless the builder is at page level (special graphics state operators and XObjects).
    /// </summary>
    /// <param name="name">The operator, for the message.</param>
    /// <exception cref="InvalidOperationException">Thrown when not at page level or after <see cref="Finish"/>.</exception>
    private void RequirePageLevel(string name)
    {
        ThrowIfFinished();
        if (_object != GraphicsObject.PageLevel)
        {
            throw NotAllowed(name);
        }
    }

    /// <summary>
    ///     Throws unless the builder is at page level or in a text object (general graphics state, color, text
    ///     state, and marked-content operators).
    /// </summary>
    /// <param name="name">The operator, for the message.</param>
    /// <exception cref="InvalidOperationException">Thrown in a path, after a clip, or after <see cref="Finish"/>.</exception>
    private void RequirePageOrText(string name)
    {
        ThrowIfFinished();
        if (_object is not (GraphicsObject.PageLevel or GraphicsObject.Text))
        {
            throw NotAllowed(name);
        }
    }

    /// <summary>
    ///     Creates the exception for an operator that is not allowed in the current graphics object.
    /// </summary>
    /// <param name="name">The operator.</param>
    /// <returns>The exception.</returns>
    private InvalidOperationException NotAllowed(string name) =>
        new($"The {name} operator is not allowed {Describe(_object)}.");

    /// <summary>
    ///     The font in effect: the font, its resource in the document, and the size it was set with.
    /// </summary>
    /// <param name="Font">The font.</param>
    /// <param name="Resource">The font's resource in the document, which records the glyphs shown.</param>
    /// <param name="Size">The font size.</param>
    private sealed record FontState(PdfFont Font, PdfFontResource Resource, double Size);

    /// <summary>
    ///     The parts of the graphics state the builder tracks, saved by <c>q</c> and restored by <c>Q</c>.
    /// </summary>
    /// <param name="Font">The font in effect, or <see langword="null"/> when none is set.</param>
    /// <param name="TextRise">The text rise in effect, in unscaled text space units.</param>
    private readonly record struct SavedState(FontState? Font, double TextRise);

    /// <summary>
    ///     An open marked-content sequence: whether it began inside a text object, and whether it tags its content.
    /// </summary>
    /// <param name="InText">Whether the sequence was begun inside a text object.</param>
    /// <param name="Covering">Whether the sequence is an artifact or has a marked-content identifier.</param>
    private readonly record struct MarkedSequence(bool InText, bool Covering);
}
