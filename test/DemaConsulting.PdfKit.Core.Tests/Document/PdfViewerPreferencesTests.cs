using DemaConsulting.PdfKit.Core.Tests.TestSupport;
using DemaConsulting.PdfKit.Objects;

namespace DemaConsulting.PdfKit.Core.Tests.Document;

/// <summary>
///     Unit tests for the PdfViewerPreferences unit: <see cref="PdfViewerPreferences"/> and the members of
///     <see cref="PdfDocument"/> that give it, the page layout, and the page mode.
/// </summary>
/// <remarks>
///     Each test writes a whole PDF file in PDF syntax with <see cref="ViewerPreferencesTestFile"/> (so every entry that
///     affects the result is visible in the test) or builds a document with PdfKit, and reads or edits it through the
///     document. Saves are checked by opening the saved bytes again.
/// </remarks>
public class PdfViewerPreferencesTests
{
    /// <summary>
    ///     Saves an incremental update of a document and opens the result.
    /// </summary>
    /// <param name="document">The document.</param>
    /// <returns>The updated document; the caller disposes it.</returns>
    private static PdfDocument Update(PdfDocument document) =>
        PdfDocument.Open(document.ToArray(new PdfSaveOptions { Mode = PdfSaveMode.Incremental }));

    /// <summary>
    ///     Proves that a document without the dictionary reads as not present with every property null and no issue,
    ///     that the same instance is returned every time, and that merely reading never adds the dictionary.
    /// </summary>
    [Fact]
    public void PdfViewerPreferences_Read_NoDictionary_NotPresentAndEverythingNull()
    {
        // Arrange
        using var document = ViewerPreferencesTestFile.Open(string.Empty);

        // Act
        var preferences = document.ViewerPreferences;

        // Assert: never null, the same instance, nothing present
        Assert.NotNull(preferences);
        Assert.Same(preferences, document.ViewerPreferences);
        Assert.False(preferences.IsPresent);
        Assert.Null(preferences.Dictionary);
        Assert.Null(preferences.HideToolbar);
        Assert.Null(preferences.HideMenubar);
        Assert.Null(preferences.HideWindowUI);
        Assert.Null(preferences.FitWindow);
        Assert.Null(preferences.CenterWindow);
        Assert.Null(preferences.DisplayDocTitle);
        Assert.Null(preferences.NonFullScreenPageMode);
        Assert.Null(preferences.Direction);
        Assert.Null(preferences.ViewArea);
        Assert.Null(preferences.ViewClip);
        Assert.Null(preferences.PrintArea);
        Assert.Null(preferences.PrintClip);
        Assert.Null(preferences.PrintScaling);
        Assert.Null(preferences.Duplex);
        Assert.Null(preferences.PickTrayByPdfSize);
        Assert.Null(preferences.NumCopies);
        Assert.Null(preferences.EnforcePrintScaling);
        Assert.Null(preferences.GetPrintPageRanges());
        Assert.Empty(preferences.Issues);
        Assert.False(document.Catalog.ContainsKey("ViewerPreferences"));
    }

    /// <summary>
    ///     Proves that each boolean entry reads as its stored value.
    /// </summary>
    [Fact]
    public void PdfViewerPreferences_Read_BooleanEntries_ReadStoredValues()
    {
        // Arrange: seven entries, alternating true and false
        using var document = ViewerPreferencesTestFile.OpenWithPreferences(
            "/HideToolbar true /HideMenubar false /HideWindowUI true /FitWindow false /CenterWindow true /DisplayDocTitle true /PickTrayByPDFSize false");

        // Act
        var preferences = document.ViewerPreferences;

        // Assert
        Assert.True(preferences.IsPresent);
        Assert.True(preferences.HideToolbar);
        Assert.False(preferences.HideMenubar);
        Assert.True(preferences.HideWindowUI);
        Assert.False(preferences.FitWindow);
        Assert.True(preferences.CenterWindow);
        Assert.True(preferences.DisplayDocTitle);
        Assert.False(preferences.PickTrayByPdfSize);
        Assert.Empty(preferences.Issues);
    }

