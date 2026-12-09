namespace DemaConsulting.PdfKit;

/// <summary>
///     Options of a <see cref="PdfContentInterpreter"/>: what it reports and the limits that bound its work.
/// </summary>
/// <remarks>
///     <para>
///         The limits protect against hostile content: deep <c>q</c> nesting, forms that draw each other in a fan-out
///         (each form drawing the next one many times multiplies the work exponentially, and the glyphs of the text
///         the forms show with it), and Type 3 glyphs that show Type 3 text. When a limit is reached the interpreter
///         reports an issue and continues where it safely can (see <see cref="PdfContentIssueKind"/>); it never throws.
///     </para>
///     <para>
///         The run limits bound the time and the memory of a run together, whatever the content: the operation
///         limit bounds the work and the number of every event, and the glyph, image, shading, and path segment
///         limits bound the events that can grow faster than the operations or that devices keep; a run stops at
///         whichever it reaches first. The issue limit bounds the issues reported. Every other event carries a payload
///         of bounded size or one that refers to data already in memory (such as the encoded data of an image), so
///         it is bounded by the operation limit.
///     </para>
///     <para>
///         An immutable record; use <see langword="with"/> to change a copy.
///     </para>
/// </remarks>
public sealed record PdfInterpreterOptions
{
    /// <summary>
    ///     Gets the default options.
    /// </summary>
    public static PdfInterpreterOptions Default { get; } = new();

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
    ///     <see cref="PdfContentDevice.Operation"/> before it is executed; true by default.
    /// </summary>
    public bool ReportOperations { get; init; } = true;

    /// <summary>
    ///     Gets the largest number of graphics states saved by <c>q</c> at once, and of open marked-content sequences;
    ///     256 by default. Deeper saves are counted, so that their <c>Q</c> stays balanced, but not stored.
    /// </summary>
    public int MaxStateDepth { get; init; } = 256;

    /// <summary>
    ///     Gets the largest nesting of form XObjects; 32 by default. A form deeper than this is skipped.
    /// </summary>
    public int MaxFormDepth { get; init; } = 32;

    /// <summary>
    ///     Gets the largest nesting of Type 3 glyph procedures; 4 by default. A glyph procedure deeper than this is not
    ///     interpreted.
    /// </summary>
    public int MaxType3Depth { get; init; } = 4;

    /// <summary>
    ///     Gets the largest number of operations executed by one run, counting every execution of the operations of
    ///     forms and glyph procedures and every element of a <c>TJ</c> array; 50,000,000 by default. The run stops when
    ///     it is reached.
    /// </summary>
    public long MaxOperations { get; init; } = 50_000_000;

    /// <summary>
    ///     Gets the largest number of glyphs shown by one run, counting every glyph of every execution of the
    ///     operations of forms and glyph procedures, including invisible glyphs that are skipped; 1,000,000 by default.
    ///     The run stops when it is reached.
    /// </summary>
    /// <remarks>
    ///     <para>
    ///         One operation can show a long string, so a fan-out of forms that each show a long string reports far
    ///         more glyphs than operations. Devices typically keep something for every glyph: a text extractor keeps
    ///         a letter of about 0.3 KB, so the default bounds the letters of one page at roughly 0.3 GB (their text is
    ///         bounded separately, by <see cref="PdfTextExtractionOptions.MaxTextLength"/>).
    ///     </para>
    ///     <para>
    ///         Real pages show far fewer glyphs: a dense page of small text shows tens of thousands, and a large
    ///         drawing or map a few hundred thousand. Raise the limit only for content known to show more, and lower
    ///         it to bound memory further.
    ///     </para>
    /// </remarks>
    public long MaxGlyphs { get; init; } = 1_000_000;

    /// <summary>
    ///     Gets the largest number of images painted by one run, counting every image XObject and inline image of
    ///     every execution of the operations of forms and glyph procedures; 100,000 by default. The run stops when it
    ///     is reached.
    /// </summary>
    /// <remarks>
    ///     A fan-out of forms that each paint an image reports far more images than the file holds, and an image
    ///     extractor keeps a description of about 0.4 KB for each, so the default bounds the image list of one page at
    ///     roughly 40 MB. Real pages paint far fewer images: a page of a bitmap (Type 3) font paints one per glyph, a
    ///     few thousand.
    /// </remarks>
    public long MaxImages { get; init; } = 100_000;

    /// <summary>
    ///     Gets the largest number of shadings painted by <c>sh</c> in one run, counting every execution of the
    ///     operations of forms and glyph procedures; 100,000 by default. The run stops when it is reached.
    /// </summary>
    public long MaxShadings { get; init; } = 100_000;

    /// <summary>
    ///     Gets the largest number of path segments reported by one run: the segments of every painted path and
    ///     every clipping path (including the bounding boxes of forms and the glyph boxes of clipping text), counting
    ///     every execution of the operations of forms and glyph procedures; 10,000,000 by default. The run stops when
    ///     it is reached.
    /// </summary>
    /// <remarks>
    ///     A path event carries every segment of its path, and a fan-out of forms that each paint a long path reports
    ///     the path many times. A segment is about 72 bytes, so a device that keeps every path holds at most about
    ///     0.7 GB by default. Real pages report far fewer segments: a detailed map or drawing a few million.
    /// </remarks>
    public long MaxPathSegments { get; init; } = 10_000_000;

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
    public int MaxIssues { get; init; } = 10_000;
}
