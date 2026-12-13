using System.Diagnostics.CodeAnalysis;
using System.Runtime.InteropServices;
using DemaConsulting.PdfKit.Content;
using DemaConsulting.PdfKit.Objects;

namespace DemaConsulting.PdfKit;

/// <summary>
///     One page of a document: its dictionary, effective geometry, resources, and content.
/// </summary>
/// <remarks>
///     <para>
///         Pages are created by <see cref="PdfDocument.Pages"/>, which walks the page tree once. The geometry and
///         resources are the effective values: a page that does not define <c>/MediaBox</c>, <c>/CropBox</c>,
///         <c>/Rotate</c>, or <c>/Resources</c> inherits it from the nearest ancestor that does (ISO 32000-2
///         §7.7.3.4). Those values are captured when the page list is built and remain readable after the
///         document is disposed.
///     </para>
///     <para>
///         The content streams are loaded from the document when requested, so <see cref="GetContentStreams()"/>,
///         <see cref="GetContentData()"/>, and <see cref="GetContentOperations()"/> throw
///         <see cref="ObjectDisposedException"/> once the document is disposed. Like the document, a page is not
///         thread-safe; the dictionaries it returns are the document's own mutable objects.
///     </para>
///     <para>
///         <strong>Editing.</strong> Setting <see cref="MediaBox"/>, <see cref="CropBox"/>, or <see cref="Rotation"/>
///         writes the page's own entry, which overrides any inherited value, and updates the effective values of
///         this instance. <see cref="SetContent(ReadOnlySpan{byte})"/> and <see cref="AppendContent"/> add new
///         content streams to the document; <see cref="GetContentOperations()"/> and
///         <see cref="SetContent(IEnumerable{PdfContentOperation})"/> load the existing content as an editable list
///         of operations and store the edited list; and <see cref="BeginContent"/> builds content with a checked
///         <see cref="PdfContentBuilder"/>
///         that registers its resources in the page. A page from a structural edit of the document (inserting,
///         removing, moving, or importing pages) is out of date: its <see cref="Index"/> and inherited values
///         describe the old page tree, so read <see cref="PdfDocument.Pages"/> again after such an edit.
///     </para>
/// </remarks>
/// <example>
///     Edit a page's content as a list of operations: remove every text object, store the result, and save:
///     <code language="csharp">
///     using DemaConsulting.PdfKit;
///
///     using var document = PdfDocument.Open("scan.pdf");
///     var page = document.Pages[0];
///
///     // A new, editable list of the operations of all the page's content streams, in content order
///     var operations = page.GetContentOperations(out var issues);
///     foreach (var issue in issues)
///     {
///         Console.WriteLine($"The parser skipped or repaired something: {issue.Message}");
///     }
///
///     // Keep everything outside the text objects (BT ... ET)
///     var kept = new List&lt;PdfContentOperation&gt;();
///     var inTextObject = false;
///     foreach (var operation in operations)
///     {
///         switch (operation.Operator)
///         {
///             case "BT":
///                 inTextObject = true;
///                 break;
///             case "ET":
///                 inTextObject = false;
///                 break;
///             default:
///                 if (!inTextObject)
///                 {
///                     kept.Add(operation);
///                 }
///
///                 break;
///         }
///     }
///
///     // Nothing changes until the list is stored; SetContent replaces the page's content streams. Text drawn by the form
///     // XObjects the page uses is not in this list
///     page.SetContent(kept);
///     document.Save("no-text.pdf");
///     Console.WriteLine($"Removed {operations.Count - kept.Count} operations");
///     </code>
/// </example>
public sealed partial class PdfPage
{
    /// <summary>
    ///     The limit on the joined content returned by <see cref="GetContentData()"/>: 64 MiB, the same as
    ///     <see cref="PdfInterpreterOptions.MaxContentBytes"/> by default (see <see cref="PdfStream.DefaultMaxDecodedBytes"/>).
    /// </summary>
    internal const long MaxContentBytes = PdfStream.DefaultMaxDecodedBytes;

    /// <summary>
    ///     The resolver that loads the page's content streams: the document that owns the page.
    /// </summary>
    private readonly IPdfObjectResolver _resolver;

    /// <summary>
    ///     The crop box in effect before it is limited to the media box: the page's own or the inherited value, or
    ///     <see langword="null"/> when the page has none.
    /// </summary>
    private PdfRectangle? _declaredCropBox;

    /// <summary>
    ///     The effective media box.
    /// </summary>
    private PdfRectangle _mediaBox;

    /// <summary>
    ///     The effective crop box, limited to the media box.
    /// </summary>
    private PdfRectangle _cropBox;

    /// <summary>
    ///     The effective rotation.
    /// </summary>
    private int _rotation;

    /// <summary>
    ///     Initializes a new instance of the <see cref="PdfPage"/> class.
    /// </summary>
    /// <param name="resolver">The resolver that loads objects from the owning document; must not be null.</param>
    /// <param name="index">The zero-based position of the page in the document.</param>
    /// <param name="objectId">The identifier of the page object, or <see langword="null"/> when it is direct.</param>
    /// <param name="dictionary">The page dictionary; must not be null.</param>
    /// <param name="mediaBox">The effective media box.</param>
    /// <param name="cropBox">The effective crop box, already limited to the media box.</param>
    /// <param name="rotation">The effective rotation: 0, 90, 180, or 270.</param>
    /// <param name="resources">The effective resource dictionary; must not be null.</param>
    /// <param name="ancestors">
    ///     The <c>/Pages</c> nodes from the root to the page's parent; <see langword="null"/> or empty when unknown.
    /// </param>
    /// <param name="declaredCropBox">
    ///     The effective crop box before it was limited to the media box, or <see langword="null"/> when the page has
    ///     none.
    /// </param>
    /// <exception cref="ArgumentNullException">Thrown when a required reference argument is null.</exception>
    [SuppressMessage("Major Code Smell", "S107:Methods should not have too many parameters",
        Justification = "An internal constructor that takes the independent attributes of a page the page tree reads; grouping them would only add a type that tests and the walk build in the same way.")]
    internal PdfPage(
        IPdfObjectResolver resolver,
        int index,
        PdfObjectId? objectId,
        PdfDictionary dictionary,
        PdfRectangle mediaBox,
        PdfRectangle cropBox,
        int rotation,
        PdfDictionary resources,
        IReadOnlyList<PageTreeNode>? ancestors = null,
        PdfRectangle? declaredCropBox = null)
    {
        ArgumentNullException.ThrowIfNull(resolver);
        ArgumentNullException.ThrowIfNull(dictionary);
        ArgumentNullException.ThrowIfNull(resources);
        _resolver = resolver;
        Index = index;
        ObjectId = objectId;
        Dictionary = dictionary;
        _mediaBox = mediaBox;
        _cropBox = cropBox;
        _rotation = rotation;
        _declaredCropBox = declaredCropBox;
        Resources = resources;
        Ancestors = ancestors ?? [];
        UserUnit = ReadUserUnit(dictionary, resolver);
    }

