using DemaConsulting.PdfKit.Objects;

namespace DemaConsulting.PdfKit;

/// <summary>
///     One image of a page found by <see cref="PdfImageExtractor"/>: an image XObject or inline image with its
///     placement, its image parameters, and its data.
/// </summary>
/// <remarks>
///     <para>
///         <b>Placement.</b> An image fills the unit square of the user space in effect when it is drawn;
///         <see cref="Placement"/> is that space's transformation (the CTM), which maps the unit square to page space,
///         <see cref="Quad"/> is the image's outline in page space (the image's bottom-left corner at
///         <see cref="PdfQuadrilateral.BottomLeft"/>, so rotation and mirroring are visible), <see cref="Bounds"/> its
///         axis-aligned bounds in page space, and <see cref="DisplayBounds"/> its bounds in display space (origin
///         top-left, y downward, after the crop box and <c>/Rotate</c>). An image drawn twice is listed twice. An
///         image the content does not draw (listed only with
///         <see cref="PdfImageExtractionOptions.IncludeUndrawnImages"/>) has <see cref="IsDrawn"/> false and no
///         placement, location, or marked content.
///     </para>
///     <para>
///         <b>Data.</b> <see cref="EncodedData"/> is the data as stored (after decryption), with its filters still
///         applied. <see cref="Decode"/> undoes the general-purpose filters only (Flate, LZW, ASCII hex, ASCII 85, run
///         length, with predictors) and stops before an image compression filter: a JPEG (<c>DCTDecode</c>) comes back
///         as the JPEG file's bytes, and JPEG 2000, CCITT fax, and JBIG2 data stay encoded, with the filters left to
///         apply in the result. Pixels are never decoded and colors never converted.
///     </para>
///     <para>
///         Created only by <see cref="PdfImageExtractor"/>. Immutable; the objects it refers to belong to the document,
///         so <see cref="Decode"/> needs the document to be open. Not thread-safe while the document is being changed.
///     </para>
/// </remarks>
public sealed partial class PdfPageImage
{
    /// <summary>
    ///     The document that resolves the references of the image dictionary.
    /// </summary>
    private readonly IPdfObjectResolver _resolver;

    /// <summary>
    ///     Guards the creation of the typed color space, so concurrent first reads share one instance.
    /// </summary>
    private readonly object _colorSpaceLock = new();

    /// <summary>
    ///     The typed color space, read on first use; written only while holding <see cref="_colorSpaceLock"/>.
    /// </summary>
    private volatile PdfColorSpace? _colorSpaceInfo;

    /// <summary>
    ///     Guards the first reads of <see cref="SMaskInData"/> and <see cref="JBIG2Globals"/> and the decoding of the
    ///     globals, which read the document.
    /// </summary>
    private readonly object _decoderInputLock = new();

    /// <summary>
    ///     The soft mask in data setting, or -1 before it is read; written only while holding
    ///     <see cref="_decoderInputLock"/>.
    /// </summary>
    private int _sMaskInData = -1;

    /// <summary>
    ///     The JBIG2 globals, read on first use; written only while holding <see cref="_decoderInputLock"/>.
    /// </summary>
    private volatile GlobalsHolder? _globals;

    /// <summary>
    ///     Initializes a new instance of the <see cref="PdfPageImage"/> class.
    /// </summary>
    /// <param name="resolver">The document of the image.</param>
    internal PdfPageImage(IPdfObjectResolver resolver)
    {
        _resolver = resolver;
    }

    /// <summary>
    ///     Gets where the image is stored: an image XObject or an inline image.
    /// </summary>
    public PdfPageImageSource Source { get; internal init; }

    /// <summary>
    ///     Gets the XObject resource name the content draws the image by, or null for an inline image.
    /// </summary>
    public PdfName? ResourceName { get; internal init; }

    /// <summary>
    ///     Gets the identifier of the image XObject, or null for an inline image or a direct stream.
    /// </summary>
    public PdfObjectId? ObjectId { get; internal init; }

    /// <summary>
    ///     Gets the image XObject stream, or null for an inline image.
    /// </summary>
    public PdfStream? Stream { get; internal init; }

