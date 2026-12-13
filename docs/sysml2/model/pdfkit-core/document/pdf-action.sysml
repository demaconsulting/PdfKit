package PdfKitCore_PdfAction {
    private import SoftwareItemMetadata::*;
    private import PdfKitCore_PdfException::*;
    private import PdfKitCore_PdfObject::*;
    private import PdfKitCore_PdfName::*;
    private import PdfKitCore_PdfString::*;
    private import PdfKitCore_PdfArray::*;
    private import PdfKitCore_PdfDictionary::*;
    private import PdfKitCore_PdfDocument::*;
    private import PdfKitCore_NameTreeReader::*;

    part def PdfAction {
        doc /* Reads the actions of links into typed snapshots (URI addresses decoded from ASCII, UTF-8, or text strings; go-to destinations; remote go-to and launch file specifications and names as written; named commands; other types generically) and destinations of every view type with their parameters, resolved to page indexes through the document's page list and named destinations, reporting unresolvable ones without throwing; and describes the destinations to write (a page with any view, or a name) and writes them as the explicit arrays and name strings the reader reads back. */

        metadata info : SoftwareInfo {
            sourceFiles = (
                "src/DemaConsulting.PdfKit.Core/Document/PdfAction.cs",
                "src/DemaConsulting.PdfKit.Core/Document/PdfDestination.cs",
                "src/DemaConsulting.PdfKit.Core/Document/PdfDestinationKind.cs",
                "src/DemaConsulting.PdfKit.Core/Document/PdfDestinationTarget.cs"
            );
            testFiles = (
                "test/DemaConsulting.PdfKit.Core.Tests/Document/PdfActionTests.cs",
                "test/DemaConsulting.PdfKit.Core.Tests/Document/PdfDestinationTargetTests.cs"
            );
            designFiles = ("docs/design/pdfkit-core/document/pdf-action.md");
            verificationFiles = ("docs/verification/pdfkit-core/document/pdf-action.md");
            requirementFiles = ("docs/reqstream/pdfkit-core/document/pdf-action.yaml");
        }
    }

    // Finds the target page's index and the value of a named destination
    dependency PdfAction to PdfDocument;

    // Resolves every entry tolerantly
    dependency PdfAction to NameTreeReader;

    // Reads action and destination dictionaries, arrays, names, strings, numbers, and references
    dependency PdfAction to PdfDictionary;
    dependency PdfAction to PdfArray;
    dependency PdfAction to PdfName;
    dependency PdfAction to PdfString;
    dependency PdfAction to PdfObject;

    // Treats a damaged page tree or catalog as an unresolved destination
    dependency PdfAction to PdfException;
}