package PdfKitCore_PdfSoftMaskDefinition {
    private import SoftwareItemMetadata::*;
    private import PdfKitCore_PdfObject::*;
    private import PdfKitCore_PdfName::*;
    private import PdfKitCore_PdfDictionary::*;
    private import PdfKitCore_PdfArray::*;
    private import PdfKitCore_PdfStream::*;

    part def PdfSoftMaskDefinition {
        doc /* The public soft mask of the graphics state, independent of any document: an alpha or luminosity mask whose transparency group is drawn by a content callback, or the mask that clears the mask in effect, with its options (group color space and backdrop color); builds the isolated transparency group form of the mask and the soft-mask entry of the graphics state parameter dictionary. */

        metadata info : SoftwareInfo {
            sourceFiles = (
                "src/DemaConsulting.PdfKit.Core/Content/PdfSoftMaskDefinition.cs",
                "src/DemaConsulting.PdfKit.Core/Content/PdfSoftMaskOptions.cs"
            );
            testFiles = ("test/DemaConsulting.PdfKit.Core.Tests/Content/PdfSoftMaskDefinitionTests.cs");
            designFiles = ("docs/design/pdfkit-core/content/pdf-soft-mask-definition.md");
            verificationFiles = ("docs/verification/pdfkit-core/content/pdf-soft-mask-definition.md");
            requirementFiles = ("docs/reqstream/pdfkit-core/content/pdf-soft-mask-definition.yaml");
        }
    }

    // Draws the mask group with a builder passed to the callback; qualified, because the builder imports the registry that imports this unit
    dependency PdfSoftMaskDefinition to PdfKitCore_PdfContentBuilder::PdfContentBuilder;

    // Writes the group attributes of the mask group form; qualified, because the form imports the registry that imports this unit
    dependency PdfSoftMaskDefinition to PdfKitCore_PdfFormXObject::PdfFormXObject;

    // Reuses the public soft mask subtype enumeration of the interpreter; qualified, because the graphics state imports the builder
    dependency PdfSoftMaskDefinition to PdfKitCore_PdfGraphicsState::PdfGraphicsState;

    // Holds the bounding box of the group as a PdfRectangle; qualified, because PdfPage imports the content units
    dependency PdfSoftMaskDefinition to PdfKitCore_PdfPage::PdfPage;

    // Builds the group form stream and the soft-mask dictionary
    dependency PdfSoftMaskDefinition to PdfObject;
    dependency PdfSoftMaskDefinition to PdfName;
    dependency PdfSoftMaskDefinition to PdfDictionary;
    dependency PdfSoftMaskDefinition to PdfArray;
    dependency PdfSoftMaskDefinition to PdfStream;
}
