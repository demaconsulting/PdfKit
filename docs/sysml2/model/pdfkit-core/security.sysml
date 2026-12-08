package PdfKitCore_SecuritySubsystem {
    public import PdfKitCore_StandardSecurityHandler::*;
    public import PdfKitCore_StandardKeyDerivation::*;
    public import PdfKitCore_Rc4::*;
    private import SoftwareItemMetadata::*;

    part def SecuritySubsystem {
        doc /* Authenticates a password against the PDF Standard security handler (revisions 2 to 6) and decrypts the strings and streams of encrypted documents. */

        metadata info : SoftwareInfo {
            testFiles = ("test/DemaConsulting.PdfKit.Core.Tests/Security/SecuritySubsystemTests.cs");
            designFiles = ("docs/design/pdfkit-core/security.md");
            verificationFiles = ("docs/verification/pdfkit-core/security.md");
            requirementFiles = ("docs/reqstream/pdfkit-core/security.yaml");
        }

        part standardSecurityHandler : StandardSecurityHandler;
        part standardKeyDerivation : StandardKeyDerivation;
        part rc4 : Rc4;
    }
}