    /// <summary>
    ///     Proves that every name of every enumerated entry reads as its enumeration value.
    /// </summary>
    [Fact]
    public void PdfViewerPreferences_Read_EnumeratedEntries_ReadEveryValue()
    {
        // Arrange: the name of each value of each enumerated entry, and the value it reads as
        (string Entry, Func<PdfViewerPreferences, object?> Read, object Expected)[] cases =
        [
            ("/NonFullScreenPageMode /UseNone", p => p.NonFullScreenPageMode, PdfNonFullScreenPageMode.UseNone),
            ("/NonFullScreenPageMode /UseOutlines", p => p.NonFullScreenPageMode, PdfNonFullScreenPageMode.UseOutlines),
            ("/NonFullScreenPageMode /UseThumbs", p => p.NonFullScreenPageMode, PdfNonFullScreenPageMode.UseThumbs),
            ("/NonFullScreenPageMode /UseOC", p => p.NonFullScreenPageMode, PdfNonFullScreenPageMode.UseOptionalContent),
            ("/Direction /L2R", p => p.Direction, PdfReadingDirection.LeftToRight),
            ("/Direction /R2L", p => p.Direction, PdfReadingDirection.RightToLeft),
            ("/PrintScaling /AppDefault", p => p.PrintScaling, PdfPrintScaling.AppDefault),
            ("/PrintScaling /None", p => p.PrintScaling, PdfPrintScaling.None),
            ("/Duplex /Simplex", p => p.Duplex, PdfDuplexMode.Simplex),
            ("/Duplex /DuplexFlipShortEdge", p => p.Duplex, PdfDuplexMode.DuplexFlipShortEdge),
            ("/Duplex /DuplexFlipLongEdge", p => p.Duplex, PdfDuplexMode.DuplexFlipLongEdge),
        ];

        // Act and assert: each in a document of its own
        foreach (var (entry, read, expected) in cases)
        {
            using var document = ViewerPreferencesTestFile.OpenWithPreferences(entry);
            Assert.Equal(expected, read(document.ViewerPreferences));
            Assert.Empty(document.ViewerPreferences.Issues);
        }

        // Act and assert: the four page box entries accept the five box names
        foreach (var box in Enum.GetValues<PdfPageBox>())
        {
            using var document = ViewerPreferencesTestFile.OpenWithPreferences($"/ViewArea /{box} /ViewClip /{box} /PrintArea /{box} /PrintClip /{box}");
            var preferences = document.ViewerPreferences;
            Assert.Equal(box, preferences.ViewArea);
            Assert.Equal(box, preferences.ViewClip);
            Assert.Equal(box, preferences.PrintArea);
            Assert.Equal(box, preferences.PrintClip);
            Assert.Empty(preferences.Issues);
        }
    }

    /// <summary>
    ///     Proves that the number of copies, the page ranges (one-based in the file, zero-based in the API), and the
    ///     enforce array read, including entries written as references.
    /// </summary>
    [Fact]
    public void PdfViewerPreferences_Read_CopiesRangesAndEnforce_ReadStoredValues()
    {
        // Arrange: a real number of copies, ranges with an indirect integer, and an enforce array with another name first
        using var document = ViewerPreferencesTestFile.Open(
            "/ViewerPreferences << /NumCopies 3.0 /PrintPageRange [1 3 5 6 0 R] /Enforce [/Other /PrintScaling] >>",
            (6, "9"));
        using var other = ViewerPreferencesTestFile.OpenWithPreferences("/NumCopies 2 /PrintPageRange [] /Enforce [/Other]");

        // Act
        var preferences = document.ViewerPreferences;

        // Assert
        Assert.Equal(3, preferences.NumCopies);
        Assert.Equal([new PdfPageRange(0, 2), new PdfPageRange(4, 8)], preferences.GetPrintPageRanges());
        Assert.True(preferences.EnforcePrintScaling);
        Assert.Empty(preferences.Issues);
        Assert.Equal(2, other.ViewerPreferences.NumCopies);
        Assert.Empty(other.ViewerPreferences.GetPrintPageRanges()!);
        Assert.False(other.ViewerPreferences.EnforcePrintScaling);
        Assert.Empty(other.ViewerPreferences.Issues);
    }

    /// <summary>
    ///     Proves that an entry that is present but unusable reads as null and gives one metadata warning that names it,
    ///     in the order of the properties, while the usable entries around it still read, and the PDF null object counts
    ///     as absent.
    /// </summary>
    [Fact]
    public void PdfViewerPreferences_Tolerance_WrongTypesAndUnknownNames_NullWithOneIssueEach()
    {
        // Arrange: every entry the wrong type or an unknown value, with good entries between them
        using var document = ViewerPreferencesTestFile.OpenWithPreferences(
            "/HideToolbar 1 /HideMenubar (yes) /FitWindow true /NonFullScreenPageMode /Bogus /Direction 5 /ViewArea /MediaBox2 " +
            "/PrintScaling null /Duplex /Simplex /PrintPageRange [1 2 3] /NumCopies 0 /Enforce /PrintScaling /CustomKey 7");

        // Act
        var preferences = document.ViewerPreferences;
        var issues = preferences.Issues;

        // Assert: every unusable entry reads as null; the usable ones read
        Assert.Null(preferences.HideToolbar);
        Assert.Null(preferences.HideMenubar);
        Assert.True(preferences.FitWindow);
        Assert.Null(preferences.NonFullScreenPageMode);
        Assert.Null(preferences.Direction);
        Assert.Null(preferences.ViewArea);
        Assert.Null(preferences.PrintScaling);
        Assert.Equal(PdfDuplexMode.Simplex, preferences.Duplex);
        Assert.Null(preferences.GetPrintPageRanges());
        Assert.Null(preferences.NumCopies);
        Assert.Null(preferences.EnforcePrintScaling);

        // Assert: one warning per unusable entry in property order; the PDF null object and the custom key give none
        Assert.All(issues, issue =>
        {
            Assert.Equal(PdfIssueKind.MetadataDefect, issue.Kind);
            Assert.Equal(PdfIssueSeverity.Warning, issue.Severity);
        });
        string[] keys = ["HideToolbar", "HideMenubar", "NonFullScreenPageMode", "Direction", "ViewArea", "PrintPageRange", "NumCopies", "Enforce"];
        Assert.Equal(keys.Length, issues.Count);
        for (var index = 0; index < keys.Length; index++)
        {
            Assert.Contains("/" + keys[index] + " ", issues[index].Message);
        }
    }