    /// <summary>
    ///     Gets the image dictionary: the XObject's stream dictionary, or the inline image's parameters with every
    ///     abbreviation expanded to its full key and name.
    /// </summary>
    /// <remarks>
    ///     For an image XObject this is the document's live stream dictionary (a direct edit is saved; to replace the
    ///     pixels, replace the stream with <see cref="PdfDocument.SetObject"/>). For an inline image it is a new
    ///     dictionary that is not part of the document.
    /// </remarks>
    public PdfDictionary Dictionary { get; internal init; } = [];

    /// <summary>
    ///     Gets the resources of the content stream the image came from: the resources the content that draws the
    ///     image runs with (the page's resources, or a form's or Type 3 glyph procedure's effective resources); for an
    ///     undrawn image, the resource dictionary it was listed from. Null when that content has no resources.
    /// </summary>
    /// <remarks>
    ///     A consumer that decodes an inline image reads the color spaces its <c>/ColorSpace</c> names refer to from
    ///     here (<c>/ColorSpace</c> subdictionary); <see cref="RawColorSpace"/> is already resolved through them.
    /// </remarks>
    public PdfDictionary? Resources { get; internal init; }

    /// <summary>
    ///     Gets the width in samples (<c>/Width</c>), or 0 when the dictionary does not give a positive integer.
    /// </summary>
    public int Width { get; internal init; }

    /// <summary>
    ///     Gets the height in samples (<c>/Height</c>), or 0 when the dictionary does not give a positive integer.
    /// </summary>
    public int Height { get; internal init; }

    /// <summary>
    ///     Gets the bits per color component (<c>/BitsPerComponent</c>); 1 for a stencil mask that does not state it;
    ///     null when absent otherwise (as for JPEG 2000 data, which carries its own).
    /// </summary>
    public int? BitsPerComponent { get; internal init; }

    /// <summary>
    ///     Gets the color space with its top-level reference resolved: a name such as <c>/DeviceRGB</c> or an array
    ///     such as <c>[/ICCBased 7 0 R]</c> or <c>[/Indexed /DeviceRGB 255 …]</c>. An inline image's color space
    ///     given by a resource name is resolved through the <c>/ColorSpace</c> resources of the content that draws it.
    ///     Null when absent (stencil masks, JPEG 2000) or when a resource name is not defined.
    /// </summary>
    public PdfObject? RawColorSpace { get; internal init; }

    /// <summary>
    ///     Gets the color space family: <see cref="RawColorSpace"/> itself when it is a name, or the first element of the
    ///     array (such as <c>/ICCBased</c> or <c>/Indexed</c>); for an inline image resource name that is not defined,
    ///     the name as written; null when there is no color space.
    /// </summary>
    public PdfName? ColorSpaceName { get; internal init; }

    /// <summary>
    ///     Gets the color space as a typed model: its <see cref="PdfColorSpace.Family"/> and number of components,
    ///     and for an indexed, ICC-based, separation, DeviceN, or CIE-based space the parameters a decoder needs
    ///     (<see cref="PdfIndexedColorSpace"/>, <see cref="PdfIccBasedColorSpace"/>,
    ///     <see cref="PdfSeparationColorSpace"/>, and <see cref="PdfCalibratedColorSpace"/>). Null when
    ///     <see cref="RawColorSpace"/> is null (stencil masks, JPEG 2000, an inline resource name that is not defined).
    /// </summary>
    /// <remarks>
    ///     Read from <see cref="RawColorSpace"/> on first use, through the <c>/ColorSpace</c> resources in
    ///     <see cref="Resources"/> for names nested in the color space (and for any other name that is not a device
    ///     space), and then kept; it never throws for a damaged color space (see <see cref="PdfColorSpace"/>), but
    ///     needs the document to be open. Pixels are not decoded and colors not converted.
    /// </remarks>
    /// <exception cref="ObjectDisposedException">Thrown when the document has been disposed and a reference must be resolved.</exception>
    public PdfColorSpace? ColorSpace
    {
        get
        {
            if (RawColorSpace is null)
            {
                return null;
            }

            // Double-checked creation: a failed read (a disposed document) leaves nothing cached
            var info = _colorSpaceInfo;
            if (info is not null)
            {
                return info;
            }

            lock (_colorSpaceLock)
            {
                return _colorSpaceInfo ??= new ColorSpaceReader(_resolver, Resources).Read(RawColorSpace);
            }
        }
    }

    /// <summary>
    ///     Gets the filters of the data in the order they are applied when decoding (<c>/Filter</c>); empty for
    ///     unfiltered data.
    /// </summary>
    public IReadOnlyList<PdfName> Filters { get; internal init; } = [];

