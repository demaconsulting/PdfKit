using System.Globalization;
using DemaConsulting.PdfKit.Fonts;
using DemaConsulting.PdfKit.Objects;

namespace DemaConsulting.PdfKit;

/// <summary>
///     A TrueType or OpenType font that is embedded in the documents that show text with it.
/// </summary>
/// <remarks>
///     <para>
///         Load a font from the bytes, a stream, or the path of a <c>.ttf</c>, <c>.otf</c>, <c>.ttc</c>, or
///         <c>.otc</c> file; for a collection, select the face by index (<see cref="GetFaceCount"/> tells how many
///         there are). The font is validated completely when it is loaded: malformed data throws
///         <see cref="PdfFormatException"/>, formats PdfKit cannot embed throw
///         <see cref="PdfUnsupportedFeatureException"/>, and a license that forbids embedding throws
///         <see cref="PdfFontLicenseException"/>, so later drawing and saving never fail because of the font.
///     </para>
///     <para>
///         Text is mapped to glyphs through the font's Unicode character map (<c>cmap</c>), one glyph per Unicode
///         scalar value, without shaping: there are no ligatures, contextual forms, or reordering, so complex
///         scripts need a shaping engine whose glyph IDs are drawn as glyph runs. Characters the font lacks become
///         <c>.notdef</c> (glyph 0) or are rejected, as <see cref="PdfUnmappableCharacterHandling"/> selects.
///         Kerning (when requested, see <see cref="PdfFont.MeasureWidth"/>) comes from the pair adjustments of the
///         <c>kern</c> feature of the font's <c>GPOS</c> table (lookup type 2, formats 1 and 2, also through Extension
///         lookups; only the first glyph's advance adjustment of the default language system of the <c>DFLT</c> or
///         <c>latn</c> script), and when the font has no such feature from its <c>kern</c> table (format 0); the two
///         are never combined. Substitution (<c>GSUB</c>), mark positioning, and contextual lookups are not applied.
///         Widths and metrics are in glyph space units (1/1000 of the font size); glyph widths are
///         rounded to whole units, the values the saved font's <c>/W</c> array states.
///     </para>
///     <para>
///         In a document the font is a composite font (<c>Type0</c> with <c>Identity-H</c> encoding), so each code
///         is a two-byte glyph ID. Every page and form of a document shares one font, whose font program, widths, and
///         ToUnicode map are written when the document is saved: fonts with TrueType outlines are subset to the
///         glyphs the document shows (keeping their glyph IDs), as are fonts with CFF outlines (a CID-keyed CFF program
///         with the used glyphs' charstrings and the subroutines they reach; CFF2 is not supported), while fonts whose
///         license forbids subsetting (<c>fsType</c> bit 8) are embedded whole. Embedding permissions: a font marked as
///         Restricted License embedding (bit 1) is refused unless it is also marked Preview and Print (bit 2) or
///         Editable (bit 3); a font marked as Bitmap embedding only (bit 9) is refused. The caller remains
///         responsible for licensing the font for its use.
///     </para>
///     <para>
///         The font is immutable after loading and safe for concurrent use, and can be used in any number of
///         documents; each document embeds its own subset.
///     </para>
/// </remarks>
public sealed class PdfEmbeddedFont : PdfFont
{
    /// <summary>
    ///     The <c>fsType</c> bit of Restricted License embedding: the font must not be embedded.
    /// </summary>
    private const int RestrictedLicenseFlag = 0x0002;

    /// <summary>
    ///     The <c>fsType</c> bit of Preview and Print embedding, which allows embedding despite the restricted bit.
    /// </summary>
    private const int PreviewAndPrintFlag = 0x0004;

    /// <summary>
    ///     The <c>fsType</c> bit of Editable embedding, which allows embedding despite the restricted bit.
    /// </summary>
    private const int EditableFlag = 0x0008;

    /// <summary>
    ///     The <c>fsType</c> bit that forbids subsetting: the font must be embedded whole.
    /// </summary>
    private const int NoSubsettingFlag = 0x0100;

    /// <summary>
    ///     The <c>fsType</c> bit of Bitmap embedding only: only bitmaps, which PdfKit does not embed, may be embedded.
    /// </summary>
    private const int BitmapOnlyFlag = 0x0200;

