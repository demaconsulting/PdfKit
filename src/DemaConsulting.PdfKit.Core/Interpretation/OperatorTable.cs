using DemaConsulting.PdfKit.Objects;

namespace DemaConsulting.PdfKit.Interpretation;

/// <summary>
///     The operator families of ISO 32000-2 Table 50, by which the interpreter dispatches operations to its partial
///     files.
/// </summary>
internal enum OperatorFamily
{
    /// <summary>General graphics state: <c>q Q cm w J j M d ri i gs</c>.</summary>
    GraphicsState,

    /// <summary>Color: <c>CS cs SC SCN sc scn G g RG rg K k</c>.</summary>
    Color,

    /// <summary>Path construction: <c>m l c v y h re</c>.</summary>
    PathConstruction,

    /// <summary>Path painting: <c>S s f F f* B B* b b* n</c>.</summary>
    PathPainting,

    /// <summary>Clipping paths: <c>W W*</c>.</summary>
    Clipping,

    /// <summary>Text objects: <c>BT ET</c>.</summary>
    TextObject,

    /// <summary>Text state: <c>Tc Tw Tz TL Tf Tr Ts</c>.</summary>
    TextState,

    /// <summary>Text positioning: <c>Td TD Tm T*</c>.</summary>
    TextPositioning,

    /// <summary>Text showing: <c>Tj TJ ' "</c>.</summary>
    TextShowing,

    /// <summary>Type 3 fonts: <c>d0 d1</c>.</summary>
    Type3Glyph,

    /// <summary>XObjects: <c>Do</c>.</summary>
    XObject,

    /// <summary>Inline images: <c>BI</c> (with its data, as one operation).</summary>
    InlineImage,

    /// <summary>Shading patterns: <c>sh</c>.</summary>
    Shading,

    /// <summary>Marked content: <c>MP DP BMC BDC EMC</c>.</summary>
    MarkedContent,

    /// <summary>Compatibility: <c>BX EX</c>.</summary>
    Compatibility,
}

/// <summary>
///     The type an operand of an operator must have.
/// </summary>
internal enum OperandKind
{
    /// <summary>An integer or real number.</summary>
    Number,

    /// <summary>A name.</summary>
    Name,

    /// <summary>A string.</summary>
    String,

    /// <summary>An array.</summary>
    Array,

    /// <summary>A property list: a dictionary, or a name of the resources' <c>/Properties</c> dictionary.</summary>
    PropertyList,
}

/// <summary>
///     The outcome of checking an operation's operands against its operator's signature.
/// </summary>
internal enum OperandCheck
{
    /// <summary>The operands match.</summary>
    Valid,

    /// <summary>There are more operands than the signature takes; the last ones match and are used.</summary>
    TooMany,

    /// <summary>There are too few operands, or one has the wrong type; the operation is skipped.</summary>
    Invalid,
}

/// <summary>
///     The family and operand signature of one operator.
/// </summary>
/// <param name="Family">The family the operator belongs to.</param>
/// <param name="Operands">The operand types in order; empty for operators without operands.</param>
/// <param name="ColorComponents">
///     Whether the operator takes color components instead of a fixed signature: as many numbers as the current color
///     space has components, up to 32 (<c>sc</c>, <c>SC</c>), or up to 32 numbers followed by an optional pattern
///     name (<c>scn</c>, <c>SCN</c>).
/// </param>
/// <param name="PatternName">Whether a trailing pattern name is allowed (<c>scn</c>, <c>SCN</c>).</param>
internal sealed record OperatorInfo(OperatorFamily Family, OperandKind[] Operands, bool ColorComponents = false, bool PatternName = false);

/// <summary>
///     The table of operators ISO 32000-2 defines, with their families and operand signatures, and the operand rules
///     of content interpretation.
/// </summary>
/// <remarks>
///     <para>
///         Real content often has extra or missing operands. The rules follow mainstream readers: when there are more
///         operands than the signature takes, the last ones are used (the extra ones are leftovers of a damaged
///         operation); when there are too few, or one of the used ones has the wrong type, the operation is skipped.
///         Both cases are reported by the interpreter.
///     </para>
///     <para>
///         Stateless and thread-safe.
///     </para>
/// </remarks>
internal static class OperatorTable
{
    /// <summary>
    ///     The most color components a color operator takes: DeviceN spaces have at most 32 (ISO 32000-2 Annex C).
    /// </summary>
    internal const int MaxColorComponents = 32;

