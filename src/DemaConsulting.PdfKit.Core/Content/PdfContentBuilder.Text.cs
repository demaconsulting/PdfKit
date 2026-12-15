using DemaConsulting.PdfKit.Content;
using DemaConsulting.PdfKit.Fonts;
using DemaConsulting.PdfKit.Objects;
using DemaConsulting.PdfKit.Writing;

namespace DemaConsulting.PdfKit;

/// <summary>
///     The text object, text state, text positioning, and text showing members of <see cref="PdfContentBuilder"/>.
/// </summary>
public sealed partial class PdfContentBuilder
{
    /// <summary>
    ///     The marked-content tag of the replacement-text span around shown text or a glyph run
    ///     (ISO 32000-2 §14.9.4).
    /// </summary>
    private static readonly PdfName SpanTag = new("Span");

    /// <summary>
    ///     The property-list key of a span's replacement text.
    /// </summary>
    private static readonly PdfName ActualTextKey = new("ActualText");

    /// <summary>
    ///     Begins a text object (<c>BT</c>), which resets the text matrix to the identity.
    /// </summary>
    /// <remarks>
    ///     Text objects do not nest; end each one with <see cref="EndText"/>. The font and the other text state
    ///     parameters are part of the graphics state and carry over from one text object to the next.
    /// </remarks>
    /// <returns>This builder.</returns>
    /// <exception cref="InvalidOperationException">Thrown when not at page level (including inside a text object) or after <see cref="Finish"/>.</exception>
    public PdfContentBuilder BeginText()
    {
        RequirePageLevel("BT");
        _writer.Operator("BT");
        _object = GraphicsObject.Text;
        return this;
    }

    /// <summary>
    ///     Ends the text object (<c>ET</c>).
    /// </summary>
    /// <returns>This builder.</returns>
    /// <exception cref="InvalidOperationException">
    ///     Thrown outside a text object, when a marked-content sequence begun in the text object is still open, or
    ///     after <see cref="Finish"/>.
    /// </exception>
    public PdfContentBuilder EndText()
    {
        RequireText("ET");
        if (_markedContent.Count > 0 && _markedContent.Peek().InText)
        {
            throw new InvalidOperationException("A marked-content sequence begun inside the text object must end before ET.");
        }

        _writer.Operator("ET");
        _object = GraphicsObject.PageLevel;
        return this;
    }

    /// <summary>
    ///     Sets the font and font size for the text shown next (<c>Tf</c>).
    /// </summary>
    /// <remarks>
    ///     The font is added to the document once (its font dictionary) and named in the target's <c>/Font</c>
    ///     resources (<c>/F1</c>, <c>/F2</c>, …). Text is encoded with the font that is in effect when it is shown.
    ///     Allowed at page level and in a text object.
    /// </remarks>
    /// <param name="font">The font; must not be null.</param>
    /// <param name="size">The font size in text space units (points at the default scale); must be finite.</param>
    /// <returns>This builder.</returns>
    /// <exception cref="ArgumentNullException">Thrown when <paramref name="font"/> is null.</exception>
    /// <exception cref="ArgumentOutOfRangeException">Thrown when <paramref name="size"/> is not finite.</exception>
    /// <exception cref="InvalidOperationException">Thrown in a path, after a clip, or after <see cref="Finish"/>.</exception>
    /// <exception cref="ObjectDisposedException">Thrown when the document has been disposed.</exception>
    public PdfContentBuilder SetFont(PdfFont font, double size)
    {
        ArgumentNullException.ThrowIfNull(font);
        RequireFinite(size);
        RequirePageOrText("Tf");

        // Register the font in the document and the target, then select it by its resource name
        var resource = _target.ResourceCache.GetFont(font);
        var name = _target.GetResources().GetName(ResourceRegistry.FontCategory, "F", resource.Reference);
        _writer.Name(name);
        _writer.Number(size);
        _writer.Operator("Tf");
        _font = new FontState(font, resource, size);
        return this;
    }

