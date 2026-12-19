using System.Diagnostics.CodeAnalysis;
using System.Globalization;
using DemaConsulting.PdfKit.Objects;

namespace DemaConsulting.PdfKit.Layout;

/// <summary>
///     One letter projected into the frame of its text direction, with the text, size, font style, and artifact
///     membership the layout analysis needs.
/// </summary>
/// <remarks>
///     <para>
///         The layout units never work on <see cref="PdfLetter"/> geometry directly: a letter is given in page space
///         and display space, and its baseline may run in any direction. <see cref="From"/> converts each letter once
///         into the frame of its direction (see <see cref="TextFrame"/>), where every grouping step is a comparison of
///         intervals along (<c>U</c>) and across (<c>V</c>) the baseline. Because <see cref="PdfLetter"/> cannot be
///         constructed outside PdfKitCore, <see cref="Create"/> also builds glyphs directly from frame values, so tests
///         can state edge cases (ligatures, combining marks, degenerate boxes) without a PDF.
///     </para>
///     <para>
///         Every value is sanitized on creation: coordinates are finite and within ±<see cref="MaxCoordinate"/>, the
///         box is ordered (<c>U0</c> ≤ <c>U1</c>, <c>V0</c> ≤ <c>V1</c>), and the size is within
///         [<see cref="MinSize"/>, <see cref="MaxSize"/>], so hostile letters cannot produce overflow, NaN comparisons,
///         or zero thresholds downstream. Instances are immutable and safe to share between threads.
///     </para>
/// </remarks>
internal sealed class LayoutGlyph
{
    /// <summary>
    ///     The smallest size a glyph is given, in points, so that ratio thresholds never collapse to zero.
    /// </summary>
    public const double MinSize = 0.1;

    /// <summary>
    ///     The largest size a glyph is given, in points; larger sizes are clamped.
    /// </summary>
    public const double MaxSize = 100_000.0;

    /// <summary>
    ///     The largest absolute coordinate a glyph keeps, in display units; larger values are clamped.
    /// </summary>
    public const double MaxCoordinate = 10_000_000.0;

    /// <summary>
    ///     The smallest advance length, as a ratio of the size, from which the direction is taken from the advance
    ///     rather than from the letter's rotation.
    /// </summary>
    public const double MinAdvanceRatio = 1e-6;

    /// <summary>
    ///     The font descriptor flag bit that forces bold rendering (bit 19, ForceBold, ISO 32000-2 Table 121).
    /// </summary>
    private const int ForceBoldFlag = 1 << 18;

    /// <summary>
    ///     The smallest descriptor weight that counts as bold (600, semibold).
    /// </summary>
    private const double BoldWeight = 600.0;

    /// <summary>
    ///     The length of a subset tag (six uppercase letters) before its plus sign.
    /// </summary>
    private const int SubsetTagLength = 6;

    /// <summary>
    ///     The font name fragment that cancels the <c>Mono</c> mark (a Monotype face is not a monospace face).
    /// </summary>
    private const string MonotypeName = "Monotype";

    /// <summary>
    ///     The fewest letters of one font on a page from which the width test can recognize a monospace font.
    /// </summary>
    private const int MonospaceMinLetters = 16;

    /// <summary>
    ///     The fewest distinct characters of one font on a page from which the width test can recognize a monospace font.
    /// </summary>
    private const int MonospaceMinDistinct = 5;

    /// <summary>
    ///     The largest spread of the advances of a font, as a ratio of their median, that the width test accepts as
    ///     one width.
    /// </summary>
    private const double MonospaceMaxSpread = 0.02;

    /// <summary>
    ///     The characters that are narrow in a proportional font; the width test needs one of them.
    /// </summary>
    private const string NarrowCharacters = "iljI1.,:;'|!";

    /// <summary>
    ///     The characters that are wide in a proportional font; the width test needs one of them.
    /// </summary>
    private const string WideCharacters = "mwMW@";

    /// <summary>
    ///     Font name fragments that mark a bold font when the descriptor does not say so.
    /// </summary>
    private static readonly string[] BoldNameMarks = ["Bold", "Black", "Heavy", "Demi"];

    /// <summary>
    ///     Font name fragments that mark an italic font when the descriptor does not say so.
    /// </summary>
    private static readonly string[] ItalicNameMarks = ["Italic", "Oblique"];

