namespace DemaConsulting.PdfKit;

/// <summary>
///     Where a script of a document's <see cref="PdfJavaScriptInventory"/> is stored: the part of the document that
///     triggers it.
/// </summary>
/// <remarks>
///     The values are the places ISO 32000-2 lets a document carry a JavaScript action. The part of the document that
///     triggers the script is the location; <see cref="PdfJavaScript.Trigger"/> says which event of it does, when the
///     location has several.
/// </remarks>
public enum PdfJavaScriptLocation
{
    /// <summary>
    ///     A script of the catalog's <c>/Names</c> <c>/JavaScript</c> name tree, which a viewer runs when it opens the
    ///     document. <see cref="PdfJavaScript.Name"/> is the script's name in the tree.
    /// </summary>
    DocumentNameTree,

    /// <summary>
    ///     The catalog's <c>/OpenAction</c>, which a viewer runs when it opens the document. A destination array there
    ///     is not an action and is not listed.
    /// </summary>
    DocumentOpenAction,

    /// <summary>
    ///     An entry of the catalog's <c>/AA</c> additional actions, which run when the document is closed, saved, or
    ///     printed (<c>WC</c>, <c>WS</c>, <c>DS</c>, <c>WP</c>, or <c>DP</c>).
    /// </summary>
    DocumentAdditionalAction,

    /// <summary>
    ///     An entry of a page's <c>/AA</c> additional actions, which run when the page is opened (<c>O</c>) or closed
    ///     (<c>C</c>). <see cref="PdfJavaScript.PageIndex"/> is the page.
    /// </summary>
    PageAdditionalAction,

    /// <summary>
    ///     The <c>/A</c> action of an annotation of a page (a link, a widget, or any other annotation), which runs when
    ///     the user activates it. <see cref="PdfJavaScript.PageIndex"/> is the page; for a widget of a form field
    ///     <see cref="PdfJavaScript.FieldName"/> is the field.
    /// </summary>
    AnnotationAction,

    /// <summary>
    ///     An entry of the <c>/AA</c> additional actions of an annotation of a page, which run when the pointer enters,
    ///     leaves, or presses the annotation, when it gets or loses focus, or when a field is formatted, validated, or
    ///     calculated. <see cref="PdfJavaScript.PageIndex"/> is the page; for a widget of a form field
    ///     <see cref="PdfJavaScript.FieldName"/> is the field.
    /// </summary>
    AnnotationAdditionalAction,

    /// <summary>
    ///     An entry of the <c>/AA</c> additional actions of a form field that no page annotation represents: a
    ///     non-terminal field, or a field whose widget no page lists. <see cref="PdfJavaScript.FieldName"/> is the field.
    /// </summary>
    FormFieldAdditionalAction,
}