    /// <summary>
    ///     Sets the extra space added after every glyph (<c>Tc</c>).
    /// </summary>
    /// <param name="spacing">The character spacing in unscaled text space units; must be finite.</param>
    /// <returns>This builder.</returns>
    /// <exception cref="ArgumentOutOfRangeException">Thrown when the value is not finite.</exception>
    /// <exception cref="InvalidOperationException">Thrown in a path, after a clip, or after <see cref="Finish"/>.</exception>
    public PdfContentBuilder SetCharacterSpacing(double spacing)
    {
        RequireFinite(spacing);
        return WriteState("Tc", spacing);
    }

    /// <summary>
    ///     Sets the extra space added after every space character (byte 32) (<c>Tw</c>).
    /// </summary>
    /// <remarks>
    ///     ISO 32000-2 §9.3.3 applies word spacing only to the single-byte code 32, so it has no effect on text in an
    ///     embedded font (<see cref="PdfEmbeddedFont"/>), whose codes are two bytes long; space such text with
    ///     <see cref="ShowText(ReadOnlySpan{PdfTextItem})"/> adjustments or character spacing instead.
    /// </remarks>
    /// <param name="spacing">The word spacing in unscaled text space units; must be finite.</param>
    /// <returns>This builder.</returns>
    /// <exception cref="ArgumentOutOfRangeException">Thrown when the value is not finite.</exception>
    /// <exception cref="InvalidOperationException">Thrown in a path, after a clip, or after <see cref="Finish"/>.</exception>
    public PdfContentBuilder SetWordSpacing(double spacing)
    {
        RequireFinite(spacing);
        return WriteState("Tw", spacing);
    }

    /// <summary>
    ///     Sets the horizontal scaling of glyphs (<c>Tz</c>).
    /// </summary>
    /// <param name="percent">The scaling in percent of the normal width (100 is normal); must be finite.</param>
    /// <returns>This builder.</returns>
    /// <exception cref="ArgumentOutOfRangeException">Thrown when the value is not finite.</exception>
    /// <exception cref="InvalidOperationException">Thrown in a path, after a clip, or after <see cref="Finish"/>.</exception>
    public PdfContentBuilder SetHorizontalScaling(double percent)
    {
        RequireFinite(percent);
        return WriteState("Tz", percent);
    }

    /// <summary>
    ///     Sets the distance between baselines used by <see cref="NextLine"/> and the next-line text operators
    ///     (<c>TL</c>).
    /// </summary>
    /// <param name="leading">The leading in unscaled text space units; must be finite.</param>
    /// <returns>This builder.</returns>
    /// <exception cref="ArgumentOutOfRangeException">Thrown when the value is not finite.</exception>
    /// <exception cref="InvalidOperationException">Thrown in a path, after a clip, or after <see cref="Finish"/>.</exception>
    public PdfContentBuilder SetTextLeading(double leading)
    {
        RequireFinite(leading);
        return WriteState("TL", leading);
    }

    /// <summary>
    ///     Sets whether text is filled, stroked, clipped, or invisible (<c>Tr</c>).
    /// </summary>
    /// <param name="mode">The rendering mode.</param>
    /// <returns>This builder.</returns>
    /// <exception cref="ArgumentOutOfRangeException">Thrown when <paramref name="mode"/> is not defined.</exception>
    /// <exception cref="InvalidOperationException">Thrown in a path, after a clip, or after <see cref="Finish"/>.</exception>
    public PdfContentBuilder SetTextRenderingMode(PdfTextRenderingMode mode)
    {
        RequireDefined(mode);
        return WriteState("Tr", (int)mode);
    }

