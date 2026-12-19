using DemaConsulting.PdfKit.Objects;

namespace DemaConsulting.PdfKit.Core.Tests.Document;

/// <summary>
///     Unit tests for the <see cref="ChangeTracker"/> class.
/// </summary>
/// <remarks>
///     The tracker is tested on its own with object-model values built in the test; its only dependencies are the
///     Objects units, whose containers carry the modification flags it reads and clears.
/// </remarks>
public class ChangeTrackerTests
{
    /// <summary>
    ///     Proves that added objects receive consecutive numbers from the first free number with generation 0,
    ///     and are returned by lookup.
    /// </summary>
    [Fact]
    public void ChangeTracker_Add_NewObjects_AllocatesConsecutiveNumbers()
    {
        // Arrange: a tracker for a file that uses numbers up to 9
        var tracker = new ChangeTracker(10);
        var first = new PdfDictionary();
        var second = new PdfArray();

        // Act: add two objects
        var firstReference = tracker.Add(first);
        var secondReference = tracker.Add(second);

        // Assert: numbers 10 and 11, found by lookup
        Assert.Equal(new PdfObjectId(10, 0), firstReference.Id);
        Assert.Equal(new PdfObjectId(11, 0), secondReference.Id);
        Assert.True(tracker.TryGet(firstReference.Id, out var found));
        Assert.Same(first, found);
        Assert.Equal(12, tracker.NextNumber);
        Assert.Equal(2, tracker.Count);
    }

    /// <summary>
    ///     Proves that a set object replaces any generation of its number, moves the allocation past it, and
    ///     leaves other numbers to the loaded file.
    /// </summary>
    [Fact]
    public void ChangeTracker_Set_ReplacedObject_HidesOtherGenerations()
    {
        // Arrange: a tracker and a replacement for object 50, generation 2
        var tracker = new ChangeTracker(5);
        var replacement = new PdfInteger(7);

        // Act: set it
        tracker.Set(new PdfObjectId(50, 2), replacement);

        // Assert: the same generation finds it, another generation is null, other numbers are not decided
        Assert.True(tracker.TryGet(new PdfObjectId(50, 2), out var same));
        Assert.Same(replacement, same);
        Assert.True(tracker.TryGet(new PdfObjectId(50, 0), out var stale));
        Assert.Same(PdfNull.Instance, stale);
        Assert.False(tracker.TryGet(new PdfObjectId(4, 0), out _));
        Assert.Equal(51, tracker.NextNumber);
    }

    /// <summary>
    ///     Proves that invalid identities and null values are refused.
    /// </summary>
    [Fact]
    public void ChangeTracker_Set_InvalidArguments_Throw()
    {
        // Arrange: a tracker
        var tracker = new ChangeTracker(1);

        // Act / Assert: object 0, the largest number, and null values are refused
        Assert.Throws<ArgumentOutOfRangeException>(() => tracker.Set(new PdfObjectId(0, 0), PdfNull.Instance));
        Assert.Throws<ArgumentOutOfRangeException>(() => tracker.Set(new PdfObjectId(int.MaxValue, 0), PdfNull.Instance));
        Assert.Throws<ArgumentNullException>(() => tracker.Set(new PdfObjectId(1, 0), null!));
        Assert.Throws<ArgumentNullException>(() => tracker.Add(null!));
        Assert.Throws<ArgumentOutOfRangeException>(() => new ChangeTracker(0));
    }

