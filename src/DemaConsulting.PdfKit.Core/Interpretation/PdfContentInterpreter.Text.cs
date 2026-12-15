using DemaConsulting.PdfKit.Interpretation;
using DemaConsulting.PdfKit.Objects;

namespace DemaConsulting.PdfKit;

/// <summary>
///     The text operators of <see cref="PdfContentInterpreter"/>: <c>BT ET</c>, <c>Tc Tw Tz TL Tf Tr Ts</c>,
///     <c>Td TD Tm T*</c>, <c>Tj TJ ' "</c>, and the Type 3 glyph operators <c>d0 d1</c>, with the glyph events and
///     the interpretation of Type 3 glyph procedures.
/// </summary>
public sealed partial class PdfContentInterpreter
{
    /// <summary>
    ///     The glyph box bottom used when a font states no metrics: 0.2 em below the baseline.
    /// </summary>
    private const double DefaultDescent = -0.2;

    /// <summary>
    ///     The glyph box top used when a font states no metrics: 0.8 em above the baseline.
    /// </summary>
    private const double DefaultAscent = 0.8;

    /// <summary>
    ///     Executes <c>BT</c> or <c>ET</c>.
    /// </summary>
    /// <param name="operator">The operator.</param>
    private void ExecuteTextObject(string @operator)
    {
        var frame = Frame;
        if (@operator == "BT")
        {
            if (frame.InText)
            {
                Report(PdfContentIssueKind.OperatorOutOfContext, "BT inside a text object; the text matrices are reset.");
            }

            frame.InText = true;
            frame.Text.Reset();
            frame.TextClip.Clear();
            return;
        }

        if (!frame.InText)
        {
            Report(PdfContentIssueKind.OperatorOutOfContext, "ET without BT; it is ignored.");
            return;
        }

        // Text shown in a clipping mode is added to the clip at the end of the text object (ISO 32000-2 §9.3.6)
        frame.InText = false;
        if (frame.TextClip.Count > 0)
        {
            // The path holds the estimated glyph boxes; the clip event also carries the glyphs themselves, so a
            // renderer that has the glyph outlines can clip with those
            var glyphs = frame.TextClip.ToArray();
            var segments = glyphs.Select(glyph => new PdfPathSegment
            {
                Kind = PdfPathSegmentKind.Rectangle,
                Point1 = glyph.Quad.BottomLeft,
                Point2 = glyph.Quad.BottomRight,
                Point3 = glyph.Quad.TopRight,
                Point4 = glyph.Quad.TopLeft,
            });
            ReportClip(new PdfPath(segments), PdfFillRule.NonZeroWinding, PdfClipKind.Text, glyphs);
            frame.TextClip.Clear();
        }
    }

    /// <summary>
    ///     Executes a text state operator.
    /// </summary>
    /// <param name="operator">The operator.</param>
    /// <param name="operands">The operands, checked against the signature.</param>
    private void ExecuteTextState(string @operator, Operands operands)
    {
        switch (@operator)
        {
            case "Tc":
                _state = _state with { CharacterSpacing = operands.Number(0) };
                break;

            case "Tw":
                _state = _state with { WordSpacing = operands.Number(0) };
                break;

            case "Tz":
                _state = _state with { HorizontalScaling = operands.Number(0) };
                break;

            case "TL":
                _state = _state with { Leading = operands.Number(0) };
                break;

            case "Ts":
                _state = _state with { TextRise = operands.Number(0) };
                break;

            case "Tr":
                SetRenderingMode(operands.Number(0));
                break;

            default:
                SelectFont(operands.Name(0), operands.Number(1));
                break;
        }
    }

    /// <summary>
    ///     Sets the text rendering mode (<c>Tr</c>), reporting values that are not 0 to 7.
    /// </summary>
    /// <param name="value">The operand.</param>
    private void SetRenderingMode(double value)
    {
        if (value is >= 0 and <= 7 && double.IsInteger(value))
        {
            _state = _state with { TextRenderingMode = (PdfTextRenderingMode)(int)value };
            return;
        }

        Report(PdfContentIssueKind.OperandMismatch, $"{value} is not a text rendering mode (0 to 7); the operation is skipped.");
    }

