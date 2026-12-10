package PdfKitTool_ArgumentReader {
    private import SoftwareItemMetadata::*;

    part def ArgumentReader {
        doc /* Reads the arguments of one PDF command into positional arguments, value options (with aliases and repeated values), and flags, and rejects unsupported options and a wrong number of input files. */

        metadata info : SoftwareInfo {
            sourceFiles = ("src/DemaConsulting.PdfKit.Tool/Commands/ArgumentReader.cs");
            testFiles = ("test/DemaConsulting.PdfKit.Tool.Tests/Commands/ArgumentReaderTests.cs");
            designFiles = ("docs/design/pdfkit-tool/commands/argument-reader.md");
            verificationFiles = ("docs/verification/pdfkit-tool/commands/argument-reader.md");
            requirementFiles = ("docs/reqstream/pdfkit-tool/commands/argument-reader.yaml");
        }
    }
}
