using DemaConsulting.PdfKit.Objects;

namespace DemaConsulting.PdfKit;

/// <summary>
///     The annotation member of <see cref="PdfTextExtractor"/>: extracting the text of annotations from their
///     appearance streams, and from form field values when a widget has no usable appearance.
/// </summary>
public sealed partial class PdfTextExtractor
{
    /// <summary>
    ///     The largest number of annotations of one page examined for their text; further annotations are not read and
    ///     the page is reported as truncated. Bounds the work a page with an enormous <c>/Annots</c> array can cause.
    /// </summary>
    internal const int MaxAnnotations = 10_000;

    /// <summary>
    ///     The text of the annotations found so far, in <c>/Annots</c> order.
    /// </summary>
    private readonly List<PdfAnnotationText> _annotationTexts = [];

    /// <summary>
    ///     The annotation whose appearance is running, or null while the page's own content runs; the letters shown now
    ///     are tagged with it.
    /// </summary>
    private PdfAnnotation? _currentAnnotation;

    /// <summary>
    ///     The full name of the form field of the running annotation, or null.
    /// </summary>
    private string? _currentFieldName;

    /// <summary>
    ///     The number of annotations skipped for the hidden or no-view flag.
    /// </summary>
    private int _skippedHidden;

    /// <summary>
    ///     The number of annotations skipped because their optional content is off.
    /// </summary>
    private int _skippedOptionalContent;

    /// <summary>
    ///     The number of annotations skipped for want of a usable appearance or form value.
    /// </summary>
    private int _skippedNoAppearance;

    /// <summary>
    ///     Extracts the text of the selected annotations of a page, and only that: the page's own content is not run.
    /// </summary>
    /// <remarks>
    ///     For a caller that extracts the page's content itself (a layout analyzer that wants annotation text as
    ///     separate items) and needs the annotations' letters and text in the same form. The result has the letters of
    ///     the annotations (tagged with <see cref="PdfLetter.SourceAnnotation"/>), their entries in
    ///     <see cref="PdfPageText.AnnotationTexts"/>, and the issues of the annotation pass; with
    ///     <see cref="PdfTextExtractionOptions.AnnotationAppearances"/> at <see cref="PdfAnnotationAppearanceKinds.None"/>
    ///     (also when <paramref name="options"/> is null) it is empty. Everything else is as in
    ///     <see cref="PdfTextExtractor.Extract(PdfPage, PdfTextExtractionOptions, CancellationToken)"/>.
    /// </remarks>
    /// <param name="page">The page; must not be null.</param>
    /// <param name="options">The options, or null for <see cref="PdfTextExtractionOptions.Default"/> (which selects no annotation).</param>
    /// <returns>The letters, text, and issues of the annotations of the page.</returns>
    /// <exception cref="ArgumentNullException">Thrown when <paramref name="page"/> is null.</exception>
    /// <exception cref="ArgumentException">
    ///     Thrown when <see cref="PdfTextExtractionOptions.UnmappedCharacter"/> of <paramref name="options"/> is null.
    /// </exception>
    /// <exception cref="ArgumentOutOfRangeException">
    ///     Thrown when <see cref="PdfTextExtractionOptions.MaxTextLength"/> or
    ///     <see cref="PdfTextExtractionOptions.MaxIssues"/> is negative, or <see cref="PdfTextExtractionOptions.HiddenText"/>
    ///     or <see cref="PdfTextExtractionOptions.AnnotationAppearances"/> is not a defined value.
    /// </exception>
    /// <exception cref="ObjectDisposedException">Thrown when the page's document has been disposed.</exception>
    public static PdfPageText ExtractAnnotationAppearances(PdfPage page, PdfTextExtractionOptions? options = null) =>
        ExtractAnnotationAppearances(page, options, CancellationToken.None);