    /// <summary>
    ///     Selects the font and size (<c>Tf</c>); a missing font is replaced by the fallback font.
    /// </summary>
    /// <param name="name">The font resource name.</param>
    /// <param name="size">The font size.</param>
    private void SelectFont(PdfName name, double size)
    {
        var resource = LookupResource("Font", name, out var objectId);
        PdfDocumentFont font;
        if (resource is PdfDictionary dictionary)
        {
            font = GetFont(dictionary, objectId, name);
        }
        else
        {
            if (resource is not null)
            {
                ReportResource(PdfContentIssueKind.FontError, $"The font resource {name} is not a font dictionary; the fallback font is used.", PdfErrorCodes.ResourceInvalid, "Font", name);
            }

            font = PdfDocumentFont.Fallback;
        }

        _state = _state with { Font = font, FontSize = size, FontResourceName = name };
    }

    /// <summary>
    ///     Gets the decoded font of a font dictionary from the cache, loading it on first use.
    /// </summary>
    /// <remarks>
    ///     A font that loads with warnings is reported once, when it is loaded. Its streams are decoded within the
    ///     run's font limit; a font loaded without a stream the limit refused is reported, and is loaded again in the
    ///     next run.
    /// </remarks>
    /// <param name="dictionary">The font dictionary.</param>
    /// <param name="objectId">Its object identifier when it is indirect; otherwise null.</param>
    /// <param name="name">The resource name, for the report, or null.</param>
    /// <returns>The decoded font.</returns>
    private PdfDocumentFont GetFont(PdfDictionary dictionary, PdfObjectId? objectId, PdfName? name)
    {
        var resolver = Frame.Resolver;
        var cache = _cache;
        if (objectId is { } id ? cache.FontsById.TryGetValue((resolver, id), out var cached) : cache.FontsByDictionary.TryGetValue(dictionary, out cached))
        {
            return cached;
        }

        // Loading a font parses its streams, which cannot be interrupted, so poll before starting. The streams are
        // decoded within this run's font budget: the cache is shared, so the budget is set for this load only and the
        // previous one (of a run this one is nested in) is restored
        _cancellationToken.ThrowIfCancellationRequested();
        var streams = cache.FontStreams;
        var refusals = streams.BudgetRefusals;
        var previousBudget = streams.Budget;
        streams.Budget = _fontBytes;
        PdfDocumentFont font;
        try
        {
            font = PdfDocumentFont.Load(dictionary, resolver, streams);
        }
        finally
        {
            streams.Budget = previousBudget;
        }

        var limited = streams.BudgetRefusals != refusals;
        if (objectId is { } key)
        {
            cache.FontsById[(resolver, key)] = font;
            if (limited)
            {
                cache.LimitedFontsById.Add((resolver, key));
            }
        }
        else
        {
            cache.FontsByDictionary[dictionary] = font;
            if (limited)
            {
                cache.LimitedFontsByDictionary.Add(dictionary);
            }
        }

        if (font.Issues.Count > 0)
        {
            // The issue names only the first defect; it carries the font, whose Issues list every one
            var more = font.Issues.Count > 1 ? $" ({font.Issues.Count - 1} more)" : string.Empty;
            DeliverIssue(
                CreateIssue(PdfContentIssueKind.FontError, $"The font {name?.ToString() ?? font.ToString()} has defects: {font.Issues[0].Message}{more}") with
                {
                    Code = PdfErrorCodes.FontDefect,
                    Font = font,
                    FontResourceName = name,
                });
        }

        if (limited)
        {
            var shared = _fontBytes.IsSharedSpent;
            var fontLimit = shared ? _options.SharedBudget!.FontBytes.Total : _options.MaxFontBytes;
            var owner = shared ? "the shared budget's" : "the run's limit of";
            DeliverIssue(
                CreateIssue(
                    PdfContentIssueKind.FontError,
                    $"The font {name?.ToString() ?? font.ToString()} is loaded without the font streams beyond {owner} {fontLimit} decoded font bytes (MaxFontBytes).") with
                {
                    Code = PdfErrorCodes.LimitExceeded,
                    FontResourceName = name,
                    LimitName = nameof(PdfInterpreterOptions.MaxFontBytes),
                    LimitValue = fontLimit,
                });
        }

        return font;
    }

