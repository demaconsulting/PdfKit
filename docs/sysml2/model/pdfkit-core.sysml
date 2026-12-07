package PdfKitCore {
    public import PdfKitCore_Demo::*;
    private import SoftwareItemMetadata::*;

    doc
    /*
     * PdfKitCore is the DemaConsulting.PdfKit.Core library, the foundational PdfKit library for reading,
     * building, modifying, extracting content from, and digitally signing PDF files. Those capabilities are
     * planned; today it contains only the Demo placeholder unit.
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
    }
}
