using DemaConsulting.PdfKit.Interpretation;
using DemaConsulting.PdfKit.Objects;

namespace DemaConsulting.PdfKit;

/// <summary>
///     The XObject, inline image, and shading operators of <see cref="PdfContentInterpreter"/>: <c>Do</c>,
///     <c>BI</c>, and <c>sh</c>, with the nested runs of form XObjects and Type 3 glyph procedures.
/// </summary>
public sealed partial class PdfContentInterpreter
{
    /// <summary>
    ///     Executes <c>Do</c>: paints an image XObject or runs a form XObject.
    /// </summary>
    /// <remarks>
    ///     PostScript XObjects are ignored (ISO 32000-2 §8.8.2: they are not rendered); other subtypes are reported.
    /// </remarks>
    /// <param name="name">The XObject resource name.</param>
    private void ExecuteXObject(PdfName name)
    {
        var resource = LookupResource("XObject", name, out var objectId);
        if (resource is null)
        {
            return;
        }

        if (resource is not PdfStream stream)
        {
            Report(PdfContentIssueKind.MissingResource, $"The XObject {name} is not a stream; it is ignored.");
            return;
        }

        switch (TryResolve(stream.Dictionary.Get(PdfName.Subtype)))
        {
            case PdfName { Value: "Image" }:
                PaintImage(stream, null, stream.Dictionary, name, objectId);
                break;

            case PdfName { Value: "Form" }:
                DrawForm(stream, name, objectId);
                break;

            case PdfName { Value: "PS" }:
                break;

            default:
                Report(PdfContentIssueKind.MissingResource, $"The XObject {name} is neither an image nor a form; it is ignored.");
                break;
        }
    }

    /// <summary>
    ///     Runs a form XObject drawn by <c>Do</c>, unless it is already running (a cycle) or nested too deep.
    /// </summary>
    /// <param name="stream">The form stream.</param>
    /// <param name="name">The resource name.</param>
    /// <param name="objectId">The form's object identifier, or null.</param>
    private void DrawForm(PdfStream stream, PdfName name, PdfObjectId? objectId)
    {
        var scope = Frame.Scope;
        if (scope.IsRunning(stream, objectId))
        {
            Report(PdfContentIssueKind.RecursiveForm, $"The form {name} draws itself; it is not drawn again.");
            return;
        }

        if (scope.Count(PdfContentScopeKind.Form) >= _options.MaxFormDepth)
        {
            Report(PdfContentIssueKind.RecursionDepthExceeded, $"Forms are nested deeper than {_options.MaxFormDepth}; the form {name} is not drawn.");
            return;
        }

        RunFormContent(new PdfContentScope(PdfContentScopeKind.Form, scope, Frame.OperationIndex, name, objectId, stream), stream);
    }

    /// <summary>
    ///     Runs the content of a form XObject: CTM' = <c>/Matrix</c> × CTM, a clip to <c>/BBox</c>, and the form's
    ///     <c>/Resources</c> (else those of the invoking content).
    /// </summary>
    /// <param name="scope">The form's scope.</param>
    /// <param name="stream">The form stream.</param>
    private void RunFormContent(PdfContentScope scope, PdfStream stream)
    {
        var dictionary = stream.Dictionary;
        var matrix = ReadMatrixEntry(dictionary.Get("Matrix"));
        if (!TextPositioner.TryMultiply(matrix, _state.Transform, out var transform))
        {
            Report(PdfContentIssueKind.OperandMismatch, "The form matrix makes the transformation out of range; the form is not drawn.");
            return;
        }

        PdfRectangle? boundingBox = null;
        try
        {
            boundingBox = PdfRectangle.TryRead(dictionary.Get("BBox"), Frame.Resolver, out var box) ? box : null;
        }
        catch (PdfException)
        {
            // An unreadable bounding box is treated as absent: the form is drawn without the clip
        }

        RunNested(new NestedContent
        {
            Scope = scope,
            Stream = stream,
            Resources = TryResolve(dictionary.Get(PdfName.Resources)) as PdfDictionary ?? Frame.Resources,
            Matrix = matrix,
            Transform = transform,
            BoundingBox = boundingBox,
            Group = TryResolve(dictionary.Get("Group")) as PdfDictionary,
            ClipToBoundingBox = true,
        });
    }

    /// <summary>
    ///     Reads a matrix entry of six numbers; anything else is the identity (the default of <c>/Matrix</c>).
    /// </summary>
    /// <param name="value">The entry, or null.</param>
    /// <returns>The matrix.</returns>
    private PdfMatrix ReadMatrixEntry(PdfObject? value)
    {
        if (TryResolve(value) is not PdfArray { Count: 6 } array)
        {
            return PdfMatrix.Identity;
        }

        Span<double> elements = stackalloc double[6];
        for (var index = 0; index < 6; index++)
        {
            if (TryResolve(array[index]) is not PdfNumber number)
            {
                return PdfMatrix.Identity;
            }

            elements[index] = number.ToDouble();
        }

        return TextPositioner.TryCreate(elements[0], elements[1], elements[2], elements[3], elements[4], elements[5], out var matrix)
            ? matrix
            : PdfMatrix.Identity;
    }