    /// <summary>
    ///     Executes a text positioning operator; outside a text object it is reported and executed anyway.
    /// </summary>
    /// <param name="operator">The operator.</param>
    /// <param name="operands">The operands, checked against the signature.</param>
    private void ExecuteTextPositioning(string @operator, Operands operands)
    {
        CheckInText(@operator);
        var text = Frame.Text;
        bool moved;
        switch (@operator)
        {
            case "Td":
                moved = text.MoveLine(operands.Number(0), operands.Number(1));
                break;

            case "TD":
                _state = _state with { Leading = -operands.Number(1) };
                moved = text.MoveLine(operands.Number(0), operands.Number(1));
                break;

            case "Tm":
                moved = TryReadMatrix(operands, out var matrix);
                if (moved)
                {
                    text.SetMatrix(matrix);
                }

                break;

            default:
                moved = text.MoveLine(0, -_state.Leading);
                break;
        }

        if (!moved)
        {
            Report(PdfContentIssueKind.OperandMismatch, $"{@operator} moves the text out of range; the text position is unchanged.");
        }
    }

    /// <summary>
    ///     Executes a text-showing operator; outside a text object it is reported and executed anyway.
    /// </summary>
    /// <param name="operator">The operator.</param>
    /// <param name="operands">The operands, checked against the signature.</param>
    private void ExecuteTextShowing(string @operator, Operands operands)
    {
        CheckInText(@operator);
        var glyphIndex = 0;
        switch (@operator)
        {
            case "Tj":
                ShowString((PdfString)operands.Get(0), ref glyphIndex);
                break;

            case "'":
                NextLine();
                ShowString((PdfString)operands.Get(0), ref glyphIndex);
                break;

            case "\"":
                _state = _state with { WordSpacing = operands.Number(0), CharacterSpacing = operands.Number(1) };
                NextLine();
                ShowString((PdfString)operands.Get(2), ref glyphIndex);
                break;

            default:
                ShowArray((PdfArray)operands.Get(0), ref glyphIndex);
                break;
        }
    }

    /// <summary>
    ///     Moves to the next line by the leading, as <c>T*</c> does, for <c>'</c> and <c>"</c>.
    /// </summary>
    private void NextLine()
    {
        if (!Frame.Text.MoveLine(0, -_state.Leading))
        {
            Report(PdfContentIssueKind.OperandMismatch, "The next line is out of range; the text position is unchanged.");
        }
    }

    /// <summary>
    ///     Reports a text operator used outside a text object.
    /// </summary>
    /// <param name="operator">The operator.</param>
    private void CheckInText(string @operator)
    {
        if (!Frame.InText)
        {
            Report(PdfContentIssueKind.OperatorOutOfContext, $"{@operator} outside BT and ET; it is executed with the current text matrices.");
        }
    }

    /// <summary>
    ///     Shows the strings of a <c>TJ</c> array and applies its position adjustments.
    /// </summary>
    /// <param name="array">The array of strings and numbers.</param>
    /// <param name="glyphIndex">The index of the next glyph in the operation.</param>
    private void ShowArray(PdfArray array, ref int glyphIndex)
    {
        var vertical = (_state.Font ?? PdfDocumentFont.Fallback).IsVertical;
        var reportedOther = false;
        foreach (var item in array)
        {
            // Every element is work, so a fan-out of forms showing long arrays stays within the operation limit
            if (_stopped || !TryCountOperation())
            {
                return;
            }

            switch (item)
            {
                case PdfString text:
                    ShowString(text, ref glyphIndex);
                    break;

                case PdfNumber number:
                    var (tx, ty) = TextPositioner.GetAdjustment(number.ToDouble(), _state, vertical);
                    if (!Frame.Text.Advance(tx, ty))
                    {
                        Report(PdfContentIssueKind.OperandMismatch, "A TJ adjustment moves the text out of range; it is ignored.");
                    }

                    break;

                default:
                    if (!reportedOther)
                    {
                        reportedOther = true;
                        Report(PdfContentIssueKind.OperandMismatch, "The TJ array holds values that are neither strings nor numbers; they are ignored.");
                    }

                    break;
            }
        }
    }

