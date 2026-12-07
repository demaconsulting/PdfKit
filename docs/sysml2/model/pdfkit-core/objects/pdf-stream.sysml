package PdfKitCore_PdfStream {
    private import SoftwareItemMetadata::*;
    private import PdfKitCore_PdfObject::*;
    private import PdfKitCore_PdfDictionary::*;

    part def PdfStream {
        doc /* The PDF stream object, which pairs a stream dictionary with its encoded data. */

        metadata info : SoftwareInfo {
            sourceFiles = ("src/DemaConsulting.PdfKit.Core/Objects/PdfStream.cs");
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
}
