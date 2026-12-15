using System.Diagnostics.CodeAnalysis;
using System.Security.Cryptography;
using DemaConsulting.PdfKit.Objects;

namespace DemaConsulting.PdfKit.Fonts;

/// <summary>
///     The composite font that a <see cref="PdfEmbeddedFont"/> forms in one document: its objects, the glyphs the
///     document shows, and the text of each glyph.
/// </summary>
/// <remarks>
///     <para>
///         <b>Objects.</b> <see cref="Create"/> adds five objects at once, so their numbers are fixed before any
///         content refers to the font and stay the same across saves:
///     </para>
///     <list type="number">
///         <item>the <c>Type0</c> font dictionary with <c>/Encoding /Identity-H</c>, the one content refers to;</item>
///         <item>
///             the descendant CIDFont dictionary: <c>CIDFontType2</c> with <c>/CIDToGIDMap /Identity</c> for
///             TrueType outlines, or <c>CIDFontType0</c> for CFF outlines, with the Adobe-Identity-0 character
///             collection;
///         </item>
///         <item>the font descriptor;</item>
///         <item>
///             the font program stream (<c>/FontFile2</c>, or <c>/FontFile3</c> of subtype <c>CIDFontType0C</c> for a CFF
///             subset and <c>OpenType</c> for a whole CFF face);
///         </item>
///         <item>the ToUnicode CMap stream.</item>
///     </list>
///     <para>
///         <b>Glyph codes.</b> A code is the glyph ID, which is also the CID (Identity-H and an identity CID-to-GID
///         map, or a CFF whose CIDs are glyph IDs: a whole name-keyed CFF face has no CIDs, and a CFF subset is
///         CID-keyed with CID <c>i</c> for glyph <c>i</c>), so content written before the subset exists stays
///         valid: the subset keeps glyph IDs.
///     </para>
///     <para>
///         <b>Completion.</b> <see cref="RecordUse"/> collects the used glyph IDs and the first text recorded for
///         each. <see cref="Complete"/> then writes what depends on them: the font program (a subset for subsettable
///         fonts, else the whole face; a CFF subset that cannot be built from malformed charstrings falls back to the
///         whole face), the names (a subset is named <c>TAG+PostScriptName</c>, where the six-letter
///         tag is derived from a SHA-256 hash of the glyph set, so equal subsets get equal names), the compact
///         <c>/W</c> array of the used glyphs, and the ToUnicode map, which maps every used glyph without a recorded
///         text to no text (an empty destination), so readers extract nothing for it instead of an arbitrary
///         character. The dictionaries are changed in place and the two streams replaced through the callback.
///         Completion only does work when glyphs or texts were recorded since the last one.
///     </para>
///     <para>
///         When several texts are recorded for one glyph (for example a glyph run that shows a glyph for different
///         text), the first one is kept, because a ToUnicode map gives each code one text. Texts that a ToUnicode map
///         cannot hold (longer than 256 UTF-16 code units) are not recorded. Not thread-safe, like the document it
///         belongs to.
///     </para>
/// </remarks>
internal sealed class EmbeddedFontResource : PdfFontResource
{
    /// <summary>
    ///     The number of letters of a subset tag.
    /// </summary>
    private const int TagLength = 6;

    /// <summary>
    ///     The <c>/Flags</c> bit of a fixed-pitch font.
    /// </summary>
    private const int FixedPitchFlag = 1;

    /// <summary>
    ///     The <c>/Flags</c> bit of a serif font.
    /// </summary>
    private const int SerifFlag = 2;

    /// <summary>
    ///     The <c>/Flags</c> bit of a symbolic font: its glyphs are not addressed through a standard encoding, which
    ///     is always true of a composite font addressed by glyph ID.
    /// </summary>
    private const int SymbolicFlag = 4;

    /// <summary>
    ///     The <c>/Flags</c> bit of an italic font.
    /// </summary>
    private const int ItalicFlag = 64;

    /// <summary>
    ///     The <c>fsSelection</c> bit of an italic font.
    /// </summary>
    private const int ItalicSelectionFlag = 0x0001;

    /// <summary>
    ///     The smallest run of consecutive glyphs with equal widths written as one <c>first last width</c> range.
    /// </summary>
    private const int MinimumEqualRun = 3;

    /// <summary>The name <c>Font</c>.</summary>
    private static readonly PdfName FontName = new("Font");

    /// <summary>The name <c>Type0</c>.</summary>
    private static readonly PdfName Type0Name = new("Type0");

