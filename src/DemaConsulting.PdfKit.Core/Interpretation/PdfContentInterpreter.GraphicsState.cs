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
                ReportLimit(PdfContentIssueKind.StateDepthExceeded, $"Graphics states are saved deeper than {_options.MaxStateDepth}; deeper saves are not stored.", nameof(PdfInterpreterOptions.MaxStateDepth), _options.MaxStateDepth);
            }

            RaiseStateEvent(_state, restore: false, stored: false, applied: false, PdfStateEventCause.Operator);
            return;
        }

        _savedStates.Push(_state);
        RaiseStateEvent(_state, restore: false, stored: true, applied: false, PdfStateEventCause.Operator);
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
            RaiseStateEvent(_state, restore: true, stored: false, applied: false, PdfStateEventCause.Operator);
            return;
        }

        if (_savedStates.Count <= frame.StateBaseDepth)
        {
            Report(PdfContentIssueKind.UnbalancedRestore, "Q has no matching q in this content; it is ignored.");
            RaiseStateEvent(_state, restore: true, stored: false, applied: false, PdfStateEventCause.Operator);
            return;
        }

        _state = _savedStates.Pop();
        RaiseStateEvent(_state, restore: true, stored: false, applied: true, PdfStateEventCause.Operator);
    }

    /// <summary>
    ///     Reports a save or restore of the graphics state to the device.
    /// </summary>
    /// <param name="state">The state in effect after the event.</param>
    /// <param name="restore">Whether the event is a restore (otherwise a save).</param>
    /// <param name="stored">Whether a save pushed the state onto the stack.</param>
    /// <param name="applied">Whether a restore popped a stored state.</param>
    /// <param name="cause">What caused the event.</param>
    private void RaiseStateEvent(PdfGraphicsState state, bool restore, bool stored, bool applied, PdfStateEventCause cause)
    {
        var frame = Frame;
        var stateEvent = new PdfStateEvent
        {
            State = state,
            Depth = _savedStates.Count,
            IsStored = stored,
            IsApplied = applied,
            Cause = cause,
            Location = CurrentLocation,
            MarkedContent = frame.MarkedContent,
        };
        if (restore)
        {
            _device.RestoreState(in stateEvent);
        }
        else
        {
            _device.SaveState(in stateEvent);
        }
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
    ///     Sets the dash pattern (<c>d</c>), reporting an array that is too long or does not hold only numbers.
    /// </summary>
    /// <param name="array">The dash array.</param>
    /// <param name="phase">The dash phase.</param>
    private void SetDash(PdfArray array, double phase)
    {
        if (array.Count > MaxDashLength)
        {
            Report(PdfContentIssueKind.OperandMismatch, $"The dash array of d has {array.Count} elements, more than {MaxDashLength}; the operation is skipped.");
            return;
        }

        if (TryReadDash(array, phase) is { } dash)
        {
            _state = _state with { Dash = dash };
            return;
        }

        if (!_stopped)
        {
            Report(PdfContentIssueKind.OperandMismatch, "The dash array of d holds values that are not numbers; the operation is skipped.");
        }
    }

    /// <summary>
    ///     Reads a dash pattern from an array of numbers, once per array in a run: the elements are counted against
    ///     the operation limit when first read, and the pattern is kept for later executions.
    /// </summary>
    /// <param name="array">The array, of at most <see cref="MaxDashLength"/> elements.</param>
    /// <param name="phase">The phase.</param>
    /// <returns>The pattern, or null when an element is not a number or the run stopped.</returns>
    private PdfDashPattern? TryReadDash(PdfArray array, double phase)
    {
        if (_dashPatterns.TryGetValue(array, out var cached) &&
            (cached is null || BitConverter.DoubleToInt64Bits(cached.Phase) == BitConverter.DoubleToInt64Bits(phase)))
        {
            return cached;
        }

        // Reading the array is work proportional to its length, so it is counted like the elements of a TJ array
        if (!TryCountWork(array.Count))
        {
            return null;
        }

        var lengths = new List<double>(array.Count);
        foreach (var item in array)
        {
            if (TryResolve(item) is not PdfNumber number)
            {
                _dashPatterns[array] = null;
                return null;
            }

            lengths.Add(number.ToDouble());
        }

        var pattern = new PdfDashPattern(lengths, phase);
        _dashPatterns[array] = pattern;
        return pattern;
    }

    /// <summary>
    ///     Applies a graphics state parameter dictionary (<c>gs</c>).
    /// </summary>
    /// <remarks>
    ///     The tracked entries change the state (<c>/LW /LC /LJ /ML /D /RI /FL /Font /CA /ca /BM /SMask /AIS /TK /SA
    ///     /OP /op /OPM</c>); entries of the wrong type are ignored; the dictionary itself becomes
    ///     <see cref="PdfGraphicsState.LastExtGState"/> so devices can read the entries not tracked. The constant
    ///     alphas <c>/CA</c> and <c>/ca</c> are clamped to 0 to 1 with an
    ///     <see cref="PdfContentIssueKind.OperandMismatch"/> issue. The entries are
    ///     read once per dictionary in a run (their defects reported then), so a dictionary applied many times by a
    ///     fan-out of forms costs one state change each time.
    /// </remarks>
    /// <param name="name">The resource name.</param>
    private void ApplyExtGState(PdfName name)
    {
        if (LookupResource("ExtGState", name, out _) is not PdfDictionary parameters)
        {
            return;
        }

        if (!_extGStates.TryGetValue(parameters, out var effect))
        {
            effect = ReadExtGState(parameters);
            _extGStates[parameters] = effect;
        }

        _state = effect.Apply(_state with { LastExtGState = parameters });
    }

    /// <summary>
    ///     Reads the tracked entries of a graphics state parameter dictionary.
    /// </summary>
    /// <param name="parameters">The dictionary.</param>
    /// <returns>The changes the dictionary makes.</returns>
    private ExtGStateEffect ReadExtGState(PdfDictionary parameters)
    {
        // The line style entries
        var effect = new ExtGStateEffect
        {
            LineWidth = GetNumber(parameters, "LW"),
            LineCap = GetNumber(parameters, "LC") is (0 or 1 or 2) and { } cap ? (PdfLineCap)(int)cap : null,
            LineJoin = GetNumber(parameters, "LJ") is (0 or 1 or 2) and { } join ? (PdfLineJoin)(int)join : null,
            MiterLimit = GetNumber(parameters, "ML"),
            Dash = ReadExtGStateDash(parameters),
            RenderingIntent = TryResolve(parameters.Get("RI")) as PdfName,
            Flatness = GetNumber(parameters, "FL"),
        };

        // The transparency entries
        effect = effect with
        {
            StrokeAlpha = GetAlpha(parameters, "CA"),
            FillAlpha = GetAlpha(parameters, "ca"),
            BlendMode = TryResolve(parameters.Get("BM")) is (PdfName or PdfArray) and var blendMode ? blendMode : null,
            AlphaIsShape = GetBoolean(parameters, "AIS"),
            TextKnockout = GetBoolean(parameters, "TK"),
        };
        effect = TryResolve(parameters.Get("SMask")) switch
        {
            PdfName { Value: "None" } => effect with { SetsSoftMask = true, SoftMask = null },
            PdfDictionary softMask => effect with { SetsSoftMask = true, SoftMask = softMask, SoftMaskParts = ReadSoftMask(softMask) },
            _ => effect,
        };

        // The overprint and stroke adjustment entries: /OP also sets the fill overprint when /op is absent
        // (ISO 32000-2 Table 57)
        var fillOverprint = GetBoolean(parameters, "op");
        var strokeOverprint = GetBoolean(parameters, "OP");
        effect = effect with
        {
            StrokeAdjustment = GetBoolean(parameters, "SA"),
            StrokeOverprint = strokeOverprint,
            FillOverprint = fillOverprint ?? strokeOverprint,
            OverprintMode = GetNumber(parameters, "OPM") is (0 or 1) and { } mode ? (int)mode : null,
        };

        return ReadExtGStateFont(parameters, effect);
    }

    /// <summary>
    ///     Reads the typed entries of a soft-mask dictionary (ISO 32000-2 Table 144), once per dictionary in a run.
    /// </summary>
    /// <remarks>
    ///     A mask without a usable <c>/G</c> form is reported as a missing resource; the mask is still set, so a
    ///     device sees that the content asked for one.
    /// </remarks>
    /// <param name="softMask">The soft-mask dictionary.</param>
    /// <returns>The typed entries.</returns>
    private SoftMaskParts ReadSoftMask(PdfDictionary softMask)
    {
        var subtype = TryResolve(softMask.Get("S")) switch
        {
            PdfName { Value: "Alpha" } => PdfSoftMaskSubtype.Alpha,
            PdfName { Value: "Luminosity" } => PdfSoftMaskSubtype.Luminosity,
            _ => PdfSoftMaskSubtype.Unknown,
        };

        var group = TryResolve(softMask.Get("G")) as PdfStream;
        if (group is null)
        {
            Report(PdfContentIssueKind.MissingResource, "The /SMask of the graphics state has no /G form XObject; the mask cannot be evaluated.");
        }

        // The backdrop is a short array of numbers; anything else is as if absent
        IReadOnlyList<double>? backdrop = null;
        if (TryResolve(softMask.Get("BC")) is PdfArray { Count: <= OperatorTable.MaxColorComponents } components)
        {
            var values = new List<double>(components.Count);
            foreach (var item in components)
            {
                if (TryResolve(item) is not PdfNumber number)
                {
                    values = null;
                    break;
                }

                values.Add(number.ToDouble());
            }

            backdrop = values?.AsReadOnly();
        }

        var transfer = TryResolve(softMask.Get("TR"));
        return new SoftMaskParts(subtype, group, backdrop, transfer is PdfNull ? null : transfer);
    }

    /// <summary>
    ///     Reads the <c>/D</c> entry of a graphics state parameter dictionary: an array of a dash array and a phase.
    /// </summary>
    /// <param name="parameters">The dictionary.</param>
    /// <returns>The dash pattern, or null when the entry is absent, malformed, or too long.</returns>
    private PdfDashPattern? ReadExtGStateDash(PdfDictionary parameters)
    {
        if (TryResolve(parameters.Get("D")) is not PdfArray { Count: 2 } dash ||
            TryResolve(dash[0]) is not PdfArray lengths || TryResolve(dash[1]) is not PdfNumber phase)
        {
            return null;
        }

        if (lengths.Count > MaxDashLength)
        {
            Report(PdfContentIssueKind.OperandMismatch, $"The /D dash array of the graphics state has {lengths.Count} elements, more than {MaxDashLength}; it is ignored.");
            return null;
        }

        return TryReadDash(lengths, phase.ToDouble());
    }

    /// <summary>
    ///     Reads the <c>/Font</c> entry of a graphics state parameter dictionary: an array of a font dictionary and
    ///     a size.
    /// </summary>
    /// <param name="parameters">The dictionary.</param>
    /// <param name="effect">The changes read so far.</param>
    /// <returns>The changes, with the font when the entry is usable.</returns>
    private ExtGStateEffect ReadExtGStateFont(PdfDictionary parameters, ExtGStateEffect effect)
    {
        if (TryResolve(parameters.Get("Font")) is not PdfArray { Count: 2 } font || TryResolve(font[1]) is not PdfNumber size)
        {
            return effect;
        }

        var objectId = (font[0] as PdfReference)?.Id;
        if (TryResolve(font[0]) is not PdfDictionary dictionary)
        {
            Report(PdfContentIssueKind.FontError, "The /Font entry of the graphics state does not refer to a font dictionary; it is ignored.");
            return effect;
        }

        return effect with { Font = GetFont(dictionary, objectId, null), FontSize = size.ToDouble() };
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
    ///     Reads a constant alpha entry (<c>/CA</c> or <c>/ca</c>), which ISO 32000-2 Table 57 limits to 0.0 to 1.0.
    /// </summary>
    /// <remarks>
    ///     A value outside the range is clamped to it, the repair viewers apply, and reported once with the
    ///     dictionary, as the entries are read once per run. A PDF number is always finite, so no value is dropped.
    /// </remarks>
    /// <param name="dictionary">The dictionary.</param>
    /// <param name="key">The key, <c>CA</c> or <c>ca</c>.</param>
    /// <returns>The alpha in 0 to 1, or null when absent or not a number.</returns>
    private double? GetAlpha(PdfDictionary dictionary, string key)
    {
        if (GetNumber(dictionary, key) is not { } value)
        {
            return null;
        }

        if (value is < 0 or > 1)
        {
            Report(PdfContentIssueKind.OperandMismatch, $"The /{key} constant alpha of the graphics state is {value}, outside 0 to 1; it is clamped.");
            return Math.Clamp(value, 0, 1);
        }

        return value;
    }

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
                // A trailing name selects a pattern from the resources; any other color drops the previous pattern
                var components = operands.ToArray();
                var pattern = components.Length > 0 && components[^1] is PdfName patternName ? LookupResource("Pattern", patternName, out _) : null;
                if (@operator.Length == 2)
                {
                    NoteSimpleColorOperator(@operator, stroke ? _state.StrokeColor : _state.FillColor);
                }

                color = (stroke ? _state.StrokeColor : _state.FillColor) with { Components = Array.AsReadOnly(components), Pattern = pattern };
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
        return new PdfColorState { ColorSpaceName = name, RawColorSpace = name, Components = Array.AsReadOnly(operands.ToArray()) };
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
        return new PdfColorState { ColorSpaceName = name, RawColorSpace = space, Components = Array.AsReadOnly(GetInitialColor(space)) };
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
        var family = GetColorSpaceFamily(space, out var array);
        return family switch
        {
            "DeviceGray" or "CalGray" or "Indexed" or "I" => Repeat(0, 1),
            "DeviceRGB" or "CalRGB" or "Lab" => Repeat(0, 3),
            "DeviceCMYK" => [new PdfInteger(0), new PdfInteger(0), new PdfInteger(0), new PdfInteger(1)],
            "ICCBased" => Repeat(0, GetIccComponents(array!)),
            "Separation" => Repeat(1, 1),
            "DeviceN" => Repeat(1, GetDeviceNComponents(array!)),
            _ => [],
        };
    }

    /// <summary>
    ///     Gets the family name of a color space: the name itself, or the first element of an array space.
    /// </summary>
    /// <param name="space">The resolved color space, or null.</param>
    /// <param name="array">The array of an array space, or null for a name or an unknown space.</param>
    /// <returns>The family name, or null when the space is not known.</returns>
    private string? GetColorSpaceFamily(PdfObject? space, out PdfArray? array)
    {
        array = space as PdfArray;
        return (space as PdfName ?? (array is { Count: > 0 } ? TryResolve(array[0]) as PdfName : null))?.Value;
    }

    /// <summary>
    ///     Gets the number of colorants of a DeviceN color space.
    /// </summary>
    /// <param name="space">The <c>[/DeviceN names alternate tint]</c> array.</param>
    /// <returns>The number of colorants, or 0 when the names are missing.</returns>
    private int GetDeviceNComponents(PdfArray space) =>
        space.Count > 1 && TryResolve(space[1]) is PdfArray names ? names.Count : 0;

    /// <summary>
    ///     Gets the number of components a color space takes, without allocating.
    /// </summary>
    /// <param name="space">The resolved color space, or null.</param>
    /// <returns>The number of components, or 0 for patterns and unknown spaces.</returns>
    private int GetComponentCount(PdfObject? space)
    {
        var family = GetColorSpaceFamily(space, out var array);
        return family switch
        {
            "DeviceGray" or "CalGray" or "Indexed" or "I" or "Separation" => 1,
            "DeviceRGB" or "CalRGB" or "Lab" => 3,
            "DeviceCMYK" => 4,
            "ICCBased" => GetIccComponents(array!),
            "DeviceN" => Math.Min(GetDeviceNComponents(array!), OperatorTable.MaxColorComponents),
            _ => 0,
        };
    }

    /// <summary>
    ///     Gets the most numbers an operation may take as color components: for <c>sc</c> and <c>SC</c> the number of
    ///     components of the current color space (more operands than that are surplus), and for every other operator
    ///     the general maximum.
    /// </summary>
    /// <param name="info">The operator's signature.</param>
    /// <param name="operator">The operator.</param>
    /// <returns>The limit.</returns>
    private int GetColorOperandLimit(OperatorInfo info, string @operator)
    {
        if (!info.ColorComponents || info.PatternName)
        {
            return OperatorTable.MaxColorComponents;
        }

        // An unknown space (not defined by the resources) or a pattern space gives no count: take what is there
        var count = GetComponentCount((char.IsUpper(@operator[0]) ? _state.StrokeColor : _state.FillColor).RawColorSpace);
        return count > 0 ? count : OperatorTable.UnknownComponentCount;
    }

    /// <summary>
    ///     Reports, once per run, that <c>sc</c> or <c>SC</c> sets a color of a space ISO 32000-2 reserves for
    ///     <c>scn</c> and <c>SCN</c> (Separation, DeviceN, ICC-based, and Pattern spaces). The operands are used anyway.
    /// </summary>
    /// <param name="operator">The operator (<c>sc</c> or <c>SC</c>).</param>
    /// <param name="current">The current color, whose space the operator sets a color of.</param>
    private void NoteSimpleColorOperator(string @operator, PdfColorState current)
    {
        if (_simpleColorOperatorReported)
        {
            return;
        }

        var family = GetColorSpaceFamily(current.RawColorSpace, out _);
        if (family is "Separation" or "DeviceN" or "ICCBased" or "Pattern")
        {
            _simpleColorOperatorReported = true;
            DeliverIssue(
                CreateIssue(
                    PdfContentIssueKind.OperatorOutOfContext,
                    $"{@operator} sets a color of a {family} color space, for which ISO 32000-2 defines only scn and SCN; its operands are used as they are.") with
                {
                    Code = PdfErrorCodes.ContentColorOperatorSpace,
                });
        }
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

    /// <summary>
    ///     The typed entries of a soft-mask dictionary, read once per dictionary in a run.
    /// </summary>
    /// <param name="Subtype">The <c>/S</c> kind.</param>
    /// <param name="Group">The <c>/G</c> form XObject, or null.</param>
    /// <param name="Backdrop">The <c>/BC</c> components, or null.</param>
    /// <param name="TransferFunction">The resolved <c>/TR</c>, or null.</param>
    private sealed record SoftMaskParts(PdfSoftMaskSubtype Subtype, PdfStream? Group, IReadOnlyList<double>? Backdrop, PdfObject? TransferFunction);

    /// <summary>
    ///     The changes a graphics state parameter dictionary makes: each tracked entry it holds, or null for an
    ///     entry it does not hold (or holds with the wrong type).
    /// </summary>
    private sealed record ExtGStateEffect
    {
        /// <summary>Gets the <c>/LW</c> line width.</summary>
        public double? LineWidth { get; init; }

        /// <summary>Gets the <c>/LC</c> line cap.</summary>
        public PdfLineCap? LineCap { get; init; }

        /// <summary>Gets the <c>/LJ</c> line join.</summary>
        public PdfLineJoin? LineJoin { get; init; }

        /// <summary>Gets the <c>/ML</c> miter limit.</summary>
        public double? MiterLimit { get; init; }

        /// <summary>Gets the <c>/D</c> dash pattern.</summary>
        public PdfDashPattern? Dash { get; init; }

        /// <summary>Gets the <c>/RI</c> rendering intent.</summary>
        public PdfName? RenderingIntent { get; init; }

        /// <summary>Gets the <c>/FL</c> flatness.</summary>
        public double? Flatness { get; init; }

        /// <summary>Gets the <c>/CA</c> stroking alpha.</summary>
        public double? StrokeAlpha { get; init; }

        /// <summary>Gets the <c>/ca</c> nonstroking alpha.</summary>
        public double? FillAlpha { get; init; }

        /// <summary>Gets the <c>/BM</c> blend mode.</summary>
        public PdfObject? BlendMode { get; init; }

        /// <summary>Gets a value indicating whether <c>/SMask</c> sets the soft mask.</summary>
        public bool SetsSoftMask { get; init; }

        /// <summary>Gets the <c>/SMask</c> soft mask, or null for <c>/None</c>.</summary>
        public PdfObject? SoftMask { get; init; }

        /// <summary>Gets the typed entries of the <c>/SMask</c> dictionary, or null when it is not a dictionary.</summary>
        public SoftMaskParts? SoftMaskParts { get; init; }

        /// <summary>Gets the <c>/AIS</c> alpha source flag.</summary>
        public bool? AlphaIsShape { get; init; }

        /// <summary>Gets the <c>/TK</c> text knockout flag.</summary>
        public bool? TextKnockout { get; init; }

        /// <summary>Gets the <c>/SA</c> stroke adjustment flag.</summary>
        public bool? StrokeAdjustment { get; init; }

        /// <summary>Gets the <c>/OP</c> stroking overprint flag.</summary>
        public bool? StrokeOverprint { get; init; }

        /// <summary>Gets the nonstroking overprint flag: <c>/op</c>, else <c>/OP</c>.</summary>
        public bool? FillOverprint { get; init; }

        /// <summary>Gets the <c>/OPM</c> overprint mode.</summary>
        public int? OverprintMode { get; init; }

        /// <summary>Gets the font of the <c>/Font</c> entry.</summary>
        public PdfDocumentFont? Font { get; init; }

        /// <summary>Gets the font size of the <c>/Font</c> entry.</summary>
        public double? FontSize { get; init; }

        /// <summary>
        ///     Creates the typed soft mask for the transformation in effect now: the cached entries are shared, the
        ///     value is new each time because it carries the CTM of this <c>gs</c>.
        /// </summary>
        /// <param name="transform">The CTM when <c>gs</c> runs.</param>
        /// <returns>The soft mask, or null for <c>/None</c>.</returns>
        private PdfSoftMask? CreateSoftMask(PdfMatrix transform) =>
            SoftMask is PdfDictionary dictionary && SoftMaskParts is { } parts
                ? new PdfSoftMask(dictionary, transform)
                {
                    Subtype = parts.Subtype,
                    Group = parts.Group,
                    Backdrop = parts.Backdrop,
                    TransferFunction = parts.TransferFunction,
                }
                : null;

        /// <summary>
        ///     Applies the changes to a graphics state.
        /// </summary>
        /// <param name="state">The state.</param>
        /// <returns>The changed state.</returns>
        public PdfGraphicsState Apply(PdfGraphicsState state) => state with
        {
            LineWidth = LineWidth ?? state.LineWidth,
            LineCap = LineCap ?? state.LineCap,
            LineJoin = LineJoin ?? state.LineJoin,
            MiterLimit = MiterLimit ?? state.MiterLimit,
            Dash = Dash ?? state.Dash,
            RenderingIntent = RenderingIntent ?? state.RenderingIntent,
            Flatness = Flatness ?? state.Flatness,
            StrokeAlpha = StrokeAlpha ?? state.StrokeAlpha,
            FillAlpha = FillAlpha ?? state.FillAlpha,
            RawBlendMode = BlendMode ?? state.RawBlendMode,
            RawSoftMask = SetsSoftMask ? SoftMask : state.RawSoftMask,
            SoftMask = SetsSoftMask ? CreateSoftMask(state.Transform) : state.SoftMask,
            AlphaIsShape = AlphaIsShape ?? state.AlphaIsShape,
            TextKnockout = TextKnockout ?? state.TextKnockout,
            StrokeAdjustment = StrokeAdjustment ?? state.StrokeAdjustment,
            StrokeOverprint = StrokeOverprint ?? state.StrokeOverprint,
            FillOverprint = FillOverprint ?? state.FillOverprint,
            OverprintMode = OverprintMode ?? state.OverprintMode,
            Font = Font ?? state.Font,
            FontSize = Font is null ? state.FontSize : FontSize ?? state.FontSize,
            FontResourceName = Font is null ? state.FontResourceName : null,
        };
    }
}
