package PdfKitCore_CmapTable {
    private import SoftwareItemMetadata::*;
    private import PdfKitCore_SfntReader::*;

    part def CmapTable {
        doc /* Maps Unicode code points to the glyph IDs of a font face through the best usable format 4 or format 12 Unicode subtable of its cmap table, skipping malformed subtables; reads one exact subtable (formats 0, 4, 6, 12) or the Unicode subtables without (3,0) from a raw table position for embedded programs, and maps glyphs back to their lowest code. */

        metadata info : SoftwareInfo {
            sourceFiles = ("src/DemaConsulting.PdfKit.Core/Fonts/CmapTable.cs");
            testFiles = ("test/DemaConsulting.PdfKit.Core.Tests/Fonts/CmapTableTests.cs");
            designFiles = ("docs/design/pdfkit-core/fonts/cmap-table.md");
            verificationFiles = ("docs/verification/pdfkit-core/fonts/cmap-table.md");
            requirementFiles = ("docs/reqstream/pdfkit-core/fonts/cmap-table.yaml");
        }
    }

    // Reads the cmap table and glyph count of a validated face
    dependency CmapTable to SfntReader;
}