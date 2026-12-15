package PdfKitCore_PdfMatrix {
    private import SoftwareItemMetadata::*;

    part def PdfMatrix {
        doc /* The public transformation matrix: identity, translation, scaling, and rotation (exact for quarter turns), products in PDF's row-vector order, inversion where the determinant allows, point transformation as a point value, with finite elements only. */

        metadata info : SoftwareInfo {
            sourceFiles = ("src/DemaConsulting.PdfKit.Core/Foundation/PdfMatrix.cs");
            testFiles = ("test/DemaConsulting.PdfKit.Core.Tests/Content/PdfMatrixTests.cs");
            designFiles = ("docs/design/pdfkit-core/content/pdf-matrix.md");
            verificationFiles = ("docs/verification/pdfkit-core/content/pdf-matrix.md");
            requirementFiles = ("docs/reqstream/pdfkit-core/content/pdf-matrix.yaml");
        }
    }

    // Returns transformed points as PdfPoint values; qualified, because PdfPage imports the content units
    dependency PdfMatrix to PdfKitCore_PdfPage::PdfPage;
}
