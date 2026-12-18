using DemaConsulting.PdfKit.Objects;

namespace DemaConsulting.PdfKit;

/// <summary>
///     The viewer preferences of a document, the catalog's <c>/ViewerPreferences</c> dictionary: how a viewer presents
///     the document window and how its print dialog starts (ISO 32000-2 §12.2). Read and set through
///     <see cref="PdfDocument.ViewerPreferences"/>.
/// </summary>
/// <remarks>
///     <para>
///         <strong>A live view.</strong> The object keeps no values of its own: every property reads the catalog's
///         dictionary when it is called, and every setter writes it. It therefore always agrees with what a save writes
///         and with edits made to <see cref="PdfDocument.Catalog"/> or to <see cref="Dictionary"/> directly, and the
///         structure builder's <see cref="PdfStructureBuilder.DisplayDocumentTitle"/> is seen through
///         <see cref="DisplayDocTitle"/> as soon as the builder has written it (it completes before every save). Each property is a dictionary lookup, so reading is
///         cheap, and reading never changes the document.
///     </para>
///     <para>
///         <strong>Null means the file does not say.</strong> Every preference is nullable: <see langword="null"/> is
///         returned when the entry is missing, has the wrong type, or has a name or number this library does not know. The
///         specification's defaults are application-dependent for several entries (the duplex mode, the number of
///         copies, the page ranges, and the print scaling start from the print dialog's own state), so a default would
///         hide the difference between "the author chose it" and "nobody said". A check such as "the title is shown"
///         is <c>document.ViewerPreferences.DisplayDocTitle == true</c>. An entry that is present but unusable is also
///         reported in <see cref="Issues"/>; reading never throws for damaged data. The page layout and the page mode
///         are different: they are entries of the catalog with defaults the specification fixes, so
///         <see cref="PdfDocument.PageLayout"/> and <see cref="PdfDocument.PageMode"/> are not nullable.
///     </para>
///     <para>
///         <strong>Writing.</strong> Setting a property writes the entry into the dictionary, creating a direct
///         dictionary in the catalog when there is none (or when the catalog's entry is not a dictionary), and editing an
///         existing dictionary, direct or indirect, in place, so that a full save and an incremental save both write the
///         change. Setting <see langword="null"/> removes the entry, and removes <c>/ViewerPreferences</c> from the
///         catalog when it becomes empty, so <see cref="IsPresent"/> is false again; setting null never creates the
///         dictionary. A setter that takes an enumeration refuses a value that is not a defined member. The library does
///         not change <see cref="PdfDocument.Version"/> for an entry that a later PDF version introduced (for example
///         <c>/PrintScaling</c> in PDF 1.6 or <c>/Enforce</c> in PDF 2.0): the caller owns the version.
///     </para>
///     <para>
///         <strong>The structure builder.</strong> <see cref="PdfStructureBuilder"/> writes <c>/DisplayDocTitle true</c>
///         into this dictionary when it completes (see <see cref="PdfStructureBuilder.DisplayDocumentTitle"/>), and
///         restores the earlier value or removes the dictionary it created if the option is later turned off. Because the
///         object is a live view, a value set here before completion is replaced by <see langword="true"/> at that
///         point unless <see cref="PdfStructureBuilder.DisplayDocumentTitle"/> is false.
///     </para>
///     <para>
///         <strong>Thread safety.</strong> Not thread-safe, like the document that owns it: reads and writes use the
///         document's own mutable dictionaries. After the document is disposed every member throws
///         <see cref="ObjectDisposedException"/>.
///     </para>
/// </remarks>
/// <example>
///     <code language="csharp">
///     using var document = PdfDocument.Open(stream);
///
///     // Publishing guidelines: the title is shown instead of the file name
///     var showsTitle = document.ViewerPreferences.DisplayDocTitle == true;
///
///     // Ask a viewer to show the title and open without the toolbar, then save an update
///     document.ViewerPreferences.DisplayDocTitle = true;
///     document.ViewerPreferences.HideToolbar = true;
///     document.Save("updated.pdf", new PdfSaveOptions { Mode = PdfSaveMode.Incremental });
///
///     // What was present but unusable
///     foreach (var issue in document.ViewerPreferences.Issues)
///     {
///         Console.WriteLine(issue.Message);
///     }
///     </code>
/// </example>
public sealed partial class PdfViewerPreferences
{
    /// <summary>
    ///     The catalog entry that holds the dictionary.
    /// </summary>
    private const string ViewerPreferencesKey = "ViewerPreferences";