    /// <summary>
    ///     The component limit that stands for a color space whose component count is not known: every number is a
    ///     component, with no fixed limit.
    /// </summary>
    internal const int UnknownComponentCount = int.MaxValue;

    /// <summary>
    ///     Shorthand for a signature of one number.
    /// </summary>
    private static readonly OperandKind[] OneNumber = [OperandKind.Number];

    /// <summary>
    ///     Shorthand for a signature of two numbers.
    /// </summary>
    private static readonly OperandKind[] TwoNumbers = [OperandKind.Number, OperandKind.Number];

    /// <summary>
    ///     Shorthand for a signature of three numbers.
    /// </summary>
    private static readonly OperandKind[] ThreeNumbers = [OperandKind.Number, OperandKind.Number, OperandKind.Number];

    /// <summary>
    ///     Shorthand for a signature of four numbers.
    /// </summary>
    private static readonly OperandKind[] FourNumbers = [OperandKind.Number, OperandKind.Number, OperandKind.Number, OperandKind.Number];

    /// <summary>
    ///     Shorthand for a signature of six numbers.
    /// </summary>
    private static readonly OperandKind[] SixNumbers =
        [OperandKind.Number, OperandKind.Number, OperandKind.Number, OperandKind.Number, OperandKind.Number, OperandKind.Number];

    /// <summary>
    ///     Shorthand for a signature of one name.
    /// </summary>
    private static readonly OperandKind[] OneName = [OperandKind.Name];

    /// <summary>
    ///     Shorthand for an empty signature.
    /// </summary>
    private static readonly OperandKind[] None = [];