    /// <summary>
    ///     Proves that page ranges that cannot be used read as null: an odd count, a page below 1, a range that runs
    ///     backwards, a non-integer, and more ranges than the limit.
    /// </summary>
    [Fact]
    public void PdfViewerPreferences_Tolerance_MalformedPageRanges_ReadAsNullWithIssue()
    {
        // Arrange: each malformed array in a document of its own, and an array with one pair too many
        string[] malformed = ["[1]", "[0 3]", "[4 2]", "[1 (3)]", "/NotAnArray", "[1 3 9]"];
        var tooMany = "[" + string.Join(' ', Enumerable.Repeat("1 1", PdfViewerPreferences.MaxPrintPageRanges + 1)) + "]";
        var atLimit = "[" + string.Join(' ', Enumerable.Repeat("1 1", PdfViewerPreferences.MaxPrintPageRanges)) + "]";

        // Act and assert
        foreach (var text in malformed.Append(tooMany))
        {
            using var document = ViewerPreferencesTestFile.OpenWithPreferences($"/PrintPageRange {text}");
            Assert.Null(document.ViewerPreferences.GetPrintPageRanges());
            Assert.Single(document.ViewerPreferences.Issues);
        }

        using var limit = ViewerPreferencesTestFile.OpenWithPreferences($"/PrintPageRange {atLimit}");
        Assert.Equal(PdfViewerPreferences.MaxPrintPageRanges, limit.ViewerPreferences.GetPrintPageRanges()!.Count);
        Assert.Empty(limit.ViewerPreferences.Issues);
    }

    /// <summary>
    ///     Proves that a catalog entry that is not a dictionary is not present and gives one issue, that the PDF null
    ///     object and a missing object are absent without an issue, and that nothing throws.
    /// </summary>
    [Fact]
    public void PdfViewerPreferences_Tolerance_EntryNotADictionary_NotPresent()
    {
        // Arrange
        using var number = ViewerPreferencesTestFile.Open("/ViewerPreferences 5");
        using var nullObject = ViewerPreferencesTestFile.Open("/ViewerPreferences null");
        using var missing = ViewerPreferencesTestFile.Open("/ViewerPreferences 99 0 R");

        // Act and assert: the number is reported
        Assert.False(number.ViewerPreferences.IsPresent);
        Assert.Null(number.ViewerPreferences.DisplayDocTitle);
        var issue = Assert.Single(number.ViewerPreferences.Issues);
        Assert.Equal(PdfIssueKind.MetadataDefect, issue.Kind);
        Assert.Contains("not a dictionary", issue.Message);

        // Assert: the other two are simply absent
        Assert.False(nullObject.ViewerPreferences.IsPresent);
        Assert.Empty(nullObject.ViewerPreferences.Issues);
        Assert.False(missing.ViewerPreferences.IsPresent);
        Assert.Empty(missing.ViewerPreferences.Issues);
    }

    /// <summary>
    ///     Proves that an indirect dictionary and indirect values read, and that the live dictionary is the document's own.
    /// </summary>
    [Fact]
    public void PdfViewerPreferences_Read_IndirectDictionaryAndValues_Resolved()
    {
        // Arrange
        using var document = ViewerPreferencesTestFile.Open("/ViewerPreferences 5 0 R", (5, "<< /DisplayDocTitle 6 0 R /Direction 7 0 R >>"), (6, "true"), (7, "/R2L"));

        // Act
        var preferences = document.ViewerPreferences;

        // Assert
        Assert.True(preferences.IsPresent);
        Assert.True(preferences.DisplayDocTitle);
        Assert.Equal(PdfReadingDirection.RightToLeft, preferences.Direction);
        Assert.Same(document.Resolve(document.Catalog.Get("ViewerPreferences")), preferences.Dictionary);
    }

    /// <summary>
    ///     Proves that the object is a live view: an edit made to the catalog or to the dictionary after the first read is
    ///     seen by the next read, and a property set is seen in the dictionary.
    /// </summary>
    [Fact]
    public void PdfViewerPreferences_LiveView_RawEditsAfterFirstRead_Seen()
    {
        // Arrange: read once with no dictionary
        using var document = ViewerPreferencesTestFile.Open(string.Empty);
        var preferences = document.ViewerPreferences;
        Assert.Null(preferences.HideToolbar);

        // Act and assert: a dictionary put into the catalog directly is seen, and so is an edit of it
        document.Catalog["ViewerPreferences"] = new PdfDictionary { ["HideToolbar"] = PdfBoolean.True };
        Assert.True(preferences.IsPresent);
        Assert.True(preferences.HideToolbar);
        preferences.Dictionary!["HideToolbar"] = PdfBoolean.False;
        Assert.False(preferences.HideToolbar);

        // Act and assert: a property set shows in the dictionary the catalog holds
        preferences.FitWindow = true;
        Assert.Same(preferences.Dictionary, document.Catalog.Get("ViewerPreferences"));
        Assert.True(Assert.IsType<PdfBoolean>(preferences.Dictionary["FitWindow"]).Value);
    }

