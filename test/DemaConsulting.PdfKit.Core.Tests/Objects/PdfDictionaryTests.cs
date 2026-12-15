using DemaConsulting.PdfKit.Core.Tests.TestSupport;
using DemaConsulting.PdfKit.Objects;

namespace DemaConsulting.PdfKit.Core.Tests.Objects;

/// <summary>
///     Unit tests for the PdfDictionary unit.
/// </summary>
public class PdfDictionaryTests
{
    /// <summary>
    ///     Proves that entries added by name can be read back by name or by text.
    /// </summary>
    [Fact]
    public void PdfDictionary_Add_NewKey_StoresValue()
    {
        // Arrange: an empty dictionary and a value
        var dictionary = new PdfDictionary();
        var value = new PdfInteger(3);

        // Act: add by predefined name and by text
        dictionary.Add(PdfNames.Count, value);
        dictionary.Add("Type", PdfNames.Pages);

        // Assert: both entries are readable through every lookup form
        Assert.Equal(2, dictionary.Count);
        Assert.Same(value, dictionary["Count"]);
        Assert.Same(value, dictionary[PdfNames.Count]);
        Assert.Same(PdfNames.Pages, dictionary.Get(PdfNames.Type));
        Assert.True(dictionary.ContainsKey("Type"));
        Assert.True(dictionary.TryGetValue("Count", out var found));
        Assert.Same(value, found);
        Assert.False(dictionary.IsReadOnly);
    }

    /// <summary>
    ///     Proves that a key read from a file matches the same key given as text.
    /// </summary>
    [Fact]
    public void PdfDictionary_ContainsKey_ParsedName_MatchesTextKey()
    {
        // Arrange: an entry keyed by a name created from bytes, as a parser does
        var dictionary = new PdfDictionary { { PdfName.FromBytes("MediaBox"u8), new PdfArray() } };

        // Act: look it up by text and by predefined name
        var byText = dictionary.ContainsKey("MediaBox");
        var byName = dictionary.TryGetValue(PdfNames.MediaBox, out _);

        // Assert: both lookups find the entry
        Assert.True(byText);
        Assert.True(byName);
    }

    /// <summary>
    ///     Proves that adding a duplicate key is rejected and leaves the dictionary unchanged.
    /// </summary>
    [Fact]
    public void PdfDictionary_Add_DuplicateKey_ThrowsArgumentException()
    {
        // Arrange: a dictionary with one entry
        var dictionary = new PdfDictionary { { "Type", PdfNames.Page } };

        // Act / Assert: the duplicate is rejected and the original value remains
        Assert.Throws<ArgumentException>(() => dictionary.Add(PdfNames.Type, PdfNames.Pages));
        Assert.Single(dictionary);
        Assert.Same(PdfNames.Page, dictionary["Type"]);
    }

    /// <summary>
    ///     Proves that reading a missing key throws through the indexer but returns null or false through the
    ///     lookup methods.
    /// </summary>
    [Fact]
    public void PdfDictionary_Lookup_MissingKey_ReportsAbsence()
    {
        // Arrange: an empty dictionary
        var dictionary = new PdfDictionary();

        // Act / Assert: each lookup form reports the absence in its own way
        Assert.Throws<KeyNotFoundException>(() => dictionary["Missing"]);
        Assert.Null(dictionary.Get("Missing"));
        Assert.False(dictionary.TryGetValue(PdfNames.Root, out var value));
        Assert.Null(value);
        Assert.False(dictionary.ContainsKey(PdfNames.Root));
    }