    /// <summary>
    ///     The <c>fsSelection</c> bit <c>USE_TYPO_METRICS</c>: the typographic ascender and descender are the
    ///     font's line metrics.
    /// </summary>
    private const int UseTypoMetricsFlag = 0x0080;

    /// <summary>
    ///     The weight reported when the font states none (regular).
    /// </summary>
    private const int DefaultWeight = 400;

    /// <summary>
    ///     The number of bytes of a glyph code of a composite font with Identity-H encoding.
    /// </summary>
    private const int GlyphCodeLength = 2;

    /// <summary>
    ///     The validated face that is embedded.
    /// </summary>
    private readonly SfntFace _face;

    /// <summary>
    ///     The Unicode character map of the face.
    /// </summary>
    private readonly CmapTable _cmap;

    /// <summary>
    ///     The factor from font units to glyph space units: 1000 divided by the units per em.
    /// </summary>
    private readonly double _scale;

    /// <summary>
    ///     Initializes a new font from a face that has passed every load-time check.
    /// </summary>
    /// <param name="face">The validated face.</param>
    /// <param name="cmap">The face's character map.</param>
    /// <param name="glyf">The validated glyph table of a TrueType face; <see langword="null"/> for CFF outlines.</param>
    /// <param name="embeddingPermissions">The face's <c>fsType</c> value, 0 when it has no <c>OS/2</c> table.</param>
    private PdfEmbeddedFont(SfntFace face, CmapTable cmap, GlyfTable? glyf, int embeddingPermissions)
    {
        _face = face;
        _cmap = cmap;
        _scale = 1000.0 / face.UnitsPerEm;
        Glyphs = glyf;
        EmbeddingPermissions = embeddingPermissions;
        IsSubsettable = (embeddingPermissions & NoSubsettingFlag) == 0;
        Weight = face.Os2 is { WeightClass: > 0 } os2 ? os2.WeightClass : DefaultWeight;
        Metrics = CreateMetrics();
        SubstituteGlyph = GetGlyph(0, null);
    }

    /// <inheritdoc/>
    /// <remarks>
    ///     The PostScript name of the face (name ID 6, else the full name, else <c>EmbeddedFont</c>), reduced to
    ///     printable ASCII without spaces and PDF delimiters, at most 120 characters. A subset is saved under this
    ///     name with a six-letter tag in front (for example <c>ABCDEF+OpenSans-Regular</c>).
    /// </remarks>
    public override string BaseFontName => _face.PostScriptName;

    /// <inheritdoc/>
    /// <remarks>
    ///     <para>
    ///         Every value is converted from font units to glyph space units (multiplied by 1000 / units per em),
    ///         without rounding. Ascent and descent are the <c>OS/2</c> typographic values when the font sets the
    ///         <c>USE_TYPO_METRICS</c> flag, and the <c>hhea</c> values otherwise. Cap height and x-height come from
    ///         <c>OS/2</c> version 2 and later; otherwise, for TrueType outlines, from the top of the glyphs of
    ///         <c>H</c> and <c>x</c>; failing that, the cap height is the ascent and the x-height 0.
    ///     </para>
    ///     <para>
    ///         The bounding box comes from <c>head</c>, and the italic angle, fixed pitch flag, and underline values
    ///         from <c>post</c> (0 and <see langword="false"/> when the font has no <c>post</c> table).
    ///     </para>
    /// </remarks>
    public override PdfFontMetrics Metrics { get; }

    /// <summary>
    ///     Gets the kind of outlines the font has, which decides how it is embedded.
    /// </summary>
    public PdfFontOutlineFormat OutlineFormat => _face.IsCff ? PdfFontOutlineFormat.Cff : PdfFontOutlineFormat.TrueType;

    /// <summary>
    ///     Gets the number of glyphs of the font; valid glyph IDs are 0 to <see cref="GlyphCount"/> − 1.
    /// </summary>
    public int GlyphCount => _face.GlyphCount;

    /// <summary>
    ///     Gets the number of font units per em, from 16 to 16384.
    /// </summary>
    /// <remarks>
    ///     Shaping engines report positions in font units; multiply them by 1000 / <see cref="UnitsPerEm"/> to get
    ///     the glyph space units that PdfKit uses.
    /// </remarks>
    public int UnitsPerEm => _face.UnitsPerEm;

    /// <summary>
    ///     Gets the weight class of the font (<c>OS/2.usWeightClass</c>), for example 400 for regular and 700 for
    ///     bold; 400 when the font states none.
    /// </summary>
    public int Weight { get; }

