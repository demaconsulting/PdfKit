using DemaConsulting.PdfKit.Objects;

namespace DemaConsulting.PdfKit;

/// <summary>
///     Options of a <see cref="PdfContentInterpreter"/>: what it reports and the limits that bound its work.
/// </summary>
/// <remarks>
///     <para>
///         The limits protect against hostile content: deep <c>q</c> nesting, forms that draw each other in a fan-out
///         (each form drawing the next one many times multiplies every execution of the last one exponentially),
///         nested and compressed content streams, and Type 3 glyphs that show Type 3 text. When a limit is reached the
///         interpreter reports an issue and continues where it safely can (see <see cref="PdfContentIssueKind"/>);
///         malformed and hostile content never makes it throw.
///     </para>
///     <para>
///         The limits bound counts, not bytes. The run limits bound how many times anything happens in a run: the
///         operation limit counts every operation and the elements of operands the interpreter reads (<c>TJ</c>
///         arrays, and dash arrays and inline image parameters when first read), and bounds every event not counted
///         otherwise; the glyph, image, shading, and path segment limits count the events that can grow faster than
///         the operations; a run stops at whichever it reaches first. The issue limit bounds the issues reported. The
///         content limits bound what a run decodes and keeps across all its content streams, and the font limit what
///         it decodes from the streams of the fonts it loads. Work that grows with an
///         operand or a resource is done once per run and shared by every execution, and the payload of every event is
///         of fixed size or refers to data the run already holds, except the segments of a path, which are counted.
///     </para>
///     <para>
///         An immutable record; use <see langword="with"/> to change a copy. Every limit is validated when it is set: a
///         negative value throws <see cref="ArgumentOutOfRangeException"/> from the <c>init</c> accessor, and 0 is a
///         valid limit that allows none of the counted thing.
///     </para>
/// </remarks>
public sealed record PdfInterpreterOptions
{
    /// <summary>
    ///     Gets the default options.
    /// </summary>
    public static PdfInterpreterOptions Default { get; } = new();

    /// <summary>
    ///     The value of <see cref="MaxStateDepth"/>.
    /// </summary>
    private int _maxStateDepth = 256;

    /// <summary>
    ///     The value of <see cref="MaxFormDepth"/>.
    /// </summary>
    private int _maxFormDepth = 32;

    /// <summary>
    ///     The value of <see cref="MaxType3Depth"/>.
    /// </summary>
    private int _maxType3Depth = 4;

    /// <summary>
    ///     The value of <see cref="MaxOperations"/>.
    /// </summary>
    private long _maxOperations = 50_000_000;

    /// <summary>
    ///     The value of <see cref="MaxGlyphs"/>.
    /// </summary>
    private long _maxGlyphs = 1_000_000;

    /// <summary>
    ///     The value of <see cref="MaxImages"/>.
    /// </summary>
    private long _maxImages = 100_000;

    /// <summary>
    ///     The value of <see cref="MaxShadings"/>.
    /// </summary>
    private long _maxShadings = 100_000;

    /// <summary>
    ///     The value of <see cref="MaxPathSegments"/>.
    /// </summary>
    private long _maxPathSegments = 10_000_000;

    /// <summary>
    ///     The value of <see cref="MaxIssues"/>.
    /// </summary>
    private int _maxIssues = 10_000;

    /// <summary>
    ///     The value of <see cref="MaxContentBytes"/>.
    /// </summary>
    private long _maxContentBytes = PdfStream.DefaultMaxDecodedBytes;

    /// <summary>
    ///     The value of <see cref="MaxFontBytes"/>.
    /// </summary>
    private long _maxFontBytes = 256L * 1024 * 1024;

    /// <summary>
    ///     The value of <see cref="MaxContentValues"/>.
    /// </summary>
    private long _maxContentValues = 8L * 1024 * 1024;

    /// <summary>
    ///     Gets a value indicating whether invisible glyphs (text rendering mode 3) are skipped instead of reported;
    ///     false by default, which reports them with <see cref="PdfGlyphEvent.IsInvisible"/> set.
    /// </summary>
    public bool SkipInvisibleText { get; init; }

    /// <summary>
    ///     Gets a value indicating whether the glyph procedures of Type 3 fonts are interpreted after each Type 3 glyph
    ///     event; true by default. Procedures are never interpreted for glyphs that paint nothing (rendering modes 3
    ///     and 7).
    /// </summary>
    public bool InterpretType3Glyphs { get; init; } = true;

    /// <summary>
    ///     Gets a value indicating whether every operation is reported to
    ///     <see cref="PdfContentDevice.BeforeOperation"/> before it is executed, and to
    ///     <see cref="PdfContentDevice.AfterOperation"/> after it (when the device overrides that method); true by
    ///     default.
    /// </summary>
    public bool ReportOperations { get; init; } = true;