    /// <summary>
    ///     The document whose catalog holds the dictionary.
    /// </summary>
    private readonly PdfDocument _document;

    /// <summary>
    ///     Initializes a new instance of the <see cref="PdfViewerPreferences"/> class.
    /// </summary>
    /// <param name="document">The document whose catalog holds the dictionary; must not be null.</param>
    /// <exception cref="ArgumentNullException">Thrown when <paramref name="document"/> is null.</exception>
    internal PdfViewerPreferences(PdfDocument document)
    {
        ArgumentNullException.ThrowIfNull(document);
        _document = document;
    }

    /// <summary>
    ///     Gets a value indicating whether the catalog has a <c>/ViewerPreferences</c> dictionary.
    /// </summary>
    /// <remarks>
    ///     An empty dictionary is present. A catalog entry that is not a dictionary, or that cannot be loaded, is not
    ///     present (and is reported in <see cref="Issues"/>).
    /// </remarks>
    /// <exception cref="ObjectDisposedException">Thrown when the document has been disposed.</exception>
    public bool IsPresent => Dictionary is not null;

    /// <summary>
    ///     Gets the live <c>/ViewerPreferences</c> dictionary, or <see langword="null"/> when the document has none.
    /// </summary>
    /// <remarks>
    ///     Use it for entries without a property (for example <c>/Type</c> or a producer's own keys). It is the
    ///     document's own dictionary, so a change made to it is saved and is seen by every property at once. Setting
    ///     any property creates it when it is absent.
    /// </remarks>
    /// <exception cref="ObjectDisposedException">Thrown when the document has been disposed.</exception>
    public PdfDictionary? Dictionary
    {
        get
        {
            _document.ThrowIfDisposed();
            try
            {
                return FindDictionary(_document.Catalog);
            }
            catch (PdfException)
            {
                // A catalog that cannot be loaded has no viewer preferences
                return null;
            }
        }
    }

    /// <summary>
    ///     Gets the problems found in the stored entries: one warning for each entry that is present but is not usable.
    /// </summary>
    /// <remarks>
    ///     A snapshot, worked out from the dictionary on each call, in the order of the properties. Each issue has the
    ///     kind <see cref="PdfIssueKind.MetadataDefect"/>. An entry has a problem when it has the wrong type, a name
    ///     or number that is not one of the documented values (a <c>/NumCopies</c> below 1, a <c>/PrintPageRange</c>
    ///     that is not pairs of page numbers in order), or cannot be loaded; the property then reads as
    ///     <see langword="null"/>. A catalog <c>/ViewerPreferences</c> entry that is not a dictionary is one issue. An
    ///     entry that is absent, or the PDF null object, is not a problem. Keys that are not listed here are ignored.
    /// </remarks>
    /// <exception cref="ObjectDisposedException">Thrown when the document has been disposed.</exception>
    public IReadOnlyList<PdfIssue> Issues
    {
        get
        {
            _document.ThrowIfDisposed();
            var issues = new List<PdfIssue>();

            // Find the dictionary without hiding why it cannot be used
            PdfObject entry;
            try
            {
                entry = _document.Resolve(_document.Catalog.Get(ViewerPreferencesKey));
            }
            catch (PdfException exception)
            {
                issues.Add(IssueFactory.CreateMetadataDefect($"The catalog's /ViewerPreferences entry cannot be loaded: {exception.Message}"));
                return issues.AsReadOnly();
            }

            if (entry is PdfNull)
            {
                return issues.AsReadOnly();
            }

            if (entry is not PdfDictionary dictionary)
            {
                issues.Add(IssueFactory.CreateMetadataDefect("The catalog's /ViewerPreferences entry is not a dictionary, so no viewer preferences are read."));
                return issues.AsReadOnly();
            }

            // One warning per entry that is present and not usable
            foreach (var rule in Rules)
            {
                PdfObject value;
                try
                {
                    value = _document.Resolve(dictionary.Get(rule.Key));
                }
                catch (PdfException exception)
                {
                    issues.Add(IssueFactory.CreateMetadataDefect($"The viewer preference /{rule.Key} cannot be loaded: {exception.Message}"));
                    continue;
                }

                if (value is not PdfNull && !rule.IsUsable(_document, value))
                {
                    issues.Add(IssueFactory.CreateMetadataDefect($"The viewer preference /{rule.Key} is not {rule.Expected}, so it is read as not set."));
                }
            }

            return issues.AsReadOnly();
        }
    }

