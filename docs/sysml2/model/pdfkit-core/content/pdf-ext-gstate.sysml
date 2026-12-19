package PdfKitCore_PdfExtGState {
    private import SoftwareItemMetadata::*;
    private import PdfKitCore_PdfObject::*;
    private import PdfKitCore_PdfName::*;
    private import PdfKitCore_PdfDictionary::*;
    private import PdfKitCore_PdfSoftMaskDefinition::*;

    part def PdfExtGState {
        doc /* The public graphics state parameter set for transparency: checked fill and stroke opacity, blend mode, and soft mask, compared by value (the soft mask by instance), and the parameter dictionary with only the parameters that are set. */

        metadata info : SoftwareInfo {
            sourceFiles = (
                "src/DemaConsulting.PdfKit.Core/Content/PdfExtGState.cs",
                "src/DemaConsulting.PdfKit.Core/Content/PdfBlendMode.cs"
            );
            testFiles = ("test/DemaConsulting.PdfKit.Core.Tests/Content/PdfExtGStateTests.cs");
            designFiles = ("docs/design/pdfkit-core/content/pdf-ext-gstate.md");
            verificationFiles = ("docs/verification/pdfkit-core/content/pdf-ext-gstate.md");
            requirementFiles = ("docs/reqstream/pdfkit-core/content/pdf-ext-gstate.yaml");
        }
    }

    // Builds the graphics state parameter dictionary
    dependency PdfExtGState to PdfObject;
    dependency PdfExtGState to PdfName;
    dependency PdfExtGState to PdfDictionary;

    // Holds the soft mask of the state
    dependency PdfExtGState to PdfSoftMaskDefinition;
}