    /// <summary>
    ///     Gets the size of one default user space unit as a multiple of 1/72 inch: the page's <c>/UserUnit</c>, or 1.0
    ///     when the page has none or its value is not a positive finite number.
    /// </summary>
    /// <remarks>
    ///     <para>
    ///         ISO 32000-2 §14.11.2 defines <c>/UserUnit</c> (PDF 1.6) as a property of the page dictionary only: it
    ///         is not inherited from the page tree. Only the physical size of the page changes; coordinates in content
    ///         streams, the media box, and <see cref="DisplayTransform"/> stay in default user space units, so the
    ///         physical size of the displayed page is <see cref="DisplayWidth"/> × <see cref="UserUnit"/> × 1/72 inch
    ///         wide (and likewise <see cref="DisplayHeight"/> high). Use
    ///         <see cref="GetDisplayTransform(bool)"/> with <see langword="true"/> to get a transformation whose
    ///         display units are the scaled units.
    ///     </para>
    ///     <para>
    ///         The value is read when the page list is built, like the other effective values, and remains readable
    ///         after the document is disposed.
    ///     </para>
    /// </remarks>
    public double UserUnit { get; }

    /// <summary>
    ///     Reads the <c>/UserUnit</c> of a page dictionary.
    /// </summary>
    /// <param name="dictionary">The page dictionary.</param>
    /// <param name="resolver">The resolver that follows a reference value.</param>
    /// <returns>The value when it is a positive finite number; otherwise 1.0.</returns>
    private static double ReadUserUnit(PdfDictionary dictionary, IPdfObjectResolver resolver)
    {
        try
        {
            if (resolver.Resolve(dictionary.Get("UserUnit")) is PdfNumber number)
            {
                var value = number.ToDouble();
                return double.IsFinite(value) && value > 0 ? value : 1.0;
            }

            return 1.0;
        }
        catch (Exception exception) when (exception is PdfException or ObjectDisposedException)
        {
            // A /UserUnit that cannot be loaded is as good as none
            return 1.0;
        }
    }

    /// <summary>
    ///     Gets the zero-based position of the page in the document.
    /// </summary>
    public int Index { get; }

    /// <summary>
    ///     Gets the page's label, as a viewer shows it: for example <c>iv</c>, <c>A-12</c>, or <c>7</c>.
    /// </summary>
    /// <remarks>
    ///     <para>
    ///         The label is looked up in the document's page labels (<see cref="PdfDocument.GetPageLabel(int)"/>) each
    ///         time the property is read, so it is the decimal one-based page number, <c>Index + 1</c>, for a document
    ///         without page labels, for a page that does not belong to a document, and for a page that is no longer in
    ///         its document (after pages were removed). Never null.
    ///     </para>
    ///     <para>
    ///         Unlike the geometry of the page, the label needs the document, so reading it after the document is
    ///         disposed throws.
    ///     </para>
    /// </remarks>
    /// <exception cref="ObjectDisposedException">Thrown when the page's document has been disposed.</exception>
    /// <exception cref="PdfFormatException">Thrown when the document's page tree cannot be read.</exception>
    public string Label
    {
        get
        {
            if (Document is not { } document)
            {
                return PdfPageLabels.DefaultLabel(Index);
            }

            try
            {
                return document.GetPageLabel(Index);
            }
            catch (ArgumentOutOfRangeException)
            {
                // A page that has left the document has the default label
                return PdfPageLabels.DefaultLabel(Index);
            }
        }
    }

    /// <summary>
    ///     Gets the identifier of the page object, or <see langword="null"/> when the page dictionary is written
    ///     directly inside its parent's <c>/Kids</c> array.
    /// </summary>
    public PdfObjectId? ObjectId { get; }

    /// <summary>
    ///     Gets the page dictionary as stored in the document, without inherited entries.
    /// </summary>
    public PdfDictionary Dictionary { get; }

    /// <summary>
    ///     Gets or sets the effective media box: the boundaries of the physical medium.
    /// </summary>
    /// <remarks>
    ///     <para>
    ///         <strong>Which size?</strong> The media box is the physical page size. A viewer shows only the crop box
    ///         (<see cref="CropBox"/>), turned by <see cref="Rotation"/>; for the size as displayed use
    ///         <see cref="DisplayWidth"/> and <see cref="DisplayHeight"/>.
    ///     </para>
    ///     <para>
    ///         When no node of the page's ancestry defines a valid <c>/MediaBox</c>, which ISO 32000-2 requires, the
    ///         US Letter size of 612 by 792 points is used, as other readers do. Setting the value writes the page's
    ///         own <c>/MediaBox</c> (whole coordinates as integers) and recomputes <see cref="CropBox"/>, which is
    ///         limited to the new media box.
    ///     </para>
    /// </remarks>
    public PdfRectangle MediaBox
    {
        get => _mediaBox;
        set
        {
            Dictionary[PdfName.MediaBox] = value.ToPdfArray();
            _mediaBox = value;
            _cropBox = _declaredCropBox?.Intersect(value) ?? value;
        }
    }

    /// <summary>
    ///     Gets or sets the effective crop box: the region to which the page contents are clipped when displayed.
    /// </summary>
    /// <remarks>
    ///     The crop box defaults to the media box and is limited to its overlap with the media box (ISO 32000-2
    ///     §14.11.2); a crop box that does not overlap the media box is ignored. Setting the value writes the page's
    ///     own <c>/CropBox</c> as given; the property then reports it limited to the media box in the same way.
    /// </remarks>
    public PdfRectangle CropBox
    {
        get => _cropBox;
        set
        {
            Dictionary[PdfName.CropBox] = value.ToPdfArray();
            _declaredCropBox = value;
            _cropBox = value.Intersect(_mediaBox) ?? _mediaBox;
        }
    }

    /// <summary>
    ///     Gets or sets the effective clockwise rotation of the page when displayed, in degrees: 0, 90, 180, or 270.
    /// </summary>
    /// <remarks>
    ///     <c>/Rotate</c> must be a multiple of 90; the value is normalized into the range 0 to 270, so -90
    ///     becomes 270 and 450 becomes 90. A value that is not a multiple of 90 is ignored and read as 0. Setting the
    ///     value writes the page's own <c>/Rotate</c>, normalized the same way.
    /// </remarks>
    /// <exception cref="ArgumentOutOfRangeException">Thrown on set when the value is not a multiple of 90.</exception>
    public int Rotation
    {
        get => _rotation;
        set
        {
            if (value % 90 != 0)
            {
                throw new ArgumentOutOfRangeException(nameof(value), value, "The rotation must be a multiple of 90 degrees.");
            }

            var normalized = ((value % 360) + 360) % 360;
            Dictionary[PdfName.Rotate] = new PdfInteger(normalized);
            _rotation = normalized;
        }
    }

    /// <summary>
    ///     Gets the effective resource dictionary (fonts, images, and other named resources of the content).
    /// </summary>
    /// <remarks>
    ///     A page without resources in its ancestry gets a new empty dictionary, which is not part of the document
    ///     until content built with <see cref="BeginContent"/> registers a resource. Registering a resource first
    ///     gives the page a direct dictionary of its own: an inherited or indirect dictionary, which other pages may
    ///     share, is copied (with its category subdictionaries) into the page's own <c>/Resources</c>, so other
    ///     pages are not changed, and this property then returns the page's own dictionary.
    /// </remarks>
    public PdfDictionary Resources { get; private set; }

    /// <summary>
    ///     Gets the <c>/Pages</c> nodes from the root of the page tree to the page's parent, as found when the page
    ///     list was built; empty when unknown.
    /// </summary>
    internal IReadOnlyList<PageTreeNode> Ancestors { get; }

    /// <summary>
    ///     Gets or sets the change tracker of the owning document, through which content methods add new objects;
    ///     <see langword="null"/> for a page that does not belong to a document.
    /// </summary>
    internal ChangeTracker? Tracker { get; set; }

    /// <summary>
    ///     Gets or sets the resource cache of the owning document, through which content builders share fonts,
    ///     images, and graphics states across pages; <see langword="null"/> for a page that does not belong to a
    ///     document.
    /// </summary>
    internal DocumentResourceCache? ResourceCache { get; set; }