    /// <summary>
    ///     Proves that entries enumerate in insertion order and replacing a value keeps its position.
    /// </summary>
    [Fact]
    public void PdfDictionary_Enumerate_ReplacedValue_KeepsInsertionOrder()
    {
        // Arrange: entries added in a deliberately non-alphabetical order
        var dictionary = new PdfDictionary
        {
            { "Type", PdfNames.Page },
            { "Parent", new PdfReference(1, 0) },
            { "Contents", new PdfReference(4, 0) },
        };
        var replacement = new PdfReference(9, 0);

        // Act: replace the middle value and add a new key
        dictionary["Parent"] = replacement;
        dictionary[PdfNames.MediaBox] = new PdfArray();

        // Assert: the order is insertion order with the replaced value in place
        Assert.Equal(
            ["Type", "Parent", "Contents", "MediaBox"],
            dictionary.Select(entry => entry.Key.Value).ToList());
        Assert.Equal(["Type", "Parent", "Contents", "MediaBox"], dictionary.Keys.Select(key => key.Value).ToList());
        Assert.Same(replacement, dictionary.Values.ElementAt(1));
    }

    /// <summary>
    ///     Proves that removing an entry keeps the order of the others.
    /// </summary>
    [Fact]
    public void PdfDictionary_Remove_MiddleKey_KeepsOrderOfOthers()
    {
        // Arrange: three entries
        var dictionary = new PdfDictionary
        {
            { "A", new PdfInteger(1) },
            { "B", new PdfInteger(2) },
            { "C", new PdfInteger(3) },
        };

        // Act: remove the middle entry, and try to remove a missing one
        var removed = dictionary.Remove("B");
        var missing = dictionary.Remove(PdfNames.Type);

        // Assert: the remaining entries keep their order
        Assert.True(removed);
        Assert.False(missing);
        Assert.Equal(["A", "C"], dictionary.Keys.Select(key => key.Value).ToList());
    }

    /// <summary>
    ///     Proves that clearing removes every entry and new entries start a fresh order.
    /// </summary>
    [Fact]
    public void PdfDictionary_Clear_NonEmpty_RemovesAllEntries()
    {
        // Arrange: a dictionary with entries
        var dictionary = new PdfDictionary { { "A", PdfNull.Instance }, { "B", PdfNull.Instance } };

        // Act: clear it and add one entry
        dictionary.Clear();
        dictionary.Add("C", PdfNull.Instance);

        // Assert: only the new entry remains
        Assert.Equal(["C"], dictionary.Keys.Select(key => key.Value).ToList());
    }

    /// <summary>
    ///     Proves that null keys and values are rejected.
    /// </summary>
    [Fact]
    public void PdfDictionary_NullKeyOrValue_AnyPath_ThrowsArgumentNullException()
    {
        // Arrange: an empty dictionary
        var dictionary = new PdfDictionary();

        // Act / Assert: every write path rejects null
        Assert.Throws<ArgumentNullException>(() => dictionary.Add(PdfNames.Type, null!));
        Assert.Throws<ArgumentNullException>(() => dictionary.Add((PdfName)null!, PdfNull.Instance));
        Assert.Throws<ArgumentNullException>(() => dictionary["Type"] = null!);
        PdfName nullName = null!;
        Assert.Throws<ArgumentNullException>(() => dictionary[nullName] = PdfNull.Instance);
        Assert.Empty(dictionary);
    }

    /// <summary>
    ///     Proves that the PDF null object is stored as given but is not returned for a specific type.
    /// </summary>
    [Fact]
    public void PdfDictionary_Get_NullValuedEntry_TreatedAsAbsentForSpecificType()
    {
        // Arrange: an entry whose value is the PDF null object
        var dictionary = new PdfDictionary { { "Info", PdfNull.Instance } };

        // Act: read it untyped and typed
        var raw = dictionary.Get("Info");
        var typed = dictionary.Get<PdfDictionary>("Info");
        var asObject = dictionary.Get<PdfObject>("Info");
        var asNull = dictionary.Get<PdfNull>("Info");

        // Assert: the entry exists, typed access reports no dictionary, and only PdfObject/PdfNull see the null
        Assert.Same(PdfNull.Instance, raw);
        Assert.Null(typed);
        Assert.Same(PdfNull.Instance, asObject);
        Assert.Same(PdfNull.Instance, asNull);
    }

