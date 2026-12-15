using DemaConsulting.PdfKit.Objects;

namespace DemaConsulting.PdfKit;

/// <summary>
///     The marked-content and compatibility operators of <see cref="PdfContentInterpreter"/>:
///     <c>BMC BDC EMC MP DP</c> and <c>BX EX</c>.
/// </summary>
public sealed partial class PdfContentInterpreter
{
    /// <summary>
    ///     Executes a marked-content operator.
    /// </summary>
    /// <param name="operator">The operator.</param>
    /// <param name="operands">The operands, checked against the signature.</param>
    private void ExecuteMarkedContent(string @operator, Operands operands)
    {
        switch (@operator)
        {
            case "BMC":
                BeginMarkedContent(operands.Name(0), null, null);
                break;

            case "BDC":
                BeginMarkedContent(operands.Name(0), ResolvePropertyList(operands.Get(1), out var name), name);
                break;

            case "EMC":
                EndMarkedContent();
                break;

            case "MP":
                MarkPoint(operands.Name(0), null, null);
                break;

            default:
                MarkPoint(operands.Name(0), ResolvePropertyList(operands.Get(1), out var pointName), pointName);
                break;
        }
    }

    /// <summary>
    ///     Resolves the property list operand of <c>BDC</c> or <c>DP</c>: an inline dictionary, or a name of the
    ///     resources' <c>/Properties</c> dictionary (a missing name is reported).
    /// </summary>
    /// <param name="operand">The operand.</param>
    /// <param name="name">The resource name when the operand is a name; otherwise null.</param>
    /// <returns>The property list, or null when the name is not defined or is not a dictionary.</returns>
    private PdfDictionary? ResolvePropertyList(PdfObject operand, out PdfName? name)
    {
        name = operand as PdfName;
        if (name is null)
        {
            return (PdfDictionary)operand;
        }

        var resource = LookupResource("Properties", name, out _);
        if (resource is not null and not PdfDictionary)
        {
            ReportResource(PdfContentIssueKind.MissingResource, $"The property list {name} is not a dictionary; it is ignored.", PdfErrorCodes.ResourceInvalid, "Properties", name);
        }

        return resource as PdfDictionary;
    }

    /// <summary>
    ///     Begins a marked-content sequence; beyond the depth limit it is counted but not tracked.
    /// </summary>
    /// <remarks>
    ///     A <c>BDC /OC</c> sequence is evaluated against the document's optional content. A sequence beyond the depth
    ///     limit is not tracked, so optional content nested that deep is not evaluated (approximation; the depth limit
    ///     is reported as an issue).
    /// </remarks>
    /// <param name="tag">The tag.</param>
    /// <param name="properties">The property list, or null.</param>
    /// <param name="propertiesName">The property list's resource name, or null.</param>
    private void BeginMarkedContent(PdfName tag, PdfDictionary? properties, PdfName? propertiesName)
    {
        var frame = Frame;
        if ((frame.MarkedContent?.Depth ?? 0) >= _options.MaxStateDepth)
        {
            frame.ExcessMarkedContent++;
            if (!_markedContentDepthReported)
            {
                _markedContentDepthReported = true;
                ReportLimit(PdfContentIssueKind.StateDepthExceeded, $"Marked content is nested deeper than {_options.MaxStateDepth}; deeper sequences are not tracked.", nameof(PdfInterpreterOptions.MaxStateDepth), _options.MaxStateDepth);
            }

            return;
        }

        // Marked content that names optional content (BDC /OC) is hidden when its group or membership dictionary is
        // off; the flag is inherited by everything inside, however deep
        var hidden = tag.Value == "OC" && properties is not null && IsHiddenByOptionalContent(properties, frame.Resolver);
        var node = new PdfMarkedContent(tag, properties, propertiesName, frame.MarkedContent, CurrentLocation, hidden);
        frame.MarkedContent = node;
        var markedContentEvent = CreateMarkedContentEvent(node);
        _device.BeginMarkedContent(in markedContentEvent);
    }

    /// <summary>
    ///     Ends the innermost marked-content sequence (<c>EMC</c>); an <c>EMC</c> without a sequence begun in the same
    ///     content is reported and ignored.
    /// </summary>
    private void EndMarkedContent()
    {
        var frame = Frame;
        if (frame.ExcessMarkedContent > 0)
        {
            frame.ExcessMarkedContent--;
            return;
        }

        if (frame.MarkedContent is not { } node || ReferenceEquals(node, frame.MarkedContentBase))
        {
            Report(PdfContentIssueKind.UnbalancedMarkedContent, "EMC has no matching BMC or BDC in this content; it is ignored.");
            return;
        }

        var markedContentEvent = CreateMarkedContentEvent(node);
        frame.MarkedContent = node.Parent;
        _device.EndMarkedContent(in markedContentEvent);
    }

    /// <summary>
    ///     Ends the marked-content sequences a content stream left open, reporting each (unless the run stopped at a
    ///     run limit, which leaves sequences open that the content may well have ended).
    /// </summary>
    /// <param name="frame">The content stream that ended.</param>
    private void CloseOpenMarkedContent(ExecutionFrame frame)
    {
        while (frame.MarkedContent is { } node && !ReferenceEquals(node, frame.MarkedContentBase))
        {
            if (!_stopped)
            {
                Report(PdfContentIssueKind.UnbalancedMarkedContent, $"The marked content {node.Tag} is not ended in its content; it is ended there.");
            }
            var markedContentEvent = CreateMarkedContentEvent(node);
            frame.MarkedContent = node.Parent;
            _device.EndMarkedContent(in markedContentEvent);
        }
    }

    /// <summary>
    ///     Reports a marked-content point (<c>MP</c>, <c>DP</c>).
    /// </summary>
    /// <param name="tag">The tag.</param>
    /// <param name="properties">The property list, or null.</param>
    /// <param name="propertiesName">The property list's resource name, or null.</param>
    private void MarkPoint(PdfName tag, PdfDictionary? properties, PdfName? propertiesName)
    {
        var markedContentEvent = new PdfMarkedContentEvent
        {
            Tag = tag,
            Properties = properties,
            PropertiesName = propertiesName,
            Mcid = properties?.Get("MCID") is PdfInteger { Value: >= int.MinValue and <= int.MaxValue } mcid ? (int)mcid.Value : null,
            Location = CurrentLocation,
            State = _state,
            MarkedContent = Frame.MarkedContent,
        };
        _device.MarkPoint(in markedContentEvent);
    }

    /// <summary>
    ///     Creates the event of a marked-content sequence beginning or ending.
    /// </summary>
    /// <param name="node">The sequence.</param>
    /// <returns>The event.</returns>
    private PdfMarkedContentEvent CreateMarkedContentEvent(PdfMarkedContent node) => new()
    {
        Tag = node.Tag,
        Properties = node.Properties,
        PropertiesName = node.PropertiesName,
        Mcid = node.Mcid,
        Location = CurrentLocation,
        State = _state,
        MarkedContent = node,
    };

    /// <summary>
    ///     Executes <c>BX</c> or <c>EX</c>: inside a compatibility section unknown operators are not reported.
    /// </summary>
    /// <param name="operator">The operator.</param>
    private void ExecuteCompatibility(string @operator)
    {
        var frame = Frame;
        if (@operator == "BX")
        {
            frame.CompatibilityDepth++;
        }
        else if (frame.CompatibilityDepth > 0)
        {
            frame.CompatibilityDepth--;
        }
        else
        {
            Report(PdfContentIssueKind.OperatorOutOfContext, "EX without BX; it is ignored.");
        }
    }
}
