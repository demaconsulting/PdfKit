package PdfKitCore_PdfAOutput {
    private import SoftwareItemMetadata::*;
    private import PdfKitCore_PdfDocument::*;
    private import PdfKitCore_PdfDocumentInfo::*;
    private import PdfKitCore_PdfEmbeddedFiles::*;
    private import PdfKitCore_PdfException::*;
    private import PdfKitCore_PdfObject::*;
    private import PdfKitCore_PdfName::*;
    private import PdfKitCore_PdfString::*;
    private import PdfKitCore_PdfArray::*;
    private import PdfKitCore_PdfDictionary::*;
    private import PdfKitCore_PdfStream::*;

    part def PdfAOutput {
        doc /* Writes the document-level entries that PDF/A-3 requires when a document is enabled with a PDF/A-3 conformance level (A, B, or U; the levels of the other parts are checked, not written, and are refused) — the pdfaid:part and pdfaid:conformance identification and the extension schema description of the PDF/UA identification in the XMP metadata, the XMP properties kept equal to the entries of the information dictionary (with a producer and the dates added when missing), the custom XMP properties and their extension schema descriptions kept as they are and merged into the same schema bag, a GTS_PDFA1 output intent with a generated sRGB ICC profile, and the associated file entries of the embedded files — at once and again before every save, names every PDF/A level the checker can be asked to check (PdfAConformance), and generates in code the compact ICC version 2.1 sRGB display profile (header, tag table, white point, colorants, and a sampled tone curve) and checks the header of a profile against a part's ICC version limit and the display and output classes, without making the document conform. */

        metadata info : SoftwareInfo {
            sourceFiles = (
                "src/DemaConsulting.PdfKit.Core/Document/PdfAConformance.cs",
                "src/DemaConsulting.PdfKit.Core/Document/PdfIccProfiles.cs",
                "src/DemaConsulting.PdfKit.Core/Document/SRgbProfileBuilder.cs",
                "src/DemaConsulting.PdfKit.Core/Document/PdfAMetadata.cs",
                "src/DemaConsulting.PdfKit.Core/Document/PdfDocument.PdfA.cs"
            );
            testFiles = ("test/DemaConsulting.PdfKit.Core.Tests/Document/PdfAOutputTests.cs");
            designFiles = ("docs/design/pdfkit-core/document/pdf-a-output.md");
            verificationFiles = ("docs/verification/pdfkit-core/document/pdf-a-output.md");
            requirementFiles = ("docs/reqstream/pdfkit-core/document/pdf-a-output.yaml");
        }
    }

    // Reads and writes the XMP metadata, the catalog, the information dictionary, and saves
    dependency PdfAOutput to PdfDocument;
    dependency PdfAOutput to PdfDocumentInfo;
    dependency PdfAOutput to PdfException;

    // Makes the files added through the embedded file builder associated files
    dependency PdfAOutput to PdfEmbeddedFiles;

    // Builds the output intent
    dependency PdfAOutput to PdfDictionary;
    dependency PdfAOutput to PdfArray;
    dependency PdfAOutput to PdfStream;
    dependency PdfAOutput to PdfName;
    dependency PdfAOutput to PdfString;
    dependency PdfAOutput to PdfObject;
}