    /// <summary>The name <c>CIDFontType0</c>.</summary>
    private static readonly PdfName CidFontType0Name = new("CIDFontType0");

    /// <summary>The name <c>CIDFontType2</c>.</summary>
    private static readonly PdfName CidFontType2Name = new("CIDFontType2");

    /// <summary>The name <c>BaseFont</c>.</summary>
    private static readonly PdfName BaseFontKey = new("BaseFont");

    /// <summary>The name <c>Encoding</c>.</summary>
    private static readonly PdfName EncodingKey = new("Encoding");

    /// <summary>The name <c>Identity-H</c>, the horizontal identity CMap.</summary>
    private static readonly PdfName IdentityHName = new("Identity-H");

    /// <summary>The name <c>Identity</c>.</summary>
    private static readonly PdfName IdentityName = new("Identity");

    /// <summary>The name <c>DescendantFonts</c>.</summary>
    private static readonly PdfName DescendantFontsKey = new("DescendantFonts");

    /// <summary>The name <c>ToUnicode</c>.</summary>
    private static readonly PdfName ToUnicodeKey = new("ToUnicode");

    /// <summary>The name <c>CIDSystemInfo</c>.</summary>
    private static readonly PdfName CidSystemInfoKey = new("CIDSystemInfo");

    /// <summary>The name <c>Registry</c>.</summary>
    private static readonly PdfName RegistryKey = new("Registry");

    /// <summary>The name <c>Ordering</c>.</summary>
    private static readonly PdfName OrderingKey = new("Ordering");

    /// <summary>The name <c>Supplement</c>.</summary>
    private static readonly PdfName SupplementKey = new("Supplement");

    /// <summary>The name <c>FontDescriptor</c>.</summary>
    private static readonly PdfName FontDescriptorName = new("FontDescriptor");

    /// <summary>The name <c>CIDToGIDMap</c>.</summary>
    private static readonly PdfName CidToGidMapKey = new("CIDToGIDMap");

    /// <summary>The name <c>FontName</c>.</summary>
    private static readonly PdfName FontNameKey = new("FontName");

    /// <summary>The name <c>Flags</c>.</summary>
    private static readonly PdfName FlagsKey = new("Flags");

    /// <summary>The name <c>FontBBox</c>.</summary>
    private static readonly PdfName FontBBoxKey = new("FontBBox");

    /// <summary>The name <c>ItalicAngle</c>.</summary>
    private static readonly PdfName ItalicAngleKey = new("ItalicAngle");

    /// <summary>The name <c>Ascent</c>.</summary>
    private static readonly PdfName AscentKey = new("Ascent");

    /// <summary>The name <c>Descent</c>.</summary>
    private static readonly PdfName DescentKey = new("Descent");

    /// <summary>The name <c>CapHeight</c>.</summary>
    private static readonly PdfName CapHeightKey = new("CapHeight");

    /// <summary>The name <c>XHeight</c>.</summary>
    private static readonly PdfName XHeightKey = new("XHeight");

    /// <summary>The name <c>StemV</c>.</summary>
    private static readonly PdfName StemVKey = new("StemV");

    /// <summary>The name <c>FontFile2</c>, the key of a TrueType font program.</summary>
    private static readonly PdfName FontFile2Key = new("FontFile2");

    /// <summary>The name <c>FontFile3</c>, the key of a font program identified by its subtype.</summary>
    private static readonly PdfName FontFile3Key = new("FontFile3");

    /// <summary>The name <c>Length1</c>, the decoded length of a TrueType font program.</summary>
    private static readonly PdfName Length1Key = new("Length1");

    /// <summary>The name <c>OpenType</c>, the subtype of an OpenType font program.</summary>
    private static readonly PdfName OpenTypeName = new("OpenType");

    /// <summary>The name <c>CIDFontType0C</c>, the subtype of a bare CID-keyed CFF font program.</summary>
    private static readonly PdfName CidFontType0CName = new("CIDFontType0C");

    /// <summary>
    ///     The font this resource embeds.
    /// </summary>
    private readonly PdfEmbeddedFont _font;

    /// <summary>
    ///     The <c>Type0</c> font dictionary, completed in place.
    /// </summary>
    private readonly PdfDictionary _type0;

    /// <summary>
    ///     The descendant CIDFont dictionary, completed in place.
    /// </summary>
    private readonly PdfDictionary _cidFont;

    /// <summary>
    ///     The font descriptor, completed in place.
    /// </summary>
    private readonly PdfDictionary _descriptor;

