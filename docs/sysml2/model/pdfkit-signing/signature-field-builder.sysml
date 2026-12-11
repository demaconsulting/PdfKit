package PdfKitSigning_SignatureFieldBuilder {
    private import SoftwareItemMetadata::*;
    private import PdfKitSigning_PdfSigningTypes::*;
    private import PdfKitSigning_SignatureFieldReader::*;
    private import PdfKitCore_PdfDocument::*;
    private import PdfKitCore_PdfPage::*;
    private import PdfKitCore_PdfDictionary::*;
    private import PdfKitCore_PdfArray::*;
    private import PdfKitCore_PdfString::*;

    part def SignatureFieldBuilder {
        doc /* Adds the form structure of a signature: chooses an existing empty signature field (with its widget rectangle, page, and lock) or a new uniquely named field on the chosen page, adds the merged field and widget or fills the field, appends it to the interactive form (created when missing) and the page's annotations wherever they are stored, sets the signature flags, and records certification (DocMDP reference and catalog permissions) and field lock (FieldMDP reference and field lock dictionary) transforms; adds empty signature fields (merged field and widget without value or appearance) for later signers. */

        metadata info : SoftwareInfo {
            sourceFiles = ("src/DemaConsulting.PdfKit.Signing/SignatureFieldBuilder.cs");
            testFiles = ("test/DemaConsulting.PdfKit.Signing.Tests/SignatureFieldBuilderTests.cs");
            designFiles = ("docs/design/pdfkit-signing/signature-field-builder.md");
            verificationFiles = ("docs/verification/pdfkit-signing/signature-field-builder.md");
            requirementFiles = ("docs/reqstream/pdfkit-signing/signature-field-builder.yaml");
        }
    }

    // Finds the form, the fields to fill, and the field names in use
    dependency SignatureFieldBuilder to SignatureFieldReader;

    // Adds objects, edits the catalog and page dictionaries, and writes names, rectangles, and lock lists
    dependency SignatureFieldBuilder to PdfDocument;
    dependency SignatureFieldBuilder to PdfPage;
    dependency SignatureFieldBuilder to PdfDictionary;
    dependency SignatureFieldBuilder to PdfArray;
    dependency SignatureFieldBuilder to PdfString;

    // Writes the field lock and certification level, and throws the signing exception for unusable fields
    dependency SignatureFieldBuilder to PdfSigningTypes;
}