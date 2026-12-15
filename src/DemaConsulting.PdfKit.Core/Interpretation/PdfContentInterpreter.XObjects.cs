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
            ReportResource(PdfContentIssueKind.MissingResource, $"The XObject {name} is not a stream; it is ignored.", PdfErrorCodes.ResourceInvalid, "XObject", name);
            return;
        }

        switch (TryResolve(stream.Dictionary.Get(PdfNames.Subtype)))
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
                ReportResource(PdfContentIssueKind.MissingResource, $"The XObject {name} is neither an image nor a form; it is ignored.", PdfErrorCodes.ResourceInvalid, "XObject", name);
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
            ReportLimit(PdfContentIssueKind.RecursionDepthExceeded, $"Forms are nested deeper than {_options.MaxFormDepth}; the form {name} is not drawn.", nameof(PdfInterpreterOptions.MaxFormDepth), _options.MaxFormDepth);
            return;
        }

        // The form's own resources else the invoking content's are the effective resources of its scope; a form that
        // is optional content that is off, or is drawn by hidden content, is hidden (and, when asked, not run at all)
        var setup = GetFormSetup(stream, Frame.Resolver);
        var hidden = InHiddenOptionalContent || IsHiddenByOptionalContent(setup.OptionalContent, Frame.Resolver);
        if (SkipsHiddenContent(hidden))
        {
            return;
        }

        var formScope = new PdfContentScope(
            PdfContentScopeKind.Form, scope, Frame.OperationIndex, name, objectId, stream, setup.Resources ?? Frame.Resources, Frame.Resolver)
        {
            IsTransparencyGroup = setup.Transparency.IsGroup,
            IsIsolated = setup.Transparency.IsIsolated,
            IsKnockout = setup.Transparency.IsKnockout,
            RawGroupColorSpace = setup.Transparency.ColorSpace,
            IsOptionalContentHidden = hidden,
        };
        RunFormContent(formScope, stream, setup);
    }

    /// <summary>
    ///     Runs the content of a form XObject: CTM' = <c>/Matrix</c> × CTM, a clip to <c>/BBox</c>, and the form's
    ///     effective resources (its own <c>/Resources</c>, else those of the invoking content, which the scope holds).
    /// </summary>
    /// <param name="scope">The form's scope.</param>
    /// <param name="stream">The form stream.</param>
    /// <param name="setup">The form's drawing parameters.</param>
    /// <param name="colorsLocked">
    ///     Whether the form's color operators are ignored: for an uncolored tiling pattern cell run directly.
    /// </param>
    private void RunFormContent(PdfContentScope scope, PdfStream stream, FormSetup setup, bool colorsLocked = false)
    {
        if (!TextPositioner.TryMultiply(setup.Matrix, _state.Transform, out var transform))
        {
            Report(PdfContentIssueKind.OperandMismatch, "The form matrix makes the transformation out of range; the form is not drawn.");
            return;
        }

        RunNested(new NestedContent
        {
            Scope = scope,
            Stream = stream,
            Matrix = setup.Matrix,
            Transform = transform,
            BoundingBox = setup.BoundingBox,
            Group = setup.Group,
            ClipToBoundingBox = true,
            ColorsLocked = colorsLocked,
        });
    }

    /// <summary>
    ///     Gets the drawing parameters of a form XObject, reading them once per form in a run.
    /// </summary>
    /// <param name="stream">The form stream.</param>
    /// <param name="resolver">The document the form belongs to.</param>
    /// <returns>The matrix, bounding box, own resources, and group.</returns>
    private FormSetup GetFormSetup(PdfStream stream, IPdfObjectResolver resolver)
    {
        if (!_forms.TryGetValue(stream, out var setup))
        {
            setup = ReadFormSetup(stream.Dictionary, resolver);
            _forms[stream] = setup;
        }

        return setup;
    }

    /// <summary>
    ///     Reads the drawing parameters of a form XObject.
    /// </summary>
    /// <param name="dictionary">The form's stream dictionary.</param>
    /// <param name="resolver">The document the form belongs to.</param>
    /// <returns>The matrix, bounding box, own resources, and group.</returns>
    private static FormSetup ReadFormSetup(PdfDictionary dictionary, IPdfObjectResolver resolver)
    {
        PdfRectangle? boundingBox = null;
        try
        {
            boundingBox = PdfRectangle.TryRead(dictionary.Get("BBox"), resolver, out var box) ? box : null;
        }
        catch (PdfException)
        {
            // An unreadable bounding box is treated as absent: the form is drawn without the clip
        }

        var group = TryResolve(resolver, dictionary.Get("Group")) as PdfDictionary;
        return new FormSetup(
            ReadMatrixEntry(dictionary.Get("Matrix"), resolver),
            boundingBox,
            TryResolve(resolver, dictionary.Get(PdfNames.Resources)) as PdfDictionary,
            group,
            ReadTransparencyGroup(group, resolver),
            dictionary.Get("OC"));
    }

    /// <summary>
    ///     Reads the transparency group parameters of a <c>/Group</c> dictionary of a page or form.
    /// </summary>
    /// <param name="group">The <c>/Group</c> dictionary, or null.</param>
    /// <param name="resolver">The document.</param>
    /// <returns>
    ///     The parameters; not a group when the dictionary is absent or its <c>/S</c> is not <c>/Transparency</c>.
    /// </returns>
    private static GroupInfo ReadTransparencyGroup(PdfDictionary? group, IPdfObjectResolver resolver)
    {
        if (group is null || TryResolve(resolver, group.Get("S")) is not PdfName { Value: "Transparency" })
        {
            return default;
        }

        var colorSpace = TryResolve(resolver, group.Get("CS"));
        return new GroupInfo(
            true,
            TryResolve(resolver, group.Get("I")) is PdfBoolean { Value: true },
            TryResolve(resolver, group.Get("K")) is PdfBoolean { Value: true },
            colorSpace is PdfNull ? null : colorSpace);
    }

    /// <summary>
    ///     Reads a matrix entry of six numbers; anything else is the identity (the default of <c>/Matrix</c>).
    /// </summary>
    /// <param name="value">The entry, or null.</param>
    /// <param name="resolver">The document.</param>
    /// <returns>The matrix.</returns>
    internal static PdfMatrix ReadMatrixEntry(PdfObject? value, IPdfObjectResolver resolver)
    {
        if (TryResolve(resolver, value) is not PdfArray { Count: 6 } array)
        {
            return PdfMatrix.Identity;
        }

        Span<double> elements = stackalloc double[6];
        for (var index = 0; index < 6; index++)
        {
            if (TryResolve(resolver, array[index]) is not PdfNumber number)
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
        if (!TryGetContent(content.Stream, content.Scope.Kind == PdfContentScopeKind.Form ? "XObject" : null, out var parsed))
        {
            return;
        }

        // Save the invoking state; the nested content starts from it with the new transformation
        var outerState = _state;
        var outer = Frame;
        _state = _state with { Transform = content.Transform };

        // A transparency group is composited as a whole with the invoking alpha, blend mode, and soft mask, so its
        // content starts without them (ISO 32000-2 §11.6.6); the invoking state is reported with the scope
        if (content.Scope.IsTransparencyGroup && _options.ResetGroupTransparency)
        {
            _state = _state with
            {
                FillAlpha = 1.0,
                StrokeAlpha = 1.0,
                RawBlendMode = PdfGraphicsState.Initial.RawBlendMode,
                RawSoftMask = null,
                SoftMask = null,
            };
        }

        var scopeEvent = new PdfContentScopeEvent
        {
            Scope = content.Scope,
            Matrix = content.Matrix,
            BoundingBox = content.BoundingBox,
            Group = content.Group,
            Location = new PdfContentLocation(content.Scope, -1),
            State = _state,
            InvokingState = content.Scope.Parent is null ? null : outerState,
            MarkedContent = outer.MarkedContent,
        };
        _device.BeginContent(in scopeEvent);

        // A form is clipped to its bounding box, mapped to page space by the new transformation
        try
        {
            if (content.ClipToBoundingBox && content.BoundingBox is { } box)
            {
                var clip = new PathBuilder();
                if (clip.Rectangle(box.Left, box.Bottom, box.Width, box.Height, content.Transform))
                {
                    ReportClip(clip.Build(close: false), PdfFillRule.NonZeroWinding, PdfClipKind.FormBoundingBox);
                }
            }

            var frame = new ExecutionFrame(content.Scope, parsed.Operations, content.Scope.Resources, outer.Resolver, _savedStates.Count, outer.MarkedContent)
            {
                ColorsLocked = content.ColorsLocked,
            };
            RunFrame(frame, parsed);
        }
        catch (OperationCanceledException) when (_cancellationToken.IsCancellationRequested)
        {
            // End the scope with the invoking state restored, as a stop does, before the cancellation passes on to
            // the scope that encloses this one
            _state = outerState;
            _device.EndContent(scopeEvent with { State = _state });
            throw;
        }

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

        // An image XObject can name optional content itself (/OC); an inline image cannot (marked content covers it)
        var hidden = InHiddenOptionalContent || (stream is not null && IsHiddenByOptionalContent(stream.Dictionary.Get("OC"), Frame.Resolver));
        if (SkipsHiddenContent(hidden))
        {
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
            IsOptionalContentHidden = hidden,
            InfoSource = GetImageInfo(Frame.Resolver),
            Resources = Frame.Resources,
        };
        _device.PaintImage(in imageEvent);
    }

    /// <summary>
    ///     Gets the source that answers <see cref="PdfImageEvent.GetImage"/> for the events of the current run, creating
    ///     it on the first image.
    /// </summary>
    /// <remarks>
    ///     One source per run and resolver, so an image painted many times (and by many forms) is read once, and the
    ///     events carry a reference to it instead of a description. Nothing is read until a device asks.
    /// </remarks>
    /// <param name="resolver">The document of the content that paints the image.</param>
    /// <returns>The source for <paramref name="resolver"/>.</returns>
    private ImageInfoSource GetImageInfo(IPdfObjectResolver resolver)
    {
        if (_imageInfo is null || !ReferenceEquals(_imageInfo.Resolver, resolver))
        {
            _imageInfo = new ImageInfoSource(resolver);
        }

        return _imageInfo;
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

        var hidden = InHiddenOptionalContent;
        if (SkipsHiddenContent(hidden))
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
            IsOptionalContentHidden = hidden,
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
    /// <param name="Transparency">The transparency group parameters.</param>
    /// <param name="OptionalContent">The raw <c>/OC</c> entry, or null.</param>
    private sealed record FormSetup(
        PdfMatrix Matrix,
        PdfRectangle? BoundingBox,
        PdfDictionary? Resources,
        PdfDictionary? Group,
        GroupInfo Transparency,
        PdfObject? OptionalContent);

    /// <summary>
    ///     The parameters of a transparency group: whether the <c>/Group</c> dictionary is of subtype
    ///     <c>/Transparency</c>, and its isolated and knockout flags and color space.
    /// </summary>
    /// <param name="IsGroup">Whether the content is a transparency group.</param>
    /// <param name="IsIsolated">The <c>/I</c> flag.</param>
    /// <param name="IsKnockout">The <c>/K</c> flag.</param>
    /// <param name="ColorSpace">The resolved <c>/CS</c>, or null.</param>
    private readonly record struct GroupInfo(bool IsGroup, bool IsIsolated, bool IsKnockout, PdfObject? ColorSpace);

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

        /// <summary>
        ///     Gets a value indicating whether the content ignores color operators (an uncolored pattern cell).
        /// </summary>
        public bool ColorsLocked { get; init; }
    }
}
