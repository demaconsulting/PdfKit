namespace DemaConsulting.PdfKit;

/// <summary>
///     The <see cref="DemaConsulting.PdfKit"/> namespace is the main API of the Core package: it opens, creates,
///     edits, extracts content from, and saves PDF documents. <see cref="PdfDocument"/> is the entry point; it
///     gives the <see cref="PdfPage"/> list, the <see cref="PdfDocumentInfo"/>, the revisions, and the object model of
///     the file, and it saves a complete new file or an incremental update (<see cref="PdfSaveOptions"/>).
/// </summary>
/// <remarks>
///     <para>
///         The types fall into these groups:
///     </para>
///     <list type="bullet">
///         <item>
///             <description>
///                 <b>Writing content</b>: <see cref="PdfContentBuilder"/> (returned by
///                 <see cref="PdfPage.BeginContent"/>) draws checked shapes, text, and images with
///                 <see cref="PdfColor"/>, <see cref="PdfMatrix"/>, <see cref="PdfStandardFont"/>,
///                 <see cref="PdfEmbeddedFont"/>, <see cref="PdfGlyphRun"/>, <see cref="PdfImage"/>, and
///                 <see cref="PdfFormXObject"/>.
///             </description>
///         </item>
///         <item>
///             <description>
///                 <b>Reading and editing content</b>: <see cref="PdfContentParser"/> parses content into
///                 <see cref="PdfContentOperation"/> lists, and <see cref="PdfContentInterpreter"/> runs content
///                 and reports what it draws to a <see cref="PdfContentDevice"/> that you write.
///             </description>
///         </item>
///         <item>
///             <description>
///                 <b>Extraction</b>: <see cref="PdfTextExtractor"/> returns the positioned
///                 <see cref="PdfLetter"/> items of a page (<see cref="PdfPageText"/>), and
///                 <see cref="PdfImageExtractor"/> lists the images a page draws (<see cref="PdfPageImage"/>).
///                 What extraction skipped, tolerated, or cut short is reported as <see cref="PdfExtractionIssue"/>
///                 items (<see cref="PdfPageText.Issues"/>), with the number of glyphs without Unicode text
///                 (<see cref="PdfPageText.UnmappedGlyphCount"/>), and extraction honors a
///                 <see cref="System.Threading.CancellationToken"/>. Text a reader does not see (invisible text,
///                 text in layers that are off, clipped or off-page text) is flagged on each letter
///                 (<see cref="PdfLetter.HiddenReasons"/>), counted (<see cref="PdfPageText.HiddenGlyphCount"/>), and
///                 kept, marked, or excluded as <see cref="PdfTextExtractionOptions.HiddenText"/> chooses. The text of
///                 annotations (filled-in form fields, free text notes, stamps) is drawn by their appearance streams and
///                 is extracted only on request (<see cref="PdfTextExtractionOptions.AnnotationAppearances"/>), with
///                 its letters tagged by <see cref="PdfLetter.SourceAnnotation"/> and listed in
///                 <see cref="PdfPageText.AnnotationTexts"/>.
///             </description>
///         </item>
///         <item>
///             <description>
///                 <b>PDF functions</b>: <see cref="PdfFunction.Load"/> reads a function object (sampled,
///                 exponential interpolation, stitching, or PostScript calculator; <see cref="PdfFunction.LoadAll"/>
///                 also a shading's array of functions) into a typed function that
///                 <see cref="PdfFunction.Evaluate"/> computes with the domain and range clipping of the standard.
///                 <see cref="PdfSeparationColorSpace.TintTransformFunction"/> gives the tint transform of a separation
///                 or DeviceN color space, and <see cref="PdfColorSpaceInfo.TryToAlternate"/> maps a sample to its
///                 alternate space (component values only; no pixels are decoded and no colors are managed).
///             </description>
///         </item>
///         <item>
///             <description>
///                 <b>Optional content</b>: <see cref="PdfDocument.OptionalContent"/> gives the layers of a document
///                 (<see cref="PdfOptionalContent"/>) and evaluates whether content in a layer is visible in a
///                 <see cref="PdfOptionalContentContext"/>; the interpreter flags (and can skip) hidden content, and
///                 tracks the clip in <see cref="PdfGraphicsState.ClipBounds"/>.
///             </description>
///         </item>
///         <item>
///             <description>
///                 <b>Forms</b>: <see cref="PdfDocument.Form"/> gives the interactive form of a document
///                 (<see cref="PdfForm"/>): its <see cref="PdfFormField"/> tree with the inherited types, flags, and
///                 values, the export values of check boxes and radio buttons, the selections of lists, and the
///                 <see cref="PdfFormWidget"/> that shows each field on a page.
///             </description>
///         </item>
///         <item>
///             <description>
///                 <b>Embedded files</b>: <see cref="PdfDocument.EmbeddedFiles"/> lists the files a document embeds
///                 (<see cref="PdfEmbeddedFiles"/>): the attachments of the name tree, file attachment annotations,
///                 and associated files, each a <see cref="PdfEmbeddedFile"/> with its name, description, media type,
///                 dates, and relationship, whose data is decoded on request within size limits, and the
///                 <see cref="PdfPortfolio"/> description of a PDF portfolio.
///             </description>
///         </item>
///         <item>
///             <description>
///                 <b>Document metadata</b>: <see cref="PdfDocument.GetPageLabel(int)"/> and
///                 <see cref="PdfDocument.PageLabels"/> (<see cref="PdfPageLabels"/>) give the page labels a viewer
///                 shows, <see cref="PdfDocument.Outline"/> (<see cref="PdfOutline"/>) the outline (bookmarks) as a tree of
///                 <see cref="PdfOutlineItem"/> objects with titles, levels, and destinations,
///                 <see cref="PdfDocument.Language"/> the catalog language, and
///                 <see cref="PdfDocument.GetXmpInfo"/> the typed <see cref="PdfXmpInfo"/> of the XMP metadata: Dublin
///                 Core, XMP Basic, and PDF properties with the PDF/A (<see cref="PdfAIdentification"/>) and PDF/UA
///                 identification. <see cref="PdfPageImage.DecodeArray"/>, <see cref="PdfPageImage.ComponentCount"/>,
///                 and <see cref="PdfPageImage.Intent"/> give the typed image parameters.
///             </description>
///         </item>
///         <item>
///             <description>
///                 <b>Annotations and links</b>: <see cref="PdfAnnotation"/> and its subtypes (such as
///                 <see cref="PdfLinkAnnotation"/>, <see cref="PdfTextAnnotation"/>, and <see cref="PdfFreeTextAnnotation"/>;
///                 <see cref="PdfAnnotation.GetReviewState"/> resolves a reviewer's decision), with <see cref="PdfAction"/> and
///                 <see cref="PdfDestination"/>. <see cref="PdfAnnotation.GetAppearance(PdfAppearanceKind)"/> selects
///                 the appearance stream an annotation shows (<see cref="PdfAppearance"/>) and maps it into the
///                 annotation's rectangle.
///             </description>
///         </item>
///         <item>
///             <description>
///                 <b>Tagged PDF</b>: <see cref="PdfStructureTree"/>, <see cref="PdfStructureContent"/>, and
///                 <see cref="PdfLogicalStructure"/> read the logical structure; <see cref="PdfStructureBuilder"/>
///                 (from <see cref="PdfDocument.StructureBuilder"/>) writes it, and <see cref="PdfUaChecker"/>
///                 checks the result for common PDF/UA problems.
///             </description>
///         </item>
///         <item>
///             <description>
///                 <b>Errors</b>: <see cref="PdfException"/> and its subtypes, such as
///                 <see cref="PdfFormatException"/>, <see cref="PdfPasswordException"/>, and
///                 <see cref="PdfUnsupportedFeatureException"/>.
///             </description>
///         </item>
///     </list>
///     <para>
///         The raw PDF object model (dictionaries, arrays, streams, and so on) is in the
///         <see cref="DemaConsulting.PdfKit.Objects"/> namespace. The Core package decodes no image pixels, extracts no
///         glyph outlines, and does no text shaping: images are embedded as the file data they are, and shaped glyph
///         runs are supplied by the caller. It also does not lay out text or infer structure; the application decides
///         what the content is and the library records it. To group letters into words, lines, blocks, and reading
///         order, use the <c>DemaConsulting.PdfKit.Layout</c> namespace of the
///         <c>DemaConsulting.PdfKit.Layout</c> package. To sign a document or verify its signatures, use the
///         <c>DemaConsulting.PdfKit.Signing</c> namespace of the <c>DemaConsulting.PdfKit.Signing</c> package.
///     </para>
/// </remarks>
/// <example>
///     Create a tagged document with one heading, save it, open the saved bytes, and read back the text and the
///     logical structure:
///     <code language="csharp">
///     using DemaConsulting.PdfKit;
///
///     using var document = PdfDocument.Create();
///     document.Info.Title = "Annual Report";
///     var structure = document.StructureBuilder;
///     structure.Language = "en-US";
///
///     var page = document.AddPage(PdfPageSize.A4);
///     var content = page.BeginContent();
///     using (var root = structure.BeginElement(PdfStandardStructureType.Document))
///     {
///         using var heading = root.BeginChild(PdfStandardStructureType.H1);
///         using (content.Tag(heading))
///         {
///             content.BeginText()
///                 .SetFont(PdfStandardFont.HelveticaBold, 18)
///                 .MoveText(72, 760)
///                 .ShowText("Results")
///                 .EndText();
///         }
///     }
///
///     content.Finish();
///     var bytes = document.ToArray();
///
///     using var reopened = PdfDocument.Open(bytes);
///     Console.WriteLine($"{reopened.PageCount} page: {PdfTextExtractor.Extract(reopened.Pages[0]).Text}");
///     var logical = PdfLogicalStructure.Read(reopened);
///     foreach (var element in logical.EnumerateElements())
///     {
///         Console.WriteLine($"{element.StandardType?.Value}: {element.GetText()}");
///     }
///     </code>
/// </example>
internal static class NamespaceDoc
{
}
