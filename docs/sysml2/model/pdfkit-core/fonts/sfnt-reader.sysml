package PdfKitCore_SfntReader {
    private import SoftwareItemMetadata::*;
    private import PdfKitCore_PdfException::*;

    part def SfntReader {
        doc /* Reads and validates one face of a TrueType or OpenType font or collection: the table directory, the header, metrics, OS/2, post, and name values, the advance widths, the kerning pairs of the kern table and the pair kerning of the GPOS kern feature (which takes precedence), and a probe of the CFF table, rejecting malformed and unsupported fonts; and reads the table directory of embedded programs leniently, without requiring any table. */

        metadata info : SoftwareInfo {
            sourceFiles = (
                "src/DemaConsulting.PdfKit.Core/Fonts/SfntReader.cs",
                "src/DemaConsulting.PdfKit.Core/Fonts/SfntFace.cs",
                "src/DemaConsulting.PdfKit.Core/Fonts/SfntKernTable.cs",
                "src/DemaConsulting.PdfKit.Core/Fonts/SfntGposKerning.cs",
                "src/DemaConsulting.PdfKit.Core/Fonts/SfntPostNames.cs"
            );
            testFiles = (
                "test/DemaConsulting.PdfKit.Core.Tests/Fonts/SfntReaderTests.cs",
                "test/DemaConsulting.PdfKit.Core.Tests/Fonts/SfntGposKerningTests.cs"
            );
            designFiles = ("docs/design/pdfkit-core/fonts/sfnt-reader.md");
            verificationFiles = ("docs/verification/pdfkit-core/fonts/sfnt-reader.md");
            requirementFiles = ("docs/reqstream/pdfkit-core/fonts/sfnt-reader.yaml");
        }
    }

    // Reports malformed fonts and fonts that cannot be embedded
    dependency SfntReader to PdfException;
}