    /// <summary>
    ///     Extracts the text of the selected annotations of a page, and only that, honoring a cancellation token.
    /// </summary>
    /// <remarks>
    ///     The cancellation behavior is that of <see cref="Extract(PdfPage, PdfTextExtractionOptions, CancellationToken)"/>:
    ///     <see cref="OperationCanceledException"/> and no partial result. Everything else is as in
    ///     <see cref="ExtractAnnotationAppearances(PdfPage, PdfTextExtractionOptions)"/>.
    /// </remarks>
    /// <param name="page">The page; must not be null.</param>
    /// <param name="options">The options, or null for <see cref="PdfTextExtractionOptions.Default"/>.</param>
    /// <param name="cancellationToken">The token that cancels the extraction.</param>
    /// <returns>The letters, text, and issues of the annotations of the page.</returns>
    /// <exception cref="ArgumentNullException">Thrown when <paramref name="page"/> is null.</exception>
    /// <exception cref="ArgumentException">
    ///     Thrown when <see cref="PdfTextExtractionOptions.UnmappedCharacter"/> of <paramref name="options"/> is null.
    /// </exception>
    /// <exception cref="ArgumentOutOfRangeException">
    ///     Thrown when <see cref="PdfTextExtractionOptions.MaxTextLength"/> or
    ///     <see cref="PdfTextExtractionOptions.MaxIssues"/> is negative, or <see cref="PdfTextExtractionOptions.HiddenText"/>
    ///     or <see cref="PdfTextExtractionOptions.AnnotationAppearances"/> is not a defined value.
    /// </exception>
    /// <exception cref="ObjectDisposedException">Thrown when the page's document has been disposed.</exception>
    /// <exception cref="OperationCanceledException">Thrown when <paramref name="cancellationToken"/> is cancelled.</exception>
    public static PdfPageText ExtractAnnotationAppearances(PdfPage page, PdfTextExtractionOptions? options, CancellationToken cancellationToken)
    {
        var extractor = new PdfTextExtractor(page, options);
        extractor.AddAnnotationAppearances(new PdfContentInterpreter(extractor, CreateInterpreterOptions(options)), cancellationToken);
        return extractor.GetResult();
    }

    /// <summary>
    ///     Runs the normal appearance of each annotation the options select into this extractor, so that the text the
    ///     annotations show is extracted after the page's own content.
    /// </summary>
    /// <remarks>
    ///     <para>
    ///         <see cref="Extract(PdfPage, PdfTextExtractionOptions, CancellationToken)"/> and
    ///         <see cref="ExtractAnnotationAppearances(PdfPage, PdfTextExtractionOptions, CancellationToken)"/> call
    ///         this; it is not public because they are the entry points (the first for the page together with its
    ///         annotations, the second for the annotations alone). The interpreter is the one that ran the page, so
    ///         fonts are shared; it must deliver its events to this extractor and must not be running. It does nothing when
    ///         <see cref="PdfTextExtractionOptions.AnnotationAppearances"/> is
    ///         <see cref="PdfAnnotationAppearanceKinds.None"/> or when the text is already truncated.
    ///     </para>
    ///     <para>
    ///         The annotations are taken from <see cref="PdfPage.GetAnnotations()"/> in order. Popups are never read.
    ///         An annotation is skipped, and counted in one summary issue, when its flags include
    ///         <see cref="PdfAnnotationFlag.Hidden"/> or <see cref="PdfAnnotationFlag.NoView"/>, when its optional
    ///         content is off in <see cref="PdfTextExtractionOptions.OptionalContent"/>, or when it has no usable
    ///         appearance (a widget whose field has a text or choice value is reported as
    ///         <see cref="PdfAnnotationTextSource.FormValue"/> instead, and so is a widget whose appearance the form
    ///         marks stale with <see cref="PdfForm.NeedAppearances"/>). A password field's value is never reported.
    ///         Each appearance runs as a form with the matrix <see cref="PdfAppearance.FitMatrix"/>, so its glyphs lie
    ///         in the annotation's rectangle; the letters are tagged with the annotation and the plain text gets the
    ///         annotation's text on a line of its own. The text length and issue limits are shared with the page; at
    ///         most 10,000 annotations are examined per page, then the page is truncated and a limit issue says so.
    ///         A defect in one appearance is reported and the other annotations are still read.
    ///     </para>
    ///     <para>
    ///         Every appearance run is bounded by the interpreter's own limits, but they apply per run: a hostile page
    ///         with thousands of annotations that each reach those limits costs their sum, so pass a
    ///         <see cref="CancellationToken"/> when the time must be bounded.
    ///     </para>
    /// </remarks>
    /// <param name="interpreter">The interpreter whose device is this extractor; must not be null or running.</param>
    /// <param name="cancellationToken">The token that cancels the pass.</param>
    /// <exception cref="ArgumentNullException">Thrown when <paramref name="interpreter"/> is null.</exception>
    /// <exception cref="InvalidOperationException">Thrown when the interpreter is running.</exception>
    /// <exception cref="ObjectDisposedException">Thrown when the page's document has been disposed.</exception>
    /// <exception cref="OperationCanceledException">Thrown when <paramref name="cancellationToken"/> is cancelled.</exception>
    internal void AddAnnotationAppearances(PdfContentInterpreter interpreter, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(interpreter);
        var kinds = _options.AnnotationAppearances;
        if (kinds == PdfAnnotationAppearanceKinds.None || _truncated)
        {
            return;
        }

        var examined = 0;
        foreach (var annotation in _page.GetAnnotations())
        {
            cancellationToken.ThrowIfCancellationRequested();

            // Only the selected kinds are examined; a page of thousands of them is cut at the limit
            if (!IsSelected(annotation, kinds))
            {
                continue;
            }

            if (++examined > MaxAnnotations)
            {
                AddIssue(
                    ExtractionIssueMapper.CreateLimitReached(
                        $"The page has more than {MaxAnnotations} annotations to extract; the rest are not extracted.",
                        nameof(MaxAnnotations),
                        MaxAnnotations,
                        _page.Index,
                        null),
                    always: true);
                _truncated = true;
                return;
            }

            ExtractAnnotation(annotation, interpreter, cancellationToken);

            // The text limit or an interpreter limit ends the whole pass
            if (_truncated)
            {
                return;
            }
        }
    }

