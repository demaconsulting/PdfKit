package PdfKitCore_RawImageEncoder {
    private import SoftwareItemMetadata::*;
    private import PdfKitCore_FlateFilter::*;

    part def RawImageEncoder {
        doc /* Checks raw pixel buffers, separates interleaved 8-bit or 16-bit alpha from color (dropping fully opaque alpha), and compresses samples for the FlateDecode filter. */

        metadata info : SoftwareInfo {
            sourceFiles = ("src/DemaConsulting.PdfKit.Core/Images/RawImageEncoder.cs");
            testFiles = ("test/DemaConsulting.PdfKit.Core.Tests/Images/RawImageEncoderTests.cs");
            designFiles = ("docs/design/pdfkit-core/images/raw-image-encoder.md");
            verificationFiles = ("docs/verification/pdfkit-core/images/raw-image-encoder.md");
            requirementFiles = ("docs/reqstream/pdfkit-core/images/raw-image-encoder.yaml");
        }
    }

    // Compresses samples
    dependency RawImageEncoder to FlateFilter;

    // Reads the pixel format of a buffer; qualified, because PdfImage imports this unit
    dependency RawImageEncoder to PdfKitCore_PdfImage::PdfImage;
}
