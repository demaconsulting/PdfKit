using DemaConsulting.PdfKit.Objects;

namespace DemaConsulting.PdfKit;

/// <summary>
///     The review members of <see cref="PdfPage"/>: adding notes, free text, and text markup annotations.
/// </summary>
public sealed partial class PdfPage
{
    /// <summary>
    ///     The default color of a note and a highlight.
    /// </summary>
    private static readonly PdfColor Yellow = PdfColor.FromRgb(1, 1, 0);

    /// <summary>
    ///     The default color of an underline.
    /// </summary>
    private static readonly PdfColor Green = PdfColor.FromRgb(0, 0.6, 0);

    /// <summary>
    ///     The default color of a strikeout and a squiggly underline.
    /// </summary>
    private static readonly PdfColor Red = PdfColor.FromRgb(1, 0, 0);

    /// <summary>
    ///     Adds a note (a text annotation, <c>/Subtype /Text</c>): a sticky note icon attached to a point of the page,
    ///     or, with a state in the options, a hidden state change that records a reviewer's decision.
    /// </summary>
    /// <remarks>
    ///     <para>
    ///         The annotation is a new indirect object appended to the page's <c>/Annots</c> array, with the print flag
    ///         set, the creation and modification dates, a unique name, the page, and an appearance stream that draws
    ///         the icon (see <see cref="PdfTextAnnotationOptions.Icon"/>) filled with the color of the options, yellow
    ///         by default. A note is also marked not to zoom or rotate with the page, as viewers write notes.
    ///         It reads back as the returned <see cref="PdfTextAnnotation"/>, the same as when the page is read again,
    ///         except that its <see cref="PdfAnnotation.Replies"/> are empty.
    ///     </para>
    ///     <para>
    ///         <b>Replies and review states.</b> Give the note the annotation it replies to with
    ///         <see cref="PdfMarkupAnnotationOptions.InReplyTo"/>, an annotation returned by an <c>Add...Annotation</c>
    ///         method or read from this page. A reply with a <see cref="PdfTextAnnotationOptions.State"/> records the
    ///         new review state of that annotation, and <see cref="PdfAnnotation.GetReviewState"/> of the annotation
    ///         resolves it once the page is read again. Pass the <see cref="PdfAnnotation.Rectangle"/> of the annotation as
    ///         <paramref name="rectangle"/> for a state change, which is not drawn. A state change is written hidden.
    ///     </para>
    ///     <para>
    ///         <b>Tagged and archival documents.</b> For a tagged document, add the returned annotation to a
    ///         <see cref="PdfStandardStructureType.Annot"/> element with
    ///         <see cref="PdfStructureElementBuilder.AddAnnotation(PdfPage, PdfAnnotation)"/>, and give it
    ///         <paramref name="contents"/>, which PDF/UA requires as its description. The appearance stream and the
    ///         print flag that PDF/A requires are always written; PDF/A forbids hidden annotations, so it does not allow a
    ///         state change.
    ///     </para>
    /// </remarks>
    /// <example>
    ///     Add a note with a reply that records a decision, add a highlight, and read the notes back with their replies and
    ///     review state:
    ///     <code language="csharp">
    ///     using DemaConsulting.PdfKit;
    ///
    ///     // Add a note, a reply to it, a highlight over a text area, and a reviewer's decision on the note
    ///     using var document = PdfDocument.Create();
    ///     var page = document.AddPage(PdfPageSize.A4);
    ///     page.BeginContent().BeginText().SetFont(PdfStandardFont.Helvetica, 12).MoveText(72, 700).ShowText("Sales grew in every region.").EndText().Finish();
    ///
    ///     var note = page.AddTextAnnotation(new PdfRectangle(400, 700, 420, 720), "Check these numbers", new PdfTextAnnotationOptions
    ///     {
    ///         Markup = new PdfMarkupAnnotationOptions { Author = "Rob", Subject = "Review" }, // author, subject, color, dates
    ///     });
    ///     page.AddTextAnnotation(note.Rectangle, "Checked", new PdfTextAnnotationOptions
    ///     {
    ///         Markup = new PdfMarkupAnnotationOptions { Author = "Ann", InReplyTo = note },
    ///         StateModel = "Review",
    ///         State = "Accepted", // a reply with a state is a hidden state change: the decision on the note it answers
    ///     });
    ///
    ///     var words = new[] { new PdfQuadrilateral(new PdfPoint(72, 696), new PdfPoint(160, 696), new PdfPoint(160, 712), new PdfPoint(72, 712)) };
    ///     page.AddHighlightAnnotation(words, "Key claim", new PdfMarkupAnnotationOptions { Author = "Rob" });
    ///
    ///     // Read it back from the saved bytes: replies hang off the note they answer, and the state is resolved
    ///     using var reopened = PdfDocument.Open(document.ToArray());
    ///     foreach (var annotation in reopened.Pages[0].GetAnnotations().Where(annotation =&gt; annotation.IsMarkup &amp;&amp; annotation.InReplyTo is null))
    ///     {
    ///         var state = annotation.GetReviewState();
    ///         Console.WriteLine($"{annotation.Subtype} by {annotation.Title}: {annotation.Contents} [{state.ReviewState ?? "no state"}], {annotation.Replies.Count} reply(ies)");
    ///     }
    ///     </code>
    /// </example>
    /// <param name="rectangle">The area of the icon in default user space; it must have a width and a height above zero. A note is about 20 points wide.</param>
    /// <param name="contents">The text of the note (<c>/Contents</c>), or <see langword="null"/>.</param>
    /// <param name="options">The icon, state, and common markup entries, or <see langword="null"/> for <see cref="PdfTextAnnotationOptions.Default"/>.</param>
    /// <returns>The new annotation.</returns>
    /// <exception cref="ArgumentException">
    ///     Thrown when the rectangle has no area, the state is not a state of its model, a state or model is given
    ///     without what it needs, or the annotation to reply to is not an indirect annotation of this page.
    /// </exception>
    /// <exception cref="InvalidOperationException">Thrown when the page does not belong to a document.</exception>
    /// <exception cref="ObjectDisposedException">Thrown when the document has been disposed.</exception>
    public PdfTextAnnotation AddTextAnnotation(PdfRectangle rectangle, string? contents = null, PdfTextAnnotationOptions? options = null)
    {
        options ??= PdfTextAnnotationOptions.Default;
        options.Validate();
        RequireArea(rectangle, nameof(rectangle));
        var document = RequireReviewDocument();
        var writer = new ReviewAnnotationWriter(this, options.Markup);
        var flags = options.State is null
            ? PdfAnnotationFlags.Print | PdfAnnotationFlags.NoZoom | PdfAnnotationFlags.NoRotate
            : PdfAnnotationFlags.Print | PdfAnnotationFlags.Hidden;
        var annotation = writer.CreateMarkup("Text", rectangle, contents, flags, Yellow);
        annotation["Name"] = new PdfName(options.Icon);
        annotation["Open"] = PdfBoolean.FromValue(options.IsOpen);
        if (options.State is not null)
        {
            annotation["State"] = PdfString.FromText(options.State);
            annotation["StateModel"] = PdfString.FromText(options.EffectiveStateModel!);
        }

        var appearance = ReviewAppearance.CreateIcon(document, rectangle, options.Icon, writer.GetColor(Yellow), options.Markup.Opacity);
        var added = writer.Append(annotation, appearance, rectangle, options.IsOpen);
        return (PdfTextAnnotation)PdfAnnotation.ReadAdded(this, added, options.Markup.InReplyTo);
    }

