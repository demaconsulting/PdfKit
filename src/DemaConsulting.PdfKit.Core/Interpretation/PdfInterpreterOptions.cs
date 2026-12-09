namespace DemaConsulting.PdfKit;

/// <summary>
///     Options of a <see cref="PdfContentInterpreter"/>: what it reports and the limits that bound its work.
/// </summary>
/// <remarks>
///     <para>
///         The limits protect against hostile content: deep <c>q</c> nesting, forms that draw each other in a fan-out
///         (each form drawing the next one many times multiplies the work exponentially), and Type 3 glyphs that show
///         Type 3 text. When a limit is reached the interpreter reports an issue and continues where it safely can
///         (see <see cref="PdfContentIssueKind"/>); it never throws.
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
    ///     forms and glyph procedures; 50,000,000 by default. The run stops when it is reached.
    /// </summary>
    public long MaxOperations { get; init; } = 50_000_000;
}
