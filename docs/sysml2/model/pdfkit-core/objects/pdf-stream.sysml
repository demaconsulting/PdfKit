package PdfKitCore_PdfStream {
    private import SoftwareItemMetadata::*;
    private import PdfKitCore_PdfObject::*;
    private import PdfKitCore_PdfDictionary::*;
    private import PdfKitCore_PdfName::*;
    private import PdfKitCore_PdfArray::*;
    private import PdfKitCore_FilterPipeline::*;
    private import PdfKitCore_PdfException::*;

    part def PdfStream {
        doc /* The PDF stream object, which pairs a stream dictionary with its encoded data, gives access to the decoded data, and creates new streams encoded with chosen filters. */

        metadata info : SoftwareInfo {
            sourceFiles = (
                "src/DemaConsulting.PdfKit.Core/Objects/PdfStream.cs",
                "src/DemaConsulting.PdfKit.Core/Objects/PdfStreamDecodeResult.cs"
            );
            testFiles = ("test/DemaConsulting.PdfKit.Core.Tests/Objects/PdfStreamTests.cs");
            designFiles = ("docs/design/pdfkit-core/objects/pdf-stream.md");
            verificationFiles = ("docs/verification/pdfkit-core/objects/pdf-stream.md");
            requirementFiles = ("docs/reqstream/pdfkit-core/objects/pdf-stream.yaml");
        }
    }

    // Derives from the object hierarchy root
    dependency PdfStream to PdfObject;

    // Describes the data with a stream dictionary
    dependency PdfStream to PdfDictionary;

    // Names the remaining filters of a decode result
    dependency PdfStream to PdfName;

    // Lists several filters in the /Filter array of a created stream
    dependency PdfStream to PdfArray;

    // Decodes the data through the stream filters, and encodes the data of created streams
    dependency PdfStream to FilterPipeline;

    // Reports a stream that an image filter prevents from being fully decoded
    dependency PdfStream to PdfException;
}
