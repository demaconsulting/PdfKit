package PdfKitCore {
    public import PdfKitCore_Demo::*;
    private import SoftwareItemMetadata::*;

    doc
    /*
     * PdfKitCore is a .NET library template demonstrating DEMA Consulting
     * best practices for structuring, documenting, and testing a DotNet library.
     */

    part def PdfKitCoreSystem {
        doc /* The Template DotNet Library system as a whole. */

        metadata info : SoftwareInfo {
            testFiles = ("test/DemaConsulting.PdfKit.Core.Tests/PdfKitCoreTests.cs");
            designFiles = ("docs/design/pdfkit-core.md");
            verificationFiles = ("docs/verification/pdfkit-core.md");
            requirementFiles = ("docs/reqstream/pdfkit-core.yaml");
        }

        part demo : Demo;
    }
}