    /// <summary>
    ///     Gets a value indicating whether documents embed a subset of the font holding only the glyphs they show.
    /// </summary>
    /// <remarks>
    ///     <see langword="true"/> for fonts whose license permits subsetting, with TrueType outlines (a TrueType
    ///     subset) or CFF outlines (a CID-keyed <c>CIDFontType0C</c> subset); <see langword="false"/> for fonts whose
    ///     <c>fsType</c> sets bit 8 (No subsetting), which are embedded whole. A CFF font whose charstrings cannot be
    ///     subset safely is also embedded whole when the document is saved.
    /// </remarks>
    public bool IsSubsettable { get; }

    /// <inheritdoc/>
    /// <remarks>
    ///     Glyph 0 (<c>.notdef</c>), with no Unicode text.
    /// </remarks>
    internal override PdfGlyph SubstituteGlyph { get; }

    /// <summary>
    ///     Gets the validated face that documents embed.
    /// </summary>
    internal SfntFace Face => _face;

    /// <summary>
    ///     Gets the validated glyph table of a font with TrueType outlines; <see langword="null"/> for CFF outlines.
    /// </summary>
    internal GlyfTable? Glyphs { get; }

    /// <summary>
    ///     Gets the font's raw embedding permissions (<c>OS/2.fsType</c>), 0 when it has no <c>OS/2</c> table.
    /// </summary>
    internal int EmbeddingPermissions { get; }

    /// <summary>
    ///     Loads a font from the bytes of a font file.
    /// </summary>
    /// <remarks>
    ///     The bytes are copied, so the array may be changed afterwards. See the class remarks for what is checked.
    /// </remarks>
    /// <param name="data">The contents of a <c>.ttf</c>, <c>.otf</c>, <c>.ttc</c>, or <c>.otc</c> file; must not be null.</param>
    /// <param name="faceIndex">The face to load: 0 for a single font, below <see cref="GetFaceCount"/> for a collection.</param>
    /// <returns>The font.</returns>
    /// <exception cref="ArgumentNullException">Thrown when <paramref name="data"/> is null.</exception>
    /// <exception cref="ArgumentOutOfRangeException">
    ///     Thrown when <paramref name="faceIndex"/> is negative or not below the number of faces.
    /// </exception>
    /// <exception cref="PdfFormatException">Thrown when the data is not a well-formed TrueType or OpenType font.</exception>
    /// <exception cref="PdfUnsupportedFeatureException">
    ///     Thrown when the font has CFF2 or CID-keyed CFF outlines, no outlines at all (bitmap or color-only fonts),
    ///     or is a WOFF, WOFF2, or sfnt-wrapped Type 1 font.
    /// </exception>
    /// <exception cref="PdfFontLicenseException">Thrown when the font's embedding permissions forbid embedding it.</exception>
    public static PdfEmbeddedFont Load(byte[] data, int faceIndex = 0)
    {
        ArgumentNullException.ThrowIfNull(data);
        return Create([.. data], faceIndex);
    }

    /// <summary>
    ///     Loads a font from the bytes of a font file held in a span.
    /// </summary>
    /// <remarks>
    ///     The bytes are copied. See <see cref="Load(byte[], int)"/>.
    /// </remarks>
    /// <param name="data">The contents of a <c>.ttf</c>, <c>.otf</c>, <c>.ttc</c>, or <c>.otc</c> file.</param>
    /// <param name="faceIndex">The face to load: 0 for a single font, below <see cref="GetFaceCount"/> for a collection.</param>
    /// <returns>The font.</returns>
    /// <exception cref="ArgumentOutOfRangeException">
    ///     Thrown when <paramref name="faceIndex"/> is negative or not below the number of faces.
    /// </exception>
    /// <exception cref="PdfFormatException">Thrown when the data is not a well-formed TrueType or OpenType font.</exception>
    /// <exception cref="PdfUnsupportedFeatureException">Thrown as described for <see cref="Load(byte[], int)"/>.</exception>
    /// <exception cref="PdfFontLicenseException">Thrown when the font's embedding permissions forbid embedding it.</exception>
    public static PdfEmbeddedFont Load(ReadOnlySpan<byte> data, int faceIndex = 0) => Create(data.ToArray(), faceIndex);

