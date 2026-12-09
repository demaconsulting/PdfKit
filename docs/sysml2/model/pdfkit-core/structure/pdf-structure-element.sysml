package PdfKitCore_PdfStructureElement {
    private import SoftwareItemMetadata::*;
    private import PdfKitCore_PdfStructureAttribute::*;
    private import PdfKitCore_StructureRoleMap::*;
    private import PdfKitCore_PdfPage::*;
    private import PdfKitCore_PdfObject::*;
    private import PdfKitCore_PdfName::*;
    private import PdfKitCore_PdfString::*;
    private import PdfKitCore_PdfDictionary::*;
    private import PdfKitCore_PdfStream::*;

    part def PdfStructureElement {
        doc /* The public nodes of a structure tree: the structure element with its dictionary, identifier, written and standard type, heading level, namespace, depth, kids in order, properties (identifier, title, language, alternate description, replacement text, expansion), inherited page and effective language, class names, attributes (own before classes, as a view over shared class lists) with attribute lookup by owner and key, and typed standard table, list, and layout attributes; the marked-content reference (an MCID or a reference dictionary with page, stream, and stream owner); and the object reference (with the referenced object). */

        metadata info : SoftwareInfo {
            sourceFiles = (
                "src/DemaConsulting.PdfKit.Core/Structure/PdfStructureNode.cs",
                "src/DemaConsulting.PdfKit.Core/Structure/PdfStructureElement.cs",
                "src/DemaConsulting.PdfKit.Core/Structure/PdfMarkedContentReference.cs",
                "src/DemaConsulting.PdfKit.Core/Structure/PdfObjectReference.cs"
            );
            testFiles = ("test/DemaConsulting.PdfKit.Core.Tests/Structure/PdfStructureElementTests.cs");
            designFiles = ("docs/design/pdfkit-core/structure/pdf-structure-element.md");
            verificationFiles = ("docs/verification/pdfkit-core/structure/pdf-structure-element.md");
            requirementFiles = ("docs/reqstream/pdfkit-core/structure/pdf-structure-element.yaml");
        }
    }

    // Holds the element's attribute objects and classes and looks attributes up in them
    dependency PdfStructureElement to PdfStructureAttribute;

    // Gives the heading level of the standard type and the element's namespace
    dependency PdfStructureElement to StructureRoleMap;

    // Nodes refer to their page, dictionaries, streams, identifiers, and values
    dependency PdfStructureElement to PdfPage;
    dependency PdfStructureElement to PdfDictionary;
    dependency PdfStructureElement to PdfStream;
    dependency PdfStructureElement to PdfName;
    dependency PdfStructureElement to PdfString;
    dependency PdfStructureElement to PdfObject;
}
