package PdfKitCore_PdfGraphicsState {
    private import SoftwareItemMetadata::*;
    private import PdfKitCore_PdfMatrix::*;
    private import PdfKitCore_PdfContentBuilder::*;
    private import PdfKitCore_PdfDocumentFont::*;
    private import PdfKitCore_PdfObject::*;
    private import PdfKitCore_PdfName::*;
    private import PdfKitCore_PdfDictionary::*;
    private import PdfKitCore_PdfStream::*;

    part def PdfGraphicsState {
        doc /* The public immutable device-independent graphics state with the initial values of ISO 32000-2 (transformation, line style, rendering intent, flatness, fill and stroke colors as stated, text state, font, and the transparency and overprint parameters of graphics state parameter dictionaries), with the color state, the dash pattern, and the typed soft mask that keeps the transformation in effect when it was set, and the page-space bounds of the intersection of the clips applied with whether it is empty and a conservative test of whether a box lies entirely outside the clip. */

        metadata info : SoftwareInfo {
            sourceFiles = (
                "src/DemaConsulting.PdfKit.Core/Interpretation/PdfGraphicsState.cs",
                "src/DemaConsulting.PdfKit.Core/Interpretation/PdfColorState.cs",
                "src/DemaConsulting.PdfKit.Core/Interpretation/PdfDashPattern.cs",
                "src/DemaConsulting.PdfKit.Core/Interpretation/PdfSoftMask.cs",
                "src/DemaConsulting.PdfKit.Core/Interpretation/PdfSoftMaskSubtype.cs"
            );
            testFiles = ("test/DemaConsulting.PdfKit.Core.Tests/Interpretation/PdfGraphicsStateTests.cs");
            designFiles = ("docs/design/pdfkit-core/interpretation/pdf-graphics-state.md");
            verificationFiles = ("docs/verification/pdfkit-core/interpretation/pdf-graphics-state.md");
            requirementFiles = ("docs/reqstream/pdfkit-core/interpretation/pdf-graphics-state.yaml");
        }
    }

    // Holds the transformation and the line cap, line join, and text rendering mode enumerations
    dependency PdfGraphicsState to PdfMatrix;
    dependency PdfGraphicsState to PdfContentBuilder;

    // Holds the current decoded font
    dependency PdfGraphicsState to PdfDocumentFont;

    // Holds colors, blend modes, soft masks, and the last parameter dictionary
    dependency PdfGraphicsState to PdfObject;
    dependency PdfGraphicsState to PdfName;
    dependency PdfGraphicsState to PdfDictionary;

    // Holds the group form XObject of a soft mask
    dependency PdfGraphicsState to PdfStream;
}
