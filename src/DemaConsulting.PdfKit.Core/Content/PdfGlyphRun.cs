using System.Collections.ObjectModel;
using DemaConsulting.PdfKit.Content;

namespace DemaConsulting.PdfKit;

/// <summary>
///     A shaped run of glyphs to show with an embedded font: glyph IDs with optional advances, offsets, and the
///     Unicode text each cluster of glyphs stands for.
/// </summary>
/// <remarks>
///     <para>
///         PdfKit does not shape text: it has no <c>GSUB</c>, <c>GPOS</c>, or bidirectional processing. Callers that
///         shape text themselves (with an OpenType shaping engine) pass the result as a glyph run to
///         <see cref="PdfContentBuilder.ShowGlyphs"/>, which shows exactly these glyphs at exactly these positions
///         and maps them back to the text for extraction, search, and copy and paste.
///     </para>
///     <para>
///         <strong>Units.</strong> Advances and offsets are in glyph space units, thousandths of the font size
///         (1/1000 em), like <see cref="PdfFontMetrics"/> and <see cref="PdfTextItem"/> adjustments. Shaping engines
///         report font units; multiply them by 1000 / <see cref="PdfEmbeddedFont.UnitsPerEm"/>. Without advances
///         every glyph advances by its width in the font (<see cref="PdfEmbeddedFont.GetAdvanceWidth"/>); without
///         offsets no glyph is displaced. Positions assume no character spacing (<c>Tc</c>), which readers add after
///         every glyph; horizontal scaling (<c>Tz</c>) scales the whole run evenly.
///     </para>
///     <para>
///         <strong>Clusters.</strong> A cluster is a group of glyphs that stands for a group of characters, as a
///         shaping engine reports it: <c>clusters[i]</c> is the UTF-16 index in <c>text</c> where the characters of
///         glyph <c>i</c>'s cluster start. One character may become one glyph (1:1), several characters one glyph (a
///         ligature, n:1), one character several glyphs (a decomposition, 1:n), or several characters several
///         glyphs (n:m). The text of a cluster runs from its start to the next greater cluster start, or the end of
///         the text. It is attached to the first glyph of the cluster in run order, and the other glyphs of the
///         cluster carry no text, so the saved ToUnicode map gives each cluster's text exactly once. Clusters must be
///         non-decreasing (left-to-right runs) or non-increasing (right-to-left runs, in visual order), must start at
///         index 0 of the text, and must not split a surrogate pair. The text must be valid UTF-16, without unpaired
///         surrogates, because each cluster's text is written for extraction. Text without clusters maps one glyph
///         to each Unicode scalar value, in order; no text means the glyphs carry no text.
///     </para>
///     <para>
///         <strong>Glyph IDs.</strong> A glyph ID is an index into one particular font file; the same number is a
///         different character in another font, and even another version of the same family. Never hard-code IDs from
///         a table or another font: get them from the font you load, with <see cref="PdfEmbeddedFont.TryGetGlyphId"/>
///         for a character (in OpenSans, for example, <c>H</c> is glyph 43 and <c>A</c> is 36, not a rule that holds
///         elsewhere), or from your shaper run against that same file. PdfKit does not check that the glyphs look
///         like the <c>text</c>: the glyphs are drawn as given and the text is only what extraction and search return,
///         so a mismatch shows one text and extracts another.
///     </para>
///     <para>
///         <strong>Immutability.</strong> The constructor copies every list, so later changes to the caller's lists
///         have no effect. The run is immutable and thread-safe, and can be shown any number of times.
///     </para>
/// </remarks>
/// <example>
///     Show glyphs that a shaping engine chose, with kerning, and a ligature that stands for two characters, so that the text
///     stays extractable:
///     <code language="csharp">
///     using DemaConsulting.PdfKit;
///
///     using var document = PdfDocument.Create();
///     var page = document.AddPage(PdfPageSize.A4);
///     var font = PdfEmbeddedFont.Load("OpenSans-Regular.ttf");
///
///     // The glyph IDs, clusters, and advances come from your shaper (for example DirectWrite or CoreText); PdfKit does no shaping.
///     // Advances and offsets are in glyph space units (1/1000 of the font size), like PdfEmbeddedFont.GetAdvanceWidth
///     font.TryGetGlyphId('A', out var glyphA);
///     font.TryGetGlyphId('V', out var glyphV);
///     var kerned = new PdfGlyphRun(
///         glyphIds: [glyphA, glyphV, glyphA],
///         text: "AVA",
///         clusters: [0, 1, 2],
///         advances: [font.GetAdvanceWidth(glyphA) - 80, font.GetAdvanceWidth(glyphV) - 80, font.GetAdvanceWidth(glyphA)]);
///
///     // One glyph for two characters: clusters give the index in the text where each glyph's cluster starts (without
///     // clusters the text must have one Unicode scalar value per glyph); the text keeps "fi" extractable and searchable
///     font.TryGetGlyphId('\uFB01', out var ligature);
///     var fi = new PdfGlyphRun(glyphIds: [ligature], text: "fi", clusters: [0]);
///
///     var content = page.BeginContent();
///     content.BeginText()
///         .SetFont(font, 36)
///         .MoveText(72, 700)
///         .ShowGlyphs(kerned)
///         .MoveText(0, -50)
///         .ShowGlyphs(fi)
///         .EndText();
///     content.Finish();
///     document.Save("glyphs.pdf");
///     </code>
/// </example>
public sealed class PdfGlyphRun
{
    /// <summary>
    ///     The longest text, in UTF-16 code units, that one cluster may stand for.
    /// </summary>
    /// <remarks>
    ///     The limit of ToUnicode map destination strings (512 bytes, ISO 32000-2 §9.10.3).
    /// </remarks>
    public const int MaxClusterTextLength = 256;