    /// <summary>
    ///     Gets the filter parameters (<c>/DecodeParms</c>, a dictionary or an array of them) with the top-level
    ///     reference resolved, or null.
    /// </summary>
    public PdfObject? DecodeParms { get; internal init; }

    /// <summary>
    ///     Gets the soft mask in data setting of a JPEG 2000 image (<c>/SMaskInData</c>, ISO 32000-2 §8.9.5.4): 0 when
    ///     the alpha channel of the data, if any, is ignored (the default), 1 when it is the image's soft mask, and 2
    ///     when it is a soft mask with the color already premultiplied by it.
    /// </summary>
    /// <remarks>
    ///     Read from <see cref="Dictionary"/> on first use and then kept; concurrent first reads are safe. A missing
    ///     entry, an entry that is not a number, and a number other than 1 or 2 give 0. A reference is resolved through
    ///     the document, which must be open; a reference that cannot be read gives 0. A read that fails because the
    ///     document is disposed keeps nothing.
    /// </remarks>
    /// <exception cref="ObjectDisposedException">Thrown when the document has been disposed and a reference must be resolved.</exception>
    public int SMaskInData
    {
        get
        {
            var known = Volatile.Read(ref _sMaskInData);
            if (known >= 0)
            {
                return known;
            }

            lock (_decoderInputLock)
            {
                if (_sMaskInData < 0)
                {
                    Volatile.Write(ref _sMaskInData, ReadSMaskInData());
                }

                return _sMaskInData;
            }
        }
    }

    /// <summary>
    ///     Gets the global data stream of a JBIG2 image (<c>/JBIG2Globals</c>, ISO 32000-2 §7.4.7), the segments shared
    ///     by the images of a document, as the document stores it (still encoded); null when the image has no
    ///     <c>JBIG2Decode</c> filter or that filter has no globals.
    /// </summary>
    /// <remarks>
    ///     <para>
    ///         The entry is read from the parameter dictionary of the <c>JBIG2Decode</c> filter: <see cref="DecodeParms"/>
    ///         is that dictionary for a single filter, or an array with one entry for each filter (the entry at the
    ///         position of <c>JBIG2Decode</c> in <see cref="Filters"/>; references are resolved). A single filter whose
    ///         parameters are given as a one-item array is read too. The stream is the document's own object, so it
    ///         needs the document to be open. It is looked up on first use and then kept; concurrent first reads are
    ///         safe and give the same stream. A read that fails because the document is disposed keeps nothing.
    ///     </para>
    ///     <para>
    ///         An inline image has no indirect objects, so its globals are always null. Use
    ///         <see cref="GetJbig2GlobalsBytes(long?)"/> for the decoded bytes a JBIG2 decoder takes.
    ///     </para>
    /// </remarks>
    /// <exception cref="ObjectDisposedException">Thrown when the document has been disposed and a reference must be resolved.</exception>
    public PdfStream? JBIG2Globals
    {
        get
        {
            var known = _globals;
            if (known is not null)
            {
                return known.Stream;
            }

            lock (_decoderInputLock)
            {
                return (_globals ??= new GlobalsHolder(ReadJbig2Globals())).Stream;
            }
        }
    }

    /// <summary>
    ///     Decodes the JBIG2 global data (<see cref="JBIG2Globals"/>) through its own filters, with a limit on the
    ///     output.
    /// </summary>
    /// <remarks>
    ///     Every call decodes afresh. The limit applies to the output of each filter, as for
    ///     <see cref="PdfStream.GetDecodedData(IPdfObjectResolver?, long?)"/>. Decoding reads the document, so the
    ///     decodes of one image run one after the other.
    /// </remarks>
    /// <param name="maxBytes">The largest output any one filter may produce, between zero and <see cref="Array.MaxLength"/>; null for 64 MiB.</param>
    /// <returns>The decoded globals; null when <see cref="JBIG2Globals"/> is null.</returns>
    /// <exception cref="ArgumentOutOfRangeException">Thrown when <paramref name="maxBytes"/> is negative or larger than <see cref="Array.MaxLength"/>.</exception>
    /// <exception cref="PdfFormatException">Thrown when the filters or data of the globals are malformed or the data exceeds <paramref name="maxBytes"/>.</exception>
    /// <exception cref="PdfUnsupportedFeatureException">Thrown when the globals use a filter PdfKit does not know or an image compression filter.</exception>
    /// <exception cref="ObjectDisposedException">Thrown when the document has been disposed and a reference must be resolved.</exception>
    public byte[]? GetJbig2GlobalsBytes(long? maxBytes = null)
    {
        var limit = maxBytes ?? PdfStream.DefaultMaxDecodedBytes;
        ArgumentOutOfRangeException.ThrowIfNegative(limit);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(limit, Array.MaxLength);
        var globals = JBIG2Globals;
        if (globals is null)
        {
            return null;
        }

        lock (_decoderInputLock)
        {
            return globals.GetDecodedData(_resolver, limit);
        }
    }

