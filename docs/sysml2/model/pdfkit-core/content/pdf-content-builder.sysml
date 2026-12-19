package PdfKitCore_PdfContentBuilder {
    private import SoftwareItemMetadata::*;
    private import PdfKitCore_ContentWriter::*;
    private import PdfKitCore_PdfMatrix::*;
    private import PdfKitCore_ResourceRegistry::*;
    private import PdfKitCore_PdfExtGState::*;
    private import PdfKitCore_PdfShading::*;
    private import PdfKitCore_PdfTilingPattern::*;
    private import PdfKitCore_PdfFormXObject::*;
    private import PdfKitCore_PdfFont::*;
    private import PdfKitCore_PdfEmbeddedFont::*;
    private import PdfKitCore_PdfGlyphRun::*;
    private import PdfKitCore_PdfImage::*;
    private import PdfKitCore_ObjectSerializer::*;
    private import PdfKitCore_PdfObject::*;
    private import PdfKitCore_PdfName::*;
    private import PdfKitCore_PdfDictionary::*;
    private import PdfKitCore_PdfArray::*;
    private import PdfKitCore_PdfStream::*;
    private import PdfKitCore_PdfString::*;
    private import PdfKitCore_PdfStructureElementBuilder::*;
    private import PdfKitCore_PdfStructureBuilder::*;

    part def PdfContentBuilder {
        doc /* The public checked, fluent content builder of a page or form XObject: writes graphics state, color, path, shape, text, image, form, shading, graphics state, and marked-content operators, shows shaped glyph runs with embedded fonts, tracks the graphics object, the font and text rise in effect, and open pairs to refuse misuse before writing, registers the resources it uses, and stores the content once when finished; tags content for structure elements and marks artifacts with scopes that end their sequence, and applies the structure builder's handling of untagged content; with its colors, text items, graphics enumerations, placements, artifact enumerations, and content target contract. */

        metadata info : SoftwareInfo {
            sourceFiles = (
                "src/DemaConsulting.PdfKit.Core/Content/PdfContentBuilder.cs",
                "src/DemaConsulting.PdfKit.Core/Content/PdfContentBuilder.Paths.cs",
                "src/DemaConsulting.PdfKit.Core/Content/PdfContentBuilder.Text.cs",
                "src/DemaConsulting.PdfKit.Core/Content/PdfContentBuilder.Glyphs.cs",
                "src/DemaConsulting.PdfKit.Core/Content/PdfContentBuilder.XObjects.cs",
                "src/DemaConsulting.PdfKit.Core/Content/PdfContentBuilder.Shading.cs",
                "src/DemaConsulting.PdfKit.Core/Content/PdfContentBuilder.Tagging.cs",
                "src/DemaConsulting.PdfKit.Core/Content/PdfMarkedContentScope.cs",
                "src/DemaConsulting.PdfKit.Core/Content/PdfArtifactEnums.cs",
                "src/DemaConsulting.PdfKit.Core/Content/IContentTarget.cs",
                "src/DemaConsulting.PdfKit.Core/Foundation/PdfColor.cs",
                "src/DemaConsulting.PdfKit.Core/Content/PdfGraphicsEnums.cs",
                "src/DemaConsulting.PdfKit.Core/Content/PdfTextItem.cs",
                "src/DemaConsulting.PdfKit.Core/Content/PdfContentPlacement.cs"
            );
            testFiles = (
                "test/DemaConsulting.PdfKit.Core.Tests/Content/PdfContentBuilderTests.cs",
                "test/DemaConsulting.PdfKit.Core.Tests/Content/PdfContentBuilderShadingTests.cs",
                "test/DemaConsulting.PdfKit.Core.Tests/Content/PdfContentBuilderTaggingTests.cs"
            );
            designFiles = ("docs/design/pdfkit-core/content/pdf-content-builder.md");
            verificationFiles = ("docs/verification/pdfkit-core/content/pdf-content-builder.md");
            requirementFiles = ("docs/reqstream/pdfkit-core/content/pdf-content-builder.yaml");
        }
    }

    // Writes every operand and operator in the content-stream syntax
    dependency PdfContentBuilder to ContentWriter;

    // Builds the matrices of the transformation helpers and the cm and Tm operands
    dependency PdfContentBuilder to PdfMatrix;

    // Names resources in the target's resources and adds them to the document once
    dependency PdfContentBuilder to ResourceRegistry;

    // Draws graphics state parameter sets and finished forms of the same document
    dependency PdfContentBuilder to PdfExtGState;
    dependency PdfContentBuilder to PdfFormXObject;

    // Paints shadings and uses them as fill and stroke colors
    dependency PdfContentBuilder to PdfShading;

    // Uses tiling patterns as fill and stroke colors
    dependency PdfContentBuilder to PdfTilingPattern;

    // Encodes and kerns text with the font in effect and draws images
    dependency PdfContentBuilder to PdfFont;
    dependency PdfContentBuilder to PdfImage;

    // Shows shaped glyph runs (checks glyph IDs, makes glyphs, writes their layout) and checks whether text shown with
    // an embedded font maps back through its ToUnicode texts
    dependency PdfContentBuilder to PdfGlyphRun;
    dependency PdfContentBuilder to PdfEmbeddedFont;

    // Serializes marked-content property lists before writing them
    dependency PdfContentBuilder to ObjectSerializer;

    // Tags, property lists, the replacement text of shown text and glyph runs, and the check that property lists hold no references or streams
    dependency PdfContentBuilder to PdfObject;
    dependency PdfContentBuilder to PdfName;
    dependency PdfContentBuilder to PdfDictionary;
    dependency PdfContentBuilder to PdfArray;
    dependency PdfContentBuilder to PdfStream;
    dependency PdfContentBuilder to PdfString;

    // Tags content for structure elements and applies the document's handling of untagged content
    dependency PdfContentBuilder to PdfStructureBuilder;
    dependency PdfContentBuilder to PdfStructureElementBuilder;

    // Writes the bounding box of an artifact as a PdfRectangle; qualified, because PdfPage imports the content units
    dependency PdfContentBuilder to PdfKitCore_PdfPage::PdfPage;
}
