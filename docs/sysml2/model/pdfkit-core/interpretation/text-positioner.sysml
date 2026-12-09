package PdfKitCore_TextPositioner {
    private import SoftwareItemMetadata::*;
    private import PdfKitCore_PdfMatrix::*;
    private import PdfKitCore_PdfGraphicsState::*;

    part def TextPositioner {
        doc /* The internal text matrix and text line matrix of a running content stream and the text arithmetic of ISO 32000-2 §9.4: line moves, glyph displacements with character and word spacing and horizontal scaling, TJ adjustments, vertical writing, the text rendering matrix, and matrix products that refuse results that are not finite. */

        metadata info : SoftwareInfo {
            sourceFiles = ("src/DemaConsulting.PdfKit.Core/Interpretation/TextPositioner.cs");
            testFiles = ("test/DemaConsulting.PdfKit.Core.Tests/Interpretation/TextPositionerTests.cs");
            designFiles = ("docs/design/pdfkit-core/interpretation/text-positioner.md");
            verificationFiles = ("docs/verification/pdfkit-core/interpretation/text-positioner.md");
            requirementFiles = ("docs/reqstream/pdfkit-core/interpretation/text-positioner.yaml");
        }
    }

    // Keeps and multiplies the matrices
    dependency TextPositioner to PdfMatrix;

    // Reads the text state parameters and the transformation
    dependency TextPositioner to PdfGraphicsState;
}