    /// <summary>
    ///     Gets a value indicating whether the content of a transparency group form XObject (a form with a
    ///     <c>/Group</c> entry whose <c>/S</c> is <c>/Transparency</c>) starts with the transparency parameters reset:
    ///     fill and stroke alpha 1, blend mode <c>/Normal</c>, and no soft mask; true by default.
    /// </summary>
    /// <remarks>
    ///     <para>
    ///         ISO 32000-2 §11.6.6 initializes these parameters when a group begins, because the group is composited
    ///         as a whole with the invoking state's alpha, blend mode, and soft mask; a device that applied the
    ///         inherited values to the group's objects again would apply them twice. The state before the reset is
    ///         <see cref="PdfContentScopeEvent.InvokingState"/>. The other parameters, including
    ///         <see cref="PdfGraphicsState.AlphaIsShape"/> and <see cref="PdfGraphicsState.TextKnockout"/> (§11.6.6
    ///         does not list them), are inherited. The state is restored when the group ends.
    ///     </para>
    ///     <para>
    ///         Set it to false to receive the invoking state unchanged inside groups;
    ///         <see cref="PdfContentScope.IsTransparencyGroup"/> still identifies the groups. Page and
    ///         directly run forms start from the initial state and are not affected.
    ///     </para>
    /// </remarks>
    public bool ResetGroupTransparency { get; init; } = true;

    /// <summary>
    ///     Gets the context optional content (<c>/OC</c>) is evaluated in, or null for
    ///     <see cref="PdfOptionalContentContext.Default"/> (how a viewer opens the document). Use
    ///     <see cref="PdfOptionalContentContext.ForPrint"/> to see what printing shows.
    /// </summary>
    /// <remarks>
    ///     Optional content is evaluated against the optional content of the document the run's resolver is (a page of
    ///     a <see cref="PdfDocument"/>, or a form or operation list run with the document as resolver); a run with
    ///     another resolver has no optional content and nothing is hidden. The result is carried by
    ///     <see cref="PdfMarkedContent.IsOptionalContentHidden"/>, <see cref="PdfContentScope.IsOptionalContentHidden"/>,
    ///     and the <c>IsOptionalContentHidden</c> member of the events.
    /// </remarks>
    public PdfOptionalContentContext? OptionalContent { get; init; }

    /// <summary>
    ///     Gets a value indicating whether content in optional content that is off is skipped instead of reported;
    ///     false by default, which reports everything with the hidden flag set.
    /// </summary>
    /// <remarks>
    ///     <para>
    ///         When true, glyph (also inside Type 3 glyph procedures), path painting, image, and shading events inside
    ///         hidden optional content are not delivered, and a form XObject that is hidden is not run (no
    ///         <see cref="PdfContentDevice.BeginContent"/> and <see cref="PdfContentDevice.EndContent"/>). A renderer
    ///         that sets this draws only what a viewer shows.
    ///     </para>
    ///     <para>
    ///         Always still delivered, so the state stays exact: operations, marked-content events, clip events and
    ///         their effect on the graphics state (a clip set inside hidden content still clips what follows after the
    ///         sequence ends), the glyphs of a text clip, and the advance of the text matrix.
    ///     </para>
    /// </remarks>
    public bool SkipHiddenOptionalContent { get; init; }

    /// <summary>
    ///     Gets the largest number of graphics states saved by <c>q</c> at once, and of open marked-content sequences;
    ///     256 by default. Deeper saves are counted, so that their <c>Q</c> stays balanced, but not stored.
    /// </summary>
    public int MaxStateDepth
    {
        get => _maxStateDepth;
        init => _maxStateDepth = (int)NonNegative(value);
    }

    /// <summary>
    ///     Gets the largest nesting of form XObjects; 32 by default. A form deeper than this is skipped.
    /// </summary>
    public int MaxFormDepth
    {
        get => _maxFormDepth;
        init => _maxFormDepth = (int)NonNegative(value);
    }

    /// <summary>
    ///     Gets the largest nesting of Type 3 glyph procedures; 4 by default. A glyph procedure deeper than this is not
    ///     interpreted.
    /// </summary>
    public int MaxType3Depth
    {
        get => _maxType3Depth;
        init => _maxType3Depth = (int)NonNegative(value);
    }

    /// <summary>
    ///     Gets the largest number of operations executed by one run, counting every execution of the operations of
    ///     forms and glyph procedures, every element of a <c>TJ</c> array, and the elements of a dash array and the
    ///     entries of an inline image's parameters when they are first read in the run; 50,000,000 by default. The run
    ///     stops when it is reached.
    /// </summary>
    public long MaxOperations
    {
        get => _maxOperations;
        init => _maxOperations = NonNegative(value);
    }

