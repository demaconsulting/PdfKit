using DemaConsulting.PdfKit.Interpretation;
using DemaConsulting.PdfKit.Objects;

namespace DemaConsulting.PdfKit;

/// <summary>
///     The graphics state and color operators of <see cref="PdfContentInterpreter"/>: <c>q Q cm w J j M d ri i gs</c>
///     and <c>CS cs SC SCN sc scn G g RG rg K k</c>.
/// </summary>
public sealed partial class PdfContentInterpreter
{
    /// <summary>
    ///     The names of the color spaces that are used by name, without a <c>/ColorSpace</c> resource.
    /// </summary>
    private static readonly HashSet<string> DirectColorSpaces = new(StringComparer.Ordinal) { "DeviceGray", "DeviceRGB", "DeviceCMYK", "Pattern" };

    /// <summary>
    ///     Executes a general graphics state operator.
    /// </summary>
    /// <param name="operator">The operator.</param>
    /// <param name="operands">The operands, checked against the signature.</param>
    private void ExecuteGraphicsState(string @operator, Operands operands)
    {
        switch (@operator)
        {
            case "q":
                SaveState();
                break;

            case "Q":
                RestoreState();
                break;

            case "cm":
                Concatenate(operands);
                break;

            case "w":
                _state = _state with { LineWidth = operands.Number(0) };
                break;

            case "J":
                if (TryGetStyle(operands.Number(0), "line cap", out var cap))
                {
                    _state = _state with { LineCap = (PdfLineCap)cap };
                }

                break;

            case "j":
                if (TryGetStyle(operands.Number(0), "line join", out var join))
                {
                    _state = _state with { LineJoin = (PdfLineJoin)join };
                }

                break;

            case "M":
                _state = _state with { MiterLimit = operands.Number(0) };
                break;

            case "d":
                SetDash((PdfArray)operands.Get(0), operands.Number(1));
                break;

            case "ri":
                _state = _state with { RenderingIntent = operands.Name(0) };
                break;

            case "i":
                _state = _state with { Flatness = operands.Number(0) };
                break;

            default:
                ApplyExtGState(operands.Name(0));
                break;
        }
    }

    /// <summary>
    ///     Saves the graphics state (<c>q</c>); beyond the depth limit the save is counted but not stored.
    /// </summary>
    private void SaveState()
    {
        if (_savedStates.Count >= _options.MaxStateDepth)
        {
            Frame.ExcessSaves++;
            if (!_stateDepthReported)
            {
                _stateDepthReported = true;
                Report(PdfContentIssueKind.StateDepthExceeded, $"Graphics states are saved deeper than {_options.MaxStateDepth}; deeper saves are not stored.");
            }

            return;
        }

        _savedStates.Push(_state);
    }

    /// <summary>
    ///     Restores the graphics state (<c>Q</c>); a restore without a save in the same content is ignored.
    /// </summary>
    private void RestoreState()
    {
        var frame = Frame;
        if (frame.ExcessSaves > 0)
        {
            frame.ExcessSaves--;
            return;
        }

        if (_savedStates.Count <= frame.StateBaseDepth)
        {
            Report(PdfContentIssueKind.UnbalancedRestore, "Q has no matching q in this content; it is ignored.");
            return;
        }

        _state = _savedStates.Pop();
    }

    /// <summary>
    ///     Concatenates a matrix to the CTM (<c>cm</c>): CTM' = M × CTM.
    /// </summary>
    /// <param name="operands">The six matrix elements.</param>
    private void Concatenate(Operands operands)
    {
        if (TryReadMatrix(operands, out var matrix) && TextPositioner.TryMultiply(matrix, _state.Transform, out var transform))
        {
            _state = _state with { Transform = transform };
            return;
        }

        Report(PdfContentIssueKind.OperandMismatch, "The cm matrix makes the transformation out of range; the operation is skipped.");
    }

    /// <summary>
    ///     Reads a matrix from six number operands.
    /// </summary>
    /// <param name="operands">The operands.</param>
    /// <param name="matrix">The matrix.</param>
    /// <returns><see langword="true"/> when every element is finite.</returns>
    private static bool TryReadMatrix(Operands operands, out PdfMatrix matrix) =>
        TextPositioner.TryCreate(
            operands.Number(0),
            operands.Number(1),
            operands.Number(2),
            operands.Number(3),
            operands.Number(4),
            operands.Number(5),
            out matrix);