    /// <summary>
    ///     Adds a free text annotation (<c>/Subtype /FreeText</c>): text shown directly on the page in a box.
    /// </summary>
    /// <remarks>
    ///     <para>
    ///         The annotation is a new indirect object appended to the page's <c>/Annots</c> array, with the print flag
    ///         set, the entries described for <see cref="AddTextAnnotation"/>, and the font, size, and color of the text
    ///         as a default appearance string (<see cref="PdfFreeTextAnnotation.DefaultAppearance"/>, for example
    ///         <c>/F1 12 Tf 0 g</c>) together with the justification, so that no caller writes that string. The
    ///         appearance stream shows the text in the font of the options, wrapped at spaces to the width of the
    ///         rectangle inside the border, aligned as the justification says, and clipped to the box.
    ///     </para>
    ///     <para>
    ///         For a document that must conform to PDF/A or PDF/UA, give an embedded font in the options
    ///         (<see cref="PdfFreeTextAnnotationOptions.Font"/>): the standard fonts are not embedded. For a tagged
    ///         document, add the annotation to an <see cref="PdfStandardStructureType.Annot"/> element as described for
    ///         <see cref="AddTextAnnotation"/>.
    ///     </para>
    /// </remarks>
    /// <param name="rectangle">The area of the text box in default user space; it must have a width and a height above zero.</param>
    /// <param name="contents">The text (<c>/Contents</c>); must not be null. Line feeds end a line.</param>
    /// <param name="options">The font, color, alignment, border, and common markup entries, or <see langword="null"/> for <see cref="PdfFreeTextAnnotationOptions.Default"/>.</param>
    /// <returns>The new annotation.</returns>
    /// <exception cref="ArgumentNullException">Thrown when <paramref name="contents"/> is null.</exception>
    /// <exception cref="ArgumentException">Thrown when the rectangle has no area or the annotation to reply to is not an indirect annotation of this page.</exception>
    /// <exception cref="InvalidOperationException">Thrown when the page does not belong to a document.</exception>
    /// <exception cref="ObjectDisposedException">Thrown when the document has been disposed.</exception>
    public PdfFreeTextAnnotation AddFreeTextAnnotation(PdfRectangle rectangle, string contents, PdfFreeTextAnnotationOptions? options = null)
    {
        ArgumentNullException.ThrowIfNull(contents);
        options ??= PdfFreeTextAnnotationOptions.Default;
        options.Markup.Validate();
        RequireArea(rectangle, nameof(rectangle));
        var document = RequireReviewDocument();
        var writer = new ReviewAnnotationWriter(this, options.Markup);
        var annotation = writer.CreateMarkup("FreeText", rectangle, contents, PdfAnnotationFlags.Print, null);
        annotation["IT"] = new PdfName("FreeText");
        annotation["Q"] = new PdfInteger((int)options.Justification);
        annotation["DA"] = PdfString.FromText(GetDefaultAppearance(options));
        annotation["BS"] = new PdfDictionary
        {
            [PdfNames.Type] = new PdfName("Border"),
            [PdfNames.W] = new PdfReal(options.BorderWidth),
            ["S"] = new PdfName("S"),
        };

        var appearance = FreeTextAppearance.Create(document, rectangle, contents, options);
        var added = writer.Append(annotation, appearance, rectangle, false);
        return (PdfFreeTextAnnotation)PdfAnnotation.ReadAdded(this, added, options.Markup.InReplyTo);
    }

