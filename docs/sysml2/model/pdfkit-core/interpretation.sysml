package PdfKitCore_InterpretationSubsystem {
    public import PdfKitCore_PdfContentInterpreter::*;
    public import PdfKitCore_PdfContentDevice::*;
    public import PdfKitCore_PdfGraphicsState::*;
    public import PdfKitCore_PdfPath::*;
    public import PdfKitCore_TextPositioner::*;
    private import SoftwareItemMetadata::*;

    part def InterpretationSubsystem {
        doc /* Executes the content operations of a page, a form XObject, or an operation list with a device-independent graphics state (transformation, line style, colors as stated, text state and matrices, transparency parameters), runs form XObjects and Type 3 glyph procedures, and reports glyphs with their decoded text, codes, and page-space positions and boxes, paths, clips, images, shadings, marked content, and every raw operation to an application-provided device, each with its location; malformed content is reported, never thrown, and hostile content is bounded. */

        metadata info : SoftwareInfo {
            testFiles = ("test/DemaConsulting.PdfKit.Core.Tests/Interpretation/InterpretationSubsystemTests.cs");
            designFiles = ("docs/design/pdfkit-core/interpretation.md");
            verificationFiles = ("docs/verification/pdfkit-core/interpretation.md");
            requirementFiles = ("docs/reqstream/pdfkit-core/interpretation.yaml");
        }

        part pdfContentInterpreter : PdfContentInterpreter;
        part pdfContentDevice : PdfContentDevice;
        part pdfGraphicsState : PdfGraphicsState;
        part pdfPath : PdfPath;
        part textPositioner : TextPositioner;
    }
}