    /// <summary>
    ///     Shows a string: splits it into character codes with the current font and shows each glyph.
    /// </summary>
    /// <param name="text">The string.</param>
    /// <param name="glyphIndex">The index of the next glyph in the operation; advanced for each code.</param>
    private void ShowString(PdfString text, ref int glyphIndex)
    {
        var font = _state.Font;
        if (font is null)
        {
            Report(PdfContentIssueKind.FontError, "Text is shown before a font is selected; the fallback font is used.", PdfErrorCodes.TextNoFont);
            font = PdfDocumentFont.Fallback;
            _state = _state with { Font = font };
        }

        var bytes = text.Bytes;
        var offset = 0;
        while (offset < bytes.Length && !_stopped)
        {
            // Every glyph is counted, also one that is skipped, so a fan-out of forms showing long strings stays
            // within the glyph limit
            if (!TryCountGlyph())
            {
                return;
            }

            var code = font.ReadCode(bytes.Span[offset..], out var length);
            ShowGlyph(font, bytes.Slice(offset, length), code, glyphIndex++);
            offset += length;
        }
    }

    /// <summary>
    ///     Shows one glyph: reports it (unless it is invisible and skipped), interprets a Type 3 glyph procedure, and
    ///     advances the text matrix.
    /// </summary>
    /// <param name="font">The font.</param>
    /// <param name="bytes">The code's bytes.</param>
    /// <param name="code">The code.</param>
    /// <param name="glyphIndex">The index of the glyph in the operation.</param>
    private void ShowGlyph(PdfDocumentFont font, ReadOnlyMemory<byte> bytes, int code, int glyphIndex)
    {
        var frame = Frame;
        var vertical = font.IsVertical;
        var width = font.GetWidth(code);
        var (verticalAdvance, vx, vy) = vertical ? font.GetVerticalMetrics(code) : (0.0, 0.0, 0.0);
        var wordSpacing = bytes.Length == 1 && code == 32;
        var (tx, ty) = TextPositioner.GetGlyphDisplacement(vertical ? verticalAdvance : width, _state, wordSpacing, vertical);

        var mode = _state.TextRenderingMode;
        if (mode != PdfTextRenderingMode.Invisible || !_options.SkipInvisibleText)
        {
            DeliverGlyph(frame, font, new GlyphCode(bytes, code, glyphIndex), (width, vx, vy), (tx, ty));
        }

        if (!frame.Text.Advance(tx, ty))
        {
            Report(PdfContentIssueKind.OperandMismatch, "A glyph advances the text out of range; the text position is unchanged.");
        }
    }

    /// <summary>
    ///     Delivers one glyph to the device, collects it for a text clip, and runs its Type 3 glyph procedure.
    /// </summary>
    /// <param name="frame">The running frame.</param>
    /// <param name="font">The font.</param>
    /// <param name="glyph">The code, its bytes, and the index of the glyph in the operation.</param>
    /// <param name="metrics">The glyph's width w0 and position vector (vx, vy) at font size 1.</param>
    /// <param name="displacement">The displacement (tx, ty) in text space.</param>
    private void DeliverGlyph(
        ExecutionFrame frame,
        PdfDocumentFont font,
        GlyphCode glyph,
        (double Width, double Vx, double Vy) metrics,
        (double Tx, double Ty) displacement)
    {
        if (!frame.Text.TryGetRenderingMatrix(_state, out var renderingMatrix) ||
            !TryCreateGlyphEvent(font, glyph, renderingMatrix, metrics, displacement, out var glyphEvent))
        {
            Report(PdfContentIssueKind.OperandMismatch, "A glyph is positioned out of range; it is not reported.");
            return;
        }

        // Glyphs in hidden optional content are flagged; with SkipHiddenOptionalContent they are not delivered
        // and their Type 3 procedure is not run, but a text clip still collects them (the clip is state)
        var hidden = InHiddenOptionalContent;
        glyphEvent = glyphEvent with { IsOptionalContentHidden = hidden };
        var skipped = SkipsHiddenContent(hidden);
        if (!skipped)
        {
            _device.ShowGlyph(in glyphEvent);
        }

        if (_state.TextRenderingMode >= PdfTextRenderingMode.FillClip)
        {
            frame.TextClip.Add(glyphEvent);
        }

        if (!skipped)
        {
            RunType3Glyph(font, glyph.Code, renderingMatrix);
        }
    }

