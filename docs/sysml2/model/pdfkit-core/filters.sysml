package PdfKitCore_FiltersSubsystem {
    public import PdfKitCore_FilterPipeline::*;
    public import PdfKitCore_FlateFilter::*;
    public import PdfKitCore_Predictor::*;
    public import PdfKitCore_LzwFilter::*;
    public import PdfKitCore_AsciiHexFilter::*;
    public import PdfKitCore_Ascii85Filter::*;
    public import PdfKitCore_RunLengthFilter::*;
    public import PdfKitCore_BrotliFilter::*;
    public import PdfKitCore_DecodeOutput::*;
    private import SoftwareItemMetadata::*;

    part def FiltersSubsystem {
        doc /* Decodes stream data through the standard PDF stream filters and predictors, stopping before image compression filters, and encodes data for the Flate, ASCII hexadecimal, and ASCII base-85 filters. */

        metadata info : SoftwareInfo {
            testFiles = ("test/DemaConsulting.PdfKit.Core.Tests/Filters/FiltersSubsystemTests.cs");
            designFiles = ("docs/design/pdfkit-core/filters.md");
            verificationFiles = ("docs/verification/pdfkit-core/filters.md");
            requirementFiles = ("docs/reqstream/pdfkit-core/filters.yaml");
        }

        part filterPipeline : FilterPipeline;
        part flateFilter : FlateFilter;
        part predictor : Predictor;
        part lzwFilter : LzwFilter;
        part asciiHexFilter : AsciiHexFilter;
        part ascii85Filter : Ascii85Filter;
        part runLengthFilter : RunLengthFilter;
        part brotliFilter : BrotliFilter;
        part decodeOutput : DecodeOutput;
    }
}
