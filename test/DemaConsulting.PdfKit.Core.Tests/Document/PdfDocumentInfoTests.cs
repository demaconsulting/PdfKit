using System.Text;
using DemaConsulting.PdfKit.Core.Tests.TestSupport;
using DemaConsulting.PdfKit.Objects;

namespace DemaConsulting.PdfKit.Core.Tests.Document;

/// <summary>
///     Unit tests for the PdfDocumentInfo unit: <see cref="PdfDocumentInfo"/>.
/// </summary>
/// <remarks>
///     The information dictionary is built in memory and indirect values are supplied by the in-memory
///     <see cref="TestObjectResolver"/>, so the unit is tested without the document or the parser.
/// </remarks>
public class PdfDocumentInfoTests
{
    /// <summary>
    ///     Proves that every text entry is decoded, whatever the string encoding.
    /// </summary>
    [Fact]
    public void PdfDocumentInfo_Constructor_TextEntries_DecodesEveryEntry()
    {
        // Arrange: PDFDocEncoding, UTF-16BE, and UTF-8 strings, and a hexadecimal string
        var utf16 = new byte[] { 0xFE, 0xFF }.Concat(Encoding.BigEndianUnicode.GetBytes("Author \u00DC")).ToArray();
        var utf8 = new byte[] { 0xEF, 0xBB, 0xBF }.Concat(Encoding.UTF8.GetBytes("Th\u00E9me")).ToArray();
        var dictionary = new PdfDictionary
        {
            [PdfNames.Title] = Text("Annual Report"),
            [PdfNames.Author] = new PdfString(utf16),
            [PdfNames.Subject] = new PdfString(utf8),
            [PdfNames.Keywords] = new PdfString(Encoding.ASCII.GetBytes("pdf, reading"), PdfStringFormat.Hexadecimal),
            [PdfNames.Creator] = Text("Writer"),
            [PdfNames.Producer] = Text("PdfKit"),
        };

        // Act: read the information
        var info = new PdfDocumentInfo(dictionary, new TestObjectResolver());

        // Assert: every entry decoded, and the dictionary exposed
        Assert.Equal("Annual Report", info.Title);
        Assert.Equal("Author \u00DC", info.Author);
        Assert.Equal("Th\u00E9me", info.Subject);
        Assert.Equal("pdf, reading", info.Keywords);
        Assert.Equal("Writer", info.Creator);
        Assert.Equal("PdfKit", info.Producer);
        Assert.Same(dictionary, info.Dictionary);
    }

    /// <summary>
    ///     Proves that the creation and modification dates are parsed.
    /// </summary>
    [Fact]
    public void PdfDocumentInfo_Constructor_Dates_ParsesDates()
    {
        // Arrange: both dates, one in the PDF 1.7 apostrophe form
        var dictionary = new PdfDictionary
        {
            [PdfNames.CreationDate] = Text("D:20200102030405+01'00'"),
            [PdfNames.ModDate] = Text("D:20210102Z"),
        };

        // Act: read the information
        var info = new PdfDocumentInfo(dictionary, new TestObjectResolver());

        // Assert: both dates with their offsets
        Assert.Equal(new DateTimeOffset(2020, 1, 2, 3, 4, 5, TimeSpan.FromHours(1)), info.CreationDate);
        Assert.Equal(new DateTimeOffset(2021, 1, 2, 0, 0, 0, TimeSpan.Zero), info.ModificationDate);
    }

    /// <summary>
    ///     Proves that the Trapped entry reads from the three names.
    /// </summary>
    [Fact]
    public void PdfDocumentInfo_Constructor_TrappedNames_ReadsState()
    {
        // Act and assert: each name reads as its state, and an absent entry as null
        Assert.Equal(PdfTrapped.True, TrappedOf(new PdfName("True")));
        Assert.Equal(PdfTrapped.False, TrappedOf(new PdfName("False")));
        Assert.Equal(PdfTrapped.Unknown, TrappedOf(new PdfName("Unknown")));
        Assert.Null(new PdfDocumentInfo([], new TestObjectResolver()).Trapped);
    }