    /// <summary>
    ///     The identity of the font program stream, replaced on completion.
    /// </summary>
    private readonly PdfObjectId _fontFile;

    /// <summary>
    ///     The identity of the ToUnicode CMap stream, replaced on completion.
    /// </summary>
    private readonly PdfObjectId _toUnicode;

    /// <summary>
    ///     The glyph IDs the document shows, always including 0 (<c>.notdef</c>), in ascending order.
    /// </summary>
    private readonly SortedSet<int> _usedGlyphs = [0];

    /// <summary>
    ///     The first text recorded for each glyph ID.
    /// </summary>
    private readonly Dictionary<int, string> _texts = [];

    /// <summary>
    ///     A value indicating whether glyphs or texts were recorded since the last completion.
    /// </summary>
    private bool _isDirty = true;

    /// <summary>
    ///     Initializes a new resource over objects that <see cref="Create"/> has added.
    /// </summary>
    /// <param name="font">The font.</param>
    /// <param name="reference">The reference to the <c>Type0</c> dictionary.</param>
    /// <param name="type0">The <c>Type0</c> dictionary.</param>
    /// <param name="cidFont">The CIDFont dictionary.</param>
    /// <param name="descriptor">The font descriptor.</param>
    /// <param name="fontFile">The identity of the font program stream.</param>
    /// <param name="toUnicode">The identity of the ToUnicode stream.</param>
    private EmbeddedFontResource(
        PdfEmbeddedFont font,
        PdfReference reference,
        PdfDictionary type0,
        PdfDictionary cidFont,
        PdfDictionary descriptor,
        PdfObjectId fontFile,
        PdfObjectId toUnicode)
        : base(reference)
    {
        _font = font;
        _type0 = type0;
        _cidFont = cidFont;
        _descriptor = descriptor;
        _fontFile = fontFile;
        _toUnicode = toUnicode;
    }

    /// <summary>
    ///     Gets the glyph IDs recorded so far, including 0, in ascending order.
    /// </summary>
    public IReadOnlyCollection<int> UsedGlyphs => _usedGlyphs;

    /// <summary>
    ///     Gets the text recorded for a glyph, which the ToUnicode map gives back for it.
    /// </summary>
    /// <remarks>
    ///     The text is the first one recorded for the glyph, and it never changes once recorded, so it is what readers
    ///     extract for the glyph from every save of the document. A glyph without a recorded text has an empty
    ///     ToUnicode entry, which a text recorded for it later replaces.
    /// </remarks>
    /// <param name="glyphId">The glyph ID.</param>
    /// <param name="text">The recorded text, or null when no text has been recorded for the glyph.</param>
    /// <returns>True when a text has been recorded for the glyph; otherwise false.</returns>
    public bool TryGetText(int glyphId, [NotNullWhen(true)] out string? text) =>
        _texts.TryGetValue(glyphId, out text);

    /// <summary>
    ///     Adds the objects of a font's composite font to a document.
    /// </summary>
    /// <remarks>
    ///     The dictionaries hold every entry that does not depend on the glyphs used; the names, the <c>/W</c> array,
    ///     and the two streams are placeholders until <see cref="Complete"/> runs.
    /// </remarks>
    /// <param name="font">The font; must not be null.</param>
    /// <param name="addObject">Adds an object to the document and returns its reference; must not be null.</param>
    /// <returns>The resource, referring to the <c>Type0</c> dictionary.</returns>
    /// <exception cref="ArgumentNullException">Thrown when an argument is null.</exception>
    public static EmbeddedFontResource Create(PdfEmbeddedFont font, Func<PdfObject, PdfReference> addObject)
    {
        ArgumentNullException.ThrowIfNull(font);
        ArgumentNullException.ThrowIfNull(addObject);

        // Add the five objects in order, so each document numbers them consecutively
        var isCff = font.OutlineFormat == PdfFontOutlineFormat.Cff;
        var name = new PdfName(font.BaseFontName);
        var type0 = new PdfDictionary
        {
            [PdfNames.Type] = FontName,
            [PdfNames.Subtype] = Type0Name,
            [BaseFontKey] = name,
            [EncodingKey] = IdentityHName,
        };
        var type0Reference = addObject(type0);
        var cidFont = new PdfDictionary
        {
            [PdfNames.Type] = FontName,
            [PdfNames.Subtype] = isCff ? CidFontType0Name : CidFontType2Name,
            [BaseFontKey] = name,
            [CidSystemInfoKey] = new PdfDictionary
            {
                [RegistryKey] = PdfString.FromText("Adobe"),
                [OrderingKey] = PdfString.FromText("Identity"),
                [SupplementKey] = new PdfInteger(0),
            },
        };
        var cidFontReference = addObject(cidFont);
        var descriptor = CreateDescriptor(font, name);
        var descriptorReference = addObject(descriptor);
        var fontFileReference = addObject(PdfStream.Create([]));
        var toUnicodeReference = addObject(PdfStream.Create([]));

        // Link the objects: Type0 → CIDFont → descriptor → font program, and Type0 → ToUnicode
        type0[DescendantFontsKey] = new PdfArray([cidFontReference]);
        type0[ToUnicodeKey] = toUnicodeReference;
        cidFont[FontDescriptorName] = descriptorReference;
        cidFont[PdfNames.W] = new PdfArray();
        if (!isCff)
        {
            cidFont[CidToGidMapKey] = IdentityName;
        }

        descriptor[isCff ? FontFile3Key : FontFile2Key] = fontFileReference;
        return new EmbeddedFontResource(
            font, type0Reference, type0, cidFont, descriptor, fontFileReference.Id, toUnicodeReference.Id);
    }

