package PdfKitCore_PdfNamedDestinationBuilder {
    private import SoftwareItemMetadata::*;
    private import PdfKitCore_PdfException::*;
    private import PdfKitCore_PdfObject::*;
    private import PdfKitCore_PdfString::*;
    private import PdfKitCore_PdfArray::*;
    private import PdfKitCore_NameTreeReader::*;
    private import PdfKitCore_TreeWriter::*;
    private import PdfKitCore_PdfAction::*;

    part def PdfNamedDestinationBuilder {
        doc /* Registers named destinations (a name, written as a text string, for an explicit destination of a page of the document), writes them into the catalog's names tree for destinations in ascending byte order when the document is saved or a named destination is looked up, as a single node or a balanced tree of nodes of at most 32 names, merged with the names the document already has and reusing the objects of earlier writes, and refuses missing, empty, too long, and duplicate names, named destinations as values, and pages of other documents. */

        metadata info : SoftwareInfo {
            sourceFiles = ("src/DemaConsulting.PdfKit.Core/Document/PdfNamedDestinationBuilder.cs");
            testFiles = ("test/DemaConsulting.PdfKit.Core.Tests/Document/PdfNamedDestinationBuilderTests.cs");
            designFiles = ("docs/design/pdfkit-core/document/pdf-named-destination-builder.md");
            verificationFiles = ("docs/verification/pdfkit-core/document/pdf-named-destination-builder.md");
            requirementFiles = ("docs/reqstream/pdfkit-core/document/pdf-named-destination-builder.yaml");
        }
    }

    // Writes the merged name tree and checks whether a name is already registered
    dependency PdfNamedDestinationBuilder to TreeWriter;
    dependency PdfNamedDestinationBuilder to NameTreeReader;

    // Describes, validates, and encodes the destinations and names it registers
    dependency PdfNamedDestinationBuilder to PdfAction;

    // Writes destination arrays and name strings
    dependency PdfNamedDestinationBuilder to PdfArray;
    dependency PdfNamedDestinationBuilder to PdfString;
    dependency PdfNamedDestinationBuilder to PdfObject;

    // Reads the catalog and adds objects (the document imports this unit, so the qualified name is used here)
    dependency PdfNamedDestinationBuilder to PdfKitCore_PdfDocument::PdfDocument;

    // Fails when the catalog cannot be loaded
    dependency PdfNamedDestinationBuilder to PdfException;
}