    /// <summary>
    ///     Gets a value indicating whether the image is a stencil mask (<c>/ImageMask true</c>) that paints the fill
    ///     color where its samples allow.
    /// </summary>
    public bool IsImageMask { get; internal init; }

    /// <summary>
    ///     Gets the soft mask image XObject (<c>/SMask</c>) that gives the image's transparency, or null.
    /// </summary>
    public PdfStream? SoftMask { get; internal init; }

    /// <summary>
    ///     Gets the mask (<c>/Mask</c>) with its top-level reference resolved: a stencil mask image stream, or an array
    ///     of color-key ranges; null when absent.
    /// </summary>
    public PdfObject? Mask { get; internal init; }

    /// <summary>
    ///     Gets the soft mask (<c>/SMask</c>) as an image of its own, with its own <see cref="Width"/>,
    ///     <see cref="Height"/>, <see cref="BitsPerComponent"/>, <see cref="DecodeArray"/>, <see cref="Filters"/>, and
    ///     data, and with its <see cref="Matte"/> when it states one; null when the image has no soft mask.
    /// </summary>
    /// <remarks>
    ///     The mask image is listed as an undrawn image XObject (<see cref="IsDrawn"/> false, no placement) that shares
    ///     the <see cref="Resources"/> of the image; its own masks are not read (its <see cref="SoftMaskImage"/> and
    ///     <see cref="StencilMaskImage"/> are null). Its samples give the alpha of the image, scaled to the image's
    ///     area, and are decoded by the consumer like any gray image; <see cref="SoftMask"/> has the raw stream.
    /// </remarks>
    public PdfPageImage? SoftMaskImage { get; internal init; }

    /// <summary>
    ///     Gets the explicit mask (<c>/Mask</c> as a stream) as an image of its own: a stencil mask with
    ///     <see cref="IsImageMask"/> true, its own size, decode array, and filters, and 1 bit per component unless it
    ///     states otherwise; null when <see cref="Mask"/> is not a stream.
    /// </summary>
    /// <remarks>
    ///     Listed like <see cref="SoftMaskImage"/>, without masks of its own. Where its sample is 1 (after
    ///     <see cref="DecodeArray"/>), the image's sample is masked out (not painted).
    /// </remarks>
    public PdfPageImage? StencilMaskImage { get; internal init; }

    /// <summary>
    ///     Gets the color-key mask: when <see cref="Mask"/> is an array, its integers, a minimum and a maximum for each
    ///     color component, <c>2 × ComponentCount</c> values in all; a sample whose components all lie within their
    ///     ranges is masked out. Null when <see cref="Mask"/> is not an array or the array is not usable (an
    ///     <see cref="PdfIssueKind.ImageDefect"/> is reported for an unusable one).
    /// </summary>
    public IReadOnlyList<int>? ColorKeyMask { get; internal init; }

    /// <summary>
    ///     Gets the matte color (<c>/Matte</c>) of a soft mask image: the color the image's samples were already
    ///     blended with, one number for each color component of the image the mask belongs to; null unless the
    ///     dictionary has a usable array.
    /// </summary>
    /// <remarks>
    ///     Read only for a soft mask image (<see cref="SoftMaskImage"/>). An array that does not have one finite
    ///     number for each color component of the image the mask belongs to is ignored, and an
    ///     <see cref="PdfIssueKind.ImageDefect"/> is reported.
    /// </remarks>
    public IReadOnlyList<double>? Matte { get; internal init; }

    /// <summary>
    ///     Gets a value indicating whether the image asks to be interpolated when scaled (<c>/Interpolate true</c>).
    /// </summary>
    public bool IsInterpolated { get; internal init; }

