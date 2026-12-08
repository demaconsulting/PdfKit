package PdfKitCore_TrailerBuilder {
    private import SoftwareItemMetadata::*;
    private import PdfKitCore_PdfObject::*;
    private import PdfKitCore_PdfName::*;
    private import PdfKitCore_PdfString::*;
    private import PdfKitCore_PdfArray::*;
    private import PdfKitCore_PdfDictionary::*;

    part def TrailerBuilder {
        doc /* Builds the trailers of full saves and incremental updates and the file identifier, keeping the permanent part and deriving new parts from a digest of the written content. */

        metadata info : SoftwareInfo {
            sourceFiles = ("src/DemaConsulting.PdfKit.Core/Writing/TrailerBuilder.cs");
            testFiles = ("test/DemaConsulting.PdfKit.Core.Tests/Writing/TrailerBuilderTests.cs");
            designFiles = ("docs/design/pdfkit-core/writing/trailer-builder.md");
            verificationFiles = ("docs/verification/pdfkit-core/writing/trailer-builder.md");
            requirementFiles = ("docs/reqstream/pdfkit-core/writing/trailer-builder.yaml");
        }
    }

    // Builds the trailer dictionaries and the identifier strings
    dependency TrailerBuilder to PdfObject;
    dependency TrailerBuilder to PdfName;
    dependency TrailerBuilder to PdfString;
    dependency TrailerBuilder to PdfArray;
    dependency TrailerBuilder to PdfDictionary;
}