    /// <summary>
    ///     Gets or sets the document that owns the page, through which annotations resolve destinations to page
    ///     indexes and named destinations; <see langword="null"/> for a page that does not belong to a document.
    /// </summary>
    internal PdfDocument? Document { get; set; }

    /// <summary>
    ///     Gets the resolver that loads the page's objects: the document that owns the page.
    /// </summary>
    /// <remarks>
    ///     Content interpretation follows the references of the page's resources (fonts, XObjects, graphics states)
    ///     through it.
    /// </remarks>
    internal IPdfObjectResolver Resolver => _resolver;

    /// <summary>
    ///     Gets the transformation from page space to display space: the space of the page as a viewer shows it, after
    ///     the crop box and <c>/Rotate</c> are applied, with the origin at the top-left corner of the visible page, x to
    ///     the right, and y downward.
    /// </summary>
    /// <remarks>
    ///     <para>
    ///         Page space is the page's default user space (y upward), in which content interpretation reports glyphs,
    ///         paths, and images. With the crop box <c>(llx, lly, urx, ury)</c> and PDF's row-vector convention
    ///         <c>[x y 1] × [a b c d e f]</c>, the matrix is:
    ///     </para>
    ///     <list type="table">
    ///         <listheader>
    ///             <term><c>/Rotate</c></term>
    ///             <description>Display point (X, Y) and matrix</description>
    ///         </listheader>
    ///         <item>
    ///             <term>0</term>
    ///             <description>(x − llx, ury − y), <c>[1 0 0 −1 −llx ury]</c></description>
    ///         </item>
    ///         <item>
    ///             <term>90</term>
    ///             <description>(y − lly, x − llx), <c>[0 1 1 0 −lly −llx]</c></description>
    ///         </item>
    ///         <item>
    ///             <term>180</term>
    ///             <description>(urx − x, y − lly), <c>[−1 0 0 1 urx −lly]</c></description>
    ///         </item>
    ///         <item>
    ///             <term>270</term>
    ///             <description>(ury − y, urx − x), <c>[0 −1 −1 0 ury urx]</c></description>
    ///         </item>
    ///     </list>
    ///     <para>
    ///         The visible page then spans 0 to <see cref="DisplayWidth"/> and 0 to <see cref="DisplayHeight"/>;
    ///         content outside the crop box has coordinates outside that range. Units are default user space units
    ///         (1/72 inch, before <c>/UserUnit</c>): this transformation does not apply <see cref="UserUnit"/>, because
    ///         scaling the display is a rendering policy; <see cref="GetDisplayTransform(bool)"/> returns the scaled
    ///         variant. The value is computed from the current <see cref="CropBox"/> and
    ///         <see cref="Rotation"/>, so it follows edits of either.
    ///     </para>
    /// </remarks>
    public PdfMatrix DisplayTransform
    {
        get
        {
            var box = _cropBox;
            return _rotation switch
            {
                90 => new PdfMatrix(0, 1, 1, 0, -box.Bottom, -box.Left),
                180 => new PdfMatrix(-1, 0, 0, 1, box.Right, -box.Bottom),
                270 => new PdfMatrix(0, -1, -1, 0, box.Top, box.Right),
                _ => new PdfMatrix(1, 0, 0, -1, -box.Left, box.Top),
            };
        }
    }

    /// <summary>
    ///     Gets the transformation from page space to display space, optionally scaled by <see cref="UserUnit"/>.
    /// </summary>
    /// <remarks>
    ///     With <paramref name="applyUserUnit"/> <see langword="false"/> this is <see cref="DisplayTransform"/>. With
    ///     <see langword="true"/> every display coordinate is multiplied by <see cref="UserUnit"/>, so the display
    ///     units are 1/72 inch again and the visible page spans 0 to <see cref="DisplayWidth"/> × <see cref="UserUnit"/>
    ///     and 0 to <see cref="DisplayHeight"/> × <see cref="UserUnit"/>. For a page without <c>/UserUnit</c> both
    ///     variants are equal.
    /// </remarks>
    /// <param name="applyUserUnit"><see langword="true"/> to scale the display by <see cref="UserUnit"/>.</param>
    /// <returns>The transformation from page space to display space (origin top-left, y downward).</returns>
    public PdfMatrix GetDisplayTransform(bool applyUserUnit)
    {
        var transform = DisplayTransform;
        return applyUserUnit ? transform.Multiply(PdfMatrix.Scaling(UserUnit, UserUnit)) : transform;
    }

    /// <summary>
    ///     Gets the width of the page as displayed: the crop box width, or its height when the page is rotated by 90 or
    ///     270 degrees.
    /// </summary>
    public double DisplayWidth => _rotation is 90 or 270 ? _cropBox.Height : _cropBox.Width;

    /// <summary>
    ///     Gets the height of the page as displayed: the crop box height, or its width when the page is rotated by 90
    ///     or 270 degrees.
    /// </summary>
    public double DisplayHeight => _rotation is 90 or 270 ? _cropBox.Width : _cropBox.Height;

    /// <summary>
    ///     Maps a point from page space to display space with <see cref="DisplayTransform"/>.
    /// </summary>
    /// <param name="x">The x coordinate in page space.</param>
    /// <param name="y">The y coordinate in page space.</param>
    /// <returns>The point in display space (origin top-left, y downward).</returns>
    public (double X, double Y) ToDisplay(double x, double y) => DisplayTransform.Transform(x, y);

    /// <summary>
    ///     Maps a page-space rectangle to display space with <see cref="DisplayTransform"/>.
    /// </summary>
    /// <remarks>
    ///     The display transformation only swaps and mirrors axes, so the result is the exact image of the rectangle.
    /// </remarks>
    /// <param name="rectangle">The rectangle in page space.</param>
    /// <returns>The rectangle in display space.</returns>
    /// <exception cref="ArgumentOutOfRangeException">Thrown when a transformed coordinate is not finite.</exception>
    public PdfDisplayRectangle ToDisplay(PdfRectangle rectangle) =>
        ToDisplay(PdfQuadrilateral.FromRectangle(rectangle, PdfMatrix.Identity));

    /// <summary>
    ///     Maps a page-space quadrilateral, such as a rotated glyph box or a placed image's outline, to display space
    ///     and returns its axis-aligned bounds there.
    /// </summary>
    /// <param name="quadrilateral">The quadrilateral in page space.</param>
    /// <returns>The smallest display rectangle that contains the transformed corners.</returns>
    /// <exception cref="ArgumentOutOfRangeException">Thrown when a transformed coordinate is not finite.</exception>
    public PdfDisplayRectangle ToDisplay(PdfQuadrilateral quadrilateral) =>
        PdfDisplayRectangle.TryCreate(DisplayTransform, quadrilateral, out var rectangle)
            ? rectangle
            : throw new ArgumentOutOfRangeException(nameof(quadrilateral), "The quadrilateral in display space has a coordinate that is not finite.");

    /// <summary>
    ///     Gets the page's content streams in order.
    /// </summary>
    /// <remarks>
    ///     <c>/Contents</c> may be a single stream or an array of streams (ISO 32000-2 §7.7.3.3), written directly
    ///     or through references. A page without <c>/Contents</c> is blank and has no streams; entries that are not
    ///     streams are skipped silently (use <see cref="GetContentStreams(out IReadOnlyList{PdfExtractionIssue})"/>
    ///     to learn about them). Each call builds a new list.
    /// </remarks>
    /// <returns>The content streams; empty for a blank page.</returns>
    /// <exception cref="ObjectDisposedException">Thrown when the document has been disposed.</exception>
    /// <exception cref="PdfFormatException">Thrown when loading a content stream fails.</exception>
    public IReadOnlyList<PdfStream> GetContentStreams() => ReadContentParts(null, tolerateLoadFailures: false).AsReadOnly();