    /// <summary>
    ///     Proves that typed access returns a value of the requested type and null for another type.
    /// </summary>
    [Fact]
    public void PdfDictionary_Get_TypedAccess_ReturnsMatchingTypeOnly()
    {
        // Arrange: a dictionary with a number entry
        var dictionary = new PdfDictionary { { PdfNames.Rotate, new PdfInteger(90) } };

        // Act: read it as a number, as an integer, and as a name, plus a missing key
        var asNumber = dictionary.Get<PdfNumber>(PdfNames.Rotate);
        var asInteger = dictionary.Get<PdfInteger>("Rotate");
        var asName = dictionary.Get<PdfName>(PdfNames.Rotate);
        var missing = dictionary.Get<PdfNumber>(PdfNames.Count);

        // Assert: only matching types are returned
        Assert.NotNull(asNumber);
        Assert.Equal(90, asInteger?.Value);
        Assert.Null(asName);
        Assert.Null(missing);
    }

    /// <summary>
    ///     Proves that typed access follows a reference only when a resolver is given, and never consults the
    ///     resolver for a missing entry.
    /// </summary>
    [Fact]
    public void PdfDictionary_Get_ReferenceValue_FollowsOnlyWithResolver()
    {
        // Arrange: an entry referring to a dictionary in the resolver
        var resolver = new TestObjectResolver();
        var pages = new PdfDictionary { { PdfNames.Type, PdfNames.Pages } };
        var reference = resolver.Add(2, pages);
        var catalog = new PdfDictionary { { PdfNames.Pages, reference } };

        // Act: read with and without the resolver, and read a missing entry with the resolver
        var resolved = catalog.Get<PdfDictionary>(PdfNames.Pages, resolver);
        var unresolved = catalog.Get<PdfReference>("Pages");
        var missing = catalog.Get<PdfDictionary>(new PdfName("Outlines"), resolver);

        // Assert: only the resolver path reaches the target, and the missing entry did no lookup
        Assert.Same(pages, resolved);
        Assert.Same(reference, unresolved);
        Assert.Null(missing);
        Assert.Equal(1, resolver.GetObjectCalls);
    }

    /// <summary>
    ///     Proves that the generic collection interface reports and removes exact key-value pairs.
    /// </summary>
    [Fact]
    public void PdfDictionary_CollectionInterface_KeyValuePairs_BehaveAsCollection()
    {
        // Arrange: a dictionary used through its collection interface
        var value = new PdfInteger(1);
#pragma warning disable IDE0028 // The collection interface is the point: its Add is the path under test, not a collection initializer
        ICollection<KeyValuePair<PdfName, PdfObject>> collection = new PdfDictionary();
        collection.Add(new KeyValuePair<PdfName, PdfObject>(PdfNames.Size, value));
        collection.Add(new KeyValuePair<PdfName, PdfObject>(PdfNames.Root, PdfNull.Instance));
#pragma warning restore IDE0028
        var buffer = new KeyValuePair<PdfName, PdfObject>[3];

        // Act: test containment, copy, and remove pairs
        var containsExact = collection.Contains(new KeyValuePair<PdfName, PdfObject>(PdfNames.Size, value));
        var containsOtherValue = collection.Contains(new KeyValuePair<PdfName, PdfObject>(PdfNames.Size, new PdfInteger(1)));
        collection.CopyTo(buffer, 1);
        var removedOther = collection.Remove(new KeyValuePair<PdfName, PdfObject>(PdfNames.Size, PdfNull.Instance));
        var removedExact = collection.Remove(new KeyValuePair<PdfName, PdfObject>(PdfNames.Size, value));

        // Assert: only exact pairs match, and the copy follows insertion order
        Assert.True(containsExact);
        Assert.False(containsOtherValue);
        Assert.Equal(PdfNames.Size, buffer[1].Key);
        Assert.Equal(PdfNames.Root, buffer[2].Key);
        Assert.False(removedOther);
        Assert.True(removedExact);
        Assert.Single(collection);
        Assert.Throws<ArgumentException>(() => collection.CopyTo(new KeyValuePair<PdfName, PdfObject>[1], 1));
    }