    /// <summary>
    ///     Checks a line cap or line join operand, reporting values that are not 0, 1, or 2.
    /// </summary>
    /// <param name="value">The operand.</param>
    /// <param name="what">The parameter name for the report.</param>
    /// <param name="style">The style number.</param>
    /// <returns><see langword="true"/> when the value is 0, 1, or 2.</returns>
    private bool TryGetStyle(double value, string what, out int style)
    {
        style = (int)value;
        if (value is 0 or 1 or 2)
        {
            return true;
        }

        Report(PdfContentIssueKind.OperandMismatch, $"{value} is not a {what} style (0, 1, or 2); the operation is skipped.");
        return false;
    }

    /// <summary>
    ///     Sets the dash pattern (<c>d</c>), reporting an array that does not hold only numbers.
    /// </summary>
    /// <param name="array">The dash array.</param>
    /// <param name="phase">The dash phase.</param>
    private void SetDash(PdfArray array, double phase)
    {
        if (TryReadDash(array, phase) is { } dash)
        {
            _state = _state with { Dash = dash };
            return;
        }

        Report(PdfContentIssueKind.OperandMismatch, "The dash array of d holds values that are not numbers; the operation is skipped.");
    }

    /// <summary>
    ///     Reads a dash pattern from an array of numbers.
    /// </summary>
    /// <param name="array">The array.</param>
    /// <param name="phase">The phase.</param>
    /// <returns>The pattern, or null when an element is not a number.</returns>
    private PdfDashPattern? TryReadDash(PdfArray array, double phase)
    {
        var lengths = new List<double>(array.Count);
        foreach (var item in array)
        {
            if (TryResolve(item) is not PdfNumber number)
            {
                return null;
            }

            lengths.Add(number.ToDouble());
        }

        return new PdfDashPattern(lengths, phase);
    }

    /// <summary>
    ///     Applies a graphics state parameter dictionary (<c>gs</c>).
    /// </summary>
    /// <remarks>
    ///     The tracked entries change the state (<c>/LW /LC /LJ /ML /D /RI /FL /Font /CA /ca /BM /SMask /AIS /TK /SA
    ///     /OP /op /OPM</c>); entries of the wrong type are ignored; the dictionary itself becomes
    ///     <see cref="PdfGraphicsState.LastExtGState"/> so devices can read the entries not tracked.
    /// </remarks>
    /// <param name="name">The resource name.</param>
    private void ApplyExtGState(PdfName name)
    {
        if (LookupResource("ExtGState", name, out _) is not PdfDictionary parameters)
        {
            return;
        }

        var state = _state with { LastExtGState = parameters };
        state = ApplyLineParameters(parameters, state);
        state = ApplyTransparencyParameters(parameters, state);
        state = ApplyOverprintParameters(parameters, state);
        _state = ApplyFontParameter(parameters, state);
    }

    /// <summary>
    ///     Applies the line style entries of a graphics state parameter dictionary.
    /// </summary>
    /// <param name="parameters">The dictionary.</param>
    /// <param name="state">The state to change.</param>
    /// <returns>The changed state.</returns>
    private PdfGraphicsState ApplyLineParameters(PdfDictionary parameters, PdfGraphicsState state)
    {
        if (GetNumber(parameters, "LW") is { } width)
        {
            state = state with { LineWidth = width };
        }

        if (GetNumber(parameters, "LC") is (0 or 1 or 2) and { } cap)
        {
            state = state with { LineCap = (PdfLineCap)(int)cap };
        }

        if (GetNumber(parameters, "LJ") is (0 or 1 or 2) and { } join)
        {
            state = state with { LineJoin = (PdfLineJoin)(int)join };
        }

        if (GetNumber(parameters, "ML") is { } miter)
        {
            state = state with { MiterLimit = miter };
        }

        if (TryResolve(parameters.Get("D")) is PdfArray { Count: 2 } dash &&
            TryResolve(dash[0]) is PdfArray lengths && TryResolve(dash[1]) is PdfNumber phase &&
            TryReadDash(lengths, phase.ToDouble()) is { } pattern)
        {
            state = state with { Dash = pattern };
        }

        if (TryResolve(parameters.Get("RI")) is PdfName intent)
        {
            state = state with { RenderingIntent = intent };
        }

        return GetNumber(parameters, "FL") is { } flatness ? state with { Flatness = flatness } : state;
    }

