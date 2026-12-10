package PdfKitCore_PdfEncryptionInfo {
    private import SoftwareItemMetadata::*;

    part def PdfEncryptionInfo {
        doc /* The public, immutable description of a document's encryption: handler, version, revision, key length, algorithm, crypt filter methods, metadata flag, decoded permissions with the raw value, and the credential that opened the document; with the public enumerations it uses. */

        metadata info : SoftwareInfo {
            sourceFiles = ("src/DemaConsulting.PdfKit.Core/Security/PdfEncryptionInfo.cs", "src/DemaConsulting.PdfKit.Core/Security/PdfEncryptionEnums.cs");
            testFiles = ("test/DemaConsulting.PdfKit.Core.Tests/Security/PdfEncryptionInfoTests.cs");
            designFiles = ("docs/design/pdfkit-core/security/pdf-encryption-info.md");
            verificationFiles = ("docs/verification/pdfkit-core/security/pdf-encryption-info.md");
            requirementFiles = ("docs/reqstream/pdfkit-core/security/pdf-encryption-info.yaml");
        }
    }
}