    /// <inheritdoc/>
    /// <remarks>
    ///     Records each glyph ID, and the glyph's text when it is the first non-empty text for that glyph and at most
    ///     256 UTF-16 code units long.
    /// </remarks>
    public override void RecordUse(ReadOnlySpan<PdfGlyph> glyphs)
    {
        foreach (var glyph in glyphs)
        {
            // A new glyph changes the subset and the widths; a new text changes the ToUnicode map
            var glyphId = (int)glyph.Code;
            _isDirty |= _usedGlyphs.Add(glyphId);
            if (!string.IsNullOrEmpty(glyph.Text) &&
                glyph.Text.Length <= ToUnicodeCMapWriter.MaxTextLength &&
                _texts.TryAdd(glyphId, glyph.Text))
            {
                _isDirty = true;
            }
        }
    }

    /// <inheritdoc/>
    /// <remarks>
    ///     Writes the font program, names, <c>/W</c> array, and ToUnicode map (with an empty destination for each
    ///     glyph without a recorded text) for the glyphs recorded so far; does nothing when nothing was recorded since
    ///     the last completion. The font data was validated when the font was loaded, so completion does not fail on
    ///     it.
    /// </remarks>
    public override void Complete(Action<PdfObjectId, PdfObject> setObject)
    {
        ArgumentNullException.ThrowIfNull(setObject);
        if (!_isDirty)
        {
            return;
        }

        // Build the font program: a subset with stable glyph IDs, or the whole face
        var isCff = _font.OutlineFormat == PdfFontOutlineFormat.Cff;
        var (program, isSubset) = BuildProgram(isCff);

        // Name the fonts: a subset carries the tag of its glyph set; a Type0 over a CIDFontType0 adds the CMap name
        var baseName = isSubset ? CreateTag(_usedGlyphs) + "+" + _font.BaseFontName : _font.BaseFontName;
        var name = new PdfName(baseName);
        _type0[BaseFontKey] = isCff ? new PdfName(baseName + "-Identity-H") : name;
        _cidFont[BaseFontKey] = name;
        _descriptor[FontNameKey] = name;
        _cidFont[PdfNames.W] = CreateWidths();

        // Replace the two placeholder streams under their reserved identities; a CFF subset is a bare CID-keyed CFF
        // program (CIDFontType0C), a whole CFF face an OpenType program
        var fileDictionary = new PdfDictionary { [Length1Key] = new PdfInteger(program.Length) };
        if (isCff)
        {
            fileDictionary = new PdfDictionary { [PdfNames.Subtype] = isSubset ? CidFontType0CName : OpenTypeName };
        }
        setObject(_fontFile, PdfStream.Create(program, [PdfNames.FlateDecode], fileDictionary));
        var toUnicode = ToUnicodeCMapWriter.Write(_texts, GetGlyphsWithoutText());
        setObject(_toUnicode, PdfStream.Create(toUnicode, [PdfNames.FlateDecode]));
        _isDirty = false;
    }