    /// <summary>
    ///     Gets or sets whether a viewer hides its toolbars when the document is active (<c>/HideToolbar</c>); null
    ///     when the document does not say (the specification's default is false).
    /// </summary>
    /// <exception cref="ObjectDisposedException">Thrown when the document has been disposed.</exception>
    /// <exception cref="PdfFormatException">Thrown on set when the catalog cannot be loaded.</exception>
    public bool? HideToolbar
    {
        get => ReadBoolean("HideToolbar");
        set => Write("HideToolbar", value is { } flag ? PdfBoolean.FromValue(flag) : null);
    }

    /// <summary>
    ///     Gets or sets whether a viewer hides its menu bar when the document is active (<c>/HideMenubar</c>); null when
    ///     the document does not say (the specification's default is false).
    /// </summary>
    /// <exception cref="ObjectDisposedException">Thrown when the document has been disposed.</exception>
    /// <exception cref="PdfFormatException">Thrown on set when the catalog cannot be loaded.</exception>
    public bool? HideMenubar
    {
        get => ReadBoolean("HideMenubar");
        set => Write("HideMenubar", value is { } flag ? PdfBoolean.FromValue(flag) : null);
    }

    /// <summary>
    ///     Gets or sets whether a viewer hides the user interface elements in the document's window, such as scroll
    ///     bars and navigation controls, leaving only the pages (<c>/HideWindowUI</c>); null when the document does not
    ///     say (the specification's default is false).
    /// </summary>
    /// <exception cref="ObjectDisposedException">Thrown when the document has been disposed.</exception>
    /// <exception cref="PdfFormatException">Thrown on set when the catalog cannot be loaded.</exception>
    public bool? HideWindowUI
    {
        get => ReadBoolean("HideWindowUI");
        set => Write("HideWindowUI", value is { } flag ? PdfBoolean.FromValue(flag) : null);
    }

    /// <summary>
    ///     Gets or sets whether a viewer resizes the document's window to fit the first displayed page
    ///     (<c>/FitWindow</c>); null when the document does not say (the specification's default is false).
    /// </summary>
    /// <exception cref="ObjectDisposedException">Thrown when the document has been disposed.</exception>
    /// <exception cref="PdfFormatException">Thrown on set when the catalog cannot be loaded.</exception>
    public bool? FitWindow
    {
        get => ReadBoolean("FitWindow");
        set => Write("FitWindow", value is { } flag ? PdfBoolean.FromValue(flag) : null);
    }

    /// <summary>
    ///     Gets or sets whether a viewer positions the document's window in the center of the screen
    ///     (<c>/CenterWindow</c>); null when the document does not say (the specification's default is false).
    /// </summary>
    /// <exception cref="ObjectDisposedException">Thrown when the document has been disposed.</exception>
    /// <exception cref="PdfFormatException">Thrown on set when the catalog cannot be loaded.</exception>
    public bool? CenterWindow
    {
        get => ReadBoolean("CenterWindow");
        set => Write("CenterWindow", value is { } flag ? PdfBoolean.FromValue(flag) : null);
    }

