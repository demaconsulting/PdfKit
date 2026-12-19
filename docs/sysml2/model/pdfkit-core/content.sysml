package PdfKitCore_ContentSubsystem {
    public import PdfKitCore_PdfContentBuilder::*;
    public import PdfKitCore_PdfMatrix::*;
    public import PdfKitCore_ContentWriter::*;
    public import PdfKitCore_ResourceRegistry::*;
    public import PdfKitCore_PdfExtGState::*;
    public import PdfKitCore_PdfSoftMaskDefinition::*;
    public import PdfKitCore_PdfShading::*;
    public import PdfKitCore_PdfTilingPattern::*;
    public import PdfKitCore_PdfFormXObject::*;
    public import PdfKitCore_PdfGlyphRun::*;
    public import PdfKitCore_PdfContentOperation::*;
    public import PdfKitCore_PdfContentParser::*;
    private import SoftwareItemMetadata::*;

    part def ContentSubsystem {
        doc /* Builds the content streams of pages and form XObjects with checked graphics state, color, path, shape, text, image, form, transparency, and marked-content operators and shaped glyph runs written in deterministic syntax, refuses misuse before anything is written, names the fonts, images, forms, graphics states, patterns, and shadings that content uses uniquely in the resources of each page or form, and adds each to a document once; applies alpha and luminosity soft masks drawn by content callbacks, once per document, and paints axial and radial gradients (shadings) over the clipping path or as fill and stroke colors, and fills and strokes with colored tiling patterns whose cell is drawn by a content callback once per document; tags content as content of the structure elements the caller names (also in forms), marks artifacts, and guards against untagged content, with the form XObjects' marked-content reference hooks; parses existing content tolerantly into content operations and writes edited operations back in the same syntax. */

        metadata info : SoftwareInfo {
            testFiles = ("test/DemaConsulting.PdfKit.Core.Tests/Content/ContentSubsystemTests.cs");
            designFiles = ("docs/design/pdfkit-core/content.md");
            verificationFiles = ("docs/verification/pdfkit-core/content.md");
            requirementFiles = ("docs/reqstream/pdfkit-core/content.yaml");
        }

        part pdfContentBuilder : PdfContentBuilder;
        part pdfMatrix : PdfMatrix;
        part contentWriter : ContentWriter;
        part resourceRegistry : ResourceRegistry;
        part pdfExtGState : PdfExtGState;
        part pdfSoftMaskDefinition : PdfSoftMaskDefinition;
        part pdfShading : PdfShading;
        part pdfTilingPattern : PdfTilingPattern;
        part pdfFormXObject : PdfFormXObject;
        part pdfGlyphRun : PdfGlyphRun;
        part pdfContentOperation : PdfContentOperation;
        part pdfContentParser : PdfContentParser;
    }
}