    /// <summary>
    ///     Loads a font from a stream holding a font file.
    /// </summary>
    /// <remarks>
    ///     The stream is read from its current position to its end and left open. See
    ///     <see cref="Load(byte[], int)"/>.
    /// </remarks>
    /// <param name="stream">The readable stream; must not be null.</param>
    /// <param name="faceIndex">The face to load: 0 for a single font, below <see cref="GetFaceCount"/> for a collection.</param>
    /// <returns>The font.</returns>
    /// <exception cref="ArgumentNullException">Thrown when <paramref name="stream"/> is null.</exception>
    /// <exception cref="ArgumentException">Thrown when <paramref name="stream"/> is not readable.</exception>
    /// <exception cref="ArgumentOutOfRangeException">
    ///     Thrown when <paramref name="faceIndex"/> is negative or not below the number of faces.
    /// </exception>
    /// <exception cref="PdfFormatException">Thrown when the data is not a well-formed TrueType or OpenType font.</exception>
    /// <exception cref="PdfUnsupportedFeatureException">Thrown as described for <see cref="Load(byte[], int)"/>.</exception>
    /// <exception cref="PdfFontLicenseException">Thrown when the font's embedding permissions forbid embedding it.</exception>
    /// <exception cref="IOException">Thrown when reading the stream fails.</exception>
    public static PdfEmbeddedFont Load(Stream stream, int faceIndex = 0)
    {
        ArgumentNullException.ThrowIfNull(stream);
        if (!stream.CanRead)
        {
            throw new ArgumentException("The stream is not readable.", nameof(stream));
        }

        // Read the rest of the stream; the font refers to its own copy from then on
        using var buffer = new MemoryStream();
        stream.CopyTo(buffer);
        return Create(buffer.ToArray(), faceIndex);
    }

    /// <summary>
    ///     Loads a font from a font file.
    /// </summary>
    /// <remarks>
    ///     The file is read completely and closed before the font is checked. See <see cref="Load(byte[], int)"/>.
    /// </remarks>
    /// <param name="path">The path of a <c>.ttf</c>, <c>.otf</c>, <c>.ttc</c>, or <c>.otc</c> file; must not be null or empty.</param>
    /// <param name="faceIndex">The face to load: 0 for a single font, below <see cref="GetFaceCount"/> for a collection.</param>
    /// <returns>The font.</returns>
    /// <exception cref="ArgumentNullException">Thrown when <paramref name="path"/> is null.</exception>
    /// <exception cref="ArgumentException">Thrown when <paramref name="path"/> is empty.</exception>
    /// <exception cref="ArgumentOutOfRangeException">
    ///     Thrown when <paramref name="faceIndex"/> is negative or not below the number of faces.
    /// </exception>
    /// <exception cref="PdfFormatException">Thrown when the data is not a well-formed TrueType or OpenType font.</exception>
    /// <exception cref="PdfUnsupportedFeatureException">Thrown as described for <see cref="Load(byte[], int)"/>.</exception>
    /// <exception cref="PdfFontLicenseException">Thrown when the font's embedding permissions forbid embedding it.</exception>
    /// <exception cref="FileNotFoundException">Thrown when the file does not exist.</exception>
    /// <exception cref="IOException">Thrown when the file cannot be read.</exception>
    /// <exception cref="UnauthorizedAccessException">Thrown when access to the file is denied.</exception>
    public static PdfEmbeddedFont Load(string path, int faceIndex = 0)
    {
        ArgumentException.ThrowIfNullOrEmpty(path);
        return Create(File.ReadAllBytes(path), faceIndex);
    }

    /// <summary>
    ///     Gets the number of faces in the bytes of a font file.
    /// </summary>
    /// <remarks>
    ///     Lets callers enumerate the faces of a collection before loading one. Only the file header is read, so a
    ///     face may still fail to load. Pure and thread-safe.
    /// </remarks>
    /// <param name="data">The contents of a font file.</param>
    /// <returns>1 for a <c>.ttf</c> or <c>.otf</c> file; the number of faces for a <c>.ttc</c> or <c>.otc</c> collection.</returns>
    /// <exception cref="PdfFormatException">
    ///     Thrown when the data is not a TrueType or OpenType font or collection, or its collection header is
    ///     truncated or states no faces.
    /// </exception>
    /// <exception cref="PdfUnsupportedFeatureException">
    ///     Thrown when the data is a WOFF or WOFF2 web font or an sfnt-wrapped Type 1 font.
    /// </exception>
    public static int GetFaceCount(ReadOnlySpan<byte> data) => SfntReader.GetFaceCount(data);