    /// <summary>
    ///     Gets or sets whether the window's title bar shows the document title (the <c>/Title</c> of the information
    ///     dictionary or the XMP title) instead of the file name (<c>/DisplayDocTitle</c>, PDF 1.4); null when the
    ///     document does not say (the specification's default is false).
    /// </summary>
    /// <remarks>
    ///     PDF/UA requires true, and <see cref="PdfUaChecker"/> reports <see cref="PdfUaIssueKind.DisplayTitleNotSet"/>
    ///     for anything else, including null. <see cref="PdfStructureBuilder"/> writes true when it completes unless its
    ///     <see cref="PdfStructureBuilder.DisplayDocumentTitle"/> is false, which replaces a false set here.
    /// </remarks>
    /// <exception cref="ObjectDisposedException">Thrown when the document has been disposed.</exception>
    /// <exception cref="PdfFormatException">Thrown on set when the catalog cannot be loaded.</exception>
    public bool? DisplayDocTitle
    {
        get => ReadBoolean("DisplayDocTitle");
        set => Write("DisplayDocTitle", value is { } flag ? PdfBoolean.FromValue(flag) : null);
    }

    /// <summary>
    ///     Gets or sets what a viewer shows next to the pages when it leaves full-screen mode
    ///     (<c>/NonFullScreenPageMode</c>); null when the document does not say (the specification's default is
    ///     <see cref="PdfNonFullScreenPageMode.UseNone"/>).
    /// </summary>
    /// <exception cref="ArgumentOutOfRangeException">Thrown on set when the value is not a member of <see cref="PdfNonFullScreenPageMode"/>.</exception>
    /// <exception cref="ObjectDisposedException">Thrown when the document has been disposed.</exception>
    /// <exception cref="PdfFormatException">Thrown on set when the catalog cannot be loaded.</exception>
    public PdfNonFullScreenPageMode? NonFullScreenPageMode
    {
        get => ReadName("NonFullScreenPageMode", NonFullScreenPageModeNames);
        set => Write("NonFullScreenPageMode", value is { } mode ? NonFullScreenPageModeNames.ToName(mode) : null);
    }

    /// <summary>
    ///     Gets or sets the predominant reading order of the text (<c>/Direction</c>, PDF 1.3); null when the document
    ///     does not say (the specification's default is <see cref="PdfReadingDirection.LeftToRight"/>).
    /// </summary>
    /// <exception cref="ArgumentOutOfRangeException">Thrown on set when the value is not a member of <see cref="PdfReadingDirection"/>.</exception>
    /// <exception cref="ObjectDisposedException">Thrown when the document has been disposed.</exception>
    /// <exception cref="PdfFormatException">Thrown on set when the catalog cannot be loaded.</exception>
    public PdfReadingDirection? Direction
    {
        get => ReadName("Direction", DirectionNames);
        set => Write("Direction", value is { } direction ? DirectionNames.ToName(direction) : null);
    }

    /// <summary>
    ///     Gets or sets the page boundary a viewer displays on screen (<c>/ViewArea</c>, PDF 1.4); null when the
    ///     document does not say (the specification's default is <see cref="PdfPageBox.CropBox"/>).
    /// </summary>
    /// <remarks>Viewers are not required to honor this entry.</remarks>
    /// <exception cref="ArgumentOutOfRangeException">Thrown on set when the value is not a member of <see cref="PdfPageBox"/>.</exception>
    /// <exception cref="ObjectDisposedException">Thrown when the document has been disposed.</exception>
    /// <exception cref="PdfFormatException">Thrown on set when the catalog cannot be loaded.</exception>
    public PdfPageBox? ViewArea
    {
        get => ReadName("ViewArea", PageBoxNames);
        set => Write("ViewArea", value is { } box ? PageBoxNames.ToName(box) : null);
    }

