using System.Collections;

namespace DemaConsulting.PdfKit;

/// <summary>
///     The JavaScript a document carries: for each script where it is stored, what triggers it, and its source text,
///     read from the catalog, the pages, the annotations, and the form fields without running anything.
/// </summary>
/// <remarks>
///     <para>
///         Release pipelines that publish a PDF often assert that it contains no active content.
///         <see cref="Read(PdfDocument, PdfJavaScriptInventoryOptions, CancellationToken)"/> finds every JavaScript action
///         a viewer could run and returns a snapshot: one <see cref="PdfJavaScript"/> for each action at each place, in
///         the order the read finds them, with <see cref="Count"/>, <see cref="IsEmpty"/>, and
///         <see cref="IsTruncated"/>.
///     </para>
///     <para>
///         <b>What is read.</b> The scripts of the catalog's <c>/Names</c> <c>/JavaScript</c> name tree; the catalog's
///         <c>/OpenAction</c> (when it is an action and not a destination); the catalog's <c>/AA</c>; the <c>/AA</c> of
///         every page; the <c>/A</c> and <c>/AA</c> of every annotation of every page, whatever its subtype (so link and
///         widget annotations are covered); and the <c>/AA</c> of every form field. A form field whose widget is an
///         annotation of a page is listed once, as an annotation with <see cref="PdfJavaScript.FieldName"/>. Every action
///         found is followed along its <c>/Next</c> entry (one action, or an array of them, to any depth; a chain that
///         returns to an action it already visited is cut and reported). An action is JavaScript when its <c>/S</c> is
///         <c>/JavaScript</c> or it has a <c>/JS</c> entry. Launch, URI, GoTo, named, and the other kinds of actions are
///         never listed, but a JavaScript action behind one of them in a chain is.
///     </para>
///     <para>
///         <b>What is not read.</b> XFA form scripts, JavaScript inside embedded files or rich media, and the
///         <c>/CO</c> calculation order of the form. A form field that no <c>/Fields</c> array reaches is not listed;
///         the annotation of a page that holds it still is. <see cref="PdfAChecker"/> reports a <c>/JS</c> entry of any
///         object, reachable or not, and can complement the inventory.
///     </para>
///     <para>
///         <b>Reading <see cref="IsEmpty"/>.</b> A script that is listed is there whatever <see cref="IsTruncated"/>
///         says: <c>Count &gt; 0</c> is conclusive. An empty inventory is conclusive only when the read was not
///         truncated: a spent limit means the read stopped before every place was examined, and the inventory is then
///         empty but not proof. The assertion "this document has no JavaScript" is
///         <c>inventory.IsEmpty &amp;&amp; !inventory.IsTruncated</c>. A form whose own read was truncated (see
///         <see cref="PdfForm.IsTruncated"/>) makes the inventory truncated too, because a field beyond the form's limit
///         was not examined.
///     </para>
///     <para>
///         <b>Hostile files.</b> The read never throws for malformed data and cannot be made to loop: chains cannot be
///         followed twice, and the work is bounded by <see cref="PdfJavaScriptInventoryOptions.MaxScripts"/>,
///         <see cref="PdfJavaScriptInventoryOptions.MaxSourceLength"/>, and
///         <see cref="PdfJavaScriptInventoryOptions.MaxNodes"/>. An action that is not a dictionary, a chain that
///         returns to an action it visited, a script action without source, and a <c>/JS</c> stream that cannot be
///         decoded are reported in <see cref="Issues"/> as <see cref="PdfIssueKind.JavaScriptDefect"/> warnings; a script
///         that has no readable source is still listed, because active content must not vanish from an audit. A spent
///         limit is a <see cref="PdfIssueKind.LimitReached"/> issue with the option's name and sets
///         <see cref="IsTruncated"/>.
///     </para>
///     <para>
///         Thread-safe snapshot of the document when it was read; it does not follow later edits. Instances are created
///         only by the library.
///     </para>
/// </remarks>
/// <example>
///     Fail a release when a document contains JavaScript, and show where it is:
///     <code language="csharp">
///     using DemaConsulting.PdfKit;
///
///     using var document = PdfDocument.Open("release.pdf");
///     var scripts = PdfJavaScriptInventory.Read(document);
///     foreach (var script in scripts)
///     {
///         Console.WriteLine($"{script.Location} {script.Trigger} page {script.PageIndex + 1}: {script.Source}");
///     }
///
///     if (!scripts.IsEmpty || scripts.IsTruncated)
///     {
///         throw new InvalidOperationException("The document contains JavaScript, or could not be checked completely.");
///     }
///     </code>
/// </example>
public sealed partial class PdfJavaScriptInventory : IReadOnlyList<PdfJavaScript>
{
    /// <summary>
    ///     The scripts, in the order the read found them.
    /// </summary>
    private readonly PdfJavaScript[] _items;

    /// <summary>
    ///     Initializes a new instance of the <see cref="PdfJavaScriptInventory"/> class.
    /// </summary>
    /// <param name="items">The scripts; must not be null.</param>
    /// <param name="isTruncated">Whether a limit cut the read short.</param>
    /// <param name="issues">The issues found while reading; must not be null.</param>
    private PdfJavaScriptInventory(PdfJavaScript[] items, bool isTruncated, IReadOnlyList<PdfIssue> issues)
    {
        _items = items;
        IsTruncated = isTruncated;
        Issues = issues;
    }

