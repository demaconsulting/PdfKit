package PdfKitCore_PdfOutline {
    private import SoftwareItemMetadata::*;
    private import PdfKitCore_PdfException::*;
    private import PdfKitCore_PdfObject::*;
    private import PdfKitCore_PdfName::*;
    private import PdfKitCore_PdfString::*;
    private import PdfKitCore_PdfDictionary::*;
    private import PdfKitCore_NameTreeReader::*;
    private import PdfKitCore_PdfForm::*;
    private import PdfKitCore_PdfEmbeddedFiles::*;
    private import PdfKitCore_PdfAction::*;

    part def PdfOutline {
        doc /* Reads the outline (bookmarks) of a document into a snapshot tree of items, each with its title decoded as a text string, level, children, resolved destination (its destination, or that of a go-to action), action, open state, color, and bold and italic style, enumerates the items depth first in pre-order, follows the first and next links once per item so that cycles and shared items end a list, keeps at most 100,000 items, 64 levels, and 4,096 characters per title, and reports each defect and limit as an issue without throwing; and writes an outline built with the outline builder (titles as text strings, destinations, open state, color, and style, with the parent, previous, next, first, last, and count entries) into the catalog, appended to an existing outline or replacing it, reusing its objects on repeated saves. */

        metadata info : SoftwareInfo {
            sourceFiles = (
                "src/DemaConsulting.PdfKit.Core/Document/PdfOutline.cs",
                "src/DemaConsulting.PdfKit.Core/Document/PdfOutline.Reader.cs",
                "src/DemaConsulting.PdfKit.Core/Document/PdfOutlineItem.cs",
                "src/DemaConsulting.PdfKit.Core/Document/PdfOutlineItemStyles.cs",
                "src/DemaConsulting.PdfKit.Core/Document/PdfOutlineBuilder.cs",
                "src/DemaConsulting.PdfKit.Core/Document/PdfOutlineItemBuilder.cs"
            );
            testFiles = (
                "test/DemaConsulting.PdfKit.Core.Tests/Document/PdfOutlineTests.cs",
                "test/DemaConsulting.PdfKit.Core.Tests/Document/PdfOutlineBuilderTests.cs"
            );
            designFiles = ("docs/design/pdfkit-core/document/pdf-outline.md");
            verificationFiles = ("docs/verification/pdfkit-core/document/pdf-outline.md");
            requirementFiles = ("docs/reqstream/pdfkit-core/document/pdf-outline.yaml");
        }
    }

    // Resolves every link and entry tolerantly
    dependency PdfOutline to NameTreeReader;

    // Reads item dictionaries, names, and strings
    dependency PdfOutline to PdfDictionary;
    dependency PdfOutline to PdfName;
    dependency PdfOutline to PdfString;
    dependency PdfOutline to PdfObject;

    // Skips entries that cannot be loaded
    dependency PdfOutline to PdfException;

    // Shares the tolerant, resolved entry read and the text cut
    dependency PdfOutline to PdfForm;
    dependency PdfOutline to PdfEmbeddedFiles;

    // Reads the action and the destination of each item as links do
    dependency PdfOutline to PdfAction;

    // Resolves references, destinations, and pages (the document imports this unit, so the qualified name is used here)
    dependency PdfOutline to PdfKitCore_PdfDocument::PdfDocument;

    // Reports the defects and limits it meets as extraction issues (the unit owning the issue type; the qualified name avoids a cyclic import)
    dependency PdfOutline to PdfKitCore_PdfTextExtractor::PdfTextExtractor;
}
