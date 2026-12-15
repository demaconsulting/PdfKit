using System.Globalization;
using DemaConsulting.PdfKit.Objects;

namespace DemaConsulting.PdfKit;

/// <summary>
///     A widget of an interactive form field: the annotation that shows the field on a page (ISO 32000-2 §12.5.6.19).
/// </summary>
/// <remarks>
///     <para>
///         A field has one widget or several (a radio button group has one per button; a text field may be shown in
///         more than one place). A widget knows where it is (<see cref="PageIndex"/>, <see cref="Rectangle"/>), how it
///         is flagged (<see cref="Flags"/>), its captions, and, for check boxes and radio buttons, its appearance
///         state: <see cref="AppearanceState"/> (<c>/AS</c>) is the state the widget shows and <see cref="OnState"/>
///         the name of its "on" appearance, which is the widget's export value when no <c>/Opt</c> entry renames it.
///     </para>
///     <para>
///         <b>Checked and export value.</b> A widget of a check box or radio button is checked when its
///         <c>/AS</c> is a name other than <c>Off</c>. A widget without <c>/AS</c> follows its field's value: it is
///         checked when the value (<c>/V</c>) names its on-state (a widget without appearances: when the field has this
///         one widget and a value other than <c>Off</c>). The <see cref="ExportValue"/> of a checked widget is its
///         state name, except that a state name that is a decimal number <c>n</c> reads as entry <c>n</c> of the
///         field's <c>/Opt</c> when it has one (ISO 32000-2 §12.7.5.2.4). It is null for an unchecked widget and for
///         other field types.
///     </para>
///     <para>
///         The widget reads the entries of its annotation dictionary once, when the form is read; an instance is an
///         immutable snapshot, thread-safe, and created only by the library. <see cref="Dictionary"/> is the
///         document's own mutable dictionary.
///     </para>
/// </remarks>
public sealed class PdfFormWidget
{
    /// <summary>
    ///     The name of the appearance state entry.
    /// </summary>
    private static readonly PdfName AppearanceStateKey = new("AS");

    /// <summary>
    ///     The name of the appearance dictionary entry.
    /// </summary>
    private static readonly PdfName AppearanceKey = new("AP");

    /// <summary>
    ///     The name of the appearance characteristics entry.
    /// </summary>
    private static readonly PdfName CharacteristicsKey = new("MK");

    /// <summary>
    ///     The name of the state that means "not checked".
    /// </summary>
    internal const string OffState = "Off";

    /// <summary>
    ///     The form the widget belongs to.
    /// </summary>
    private readonly PdfForm _form;

    /// <summary>
    ///     Guards the lazily resolved page index.
    /// </summary>
    private readonly Lock _pageLock = new();

    /// <summary>
    ///     Whether <see cref="_pageIndex"/> has been resolved.
    /// </summary>
    private bool _pageResolved;

    /// <summary>
    ///     The resolved page index, valid once <see cref="_pageResolved"/> is set.
    /// </summary>
    private int? _pageIndex;

    /// <summary>
    ///     Initializes a new instance of the <see cref="PdfFormWidget"/> class, reading the annotation entries.
    /// </summary>
    /// <param name="form">The form the widget belongs to.</param>
    /// <param name="field">The field the widget shows.</param>
    /// <param name="dictionary">The widget annotation dictionary.</param>
    /// <param name="objectId">The identifier of the widget object, or null when it is direct.</param>
    /// <exception cref="ObjectDisposedException">Thrown when the document has been disposed.</exception>
    internal PdfFormWidget(PdfForm form, PdfFormField field, PdfDictionary dictionary, PdfObjectId? objectId)
    {
        _form = form;
        Field = field;
        Dictionary = dictionary;
        ObjectId = objectId;
        var resolver = form.Resolver;

        // Geometry and flags: a widget without a valid rectangle has none rather than a made-up one
        Rectangle = PdfRectangle.TryRead(PdfForm.ReadEntry(dictionary, "Rect", resolver), resolver, out var rectangle) ? rectangle : null;
        Flags = PdfForm.ReadEntry(dictionary, "F", resolver) is PdfInteger { Value: >= int.MinValue and <= uint.MaxValue } flags
            ? (PdfAnnotationFlags)unchecked((int)flags.Value)
            : PdfAnnotationFlags.None;

        // Appearance state and the name of the on appearance
        AppearanceState = (NameTreeReader.TryResolve(dictionary.Get(AppearanceStateKey), resolver) as PdfName)?.Value;
        OnState = ReadOnState(dictionary, resolver);

        // Captions of the appearance characteristics dictionary
        if (NameTreeReader.TryResolve(dictionary.Get(CharacteristicsKey), resolver) is PdfDictionary characteristics)
        {
            NormalCaption = (NameTreeReader.TryResolve(characteristics.Get("CA"), resolver) as PdfString)?.ToText();
            RolloverCaption = (NameTreeReader.TryResolve(characteristics.Get("RC"), resolver) as PdfString)?.ToText();
            AlternateCaption = (NameTreeReader.TryResolve(characteristics.Get("AC"), resolver) as PdfString)?.ToText();
        }
    }

