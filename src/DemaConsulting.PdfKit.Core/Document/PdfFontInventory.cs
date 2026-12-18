using System.Collections;

namespace DemaConsulting.PdfKit;

/// <summary>
///     The fonts a document uses: for each font its name, kind, whether its font program is embedded, whether it is a
///     subset, and the pages that use it, read from the resources of the pages without interpreting any content.
/// </summary>
/// <remarks>
///     <para>
///         Release checks and print vendors need to know whether every font is embedded (consistent rendering on any
///         machine) for documents that make no PDF/A or PDF/UA claim, and without running a full conformance check.
///         <see cref="Read(PdfDocument, PdfFontInventoryOptions, CancellationToken)"/> walks the resources and returns a
///         snapshot: one <see cref="PdfFontInventoryItem"/> for each distinct font, in the order the walk first finds it
///         (page order, then the order of the entries of the resource dictionary), and <see cref="AllEmbedded"/>, the
///         common assertion.
///     </para>
///     <para>
///         <b>What is reached.</b> The walk is static: it reads dictionaries and never interprets a content stream. For
///         each page it follows the page's resources (including inherited ones) to their <c>/Font</c> entries, the
///         <c>/Font</c> entry of each graphics state (<c>/ExtGState</c>) and the form of its soft mask, the resources of
///         each form XObject (recursively, in any nesting; a form that uses itself ends the walk of that branch), of each
///         tiling pattern, and of each Type 3 font, and the appearance streams (<c>/AP</c> <c>/N</c>, <c>/R</c>, and
///         <c>/D</c>, including the state streams of a check box) of each annotation of the page. A font used by a form
///         that two pages share is reported for both pages.
///     </para>
///     <para>
///         <b>What is not reached.</b> A font that a content stream names but that the resources do not list (a defect
///         the content interpreter reports, not the inventory); the default resources and the default appearance of the
///         interactive form (<c>/AcroForm</c> <c>/DR</c> and <c>/DA</c>) for a field that has no appearance stream; and
///         fonts of objects that no page reaches (PDF/A checks every object, so the inventory and
///         <see cref="PdfAChecker"/> can legitimately differ; where a font is page-reachable they agree on whether it is
///         embedded). A font the page resources list but no operator selects is still listed.
///     </para>
///     <para>
///         <b>Embedded.</b> A font is embedded when its descriptor has a font file stream (<c>/FontFile</c>,
///         <c>/FontFile2</c>, or <c>/FontFile3</c>; for a composite font, its descendant CIDFont's descriptor) or when it
///         is a Type 3 font. A standard 14 font without a font file is <b>not</b> embedded, and
///         <see cref="PdfFontInventoryItem.IsStandard14"/> says so separately, so a caller that accepts the standard fonts
///         filters them itself. The stream data is not decoded or validated. The inventory is cheap: it parses font
///         dictionaries only, never font programs, widths, or encodings.
///     </para>
///     <para>
///         <b>Hostile files.</b> The read never throws for malformed data and cannot be made to loop: resource
///         dictionaries are read once however many pages share them, cycles end, and the work is bounded by
///         <see cref="PdfFontInventoryOptions.MaxFonts"/> and <see cref="PdfFontInventoryOptions.MaxNodes"/>. An entry
///         that is not a font dictionary, an unknown subtype, a composite font without a descendant, and a font
///         descriptor that is not a dictionary are reported in <see cref="Issues"/> as
///         <see cref="PdfIssueKind.FontDefect"/> warnings; a spent limit is a <see cref="PdfIssueKind.LimitReached"/>
///         issue with the option's name and sets <see cref="IsTruncated"/>.
///     </para>
///     <para>
///         <b>Created documents.</b> A document built with PdfKit completes its embedded fonts when it is saved. The
///         read completes them first, so an unsaved document that uses a <see cref="PdfEmbeddedFont"/> reports the font
///         as embedded.
///     </para>
///     <para>
///         Thread-safe snapshot of the document when it was read; it does not follow later edits. Each item's
///         <see cref="PdfFontInventoryItem.Dictionary"/> is the document's own object. Instances are created only by the
///         library.
///     </para>
/// </remarks>
/// <example>
///     Assert that every font of a document is embedded, and list the ones that are not with their pages:
///     <code language="csharp">
///     using DemaConsulting.PdfKit;
///
///     using var document = PdfDocument.Open("release.pdf");
///     var fonts = PdfFontInventory.Read(document);
///     if (!fonts.AllEmbedded || fonts.IsTruncated)
///     {
///         foreach (var font in fonts.Where(font => !font.IsEmbedded))
///         {
///             var pages = string.Join(", ", font.PageIndexes.Select(index => index + 1));
///             Console.WriteLine($"{font.Name} is not embedded (pages {pages})");
///         }
///
///         if (fonts.IsTruncated)
///         {
///             Console.WriteLine("The inventory is incomplete.");
///         }
///     }
///     </code>
/// </example>
public sealed partial class PdfFontInventory : IReadOnlyList<PdfFontInventoryItem>
{
    /// <summary>
    ///     The fonts, in the order the walk first found them.
    /// </summary>
    private readonly PdfFontInventoryItem[] _items;