    /// <summary>
    ///     Looks up the glyph that the font's character map assigns to a Unicode character.
    /// </summary>
    /// <remarks>
    ///     Lets callers check coverage per character, or combine character mapping with their own shaping. Glyph IDs
    ///     belong to this font file only (the same ID is another character in another font), so use this method, not
    ///     remembered numbers, to obtain the IDs for <see cref="PdfGlyphRun"/>. Pure and thread-safe.
    /// </remarks>
    /// <param name="codePoint">The Unicode scalar value; any value is accepted.</param>
    /// <param name="glyphId">The glyph ID when the character is mapped; otherwise 0 (<c>.notdef</c>).</param>
    /// <returns>
    ///     <see langword="true"/> when the font maps the character to a glyph other than <c>.notdef</c>;
    ///     <see langword="false"/> for unmapped characters, surrogate code points, and values outside U+0000 to
    ///     U+10FFFF.
    /// </returns>
    public bool TryGetGlyphId(int codePoint, out int glyphId)
    {
        // Surrogate code points are not characters, so they never map, whatever the font's table says
        glyphId = IsSurrogate(codePoint) ? 0 : _cmap.GetGlyphId(codePoint);
        return glyphId != 0;
    }

    /// <summary>
    ///     Gets the advance width of a glyph in glyph space units.
    /// </summary>
    /// <remarks>
    ///     The width is the font's advance (<c>hmtx</c>) multiplied by 1000 / <see cref="UnitsPerEm"/> and rounded
    ///     to a whole number (halves away from zero): the value written in the saved font's <c>/W</c> array, which
    ///     readers advance by, and used by <see cref="PdfFont.MeasureWidth"/>. Pure and thread-safe.
    /// </remarks>
    /// <param name="glyphId">The glyph ID, from 0 to <see cref="GlyphCount"/> − 1.</param>
    /// <returns>The advance width in 1/1000 of the font size.</returns>
    /// <exception cref="ArgumentOutOfRangeException">Thrown when <paramref name="glyphId"/> is out of range.</exception>
    public double GetAdvanceWidth(int glyphId) =>
        Math.Round(_face.GetAdvanceWidth(glyphId) * _scale, MidpointRounding.AwayFromZero);

    /// <summary>
    ///     Gets the kerning adjustment between two neighboring glyphs of the font, by glyph ID, at a font size.
    /// </summary>
    /// <remarks>
    ///     The glyph-ID counterpart of <see cref="PdfFont.GetKerning(int, int, double)"/>, for callers that map
    ///     characters themselves (see <see cref="TryGetGlyphId"/>), for example to build a <see cref="PdfGlyphRun"/>;
    ///     the same pair and font size give the same value. The value comes from the <c>GPOS</c> <c>kern</c> feature
    ///     when the font has a usable one, otherwise from its <c>kern</c> table (never both), converted to glyph space
    ///     without rounding and scaled by the font size: negative to move the glyphs closer, 0 when the pair is not
    ///     kerned or the font has no kerning. Pure and thread-safe.
    /// </remarks>
    /// <param name="leftGlyphId">The glyph ID of the first glyph, from 0 to <see cref="GlyphCount"/> − 1.</param>
    /// <param name="rightGlyphId">The glyph ID of the glyph that follows it, in the same range.</param>
    /// <param name="fontSize">The font size in points; must be finite. The result scales linearly with it.</param>
    /// <returns>The adjustment in points (text space units at the given size) to add to the advance of the first glyph.</returns>
    /// <exception cref="ArgumentOutOfRangeException">
    ///     Thrown when a glyph ID is out of range, or <paramref name="fontSize"/> is NaN or infinite.
    /// </exception>
    public double GetGlyphKerning(int leftGlyphId, int rightGlyphId, double fontSize)
    {
        // Reject IDs outside the font and sizes that cannot scale
        ArgumentOutOfRangeException.ThrowIfNegative(leftGlyphId);
        ArgumentOutOfRangeException.ThrowIfGreaterThanOrEqual(leftGlyphId, _face.GlyphCount);
        ArgumentOutOfRangeException.ThrowIfNegative(rightGlyphId);
        ArgumentOutOfRangeException.ThrowIfGreaterThanOrEqual(rightGlyphId, _face.GlyphCount);
        if (!double.IsFinite(fontSize))
        {
            throw new ArgumentOutOfRangeException(nameof(fontSize), fontSize, "The font size must be a finite number.");
        }

        return _face.GetKerning(leftGlyphId, rightGlyphId) * _scale * fontSize / 1000.0;
    }

