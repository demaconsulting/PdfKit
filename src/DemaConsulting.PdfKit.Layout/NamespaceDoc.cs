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
///         <b>How do I...?</b> Start from these members; each page has the details. Opening a file, its metadata,
///         outline, forms, annotations, and image export are in the Core package (<see cref="PdfDocument"/>); the example
///         below runs the whole pipeline.
///     </para>
///     <list type="bullet">
///         <item>
///             <description>
///                 Get the text of a page or document in reading order: <see cref="PdfLayoutAnalyzer.Analyze(PdfDocument, PdfLayoutOptions, CancellationToken)"/>,
///                 then <see cref="PdfLayoutPage.GetText(PdfBlockTextOptions)"/> or the blocks of <see cref="PdfLayoutPage.Items"/>
///                 (<see cref="PdfLayoutBlock.Text"/>); one page is <see cref="PdfLayoutAnalyzer.AnalyzePage(PdfDocument, int, PdfLayoutOptions, CancellationToken)"/>.
///             </description>
///         </item>
///         <item>
///             <description>
///                 Find headings: <see cref="PdfLayoutItem.HeadingLevel"/> and <see cref="PdfLayoutItem.HeadingSource"/> (the
///                 tagged structure's level, or on an untagged page the level inferred from the font statistics; see
///                 <see cref="PdfLayoutOptions.InferHeadings"/>), with <see cref="PdfLayoutItem.StructureType"/> on a tagged page.
///             </description>
///         </item>
///         <item>
///             <description>
///                 Separate running headers, footers, and page numbers: <see cref="PdfLayoutPage.Decorations"/>.
///             </description>
///         </item>
///         <item>
///             <description>
///                 Get tables and lists: <see cref="PdfLayoutPage.Regions"/> (<see cref="PdfLayoutTable"/> with rows and cells,
///                 <see cref="PdfLayoutList"/> with items), <see cref="PdfLayoutPage.GetRegionOf(PdfLayoutItem)"/> to place an
///                 item, and <see cref="PdfLayoutOptions.RegionDetection"/> to include untagged pages
///                 (<c>TaggedThenGeometric</c> keeps the tagged regions too; <c>Geometric</c> drops them). The example of
///                 <see cref="PdfLayoutRegion"/> writes a tagged table and list and reads them back; when
///                 <c>Regions</c> is empty, its troubleshooting list says what a tagged region needs, and
///                 <see cref="PdfGeometricRegionOptions"/> what an untagged list or table must look like.
///             </description>
///         </item>
///         <item>
///             <description>
///                 Get figures and their captions: <see cref="PdfLayoutPage.Figures"/>, <see cref="PdfLayoutFigure.CaptionText"/>,
///                 <see cref="PdfLayoutFigure.AlternateDescription"/>, and <see cref="PdfLayoutFigure.Image"/> (export it with
///                 <see cref="PdfPageImage.TryExportFile"/>).
///             </description>
///         </item>
///         <item>
///             <description>
///                 Leave out hidden text, or normalize Unicode and ligatures: <see cref="PdfLayoutOptions.Text"/>
///                 (<see cref="PdfTextExtractionOptions.HiddenText"/>, <see cref="PdfTextExtractionOptions.UnicodeNormalization"/>),
///                 <see cref="PdfBlockTextOptions"/> for hyphenation, line breaks, visible-only text
///                 (<see cref="PdfBlockTextOptions.ExcludeHiddenText"/>), and the text of unmapped glyphs, and the counts in
///                 <see cref="PdfLayoutPage.Statistics"/> (<see cref="PdfTextStatistics"/>).
///             </description>
///         </item>
///         <item>
///             <description>
///                 Get the text under a link, a highlight, or a region: <see cref="PdfLayoutPage.GetTextIn(PdfDisplayRectangle, PdfOverlapRule)"/>,
///                 <see cref="PdfLayoutPage.GetWordsIn(PdfDisplayRectangle, PdfOverlapRule)"/>, and
///                 <see cref="PdfLayoutAnnotationExtensions.GetLinkText(PdfLinkAnnotation, PdfLayoutPage, PdfOverlapRule)"/>.
///             </description>
///         </item>
///         <item>
///             <description>
///                 Lay out letters you extracted yourself: <see cref="PdfLayoutAnalyzer.AnalyzeLetters(PdfPage, IReadOnlyList{PdfLetter}, IReadOnlyList{PdfPageImage}, PdfLayoutOptions, CancellationToken)"/>.
///             </description>
///         </item>
///         <item>
///             <description>
///                 Tell whether a page is a scan, was cut short, or had problems: <see cref="PdfLayoutPage.IsLikelyScanned"/>,
///                 <see cref="PdfLayoutPage.IsTruncated"/>, <see cref="PdfLayoutPage.Issues"/>, and
///                 <see cref="PdfLayoutDocument.Issues"/>; stop a long analysis with the <see cref="CancellationToken"/> of the
///                 analysis methods (it throws <see cref="OperationCanceledException"/> and returns no partial result).
///             </description>
///         </item>
///     </list>
///     <para>
///         Each page and the document report what was wrong or left out in <c>Issues</c>
///         (<see cref="PdfLayoutPage.Issues"/>, <see cref="PdfLayoutDocument.Issues"/>) and count the glyphs without
///         readable text in <c>Statistics</c> (<see cref="PdfLayoutPage.Statistics"/>,
///         <see cref="PdfLayoutDocument.Statistics"/>), and the analysis methods take a <see cref="CancellationToken"/>.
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
///             var label = block.HeadingLevel is { } level ? $"Heading {level} ({block.HeadingSource})" : "Text";
///             Console.WriteLine($"  {label}: {block.Text}");
///         }
///     }
///     </code>
/// </example>
/// <example>
///     Run the whole extraction pipeline of a document reader: analyze the layout with cancellation, write the body in
///     reading order with headings, tables, lists, and figures (exporting images or saying why not), and report the
///     decorations and the problems found:
///     <code language="csharp">
///     using DemaConsulting.PdfKit;
///     using DemaConsulting.PdfKit.Layout;
///
///     using var cancellation = new CancellationTokenSource(TimeSpan.FromSeconds(30));
///     using var document = PdfDocument.Open("report.pdf"); // Open(path, password) for an encrypted file
///
///     // Tagged pages follow their structure and the others the geometry; the text options decide what the text holds
///     var options = new PdfLayoutOptions
///     {
///         Text = new PdfTextExtractionOptions
///         {
///             HiddenText = PdfHiddenTextHandling.Exclude,
///             UnicodeNormalization = PdfUnicodeNormalization.NFKC,
///         },
///         RegionDetection = PdfLayoutRegionDetection.TaggedThenGeometric, // also find tables and lists on untagged pages
///     };
///
///     PdfLayoutDocument layout;
///     try
///     {
///         layout = PdfLayoutAnalyzer.Analyze(document, options, cancellation.Token);
///     }
///     catch (OperationCanceledException)
///     {
///         Console.WriteLine("Cancelled: no partial result is returned");
///         return;
///     }
///
///     foreach (var page in layout.Pages)
///     {
///         Console.WriteLine($"--- page {page.PageIndex + 1} ({page.Source}), {page.Statistics.HiddenGlyphCount} hidden glyphs left out");
///
///         // The body in reading order; a table or list is written once, where its first item is read
///         var written = new HashSet&lt;PdfLayoutRegion&gt;();
///         foreach (var item in page.Items)
///         {
///             if (page.GetRegionOf(item) is { } region)
///             {
///                 if (written.Add(region))
///                 {
///                     Write(region);
///                 }
///             }
///             else if (item is PdfLayoutBlock block)
///             {
///                 Console.WriteLine(item.HeadingLevel is { } level ? $"{new string('#', level)} {block.Text}" : block.Text);
///             }
///             else if (item is PdfLayoutFigure figure)
///             {
///                 // The caption is found from the tags or from its position and style; its blocks also stay in the items
///                 Console.WriteLine($"[figure] {figure.CaptionText ?? figure.AlternateDescription ?? "(no caption)"}");
///                 if (figure.Image is { } image)
///                 {
///                     // A JPEG, PNG, or TIFF is written as it is, without decoding; otherwise the reason is a stable export.* code
///                     if (image.TryExportFile(out var file, out var reason))
///                     {
///                         File.WriteAllBytes($"page{page.PageIndex + 1}-{item.ReadingIndex}{file.Extension}", file.Data.ToArray());
///                     }
///                     else
///                     {
///                         Console.WriteLine($"  not exported: {reason}");
///                     }
///                 }
///             }
///         }
///
///         // Running headers, footers, and page numbers are apart from the body
///         foreach (var decoration in page.Decorations)
///         {
///             Console.WriteLine($"({decoration.Kind}) {decoration.Text}");
///         }
///     }
///
///     foreach (var issue in layout.Issues.Where(issue =&gt; issue.Severity &gt;= PdfIssueSeverity.Warning))
///     {
///         Console.WriteLine($"{issue.Code} on page {issue.PageIndex + 1}: {issue.Message}");
///     }
///
///     static void Write(PdfLayoutRegion region)
///     {
///         switch (region)
///         {
///             case PdfLayoutTable table:
///                 Console.WriteLine($"[table] {table.CaptionText}");
///                 foreach (var row in table.Rows)
///                 {
///                     Console.WriteLine("| " + string.Join(" | ", row.Cells.Select(cell =&gt; cell.Text.Replace('\n', ' '))) + " |");
///                 }
///
///                 break;
///             case PdfLayoutList list:
///                 foreach (var item in list.ListItems)
///                 {
///                     Console.WriteLine($"{item.LabelText ?? "-"} {item.BodyText}");
///                 }
///
///                 break;
///         }
///     }
///     </code>
/// </example>
internal static class NamespaceDoc
{
}