    /// <summary>
    ///     Applies the transparency entries of a graphics state parameter dictionary.
    /// </summary>
    /// <param name="parameters">The dictionary.</param>
    /// <param name="state">The state to change.</param>
    /// <returns>The changed state.</returns>
    private PdfGraphicsState ApplyTransparencyParameters(PdfDictionary parameters, PdfGraphicsState state)
    {
        if (GetNumber(parameters, "CA") is { } strokeAlpha)
        {
            state = state with { StrokeAlpha = strokeAlpha };
        }

        if (GetNumber(parameters, "ca") is { } fillAlpha)
        {
            state = state with { FillAlpha = fillAlpha };
        }

        if (TryResolve(parameters.Get("BM")) is (PdfName or PdfArray) and var blendMode)
        {
            state = state with { BlendMode = blendMode };
        }

        switch (TryResolve(parameters.Get("SMask")))
        {
            case PdfName { Value: "None" }:
                state = state with { SoftMask = null };
                break;

            case PdfDictionary softMask:
                state = state with { SoftMask = softMask };
                break;
        }

        if (GetBoolean(parameters, "AIS") is { } alphaIsShape)
        {
            state = state with { AlphaIsShape = alphaIsShape };
        }

        return GetBoolean(parameters, "TK") is { } knockout ? state with { TextKnockout = knockout } : state;
    }

    /// <summary>
    ///     Applies the overprint and stroke adjustment entries of a graphics state parameter dictionary.
    /// </summary>
    /// <remarks>
    ///     <c>/OP</c> also sets the fill overprint when <c>/op</c> is absent (ISO 32000-2 Table 57).
    /// </remarks>
    /// <param name="parameters">The dictionary.</param>
    /// <param name="state">The state to change.</param>
    /// <returns>The changed state.</returns>
    private PdfGraphicsState ApplyOverprintParameters(PdfDictionary parameters, PdfGraphicsState state)
    {
        if (GetBoolean(parameters, "SA") is { } strokeAdjustment)
        {
            state = state with { StrokeAdjustment = strokeAdjustment };
        }

        var fillOverprint = GetBoolean(parameters, "op");
        if (GetBoolean(parameters, "OP") is { } strokeOverprint)
        {
            state = state with { StrokeOverprint = strokeOverprint, FillOverprint = fillOverprint ?? strokeOverprint };
        }
        else if (fillOverprint is { } fill)
        {
            state = state with { FillOverprint = fill };
        }

        return GetNumber(parameters, "OPM") is (0 or 1) and { } mode ? state with { OverprintMode = (int)mode } : state;
    }

    /// <summary>
    ///     Applies the <c>/Font</c> entry of a graphics state parameter dictionary: an array of a font dictionary and
    ///     a size.
    /// </summary>
    /// <param name="parameters">The dictionary.</param>
    /// <param name="state">The state to change.</param>
    /// <returns>The changed state.</returns>
    private PdfGraphicsState ApplyFontParameter(PdfDictionary parameters, PdfGraphicsState state)
    {
        if (TryResolve(parameters.Get("Font")) is not PdfArray { Count: 2 } font || TryResolve(font[1]) is not PdfNumber size)
        {
            return state;
        }

        var objectId = (font[0] as PdfReference)?.Id;
        if (TryResolve(font[0]) is not PdfDictionary dictionary)
        {
            Report(PdfContentIssueKind.FontError, "The /Font entry of the graphics state does not refer to a font dictionary; it is ignored.");
            return state;
        }

        return state with { Font = GetFont(dictionary, objectId, null), FontSize = size.ToDouble(), FontResourceName = null };
    }

    /// <summary>
    ///     Reads a number entry, following a reference.
    /// </summary>
    /// <param name="dictionary">The dictionary.</param>
    /// <param name="key">The key.</param>
    /// <returns>The value, or null when absent or not a number.</returns>
    private double? GetNumber(PdfDictionary dictionary, string key) =>
        TryResolve(dictionary.Get(key)) is PdfNumber number ? number.ToDouble() : null;

    /// <summary>
    ///     Reads a boolean entry, following a reference.
    /// </summary>
    /// <param name="dictionary">The dictionary.</param>
    /// <param name="key">The key.</param>
    /// <returns>The value, or null when absent or not a boolean.</returns>
    private bool? GetBoolean(PdfDictionary dictionary, string key) =>
        TryResolve(dictionary.Get(key)) is PdfBoolean value ? value.Value : null;

