package PdfKitCore_CffSubsetter {
    private import SoftwareItemMetadata::*;
    private import PdfKitCore_CffFontReader::*;
    private import PdfKitCore_StandardEncodings::*;
    private import PdfKitCore_PdfException::*;

    part def CffSubsetter {
        doc /* Builds CID-keyed subsets of name-keyed CFF font programs: keeps the charstrings of the used glyphs (and of accent components) at their original glyph IDs with lone endchar charstrings elsewhere, keeps only the global and local subroutines the kept charstrings reach (found by a structural walk of their Type 2 operators, never drawing), and writes the header, INDEXes, Top DICT with ROS, charset, FDSelect, FDArray, and Private DICT with fixed-width offsets; rejects malformed programs and charstrings it cannot follow so the font can be embedded whole. */

        metadata info : SoftwareInfo {
            sourceFiles = (
                "src/DemaConsulting.PdfKit.Core/Fonts/CffSubsetter.cs",
                "src/DemaConsulting.PdfKit.Core/Fonts/CffCharStringScanner.cs",
                "src/DemaConsulting.PdfKit.Core/Fonts/CffWriter.cs"
            );
            testFiles = ("test/DemaConsulting.PdfKit.Core.Tests/Fonts/CffSubsetterTests.cs");
            designFiles = ("docs/design/pdfkit-core/fonts/cff-subsetter.md");
            verificationFiles = ("docs/verification/pdfkit-core/fonts/cff-subsetter.md");
            requirementFiles = ("docs/reqstream/pdfkit-core/fonts/cff-subsetter.yaml");
        }
    }

    // Reads the INDEXes and DICTs of the program, and resolves the glyph names of accent components
    dependency CffSubsetter to CffFontReader;

    // Names the glyph of each Standard encoding code that an accented glyph's endchar uses
    dependency CffSubsetter to StandardEncodings;

    // Reports malformed programs and charstrings that cannot be followed
    dependency CffSubsetter to PdfException;
}