    /// <summary>
    ///     Initializes a new instance of the <see cref="PdfFontInventory"/> class.
    /// </summary>
    /// <param name="items">The fonts; must not be null.</param>
    /// <param name="isTruncated">Whether a limit cut the read short.</param>
    /// <param name="issues">The issues found while reading; must not be null.</param>
    private PdfFontInventory(PdfFontInventoryItem[] items, bool isTruncated, IReadOnlyList<PdfIssue> issues)
    {
        _items = items;
        IsTruncated = isTruncated;
        Issues = issues;
        AllEmbedded = items.All(item => item.IsEmbedded);
    }

    /// <summary>
    ///     Gets the number of fonts listed.
    /// </summary>
    public int Count => _items.Length;

    /// <summary>
    ///     Gets whether every listed font is embedded (see <see cref="PdfFontInventoryItem.IsEmbedded"/>), which is true
    ///     for a document that uses no font.
    /// </summary>
    /// <remarks>
    ///     A standard 14 font without a font file makes it false; a Type 3 font does not. It only speaks for the fonts
    ///     listed, so when <see cref="IsTruncated"/> is true (a font beyond a limit was not listed) a caller that must be
    ///     sure checks <c>AllEmbedded &amp;&amp; !IsTruncated</c>.
    /// </remarks>
    public bool AllEmbedded { get; }

    /// <summary>
    ///     Gets whether a limit cut the read short, so that the list or the page indexes are incomplete. Whenever it is
    ///     set, <see cref="Issues"/> has an issue of kind <see cref="PdfIssueKind.LimitReached"/> that says which limit.
    /// </summary>
    public bool IsTruncated { get; }

    /// <summary>
    ///     Gets the issues found while reading, in the order found: those of kind
    ///     <see cref="PdfIssueKind.FontDefect"/>, and <see cref="PdfIssueKind.LimitReached"/> with
    ///     <see cref="PdfIssue.LimitName"/> <c>MaxFonts</c> or <c>MaxNodes</c>; empty when there are none.
    /// </summary>
    /// <remarks>
    ///     The list is a snapshot taken by
    ///     <see cref="Read(PdfDocument, PdfFontInventoryOptions, CancellationToken)"/>; it never changes afterwards. Each
    ///     distinct message is reported once. At most 100 defects are kept, followed by one issue that says so; issues
    ///     that report a limit are always kept.
    /// </remarks>
    public IReadOnlyList<PdfIssue> Issues { get; }

    /// <summary>
    ///     Gets the font at an index.
    /// </summary>
    /// <param name="index">The zero-based index, in the order the fonts were first found.</param>
    /// <returns>The font.</returns>
    /// <exception cref="ArgumentOutOfRangeException">Thrown when <paramref name="index"/> is out of range.</exception>
    public PdfFontInventoryItem this[int index]
    {
        get
        {
            ArgumentOutOfRangeException.ThrowIfNegative(index);
            ArgumentOutOfRangeException.ThrowIfGreaterThanOrEqual(index, _items.Length);
            return _items[index];
        }
    }

    /// <summary>
    ///     Reads the font inventory of a document.
    /// </summary>
    /// <remarks>
    ///     <para>
    ///         Not cached: each call walks the resources again, so a call after an edit sees the edit. The cost is
    ///         bounded by <see cref="PdfFontInventoryOptions.MaxNodes"/>; a caller that must stay responsive passes a
    ///         token. It is polled before the walk, for each page, and every 256 nodes. Cancellation throws
    ///         <see cref="OperationCanceledException"/> and returns no partial inventory (never an issue, never
    ///         swallowed).
    ///     </para>
    ///     <para>
    ///         Side effect: for a document created or modified with PdfKit the embedded fonts it uses are completed (as
    ///         before a save), which is idempotent and changes no object identity.
    ///     </para>
    /// </remarks>
    /// <param name="document">The document; must not be null.</param>
    /// <param name="options">The limits of the read, or null for <see cref="PdfFontInventoryOptions.Default"/>.</param>
    /// <param name="cancellationToken">The token that cancels the read.</param>
    /// <returns>The inventory; empty, with <see cref="AllEmbedded"/> true, for a document that uses no font.</returns>
    /// <exception cref="ArgumentNullException">Thrown when <paramref name="document"/> is null.</exception>
    /// <exception cref="ObjectDisposedException">Thrown when the document has been disposed.</exception>
    /// <exception cref="OperationCanceledException">Thrown when <paramref name="cancellationToken"/> is cancelled.</exception>
    public static PdfFontInventory Read(PdfDocument document, PdfFontInventoryOptions? options = null, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(document);
        options ??= PdfFontInventoryOptions.Default;

        // A token that is already cancelled ends the read before the document is touched
        cancellationToken.ThrowIfCancellationRequested();

        // Refuse a disposed document, then make the fonts of a created document complete so that they are seen as embedded
        var pages = document.Pages;
        document.CompleteEmbeddedFonts();

        // Walk the pages and keep the snapshot
        return new Walker(document, options, cancellationToken).Run(pages);
    }

    /// <summary>
    ///     Returns an enumerator over the fonts.
    /// </summary>
    /// <returns>The enumerator.</returns>
    public IEnumerator<PdfFontInventoryItem> GetEnumerator() => ((IEnumerable<PdfFontInventoryItem>)_items).GetEnumerator();

    /// <inheritdoc />
    IEnumerator IEnumerable.GetEnumerator() => GetEnumerator();
}
