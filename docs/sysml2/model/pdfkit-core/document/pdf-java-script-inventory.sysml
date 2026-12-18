package PdfKitCore_PdfJavaScriptInventory {
    private import SoftwareItemMetadata::*;
    private import PdfKitCore_PdfException::*;
    private import PdfKitCore_PdfObject::*;
    private import PdfKitCore_PdfName::*;
    private import PdfKitCore_PdfString::*;
    private import PdfKitCore_PdfDictionary::*;
    private import PdfKitCore_PdfArray::*;
    private import PdfKitCore_PdfStream::*;
    private import PdfKitCore_NameTreeReader::*;
    private import PdfKitCore_PdfForm::*;

    part def PdfJavaScriptInventory {
        doc /* Lists the JavaScript a document carries, statically and without running it: it reads the catalog's name tree of scripts, open action, and additional actions, the additional actions of each page, the action and additional actions of each annotation the pages list (of any subtype, so link and widget annotations are covered), and the additional actions of the form fields, follows every action along its next entry (one action or an array, with a visited set against cycles and an explicit stack), lists the actions that are JavaScript with their location kind, trigger, page index, field name, and source text decoded as a PDF text string from a string or a filtered stream and cut at a limit, within fixed bounds of scripts, source length, and work, honoring cancellation, and reporting each defect and limit as an issue without throwing, so that an empty inventory that is not truncated is a proof of no JavaScript. */

        metadata info : SoftwareInfo {
            sourceFiles = (
                "src/DemaConsulting.PdfKit.Core/Document/PdfJavaScriptInventory.cs",
                "src/DemaConsulting.PdfKit.Core/Document/PdfJavaScriptInventory.Reader.cs",
                "src/DemaConsulting.PdfKit.Core/Document/PdfJavaScript.cs",
                "src/DemaConsulting.PdfKit.Core/Document/PdfJavaScriptLocation.cs",
                "src/DemaConsulting.PdfKit.Core/Document/PdfJavaScriptInventoryOptions.cs"
            );
            testFiles = ("test/DemaConsulting.PdfKit.Core.Tests/Document/PdfJavaScriptInventoryTests.cs");
            designFiles = ("docs/design/pdfkit-core/document/pdf-java-script-inventory.md");
            verificationFiles = ("docs/verification/pdfkit-core/document/pdf-java-script-inventory.md");
            requirementFiles = ("docs/reqstream/pdfkit-core/document/pdf-java-script-inventory.yaml");
        }
    }

    // Reads the name tree of scripts and shares the tolerant resolution of values
    dependency PdfJavaScriptInventory to NameTreeReader;

    // Gives the fields, their full names, the widget lookup, and the truncated state of the form
    dependency PdfJavaScriptInventory to PdfForm;

    // Reads action, additional-action, and annotation dictionaries and arrays, and decodes the source from a string or a stream
    dependency PdfJavaScriptInventory to PdfDictionary;
    dependency PdfJavaScriptInventory to PdfArray;
    dependency PdfJavaScriptInventory to PdfStream;
    dependency PdfJavaScriptInventory to PdfString;
    dependency PdfJavaScriptInventory to PdfName;
    dependency PdfJavaScriptInventory to PdfObject;

    // Skips values that cannot be loaded and streams that cannot be decoded
    dependency PdfJavaScriptInventory to PdfException;

    // Gives the pages, their raw dictionaries, the catalog, and the resolver (the document imports this unit, so the qualified names are used here)
    dependency PdfJavaScriptInventory to PdfKitCore_PdfDocument::PdfDocument;
    dependency PdfJavaScriptInventory to PdfKitCore_PdfPage::PdfPage;
}
