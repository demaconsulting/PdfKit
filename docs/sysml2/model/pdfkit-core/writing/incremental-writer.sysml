package PdfKitCore_IncrementalWriter {
    private import SoftwareItemMetadata::*;
    private import PdfKitCore_ObjectSerializer::*;
    private import PdfKitCore_CrossReferenceWriter::*;
    private import PdfKitCore_TrailerBuilder::*;
    private import PdfKitCore_PdfSaveOptions::*;
    private import PdfKitCore_PdfSaveResult::*;
    private import PdfKitCore_CrossReferenceReader::*;
    private import PdfKitCore_PdfObject::*;
    private import PdfKitCore_PdfName::*;
    private import PdfKitCore_PdfArray::*;
    private import PdfKitCore_PdfDictionary::*;
    private import PdfKitCore_PdfString::*;
    private import PdfKitCore_PdfException::*;

    part def IncrementalWriter {
        doc /* Performs an incremental update: writes the original file bytes unchanged, then the new and changed objects and a cross-reference section of the same kind as the original's newest section, with offsets in the original's convention and no crypt filters in the appended streams. */

        metadata info : SoftwareInfo {
            sourceFiles = (
                "src/DemaConsulting.PdfKit.Core/Writing/IncrementalWriter.cs",
                "src/DemaConsulting.PdfKit.Core/Writing/IncrementalSaveInput.cs"
            );
            testFiles = ("test/DemaConsulting.PdfKit.Core.Tests/Writing/IncrementalWriterTests.cs");
            designFiles = ("docs/design/pdfkit-core/writing/incremental-writer.md");
            verificationFiles = ("docs/verification/pdfkit-core/writing/incremental-writer.md");
            requirementFiles = ("docs/reqstream/pdfkit-core/writing/incremental-writer.yaml");
        }
    }

    // Writes the original bytes and the changed objects, and computes the digest
    dependency IncrementalWriter to ObjectSerializer;

    // Writes the new section and the end lines, with the reader's entry value type
    dependency IncrementalWriter to CrossReferenceWriter;
    dependency IncrementalWriter to CrossReferenceReader;

    // Builds the update trailer and the file identifier
    dependency IncrementalWriter to TrailerBuilder;

    // Reads the options and reports what was written
    dependency IncrementalWriter to PdfSaveOptions;
    dependency IncrementalWriter to PdfSaveResult;

    // Reads the trailer and its file identifier
    dependency IncrementalWriter to PdfObject;
    dependency IncrementalWriter to PdfName;
    dependency IncrementalWriter to PdfArray;
    dependency IncrementalWriter to PdfDictionary;
    dependency IncrementalWriter to PdfString;

    // Refuses updates of encrypted documents
    dependency IncrementalWriter to PdfException;
}