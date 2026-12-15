package PdfKitCore_ExtractionSubsystem {
    public import PdfKitCore_PdfTextExtractor::*;
    public import PdfKitCore_PdfImageExtractor::*;
    public import PdfKitCore_ImageFileExporter::*;
    private import SoftwareItemMetadata::*;

    part def ExtractionSubsystem {
        doc /* Extracts what a page shows with content devices run by the interpreter: positioned letters with their Unicode text, font, size, boxes in page space and in the display space of the cropped and rotated page, rendering mode, colors, marked content, replacement text, and location, and the plain text in content order with replacement text applied once per span; and every image XObject and inline image drawn, with its placement, parameters, masks, and data decoded through the general-purpose filters only, optionally with the image resources never drawn. No pixels are decoded, colors converted, or letters grouped into words or lines. */

        metadata info : SoftwareInfo {
            testFiles = ("test/DemaConsulting.PdfKit.Core.Tests/Extraction/ExtractionSubsystemTests.cs");
            designFiles = ("docs/design/pdfkit-core/extraction.md");
            verificationFiles = ("docs/verification/pdfkit-core/extraction.md");
            requirementFiles = ("docs/reqstream/pdfkit-core/extraction.yaml");
        }

        part pdfTextExtractor : PdfTextExtractor;
        part pdfImageExtractor : PdfImageExtractor;
        part imageFileExporter : ImageFileExporter;
    }
}