    /// <summary>
    ///     Proves that the Trapped entry reads from the boolean and text string values older writers produced.
    /// </summary>
    [Fact]
    public void PdfDocumentInfo_Constructor_TrappedLegacyValues_ReadsState()
    {
        // Act and assert: booleans, text strings in any case, and an indirect name
        Assert.Equal(PdfTrapped.True, TrappedOf(PdfBoolean.True));
        Assert.Equal(PdfTrapped.False, TrappedOf(PdfBoolean.False));
        Assert.Equal(PdfTrapped.True, TrappedOf(Text("True")));
        Assert.Equal(PdfTrapped.Unknown, TrappedOf(Text("unknown")));
        Assert.Equal(PdfTrapped.False, TrappedOf(new PdfName("FALSE")));
        var resolver = new TestObjectResolver();
        var indirect = new PdfDictionary { [PdfNames.Trapped] = resolver.Add(8, new PdfName("True")) };
        Assert.Equal(PdfTrapped.True, new PdfDocumentInfo(indirect, resolver).Trapped);
    }

    /// <summary>
    ///     Proves that an unrecognized Trapped value reads as null without failing, and stays out of the custom
    ///     entries.
    /// </summary>
    [Fact]
    public void PdfDocumentInfo_Constructor_TrappedUnrecognized_ReadsNull()
    {
        // Act and assert: an unknown name, an unknown text, and a number all read as null
        Assert.Null(TrappedOf(new PdfName("Maybe")));
        Assert.Null(TrappedOf(Text("Maybe")));
        Assert.Null(TrappedOf(new PdfInteger(1)));
        Assert.Empty(new PdfDocumentInfo(new PdfDictionary { [PdfNames.Trapped] = Text("Maybe") }, new TestObjectResolver()).GetCustomEntries());
    }

    /// <summary>
    ///     Proves that setting Trapped writes a name, a null removes the entry, and the dictionary attaches once.
    /// </summary>
    [Fact]
    public void PdfDocumentInfo_Trapped_SetAndRemove_WritesName()
    {
        // Arrange: a detached dictionary
        var attached = new List<PdfDictionary>();
        var info = new PdfDocumentInfo([], new TestObjectResolver(), attached.Add);

        // Act and assert: the state is written as a name and read back
        info.Trapped = PdfTrapped.Unknown;
        Assert.Equal(PdfTrapped.Unknown, info.Trapped);
        Assert.Equal("Unknown", Assert.IsType<PdfName>(info.Dictionary[PdfNames.Trapped]).Value);
        info.Trapped = PdfTrapped.False;
        Assert.Equal("False", Assert.IsType<PdfName>(info.Dictionary[PdfNames.Trapped]).Value);
        Assert.Same(info.Dictionary, Assert.Single(attached));

        // Act and assert: null removes the entry
        info.Trapped = null;
        Assert.Null(info.Trapped);
        Assert.False(info.Dictionary.ContainsKey(PdfNames.Trapped));
    }

    /// <summary>
    ///     Proves that setting Trapped refuses an undefined enumeration value and a closed owner, changing nothing.
    /// </summary>
    [Fact]
    public void PdfDocumentInfo_Trapped_UndefinedValueOrClosedOwner_Throws()
    {
        // Arrange: one open and one closed owner
        var open = new PdfDocumentInfo([], new TestObjectResolver());
        var closed = new PdfDocumentInfo(
            new PdfDictionary { [PdfNames.Trapped] = new PdfName("True") },
            new TestObjectResolver(),
            ensureOpen: () => throw new ObjectDisposedException("PdfDocument"));

        // Act and assert: both are refused and nothing changes
        Assert.Throws<ArgumentOutOfRangeException>(() => open.Trapped = (PdfTrapped)7);
        Assert.Null(open.Trapped);
        Assert.Empty(open.Dictionary);
        Assert.Throws<ObjectDisposedException>(() => closed.Trapped = PdfTrapped.False);
        Assert.Throws<ObjectDisposedException>(() => closed.Trapped = null);
        Assert.Equal(PdfTrapped.True, closed.Trapped);
    }