    /// <summary>
    ///     Creates the interpreter options of an extraction: the optional content context of the extraction options.
    /// </summary>
    /// <param name="options">The extraction options, or null.</param>
    /// <returns>The interpreter options, or null for the defaults.</returns>
    private static PdfInterpreterOptions? CreateInterpreterOptions(PdfTextExtractionOptions? options) =>
        options?.OptionalContent is { } context ? new PdfInterpreterOptions { OptionalContent = context } : null;

    /// <summary>
    ///     Tells whether the options select the kind of an annotation.
    /// </summary>
    /// <param name="annotation">The annotation.</param>
    /// <param name="kinds">The selected kinds.</param>
    /// <returns><see langword="true"/> when the annotation is of a selected kind; popups never are.</returns>
    private static bool IsSelected(PdfAnnotation annotation, PdfAnnotationAppearanceKinds kinds)
    {
        var kind = annotation.Subtype?.Value switch
        {
            "Widget" => PdfAnnotationAppearanceKinds.Widgets,
            "FreeText" => PdfAnnotationAppearanceKinds.FreeText,
            "Stamp" => PdfAnnotationAppearanceKinds.Stamps,
            "Popup" => PdfAnnotationAppearanceKinds.None,
            _ => PdfAnnotationAppearanceKinds.Others,
        };
        return (kinds & kind) != 0;
    }

    /// <summary>
    ///     Extracts the text of one selected annotation.
    /// </summary>
    /// <param name="annotation">The annotation.</param>
    /// <param name="interpreter">The interpreter that runs the appearance.</param>
    /// <param name="cancellationToken">The token that cancels the pass.</param>
    /// <exception cref="ObjectDisposedException">Thrown when the document has been disposed.</exception>
    /// <exception cref="OperationCanceledException">Thrown when the token is cancelled.</exception>
    private void ExtractAnnotation(PdfAnnotation annotation, PdfContentInterpreter interpreter, CancellationToken cancellationToken)
    {
        // A viewer shows neither a hidden annotation, nor one that is not for viewing, nor one in a layer that is off
        if ((annotation.Flags & (PdfAnnotationFlag.Hidden | PdfAnnotationFlag.NoView)) != 0)
        {
            _skippedHidden++;
            return;
        }

        if (!annotation.IsOptionalContentVisible(_options.OptionalContent))
        {
            _skippedOptionalContent++;
            return;
        }

        // A widget belongs to a field of the document's form
        var form = _page.Document?.Form;
        var field = annotation.Subtype?.Value == "Widget" ? form?.FindWidgetByDictionary(annotation.Dictionary)?.Field : null;

        // The normal appearance; a defect of one that exists is reported, "has none" is only counted
        var appearance = annotation.GetAppearance(PdfAppearanceKind.Normal, out var problem);
        if (problem is not null)
        {
            AddIssue(ExtractionIssueMapper.CreateAnnotationDefect(_page.Index, annotation, problem), always: false);
        }

        // The field's value stands in for an appearance that is missing, or that the form says is stale
        if (field is not null && (appearance is null || form!.NeedAppearances) && GetFormValueText(field) is { } value)
        {
            AddText(annotation, field, value);
            return;
        }

        if (appearance is null)
        {
            _skippedNoAppearance++;
            return;
        }

        RunAppearance(annotation, field, appearance, interpreter, cancellationToken);
    }