    /// <summary>
    ///     Sets the distance by which text is raised above the baseline, for superscripts and subscripts (<c>Ts</c>).
    /// </summary>
    /// <remarks>
    ///     The builder remembers the rise as part of the graphics state (saved by <c>q</c>, restored by <c>Q</c>), so
    ///     that <see cref="ShowGlyphs"/> can raise single glyphs and then return to it.
    /// </remarks>
    /// <param name="rise">The rise in unscaled text space units; negative to lower; must be finite.</param>
    /// <returns>This builder.</returns>
    /// <exception cref="ArgumentOutOfRangeException">Thrown when the value is not finite.</exception>
    /// <exception cref="InvalidOperationException">Thrown in a path, after a clip, or after <see cref="Finish"/>.</exception>
    public PdfContentBuilder SetTextRise(double rise)
    {
        RequireFinite(rise);
        WriteState("Ts", rise);
        _textRise = rise;
        return this;
    }

    /// <summary>
    ///     Moves to the start of the next line, offset from the start of the current line (<c>Td</c>).
    /// </summary>
    /// <remarks>
    ///     In a new text object the current line starts at the origin, so the first <c>Td</c> sets the position of
    ///     the first baseline.
    /// </remarks>
    /// <param name="tx">The horizontal offset; must be finite.</param>
    /// <param name="ty">The vertical offset; must be finite.</param>
    /// <returns>This builder.</returns>
    /// <exception cref="ArgumentOutOfRangeException">Thrown when an offset is not finite.</exception>
    /// <exception cref="InvalidOperationException">Thrown outside a text object or after <see cref="Finish"/>.</exception>
    public PdfContentBuilder MoveText(double tx, double ty)
    {
        RequireFinite(tx);
        RequireFinite(ty);
        return WriteText("Td", tx, ty);
    }

    /// <summary>
    ///     Moves to the start of the next line like <see cref="MoveText"/> and sets the leading to −ty (<c>TD</c>).
    /// </summary>
    /// <param name="tx">The horizontal offset; must be finite.</param>
    /// <param name="ty">The vertical offset; must be finite.</param>
    /// <returns>This builder.</returns>
    /// <exception cref="ArgumentOutOfRangeException">Thrown when an offset is not finite.</exception>
    /// <exception cref="InvalidOperationException">Thrown outside a text object or after <see cref="Finish"/>.</exception>
    public PdfContentBuilder MoveTextAndSetLeading(double tx, double ty)
    {
        RequireFinite(tx);
        RequireFinite(ty);
        return WriteText("TD", tx, ty);
    }

    /// <summary>
    ///     Sets the text matrix and the line matrix (<c>Tm</c>), for example to place rotated text.
    /// </summary>
    /// <param name="matrix">The text matrix.</param>
    /// <returns>This builder.</returns>
    /// <exception cref="InvalidOperationException">Thrown outside a text object or after <see cref="Finish"/>.</exception>
    public PdfContentBuilder SetTextMatrix(PdfMatrix matrix)
    {
        RequireText("Tm");
        _writer.Matrix(matrix);
        _writer.Operator("Tm");
        return this;
    }

    /// <summary>
    ///     Moves to the start of the next line, using the leading set with <see cref="SetTextLeading"/> (<c>T*</c>).
    /// </summary>
    /// <returns>This builder.</returns>
    /// <exception cref="InvalidOperationException">Thrown outside a text object or after <see cref="Finish"/>.</exception>
    public PdfContentBuilder NextLine() => WriteText("T*");

