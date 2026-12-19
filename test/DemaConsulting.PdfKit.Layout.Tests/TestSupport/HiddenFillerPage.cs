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
    ///     Builds and opens the page.
    /// </summary>
    /// <param name="visible">Whether the page has the visible lines.</param>
    /// <param name="hidden">Whether the page has the hidden filler.</param>
    /// <returns>The opened document; the caller disposes it.</returns>
    public static PdfDocument Open(bool visible = true, bool hidden = true) =>
        RawPdfFile.OpenText(Content(visible, hidden));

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