    /// <summary>
    ///     Runs an appearance stream into the extractor and records the annotation's text.
    /// </summary>
    /// <param name="annotation">The annotation.</param>
    /// <param name="field">The annotation's form field, or null.</param>
    /// <param name="appearance">The appearance.</param>
    /// <param name="interpreter">The interpreter that runs the appearance.</param>
    /// <param name="cancellationToken">The token that cancels the pass.</param>
    /// <exception cref="ObjectDisposedException">Thrown when the document has been disposed.</exception>
    /// <exception cref="OperationCanceledException">Thrown when the token is cancelled.</exception>
    private void RunAppearance(
        PdfAnnotation annotation,
        PdfFormField? field,
        PdfAppearance appearance,
        PdfContentInterpreter interpreter,
        CancellationToken cancellationToken)
    {
        // Each annotation's text is on a line of its own after the page's text; the line break counts against the limit
        var separated = _text.Length > 0;
        if (separated)
        {
            if (!TryCountText(1))
            {
                return;
            }

            _text.Append('\n');
        }

        var start = _text.Length;
        _currentAnnotation = annotation;
        _currentFieldName = field?.FullName;
        try
        {
            // The interpreter applies the form's own matrix after the fit, which places the glyphs in the rectangle
            interpreter.RunForm(appearance.Stream, _page.Resolver, appearance.FitMatrix, cancellationToken);
        }
        catch (PdfException exception)
        {
            AddIssue(ExtractionIssueMapper.CreateAnnotationDefect(_page.Index, annotation, $"The appearance cannot be run ({exception.Message})."), always: false);
        }
        finally
        {
            // An appearance that leaves marked content open must not affect the next annotation
            _currentAnnotation = null;
            _currentFieldName = null;
            _span = null;
            _outermost.Clear();
        }

        // An appearance that showed no text gives no entry, and its line break is taken back
        var text = _text.ToString(start, _text.Length - start);
        if (text.Length == 0)
        {
            if (separated)
            {
                _text.Length = start - 1;
                _textLength--;
            }

            return;
        }

        _annotationTexts.Add(new PdfAnnotationText(annotation, field?.FullName, field, text, PdfAnnotationTextSource.Appearance));
    }

    /// <summary>
    ///     Records the value of a form field as the text of its widget, which has no letters.
    /// </summary>
    /// <param name="annotation">The widget annotation.</param>
    /// <param name="field">The field.</param>
    /// <param name="value">The text; not empty.</param>
    private void AddText(PdfAnnotation annotation, PdfFormField field, string value)
    {
        // The text and its line break count against the limit
        var separated = _text.Length > 0;
        if (!TryCountText(value.Length + (separated ? 1 : 0)))
        {
            return;
        }

        if (separated)
        {
            _text.Append('\n');
        }

        _text.Append(value);
        _annotationTexts.Add(new PdfAnnotationText(annotation, field.FullName, field, value, PdfAnnotationTextSource.FormValue));
    }

    /// <summary>
    ///     Gets the value of a form field as text, for the fields whose appearance shows their value as text.
    /// </summary>
    /// <param name="field">The field.</param>
    /// <returns>
    ///     The text of a text field or the display texts of the selected options of a choice field, joined with a comma
    ///     and a space; null for any other field, for a password field (whose value must not be disclosed), and for no
    ///     value.
    /// </returns>
    private static string? GetFormValueText(PdfFormField field)
    {
        if ((field.Flags & PdfFormFieldFlag.Password) != 0)
        {
            return null;
        }

        var text = field.FieldType switch
        {
            PdfFormFieldType.Text => field.Value,
            PdfFormFieldType.ComboBox or PdfFormFieldType.ListBox when field.SelectedDisplayValues.Count > 0 =>
                string.Join(", ", field.SelectedDisplayValues),
            _ => null,
        };
        return string.IsNullOrEmpty(text) ? null : text;
    }

    /// <summary>
    ///     Names the annotation whose appearance is running in an issue the interpreter reported.
    /// </summary>
    /// <param name="issue">The issue.</param>
    /// <returns>
    ///     The issue itself while the page's own content runs; during an appearance, a copy with the annotation's
    ///     identifier (when the issue has none of its own) and its index in the context.
    /// </returns>
    private PdfExtractionIssue TagWithAnnotation(PdfExtractionIssue issue)
    {
        if (_currentAnnotation is not { } annotation)
        {
            return issue;
        }

        var context = new Dictionary<string, string>(issue.Context)
        {
            ["annotationIndex"] = annotation.Index.ToString(System.Globalization.CultureInfo.InvariantCulture),
        };
        return issue with
        {
            ObjectId = issue.ObjectId ?? annotation.ObjectId,
            Context = new System.Collections.ObjectModel.ReadOnlyDictionary<string, string>(context),
        };
    }
}