    /// <summary>
    ///     Proves that a first number at or past the largest integer, as for a file that uses object number
    ///     <see cref="int.MaxValue"/>, leaves no number to allocate, so an addition is refused rather than given a
    ///     number below the numbers in use.
    /// </summary>
    [Fact]
    public void ChangeTracker_Constructor_NumberPastMaximum_AddThrowsInvalidOperationException()
    {
        // Arrange: trackers whose first free number is past the largest integer and is the largest integer
        var past = new ChangeTracker(int.MaxValue + 1L);
        var atMaximum = new ChangeTracker(int.MaxValue);

        // Act: attempt an addition to each
        var pastError = Record.Exception(() => past.Add(PdfNull.Instance));
        var atMaximumError = Record.Exception(() => atMaximum.Add(PdfNull.Instance));

        // Assert: both refused, nothing added, and the allocation stays at the reserved largest integer
        Assert.IsType<InvalidOperationException>(pastError);
        Assert.IsType<InvalidOperationException>(atMaximumError);
        Assert.Equal(int.MaxValue, past.NextNumber);
        Assert.Equal(0, past.Count);
        Assert.Equal(0, atMaximum.Count);
    }

    /// <summary>
    ///     Proves that discarding an added object removes it from the lookup and from the changes a save writes, leaves
    ///     the other objects, and does not rewind the allocation, so the next object gets a new number.
    /// </summary>
    [Fact]
    public void ChangeTracker_Discard_AddedObject_RemovedWithoutRewindingNumbers()
    {
        // Arrange: three added objects
        var tracker = new ChangeTracker(5);
        var first = tracker.Add(new PdfInteger(1));
        var second = tracker.Add(new PdfInteger(2));
        var third = tracker.Add(new PdfInteger(3));

        // Act: discard the middle one
        tracker.Discard(second.Id);
        var next = tracker.Add(new PdfInteger(4));
        var changes = tracker.CollectChanges([]);

        // Assert: it no longer resolves or saves, the others do, and its number is not reused
        Assert.False(tracker.TryGet(second.Id, out _));
        Assert.True(tracker.TryGet(first.Id, out _));
        Assert.True(tracker.TryGet(third.Id, out _));
        Assert.Equal(new PdfObjectId(8, 0), next.Id);
        Assert.Equal([5, 7, 8], changes.Select(change => change.Key.Number));
        Assert.Equal(3, tracker.Count);
        Assert.Equal(9, tracker.NextNumber);
    }

    /// <summary>
    ///     Proves that discarding an unknown identity, or an object that was replaced with another generation, changes
    ///     nothing, and that discarding does not throw once the tracker is closed.
    /// </summary>
    [Fact]
    public void ChangeTracker_Discard_UnknownReplacedAndClosed_IgnoredWithoutThrowing()
    {
        // Arrange: an object that Set replaced with generation 2, and an unknown number
        var tracker = new ChangeTracker(1);
        tracker.Set(new PdfObjectId(3, 2), new PdfInteger(3));
        var added = tracker.Add(new PdfInteger(4));

        // Act: discard the unknown number, the other generation, and (after Close) the added object
        tracker.Discard(new PdfObjectId(2, 0));
        tracker.Discard(new PdfObjectId(3, 0));
        var afterIgnored = tracker.Count;
        tracker.Close();
        tracker.Discard(added.Id);

        // Assert: only the closed tracker's discard removed something, and nothing threw
        Assert.Equal(2, afterIgnored);
        Assert.Equal(1, tracker.Count);
        Assert.True(tracker.TryGet(new PdfObjectId(3, 2), out _));
    }

    /// <summary>
    ///     Proves that a closed tracker refuses additions with ObjectDisposedException.
    /// </summary>
    [Fact]
    public void ChangeTracker_Close_LaterAdditions_ThrowObjectDisposedException()
    {
        // Arrange: a closed tracker
        var tracker = new ChangeTracker(1);
        tracker.Close();

        // Act / Assert: both kinds of addition are refused
        Assert.Throws<ObjectDisposedException>(() => tracker.Add(PdfNull.Instance));
        Assert.Throws<ObjectDisposedException>(() => tracker.Set(new PdfObjectId(1, 0), PdfNull.Instance));
    }

