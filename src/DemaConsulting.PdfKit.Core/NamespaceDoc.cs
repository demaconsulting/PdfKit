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
///                 <see cref="PdfFormXObject"/>, gradients (<see cref="PdfShading"/>), tiling patterns
///                 (<see cref="PdfTilingPattern"/>), and soft masks
///                 (<see cref="PdfExtGState.SoftMask"/> with a <see cref="PdfSoftMaskDefinition"/>).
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
///                 What extraction skipped, tolerated, or cut short is reported as <see cref="PdfIssue"/>
///                 items (<see cref="PdfPageText.Issues"/>), with the number of glyphs without Unicode text
///                 (<see cref="PdfTextStatistics.UnmappedGlyphCount"/>), and extraction honors a
///                 <see cref="System.Threading.CancellationToken"/>. Text a reader does not see (invisible text,
///                 text in layers that are off, clipped or off-page text) is flagged on each letter
///                 (<see cref="PdfLetter.HiddenReasons"/>), counted (<see cref="PdfTextStatistics.HiddenGlyphCount"/>), and
///                 kept, marked, or excluded as <see cref="PdfTextExtractionOptions.HiddenText"/> chooses. Text whose
///                 visibility the content cannot decide (a soft mask, an unknown backdrop) is undetermined, not hidden:
///                 it is kept, flagged (<see cref="PdfLetter.IsVisibilityUndetermined"/>), and counted in
///                 <see cref="PdfTextStatistics.UndeterminedGlyphCount"/>, so that a caller can render the page to check. The text of
///                 annotations (filled-in form fields, free text notes, stamps) is drawn by their appearance streams and
///                 is extracted only on request (<see cref="PdfTextExtractionOptions.AnnotationAppearances"/>), with
///                 its letters tagged by <see cref="PdfLetter.SourceAnnotation"/> and listed in
///                 <see cref="PdfPageText.AnnotationTexts"/>. Every letter also reports its kind of content
///                 (<see cref="PdfLetter.ContentKind"/>): body text, or a kind of artifact such as a running header,
///                 footer, or watermark; <see cref="PdfTextExtractionOptions.ContentKinds"/> chooses the kinds that are
///                 extracted, and <see cref="PdfPageText.GetText(PdfContentKinds)"/> views one extraction by kind.
///             </description>
///         </item>
///         <item>
///             <description>
///                 <b>PDF functions</b>: <see cref="PdfFunction.Load"/> reads a function object (sampled,
///                 exponential interpolation, stitching, or PostScript calculator; <see cref="PdfFunction.LoadAll"/>
///                 also a shading's array of functions) into a typed function that
///                 <see cref="PdfFunction.Evaluate"/> computes with the domain and range clipping of the standard.
///                 <see cref="PdfSeparationColorSpace.TintTransform"/> gives the tint transform of a separation
///                 or DeviceN color space, and <see cref="PdfColorSpace.TryToAlternate"/> maps a sample to its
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
///                 identification. <b>Custom document properties</b> live in both stores: custom text entries of the information
///                 dictionary (<see cref="PdfDocumentInfo.SetCustomEntry(string, string?)"/>) and custom XMP properties in a
///                 namespace the caller names (<see cref="PdfDocument.SetXmpProperty"/>, <see cref="PdfDocument.FindXmpProperty"/>,
///                 <see cref="PdfDocument.GetXmpProperties"/>), which are declared in a PDF/A extension schema description
///                 as they are written. <see cref="PdfPageImage.DecodeArray"/>, <see cref="PdfPageImage.ComponentCount"/>,
///                 and <see cref="PdfPageImage.Intent"/> give the typed image parameters.
///             </description>
///         </item>
///         <item>
///             <description>
///                 <b>Fonts used by a document</b>: <see cref="PdfFontInventory.Read(PdfDocument, PdfFontInventoryOptions, CancellationToken)"/>
///                 lists the fonts the pages use (<see cref="PdfFontInventory"/>), each a
///                 <see cref="PdfFontInventoryItem"/> with its name, kind, whether its font program is embedded, whether it
///                 is a subset or a standard 14 font, and the pages that use it, without interpreting content.
///             </description>
///         </item>
///         <item>
///             <description>
///                 <b>JavaScript in a document</b>: <see cref="PdfJavaScriptInventory.Read(PdfDocument, PdfJavaScriptInventoryOptions, CancellationToken)"/>
///                 lists the scripts a viewer could run (<see cref="PdfJavaScriptInventory"/>), each a
///                 <see cref="PdfJavaScript"/> with its <see cref="PdfJavaScriptLocation"/>, trigger, page, field, and source
///                 text, without running any of it.
///             </description>
///         </item>
///         <item>
///             <description>
///                 <b>Fast web view</b>: <see cref="PdfDocument.Linearization"/> reports whether the file is linearized
///                 (<see langword="null"/> when it is not) and, as a <see cref="PdfLinearization"/>, its recorded parameters and
///                 whether the linearization still holds (<see cref="PdfLinearization.IsValid"/>); a save never writes a
///                 linearized file.
///             </description>
///         </item>
///         <item>
///             <description>
///                 <b>Viewer preferences, page layout, and page mode</b>: <see cref="PdfDocument.ViewerPreferences"/>
///                 (<see cref="PdfViewerPreferences"/>, never null) is a live, typed view of the catalog's viewer preferences
///                 with nullable properties (null when the file does not say) such as
///                 <see cref="PdfViewerPreferences.DisplayDocTitle"/>, <see cref="PdfViewerPreferences.HideToolbar"/>, and
///                 <see cref="PdfViewerPreferences.Duplex"/>, and <see cref="PdfDocument.PageLayout"/> and
///                 <see cref="PdfDocument.PageMode"/> give the layout and the opening panel with the specification's defaults;
///                 all of them can be set and are written by a full or an incremental save.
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
///         <b>How do I...?</b> Start from these members; each page has the details and, for the larger tasks, a complete
///         example (the example of the type or member named).
///     </para>
///     <list type="bullet">
///         <item>
///             <description>
///                 Create a document and draw text, shapes, and images: <see cref="PdfDocument.Create"/>,
///                 <see cref="PdfDocument.AddPage(PdfRectangle)"/>, <see cref="PdfPage.BeginContent"/>, and the
///                 <see cref="PdfContentBuilder"/> it returns, with a <see cref="PdfStandardFont"/> or an
///                 <see cref="PdfEmbeddedFont"/> (which subsets), and <see cref="PdfImage.FromJpeg(ReadOnlySpan{byte})"/>,
///                 <see cref="PdfImage.FromPng(ReadOnlySpan{byte})"/>, or <see cref="PdfImage.FromPixels(ReadOnlySpan{byte}, int, int, PdfPixelFormat)"/>.
///             </description>
///         </item>
///         <item>
///             <description>
///                 Paint a gradient (an SVG linearGradient or radialGradient): <see cref="PdfShading.Axial(PdfPoint, PdfPoint, IEnumerable{PdfGradientStop}, PdfShadingOptions?)"/>
///                 or <see cref="PdfShading.Radial(PdfPoint, double, PdfPoint, double, IEnumerable{PdfGradientStop}, PdfShadingOptions?)"/>
///                 with <see cref="PdfGradientStop"/> stops, painted over the clipping path with
///                 <see cref="PdfContentBuilder.PaintShading(PdfShading)"/> or used as a color with
///                 <see cref="PdfContentBuilder.SetFillShading(PdfShading, PdfMatrix?)"/> and
///                 <see cref="PdfContentBuilder.SetStrokeShading(PdfShading, PdfMatrix?)"/>.
///             </description>
///         </item>
///         <item>
///             <description>
///                 Fill a shape with a repeating cell (an SVG pattern): <see cref="PdfTilingPattern.Colored(PdfRectangle, Action{PdfContentBuilder}, PdfTilingPatternOptions?)"/>
///                 with a callback that draws one cell, used as a color with
///                 <see cref="PdfContentBuilder.SetFillPattern(PdfTilingPattern, PdfMatrix?)"/> and
///                 <see cref="PdfContentBuilder.SetStrokePattern(PdfTilingPattern, PdfMatrix?)"/>; the steps and the
///                 pattern transform are <see cref="PdfTilingPatternOptions"/>.
///             </description>
///         </item>
///         <item>
///             <description>
///                 Fade or mask what you paint (an SVG mask, a shadow, a fade-out): <see cref="PdfSoftMaskDefinition"/>
///                 (<see cref="PdfSoftMaskDefinition.Luminosity(PdfRectangle, Action{PdfContentBuilder}, PdfSoftMaskOptions?)"/>,
///                 <see cref="PdfSoftMaskDefinition.Alpha(PdfRectangle, Action{PdfContentBuilder})"/>, or
///                 <see cref="PdfSoftMaskDefinition.None"/> to clear it), set with
///                 <see cref="PdfExtGState.SoftMask"/> and <see cref="PdfContentBuilder.SetGraphicsState(PdfExtGState)"/>.
///             </description>
///         </item>
///         <item>
///             <description>
///                 Measure and kern text, or draw shaped glyphs: <see cref="PdfFont.MeasureWidth(string, double, bool)"/>,
///                 <see cref="PdfFont.GetKerning(int, int, double)"/>, and <see cref="PdfGlyphRun"/> with
///                 <see cref="PdfContentBuilder.ShowGlyphs(PdfGlyphRun)"/> (shaping is yours; PdfKit applies kerning only).
///             </description>
///         </item>
///         <item>
///             <description>
///                 Write tagged PDF/UA and archival PDF/A-3a with the Markdown source attached:
///                 <see cref="PdfDocument.StructureBuilder"/>, <see cref="PdfContentBuilder.Tag(PdfStructureElementBuilder)"/>,
///                 <see cref="PdfStructureBuilder.EnablePdfUa(string)"/>, <see cref="PdfDocument.EnablePdfA(PdfAConformance)"/> (its
///                 example is the whole recipe), <see cref="PdfDocument.EmbeddedFileBuilder"/>, then
///                 <see cref="PdfUaChecker"/> and <see cref="PdfAChecker"/>.
///             </description>
///         </item>
///         <item>
///             <description>
///                 Check a file against the PDF/A level it claims, or against a level you name: read the claim with
///                 <see cref="PdfDocument.GetXmpInfo"/> (<see cref="PdfXmpInfo.PdfA"/>), then call
///                 <see cref="PdfAChecker.Check(PdfDocument, PdfAConformance?)"/> with no level for the claimed one or with a
///                 <see cref="PdfAConformance"/> member such as <see cref="PdfAConformance.A2b"/>.
///             </description>
///         </item>
///         <item>
///             <description>
///                 Tell "not checked" from "valid": an empty result of <see cref="PdfAChecker.Check(PdfDocument, PdfAConformance?)"/>
///                 means no rule of the resolved level was broken; a claim of a part this version does not check (a part
///                 other than 1 to 4) gives one
///                 <see cref="PdfAIssueKind.UnsupportedConformance"/> issue (<see cref="PdfErrorCodes.PdfAUnsupportedConformance"/>),
///                 and a file with no claim gives <see cref="PdfAIssueKind.MissingIdentification"/>; use
///                 <see cref="PdfAIdentification.TryGetConformance(out PdfAConformance)"/> to map a claim to a level.
///             </description>
///         </item>
///         <item>
///             <description>
///                 Add navigation: <see cref="PdfDocument.OutlineBuilder"/>, <see cref="PdfDocument.NamedDestinationBuilder"/>,
///                 links with <see cref="PdfPage.AddLinkAnnotation(PdfRectangle, PdfDestinationTarget, string, IReadOnlyList{PdfQuadrilateral})"/>
///                 (a named destination is <see cref="PdfDestinationTarget.Named(string)"/>), and
///                 <see cref="PdfDocument.SetPageLabels(IEnumerable{PdfPageLabelRange})"/>.
///             </description>
///         </item>
///         <item>
///             <description>
///                 Add review comments: <see cref="PdfPage.AddTextAnnotation(PdfRectangle, string, PdfTextAnnotationOptions)"/>,
///                 <see cref="PdfPage.AddHighlightAnnotation(IEnumerable{PdfQuadrilateral}, string, PdfMarkupAnnotationOptions)"/>,
///                 and <see cref="PdfMarkupAnnotationOptions.InReplyTo"/> for a reply.
///             </description>
///         </item>
///         <item>
///             <description>
///                 Save, encrypt, or update in place: <see cref="PdfDocument.Save(string, PdfSaveOptions)"/> with
///                 <see cref="PdfSaveOptions.Encryption"/> (<see cref="PdfEncryptionOptions.Aes256(string, string, PdfPermissions, bool)"/>)
///                 or <see cref="PdfSaveMode.Incremental"/>, which keeps every original byte (and any signature).
///             </description>
///         </item>
///         <item>
///             <description>
///                 Open a file and read its metadata: <see cref="PdfDocument.Open(string, string, PdfOpenOptions)"/> (a wrong or
///                 missing password throws <see cref="PdfPasswordException"/>), <see cref="PdfDocument.Pages"/>,
///                 <see cref="PdfDocument.Info"/>, <see cref="PdfDocument.GetXmpInfo"/>, <see cref="PdfDocument.Outline"/>,
///                 <see cref="PdfDocument.PageLabels"/>, <see cref="PdfDocument.Form"/>,
///                 <see cref="PdfDocument.ViewerPreferences"/>, <see cref="PdfDocument.PageMode"/>, and
///                 <see cref="PdfDocument.Linearization"/> (the example of
///                 <see cref="PdfDocument"/> reads them all).
///             </description>
///         </item>
///         <item>
///             <description>
///                 Check that the title is shown or that the bookmarks open, or set what a viewer shows on open:
///                 <c>document.ViewerPreferences.DisplayDocTitle == true</c> (<see cref="PdfViewerPreferences"/>, null when the
///                 file does not say), <c>document.PageMode == PdfPageMode.UseOutlines</c>
///                 (<see cref="PdfDocument.PageMode"/>, <see cref="PdfDocument.PageLayout"/>), and the same properties set to
///                 write them, in a full save or an incremental update (the example of <see cref="PdfViewerPreferences"/>).
///             </description>
///         </item>
///         <item>
///             <description>
///                 Check that every font is embedded: <see cref="PdfFontInventory.Read(PdfDocument, PdfFontInventoryOptions, CancellationToken)"/>
///                 and <see cref="PdfFontInventory.AllEmbedded"/> (also check <see cref="PdfFontInventory.IsTruncated"/>), then
///                 <see cref="PdfFontInventoryItem.IsEmbedded"/>, <see cref="PdfFontInventoryItem.Name"/>, and
///                 <see cref="PdfFontInventoryItem.PageIndexes"/> for the fonts that are not (the example of
///                 <see cref="PdfFontInventory"/>).
///             </description>
///         </item>
///         <item>
///             <description>
///                 Check that a document contains no JavaScript: <see cref="PdfJavaScriptInventory.Read(PdfDocument, PdfJavaScriptInventoryOptions, CancellationToken)"/>
///                 and <c>IsEmpty &amp;&amp; !IsTruncated</c> (<see cref="PdfJavaScriptInventory.IsEmpty"/>,
///                 <see cref="PdfJavaScriptInventory.IsTruncated"/>), then <see cref="PdfJavaScript.Location"/>,
///                 <see cref="PdfJavaScript.Trigger"/>, <see cref="PdfJavaScript.PageIndex"/>, and
///                 <see cref="PdfJavaScript.Source"/> for the scripts it has (the example of
///                 <see cref="PdfJavaScriptInventory"/>).
///             </description>
///         </item>
///         <item>
///             <description>
///                 Check that a document is a valid fast web view (linearized): <see cref="PdfDocument.Linearization"/> is
///                 null when the file is not linearized, and <c>Linearization is { IsValid: true }</c>
///                 (<see cref="PdfLinearization.IsValid"/>) when it is and still holds; <see cref="PdfLinearization.HasMatchingFileLength"/>
///                 and <see cref="PdfLinearization.HasLaterRevisions"/> say why it does not (the example of
///                 <see cref="PdfLinearization"/>).
///             </description>
///         </item>
///         <item>
///             <description>
///                 Extract text and decide what counts: <see cref="PdfTextExtractor.Extract(PdfPage, PdfTextExtractionOptions, CancellationToken)"/>,
///                 with <see cref="PdfTextExtractionOptions.HiddenText"/>, <see cref="PdfTextExtractionOptions.ContentKinds"/>,
///                 <see cref="PdfTextExtractionOptions.UnicodeNormalization"/>,
///                 and the quality counts of <see cref="PdfTextStatistics"/>. Reading order, blocks, tables, lists, and
///                 figures are in the Layout package (<c>PdfLayoutAnalyzer</c>).
///             </description>
///         </item>
///         <item>
///             <description>
///                 Read annotations and the review state of a comment: <see cref="PdfPage.GetAnnotations"/>,
///                 <see cref="PdfAnnotation.Replies"/>, and <see cref="PdfAnnotation.GetReviewState"/>.
///             </description>
///         </item>
///         <item>
///             <description>
///                 List and export images: <see cref="PdfImageExtractor.Extract(PdfPage, PdfImageExtractionOptions, CancellationToken)"/> and
///                 <see cref="PdfPageImage.TryExportFile"/> (a file without decoding, or the reason it cannot be).
///             </description>
///         </item>
///         <item>
///             <description>
///                 Read tagged structure and attached files: <see cref="PdfLogicalStructure.Read(PdfDocument, PdfLogicalReadingOptions, CancellationToken)"/>
///                 and <see cref="PdfDocument.EmbeddedFiles"/>.
///             </description>
///         </item>
///         <item>
///             <description>
///                 Write a renderer: <see cref="PdfContentInterpreter"/> runs a page into your <see cref="PdfContentDevice"/>
///                 (its second example is a skeleton), with the limits of <see cref="PdfInterpreterOptions"/>, a shared
///                 <see cref="PdfInterpreterBudget"/>, and a shared <see cref="PdfInterpreterCache"/>. For what the events
///                 leave to you: fonts in <see cref="PdfDocumentFont"/>, colors in <see cref="PdfColorSpace"/> and
///                 <see cref="PdfFunction"/>, layers in <see cref="PdfOptionalContent"/>, image decoder input in
///                 <see cref="PdfImageEvent.GetImage"/>, annotation appearances in <see cref="PdfAnnotation.GetAppearance(PdfAppearanceKind)"/>.
///             </description>
///         </item>
///         <item>
///             <description>
///                 Work with the raw objects: <see cref="PdfDocument.Catalog"/>, <see cref="PdfDocument.AddObject"/>, and the
///                 <see cref="DemaConsulting.PdfKit.Objects"/> namespace.
///             </description>
///         </item>
///         <item>
///             <description>
///                 Find out what went wrong and what to do about it: <see cref="PdfDocument.Issues"/> and
///                 <see cref="PdfDocument.ValidatePages"/> (tolerated damage, as <see cref="PdfIssue"/>), the exceptions
///                 above, and <see cref="PdfErrorCodes"/>, whose remarks map each code family to a behavior.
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
///     document.Language = "en-US";
///     var structure = document.StructureBuilder;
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
