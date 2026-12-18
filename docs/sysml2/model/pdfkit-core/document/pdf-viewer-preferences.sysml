package PdfKitCore_PdfViewerPreferences {
    private import SoftwareItemMetadata::*;
    private import PdfKitCore_PdfException::*;
    private import PdfKitCore_PdfObject::*;
    private import PdfKitCore_PdfName::*;
    private import PdfKitCore_PdfDictionary::*;
    private import PdfKitCore_PdfArray::*;

    part def PdfViewerPreferences {
        doc /* Gives typed, nullable, writable access to the viewer preferences of a document as a live view of the catalog's viewer preferences dictionary: it reads the toggles for the toolbar, menu bar, window controls, window fitting and centering, title display, and paper tray; the page mode after full screen, reading direction, and the page boxes to view, clip, and print; the print scaling, duplex mode, and number of copies; the page ranges as zero-based inclusive ranges; and whether the print scaling is enforced, resolving indirect values and reading anything absent, of the wrong type, or unknown as nothing, with one warning per unusable entry and one for a catalog entry that is not a dictionary; and writes each entry with the name or type the specification gives, creating a direct dictionary when there is none, editing an existing direct or indirect dictionary in place so that full and incremental saves keep the change, removing an entry and an emptied dictionary for null, and refusing values that cannot be written. Also reads and writes the page layout and page mode of the catalog as enumerations that default to a single page and no panel. */

        metadata info : SoftwareInfo {
            sourceFiles = (
                "src/DemaConsulting.PdfKit.Core/Document/PdfViewerPreferences.cs",
                "src/DemaConsulting.PdfKit.Core/Document/PdfViewerPreferences.Entries.cs",
                "src/DemaConsulting.PdfKit.Core/Document/PdfPageLayout.cs",
                "src/DemaConsulting.PdfKit.Core/Document/PdfPageMode.cs",
                "src/DemaConsulting.PdfKit.Core/Document/PdfNonFullScreenPageMode.cs",
                "src/DemaConsulting.PdfKit.Core/Document/PdfReadingDirection.cs",
                "src/DemaConsulting.PdfKit.Core/Document/PdfPageBox.cs",
                "src/DemaConsulting.PdfKit.Core/Document/PdfPrintScaling.cs",
                "src/DemaConsulting.PdfKit.Core/Document/PdfDuplexMode.cs",
                "src/DemaConsulting.PdfKit.Core/Document/PdfPageRange.cs"
            );
            testFiles = ("test/DemaConsulting.PdfKit.Core.Tests/Document/PdfViewerPreferencesTests.cs");
            designFiles = ("docs/design/pdfkit-core/document/pdf-viewer-preferences.md");
            verificationFiles = ("docs/verification/pdfkit-core/document/pdf-viewer-preferences.md");
            requirementFiles = ("docs/reqstream/pdfkit-core/document/pdf-viewer-preferences.yaml");
        }
    }

    // Reads and edits the viewer preferences dictionary in place, so that saves write the change
    dependency PdfViewerPreferences to PdfDictionary;
    dependency PdfViewerPreferences to PdfArray;
    dependency PdfViewerPreferences to PdfName;
    dependency PdfViewerPreferences to PdfObject;

    // Treats a catalog or an entry that cannot be loaded as absent
    dependency PdfViewerPreferences to PdfException;

    // Resolves references, finds the catalog, and refuses a disposed document (the document imports this unit, so the qualified name is used here)
    dependency PdfViewerPreferences to PdfKitCore_PdfDocument::PdfDocument;

    // Reports the unusable entries as metadata issues (the unit owning the issue type; the qualified name avoids a cyclic import)
    dependency PdfViewerPreferences to PdfKitCore_PdfTextExtractor::PdfTextExtractor;
}
