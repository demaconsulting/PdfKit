package PdfKitSigning_SignatureByteRange {
    private import SoftwareItemMetadata::*;
    private import PdfKitSigning_PdfSigningTypes::*;
    private import PdfKitCore_PdfString::*;
    private import PdfKitCore_PdfArray::*;
    private import PdfKitCore_PdfSaveResult::*;
    private import PdfKitCore_PdfDocument::*;

    part def SignatureByteRange {
        doc /* The byte range mechanics of PDF signatures: fixed-length /Contents and /ByteRange placeholders, the byte range written around the saved /Contents string and the signature contents written into it in place, the digest and extraction of the covered bytes, and the checks of an untrusted byte range (four non-negative integers from 0, a gap that is exactly one bounded hexadecimal string, an end inside the file at a revision boundary) with the signature contents read from the raw gap bytes, and the bounded check that the gap lies inside the definition of a given signature dictionary object. */

        metadata info : SoftwareInfo {
            sourceFiles = ("src/DemaConsulting.PdfKit.Signing/SignatureByteRange.cs");
            testFiles = ("test/DemaConsulting.PdfKit.Signing.Tests/SignatureByteRangeTests.cs");
            designFiles = ("docs/design/pdfkit-signing/signature-byte-range.md");
            verificationFiles = ("docs/verification/pdfkit-signing/signature-byte-range.md");
            requirementFiles = ("docs/reqstream/pdfkit-signing/signature-byte-range.yaml");
        }
    }

    // Creates the placeholders as values of the object model
    dependency SignatureByteRange to PdfString;
    dependency SignatureByteRange to PdfArray;

    // Throws the signing exception when a byte range does not fit its placeholder
    dependency SignatureByteRange to PdfSigningTypes;

    // Patches at the positions the save reports
    dependency SignatureByteRange to PdfSaveResult;

    // Matches the byte range end with the revision boundaries of the document
    dependency SignatureByteRange to PdfDocument;
}