    /// <summary>
    ///     Adds a highlight annotation (<c>/Subtype /Highlight</c>): the text under the quadrilaterals shown as if
    ///     marked with a highlighter.
    /// </summary>
    /// <remarks>
    ///     <para>
    ///         The annotation is a new indirect object appended to the page's <c>/Annots</c> array, with the print flag
    ///         set, the entries described for <see cref="AddTextAnnotation"/>, the quadrilaterals as
    ///         <c>/QuadPoints</c> (in the order viewers write them), the bounds of the quadrilaterals as its rectangle,
    ///         and an appearance stream that fills each quadrilateral with the Multiply blend mode, so that the text under
    ///         it stays readable. The color is yellow unless the options give another. The blend mode needs
    ///         transparency, which PDF/A-1 does not allow. The quadrilaterals together must cover an area: their bounds
    ///         need a width and a height above zero, or <see cref="ArgumentException"/> is thrown.
    ///     </para>
    ///     <para>
    ///         Take the quadrilaterals from the text the annotation marks, for example the
    ///         <see cref="PdfLetter.Quad"/> of the letters, one for each line or run.
    ///     </para>
    /// </remarks>
    /// <param name="quadPoints">The marked areas in default user space, one for each line or run; must not be null or empty.</param>
    /// <param name="contents">The text of the annotation (<c>/Contents</c>), or <see langword="null"/>.</param>
    /// <param name="options">The common markup entries, or <see langword="null"/> for <see cref="PdfMarkupAnnotationOptions.Default"/>.</param>
    /// <returns>The new annotation.</returns>
    /// <exception cref="ArgumentNullException">Thrown when <paramref name="quadPoints"/> is null.</exception>
    /// <exception cref="ArgumentException">Thrown when there are no quadrilaterals or the annotation to reply to is not an indirect annotation of this page.</exception>
    /// <exception cref="InvalidOperationException">Thrown when the page does not belong to a document.</exception>
    /// <exception cref="ObjectDisposedException">Thrown when the document has been disposed.</exception>
    public PdfTextMarkupAnnotation AddHighlightAnnotation(IEnumerable<PdfQuadrilateral> quadPoints, string? contents = null, PdfMarkupAnnotationOptions? options = null) =>
        AddTextMarkup("Highlight", quadPoints, contents, options, Yellow);

