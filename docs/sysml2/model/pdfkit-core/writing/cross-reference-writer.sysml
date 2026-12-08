package PdfKitCore_CrossReferenceWriter {
    private import SoftwareItemMetadata::*;
    private import PdfKitCore_ObjectSerializer::*;
    private import PdfKitCore_CrossReferenceReader::*;
    private import PdfKitCore_PdfObject::*;
    private import PdfKitCore_PdfName::*;
    private import PdfKitCore_PdfArray::*;
    private import PdfKitCore_PdfDictionary::*;
    private import PdfKitCore_PdfStream::*;
    private import PdfKitCore_FilterPipeline::*;

    part def CrossReferenceWriter {
        doc /* Writes classic cross-reference tables with their trailer, cross-reference streams with minimal field widths, and the startxref and end-of-file lines that end a revision. */

        metadata info : SoftwareInfo {
            sourceFiles = ("src/DemaConsulting.PdfKit.Core/Writing/CrossReferenceWriter.cs");
            testFiles = ("test/DemaConsulting.PdfKit.Core.Tests/Writing/CrossReferenceWriterTests.cs");
            designFiles = ("docs/design/pdfkit-core/writing/cross-reference-writer.md");
            verificationFiles = ("docs/verification/pdfkit-core/writing/cross-reference-writer.md");
            requirementFiles = ("docs/reqstream/pdfkit-core/writing/cross-reference-writer.yaml");
        }
    }

    // Writes the trailer and the stream object, and reads the output position
    dependency CrossReferenceWriter to ObjectSerializer;

    // Reuses the cross-reference entry value type of the reader
    dependency CrossReferenceWriter to CrossReferenceReader;

    // Builds the trailer and cross-reference stream values
    dependency CrossReferenceWriter to PdfObject;
    dependency CrossReferenceWriter to PdfName;
    dependency CrossReferenceWriter to PdfArray;
    dependency CrossReferenceWriter to PdfDictionary;
    dependency CrossReferenceWriter to PdfStream;

    // Compresses the cross-reference stream data
    dependency CrossReferenceWriter to FilterPipeline;
}