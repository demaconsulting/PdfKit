package PdfKitCore_CrossReferenceReader {
    private import SoftwareItemMetadata::*;
    private import PdfKitCore_PdfException::*;
    private import PdfKitCore_PdfObject::*;
    private import PdfKitCore_PdfName::*;
    private import PdfKitCore_PdfArray::*;
    private import PdfKitCore_PdfDictionary::*;
    private import PdfKitCore_PdfStream::*;
    private import PdfKitCore_FilterPipeline::*;
    private import PdfKitCore_Lexer::*;
    private import PdfKitCore_ObjectParser::*;

    part def CrossReferenceReader {
        doc /* Reads classic cross-reference tables, cross-reference streams, and hybrid files, follows the incremental update chain with cycle protection, and records each revision. */

        metadata info : SoftwareInfo {
            sourceFiles = (
                "src/DemaConsulting.PdfKit.Core/Parsing/CrossReferenceReader.cs",
                "src/DemaConsulting.PdfKit.Core/Parsing/CrossReferenceEntry.cs",
                "src/DemaConsulting.PdfKit.Core/Parsing/CrossReferenceSection.cs",
                "src/DemaConsulting.PdfKit.Core/Parsing/CrossReferenceTable.cs",
                "src/DemaConsulting.PdfKit.Core/Parsing/RepairReplacement.cs"
            );
            testFiles = ("test/DemaConsulting.PdfKit.Core.Tests/Parsing/CrossReferenceReaderTests.cs");
            designFiles = ("docs/design/pdfkit-core/parsing/cross-reference-reader.md");
            verificationFiles = ("docs/verification/pdfkit-core/parsing/cross-reference-reader.md");
            requirementFiles = ("docs/reqstream/pdfkit-core/parsing/cross-reference-reader.yaml");
        }
    }

    // Reads classic tables and finds startxref and the end-of-file marker
    dependency CrossReferenceReader to Lexer;

    // Parses trailers and cross-reference stream objects
    dependency CrossReferenceReader to ObjectParser;

    // Decodes cross-reference stream data
    dependency CrossReferenceReader to FilterPipeline;

    // Reads the stream and trailer entries
    dependency CrossReferenceReader to PdfStream;
    dependency CrossReferenceReader to PdfDictionary;
    dependency CrossReferenceReader to PdfArray;
    dependency CrossReferenceReader to PdfName;
    dependency CrossReferenceReader to PdfObject;

    // Reports cross-reference data that cannot be trusted
    dependency CrossReferenceReader to PdfException;
}