    /// <summary>
    ///     Font name fragments that mark a monospace font when neither the descriptor nor the standard font says so.
    /// </summary>
    private static readonly string[] MonospaceNameMarks =
    [
        "Courier", "Mono", "Consolas", "Menlo", "Typewriter", "Inconsolata", "LucidaConsole", "SourceCode", "FiraCode",
        "Cousine", "Andale", "LetterGothic",
    ];

    /// <summary>
    ///     Initializes a new instance of the <see cref="LayoutGlyph"/> class; use <see cref="Create"/> or
    ///     <see cref="From"/>, which sanitize the values.
    /// </summary>
    private LayoutGlyph()
    {
    }

    /// <summary>
    ///     Gets the letter the glyph was projected from, or null for a glyph built directly from frame values.
    /// </summary>
    public PdfLetter? Letter { get; private init; }

    /// <summary>
    ///     Gets the position of the letter in content order (its index in the page's extracted letters), used as the
    ///     final tie-breaker of every sort so results never depend on input order.
    /// </summary>
    public int ContentIndex { get; private init; }

    /// <summary>
    ///     Gets the decoded text of the letter: one or more characters (a ligature gives several), an empty string
    ///     for a glyph with no text, or null when the font maps the glyph to no text.
    /// </summary>
    public string? Text { get; private init; }

    /// <summary>
    ///     Gets the replacement text of the outermost <c>/ActualText</c> span the letter lies in, or null.
    /// </summary>
    public string? ActualText { get; private init; }

    /// <summary>
    ///     Gets the number of the outermost <c>/ActualText</c> span the letter lies in, or null.
    /// </summary>
    public int? ActualTextSpan { get; private init; }

    /// <summary>
    ///     Gets the exact direction of the letter's baseline in display degrees clockwise, in [0, 360).
    /// </summary>
    public double Direction { get; private init; }

    /// <summary>
    ///     Gets the frame of the direction bucket the letter falls in; letters of one frame can share words and lines.
    /// </summary>
    public TextFrame Frame { get; private init; }

    /// <summary>
    ///     Gets the start of the glyph box along the baseline, in frame coordinates.
    /// </summary>
    public double U0 { get; private init; }

    /// <summary>
    ///     Gets the end of the glyph box along the baseline, in frame coordinates; at least <see cref="U0"/>.
    /// </summary>
    public double U1 { get; private init; }

    /// <summary>
    ///     Gets the top of the glyph box across the baseline, in frame coordinates.
    /// </summary>
    public double V0 { get; private init; }

    /// <summary>
    ///     Gets the bottom of the glyph box across the baseline, in frame coordinates; at least <see cref="V0"/>.
    /// </summary>
    public double V1 { get; private init; }

    /// <summary>
    ///     Gets the position of the baseline across the text direction, in frame coordinates.
    /// </summary>
    public double Baseline { get; private init; }

    /// <summary>
    ///     Gets the effective size of the letter in points (its font size scaled by the text and current matrices),
    ///     within [<see cref="MinSize"/>, <see cref="MaxSize"/>]; every distance threshold is a ratio of it.
    /// </summary>
    public double Size { get; private init; }

    /// <summary>
    ///     Gets the font name without a subset tag, or an empty string when unknown.
    /// </summary>
    public string FontName { get; private init; } = string.Empty;

    /// <summary>
    ///     Gets a value indicating whether the font is bold.
    /// </summary>
    public bool IsBold { get; private init; }

    /// <summary>
    ///     Gets a value indicating whether the font is italic or oblique.
    /// </summary>
    public bool IsItalic { get; private init; }

    /// <summary>
    ///     Gets a value indicating whether the font is monospace (fixed pitch), by the rules of
    ///     <see cref="IsMonospaceFont"/> and, for a font those rules do not recognize, the width test of
    ///     <see cref="Project"/>.
    /// </summary>
    public bool IsMonospace { get; private init; }

    /// <summary>
    ///     Gets the number of the outermost <c>/Artifact</c> marked-content sequence the letter lies in, counted in
    ///     content order from 0, or null when the letter is not an artifact.
    /// </summary>
    public int? ArtifactSequence { get; private init; }

    /// <summary>
    ///     Gets the <c>/Subtype</c> of that artifact sequence (for example <c>Header</c>, <c>Footer</c>, or
    ///     <c>Watermark</c>), or null when it has none or the letter is not an artifact.
    /// </summary>
    public string? ArtifactSubtype { get; private init; }

    /// <summary>
    ///     Gets the bounds of the letter in display space.
    /// </summary>
    public PdfDisplayRectangle DisplayBounds { get; private init; }