    /// <summary>
    ///     Creates the glyph of a glyph ID, with the text it shows.
    /// </summary>
    /// <remarks>
    ///     The single place where an embedded font's glyphs are made: the code is the glyph ID (Identity-H), two
    ///     bytes long, and the width is <see cref="GetAdvanceWidth"/>, so codes, widths, and the saved <c>/W</c>
    ///     array always agree. Used for mapped characters, the substitute glyph, and glyph runs.
    /// </remarks>
    /// <param name="glyphId">The glyph ID, from 0 to <see cref="GlyphCount"/> − 1.</param>
    /// <param name="text">The Unicode text the glyph shows, for the ToUnicode map; <see langword="null"/> for none.</param>
    /// <returns>The glyph.</returns>
    /// <exception cref="ArgumentOutOfRangeException">Thrown when <paramref name="glyphId"/> is out of range.</exception>
    internal PdfGlyph GetGlyph(int glyphId, string? text) =>
        new((uint)glyphId, GlyphCodeLength, GetAdvanceWidth(glyphId)) { Text = text };

    /// <inheritdoc/>
    /// <remarks>
    ///     The character is mapped through the font's <c>cmap</c>; the glyph carries the character as its text.
    ///     Characters mapped to <c>.notdef</c> and surrogate code points do not map.
    /// </remarks>
    internal override bool TryMapCodePoint(int codePoint, out PdfGlyph glyph)
    {
        if (!TryGetGlyphId(codePoint, out var glyphId))
        {
            glyph = default;
            return false;
        }

        glyph = GetGlyph(glyphId, char.ConvertFromUtf32(codePoint));
        return true;
    }

    /// <inheritdoc/>
    /// <remarks>
    ///     The adjustment of the pair, converted to glyph space units without rounding: from the <c>kern</c> feature
    ///     of the font's <c>GPOS</c> table when it has a usable one, otherwise from its <c>kern</c> table (never both);
    ///     0 when the font has neither or the pair is not kerned.
    /// </remarks>
    internal override double GetKerning(PdfGlyph left, PdfGlyph right) =>
        _face.GetKerning((int)left.Code, (int)right.Code) * _scale;

    /// <inheritdoc/>
    /// <remarks>
    ///     Adds the composite font's objects with placeholders for what depends on the glyphs used; see
    ///     <see cref="EmbeddedFontResource"/>.
    /// </remarks>
    internal override PdfFontResource CreateResource(Func<PdfObject, PdfReference> addObject) =>
        EmbeddedFontResource.Create(this, addObject);

    /// <summary>
    ///     Converts a value from font units to glyph space units.
    /// </summary>
    /// <param name="value">The value in font units.</param>
    /// <returns>The value in 1/1000 of the font size, not rounded.</returns>
    internal double Scale(double value) => value * _scale;

    /// <summary>
    ///     Reads, validates, and licenses one face of font data.
    /// </summary>
    /// <param name="data">The font data, owned by the new font.</param>
    /// <param name="faceIndex">The face index.</param>
    /// <returns>The font.</returns>
    /// <exception cref="ArgumentOutOfRangeException">Thrown when the face index is out of range.</exception>
    /// <exception cref="PdfFormatException">Thrown when the data is malformed.</exception>
    /// <exception cref="PdfUnsupportedFeatureException">Thrown when the font cannot be embedded by PdfKit.</exception>
    /// <exception cref="PdfFontLicenseException">Thrown when the license forbids embedding.</exception>
    private static PdfEmbeddedFont Create(byte[] data, int faceIndex)
    {
        // Validate everything a later save relies on now: the face, its character map, and every glyph outline
        // record, so that drawing and saving never meet malformed font data
        var face = SfntReader.ReadFace(data, faceIndex);
        var cmap = CmapTable.Read(face);
        var glyf = face.IsCff ? null : GlyfTable.Read(face);

        // Refuse the fonts whose license forbids embedding outlines; a font without OS/2 is installable
        var permissions = face.Os2?.EmbeddingPermissions ?? 0;
        CheckLicense(face.PostScriptName, permissions);
        return new PdfEmbeddedFont(face, cmap, glyf, permissions);
    }