    /// <summary>
    ///     The largest glyph ID a two-byte Identity-H code can express.
    /// </summary>
    private const int MaxGlyphId = 0xFFFF;

    /// <summary>
    ///     The distance, in glyph space units, below which positions and offsets count as equal, so rounding noise in
    ///     the caller's values writes no adjustment and no text rise.
    /// </summary>
    internal const double Tolerance = 1e-9;

    /// <summary>
    ///     The advances of the glyphs, or <see langword="null"/> to advance by the font's widths.
    /// </summary>
    private readonly double[]? _advances;

    /// <summary>
    ///     The offsets of the glyphs, or <see langword="null"/> for none.
    /// </summary>
    private readonly PdfGlyphOffset[]? _offsets;

    /// <summary>
    ///     The text each glyph carries for the ToUnicode map: the cluster text on the first glyph of each cluster,
    ///     <see langword="null"/> on the others.
    /// </summary>
    private readonly ReadOnlyCollection<string?> _glyphTexts;

    /// <summary>
    ///     Initializes a new instance of the <see cref="PdfGlyphRun"/> class.
    /// </summary>
    /// <remarks>
    ///     Everything is checked here, so a run that exists can always be laid out; only the glyph IDs are checked
    ///     against the font again when the run is shown.
    /// </remarks>
    /// <param name="glyphIds">The glyph IDs in drawing order, each from 0 to 65535; must not be null; may be empty.</param>
    /// <param name="text">
    ///     The Unicode text the glyphs stand for, without unpaired surrogates, or <see langword="null"/> when the
    ///     glyphs carry no text (they then cannot be extracted).
    /// </param>
    /// <param name="clusters">
    ///     The UTF-16 index in <paramref name="text"/> where each glyph's cluster starts, one per glyph; or
    ///     <see langword="null"/> to map one glyph to each Unicode scalar value of the text. Needs a text.
    /// </param>
    /// <param name="advances">
    ///     The advance of each glyph in glyph space units, one per glyph, each finite; or <see langword="null"/> to
    ///     advance by the font's widths.
    /// </param>
    /// <param name="offsets">
    ///     The offset of each glyph in glyph space units, one per glyph, each finite; or <see langword="null"/> for
    ///     none.
    /// </param>
    /// <exception cref="ArgumentNullException">Thrown when <paramref name="glyphIds"/> is null.</exception>
    /// <exception cref="ArgumentOutOfRangeException">
    ///     Thrown when a glyph ID is outside 0 to 65535, or an advance or offset is not finite.
    /// </exception>
    /// <exception cref="ArgumentException">
    ///     Thrown when a list has a different length than <paramref name="glyphIds"/>; when clusters are given
    ///     without a text; when a text without clusters has a different number of Unicode scalar values than there
    ///     are glyphs; when a non-empty text has no glyphs; when the text has an unpaired surrogate (a UTF-16
    ///     surrogate code unit without its partner, which is not a character); when a cluster index is outside the
    ///     text, splits a surrogate pair, is neither non-decreasing nor non-increasing, or no cluster starts at index
    ///     0; or when a cluster's text is longer than <see cref="MaxClusterTextLength"/>.
    /// </exception>
    public PdfGlyphRun(
        IReadOnlyList<int> glyphIds,
        string? text = null,
        IReadOnlyList<int>? clusters = null,
        IReadOnlyList<double>? advances = null,
        IReadOnlyList<PdfGlyphOffset>? offsets = null)
    {
        // Copy and check the glyph IDs: a two-byte code holds glyph IDs up to 65535
        ArgumentNullException.ThrowIfNull(glyphIds);
        var ids = glyphIds.ToArray();
        if (ids.Any(id => id is < 0 or > MaxGlyphId))
        {
            throw new ArgumentOutOfRangeException(
                nameof(glyphIds),
                ids.First(id => id is < 0 or > MaxGlyphId),
                "Every glyph ID must be from 0 to 65535.");
        }

        // Copy and check the positions, which must be finite to be written as PDF numbers
        _advances = CopyMatching(advances, ids.Length, nameof(advances));
        if (_advances is not null && !_advances.All(double.IsFinite))
        {
            throw new ArgumentOutOfRangeException(nameof(advances), "Every advance must be a finite number.");
        }

        _offsets = CopyMatching(offsets, ids.Length, nameof(offsets));
        if (_offsets is not null && !_offsets.All(offset => double.IsFinite(offset.X) && double.IsFinite(offset.Y)))
        {
            throw new ArgumentOutOfRangeException(nameof(offsets), "Every offset must have finite coordinates.");
        }

        // Check the clusters against the text and work out the text each glyph carries
        var clusterArray = CopyMatching(clusters, ids.Length, nameof(clusters));
        var glyphTexts = CreateGlyphTexts(ids.Length, text, clusterArray);

        GlyphIds = Array.AsReadOnly(ids);
        Text = text;
        Clusters = clusterArray is null ? null : Array.AsReadOnly(clusterArray);
        Advances = _advances is null ? null : Array.AsReadOnly(_advances);
        Offsets = _offsets is null ? null : Array.AsReadOnly(_offsets);
        _glyphTexts = Array.AsReadOnly(glyphTexts);
    }

