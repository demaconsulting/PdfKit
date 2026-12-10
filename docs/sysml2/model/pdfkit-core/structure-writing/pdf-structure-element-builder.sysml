package PdfKitCore_PdfStructureElementBuilder {
    private import SoftwareItemMetadata::*;
    private import PdfKitCore_PdfStructureBuilder::*;
    private import PdfKitCore_PdfPage::*;
    private import PdfKitCore_PdfAnnotation::*;
    private import PdfKitCore_PdfObject::*;
    private import PdfKitCore_PdfName::*;
    private import PdfKitCore_PdfString::*;
    private import PdfKitCore_PdfArray::*;
    private import PdfKitCore_PdfDictionary::*;

    part def PdfStructureElementBuilder {
        doc /* One structure element being written to a tagged PDF: its type (standard, or custom through the role map), parent, and open state until it is ended or disposed; the text properties (title, language, alternate description, actual text, expansion) and identifier written as they are set; classes; attributes kept per owner as a dictionary or an array, with typed layout, table, and list helpers; child elements; and annotations as object reference kids with a parent tree key, in the order attached. Records what the caller says and keeps the count of open elements; infers no structure. */

        metadata info : SoftwareInfo {
            sourceFiles = ("src/DemaConsulting.PdfKit.Core/StructureWriting/PdfStructureElementBuilder.cs");
            testFiles = ("test/DemaConsulting.PdfKit.Core.Tests/StructureWriting/PdfStructureElementBuilderTests.cs");
            designFiles = ("docs/design/pdfkit-core/structure-writing/pdf-structure-element-builder.md");
            verificationFiles = ("docs/verification/pdfkit-core/structure-writing/pdf-structure-element-builder.md");
            requirementFiles = ("docs/reqstream/pdfkit-core/structure-writing/pdf-structure-element-builder.yaml");
        }
    }

    // Created by the builder, which also registers identifiers, checks classes, adds annotations, and counts open elements
    dependency PdfStructureElementBuilder to PdfStructureBuilder;

    // Takes the page and the annotation of an object reference kid
    dependency PdfStructureElementBuilder to PdfPage;
    dependency PdfStructureElementBuilder to PdfAnnotation;

    // Writes the element's dictionary, kids, attributes, classes, and text properties
    dependency PdfStructureElementBuilder to PdfDictionary;
    dependency PdfStructureElementBuilder to PdfArray;
    dependency PdfStructureElementBuilder to PdfName;
    dependency PdfStructureElementBuilder to PdfString;
    dependency PdfStructureElementBuilder to PdfObject;
}