    /// <summary>
    ///     Gets a value indicating whether the letter's own text is whitespace only (an explicit space).
    /// </summary>
    public bool IsWhitespace { get; private init; }

    /// <summary>
    ///     Gets a value indicating whether the letter's own text consists only of combining marks (Unicode
    ///     non-spacing or enclosing marks), which belong to the letter they are drawn over.
    /// </summary>
    public bool IsCombiningMark { get; private init; }

    /// <summary>
    ///     Gets a value indicating whether the letter lies in an artifact.
    /// </summary>
    public bool IsArtifact => ArtifactSequence is not null;

    /// <summary>
    ///     Gets the reasons the letter is hidden from a reader or may be (<see cref="PdfHiddenReasons.None"/> for a
    ///     letter with none).
    /// </summary>
    public PdfHiddenReasons HiddenReasons { get; private init; }

    /// <summary>
    ///     Gets a value indicating whether the letter is hidden from a reader: some definite reason applies.
    /// </summary>
    public bool IsHidden => (HiddenReasons & PdfHiddenReasons.Definite) != 0;

    /// <summary>
    ///     Gets a value indicating whether the letter's visibility is undetermined: it is not hidden and has an
    ///     undetermined reason.
    /// </summary>
    internal bool IsVisibilityUndetermined => !IsHidden && (HiddenReasons & PdfHiddenReasons.Undetermined) != 0;

    /// <summary>
    ///     Gets the extent of the glyph box along the baseline.
    /// </summary>
    public double Width => U1 - U0;

    /// <summary>
    ///     Gets the extent of the glyph box across the baseline.
    /// </summary>
    public double Height => V1 - V0;

    /// <summary>
    ///     Projects the letters of a page, in content order, into the frames of their directions.
    /// </summary>
    /// <remarks>
    ///     Each letter's content index is its position in <paramref name="letters"/>. Artifact sequences are numbered
    ///     in content order by the identity of their outermost <c>/Artifact</c> marked-content sequence, so all the
    ///     letters of one artifact share one number.
    /// </remarks>
    /// <param name="page">The page the letters were extracted from; its display transformation is used. Must not be null.</param>
    /// <param name="letters">The letters in content order; must not be null or hold null.</param>
    /// <param name="directionTolerance">The width of a direction bucket in degrees; must be finite and greater than 0.</param>
    /// <param name="cancellationToken">The token that cancels the projection; polled every 1,024 letters.</param>
    /// <returns>One glyph per letter, in the same order.</returns>
    /// <exception cref="ArgumentNullException">Thrown when an argument or a letter is null.</exception>
    /// <exception cref="ArgumentOutOfRangeException">Thrown when <paramref name="directionTolerance"/> is not finite and positive.</exception>
    /// <exception cref="OperationCanceledException">Thrown when <paramref name="cancellationToken"/> is cancelled.</exception>
    public static IReadOnlyList<LayoutGlyph> Project(
        PdfPage page,
        IReadOnlyList<PdfLetter> letters,
        double directionTolerance,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(page);
        ArgumentNullException.ThrowIfNull(letters);
        cancellationToken.ThrowIfCancellationRequested();

        // Number artifact sequences by the identity of their outermost /Artifact marked content
        var sequences = new Dictionary<PdfMarkedContent, int>(ReferenceEqualityComparer.Instance);
        var display = page.DisplayTransform;
        var monospaceFonts = FindMonospaceByWidth(letters, cancellationToken);
        var glyphs = new LayoutGlyph[letters.Count];
        for (var index = 0; index < letters.Count; index++)
        {
            if ((index & 0x3FF) == 0x3FF)
            {
                cancellationToken.ThrowIfCancellationRequested();
            }

            var letter = letters[index] ?? throw new ArgumentNullException(nameof(letters), "A letter is null.");
            int? sequence = null;
            if (FindArtifact(letter.MarkedContent) is { } artifact)
            {
                if (!sequences.TryGetValue(artifact, out var number))
                {
                    number = sequences.Count;
                    sequences.Add(artifact, number);
                }

                sequence = number;
            }

            glyphs[index] = From(letter, index, display, directionTolerance, sequence, monospaceFonts.Contains(letter.Font));
        }

        return glyphs;
    }