    /// <summary>
    ///     The operators by name.
    /// </summary>
    private static readonly Dictionary<string, OperatorInfo> Operators = new(StringComparer.Ordinal)
    {
        // General graphics state
        ["q"] = new(OperatorFamily.GraphicsState, None),
        ["Q"] = new(OperatorFamily.GraphicsState, None),
        ["cm"] = new(OperatorFamily.GraphicsState, SixNumbers),
        ["w"] = new(OperatorFamily.GraphicsState, OneNumber),
        ["J"] = new(OperatorFamily.GraphicsState, OneNumber),
        ["j"] = new(OperatorFamily.GraphicsState, OneNumber),
        ["M"] = new(OperatorFamily.GraphicsState, OneNumber),
        ["d"] = new(OperatorFamily.GraphicsState, [OperandKind.Array, OperandKind.Number]),
        ["ri"] = new(OperatorFamily.GraphicsState, OneName),
        ["i"] = new(OperatorFamily.GraphicsState, OneNumber),
        ["gs"] = new(OperatorFamily.GraphicsState, OneName),

        // Color
        ["CS"] = new(OperatorFamily.Color, OneName),
        ["cs"] = new(OperatorFamily.Color, OneName),
        ["SC"] = new(OperatorFamily.Color, None, ColorComponents: true),
        ["sc"] = new(OperatorFamily.Color, None, ColorComponents: true),
        ["SCN"] = new(OperatorFamily.Color, None, ColorComponents: true, PatternName: true),
        ["scn"] = new(OperatorFamily.Color, None, ColorComponents: true, PatternName: true),
        ["G"] = new(OperatorFamily.Color, OneNumber),
        ["g"] = new(OperatorFamily.Color, OneNumber),
        ["RG"] = new(OperatorFamily.Color, ThreeNumbers),
        ["rg"] = new(OperatorFamily.Color, ThreeNumbers),
        ["K"] = new(OperatorFamily.Color, FourNumbers),
        ["k"] = new(OperatorFamily.Color, FourNumbers),

        // Path construction
        ["m"] = new(OperatorFamily.PathConstruction, TwoNumbers),
        ["l"] = new(OperatorFamily.PathConstruction, TwoNumbers),
        ["c"] = new(OperatorFamily.PathConstruction, SixNumbers),
        ["v"] = new(OperatorFamily.PathConstruction, FourNumbers),
        ["y"] = new(OperatorFamily.PathConstruction, FourNumbers),
        ["h"] = new(OperatorFamily.PathConstruction, None),
        ["re"] = new(OperatorFamily.PathConstruction, FourNumbers),

        // Path painting
        ["S"] = new(OperatorFamily.PathPainting, None),
        ["s"] = new(OperatorFamily.PathPainting, None),
        ["f"] = new(OperatorFamily.PathPainting, None),
        ["F"] = new(OperatorFamily.PathPainting, None),
        ["f*"] = new(OperatorFamily.PathPainting, None),
        ["B"] = new(OperatorFamily.PathPainting, None),
        ["B*"] = new(OperatorFamily.PathPainting, None),
        ["b"] = new(OperatorFamily.PathPainting, None),
        ["b*"] = new(OperatorFamily.PathPainting, None),
        ["n"] = new(OperatorFamily.PathPainting, None),

        // Clipping
        ["W"] = new(OperatorFamily.Clipping, None),
        ["W*"] = new(OperatorFamily.Clipping, None),

        // Text objects, state, positioning, and showing
        ["BT"] = new(OperatorFamily.TextObject, None),
        ["ET"] = new(OperatorFamily.TextObject, None),
        ["Tc"] = new(OperatorFamily.TextState, OneNumber),
        ["Tw"] = new(OperatorFamily.TextState, OneNumber),
        ["Tz"] = new(OperatorFamily.TextState, OneNumber),
        ["TL"] = new(OperatorFamily.TextState, OneNumber),
        ["Tf"] = new(OperatorFamily.TextState, [OperandKind.Name, OperandKind.Number]),
        ["Tr"] = new(OperatorFamily.TextState, OneNumber),
        ["Ts"] = new(OperatorFamily.TextState, OneNumber),
        ["Td"] = new(OperatorFamily.TextPositioning, TwoNumbers),
        ["TD"] = new(OperatorFamily.TextPositioning, TwoNumbers),
        ["Tm"] = new(OperatorFamily.TextPositioning, SixNumbers),
        ["T*"] = new(OperatorFamily.TextPositioning, None),
        ["Tj"] = new(OperatorFamily.TextShowing, [OperandKind.String]),
        ["TJ"] = new(OperatorFamily.TextShowing, [OperandKind.Array]),
        ["'"] = new(OperatorFamily.TextShowing, [OperandKind.String]),
        ["\""] = new(OperatorFamily.TextShowing, [OperandKind.Number, OperandKind.Number, OperandKind.String]),

        // Type 3 glyph metrics
        ["d0"] = new(OperatorFamily.Type3Glyph, TwoNumbers),
        ["d1"] = new(OperatorFamily.Type3Glyph, SixNumbers),

        // XObjects, inline images, and shadings
        ["Do"] = new(OperatorFamily.XObject, OneName),
        ["BI"] = new(OperatorFamily.InlineImage, None),
        ["sh"] = new(OperatorFamily.Shading, OneName),

        // Marked content
        ["MP"] = new(OperatorFamily.MarkedContent, OneName),
        ["DP"] = new(OperatorFamily.MarkedContent, [OperandKind.Name, OperandKind.PropertyList]),
        ["BMC"] = new(OperatorFamily.MarkedContent, OneName),
        ["BDC"] = new(OperatorFamily.MarkedContent, [OperandKind.Name, OperandKind.PropertyList]),
        ["EMC"] = new(OperatorFamily.MarkedContent, None),

        // Compatibility sections
        ["BX"] = new(OperatorFamily.Compatibility, None),
        ["EX"] = new(OperatorFamily.Compatibility, None),
    };

