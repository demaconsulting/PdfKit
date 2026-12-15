using System.Diagnostics.CodeAnalysis;

namespace DemaConsulting.PdfKit;

/// <summary>
///     The annotation flags (<c>/F</c>): how an annotation is shown, printed, and edited (ISO 32000-2 §12.5.3,
///     Table 167).
/// </summary>
/// <remarks>
///     Bits the standard does not define are kept as they are written, so the value of an annotation's flags may
///     include bits without a named member.
/// </remarks>
[Flags]
[SuppressMessage("Major Code Smell", "S2344:Enumeration type names should not have \"Flags\" or \"Enum\" suffixes",
    Justification = "A flags enumeration has a plural name; ISO 32000-2 calls these values the annotation flags.")]
public enum PdfAnnotationFlags
{
    /// <summary>
    ///     No flag is set (also the value when <c>/F</c> is missing or not an integer).
    /// </summary>
    None = 0,

    /// <summary>
    ///     Bit 1: an annotation of an unknown type is not shown.
    /// </summary>
    Invisible = 1,

    /// <summary>
    ///     Bit 2: the annotation is neither shown nor printed.
    /// </summary>
    Hidden = 1 << 1,

    /// <summary>
    ///     Bit 3: the annotation is printed.
    /// </summary>
    Print = 1 << 2,

    /// <summary>
    ///     Bit 4: the annotation does not scale with the page magnification.
    /// </summary>
    NoZoom = 1 << 3,

    /// <summary>
    ///     Bit 5: the annotation does not rotate with the page.
    /// </summary>
    NoRotate = 1 << 4,

    /// <summary>
    ///     Bit 6: the annotation is not shown on screen (it may still be printed).
    /// </summary>
    NoView = 1 << 5,

    /// <summary>
    ///     Bit 7: the annotation does not interact with the user.
    /// </summary>
    ReadOnly = 1 << 6,

    /// <summary>
    ///     Bit 8: the annotation cannot be deleted or have its properties changed.
    /// </summary>
    Locked = 1 << 7,

    /// <summary>
    ///     Bit 9: the meaning of <see cref="NoView"/> is inverted for certain events.
    /// </summary>
    ToggleNoView = 1 << 8,

    /// <summary>
    ///     Bit 10: the contents of the annotation cannot be changed.
    /// </summary>
    LockedContents = 1 << 9,
}