    /// <summary>
    ///     Gets or sets the page boundary a viewer clips the displayed page to (<c>/ViewClip</c>, PDF 1.4); null when
    ///     the document does not say (the specification's default is <see cref="PdfPageBox.CropBox"/>).
    /// </summary>
    /// <remarks>Viewers are not required to honor this entry.</remarks>
    /// <exception cref="ArgumentOutOfRangeException">Thrown on set when the value is not a member of <see cref="PdfPageBox"/>.</exception>
    /// <exception cref="ObjectDisposedException">Thrown when the document has been disposed.</exception>
    /// <exception cref="PdfFormatException">Thrown on set when the catalog cannot be loaded.</exception>
    public PdfPageBox? ViewClip
    {
        get => ReadName("ViewClip", PageBoxNames);
        set => Write("ViewClip", value is { } box ? PageBoxNames.ToName(box) : null);
    }

    /// <summary>
    ///     Gets or sets the page boundary a viewer prints (<c>/PrintArea</c>, PDF 1.4); null when the document does not
    ///     say (the specification's default is <see cref="PdfPageBox.CropBox"/>).
    /// </summary>
    /// <remarks>Viewers are not required to honor this entry.</remarks>
    /// <exception cref="ArgumentOutOfRangeException">Thrown on set when the value is not a member of <see cref="PdfPageBox"/>.</exception>
    /// <exception cref="ObjectDisposedException">Thrown when the document has been disposed.</exception>
    /// <exception cref="PdfFormatException">Thrown on set when the catalog cannot be loaded.</exception>
    public PdfPageBox? PrintArea
    {
        get => ReadName("PrintArea", PageBoxNames);
        set => Write("PrintArea", value is { } box ? PageBoxNames.ToName(box) : null);
    }

    /// <summary>
    ///     Gets or sets the page boundary a viewer clips the printed page to (<c>/PrintClip</c>, PDF 1.4); null when
    ///     the document does not say (the specification's default is <see cref="PdfPageBox.CropBox"/>).
    /// </summary>
    /// <remarks>Viewers are not required to honor this entry.</remarks>
    /// <exception cref="ArgumentOutOfRangeException">Thrown on set when the value is not a member of <see cref="PdfPageBox"/>.</exception>
    /// <exception cref="ObjectDisposedException">Thrown when the document has been disposed.</exception>
    /// <exception cref="PdfFormatException">Thrown on set when the catalog cannot be loaded.</exception>
    public PdfPageBox? PrintClip
    {
        get => ReadName("PrintClip", PageBoxNames);
        set => Write("PrintClip", value is { } box ? PageBoxNames.ToName(box) : null);
    }

    /// <summary>
    ///     Gets or sets the page scaling a viewer's print dialog starts with (<c>/PrintScaling</c>, PDF 1.6); null when
    ///     the document does not say (the specification's default is <see cref="PdfPrintScaling.AppDefault"/>).
    /// </summary>
    /// <exception cref="ArgumentOutOfRangeException">Thrown on set when the value is not a member of <see cref="PdfPrintScaling"/>.</exception>
    /// <exception cref="ObjectDisposedException">Thrown when the document has been disposed.</exception>
    /// <exception cref="PdfFormatException">Thrown on set when the catalog cannot be loaded.</exception>
    public PdfPrintScaling? PrintScaling
    {
        get => ReadName("PrintScaling", PrintScalingNames);
        set => Write("PrintScaling", value is { } scaling ? PrintScalingNames.ToName(scaling) : null);
    }

    /// <summary>
    ///     Gets or sets the paper-handling option a viewer's print dialog starts with (<c>/Duplex</c>, PDF 1.7); null
    ///     when the document does not say.
    /// </summary>
    /// <exception cref="ArgumentOutOfRangeException">Thrown on set when the value is not a member of <see cref="PdfDuplexMode"/>.</exception>
    /// <exception cref="ObjectDisposedException">Thrown when the document has been disposed.</exception>
    /// <exception cref="PdfFormatException">Thrown on set when the catalog cannot be loaded.</exception>
    public PdfDuplexMode? Duplex
    {
        get => ReadName("Duplex", DuplexNames);
        set => Write("Duplex", value is { } mode ? DuplexNames.ToName(mode) : null);
    }

