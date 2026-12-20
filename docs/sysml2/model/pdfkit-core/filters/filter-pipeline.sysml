package PdfKitCore_FilterPipeline {
    private import SoftwareItemMetadata::*;
    private import PdfKitCore_PdfException::*;
    private import PdfKitCore_PdfObject::*;
    private import PdfKitCore_PdfName::*;
    private import PdfKitCore_PdfArray::*;
    private import PdfKitCore_PdfDictionary::*;
    private import PdfKitCore_FlateFilter::*;
    private import PdfKitCore_Predictor::*;
    private import PdfKitCore_LzwFilter::*;
    private import PdfKitCore_AsciiHexFilter::*;
    private import PdfKitCore_Ascii85Filter::*;
    private import PdfKitCore_RunLengthFilter::*;
    private import PdfKitCore_BrotliFilter::*;

    part def FilterPipeline {
        doc /* Interprets a stream's filter and decode-parameter entries and applies the filters in order, stopping before image filters, bounding every filter's output and the length of a filter chain, and optionally charging every filter's output to a decoding budget shared by several decodes; also encodes data for a list of encodable filters and removes crypt filters, with their aligned decode parameters, from streams that leave PdfKit. */

        metadata info : SoftwareInfo {
            sourceFiles = ("src/DemaConsulting.PdfKit.Core/Filters/FilterPipeline.cs");
            testFiles = ("test/DemaConsulting.PdfKit.Core.Tests/Filters/FilterPipelineTests.cs");
            designFiles = ("docs/design/pdfkit-core/filters/filter-pipeline.md");
            verificationFiles = ("docs/verification/pdfkit-core/filters/filter-pipeline.md");
            requirementFiles = ("docs/reqstream/pdfkit-core/filters/filter-pipeline.yaml");
        }
    }

    // Applies the individual filter algorithms (decoding and encoding) and the predictor
    dependency FilterPipeline to FlateFilter;
    dependency FilterPipeline to Predictor;
    dependency FilterPipeline to LzwFilter;
    dependency FilterPipeline to AsciiHexFilter;
    dependency FilterPipeline to Ascii85Filter;
    dependency FilterPipeline to RunLengthFilter;
    dependency FilterPipeline to BrotliFilter;

    // Reads the /Filter and /DecodeParms entries and follows references through the resolver
    dependency FilterPipeline to PdfDictionary;
    dependency FilterPipeline to PdfArray;
    dependency FilterPipeline to PdfName;
    dependency FilterPipeline to PdfObject;

    // Returns the PdfStream unit's decode result type; qualified, because PdfStream imports this package
    dependency FilterPipeline to PdfKitCore_PdfStream::PdfStream;

    // Reports malformed entries and unknown filters
    dependency FilterPipeline to PdfException;
}