    /// <summary>
    ///     Reads the Trapped state of an information dictionary that holds one value.
    /// </summary>
    /// <param name="value">The value of the <c>/Trapped</c> entry.</param>
    /// <returns>The state.</returns>
    private static PdfTrapped? TrappedOf(PdfObject value) =>
        new PdfDocumentInfo(new PdfDictionary { [PdfNames.Trapped] = value }, new TestObjectResolver()).Trapped;

    /// <summary>
    ///     Proves that entries written as indirect references are resolved.
    /// </summary>
    [Fact]
    public void PdfDocumentInfo_Constructor_IndirectEntries_ResolvesReferences()
    {
        // Arrange: the title and creation date stored as separate objects
        var resolver = new TestObjectResolver();
        var dictionary = new PdfDictionary
        {
            [PdfNames.Title] = resolver.Add(5, Text("Indirect Title")),
            [PdfNames.CreationDate] = resolver.Add(6, Text("D:2019")),
        };

        // Act: read the information
        var info = new PdfDocumentInfo(dictionary, resolver);

        // Assert: the referenced values
        Assert.Equal("Indirect Title", info.Title);
        Assert.Equal(new DateTimeOffset(2019, 1, 1, 0, 0, 0, TimeSpan.Zero), info.CreationDate);
    }

    /// <summary>
    ///     Proves that missing entries, entries of the wrong type, and invalid dates read as null.
    /// </summary>
    [Fact]
    public void PdfDocumentInfo_Constructor_MissingOrInvalidEntries_ReadAsNull()
    {
        // Arrange: a name instead of a string, a number, an invalid date, and a dangling reference
        var dictionary = new PdfDictionary
        {
            [PdfNames.Title] = new PdfName("NotAString"),
            [PdfNames.Author] = new PdfInteger(42),
            [PdfNames.CreationDate] = Text("last Tuesday"),
            [PdfNames.ModDate] = new PdfReference(99, 0),
        };

        // Act: read the information
        var info = new PdfDocumentInfo(dictionary, new TestObjectResolver());

        // Assert: every property is null
        Assert.Null(info.Title);
        Assert.Null(info.Author);
        Assert.Null(info.Subject);
        Assert.Null(info.Keywords);
        Assert.Null(info.Creator);
        Assert.Null(info.Producer);
        Assert.Null(info.CreationDate);
        Assert.Null(info.ModificationDate);
    }

    /// <summary>
    ///     Proves that a null argument is rejected.
    /// </summary>
    [Fact]
    public void PdfDocumentInfo_Constructor_NullArgument_ThrowsArgumentNullException()
    {
        // Act / Assert: both arguments are required
        Assert.Throws<ArgumentNullException>(() => new PdfDocumentInfo(null!, new TestObjectResolver()));
        Assert.Throws<ArgumentNullException>(() => new PdfDocumentInfo([], null!));
    }

    /// <summary>
    ///     Proves that setting the properties writes the entries into the dictionary, as text strings and PDF
    ///     dates, and that the properties then read what was written.
    /// </summary>
    [Fact]
    public void PdfDocumentInfo_Setters_NewValues_WriteEntries()
    {
        // Arrange: an empty information dictionary
        var dictionary = new PdfDictionary();
        var info = new PdfDocumentInfo(dictionary, new TestObjectResolver());
        var created = new DateTimeOffset(2024, 1, 31, 15, 45, 0, 123, TimeSpan.FromHours(1));

        // Act: set every property
        info.Title = "Report";
        info.Author = "Ann";
        info.Subject = "Sales";
        info.Keywords = "pdf, sales";
        info.Creator = "Writer";
        info.Producer = "PdfKit";
        info.CreationDate = created;
        info.ModificationDate = new DateTimeOffset(2024, 2, 1, 0, 0, 0, TimeSpan.Zero);

        // Assert: the entries are strings and the properties read them back, dates to the whole second
        Assert.Equal("Report", Assert.IsType<PdfString>(dictionary[PdfNames.Title]).ToText());
        Assert.Equal("pdf, sales", Assert.IsType<PdfString>(dictionary[PdfNames.Keywords]).ToText());
        Assert.Equal("D:20240131154500+01'00'", Assert.IsType<PdfString>(dictionary[PdfNames.CreationDate]).ToText());
        Assert.Equal("D:20240201000000Z", Assert.IsType<PdfString>(dictionary[PdfNames.ModDate]).ToText());
        Assert.Equal(
            ["Report", "Ann", "Sales", "pdf, sales", "Writer", "PdfKit"],
            [info.Title, info.Author, info.Subject, info.Keywords, info.Creator, info.Producer]);
        Assert.Equal(new DateTimeOffset(2024, 1, 31, 15, 45, 0, TimeSpan.FromHours(1)), info.CreationDate);
        Assert.Equal(new DateTimeOffset(2024, 2, 1, 0, 0, 0, TimeSpan.Zero), info.ModificationDate);
    }

