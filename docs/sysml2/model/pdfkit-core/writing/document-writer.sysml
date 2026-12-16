package PdfKitCore_DocumentWriter {
    private import SoftwareItemMetadata::*;
    private import PdfKitCore_ObjectSerializer::*;
    private import PdfKitCore_CrossReferenceWriter::*;
    private import PdfKitCore_ObjectStreamWriter::*;
    private import PdfKitCore_TrailerBuilder::*;
    private import PdfKitCore_PdfSaveOptions::*;
    private import PdfKitCore_PdfSaveResult::*;
    private import PdfKitCore_CrossReferenceReader::*;
    private import PdfKitCore_PdfObject::*;
    private import PdfKitCore_PdfName::*;
    private import PdfKitCore_PdfArray::*;
    private import PdfKitCore_PdfDictionary::*;
    private import PdfKitCore_PdfStream::*;
    private import PdfKitCore_PdfException::*;
    private import PdfKitCore_StandardEncryptionWriter::*;
    private import PdfKitCore_StandardSecurityHandler::*;

    part def DocumentWriter {
        doc /* Performs a full save: writes the objects reachable from the catalog and the document information (held as an object or directly in the trailer) as a complete new file, renumbered densely, with a classic table or a cross-reference stream and optional object streams, refusing encrypted documents unless a decrypted copy or new encryption is requested, writing no stored crypt filters, and, on request, writing the encryption dictionary and an identifier known before the first object and encrypting every object through the serializer. */

        metadata info : SoftwareInfo {
            sourceFiles = (
                "src/DemaConsulting.PdfKit.Core/Writing/DocumentWriter.cs",
                "src/DemaConsulting.PdfKit.Core/Writing/FullSaveInput.cs"
            );
            testFiles = (
                "test/DemaConsulting.PdfKit.Core.Tests/Writing/DocumentWriterTests.cs",
                "test/DemaConsulting.PdfKit.Core.Tests/Writing/DocumentWriterEncryptionTests.cs"
            );
            designFiles = ("docs/design/pdfkit-core/writing/document-writer.md");
            verificationFiles = ("docs/verification/pdfkit-core/writing/document-writer.md");
            requirementFiles = ("docs/reqstream/pdfkit-core/writing/document-writer.yaml");
        }
    }

    // Writes the header, the objects with remapped references, and computes the digest
    dependency DocumentWriter to ObjectSerializer;

    // Writes the cross-reference section and the end lines, with the reader's entry value type
    dependency DocumentWriter to CrossReferenceWriter;
    dependency DocumentWriter to CrossReferenceReader;

    // Packs objects into object streams on request
    dependency DocumentWriter to ObjectStreamWriter;

    // Builds the trailer and the file identifier
    dependency DocumentWriter to TrailerBuilder;

    // Reads the options and reports what was written
    dependency DocumentWriter to PdfSaveOptions;
    dependency DocumentWriter to PdfSaveResult;

    // Reads the objects to find what is reachable
    dependency DocumentWriter to PdfObject;
    dependency DocumentWriter to PdfName;
    dependency DocumentWriter to PdfArray;
    dependency DocumentWriter to PdfDictionary;
    dependency DocumentWriter to PdfStream;

    // Builds the encryption dictionary and the handler that encrypts the objects of an encrypted save
    dependency DocumentWriter to StandardEncryptionWriter;
    dependency DocumentWriter to StandardSecurityHandler;

    // Reports a missing catalog and refuses encrypted documents
    dependency DocumentWriter to PdfException;
}