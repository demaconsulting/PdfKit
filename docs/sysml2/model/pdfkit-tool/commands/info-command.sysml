package PdfKitTool_InfoCommand {
    private import SoftwareItemMetadata::*;
    private import PdfKitTool_ArgumentReader::*;
    private import PdfKitTool_PdfFile::*;
    private import PdfKitTool_PageRangeParser::*;
    private import PdfKitTool_Context::*;

    part def InfoCommand {
        doc /* Implements the info command: a read-only summary of a PDF file, including the optional content (layers) and the interactive form (fields, filled and signed fields, NeedAppearances) of a file that has them, and the language, page label examples, embedded files, how a viewer opens the document (page layout, page mode, title display), whether the file is a valid linearized file, the fonts it uses and whether they are embedded, the number of scripts it carries, and PDF/A and PDF/UA identification a file declares. */

        metadata info : SoftwareInfo {
            sourceFiles = ("src/DemaConsulting.PdfKit.Tool/Commands/InfoCommand.cs");
            testFiles = ("test/DemaConsulting.PdfKit.Tool.Tests/Commands/InfoCommandTests.cs");
            designFiles = ("docs/design/pdfkit-tool/commands/info-command.md");
            verificationFiles = ("docs/verification/pdfkit-tool/commands/info-command.md");
            requirementFiles = ("docs/reqstream/pdfkit-tool/commands/info-command.yaml");
        }
    }

    // Parses the command arguments
    dependency InfoCommand to ArgumentReader;
    // Reads and opens the PDF file and describes the document information
    dependency InfoCommand to PdfFile;
    // Formats the page indexes of equal pages as a range
    dependency InfoCommand to PageRangeParser;
    // Receives the output lines
    dependency InfoCommand to Context;
}
