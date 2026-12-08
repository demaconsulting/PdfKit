package PdfKitCore_WritingSubsystem {
    public import PdfKitCore_ObjectSerializer::*;
    public import PdfKitCore_CrossReferenceWriter::*;
    public import PdfKitCore_ObjectStreamWriter::*;
    public import PdfKitCore_TrailerBuilder::*;
    public import PdfKitCore_DocumentWriter::*;
    public import PdfKitCore_IncrementalWriter::*;
    public import PdfKitCore_PdfSaveOptions::*;
    public import PdfKitCore_PdfSaveResult::*;
    private import SoftwareItemMetadata::*;

    part def WritingSubsystem {
        doc /* Writes the object model as PDF files, as a complete new file or as an incremental update: object syntax, cross-reference tables and streams, object streams, trailers, and file identifiers, with the public save options and a report of what was written, including the byte positions of tracked values. */

        metadata info : SoftwareInfo {
            testFiles = ("test/DemaConsulting.PdfKit.Core.Tests/Writing/WritingSubsystemTests.cs");
            designFiles = ("docs/design/pdfkit-core/writing.md");
            verificationFiles = ("docs/verification/pdfkit-core/writing.md");
            requirementFiles = ("docs/reqstream/pdfkit-core/writing.yaml");
        }

        part objectSerializer : ObjectSerializer;
        part crossReferenceWriter : CrossReferenceWriter;
        part objectStreamWriter : ObjectStreamWriter;
        part trailerBuilder : TrailerBuilder;
        part documentWriter : DocumentWriter;
        part incrementalWriter : IncrementalWriter;
        part pdfSaveOptions : PdfSaveOptions;
        part pdfSaveResult : PdfSaveResult;
    }
}