    /// <summary>
    ///     Adds an underline annotation (<c>/Subtype /Underline</c>): a line under the text of the quadrilaterals.
    /// </summary>
    /// <remarks>
    ///     As described for <see cref="AddHighlightAnnotation"/>; the appearance strokes a line along the bottom edge of
    ///     each quadrilateral, green unless the options give another color.
    /// </remarks>
    /// <param name="quadPoints">The marked areas in default user space, one for each line or run; must not be null or empty.</param>
    /// <param name="contents">The text of the annotation (<c>/Contents</c>), or <see langword="null"/>.</param>
    /// <param name="options">The common markup entries, or <see langword="null"/> for <see cref="PdfMarkupAnnotationOptions.Default"/>.</param>
    /// <returns>The new annotation.</returns>
    /// <exception cref="ArgumentNullException">Thrown when <paramref name="quadPoints"/> is null.</exception>
    /// <exception cref="ArgumentException">Thrown when there are no quadrilaterals or the annotation to reply to is not an indirect annotation of this page.</exception>
    /// <exception cref="InvalidOperationException">Thrown when the page does not belong to a document.</exception>
    /// <exception cref="ObjectDisposedException">Thrown when the document has been disposed.</exception>
    public PdfTextMarkupAnnotation AddUnderlineAnnotation(IEnumerable<PdfQuadrilateral> quadPoints, string? contents = null, PdfMarkupAnnotationOptions? options = null) =>
        AddTextMarkup("Underline", quadPoints, contents, options, Green);

    /// <summary>
    ///     Adds a strikeout annotation (<c>/Subtype /StrikeOut</c>): a line through the text of the quadrilaterals.
    /// </summary>
    /// <remarks>
    ///     As described for <see cref="AddHighlightAnnotation"/>; the appearance strokes a line through the middle of
    ///     each quadrilateral, red unless the options give another color.
    /// </remarks>
    /// <param name="quadPoints">The marked areas in default user space, one for each line or run; must not be null or empty.</param>
    /// <param name="contents">The text of the annotation (<c>/Contents</c>), or <see langword="null"/>.</param>
    /// <param name="options">The common markup entries, or <see langword="null"/> for <see cref="PdfMarkupAnnotationOptions.Default"/>.</param>
    /// <returns>The new annotation.</returns>
    /// <exception cref="ArgumentNullException">Thrown when <paramref name="quadPoints"/> is null.</exception>
    /// <exception cref="ArgumentException">Thrown when there are no quadrilaterals or the annotation to reply to is not an indirect annotation of this page.</exception>
    /// <exception cref="InvalidOperationException">Thrown when the page does not belong to a document.</exception>
    /// <exception cref="ObjectDisposedException">Thrown when the document has been disposed.</exception>
    public PdfTextMarkupAnnotation AddStrikeOutAnnotation(IEnumerable<PdfQuadrilateral> quadPoints, string? contents = null, PdfMarkupAnnotationOptions? options = null) =>
        AddTextMarkup("StrikeOut", quadPoints, contents, options, Red);

    /// <summary>
    ///     Adds a squiggly underline annotation (<c>/Subtype /Squiggly</c>): a wavy line under the text of the
    ///     quadrilaterals.
    /// </summary>
    /// <remarks>
    ///     As described for <see cref="AddHighlightAnnotation"/>; the appearance strokes a zigzag along the bottom edge of
    ///     each quadrilateral, red unless the options give another color.
    /// </remarks>
    /// <param name="quadPoints">The marked areas in default user space, one for each line or run; must not be null or empty.</param>
    /// <param name="contents">The text of the annotation (<c>/Contents</c>), or <see langword="null"/>.</param>
    /// <param name="options">The common markup entries, or <see langword="null"/> for <see cref="PdfMarkupAnnotationOptions.Default"/>.</param>
    /// <returns>The new annotation.</returns>
    /// <exception cref="ArgumentNullException">Thrown when <paramref name="quadPoints"/> is null.</exception>
    /// <exception cref="ArgumentException">Thrown when there are no quadrilaterals or the annotation to reply to is not an indirect annotation of this page.</exception>
    /// <exception cref="InvalidOperationException">Thrown when the page does not belong to a document.</exception>
    /// <exception cref="ObjectDisposedException">Thrown when the document has been disposed.</exception>
    public PdfTextMarkupAnnotation AddSquigglyAnnotation(IEnumerable<PdfQuadrilateral> quadPoints, string? contents = null, PdfMarkupAnnotationOptions? options = null) =>
        AddTextMarkup("Squiggly", quadPoints, contents, options, Red);

