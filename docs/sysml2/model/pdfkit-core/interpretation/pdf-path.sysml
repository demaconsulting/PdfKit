package PdfKitCore_PdfPath {
    private import SoftwareItemMetadata::*;
    private import PdfKitCore_PdfMatrix::*;
    private import PdfKitCore_PdfPage::*;

    part def PdfPath {
        doc /* The public immutable path in page space with its move, line, curve, close, and rectangle segments and their bounds, and the internal builder that transforms the points of the path construction operators as they are added, fills in the implied control points of v and y, and refuses invalid segments and points that are not finite. */

        metadata info : SoftwareInfo {
            sourceFiles = (
                "src/DemaConsulting.PdfKit.Core/Interpretation/PdfPath.cs",
                "src/DemaConsulting.PdfKit.Core/Interpretation/PdfPathSegment.cs",
                "src/DemaConsulting.PdfKit.Core/Interpretation/PdfPathSegmentKind.cs",
                "src/DemaConsulting.PdfKit.Core/Interpretation/PathBuilder.cs"
            );
            testFiles = ("test/DemaConsulting.PdfKit.Core.Tests/Interpretation/PdfPathTests.cs");
            designFiles = ("docs/design/pdfkit-core/interpretation/pdf-path.md");
            verificationFiles = ("docs/verification/pdfkit-core/interpretation/pdf-path.md");
            requirementFiles = ("docs/reqstream/pdfkit-core/interpretation/pdf-path.yaml");
        }
    }

    // Transforms points to page space
    dependency PdfPath to PdfMatrix;

    // Reports bounds as rectangles
    dependency PdfPath to PdfPage;
}