    /// <summary>
    ///     Builds the font program for the glyphs recorded so far.
    /// </summary>
    /// <remarks>
    ///     A subsettable font is subset (TrueType outlines with <see cref="TrueTypeSubsetter"/>, CFF outlines with
    ///     <see cref="CffSubsetter"/>); other fonts are embedded whole. A CFF subset can fail on malformed charstrings,
    ///     which the font loader does not validate; saving never fails because of that, the font is embedded whole
    ///     instead.
    /// </remarks>
    /// <param name="isCff">Whether the font has CFF outlines.</param>
    /// <returns>The program bytes, and whether they are a subset.</returns>
    private (byte[] Program, bool IsSubset) BuildProgram(bool isCff)
    {
        var face = _font.Face;
        if (!_font.IsSubsettable)
        {
            return (TrueTypeSubsetter.ExtractFace(face), false);
        }

        if (!isCff)
        {
            return (TrueTypeSubsetter.Subset(face, _font.Glyphs!, _usedGlyphs), true);
        }

        try
        {
            var table = face.Tables["CFF "];
            var name = CreateTag(_usedGlyphs) + "+" + _font.BaseFontName;
            return (CffSubsetter.Subset(face.Data.AsMemory(table.Offset, table.Length), _usedGlyphs, name), true);
        }
        catch (PdfFormatException)
        {
            return (TrueTypeSubsetter.ExtractFace(face), false);
        }
    }

    /// <summary>
    ///     Gets the used glyph IDs that no text was recorded for, which the ToUnicode map maps to no text.
    /// </summary>
    /// <remarks>
    ///     These are the other glyphs of multi-glyph clusters, glyphs of runs without text, and <c>.notdef</c>. Without
    ///     a map entry readers extract such a glyph as an arbitrary character (often its glyph ID taken as a
    ///     character); an empty entry makes them extract nothing for it. The set is computed at every completion, so a
    ///     glyph that later receives a text gets that text instead of the empty entry.
    /// </remarks>
    /// <returns>The glyph IDs in ascending order.</returns>
    private int[] GetGlyphsWithoutText() => [.. _usedGlyphs.Where(glyphId => !_texts.ContainsKey(glyphId))];

    /// <summary>
    ///     Computes the six-letter tag of a subset from its glyph set.
    /// </summary>
    /// <remarks>
    ///     ISO 32000-2 §9.9.2 asks for six uppercase letters that differ between subsets of a font. Hashing the glyph
    ///     IDs (two bytes each, big-endian, ascending) gives equal subsets equal tags, so output is reproducible.
    /// </remarks>
    /// <param name="glyphIds">The glyph IDs in ascending order.</param>
    /// <returns>The tag: six uppercase letters.</returns>
    internal static string CreateTag(IReadOnlyCollection<int> glyphIds)
    {
        // Hash the glyph set, then map one hash byte to each letter
        var bytes = new byte[glyphIds.Count * 2];
        var index = 0;
        foreach (var glyphId in glyphIds)
        {
            bytes[index++] = (byte)(glyphId >> 8);
            bytes[index++] = (byte)glyphId;
        }

        var hash = SHA256.HashData(bytes);
        return string.Create(TagLength, hash, static (letters, digest) =>
        {
            for (var letter = 0; letter < letters.Length; letter++)
            {
                letters[letter] = (char)('A' + digest[letter] % 26);
            }
        });
    }

    /// <summary>
    ///     Creates the font descriptor with every entry that does not depend on the glyphs used.
    /// </summary>
    /// <remarks>
    ///     Lengths are rounded to whole glyph space units. The flags are Symbolic always, FixedPitch from
    ///     <c>post</c>, Serif from the <c>OS/2</c> IBM font class (classes 1 to 5 and 7 are serif families), and
    ///     Italic from a non-zero italic angle or the <c>OS/2</c> italic selection bit. <c>/StemV</c>, which the font
    ///     does not state, is estimated from the weight class. <c>/XHeight</c> is written only when known.
    /// </remarks>
    /// <param name="font">The font.</param>
    /// <param name="name">The font name placeholder.</param>
    /// <returns>The descriptor.</returns>
    private static PdfDictionary CreateDescriptor(PdfEmbeddedFont font, PdfName name)
    {
        var metrics = font.Metrics;
        var box = metrics.BoundingBox;
        var descriptor = new PdfDictionary
        {
            [PdfNames.Type] = FontDescriptorName,
            [FontNameKey] = name,
            [FlagsKey] = new PdfInteger(ComputeFlags(font)),
            [FontBBoxKey] = new PdfArray([Whole(box.Left), Whole(box.Bottom), Whole(box.Right), Whole(box.Top)]),
            [ItalicAngleKey] = new PdfReal(metrics.ItalicAngle),
            [AscentKey] = Whole(metrics.Ascent),
            [DescentKey] = Whole(metrics.Descent),
            [CapHeightKey] = Whole(metrics.CapHeight),
            [StemVKey] = new PdfInteger(EstimateStemV(font.Weight)),
        };
        if (metrics.XHeight > 0)
        {
            descriptor[XHeightKey] = Whole(metrics.XHeight);
        }

        return descriptor;
    }

