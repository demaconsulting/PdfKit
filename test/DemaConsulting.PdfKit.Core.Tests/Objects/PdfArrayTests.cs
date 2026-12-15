using DemaConsulting.PdfKit.Core.Tests.TestSupport;
using DemaConsulting.PdfKit.Objects;

namespace DemaConsulting.PdfKit.Core.Tests.Objects;

/// <summary>
///     Unit tests for the PdfArray unit.
/// </summary>
public class PdfArrayTests
{
    /// <summary>
    ///     Proves that appended elements keep their order.
    /// </summary>
    [Fact]
    public void PdfArray_Add_Elements_PreservesOrder()
    {
        // Arrange: three distinct elements
        PdfObject first = new PdfInteger(1);
        PdfObject second = PdfNames.Type;
        PdfObject third = PdfNull.Instance;

        // Act: append them with a collection initializer
        var array = new PdfArray { first, second, third };

        // Assert: count, indexing, and enumeration follow insertion order
        Assert.Equal(3, array.Count);
        Assert.Same(second, array[1]);
        Assert.Equal([first, second, third], array.ToList());
        Assert.False(array.IsReadOnly);
    }

    /// <summary>
    ///     Proves that the sequence constructor copies the elements, so later changes to the source do not
    ///     affect the array.
    /// </summary>
    [Fact]
    public void PdfArray_Constructor_Sequence_CopiesElements()
    {
        // Arrange: a source list
        var source = new List<PdfObject> { new PdfInteger(1), new PdfInteger(2) };

        // Act: build the array, then change the source
        var array = new PdfArray(source);
        source.Clear();

        // Assert: the array keeps its own elements
        Assert.Equal(2, array.Count);
    }

    /// <summary>
    ///     Proves that elements can be inserted, replaced, found, and removed.
    /// </summary>
    [Fact]
    public void PdfArray_Mutation_InsertReplaceRemove_UpdatesElements()
    {
        // Arrange: an array of two integers
        var one = new PdfInteger(1);
        var two = new PdfInteger(2);
        var array = new PdfArray { one, two };
        var inserted = new PdfReal(1.5);

        // Act: insert in the middle, replace the last element, and remove the first
        array.Insert(1, inserted);
        array[2] = PdfBoolean.True;
        var removed = array.Remove(one);
        var missing = array.Remove(two);
        var containsInserted = array.Contains(inserted);

        // Assert: the array reflects every change
        Assert.True(removed);
        Assert.False(missing);
        Assert.Equal([inserted, PdfBoolean.True], array.ToList());
        Assert.Equal(1, array.IndexOf(PdfBoolean.True));
        Assert.True(containsInserted);
        Assert.Equal(-1, array.IndexOf(two));
    }

    /// <summary>
    ///     Proves that elements can be removed by index, cleared, and copied out.
    /// </summary>
    [Fact]
    public void PdfArray_Mutation_RemoveAtClearCopyTo_UpdatesElements()
    {
        // Arrange: an array of three elements and a destination buffer
        var array = new PdfArray { new PdfInteger(1), new PdfInteger(2), new PdfInteger(3) };
        var buffer = new PdfObject[3];

        // Act: remove the middle element, copy, then clear
        array.RemoveAt(1);
        array.CopyTo(buffer, 1);
        var countBeforeClear = array.Count;
        array.Clear();

        // Assert: the copy holds the remaining elements and the array is empty afterwards
        Assert.Equal(2, countBeforeClear);
        Assert.Null(buffer[0]);
        Assert.Equal(1, ((PdfInteger)buffer[1]).Value);
        Assert.Equal(3, ((PdfInteger)buffer[2]).Value);
        Assert.Empty(array);
    }

    /// <summary>
    ///     Proves that null elements are rejected on every path that adds an element.
    /// </summary>
    [Fact]
    public void PdfArray_NullElement_AnyPath_ThrowsArgumentNullException()
    {
        // Arrange: an array with one element
        var array = new PdfArray { PdfNull.Instance };

        // Act / Assert: add, insert, set, and the sequence constructor all reject null
        Assert.Throws<ArgumentNullException>(() => array.Add(null!));
        Assert.Throws<ArgumentNullException>(() => array.Insert(0, null!));
        Assert.Throws<ArgumentNullException>(() => array[0] = null!);
        Assert.Throws<ArgumentNullException>(() => new PdfArray([PdfNull.Instance, null!]));
        Assert.Throws<ArgumentNullException>(() => new PdfArray(null!));
        Assert.Single(array);
    }

    /// <summary>
    ///     Proves that typed access returns an element of the requested type.
    /// </summary>
    [Fact]
    public void PdfArray_Get_MatchingType_ReturnsElement()
    {
        // Arrange: an array holding a number
        var number = new PdfReal(2.5);
        var array = new PdfArray { number };

        // Act: read it as a number
        var result = array.Get<PdfNumber>(0);

        // Assert: the element is returned
        Assert.Same(number, result);
    }