    /// <summary>
    ///     Runs nested content — a form XObject or a Type 3 glyph procedure — with its own transformation, resources,
    ///     and execution state, restoring the graphics state afterwards.
    /// </summary>
    /// <param name="content">What to run and how.</param>
    private void RunNested(NestedContent content)
    {
        if (!TryGetContent(content.Stream, out var parsed))
        {
            return;
        }

        // Save the invoking state; the nested content starts from it with the new transformation
        var outerState = _state;
        var outer = Frame;
        _state = _state with { Transform = content.Transform };
        var scopeEvent = new PdfContentScopeEvent
        {
            Scope = content.Scope,
            Matrix = content.Matrix,
            BoundingBox = content.BoundingBox,
            Group = content.Group,
            Location = new PdfContentLocation(content.Scope, -1),
            State = _state,
            MarkedContent = outer.MarkedContent,
        };
        _device.BeginContent(in scopeEvent);

        // A form is clipped to its bounding box, mapped to page space by the new transformation
        if (content.ClipToBoundingBox && content.BoundingBox is { } box)
        {
            var clip = new PathBuilder();
            if (clip.Rectangle(box.Left, box.Bottom, box.Width, box.Height, content.Transform))
            {
                ReportClip(clip.Build(close: false), PdfFillRule.NonZeroWinding, PdfClipKind.FormBoundingBox);
            }
        }

        var frame = new ExecutionFrame(content.Scope, parsed.Operations, content.Resources, outer.Resolver, _savedStates.Count, outer.MarkedContent);
        RunFrame(frame, parsed);

        // Restore the invoking state; the nested content cannot change it
        _state = outerState;
        _device.EndContent(scopeEvent with { State = _state });
    }

    /// <summary>
    ///     Executes an inline image (<c>BI</c> … <c>ID</c> … <c>EI</c>): paints it with its expanded parameters.
    /// </summary>
    /// <param name="operation">The inline image operation.</param>
    private void ExecuteInlineImage(PdfContentOperation operation)
    {
        if (!operation.IsInlineImage)
        {
            Report(PdfContentIssueKind.OperatorOutOfContext, "BI without image data; it is ignored.");
            return;
        }

        PaintImage(null, operation, operation.GetExpandedInlineImageParameters(), null, null);
    }

    /// <summary>
    ///     Reports an image painted in the unit square of user space, counting it against the image limit.
    /// </summary>
    /// <param name="stream">The image XObject, or null for an inline image.</param>
    /// <param name="operation">The inline image operation, or null for an XObject.</param>
    /// <param name="dictionary">The image dictionary (expanded for inline images).</param>
    /// <param name="name">The resource name, or null.</param>
    /// <param name="objectId">The object identifier, or null.</param>
    private void PaintImage(PdfStream? stream, PdfContentOperation? operation, PdfDictionary dictionary, PdfName? name, PdfObjectId? objectId)
    {
        if (!TryCountImage())
        {
            return;
        }

        if (!PdfQuadrilateral.TryCreate(_state.Transform, 0, 0, 1, 1, out var quad))
        {
            Report(PdfContentIssueKind.OperandMismatch, "The image is placed out of range; it is not reported.");
            return;
        }

        var imageEvent = new PdfImageEvent
        {
            Stream = stream,
            Operation = operation,
            Dictionary = dictionary,
            ResourceName = name,
            ObjectId = objectId,
            EncodedData = stream?.EncodedData ?? operation!.InlineImageData,
            Placement = _state.Transform,
            Quad = quad,
            IsImageMask = TryResolve(dictionary.Get("ImageMask")) is PdfBoolean { Value: true },
            Location = CurrentLocation,
            State = _state,
            MarkedContent = Frame.MarkedContent,
        };
        _device.PaintImage(in imageEvent);
    }

    /// <summary>
    ///     Executes <c>sh</c>: reports the shading filling the current clip, counting it against the shading limit.
    /// </summary>
    /// <param name="name">The shading resource name.</param>
    private void ExecuteShading(PdfName name)
    {
        if (LookupResource("Shading", name, out _) is not { } shading || !TryCountShading())
        {
            return;
        }

        var shadingEvent = new PdfShadingEvent
        {
            Shading = shading,
            ResourceName = name,
            Location = CurrentLocation,
            State = _state,
            MarkedContent = Frame.MarkedContent,
        };
        _device.PaintShading(in shadingEvent);
    }

    /// <summary>
    ///     What a nested run executes: the content stream, its scope, resources, and transformation.
    /// </summary>
    private sealed record NestedContent
    {
        /// <summary>
        ///     Gets the scope of the nested content.
        /// </summary>
        public required PdfContentScope Scope { get; init; }

        /// <summary>
        ///     Gets the content stream.
        /// </summary>
        public required PdfStream Stream { get; init; }

        /// <summary>
        ///     Gets the resources the content names resources in, or null.
        /// </summary>
        public PdfDictionary? Resources { get; init; }

        /// <summary>
        ///     Gets the matrix the content adds (reported in the scope events).
        /// </summary>
        public PdfMatrix Matrix { get; init; }

        /// <summary>
        ///     Gets the CTM the content runs with.
        /// </summary>
        public PdfMatrix Transform { get; init; }

        /// <summary>
        ///     Gets the bounding box in the content's own space, or null.
        /// </summary>
        public PdfRectangle? BoundingBox { get; init; }

        /// <summary>
        ///     Gets the transparency group dictionary, or null.
        /// </summary>
        public PdfDictionary? Group { get; init; }

        /// <summary>
        ///     Gets a value indicating whether the content is clipped to its bounding box (forms).
        /// </summary>
        public bool ClipToBoundingBox { get; init; }
    }
}
