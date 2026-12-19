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
        var registry = new ResourceRegistry([], new TestObjectResolver());

        // Act / Assert: null and empty arguments
        Assert.Throws<ArgumentNullException>(() => new ResourceRegistry(null!, new TestObjectResolver()));
        Assert.Throws<ArgumentNullException>(() => new ResourceRegistry([], null!));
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
    ///     Proves that the pattern and shading categories number their names from the prefixes P and Sh, keep the names
    ///     the dictionary already has, and are kept apart from each other.
    /// </summary>
    [Fact]
    public void ResourceRegistry_GetName_PatternAndShadingCategories_UsePAndShPrefixes()
    {
        // Arrange: resources that already hold /P1 and /Sh2
        var resources = new PdfDictionary
        {
            ["Pattern"] = new PdfDictionary { ["P1"] = new PdfReference(30, 0) },
            ["Shading"] = new PdfDictionary { ["Sh2"] = new PdfReference(31, 0) },
        };
        var registry = new ResourceRegistry(resources, new TestObjectResolver());

        // Act: register the existing ones and new ones
        var existingPattern = registry.GetName(ResourceRegistry.PatternCategory, "P", new PdfReference(30, 0));
        var newPattern = registry.GetName(ResourceRegistry.PatternCategory, "P", new PdfReference(32, 0));
        var existingShading = registry.GetName(ResourceRegistry.ShadingCategory, "Sh", new PdfReference(31, 0));
        var newShading = registry.GetName(ResourceRegistry.ShadingCategory, "Sh", new PdfReference(33, 0));

        // Assert: /P1 kept, /P2 and /Sh1 new, /Sh2 kept, in their own category dictionaries
        Assert.Equal(["P1", "P2", "Sh2", "Sh1"], new[] { existingPattern, newPattern, existingShading, newShading }.Select(name => name.Value));
        Assert.Equal(new PdfName("Pattern"), ResourceRegistry.PatternCategory);
        Assert.Equal(new PdfName("Shading"), ResourceRegistry.ShadingCategory);
        Assert.Equal(2, Assert.IsType<PdfDictionary>(resources["Pattern"]).Count);
        Assert.Equal(new PdfReference(33, 0), Assert.IsType<PdfDictionary>(resources["Shading"])["Sh1"]);
    }

    /// <summary>
    ///     Proves that the cache draws the group of a soft mask once, returns the same reference for the same mask
    ///     instance, and refuses null and the clearing mask.
    /// </summary>
    [Fact]
    public void DocumentResourceCache_GetSoftMaskGroup_RepeatedMask_DrawnOnce()
    {
        // Arrange: a cache over a collector and a counting mask
        var objects = new TestImageCollector();
        var cache = new DocumentResourceCache(objects.Add, new TestObjectResolver());
        var calls = 0;
        var mask = PdfSoftMaskDefinition.Luminosity(PdfRectangle.FromSize(0, 0, 4, 4), _ => calls++);
        var other = PdfSoftMaskDefinition.Luminosity(PdfRectangle.FromSize(0, 0, 4, 4), _ => calls++);

        // Act
        var first = cache.GetSoftMaskGroup(mask);
        var again = cache.GetSoftMaskGroup(mask);
        var second = cache.GetSoftMaskGroup(other);

        // Assert: one form per instance, each drawn once; the clearing mask and null are refused
        Assert.Equal(first, again);
        Assert.NotEqual(first, second);
        Assert.Equal(2, calls);
        Assert.Equal(2, objects.Objects.Count);
        Assert.IsType<PdfStream>(objects.Objects[first.Id.Number - 1]);
        Assert.Throws<ArgumentException>(() => cache.GetSoftMaskGroup(PdfSoftMaskDefinition.None));
        Assert.Throws<ArgumentNullException>(() => cache.GetSoftMaskGroup(null!));
    }

    /// <summary>
    ///     Proves that a graphics state with a soft mask is added after the mask's group, that equal states share one
    ///     dictionary, and that a failure of the mask's callback leaves no object and no cache entry behind.
    /// </summary>
    [Fact]
    public void DocumentResourceCache_GetGraphicsState_SoftMask_GroupAddedFirstAndStateShared()
    {
        // Arrange: a cache, a mask, and a mask whose callback fails once
        var objects = new TestImageCollector();
        var cache = new DocumentResourceCache(objects.Add, new TestObjectResolver());
        var mask = PdfSoftMaskDefinition.Alpha(PdfRectangle.FromSize(0, 0, 4, 4), _ => { });
        var fail = true;
        var flaky = PdfSoftMaskDefinition.Alpha(PdfRectangle.FromSize(0, 0, 4, 4), _ => { if (fail) { throw new FormatException(); } });

        // Act: the same state twice, and the flaky mask before and after it stops failing
        var state = cache.GetGraphicsState(new PdfExtGState { SoftMask = mask });
        var again = cache.GetGraphicsState(new PdfExtGState { SoftMask = mask });
        Assert.Throws<FormatException>(() => cache.GetGraphicsState(new PdfExtGState { SoftMask = flaky }));
        var objectsAfterFailure = objects.Objects.Count;
        fail = false;
        var recovered = cache.GetGraphicsState(new PdfExtGState { SoftMask = flaky });

        // Assert: group (1) then state (2) shared; nothing added by the failure; then group (3) and state (4)
        Assert.Equal(new PdfReference(2, 0), state);
        Assert.Equal(state, again);
        Assert.Equal(2, objectsAfterFailure);
        Assert.Equal(new PdfReference(4, 0), recovered);
        Assert.IsType<PdfStream>(objects.Objects[0]);
        Assert.IsType<PdfStream>(objects.Objects[2]);
    }

    /// <summary>
    ///     Creates a cache over a collector that also discards objects.
    /// </summary>
    /// <param name="objects">The collector.</param>
    /// <returns>The cache.</returns>
    private static DocumentResourceCache CreateRollbackCache(TestImageCollector objects) =>
        new(objects.Add, new TestObjectResolver(), objects.Discard);

    /// <summary>
    ///     Draws a font, an image, a shading, a shading pattern, a nested tiling pattern, and a nested soft mask on a
    ///     builder, the resources of a callback that has used the document before it fails.
    /// </summary>
    /// <param name="builder">The builder of the callback.</param>
    /// <param name="font">The font to select.</param>
    private static void DrawEverything(PdfContentBuilder builder, PdfFont font)
    {
        var box = PdfRectangle.FromSize(0, 0, 4, 4);
        var shading = PdfShading.Axial((0, 0), (4, 0), [new PdfGradientStop(0, PdfColor.FromRgb(1, 0, 0)), new PdfGradientStop(1, PdfColor.FromRgb(0, 0, 1))]);
        builder.BeginText().SetFont(font, 9).EndText();
        builder.DrawImage(PdfImage.FromPixels([1], 1, 1, PdfPixelFormat.Gray8), 0, 0, 2, 2);
        builder.SetFillShading(shading).Rectangle(0, 0, 2, 2).Fill();
        builder.SetFillPattern(PdfTilingPattern.Colored(box, inner => inner.Rectangle(0, 0, 1, 1).Fill())).Rectangle(0, 0, 2, 2).Fill();
        builder.SetGraphicsState(new PdfExtGState { SoftMask = PdfSoftMaskDefinition.Alpha(box, group => group.Rectangle(0, 0, 1, 1).Fill()) });
    }

    /// <summary>
    ///     Proves that a tiling pattern whose cell draws a font, an image, a shading, a shading pattern, a nested tiling
    ///     pattern, and a nested soft mask and then fails leaves nothing behind: every object it added is discarded, no
    ///     cache entry is left (a retry draws and adds everything again, and the completion of fonts does not see the
    ///     font), and the original exception propagates.
    /// </summary>
    [Fact]
    public void DocumentResourceCache_GetTilingPattern_CallbackDrawsThenThrows_RollsBackObjectsAndEntries()
    {
        // Arrange: a cell that fails once after it drew everything
        var objects = new TestImageCollector();
        var cache = CreateRollbackCache(objects);
        var log = new List<string>();
        var font = new CompletingFont("Cell", log);
        var fail = true;
        var pattern = PdfTilingPattern.Colored(PdfRectangle.FromSize(0, 0, 8, 8), cell =>
        {
            DrawEverything(cell, font);
            if (fail)
            {
                throw new FormatException("callback");
            }
        });

        // Act: the failed call, and what the document keeps of it
        Assert.Throws<FormatException>(() => cache.GetTilingPattern(pattern, PdfMatrix.Identity));
        var addedByFailure = objects.Objects.Count;
        var liveAfterFailure = objects.LiveCount;
        cache.CompleteFonts((_, _) => { });

        // Assert: objects were added, all of them discarded, and the font is not completed
        Assert.True(addedByFailure >= 6);
        Assert.Equal(0, liveAfterFailure);
        Assert.Empty(log);

        // Act: the retry with a callback that works
        fail = false;
        var reference = cache.GetTilingPattern(pattern, PdfMatrix.Identity);
        cache.CompleteFonts((_, _) => { });

        // Assert: everything was added again, with new numbers, and is live; the font is completed once
        Assert.True(objects.Objects.Count > addedByFailure);
        Assert.Equal(objects.Objects.Count - addedByFailure, objects.LiveCount);
        Assert.True(reference.Id.Number > addedByFailure);
        Assert.Equal(["Cell"], log);
    }

    /// <summary>
    ///     Proves that a soft mask whose group callback draws a font, an image, a shading, a shading pattern, a nested
    ///     tiling pattern, and a nested soft mask and then fails leaves nothing behind, and that a retry draws the group
    ///     again.
    /// </summary>
    [Fact]
    public void DocumentResourceCache_GetSoftMaskGroup_CallbackDrawsThenThrows_RollsBackObjectsAndEntries()
    {
        // Arrange: a group that fails once after it drew everything
        var objects = new TestImageCollector();
        var cache = CreateRollbackCache(objects);
        var log = new List<string>();
        var font = new CompletingFont("Group", log);
        var fail = true;
        var calls = 0;
        var mask = PdfSoftMaskDefinition.Alpha(PdfRectangle.FromSize(0, 0, 8, 8), group =>
        {
            calls++;
            DrawEverything(group, font);
            if (fail)
            {
                throw new FormatException("callback");
            }
        });

        // Act: the failed call
        Assert.Throws<FormatException>(() => cache.GetSoftMaskGroup(mask));
        var addedByFailure = objects.Objects.Count;
        var liveAfterFailure = objects.LiveCount;
        cache.CompleteFonts((_, _) => { });

        // Assert: objects were added, all of them discarded, and the font is not completed
        Assert.True(addedByFailure >= 6);
        Assert.Equal(0, liveAfterFailure);
        Assert.Empty(log);

        // Act: the retry calls the callback again
        fail = false;
        var reference = cache.GetSoftMaskGroup(mask);
        cache.CompleteFonts((_, _) => { });

        // Assert
        Assert.Equal(2, calls);
        Assert.True(reference.Id.Number > addedByFailure);
        Assert.Equal(objects.Objects.Count - addedByFailure, objects.LiveCount);
        Assert.Equal(["Group"], log);
    }

    /// <summary>
    ///     Proves that when the callback of an inner pattern fails and the outer callback catches the failure, only the
    ///     inner part is rolled back: what the outer callback added before and after stays.
    /// </summary>
    [Fact]
    public void DocumentResourceCache_GetTilingPattern_InnerFailureCaughtByOuterCallback_OnlyInnerRolledBack()
    {
        // Arrange: an outer cell that draws an image, uses an inner pattern that fails after drawing an image, catches
        // the failure, and draws another image
        var objects = new TestImageCollector();
        var cache = CreateRollbackCache(objects);
        var box = PdfRectangle.FromSize(0, 0, 8, 8);
        var inner = PdfTilingPattern.Colored(box, cell =>
        {
            cell.DrawImage(PdfImage.FromPixels([2], 1, 1, PdfPixelFormat.Gray8), 0, 0, 1, 1);
            throw new FormatException("inner");
        });
        var outer = PdfTilingPattern.Colored(box, cell =>
        {
            cell.DrawImage(PdfImage.FromPixels([1], 1, 1, PdfPixelFormat.Gray8), 0, 0, 1, 1);
            try
            {
                cell.SetFillPattern(inner);
            }
            catch (FormatException)
            {
                // The outer callback goes on without the inner pattern
            }

            cell.DrawImage(PdfImage.FromPixels([3], 1, 1, PdfPixelFormat.Gray8), 0, 0, 1, 1);
        });

        // Act
        var reference = cache.GetTilingPattern(outer, PdfMatrix.Identity);

        // Assert: objects 1 (image), 2 (inner image, discarded), 3 (image), and 4 (the pattern stream)
        Assert.Equal(4, objects.Objects.Count);
        Assert.Equal([2], objects.Discarded.Order());
        Assert.Equal(new PdfReference(4, 0), reference);
    }

    /// <summary>
    ///     Proves that when the outer callback fails after an inner pattern succeeded, everything is rolled back, the
    ///     inner success included, and the inner pattern is drawn again by a later use.
    /// </summary>
    [Fact]
    public void DocumentResourceCache_GetTilingPattern_OuterFailureAfterInnerSuccess_RollsBackInner()
    {
        // Arrange: an inner pattern that works, and an outer cell that uses it and then fails once
        var objects = new TestImageCollector();
        var cache = CreateRollbackCache(objects);
        var box = PdfRectangle.FromSize(0, 0, 8, 8);
        var innerCalls = 0;
        var inner = PdfTilingPattern.Colored(box, cell =>
        {
            innerCalls++;
            cell.DrawImage(PdfImage.FromPixels([2], 1, 1, PdfPixelFormat.Gray8), 0, 0, 1, 1);
        });
        var fail = true;
        var outer = PdfTilingPattern.Colored(box, cell =>
        {
            cell.SetFillPattern(inner);
            if (fail)
            {
                throw new FormatException("outer");
            }
        });

        // Act: the failed outer call, then the inner pattern on its own and the outer one again
        Assert.Throws<FormatException>(() => cache.GetTilingPattern(outer, PdfMatrix.Identity));
        var liveAfterFailure = objects.LiveCount;
        cache.GetTilingPattern(inner, PdfMatrix.Identity);

        // Assert: nothing was live after the failure, and the inner pattern was drawn again (two draws in all)
        Assert.Equal(0, liveAfterFailure);
        Assert.Equal(2, innerCalls);
        Assert.Equal(2, objects.LiveCount);
        fail = false;
        cache.GetTilingPattern(outer, PdfMatrix.Identity);
        Assert.Equal(2, innerCalls);
        Assert.Equal(3, objects.LiveCount);
    }

    /// <summary>
    ///     Proves that a failed callback keeps what was added before the call: an image and a font that were already in the
    ///     document are neither discarded nor forgotten.
    /// </summary>
    [Fact]
    public void DocumentResourceCache_GetTilingPattern_ObjectsAddedBeforeTheCall_AreKept()
    {
        // Arrange: an image and a font cached first, then a cell that uses both and a new image and fails
        var objects = new TestImageCollector();
        var cache = CreateRollbackCache(objects);
        var image = PdfImage.FromPixels([1], 1, 1, PdfPixelFormat.Gray8);
        var imageReference = cache.GetImage(image);
        var font = cache.GetFont(PdfStandardFont.Courier);
        var pattern = PdfTilingPattern.Colored(PdfRectangle.FromSize(0, 0, 8, 8), cell =>
        {
            cell.DrawImage(image, 0, 0, 1, 1);
            cell.BeginText().SetFont(PdfStandardFont.Courier, 9).EndText();
            cell.DrawImage(PdfImage.FromPixels([2], 1, 1, PdfPixelFormat.Gray8), 0, 0, 1, 1);
            throw new FormatException("callback");
        });

        // Act
        Assert.Throws<FormatException>(() => cache.GetTilingPattern(pattern, PdfMatrix.Identity));

        // Assert: the earlier image and font are live and cached; only the new image was discarded
        Assert.Equal(2, objects.LiveCount);
        Assert.Equal([3], objects.Discarded.Order());
        Assert.Equal(imageReference, cache.GetImage(image));
        Assert.Same(font, cache.GetFont(PdfStandardFont.Courier));
        Assert.Equal(3, objects.Objects.Count);
    }

    /// <summary>
    ///     Proves that a cell that uses its own pattern after it drew leaves nothing behind: the refusal is a failure of
    ///     the callback like any other.
    /// </summary>
    [Fact]
    public void DocumentResourceCache_GetTilingPattern_CycleRefusal_LeavesNothing()
    {
        // Arrange: a cell that draws an image and then uses its own pattern
        var objects = new TestImageCollector();
        var cache = CreateRollbackCache(objects);
        PdfTilingPattern? self = null;
        self = PdfTilingPattern.Colored(PdfRectangle.FromSize(0, 0, 8, 8), cell =>
        {
            cell.DrawImage(PdfImage.FromPixels([1], 1, 1, PdfPixelFormat.Gray8), 0, 0, 1, 1);
            cell.SetFillPattern(self!);
        });

        // Act and assert: refused, and nothing is live
        Assert.Throws<InvalidOperationException>(() => cache.GetTilingPattern(self, PdfMatrix.Identity));
        Assert.Single(objects.Objects);
        Assert.Equal(0, objects.LiveCount);
    }

    /// <summary>
    ///     Proves that without a discard callback (the default) a failed callback rolls back the cache entries only: the
    ///     objects stay in the document, and a retry adds new ones.
    /// </summary>
    [Fact]
    public void DocumentResourceCache_GetTilingPattern_DiscardMissing_RollsBackEntriesOnly()
    {
        // Arrange: a cache without a discard callback and a cell that draws an image and fails once
        var objects = new TestImageCollector();
        var cache = new DocumentResourceCache(objects.Add, new TestObjectResolver());
        var image = PdfImage.FromPixels([1], 1, 1, PdfPixelFormat.Gray8);
        var fail = true;
        var pattern = PdfTilingPattern.Colored(PdfRectangle.FromSize(0, 0, 8, 8), cell =>
        {
            cell.DrawImage(image, 0, 0, 1, 1);
            if (fail)
            {
                throw new FormatException("callback");
            }
        });

        // Act
        Assert.Throws<FormatException>(() => cache.GetTilingPattern(pattern, PdfMatrix.Identity));
        fail = false;
        cache.GetTilingPattern(pattern, PdfMatrix.Identity);

        // Assert: the image of the failed attempt stayed, and the retry added the image (its entry was rolled back) and the stream
        Assert.Equal(3, objects.Objects.Count);
        Assert.Empty(objects.Discarded);
    }

    /// <summary>
    ///     Proves that when the document is disposed in the middle of a callback, the original
    ///     <see cref="ObjectDisposedException"/> propagates, the objects that were added are discarded, and no secondary
    ///     exception hides it.
    /// </summary>
    [Fact]
    public void DocumentResourceCache_GetTilingPattern_DocumentDisposedInCallback_OriginalExceptionPropagates()
    {
        // Arrange: an add callback that works twice and then reports a disposed document, and a discard that is a no-op
        var objects = new TestImageCollector();
        var cache = new DocumentResourceCache(
            value => objects.Objects.Count >= 2 ? throw new ObjectDisposedException("document") : objects.Add(value),
            new TestObjectResolver(),
            objects.Discard);
        var pattern = PdfTilingPattern.Colored(PdfRectangle.FromSize(0, 0, 8, 8), cell =>
        {
            cell.DrawImage(PdfImage.FromPixels([1], 1, 1, PdfPixelFormat.Gray8), 0, 0, 1, 1);
            cell.DrawImage(PdfImage.FromPixels([2], 1, 1, PdfPixelFormat.Gray8), 0, 0, 1, 1);
            cell.DrawImage(PdfImage.FromPixels([3], 1, 1, PdfPixelFormat.Gray8), 0, 0, 1, 1);
        });

        // Act and assert: the original exception, and the two images that were added are discarded
        Assert.Throws<ObjectDisposedException>(() => cache.GetTilingPattern(pattern, PdfMatrix.Identity));
        Assert.Equal(2, objects.Objects.Count);
        Assert.Equal(0, objects.LiveCount);
    }

    /// <summary>
    ///     Proves that the stream content target hands the finished content and its own resource dictionary (empty when
    ///     nothing was registered) to its delegate once, never touches the resources of the document's other targets,
    ///     and refuses null arguments.
    /// </summary>
    [Fact]
    public void ResourceRegistry_StreamContentTarget_FinishedContent_HandedToStoreWithOwnResources()
    {
        // Arrange: a cache and two targets that capture what they store, one that registers a font
        var cache = new DocumentResourceCache(new TestImageCollector().Add, new TestObjectResolver());
        var stored = new List<(PdfDictionary Resources, byte[] Content)>();
        var used = new StreamContentTarget(cache, (resources, content) => stored.Add((resources, content)));
        var unused = new StreamContentTarget(cache, (resources, content) => stored.Add((resources, content)));

        // Act: draw text on one, a rectangle on the other
        new PdfContentBuilder(used).BeginText().SetFont(PdfStandardFont.Courier, 9).ShowText("a").EndText().Finish();
        new PdfContentBuilder(unused).Rectangle(0, 0, 1, 1).Fill().Finish();

        // Assert: each stored once with its own resources; the owner is the target itself, shared by no page
        Assert.Equal(2, stored.Count);
        Assert.Single(Assert.IsType<PdfDictionary>(stored[0].Resources["Font"]));
        Assert.Empty(stored[1].Resources);
        Assert.Same(used, used.Owner);
        Assert.Same(cache, used.ResourceCache);
        Assert.Same(used.GetResources(), used.GetResources());
        Assert.Throws<ArgumentNullException>(() => new StreamContentTarget(null!, (_, _) => { }));
        Assert.Throws<ArgumentNullException>(() => new StreamContentTarget(cache, null!));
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
