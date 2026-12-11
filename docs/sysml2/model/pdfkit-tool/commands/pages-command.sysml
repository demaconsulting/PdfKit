package PdfKitTool_PagesCommand {
    private import SoftwareItemMetadata::*;
    private import PdfKitTool_ArgumentReader::*;
    private import PdfKitTool_PdfFile::*;
    private import PdfKitTool_PageRangeParser::*;
    private import PdfKitTool_Context::*;

    part def PagesCommand {
        doc /* The pages command: selects, deletes, or rotates the pages of a PDF file; the bookmarks, form fields, and tag structure follow the pages. */

        metadata info : SoftwareInfo {
            sourceFiles = ("src/DemaConsulting.PdfKit.Tool/Commands/PagesCommand.cs");
            testFiles = ("test/DemaConsulting.PdfKit.Tool.Tests/Commands/PagesCommandTests.cs");
            designFiles = ("docs/design/pdfkit-tool/commands/pages-command.md");
            verificationFiles = ("docs/verification/pdfkit-tool/commands/pages-command.md");
            requirementFiles = ("docs/reqstream/pdfkit-tool/commands/pages-command.yaml");
        }
    }

    // Parses the command line
    dependency PagesCommand to ArgumentReader;
    // Opens the input and saves the changed output
    dependency PagesCommand to PdfFile;
    // Resolves page lists and rotation specifications
    dependency PagesCommand to PageRangeParser;
    // Writes the result line
    dependency PagesCommand to Context;
    // Passes the scope of the context to the units that read inputs and write outputs
    dependency PagesCommand to SharedPackages::FileScope;
}