    /// <summary>
    ///     Builds the event of one glyph: its origin, box, and advance in page space.
    /// </summary>
    /// <param name="font">The font.</param>
    /// <param name="glyph">The code, its bytes, and the index of the glyph in the operation.</param>
    /// <param name="renderingMatrix">The text rendering matrix.</param>
    /// <param name="metrics">The glyph's width w0 and position vector (vx, vy) at font size 1.</param>
    /// <param name="displacement">The displacement (tx, ty) in text space.</param>
    /// <param name="glyphEvent">The event.</param>
    /// <returns><see langword="true"/> when every coordinate is finite.</returns>
    private bool TryCreateGlyphEvent(
        PdfDocumentFont font,
        GlyphCode glyph,
        PdfMatrix renderingMatrix,
        (double Width, double Vx, double Vy) metrics,
        (double Tx, double Ty) displacement,
        out PdfGlyphEvent glyphEvent)
    {
        glyphEvent = default;

        // The glyph box in text space at font size 1; vertical writing hangs it from the vertical origin
        var (bottom, top) = GetVerticalExtent(font);
        var (dx, dy) = font.IsVertical ? (-metrics.Vx, -metrics.Vy) : (0.0, 0.0);
        if (!PdfQuadrilateral.TryCreate(renderingMatrix, dx, bottom + dy, metrics.Width + dx, top + dy, out var quad) ||
            !TextPositioner.TryMultiply(Frame.Text.TextMatrix, _state.Transform, out var textToPage))
        {
            return false;
        }

        // The advance in page space is the displacement through the linear part of Tm × CTM
        var advance = (
            (displacement.Tx * textToPage.A) + (displacement.Ty * textToPage.C),
            (displacement.Tx * textToPage.B) + (displacement.Ty * textToPage.D));
        if (!double.IsFinite(advance.Item1) || !double.IsFinite(advance.Item2))
        {
            return false;
        }

        glyphEvent = new PdfGlyphEvent
        {
            Font = font,
            Bytes = glyph.Bytes,
            CharacterCode = glyph.Code,
            Unicode = font.GetUnicode(glyph.Code),
            Cid = font.GetCid(glyph.Code),
            GlyphId = font.GetGlyphId(glyph.Code),
            GlyphName = font.GetGlyphName(glyph.Code),
            FontSize = _state.FontSize,
            Width = metrics.Width,
            TextRenderingMatrix = renderingMatrix,
            Origin = (renderingMatrix.E, renderingMatrix.F),
            Advance = advance,
            Quad = quad,
            Bounds = quad.GetBounds(),
            RenderingMode = _state.TextRenderingMode,
            IsVertical = font.IsVertical,
            IsType3 = font.Kind == PdfDocumentFontKind.Type3,
            IndexInOperation = glyph.Index,
            Location = CurrentLocation,
            State = _state,
            MarkedContent = Frame.MarkedContent,
        };
        return true;
    }

    /// <summary>
    ///     Gets the bottom and top of a font's glyph boxes in text space at font size 1.
    /// </summary>
    /// <remarks>
    ///     Type 3 fonts: the <c>/FontBBox</c> mapped by the font matrix. Other fonts: the descriptor's descent and
    ///     ascent, else its font bounding box, else the standard 14 font's metrics, else −0.2 to 0.8.
    /// </remarks>
    /// <param name="font">The font.</param>
    /// <returns>The bottom and top.</returns>
    private static (double Bottom, double Top) GetVerticalExtent(PdfDocumentFont font)
    {
        if (font.Kind == PdfDocumentFontKind.Type3)
        {
            return font.Type3BoundingBox is { } box &&
                   PdfQuadrilateral.TryCreate(font.FontMatrix, box.Left, box.Bottom, box.Right, box.Top, out var mapped)
                ? (mapped.GetBounds().Bottom, mapped.GetBounds().Top)
                : (DefaultDescent, DefaultAscent);
        }

        if (font.Descriptor is { } descriptor)
        {
            if (descriptor.Ascent is not 0 || descriptor.Descent is not 0)
            {
                return (descriptor.Descent / 1000.0, descriptor.Ascent / 1000.0);
            }

            if (descriptor.FontBoundingBox is { Height: > 0 } bounds)
            {
                return (bounds.Bottom / 1000.0, bounds.Top / 1000.0);
            }
        }

        if (font.StandardFont is { } standard)
        {
            var standardMetrics = PdfStandardFont.Get(standard).Metrics;
            return (standardMetrics.Descent / 1000.0, standardMetrics.Ascent / 1000.0);
        }

        return (DefaultDescent, DefaultAscent);
    }

