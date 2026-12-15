package PdfKitCore_ImagesSubsystem {
    public import PdfKitCore_PdfImage::*;
    public import PdfKitCore_JpegReader::*;
    public import PdfKitCore_PngReader::*;
    public import PdfKitCore_RawImageEncoder::*;
    public import PdfKitCore_ImageContainerMap::*;
    private import SoftwareItemMetadata::*;

    part def ImagesSubsystem {
        doc /* Creates images that page content can draw from JPEG data (embedded unchanged), gray, RGB, and palette PNG data that is not interlaced (its compressed image data embedded unchanged with PNG predictor parameters), and raw gray, RGB, and RGBA pixel buffers or gray and RGB buffers with separate alpha, maps their transparency to color key masks and soft masks, rejects invalid image data and PNGs that would need their pixels decoded when the image is created, and adds the image XObjects documents refer to. It embeds images and decodes no pixels. */

        metadata info : SoftwareInfo {
            testFiles = ("test/DemaConsulting.PdfKit.Core.Tests/Images/ImagesSubsystemTests.cs");
            designFiles = ("docs/design/pdfkit-core/images.md");
            verificationFiles = ("docs/verification/pdfkit-core/images.md");
            requirementFiles = ("docs/reqstream/pdfkit-core/images.yaml");
        }

        part pdfImage : PdfImage;
        part jpegReader : JpegReader;
        part pngReader : PngReader;
        part rawImageEncoder : RawImageEncoder;
        part imageContainerMap : ImageContainerMap;
    }
}
