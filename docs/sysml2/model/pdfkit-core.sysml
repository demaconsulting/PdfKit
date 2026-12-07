package PdfKitCore {
    public import PdfKitCore_Demo::*;
    public import PdfKitCore_PdfException::*;
    public import PdfKitCore_ObjectsSubsystem::*;
    public import PdfKitCore_FiltersSubsystem::*;
    public import PdfKitCore_ParsingSubsystem::*;
    public import PdfKitCore_SecuritySubsystem::*;
    private import SoftwareItemMetadata::*;

    doc
    /*
     * PdfKitCore is the DemaConsulting.PdfKit.Core library, the foundational PdfKit library for reading,
     * building, modifying, extracting content from, and digitally signing PDF files. Those capabilities are
     * being built; today it contains the PDF object model, stream decoding filters, the low-level PDF parser,
     * Standard security handler decryption, the PDF exception types, and the Demo placeholder unit.
     */

    part def PdfKitCoreSystem {
        doc /* The PdfKitCore library system as a whole. */

        metadata info : SoftwareInfo {
            testFiles = ("test/DemaConsulting.PdfKit.Core.Tests/PdfKitCoreTests.cs");
            designFiles = ("docs/design/pdfkit-core.md");
            verificationFiles = ("docs/verification/pdfkit-core.md");
            requirementFiles = ("docs/reqstream/pdfkit-core.yaml");
        }

        part demo : Demo;
        part pdfException : PdfException;
        part objects : ObjectsSubsystem;
        part filters : FiltersSubsystem;
        part parsing : ParsingSubsystem;
        part security : SecuritySubsystem;
    }
}
