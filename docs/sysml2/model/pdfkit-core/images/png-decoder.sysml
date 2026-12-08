package PdfKitCore_PngDecoder {
    private import SoftwareItemMetadata::*;
    private import PdfKitCore_PdfException::*;
    private import PdfKitCore_PdfStream::*;
    private import PdfKitCore_FlateFilter::*;
    private import PdfKitCore_Predictor::*;

    part def PngDecoder {
        doc /* Decodes PNG files of every color type, bit depth, and interlace method into their samples at their own bit depth, palette, and transparency, checking chunk CRCs and order, de-interlacing Adam7 passes, and bounding the image data size. */

        metadata info : SoftwareInfo {
            sourceFiles = (
                "src/DemaConsulting.PdfKit.Core/Images/PngDecoder.cs",
                "src/DemaConsulting.PdfKit.Core/Images/PngDecoder.Interlace.cs"
            );
            testFiles = ("test/DemaConsulting.PdfKit.Core.Tests/Images/PngDecoderTests.cs");
            designFiles = ("docs/design/pdfkit-core/images/png-decoder.md");
            verificationFiles = ("docs/verification/pdfkit-core/images/png-decoder.md");
            requirementFiles = ("docs/reqstream/pdfkit-core/images/png-decoder.yaml");
        }
    }

    // Inflates the image data with a hard output cap and reverses the PNG row filters
    dependency PngDecoder to FlateFilter;
    dependency PngDecoder to Predictor;

    // Bounds the image data by the library's decoded size limit
    dependency PngDecoder to PdfStream;

    // Reports malformed, oversized, and unsupported PNG data
    dependency PngDecoder to PdfException;
}
