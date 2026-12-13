namespace DemaConsulting.PdfKit;

/// <summary>
///     The exception thrown when a font's license, as stated by its embedding permissions, does not allow PdfKit to
///     embed it.
/// </summary>
/// <remarks>
///     <para>
///         TrueType and OpenType fonts state in the <c>fsType</c> field of their <c>OS/2</c> table whether they may
///         be embedded in documents. PdfKit refuses a font marked as Restricted License embedding (unless it is also
///         marked as Preview and Print or Editable embedding, which take precedence) and a font marked as Bitmap
///         embedding only, because PdfKit embeds outlines. The font is refused when it is loaded, before any
///         document is changed.
///     </para>
///     <para>
///         A distinct type lets an application tell "this font may not be embedded" apart from "this font is
///         broken" (<see cref="PdfFormatException"/>) or "this font needs a capability PdfKit lacks"
///         (<see cref="PdfUnsupportedFeatureException"/>), for example to fall back to another font. Instances are
///         immutable once thrown and are safe to share between threads.
///     </para>
/// </remarks>
public class PdfFontLicenseException : PdfException
{
    /// <summary>
    ///     Initializes a new instance of the <see cref="PdfFontLicenseException"/> class with a default message.
    /// </summary>
    /// <remarks>
    ///     Provided for the standard exception constructor pattern; PdfKit itself always supplies a message and the
    ///     embedding permissions.
    /// </remarks>
    public PdfFontLicenseException()
        : base("The font's license does not permit embedding it.")
    {
    }

    /// <summary>
    ///     Initializes a new instance of the <see cref="PdfFontLicenseException"/> class with a message.
    /// </summary>
    /// <param name="message">A description of the refusal; may be <see langword="null"/>.</param>
    public PdfFontLicenseException(string? message)
        : base(message)
    {
    }

    /// <summary>
    ///     Initializes a new instance of the <see cref="PdfFontLicenseException"/> class with a message and the
    ///     exception that caused it.
    /// </summary>
    /// <param name="message">A description of the refusal; may be <see langword="null"/>.</param>
    /// <param name="innerException">The underlying cause; may be <see langword="null"/>.</param>
    public PdfFontLicenseException(string? message, Exception? innerException)
        : base(message, innerException)
    {
    }

    /// <summary>
    ///     Initializes a new instance of the <see cref="PdfFontLicenseException"/> class with a message and the
    ///     embedding permissions that caused the refusal.
    /// </summary>
    /// <param name="message">A description of the refusal; may be <see langword="null"/>.</param>
    /// <param name="embeddingPermissions">The font's raw <c>OS/2.fsType</c> value.</param>
    public PdfFontLicenseException(string? message, int embeddingPermissions)
        : base(message)
    {
        EmbeddingPermissions = embeddingPermissions;
    }

    /// <summary>
    ///     Gets the font's raw embedding permissions (the <c>OS/2.fsType</c> value), or 0 when they are not known.
    /// </summary>
    /// <remarks>
    ///     Bit 1 (0x0002) marks Restricted License embedding, bit 2 (0x0004) Preview and Print embedding, bit 3
    ///     (0x0008) Editable embedding, bit 8 (0x0100) No subsetting, and bit 9 (0x0200) Bitmap embedding only.
    /// </remarks>
    public int EmbeddingPermissions { get; }

    /// <inheritdoc />
    protected override string DefaultCode => PdfErrorCodes.FontLicenseRestricted;
}
