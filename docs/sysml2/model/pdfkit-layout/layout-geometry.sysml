package PdfKitLayout_LayoutGeometry {
    private import SoftwareItemMetadata::*;
    private import PdfKitCore_PdfTextExtractor::*;
    private import PdfKitCore_PdfPage::*;
    private import PdfKitCore_PdfMatrix::*;
    private import PdfKitCore_PdfDocumentFont::*;
    private import PdfKitCore_PdfContentDevice::*;
    private import PdfKitCore_PdfName::*;

    part def LayoutGeometry {
        doc /* The shared geometry of layout analysis: projects each extracted letter into the frame of its text direction (the direction of its advance on the displayed page, bucketed by a tolerance) with its box, baseline, size, font name and style, text class, replacement span, and outermost artifact sequence, bounding hostile values; finds neighbors with a uniform grid that caps the candidates and the work per query; and provides the robust statistics (median, weighted mode, exact two-means split), option checks, and the public font statistics record (with the monospace fraction) shared by the other layout units; recognizes monospace fonts by descriptor flag, Courier standard font, font name, or uniform letter widths; polls a cancellation token while it projects letters. */

        metadata info : SoftwareInfo {
            sourceFiles = (
                "src/DemaConsulting.PdfKit.Layout/LayoutGeometry.cs",
                "src/DemaConsulting.PdfKit.Layout/LayoutGlyph.cs",
                "src/DemaConsulting.PdfKit.Layout/TextFrame.cs",
                "src/DemaConsulting.PdfKit.Layout/SpatialGrid.cs",
                "src/DemaConsulting.PdfKit.Layout/PdfFontStatistics.cs"
            );
            testFiles = ("test/DemaConsulting.PdfKit.Layout.Tests/LayoutGeometryTests.cs");
            designFiles = ("docs/design/pdfkit-layout/layout-geometry.md");
            verificationFiles = ("docs/verification/pdfkit-layout/layout-geometry.md");
            requirementFiles = ("docs/reqstream/pdfkit-layout/layout-geometry.yaml");
        }
    }

    // Projects the extracted letters (text, codes, quadrilateral, origin, end point, rotation, replacement span)
    dependency LayoutGeometry to PdfTextExtractor;

    // Maps page-space geometry to display space with the page's display transformation and display rectangles
    dependency LayoutGeometry to PdfPage;
    dependency LayoutGeometry to PdfMatrix;

    // Reads the font name and descriptor (weight, flags, italic angle) for the font style
    dependency LayoutGeometry to PdfDocumentFont;

    // Walks the marked-content sequences of a letter to find its outermost artifact and its /Subtype name
    dependency LayoutGeometry to PdfContentDevice;
    dependency LayoutGeometry to PdfName;
}