    /// <summary>
    ///     Projects one letter into the frame of its direction.
    /// </summary>
    /// <remarks>
    ///     <para>
    ///         The direction is the angle of the letter's advance (origin to end point) in display space, which is
    ///         right for horizontal, rotated, mirrored, and vertical writing alike; when the advance is shorter than
    ///         <see cref="MinAdvanceRatio"/> times the size (a zero-width glyph), the letter's own
    ///         <see cref="PdfLetter.Rotation"/> is used instead. The direction is then rounded to
    ///         <paramref name="directionTolerance"/> to choose the frame.
    ///     </para>
    ///     <para>
    ///         The glyph box is the bounding box of the letter's quadrilateral in that frame, the baseline is the
    ///         frame position of its origin, and the size is <see cref="PdfLetter.PointSize"/>, falling back to the
    ///         box height when the point size is not usable.
    ///     </para>
    /// </remarks>
    /// <param name="letter">The letter; must not be null.</param>
    /// <param name="contentIndex">The position of the letter in content order.</param>
    /// <param name="display">The display transformation of the letter's page.</param>
    /// <param name="directionTolerance">The width of a direction bucket in degrees; must be finite and greater than 0.</param>
    /// <param name="artifactSequence">The number of the letter's artifact sequence, or null when it is not an artifact.</param>
    /// <param name="monospaceByWidth">Whether the width test (see <see cref="FindMonospaceByWidth"/>) found the letter's font monospace; the descriptor, standard font, and name rules apply either way.</param>
    /// <returns>The glyph.</returns>
    /// <exception cref="ArgumentNullException">Thrown when <paramref name="letter"/> is null.</exception>
    /// <exception cref="ArgumentOutOfRangeException">Thrown when <paramref name="directionTolerance"/> is not finite and positive.</exception>
    public static LayoutGlyph From(
        PdfLetter letter,
        int contentIndex,
        PdfMatrix display,
        double directionTolerance,
        int? artifactSequence,
        bool monospaceByWidth = false)
    {
        ArgumentNullException.ThrowIfNull(letter);

        // Find the direction from the advance in display space, or from the rotation for a zero advance
        var origin = display.Transform(letter.Origin.X, letter.Origin.Y);
        var end = display.Transform(letter.EndPoint.X, letter.EndPoint.Y);
        var size = double.IsFinite(letter.PointSize) && letter.PointSize > 0.0 ? letter.PointSize : MinSize;
        var direction = ResolveDirection(end.X - origin.X, end.Y - origin.Y, size, letter.Rotation);
        var frame = TextFrame.FromDirection(direction, directionTolerance);

        // Bound the quadrilateral in the frame
        var quad = letter.Quad;
        var corners = new[]
        {
            ToFrame(frame, display, quad.BottomLeft),
            ToFrame(frame, display, quad.BottomRight),
            ToFrame(frame, display, quad.TopRight),
            ToFrame(frame, display, quad.TopLeft),
        };
        var baseline = frame.ToFrame(origin.X, origin.Y).V;

        // Read the font style and the artifact subtype
        var fontName = StripSubsetTag(letter.Font.BaseFontName);
        var descriptor = letter.Font.Descriptor;
        var subtype = FindArtifact(letter.MarkedContent)?.Properties?.Get("Subtype") as PdfName;

        // Build the sanitized glyph, keeping the letter's own display bounds
        return Create(
            letter.Text,
            frame,
            corners.Min(corner => corner.U),
            corners.Min(corner => corner.V),
            corners.Max(corner => corner.U),
            corners.Max(corner => corner.V),
            baseline,
            letter.PointSize,
            contentIndex,
            direction: direction,
            fontName: fontName,
            isBold: IsBoldFont(descriptor, fontName),
            isItalic: IsItalicFont(descriptor, fontName),
            isMonospace: monospaceByWidth || IsMonospaceFont(letter.Font),
            actualText: letter.ActualText,
            actualTextSpan: letter.ActualTextSpan,
            artifactSequence: artifactSequence,
            artifactSubtype: artifactSequence is null ? null : subtype?.Value,
            letter: letter,
            displayBounds: letter.DisplayBounds,
            hiddenReasons: letter.HiddenReasons);
    }