    /// <summary>
    ///     Gets or sets whether a viewer's print dialog chooses the paper tray by the size of the document's pages
    ///     (<c>/PickTrayByPDFSize</c>, PDF 1.7); null when the document does not say (the print dialog's own setting
    ///     applies).
    /// </summary>
    /// <exception cref="ObjectDisposedException">Thrown when the document has been disposed.</exception>
    /// <exception cref="PdfFormatException">Thrown on set when the catalog cannot be loaded.</exception>
    public bool? PickTrayByPdfSize
    {
        get => ReadBoolean("PickTrayByPDFSize");
        set => Write("PickTrayByPDFSize", value is { } flag ? PdfBoolean.FromValue(flag) : null);
    }

    /// <summary>
    ///     Gets or sets the number of copies a viewer's print dialog starts with (<c>/NumCopies</c>, PDF 1.7); null when
    ///     the document does not say (the print dialog's own setting applies).
    /// </summary>
    /// <remarks>
    ///     A stored value below 1, or one that is not a whole number, reads as <see langword="null"/> and is reported in
    ///     <see cref="Issues"/>.
    /// </remarks>
    /// <exception cref="ArgumentOutOfRangeException">Thrown on set when the value is below 1.</exception>
    /// <exception cref="ObjectDisposedException">Thrown when the document has been disposed.</exception>
    /// <exception cref="PdfFormatException">Thrown on set when the catalog cannot be loaded.</exception>
    public int? NumCopies
    {
        get => Lookup("NumCopies") is { } value ? ParseNumCopies(value) : null;
        set
        {
            if (value is < 1)
            {
                throw new ArgumentOutOfRangeException(nameof(value), value, "The number of copies must be at least 1.");
            }

            Write("NumCopies", value is { } count ? new PdfInteger(count) : null);
        }
    }

    /// <summary>
    ///     Gets or sets whether the document asks a viewer not to let the user override the print scaling
    ///     (<c>/Enforce</c> containing <c>/PrintScaling</c>, PDF 2.0); null when the document has no valid
    ///     <c>/Enforce</c> array.
    /// </summary>
    /// <remarks>
    ///     <para>
    ///         <see langword="true"/> means the array names <c>/PrintScaling</c>; <see langword="false"/> means the
    ///         array exists and does not. Setting <see langword="true"/> adds the name (creating the array when needed)
    ///         and setting <see langword="false"/> writes an array without it; both keep any other name in the array.
    ///         Setting <see langword="null"/> removes the name and removes the array when nothing else is left in it.
    ///     </para>
    ///     <para>
    ///         The viewer preference is meaningful together with <see cref="PrintScaling"/>; the library does not set
    ///         either for the other.
    ///     </para>
    /// </remarks>
    /// <exception cref="ObjectDisposedException">Thrown when the document has been disposed.</exception>
    /// <exception cref="PdfFormatException">Thrown on set when the catalog cannot be loaded.</exception>
    public bool? EnforcePrintScaling
    {
        get => Lookup("Enforce") is { } value ? ParseEnforce(_document, value) : null;
        set => WriteEnforce(value);
    }

    /// <summary>
    ///     Gets the page ranges a viewer's print dialog starts with (<c>/PrintPageRange</c>, PDF 1.7), or
    ///     <see langword="null"/> when the document does not say.
    /// </summary>
    /// <remarks>
    ///     A new list is built from the stored array on every call, which is why this is a method: the caller owns the
    ///     result. The file stores one-based page numbers; the ranges are zero-based. An entry that is malformed (not an
    ///     array of pairs, an odd number of elements, a page number below 1, a pair that runs backwards, or more than
    ///     10,000 pairs) reads as <see langword="null"/> and is reported in <see cref="Issues"/>. An empty array is
    ///     returned as an empty list.
    /// </remarks>
    /// <returns>The ranges in the stored order, or <see langword="null"/>.</returns>
    /// <exception cref="ObjectDisposedException">Thrown when the document has been disposed.</exception>
    public IReadOnlyList<PdfPageRange>? GetPrintPageRanges() =>
        Lookup("PrintPageRange") is { } value ? ParsePageRanges(_document, value)?.AsReadOnly() : null;

