using DemaConsulting.PdfKit.Content;
using DemaConsulting.PdfKit.Core.Tests.TestSupport;
using DemaConsulting.PdfKit.Fonts;
using DemaConsulting.PdfKit.Objects;

namespace DemaConsulting.PdfKit.Core.Tests.Content;

/// <summary>
///     Unit tests for the <see cref="ResourceRegistry"/> and <see cref="DocumentResourceCache"/> classes.
/// </summary>
/// <remarks>
///     The registry works on in-memory dictionaries with a <see cref="TestObjectResolver"/>; the cache adds its
///     objects to a <see cref="TestImageCollector"/>. Fonts, images, and graphics states are documented
///     dependencies used as they are.
/// </remarks>
public class ResourceRegistryTests
{
    /// <summary>
    ///     Proves that new names are numbered per prefix from 1 and that the same reference keeps its name.
    /// </summary>
    [Fact]
    public void ResourceRegistry_GetName_NewAndRepeatedReferences_NumbersAndReuses()
    {
        // Arrange: an empty resource dictionary
        var resources = new PdfDictionary();
        var registry = new ResourceRegistry(resources, new TestObjectResolver());

        // Act: register two fonts, one of them twice, an image, and a form
        var first = registry.GetName(ResourceRegistry.FontCategory, "F", new PdfReference(5, 0));
        var second = registry.GetName(ResourceRegistry.FontCategory, "F", new PdfReference(6, 0));
        var again = registry.GetName(ResourceRegistry.FontCategory, "F", new PdfReference(5, 0));
        var image = registry.GetName(ResourceRegistry.XObjectCategory, "Im", new PdfReference(7, 0));
        var form = registry.GetName(ResourceRegistry.XObjectCategory, "Fm", new PdfReference(8, 0));

        // Assert: /F1, /F2, /F1 again, /Im1, /Fm1, in direct category dictionaries
        Assert.Equal(["F1", "F2", "F1", "Im1", "Fm1"], new[] { first, second, again, image, form }.Select(name => name.Value));
        var fonts = Assert.IsType<PdfDictionary>(resources["Font"]);
        Assert.Equal(new PdfReference(5, 0), fonts["F1"]);
        Assert.Equal(new PdfReference(6, 0), fonts["F2"]);
        Assert.Equal(2, Assert.IsType<PdfDictionary>(resources["XObject"]).Count);
    }

    /// <summary>
    ///     Proves that names the dictionary already uses are skipped and existing references keep their names,
    ///     including in an indirect category dictionary that is edited in place.
    /// </summary>
    [Fact]
    public void ResourceRegistry_GetName_ExistingNames_AvoidsCollisionsAndReusesNames()
    {
        // Arrange: an indirect /Font dictionary that holds /F1 (object 9) and /F3 (a direct font)
        var resolver = new TestObjectResolver();
        var fonts = new PdfDictionary
        {
            ["F1"] = new PdfReference(9, 0),
            ["F3"] = new PdfDictionary(),
        };
        var resources = new PdfDictionary { ["Font"] = resolver.Add(20, fonts) };
        var registry = new ResourceRegistry(resources, resolver);

        // Act: register the existing font and two new ones
        var existing = registry.GetName(ResourceRegistry.FontCategory, "F", new PdfReference(9, 0));
        var second = registry.GetName(ResourceRegistry.FontCategory, "F", new PdfReference(10, 0));
        var fourth = registry.GetName(ResourceRegistry.FontCategory, "F", new PdfReference(11, 0));

        // Assert: /F1 reused, /F2 and /F4 added to the indirect dictionary, which stays indirect
        Assert.Equal(["F1", "F2", "F4"], new[] { existing, second, fourth }.Select(name => name.Value));
        Assert.IsType<PdfReference>(resources["Font"]);
        Assert.Equal(4, fonts.Count);
    }

    /// <summary>
    ///     Proves that a category value that is not a dictionary is replaced by a new dictionary.
    /// </summary>
    [Fact]
    public void ResourceRegistry_GetName_DamagedCategory_Replaced()
    {
        // Arrange: an /ExtGState entry that is a number
        var resources = new PdfDictionary { ["ExtGState"] = new PdfInteger(3) };
        var registry = new ResourceRegistry(resources, new TestObjectResolver());

        // Act: register a graphics state
        var name = registry.GetName(ResourceRegistry.ExtGStateCategory, "GS", new PdfReference(1, 0));

        // Assert: a new dictionary holds the name
        Assert.Equal("GS1", name.Value);
        Assert.Equal(new PdfReference(1, 0), Assert.IsType<PdfDictionary>(resources["ExtGState"])["GS1"]);
    }