    /// <summary>
    ///     Builds a glyph directly from frame values, sanitizing every value.
    /// </summary>
    /// <remarks>
    ///     Non-finite coordinates become 0 (NaN) or ±<see cref="MaxCoordinate"/> (infinities), coordinates beyond
    ///     ±<see cref="MaxCoordinate"/> are clamped, a reversed box is reordered, and a size that is not finite or below
    ///     <see cref="MinSize"/> falls back to the box height and then to <see cref="MinSize"/>; a size above
    ///     <see cref="MaxSize"/> is clamped. Given display bounds are bounded to ±<see cref="MaxCoordinate"/> too. When <paramref name="displayBounds"/> is null, the display bounds are those
    ///     of the frame box.
    /// </remarks>
    /// <param name="text">The text of the letter, or null when it has none.</param>
    /// <param name="frame">The frame of the glyph's direction bucket.</param>
    /// <param name="u0">The start of the box along the baseline.</param>
    /// <param name="v0">The top of the box across the baseline.</param>
    /// <param name="u1">The end of the box along the baseline.</param>
    /// <param name="v1">The bottom of the box across the baseline.</param>
    /// <param name="baseline">The baseline position across the text direction.</param>
    /// <param name="size">The size in points.</param>
    /// <param name="contentIndex">The position in content order.</param>
    /// <param name="direction">The exact direction in degrees, or null to use the frame's angle.</param>
    /// <param name="fontName">The font name without subset tag; null is treated as empty.</param>
    /// <param name="isBold">Whether the font is bold.</param>
    /// <param name="isItalic">Whether the font is italic.</param>
    /// <param name="actualText">The replacement text of the outermost span, or null.</param>
    /// <param name="actualTextSpan">The number of the outermost replacement span, or null.</param>
    /// <param name="artifactSequence">The number of the artifact sequence, or null.</param>
    /// <param name="artifactSubtype">The artifact subtype, or null.</param>
    /// <param name="letter">The source letter, or null.</param>
    /// <param name="displayBounds">The display bounds, bounded to ±<see cref="MaxCoordinate"/>, or null to derive them from the frame box.</param>
    /// <param name="hiddenReasons">The reasons the glyph is hidden from a reader.</param>
    /// <param name="isMonospace">Whether the glyph's font is monospace.</param>
    /// <returns>The glyph.</returns>
    [SuppressMessage("Major Code Smell", "S107:Methods should not have too many parameters",
        Justification = "An internal factory that builds a glyph from the independent values of its frame box and font; the optional values keep tests and callers short, and a parameter object would only repeat the glyph's own properties.")]
    public static LayoutGlyph Create(
        string? text,
        TextFrame frame,
        double u0,
        double v0,
        double u1,
        double v1,
        double baseline,
        double size,
        int contentIndex,
        double? direction = null,
        string? fontName = null,
        bool isBold = false,
        bool isItalic = false,
        string? actualText = null,
        int? actualTextSpan = null,
        int? artifactSequence = null,
        string? artifactSubtype = null,
        PdfLetter? letter = null,
        PdfDisplayRectangle? displayBounds = null,
        PdfHiddenReasons hiddenReasons = PdfHiddenReasons.None,
        bool isMonospace = false)
    {
        // Sanitize the box and keep it ordered
        var startU = Clamp(u0);
        var endU = Clamp(u1);
        var top = Clamp(v0);
        var bottom = Clamp(v1);
        (startU, endU) = startU <= endU ? (startU, endU) : (endU, startU);
        (top, bottom) = top <= bottom ? (top, bottom) : (bottom, top);

        // Fall back to the box height for an unusable size, then bound it
        var effectiveSize = double.IsFinite(size) && size >= MinSize ? size : bottom - top;
        effectiveSize = Math.Clamp(double.IsFinite(effectiveSize) ? effectiveSize : MinSize, MinSize, MaxSize);

        return new LayoutGlyph
        {
            Letter = letter,
            ContentIndex = contentIndex,
            Text = text,
            ActualText = actualText,
            ActualTextSpan = actualTextSpan,
            Direction = TextFrame.Normalize(direction ?? frame.Angle),
            Frame = frame,
            U0 = startU,
            U1 = endU,
            V0 = top,
            V1 = bottom,
            Baseline = Clamp(baseline),
            Size = effectiveSize,
            FontName = fontName ?? string.Empty,
            IsBold = isBold,
            IsItalic = isItalic,
            IsMonospace = isMonospace,
            ArtifactSequence = artifactSequence,
            ArtifactSubtype = artifactSubtype,
            DisplayBounds = displayBounds is { } given ? SanitizeBounds(given) : frame.ToDisplayRectangle(startU, top, endU, bottom),
            IsWhitespace = !string.IsNullOrEmpty(text) && text.All(char.IsWhiteSpace),
            IsCombiningMark = !string.IsNullOrEmpty(text) && text.All(IsMark),
            HiddenReasons = hiddenReasons,
        };
    }

