package PdfKitCore_TrueTypeSubsetter {
    private import SoftwareItemMetadata::*;
    private import PdfKitCore_SfntReader::*;
    private import PdfKitCore_PdfException::*;

    part def TrueTypeSubsetter {
        doc /* Validates the glyph data of TrueType faces and writes sfnt font programs: subsets that keep the used glyphs and their components at stable glyph IDs, standalone copies of whole faces, and the table directory with its checksums. */

        metadata info : SoftwareInfo {
            sourceFiles = (
                "src/DemaConsulting.PdfKit.Core/Fonts/TrueTypeSubsetter.cs",
                "src/DemaConsulting.PdfKit.Core/Fonts/GlyfTable.cs",
                "src/DemaConsulting.PdfKit.Core/Fonts/SfntWriter.cs"
            );
            testFiles = ("test/DemaConsulting.PdfKit.Core.Tests/Fonts/TrueTypeSubsetterTests.cs");
            designFiles = ("docs/design/pdfkit-core/fonts/true-type-subsetter.md");
            verificationFiles = ("docs/verification/pdfkit-core/fonts/true-type-subsetter.md");
            requirementFiles = ("docs/reqstream/pdfkit-core/fonts/true-type-subsetter.yaml");
        }
    }

    // Reads the tables of a validated face; reports malformed glyph data
    dependency TrueTypeSubsetter to SfntReader;
    dependency TrueTypeSubsetter to PdfException;
}