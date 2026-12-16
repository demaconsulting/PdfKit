package PdfKitCore_StandardEncryptionWriter {
    private import SoftwareItemMetadata::*;
    private import PdfKitCore_StandardKeyDerivation::*;

    part def StandardEncryptionWriter {
        doc /* Builds the encryption dictionary of a document that a full save encrypts with the Standard security handler (AES-256 revision 6, AES-128 revision 4, and the legacy RC4 revisions 3 and 2): the password values, the file key of the legacy schemes, the permissions word with its reserved bits, and the crypt filters; with the public encryption options and scheme that select them. */

        metadata info : SoftwareInfo {
            sourceFiles = (
                "src/DemaConsulting.PdfKit.Core/Security/StandardEncryptionWriter.cs",
                "src/DemaConsulting.PdfKit.Core/Security/PdfEncryptionOptions.cs"
            );
            testFiles = ("test/DemaConsulting.PdfKit.Core.Tests/Security/StandardEncryptionWriterTests.cs");
            designFiles = ("docs/design/pdfkit-core/security/standard-encryption-writer.md");
            verificationFiles = ("docs/verification/pdfkit-core/security/standard-encryption-writer.md");
            requirementFiles = ("docs/reqstream/pdfkit-core/security/standard-encryption-writer.yaml");
        }
    }

    // Runs the password algorithms in the writing direction
    dependency StandardEncryptionWriter to StandardKeyDerivation;
}