    /// <summary>
    ///     Gets the <c>/Decode</c> array of the image as numbers, exactly as stored (so the inverted array
    ///     <c>[1 0 1 0 1 0 1 0]</c> of a CMYK JPEG is returned as it is), or null when the image has none or the array is
    ///     not usable.
    /// </summary>
    /// <remarks>
    ///     <para>
    ///         The array maps the samples to color component values: a pair of numbers for each of the image's
    ///         <see cref="ComponentCount"/> components (a stencil mask has one pair, <c>[0 1]</c> or <c>[1 0]</c>). It
    ///         is usable when it has exactly that many finite numbers; when the number of components is not known, when
    ///         it has an even number of values from 2 to 64. An array that is not usable is not returned, and
    ///         <see cref="PdfImageExtractor.Issues"/> has an <see cref="PdfIssueKind.ImageDefect"/> warning
    ///         for it. A property cannot be named <c>Decode</c> because <see cref="Decode"/> is the method that decodes
    ///         the data; <see cref="Dictionary"/> has the raw entry.
    ///     </para>
    /// </remarks>
    public IReadOnlyList<double>? DecodeArray { get; internal init; }

    /// <summary>
    ///     Gets the number of color components of the image's samples, or null when it cannot be told.
    /// </summary>
    /// <remarks>
    ///     1 for a stencil mask and for the <c>DeviceGray</c>, <c>CalGray</c>, <c>Indexed</c>, and <c>Separation</c>
    ///     color spaces; 3 for <c>DeviceRGB</c>, <c>CalRGB</c>, and <c>Lab</c>; 4 for <c>DeviceCMYK</c>; the <c>/N</c> of
    ///     an <c>ICCBased</c> color space's profile (1, 3, or 4); the number of colorants of a <c>DeviceN</c> color
    ///     space. Null when the image has no color space (JPEG 2000 data, which carries its own), the color space is a
    ///     pattern or a name that is not defined, or the entry is damaged.
    /// </remarks>
    public int? ComponentCount { get; internal init; }

    /// <summary>
    ///     Gets the rendering intent of the image (<c>/Intent</c>): <c>AbsoluteColorimetric</c>,
    ///     <c>RelativeColorimetric</c>, <c>Saturation</c>, or <c>Perceptual</c>, as written; null when the image has
    ///     none.
    /// </summary>
    public PdfName? Intent { get; internal init; }

    /// <summary>
    ///     Gets the image data as stored, with its filters still applied.
    /// </summary>
    public ReadOnlyMemory<byte> EncodedData { get; internal init; }

    /// <summary>
    ///     Gets a value indicating whether the content draws the image (false only for images listed by
    ///     <see cref="PdfImageExtractionOptions.IncludeUndrawnImages"/>).
    /// </summary>
    public bool IsDrawn { get; internal init; }

    /// <summary>
    ///     Gets the matrix that maps the unit square (the image) to page space, or null when the image is not drawn.
    /// </summary>
    public PdfMatrix? Placement { get; internal init; }

    /// <summary>
    ///     Gets the image's outline in page space, or null when the image is not drawn.
    /// </summary>
    public PdfQuadrilateral? Quad { get; internal init; }

    /// <summary>
    ///     Gets the axis-aligned bounds of the image in page space, or null when the image is not drawn.
    /// </summary>
    public PdfRectangle? Bounds { get; internal init; }

    /// <summary>
    ///     Gets the axis-aligned bounds of the image in display space (origin top-left, y downward), or null when the
    ///     image is not drawn or the bounds are out of range.
    /// </summary>
    public PdfDisplayRectangle? DisplayBounds { get; internal init; }

    /// <summary>
    ///     Gets where the <c>Do</c> or inline image operation is, or null when the image is not drawn: for the page
    ///     itself, its index in <see cref="PdfPage.GetContentOperations(long?)"/>.
    /// </summary>
    public PdfContentLocation? Location { get; internal init; }

    /// <summary>
    ///     Gets the innermost marked-content sequence the image is drawn in, or null.
    /// </summary>
    public PdfMarkedContent? MarkedContent { get; internal init; }

    /// <summary>
    ///     Gets the marked-content identifier (<c>/MCID</c>) of the innermost enclosing sequence that has one, or null.
    /// </summary>
    public int? Mcid => MarkedContent?.NearestMcid;

