package PdfKitCore_ObjectStreamWriter {
    private import SoftwareItemMetadata::*;
    private import PdfKitCore_ObjectSerializer::*;
    private import PdfKitCore_PdfObject::*;
    private import PdfKitCore_PdfName::*;
    private import PdfKitCore_PdfDictionary::*;
    private import PdfKitCore_PdfStream::*;
    private import PdfKitCore_FilterPipeline::*;

    part def ObjectStreamWriter {
        doc /* Packs serialized objects, at most 100 at a time, into object streams with their header of object numbers and offsets. */

        metadata info : SoftwareInfo {
            sourceFiles = ("src/DemaConsulting.PdfKit.Core/Writing/ObjectStreamWriter.cs");
            testFiles = ("test/DemaConsulting.PdfKit.Core.Tests/Writing/ObjectStreamWriterTests.cs");
            designFiles = ("docs/design/pdfkit-core/writing/object-stream-writer.md");
            verificationFiles = ("docs/verification/pdfkit-core/writing/object-stream-writer.md");
            requirementFiles = ("docs/reqstream/pdfkit-core/writing/object-stream-writer.yaml");
        }
    }

    // Packs object bodies produced by the serializer
    dependency ObjectStreamWriter to ObjectSerializer;

    // Builds the object stream and its dictionary
    dependency ObjectStreamWriter to PdfObject;
    dependency ObjectStreamWriter to PdfName;
    dependency ObjectStreamWriter to PdfDictionary;
    dependency ObjectStreamWriter to PdfStream;

    // Compresses the object stream data
    dependency ObjectStreamWriter to FilterPipeline;
}