    /// <summary>
    ///     Shows a text in the current font (<c>Tj</c>, or <c>TJ</c> with kerning).
    /// </summary>
    /// <remarks>
    ///     <para>
    ///         The text is encoded with the font in effect; characters it cannot encode are handled as
    ///         <see cref="UnmappableCharacters"/> selects. With <paramref name="kerning"/>, the font's kerning pairs
    ///         are applied as <c>TJ</c> position adjustments between the glyphs (for example <c>[(A) 70 (V)] TJ</c>),
    ///         so the drawn width matches <see cref="PdfFont.MeasureWidth"/> with kerning; a text without kerned pairs
    ///         is written with <c>Tj</c>. Each adjustment is the negated pair adjustment of
    ///         <see cref="PdfFont.GetKerning(int, int, double)"/> in thousandths of the font size (a positive <c>TJ</c>
    ///         number moves the next glyph left, tightening the pair), so the glyph positions equal the cumulative
    ///         sums of <see cref="PdfFont.GetAdvances"/>. Kerning does not change the text a reader extracts: the
    ///         adjustments are small, and no space is added.
    ///     </para>
    ///     <para>
    ///         <strong>Text.</strong> With an embedded font (<see cref="PdfEmbeddedFont"/>), each glyph's character
    ///         is recorded for the font's ToUnicode map, which holds the first text recorded for each glyph in the
    ///         document. When the recorded texts of the glyphs, in the order shown, do not give the text back, the
    ///         operator is wrapped in a marked-content sequence
    ///         <c>/Span &lt;&lt;/ActualText (text)&gt;&gt; BDC … EMC</c> holding the text (ISO 32000-2 §14.9.4), so
    ///         readers that support replacement text extract it: for
    ///         example when two characters share a glyph (a space and a no-break space), when a glyph was mapped
    ///         earlier to another text (such as by <see cref="ShowGlyphs"/>), or when a character the font lacks was
    ///         substituted by <c>.notdef</c>, which has no text, so the original character stays extractable (a lone
    ///         surrogate appears as U+FFFD). Text that maps back, an empty text, and text in a font that is not
    ///         embedded (whose codes are read back through the font's encoding) are written without the span.
    ///     </para>
    /// </remarks>
    /// <param name="text">The text; must not be null.</param>
    /// <param name="kerning">Whether to apply the font's kerning.</param>
    /// <returns>This builder.</returns>
    /// <exception cref="ArgumentNullException">Thrown when <paramref name="text"/> is null.</exception>
    /// <exception cref="ArgumentException">
    ///     Thrown when <see cref="UnmappableCharacters"/> is <see cref="PdfUnmappableCharacterHandling.Throw"/> and the
    ///     font cannot encode a character.
    /// </exception>
    /// <exception cref="InvalidOperationException">
    ///     Thrown outside a text object, when no font has been set, or after <see cref="Finish"/>.
    /// </exception>
    public PdfContentBuilder ShowText(string text, bool kerning = false)
    {
        ArgumentNullException.ThrowIfNull(text);
        var font = RequireFont("Tj");
        var glyphs = MapAndRecord(font, text);

        // Give readers the text when the ToUnicode texts of its glyphs, in the order shown, do not give it back
        var span = BeginActualText(font, glyphs, text);

        // Split the glyphs where the font kerns a pair; without such a pair the text is one Tj string
        var breaks = kerning ? FindKerning(font.Font, glyphs) : [];
        if (breaks.Count == 0)
        {
            _writer.String(PdfFont.GetCodeBytes(glyphs));
            _writer.Operator("Tj");
        }
        else
        {
            // [(run) adjustment (run) …] TJ, where the adjustment is the negated kerning value
            _writer.BeginArray();
            var start = 0;
            foreach (var (index, kern) in breaks)
            {
                _writer.String(PdfFont.GetCodeBytes(glyphs.AsSpan(start, index - start)));
                _writer.Number(-kern);
                start = index;
            }

            _writer.String(PdfFont.GetCodeBytes(glyphs.AsSpan(start)));
            _writer.EndArray();
            _writer.Operator("TJ");
        }

        EndActualText(span);
        return this;
    }