    /// <summary>
    ///     Throws when the embedding permissions forbid PdfKit to embed a font.
    /// </summary>
    /// <remarks>
    ///     Of the usage permissions (bits 0 to 3), the least restrictive bit that is set applies, so Restricted
    ///     License embedding refuses only when neither Preview and Print nor Editable embedding is also set. Bitmap
    ///     embedding only always refuses, because PdfKit embeds outlines.
    /// </remarks>
    /// <param name="name">The font's PostScript name, for the message.</param>
    /// <param name="permissions">The <c>fsType</c> value.</param>
    /// <exception cref="PdfFontLicenseException">Thrown when the font may not be embedded.</exception>
    private static void CheckLicense(string name, int permissions)
    {
        if ((permissions & BitmapOnlyFlag) != 0)
        {
            throw new PdfFontLicenseException(
                string.Create(
                    CultureInfo.InvariantCulture,
                    $"The font {name} permits only bitmap embedding (fsType 0x{permissions:X4}); PdfKit embeds outlines."),
                permissions)
            {
                Code = PdfErrorCodes.FontLicenseBitmapOnly,
            };
        }

        if ((permissions & RestrictedLicenseFlag) != 0 && (permissions & (PreviewAndPrintFlag | EditableFlag)) == 0)
        {
            throw new PdfFontLicenseException(
                string.Create(
                    CultureInfo.InvariantCulture,
                    $"The font {name} has a restricted license that does not permit embedding (fsType 0x{permissions:X4})."),
                permissions);
        }
    }

    /// <summary>
    ///     Determines whether a value is a UTF-16 surrogate code point, which is not a character.
    /// </summary>
    /// <param name="codePoint">The value.</param>
    /// <returns><see langword="true"/> for U+D800 to U+DFFF.</returns>
    private static bool IsSurrogate(int codePoint) => codePoint is >= 0xD800 and <= 0xDFFF;

    /// <summary>
    ///     Derives the font-wide metrics in glyph space units from the face.
    /// </summary>
    /// <returns>The metrics.</returns>
    private PdfFontMetrics CreateMetrics()
    {
        // Line metrics: the typographic values when the font asks for them, else the hhea values
        var os2 = _face.Os2;
        var useTypo = os2 is { TypoAscender: not null, TypoDescender: not null } &&
                      (os2.Selection & UseTypoMetricsFlag) != 0;
        var ascent = useTypo ? os2!.TypoAscender!.Value : _face.Ascender;
        var descent = useTypo ? os2!.TypoDescender!.Value : _face.Descender;

        // Heights: OS/2 version 2 and later states them; otherwise measure the H and x glyphs of TrueType outlines
        var capHeight = os2?.CapHeight is > 0 ? os2.CapHeight.Value : MeasureGlyphTop('H') ?? ascent;
        var xHeight = os2?.XHeight is > 0 ? os2.XHeight.Value : MeasureGlyphTop('x') ?? 0;
        return new PdfFontMetrics
        {
            Ascent = Scale(ascent),
            Descent = Scale(descent),
            CapHeight = Scale(capHeight),
            XHeight = Scale(xHeight),
            BoundingBox = new PdfRectangle(Scale(_face.XMin), Scale(_face.YMin), Scale(_face.XMax), Scale(_face.YMax)),
            ItalicAngle = _face.ItalicAngle,
            IsFixedPitch = _face.IsFixedPitch,
            UnderlinePosition = Scale(_face.UnderlinePosition),
            UnderlineThickness = Scale(_face.UnderlineThickness),
        };
    }

    /// <summary>
    ///     Measures the top of the glyph a character maps to, for fonts that do not state their heights.
    /// </summary>
    /// <param name="character">The character, <c>H</c> for the cap height or <c>x</c> for the x-height.</param>
    /// <returns>The glyph's <c>yMax</c> in font units, or <see langword="null"/> when it cannot be measured.</returns>
    private int? MeasureGlyphTop(char character) =>
        Glyphs is not null && TryGetGlyphId(character, out var glyphId) && Glyphs.TryGetYMax(glyphId, out var yMax)
            ? yMax
            : null;
}
