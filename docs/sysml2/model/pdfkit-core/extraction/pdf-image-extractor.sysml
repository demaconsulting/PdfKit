package PdfKitCore_PdfImageExtractor {
    private import SoftwareItemMetadata::*;
    private import PdfKitCore_PdfContentDevice::*;
    private import PdfKitCore_PdfContentInterpreter::*;
    private import PdfKitCore_PdfContentParser::*;
    private import PdfKitCore_PdfDocumentFont::*;
    private import PdfKitCore_PdfPage::*;
    private import PdfKitCore_PdfMatrix::*;
    private import PdfKitCore_PdfObject::*;
    private import PdfKitCore_PdfName::*;
    private import PdfKitCore_PdfDictionary::*;
    private import PdfKitCore_PdfStream::*;
    private import PdfKitCore_PdfOptionalContent::*;
    private import PdfKitCore_PdfFunction::*;

    part def PdfImageExtractor {
        doc /* The public image listing device: lists every image XObject and inline image drawn, once per draw in content order, with its resource name, object, dictionary, size, bits per component, color space (an inline resource name resolved through the resources of the drawing content) with its number of color components, filters, parameters, masks, interpolation, decode array as stored (reported as an image defect when unusable), rendering intent, encoded data, placement, outline and bounds in page and display space, location, and marked content; additionally types the color space (family, components, and the parameters of indexed, ICC based, separation, DeviceN, and CIE based spaces, never throwing for a damaged, cyclic, or deeply nested one) and the masks (the soft mask and stencil mask as images of their own, the matte, and the color-key ranges), and optionally the image XObjects of the page's and drawn forms' resources never drawn; the parameters of each image dictionary read once and shared by all its draws; each image decodes its data through the general-purpose filters only; reports the typed extraction issues of the content it ran; and offers overloads that honor a cancellation token by throwing; flags each drawn image with the reasons a reader does not see it, including (decided when the result is read) a later opaque rectangle or image that covers its bounds, and takes the area that later opaque rectangles and images cover (their exact union, with bounded work) from its visible fraction. */

        metadata info : SoftwareInfo {
            sourceFiles = (
                "src/DemaConsulting.PdfKit.Core/Extraction/PdfImageExtractor.cs",
                "src/DemaConsulting.PdfKit.Core/Extraction/PdfPageImage.cs",
                "src/DemaConsulting.PdfKit.Core/Extraction/PdfPageImageSource.cs",
                "src/DemaConsulting.PdfKit.Core/Extraction/PdfImageExtractionOptions.cs",
                "src/DemaConsulting.PdfKit.Core/Extraction/ImageDescriber.cs",
                "src/DemaConsulting.PdfKit.Core/Extraction/ImageInfoSource.cs",
                "src/DemaConsulting.PdfKit.Core/Extraction/PdfColorSpaceFamily.cs",
                "src/DemaConsulting.PdfKit.Core/Extraction/PdfColorSpace.cs",
                "src/DemaConsulting.PdfKit.Core/Extraction/PdfIndexedColorSpace.cs",
                "src/DemaConsulting.PdfKit.Core/Extraction/PdfIccBasedColorSpace.cs",
                "src/DemaConsulting.PdfKit.Core/Extraction/PdfSeparationColorSpace.cs",
                "src/DemaConsulting.PdfKit.Core/Extraction/PdfCalibratedColorSpace.cs",
                "src/DemaConsulting.PdfKit.Core/Extraction/ColorSpaceReader.cs",
                "src/DemaConsulting.PdfKit.Core/Extraction/PaintTracker.cs",
                "src/DemaConsulting.PdfKit.Core/Extraction/PaintTracker.Backdrop.cs"
            );
            testFiles = (
                "test/DemaConsulting.PdfKit.Core.Tests/Extraction/PdfImageExtractorTests.cs",
                "test/DemaConsulting.PdfKit.Core.Tests/Extraction/PdfImageExtractorHiddenTests.cs",
                "test/DemaConsulting.PdfKit.Core.Tests/Extraction/PdfColorSpaceTests.cs"
            );
            designFiles = ("docs/design/pdfkit-core/extraction/pdf-image-extractor.md");
            verificationFiles = ("docs/verification/pdfkit-core/extraction/pdf-image-extractor.md");
            requirementFiles = ("docs/reqstream/pdfkit-core/extraction/pdf-image-extractor.yaml");
        }
    }

    // Receives image and content-scope events as a device, and runs pages with the interpreter
    dependency PdfImageExtractor to PdfContentDevice;
    dependency PdfImageExtractor to PdfContentInterpreter;

    // Maps the parser's content issues to extraction issues
    dependency PdfImageExtractor to PdfContentParser;

    // Tracks the resources of Type 3 glyph procedures for inline color space names
    dependency PdfImageExtractor to PdfDocumentFont;

    // Reads the page's resources and maps placements to display space
    dependency PdfImageExtractor to PdfPage;
    dependency PdfImageExtractor to PdfMatrix;

    // Takes the optional content context of its options and gives it to the interpreter it creates
    dependency PdfImageExtractor to PdfOptionalContent;

    // Classifies hidden images with the rules the text extractor shares (the qualified name avoids a cyclic import)
    dependency PdfImageExtractor to PdfKitCore_PdfTextExtractor::PdfTextExtractor;

    // Reads image dictionaries and resources, and decodes image streams through their general-purpose filters
    dependency PdfImageExtractor to PdfObject;
    dependency PdfImageExtractor to PdfName;
    dependency PdfImageExtractor to PdfDictionary;
    dependency PdfImageExtractor to PdfStream;

    // Gives the tint transform of a separation or DeviceN color space as a typed function and converts samples with it
    dependency PdfImageExtractor to PdfFunction;
}