    /// <summary>
    ///     Gets the page's content streams in order, and reports the <c>/Contents</c> entries that are not usable
    ///     streams.
    /// </summary>
    /// <remarks>
    ///     <para>
    ///         The streams are those of <see cref="GetContentStreams()"/>. Every entry that is skipped is reported as a
    ///         <see cref="PdfExtractionIssueKind.InvalidPageContents"/> issue instead of silently: a reference to a
    ///         missing object (a dangling reference), a value that is not a stream, or an object that cannot be loaded.
    ///         A page without <c>/Contents</c>, or with an explicit null, is blank and has no issue. The issues have the
    ///         page's <see cref="PdfExtractionIssue.PageIndex"/>, the reference's
    ///         <see cref="PdfExtractionIssue.ObjectId"/> when the entry is a reference, and the context key
    ///         <c>entry</c> with the zero-based position of the entry in the <c>/Contents</c> array (0 when
    ///         <c>/Contents</c> is a single value). A content stream that exists but cannot be decoded is not reported
    ///         here: decoding happens when the content is read.
    ///     </para>
    ///     <para>
    ///         Unlike <see cref="GetContentStreams()"/>, this method does not throw for an entry that cannot be loaded;
    ///         the entry is reported and skipped.
    ///     </para>
    /// </remarks>
    /// <param name="issues">Receives the issues in entry order; empty when every entry is a stream.</param>
    /// <returns>The content streams that could be read; empty for a blank page.</returns>
    /// <exception cref="ObjectDisposedException">Thrown when the document has been disposed.</exception>
    public IReadOnlyList<PdfStream> GetContentStreams(out IReadOnlyList<PdfExtractionIssue> issues)
    {
        var found = new List<PdfExtractionIssue>();
        var streams = ReadContentParts(found, tolerateLoadFailures: true);
        issues = found.AsReadOnly();
        return streams.AsReadOnly();
    }

    /// <summary>
    ///     Reads the content streams named by <c>/Contents</c>, optionally recording the entries that are not
    ///     streams.
    /// </summary>
    /// <param name="problems">
    ///     The list that receives an <see cref="PdfExtractionIssueKind.InvalidPageContents"/> issue for each entry
    ///     that is skipped, or <see langword="null"/> to skip non-stream entries silently.
    /// </param>
    /// <param name="tolerateLoadFailures">
    ///     <see langword="true"/> to report an entry that cannot be loaded (requires <paramref name="problems"/>) and
    ///     go on; <see langword="false"/> to let the <see cref="PdfException"/> propagate.
    /// </param>
    /// <returns>The streams in order.</returns>
    /// <exception cref="ObjectDisposedException">Thrown when the document has been disposed.</exception>
    /// <exception cref="PdfFormatException">
    ///     Thrown when an entry cannot be loaded and failures are not tolerated.
    /// </exception>
    internal List<PdfStream> ReadContentParts(List<PdfExtractionIssue>? problems, bool tolerateLoadFailures)
    {
        // Resolve /Contents, which may be a stream, an array, or a reference to either
        var streams = new List<PdfStream>();
        var entry = Dictionary.Get(PdfName.Contents);
        PdfObject contents;
        try
        {
            contents = _resolver.Resolve(entry);
        }
        catch (PdfException exception) when (problems is not null && tolerateLoadFailures)
        {
            problems.Add(CreateContentsIssue(entry, 0, $"cannot be loaded ({exception.Message}) and is skipped"));
            return streams;
        }

        switch (contents)
        {
            case PdfStream stream:
                streams.Add(stream);
                break;

            case PdfArray array:
                for (var index = 0; index < array.Count; index++)
                {
                    ReadContentEntry(array[index], index, streams, problems, tolerateLoadFailures);
                }

                break;

            case PdfNull:
                // A missing /Contents or an explicit null is a blank page; a reference to nothing is a dangling one
                if (entry is PdfReference)
                {
                    problems?.Add(CreateContentsIssue(entry, 0, "refers to a missing object and is skipped"));
                }

                break;

            default:
                problems?.Add(CreateContentsIssue(entry, 0, $"is not a stream (it is {Describe(contents)}) and is skipped"));
                break;
        }

        return streams;
    }

    /// <summary>
    ///     Reads one entry of a <c>/Contents</c> array.
    /// </summary>
    /// <param name="entry">The entry as written in the array.</param>
    /// <param name="index">The position of the entry in the array.</param>
    /// <param name="streams">Receives the stream when the entry is one.</param>
    /// <param name="problems">The list that receives an issue when the entry is skipped, or <see langword="null"/>.</param>
    /// <param name="tolerateLoadFailures">Whether an entry that cannot be loaded is reported instead of thrown.</param>
    /// <exception cref="PdfFormatException">Thrown when the entry cannot be loaded and failures are not tolerated.</exception>
    private void ReadContentEntry(
        PdfObject entry,
        int index,
        List<PdfStream> streams,
        List<PdfExtractionIssue>? problems,
        bool tolerateLoadFailures)
    {
        PdfObject value;
        try
        {
            value = _resolver.Resolve(entry);
        }
        catch (PdfException exception) when (problems is not null && tolerateLoadFailures)
        {
            problems.Add(CreateContentsIssue(entry, index, $"cannot be loaded ({exception.Message}) and is skipped"));
            return;
        }

        switch (value)
        {
            case PdfStream stream:
                streams.Add(stream);
                break;

            case PdfNull when entry is PdfReference:
                problems?.Add(CreateContentsIssue(entry, index, "refers to a missing object and is skipped"));
                break;

            default:
                problems?.Add(CreateContentsIssue(entry, index, $"is not a stream (it is {Describe(value)}) and is skipped"));
                break;
        }
    }

    /// <summary>
    ///     Creates the issue for a <c>/Contents</c> entry that is skipped.
    /// </summary>
    /// <param name="entry">The entry as written, or <see langword="null"/>.</param>
    /// <param name="index">The position of the entry.</param>
    /// <param name="reason">What is wrong with it, as a predicate: <c>is not a stream and is skipped</c>.</param>
    /// <returns>An <see cref="PdfExtractionIssueKind.InvalidPageContents"/> warning.</returns>
    private PdfExtractionIssue CreateContentsIssue(PdfObject? entry, int index, string reason)
    {
        var id = (entry as PdfReference)?.Id;
        var subject = id is { } value ? $"The /Contents entry {index} (object {value})" : $"The /Contents entry {index}";
        return new PdfExtractionIssue(PdfExtractionIssueKind.InvalidPageContents, PdfExtractionIssueSeverity.Warning, $"{subject} {reason}.")
        {
            PageIndex = Index,
            ObjectId = id,
            Context = ExtractionIssueMapper.CreateContext("entry", index.ToString(System.Globalization.CultureInfo.InvariantCulture)),
        };
    }

    /// <summary>
    ///     Describes the type of an object for a message.
    /// </summary>
    /// <param name="value">The object.</param>
    /// <returns>A phrase such as <c>a dictionary</c>.</returns>
    private static string Describe(PdfObject value) => value switch
    {
        PdfNull => "null",
        PdfDictionary => "a dictionary",
        PdfArray => "an array",
        PdfName => "a name",
        PdfString => "a string",
        PdfNumber => "a number",
        _ => "another kind of object",
    };

