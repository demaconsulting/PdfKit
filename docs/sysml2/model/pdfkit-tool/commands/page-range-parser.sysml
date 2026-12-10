package PdfKitTool_PageRangeParser {
    private import SoftwareItemMetadata::*;

    part def PageRangeParser {
        doc /* Parses and formats the page-range and rotation-list syntax shared by the PDF commands: N, N-M, N-, and comma lists into zero-based page indexes, angle:range rotations, and collapsed one-based range lists. */

        metadata info : SoftwareInfo {
            sourceFiles = ("src/DemaConsulting.PdfKit.Tool/Commands/PageRangeParser.cs");
            testFiles = ("test/DemaConsulting.PdfKit.Tool.Tests/Commands/PageRangeParserTests.cs");
            designFiles = ("docs/design/pdfkit-tool/commands/page-range-parser.md");
            verificationFiles = ("docs/verification/pdfkit-tool/commands/page-range-parser.md");
            requirementFiles = ("docs/reqstream/pdfkit-tool/commands/page-range-parser.yaml");
        }
    }
}