    /// <summary>
    ///     Chooses a letter's direction from its advance vector, or from its rotation when the advance is degenerate.
    /// </summary>
    /// <param name="dx">The advance along display x.</param>
    /// <param name="dy">The advance along display y (downward).</param>
    /// <param name="size">The letter size, which scales the degenerate-advance threshold.</param>
    /// <param name="rotation">The letter's rotation in display degrees clockwise, used for a degenerate advance.</param>
    /// <returns>The direction in display degrees clockwise, in [0, 360).</returns>
    public static double ResolveDirection(double dx, double dy, double size, double rotation)
    {
        // A usable advance gives the direction the text actually runs in, including vertical writing
        var length = Math.Sqrt((dx * dx) + (dy * dy));
        var threshold = MinAdvanceRatio * (double.IsFinite(size) && size > 0.0 ? size : MinSize);
        if (double.IsFinite(length) && length > threshold)
        {
            return TextFrame.Normalize(Math.Atan2(dy, dx) * 180.0 / Math.PI);
        }

        // A zero-width glyph has no advance, so fall back to the rotation of its text space
        return TextFrame.Normalize(rotation);
    }

    /// <summary>
    ///     Removes the subset tag (six uppercase letters and a plus sign) from a font name.
    /// </summary>
    /// <param name="name">The font name; null is treated as empty.</param>
    /// <returns>The name without the tag, or the name unchanged when it has none.</returns>
    public static string StripSubsetTag(string? name)
    {
        // A subset tag is exactly six uppercase ASCII letters followed by a plus sign
        if (string.IsNullOrEmpty(name) || name.Length <= SubsetTagLength || name[SubsetTagLength] != '+')
        {
            return name ?? string.Empty;
        }

        return name.Take(SubsetTagLength).All(character => character is >= 'A' and <= 'Z')
            ? name[(SubsetTagLength + 1)..]
            : name;
    }

    /// <summary>
    ///     Decides whether a font is bold from its descriptor and, failing that, its name.
    /// </summary>
    /// <remarks>
    ///     Bold when the descriptor weight is at least 600, when its ForceBold flag is set, or when the name contains
    ///     <c>Bold</c>, <c>Black</c>, <c>Heavy</c>, or <c>Demi</c> (ignoring case); the standard fonts have no
    ///     descriptor, so their names decide.
    /// </remarks>
    /// <param name="descriptor">The font descriptor, or null.</param>
    /// <param name="fontName">The font name without subset tag; null is treated as empty.</param>
    /// <returns>True when the font is bold.</returns>
    public static bool IsBoldFont(PdfFontDescriptor? descriptor, string? fontName) =>
        descriptor?.FontWeight is >= BoldWeight ||
        (descriptor is not null && (descriptor.Flags & ForceBoldFlag) != 0) ||
        ContainsAny(fontName, BoldNameMarks);

    /// <summary>
    ///     Decides whether a font is italic from its descriptor and, failing that, its name.
    /// </summary>
    /// <remarks>
    ///     Italic when the descriptor's italic flag is set, when its italic angle is a finite value other than 0, or
    ///     when the name contains <c>Italic</c> or <c>Oblique</c> (ignoring case).
    /// </remarks>
    /// <param name="descriptor">The font descriptor, or null.</param>
    /// <param name="fontName">The font name without subset tag; null is treated as empty.</param>
    /// <returns>True when the font is italic.</returns>
    public static bool IsItalicFont(PdfFontDescriptor? descriptor, string? fontName) =>
        descriptor?.IsItalic == true ||
        (descriptor is not null && double.IsFinite(descriptor.ItalicAngle) && descriptor.ItalicAngle is not 0) ||
        ContainsAny(fontName, ItalicNameMarks);

    /// <summary>
    ///     Decides whether a font is monospace (fixed pitch) from its descriptor, its standard font, and its name.
    /// </summary>
    /// <remarks>
    ///     Monospace, in this order, when the descriptor's fixed-pitch flag is set, when the font is one of the four
    ///     Courier standard fonts, or when the name (subset tag removed) contains <c>Courier</c>, <c>Mono</c>,
    ///     <c>Consolas</c>, <c>Menlo</c>, <c>Typewriter</c>, <c>Inconsolata</c>, <c>LucidaConsole</c>,
    ///     <c>SourceCode</c>, <c>FiraCode</c>, <c>Cousine</c>, <c>Andale</c>, or <c>LetterGothic</c> (ignoring case and
    ///     spaces;
    ///     <c>Monotype</c> alone does not count as <c>Mono</c>). The width test of <see cref="FindMonospaceByWidth"/>
    ///     adds fonts these rules do not recognize.
    /// </remarks>
    /// <param name="font">The font of a letter; must not be null.</param>
    /// <returns>True when the font is monospace by these rules.</returns>
    public static bool IsMonospaceFont(PdfDocumentFont font)
    {
        ArgumentNullException.ThrowIfNull(font);
        if (font.Descriptor?.IsFixedPitch == true ||
            font.StandardFont is PdfStandardFontName.Courier or PdfStandardFontName.CourierBold
                or PdfStandardFontName.CourierOblique or PdfStandardFontName.CourierBoldOblique)
        {
            return true;
        }

        // Check the name marks on the name without a subset tag and spaces, ignoring a Monotype foundry name
        var name = StripSubsetTag(font.BaseFontName)
            .Replace(MonotypeName, string.Empty, StringComparison.OrdinalIgnoreCase)
            .Replace(" ", string.Empty, StringComparison.Ordinal);
        return ContainsAny(name, MonospaceNameMarks);
    }