    /// <summary>
    ///     Gets the glyph IDs in drawing order.
    /// </summary>
    public IReadOnlyList<int> GlyphIds { get; }

    /// <summary>
    ///     Gets the Unicode text the glyphs stand for, or <see langword="null"/> when they carry no text.
    /// </summary>
    public string? Text { get; }

    /// <summary>
    ///     Gets the UTF-16 index in <see cref="Text"/> where each glyph's cluster starts, or <see langword="null"/>
    ///     when none were given (one glyph per Unicode scalar value, or no text).
    /// </summary>
    public IReadOnlyList<int>? Clusters { get; }

    /// <summary>
    ///     Gets the advance of each glyph in glyph space units, or <see langword="null"/> when the glyphs advance by
    ///     the font's widths.
    /// </summary>
    public IReadOnlyList<double>? Advances { get; }

    /// <summary>
    ///     Gets the offset of each glyph in glyph space units, or <see langword="null"/> when no glyph is displaced.
    /// </summary>
    public IReadOnlyList<PdfGlyphOffset>? Offsets { get; }

    /// <summary>
    ///     Gets the number of glyphs.
    /// </summary>
    public int Count => GlyphIds.Count;

    /// <summary>
    ///     Gets the text each glyph carries for the ToUnicode map.
    /// </summary>
    /// <remarks>
    ///     The text of each cluster is on the first glyph of the cluster in run order; the other glyphs, and every
    ///     glyph of a run without text, have <see langword="null"/>.
    /// </remarks>
    /// <returns>One text or <see langword="null"/> per glyph, in run order.</returns>
    internal IReadOnlyList<string?> GetGlyphTexts() => _glyphTexts;