    /// <summary>
    ///     Executes a color operator.
    /// </summary>
    /// <param name="operator">The operator.</param>
    /// <param name="operands">The operands, checked against the signature.</param>
    private void ExecuteColor(string @operator, Operands operands)
    {
        // Uppercase operators set the stroking color, lowercase ones the nonstroking (fill) color
        var stroke = char.IsUpper(@operator[0]);
        PdfColorState color;
        switch (@operator.ToUpperInvariant())
        {
            case "CS":
                color = CreateColorSpace(operands.Name(0));
                break;

            case "SC":
            case "SCN":
                color = (stroke ? _state.StrokeColor : _state.FillColor) with { Components = Array.AsReadOnly(operands.ToArray()) };
                break;

            case "G":
                color = DeviceColor("DeviceGray", operands);
                break;

            case "RG":
                color = DeviceColor("DeviceRGB", operands);
                break;

            default:
                color = DeviceColor("DeviceCMYK", operands);
                break;
        }

        _state = stroke ? _state with { StrokeColor = color } : _state with { FillColor = color };
    }

    /// <summary>
    ///     Creates the color state of a device color operator (<c>G g RG rg K k</c>).
    /// </summary>
    /// <param name="space">The device color space name.</param>
    /// <param name="operands">The components.</param>
    /// <returns>The color.</returns>
    private static PdfColorState DeviceColor(string space, Operands operands)
    {
        var name = new PdfName(space);
        return new PdfColorState { ColorSpaceName = name, ColorSpace = name, Components = Array.AsReadOnly(operands.ToArray()) };
    }

    /// <summary>
    ///     Creates the color state a color space operator (<c>CS</c>, <c>cs</c>) selects: the space and its initial
    ///     color.
    /// </summary>
    /// <param name="name">The color space name operand.</param>
    /// <returns>The color.</returns>
    private PdfColorState CreateColorSpace(PdfName name)
    {
        var space = DirectColorSpaces.Contains(name.Value) ? name : LookupResource("ColorSpace", name, out _);
        return new PdfColorState { ColorSpaceName = name, ColorSpace = space, Components = Array.AsReadOnly(GetInitialColor(space)) };
    }

    /// <summary>
    ///     Gets the initial color of a color space (ISO 32000-2 §8.6.8): 0 for each component of gray, RGB, Lab,
    ///     indexed, and ICC-based spaces, black (0 0 0 1) for CMYK, 1.0 tint for each colorant of Separation and DeviceN
    ///     spaces, and no components for patterns and unknown spaces.
    /// </summary>
    /// <param name="space">The resolved color space, or null.</param>
    /// <returns>The initial components.</returns>
    private PdfObject[] GetInitialColor(PdfObject? space)
    {
        var array = space as PdfArray;
        var family = (space as PdfName ?? (array is { Count: > 0 } ? TryResolve(array[0]) as PdfName : null))?.Value;
        return family switch
        {
            "DeviceGray" or "CalGray" or "Indexed" or "I" => Repeat(0, 1),
            "DeviceRGB" or "CalRGB" or "Lab" => Repeat(0, 3),
            "DeviceCMYK" => [new PdfInteger(0), new PdfInteger(0), new PdfInteger(0), new PdfInteger(1)],
            "ICCBased" => Repeat(0, GetIccComponents(array!)),
            "Separation" => Repeat(1, 1),
            "DeviceN" => Repeat(1, array!.Count > 1 && TryResolve(array[1]) is PdfArray names ? names.Count : 0),
            _ => [],
        };
    }

    /// <summary>
    ///     Gets the number of components of an ICC-based color space from its stream's <c>/N</c>.
    /// </summary>
    /// <param name="space">The <c>[/ICCBased stream]</c> array.</param>
    /// <returns>The number of components, from 0 to 32.</returns>
    private int GetIccComponents(PdfArray space) =>
        space.Count > 1 && TryResolve(space[1]) is PdfStream profile && GetNumber(profile.Dictionary, "N") is { } count
            ? (int)Math.Clamp(count, 0, OperatorTable.MaxColorComponents)
            : 0;

    /// <summary>
    ///     Creates an array of equal integer components.
    /// </summary>
    /// <param name="value">The component value.</param>
    /// <param name="count">The number of components.</param>
    /// <returns>A new array.</returns>
    private static PdfObject[] Repeat(long value, int count) =>
        Enumerable.Range(0, Math.Min(count, OperatorTable.MaxColorComponents)).Select(_ => (PdfObject)new PdfInteger(value)).ToArray();
}
