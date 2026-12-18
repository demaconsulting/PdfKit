using DemaConsulting.PdfKit.Objects;

namespace DemaConsulting.PdfKit;

/// <summary>
///     The viewer settings members of <see cref="PdfDocument"/>: the viewer preferences, the page layout, and the page
///     mode that the catalog records for a viewer that opens the document.
/// </summary>
public sealed partial class PdfDocument
{
    /// <summary>
    ///     The catalog entry of the page layout.
    /// </summary>
    private const string PageLayoutKey = "PageLayout";

    /// <summary>
    ///     The catalog entry of the page mode.
    /// </summary>
    private const string PageModeKey = "PageMode";

    /// <summary>
    ///     The live view of the viewer preferences, created on first access.
    /// </summary>
    private PdfViewerPreferences? _viewerPreferences;

    /// <summary>
    ///     Gets the viewer preferences of the document: how a viewer presents the document window and how its print
    ///     dialog starts (the catalog's <c>/ViewerPreferences</c> dictionary).
    /// </summary>
    /// <remarks>
    ///     <para>
    ///         Never <see langword="null"/>: a document without the dictionary has an object whose
    ///         <see cref="PdfViewerPreferences.IsPresent"/> is false and whose properties are all null. It is a live
    ///         view of the catalog, not a snapshot, so reading is cheap and always shows what a save writes, and setting
    ///         a property writes the entry (see <see cref="PdfViewerPreferences"/>). The same instance is returned every
    ///         time.
    ///     </para>
    ///     <para>
    ///         A check that the title is shown instead of the file name is
    ///         <c>document.ViewerPreferences.DisplayDocTitle == true</c>.
    ///     </para>
    /// </remarks>
    /// <exception cref="ObjectDisposedException">Thrown when the document has been disposed.</exception>
    public PdfViewerPreferences ViewerPreferences
    {
        get
        {
            ThrowIfDisposed();
            return _viewerPreferences ??= new PdfViewerPreferences(this);
        }
    }

    /// <summary>
    ///     Gets or sets how a viewer lays out the pages when it opens the document, the catalog's <c>/PageLayout</c>
    ///     entry (ISO 32000-2 §7.7.2).
    /// </summary>
    /// <remarks>
    ///     <para>
    ///         Not nullable, unlike the viewer preferences: the specification fixes the default (<see cref="PdfPageLayout.SinglePage"/>),
    ///         every viewer applies it, and an absent entry carries nothing a caller acts on, so
    ///         <c>document.PageLayout == PdfPageLayout.OneColumn</c> needs no null handling. A missing entry, a value that is
    ///         not a name, an unknown name, and a catalog that cannot be loaded all read as <see cref="PdfPageLayout.SinglePage"/>,
    ///         without an issue. Whether the entry is stored at all is visible in <see cref="Catalog"/>.
    ///     </para>
    ///     <para>
    ///         Setting writes the explicit name, even for the default, so that what is set is stored and reads back. The
    ///         library does not change <see cref="Version"/> for a layout that a later PDF version introduced (the
    ///         two-page layouts are PDF 1.5); the caller owns the version. A full save and an incremental save both write
    ///         the change.
    ///     </para>
    /// </remarks>
    /// <exception cref="ArgumentOutOfRangeException">Thrown on set when the value is not a member of <see cref="PdfPageLayout"/>.</exception>
    /// <exception cref="ObjectDisposedException">Thrown when the document has been disposed.</exception>
    /// <exception cref="PdfFormatException">Thrown on set when the catalog cannot be loaded.</exception>
    public PdfPageLayout PageLayout
    {
        get => ReadCatalogName(PageLayoutKey, PdfViewerPreferences.PageLayoutNames) ?? PdfPageLayout.SinglePage;
        set
        {
            ThrowIfDisposed();
            Catalog[PageLayoutKey] = PdfViewerPreferences.PageLayoutNames.ToName(value);
        }
    }

    /// <summary>
    ///     Gets or sets what a viewer shows next to the pages when it opens the document, the catalog's
    ///     <c>/PageMode</c> entry (ISO 32000-2 §7.7.2).
    /// </summary>
    /// <remarks>
    ///     <para>
    ///         Not nullable, for the reasons given at <see cref="PageLayout"/>: the default is
    ///         <see cref="PdfPageMode.UseNone"/>, which a missing entry, a value that is not a name, an unknown name, and
    ///         a catalog that cannot be loaded all read as, without an issue. "The document opens with the bookmarks
    ///         shown" is <c>document.PageMode == PdfPageMode.UseOutlines</c>.
    ///     </para>
    ///     <para>
    ///         Setting writes the explicit name, even for the default. The library does not change
    ///         <see cref="Version"/> for a mode that a later PDF version introduced (<see cref="PdfPageMode.UseOptionalContent"/>
    ///         is PDF 1.5, <see cref="PdfPageMode.UseAttachments"/> is PDF 1.6); the caller owns the version. The mode
    ///         <see cref="PdfPageMode.FullScreen"/> is paired with
    ///         <see cref="PdfViewerPreferences.NonFullScreenPageMode"/>, which the library does not set for it.
    ///     </para>
    /// </remarks>
    /// <exception cref="ArgumentOutOfRangeException">Thrown on set when the value is not a member of <see cref="PdfPageMode"/>.</exception>
    /// <exception cref="ObjectDisposedException">Thrown when the document has been disposed.</exception>
    /// <exception cref="PdfFormatException">Thrown on set when the catalog cannot be loaded.</exception>
    public PdfPageMode PageMode
    {
        get => ReadCatalogName(PageModeKey, PdfViewerPreferences.PageModeNames) ?? PdfPageMode.UseNone;
        set
        {
            ThrowIfDisposed();
            Catalog[PageModeKey] = PdfViewerPreferences.PageModeNames.ToName(value);
        }
    }

    /// <summary>
    ///     Reads a catalog entry that holds one of a set of names.
    /// </summary>
    /// <typeparam name="T">The enumeration.</typeparam>
    /// <param name="key">The catalog entry name without the slash; must not be null.</param>
    /// <param name="names">The names of the enumeration's values; must not be null.</param>
    /// <returns>The value, or <see langword="null"/> when the entry is absent, not a known name, or cannot be loaded.</returns>
    /// <exception cref="ObjectDisposedException">Thrown when the document has been disposed.</exception>
    private T? ReadCatalogName<T>(string key, PdfViewerPreferences.NameMap<T> names)
        where T : struct, Enum
    {
        ThrowIfDisposed();
        try
        {
            return names.Parse(Resolve(Catalog.Get(key)));
        }
        catch (PdfException)
        {
            // A catalog or entry that cannot be loaded does not say
            return null;
        }
    }
}