    /// <summary>
    ///     Gets the largest number of glyphs shown by one run, counting every glyph of every execution of the
    ///     operations of forms and glyph procedures, including invisible glyphs that are skipped; 1,000,000 by default.
    ///     The run stops when it is reached.
    /// </summary>
    /// <remarks>
    ///     <para>
    ///         One operation can show a long string, so a fan-out of forms that each show a long string reports far
    ///         more glyphs than operations. Devices typically keep something for every glyph: a text extractor keeps
    ///         one letter of fixed size per glyph, with its text bounded separately (at most 256 code units per glyph,
    ///         and <see cref="PdfTextExtractionOptions.MaxTextLength"/> in all).
    ///     </para>
    ///     <para>
    ///         Real pages show far fewer glyphs: a dense page of small text shows tens of thousands, and a large
    ///         drawing or map a few hundred thousand. Raise the limit only for content known to show more, and lower
    ///         it to bound memory further.
    ///     </para>
    /// </remarks>
    public long MaxGlyphs
    {
        get => _maxGlyphs;
        init => _maxGlyphs = NonNegative(value);
    }

    /// <summary>
    ///     Gets the largest number of images painted by one run, counting every image XObject and inline image of
    ///     every execution of the operations of forms and glyph procedures; 100,000 by default. The run stops when it
    ///     is reached; an image is counted before anything else is done for it.
    /// </summary>
    /// <remarks>
    ///     A fan-out of forms that each paint an image reports far more images than the file holds. An image event
    ///     refers to the image's dictionary and data, which are not copied; an inline image's parameters are expanded
    ///     once per operation in a run and the same dictionary is reported for every execution, and an image
    ///     extractor reads the parameters of each image once and shares them among its draws, so each listed image has
    ///     a fixed size apart from what it shares. Real pages paint far fewer images: a page of a bitmap (Type 3) font
    ///     paints one per glyph, a few thousand.
    /// </remarks>
    public long MaxImages
    {
        get => _maxImages;
        init => _maxImages = NonNegative(value);
    }

    /// <summary>
    ///     Gets the largest number of shadings painted by <c>sh</c> in one run, counting every execution of the
    ///     operations of forms and glyph procedures; 100,000 by default. The run stops when it is reached.
    /// </summary>
    public long MaxShadings
    {
        get => _maxShadings;
        init => _maxShadings = NonNegative(value);
    }

    /// <summary>
    ///     Gets the largest number of path segments reported by one run: the segments of every painted path and
    ///     every clipping path (including the bounding boxes of forms and the glyph boxes of clipping text), counting
    ///     every execution of the operations of forms and glyph procedures; 10,000,000 by default. The run stops when
    ///     it is reached.
    /// </summary>
    /// <remarks>
    ///     A path event carries every segment of its path, and a fan-out of forms that each paint a long path reports
    ///     the path many times; this limit bounds the segments a device that keeps every path receives. Real pages
    ///     report far fewer segments: a detailed map or drawing a few million.
    /// </remarks>
    public long MaxPathSegments
    {
        get => _maxPathSegments;
        init => _maxPathSegments = NonNegative(value);
    }

    /// <summary>
    ///     Gets the largest number of issues reported by one run; 10,000 by default. When it is reached, one issue of
    ///     kind <see cref="PdfContentIssueKind.IssueLimitReached"/> is reported and later issues are not, but the run
    ///     continues. The issue that reports a run stopped by a limit (<see cref="PdfContentIssueKind.OperationLimitReached"/>)
    ///     is always reported.
    /// </summary>
    /// <remarks>
    ///     The issues a content stream's parser found are reported once per run, on the stream's first execution, so
    ///     a form drawn many times reports them once.
    /// </remarks>
    public int MaxIssues
    {
        get => _maxIssues;
        init => _maxIssues = (int)NonNegative(value);
    }

    /// <summary>
    ///     Gets the largest number of bytes one run decodes from content streams: the output of every filter (the
    ///     intermediate filters of a chain included) of the page's content streams and of every form XObject and
    ///     glyph procedure the run draws, and the length of unfiltered ones; 67,108,864 (64 MiB) by default.
    /// </summary>
    /// <remarks>
    ///     <para>
    ///         A form or glyph procedure is decoded once per run however often it is drawn. A stream whose decoding
    ///         would exceed what is left is skipped with an issue of kind
    ///         <see cref="PdfContentIssueKind.UnreadableContent"/>, and the run continues with what is left; a Flate,
    ///         LZW, or run-length filter that fails is charged everything that is left, since it fails only when its
    ///         output does not fit (or its predictor parameters are malformed). The limit bounds the decompression
    ///         work of a run, so that many small compressed streams cannot each expand to hundreds of megabytes.
    ///         A filter stops decoding as soon as its output would exceed what is left, so a hostile stream costs at
    ///         most this limit (plus a transient of about half as much while the output buffer grows), however large
    ///         it would inflate.
    ///     </para>
    ///     <para>
    ///         The default is 64 MiB. It matches <see cref="MaxContentValues"/>:
    ///         the densest ordinary content costs at least one value per 8 bytes, so 64 MiB holds the most values
    ///         the interpreter accepts; only inline image data, which counts one value per 32 bytes, could be larger.
    ///         A page whose content legitimately decodes to more than this is skipped with an issue naming this
    ///         option; set it explicitly (for example to <c>256L * 1024 * 1024</c>) to read such a page.
    ///     </para>
    ///     <para>
    ///         Font streams are not charged to this limit but to <see cref="MaxFontBytes"/>.
    ///     </para>
    /// </remarks>
    public long MaxContentBytes
    {
        get => _maxContentBytes;
        init => _maxContentBytes = NonNegative(value);
    }