    /// <summary>
    ///     Gets the reasons the image is hidden from a reader (see <see cref="PdfHiddenReasons"/>): fully transparent
    ///     (fill alpha 0), entirely clipped out or outside the crop box, in optional content that is off, placed
    ///     with no area, or (<see cref="PdfHiddenReasons.Occluded"/>) covered by a later opaque rectangle or image.
    ///     <see cref="PdfHiddenReasons.None"/> for a visible image and for an undrawn one.
    /// </summary>
    /// <remarks>
    ///     Images are always listed with their flags; <see cref="PdfTextExtractionOptions.HiddenText"/> concerns text
    ///     only. Detection is conservative and from the content alone. Occlusion is known only after the later content
    ///     ran, so the extractor adds it when its result is read (<see cref="PdfImageExtractor.GetResult"/>); the
    ///     other reasons that apply to text only (same color as the background, soft mask, minimum size) are not
    ///     reported for images.
    /// </remarks>
    public PdfHiddenReasons HiddenReasons { get; internal set; }

    /// <summary>
    ///     Gets the fraction of the image's bounds that can be seen, from 0 to 1: the part inside the clipping region
    ///     and the page's crop box that no later opaque rectangle or image covers. 1 for an image that is fully
    ///     inside and uncovered, a value between for a partly clipped, partly off-page, or partly covered image, and 0
    ///     for an image that is entirely outside, entirely covered, or whose bounds only touch the edge. 1 for an image
    ///     that is not drawn, which has no geometry.
    /// </summary>
    /// <remarks>
    ///     <para>
    ///         <b>Clip and crop box.</b> The same approximation as <see cref="PdfLetter.VisibleFraction"/>: the area of
    ///         the image's axis-aligned page-space bounds (<see cref="Bounds"/>) inside the intersection of the crop box
    ///         and the bounds of the clip (<see cref="PdfGraphicsState.ClipBounds"/>), divided by the area of
    ///         <see cref="Bounds"/>. A rotated or skewed image is judged by its bounding box, not its outline, and a
    ///         non-rectangular clip is represented by its bounds, so the fraction is the most of the image that can be
    ///         seen. Bounds without area are 1 when they lie inside both regions and 0 otherwise.
    ///     </para>
    ///     <para>
    ///         <b>Covered by later paint.</b> For an image that is an axis-aligned rectangle, the area that later opaque
    ///         paint covers is taken from the visible part, exactly: the union of the later opaque rectangles (filled
    ///         axis-aligned rectangles) and opaque images, the paint that gives <see cref="PdfHiddenReasons.Occluded"/>
    ///         when one contains the whole image, so a translucent fill, a fill with a blend mode or soft mask, a stroke,
    ///         a curved shape, a shading, an image with a mask or alpha, and a rotated image never cover. At most 512
    ///         paint records are examined and 64 covers combined for one image, among the first 4,096 paints of the
    ///         page; past that, covers are not seen and the fraction is too large, never too small. An image whose
    ///         bounds are wholly contained in one later cover has 0 whatever its shape. It does not make an image hidden
    ///         (<see cref="IsHidden"/>): an image is hidden for being clipped or off the page only when nothing of it is
    ///         inside (<see cref="PdfHiddenReasons.ClippedOut"/>, <see cref="PdfHiddenReasons.OutsideCropBox"/>) and
    ///         for being covered only when a later cover contains all of it (<see cref="PdfHiddenReasons.Occluded"/>).
    ///         Transparency, optional content, and soft masks are not part of it. Like the hidden reasons, the covered
    ///         part is known when <see cref="PdfImageExtractor.GetResult"/> reads the images, after the later content ran.
    ///     </para>
    /// </remarks>
    public double VisibleFraction { get; internal set; } = 1.0;

    /// <summary>
    ///     Gets a value indicating whether the image is hidden for any reason.
    /// </summary>
    public bool IsHidden => (HiddenReasons & PdfHiddenReasons.Definite) != 0;

    /// <summary>
    ///     Gets a value indicating whether the image lies entirely outside the clipping region.
    /// </summary>
    public bool IsClippedOut => (HiddenReasons & PdfHiddenReasons.ClippedOut) != 0;

    /// <summary>
    ///     Gets a value indicating whether the image lies entirely outside the page's crop box.
    /// </summary>
    public bool IsOutsideCropBox => (HiddenReasons & PdfHiddenReasons.OutsideCropBox) != 0;

