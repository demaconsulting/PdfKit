package PdfKitCore {
    public import PdfKitCore_PdfException::*;
    public import PdfKitCore_ObjectsSubsystem::*;
    public import PdfKitCore_FiltersSubsystem::*;
    public import PdfKitCore_ParsingSubsystem::*;
    public import PdfKitCore_SecuritySubsystem::*;
    public import PdfKitCore_FunctionsSubsystem::*;
    public import PdfKitCore_DocumentSubsystem::*;
    public import PdfKitCore_WritingSubsystem::*;
    public import PdfKitCore_FontsSubsystem::*;
    public import PdfKitCore_ImagesSubsystem::*;
    public import PdfKitCore_ContentSubsystem::*;
    public import PdfKitCore_InterpretationSubsystem::*;
    public import PdfKitCore_ExtractionSubsystem::*;
    public import PdfKitCore_StructureSubsystem::*;
    public import PdfKitCore_StructureWritingSubsystem::*;
    private import SoftwareItemMetadata::*;

    doc
    /*
     * PdfKitCore is the DemaConsulting.PdfKit.Core library, the foundational PdfKit library for reading,
     * building, modifying, extracting content from, and digitally signing PDF files. Today it reads PDF
     * documents: the Document subsystem opens a file and exposes its pages, document information, revisions,
     * and object model, built on the Objects, Parsing, Filters, and Security subsystems; the Writing subsystem
     * writes the object model as PDF file structures; the Fonts subsystem provides the 14 standard fonts
     * and embedded TrueType and OpenType fonts, subset to the glyphs shown when a document is saved and
     * mapped back to their text by ToUnicode maps, for encoding and measuring text; the Images subsystem
     * creates images from JPEG, JPEG 2000, single-page CCITT TIFF, PNG, and pixel data (the container mapping relates those image file containers to PDF image dictionaries for import and lossless export); the Content subsystem builds the content of pages and
     * form XObjects with checked operators and shared resources, including shaped glyph runs in embedded
     * fonts, and parses existing content into editable operations; the Interpretation subsystem executes content with a device-independent graphics state and reports what it draws to application devices; the Extraction subsystem extracts positioned letters, content-order text, and the images a page draws with devices of its own; the Structure subsystem reads the logical structure of tagged documents; the StructureWriting subsystem writes it, with the tagging of page and form content, link annotations, and the bookkeeping of a valid Tagged PDF; the PdfException unit reports failures. Layout analysis is provided by the PdfKitLayout system and digital signatures by the PdfKitSigning system, both built on this library.
     */

    part def PdfKitCoreSystem {
        doc /* The PdfKitCore library system as a whole. */

        metadata info : SoftwareInfo {
            testFiles = (
                "test/DemaConsulting.PdfKit.Core.Tests/PdfKitCoreTests.cs",
                "test/DemaConsulting.PdfKit.Core.Tests/PdfKitCoreTests.EmbeddedFonts.cs",
                "test/DemaConsulting.PdfKit.Core.Tests/PdfKitCoreTests.Extraction.cs",
                "test/DemaConsulting.PdfKit.Core.Tests/PdfKitCoreTests.Annotations.cs",
                "test/DemaConsulting.PdfKit.Core.Tests/PdfKitCoreTests.OptionalContent.cs",
                "test/DemaConsulting.PdfKit.Core.Tests/PdfKitCoreTests.Forms.cs",
                "test/DemaConsulting.PdfKit.Core.Tests/PdfKitCoreTests.EmbeddedFiles.cs",
                "test/DemaConsulting.PdfKit.Core.Tests/PdfKitCoreTests.Metadata.cs",
                "test/DemaConsulting.PdfKit.Core.Tests/PdfKitCoreTests.DocumentInspection.cs",
                "test/DemaConsulting.PdfKit.Core.Tests/PdfKitCoreTests.Structure.cs",
                "test/DemaConsulting.PdfKit.Core.Tests/PdfKitCoreTests.StructureWriting.cs",
                "test/DemaConsulting.PdfKit.Core.Tests/PdfKitCoreTests.CatalogWriting.cs",
                "test/DemaConsulting.PdfKit.Core.Tests/PdfKitCoreTests.ReviewAnnotations.cs",
                "test/DemaConsulting.PdfKit.Core.Tests/PdfKitCoreTests.Architecture.cs",
                "test/DemaConsulting.PdfKit.Core.Tests/PdfKitCoreTests.RawObjectGraph.cs"
            );
            designFiles = ("docs/design/pdfkit-core.md");
            verificationFiles = ("docs/verification/pdfkit-core.md");
            requirementFiles = ("docs/reqstream/pdfkit-core.yaml");
        }

        part pdfException : PdfException;
        part document : DocumentSubsystem;
        part objects : ObjectsSubsystem;
        part parsing : ParsingSubsystem;
        part filters : FiltersSubsystem;
        part security : SecuritySubsystem;
        part functions : FunctionsSubsystem;
        part writing : WritingSubsystem;
        part fonts : FontsSubsystem;
        part images : ImagesSubsystem;
        part content : ContentSubsystem;
        part interpretation : InterpretationSubsystem;
        part extraction : ExtractionSubsystem;
        part structure : StructureSubsystem;
        part structureWriting : StructureWritingSubsystem;
    }
}
