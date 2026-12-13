using DemaConsulting.PdfKit.Objects;

namespace DemaConsulting.PdfKit;

/// <summary>
///     Answers <see cref="PdfImageEvent.GetImage"/> for the events of one interpreter: reads each image dictionary
///     once and keeps the page image that describes it.
/// </summary>
/// <remarks>
///     The interpreter creates one source on its first painted image and hands the same reference to every image event
///     (an event stores one reference, never a description), so images that are never asked about cost nothing, and an
///     image painted many times is read once. Reads are serialized by a lock, so that an event kept beyond the run
///     can be asked from another thread.
/// </remarks>
internal sealed class ImageInfoSource
{
    /// <summary>
    ///     The reader of image dictionaries.
    /// </summary>
    private readonly ImageDescriber _describer;

    /// <summary>
    ///     The page images read so far, by image dictionary (and, for an inline image, its resources).
    /// </summary>
    private readonly Dictionary<DescriptionKey, PdfPageImage> _images = [];

    /// <summary>
    ///     Initializes a new instance of the <see cref="ImageInfoSource"/> class.
    /// </summary>
    /// <param name="resolver">The document that resolves the references of image dictionaries.</param>
    public ImageInfoSource(IPdfObjectResolver resolver)
    {
        Resolver = resolver;
        _describer = new ImageDescriber(resolver, null);
    }

    /// <summary>
    ///     Gets the document that resolves the references of image dictionaries.
    /// </summary>
    public IPdfObjectResolver Resolver { get; }

    /// <summary>
    ///     Gets the page image that describes an image.
    /// </summary>
    /// <param name="origin">Where the image comes from.</param>
    /// <returns>The undrawn page image of the image dictionary, shared by every call for the same dictionary.</returns>
    public PdfPageImage GetImage(ImageOrigin origin)
    {
        var key = new DescriptionKey(origin.Dictionary, origin.Stream is null ? origin.Resources : null);
        lock (_images)
        {
            if (!_images.TryGetValue(key, out var image))
            {
                image = _describer.CreateImage(origin, null);
                _images.Add(key, image);
            }

            return image;
        }
    }
}