    /// <summary>
    ///     Adds a text markup annotation of a subtype.
    /// </summary>
    /// <param name="subtype">The subtype.</param>
    /// <param name="quadPoints">The marked areas.</param>
    /// <param name="contents">The text, or <see langword="null"/>.</param>
    /// <param name="options">The options, or <see langword="null"/> for the defaults.</param>
    /// <param name="defaultColor">The color when the options give none.</param>
    /// <returns>The new annotation.</returns>
    /// <exception cref="ArgumentNullException">Thrown when <paramref name="quadPoints"/> is null.</exception>
    /// <exception cref="ArgumentException">Thrown when there are no quadrilaterals or the annotation to reply to is not valid.</exception>
    /// <exception cref="InvalidOperationException">Thrown when the page does not belong to a document.</exception>
    private PdfTextMarkupAnnotation AddTextMarkup(string subtype, IEnumerable<PdfQuadrilateral> quadPoints, string? contents, PdfMarkupAnnotationOptions? options, PdfColor defaultColor)
    {
        ArgumentNullException.ThrowIfNull(quadPoints);
        options ??= PdfMarkupAnnotationOptions.Default;
        options.Validate();
        var quadrilaterals = quadPoints.ToList();
        if (quadrilaterals.Count == 0)
        {
            throw new ArgumentException("At least one quadrilateral is needed.", nameof(quadPoints));
        }

        var document = RequireReviewDocument();
        var bounds = GetBounds(quadrilaterals);
        RequireArea(bounds, nameof(quadPoints));
        var writer = new ReviewAnnotationWriter(this, options);
        var annotation = writer.CreateMarkup(subtype, bounds, contents, PdfAnnotationFlags.Print, defaultColor);

        // The order viewers write: top left, top right, bottom left, bottom right
        annotation["QuadPoints"] = new PdfArray(quadrilaterals.SelectMany(quad => new[]
        {
            quad.TopLeft, quad.TopRight, quad.BottomLeft, quad.BottomRight,
        }).SelectMany(point => new PdfObject[] { new PdfReal(point.X), new PdfReal(point.Y) }));
        var appearance = ReviewAppearance.CreateMarkup(document, subtype, quadrilaterals, bounds, writer.GetColor(defaultColor), options.Opacity);
        var added = writer.Append(annotation, appearance, bounds, false);
        return (PdfTextMarkupAnnotation)PdfAnnotation.ReadAdded(this, added, options.InReplyTo);
    }

    /// <summary>
    ///     Gets the bounds of quadrilaterals.
    /// </summary>
    /// <param name="quadrilaterals">The quadrilaterals; at least one.</param>
    /// <returns>The smallest rectangle that holds them all.</returns>
    private static PdfRectangle GetBounds(List<PdfQuadrilateral> quadrilaterals)
    {
        var boxes = quadrilaterals.ConvertAll(quad => quad.GetBounds());
        return new PdfRectangle(boxes.Min(box => box.Left), boxes.Min(box => box.Bottom), boxes.Max(box => box.Right), boxes.Max(box => box.Top));
    }

    /// <summary>
    ///     Writes the default appearance string of a free text annotation: the font, its size, and the color.
    /// </summary>
    /// <param name="options">The options.</param>
    /// <returns>The string, for example <c>/F1 12 Tf 0 g</c>.</returns>
    private static string GetDefaultAppearance(PdfFreeTextAnnotationOptions options)
    {
        var color = options.TextColor;
        var components = string.Join(' ', color.Components.Select(component => component.ToString("0.####", System.Globalization.CultureInfo.InvariantCulture)));
        var operatorName = color.Space switch
        {
            PdfDeviceColorSpace.DeviceRgb => "rg",
            PdfDeviceColorSpace.DeviceCmyk => "k",
            _ => "g",
        };
        return string.Create(System.Globalization.CultureInfo.InvariantCulture, $"/F1 {options.FontSize:0.####} Tf {components} {operatorName}");
    }

    /// <summary>
    ///     Checks that a rectangle has an area.
    /// </summary>
    /// <param name="rectangle">The rectangle.</param>
    /// <param name="parameterName">The name of the parameter the rectangle comes from.</param>
    /// <exception cref="ArgumentException">Thrown when the width or the height is zero.</exception>
    private static void RequireArea(PdfRectangle rectangle, string parameterName)
    {
        if (rectangle.Width <= 0 || rectangle.Height <= 0)
        {
            throw new ArgumentException("The area must have a width and a height above zero.", parameterName);
        }
    }

    /// <summary>
    ///     Returns the document of the page for adding appearance streams.
    /// </summary>
    /// <returns>The document.</returns>
    /// <exception cref="InvalidOperationException">Thrown when the page does not belong to a document.</exception>
    private PdfDocument RequireReviewDocument()
    {
        _ = RequireTracker();
        return Document ?? throw new InvalidOperationException("The page does not belong to a document that can add objects.");
    }
}
