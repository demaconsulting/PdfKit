using DemaConsulting.PdfKit.Content;
using DemaConsulting.PdfKit.Fonts;
using DemaConsulting.PdfKit.Objects;
using DemaConsulting.PdfKit.Writing;

namespace DemaConsulting.PdfKit;

/// <summary>
///     The glyph-run showing member of <see cref="PdfContentBuilder"/>.
/// </summary>
public sealed partial class PdfContentBuilder
{
    /// <summary>
    ///     The marked-content tag of the replacement-text span around a glyph run (ISO 32000-2 §14.9.4).
    /// </summary>
    private static readonly PdfName SpanTag = new("Span");

    /// <summary>
    ///     The property-list key of a span's replacement text.
    /// </summary>
    private static readonly PdfName ActualTextKey = new("ActualText");
    /// <summary>
    ///     Shows a shaped glyph run in the current embedded font (<c>TJ</c>, with <c>Ts</c> for vertical offsets).
    /// </summary>
    /// <remarks>
    ///     <para>
    ///         For callers that shape text themselves: the glyph IDs are shown as they are, at the positions the
    ///         run's advances and offsets give them, without any character mapping, substitution, or kerning by
    ///         PdfKit. The font in effect must be a <see cref="PdfEmbeddedFont"/>, whose two-byte codes are glyph IDs.
    ///     </para>
    ///     <para>
    ///         <strong>Positions.</strong> Readers advance by each glyph's width in the font; where the run places a
    ///         glyph elsewhere (a custom advance or a horizontal offset), a <c>TJ</c> adjustment moves it there, and
    ///         a final adjustment leaves the text position at the end of the run's advances, so text shown next
    ///         follows the run. Glyphs with a vertical offset are shown by a separate <c>TJ</c> at the text rise in
    ///         effect plus the offset (scaled by the font size), and the rise in effect is written again after the
    ///         run; a run without vertical offsets writes no <c>Ts</c>, and one without horizontal adjustments is
    ///         written with <c>Tj</c>. Character spacing (<c>Tc</c>) is added after every glyph by readers and
    ///         shifts the run; keep it at 0 while showing glyph runs.
    ///     </para>
    ///     <para>
    ///         <strong>Text rise.</strong> The builder knows the rise set with <see cref="SetTextRise"/> on this
    ///         builder (restored by <see cref="RestoreState"/>), starting at 0. Page content is isolated from earlier
    ///         content, so 0 is right on pages; inside a form XObject the rise of the content that draws the form is
    ///         unknown and also taken as 0, so a form drawn while a non-zero rise is in effect shows its glyph runs
    ///         raised by that rise and restores the form's own rise, not the caller's, after each run.
    ///     </para>
    ///     <para>
    ///         <strong>Text.</strong> Each cluster's text is recorded with the first glyph of the cluster for the
    ///         font's ToUnicode map, so the saved text maps back to the run's text. The map holds one text per glyph
    ///         ID: the first text recorded for a glyph in the document is kept, so a glyph shown for different texts
    ///         (for example a ligature glyph reached from different characters) maps back to the first. When the
    ///         document is saved, every glyph that never received a text in the document (such as the other glyphs of
    ///         a cluster) is mapped to no text, so readers extract nothing for it rather than an arbitrary character.
    ///         A run with text is also wrapped in a marked-content sequence
    ///         <c>/Span &lt;&lt;/ActualText (text)&gt;&gt; BDC … EMC</c> holding the run's whole text
    ///         (ISO 32000-2 §14.9.4) when the map would not give that text back: when some glyph has no text, when
    ///         the glyphs are in visual order (a right-to-left run, whose clusters decrease), or when a glyph was
    ///         mapped earlier to another text. Readers that support replacement text extract the span's text instead
    ///         of the glyphs. A run whose glyphs' texts, in the order shown, give back the run's text, or that has no
    ///         text, is written without the span, and readers get its text from the map.
    ///     </para>
    ///     <para>
    ///         Every glyph ID is checked against the font before the glyphs are recorded as used by the font and
    ///         anything is written, so a refused run leaves both the content and the record of used glyphs
    ///         unchanged. An empty run writes nothing.
    ///     </para>
    /// </remarks>
    /// <param name="run">The glyph run; must not be null.</param>
    /// <returns>This builder.</returns>
    /// <exception cref="ArgumentNullException">Thrown when <paramref name="run"/> is null.</exception>
    /// <exception cref="ArgumentException">
    ///     Thrown when a glyph ID of the run is not less than the font's <see cref="PdfEmbeddedFont.GlyphCount"/>.
    /// </exception>
    /// <exception cref="InvalidOperationException">
    ///     Thrown outside a text object, when no font has been set, when the font in effect is not a
    ///     <see cref="PdfEmbeddedFont"/> (glyph IDs have no meaning in the standard fonts), or after
    ///     <see cref="Finish"/>.
    /// </exception>
    public PdfContentBuilder ShowGlyphs(PdfGlyphRun run)
    {
        ArgumentNullException.ThrowIfNull(run);
        var font = RequireFont("TJ");
        if (font.Font is not PdfEmbeddedFont embedded)
        {
            throw new InvalidOperationException(
                $"Glyph runs need an embedded font (PdfEmbeddedFont) in effect, not {font.Font.BaseFontName}, whose codes are not glyph IDs.");
        }

        // Check every glyph ID against the font first, so a refused run records and writes nothing
        var glyphIds = run.GlyphIds;
        for (var index = 0; index < glyphIds.Count; index++)
        {
            if (glyphIds[index] >= embedded.GlyphCount)
            {
                throw new ArgumentException(
                    $"The glyph ID {glyphIds[index]} at index {index} is not in the font {embedded.BaseFontName}, which has {embedded.GlyphCount} glyphs.",
                    nameof(run));
            }
        }

        // Make the glyphs with the text of their cluster, and lay them out with their widths in the font
        var texts = run.GetGlyphTexts();
        var glyphs = new PdfGlyph[run.Count];
        var widths = new double[run.Count];
        for (var index = 0; index < glyphs.Length; index++)
        {
            glyphs[index] = embedded.GetGlyph(glyphIds[index], texts[index]);
            widths[index] = glyphs[index].Width;
        }

        var segments = run.Layout(widths);

        // Only now record the glyphs as used, since the subset and the ToUnicode map include exactly these
        font.Resource.RecordUse(glyphs);

        // Give readers the run's whole text when the ToUnicode texts of its glyphs, in the order shown, do not give it
        var actualText = run.Text is { Length: > 0 } text &&
                         !(font.Resource is EmbeddedFontResource resource && MapsBack(resource, glyphs, text))
            ? text
            : null;
        if (actualText is not null)
        {
            _writer.Name(SpanTag);
            _writer.Raw(ObjectSerializer.ToBytes(
                new PdfDictionary { [ActualTextKey] = PdfString.FromText(actualText) },
                SerializerSettings.Plain));
            _writer.Operator("BDC");
        }

        // Show each segment at its rise, then return to the rise in effect; segments differ in offset by construction
        var writtenOffset = 0.0;
        foreach (var segment in segments)
        {
            if (Math.Abs(segment.Y - writtenOffset) > PdfGlyphRun.Tolerance)
            {
                _writer.Number(_textRise + (segment.Y * font.Size / 1000));
                _writer.Operator("Ts");
                writtenOffset = segment.Y;
            }

            WriteSegment(glyphs, segment);
        }

        if (Math.Abs(writtenOffset) > PdfGlyphRun.Tolerance)
        {
            _writer.Number(_textRise);
            _writer.Operator("Ts");
        }

        if (actualText is not null)
        {
            _writer.Operator("EMC");
        }

        return this;
    }