    /// <summary>
    ///     Proves that a second registry over the same dictionary reuses the names the first registered.
    /// </summary>
    [Fact]
    public void ResourceRegistry_GetName_SecondRegistrySameDictionary_ReusesNames()
    {
        // Arrange: a dictionary with a font registered by a first registry
        var resources = new PdfDictionary();
        var resolver = new TestObjectResolver();
        new ResourceRegistry(resources, resolver).GetName(ResourceRegistry.FontCategory, "F", new PdfReference(4, 0));

        // Act: register the same and a new font with a second registry
        var registry = new ResourceRegistry(resources, resolver);
        var same = registry.GetName(ResourceRegistry.FontCategory, "F", new PdfReference(4, 0));
        var other = registry.GetName(ResourceRegistry.FontCategory, "F", new PdfReference(5, 0));

        // Assert: /F1 again and /F2
        Assert.Equal("F1", same.Value);
        Assert.Equal("F2", other.Value);
    }

    /// <summary>
    ///     Proves that invalid arguments are refused.
    /// </summary>
    [Fact]
    public void ResourceRegistry_InvalidArguments_Throw()
    {
        // Arrange: a registry
        var registry = new ResourceRegistry(new PdfDictionary(), new TestObjectResolver());

        // Act / Assert: null and empty arguments
        Assert.Throws<ArgumentNullException>(() => new ResourceRegistry(null!, new TestObjectResolver()));
        Assert.Throws<ArgumentNullException>(() => new ResourceRegistry(new PdfDictionary(), null!));
        Assert.Throws<ArgumentNullException>(() => registry.GetName(null!, "F", new PdfReference(1, 0)));
        Assert.Throws<ArgumentException>(() => registry.GetName(ResourceRegistry.FontCategory, string.Empty, new PdfReference(1, 0)));
        Assert.Throws<ArgumentNullException>(() => registry.GetName(ResourceRegistry.FontCategory, "F", null!));
    }

    /// <summary>
    ///     Proves that the cache adds a font, an image, and a graphics state once and returns the same objects for
    ///     the same font and image instances and for equal graphics states.
    /// </summary>
    [Fact]
    public void DocumentResourceCache_Get_RepeatedResources_AddedOnce()
    {
        // Arrange: a cache over a collector
        var objects = new TestImageCollector();
        var cache = new DocumentResourceCache(objects.Add, new TestObjectResolver());
        var image = PdfImage.FromPixels([1, 2, 3, 4], 2, 2, PdfPixelFormat.Gray8);

        // Act: ask twice for each
        var font = cache.GetFont(PdfStandardFont.TimesBold);
        var fontAgain = cache.GetFont(PdfStandardFont.TimesBold);
        var imageReference = cache.GetImage(image);
        var imageAgain = cache.GetImage(image);
        var state = cache.GetGraphicsState(new PdfExtGState { StrokeAlpha = 0.25 });
        var stateAgain = cache.GetGraphicsState(new PdfExtGState { StrokeAlpha = 0.25 });

        // Assert: three objects; the font dictionary names the font
        Assert.Same(font, fontAgain);
        Assert.Equal(imageReference, imageAgain);
        Assert.Equal(state, stateAgain);
        Assert.Equal(3, objects.Objects.Count);
        var fontDictionary = Assert.IsType<PdfDictionary>(objects.Objects[font.Reference.Id.Number - 1]);
        Assert.Equal(new PdfName("Times-Bold"), fontDictionary["BaseFont"]);
    }

    /// <summary>
    ///     Proves that two images with equal data are different instances and get separate objects, and that the
    ///     cache refuses null arguments.
    /// </summary>
    [Fact]
    public void DocumentResourceCache_Get_DistinctImagesAndNulls_SeparateObjectsOrThrow()
    {
        // Arrange: a cache and two images with equal pixels
        var objects = new TestImageCollector();
        var cache = new DocumentResourceCache(objects.Add, new TestObjectResolver());

        // Act: add both images
        var first = cache.GetImage(PdfImage.FromPixels([9], 1, 1, PdfPixelFormat.Gray8));
        var second = cache.GetImage(PdfImage.FromPixels([9], 1, 1, PdfPixelFormat.Gray8));

        // Assert: two objects, and null arguments are refused
        Assert.NotEqual(first, second);
        Assert.Throws<ArgumentNullException>(() => cache.GetFont(null!));
        Assert.Throws<ArgumentNullException>(() => cache.GetImage(null!));
        Assert.Throws<ArgumentNullException>(() => cache.GetGraphicsState(null!));
        Assert.Throws<ArgumentNullException>(() => new DocumentResourceCache(null!, new TestObjectResolver()));
        Assert.Throws<ArgumentNullException>(() => new DocumentResourceCache(objects.Add, null!));
    }

