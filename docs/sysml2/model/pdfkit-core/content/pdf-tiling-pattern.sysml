package PdfKitCore_PdfTilingPattern {
    private import SoftwareItemMetadata::*;
    private import PdfKitCore_PdfObject::*;
    private import PdfKitCore_PdfName::*;
    private import PdfKitCore_PdfDictionary::*;
    private import PdfKitCore_PdfArray::*;

    part def PdfTilingPattern {
        doc /* The public colored tiling pattern, independent of any document: a validated cell (bounding box, steps, and matrix) with the callback that draws the cell, and the pattern stream that a document stores for it (a pattern of type 1 whose data is the drawn cell, with a resource dictionary of its own); includes the pattern options. */

        metadata info : SoftwareInfo {
            sourceFiles = (
                "src/DemaConsulting.PdfKit.Core/Content/PdfTilingPattern.cs",
                "src/DemaConsulting.PdfKit.Core/Content/PdfTilingPatternOptions.cs"
            );
            testFiles = ("test/DemaConsulting.PdfKit.Core.Tests/Content/PdfTilingPatternTests.cs");
            designFiles = ("docs/design/pdfkit-core/content/pdf-tiling-pattern.md");
            verificationFiles = ("docs/verification/pdfkit-core/content/pdf-tiling-pattern.md");
            requirementFiles = ("docs/reqstream/pdfkit-core/content/pdf-tiling-pattern.yaml");
        }
    }

    // The type of the cell callback; qualified, because the builder imports the registry that imports this unit
    dependency PdfTilingPattern to PdfKitCore_PdfContentBuilder::PdfContentBuilder;

    // Builds the pattern stream
    dependency PdfTilingPattern to PdfObject;
    dependency PdfTilingPattern to PdfName;
    dependency PdfTilingPattern to PdfDictionary;
    dependency PdfTilingPattern to PdfArray;
}