    /// <summary>
    ///     Sets the page ranges a viewer's print dialog starts with (<c>/PrintPageRange</c>, PDF 1.7), or removes the
    ///     entry.
    /// </summary>
    /// <remarks>
    ///     The ranges are zero-based and inclusive; they are written as one-based pairs of integers in the given order,
    ///     so <see cref="GetPrintPageRanges"/> reads the same ranges back. The ranges are not checked against the page
    ///     count, so they may be set before the pages are added.
    /// </remarks>
    /// <param name="ranges">The ranges; <see langword="null"/> removes the entry. Must not be empty or hold more than 10,000 ranges.</param>
    /// <exception cref="ArgumentException">
    ///     Thrown when <paramref name="ranges"/> is empty or holds more than 10,000 ranges, a range is null, an index is
    ///     negative, or a range ends before it starts.
    /// </exception>
    /// <exception cref="ObjectDisposedException">Thrown when the document has been disposed.</exception>
    /// <exception cref="PdfFormatException">Thrown when the catalog cannot be loaded.</exception>
    public void SetPrintPageRanges(IEnumerable<PdfPageRange>? ranges)
    {
        // Check everything before touching the document, so a refusal changes nothing
        _document.ThrowIfDisposed();
        if (ranges is null)
        {
            Write("PrintPageRange", null);
            return;
        }

        var pairs = new PdfArray();
        var count = 0;
        foreach (var range in ranges)
        {
            if (range is null)
            {
                throw new ArgumentException("A page range must not be null.", nameof(ranges));
            }

            if (range.FirstPageIndex < 0 || range.LastPageIndex < range.FirstPageIndex)
            {
                throw new ArgumentException(
                    $"The page range {range.FirstPageIndex}-{range.LastPageIndex} must have a first index of at least 0 and a last index not before the first.",
                    nameof(ranges));
            }

            if (++count > MaxPrintPageRanges)
            {
                throw new ArgumentException($"At most {MaxPrintPageRanges} page ranges are allowed.", nameof(ranges));
            }

            // The file counts pages from 1; the index is below int.MaxValue + 1, so a long holds it
            pairs.Add(new PdfInteger((long)range.FirstPageIndex + 1));
            pairs.Add(new PdfInteger((long)range.LastPageIndex + 1));
        }

        if (count == 0)
        {
            throw new ArgumentException("At least one page range is required; pass null to remove the entry.", nameof(ranges));
        }

        Write("PrintPageRange", pairs);
    }

    /// <summary>
    ///     Finds the dictionary in a catalog.
    /// </summary>
    /// <param name="catalog">The catalog; must not be null.</param>
    /// <returns>The dictionary, or <see langword="null"/> when the entry is absent, not a dictionary, or cannot be loaded.</returns>
    private PdfDictionary? FindDictionary(PdfDictionary catalog)
    {
        try
        {
            return _document.Resolve(catalog.Get(ViewerPreferencesKey)) as PdfDictionary;
        }
        catch (PdfException)
        {
            // An entry that cannot be loaded is not a dictionary
            return null;
        }
    }

    /// <summary>
    ///     Reads the resolved value of an entry.
    /// </summary>
    /// <param name="key">The entry name without the slash; must not be null.</param>
    /// <returns>The value, or <see langword="null"/> when the entry is absent, the PDF null object, or cannot be loaded.</returns>
    private PdfObject? Lookup(string key)
    {
        if (Dictionary is not { } dictionary)
        {
            return null;
        }

        try
        {
            return _document.Resolve(dictionary.Get(key)) is { } value and not PdfNull ? value : null;
        }
        catch (PdfException)
        {
            // An entry that cannot be loaded is not stated
            return null;
        }
    }

    /// <summary>
    ///     Reads a boolean entry.
    /// </summary>
    /// <param name="key">The entry name without the slash; must not be null.</param>
    /// <returns>The value, or <see langword="null"/> when the entry is absent or not a boolean.</returns>
    private bool? ReadBoolean(string key) => Lookup(key) is PdfBoolean flag ? flag.Value : null;

