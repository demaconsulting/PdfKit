namespace DemaConsulting.PdfKit.Layout;

/// <summary>
///     Where the heading level of a layout item comes from: the tagged structure, the font statistics of an untagged
///     page, or nowhere. Read it from <see cref="PdfLayoutItem.HeadingSource"/>.
/// </summary>
/// <remarks>
///     A consumer that writes headings can trust <see cref="Structure"/> (what the producer declared) and treat
///     <see cref="FontStatistics"/> as a heuristic reading of the page (see <see cref="PdfLayoutOptions.InferHeadings"/>
///     for exactly when a block gets a level). The structure always wins: an item of a tagged page never gets an
///     inferred level, and the source is <see cref="None"/> exactly when <see cref="PdfLayoutItem.HeadingLevel"/> is
///     null.
/// </remarks>
/// <example>
///     Write the headings of an untagged page as Markdown, saying where each level comes from, and switch the
///     inference off to keep only the levels of the tagged structure:
///     <code language="csharp">
///     using DemaConsulting.PdfKit;
///     using DemaConsulting.PdfKit.Layout;
///
///     // A page with no tags: a 24 point title, a 16 point heading, a bold heading of the body size, and body text
///     using var document = PdfDocument.Create();
///     var page = document.AddPage(PdfPageSize.Letter);
///     page.BeginContent()
///         .BeginText().SetFont(PdfStandardFont.HelveticaBold, 24).MoveText(72, 700).ShowText("Annual Report").EndText()
///         .BeginText().SetFont(PdfStandardFont.Helvetica, 11).MoveText(72, 660).ShowText("Sales grew in every region this year.").EndText()
///         .BeginText().SetFont(PdfStandardFont.Helvetica, 16).MoveText(72, 600).ShowText("Background").EndText()
///         .BeginText().SetFont(PdfStandardFont.Helvetica, 11).MoveText(72, 570).ShowText("The market was stable.").EndText()
///         .BeginText().SetFont(PdfStandardFont.HelveticaBold, 11).MoveText(72, 520).ShowText("Scope of the Study").EndText()
///         .BeginText().SetFont(PdfStandardFont.Helvetica, 11).MoveText(72, 498).ShowText("Five regions were compared.").EndText()
///         .Finish();
///
///     // The levels are ranked by size across the analyzed pages: 1 for the title, 2 for 16 point, 3 for the bold line
///     var layout = PdfLayoutAnalyzer.Analyze(document);
///     foreach (var block in layout.Pages[0].Blocks)
///     {
///         if (block.HeadingLevel is { } level)
///         {
///             Console.WriteLine($"{new string('#', level)} {block.Text} ({block.HeadingSource})");
///         }
///         else
///         {
///             Console.WriteLine(block.Text);
///         }
///     }
///
///     // Without the inference, only the levels of a tagged structure remain: none on this page
///     var tagsOnly = PdfLayoutAnalyzer.Analyze(document, new PdfLayoutOptions { InferHeadings = false });
///     Console.WriteLine(tagsOnly.Pages[0].Blocks.Count(block => block.HeadingLevel is not null)); // 0
///     </code>
/// </example>
public enum PdfLayoutHeadingSource
{
    /// <summary>
    ///     The item has no heading level: it is not a heading, or the page is tagged and the element is not a numbered
    ///     heading, or the heading inference is off or found no evidence.
    /// </summary>
    None,

    /// <summary>
    ///     The level comes from a numbered heading element of the tagged structure (<c>H1</c> to <c>H6</c>, or a role
    ///     mapped to one).
    /// </summary>
    Structure,

    /// <summary>
    ///     The level was inferred from the font size and weight of the block against the body text of the analyzed
    ///     pages, on a page laid out by geometry (see <see cref="PdfLayoutOptions.InferHeadings"/>).
    /// </summary>
    FontStatistics,
}