    /// <summary>
    ///     Gets the field this widget shows.
    /// </summary>
    public PdfFormField Field { get; }

    /// <summary>
    ///     Gets the widget annotation dictionary as stored in the document; for a field and widget merged into one
    ///     dictionary this is the same dictionary as <see cref="PdfFormField.Dictionary"/>.
    /// </summary>
    /// <remarks>
    ///     The document's live dictionary: a direct edit is saved, and this widget, a snapshot read once, does not
    ///     change with it.
    /// </remarks>
    public PdfDictionary Dictionary { get; }

    /// <summary>
    ///     Gets the identifier of the widget object, or null when it is written directly.
    /// </summary>
    public PdfObjectId? ObjectId { get; }

    /// <summary>
    ///     Gets the widget rectangle (<c>/Rect</c>) in page space, normalized; null when the entry is missing or is not
    ///     four finite numbers.
    /// </summary>
    public PdfRectangle? Rectangle { get; }

    /// <summary>
    ///     Gets the annotation flags (<c>/F</c>) of the widget; <see cref="PdfAnnotationFlags.None"/> when missing.
    /// </summary>
    public PdfAnnotationFlags Flags { get; }

    /// <summary>
    ///     Gets the name of the appearance the widget shows (<c>/AS</c>), for example <c>Yes</c> or <c>Off</c>; null
    ///     when the widget has none.
    /// </summary>
    public string? AppearanceState { get; }

    /// <summary>
    ///     Gets the name of the widget's "on" appearance: the first state of its normal appearance dictionary
    ///     (<c>/AP /N</c>, then <c>/D</c>) other than <c>Off</c>; null when the widget has no such state.
    /// </summary>
    public string? OnState { get; }

    /// <summary>
    ///     Gets whether the widget of a check box or radio button is checked (see the type's remarks); false for other
    ///     field types.
    /// </summary>
    public bool IsChecked { get; private set; }

    /// <summary>
    ///     Gets the export value of a checked check box or radio button widget (see the type's remarks); null when the
    ///     widget is not checked or is not a button.
    /// </summary>
    public string? ExportValue { get; private set; }

    /// <summary>
    ///     Gets the caption of the widget (<c>/MK /CA</c>): the label of a push button, or the symbol of a check box
    ///     or radio button; null when there is none.
    /// </summary>
    public string? NormalCaption { get; }

    /// <summary>
    ///     Gets the rollover caption (<c>/MK /RC</c>); null when there is none.
    /// </summary>
    public string? RolloverCaption { get; }

    /// <summary>
    ///     Gets the alternate (down) caption (<c>/MK /AC</c>); null when there is none.
    /// </summary>
    public string? AlternateCaption { get; }

    /// <summary>
    ///     Gets the zero-based index of the page that shows the widget.
    /// </summary>
    /// <remarks>
    ///     The page the widget's <c>/P</c> entry names; when the entry is missing or does not name a page of the
    ///     document, the page whose <c>/Annots</c> array lists the widget, found by one bounded scan of the pages that
    ///     is shared by all widgets of the form. Null when no page shows the widget (or the page tree cannot be read).
    /// </remarks>
    /// <exception cref="ObjectDisposedException">Thrown when the document has been disposed.</exception>
    public int? PageIndex
    {
        get
        {
            lock (_pageLock)
            {
                if (!_pageResolved)
                {
                    _pageIndex = _form.FindWidgetPage(this);
                    _pageResolved = true;
                }

                return _pageIndex;
            }
        }
    }

