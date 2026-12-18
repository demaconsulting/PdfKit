package PdfKitCore_PdfLinearization {
    private import SoftwareItemMetadata::*;
    private import PdfKitCore_PdfException::*;
    private import PdfKitCore_PdfObject::*;
    private import PdfKitCore_PdfName::*;
    private import PdfKitCore_PdfDictionary::*;
    private import PdfKitCore_PdfArray::*;
    private import PdfKitCore_CrossReferenceReader::*;
    private import PdfKitCore_Lexer::*;
    private import PdfKitCore_ObjectParser::*;
    private import PdfKitCore_ObjectStore::*;

    part def PdfLinearization {
        doc /* Reports whether a document is linearized (fast web view) and whether the linearization still holds: it finds the first indirect object after the header line (comments and white space skipped, bytes before the header tolerated), accepts it as a linearization parameter dictionary only when it has a numeric linearized entry and integer length, first page object, and page count entries, reads the version, file length, first page object number, first page index (default 0), page count, and whether the hint stream entry is an array of two or four integers, compares the recorded length with the length of the file as opened, counts the cross-reference sections of the revisions, and computes the validity as not repaired, matching length, exactly two sections, and the first-page section before the main section, without reading hint tables, never throwing for malformed data, and returning nothing for a file that is not linearized. */

        metadata info : SoftwareInfo {
            sourceFiles = (
                "src/DemaConsulting.PdfKit.Core/Document/PdfLinearization.cs",
                "src/DemaConsulting.PdfKit.Core/Document/PdfLinearization.Reader.cs"
            );
            testFiles = ("test/DemaConsulting.PdfKit.Core.Tests/Document/PdfLinearizationTests.cs");
            designFiles = ("docs/design/pdfkit-core/document/pdf-linearization.md");
            verificationFiles = ("docs/verification/pdfkit-core/document/pdf-linearization.md");
            requirementFiles = ("docs/reqstream/pdfkit-core/document/pdf-linearization.yaml");
        }
    }

    // Gives the file data, the repair state, and the revisions (the cross-reference sections) of the opened file
    dependency PdfLinearization to ObjectStore;

    // Finds the header, so that bytes before it are tolerated
    dependency PdfLinearization to CrossReferenceReader;

    // Reads the object number, generation, and keyword of the first object and parses its dictionary directly from the file data
    dependency PdfLinearization to Lexer;
    dependency PdfLinearization to ObjectParser;

    // Reads the parameters from the dictionary and the hint stream array
    dependency PdfLinearization to PdfDictionary;
    dependency PdfLinearization to PdfArray;
    dependency PdfLinearization to PdfName;
    dependency PdfLinearization to PdfObject;

    // Treats a first object that cannot be parsed as not a parameter dictionary
    dependency PdfLinearization to PdfException;
}
