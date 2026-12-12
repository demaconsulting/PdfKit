using DemaConsulting.PdfKit.Objects;

namespace DemaConsulting.PdfKit;

/// <summary>
///     An optional content group (OCG, ISO 32000-2 §8.11.2): a named collection of content that a viewer can show or
///     hide, such as a layer.
/// </summary>
/// <remarks>
///     <para>
///         Content joins a group by marking it with <c>/OC</c> (<c>BDC /OC /name</c> in a content stream, or the
///         <c>/OC</c> entry of a form XObject, image XObject, or annotation). Whether the group is on is not stored in
///         the group but in the document's configurations: use <see cref="PdfOptionalContent.IsOn"/> (or
///         <see cref="IsOnByDefault"/> for the default configuration).
///     </para>
///     <para>
///         Reading never throws: a missing <c>/Name</c> reads as an empty string and a missing <c>/Intent</c> as
///         <c>View</c>. An immutable snapshot (except <see cref="IsOnByDefault"/>, which is set once when the
///         document's configurations are read); created only by <see cref="PdfOptionalContent"/>; thread-safe.
///     </para>
/// </remarks>
public sealed class PdfOptionalContentGroup
{
    /// <summary>
    ///     The intent <c>All</c>, which matches every requested intent.
    /// </summary>
    private const string AllIntents = "All";

    /// <summary>
    ///     Initializes a new instance of the <see cref="PdfOptionalContentGroup"/> class by reading a group dictionary.
    /// </summary>
    /// <param name="dictionary">The group dictionary.</param>
    /// <param name="objectId">The identifier of the group object, or null when it is direct.</param>
    /// <param name="resolver">The resolver of the dictionary's references.</param>
    /// <exception cref="ObjectDisposedException">Thrown when the resolver's document has been disposed.</exception>
    internal PdfOptionalContentGroup(PdfDictionary dictionary, PdfObjectId? objectId, IPdfObjectResolver resolver)
    {
        Dictionary = dictionary;
        ObjectId = objectId;
        Name = PdfOptionalContent.ReadText(dictionary.Get("Name"), resolver) ?? string.Empty;

        // /Intent is a name or an array of names and defaults to View
        var intents = PdfOptionalContent.ReadNames(dictionary.Get("Intent"), resolver);
        Intents = intents.Count > 0 ? intents : ["View"];
        Usage = new PdfOptionalContentUsage(PdfOptionalContent.ReadDictionary(dictionary.Get("Usage"), resolver), resolver);
    }

    /// <summary>
    ///     Gets the name shown to users (<c>/Name</c>); empty when the dictionary has none.
    /// </summary>
    public string Name { get; }

    /// <summary>
    ///     Gets the intents of the group (<c>/Intent</c>): <c>View</c> for content to be shown, <c>Design</c> for
    ///     content for the creator's tools, or <c>All</c>; <c>View</c> when the dictionary has none.
    /// </summary>
    public IReadOnlyList<string> Intents { get; }

    /// <summary>
    ///     Gets the usage information of the group (<c>/Usage</c>); never null, empty when the group has none.
    /// </summary>
    public PdfOptionalContentUsage Usage { get; }

    /// <summary>
    ///     Gets the group dictionary as stored in the document. It is the document's own mutable dictionary.
    /// </summary>
    public PdfDictionary Dictionary { get; }

    /// <summary>
    ///     Gets the identifier of the group object, or null when the group dictionary is written directly.
    /// </summary>
    public PdfObjectId? ObjectId { get; }

    /// <summary>
    ///     Gets a value indicating whether the group is on in the document's default configuration (<c>/D</c>), before
    ///     any automatic state (<c>/AS</c>) is applied: how a viewer shows the group when it opens the document.
    /// </summary>
    public bool IsOnByDefault { get; internal set; } = true;

    /// <summary>
    ///     Determines whether the group applies to an intent: its intents contain the intent or <c>All</c>.
    /// </summary>
    /// <param name="intent">The intent, for example <c>View</c>; null is read as <c>View</c>.</param>
    /// <returns><see langword="true"/> when the group applies to the intent.</returns>
    public bool HasIntent(string? intent)
    {
        var wanted = intent ?? "View";
        return Intents.Any(value => string.Equals(value, wanted, StringComparison.Ordinal) ||
            string.Equals(value, AllIntents, StringComparison.Ordinal));
    }

    /// <summary>
    ///     Describes the group, for diagnostics.
    /// </summary>
    /// <returns>The name and the group's default state.</returns>
    public override string ToString() => $"{Name} ({(IsOnByDefault ? "on" : "off")} by default)";
}