    /// <summary>
    ///     Proves that every property set on a created document is written by a full save and read back by the reopened
    ///     file, and that the stored objects have the types and names the specification gives.
    /// </summary>
    [Fact]
    public void PdfViewerPreferences_Write_EveryProperty_FullSaveReadsBack()
    {
        // Arrange: a created document with every property set
        using var document = PdfDocument.Create();
        document.AddPage(PdfPageSize.A4);
        var preferences = document.ViewerPreferences;
        preferences.HideToolbar = true;
        preferences.HideMenubar = false;
        preferences.HideWindowUI = true;
        preferences.FitWindow = true;
        preferences.CenterWindow = false;
        preferences.DisplayDocTitle = true;
        preferences.NonFullScreenPageMode = PdfNonFullScreenPageMode.UseOptionalContent;
        preferences.Direction = PdfReadingDirection.RightToLeft;
        preferences.ViewArea = PdfPageBox.TrimBox;
        preferences.ViewClip = PdfPageBox.ArtBox;
        preferences.PrintArea = PdfPageBox.BleedBox;
        preferences.PrintClip = PdfPageBox.MediaBox;
        preferences.PrintScaling = PdfPrintScaling.None;
        preferences.Duplex = PdfDuplexMode.DuplexFlipLongEdge;
        preferences.PickTrayByPdfSize = true;
        preferences.NumCopies = 4;
        preferences.EnforcePrintScaling = true;
        preferences.SetPrintPageRanges([new PdfPageRange(0, 0), new PdfPageRange(2, 5)]);

        // Act
        using var saved = PdfDocument.Open(document.ToArray());
        var read = saved.ViewerPreferences;

        // Assert: the stored form
        var dictionary = ViewerPreferencesTestFile.Dictionary(saved);
        Assert.Equal("UseOC", Assert.IsType<PdfName>(dictionary["NonFullScreenPageMode"]).Value);
        Assert.Equal("R2L", Assert.IsType<PdfName>(dictionary["Direction"]).Value);
        Assert.Equal("DuplexFlipLongEdge", Assert.IsType<PdfName>(dictionary["Duplex"]).Value);
        Assert.Equal(4, Assert.IsType<PdfInteger>(dictionary["NumCopies"]).Value);
        Assert.Equal([1L, 1L, 3L, 6L], Assert.IsType<PdfArray>(dictionary["PrintPageRange"]).Select(item => ((PdfInteger)item).Value));
        Assert.Equal(["PrintScaling"], Assert.IsType<PdfArray>(dictionary["Enforce"]).Select(item => ((PdfName)item).Value));

        // Assert: the values read back
        Assert.True(read.HideToolbar);
        Assert.False(read.HideMenubar);
        Assert.True(read.HideWindowUI);
        Assert.True(read.FitWindow);
        Assert.False(read.CenterWindow);
        Assert.True(read.DisplayDocTitle);
        Assert.Equal(PdfNonFullScreenPageMode.UseOptionalContent, read.NonFullScreenPageMode);
        Assert.Equal(PdfReadingDirection.RightToLeft, read.Direction);
        Assert.Equal(PdfPageBox.TrimBox, read.ViewArea);
        Assert.Equal(PdfPageBox.ArtBox, read.ViewClip);
        Assert.Equal(PdfPageBox.BleedBox, read.PrintArea);
        Assert.Equal(PdfPageBox.MediaBox, read.PrintClip);
        Assert.Equal(PdfPrintScaling.None, read.PrintScaling);
        Assert.Equal(PdfDuplexMode.DuplexFlipLongEdge, read.Duplex);
        Assert.True(read.PickTrayByPdfSize);
        Assert.Equal(4, read.NumCopies);
        Assert.True(read.EnforcePrintScaling);
        Assert.Equal([new PdfPageRange(0, 0), new PdfPageRange(2, 5)], read.GetPrintPageRanges());
        Assert.Empty(read.Issues);
    }

