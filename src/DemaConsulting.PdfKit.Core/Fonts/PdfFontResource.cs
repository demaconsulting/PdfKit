using DemaConsulting.PdfKit.Objects;

namespace DemaConsulting.PdfKit.Fonts;

/// <summary>
///     The font dictionary that a font added to one document, and the place where that document records the glyphs
///     its content shows.
/// </summary>
/// <remarks>
///     <para>
///         A font is a document-independent value (one <see cref="PdfStandardFont"/> instance serves every
///         document), but a content stream refers to an indirect font dictionary of its own document. The content
///         building code therefore asks each font once per document for a resource
///         (<see cref="PdfFont.CreateResource"/>), caches it for that document, and uses <see cref="Reference"/> in
///         the resource dictionary of every page or form that uses the font.
///     </para>
///     <para>
///         Every time text is shown, the glyphs are passed to <see cref="RecordUse"/>, and the document calls
///         <see cref="Complete"/> before every save and before its pages are imported elsewhere. The standard fonts
///         need neither, because nothing is embedded; embedded fonts (<see cref="PdfEmbeddedFont"/>) derive from this
///         class to collect the used glyphs and their text, and to write the font program, widths, and ToUnicode map
///         when the document completes them. Instances are not thread-safe, like the document they belong to.
///     </para>
/// </remarks>
internal class PdfFontResource
{
    /// <summary>
    ///     Initializes a new instance of the <see cref="PdfFontResource"/> class.
    /// </summary>
    /// <param name="reference">The reference to the font dictionary in the document; must not be null.</param>
    /// <exception cref="ArgumentNullException">Thrown when <paramref name="reference"/> is null.</exception>
    public PdfFontResource(PdfReference reference)
    {
        ArgumentNullException.ThrowIfNull(reference);
        Reference = reference;
    }

    /// <summary>
    ///     Gets the reference to the font dictionary in the document, used as the value of the font's entry in a
    ///     resource dictionary.
    /// </summary>
    public PdfReference Reference { get; }

    /// <summary>
    ///     Records that content of the document shows the given glyphs.
    /// </summary>
    /// <remarks>
    ///     The base implementation keeps no record, because a font that embeds nothing needs none. Derived resources
    ///     of embedding fonts override it to collect the glyphs to subset.
    /// </remarks>
    /// <param name="glyphs">The glyphs shown; may be empty.</param>
    public virtual void RecordUse(ReadOnlySpan<PdfGlyph> glyphs)
    {
        // Nothing to record: the font dictionary does not depend on the glyphs used
    }

    /// <summary>
    ///     Brings the font's objects in the document up to date with the glyphs recorded so far.
    /// </summary>
    /// <remarks>
    ///     <para>
    ///         Content streams are written while text is drawn, long before the set of glyphs a document shows is
    ///         known, so fonts that embed a font program write it (and everything that depends on the glyph set)
    ///         only when the document needs its objects: before each save and before its pages are imported into
    ///         another document. Completing is repeatable: each call reflects every glyph recorded until then, and
    ///         keeps the object numbers the resource was created with, so repeated saves rewrite the same objects.
    ///     </para>
    ///     <para>
    ///         The base implementation does nothing, because a font that embeds nothing has nothing to complete.
    ///     </para>
    /// </remarks>
    /// <param name="setObject">
    ///     Replaces an indirect object of the document by identity; must not be null. Used for streams, whose data
    ///     cannot be changed in place.
    /// </param>
    /// <exception cref="ArgumentNullException">Thrown when <paramref name="setObject"/> is null.</exception>
    public virtual void Complete(Action<PdfObjectId, PdfObject> setObject)
    {
        // Nothing to complete: the font dictionary was final when it was created
        ArgumentNullException.ThrowIfNull(setObject);
    }
}