    /// <summary>
    ///     Shows texts with explicit position adjustments between them (<c>TJ</c>).
    /// </summary>
    /// <remarks>
    ///     <para>
    ///         Each text is encoded with the current font. An adjustment is in thousandths of the text space unit and
    ///         is subtracted from the position: a positive value moves the next glyph to the left. Every item is
    ///         checked and mapped to glyphs before the glyphs are recorded as used by the font and anything is
    ///         written, so a bad item leaves both the content and the record of used glyphs unchanged.
    ///     </para>
    ///     <para>
    ///         <strong>Text.</strong> With an embedded font, the whole <c>TJ</c> is wrapped in one replacement-text
    ///         span holding the texts of the items joined in order, under the rule described for
    ///         <see cref="ShowText(string, bool)"/>: when the ToUnicode texts of all the glyphs, in the order shown,
    ///         do not give that joined text back. Text in a font that is not embedded is never wrapped. Adjustments
    ///         add nothing to the joined text, so when an adjustment stands for a word gap, include the space
    ///         character in a text item for readers that use the replacement text to see the gap.
    ///     </para>
    /// </remarks>
    /// <param name="items">The texts and adjustments, for example <c>"A", 70, "V"</c>; a text converts implicitly to an item, and so does a number.</param>
    /// <returns>This builder.</returns>
    /// <exception cref="ArgumentException">
    ///     Thrown when a text item holds a null text, or a character cannot be encoded and
    ///     <see cref="UnmappableCharacters"/> is <see cref="PdfUnmappableCharacterHandling.Throw"/>.
    /// </exception>
    /// <exception cref="ArgumentOutOfRangeException">Thrown when an adjustment is not finite.</exception>
    /// <exception cref="InvalidOperationException">
    ///     Thrown outside a text object, when no font has been set, or after <see cref="Finish"/>.
    /// </exception>
    public PdfContentBuilder ShowText(params ReadOnlySpan<PdfTextItem> items)
    {
        var font = RequireFont("TJ");

        // Check every item and map its text first, so a bad item changes nothing
        var mapped = new PdfGlyph[]?[items.Length];
        for (var index = 0; index < items.Length; index++)
        {
            mapped[index] = MapItem(font, items[index]);
        }

        // The items are valid, so the call will draw: apply the untagged content handling before anything is recorded
        NoteDrawing();

        // Only now record the glyphs as used, since a font that embeds a subset includes exactly these glyphs
        foreach (var glyphs in mapped.OfType<PdfGlyph[]>())
        {
            font.Resource.RecordUse(glyphs);
        }

        // With an embedded font, give readers the joined text when the glyphs of all items do not give it back; the
        // joined glyphs and text are only built for such a font, so other fonts allocate nothing more
        var span = font.Font is PdfEmbeddedFont &&
                   BeginActualText(
                       font,
                       mapped.OfType<PdfGlyph[]>().SelectMany(itemGlyphs => itemGlyphs).ToArray(),
                       JoinTexts(items));

        // [(text) adjustment …] TJ
        _writer.BeginArray();
        for (var index = 0; index < items.Length; index++)
        {
            if (mapped[index] is { } glyphs)
            {
                _writer.String(PdfFont.GetCodeBytes(glyphs));
            }
            else
            {
                _writer.Number(items[index].Adjustment);
            }
        }

        _writer.EndArray();
        _writer.Operator("TJ");
        EndActualText(span);
        return this;
    }

    /// <summary>
    ///     Joins the texts of the items that are texts, in order.
    /// </summary>
    /// <param name="items">The items.</param>
    /// <returns>The joined text; empty when there is none.</returns>
    private static string JoinTexts(ReadOnlySpan<PdfTextItem> items)
    {
        var joined = new System.Text.StringBuilder();
        foreach (var item in items)
        {
            if (item.IsText)
            {
                joined.Append(item.Text);
            }
        }

        return joined.ToString();
    }