    /// <summary>
    ///     Proves that an incremental save writes an edit of a direct dictionary (through the changed catalog) and of an
    ///     indirect dictionary (through the changed object), keeps the original bytes, and adds a revision.
    /// </summary>
    /// <param name="indirect">Whether the dictionary is an indirect object.</param>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void PdfViewerPreferences_Write_IncrementalSave_PersistsEditsToDirectAndIndirectDictionary(bool indirect)
    {
        // Arrange: a file with a dictionary that has two entries
        var bytes = indirect
            ? ViewerPreferencesTestFile.ToBytes("/ViewerPreferences 5 0 R", (5, "<< /HideToolbar false /FitWindow true >>"))
            : ViewerPreferencesTestFile.ToBytes("/ViewerPreferences << /HideToolbar false /FitWindow true >>");
        using var document = PdfDocument.Open(bytes);

        // Act: change one entry, add one, and remove one, then save an update
        document.ViewerPreferences.HideToolbar = true;
        document.ViewerPreferences.DisplayDocTitle = true;
        document.ViewerPreferences.FitWindow = null;
        var updatedBytes = document.ToArray(new PdfSaveOptions { Mode = PdfSaveMode.Incremental });
        using var updated = PdfDocument.Open(updatedBytes);

        // Assert: the original bytes are untouched and one revision was added
        Assert.True(updatedBytes.AsSpan(0, bytes.Length).SequenceEqual(bytes));
        Assert.Equal(document.Revisions.Count + 1, updated.Revisions.Count);

        // Assert: the edits are in the updated file
        Assert.True(updated.ViewerPreferences.HideToolbar);
        Assert.True(updated.ViewerPreferences.DisplayDocTitle);
        Assert.Null(updated.ViewerPreferences.FitWindow);
        Assert.Equal(indirect, updated.Catalog.Get("ViewerPreferences") is PdfReference);

        // Assert: the original file still reads its own values
        using var original = PdfDocument.Open(bytes);
        Assert.False(original.ViewerPreferences.HideToolbar);
        Assert.True(original.ViewerPreferences.FitWindow);
    }

    /// <summary>
    ///     Proves that setting a property when the document has no dictionary, or an entry that is not a dictionary,
    ///     writes a new direct dictionary, and that an incremental save of that change is read back.
    /// </summary>
    [Fact]
    public void PdfViewerPreferences_Write_NoUsableDictionary_CreatesDirectDictionary()
    {
        // Arrange
        using var none = ViewerPreferencesTestFile.Open(string.Empty);
        using var number = ViewerPreferencesTestFile.Open("/ViewerPreferences 5");

        // Act
        none.ViewerPreferences.DisplayDocTitle = true;
        number.ViewerPreferences.Direction = PdfReadingDirection.RightToLeft;
        using var updatedNone = Update(none);
        using var updatedNumber = Update(number);

        // Assert: a direct dictionary with the entry, in the document and after the save
        Assert.IsType<PdfDictionary>(none.Catalog.Get("ViewerPreferences"));
        Assert.True(none.ViewerPreferences.IsPresent);
        Assert.True(updatedNone.ViewerPreferences.DisplayDocTitle);
        Assert.Equal(PdfReadingDirection.RightToLeft, updatedNumber.ViewerPreferences.Direction);
        Assert.Empty(updatedNumber.ViewerPreferences.Issues);
    }

    /// <summary>
    ///     Proves that setting null removes the entry, removes the dictionary when it becomes empty (direct or indirect),
    ///     never creates one, and keeps the dictionary while other entries are left.
    /// </summary>
    [Fact]
    public void PdfViewerPreferences_Write_Null_RemovesEntryAndEmptyDictionary()
    {
        // Arrange
        using var direct = ViewerPreferencesTestFile.OpenWithPreferences("/HideToolbar true /FitWindow true");
        using var indirect = ViewerPreferencesTestFile.Open("/ViewerPreferences 5 0 R", (5, "<< /HideToolbar true >>"));
        using var none = ViewerPreferencesTestFile.Open(string.Empty);

        // Act and assert: one entry of two goes, the dictionary stays; then the last one goes with the dictionary
        direct.ViewerPreferences.HideToolbar = null;
        Assert.True(direct.ViewerPreferences.IsPresent);
        Assert.Null(direct.ViewerPreferences.HideToolbar);
        Assert.True(direct.ViewerPreferences.FitWindow);
        direct.ViewerPreferences.FitWindow = null;
        Assert.False(direct.ViewerPreferences.IsPresent);
        Assert.False(direct.Catalog.ContainsKey("ViewerPreferences"));

        // Act and assert: the same for an indirect dictionary, and a null set on an absent entry changes nothing
        indirect.ViewerPreferences.HideToolbar = null;
        Assert.False(indirect.Catalog.ContainsKey("ViewerPreferences"));
        none.ViewerPreferences.Duplex = null;
        none.ViewerPreferences.NumCopies = null;
        none.ViewerPreferences.EnforcePrintScaling = null;
        none.ViewerPreferences.SetPrintPageRanges(null);
        Assert.False(none.Catalog.ContainsKey("ViewerPreferences"));

        // Act and assert: removing an entry that is absent leaves the dictionary and its other entries alone
        direct.ViewerPreferences.CenterWindow = true;
        direct.ViewerPreferences.Duplex = null;
        Assert.True(direct.ViewerPreferences.CenterWindow);
    }

