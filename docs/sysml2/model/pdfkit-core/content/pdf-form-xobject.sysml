package PdfKitCore_PdfFormXObject {
    private import SoftwareItemMetadata::*;
    private import PdfKitCore_ResourceRegistry::*;
    private import PdfKitCore_ContentWriter::*;
    private import PdfKitCore_PdfMatrix::*;
    private import PdfKitCore_PdfObject::*;
    private import PdfKitCore_PdfName::*;
    private import PdfKitCore_PdfDictionary::*;
    private import PdfKitCore_PdfArray::*;
    private import PdfKitCore_PdfStream::*;

    part def PdfFormXObject {
        doc /* The public form XObject of one document: a bounding box, matrix, optional transparency group, and its own resources, drawn once with a content builder and added to the document as a form stream when finished; with the transparency group attributes. */

        metadata info : SoftwareInfo {
            sourceFiles = (
                "src/DemaConsulting.PdfKit.Core/Content/PdfFormXObject.cs",
                "src/DemaConsulting.PdfKit.Core/Content/PdfTransparencyGroup.cs"
            );
            testFiles = ("test/DemaConsulting.PdfKit.Core.Tests/Content/PdfFormXObjectTests.cs");
            designFiles = ("docs/design/pdfkit-core/content/pdf-form-xobject.md");
            verificationFiles = ("docs/verification/pdfkit-core/content/pdf-form-xobject.md");
            requirementFiles = ("docs/reqstream/pdfkit-core/content/pdf-form-xobject.yaml");
        }
    }

    // Draws its content with a builder over its own target; qualified, because the builder imports this unit
    dependency PdfFormXObject to PdfKitCore_PdfContentBuilder::PdfContentBuilder;

    // Names its resources in its own dictionary and adds the form stream through the document cache
    dependency PdfFormXObject to ResourceRegistry;

    // Writes the color space name of a transparency group and holds the form matrix
    dependency PdfFormXObject to ContentWriter;
    dependency PdfFormXObject to PdfMatrix;

    // Holds the bounding box as a PdfRectangle; qualified, because PdfPage imports the content units
    dependency PdfFormXObject to PdfKitCore_PdfPage::PdfPage;

    // Builds the form XObject stream and its dictionary
    dependency PdfFormXObject to PdfObject;
    dependency PdfFormXObject to PdfName;
    dependency PdfFormXObject to PdfDictionary;
    dependency PdfFormXObject to PdfArray;
    dependency PdfFormXObject to PdfStream;
}