    /// <summary>
    ///     Proves that setting a property to null removes its entry.
    /// </summary>
    [Fact]
    public void PdfDocumentInfo_Setters_NullValues_RemoveEntries()
    {
        // Arrange: a dictionary with a title and a creation date
        var dictionary = new PdfDictionary
        {
            [PdfNames.Title] = Text("Old"),
            [PdfNames.CreationDate] = Text("D:2019"),
        };
        var info = new PdfDocumentInfo(dictionary, new TestObjectResolver());

        // Act: clear both
        info.Title = null;
        info.CreationDate = null;

        // Assert: the entries are gone and the properties are null
        Assert.False(dictionary.ContainsKey(PdfNames.Title));
        Assert.False(dictionary.ContainsKey(PdfNames.CreationDate));
        Assert.Null(info.Title);
        Assert.Null(info.CreationDate);
    }

    /// <summary>
    ///     Proves that text PDFDocEncoding can hold is written as a literal string and other text as UTF-16.
    /// </summary>
    [Fact]
    public void PdfDocumentInfo_Setters_NonLatinText_WritesUnicodeString()
    {
        // Arrange: an empty information dictionary
        var dictionary = new PdfDictionary();
        var info = new PdfDocumentInfo(dictionary, new TestObjectResolver());

        // Act: set a Latin title and a Greek author
        info.Title = "Caf\u00E9";
        info.Author = "\u0391\u03B8\u03B7\u03BD\u03AC";

        // Assert: PDFDocEncoding for the title, UTF-16 with a byte order mark for the author
        var title = Assert.IsType<PdfString>(dictionary[PdfNames.Title]);
        var author = Assert.IsType<PdfString>(dictionary[PdfNames.Author]);
        Assert.Equal([(byte)'C', (byte)'a', (byte)'f', 0xE9], title.Bytes.ToArray());
        Assert.Equal([0xFE, 0xFF], author.Bytes[..2].ToArray());
        Assert.Equal("\u0391\u03B8\u03B7\u03BD\u03AC", info.Author);
    }

    /// <summary>
    ///     Proves that an information dictionary that does not yet belong to the document is attached exactly
    ///     once, on the first change, and never by reading.
    /// </summary>
    [Fact]
    public void PdfDocumentInfo_Setters_DetachedDictionary_AttachesOnFirstChange()
    {
        // Arrange: a detached dictionary with an attach action that counts its calls
        var attached = new List<PdfDictionary>();
        var info = new PdfDocumentInfo([], new TestObjectResolver(), attached.Add);
        _ = info.Title;

        // Act: change two properties
        var callsAfterReading = attached.Count;
        info.Title = "First";
        info.Author = "Second";

        // Assert: attached once, with the dictionary that holds the entries
        Assert.Equal(0, callsAfterReading);
        Assert.Same(info.Dictionary, Assert.Single(attached));
    }

    /// <summary>
    ///     Proves that an existing information dictionary that is not yet an object of the document (held directly
    ///     in the trailer) is attached once, on the first change, as the same dictionary with its existing entries.
    /// </summary>
    [Fact]
    public void PdfDocumentInfo_Setters_ExistingDetachedDictionary_AttachesWithExistingEntries()
    {
        // Arrange: a dictionary with a title and an attach action that records its calls
        var dictionary = new PdfDictionary { [PdfNames.Title] = Text("Direct") };
        var attached = new List<PdfDictionary>();
        var info = new PdfDocumentInfo(dictionary, new TestObjectResolver(), attached.Add);
        var titleBeforeChange = info.Title;
        var callsAfterReading = attached.Count;

        // Act: add an author
        info.Author = "Me";

        // Assert: read without attaching, then attached once as the same dictionary holding both entries
        Assert.Equal("Direct", titleBeforeChange);
        Assert.Equal(0, callsAfterReading);
        Assert.Same(dictionary, Assert.Single(attached));
        Assert.Equal("Direct", info.Title);
        Assert.Equal("Me", dictionary.Get<PdfString>(PdfNames.Author)!.ToText());
    }