    /// <summary>
    ///     Lays the run out as <c>TJ</c> elements: the glyphs, with an adjustment before each glyph whose position
    ///     differs from where the previous glyph's width leaves the text position, split into segments wherever the
    ///     vertical offset changes.
    /// </summary>
    /// <remarks>
    ///     <para>
    ///         Readers advance the text position by each glyph's width in the font (its <c>/W</c> entry), but the run
    ///         may place a glyph elsewhere: <c>pen + offset.X</c>, where the pen moves by the glyph's advance. Before
    ///         a glyph, an adjustment of <c>actual − desired</c> moves the text position there (a <c>TJ</c> number is
    ///         subtracted from the position); after the last glyph, a final adjustment moves the position to the end
    ///         of the pen, so the text position ends where the run's advances put it. Differences of at most
    ///         1e-9 units write no adjustment.
    ///     </para>
    ///     <para>
    ///         Pure: the same widths always give the same layout.
    ///     </para>
    /// </remarks>
    /// <param name="fontWidths">The width of each glyph in the font, in glyph space units; one per glyph.</param>
    /// <returns>The segments in drawing order; empty for an empty run.</returns>
    /// <exception cref="ArgumentException">Thrown when the number of widths differs from <see cref="Count"/>.</exception>
    internal IReadOnlyList<GlyphRunSegment> Layout(ReadOnlySpan<double> fontWidths)
    {
        if (fontWidths.Length != Count)
        {
            throw new ArgumentException("There must be one font width per glyph.", nameof(fontWidths));
        }

        var segments = new List<GlyphRunSegment>();
        List<GlyphRunElement>? elements = null;
        var segmentY = 0.0;
        var pen = 0.0;
        var position = 0.0;
        for (var index = 0; index < fontWidths.Length; index++)
        {
            // Start a new segment for the first glyph and wherever the vertical offset changes
            var offset = _offsets?[index] ?? default;
            if (elements is null || Math.Abs(offset.Y - segmentY) > Tolerance)
            {
                elements = [];
                segmentY = offset.Y;
                segments.Add(new GlyphRunSegment(segmentY, elements));
            }

            // Move the text position from where the previous glyph left it to where this glyph belongs
            var desired = pen + offset.X;
            if (Math.Abs(desired - position) > Tolerance)
            {
                elements.Add(GlyphRunElement.Adjust(position - desired));
            }

            // Show the glyph: readers then advance by its font width, while the pen advances by the run's advance
            elements.Add(GlyphRunElement.Glyph(index));
            position = desired + fontWidths[index];
            pen += _advances?[index] ?? fontWidths[index];
        }

        // End the text position where the pen ends, so text shown next follows the run
        if (elements is not null && Math.Abs(pen - position) > Tolerance)
        {
            elements.Add(GlyphRunElement.Adjust(position - pen));
        }

        return segments;
    }

    /// <summary>
    ///     Copies an optional per-glyph list, checking that it has one entry per glyph.
    /// </summary>
    /// <typeparam name="T">The entry type.</typeparam>
    /// <param name="values">The list, or <see langword="null"/>.</param>
    /// <param name="count">The number of glyphs.</param>
    /// <param name="name">The parameter name, for the exception.</param>
    /// <returns>A copy of the list, or <see langword="null"/> when none was given.</returns>
    /// <exception cref="ArgumentException">Thrown when the list has a different length.</exception>
    private static T[]? CopyMatching<T>(IReadOnlyList<T>? values, int count, string name)
    {
        if (values is null)
        {
            return null;
        }

        return values.Count == count
            ? values.ToArray()
            : throw new ArgumentException($"There must be one entry per glyph ({count}), not {values.Count}.", name);
    }

    /// <summary>
    ///     Works out the text each glyph carries, checking the text and clusters.
    /// </summary>
    /// <param name="count">The number of glyphs.</param>
    /// <param name="text">The text, or <see langword="null"/>.</param>
    /// <param name="clusters">The cluster starts, already of the right length, or <see langword="null"/>.</param>
    /// <returns>The text of each glyph, or <see langword="null"/> entries.</returns>
    /// <exception cref="ArgumentException">
    ///     Thrown when the text and clusters do not fit together, the text has an unpaired surrogate, or a cluster
    ///     text is too long.
    /// </exception>
    private static string?[] CreateGlyphTexts(int count, string? text, int[]? clusters)
    {
        // Without text the glyphs carry none, and clusters would have nothing to point into
        var texts = new string?[count];
        if (text is null)
        {
            return clusters is null
                ? texts
                : throw new ArgumentException("Clusters need a text to point into.", nameof(clusters));
        }

        if (count == 0 && text.Length > 0)
        {
            throw new ArgumentException("A text needs at least one glyph to carry it.", nameof(text));
        }

        // An unpaired surrogate is not a character and would reach the ToUnicode map and the replacement text as
        // invalid UTF-16, which readers cannot decode
        var unpaired = FindUnpairedSurrogate(text);
        if (unpaired >= 0)
        {
            throw new ArgumentException($"The text has an unpaired surrogate at index {unpaired}.", nameof(text));
        }

        return clusters is null
            ? MapScalars(texts, text)
            : MapClusters(texts, text, clusters);
    }

    /// <summary>
    ///     Finds the first UTF-16 code unit of a text that is a surrogate without its partner.
    /// </summary>
    /// <param name="text">The text.</param>
    /// <returns>The index of the first unpaired surrogate, or -1 when every surrogate is paired.</returns>
    private static int FindUnpairedSurrogate(string text)
    {
        // A high surrogate must be followed by a low one; a low surrogate is consumed with its high surrogate
        var index = 0;
        while (index < text.Length)
        {
            if (char.IsHighSurrogate(text[index]) && index + 1 < text.Length && char.IsLowSurrogate(text[index + 1]))
            {
                index += 2;
            }
            else if (char.IsSurrogate(text[index]))
            {
                return index;
            }
            else
            {
                index++;
            }
        }

        return -1;
    }

