package PdfKitCore_ContentWriter {
    private import SoftwareItemMetadata::*;
    private import PdfKitCore_PdfMatrix::*;
    private import PdfKitCore_ObjectSerializer::*;
    private import PdfKitCore_PdfObject::*;
    private import PdfKitCore_PdfName::*;
    private import PdfKitCore_PdfString::*;

    part def ContentWriter {
        doc /* Writes content-stream operands and operators deterministically: one operator per line, single-space separators, unpadded arrays, invariant plain decimal numbers with whole values as integers, and names, strings, and dictionaries in object syntax; also writes whole content operations and inline images. */

        metadata info : SoftwareInfo {
            sourceFiles = ("src/DemaConsulting.PdfKit.Core/Content/ContentWriter.cs");
            testFiles = ("test/DemaConsulting.PdfKit.Core.Tests/Content/ContentWriterTests.cs");
            designFiles = ("docs/design/pdfkit-core/content/content-writer.md");
            verificationFiles = ("docs/verification/pdfkit-core/content/content-writer.md");
            requirementFiles = ("docs/reqstream/pdfkit-core/content/content-writer.yaml");
        }
    }

    // Formats numbers and serializes names, strings, and dictionaries exactly as object syntax does
    dependency ContentWriter to ObjectSerializer;

    // Writes the six elements of a matrix operand
    dependency ContentWriter to PdfMatrix;

    // The operand values it serializes
    dependency ContentWriter to PdfObject;
    dependency ContentWriter to PdfName;
    dependency ContentWriter to PdfString;

    // Writes whole content operations and inline images (PdfContentOperation imports ContentWriter, so the qualified
    // name is used here)
    dependency ContentWriter to PdfKitCore_PdfContentOperation::PdfContentOperation;
}