    /// <summary>
    ///     Proves that marking clears the flags of every nested direct container, including stream dictionaries,
    ///     and that a later edit anywhere in the direct value is detected.
    /// </summary>
    [Fact]
    public void ChangeTracker_IsModified_NestedEdit_DetectedAfterMarking()
    {
        // Arrange: a dictionary holding an array holding a dictionary, all flagged by construction
        var inner = new PdfDictionary { ["F1"] = new PdfReference(9, 0) };
        var array = new PdfArray([inner]);
        var outer = new PdfDictionary { ["Fonts"] = array };

        // Act: mark it unmodified, then edit the innermost dictionary
        ChangeTracker.MarkUnmodified(outer);
        var afterMarking = ChangeTracker.IsModified(outer);
        inner["F2"] = new PdfReference(10, 0);

        // Assert: clean after marking, modified after the nested edit
        Assert.False(afterMarking);
        Assert.True(ChangeTracker.IsModified(outer));
    }

    /// <summary>
    ///     Proves that a stream's dictionary is covered by marking and detection.
    /// </summary>
    [Fact]
    public void ChangeTracker_IsModified_StreamDictionaryEdit_Detected()
    {
        // Arrange: a stream marked unmodified
        var stream = PdfStream.Create("BT ET"u8);
        stream.Dictionary["Type"] = new PdfName("XObject");
        ChangeTracker.MarkUnmodified(stream);
        var afterMarking = ChangeTracker.IsModified(stream);

        // Act: edit the stream dictionary
        stream.Dictionary["Subtype"] = new PdfName("Form");

        // Assert: detected
        Assert.False(afterMarking);
        Assert.True(ChangeTracker.IsModified(stream));
    }

    /// <summary>
    ///     Proves that references are not followed and that a cyclic direct value ends the walk.
    /// </summary>
    [Fact]
    public void ChangeTracker_IsModified_CyclicValue_Terminates()
    {
        // Arrange: an array that contains itself, marked unmodified, and a scalar
        var array = new PdfArray();
        array.Add(array);
        array.Add(new PdfReference(3, 0));
        ChangeTracker.MarkUnmodified(array);

        // Act: ask whether it was modified
        var modified = ChangeTracker.IsModified(array);

        // Assert: not modified, and scalars are never modified
        Assert.False(modified);
        Assert.False(ChangeTracker.IsModified(new PdfInteger(1)));
    }

    /// <summary>
    ///     Proves that the changes are the overlay objects and the edited loaded objects, in number order, with
    ///     the overlay winning over a loaded object of the same number.
    /// </summary>
    [Fact]
    public void ChangeTracker_CollectChanges_OverlayAndEditedObjects_SortedByNumber()
    {
        // Arrange: loaded objects 1 (edited), 2 (clean), and 3 (edited but replaced), and a new object
        var edited = new PdfDictionary { ["A"] = new PdfInteger(1) };
        var clean = new PdfDictionary { ["B"] = new PdfInteger(2) };
        var replacedLoaded = new PdfDictionary { ["C"] = new PdfInteger(3) };
        ChangeTracker.MarkUnmodified(edited);
        ChangeTracker.MarkUnmodified(clean);
        ChangeTracker.MarkUnmodified(replacedLoaded);
        edited["A"] = new PdfInteger(10);
        replacedLoaded["C"] = new PdfInteger(30);
        var tracker = new ChangeTracker(4);
        var added = tracker.Add(new PdfArray());
        var replacement = new PdfInteger(33);
        tracker.Set(new PdfObjectId(3, 0), replacement);
        KeyValuePair<PdfObjectId, PdfObject>[] loaded =
        [
            KeyValuePair.Create(new PdfObjectId(2, 0), (PdfObject)clean),
            KeyValuePair.Create(new PdfObjectId(3, 0), (PdfObject)replacedLoaded),
            KeyValuePair.Create(new PdfObjectId(1, 0), (PdfObject)edited),
        ];

        // Act: collect the changes
        var changes = tracker.CollectChanges(loaded);

        // Assert: 1, 3 (the replacement), and 4, in order
        Assert.Equal([1, 3, added.Id.Number], changes.Select(change => change.Key.Number));
        Assert.Same(edited, changes[0].Value);
        Assert.Same(replacement, changes[1].Value);
    }
}
