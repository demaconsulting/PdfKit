package PdfKitCore_DecodeOutput {
    private import SoftwareItemMetadata::*;
    private import PdfKitCore_PdfException::*;

    part def DecodeOutput {
        doc /* Bounded, chunked output buffer of the expanding decoding filters; rents arrays from a private bounded pool so that refusing a decompression bomb allocates about the limit once and the pool retains only about 16 MiB. */

        metadata info : SoftwareInfo {
            sourceFiles = (
                "src/DemaConsulting.PdfKit.Core/Filters/DecodeOutput.cs",
                "src/DemaConsulting.PdfKit.Core/Filters/IDecodeSink.cs"
            );
            testFiles = ("test/DemaConsulting.PdfKit.Core.Tests/Filters/DecodeOutputTests.cs");
            designFiles = ("docs/design/pdfkit-core/filters/decode-output.md");
            verificationFiles = ("docs/verification/pdfkit-core/filters/decode-output.md");
            requirementFiles = ("docs/reqstream/pdfkit-core/filters/decode-output.yaml");
        }
    }

    // Reports output beyond the size limit
    dependency DecodeOutput to PdfException;
}
