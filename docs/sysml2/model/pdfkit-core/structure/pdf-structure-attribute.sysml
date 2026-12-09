package PdfKitCore_PdfStructureAttribute {
    private import SoftwareItemMetadata::*;
    private import PdfKitCore_StructureRoleMap::*;
    private import PdfKitCore_NameTreeReader::*;
    private import PdfKitCore_PdfPage::*;
    private import PdfKitCore_PdfObject::*;
    private import PdfKitCore_PdfName::*;
    private import PdfKitCore_PdfString::*;
    private import PdfKitCore_PdfArray::*;
    private import PdfKitCore_PdfDictionary::*;
    private import PdfKitCore_PdfStream::*;

    part def PdfStructureAttribute {
        doc /* The public attribute object of a structure element with its owner, namespace, dictionary, revision, and class, and the internal reader of an element's own attribute objects (a dictionary, a stream, or an array with revision numbers), its class names, and the classes of the class map, each class read once within the node budget, shared, attached once per element however often named, and its standard attributes indexed by owner and key, and of the standard table, list, and layout attributes with their defaults (each header cell identifier entry charged to the node budget, once per array), malformed values reported once per element. */

        metadata info : SoftwareInfo {
            sourceFiles = (
                "src/DemaConsulting.PdfKit.Core/Structure/PdfStructureAttribute.cs",
                "src/DemaConsulting.PdfKit.Core/Structure/StructureAttributeReader.cs"
            );
            testFiles = ("test/DemaConsulting.PdfKit.Core.Tests/Structure/PdfStructureAttributeTests.cs");
            designFiles = ("docs/design/pdfkit-core/structure/pdf-structure-attribute.md");
            verificationFiles = ("docs/verification/pdfkit-core/structure/pdf-structure-attribute.md");
            requirementFiles = ("docs/reqstream/pdfkit-core/structure/pdf-structure-attribute.yaml");
        }
    }

    // Fills the attributes and standard attribute values of the elements being read, charging the read's node budget
    // and reporting its issues (qualified names: both units depend on this one)
    dependency PdfStructureAttribute to PdfKitCore_PdfStructureElement::PdfStructureElement;
    dependency PdfStructureAttribute to PdfKitCore_PdfStructureTree::PdfStructureTree;

    // Attaches the namespace of namespace-owned attribute objects
    dependency PdfStructureAttribute to StructureRoleMap;

    // Reads attribute dictionaries, streams, class map values, and standard values, resolving them tolerantly
    dependency PdfStructureAttribute to PdfDictionary;
    dependency PdfStructureAttribute to PdfStream;
    dependency PdfStructureAttribute to PdfArray;
    dependency PdfStructureAttribute to PdfName;
    dependency PdfStructureAttribute to PdfString;
    dependency PdfStructureAttribute to PdfObject;
    dependency PdfStructureAttribute to NameTreeReader;

    // Reads the layout bounding box as a rectangle
    dependency PdfStructureAttribute to PdfPage;
}