    /// <summary>
    ///     Proves that a failure of the "add object" callback (a disposed document) propagates and nothing is
    ///     cached.
    /// </summary>
    [Fact]
    public void DocumentResourceCache_GetFont_AddFails_PropagatesAndRetries()
    {
        // Arrange: a callback that fails once
        var objects = new TestImageCollector();
        var fail = true;
        var cache = new DocumentResourceCache(
            value => fail ? throw new ObjectDisposedException("document") : objects.Add(value),
            new TestObjectResolver());

        // Act / Assert: the failure propagates; a later call adds the font
        Assert.Throws<ObjectDisposedException>(() => cache.GetFont(PdfStandardFont.Courier));
        fail = false;
        cache.GetFont(PdfStandardFont.Courier);
        Assert.Single(objects.Objects);
    }

    /// <summary>
    ///     Proves that completing the fonts completes each cached font resource once, in the order the fonts were
    ///     first used, passing the replacement callback through, and that fonts embedding nothing are unaffected.
    /// </summary>
    [Fact]
    public void DocumentResourceCache_CompleteFonts_CachedFonts_EachCompletedOnceInOrder()
    {
        // Arrange: a cache with two completing fonts, one used twice, and a standard font
        var objects = new TestImageCollector();
        var cache = new DocumentResourceCache(objects.Add, new TestObjectResolver());
        var log = new List<string>();
        var second = new CompletingFont("Second", log);
        var first = new CompletingFont("First", log);
        cache.GetFont(second);
        cache.GetFont(PdfStandardFont.Helvetica);
        cache.GetFont(first);
        cache.GetFont(second);

        // Act: complete the fonts, replacing objects in the collector
        cache.CompleteFonts((id, value) => objects.Objects[id.Number - 1] = value);

        // Assert: each completing font once, in first-use order, with its replacement written
        Assert.Equal(["Second", "First"], log);
        Assert.Equal(new PdfName("Second"), objects.Objects[0]);
        Assert.IsType<PdfDictionary>(objects.Objects[1]);
        Assert.Equal(new PdfName("First"), objects.Objects[2]);
        Assert.Throws<ArgumentNullException>(() => cache.CompleteFonts(null!));
    }

    /// <summary>
    ///     A font whose resource logs its completion and replaces its object with its name.
    /// </summary>
    /// <param name="name">The font name.</param>
    /// <param name="log">The log of completed font names.</param>
    private sealed class CompletingFont(string name, List<string> log) : PdfFont
    {
        /// <inheritdoc/>
        public override string BaseFontName => name;

        /// <inheritdoc/>
        public override PdfFontMetrics Metrics => throw new NotSupportedException();

        /// <inheritdoc/>
        internal override PdfGlyph SubstituteGlyph => default;

        /// <inheritdoc/>
        internal override bool TryMapCodePoint(int codePoint, out PdfGlyph glyph)
        {
            glyph = default;
            return false;
        }

        /// <inheritdoc/>
        internal override double GetKerning(PdfGlyph left, PdfGlyph right) => 0;

        /// <inheritdoc/>
        internal override PdfFontResource CreateResource(Func<PdfObject, PdfReference> addObject) =>
            new CompletingResource(addObject(PdfNull.Instance), name, log);
    }

    /// <summary>
    ///     A font resource that logs its completion and replaces its font object with the font name.
    /// </summary>
    /// <param name="reference">The reference to the font object.</param>
    /// <param name="name">The font name.</param>
    /// <param name="log">The log of completed font names.</param>
    private sealed class CompletingResource(PdfReference reference, string name, List<string> log)
        : PdfFontResource(reference)
    {
        /// <inheritdoc/>
        public override void Complete(Action<PdfObjectId, PdfObject> setObject)
        {
            log.Add(name);
            setObject(Reference.Id, new PdfName(name));
        }
    }
}
