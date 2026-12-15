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
///         <b>Body and decorations.</b> A page's content is split in two that never overlap:
///         <see cref="PdfLayoutPage.Items"/> (with <see cref="PdfLayoutPage.Blocks"/> and
///         <see cref="PdfLayoutPage.Figures"/>, which are the same items filtered by kind) is the body, in reading
///         order, and <see cref="PdfLayoutPage.Decorations"/> holds the running headers, footers, page numbers, margin
///         texts, and artifacts taken out of the body. For the body only, use <c>Items</c> or
///         <see cref="PdfLayoutPage.GetText"/> and ignore the decorations; for everything in page order, merge the
///         two by their <see cref="PdfLayoutItem.DisplayBounds"/>, which share one space (points, origin at the
///         top-left corner of the page as shown, y down). Artifacts are decorations unless
///         <see cref="PdfLayoutOptions.HonorArtifacts"/> is turned off; unmarked headers and footers are found by
///         comparing neighboring pages, which <see cref="PdfLayoutAnalyzer.Analyze(PdfDocument, PdfLayoutOptions, CancellationToken)"/> does by default over three or
///         more pages (see <see cref="PdfLayoutOptions.HeadersFooters"/>).
///     </para>
///     <para>
///         The reading order is geometric: it depends on where the content is on the page, not on the order the
///         producer drew it, and the content order only breaks ties. Tags come first, though: with
///         <see cref="PdfLayoutMode.Automatic"/> (the default), a page whose tagged structure is usable (see
///         <see cref="PdfLogicalReadingOptions"/>) is laid out from its structure, so the items follow the logical
///         order the producer declared and carry their structure type and heading level. Every other page, and every
///         page when you choose <see cref="PdfLayoutMode.Geometry"/>, is laid out by geometry.
///         <see cref="PdfLayoutPage.Source"/> (a <see cref="PdfLayoutSource"/>) tells which path laid out a page; a
///         page laid out from its tags reports only marked artifacts as decorations, because only geometric pages are
///         compared across pages.
///     </para>
///     <para>
///         Start with <see cref="PdfLayoutAnalyzer.Analyze(PdfDocument, PdfLayoutOptions, CancellationToken)"/> for a whole document, which also finds headers and footers
///         by comparing neighboring pages, or <see cref="PdfLayoutAnalyzer.AnalyzePage(PdfDocument, int, PdfLayoutOptions, CancellationToken)"/> for one page. Behavior is
///         tuned with <see cref="PdfLayoutOptions"/> and the options of each stage (<see cref="PdfWordOptions"/>,
///         <see cref="PdfLineOptions"/>, <see cref="PdfBlockOptions"/>, <see cref="PdfFigureOptions"/>,
///         <see cref="PdfHeaderFooterOptions"/>, and <see cref="PdfReadingOrderOptions"/>). The results are immutable.
///     </para>
///     <para>
///         Tables and lists are reported as <see cref="PdfLayoutPage.Regions"/>: the ones the tagged structure declares
///         and, when <see cref="PdfLayoutOptions.RegionDetection"/> asks for it, the ones detected from the geometry of
///         untagged pages (ruled tables, tables set in aligned columns, and bullet or numbered lists), which are
///         heuristic and report a <see cref="PdfLayoutRegion.Confidence"/>.
///     </para>
///     <para>
///         Each page and the document report what was wrong or left out in <c>Issues</c> and
///         <c>UnmappedGlyphCount</c> (<see cref="PdfLayoutPage.Issues"/>, <see cref="PdfLayoutDocument.Issues"/>), and
///         the analysis methods have overloads that take a <see cref="CancellationToken"/>.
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