    /// <summary>
    ///     Finds the fonts of a page's letters that are monospace only by the widths of their letters.
    /// </summary>
    /// <remarks>
    ///     A font that <see cref="IsMonospaceFont"/> does not recognize is promoted when its letters with a single
    ///     visible character and a positive advance (the distance from origin to end point divided by the point size,
    ///     which cancels scaling, character spacing, and horizontal scaling) number at least 16 and have at least 5
    ///     distinct characters, include at least one narrow character (<c>i l j I 1 . , : ; ' | !</c>) and at least one wide
    ///     character (<c>m w M W @</c>), and their advances differ by at most 2 percent of their median
    ///     ((max − min) / median). A font without both a narrow and a wide sample is never promoted.
    /// </remarks>
    /// <param name="letters">The letters of a page; a null letter is skipped.</param>
    /// <param name="cancellationToken">The token that cancels the scan; polled every 1,024 letters.</param>
    /// <returns>The fonts, compared by reference, that the width test found monospace.</returns>
    /// <exception cref="OperationCanceledException">Thrown when <paramref name="cancellationToken"/> is cancelled.</exception>
    public static HashSet<PdfDocumentFont> FindMonospaceByWidth(IReadOnlyList<PdfLetter> letters, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(letters);

        // Collect the advances and characters of the letters of each font that the other rules do not recognize
        var samples = new Dictionary<PdfDocumentFont, WidthSample>(ReferenceEqualityComparer.Instance);
        var known = new Dictionary<PdfDocumentFont, bool>(ReferenceEqualityComparer.Instance);
        for (var index = 0; index < letters.Count; index++)
        {
            if ((index & 0x3FF) == 0x3FF)
            {
                cancellationToken.ThrowIfCancellationRequested();
            }

            if (letters[index] is not { } letter || letter.Text is not { Length: 1 } text || char.IsWhiteSpace(text[0]))
            {
                continue;
            }

            // Skip the fonts the descriptor, standard font, and name rules already decide, and the unusable advances
            if (!known.TryGetValue(letter.Font, out var isKnown))
            {
                isKnown = IsMonospaceFont(letter.Font);
                known[letter.Font] = isKnown;
            }

            var advance = Math.Sqrt(Math.Pow(letter.EndPoint.X - letter.Origin.X, 2) + Math.Pow(letter.EndPoint.Y - letter.Origin.Y, 2)) / letter.PointSize;
            if (isKnown || !double.IsFinite(advance) || advance <= 0.0)
            {
                continue;
            }

            if (!samples.TryGetValue(letter.Font, out var sample))
            {
                sample = new WidthSample();
                samples[letter.Font] = sample;
            }

            sample.Add(text[0], advance);
        }

        return new HashSet<PdfDocumentFont>(
            samples.Where(entry => entry.Value.IsMonospace()).Select(entry => entry.Key),
            ReferenceEqualityComparer.Instance);
    }

    /// <summary>
    ///     Finds the outermost <c>/Artifact</c> marked-content sequence around a letter's innermost sequence.
    /// </summary>
    /// <param name="markedContent">The innermost marked-content sequence of the letter, or null.</param>
    /// <returns>The outermost artifact sequence, or null when the letter lies in none.</returns>
    public static PdfMarkedContent? FindArtifact(PdfMarkedContent? markedContent)
    {
        // Walk outward and remember the last (outermost) artifact seen
        PdfMarkedContent? artifact = null;
        for (var current = markedContent; current is not null; current = current.Parent)
        {
            if (current.Tag.Value == "Artifact")
            {
                artifact = current;
            }
        }

        return artifact;
    }

