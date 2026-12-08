package PdfKitCore_Predictor {
    private import SoftwareItemMetadata::*;
    private import PdfKitCore_PdfException::*;

    part def Predictor {
        doc /* Reverses the PNG and TIFF predictors that may follow FlateDecode and LZWDecode compression. */

        metadata info : SoftwareInfo {
            sourceFiles = ("src/DemaConsulting.PdfKit.Core/Filters/Predictor.cs");
            testFiles = ("test/DemaConsulting.PdfKit.Core.Tests/Filters/PredictorTests.cs");
            designFiles = ("docs/design/pdfkit-core/filters/predictor.md");
            verificationFiles = ("docs/verification/pdfkit-core/filters/predictor.md");
            requirementFiles = ("docs/reqstream/pdfkit-core/filters/predictor.yaml");
        }
    }

    // Reports invalid parameters and unknown PNG row tags
    dependency Predictor to PdfException;
}
