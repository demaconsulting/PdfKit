package PdfKitLayout_FigureDetector {
    private import SoftwareItemMetadata::*;
    private import PdfKitLayout_LayoutGeometry::*;
    private import PdfKitLayout_BlockSegmenter::*;
    private import PdfKitLayout_ReadingOrderDetector::*;
    private import PdfKitCore_PdfImageExtractor::*;
    private import PdfKitCore_PdfContentDevice::*;
    private import PdfKitCore_PdfPage::*;

    part def FigureDetector {
        doc /* Turns the images drawn on a page into figure regions of the reading order, as an extension of the published reading-order methods that order text blocks only: leaves out images that are not drawn, drawn as artifacts when artifacts are honored, outside the page, smaller than a ratio of the body font size (bullets, icons, rules), covering most of the page (page backgrounds), or mostly covered by text blocks lying on them (text backgrounds); clips the others to the page; and gives each a content-order key comparable with the keys of text blocks by merging the content locations of the images with those of the letters; ties each figure to its caption blocks (the tagged /Caption children, or the labelled or caption-styled block directly below or above it); with its options and the public figure item; polls a cancellation token before each image. */

        metadata info : SoftwareInfo {
            sourceFiles = (
                "src/DemaConsulting.PdfKit.Layout/FigureDetector.cs",
                "src/DemaConsulting.PdfKit.Layout/FigureExclusion.cs",
                "src/DemaConsulting.PdfKit.Layout/FigureCaptions.cs",
                "src/DemaConsulting.PdfKit.Layout/PdfLayoutFigure.cs",
                "src/DemaConsulting.PdfKit.Layout/PdfFigureOptions.cs"
            );
            testFiles = (
                "test/DemaConsulting.PdfKit.Layout.Tests/FigureDetectorTests.cs",
                "test/DemaConsulting.PdfKit.Layout.Tests/FigureCaptionTests.cs"
            );
            designFiles = ("docs/design/pdfkit-layout/figure-detector.md");
            verificationFiles = ("docs/verification/pdfkit-layout/figure-detector.md");
            requirementFiles = ("docs/reqstream/pdfkit-layout/figure-detector.yaml");
        }
    }

    // Uses the glyphs with their letters and content indexes, the neighbor grid, the statistics, and the option checks
    dependency FigureDetector to LayoutGeometry;

    // Figures are layout items keyed in the content order shared with the text blocks they are compared with
    dependency FigureDetector to BlockSegmenter;

    // Uses the default body size of the reading order for pages without text
    dependency FigureDetector to ReadingOrderDetector;

    // Classifies the extracted page images by their display bounds, location, and marked content
    dependency FigureDetector to PdfImageExtractor;

    // Compares the content locations of images and letters and finds artifact marked content
    dependency FigureDetector to PdfContentDevice;

    // Clips the image bounds to the displayed page as display rectangles
    dependency FigureDetector to PdfPage;
}
