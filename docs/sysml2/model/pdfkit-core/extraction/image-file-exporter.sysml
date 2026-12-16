package PdfKitCore_ImageFileExporter {
    private import SoftwareItemMetadata::*;
    private import PdfKitCore_PdfException::*;
    private import PdfKitCore_ImageContainerMap::*;
    private import PdfKitCore_JpegReader::*;
    private import PdfKitCore_PngReader::*;
    private import PdfKitCore_RawImageEncoder::*;
    private import PdfKitCore_PdfStream::*;
    private import PdfKitCore_FlateFilter::*;

    part def ImageFileExporter {
        doc /* Makes a complete JPEG, JPEG 2000, PNG, or TIFF file from an extracted image whose compressed data needs no decoding, with the stream data unchanged inside the file (PNG for predicted Flate with the palette, color key, and ICC profile as chunks, after validating once, without keeping the output, that the Flate data is a complete zlib stream of exactly the rows of the image; JPEG and JPEG 2000 as the stream, TIFF with one strip for CCITT data), after removing ASCII filters in front of the image filter, and otherwise refuses with a stable export reason code (a stencil, soft, or explicit mask, a non-default decode array, an unsupported color space or bit depth, mismatching parameters, a filter chain, data that needs decoding, damaged or wrongly sized Flate data, or malformed data) without ever throwing for data. It decodes no pixels. */

        metadata info : SoftwareInfo {
            sourceFiles = (
                "src/DemaConsulting.PdfKit.Core/Extraction/ImageFileExporter.cs",
                "src/DemaConsulting.PdfKit.Core/Extraction/PngDataValidator.cs",
                "src/DemaConsulting.PdfKit.Core/Extraction/PngDataVerdict.cs",
                "src/DemaConsulting.PdfKit.Core/Extraction/PdfExportedImage.cs",
                "src/DemaConsulting.PdfKit.Core/Extraction/PdfPageImage.Export.cs"
            );
            testFiles = ("test/DemaConsulting.PdfKit.Core.Tests/Extraction/ImageFileExporterTests.cs");
            designFiles = ("docs/design/pdfkit-core/extraction/image-file-exporter.md");
            verificationFiles = ("docs/verification/pdfkit-core/extraction/image-file-exporter.md");
            requirementFiles = ("docs/reqstream/pdfkit-core/extraction/image-file-exporter.yaml");
        }
    }

    // Uses the container mapping and writers of the Images subsystem
    dependency ImageFileExporter to ImageContainerMap;
    dependency ImageFileExporter to JpegReader;
    dependency ImageFileExporter to PngReader;
    dependency ImageFileExporter to RawImageEncoder;

    // Removes ASCII filters through the filter pipeline of streams
    dependency ImageFileExporter to PdfStream;

    // Inflates the Flate data of a PNG export once into a discarding sink to validate it
    dependency ImageFileExporter to FlateFilter;

    // Reads the typed color space, masks, and parameters of the extracted image (the qualified name avoids a cyclic import)
    dependency ImageFileExporter to PdfKitCore_PdfImageExtractor::PdfImageExtractor;

    // Reports malformed data as a reason code
    dependency ImageFileExporter to PdfException;
}