    /// <summary>
    ///     Proves that the page ranges are written as one-based pairs in the given order, that null removes them, and that
    ///     an invalid set is refused and leaves the document unchanged.
    /// </summary>
    [Fact]
    public void PdfViewerPreferences_PageRanges_SetAndValidate_WritesPairsAndRefusesInvalid()
    {
        // Arrange
        using var document = ViewerPreferencesTestFile.Open(string.Empty);
        var preferences = document.ViewerPreferences;

        // Act: a valid set
        preferences.SetPrintPageRanges([new PdfPageRange(0, 2), new PdfPageRange(5, 5)]);

        // Assert: pairs of one-based page numbers, read back as the same ranges
        var stored = Assert.IsType<PdfArray>(preferences.Dictionary!["PrintPageRange"]);
        Assert.Equal([1L, 3L, 6L, 6L], stored.Select(item => ((PdfInteger)item).Value));
        Assert.Equal([new PdfPageRange(0, 2), new PdfPageRange(5, 5)], preferences.GetPrintPageRanges());
        Assert.NotSame(preferences.GetPrintPageRanges(), preferences.GetPrintPageRanges());

        // Assert: invalid sets are refused and leave the earlier value
        Assert.Throws<ArgumentException>(() => preferences.SetPrintPageRanges([]));
        Assert.Throws<ArgumentException>(() => preferences.SetPrintPageRanges([null!]));
        Assert.Throws<ArgumentException>(() => preferences.SetPrintPageRanges([new PdfPageRange(-1, 2)]));
        Assert.Throws<ArgumentException>(() => preferences.SetPrintPageRanges([new PdfPageRange(4, 3)]));
        Assert.Throws<ArgumentException>(() => preferences.SetPrintPageRanges(Enumerable.Repeat(new PdfPageRange(0, 0), PdfViewerPreferences.MaxPrintPageRanges + 1)));
        Assert.Equal([new PdfPageRange(0, 2), new PdfPageRange(5, 5)], preferences.GetPrintPageRanges());

        // Act and assert: the largest index is written without overflow and reads back, and null removes the entry
        // and the dictionary
        preferences.SetPrintPageRanges([new PdfPageRange(0, int.MaxValue - 1)]);
        Assert.Equal([new PdfPageRange(0, int.MaxValue - 1)], preferences.GetPrintPageRanges());
        preferences.SetPrintPageRanges([new PdfPageRange(int.MaxValue, int.MaxValue)]);
        Assert.Equal(int.MaxValue + 1L, ((PdfInteger)Assert.IsType<PdfArray>(preferences.Dictionary["PrintPageRange"])[0]).Value);
        Assert.Equal([new PdfPageRange(int.MaxValue, int.MaxValue)], preferences.GetPrintPageRanges());
        Assert.Empty(preferences.Issues);
        preferences.SetPrintPageRanges(null);
        Assert.False(preferences.IsPresent);
    }

    /// <summary>
    ///     Proves that a stored page number of 2,147,483,648 (the one-based number of the largest zero-based index)
    ///     reads as that index, so every range the setter writes reads back, and that the next number is malformed.
    /// </summary>
    [Fact]
    public void PdfViewerPreferences_GetPrintPageRanges_LargestPageNumber_ReadsAndBeyondIsMalformed()
    {
        // Arrange: a range ending at the largest accepted page number, and one past it
        using var largest = ViewerPreferencesTestFile.OpenWithPreferences("/PrintPageRange [1 2147483648]");
        using var beyond = ViewerPreferencesTestFile.OpenWithPreferences("/PrintPageRange [1 2147483649]");

        // Act and assert: the first reads as zero to int.MaxValue; the second is malformed and reported
        Assert.Equal([new PdfPageRange(0, int.MaxValue)], largest.ViewerPreferences.GetPrintPageRanges());
        Assert.Null(beyond.ViewerPreferences.GetPrintPageRanges());
        Assert.NotEmpty(beyond.ViewerPreferences.Issues);
    }

    /// <summary>
    ///     Proves that the enforce setter adds and removes only the print scaling name, keeps the other names, writes an
    ///     empty array for false, and removes an array it leaves empty for null.
    /// </summary>
    [Fact]
    public void PdfViewerPreferences_Enforce_Set_ChangesOnlyThePrintScalingName()
    {
        // Arrange: an array with another name, an array with only the print scaling, and no entry
        using var other = ViewerPreferencesTestFile.OpenWithPreferences("/Enforce [/Other]");
        using var only = ViewerPreferencesTestFile.OpenWithPreferences("/Enforce [/PrintScaling] /FitWindow true");
        using var none = ViewerPreferencesTestFile.Open(string.Empty);
        static string[] Names(PdfDocument document) =>
            [.. Assert.IsType<PdfArray>(ViewerPreferencesTestFile.Dictionary(document)["Enforce"]).Select(item => ((PdfName)item).Value)];

        // Act and assert: true adds the name once, and false and null remove it, keeping the other name
        Assert.False(other.ViewerPreferences.EnforcePrintScaling);
        other.ViewerPreferences.EnforcePrintScaling = true;
        other.ViewerPreferences.EnforcePrintScaling = true;
        Assert.Equal(["Other", "PrintScaling"], Names(other));
        Assert.True(other.ViewerPreferences.EnforcePrintScaling);
        other.ViewerPreferences.EnforcePrintScaling = false;
        Assert.Equal(["Other"], Names(other));
        other.ViewerPreferences.EnforcePrintScaling = true;
        other.ViewerPreferences.EnforcePrintScaling = null;
        Assert.Equal(["Other"], Names(other));

        // Act and assert: false leaves an empty array that reads false; null removes the array, then the dictionary if empty
        only.ViewerPreferences.EnforcePrintScaling = false;
        Assert.Empty(Names(only));
        Assert.False(only.ViewerPreferences.EnforcePrintScaling);
        only.ViewerPreferences.EnforcePrintScaling = null;
        Assert.False(ViewerPreferencesTestFile.Dictionary(only).ContainsKey("Enforce"));
        Assert.True(only.ViewerPreferences.FitWindow);

        // Act and assert: from nothing, true writes the array and false writes an empty one
        none.ViewerPreferences.EnforcePrintScaling = true;
        Assert.Equal(["PrintScaling"], Names(none));
        none.ViewerPreferences.EnforcePrintScaling = null;
        Assert.False(none.ViewerPreferences.IsPresent);
        none.ViewerPreferences.EnforcePrintScaling = false;
        Assert.Empty(Names(none));
    }

