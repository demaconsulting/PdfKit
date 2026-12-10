using DemaConsulting.PdfKit.Objects;
using DemaConsulting.PdfKit.StructureWriting;

namespace DemaConsulting.PdfKit.Core.Tests.StructureWriting;

/// <summary>
///     Unit tests for the StructureBookkeeper unit.
/// </summary>
/// <remarks>
///     The bookkeeper is tested on its own with in-memory callbacks that add and replace objects, so it needs no document.
/// </remarks>
public class StructureBookkeeperTests
{
    /// <summary>
    ///     The objects the callbacks of a test added or replaced, by number.
    /// </summary>
    private readonly Dictionary<int, PdfObject> _objects = [];

    /// <summary>
    ///     Adds an object under the next number.
    /// </summary>
    /// <param name="value">The object.</param>
    /// <returns>The reference.</returns>
    private PdfReference Add(PdfObject value)
    {
        var number = _objects.Count + 1;
        _objects[number] = value;
        return new PdfReference(new PdfObjectId(number, 0));
    }

    /// <summary>
    ///     Replaces an object.
    /// </summary>
    /// <param name="id">The identity.</param>
    /// <param name="value">The object.</param>
    private void Set(PdfObjectId id, PdfObject value) => _objects[id.Number] = value;

    /// <summary>
    ///     Proves that keys are handed out from the start key, once per owner, shared by owners that are the same
    ///     object, and that MCIDs are the positions in the owner's element list.
    /// </summary>
    [Fact]
    public void StructureBookkeeper_GetOrAdd_OwnersGetSequentialKeysOnce()
    {
        // Arrange: a bookkeeper that starts at key 5
        var bookkeeper = new StructureBookkeeper(new Dictionary<long, PdfObject>(), 5);
        var firstOwner = new object();
        var secondOwner = new object();

        // Act
        var first = bookkeeper.GetOrAdd(firstOwner, firstOwner);
        var second = bookkeeper.GetOrAdd(secondOwner, secondOwner);
        var again = bookkeeper.GetOrAdd(firstOwner, firstOwner);
        first.Elements.Add(new PdfReference(new PdfObjectId(1, 0)));

        // Assert
        Assert.Equal((5L, 6L), (first.Key, second.Key));
        Assert.Same(first, again);
        Assert.Same(first, bookkeeper.Find(firstOwner));
        Assert.Null(bookkeeper.Find(new object()));
        Assert.Equal(7, bookkeeper.NextKey);
        Assert.Equal([first, second], bookkeeper.Owners);
        Assert.Equal(7L, bookkeeper.AddAnnotation(new PdfReference(new PdfObjectId(2, 0))));
        Assert.Equal(8, bookkeeper.NextKey);
    }

    /// <summary>
    ///     Proves that no key is handed out from the largest possible one on: an allocation is refused before anything is
    ///     recorded, instead of wrapping to a negative or repeated key.
    /// </summary>
    [Fact]
    public void StructureBookkeeper_KeyAllocation_AtInt64Boundary_RefusedWithoutChange()
    {
        // Arrange: a bookkeeper with one key left below the maximum, and one that starts at the maximum
        var nearEnd = new StructureBookkeeper(new Dictionary<long, PdfObject>(), long.MaxValue - 1);
        var atEnd = new StructureBookkeeper(
            new Dictionary<long, PdfObject> { [long.MaxValue] = new PdfReference(new PdfObjectId(1, 0)) },
            long.MaxValue);
        var owner = new object();

        // Act / Assert: the last free key is handed out once, then nothing; the NextKey never wraps
        Assert.Equal(long.MaxValue - 1, nearEnd.GetOrAdd(owner, owner).Key);
        Assert.Equal(long.MaxValue, nearEnd.NextKey);
        var another = new object();
        Assert.Throws<InvalidOperationException>(() => nearEnd.GetOrAdd(another, another));
        Assert.Throws<InvalidOperationException>(() => nearEnd.AddAnnotation(new PdfReference(new PdfObjectId(2, 0))));
        Assert.Null(nearEnd.Find(another));
        Assert.Single(nearEnd.Owners);
        Assert.Equal(long.MaxValue, nearEnd.NextKey);

        // Assert: a tree that already uses the maximum key has none left
        Assert.Throws<InvalidOperationException>(() => atEnd.GetOrAdd(owner, owner));
        Assert.Throws<InvalidOperationException>(() => atEnd.AddAnnotation(new PdfReference(new PdfObjectId(2, 0))));
        Assert.Empty(atEnd.Owners);
        Assert.Equal(long.MaxValue, atEnd.NextKey);
    }

    /// <summary>
    ///     Proves that the parent tree holds the existing entries as they were, the annotation entries, and an array of
    ///     elements for each owner, in key order.
    /// </summary>
    [Fact]
    public void StructureBookkeeper_WriteParentTree_ExistingAnnotationAndOwnerEntries()
    {
        // Arrange: an existing entry at key 2, then an owner and an annotation
        var existing = new PdfReference(new PdfObjectId(90, 0));
        var bookkeeper = new StructureBookkeeper(new Dictionary<long, PdfObject> { [2] = existing }, 3);
        var owner = new object();
        var entry = bookkeeper.GetOrAdd(owner, owner);
        var element = new PdfReference(new PdfObjectId(7, 0));
        entry.Elements.Add(element);
        entry.Elements.Add(element);
        var annotationKey = bookkeeper.AddAnnotation(element);

        // Act
        var root = bookkeeper.WriteParentTree(Add, Set);

        // Assert: one leaf root with the three pairs in key order
        var nums = Assert.IsType<PdfArray>(Assert.IsType<PdfDictionary>(_objects[root.Id.Number])["Nums"]);
        Assert.Equal([2L, 3L, annotationKey], new[] { 0, 2, 4 }.Select(index => ((PdfInteger)nums[index]).Value));
        Assert.Equal(existing, nums[1]);
        Assert.Equal(2, Assert.IsType<PdfArray>(nums[3]).Count);
        Assert.Equal(element, nums[5]);
    }

    /// <summary>
    ///     Proves that writing the tree again replaces the objects of the first write, in the same places,
    ///     and adds none.
    /// </summary>
    [Fact]
    public void StructureBookkeeper_WriteParentTree_WrittenAgain_ReusesObjects()
    {
        // Arrange: enough annotations for a two-level tree
        var bookkeeper = new StructureBookkeeper(new Dictionary<long, PdfObject>(), 0);
        for (var index = 0; index < 100; index++)
        {
            bookkeeper.AddAnnotation(new PdfReference(new PdfObjectId(index + 1, 0)));
        }

        // Act: write twice
        var first = bookkeeper.WriteParentTree(Add, Set);
        var count = _objects.Count;
        var second = bookkeeper.WriteParentTree(Add, Set);

        // Assert: the same objects, none added
        Assert.Equal(first, second);
        Assert.Equal(count, _objects.Count);
        Assert.Equal(5, count);
    }
}
