package PdfKitCore_ParsingSubsystem {
    public import PdfKitCore_Lexer::*;
    public import PdfKitCore_ObjectParser::*;
    public import PdfKitCore_CrossReferenceReader::*;
    public import PdfKitCore_ObjectStreamReader::*;
    public import PdfKitCore_CrossReferenceRepair::*;
    private import SoftwareItemMetadata::*;

    part def ParsingSubsystem {
        doc /* Reads PDF object syntax, locates objects through cross-reference tables, cross-reference streams, hybrid files, incremental updates, and object streams, records revisions, and repairs damaged cross-reference data by scanning. */

        metadata info : SoftwareInfo {
            testFiles = ("test/DemaConsulting.PdfKit.Core.Tests/Parsing/ParsingSubsystemTests.cs");
            designFiles = ("docs/design/pdfkit-core/parsing.md");
            verificationFiles = ("docs/verification/pdfkit-core/parsing.md");
            requirementFiles = ("docs/reqstream/pdfkit-core/parsing.yaml");
        }

        part lexer : Lexer;
        part objectParser : ObjectParser;
        part crossReferenceReader : CrossReferenceReader;
        part objectStreamReader : ObjectStreamReader;
        part crossReferenceRepair : CrossReferenceRepair;
    }
}
