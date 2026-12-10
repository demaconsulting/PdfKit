package PdfKitCore_StructureBookkeeper {
    private import SoftwareItemMetadata::*;
    private import PdfKitCore_TreeWriter::*;
    private import PdfKitCore_PdfPage::*;
    private import PdfKitCore_PdfObject::*;
    private import PdfKitCore_PdfArray::*;
    private import PdfKitCore_PdfDictionary::*;

    part def StructureBookkeeper {
        doc /* Keeps the numbers that tie tagged content to structure elements: one parent tree key per page, form XObject, and annotation with structure from a single counter that starts after the keys of an existing parent tree, the elements of each page's and form's marked-content identifiers by position, and the pending references and painted page of a form; and writes the parent tree as a balanced number tree from the existing, annotation, and owner entries, reusing the node objects of earlier writes so that saving again does not leave nodes behind; and records the elements of an imported page's marked content under a new key, and drops the keys and owners of removed pages. */

        metadata info : SoftwareInfo {
            sourceFiles = ("src/DemaConsulting.PdfKit.Core/StructureWriting/StructureBookkeeper.cs");
            testFiles = ("test/DemaConsulting.PdfKit.Core.Tests/StructureWriting/StructureBookkeeperTests.cs");
            designFiles = ("docs/design/pdfkit-core/structure-writing/structure-bookkeeper.md");
            verificationFiles = ("docs/verification/pdfkit-core/structure-writing/structure-bookkeeper.md");
            requirementFiles = ("docs/reqstream/pdfkit-core/structure-writing/structure-bookkeeper.yaml");
        }
    }

    // Writes the parent tree as a balanced number tree
    dependency StructureBookkeeper to TreeWriter;

    // Records the page a form is painted on
    dependency StructureBookkeeper to PdfPage;

    // Holds the parent tree's pairs, element arrays, and references
    dependency StructureBookkeeper to PdfArray;
    dependency StructureBookkeeper to PdfDictionary;
    dependency StructureBookkeeper to PdfObject;
}
