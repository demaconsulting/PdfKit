package PdfKitCore_Rc4 {
    private import SoftwareItemMetadata::*;

    part def Rc4 {
        doc /* The RC4 stream cipher that the Standard security handler mandates for revisions 2 to 4, which .NET does not provide. */

        metadata info : SoftwareInfo {
            sourceFiles = ("src/DemaConsulting.PdfKit.Core/Security/Rc4.cs");
            testFiles = ("test/DemaConsulting.PdfKit.Core.Tests/Security/Rc4Tests.cs");
            designFiles = ("docs/design/pdfkit-core/security/rc4.md");
            verificationFiles = ("docs/verification/pdfkit-core/security/rc4.md");
            requirementFiles = ("docs/reqstream/pdfkit-core/security/rc4.yaml");
        }
    }
}