    /// <summary>
    ///     Proves that an enumeration value that is not a member and a number of copies below 1 are refused with an
    ///     argument exception, and that the document is left unchanged.
    /// </summary>
    [Fact]
    public void PdfViewerPreferences_Write_InvalidValues_RefusedAndDocumentUnchanged()
    {
        // Arrange
        using var document = ViewerPreferencesTestFile.Open(string.Empty);
        var preferences = document.ViewerPreferences;

        // Act and assert
        Assert.Throws<ArgumentOutOfRangeException>(() => preferences.NonFullScreenPageMode = (PdfNonFullScreenPageMode)99);
        Assert.Throws<ArgumentOutOfRangeException>(() => preferences.Direction = (PdfReadingDirection)99);
        Assert.Throws<ArgumentOutOfRangeException>(() => preferences.ViewArea = (PdfPageBox)99);
        Assert.Throws<ArgumentOutOfRangeException>(() => preferences.ViewClip = (PdfPageBox)(-1));
        Assert.Throws<ArgumentOutOfRangeException>(() => preferences.PrintArea = (PdfPageBox)99);
        Assert.Throws<ArgumentOutOfRangeException>(() => preferences.PrintClip = (PdfPageBox)99);
        Assert.Throws<ArgumentOutOfRangeException>(() => preferences.PrintScaling = (PdfPrintScaling)99);
        Assert.Throws<ArgumentOutOfRangeException>(() => preferences.Duplex = (PdfDuplexMode)99);
        Assert.Throws<ArgumentOutOfRangeException>(() => preferences.NumCopies = 0);
        Assert.Throws<ArgumentOutOfRangeException>(() => preferences.NumCopies = -3);
        Assert.False(preferences.IsPresent);
        Assert.False(document.Catalog.ContainsKey("ViewerPreferences"));

        // Assert: the smallest valid number is accepted
        preferences.NumCopies = 1;
        Assert.Equal(1, preferences.NumCopies);
    }

    /// <summary>
    ///     Proves that after the document is disposed every member of the dictionary view and of the document's viewer
    ///     settings throws the disposed-object exception.
    /// </summary>
    [Fact]
    public void PdfViewerPreferences_Disposed_EveryMember_ThrowsObjectDisposed()
    {
        // Arrange: a view taken before the document is disposed
        var document = ViewerPreferencesTestFile.OpenWithPreferences("/HideToolbar true");
        var preferences = document.ViewerPreferences;

        // Act
        document.Dispose();

        // Assert
        Assert.Throws<ObjectDisposedException>(() => document.ViewerPreferences);
        Assert.Throws<ObjectDisposedException>(() => document.PageLayout);
        Assert.Throws<ObjectDisposedException>(() => document.PageMode);
        Assert.Throws<ObjectDisposedException>(() => document.PageLayout = PdfPageLayout.OneColumn);
        Assert.Throws<ObjectDisposedException>(() => document.PageMode = PdfPageMode.UseOutlines);
        Assert.Throws<ObjectDisposedException>(() => preferences.IsPresent);
        Assert.Throws<ObjectDisposedException>(() => preferences.Dictionary);
        Assert.Throws<ObjectDisposedException>(() => preferences.Issues);
        Assert.Throws<ObjectDisposedException>(() => preferences.HideToolbar);
        Assert.Throws<ObjectDisposedException>(() => preferences.HideToolbar = false);
        Assert.Throws<ObjectDisposedException>(() => preferences.Direction);
        Assert.Throws<ObjectDisposedException>(() => preferences.NumCopies);
        Assert.Throws<ObjectDisposedException>(() => preferences.EnforcePrintScaling);
        Assert.Throws<ObjectDisposedException>(() => preferences.EnforcePrintScaling = true);
        Assert.Throws<ObjectDisposedException>(() => preferences.GetPrintPageRanges());
        Assert.Throws<ObjectDisposedException>(() => preferences.SetPrintPageRanges(null));
    }

