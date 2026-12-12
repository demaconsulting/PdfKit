package PdfKitCore_PdfOptionalContent {
    private import SoftwareItemMetadata::*;
    private import PdfKitCore_PdfException::*;
    private import PdfKitCore_PdfObject::*;
    private import PdfKitCore_PdfName::*;
    private import PdfKitCore_PdfString::*;
    private import PdfKitCore_PdfArray::*;
    private import PdfKitCore_PdfDictionary::*;
    private import PdfKitCore_NameTreeReader::*;

    part def PdfOptionalContent {
        doc /* Reads the optional content (layers) of a document from the catalog's /OCProperties into a snapshot — groups with name, intents, and typed and raw usage, the default and alternate configurations with base state, on, off, and locked lists, display order, radio button groups, and automatic states — within fixed bounds, and evaluates whether content that names a group, a membership dictionary (with its policies), or a visibility expression is visible in a context of configuration, intent, and event, treating damaged, unknown, and over-bound optional content as visible and reporting each defect as an issue without throwing. */

        metadata info : SoftwareInfo {
            sourceFiles = (
                "src/DemaConsulting.PdfKit.Core/Document/PdfOptionalContent.cs",
                "src/DemaConsulting.PdfKit.Core/Document/PdfOptionalContent.Reader.cs",
                "src/DemaConsulting.PdfKit.Core/Document/PdfOptionalContentGroup.cs",
                "src/DemaConsulting.PdfKit.Core/Document/PdfOptionalContentUsage.cs",
                "src/DemaConsulting.PdfKit.Core/Document/PdfOptionalContentConfiguration.cs",
                "src/DemaConsulting.PdfKit.Core/Document/PdfOptionalContentContext.cs",
                "src/DemaConsulting.PdfKit.Core/Document/PdfOptionalContentOrderItem.cs",
                "src/DemaConsulting.PdfKit.Core/Document/PdfOptionalContentAutoState.cs",
                "src/DemaConsulting.PdfKit.Core/Document/PdfOptionalContentEvent.cs",
                "src/DemaConsulting.PdfKit.Core/Document/PdfOptionalContentBaseState.cs"
            );
            testFiles = ("test/DemaConsulting.PdfKit.Core.Tests/Document/PdfOptionalContentTests.cs");
            designFiles = ("docs/design/pdfkit-core/document/pdf-optional-content.md");
            verificationFiles = ("docs/verification/pdfkit-core/document/pdf-optional-content.md");
            requirementFiles = ("docs/reqstream/pdfkit-core/document/pdf-optional-content.yaml");
        }
    }

    // Resolves every entry tolerantly
    dependency PdfOptionalContent to NameTreeReader;

    // Reads group, configuration, and membership dictionaries, arrays, names, strings, numbers, and references
    dependency PdfOptionalContent to PdfDictionary;
    dependency PdfOptionalContent to PdfArray;
    dependency PdfOptionalContent to PdfName;
    dependency PdfOptionalContent to PdfString;
    dependency PdfOptionalContent to PdfObject;

    // Skips entries that cannot be loaded
    dependency PdfOptionalContent to PdfException;
}
