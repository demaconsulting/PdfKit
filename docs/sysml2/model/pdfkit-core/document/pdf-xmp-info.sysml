package PdfKitCore_PdfXmpInfo {
    private import SoftwareItemMetadata::*;
    private import PdfKitCore_PdfException::*;
    private import PdfKitCore_PdfEmbeddedFiles::*;

    part def PdfXmpInfo {
        doc /* Gives a typed view of the XMP metadata of a document: the Dublin Core title, description, rights, creators, subjects, languages, and date, the XMP Basic creator tool and dates, the PDF producer and keywords, and the PDF/A and PDF/UA identification, read from attributes or child elements of any rdf:Description (simple text, language alternatives, sequences, and bags), with XMP dates parsed to date-times with offsets, never throwing for metadata that cannot be decoded, parsed, or interpreted, within fixed bounds of descriptions, items, and value length, and reporting each defect and limit as an issue. */

        metadata info : SoftwareInfo {
            sourceFiles = (
                "src/DemaConsulting.PdfKit.Core/Document/PdfXmpInfo.cs",
                "src/DemaConsulting.PdfKit.Core/Document/PdfXmpInfo.Reader.cs",
                "src/DemaConsulting.PdfKit.Core/Document/PdfAIdentification.cs",
                "src/DemaConsulting.PdfKit.Core/Document/XmpDate.cs"
            );
            testFiles = ("test/DemaConsulting.PdfKit.Core.Tests/Document/PdfXmpInfoTests.cs");
            designFiles = ("docs/design/pdfkit-core/document/pdf-xmp-info.md");
            verificationFiles = ("docs/verification/pdfkit-core/document/pdf-xmp-info.md");
            requirementFiles = ("docs/reqstream/pdfkit-core/document/pdf-xmp-info.yaml");
        }
    }

    // Reports the damage of the stream it is given
    dependency PdfXmpInfo to PdfException;

    // Shares the text cut and shortening helpers
    dependency PdfXmpInfo to PdfEmbeddedFiles;

    // Decodes and parses the metadata stream with the document's helpers (the document imports this unit, so the qualified name is used here)
    dependency PdfXmpInfo to PdfKitCore_PdfDocument::PdfDocument;

    // Reports the defects and limits it meets as extraction issues (the unit owning the issue type; the qualified name avoids a cyclic import)
    dependency PdfXmpInfo to PdfKitCore_PdfTextExtractor::PdfTextExtractor;
}
