package PdfKitCore_PdfTextExtractor {
    private import SoftwareItemMetadata::*;
    private import PdfKitCore_PdfContentDevice::*;
    private import PdfKitCore_PdfContentInterpreter::*;
    private import PdfKitCore_PdfContentParser::*;
    private import PdfKitCore_PdfGraphicsState::*;
    private import PdfKitCore_PdfDocumentFont::*;
    private import PdfKitCore_PdfPage::*;
    private import PdfKitCore_PdfMatrix::*;
    private import PdfKitCore_PdfObject::*;
    private import PdfKitCore_PdfName::*;
    private import PdfKitCore_PdfString::*;
    private import PdfKitCore_PdfOptionalContent::*;
    private import PdfKitCore_PdfAnnotation::*;
    private import PdfKitCore_PdfForm::*;
    private import PdfKitCore_NameTreeReader::*;

    part def PdfTextExtractor {
        doc /* The public text extraction device: turns every glyph the page and its forms show (not the glyphs inside Type 3 glyph procedures) into a letter with its decoded text, codes, font, sizes, origin and end point, glyph box in page space and bounds and baseline direction in display space, rendering mode, colors, marked content, replacement text span, and location, and builds the plain text in content order with an unmapped-character text and the outermost ActualText span written once in place of its letters, the text kept bounded by a text length limit, the result marked truncated when a limit cut it short, and the run stopped once nothing more can be kept; reports typed, bounded extraction issues (kind, severity, page, location, font, object, limit, and count, mapped from the interpreter's content issues and font warnings) and a count of unmapped glyphs per font; and honors a cancellation token by throwing; classifies each letter by the reasons a reader does not see it (invisible rendering mode, zero alpha, clipped out, outside the crop box, hidden optional content, zero size), counts the hidden glyphs in total and per reason in the page text statistics, and keeps, marks with an issue, or excludes hidden text as its options choose; also finds, by documented conservative heuristics from the painted content and the structure of fonts alone, letters of the color of their background in a common sRGB space (white on white, also inside or under thin strokes and in any color space, with the background the paint that covers most of the glyph box) or of almost the same color (a WCAG contrast ratio below a minimum), after the blend mode and constant alpha are composited (all sixteen modes), covered by a later opaque rectangle or image (decided when the result is read, with bounded tracking of the paint, after whose bound no earlier fill is taken as a background, and with an array of blend modes read as its first recognized name everywhere), below a minimum size as rendered (the smaller of the horizontal and vertical em sizes), or drawn by a glyph that draws nothing (an empty font outline, a Type 3 procedure that paints nothing), and gives each letter the visible fraction of its box; tells those definite reasons from reasons of undetermined visibility (under a soft mask, under a blend mode that cannot be evaluated, or white or black text over a background it cannot see), which do not make a letter hidden, are kept when hidden text is excluded, are never given next to a definite reason except the soft mask (also when a later cover finds the letter occluded), and are counted apart in the page text statistics so that a page can be rendered to check, because PdfKit cannot decide from the content alone; on request extracts the text of the annotations of selected kinds from their appearance streams after the page's content (run with the appearance's fit matrix, skipping hidden and no-view annotations and those in optional content that is off, reporting the form value of a widget without a usable appearance, never a password's), tagging each letter with its annotation and form field and listing each annotation's text, bounded by the shared text and issue limits and an annotation count limit; selects the letters of a page and of a letter that lie in a region (quadrilateral, several quadrilaterals, rectangle in page space, or rectangle in display space mapped back through the inverse display transformation) by a configurable overlap rule (center, half area, any, contained) with exact rotated geometry, and joins them into text with spaces at gaps and line breaks; with its options, the immutable page text result, and the issue record with its kind and severity; on request expands the ligature characters of the plain text and applies a Unicode normalization form to it (with a public normalizer that also tells whether a text has private use characters), and counts the letters whose text is a private use character, flagging each and reporting one information issue per font; and tells the kind of content of each letter (body, or the kind of artifact: running header, footer, watermark, other pagination, layout, background, other) from the innermost /Artifact marked-content sequence that encloses its glyph, without a structure tree, extracts only the kinds its options choose (all by default, leaving the output unchanged; a letter of another kind is dropped from the letters, the text, and the text limit like excluded hidden text), gives views of one page text by kind that combine with region selection, and treats a file without artifacts as all body text. */

        metadata info : SoftwareInfo {
            sourceFiles = (
                "src/DemaConsulting.PdfKit.Core/Extraction/PdfTextExtractor.cs",
                "src/DemaConsulting.PdfKit.Core/Extraction/PdfTextExtractor.Annotations.cs",
                "src/DemaConsulting.PdfKit.Core/Extraction/PdfTextExtractor.Painted.cs",
                "src/DemaConsulting.PdfKit.Core/Extraction/PaintTracker.cs",
                "src/DemaConsulting.PdfKit.Core/Extraction/PaintTracker.Backdrop.cs",
                "src/DemaConsulting.PdfKit.Core/Extraction/BlendModes.cs",
                "src/DemaConsulting.PdfKit.Core/Extraction/ExtractionColors.cs",
                "src/DemaConsulting.PdfKit.Core/Extraction/ColorConversions.cs",
                "src/DemaConsulting.PdfKit.Core/Extraction/PdfOverlapRule.cs",
                "src/DemaConsulting.PdfKit.Core/Extraction/PdfRegionGeometry.cs",
                "src/DemaConsulting.PdfKit.Core/Extraction/PdfLetter.cs",
                "src/DemaConsulting.PdfKit.Core/Extraction/PdfPageText.cs",
                "src/DemaConsulting.PdfKit.Core/Extraction/PdfTextStatistics.cs",
                "src/DemaConsulting.PdfKit.Core/Extraction/PdfTextExtractionOptions.cs",
                "src/DemaConsulting.PdfKit.Core/Extraction/PdfTextNormalizer.cs",
                "src/DemaConsulting.PdfKit.Core/Extraction/PdfUnicodeNormalization.cs",
                "src/DemaConsulting.PdfKit.Core/Extraction/PdfAnnotationAppearanceKinds.cs",
                "src/DemaConsulting.PdfKit.Core/Extraction/PdfAnnotationText.cs",
                "src/DemaConsulting.PdfKit.Core/Extraction/PdfAnnotationTextSource.cs",
                "src/DemaConsulting.PdfKit.Core/Foundation/PdfIssue.cs",
                "src/DemaConsulting.PdfKit.Core/Foundation/PdfIssueKind.cs",
                "src/DemaConsulting.PdfKit.Core/Foundation/PdfIssueSeverity.cs",
                "src/DemaConsulting.PdfKit.Core/Extraction/ExtractionIssueMapper.cs",
                "src/DemaConsulting.PdfKit.Core/Foundation/IssueLog.cs",
                "src/DemaConsulting.PdfKit.Core/Foundation/IssueFactory.cs",
                "src/DemaConsulting.PdfKit.Core/Extraction/ExtractionVisibility.cs",
                "src/DemaConsulting.PdfKit.Core/Extraction/PdfHiddenReasons.cs",
                "src/DemaConsulting.PdfKit.Core/Extraction/PdfHiddenTextHandling.cs",
                "src/DemaConsulting.PdfKit.Core/Extraction/PdfContentKinds.cs",
                "src/DemaConsulting.PdfKit.Core/Extraction/ExtractionContentKind.cs"
            );
            testFiles = (
                "test/DemaConsulting.PdfKit.Core.Tests/Extraction/PdfTextExtractorTests.cs",
                "test/DemaConsulting.PdfKit.Core.Tests/Extraction/PdfTextNormalizationTests.cs",
                "test/DemaConsulting.PdfKit.Core.Tests/Extraction/PdfTextExtractorHiddenTextTests.cs",
                "test/DemaConsulting.PdfKit.Core.Tests/Extraction/PdfTextExtractorPaintedHiddenTests.cs",
                "test/DemaConsulting.PdfKit.Core.Tests/Extraction/PdfTextExtractorColorHiddenTests.cs",
                "test/DemaConsulting.PdfKit.Core.Tests/Extraction/PdfTextExtractorBlendHiddenTests.cs",
                "test/DemaConsulting.PdfKit.Core.Tests/Extraction/PdfTextExtractorUndeterminedTests.cs",
                "test/DemaConsulting.PdfKit.Core.Tests/Extraction/BlendModesTests.cs",
                "test/DemaConsulting.PdfKit.Core.Tests/Extraction/PdfTextExtractorGlyphHiddenTests.cs",
                "test/DemaConsulting.PdfKit.Core.Tests/Extraction/PdfTextExtractorAnnotationTests.cs",
                "test/DemaConsulting.PdfKit.Core.Tests/Extraction/PdfPageTextRegionTests.cs",
                "test/DemaConsulting.PdfKit.Core.Tests/Extraction/PdfTextExtractorContentKindsTests.cs",
                "test/DemaConsulting.PdfKit.Core.Tests/Extraction/IssueLogTests.cs",
                "test/DemaConsulting.PdfKit.Core.Tests/Extraction/PdfTextStatisticsTests.cs"
            );
            designFiles = ("docs/design/pdfkit-core/extraction/pdf-text-extractor.md");
            verificationFiles = ("docs/verification/pdfkit-core/extraction/pdf-text-extractor.md");
            requirementFiles = ("docs/reqstream/pdfkit-core/extraction/pdf-text-extractor.yaml");
        }
    }

    // Receives glyph and marked-content events as a device, and runs pages with the interpreter
    dependency PdfTextExtractor to PdfContentDevice;
    dependency PdfTextExtractor to PdfContentInterpreter;

    // Maps the parser's content issues to extraction issues, which carry the content location and the object identifier
    dependency PdfTextExtractor to PdfContentParser;

    // Letters carry the colors of the graphics state and the decoded font
    dependency PdfTextExtractor to PdfGraphicsState;
    dependency PdfTextExtractor to PdfDocumentFont;

    // Maps glyph boxes and baselines to display space with the page's display transformation
    dependency PdfTextExtractor to PdfPage;
    dependency PdfTextExtractor to PdfMatrix;

    // Reads /ActualText strings from marked-content property lists, resolving references
    dependency PdfTextExtractor to PdfObject;
    dependency PdfTextExtractor to PdfName;
    dependency PdfTextExtractor to PdfString;

    // Takes the optional content context of its options and gives it to the interpreter it creates
    dependency PdfTextExtractor to PdfOptionalContent;

    // The annotation pass reads the page's annotations, selects and fits their appearances, and reports form field values
    dependency PdfTextExtractor to PdfAnnotation;
    dependency PdfTextExtractor to PdfForm;

    // Resolves the /Type and /Subtype of an artifact's property list tolerantly, like the other readers of document structure
    dependency PdfTextExtractor to NameTreeReader;
}