    /// <summary>
    ///     Looks up an operator.
    /// </summary>
    /// <param name="operator">The operator.</param>
    /// <param name="info">The operator's family and signature, or null when ISO 32000-2 does not define it.</param>
    /// <returns><see langword="true"/> when the operator is defined.</returns>
    public static bool TryGet(string @operator, [System.Diagnostics.CodeAnalysis.NotNullWhen(true)] out OperatorInfo? info) =>
        Operators.TryGetValue(@operator, out info);

    /// <summary>
    ///     Checks operands against an operator's signature and finds the operands to use.
    /// </summary>
    /// <param name="info">The operator's signature.</param>
    /// <param name="operands">The operation's operands.</param>
    /// <param name="start">The index of the first operand to use (non-zero when extra leading operands are ignored).</param>
    /// <param name="componentLimit">
    ///     The most numbers <c>sc</c> and <c>SC</c> take: the number of components of the current color space, or
    ///     <see cref="UnknownComponentCount"/> (no fixed limit) when the space is not known. <c>scn</c> and <c>SCN</c> always take up to
    ///     <see cref="MaxColorComponents"/>, because a pattern color space has the components of its underlying
    ///     space. Ignored for operators without color components.
    /// </param>
    /// <returns>Whether the operands match, match after ignoring extra ones, or do not match.</returns>
    public static OperandCheck Check(OperatorInfo info, IReadOnlyList<PdfObject> operands, out int start, int componentLimit = MaxColorComponents)
    {
        if (info.ColorComponents)
        {
            return CheckColorComponents(info, operands, componentLimit, out start);
        }

        // Use the last operands the signature takes; fewer than that cannot be executed
        var count = info.Operands.Length;
        start = Math.Max(0, operands.Count - count);
        if (operands.Count < count)
        {
            return OperandCheck.Invalid;
        }

        for (var index = 0; index < count; index++)
        {
            if (!Matches(info.Operands[index], operands[start + index]))
            {
                return OperandCheck.Invalid;
            }
        }

        return start > 0 ? OperandCheck.TooMany : OperandCheck.Valid;
    }

    /// <summary>
    ///     Checks the operands of a color operator: numbers, with an optional trailing pattern name for <c>scn</c> and
    ///     <c>SCN</c>.
    /// </summary>
    /// <param name="info">The operator's signature.</param>
    /// <param name="operands">The operation's operands.</param>
    /// <param name="componentLimit">The most numbers <c>sc</c> and <c>SC</c> take.</param>
    /// <param name="start">The index of the first operand to use.</param>
    /// <returns>The outcome.</returns>
    private static OperandCheck CheckColorComponents(OperatorInfo info, IReadOnlyList<PdfObject> operands, int componentLimit, out int start)
    {
        // A pattern name may end scn and SCN; everything before it must be numbers
        var hasName = info.PatternName && operands.Count > 0 && operands[^1] is PdfName;
        var numbers = operands.Count - (hasName ? 1 : 0);
        var maxNumbers = info.PatternName ? MaxColorComponents : Math.Max(componentLimit, 1);
        var usedNumbers = Math.Min(numbers, maxNumbers);
        start = numbers - usedNumbers;

        // At least one operand is needed: one number for sc and SC, a number or a name for scn and SCN
        if (usedNumbers == 0 && !hasName)
        {
            return OperandCheck.Invalid;
        }

        for (var index = start; index < numbers; index++)
        {
            if (operands[index] is not PdfNumber)
            {
                return OperandCheck.Invalid;
            }
        }

        return start > 0 ? OperandCheck.TooMany : OperandCheck.Valid;
    }

    /// <summary>
    ///     Checks one operand against its expected type.
    /// </summary>
    /// <param name="kind">The expected type.</param>
    /// <param name="operand">The operand.</param>
    /// <returns><see langword="true"/> when the operand has the type.</returns>
    private static bool Matches(OperandKind kind, PdfObject operand) => kind switch
    {
        OperandKind.Number => operand is PdfNumber,
        OperandKind.Name => operand is PdfName,
        OperandKind.String => operand is PdfString,
        OperandKind.Array => operand is PdfArray,
        _ => operand is PdfName or PdfDictionary,
    };
}