    /// <summary>
    ///     Returns a readable form of the glyph for diagnostics.
    /// </summary>
    /// <returns>The text and frame box.</returns>
    public override string ToString() =>
        string.Create(CultureInfo.InvariantCulture, $"'{Text}' #{ContentIndex} {Frame} [{U0} {V0} {U1} {V1}]");

    /// <summary>
    ///     Maps a page-space point through the display transformation into a frame.
    /// </summary>
    /// <param name="frame">The frame.</param>
    /// <param name="display">The page's display transformation.</param>
    /// <param name="point">The page-space point.</param>
    /// <returns>The frame coordinates.</returns>
    private static (double U, double V) ToFrame(TextFrame frame, PdfMatrix display, PdfPoint point)
    {
        var shown = display.Transform(point.X, point.Y);
        return frame.ToFrame(shown.X, shown.Y);
    }

    /// <summary>
    ///     Bounds a coordinate to ±<see cref="MaxCoordinate"/>, mapping NaN to 0.
    /// </summary>
    /// <param name="value">The coordinate.</param>
    /// <returns>The bounded coordinate.</returns>
    private static double Clamp(double value) =>
        double.IsNaN(value) ? 0.0 : Math.Clamp(value, -MaxCoordinate, MaxCoordinate);

    /// <summary>
    ///     Bounds the coordinates of display bounds given by a letter, which may be finite but enormous.
    /// </summary>
    /// <param name="bounds">The display bounds.</param>
    /// <returns>The bounds with every edge within ±<see cref="MaxCoordinate"/>.</returns>
    private static PdfDisplayRectangle SanitizeBounds(PdfDisplayRectangle bounds)
    {
        var left = Clamp(bounds.X);
        var top = Clamp(bounds.Y);
        var right = Math.Max(left, Clamp(bounds.Right));
        var bottom = Math.Max(top, Clamp(bounds.Bottom));
        return new PdfDisplayRectangle(left, top, right - left, bottom - top);
    }

    /// <summary>
    ///     Decides whether a character is a combining mark that is drawn over the previous letter.
    /// </summary>
    /// <param name="character">The character.</param>
    /// <returns>True for non-spacing and enclosing marks.</returns>
    private static bool IsMark(char character) =>
        CharUnicodeInfo.GetUnicodeCategory(character) is UnicodeCategory.NonSpacingMark or UnicodeCategory.EnclosingMark;

    /// <summary>
    ///     Decides whether a name contains any of a set of fragments, ignoring case.
    /// </summary>
    /// <param name="name">The name; null is treated as empty.</param>
    /// <param name="fragments">The fragments.</param>
    /// <returns>True when a fragment occurs in the name.</returns>
    private static bool ContainsAny(string? name, string[] fragments) =>
        !string.IsNullOrEmpty(name) && fragments.Any(fragment => name.Contains(fragment, StringComparison.OrdinalIgnoreCase));

    /// <summary>
    ///     The advances and characters of the letters of one font, for the width test of <see cref="FindMonospaceByWidth"/>.
    /// </summary>
    private sealed class WidthSample
    {
        /// <summary>
        ///     The advances of the letters, as ratios of their size.
        /// </summary>
        private readonly List<double> _advances = [];

        /// <summary>
        ///     The distinct characters of the letters.
        /// </summary>
        private readonly HashSet<char> _characters = [];

        /// <summary>
        ///     Adds a letter.
        /// </summary>
        /// <param name="character">The character of the letter.</param>
        /// <param name="advance">The advance of the letter, as a ratio of its size; finite and positive.</param>
        public void Add(char character, double advance)
        {
            _advances.Add(advance);
            _characters.Add(character);
        }

        /// <summary>
        ///     Decides whether the letters all have one width (see <see cref="FindMonospaceByWidth"/> for the rule).
        /// </summary>
        /// <returns>True when the font is monospace by its letter widths.</returns>
        public bool IsMonospace()
        {
            // Need enough letters and characters, and both a narrow and a wide character to tell a fixed width apart
            if (_advances.Count < MonospaceMinLetters ||
                _characters.Count < MonospaceMinDistinct ||
                !_characters.Any(character => NarrowCharacters.Contains(character)) ||
                !_characters.Any(character => WideCharacters.Contains(character)))
            {
                return false;
            }

            // Accept a spread of at most 2 percent of the median advance
            return (_advances.Max() - _advances.Min()) <= MonospaceMaxSpread * LayoutGeometry.Median(_advances);
        }
    }
}