    /// <summary>
    ///     Proves that typed access returns null for another type or an index out of range.
    /// </summary>
    [Fact]
    public void PdfArray_Get_OtherTypeOrOutOfRange_ReturnsNull()
    {
        // Arrange: an array holding a name
        var array = new PdfArray { PdfNames.Type };

        // Act: read with the wrong type and with bad indexes
        var wrongType = array.Get<PdfDictionary>(0);
        var negative = array.Get<PdfName>(-1);
        var tooLarge = array.Get<PdfName>(1);

        // Assert: all are null
        Assert.Null(wrongType);
        Assert.Null(negative);
        Assert.Null(tooLarge);
    }

    /// <summary>
    ///     Proves that typed access follows a reference only when a resolver is given.
    /// </summary>
    [Fact]
    public void PdfArray_Get_ReferenceElement_FollowsOnlyWithResolver()
    {
        // Arrange: an array holding a reference to a dictionary
        var resolver = new TestObjectResolver();
        var target = new PdfDictionary();
        var reference = resolver.Add(5, target);
        var array = new PdfArray { reference };

        // Act: read with and without a resolver
        var resolved = array.Get<PdfDictionary>(0, resolver);
        var unresolved = array.Get<PdfReference>(0);
        var notDictionary = array.Get<PdfDictionary>(0);

        // Assert: only the resolver path reaches the target
        Assert.Same(target, resolved);
        Assert.Same(reference, unresolved);
        Assert.Null(notDictionary);
    }

    /// <summary>
    ///     Proves that the diagnostic text summarizes the array without formatting its elements.
    /// </summary>
    [Fact]
    public void PdfArray_ToString_SelfContainingArray_ReturnsCount()
    {
        // Arrange: an array that contains itself
        var array = new PdfArray();
        array.Add(array);

        // Act: format it
        var text = array.ToString();

        // Assert: the summary is returned without endless recursion
        Assert.Equal("[1 elements]", text);
    }

    /// <summary>
    ///     Proves that every member that changes the elements sets the modification flag.
    /// </summary>
    /// <param name="mutator">The member exercised.</param>
    [Theory]
    [InlineData("Add")]
    [InlineData("Insert")]
    [InlineData("Indexer")]
    [InlineData("Remove")]
    [InlineData("RemoveAt")]
    [InlineData("Clear")]
    [InlineData("CollectionAdd")]
    [InlineData("CollectionRemove")]
    public void PdfArray_ModificationFlag_EachMutator_SetsFlag(string mutator)
    {
        // Arrange: a two-element array marked as the unchanged baseline
        var one = new PdfInteger(1);
        var array = new PdfArray { one, new PdfInteger(2) };
        array.MarkUnmodified();
#pragma warning disable CA1859 // The interface type is the point: the collection members are the paths under test
        var collection = (ICollection<PdfObject>)array;
#pragma warning restore CA1859

        // Act: change the array through the member
        switch (mutator)
        {
            case "Add": array.Add(PdfNull.Instance); break;
            case "Insert": array.Insert(0, PdfNull.Instance); break;
            case "Indexer": array[1] = PdfNull.Instance; break;
            case "Remove": array.Remove(one); break;
            case "RemoveAt": array.RemoveAt(0); break;
            case "Clear": array.Clear(); break;
            case "CollectionAdd": collection.Add(PdfNull.Instance); break;
            default: collection.Remove(one); break;
        }

        // Assert: the change is flagged
        Assert.True(array.IsModified);
    }

    /// <summary>
    ///     Proves that a new array with elements is modified, that marking it unmodified clears the flag, and that
    ///     reads and changes that change nothing leave the flag clear.
    /// </summary>
    [Fact]
    public void PdfArray_ModificationFlag_ReadsAndNoOpChanges_LeaveFlagClear()
    {
        // Arrange: a new array with one element, and a new empty array
        var array = new PdfArray { new PdfInteger(1) };
        var empty = new PdfArray();
        var createdModified = array.IsModified;

        // Act: mark the baseline, then read and make changes that change nothing
        array.MarkUnmodified();
        _ = array[0];
        _ = array.Get<PdfInteger>(0);
        _ = array.Contains(PdfNull.Instance);
        _ = array.IndexOf(PdfNull.Instance);
        _ = array.Remove(PdfNull.Instance);
        _ = array.ToList();
        empty.Clear();

        // Assert: only the new array with elements started modified
        Assert.True(createdModified);
        Assert.False(array.IsModified);
        Assert.False(empty.IsModified);
    }

    /// <summary>
    ///     Proves that assigning the element an index already holds leaves the modification flag clear, while an
    ///     equal but different instance still counts as a change and an invalid index is still refused.
    /// </summary>
    [Fact]
    public void PdfArray_Indexer_SameReference_LeavesFlagClear()
    {
        // Arrange: two one-element arrays holding the same element, marked as the unchanged baseline
        var element = new PdfName("Page");
        var same = new PdfArray { element };
        var replaced = new PdfArray { element };
        same.MarkUnmodified();
        replaced.MarkUnmodified();
        var equal = new PdfName("Page");

        // Act: assign the same instance to one, and an equal but different instance to the other
        same[0] = element;
        replaced[0] = equal;

        // Assert: the same instance changed nothing; the different instance is a change and is stored
        Assert.False(same.IsModified);
        Assert.Equal(element, equal);
        Assert.True(replaced.IsModified);
        Assert.Same(equal, replaced[0]);
        Assert.Throws<ArgumentOutOfRangeException>(() => same[1] = element);
    }
}
