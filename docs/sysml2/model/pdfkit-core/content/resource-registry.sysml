package PdfKitCore_ResourceRegistry {
    private import SoftwareItemMetadata::*;
    private import PdfKitCore_PdfExtGState::*;
    private import PdfKitCore_PdfSoftMaskDefinition::*;
    private import PdfKitCore_PdfShading::*;
    private import PdfKitCore_PdfTilingPattern::*;
    private import PdfKitCore_PdfFont::*;
    private import PdfKitCore_PdfImage::*;
    private import PdfKitCore_PdfObject::*;
    private import PdfKitCore_PdfName::*;
    private import PdfKitCore_PdfDictionary::*;

    part def ResourceRegistry {
        doc /* Names resource references uniquely per category (fonts, XObjects, graphics states, patterns, shadings) in the resource dictionary of a page or form, reusing existing names and never overwriting them, keeps the per-document cache that adds each font, image, graphics state, shading, and shading pattern to a document once, draws the transparency group of each soft mask and the cell of each tiling pattern once per document as a transaction (when the callback fails, the objects it added, through a discard callback that the document supplies, and the cache entries it made, nested ones included, are rolled back), and completes the document's fonts, in first-use order, when the document asks for its final objects, and provides the content target for streams that are neither pages nor forms of the caller. */

        metadata info : SoftwareInfo {
            sourceFiles = (
                "src/DemaConsulting.PdfKit.Core/Content/ResourceRegistry.cs",
                "src/DemaConsulting.PdfKit.Core/Content/DocumentResourceCache.cs",
                "src/DemaConsulting.PdfKit.Core/Content/StreamContentTarget.cs"
            );
            testFiles = ("test/DemaConsulting.PdfKit.Core.Tests/Content/ResourceRegistryTests.cs");
            designFiles = ("docs/design/pdfkit-core/content/resource-registry.md");
            verificationFiles = ("docs/verification/pdfkit-core/content/resource-registry.md");
            requirementFiles = ("docs/reqstream/pdfkit-core/content/resource-registry.yaml");
        }
    }

    // Adds fonts, images, and graphics state dictionaries to a document through their per-document hooks, and completes the fonts
    dependency ResourceRegistry to PdfFont;
    dependency ResourceRegistry to PdfImage;
    dependency ResourceRegistry to PdfExtGState;
    dependency ResourceRegistry to PdfSoftMaskDefinition;
    dependency ResourceRegistry to PdfShading;
    dependency ResourceRegistry to PdfTilingPattern;

    // Draws the group of a soft mask with a builder over a stream content target; qualified, because the builder imports this unit
    dependency ResourceRegistry to PdfKitCore_PdfContentBuilder::PdfContentBuilder;

    // Reads and edits the resource category dictionaries, following indirect ones
    dependency ResourceRegistry to PdfObject;
    dependency ResourceRegistry to PdfName;
    dependency ResourceRegistry to PdfDictionary;
}
