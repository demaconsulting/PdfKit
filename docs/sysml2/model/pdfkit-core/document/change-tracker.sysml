package PdfKitCore_ChangeTracker {
    private import SoftwareItemMetadata::*;
    private import PdfKitCore_PdfObject::*;
    private import PdfKitCore_PdfArray::*;
    private import PdfKitCore_PdfDictionary::*;
    private import PdfKitCore_PdfStream::*;

    part def ChangeTracker {
        doc /* Records the objects a document adds or replaces, allocates object numbers past every number of the file, discards an added object on request (without rewinding the numbers, so that the objects of a failed drawing callback are not saved), and finds the loaded objects whose direct value was edited in place, which together are the changes an incremental save writes. */

        metadata info : SoftwareInfo {
            sourceFiles = ("src/DemaConsulting.PdfKit.Core/Document/ChangeTracker.cs");
            testFiles = ("test/DemaConsulting.PdfKit.Core.Tests/Document/ChangeTrackerTests.cs");
            designFiles = ("docs/design/pdfkit-core/document/change-tracker.md");
            verificationFiles = ("docs/verification/pdfkit-core/document/change-tracker.md");
            requirementFiles = ("docs/reqstream/pdfkit-core/document/change-tracker.yaml");
        }
    }

    // Reads and clears the modification flags of the containers in an object's direct value
    dependency ChangeTracker to PdfArray;
    dependency ChangeTracker to PdfDictionary;

    // Walks stream dictionaries and records object-model values by identity
    dependency ChangeTracker to PdfStream;
    dependency ChangeTracker to PdfObject;
}