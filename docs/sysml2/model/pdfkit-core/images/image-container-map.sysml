package PdfKitCore_ImageContainerMap {
    private import SoftwareItemMetadata::*;
    private import PdfKitCore_PngReader::*;

    part def ImageContainerMap {
        doc /* The one mapping between image file containers (JPEG, JPEG 2000, PNG, and TIFF) and PDF image dictionaries that the lossless export and import of images share, with the writers of the PNG and TIFF containers: the PNG color model, the transparency chunk of a color key mask, the CCITT parameter to TIFF tag table in both directions, the file signatures with their media types and extensions, and the PNG and TIFF files written around compressed data that passes through unchanged. It writes headers, dictionaries, and container chunks only and decodes no pixels. */

        metadata info : SoftwareInfo {
            sourceFiles = (
                "src/DemaConsulting.PdfKit.Core/Images/ImageContainerMap.cs",
                "src/DemaConsulting.PdfKit.Core/Images/PngWriter.cs",
                "src/DemaConsulting.PdfKit.Core/Images/TiffWriter.cs"
            );
            testFiles = (
                "test/DemaConsulting.PdfKit.Core.Tests/Images/ImageContainerMapTests.cs",
                "test/DemaConsulting.PdfKit.Core.Tests/Images/PngWriterTests.cs",
                "test/DemaConsulting.PdfKit.Core.Tests/Images/TiffWriterTests.cs"
            );
            designFiles = ("docs/design/pdfkit-core/images/image-container-map.md");
            verificationFiles = ("docs/verification/pdfkit-core/images/image-container-map.md");
            requirementFiles = ("docs/reqstream/pdfkit-core/images/image-container-map.yaml");
        }
    }

    // Shares the CRC-32, the zlib header check, and the color type constants with PNG reading
    dependency ImageContainerMap to PngReader;
}
