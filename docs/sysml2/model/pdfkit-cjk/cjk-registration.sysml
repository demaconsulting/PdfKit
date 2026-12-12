package PdfKitCjk_CjkRegistration {
    private import SoftwareItemMetadata::*;
    private import PdfKitCjk_CjkCMapData::*;
    private import PdfKitCore_CMapParser::*;

    part def CjkRegistration {
        doc /* The public face and adapter of the package: PdfKitCjk registers the package's provider of predefined CMaps with the PdfKitCore registry (idempotent, called explicitly or by the one-time discovery of PdfKitCore), exposes the provider and the names of the CMaps carried, and the provider serves the bytes of a carried CMap and nothing for any other name. */

        metadata info : SoftwareInfo {
            sourceFiles = (
                "src/DemaConsulting.PdfKit.CJK/PdfKitCjk.cs",
                "src/DemaConsulting.PdfKit.CJK/CjkCMapProvider.cs",
                "src/DemaConsulting.PdfKit.CJK/NamespaceDoc.cs"
            );
            testFiles = ("test/DemaConsulting.PdfKit.CJK.Tests/CjkRegistrationTests.cs");
            designFiles = ("docs/design/pdfkit-cjk/cjk-registration.md");
            verificationFiles = ("docs/verification/pdfkit-cjk/cjk-registration.md");
            requirementFiles = ("docs/reqstream/pdfkit-cjk/cjk-registration.yaml");
        }
    }

    // Serves the embedded Adobe data
    dependency CjkRegistration to CjkCMapData;

    // Registers its provider with the predefined CMap registry and implements its provider contract
    dependency CjkRegistration to CMapParser;
}