    /// <summary>
    ///     Gets a value indicating whether the image is in optional content that is off (its own <c>/OC</c> entry, a
    ///     marked-content sequence, or a form).
    /// </summary>
    public bool IsOptionalContentHidden => (HiddenReasons & PdfHiddenReasons.OptionalContentHidden) != 0;

    /// <summary>
    ///     Decodes the image data through its general-purpose filters, stopping before the first image compression
    ///     filter.
    /// </summary>
    /// <remarks>
    ///     The result holds the decoded data and the filters left to apply: none for unfiltered or Flate-compressed
    ///     samples (the data are then the raw samples), <c>DCTDecode</c> for a JPEG (the data are then the JPEG file),
    ///     and likewise <c>JPXDecode</c>, <c>CCITTFaxDecode</c>, and <c>JBIG2Decode</c>. Every call decodes afresh.
    /// </remarks>
    /// <returns>The decoded data and the remaining filters.</returns>
    /// <exception cref="PdfFormatException">
    ///     Thrown when the filter entries or parameters are malformed, the data is not valid for a filter, or the
    ///     decoded data exceeds the size limit.
    /// </exception>
    /// <exception cref="PdfUnsupportedFeatureException">Thrown when a filter that must be applied is unknown.</exception>
    /// <exception cref="ObjectDisposedException">Thrown when the document has been disposed and a reference must be resolved.</exception>
    public PdfStreamDecodeResult Decode() => (Stream ?? new PdfStream(Dictionary, EncodedData)).Decode(_resolver);

    /// <summary>
    ///     Describes the image, for diagnostics.
    /// </summary>
    /// <returns>For example <c>XObject /Im0 640x480 /DeviceRGB</c>.</returns>
    public override string ToString() =>
        $"{Source} {ResourceName?.ToString() ?? string.Empty} {Width}x{Height} {ColorSpaceName?.ToString() ?? string.Empty}".Replace("  ", " ", StringComparison.Ordinal).Trim();

    /// <summary>
    ///     Reads the soft mask in data setting from the image dictionary.
    /// </summary>
    /// <returns>1 or 2 as stored; 0 for anything else, including a reference that cannot be read.</returns>
    private int ReadSMaskInData()
    {
        try
        {
            return Dictionary.Get<PdfNumber>("SMaskInData", _resolver)?.ToDouble() switch
            {
                1.0 => 1,
                2.0 => 2,
                _ => 0,
            };
        }
        catch (PdfException)
        {
            return 0;
        }
    }

    /// <summary>
    ///     Reads the JBIG2 globals stream named by the parameters of the <c>JBIG2Decode</c> filter.
    /// </summary>
    /// <returns>The stream; null when there is none or it cannot be read.</returns>
    private PdfStream? ReadJbig2Globals()
    {
        try
        {
            return FindJbig2Parameters()?.Get<PdfStream>("JBIG2Globals", _resolver);
        }
        catch (PdfException)
        {
            return null;
        }
    }

    /// <summary>
    ///     Finds the parameter dictionary of the <c>JBIG2Decode</c> filter among the filters and parameters of the image
    ///     dictionary, which are aligned by position.
    /// </summary>
    /// <returns>The parameter dictionary; null when there is no such filter or it has no dictionary.</returns>
    private PdfDictionary? FindJbig2Parameters()
    {
        // The filters as stored, one resolved object each, so that the positions match the parameters
        PdfObject[] filters = Dictionary.Get<PdfObject>("Filter", _resolver) switch
        {
            PdfName single => [single],
            PdfArray list => [.. list.Select(_resolver.Resolve)],
            _ => [],
        };
        var index = Array.FindIndex(filters, filter => filter is PdfName { Value: "JBIG2Decode" });
        if (index < 0)
        {
            return null;
        }

        return Dictionary.Get<PdfObject>("DecodeParms", _resolver) switch
        {
            PdfDictionary single when index == 0 => single,
            PdfArray list when index < list.Count => _resolver.Resolve(list[index]) as PdfDictionary,
            _ => null,
        };
    }

    /// <summary>
    ///     Holds the result of reading the JBIG2 globals, so that "no globals" can be told from "not read yet".
    /// </summary>
    /// <param name="Stream">The globals stream, or null when there is none.</param>
    private sealed record GlobalsHolder(PdfStream? Stream);
}
