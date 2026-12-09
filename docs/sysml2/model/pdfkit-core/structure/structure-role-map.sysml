package PdfKitCore_StructureRoleMap {
    private import SoftwareItemMetadata::*;
    private import PdfKitCore_NameTreeReader::*;
    private import PdfKitCore_PdfObject::*;
    private import PdfKitCore_PdfName::*;
    private import PdfKitCore_PdfString::*;
    private import PdfKitCore_PdfArray::*;
    private import PdfKitCore_PdfDictionary::*;

    part def StructureRoleMap {
        doc /* Resolves structure types to standard structure types: the PDF 1.7 and PDF 2.0 standard type sets with numbered heading levels, the role map of the structure tree root followed from type to type, the role maps of PDF 2.0 namespaces to a type of the PDF 1.7 namespace or to a type and namespace, chains that repeat or exceed 32 mappings cut as cycles, and every type and namespace resolved once; with the public structure namespace type. */

        metadata info : SoftwareInfo {
            sourceFiles = (
                "src/DemaConsulting.PdfKit.Core/Structure/StructureRoleMap.cs",
                "src/DemaConsulting.PdfKit.Core/Structure/PdfStructureNamespace.cs"
            );
            testFiles = ("test/DemaConsulting.PdfKit.Core.Tests/Structure/StructureRoleMapTests.cs");
            designFiles = ("docs/design/pdfkit-core/structure/structure-role-map.md");
            verificationFiles = ("docs/verification/pdfkit-core/structure/structure-role-map.md");
            requirementFiles = ("docs/reqstream/pdfkit-core/structure/structure-role-map.yaml");
        }
    }

    // Reads the role maps and namespace dictionaries and their name and array values
    dependency StructureRoleMap to PdfDictionary;
    dependency StructureRoleMap to PdfArray;
    dependency StructureRoleMap to PdfName;
    dependency StructureRoleMap to PdfString;
    dependency StructureRoleMap to PdfObject;

    // Resolves role map values tolerantly
    dependency StructureRoleMap to NameTreeReader;
}
