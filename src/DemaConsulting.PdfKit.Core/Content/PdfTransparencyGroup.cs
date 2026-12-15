using DemaConsulting.PdfKit.Content;
using DemaConsulting.PdfKit.Objects;

namespace DemaConsulting.PdfKit;

/// <summary>
///     The transparency group attributes of a form XObject: its blending color space and whether it is isolated or
///     knockout (ISO 32000-2 §11.6.6).
/// </summary>
/// <remarks>
///     <para>
///         A form with a transparency group is composited as one unit: its contents are blended with each other
///         first, and the result is then blended with the page, so for example an opacity set around the form applies
///         to the whole drawing instead of to each overlapping shape. An isolated group is composited against a fully
///         transparent backdrop instead of the page; in a knockout group each element replaces, rather than blends
///         with, the elements drawn before it.
///     </para>
///     <para>
///         The object is an immutable record with value equality and is thread-safe. Transparency groups need PDF
///         1.4; the document version is not raised automatically.
///     </para>
/// </remarks>
public sealed record PdfTransparencyGroup
{
    /// <summary>
    ///     The <c>/Type</c> value of a group attributes dictionary.
    /// </summary>
    private static readonly PdfName GroupType = new("Group");

    /// <summary>
    ///     The <c>/S</c> value of a transparency group.
    /// </summary>
    private static readonly PdfName TransparencySubtype = new("Transparency");

    /// <summary>
    ///     The blending color space, or <see langword="null"/> when not set.
    /// </summary>
    private readonly PdfDeviceColorSpace? _colorSpace;

    /// <summary>
    ///     Gets the color space in which the group's contents are blended, written as <c>/CS</c>;
    ///     <see langword="null"/> (the default) to use the color space of the page or group the form is drawn into.
    /// </summary>
    /// <exception cref="ArgumentOutOfRangeException">Thrown on init when the value is not a defined color space.</exception>
    public PdfDeviceColorSpace? ColorSpace
    {
        get => _colorSpace;
        init => _colorSpace = value is null || Enum.IsDefined(value.Value)
            ? value
            : throw new ArgumentOutOfRangeException(nameof(ColorSpace), value, "The color space is not defined.");
    }

    /// <summary>
    ///     Gets a value indicating whether the group is isolated, written as <c>/I true</c>: its contents are
    ///     composited against a transparent backdrop rather than the content below the form.
    /// </summary>
    public bool IsIsolated { get; init; }

    /// <summary>
    ///     Gets a value indicating whether the group is knockout, written as <c>/K true</c>: each element of the
    ///     group replaces the elements of the group drawn before it instead of blending with them.
    /// </summary>
    public bool IsKnockout { get; init; }

    /// <summary>
    ///     Builds the group attributes dictionary written as the <c>/Group</c> entry of a form XObject.
    /// </summary>
    /// <returns>
    ///     A new dictionary <c>&lt;&lt;/Type /Group /S /Transparency&gt;&gt;</c> with <c>/CS</c>, <c>/I</c>, and
    ///     <c>/K</c> written only when they differ from their defaults.
    /// </returns>
    internal PdfDictionary ToDictionary()
    {
        // The defaults (no color space, not isolated, not knockout) are left out, as readers assume them
        var dictionary = new PdfDictionary
        {
            [PdfNames.Type] = GroupType,
            [new PdfName("S")] = TransparencySubtype,
        };
        if (_colorSpace is { } space)
        {
            dictionary[new PdfName("CS")] = ContentWriter.GetColorSpaceName(space);
        }

        if (IsIsolated)
        {
            dictionary[new PdfName("I")] = PdfBoolean.True;
        }

        if (IsKnockout)
        {
            dictionary[new PdfName("K")] = PdfBoolean.True;
        }

        return dictionary;
    }
}