    /// <summary>
    ///     Moves to the next line and shows a text (<c>'</c>), like <see cref="NextLine"/> followed by
    ///     <see cref="ShowText(string, bool)"/>.
    /// </summary>
    /// <remarks>
    ///     <strong>Text.</strong> With an embedded font, the whole operator is wrapped in a replacement-text span
    ///     holding the text under the rule described for <see cref="ShowText(string, bool)"/>; the line move is not
    ///     affected by the span. Text in a font that is not embedded is never wrapped.
    /// </remarks>
    /// <param name="text">The text; must not be null.</param>
    /// <returns>This builder.</returns>
    /// <exception cref="ArgumentNullException">Thrown when <paramref name="text"/> is null.</exception>
    /// <exception cref="ArgumentException">Thrown when a character cannot be encoded and substitution is off.</exception>
    /// <exception cref="InvalidOperationException">
    ///     Thrown outside a text object, when no font has been set, or after <see cref="Finish"/>.
    /// </exception>
    public PdfContentBuilder NextLineShowText(string text)
    {
        ArgumentNullException.ThrowIfNull(text);
        var font = RequireFont("'");
        var glyphs = MapAndRecord(font, text);

        // Wrap the operator when the ToUnicode map would not give the text back
        var span = BeginActualText(font, glyphs, text);
        _writer.String(PdfFont.GetCodeBytes(glyphs));
        _writer.Operator("'");
        EndActualText(span);
        return this;
    }

    /// <summary>
    ///     Sets the word and character spacing, moves to the next line, and shows a text (<c>"</c>).
    /// </summary>
    /// <remarks>
    ///     <strong>Text.</strong> With an embedded font, the whole operator, spacing operands included, is wrapped in
    ///     a replacement-text span holding the text under the rule described for
    ///     <see cref="ShowText(string, bool)"/>; the spacing and the line move are graphics state and are not
    ///     affected by the span. Text in a font that is not embedded is never wrapped.
    /// </remarks>
    /// <param name="wordSpacing">The word spacing, as with <see cref="SetWordSpacing"/>; must be finite.</param>
    /// <param name="characterSpacing">The character spacing, as with <see cref="SetCharacterSpacing"/>; must be finite.</param>
    /// <param name="text">The text; must not be null.</param>
    /// <returns>This builder.</returns>
    /// <exception cref="ArgumentNullException">Thrown when <paramref name="text"/> is null.</exception>
    /// <exception cref="ArgumentOutOfRangeException">Thrown when a spacing is not finite.</exception>
    /// <exception cref="ArgumentException">Thrown when a character cannot be encoded and substitution is off.</exception>
    /// <exception cref="InvalidOperationException">
    ///     Thrown outside a text object, when no font has been set, or after <see cref="Finish"/>.
    /// </exception>
    public PdfContentBuilder NextLineShowText(double wordSpacing, double characterSpacing, string text)
    {
        ArgumentNullException.ThrowIfNull(text);
        RequireFinite(wordSpacing);
        RequireFinite(characterSpacing);
        var font = RequireFont("\"");
        var glyphs = MapAndRecord(font, text);

        // Wrap the operator when the ToUnicode map would not give the text back
        var span = BeginActualText(font, glyphs, text);
        _writer.Numbers(wordSpacing, characterSpacing);
        _writer.String(PdfFont.GetCodeBytes(glyphs));
        _writer.Operator("\"");
        EndActualText(span);
        return this;
    }

    /// <summary>
    ///     Finds the glyph boundaries where the font kerns a pair.
    /// </summary>
    /// <param name="font">The font.</param>
    /// <param name="glyphs">The glyphs, in drawing order.</param>
    /// <returns>Each index of a glyph whose pair with the previous glyph is kerned, with the kerning value.</returns>
    private static List<(int Index, double Kerning)> FindKerning(PdfFont font, PdfGlyph[] glyphs)
    {
        var breaks = new List<(int Index, double Kerning)>();
        for (var index = 1; index < glyphs.Length; index++)
        {
            var kern = font.GetKerning(glyphs[index - 1], glyphs[index]);
            if (kern is not 0)
            {
                breaks.Add((index, kern));
            }
        }

        return breaks;
    }