    /// <summary>
    ///     Gets the page's decoded content: all content streams decoded and joined in order.
    /// </summary>
    /// <remarks>
    ///     <para>
    ///         ISO 32000-2 §7.8.2 treats the streams of a <c>/Contents</c> array as one stream that may be divided
    ///         at any token boundary, so a line feed is placed between consecutive parts to keep their tokens
    ///         apart. Each stream is decoded through all of its filters; damaged compressed data yields the data
    ///         decoded before the damage. Every call decodes afresh and returns a new array.
    ///     </para>
    ///     <para>
    ///         The joined content is limited to 64 MiB (it was 512 MiB in 0.1.0-beta.2), the default of
    ///         <see cref="PdfInterpreterOptions.MaxContentBytes"/>; use <see cref="GetContentData(long)"/> to choose
    ///         another limit. The parts are
    ///         decoded one at a time, each with only the room the earlier parts left, so a page that names one
    ///         decompression bomb many times is reported as soon as the limit is reached instead of exhausting
    ///         memory.
    ///     </para>
    /// </remarks>
    /// <returns>The decoded content; empty for a blank page.</returns>
    /// <exception cref="ObjectDisposedException">Thrown when the document has been disposed.</exception>
    /// <exception cref="PdfFormatException">
    ///     Thrown when a content stream cannot be loaded or its filters or data are malformed, or the joined
    ///     content would exceed 64 MiB.
    /// </exception>
    /// <exception cref="PdfUnsupportedFeatureException">Thrown when a content stream uses an unknown or image filter.</exception>
    public byte[] GetContentData() => GetContentData(MaxContentBytes);

    /// <summary>
    ///     Gets the page's decoded content, with a given limit on the joined size.
    /// </summary>
    /// <remarks>
    ///     <para>
    ///         As <see cref="GetContentData()"/>, which uses a limit of 64 MiB, the default of
    ///         <see cref="PdfInterpreterOptions.MaxContentBytes"/>. The limit applies to the joined content with its
    ///         separators and is enforced while decoding: the parts are decoded one at a time, each with only the
    ///         room the earlier parts left, and a filter stops as soon as its output would exceed that room, so a
    ///         decompression bomb costs at most about <paramref name="maxBytes"/> of memory however far it would
    ///         inflate. Exceeding the limit throws <see cref="PdfFormatException"/> and returns no partial content
    ///         (the interpreter instead skips the stream and reports an
    ///         <see cref="PdfContentIssueKind.UnreadableContent"/> issue).
    ///     </para>
    /// </remarks>
    /// <param name="maxBytes">
    ///     The largest joined content accepted, separators included; between zero and <see cref="Array.MaxLength"/>.
    /// </param>
    /// <returns>The decoded content; empty for a blank page.</returns>
    /// <exception cref="ArgumentOutOfRangeException">
    ///     Thrown when <paramref name="maxBytes"/> is negative or larger than <see cref="Array.MaxLength"/>.
    /// </exception>
    /// <exception cref="ObjectDisposedException">Thrown when the document has been disposed.</exception>
    /// <exception cref="PdfFormatException">
    ///     Thrown when a content stream cannot be loaded or its filters or data are malformed, or the joined
    ///     content would exceed <paramref name="maxBytes"/>.
    /// </exception>
    /// <exception cref="PdfUnsupportedFeatureException">Thrown when a content stream uses an unknown or image filter.</exception>
    public byte[] GetContentData(long maxBytes)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(maxBytes);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(maxBytes, Array.MaxLength);
        var parts = DecodeContentParts(maxBytes, (stream, room) => stream.DecodeToArray(_resolver, room), out var length, null);

        // A single part is an array this call owns (unfiltered data was copied), so it needs no second copy
        if (parts.Count == 1 &&
            MemoryMarshal.TryGetArray(parts[0], out var segment) &&
            segment.Array is { } single &&
            segment.Offset == 0 &&
            segment.Count == single.Length)
        {
            return single;
        }

