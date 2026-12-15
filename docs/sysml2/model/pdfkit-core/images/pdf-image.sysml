package PdfKitCore_PdfImage {
    private import SoftwareItemMetadata::*;
    private import PdfKitCore_PdfException::*;
    private import PdfKitCore_PdfObject::*;
    private import PdfKitCore_PdfName::*;
    private import PdfKitCore_PdfDictionary::*;
    private import PdfKitCore_PdfArray::*;
    private import PdfKitCore_PdfString::*;
    private import PdfKitCore_PdfStream::*;
    private import PdfKitCore_JpegReader::*;
    private import PdfKitCore_PngReader::*;
    private import PdfKitCore_RawImageEncoder::*;
    private import PdfKitCore_ImageContainerMap::*;

    part def PdfImage {
        doc /* The public image: created from JPEG data, PNG data (both embedded without decoding pixels), or a pixel buffer with optional separate alpha, checked and encoded when created, reporting its size, depth, color space, and masks, and adding its image XObject, with its decode parameters and soft mask, to any document on request. */

        metadata info : SoftwareInfo {
            sourceFiles = (
                "src/DemaConsulting.PdfKit.Core/Images/PdfImage.cs",
                "src/DemaConsulting.PdfKit.Core/Images/PdfPixelFormat.cs",
                "src/DemaConsulting.PdfKit.Core/Images/PdfImageColorSpace.cs"
            );
            testFiles = ("test/DemaConsulting.PdfKit.Core.Tests/Images/PdfImageTests.cs");
            designFiles = ("docs/design/pdfkit-core/images/pdf-image.md");
            verificationFiles = ("docs/verification/pdfkit-core/images/pdf-image.md");
            requirementFiles = ("docs/reqstream/pdfkit-core/images/pdf-image.yaml");
        }
    }

    // Reads JPEG frames and PNG chunks, and arranges and compresses pixel samples, when an image is created
    dependency PdfImage to JpegReader;
    dependency PdfImage to PngReader;
    dependency PdfImage to RawImageEncoder;
    dependency PdfImage to ImageContainerMap;

    // Builds the image XObject streams, their dictionaries, and the indexed color space with its palette
    dependency PdfImage to PdfObject;
    dependency PdfImage to PdfName;
    dependency PdfImage to PdfDictionary;
    dependency PdfImage to PdfArray;
    dependency PdfImage to PdfString;
    dependency PdfImage to PdfStream;

    // Documents the malformed and unsupported image data its readers report
    dependency PdfImage to PdfException;
}