    /// <summary>
    ///     Proves that a document without <c>/PageLayout</c> and <c>/PageMode</c> reads the specification's defaults, and
    ///     that every name of both reads as its value.
    /// </summary>
    [Fact]
    public void PdfDocument_PageLayoutMode_ReadEntries_DefaultsAndEveryName()
    {
        // Arrange and act: no entries
        using var none = ViewerPreferencesTestFile.Open(string.Empty);

        // Assert: the defaults, without changing the catalog
        Assert.Equal(PdfPageLayout.SinglePage, none.PageLayout);
        Assert.Equal(PdfPageMode.UseNone, none.PageMode);
        Assert.False(none.Catalog.ContainsKey("PageLayout"));
        Assert.False(none.Catalog.ContainsKey("PageMode"));

        // Assert: every layout name
        (string Name, PdfPageLayout Value)[] layouts =
        [
            ("SinglePage", PdfPageLayout.SinglePage), ("OneColumn", PdfPageLayout.OneColumn), ("TwoColumnLeft", PdfPageLayout.TwoColumnLeft),
            ("TwoColumnRight", PdfPageLayout.TwoColumnRight), ("TwoPageLeft", PdfPageLayout.TwoPageLeft), ("TwoPageRight", PdfPageLayout.TwoPageRight),
        ];
        foreach (var (name, value) in layouts)
        {
            using var document = ViewerPreferencesTestFile.Open($"/PageLayout /{name}");
            Assert.Equal(value, document.PageLayout);
        }

        // Assert: every mode name
        (string Name, PdfPageMode Value)[] modes =
        [
            ("UseNone", PdfPageMode.UseNone), ("UseOutlines", PdfPageMode.UseOutlines), ("UseThumbs", PdfPageMode.UseThumbs),
            ("FullScreen", PdfPageMode.FullScreen), ("UseOC", PdfPageMode.UseOptionalContent), ("UseAttachments", PdfPageMode.UseAttachments),
        ];
        foreach (var (name, value) in modes)
        {
            using var document = ViewerPreferencesTestFile.Open($"/PageMode /{name}");
            Assert.Equal(value, document.PageMode);
        }

        // Assert: an indirect name reads too
        using var indirect = ViewerPreferencesTestFile.Open("/PageMode 5 0 R", (5, "/UseOutlines"));
        Assert.Equal(PdfPageMode.UseOutlines, indirect.PageMode);
    }

    /// <summary>
    ///     Proves that an unknown name, a value that is not a name, the PDF null object, and a missing object all read as
    ///     the defaults, without throwing.
    /// </summary>
    [Theory]
    [InlineData("/Bogus")]
    [InlineData("5")]
    [InlineData("(UseOutlines)")]
    [InlineData("null")]
    [InlineData("99 0 R")]
    public void PdfDocument_PageLayoutMode_UnusableValue_ReadsAsDefault(string value)
    {
        // Arrange
        using var document = ViewerPreferencesTestFile.Open($"/PageLayout {value} /PageMode {value}");

        // Act and assert
        Assert.Equal(PdfPageLayout.SinglePage, document.PageLayout);
        Assert.Equal(PdfPageMode.UseNone, document.PageMode);
    }

    /// <summary>
    ///     Proves that setting the page layout and page mode writes the explicit name, even for the default, that it
    ///     reads back, that a full save and an incremental save both keep it, and that a value that is not a member is
    ///     refused.
    /// </summary>
    [Fact]
    public void PdfDocument_PageLayoutMode_Set_WritesExplicitNameAndSaves()
    {
        // Arrange: a created document, and an opened one that will get an incremental update
        using var created = PdfDocument.Create();
        created.AddPage(PdfPageSize.A4);
        using var opened = ViewerPreferencesTestFile.Open("/PageMode /FullScreen");

        // Act
        created.PageLayout = PdfPageLayout.TwoPageRight;
        created.PageMode = PdfPageMode.UseNone;
        opened.PageLayout = PdfPageLayout.TwoColumnLeft;
        opened.PageMode = PdfPageMode.UseAttachments;
        using var full = PdfDocument.Open(created.ToArray());
        using var updated = Update(opened);

        // Assert: the explicit names are stored, even the default
        Assert.Equal("TwoPageRight", Assert.IsType<PdfName>(created.Catalog["PageLayout"]).Value);
        Assert.Equal("UseNone", Assert.IsType<PdfName>(created.Catalog["PageMode"]).Value);
        Assert.Equal("UseAttachments", Assert.IsType<PdfName>(opened.Catalog["PageMode"]).Value);

        // Assert: both saves read back
        Assert.Equal(PdfPageLayout.TwoPageRight, full.PageLayout);
        Assert.Equal(PdfPageMode.UseNone, full.PageMode);
        Assert.Equal(PdfPageLayout.TwoColumnLeft, updated.PageLayout);
        Assert.Equal(PdfPageMode.UseAttachments, updated.PageMode);

        // Assert: a value that is not a member is refused and changes nothing
        Assert.Throws<ArgumentOutOfRangeException>(() => created.PageLayout = (PdfPageLayout)99);
        Assert.Throws<ArgumentOutOfRangeException>(() => created.PageMode = (PdfPageMode)99);
        Assert.Equal(PdfPageLayout.TwoPageRight, created.PageLayout);
        Assert.Equal(PdfPageMode.UseNone, created.PageMode);
    }
}
