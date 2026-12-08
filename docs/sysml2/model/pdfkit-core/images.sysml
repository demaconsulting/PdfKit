package PdfKitCore_ImagesSubsystem {
    public import PdfKitCore_PdfImage::*;
    public import PdfKitCore_JpegReader::*;
    public import PdfKitCore_PngDecoder::*;
    public import PdfKitCore_RawImageEncoder::*;
    private import SoftwareItemMetadata::*;

    part def ImagesSubsystem {
        doc /* Creates images that page content can draw from JPEG data (embedded unchanged), PNG data of every color type, bit depth, and interlace method, and raw gray, RGB, and RGBA pixel buffers, maps their transparency to soft masks and color key masks, rejects invalid image data when the image is created, and adds the image XObjects documents refer to. */

        metadata info : SoftwareInfo {
            testFiles = ("test/DemaConsulting.PdfKit.Core.Tests/Images/ImagesSubsystemTests.cs");
            designFiles = ("docs/design/pdfkit-core/images.md");
            verificationFiles = ("docs/verification/pdfkit-core/images.md");
            requirementFiles = ("docs/reqstream/pdfkit-core/images.yaml");
        }

        part pdfImage : PdfImage;
        part jpegReader : JpegReader;
        part pngDecoder : PngDecoder;
        part rawImageEncoder : RawImageEncoder;
    }
}
