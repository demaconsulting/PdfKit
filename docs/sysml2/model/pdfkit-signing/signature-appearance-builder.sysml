package PdfKitSigning_SignatureAppearanceBuilder {
    private import SoftwareItemMetadata::*;
    private import PdfKitSigning_PdfSigningTypes::*;
    private import PdfKitCore_PdfDocument::*;
    private import PdfKitCore_PdfFormXObject::*;
    private import PdfKitCore_PdfContentBuilder::*;
    private import PdfKitCore_PdfFont::*;
    private import PdfKitCore_PdfStandardFont::*;
    private import PdfKitCore_PdfMatrix::*;

    part def SignatureAppearanceBuilder {
        doc /* Draws the appearance form of a signature widget: empty for an invisible signature; the default manifestation of an electronic signature (signer name, date and time, meaning, and location) at the largest font size up to 12 points that fits, refusing unencodable or unreadably small text; or a caller's drawing; upright as displayed on rotated pages; with the public appearance options and the details passed to a custom drawing. */

        metadata info : SoftwareInfo {
            sourceFiles = (
                "src/DemaConsulting.PdfKit.Signing/PdfSignatureAppearance.cs",
                "src/DemaConsulting.PdfKit.Signing/PdfSignatureAppearanceContext.cs",
                "src/DemaConsulting.PdfKit.Signing/SignatureAppearanceBuilder.cs"
            );
            testFiles = ("test/DemaConsulting.PdfKit.Signing.Tests/SignatureAppearanceBuilderTests.cs");
            designFiles = ("docs/design/pdfkit-signing/signature-appearance-builder.md");
            verificationFiles = ("docs/verification/pdfkit-signing/signature-appearance-builder.md");
            requirementFiles = ("docs/reqstream/pdfkit-signing/signature-appearance-builder.yaml");
        }
    }

    // Throws the signing exception for text the font cannot encode
    dependency SignatureAppearanceBuilder to PdfSigningTypes;

    // Creates and draws the appearance form XObject
    dependency SignatureAppearanceBuilder to PdfDocument;
    dependency SignatureAppearanceBuilder to PdfFormXObject;
    dependency SignatureAppearanceBuilder to PdfContentBuilder;
    dependency SignatureAppearanceBuilder to PdfMatrix;

    // Measures and encodes the text with the chosen font, Helvetica by default
    dependency SignatureAppearanceBuilder to PdfFont;
    dependency SignatureAppearanceBuilder to PdfStandardFont;
}