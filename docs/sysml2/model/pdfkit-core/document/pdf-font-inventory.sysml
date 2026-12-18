package PdfKitCore_PdfFontInventory {
    private import SoftwareItemMetadata::*;
    private import PdfKitCore_PdfException::*;
    private import PdfKitCore_PdfObject::*;
    private import PdfKitCore_PdfName::*;
    private import PdfKitCore_PdfDictionary::*;
    private import PdfKitCore_PdfArray::*;
    private import PdfKitCore_PdfStream::*;
    private import PdfKitCore_NameTreeReader::*;
    private import PdfKitCore_PdfDocumentFont::*;
    private import PdfKitCore_PdfStandardFont::*;

    part def PdfFontInventory {
        doc /* Lists the fonts the pages of a document use, statically and without interpreting content: it walks each page's resources (inherited ones included), the form XObjects, tiling patterns, graphics state fonts and soft mask groups, and Type 3 resources they lead to, and the appearance streams of the page's annotations, reads each resource dictionary once, and for each distinct font reports its name, its kind (the subtype, and for a composite font its descendant's), whether its font program is embedded (a font file stream in the descriptor, or a Type 3 font; a standard 14 font without a font file is not embedded), whether it is a subset or a standard 14 font, its object identifier, and the ascending pages that use it, with an all-embedded summary, within fixed bounds of fonts and work, honoring cancellation, completing the embedded fonts of a created document first, and reporting each defect and limit as an issue without throwing. */

        metadata info : SoftwareInfo {
            sourceFiles = (
                "src/DemaConsulting.PdfKit.Core/Document/PdfFontInventory.cs",
                "src/DemaConsulting.PdfKit.Core/Document/PdfFontInventory.Reader.cs",
                "src/DemaConsulting.PdfKit.Core/Document/PdfFontInventoryItem.cs",
                "src/DemaConsulting.PdfKit.Core/Document/PdfFontInventoryOptions.cs"
            );
            testFiles = ("test/DemaConsulting.PdfKit.Core.Tests/Document/PdfFontInventoryTests.cs");
            designFiles = ("docs/design/pdfkit-core/document/pdf-font-inventory.md");
            verificationFiles = ("docs/verification/pdfkit-core/document/pdf-font-inventory.md");
            requirementFiles = ("docs/reqstream/pdfkit-core/document/pdf-font-inventory.yaml");
        }
    }

    // Finds the font file of a descriptor, classifies the standard 14 names, and strips the subset tag (without loading a font)
    dependency PdfFontInventory to PdfDocumentFont;
    dependency PdfFontInventory to PdfStandardFont;

    // Reads font, resource, form, pattern, and annotation dictionaries and streams
    dependency PdfFontInventory to PdfDictionary;
    dependency PdfFontInventory to PdfArray;
    dependency PdfFontInventory to PdfStream;
    dependency PdfFontInventory to PdfName;
    dependency PdfFontInventory to PdfObject;

    // Shares the tolerant resolution of values
    dependency PdfFontInventory to NameTreeReader;

    // Skips values that cannot be loaded
    dependency PdfFontInventory to PdfException;

    // Gives the pages, their resources, and the resolver, and completes created fonts (the document imports this unit, so the qualified names are used here)
    dependency PdfFontInventory to PdfKitCore_PdfDocument::PdfDocument;
    dependency PdfFontInventory to PdfKitCore_PdfPage::PdfPage;
}