    /// <summary>
    ///     Gets the number of scripts listed.
    /// </summary>
    public int Count => _items.Length;

    /// <summary>
    ///     Gets whether no script is listed.
    /// </summary>
    /// <remarks>
    ///     True does not prove the document has no JavaScript when <see cref="IsTruncated"/> is true. Check
    ///     <c>IsEmpty &amp;&amp; !IsTruncated</c> for that.
    /// </remarks>
    public bool IsEmpty => _items.Length == 0;

    /// <summary>
    ///     Gets whether a limit cut the read short, so that the list is incomplete: a script, a source text, or a part of
    ///     the document was not examined. Whenever it is set, <see cref="Issues"/> has an issue of kind
    ///     <see cref="PdfIssueKind.LimitReached"/> that says which limit.
    /// </summary>
    public bool IsTruncated { get; }

    /// <summary>
    ///     Gets the issues found while reading, in the order found: those of kind
    ///     <see cref="PdfIssueKind.JavaScriptDefect"/>, and <see cref="PdfIssueKind.LimitReached"/> with
    ///     <see cref="PdfIssue.LimitName"/> <c>MaxScripts</c>, <c>MaxSourceLength</c>, or <c>MaxNodes</c> (or the name of
    ///     a limit of the form or of the name tree: <c>FormFields</c>, <c>FormEntries</c>, and the others of
    ///     <see cref="PdfForm.Issues"/>, <c>JavaScriptNameTreeEntries</c>, <c>JavaScriptNameTreeDepth</c>); empty when
    ///     there are none.
    /// </summary>
    /// <remarks>
    ///     The list is a snapshot taken by
    ///     <see cref="Read(PdfDocument, PdfJavaScriptInventoryOptions, CancellationToken)"/>; it never changes afterwards.
    ///     Each distinct message is reported once. At most 100 defects are kept, followed by one issue that says so; issues
    ///     that report a limit are always kept.
    /// </remarks>
    public IReadOnlyList<PdfIssue> Issues { get; }

    /// <summary>
    ///     Gets the script at an index.
    /// </summary>
    /// <param name="index">The zero-based index, in the order the scripts were found.</param>
    /// <returns>The script.</returns>
    /// <exception cref="ArgumentOutOfRangeException">Thrown when <paramref name="index"/> is out of range.</exception>
    public PdfJavaScript this[int index]
    {
        get
        {
            ArgumentOutOfRangeException.ThrowIfNegative(index);
            ArgumentOutOfRangeException.ThrowIfGreaterThanOrEqual(index, _items.Length);
            return _items[index];
        }
    }

    /// <summary>
    ///     Reads the JavaScript inventory of a document.
    /// </summary>
    /// <remarks>
    ///     Not cached: each call reads the document again, so a call after an edit sees the edit (the form is the
    ///     exception: <see cref="PdfDocument.Form"/> is a snapshot read once, so a field added by an edit is seen after
    ///     the document is saved and opened again; the annotations of the pages are read afresh). The cost is bounded by
    ///     <see cref="PdfJavaScriptInventoryOptions.MaxNodes"/>; a caller that must stay responsive passes a token. It is
    ///     polled before the read, for each page, and every 256 nodes. Cancellation throws
    ///     <see cref="OperationCanceledException"/> and returns no partial inventory (never an issue, never swallowed).
    ///     The read never runs a script.
    /// </remarks>
    /// <param name="document">The document; must not be null.</param>
    /// <param name="options">The limits of the read, or null for <see cref="PdfJavaScriptInventoryOptions.Default"/>.</param>
    /// <param name="cancellationToken">The token that cancels the read.</param>
    /// <returns>The inventory; empty for a document that has no JavaScript.</returns>
    /// <exception cref="ArgumentNullException">Thrown when <paramref name="document"/> is null.</exception>
    /// <exception cref="ObjectDisposedException">Thrown when the document has been disposed.</exception>
    /// <exception cref="OperationCanceledException">Thrown when <paramref name="cancellationToken"/> is cancelled.</exception>
    public static PdfJavaScriptInventory Read(PdfDocument document, PdfJavaScriptInventoryOptions? options = null, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(document);
        options ??= PdfJavaScriptInventoryOptions.Default;

        // A token that is already cancelled ends the read before the document is touched
        cancellationToken.ThrowIfCancellationRequested();

        // Refuse a disposed document, then read the places that can hold a script
        var pages = document.Pages;
        return new Walker(document, options, cancellationToken).Run(pages);
    }

    /// <summary>
    ///     Returns an enumerator over the scripts.
    /// </summary>
    /// <returns>The enumerator.</returns>
    public IEnumerator<PdfJavaScript> GetEnumerator() => ((IEnumerable<PdfJavaScript>)_items).GetEnumerator();

    /// <inheritdoc />
    IEnumerator IEnumerable.GetEnumerator() => GetEnumerator();
}
