using System.Globalization;
using System.Text;

namespace DemaConsulting.PdfKit.Layout.Tests.TestSupport;

/// <summary>
///     Builds one-page documents whose visible text is a few short lines of body size and whose hidden text is many
///     lines of tiny white filler, the page that pulled the inferred body size down before the body size counted
///     visible letters only.
/// </summary>
/// <remarks>
///     <para>
///         The visible lines are 12 point Helvetica, far apart so each is a block of its own, none ends in a period, and
///         none is in the page margin, so each would be a heading if the body size were small enough. The filler is 4
///         point white text on the unpainted white page (hidden as the same color as the background) in lines of
///         about fifty letters, many more letters than the visible lines have. Stateless; each call builds a new
///         document.
///     </para>
/// </remarks>
internal static class HiddenFillerPage
{
    /// <summary>
    ///     The font size of the visible lines, in points.
    /// </summary>
    public const double VisibleSize = 12.0;

    /// <summary>
    ///     The font size of the hidden filler, in points.
    /// </summary>
    public const double HiddenSize = 4.0;

    /// <summary>
    ///     The number of filler lines.
    /// </summary>
    public const int FillerLines = 40;

    /// <summary>
    ///     The text of the visible lines, top to bottom.
    /// </summary>
    public static IReadOnlyList<string> VisibleLines { get; } =
        ["Overview of results", "Method and data", "Discussion", "Conclusions"];

    /// <summary>
    ///     The name of the graphics state that sets the soft mask of the soft-masked filler.
    /// </summary>
    private const string SoftMaskState = "/SM";

    /// <summary>
    ///     Builds and opens the page.
    /// </summary>
    /// <param name="visible">Whether the page has the visible lines.</param>
    /// <param name="hidden">Whether the page has the hidden filler.</param>
    /// <returns>The opened document; the caller disposes it.</returns>
    public static PdfDocument Open(bool visible = true, bool hidden = true) =>
        RawPdfFile.OpenText(Content(visible, hidden));

    /// <summary>
    ///     Builds and opens the page with soft-masked filler: black 4 point lines under a soft mask, whose visibility is
    ///     undetermined (neither visible for sure nor hidden).
    /// </summary>
    /// <param name="visible">Whether the page has the visible lines.</param>
    /// <returns>The opened document; the caller disposes it.</returns>
    public static PdfDocument OpenSoftMasked(bool visible = true) => OpenWithSoftMask(Content(visible, hidden: false) + SoftMaskedContent());

    /// <summary>
    ///     Builds and opens a page from content that may use the soft mask state <c>/SM</c> (a luminosity soft mask).
    /// </summary>
    /// <param name="content">The content stream text.</param>
    /// <returns>The opened document; the caller disposes it.</returns>
    public static PdfDocument OpenWithSoftMask(string content)
    {
        const string Mask = "1 g 0 0 612 792 re f";
        return RawPdfFile.Open(
            content,
            $"/Font << /F1 5 0 R >> /ExtGState << {SoftMaskState} << /SMask << /S /Luminosity /G 6 0 R >> >> >>",
            new Dictionary<int, string>
            {
                [5] = RawPdfFile.Helvetica,
                [6] = $"<< /Type /XObject /Subtype /Form /BBox [0 0 612 792] /Group << /S /Transparency /CS /DeviceGray >> /Length {Mask.Length} >>\nstream\n{Mask}\nendstream",
            });
    }

    /// <summary>
    ///     Builds the content of the soft-masked filler: the same lines as the hidden filler, in black under a soft mask.
    /// </summary>
    /// <returns>The content stream text.</returns>
    public static string SoftMaskedContent()
    {
        var content = new StringBuilder($"q {SoftMaskState} gs 0 g ");
        for (var index = 0; index < FillerLines; index++)
        {
            content.Append(CultureInfo.InvariantCulture, $"BT /F1 {HiddenSize} Tf 72 {400 - (6 * index)} Td (masked filler text number {index} that a renderer may or may not show) Tj ET ");
        }

        return content.Append('Q').ToString();
    }

    /// <summary>
    ///     Builds the content stream of the page.
    /// </summary>
    /// <param name="visible">Whether to draw the visible lines.</param>
    /// <param name="hidden">Whether to draw the hidden filler.</param>
    /// <returns>The content stream text.</returns>
    public static string Content(bool visible, bool hidden)
    {
        var content = new StringBuilder();
        if (visible)
        {
            for (var index = 0; index < VisibleLines.Count; index++)
            {
                content.Append(CultureInfo.InvariantCulture, $"0 g BT /F1 {VisibleSize} Tf 72 {700 - (60 * index)} Td ({VisibleLines[index]}) Tj ET ");
            }
        }

        // Filler lines in white, from the lower half of the page down
        if (hidden)
        {
            for (var index = 0; index < FillerLines; index++)
            {
                content.Append(CultureInfo.InvariantCulture, $"1 g BT /F1 {HiddenSize} Tf 72 {400 - (6 * index)} Td (hidden filler text number {index} that a reader cannot see on the page) Tj ET ");
            }
        }

        return content.ToString();
    }
}