    /// <summary>
    ///     Reads an entry whose value is one of a set of names.
    /// </summary>
    /// <typeparam name="T">The enumeration.</typeparam>
    /// <param name="key">The entry name without the slash; must not be null.</param>
    /// <param name="names">The names of the enumeration's values; must not be null.</param>
    /// <returns>The value, or <see langword="null"/> when the entry is absent or not one of the names.</returns>
    private T? ReadName<T>(string key, NameMap<T> names)
        where T : struct, Enum => Lookup(key) is { } value ? names.Parse(value) : null;

    /// <summary>
    ///     Writes an entry, or removes it.
    /// </summary>
    /// <remarks>
    ///     Writing creates the dictionary when needed. Removing never creates it, and removes it from the catalog when
    ///     the removal leaves it empty.
    /// </remarks>
    /// <param name="key">The entry name without the slash; must not be null.</param>
    /// <param name="value">The value, or <see langword="null"/> to remove the entry.</param>
    /// <exception cref="ObjectDisposedException">Thrown when the document has been disposed.</exception>
    /// <exception cref="PdfFormatException">Thrown when the catalog cannot be loaded.</exception>
    private void Write(string key, PdfObject? value)
    {
        _document.ThrowIfDisposed();
        var catalog = _document.Catalog;
        var dictionary = FindDictionary(catalog);
        if (value is null)
        {
            if (dictionary is not null && dictionary.Remove(key) && dictionary.Count == 0)
            {
                catalog.Remove(ViewerPreferencesKey);
            }

            return;
        }

        // A catalog entry that is absent or not a dictionary is replaced by a new direct dictionary
        if (dictionary is null)
        {
            dictionary = new PdfDictionary();
            catalog[ViewerPreferencesKey] = dictionary;
        }

        dictionary[key] = value;
    }

    /// <summary>
    ///     Sets or clears the <c>/PrintScaling</c> name in the <c>/Enforce</c> array.
    /// </summary>
    /// <param name="value">
    ///     True to make sure the array names the print scaling, false to make sure the array exists without it, null to
    ///     remove the name (and the array when it is left empty).
    /// </param>
    /// <exception cref="ObjectDisposedException">Thrown when the document has been disposed.</exception>
    /// <exception cref="PdfFormatException">Thrown when the catalog cannot be loaded.</exception>
    private void WriteEnforce(bool? value)
    {
        _document.ThrowIfDisposed();
        var existing = Dictionary is { } dictionary ? SafeResolve(dictionary.Get("Enforce")) as PdfArray : null;
        if (existing is null)
        {
            // No usable array: true and false write a new one, null removes whatever malformed value is stored
            var created = new PdfArray();
            if (value == true)
            {
                created.Add(new PdfName(PrintScalingName));
            }

            Write("Enforce", value is null ? null : created);
            return;
        }

        // Edit the array in place, so another name in it and an indirect array stay as they are
        var named = existing.Any(element => SafeIsPrintScalingName(element));
        if (value == true && !named)
        {
            existing.Add(new PdfName(PrintScalingName));
        }
        else if (value != true)
        {
            for (var index = existing.Count - 1; index >= 0; index--)
            {
                if (SafeIsPrintScalingName(existing[index]))
                {
                    existing.RemoveAt(index);
                }
            }

            if (value is null && existing.Count == 0)
            {
                Write("Enforce", null);
            }
        }
    }

    /// <summary>
    ///     Resolves an object, treating one that cannot be loaded as absent.
    /// </summary>
    /// <param name="value">The value to resolve; may be null.</param>
    /// <returns>The resolved object, or <see langword="null"/> when it cannot be loaded.</returns>
    private PdfObject? SafeResolve(PdfObject? value)
    {
        try
        {
            return _document.Resolve(value);
        }
        catch (PdfException)
        {
            return null;
        }
    }

    /// <summary>
    ///     Determines whether an array element is the name <c>/PrintScaling</c>, treating one that cannot be loaded as not.
    /// </summary>
    /// <param name="element">The array element; must not be null.</param>
    /// <returns><see langword="true"/> when the element is that name.</returns>
    private bool SafeIsPrintScalingName(PdfObject element) => SafeResolve(element) is PdfName { Value: PrintScalingName };
}