    /// <summary>
    ///     Checks one <c>TJ</c> item and maps it to glyphs when it is a text, without recording the glyphs as used.
    /// </summary>
    /// <param name="font">The font in effect.</param>
    /// <param name="item">The item.</param>
    /// <returns>The glyphs of a text item; <see langword="null"/> for an adjustment.</returns>
    /// <exception cref="ArgumentException">Thrown when a text item has a null text or a character cannot be encoded.</exception>
    /// <exception cref="ArgumentOutOfRangeException">Thrown when an adjustment is not finite.</exception>
    private PdfGlyph[]? MapItem(FontState font, PdfTextItem item)
    {
        if (!item.IsText)
        {
            if (!double.IsFinite(item.Adjustment))
            {
                throw new ArgumentOutOfRangeException(nameof(item), item.Adjustment, "A text adjustment must be a finite number.");
            }

            return null;
        }

        return item.Text is null
            ? throw new ArgumentException("A text item must not hold a null text.", nameof(item))
            : font.Font.MapText(item.Text, _unmappableCharacters);
    }

    /// <summary>
    ///     Maps a text to glyphs with the font in effect and records the glyphs it uses.
    /// </summary>
    /// <remarks>
    ///     The glyphs are recorded before anything is written, so the ToUnicode texts of this call are already known
    ///     when <see cref="BeginActualText"/> decides whether the text maps back.
    /// </remarks>
    /// <param name="font">The font in effect.</param>
    /// <param name="text">The text.</param>
    /// <returns>The glyphs, in the order they are shown.</returns>
    /// <exception cref="ArgumentException">Thrown when a character cannot be encoded and substitution is off.</exception>
    private PdfGlyph[] MapAndRecord(FontState font, string text)
    {
        var glyphs = font.Font.MapText(text, _unmappableCharacters);

        // The text is valid, so the call will draw: apply the untagged content handling before anything is recorded
        NoteDrawing();
        font.Resource.RecordUse(glyphs);
        return glyphs;
    }

    /// <summary>
    ///     Begins a replacement-text span (<c>/Span &lt;&lt;/ActualText (text)&gt;&gt; BDC</c>) around shown text
    ///     or a glyph run when the font's ToUnicode map would not give the text back.
    /// </summary>
    /// <remarks>
    ///     <para>
    ///         This is the one rule shared by the text operators and <see cref="ShowGlyphs"/>. The ToUnicode map of
    ///         an embedded font holds one text per glyph, the first recorded in the document, so text whose glyphs
    ///         are shared with other characters, were mapped earlier to another text, have no text (such as a
    ///         substituted <c>.notdef</c>), or are shown in visual order would extract wrongly; the span gives
    ///         readers that support replacement text (ISO 32000-2 §14.9.4) the intended text instead.
    ///     </para>
    ///     <para>
    ///         No span is written for a font that is not a <see cref="PdfEmbeddedFont"/> (its codes are read back
    ///         through the font's encoding), for a null or empty text, or when the recorded texts give the text back.
    ///         The span is not tracked as a caller's marked-content sequence: the caller ends it with
    ///         <see cref="EndActualText"/> right after the showing operator. A lone surrogate in the text is written
    ///         as U+FFFD.
    ///     </para>
    /// </remarks>
    /// <param name="font">The font in effect, whose glyphs are already recorded as used.</param>
    /// <param name="glyphs">The glyphs, in the order they are shown.</param>
    /// <param name="text">The shown text; null or empty for a run without text.</param>
    /// <returns>True when a span was begun and must be ended; otherwise false, and nothing was written.</returns>
    private bool BeginActualText(FontState font, ReadOnlySpan<PdfGlyph> glyphs, string? text)
    {
        // Only embedded-font text with something to give back can need a span
        if (font.Font is not PdfEmbeddedFont ||
            text is not { Length: > 0 } ||
            (font.Resource is EmbeddedFontResource resource && MapsBack(resource, glyphs, text)))
        {
            return false;
        }

        // /Span <</ActualText (text)>> BDC
        _writer.Name(SpanTag);
        _writer.Raw(ObjectSerializer.ToBytes(
            new PdfDictionary { [ActualTextKey] = PdfString.FromText(text) },
            SerializerSettings.Plain));
        _writer.Operator("BDC");
        return true;
    }

