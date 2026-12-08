package PdfKitCore_StandardKeyDerivation {
    private import SoftwareItemMetadata::*;
    private import PdfKitCore_PdfException::*;
    private import PdfKitCore_PdfObject::*;
    private import PdfKitCore_PdfString::*;
    private import PdfKitCore_Rc4::*;

    part def StandardKeyDerivation {
        doc /* Password encodings, file and object key derivations, and password checks of the Standard security handler, as pure functions over bytes. */

        metadata info : SoftwareInfo {
            sourceFiles = ("src/DemaConsulting.PdfKit.Core/Security/StandardKeyDerivation.cs");
            testFiles = ("test/DemaConsulting.PdfKit.Core.Tests/Security/StandardKeyDerivationTests.cs");
            designFiles = ("docs/design/pdfkit-core/security/standard-key-derivation.md");
            verificationFiles = ("docs/verification/pdfkit-core/security/standard-key-derivation.md");
            requirementFiles = ("docs/reqstream/pdfkit-core/security/standard-key-derivation.yaml");
        }
    }

    // Computes and recovers the RC4-encrypted password values
    dependency StandardKeyDerivation to Rc4;

    // Encodes revision 2 to 4 passwords with the PDFDocEncoding table
    dependency StandardKeyDerivation to PdfString;

    // Derives object keys from object identifiers
    dependency StandardKeyDerivation to PdfObject;

    // Reports a revision 6 hash that does not terminate
    dependency StandardKeyDerivation to PdfException;
}
