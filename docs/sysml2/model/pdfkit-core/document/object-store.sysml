package PdfKitCore_ObjectStore {
    private import SoftwareItemMetadata::*;
    private import PdfKitCore_PdfException::*;
    private import PdfKitCore_PdfObject::*;
    private import PdfKitCore_PdfName::*;
    private import PdfKitCore_PdfDictionary::*;
    private import PdfKitCore_PdfStream::*;
    private import PdfKitCore_Lexer::*;
    private import PdfKitCore_ObjectParser::*;
    private import PdfKitCore_CrossReferenceReader::*;
    private import PdfKitCore_CrossReferenceRepair::*;
    private import PdfKitCore_ObjectStreamReader::*;
    private import PdfKitCore_StandardSecurityHandler::*;
    private import PdfKitCore_ChangeTracker::*;

    part def ObjectStore {
        doc /* Reads or rebuilds the cross-reference table, authenticates the password, and loads, decrypts, and caches indirect objects, with object streams, a per-object repair fallback, generation checks, a guard against objects needed while they load, nested more than 32 loads deep, or beyond the remaining stack, remembered failures of damaged objects, a least-recently-used cache of object streams within a byte budget, a document-wide limit on object stream decoding, and a document-wide budget for parsed values. */

        metadata info : SoftwareInfo {
            sourceFiles = (
                "src/DemaConsulting.PdfKit.Core/Document/ObjectStore.cs",
                "src/DemaConsulting.PdfKit.Core/Document/ObjectStore.RootFallback.cs"
            );
            testFiles = ("test/DemaConsulting.PdfKit.Core.Tests/Document/ObjectStoreTests.cs");
            designFiles = ("docs/design/pdfkit-core/document/object-store.md");
            verificationFiles = ("docs/verification/pdfkit-core/document/object-store.md");
            requirementFiles = ("docs/reqstream/pdfkit-core/document/object-store.yaml");
        }
    }

    // Reads the cross-reference data, or rebuilds it by scanning
    dependency ObjectStore to CrossReferenceReader;
    dependency ObjectStore to CrossReferenceRepair;

    // Parses indirect objects at their offsets and inside object streams
    dependency ObjectStore to Lexer;
    dependency ObjectStore to ObjectParser;
    dependency ObjectStore to ObjectStreamReader;

    // Authenticates the password and decrypts loaded objects
    dependency ObjectStore to StandardSecurityHandler;

    // Clears the modification flags of each object as it is cached, so loading never counts as an edit
    dependency ObjectStore to ChangeTracker;

    // Caches and returns object-model values
    dependency ObjectStore to PdfObject;
    dependency ObjectStore to PdfDictionary;
    dependency ObjectStore to PdfStream;
    dependency ObjectStore to PdfName;

    // Reports objects that cannot be read
    dependency ObjectStore to PdfException;
}