    /// <summary>
    ///     Proves that the diagnostic text summarizes the dictionary without formatting its values.
    /// </summary>
    [Fact]
    public void PdfDictionary_ToString_SelfContainingDictionary_ReturnsCount()
    {
        // Arrange: a dictionary that contains itself
        var dictionary = new PdfDictionary();
        dictionary.Add("Self", dictionary);

        // Act: format it
        var text = dictionary.ToString();

        // Assert: the summary is returned without endless recursion
        Assert.Equal("<<1 entries>>", text);
    }

    /// <summary>
    ///     Proves that every member that changes the entries sets the modification flag.
    /// </summary>
    /// <param name="mutator">The member exercised.</param>
    [Theory]
    [InlineData("AddName")]
    [InlineData("AddText")]
    [InlineData("IndexerName")]
    [InlineData("IndexerText")]
    [InlineData("IndexerReplace")]
    [InlineData("RemoveName")]
    [InlineData("RemoveText")]
    [InlineData("Clear")]
    [InlineData("CollectionAdd")]
    [InlineData("CollectionRemove")]
    public void PdfDictionary_ModificationFlag_EachMutator_SetsFlag(string mutator)
    {
        // Arrange: a one-entry dictionary marked as the unchanged baseline
        var value = new PdfInteger(1);
        var dictionary = new PdfDictionary { { PdfNames.Count, value } };
        dictionary.MarkUnmodified();
        var collection = (ICollection<KeyValuePair<PdfName, PdfObject>>)dictionary;

        // Act: change the dictionary through the member
        switch (mutator)
        {
            case "AddName": dictionary.Add(PdfNames.Type, PdfNames.Page); break;
            case "AddText": dictionary.Add("Type", PdfNames.Page); break;
            case "IndexerName": dictionary[PdfNames.Type] = PdfNames.Page; break;
            case "IndexerText": dictionary["Type"] = PdfNames.Page; break;
            case "IndexerReplace": dictionary[PdfNames.Count] = new PdfInteger(2); break;
            case "RemoveName": dictionary.Remove(PdfNames.Count); break;
            case "RemoveText": dictionary.Remove("Count"); break;
            case "Clear": dictionary.Clear(); break;
            case "CollectionAdd": collection.Add(new(PdfNames.Type, PdfNames.Page)); break;
            default: collection.Remove(new(PdfNames.Count, value)); break;
        }

        // Assert: the change is flagged
        Assert.True(dictionary.IsModified);
    }

    /// <summary>
    ///     Proves that a new dictionary with entries is modified, that marking it unmodified clears the flag, and
    ///     that reads and changes that change nothing leave the flag clear.
    /// </summary>
    [Fact]
    public void PdfDictionary_ModificationFlag_ReadsAndNoOpChanges_LeaveFlagClear()
    {
        // Arrange: a new dictionary with one entry, and a new empty dictionary
        var dictionary = new PdfDictionary { { PdfNames.Count, new PdfInteger(1) } };
        var empty = new PdfDictionary();
        var collection = (ICollection<KeyValuePair<PdfName, PdfObject>>)dictionary;
        var createdModified = dictionary.IsModified;

        // Act: mark the baseline, then read and make changes that change nothing
        dictionary.MarkUnmodified();
        _ = dictionary[PdfNames.Count];
        _ = dictionary.Get<PdfInteger>("Count");
        _ = dictionary.ContainsKey(PdfNames.Type);
        _ = dictionary.TryGetValue("Count", out _);
        _ = dictionary.Remove(PdfNames.Type);
        _ = collection.Remove(new(PdfNames.Count, PdfNull.Instance));
        _ = dictionary.ToList();
        empty.Clear();

        // Assert: only the new dictionary with entries started modified
        Assert.True(createdModified);
        Assert.False(dictionary.IsModified);
        Assert.False(empty.IsModified);
    }

