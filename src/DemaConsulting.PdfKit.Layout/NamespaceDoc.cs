namespace DemaConsulting.PdfKit.Layout;

/// <summary>
///     The <see cref="DemaConsulting.PdfKit.Layout"/> namespace turns the letters of a PDF page into what a reader
///     sees. <see cref="PdfLayoutAnalyzer"/> groups letters into <see cref="PdfLayoutWord"/> words,
///     <see cref="PdfLayoutLine"/> lines, and <see cref="PdfLayoutBlock"/> blocks, finds <see cref="PdfLayoutColumn"/>
///     columns, <see cref="PdfLayoutFigure"/> figures, and running headers, footers, and page numbers
///     (<see cref="PdfLayoutDecoration"/>), and orders the blocks and figures of each <see cref="PdfLayoutPage"/> in
///     one reading order (<see cref="PdfLayoutPage.Items"/>).
/// </summary>
/// <remarks>
///     <para>
///         The reading order is geometric: it depends on where the content is on the page, not on the order the
///         producer drew it, and the content order only breaks ties. Tags come first, though: with
///         <see cref="PdfLayoutMode.Automatic"/> (the default), a page whose tagged structure is usable (see
///         <see cref="PdfLogicalReadingOptions"/>) is laid out from its structure, so the items follow the logical
///         order the producer declared and carry their structure type and heading level. Every other page, and every
///         page when you choose <see cref="PdfLayoutMode.Geometry"/>, is laid out by geometry.
///         <see cref="PdfLayoutPage.Source"/> (a <see cref="PdfLayoutSource"/>) tells which path laid out a page.
///     </para>
///     <para>
///         Start with <see cref="PdfLayoutAnalyzer.Analyze"/> for a whole document, which also finds headers and footers
///         by comparing neighboring pages, or <see cref="PdfLayoutAnalyzer.AnalyzePage"/> for one page. Behavior is
///         tuned with <see cref="PdfLayoutOptions"/> and the options of each stage (<see cref="PdfWordOptions"/>,
///         <see cref="PdfLineOptions"/>, <see cref="PdfBlockOptions"/>, <see cref="PdfFigureOptions"/>,
///         <see cref="PdfHeaderFooterOptions"/>, and <see cref="PdfReadingOrderOptions"/>). The results are immutable.
///     </para>
///     <para>
///         The letters, images, and tagged structure come from the Core package: see the
///         <see cref="DemaConsulting.PdfKit"/> namespace for <see cref="PdfDocument"/>, <see cref="PdfLetter"/>, and
///         <see cref="PdfPageImage"/>. This namespace does not render pages, decode pixels, or recognize characters; it
///         only reads the positions of the text and images the file already contains.
///     </para>
/// </remarks>
/// <example>
///     Analyze a document and print each page in reading order, with the headings the tags or the font sizes reveal:
///     <code language="csharp">
///     using DemaConsulting.PdfKit;
///     using DemaConsulting.PdfKit.Layout;
///
///     using var document = PdfDocument.Create();
///     var page = document.AddPage(PdfPageSize.Letter);
///     page.BeginContent()
///         .BeginText().SetFont(PdfStandardFont.HelveticaBold, 20).MoveText(72, 700).ShowText("Results").EndText()
///         .BeginText().SetFont(PdfStandardFont.Helvetica, 11).MoveText(72, 670).ShowText("Sales grew.").EndText()
///         .Finish();
///
///     var layout = PdfLayoutAnalyzer.Analyze(document);
///     foreach (var layoutPage in layout.Pages)
///     {
///         Console.WriteLine($"Page {layoutPage.PageIndex + 1}: {layoutPage.Source}, {layoutPage.Blocks.Count} blocks");
///         foreach (var block in layoutPage.Items.OfType&lt;PdfLayoutBlock&gt;())
///         {
///             var isHeading = block.Font.FontSize > layoutPage.BodyFontSize;
///             Console.WriteLine($"  {(isHeading ? "Heading" : "Text")}: {block.Text}");
///         }
///     }
///     </code>
/// </example>
internal static class NamespaceDoc
{
}