    /// <summary>
    ///     Gets the widget rectangle in the display space of its page (origin top-left, y downward, as for extracted
    ///     letters); null when <see cref="Rectangle"/> or <see cref="PageIndex"/> is null.
    /// </summary>
    /// <exception cref="ObjectDisposedException">Thrown when the document has been disposed.</exception>
    public PdfDisplayRectangle? DisplayRectangle
    {
        get
        {
            if (Rectangle is not { } rectangle || PageIndex is not { } index || _form.FindPage(index) is not { } page)
            {
                return null;
            }

            return PdfQuadrilateral.TryCreate(PdfMatrix.Identity, rectangle.Left, rectangle.Bottom, rectangle.Right, rectangle.Top, out var outline) &&
                   PdfDisplayRectangle.TryCreate(page.DisplayTransform, outline, out var display)
                ? display
                : null;
        }
    }

    /// <summary>
    ///     Gets the annotation of this widget in the page's annotation list.
    /// </summary>
    /// <remarks>
    ///     Reads the annotations of the page (<see cref="PdfPage.GetAnnotations()"/>) on each call and matches the
    ///     widget by its dictionary, so the result has the same <see cref="PdfAnnotation.Index"/> and flags as the page
    ///     list. Widgets read as the base <see cref="PdfAnnotation"/> class.
    /// </remarks>
    /// <returns>The annotation, or null when the widget has no page or the page does not list it as an annotation.</returns>
    /// <exception cref="ObjectDisposedException">Thrown when the document has been disposed.</exception>
    public PdfAnnotation? GetAnnotation()
    {
        if (PageIndex is not { } index || _form.FindPage(index) is not { } page)
        {
            return null;
        }

        return page.GetAnnotations().FirstOrDefault(annotation => ReferenceEquals(annotation.Dictionary, Dictionary));
    }

    /// <summary>
    ///     Computes the checked state and export value once the field's widgets are known.
    /// </summary>
    /// <remarks>
    ///     Separate from the constructor because the rule for a widget without <c>/AS</c> depends on how many widgets
    ///     its field has.
    /// </remarks>
    /// <param name="widgetCount">The number of widgets of the field.</param>
    internal void Complete(int widgetCount)
    {
        if (Field.FieldType is not (PdfFormFieldType.CheckBox or PdfFormFieldType.RadioButton))
        {
            return;
        }

        // /AS decides when present; otherwise the widget follows the field's value
        var fieldState = Field.ButtonState;
        if (AppearanceState is not null)
        {
            IsChecked = AppearanceState != OffState;
        }
        else if (fieldState is not null && fieldState != OffState)
        {
            IsChecked = OnState is null ? widgetCount == 1 : OnState == fieldState;
        }

        // The state name is the export value unless /Opt renames it
        if (IsChecked)
        {
            var state = AppearanceState is not null && AppearanceState != OffState ? AppearanceState : OnState ?? fieldState;
            ExportValue = state is null ? null : Field.MapExportValue(state);
        }
    }

    /// <summary>
    ///     Reads the name of the on appearance from the appearance dictionary.
    /// </summary>
    /// <param name="dictionary">The widget dictionary.</param>
    /// <param name="resolver">The resolver.</param>
    /// <returns>The first state other than <c>Off</c> of the normal, then the down appearance; null when none.</returns>
    /// <exception cref="ObjectDisposedException">Thrown when the document has been disposed.</exception>
    private static string? ReadOnState(PdfDictionary dictionary, IPdfObjectResolver resolver)
    {
        if (NameTreeReader.TryResolve(dictionary.Get(AppearanceKey), resolver) is not PdfDictionary appearance)
        {
            return null;
        }

        foreach (var key in new[] { PdfNames.N, PdfNames.D })
        {
            // Keys are distinct, so the first state that is not Off is at most the second key
            if (NameTreeReader.TryResolve(appearance.Get(key), resolver) is PdfDictionary states &&
                states.Keys.Select(state => state.Value).FirstOrDefault(state => state != OffState) is { } onState)
            {
                return onState;
            }
        }

        return null;
    }

    /// <summary>
    ///     Describes the widget for diagnostics.
    /// </summary>
    /// <returns>The field name and rectangle.</returns>
    public override string ToString() =>
        string.Create(CultureInfo.InvariantCulture, $"widget of '{Field.FullName}' {Rectangle}");
}
