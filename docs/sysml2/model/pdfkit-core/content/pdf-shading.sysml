package PdfKitCore_PdfShading {
    private import SoftwareItemMetadata::*;
    private import PdfKitCore_PdfObject::*;
    private import PdfKitCore_PdfName::*;
    private import PdfKitCore_PdfDictionary::*;
    private import PdfKitCore_PdfArray::*;

    part def PdfShading {
        doc /* The public axial or radial gradient, independent of any document: validated geometry, color stops, and the extension of each end, with the shading dictionary and its color function (an exponential function, or a stitching function of exponential functions) that a document stores for it, and, for stops with opacity below 1, the luminosity soft mask derived from the opacities; includes the gradient stop, the shading kind, and the shading options. */

        metadata info : SoftwareInfo {
            sourceFiles = (
                "src/DemaConsulting.PdfKit.Core/Content/PdfShading.cs",
                "src/DemaConsulting.PdfKit.Core/Content/PdfGradientStop.cs",
                "src/DemaConsulting.PdfKit.Core/Content/PdfShadingKind.cs",
                "src/DemaConsulting.PdfKit.Core/Content/PdfShadingOptions.cs"
            );
            testFiles = ("test/DemaConsulting.PdfKit.Core.Tests/Content/PdfShadingTests.cs");
            designFiles = ("docs/design/pdfkit-core/content/pdf-shading.md");
            verificationFiles = ("docs/verification/pdfkit-core/content/pdf-shading.md");
            requirementFiles = ("docs/reqstream/pdfkit-core/content/pdf-shading.yaml");
        }
    }

    // Derives the luminosity soft mask of the stop opacities and draws its group with a builder; qualified, because the builder imports the registry that imports this unit
    dependency PdfShading to PdfKitCore_PdfSoftMaskDefinition::PdfSoftMaskDefinition;
    dependency PdfShading to PdfKitCore_PdfContentBuilder::PdfContentBuilder;

    // Names the device color space of the shading; qualified, because the writer imports the registry that imports this unit
    dependency PdfShading to PdfKitCore_ContentWriter::ContentWriter;

    // Builds the shading dictionary and the color function
    dependency PdfShading to PdfObject;
    dependency PdfShading to PdfName;
    dependency PdfShading to PdfDictionary;
    dependency PdfShading to PdfArray;
}