    /// <summary>
    ///     Gets the largest number of bytes one run decodes from the streams of the fonts it loads: embedded font
    ///     programs, ToUnicode and encoding CMaps (with the CMaps they use), and CIDToGIDMaps, the output of every
    ///     filter counted; 268,435,456 (256 MiB) by default.
    /// </summary>
    /// <remarks>
    ///     <para>
    ///         A font is loaded once per interpreter, when first used, and a program, CIDToGIDMap, or ToUnicode or
    ///         encoding CMap that several fonts share is decoded and read once per interpreter; what is decoded is
    ///         charged to the run that first needs it. Each
    ///         font stream is also limited on its own: 64 MiB for a font program, 16 MiB for a CMap, and 1 MiB for a
    ///         CIDToGIDMap. A font whose stream would exceed what is left of this limit is loaded without that stream
    ///         (a program, CMap, or map it cannot read is ignored, so its codes fall back to the font's encoding,
    ///         widths, and defaults), with an issue of kind <see cref="PdfContentIssueKind.FontError"/> naming the
    ///         limit; such a font is loaded again in a later run, with that run's limit.
    ///     </para>
    ///     <para>
    ///         Without this limit, many small font dictionaries sharing or repeating a compressed stream that expands
    ///         to tens of megabytes would each decode it. Real pages decode far less: their fonts are mostly subsets of
    ///         tens or hundreds of kilobytes, and a complete CJK font 15 to 30 MB.
    ///     </para>
    /// </remarks>
    public long MaxFontBytes
    {
        get => _maxFontBytes;
        init => _maxFontBytes = NonNegative(value);
    }

    /// <summary>
    ///     Gets the largest amount of parsed content one run holds, in value units of about 50 bytes: the operations
    ///     and operands of the page's content and of every form XObject and glyph procedure the run draws;
    ///     8,388,608 by default (about 0.4 GiB).
    /// </summary>
    /// <remarks>
    ///     <para>
    ///         The parsed operations of a stream are kept for the whole run, so that a form drawn many times is parsed
    ///         once; this limit bounds their memory across all the streams of the run, however deep forms nest. Each
    ///         operation costs two units, each number, boolean, null, array, or dictionary one unit, a name three units
    ///         plus one for every eight bytes, a string two units plus one for every 32 bytes, and inline image data
    ///         one unit for every 32 bytes. A stream whose operations would exceed what is left is skipped with an
    ///         issue of kind <see cref="PdfContentIssueKind.UnreadableContent"/> and charged everything that is left.
    ///     </para>
    ///     <para>
    ///         Real pages need far less: a dense drawing of tens of megabytes of path content fits. Raise the limit
    ///         only for content known to need more.
    ///     </para>
    /// </remarks>
    public long MaxContentValues
    {
        get => _maxContentValues;
        init => _maxContentValues = NonNegative(value);
    }

    /// <summary>
    ///     Gets the budget the interpreter shares with others, or null for none (the default).
    /// </summary>
    /// <remarks>
    ///     <para>
    ///         The content, font, operation, glyph, image, shading, and path segment limits above bound one run. A
    ///         renderer that runs nested interpreters (tiling pattern cells, soft-mask groups, Type 3 glyph procedures)
    ///         bounds the whole render by giving every interpreter the same <see cref="PdfInterpreterBudget"/> here:
    ///         each charges the budget as well, and the effective limit of a run is the smaller of what is left of the
    ///         budget and the run's own limit. See <see cref="PdfInterpreterBudget"/> for the behavior of a spent budget and
    ///         for thread-safety. The budget is compared by reference when options are compared.
    ///     </para>
    /// </remarks>
    public PdfInterpreterBudget? SharedBudget { get; init; }

    /// <summary>
    ///     Checks that a limit is not negative.
    /// </summary>
    /// <param name="value">The value being set.</param>
    /// <returns>The value.</returns>
    /// <exception cref="ArgumentOutOfRangeException">Thrown when the value is negative.</exception>
    private static long NonNegative(long value)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(value);
        return value;
    }
}