    /// <summary>
    ///     Determines whether the ToUnicode map gives back a run's text: whether the texts recorded for its glyphs,
    ///     joined in the order the glyphs are shown, equal the text.
    /// </summary>
    /// <remarks>
    ///     The glyphs are shown in their order in the run, since the segments of a laid-out run are consecutive slices
    ///     of it. A recorded text never changes, so a run that maps back now maps back in every save; a glyph without
    ///     a recorded text has an empty entry that a later text can replace, so such a run never counts as mapping
    ///     back. The texts are compared piece by piece against the run's text, without joining them.
    /// </remarks>
    /// <param name="resource">The font's resource, holding the recorded texts.</param>
    /// <param name="glyphs">The glyphs of the run, in the order they are shown, already recorded as used.</param>
    /// <param name="text">The run's text; not empty.</param>
    /// <returns>True when the recorded texts give back exactly <paramref name="text"/>; otherwise false.</returns>
    private static bool MapsBack(EmbeddedFontResource resource, PdfGlyph[] glyphs, string text)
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
    ///     Writes one segment of a laid-out glyph run: <c>Tj</c> when it is only glyphs, otherwise a <c>TJ</c> array
    ///     with consecutive glyphs joined into one string.
    /// </summary>
    /// <param name="glyphs">The glyphs of the whole run.</param>
    /// <param name="segment">The segment to write.</param>
    private void WriteSegment(PdfGlyph[] glyphs, GlyphRunSegment segment)
    {
        // Glyphs only: one string shown with Tj
        var elements = segment.Elements;
        if (elements.All(element => element.IsGlyph))
        {
            _writer.String(PdfFont.GetCodeBytes(glyphs.AsSpan(elements[0].GlyphIndex, elements.Count)));
            _writer.Operator("Tj");
            return;
        }

        // [(glyphs) adjustment (glyphs) …] TJ; the glyphs of a segment are consecutive in the run
        _writer.BeginArray();
        var index = 0;
        while (index < elements.Count)
        {
            if (!elements[index].IsGlyph)
            {
                _writer.Number(elements[index].Adjustment);
                index++;
                continue;
            }

            var start = index;
            while (index < elements.Count && elements[index].IsGlyph)
            {
                index++;
            }

            _writer.String(PdfFont.GetCodeBytes(glyphs.AsSpan(elements[start].GlyphIndex, index - start)));
        }

        _writer.EndArray();
        _writer.Operator("TJ");
    }
}
