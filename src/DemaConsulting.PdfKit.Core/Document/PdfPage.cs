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
///         The content streams are loaded from the document when requested, so <see cref="GetContentStreams"/>
///         and <see cref="GetContentData()"/> throw <see cref="ObjectDisposedException"/> once the document is
///         disposed. Like the document, a page is not thread-safe; the dictionaries it returns are the document's
///         own mutable objects.
///     </para>
/// </remarks>
public sealed class PdfPage
{
    /// <summary>
    ///     The limit on the joined content returned by <see cref="GetContentData()"/>: 512 MiB, the same as the
    ///     decoded size limit of one stream.
    /// </summary>
    internal const long MaxContentBytes = PdfStream.MaxDecodedBytes;

    /// <summary>
    ///     The resolver that loads the page's content streams: the document that owns the page.
    /// </summary>
    private readonly IPdfObjectResolver _resolver;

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
    /// <exception cref="ArgumentNullException">Thrown when a reference argument is null.</exception>
    internal PdfPage(
        IPdfObjectResolver resolver,
        int index,
        PdfObjectId? objectId,
        PdfDictionary dictionary,
        PdfRectangle mediaBox,
        PdfRectangle cropBox,
        int rotation,
        PdfDictionary resources)
    {
        ArgumentNullException.ThrowIfNull(resolver);
        ArgumentNullException.ThrowIfNull(dictionary);
        ArgumentNullException.ThrowIfNull(resources);
        _resolver = resolver;
        Index = index;
        ObjectId = objectId;
        Dictionary = dictionary;
        MediaBox = mediaBox;
        CropBox = cropBox;
        Rotation = rotation;
        Resources = resources;
    }

    /// <summary>
    ///     Gets the zero-based position of the page in the document.
    /// </summary>
    public int Index { get; }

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
    ///     Gets the effective media box: the boundaries of the physical medium.
    /// </summary>
    /// <remarks>
    ///     When no node of the page's ancestry defines a valid <c>/MediaBox</c>, which ISO 32000-2 requires, the
    ///     US Letter size of 612 by 792 points is used, as other readers do.
    /// </remarks>
    public PdfRectangle MediaBox { get; }

    /// <summary>
    ///     Gets the effective crop box: the region to which the page contents are clipped when displayed.
    /// </summary>
    /// <remarks>
    ///     The crop box defaults to the media box and is limited to its overlap with the media box (ISO 32000-2
    ///     §14.11.2); a crop box that does not overlap the media box is ignored.
    /// </remarks>
    public PdfRectangle CropBox { get; }

    /// <summary>
    ///     Gets the effective clockwise rotation of the page when displayed, in degrees: 0, 90, 180, or 270.
    /// </summary>
    /// <remarks>
    ///     <c>/Rotate</c> must be a multiple of 90; the value is normalized into the range 0 to 270, so -90
    ///     becomes 270 and 450 becomes 90. A value that is not a multiple of 90 is ignored and read as 0.
    /// </remarks>
    public int Rotation { get; }

    /// <summary>
    ///     Gets the effective resource dictionary (fonts, images, and other named resources of the content).
    /// </summary>
    /// <remarks>
    ///     A page without resources in its ancestry gets a new empty dictionary.
    /// </remarks>
    public PdfDictionary Resources { get; }

    /// <summary>
    ///     Gets the page's content streams in order.
    /// </summary>
    /// <remarks>
    ///     <c>/Contents</c> may be a single stream or an array of streams (ISO 32000-2 §7.7.3.3), written directly
    ///     or through references. A page without <c>/Contents</c> is blank and has no streams; entries that are not
    ///     streams are skipped. Each call builds a new list.
    /// </remarks>
    /// <returns>The content streams; empty for a blank page.</returns>
    /// <exception cref="ObjectDisposedException">Thrown when the document has been disposed.</exception>
    /// <exception cref="PdfFormatException">Thrown when loading a content stream fails.</exception>
    public IReadOnlyList<PdfStream> GetContentStreams()
    {
        // Resolve /Contents, which may be a stream, an array, or a reference to either
        var contents = _resolver.Resolve(Dictionary.Get(PdfName.Contents));
        var streams = new List<PdfStream>();
        switch (contents)
        {
            case PdfStream stream:
                streams.Add(stream);
                break;

            case PdfArray array:
                foreach (var item in array)
                {
                    if (_resolver.Resolve(item) is PdfStream part)
                    {
                        streams.Add(part);
                    }
                }

                break;
        }

        return streams.AsReadOnly();
    }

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
    ///         The joined content is limited to 512 MiB, the same limit as one decoded stream. The parts are
    ///         decoded one at a time, each with only the room the earlier parts left, so a page that names one
    ///         decompression bomb many times is reported as soon as the limit is reached instead of exhausting
    ///         memory.
    ///     </para>
    /// </remarks>
    /// <returns>The decoded content; empty for a blank page.</returns>
    /// <exception cref="ObjectDisposedException">Thrown when the document has been disposed.</exception>
    /// <exception cref="PdfFormatException">
    ///     Thrown when a content stream cannot be loaded or its filters or data are malformed, or the joined
    ///     content would exceed 512 MiB.
    /// </exception>
    /// <exception cref="PdfUnsupportedFeatureException">Thrown when a content stream uses an unknown or image filter.</exception>
    public byte[] GetContentData() => GetContentData(MaxContentBytes);

    /// <summary>
    ///     Gets the page's decoded content, with a given limit on the joined size.
    /// </summary>
    /// <param name="maxBytes">
    ///     The largest joined content accepted, separators included; between zero and the maximum array length.
    /// </param>
    /// <returns>The decoded content; empty for a blank page.</returns>
    /// <exception cref="ArgumentOutOfRangeException">
    ///     Thrown when <paramref name="maxBytes"/> is negative or larger than the maximum array length.
    /// </exception>
    /// <exception cref="ObjectDisposedException">Thrown when the document has been disposed.</exception>
    /// <exception cref="PdfFormatException">
    ///     Thrown when a content stream cannot be loaded or its filters or data are malformed, or the joined
    ///     content would exceed <paramref name="maxBytes"/>.
    /// </exception>
    /// <exception cref="PdfUnsupportedFeatureException">Thrown when a content stream uses an unknown or image filter.</exception>
    internal byte[] GetContentData(long maxBytes)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(maxBytes);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(maxBytes, Array.MaxLength);

        // Decode the parts one at a time, each limited to the room left after the earlier parts and separators
        var parts = new List<ReadOnlyMemory<byte>>();
        var length = 0L;
        foreach (var stream in GetContentStreams())
        {
            var separator = parts.Count > 0 ? 1 : 0;
            var room = maxBytes - length - separator;
            if (room < 0)
            {
                throw ContentTooLarge(maxBytes);
            }

            // Unfiltered data is not limited by the filters, so its length is checked as well
            var part = stream.DecodeCompletely(_resolver, room);
            if (part.Length > room)
            {
                throw ContentTooLarge(maxBytes);
            }

            parts.Add(part);
            length += separator + part.Length;
        }

        // Join the parts with a line feed between consecutive parts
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
        new($"The page content is larger than the limit of {maxBytes} bytes.");
}
