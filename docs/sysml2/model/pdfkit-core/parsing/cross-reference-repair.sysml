package PdfKitCore_CrossReferenceRepair {
    private import SoftwareItemMetadata::*;
    private import PdfKitCore_PdfException::*;
    private import PdfKitCore_PdfObject::*;
    private import PdfKitCore_PdfName::*;
    private import PdfKitCore_PdfDictionary::*;
    private import PdfKitCore_PdfStream::*;
    private import PdfKitCore_Lexer::*;
    private import PdfKitCore_ObjectParser::*;
    private import PdfKitCore_ObjectStreamReader::*;
    private import PdfKitCore_CrossReferenceReader::*;

    part def CrossReferenceRepair {
        doc /* Rebuilds the cross-reference data of a damaged file by scanning it token by token for objects, trailers, and object streams, and merges a usable trailer (encryption only from the trailer that names the root). */

        metadata info : SoftwareInfo {
            sourceFiles = ("src/DemaConsulting.PdfKit.Core/Parsing/CrossReferenceRepair.cs");
            testFiles = ("test/DemaConsulting.PdfKit.Core.Tests/Parsing/CrossReferenceRepairTests.cs");
            designFiles = ("docs/design/pdfkit-core/parsing/cross-reference-repair.md");
            verificationFiles = ("docs/verification/pdfkit-core/parsing/cross-reference-repair.md");
            requirementFiles = ("docs/reqstream/pdfkit-core/parsing/cross-reference-repair.yaml");
        }
    }

    // Reads the bytes between objects by byte class (whitespace, delimiter, regular)
    dependency CrossReferenceRepair to Lexer;

    // Parses every object and trailer found
    dependency CrossReferenceRepair to ObjectParser;

    // Adds the objects of the object streams found
    dependency CrossReferenceRepair to ObjectStreamReader;

    // Produces the same table type as the reader
    dependency CrossReferenceRepair to CrossReferenceReader;

    // Classifies objects and builds the trailer
    dependency CrossReferenceRepair to PdfStream;
    dependency CrossReferenceRepair to PdfDictionary;
    dependency CrossReferenceRepair to PdfName;
    dependency CrossReferenceRepair to PdfObject;

    // Reports a file without any object
    dependency CrossReferenceRepair to PdfException;
}
