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
                if (TryCountImage())
                {
                    PaintImage(stream, null, stream.Dictionary, name, objectId);
                }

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
        // The form's matrix, bounding box, resources, and group are read once per form in a run
        if (!_forms.TryGetValue(stream, out var setup))
        {
            setup = ReadFormSetup(stream.Dictionary);
            _forms[stream] = setup;
        }

        if (!TextPositioner.TryMultiply(setup.Matrix, _state.Transform, out var transform))
        {
            Report(PdfContentIssueKind.OperandMismatch, "The form matrix makes the transformation out of range; the form is not drawn.");
            return;
        }

        RunNested(new NestedContent
        {
            Scope = scope,
            Stream = stream,
            Resources = setup.Resources ?? Frame.Resources,
            Matrix = setup.Matrix,
            Transform = transform,
            BoundingBox = setup.BoundingBox,
            Group = setup.Group,
            ClipToBoundingBox = true,
        });
    }

    /// <summary>
    ///     Reads the drawing parameters of a form XObject.
    /// </summary>
    /// <param name="dictionary">The form's stream dictionary.</param>
    /// <returns>The matrix, bounding box, own resources, and group.</returns>
    private FormSetup ReadFormSetup(PdfDictionary dictionary)
    {
        PdfRectangle? boundingBox = null;
        try
        {
            boundingBox = PdfRectangle.TryRead(dictionary.Get("BBox"), Frame.Resolver, out var box) ? box : null;
        }
        catch (PdfException)
        {
            // An unreadable bounding box is treated as absent: the form is drawn without the clip
        }

        return new FormSetup(
            ReadMatrixEntry(dictionary.Get("Matrix")),
            boundingBox,
            TryResolve(dictionary.Get(PdfName.Resources)) as PdfDictionary,
            TryResolve(dictionary.Get("Group")) as PdfDictionary);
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
    ///     Executes an inline image (<c>BI</c> … <c>ID</c> … <c>EI</c>): counts it against the image limit, then paints
    ///     it with its expanded parameters.
    /// </summary>
    /// <remarks>
    ///     The parameters are expanded once per operation in a run, their entries counted against the operation limit,
    ///     and every later execution of the operation reports the same dictionary, so an inline image painted many
    ///     times by a fan-out of forms costs the work and memory of its parameters once.
    /// </remarks>
    /// <param name="operation">The inline image operation.</param>
    private void ExecuteInlineImage(PdfContentOperation operation)
    {
        if (!operation.IsInlineImage)
        {
            Report(PdfContentIssueKind.OperatorOutOfContext, "BI without image data; it is ignored.");
            return;
        }

        if (!TryCountImage())
        {
            return;
        }

        if (!_inlineImageParameters.TryGetValue(operation, out var parameters))
        {
            if (!TryCountWork(operation.InlineImageParameters!.Count))
            {
                return;
            }

            parameters = operation.GetExpandedInlineImageParameters();
            _inlineImageParameters[operation] = parameters;
        }

        PaintImage(null, operation, parameters, null, null);
    }

    /// <summary>
    ///     Reports an image painted in the unit square of user space; the caller has counted it against the image
    ///     limit.
    /// </summary>
    /// <param name="stream">The image XObject, or null for an inline image.</param>
    /// <param name="operation">The inline image operation, or null for an XObject.</param>
    /// <param name="dictionary">The image dictionary (expanded for inline images).</param>
    /// <param name="name">The resource name, or null.</param>
    /// <param name="objectId">The object identifier, or null.</param>
    private void PaintImage(PdfStream? stream, PdfContentOperation? operation, PdfDictionary dictionary, PdfName? name, PdfObjectId? objectId)
    {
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
    ///     The drawing parameters of a form XObject, read once per form in a run.
    /// </summary>
    /// <param name="Matrix">The form matrix (identity when absent or malformed).</param>
    /// <param name="BoundingBox">The bounding box, or null when absent or unreadable.</param>
    /// <param name="Resources">The form's own resources, or null.</param>
    /// <param name="Group">The transparency group dictionary, or null.</param>
    private sealed record FormSetup(PdfMatrix Matrix, PdfRectangle? BoundingBox, PdfDictionary? Resources, PdfDictionary? Group);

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