    /// <summary>
    ///     Ends a replacement-text span begun by <see cref="BeginActualText"/> (<c>EMC</c>).
    /// </summary>
    /// <param name="open">The result of <see cref="BeginActualText"/>; nothing is written when false.</param>
    private void EndActualText(bool open)
    {
        if (open)
        {
            _writer.Operator("EMC");
        }
    }

    /// <summary>
    ///     Determines whether the ToUnicode map gives back a shown text: whether the texts recorded for its glyphs,
    ///     joined in the order the glyphs are shown, equal the text.
    /// </summary>
    /// <remarks>
    ///     The glyphs of a glyph run are shown in their order in the run, since the segments of a laid-out run are
    ///     consecutive slices of it. A recorded text never changes, so a text that maps back now maps back in every
    ///     save; a glyph without a recorded text has an empty entry that a later text can replace, so such a text
    ///     never counts as mapping back. The texts are compared piece by piece against the shown text, without
    ///     joining them.
    /// </remarks>
    /// <param name="resource">The font's resource, holding the recorded texts.</param>
    /// <param name="glyphs">The glyphs, in the order they are shown, already recorded as used.</param>
    /// <param name="text">The shown text; not empty.</param>
    /// <returns>True when the recorded texts give back exactly <paramref name="text"/>; otherwise false.</returns>
    private static bool MapsBack(EmbeddedFontResource resource, ReadOnlySpan<PdfGlyph> glyphs, string text)
    {
        // Match each glyph's recorded text at the position the previous ones reached
        var position = 0;
        foreach (var glyph in glyphs)
        {
            if (!resource.TryGetText((int)glyph.Code, out var mapped) ||
                !text.AsSpan(position).StartsWith(mapped, StringComparison.Ordinal))
            {
                return false;
            }

            position += mapped.Length;
        }

        // The texts must also cover the whole text, not only a beginning of it
        return position == text.Length;
    }

    /// <summary>
    ///     Throws unless the builder is in a text object.
    /// </summary>
    /// <param name="name">The operator, for the message.</param>
    /// <exception cref="InvalidOperationException">Thrown outside a text object or after <see cref="Finish"/>.</exception>
    private void RequireText(string name)
    {
        ThrowIfFinished();
        if (_object != GraphicsObject.Text)
        {
            throw NotAllowed(name);
        }
    }

    /// <summary>
    ///     Throws unless the builder is in a text object with a font in effect, and returns the font.
    /// </summary>
    /// <param name="name">The operator, for the message.</param>
    /// <returns>The font state in effect.</returns>
    /// <exception cref="InvalidOperationException">
    ///     Thrown outside a text object, when no font is in effect, or after <see cref="Finish"/>.
    /// </exception>
    private FontState RequireFont(string name)
    {
        RequireText(name);
        return _font ?? throw new InvalidOperationException($"The {name} operator needs a font; set one with SetFont first.");
    }

    /// <summary>
    ///     Writes a text positioning operator.
    /// </summary>
    /// <param name="name">The operator.</param>
    /// <param name="operands">The operands; already checked.</param>
    /// <returns>This builder.</returns>
    /// <exception cref="InvalidOperationException">Thrown outside a text object or after <see cref="Finish"/>.</exception>
    private PdfContentBuilder WriteText(string name, params ReadOnlySpan<double> operands)
    {
        RequireText(name);
        _writer.Numbers(operands);
        _writer.Operator(name);
        return this;
    }
}
