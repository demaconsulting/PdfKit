using DemaConsulting.PdfKit.Interpretation;
using DemaConsulting.PdfKit.Objects;

namespace DemaConsulting.PdfKit;

/// <summary>
///     The decoded fonts that <see cref="PdfContentInterpreter"/> instances share, so that a run started from inside a
///     device callback does not load the fonts of the run it was started from again.
/// </summary>
/// <remarks>
///     <para>
///         Content often needs a fresh run while another is in progress: the cell of a tiling pattern, the group of a
///         soft mask, an annotation appearance, or a nested form. An interpreter runs one content at a time, so the
///         device creates a second interpreter inside its callback; without a cache that interpreter decodes every
///         font again (a large embedded TrueType font costs about a megabyte of work and memory each time). Pass one
///         <see cref="PdfInterpreterCache"/> to all of them with
///         <see cref="PdfContentInterpreter(PdfContentDevice, PdfInterpreterOptions, PdfInterpreterCache)"/> and they
///         share the decoded fonts and the font streams the fonts read.
///     </para>
///     <para>
///         <b>Thread safety.</b> The cache is not thread-safe. It supports interpreters that run one inside another on
///         the same thread (the intended use) or one after another, but never at the same time on different threads:
///         use one cache per thread. Only the decoded fonts and font streams are shared; each interpreter keeps its own
///         options and its own per-run budgets, so a nested run cannot change the limits of the run it was started
///         from.
///     </para>
///     <para>
///         <b>Font limits and nested runs.</b> A font that a run could not load with its stream because of the run's
///         font budget is kept in the cache without the stream, so that the run does not try again. When any run
///         begins, including a nested one, those fonts are dropped from the cache (the internal
///         <c>RemoveLimitedFonts</c>) and load again with the budget of the run that begins. A nested run's start can
///         therefore evict fonts the outer run loaded without a stream, and the outer run reloads them, with the
///         nested run's budget, the next time it needs them.
///     </para>
///     <para>
///         <b>Lifetime.</b> Fonts are keyed by the document they belong to, so one cache can serve several documents,
///         but it keeps the fonts it decoded alive and its entries belong to documents that must not be disposed while
///         the cache is used: create a cache for the work on a document and drop it afterwards.
///     </para>
/// </remarks>
/// <example>
///     A device that evaluates the soft mask of a painted path with a second interpreter that shares the cache of the
///     interpreter that runs the page:
///     <code language="csharp">
///     using DemaConsulting.PdfKit;
///
///     using var document = PdfDocument.Open("masked.pdf");
///     var cache = new PdfInterpreterCache();
///     var renderer = new MaskingDevice(document, cache);
///     new PdfContentInterpreter(renderer, null, cache).Run(document.Pages[0]);
///
///     sealed class MaskingDevice(PdfDocument document, PdfInterpreterCache cache) : PdfContentDevice
///     {
///         public override void PaintPath(in PdfPathEvent e)
///         {
///             if (e.State.SoftMaskInfo is { Group: { } group } mask)
///             {
///                 // The mask group is a fresh run; its fonts come from the cache when the page already loaded them
///                 var maskDevice = new MaskGroupDevice();
///                 new PdfContentInterpreter(maskDevice, null, cache).RunForm(group, document, mask.Transform);
///             }
///         }
///     }
///
///     sealed class MaskGroupDevice : PdfContentDevice
///     {
///     }
///     </code>
/// </example>
public sealed class PdfInterpreterCache
{
    /// <summary>
    ///     The decoded fonts of indirect font dictionaries, keyed by their document and object identifier.
    /// </summary>
    internal Dictionary<(IPdfObjectResolver Resolver, PdfObjectId Id), PdfDocumentFont> FontsById { get; } = [];

    /// <summary>
    ///     The decoded fonts of direct font dictionaries, keyed by the dictionary instance.
    /// </summary>
    internal Dictionary<PdfDictionary, PdfDocumentFont> FontsByDictionary { get; } = new(ReferenceEqualityComparer.Instance);

    /// <summary>
    ///     The font streams read by the fonts, so a stream several fonts share is decoded once; the budget of the
    ///     loading interpreter's run is set while it loads a font.
    /// </summary>
    internal PdfDocumentFont.StreamCache FontStreams { get; } = new(null);

    /// <summary>
    ///     The indirect fonts loaded without a stream a run's font limit refused.
    /// </summary>
    internal List<(IPdfObjectResolver Resolver, PdfObjectId Id)> LimitedFontsById { get; } = [];

    /// <summary>
    ///     The direct fonts loaded without a stream a run's font limit refused.
    /// </summary>
    internal List<PdfDictionary> LimitedFontsByDictionary { get; } = [];

    /// <summary>
    ///     Removes the fonts that were loaded without a stream a run's font limit refused, so that they load again with
    ///     the limit of the run that begins.
    /// </summary>
    internal void RemoveLimitedFonts()
    {
        foreach (var key in LimitedFontsById)
        {
            FontsById.Remove(key);
        }

        foreach (var dictionary in LimitedFontsByDictionary)
        {
            FontsByDictionary.Remove(dictionary);
        }

        LimitedFontsById.Clear();
        LimitedFontsByDictionary.Clear();
    }
}
