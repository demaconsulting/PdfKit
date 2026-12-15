namespace DemaConsulting.PdfKit;

/// <summary>
///     The path construction, painting, and clipping operators of <see cref="PdfContentInterpreter"/>:
///     <c>m l c v y h re</c>, <c>S s f F f* B B* b b* n</c>, and <c>W W*</c>.
/// </summary>
public sealed partial class PdfContentInterpreter
{
    /// <summary>
    ///     Executes a path construction operator.
    /// </summary>
    /// <remarks>
    ///     A line or curve without a current point begins a subpath at its end point instead, with an issue (mainstream
    ///     readers do the same); points that transform out of range are skipped with an issue; <c>h</c> without a
    ///     subpath to close is skipped with an <see cref="PdfContentIssueKind.OperatorOutOfContext"/> issue.
    /// </remarks>
    /// <param name="operator">The operator.</param>
    /// <param name="operands">The operands, checked against the signature.</param>
    private void ExecutePathConstruction(string @operator, Operands operands)
    {
        var path = Frame.Path;
        var transform = _state.Transform;
        bool added;
        switch (@operator)
        {
            case "m":
                added = path.MoveTo(operands.Number(0), operands.Number(1), transform);
                break;

            case "h":
                if (!path.ClosePath())
                {
                    Report(PdfContentIssueKind.OperatorOutOfContext, "h has no subpath to close; the operation is skipped.");
                }

                return;

            case "re":
                added = path.Rectangle(operands.Number(0), operands.Number(1), operands.Number(2), operands.Number(3), transform);
                break;

            default:
                added = AddLineOrCurve(@operator, operands);
                break;
        }

        if (!added)
        {
            Report(PdfContentIssueKind.OperandMismatch, $"The point of {@operator} is out of range; the operation is skipped.");
        }
    }

    /// <summary>
    ///     Adds a line (<c>l</c>) or curve (<c>c</c>, <c>v</c>, <c>y</c>), starting a subpath at its end point when
    ///     there is no current point.
    /// </summary>
    /// <param name="operator">The operator.</param>
    /// <param name="operands">The operands.</param>
    /// <returns><see langword="true"/> when the segment (or the substitute move) was added.</returns>
    private bool AddLineOrCurve(string @operator, Operands operands)
    {
        var path = Frame.Path;
        var transform = _state.Transform;
        var end = (operands.Number(operands.Count - 2), operands.Number(operands.Count - 1));
        if (!path.HasCurrentPoint)
        {
            Report(PdfContentIssueKind.OperatorOutOfContext, $"{@operator} has no current point; a subpath begins at its end point.", PdfErrorCodes.ContentNoCurrentPoint);
            return path.MoveTo(end.Item1, end.Item2, transform);
        }

        return @operator switch
        {
            "l" => path.LineTo(end.Item1, end.Item2, transform),
            "c" => path.CurveTo((operands.Number(0), operands.Number(1)), (operands.Number(2), operands.Number(3)), end, transform),
            "v" => path.CurveTo(null, (operands.Number(0), operands.Number(1)), end, transform),
            _ => path.CurveTo((operands.Number(0), operands.Number(1)), end, end, transform),
        };
    }

    /// <summary>
    ///     Executes a path painting operator: reports the painted path, then applies a pending clip, then ends the
    ///     path. The segments of each reported path count against the path segment limit.
    /// </summary>
    /// <param name="operator">The operator.</param>
    private void ExecutePathPainting(string @operator)
    {
        var (fill, stroke, close, rule) = @operator switch
        {
            "S" => (false, true, false, PdfFillRule.NonZeroWinding),
            "s" => (false, true, true, PdfFillRule.NonZeroWinding),
            "f" or "F" => (true, false, false, PdfFillRule.NonZeroWinding),
            "f*" => (true, false, false, PdfFillRule.EvenOdd),
            "B" => (true, true, false, PdfFillRule.NonZeroWinding),
            "B*" => (true, true, false, PdfFillRule.EvenOdd),
            "b" => (true, true, true, PdfFillRule.NonZeroWinding),
            "b*" => (true, true, true, PdfFillRule.EvenOdd),
            _ => (false, false, false, PdfFillRule.NonZeroWinding),
        };

        var frame = Frame;
        var hidden = InHiddenOptionalContent;
        var path = frame.Path.Build(close);
        if (!path.IsEmpty && (fill || stroke) && TryCountPathSegments(path) && !SkipsHiddenContent(hidden))
        {
            var pathEvent = new PdfPathEvent
            {
                Path = path,
                IsFilled = fill,
                FillRule = rule,
                IsStroked = stroke,
                IsClosed = close,
                Location = CurrentLocation,
                State = _state,
                MarkedContent = frame.MarkedContent,
                IsOptionalContentHidden = hidden,
            };
            _device.PaintPath(in pathEvent);
        }

        // W and W* take effect after the painting operator that ends the path (ISO 32000-2 §8.5.4)
        if (frame.PendingClip is { } clipRule && !path.IsEmpty)
        {
            ReportClip(path, clipRule, PdfClipKind.Path);
        }

        frame.PendingClip = null;
        frame.Path.Clear();
    }

    /// <summary>
    ///     Applies a clipping path to the clip bounds of the state, then reports it to the device, counting its
    ///     segments against the path segment limit.
    /// </summary>
    /// <remarks>
    ///     The clip bounds are updated before the limit check, so that tracking does not depend on the segment limit,
    ///     and whether or not the clip is inside hidden optional content (a clip in hidden content still clips what
    ///     follows). The reported event carries the state after the intersection.
    /// </remarks>
    /// <param name="path">The path in page space.</param>
    /// <param name="rule">The fill rule.</param>
    /// <param name="kind">The source of the clip.</param>
    /// <param name="glyphs">The glyphs of a text clip, or null for the other kinds.</param>
    private void ReportClip(PdfPath path, PdfFillRule rule, PdfClipKind kind, IReadOnlyList<PdfGlyphEvent>? glyphs = null)
    {
        _state = _state.WithClip(path.GetBounds());
        if (!TryCountPathSegments(path))
        {
            return;
        }

        var clipEvent = new PdfClipEvent
        {
            Path = path,
            FillRule = rule,
            Kind = kind,
            Location = CurrentLocation,
            State = _state,
            MarkedContent = Frame.MarkedContent,
            Glyphs = glyphs,
            IsOptionalContentHidden = InHiddenOptionalContent,
        };
        _device.Clip(in clipEvent);
    }
}