    /// <summary>
    ///     Proves that assigning the value an entry already holds, through either indexer, leaves the modification
    ///     flag clear, while an equal but different instance still counts as a change.
    /// </summary>
    [Fact]
    public void PdfDictionary_Indexer_SameReference_LeavesFlagClear()
    {
        // Arrange: two one-entry dictionaries holding the same value, marked as the unchanged baseline
        var value = new PdfName("Page");
        var same = new PdfDictionary { { PdfNames.Type, value } };
        var replaced = new PdfDictionary { { PdfNames.Type, value } };
        same.MarkUnmodified();
        replaced.MarkUnmodified();
        var equal = new PdfName("Page");

        // Act: assign the same instance through both indexers, and an equal but different instance to the other
        same[PdfNames.Type] = value;
        same["Type"] = value;
        replaced[PdfNames.Type] = equal;

        // Assert: the same instance changed nothing; the different instance is a change and is stored
        Assert.False(same.IsModified);
        Assert.Equal(value, equal);
        Assert.True(replaced.IsModified);
        Assert.Same(equal, replaced[PdfNames.Type]);
    }

    /// <summary>
    ///     Proves that the change handler is called before each real change and never for reads or no-op changes,
    ///     and that a handler that throws leaves the entries and the modification flag unchanged.
    /// </summary>
    [Fact]
    public void PdfDictionary_Changing_RealChanges_InvokedBeforeChange()
    {
        // Arrange: a one-entry dictionary whose handler records the entry count it sees, and one whose handler
        // refuses every change
        var value = new PdfInteger(1);
        var dictionary = new PdfDictionary { { PdfNames.Count, value } };
        var seenCounts = new List<int>();
        dictionary.Changing = () => seenCounts.Add(dictionary.Count);
        var guarded = new PdfDictionary { { PdfNames.Count, value } };
        guarded.MarkUnmodified();
        guarded.Changing = () => throw new InvalidOperationException("refused");

        // Act: reads and no-op changes, then one of each real change
        _ = dictionary.Get(PdfNames.Count);
        _ = dictionary.Remove(PdfNames.Type);
        dictionary[PdfNames.Count] = value;
        Assert.Throws<ArgumentException>(() => dictionary.Add(PdfNames.Count, PdfNull.Instance));
        var callsForNoOps = seenCounts.Count;
        dictionary.Add(PdfNames.Type, PdfNames.Page);
        dictionary["Extra"] = PdfNull.Instance;
        dictionary[PdfNames.Count] = new PdfInteger(2);
        dictionary.Remove(PdfNames.Type);
        dictionary.Clear();

        // Assert: no calls for the no-ops, one call per real change, each seeing the entries before the change
        Assert.Equal(0, callsForNoOps);
        Assert.Equal([1, 2, 3, 3, 2], seenCounts);

        // Act / Assert: every change to the guarded dictionary is refused by its handler
        Assert.Throws<InvalidOperationException>(() => guarded.Add(PdfNames.Type, PdfNames.Page));
        Assert.Throws<InvalidOperationException>(() => guarded["Extra"] = PdfNull.Instance);
        Assert.Throws<InvalidOperationException>(() => guarded[PdfNames.Count] = new PdfInteger(2));
        Assert.Throws<InvalidOperationException>(() => guarded.Remove(PdfNames.Count));
        Assert.Throws<InvalidOperationException>(() => guarded.Clear());

        // Assert: the guarded dictionary kept its entry and its clear flag
        Assert.Same(value, Assert.Single(guarded).Value);
        Assert.False(guarded.IsModified);
    }
}