    /// <summary>
    ///     Computes the <c>/Flags</c> value of the font descriptor.
    /// </summary>
    /// <param name="font">The font.</param>
    /// <returns>The flags.</returns>
    private static int ComputeFlags(PdfEmbeddedFont font)
    {
        var face = font.Face;
        var flags = SymbolicFlag;
        if (face.IsFixedPitch)
        {
            flags |= FixedPitchFlag;
        }

        if (face.Os2 is { } os2 && (os2.FamilyClass >> 8) is (>= 1 and <= 5) or 7)
        {
            flags |= SerifFlag;
        }

        if (face.ItalicAngle is not 0 || (face.Os2 is { } selection && (selection.Selection & ItalicSelectionFlag) != 0))
        {
            flags |= ItalicFlag;
        }

        return flags;
    }

    /// <summary>
    ///     Estimates the dominant vertical stem width from the weight class, since fonts do not state it.
    /// </summary>
    /// <remarks>
    ///     A linear estimate from about 10 for the thinnest weights to about 230 for the heaviest; readers use the
    ///     value only to synthesize substitutes when the font program cannot be used.
    /// </remarks>
    /// <param name="weight">The weight class.</param>
    /// <returns>The stem width in glyph space units, at least 10.</returns>
    private static int EstimateStemV(int weight) =>
        Math.Max(10, (int)Math.Round(10 + 220.0 * (weight - 50) / 900.0, MidpointRounding.AwayFromZero));

    /// <summary>
    ///     Rounds a value to a whole number of glyph space units.
    /// </summary>
    /// <param name="value">The value.</param>
    /// <returns>The rounded integer object.</returns>
    private static PdfInteger Whole(double value) =>
        new((long)Math.Round(value, MidpointRounding.AwayFromZero));

    /// <summary>
    ///     Creates the compact <c>/W</c> array of the used glyphs.
    /// </summary>
    /// <remarks>
    ///     Runs of at least three consecutive glyph IDs with equal widths are written as <c>first last width</c>;
    ///     other runs of consecutive glyph IDs as <c>first [width ...]</c> (ISO 32000-2 §9.7.4.3).
    /// </remarks>
    /// <returns>The array.</returns>
    private PdfArray CreateWidths()
    {
        var glyphIds = _usedGlyphs.ToArray();
        var widths = glyphIds.Select(glyphId => (long)_font.GetAdvanceWidth(glyphId)).ToArray();
        var array = new PdfArray();
        var index = 0;
        while (index < glyphIds.Length)
        {
            // A run of equal widths long enough to be a range
            var equalRun = CountEqualRun(glyphIds, widths, index);
            if (equalRun >= MinimumEqualRun)
            {
                array.Add(new PdfInteger(glyphIds[index]));
                array.Add(new PdfInteger(glyphIds[index + equalRun - 1]));
                array.Add(new PdfInteger(widths[index]));
                index += equalRun;
                continue;
            }

            // Otherwise a list of consecutive glyphs, ending before the next equal-width range
            var start = index;
            var list = new PdfArray();
            do
            {
                list.Add(new PdfInteger(widths[index]));
                index++;
            }
            while (index < glyphIds.Length &&
                   glyphIds[index] == glyphIds[index - 1] + 1 &&
                   CountEqualRun(glyphIds, widths, index) < MinimumEqualRun);

            array.Add(new PdfInteger(glyphIds[start]));
            array.Add(list);
        }

        return array;
    }

    /// <summary>
    ///     Counts the consecutive glyph IDs from a position that have the width of the glyph at that position.
    /// </summary>
    /// <param name="glyphIds">The glyph IDs in ascending order.</param>
    /// <param name="widths">The width of each glyph.</param>
    /// <param name="start">The position.</param>
    /// <returns>The length of the run, at least 1.</returns>
    private static int CountEqualRun(int[] glyphIds, long[] widths, int start)
    {
        var end = start + 1;
        while (end < glyphIds.Length && glyphIds[end] == glyphIds[end - 1] + 1 && widths[end] == widths[start])
        {
            end++;
        }

        return end - start;
    }
}
