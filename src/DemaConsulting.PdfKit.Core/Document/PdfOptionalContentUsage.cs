using DemaConsulting.PdfKit.Objects;

namespace DemaConsulting.PdfKit;

/// <summary>
///     The usage information of an optional content group (<c>/Usage</c>, ISO 32000-2 §8.11.4.4, Table 100): how the
///     group is meant to be used, typed for the entries that matter to consumers and raw for the rest.
/// </summary>
/// <remarks>
///     <para>
///         The viewing, printing, and export states drive the automatic state entries (<c>/AS</c>) of a configuration:
///         a group that says <c>/PrintState /OFF</c> is hidden when the document is printed. The zoom, language, user,
///         and page element entries describe viewer state (the zoom factor, the reader's language) that PdfKit cannot
///         know, so they are exposed but never applied. <see cref="Raw"/> is the dictionary as stored, for entries not
///         typed here.
///     </para>
///     <para>
///         Reading never throws: an entry that is missing or of the wrong type reads as <see langword="null"/>. An
///         immutable snapshot, created only by <see cref="PdfOptionalContent"/>; thread-safe.
///     </para>
/// </remarks>
public sealed class PdfOptionalContentUsage
{
    /// <summary>
    ///     Initializes a new instance of the <see cref="PdfOptionalContentUsage"/> class by reading a usage dictionary.
    /// </summary>
    /// <param name="raw">The usage dictionary, or null when the group has none (every member is then null).</param>
    /// <param name="resolver">The resolver of the dictionary's references.</param>
    /// <exception cref="ObjectDisposedException">Thrown when the resolver's document has been disposed.</exception>
    internal PdfOptionalContentUsage(PdfDictionary? raw, IPdfObjectResolver resolver)
    {
        Raw = raw ?? [];

        // Each category is a dictionary of its own; read the entries the library types
        var view = PdfOptionalContent.ReadDictionary(Raw.Get("View"), resolver);
        var print = PdfOptionalContent.ReadDictionary(Raw.Get("Print"), resolver);
        var export = PdfOptionalContent.ReadDictionary(Raw.Get("Export"), resolver);
        var zoom = PdfOptionalContent.ReadDictionary(Raw.Get("Zoom"), resolver);
        var language = PdfOptionalContent.ReadDictionary(Raw.Get("Language"), resolver);
        var creator = PdfOptionalContent.ReadDictionary(Raw.Get("CreatorInfo"), resolver);
        var user = PdfOptionalContent.ReadDictionary(Raw.Get("User"), resolver);
        var element = PdfOptionalContent.ReadDictionary(Raw.Get("PageElement"), resolver);
        ViewState = PdfOptionalContent.ReadOnOff(view?.Get("ViewState"), resolver);
        PrintState = PdfOptionalContent.ReadOnOff(print?.Get("PrintState"), resolver);
        PrintSubtype = PdfOptionalContent.ReadName(print?.Get("Subtype"), resolver);
        ExportState = PdfOptionalContent.ReadOnOff(export?.Get("ExportState"), resolver);
        ZoomMin = PdfOptionalContent.ReadNumber(zoom?.Get("min"), resolver);
        ZoomMax = PdfOptionalContent.ReadNumber(zoom?.Get("max"), resolver);
        LanguageCode = PdfOptionalContent.ReadText(language?.Get("Lang"), resolver);
        LanguagePreferred = PdfOptionalContent.ReadOnOff(language?.Get("Preferred"), resolver);
        CreatorInfoCreator = PdfOptionalContent.ReadText(creator?.Get("Creator"), resolver);
        CreatorInfoSubtype = PdfOptionalContent.ReadName(creator?.Get("Subtype"), resolver);
        UserType = PdfOptionalContent.ReadName(user?.Get("Type"), resolver);
        UserNames = PdfOptionalContent.ReadTexts(user?.Get("Name"), resolver);
        PageElementSubtype = PdfOptionalContent.ReadName(element?.Get("Subtype"), resolver);
    }

    /// <summary>
    ///     Gets the usage dictionary as stored; empty when the group has none. It is the document's own mutable
    ///     dictionary.
    /// </summary>
    public PdfDictionary Raw { get; }

    /// <summary>
    ///     Gets the viewing state (<c>/View /ViewState</c>): true for <c>/ON</c>, false for <c>/OFF</c>, null when not
    ///     stated.
    /// </summary>
    public bool? ViewState { get; }

    /// <summary>
    ///     Gets the printing state (<c>/Print /PrintState</c>): true for <c>/ON</c>, false for <c>/OFF</c>, null when
    ///     not stated.
    /// </summary>
    public bool? PrintState { get; }

    /// <summary>
    ///     Gets the kind of printed content the group holds (<c>/Print /Subtype</c>, for example <c>Watermark</c>), or
    ///     null.
    /// </summary>
    public string? PrintSubtype { get; }

    /// <summary>
    ///     Gets the export state (<c>/Export /ExportState</c>): true for <c>/ON</c>, false for <c>/OFF</c>, null when
    ///     not stated.
    /// </summary>
    public bool? ExportState { get; }

    /// <summary>
    ///     Gets the smallest magnification the group is meant for (<c>/Zoom /min</c>), or null. Exposed only: never
    ///     applied.
    /// </summary>
    public double? ZoomMin { get; }

    /// <summary>
    ///     Gets the largest magnification the group is meant for (<c>/Zoom /max</c>), or null. Exposed only: never
    ///     applied.
    /// </summary>
    public double? ZoomMax { get; }

    /// <summary>
    ///     Gets the language the group is for (<c>/Language /Lang</c>, for example <c>en-US</c>), or null. Exposed
    ///     only: never applied.
    /// </summary>
    public string? LanguageCode { get; }

    /// <summary>
    ///     Gets whether the group is the preferred one when no language matches exactly (<c>/Language /Preferred</c>),
    ///     or null.
    /// </summary>
    public bool? LanguagePreferred { get; }

    /// <summary>
    ///     Gets the application that created the group's content (<c>/CreatorInfo /Creator</c>), or null.
    /// </summary>
    public string? CreatorInfoCreator { get; }

    /// <summary>
    ///     Gets the kind of content the creator made (<c>/CreatorInfo /Subtype</c>, for example <c>Artwork</c>), or
    ///     null.
    /// </summary>
    public string? CreatorInfoSubtype { get; }

    /// <summary>
    ///     Gets the kind of user the group is for (<c>/User /Type</c>: <c>Ind</c>, <c>Ttl</c>, or <c>Org</c>), or
    ///     null. Exposed only: never applied.
    /// </summary>
    public string? UserType { get; }

    /// <summary>
    ///     Gets the names of the users the group is for (<c>/User /Name</c>); empty when none are given. Exposed only:
    ///     never applied.
    /// </summary>
    public IReadOnlyList<string> UserNames { get; }

    /// <summary>
    ///     Gets the kind of page element the group holds (<c>/PageElement /Subtype</c>: <c>HF</c>, <c>FG</c>,
    ///     <c>BG</c>, or <c>L</c>), or null.
    /// </summary>
    public string? PageElementSubtype { get; }
}