    /// <summary>
    ///     Proves that a change made directly to the dictionary attaches it exactly once, on the first real change,
    ///     and that reads and changes that change nothing never attach it.
    /// </summary>
    [Fact]
    public void PdfDocumentInfo_Dictionary_DirectChange_AttachesOnFirstChange()
    {
        // Arrange: a detached dictionary with an attach action that records its calls
        var attached = new List<PdfDictionary>();
        var info = new PdfDocumentInfo([], new TestObjectResolver(), attached.Add);

        // Act: read, make changes that change nothing, then set two custom entries directly
        _ = info.Dictionary.Get("Custom");
        _ = info.Dictionary.Remove("Custom");
        info.Dictionary.Clear();
        info.Title = null;
        var callsBeforeChange = attached.Count;
        info.Dictionary["Custom"] = Text("First");
        info.Dictionary["Other"] = Text("Second");

        // Assert: attached once, with the dictionary that holds both entries
        Assert.Equal(0, callsBeforeChange);
        Assert.Same(info.Dictionary, Assert.Single(attached));
        Assert.Equal(2, info.Dictionary.Count);
    }

    /// <summary>
    ///     Proves that <see cref="PdfDocumentInfo.FindText"/> reads a standard or custom text entry, including a date as
    ///     the text it is stored as, through an indirect reference, and gives null for an absent entry or one that is not
    ///     a string.
    /// </summary>
    [Fact]
    public void PdfDocumentInfo_FindText_StandardAndCustomEntries_ReturnsTextOrNull()
    {
        // Arrange: a date that cannot be parsed, a custom entry stored indirectly, and a custom entry that is a number
        var resolver = new TestObjectResolver();
        var info = new PdfDocumentInfo(
            new PdfDictionary
            {
                [PdfNames.Title] = Text("Report"),
                [PdfNames.CreationDate] = Text("D:not-a-date"),
                ["Department"] = resolver.Add(7, Text("Legal")),
                ["Count"] = new PdfInteger(3),
            },
            resolver);

        // Act and assert: the text as stored; null when absent or not a string
        Assert.Equal("Report", info.FindText("Title"));
        Assert.Null(info.CreationDate);
        Assert.Equal("D:not-a-date", info.FindText("CreationDate"));
        Assert.Equal("Legal", info.FindText("Department"));
        Assert.Null(info.FindText("Count"));
        Assert.Null(info.FindText("Absent"));
        Assert.Throws<ArgumentException>(() => info.FindText(string.Empty));
        Assert.Throws<ArgumentNullException>(() => info.FindText(null!));
    }

    /// <summary>
    ///     Proves that <see cref="PdfDocumentInfo.GetCustomEntries"/> lists the text entries that have no property, in
    ///     dictionary order, and leaves out the standard entries and the entries that are not strings.
    /// </summary>
    [Fact]
    public void PdfDocumentInfo_GetCustomEntries_MixedEntries_ListsCustomTextInOrder()
    {
        // Arrange: custom entries around standard ones, with a name and a nested dictionary between
        var info = new PdfDocumentInfo(
            new PdfDictionary
            {
                ["Zeta"] = Text("last in the alphabet, first in the file"),
                [PdfNames.Title] = Text("Report"),
                ["Kind"] = new PdfName("Draft"),
                ["Alpha"] = Text("second"),
                ["Trapped"] = Text("True"),
                ["Nested"] = new PdfDictionary(),
                [PdfNames.ModDate] = Text("D:2020"),
            },
            new TestObjectResolver());

        // Act: take the snapshot
        var entries = info.GetCustomEntries();

        // Assert: only the custom text, in file order
        Assert.Equal(["Zeta", "Alpha"], entries.Keys);
        Assert.Equal("second", entries["Alpha"]);
        Assert.Empty(new PdfDocumentInfo([], new TestObjectResolver()).GetCustomEntries());
    }