    /// <summary>
    ///     Gives each glyph one Unicode scalar value of the text, in order (the 1:1 case).
    /// </summary>
    /// <param name="texts">The array to fill, one entry per glyph.</param>
    /// <param name="text">The text.</param>
    /// <returns><paramref name="texts"/>.</returns>
    /// <exception cref="ArgumentException">Thrown when the text has a different number of scalar values than glyphs.</exception>
    private static string?[] MapScalars(string?[] texts, string text)
    {
        // A surrogate pair is one scalar value (the text has no unpaired surrogates)
        var glyph = 0;
        var index = 0;
        while (index < text.Length)
        {
            var length = char.IsHighSurrogate(text[index]) && index + 1 < text.Length && char.IsLowSurrogate(text[index + 1]) ? 2 : 1;
            if (glyph < texts.Length)
            {
                texts[glyph] = text.Substring(index, length);
            }

            glyph++;
            index += length;
        }

        return glyph == texts.Length
            ? texts
            : throw new ArgumentException(
                $"Without clusters the text must have one Unicode scalar value per glyph ({texts.Length}), not {glyph}.",
                nameof(text));
    }

    /// <summary>
    ///     Gives the first glyph of each cluster the cluster's text, checking the clusters.
    /// </summary>
    /// <param name="texts">The array to fill, one entry per glyph.</param>
    /// <param name="text">The text.</param>
    /// <param name="clusters">The cluster start of each glyph.</param>
    /// <returns><paramref name="texts"/>.</returns>
    /// <exception cref="ArgumentException">Thrown when the clusters are invalid or a cluster text is too long.</exception>
    private static string?[] MapClusters(string?[] texts, string text, int[] clusters)
    {
        ValidateClusters(text, clusters);

        // The text of a cluster runs to the next greater cluster start; the first glyph of the cluster carries it
        var starts = clusters.Distinct().Order().ToArray();
        for (var glyph = 0; glyph < clusters.Length; glyph++)
        {
            if (glyph > 0 && clusters[glyph - 1] == clusters[glyph])
            {
                continue;
            }

            var next = Array.BinarySearch(starts, clusters[glyph]) + 1;
            var end = next < starts.Length ? starts[next] : text.Length;
            var length = end - clusters[glyph];
            if (length > MaxClusterTextLength)
            {
                throw new ArgumentException(
                    $"The text of the cluster at index {clusters[glyph]} is {length} UTF-16 code units long; at most {MaxClusterTextLength} are allowed.",
                    nameof(text));
            }

            texts[glyph] = text.Substring(clusters[glyph], length);
        }

        return texts;
    }

    /// <summary>
    ///     Checks that the clusters start inside the text, never inside a surrogate pair, run in one direction, and
    ///     cover the text from its start.
    /// </summary>
    /// <param name="text">The text.</param>
    /// <param name="clusters">The cluster start of each glyph.</param>
    /// <exception cref="ArgumentException">Thrown when the clusters are invalid.</exception>
    private static void ValidateClusters(string text, int[] clusters)
    {
        // Every cluster must start inside the text, never between the halves of a surrogate pair
        foreach (var start in clusters)
        {
            if (start < 0 || start >= text.Length)
            {
                throw new ArgumentException($"The cluster index {start} is outside the text of length {text.Length}.", nameof(clusters));
            }

            if (start > 0 && char.IsLowSurrogate(text[start]) && char.IsHighSurrogate(text[start - 1]))
            {
                throw new ArgumentException($"The cluster index {start} splits a surrogate pair.", nameof(clusters));
            }
        }

        // Clusters run forwards (left-to-right) or backwards (right-to-left in visual order), and cover the text from
        // its start, so every character belongs to a cluster
        var forwards = clusters.Zip(clusters.Skip(1)).All(pair => pair.First <= pair.Second);
        var backwards = clusters.Zip(clusters.Skip(1)).All(pair => pair.First >= pair.Second);
        if (!forwards && !backwards)
        {
            throw new ArgumentException("The clusters must be non-decreasing or non-increasing.", nameof(clusters));
        }

        if (clusters.Length > 0 && clusters.Min() != 0)
        {
            throw new ArgumentException("A cluster must start at index 0 of the text.", nameof(clusters));
        }
    }
}
