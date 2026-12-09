package PdfKitCore_PdfTextExtractor {
    private import SoftwareItemMetadata::*;
    private import PdfKitCore_PdfContentDevice::*;
    private import PdfKitCore_PdfContentInterpreter::*;
    private import PdfKitCore_PdfGraphicsState::*;
    private import PdfKitCore_PdfDocumentFont::*;
    private import PdfKitCore_PdfPage::*;
    private import PdfKitCore_PdfMatrix::*;
    private import PdfKitCore_PdfObject::*;
    private import PdfKitCore_PdfName::*;
    private import PdfKitCore_PdfString::*;

    part def PdfTextExtractor {
        doc /* The public text extraction device: turns every glyph the page and its forms show (not the glyphs inside Type 3 glyph procedures) into a letter with its decoded text, codes, font, sizes, origin and end point, glyph box in page space and bounds and baseline direction in display space, rendering mode, colors, marked content, replacement text span, and location, and builds the plain text in content order with an unmapped-character text and the outermost ActualText span written once in place of its letters, the text kept bounded by a text length limit, the result marked truncated when a limit cut it short, and the run stopped once nothing more can be kept; with its options and the immutable page text result. */

        metadata info : SoftwareInfo {
            sourceFiles = (
                "src/DemaConsulting.PdfKit.Core/Extraction/PdfTextExtractor.cs",
                "src/DemaConsulting.PdfKit.Core/Extraction/PdfLetter.cs",
                "src/DemaConsulting.PdfKit.Core/Extraction/PdfPageText.cs",
                "src/DemaConsulting.PdfKit.Core/Extraction/PdfTextExtractionOptions.cs"
            );
            testFiles = ("test/DemaConsulting.PdfKit.Core.Tests/Extraction/PdfTextExtractorTests.cs");
            designFiles = ("docs/design/pdfkit-core/extraction/pdf-text-extractor.md");
            verificationFiles = ("docs/verification/pdfkit-core/extraction/pdf-text-extractor.md");
            requirementFiles = ("docs/reqstream/pdfkit-core/extraction/pdf-text-extractor.yaml");
        }
    }

    // Receives glyph and marked-content events as a device, and runs pages with the interpreter
    dependency PdfTextExtractor to PdfContentDevice;
    dependency PdfTextExtractor to PdfContentInterpreter;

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
}