    /// <summary>
    ///     Proves that <see cref="PdfDocumentInfo.SetCustomEntry"/> sets and removes a custom entry (attaching the
    ///     dictionary once), and refuses a standard entry and an empty name.
    /// </summary>
    [Fact]
    public void PdfDocumentInfo_SetCustomEntry_SetRemoveAndRefusals_WritesTextEntry()
    {
        // Arrange: a detached dictionary with an attach action that records its calls
        var attached = new List<PdfDictionary>();
        var info = new PdfDocumentInfo([], new TestObjectResolver(), attached.Add);

        // Act: set, replace, and remove entries
        info.SetCustomEntry("Department", "Legal \u00DC");
        info.SetCustomEntry("Department", "Finance");
        info.SetCustomEntry("Project", "X");
        info.SetCustomEntry("Project", null);

        // Assert: the text is written as a PDF text string, one attach, and the removed entry is gone
        Assert.Equal("Finance", info.FindText("Department"));
        Assert.Equal("Finance", info.Dictionary.Get<PdfString>("Department")!.ToText());
        Assert.Null(info.FindText("Project"));
        Assert.Same(info.Dictionary, Assert.Single(attached));

        // Assert: the standard entries are set through their properties, and a bad name is refused
        Assert.Throws<ArgumentException>(() => info.SetCustomEntry("Title", "Nope"));
        Assert.Throws<ArgumentException>(() => info.SetCustomEntry("ModDate", null));
        Assert.Throws<ArgumentException>(() => info.SetCustomEntry("Trapped", "True"));
        Assert.Null(info.FindText("Trapped"));
        Assert.Throws<ArgumentException>(() => info.SetCustomEntry(string.Empty, "Nope"));
        Assert.Null(info.Title);
    }

    /// <summary>
    ///     Proves that <see cref="PdfDocumentInfo.SetCustomEntry"/> refuses with ObjectDisposedException once the owning
    ///     document is closed, and changes nothing.
    /// </summary>
    [Fact]
    public void PdfDocumentInfo_SetCustomEntry_ClosedOwner_ThrowsObjectDisposedException()
    {
        // Arrange: an information object whose owner is closed
        var info = new PdfDocumentInfo(
            [],
            new TestObjectResolver(),
            ensureOpen: () => throw new ObjectDisposedException("PdfDocument"));

        // Act and assert: the set is refused and the dictionary is unchanged
        Assert.Throws<ObjectDisposedException>(() => info.SetCustomEntry("Department", "Legal"));
        Assert.Empty(info.Dictionary);
    }

    /// <summary>
    ///     Proves that the setters refuse with ObjectDisposedException once the owning document is closed, before
    ///     any entry changes.
    /// </summary>
    [Fact]
    public void PdfDocumentInfo_Setters_ClosedOwner_ThrowObjectDisposedException()
    {
        // Arrange: a dictionary with a title, owned by a document that reports itself closed
        var dictionary = new PdfDictionary { [PdfNames.Title] = Text("Old") };
        var info = new PdfDocumentInfo(
            dictionary,
            new TestObjectResolver(),
            ensureOpen: () => throw new ObjectDisposedException("PdfDocument"));

        // Act / Assert: text, date, and removal setters all refuse
        Assert.Throws<ObjectDisposedException>(() => info.Title = "New");
        Assert.Throws<ObjectDisposedException>(() => info.Title = null);
        Assert.Throws<ObjectDisposedException>(() => info.CreationDate = DateTimeOffset.UnixEpoch);

        // Assert: the dictionary and the properties are unchanged
        Assert.Equal("Old", Assert.IsType<PdfString>(Assert.Single(dictionary).Value).ToText());
        Assert.Equal("Old", info.Title);
        Assert.Null(info.CreationDate);
    }

    /// <summary>
    ///     Creates a literal string from text.
    /// </summary>
    /// <param name="text">The ASCII text.</param>
    /// <returns>The string object.</returns>
    private static PdfString Text(string text) => new(Encoding.ASCII.GetBytes(text));
}