    /// <summary>
    ///     Interprets the glyph procedure of a Type 3 glyph just shown, when the options and the rendering mode ask for
    ///     it.
    /// </summary>
    /// <remarks>
    ///     The procedure runs with CTM = font matrix × text rendering matrix, with the font's resources (else the
    ///     showing content's), and with its own text matrices; the graphics state is restored afterwards. A missing
    ///     procedure is reported; nesting beyond <see cref="PdfInterpreterOptions.MaxType3Depth"/> and procedures that
    ///     show themselves are skipped with an issue.
    /// </remarks>
    /// <param name="font">The font.</param>
    /// <param name="code">The code.</param>
    /// <param name="renderingMatrix">The text rendering matrix of the glyph.</param>
    private void RunType3Glyph(PdfDocumentFont font, int code, PdfMatrix renderingMatrix)
    {
        if (font.Kind != PdfDocumentFontKind.Type3 || !_options.InterpretType3Glyphs ||
            _state.TextRenderingMode is PdfTextRenderingMode.Invisible or PdfTextRenderingMode.Clip)
        {
            return;
        }

        if (font.GetType3CharProc(code) is not { } procedure)
        {
            Report(PdfContentIssueKind.FontError, $"The Type 3 font has no glyph procedure for code {code}; nothing is drawn.");
            return;
        }

        var scope = Frame.Scope;
        if (scope.IsRunning(procedure, null))
        {
            Report(PdfContentIssueKind.RecursiveForm, $"The glyph procedure of code {code} shows itself; it is not interpreted again.");
            return;
        }

        if (scope.Count(PdfContentScopeKind.Type3Glyph) >= _options.MaxType3Depth)
        {
            ReportLimit(PdfContentIssueKind.RecursionDepthExceeded, $"Type 3 glyphs are nested deeper than {_options.MaxType3Depth}; the glyph procedure is not interpreted.", nameof(PdfInterpreterOptions.MaxType3Depth), _options.MaxType3Depth);
            return;
        }

        // The glyph's own matrix is the font matrix × the text rendering matrix without the CTM
        if (!TextPositioner.TryMultiply(font.FontMatrix, renderingMatrix, out var transform) ||
            !TextPositioner.TryCreate(_state.FontSize * _state.HorizontalScaling / 100.0, 0, 0, _state.FontSize, 0, _state.TextRise, out var parameters) ||
            !TextPositioner.TryMultiply(parameters, Frame.Text.TextMatrix, out var textMatrix) ||
            !TextPositioner.TryMultiply(font.FontMatrix, textMatrix, out var glyphMatrix))
        {
            Report(PdfContentIssueKind.OperandMismatch, "The Type 3 glyph matrix is out of range; the glyph procedure is not interpreted.");
            return;
        }

        var glyphName = font.GetGlyphName(code) is { } name ? new PdfName(name) : null;
        var glyphScope = new PdfContentScope(
            PdfContentScopeKind.Type3Glyph, scope, Frame.OperationIndex, glyphName, null, procedure, font.Type3Resources ?? Frame.Resources, Frame.Resolver)
        { Font = font };
        RunNested(new NestedContent
        {
            Scope = glyphScope,
            Stream = procedure,
            Matrix = glyphMatrix,
            Transform = transform,
            BoundingBox = font.Type3BoundingBox,
        });
    }

    /// <summary>
    ///     Executes <c>d0</c> or <c>d1</c>, which only belong in Type 3 glyph procedures; elsewhere they are reported.
    /// </summary>
    /// <remarks>
    ///     <c>d1</c> declares the glyph uncolored: the rest of the procedure takes the color of the text, so its color
    ///     operators are ignored (ISO 32000-2 §9.6.5). Only the procedure's own content stream is locked; a form it
    ///     draws starts unlocked.
    /// </remarks>
    /// <param name="operator">The operator.</param>
    private void ExecuteGlyphMetrics(string @operator)
    {
        if (Frame.Scope.Kind != PdfContentScopeKind.Type3Glyph)
        {
            Report(PdfContentIssueKind.OperatorOutOfContext, $"{@operator} outside a Type 3 glyph procedure; it is ignored.");
            return;
        }

        if (@operator == "d1")
        {
            Frame.ColorsLocked = true;
        }
    }

    /// <summary>
    ///     One character code being shown.
    /// </summary>
    /// <param name="Bytes">The code's bytes in the shown string.</param>
    /// <param name="Code">The code.</param>
    /// <param name="Index">The index of the glyph among the glyphs of its operation.</param>
    private readonly record struct GlyphCode(ReadOnlyMemory<byte> Bytes, int Code, int Index);
}
