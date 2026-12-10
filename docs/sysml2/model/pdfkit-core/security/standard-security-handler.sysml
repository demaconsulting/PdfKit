package PdfKitCore_StandardSecurityHandler {
    private import SoftwareItemMetadata::*;
    private import PdfKitCore_PdfException::*;
    private import PdfKitCore_PdfObject::*;
    private import PdfKitCore_PdfName::*;
    private import PdfKitCore_PdfString::*;
    private import PdfKitCore_PdfArray::*;
    private import PdfKitCore_PdfDictionary::*;
    private import PdfKitCore_PdfStream::*;
    private import PdfKitCore_StandardKeyDerivation::*;
    private import PdfKitCore_Rc4::*;
    private import PdfKitCore_PdfEncryptionInfo::*;

    part def StandardSecurityHandler {
        doc /* Reads the encryption dictionary, authenticates the owner or user password, and decrypts the strings and streams of indirect objects with the crypt filter that applies to each, leaving exempt objects in the clear. */

        metadata info : SoftwareInfo {
            sourceFiles = ("src/DemaConsulting.PdfKit.Core/Security/StandardSecurityHandler.cs");
            testFiles = ("test/DemaConsulting.PdfKit.Core.Tests/Security/StandardSecurityHandlerTests.cs");
            designFiles = ("docs/design/pdfkit-core/security/standard-security-handler.md");
            verificationFiles = ("docs/verification/pdfkit-core/security/standard-security-handler.md");
            requirementFiles = ("docs/reqstream/pdfkit-core/security/standard-security-handler.yaml");
        }
    }

    // Encodes passwords, derives keys, and checks passwords
    dependency StandardSecurityHandler to StandardKeyDerivation;

    // Creates the public description of the encryption it authenticated
    dependency StandardSecurityHandler to PdfEncryptionInfo;

    // Decrypts RC4 strings and streams
    dependency StandardSecurityHandler to Rc4;

    // Reads the encryption dictionary and rebuilds decrypted values
    dependency StandardSecurityHandler to PdfDictionary;
    dependency StandardSecurityHandler to PdfArray;
    dependency StandardSecurityHandler to PdfName;
    dependency StandardSecurityHandler to PdfString;
    dependency StandardSecurityHandler to PdfStream;
    dependency StandardSecurityHandler to PdfObject;

    // Reports wrong passwords, unsupported handlers, and malformed dictionaries
    dependency StandardSecurityHandler to PdfException;
}