        return JoinContent(parts, length);
    }

    /// <summary>
    ///     Gets the page's decoded content, charging the output of every filter, and the length of unfiltered
    ///     parts, to a decoding budget.
    /// </summary>
    /// <remarks>
    ///     Content held in one stream is returned as decoded, without the copy that joining needs.
    /// </remarks>
    /// <param name="budget">The budget; its limit also limits the joined size.</param>
    /// <param name="problems">
    ///     The list that receives an <see cref="PdfExtractionIssueKind.InvalidPageContents"/> issue for each
    ///     <c>/Contents</c> entry that is a dangling reference or not a stream (an entry that cannot be loaded still
    ///     throws), or <see langword="null"/> to skip such entries silently.
    /// </param>
    /// <returns>The decoded content; empty for a blank page.</returns>
    /// <exception cref="ObjectDisposedException">Thrown when the document has been disposed.</exception>
    /// <exception cref="PdfFormatException">
    ///     Thrown when a content stream cannot be loaded or its filters or data are malformed, or the content
    ///     exceeds what the budget has left.
    /// </exception>
    /// <exception cref="PdfUnsupportedFeatureException">Thrown when a content stream uses an unknown or image filter.</exception>
    internal ReadOnlyMemory<byte> GetContentData(Filters.FilterPipeline.DecodeBudget budget, List<PdfExtractionIssue>? problems = null)
    {
        var parts = DecodeContentParts(Math.Min(budget.Limit, Array.MaxLength), (stream, _) => stream.DecodeCompletely(_resolver, budget), out var length, problems);
        return parts.Count == 1 ? parts[0] : JoinContent(parts, length);
    }

    /// <summary>
    ///     Decodes the page's content streams one at a time, each limited to the room left after the earlier parts
    ///     and the line feeds that will separate them.
    /// </summary>
    /// <param name="maxBytes">The largest joined content accepted, separators included.</param>
    /// <param name="decode">Decodes one part, given the room left for it.</param>
    /// <param name="length">Receives the joined length, separators included.</param>
    /// <param name="problems">The list that receives the skipped <c>/Contents</c> entries, or <see langword="null"/>.</param>
    /// <returns>The decoded parts in order.</returns>
    /// <exception cref="ObjectDisposedException">Thrown when the document has been disposed.</exception>
    /// <exception cref="PdfFormatException">Thrown when a part cannot be decoded or the joined content is too large.</exception>
    /// <exception cref="PdfUnsupportedFeatureException">Thrown when a content stream uses an unknown or image filter.</exception>
    private List<ReadOnlyMemory<byte>> DecodeContentParts(
        long maxBytes,
        Func<PdfStream, long, ReadOnlyMemory<byte>> decode,
        out long length,
        List<PdfExtractionIssue>? problems)
    {
        // Decode the parts one at a time, each limited to the room left after the earlier parts and separators
        var parts = new List<ReadOnlyMemory<byte>>();
        length = 0L;
        foreach (var stream in ReadContentParts(problems, tolerateLoadFailures: false))
        {
            var separator = parts.Count > 0 ? 1 : 0;
            var room = maxBytes - length - separator;
            if (room < 0)
            {
                throw ContentTooLarge(maxBytes);
            }

            // Unfiltered data is not limited by the filters, so its length is checked as well
            var part = decode(stream, room);
            if (part.Length > room)
            {
                throw ContentTooLarge(maxBytes);
            }

            parts.Add(part);
            length += separator + part.Length;
        }

        return parts;
    }

    /// <summary>
    ///     Joins decoded content parts with a line feed between consecutive parts.
    /// </summary>
    /// <param name="parts">The parts.</param>
    /// <param name="length">The joined length, separators included.</param>
    /// <returns>A new array holding the joined content.</returns>
    private static byte[] JoinContent(List<ReadOnlyMemory<byte>> parts, long length)
    {
        var data = new byte[length];
        var position = 0;
        for (var index = 0; index < parts.Count; index++)
        {
            if (index > 0)
            {
                data[position++] = (byte)'\n';
            }

            parts[index].Span.CopyTo(data.AsSpan(position));
            position += parts[index].Length;
        }

        return data;
    }

    /// <summary>
    ///     Parses the page's content into an editable list of content operations.
    /// </summary>
    /// <remarks>
    ///     <para>
    ///         The content is <see cref="GetContentData()"/> (all content streams decoded and joined) parsed with
    ///         <see cref="PdfContentParser.Parse(ReadOnlyMemory{byte})"/>, so an operation's index in the list is its
    ///         position in the page's content as a whole, whatever the number of streams. Edit the list and store it
    ///         with <see cref="SetContent(IEnumerable{PdfContentOperation})"/>; nothing changes until then. To pick
    ///         operations by kind, compare <see cref="PdfContentOperation.Operator"/>: the text-showing operators are
    ///         <c>Tj</c>, <c>TJ</c>, <c>'</c>, and <c>"</c> (see <see cref="PdfContentOperation"/> for the other
    ///         groups of operators).
    ///     </para>
    ///     <para>
    ///         Malformed content does not throw: defects are skipped as <see cref="PdfContentParser"/> describes (use
    ///         <see cref="GetContentOperations(out IReadOnlyList{PdfContentIssue})"/> to see them). Every call parses
    ///         afresh and returns a new list.
    ///     </para>
    /// </remarks>
    /// <returns>A new list holding the operations in content order; empty for a blank page.</returns>
    /// <exception cref="ObjectDisposedException">Thrown when the document has been disposed.</exception>
    /// <exception cref="PdfFormatException">
    ///     Thrown when a content stream cannot be loaded or decoded, the joined content exceeds 64 MiB, or the
    ///     operations exceed the parser's value budget.
    /// </exception>
    /// <exception cref="PdfUnsupportedFeatureException">Thrown when a content stream uses an unknown or image filter.</exception>
    public List<PdfContentOperation> GetContentOperations() => GetContentOperations(out _);

    /// <summary>
    ///     Parses the page's content into an editable list of content operations and reports the defects found.
    /// </summary>
    /// <remarks>
    ///     See <see cref="GetContentOperations()"/>; the issues tell the caller what the parser skipped or repaired.
    ///     Their offsets are positions in <see cref="GetContentData()"/>.
    /// </remarks>
    /// <param name="issues">Receives the issues found, in order; empty for well-formed content.</param>
    /// <returns>A new list holding the operations in content order; empty for a blank page.</returns>
    /// <exception cref="ObjectDisposedException">Thrown when the document has been disposed.</exception>
    /// <exception cref="PdfFormatException">
    ///     Thrown when a content stream cannot be loaded or decoded, the joined content exceeds 64 MiB, or the
    ///     operations exceed the parser's value budget.
    /// </exception>
    /// <exception cref="PdfUnsupportedFeatureException">Thrown when a content stream uses an unknown or image filter.</exception>
    public List<PdfContentOperation> GetContentOperations(out IReadOnlyList<PdfContentIssue> issues) =>
        GetContentOperations(MaxContentBytes, out issues);

    /// <summary>
    ///     Parses the page's content into an editable list of content operations, with a given limit on the joined
    ///     content.
    /// </summary>
    /// <remarks>
    ///     As <see cref="GetContentOperations()"/>, with the content limited as by <see cref="GetContentData(long)"/>
    ///     (the default is 64 MiB).
    /// </remarks>
    /// <param name="maxBytes">
    ///     The largest joined content accepted, separators included; between zero and <see cref="Array.MaxLength"/>.
    /// </param>
    /// <returns>A new list holding the operations in content order; empty for a blank page.</returns>
    /// <exception cref="ArgumentOutOfRangeException">
    ///     Thrown when <paramref name="maxBytes"/> is negative or larger than <see cref="Array.MaxLength"/>.
    /// </exception>
    /// <exception cref="ObjectDisposedException">Thrown when the document has been disposed.</exception>
    /// <exception cref="PdfFormatException">
    ///     Thrown when a content stream cannot be loaded or decoded, the joined content exceeds
    ///     <paramref name="maxBytes"/>, or the operations exceed the parser's value budget.
    /// </exception>
    /// <exception cref="PdfUnsupportedFeatureException">Thrown when a content stream uses an unknown or image filter.</exception>
    public List<PdfContentOperation> GetContentOperations(long maxBytes) => GetContentOperations(maxBytes, out _);

    /// <summary>
    ///     Parses the page's content into an editable list of content operations with a given limit on the joined
    ///     content, and reports the defects found.
    /// </summary>
    /// <remarks>
    ///     See <see cref="GetContentOperations(long)"/>; the issues tell the caller what the parser skipped or
    ///     repaired. Their offsets are positions in <see cref="GetContentData(long)"/> for the same limit.
    /// </remarks>
    /// <param name="maxBytes">
    ///     The largest joined content accepted, separators included; between zero and <see cref="Array.MaxLength"/>.
    /// </param>
    /// <param name="issues">Receives the issues found, in order; empty for well-formed content.</param>
    /// <returns>A new list holding the operations in content order; empty for a blank page.</returns>
    /// <exception cref="ArgumentOutOfRangeException">
    ///     Thrown when <paramref name="maxBytes"/> is negative or larger than <see cref="Array.MaxLength"/>.
    /// </exception>
    /// <exception cref="ObjectDisposedException">Thrown when the document has been disposed.</exception>
    /// <exception cref="PdfFormatException">
    ///     Thrown when a content stream cannot be loaded or decoded, the joined content exceeds
    ///     <paramref name="maxBytes"/>, or the operations exceed the parser's value budget.
    /// </exception>
    /// <exception cref="PdfUnsupportedFeatureException">Thrown when a content stream uses an unknown or image filter.</exception>
    public List<PdfContentOperation> GetContentOperations(long maxBytes, out IReadOnlyList<PdfContentIssue> issues) =>
        PdfContentParser.Parse(GetContentData(maxBytes), out issues);

    /// <summary>
    ///     Replaces the page's content with the given content-stream bytes.
    /// </summary>
    /// <remarks>
    ///     The bytes are stored unfiltered in a new stream object (a save compresses it unless compression is turned
    ///     off), and <c>/Contents</c> is set to refer to it; the old streams stay in the document until a full save
    ///     drops them. The bytes are page-description operators (ISO 32000-2 §8) and are not checked; they must use
    ///     only resources that the page's <see cref="Resources"/> define.
    /// </remarks>
    /// <param name="content">The content-stream bytes; may be empty for a blank page.</param>
    /// <exception cref="InvalidOperationException">Thrown when the page does not belong to a document.</exception>
    /// <exception cref="ObjectDisposedException">Thrown when the document has been disposed.</exception>
    public void SetContent(ReadOnlySpan<byte> content)
    {
        var tracker = RequireTracker();
        Dictionary[PdfName.Contents] = tracker.Add(PdfStream.Create(content));
    }

    /// <summary>
    ///     Replaces the page's content with the given content operations.
    /// </summary>
    /// <remarks>
    ///     The operations are written with <see cref="PdfContentOperation.Serialize"/>, in the syntax the content
    ///     builder uses, and stored as by <see cref="SetContent(ReadOnlySpan{byte})"/>: in one new unfiltered stream
    ///     object (compressed by a save unless compression is turned off) that <c>/Contents</c> refers to. The
    ///     operations are not checked; they must use only resources that the page's <see cref="Resources"/> define.
    ///     Nothing is changed when an operation cannot be written.
    /// </remarks>
    /// <param name="operations">The operations in order, typically an edited <see cref="GetContentOperations()"/> list; may be empty.</param>
    /// <exception cref="ArgumentNullException">Thrown when <paramref name="operations"/> is null.</exception>
    /// <exception cref="ArgumentException">Thrown when an operation is null.</exception>
    /// <exception cref="InvalidOperationException">
    ///     Thrown when the page does not belong to a document, or an operand cannot be written (a name holding a NUL
    ///     byte, or an array or dictionary that contains itself).
    /// </exception>
    /// <exception cref="ObjectDisposedException">Thrown when the document has been disposed.</exception>
    public void SetContent(IEnumerable<PdfContentOperation> operations)
    {
        // Check that the page can take content before serializing, then store the bytes like raw content
        ArgumentNullException.ThrowIfNull(operations);
        RequireTracker();
        SetContent(PdfContentOperation.Serialize(operations));
    }

    /// <summary>
    ///     Appends content-stream bytes after the page's existing content.
    /// </summary>
    /// <remarks>
    ///     The bytes are stored unfiltered in a new stream object that is added to the end of <c>/Contents</c>: a
    ///     page without content gets the stream as its content, a single stream becomes an array of the old and
    ///     the new stream, and a direct array gains the new stream. An array that is an object of its own may be
    ///     shared by other pages, so it is left unchanged: the page gets a new direct array with its parts and the
    ///     new stream. Readers join the parts with white space between them. The bytes run in the graphics state the
    ///     existing content leaves behind; to be independent of it, the caller wraps the existing content in
    ///     <c>q</c> and <c>Q</c> (for example with a new first part) and starts the appended content from a known
    ///     state.
    /// </remarks>
    /// <param name="content">The content-stream bytes.</param>
    /// <exception cref="InvalidOperationException">Thrown when the page does not belong to a document.</exception>
    /// <exception cref="ObjectDisposedException">Thrown when the document has been disposed.</exception>
    /// <exception cref="PdfFormatException">Thrown when the existing content cannot be loaded.</exception>
    public void AppendContent(ReadOnlySpan<byte> content) => AddContentPart(content, atStart: false);

    /// <summary>
    ///     Begins building content for the page with a checked, fluent content builder.
    /// </summary>
    /// <remarks>
    ///     <para>
    ///         The builder writes drawing operators and registers the fonts, images, forms, and graphics states it
    ///         uses: each is added to the document once (shared by every page) and named in the page's own
    ///         resources. Nothing is stored until <see cref="PdfContentBuilder.Finish"/>, which then replaces the
    ///         content or adds the new content after it, as <paramref name="placement"/> selects. Appended content
    ///         is isolated from the existing content: when the page has content, it is wrapped in <c>q</c> and
    ///         <c>Q</c> so the new content starts from the default graphics state (assuming the existing content is
    ///         balanced, as valid content is), and the new content is wrapped as well. A later append to the same
    ///         page then wraps only its own content, so any number of appends in one session adds a single level of
    ///         <c>q</c> nesting.
    ///     </para>
    ///     <para>
    ///         The first registered resource gives the page its own resource dictionary (see
    ///         <see cref="Resources"/>). Several builders may be used on the same page one after the other; a
    ///         resource keeps its name across them.
    ///     </para>
    /// </remarks>
    /// <param name="placement">Where the new content goes; appended after the existing content by default.</param>
    /// <returns>A new builder for the page.</returns>
    /// <exception cref="ArgumentOutOfRangeException">Thrown when <paramref name="placement"/> is not defined.</exception>
    /// <exception cref="InvalidOperationException">Thrown when the page does not belong to a document.</exception>
    public PdfContentBuilder BeginContent(PdfContentPlacement placement = PdfContentPlacement.Append)
    {
        if (!Enum.IsDefined(placement))
        {
            throw new ArgumentOutOfRangeException(nameof(placement), placement, "The placement is not defined.");
        }

        RequireTracker();
        var cache = ResourceCache
            ?? throw new InvalidOperationException("The page does not belong to a document that can add objects.");
        return new PdfContentBuilder(new PageContentTarget(this, placement, cache));
    }

    /// <summary>
    ///     Inserts content-stream bytes before the page's existing content.
    /// </summary>
    /// <remarks>
    ///     The counterpart of <see cref="AppendContent"/> for the first part, used to open the <c>q</c> that isolates
    ///     the existing content from appended content. The forms of <c>/Contents</c> are handled the same way,
    ///     including the copy of an array that is an object of its own.
    /// </remarks>
    /// <param name="content">The content-stream bytes.</param>
    /// <exception cref="InvalidOperationException">Thrown when the page does not belong to a document.</exception>
    /// <exception cref="ObjectDisposedException">Thrown when the document has been disposed.</exception>
    /// <exception cref="PdfFormatException">Thrown when the existing content cannot be loaded.</exception>
    internal void PrependContent(ReadOnlySpan<byte> content) => AddContentPart(content, atStart: true);

    /// <summary>
    ///     Adds content-stream bytes as a new part before or after the page's existing content, and returns the new
    ///     stream.
    /// </summary>
    /// <remarks>
    ///     <para>
    ///         The single implementation behind <see cref="AppendContent"/> and <see cref="PrependContent"/>. The
    ///         bytes are stored unfiltered in a new stream object added through the tracker. A direct
    ///         <c>/Contents</c> array belongs to this page alone and gains the part in place. An array that is an
    ///         object of its own may be shared by several pages, and changing it would change all of them, so it is
    ///         copied (shallowly) into a new direct array of this page, which gains the part; the shared array is left
    ///         unchanged. A single stream becomes a two-part array (a direct stream is first added as an object of
    ///         its own, because a stream cannot be saved inside an array), and no content (or content that is not a
    ///         stream) becomes the new part.
    ///     </para>
    ///     <para>
    ///         The returned stream is the object the tracker holds, so callers can recognize the part later by
    ///         identity.
    ///     </para>
    /// </remarks>
    /// <param name="content">The content-stream bytes.</param>
    /// <param name="atStart">Whether the part goes before the existing content rather than after it.</param>
    /// <returns>The new stream object.</returns>
    /// <exception cref="InvalidOperationException">Thrown when the page does not belong to a document.</exception>
    /// <exception cref="ObjectDisposedException">Thrown when the document has been disposed.</exception>
    /// <exception cref="PdfFormatException">Thrown when the existing content cannot be loaded.</exception>
    internal PdfStream AddContentPart(ReadOnlySpan<byte> content, bool atStart)
    {
        var tracker = RequireTracker();
        var stream = PdfStream.Create(content);
        var added = tracker.Add(stream);
        var existing = Dictionary.Get(PdfName.Contents);
        switch (existing is null ? null : _resolver.Resolve(existing))
        {
            // A direct array belongs to this page alone and gains the new part in place
            case PdfArray array when existing is PdfArray:
                InsertPart(array, added, atStart);
                break;

            // An array of its own may be shared by other pages, so this page gets a copy that gains the new part
            case PdfArray shared:
                var copy = new PdfArray(shared);
                InsertPart(copy, added, atStart);
                Dictionary[PdfName.Contents] = copy;
                break;

            // A direct stream cannot be saved as a part of an array, so it becomes an object of its own
            case PdfStream direct when existing is not PdfReference:
                var own = tracker.Add(direct);
                PdfArray ownParts = atStart ? [added, own] : [own, added];
                Dictionary[PdfName.Contents] = ownParts;
                break;

            // A referenced stream is kept by reference
            case PdfStream:
                PdfArray referencedParts = atStart ? [added, existing] : [existing, added];
                Dictionary[PdfName.Contents] = referencedParts;
                break;

            // No content (or content that is not a stream) is replaced by the new part
            default:
                Dictionary[PdfName.Contents] = added;
                break;
        }

        return stream;
    }

    /// <summary>
    ///     Makes sure the page has a resource dictionary of its own and returns it.
    /// </summary>
    /// <remarks>
    ///     <para>
    ///         Content building registers resources in the page's resource dictionary, which must not change other
    ///         pages. Any object of its own (indirect) may be shared by other pages, and finding out whether it is
    ///         would mean visiting every page, so the page always makes its resources private before the first
    ///         registration: a direct <c>/Resources</c> entry of the page is used in place, and any other dictionary
    ///         (an indirect entry of the page, an inherited dictionary, or the detached empty dictionary of a page
    ///         without resources) is copied shallowly into a new direct dictionary set as the page's
    ///         <c>/Resources</c>. Each category subdictionary (such as <c>/Font</c>) that is indirect, or that came
    ///         with a copied dictionary, is copied shallowly into a new direct dictionary in the same way, so
    ///         registration only ever edits direct objects of the page.
    ///     </para>
    ///     <para>
    ///         Only the page dictionary changes, so an incremental save writes the page and no shared object. Once
    ///         private, the dictionary and its subdictionaries are direct and are used in place by later calls.
    ///         <see cref="Resources"/> reports the returned dictionary afterwards.
    ///     </para>
    /// </remarks>
    /// <returns>The page's own resource dictionary.</returns>
    /// <exception cref="ObjectDisposedException">Thrown when the document has been disposed.</exception>
    internal PdfDictionary EnsureOwnResources()
    {
        // A direct dictionary of the page is used in place; any other dictionary is copied into the page's entry
        var entry = Dictionary.Get(PdfName.Resources);
        var copied = entry is not PdfDictionary;
        if (entry is not PdfDictionary own)
        {
            own = CopyDictionary(_resolver.Resolve(entry) as PdfDictionary ?? Resources);
            Dictionary[PdfName.Resources] = own;
        }

        // Make each category subdictionary that may be shared a direct copy of the page
        foreach (var (key, value) in own.ToList())
        {
            if ((copied || value is PdfReference) && _resolver.Resolve(value) is PdfDictionary category)
            {
                own[key] = CopyDictionary(category);
            }
        }

        Resources = own;
        return own;
    }

    /// <summary>
    ///     Gets the page's annotations: links, notes, highlights, and the other objects of its <c>/Annots</c> array.
    /// </summary>
    /// <remarks>
    ///     See <see cref="GetAnnotations(out IReadOnlyList{PdfAnnotationIssue})"/>, which also reports the entries that
    ///     were skipped. The list is typed as the base class <see cref="PdfAnnotation"/>; to read the target of a link,
    ///     cast each entry to <see cref="PdfLinkAnnotation"/> with <c>OfType&lt;PdfLinkAnnotation&gt;()</c> or a
    ///     pattern variable (<c>if (annotation is PdfLinkAnnotation link)</c>), since a bare type test such as
    ///     <c>is not PdfLinkAnnotation</c> does not change the variable's type, so <c>Action</c> and
    ///     <c>Destination</c> are not available on it.
    /// </remarks>
    /// <returns>The annotations in <c>/Annots</c> order; empty when the page has none.</returns>
    /// <exception cref="ObjectDisposedException">Thrown when the document has been disposed.</exception>
    public IReadOnlyList<PdfAnnotation> GetAnnotations() => GetAnnotations(out _);

    /// <summary>
    ///     Gets the page's annotations and the defects found while reading them.
    /// </summary>
    /// <remarks>
    ///     <para>
    ///         Each entry of <c>/Annots</c> becomes a <see cref="PdfAnnotation"/> of the class for its subtype
    ///         (<see cref="PdfLinkAnnotation"/>, <see cref="PdfTextMarkupAnnotation"/>, <see cref="PdfPopupAnnotation"/>, <see cref="PdfTextAnnotation"/>,
    ///         <see cref="PdfFreeTextAnnotation"/>, or the base class for every other type), with its rectangle in page space and in display space (see
    ///         <see cref="DisplayTransform"/>). Link destinations are resolved to page indexes of the owning document,
    ///         including named destinations; popup and reply relationships are resolved among the page's annotations.
    ///     </para>
    ///     <para>
    ///         Reading never throws for malformed data: an entry that is not a dictionary, has no valid <c>/Rect</c>, or
    ///         cannot be loaded is skipped and reported in <paramref name="issues"/>, as is an <c>/Annots</c> value that is
    ///         not an array. Each call reads afresh and returns new lists; reading never changes the document.
    ///     </para>
    /// </remarks>
    /// <param name="issues">Receives the skipped entries and other defects, in order; empty when there were none.</param>
    /// <returns>The annotations in <c>/Annots</c> order; empty when the page has none.</returns>
    /// <exception cref="ObjectDisposedException">Thrown when the document has been disposed.</exception>
    public IReadOnlyList<PdfAnnotation> GetAnnotations(out IReadOnlyList<PdfAnnotationIssue> issues) =>
        PdfAnnotation.ReadPage(this, out issues);

    /// <summary>
    ///     Returns a short description of the page, for diagnostics.
    /// </summary>
    /// <returns>The page number, media box, and rotation, for example <c>page 1 [0 0 612 792] rotated 0</c>.</returns>
    public override string ToString() => $"page {Index + 1} {MediaBox} rotated {Rotation}";

    /// <summary>
    ///     Creates the exception reported when the joined content would exceed its limit.
    /// </summary>
    /// <param name="maxBytes">The limit.</param>
    /// <returns>The exception.</returns>
    private static PdfFormatException ContentTooLarge(long maxBytes) =>
        new($"The page content is larger than the limit of {maxBytes} bytes.") { Code = PdfErrorCodes.LimitExceeded };

    /// <summary>
    ///     Inserts a content part at the start or the end of a <c>/Contents</c> array.
    /// </summary>
    /// <param name="array">The array, owned by the page.</param>
    /// <param name="part">The reference to the new part.</param>
    /// <param name="atStart">Whether the part goes first rather than last.</param>
    private static void InsertPart(PdfArray array, PdfReference part, bool atStart)
    {
        if (atStart)
        {
            array.Insert(0, part);
        }
        else
        {
            array.Add(part);
        }
    }

    /// <summary>
    ///     Creates a shallow copy of a dictionary: a new dictionary with the same entries in the same order.
    /// </summary>
    /// <param name="source">The dictionary to copy.</param>
    /// <returns>The copy.</returns>
    private static PdfDictionary CopyDictionary(PdfDictionary source)
    {
        var copy = new PdfDictionary();
        foreach (var (key, value) in source)
        {
            copy[key] = value;
        }

        return copy;
    }

    /// <summary>
    ///     Returns the change tracker of the owning document, for the content methods.
    /// </summary>
    /// <returns>The tracker.</returns>
    /// <exception cref="InvalidOperationException">Thrown when the page does not belong to a document.</exception>
    private ChangeTracker RequireTracker() =>
        Tracker ?? throw new InvalidOperationException("The page does not belong to a document that can add objects.");
}
