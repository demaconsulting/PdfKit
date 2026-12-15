package PdfKitCore_PdfEmbeddedFiles {
    private import SoftwareItemMetadata::*;
    private import PdfKitCore_PdfException::*;
    private import PdfKitCore_PdfObject::*;
    private import PdfKitCore_PdfName::*;
    private import PdfKitCore_PdfString::*;
    private import PdfKitCore_PdfArray::*;
    private import PdfKitCore_PdfDictionary::*;
    private import PdfKitCore_PdfStream::*;
    private import PdfKitCore_NameTreeReader::*;
    private import PdfKitCore_PdfPage::*;
    private import PdfKitCore_PdfAnnotation::*;
    private import PdfKitCore_PdfDate::*;
    private import PdfKitCore_PdfForm::*;

    part def PdfEmbeddedFiles {
        doc /* Reads the files embedded in a document into a snapshot — the attachments of the catalog's embedded-files name tree, the files of file attachment annotations with their pages and annotation objects, and the associated files of the catalog and the pages, each listed once with the places it was found — with each file's name (the Unicode name, the name, or the tree key), description, media type, relationship, sizes, dates, checksum, and collection item, the portfolio description (view, schema, and sort), and the data of a file decoded only on request through its filters within size limits, with an MD5 checksum comparison, within fixed bounds of files, annotation entries, associated entries, name lengths, and schema fields, and reports each defect and limit as an issue without throwing and without writing any file; and embeds files given to the document's builder as attachments (an embedded file stream compressed with Flate with its size, dates, and MD5 checksum, and a file specification with its name, description, and relationship) in the embedded files name tree, as associated files in the associated files array of the catalog or a page, merged with the attachments the document has and reusing the objects of earlier writes, refusing invalid names and options. */

        metadata info : SoftwareInfo {
            sourceFiles = (
                "src/DemaConsulting.PdfKit.Core/Document/PdfEmbeddedFiles.cs",
                "src/DemaConsulting.PdfKit.Core/Document/PdfEmbeddedFiles.Reader.cs",
                "src/DemaConsulting.PdfKit.Core/Document/PdfEmbeddedFile.cs",
                "src/DemaConsulting.PdfKit.Core/Document/PdfEmbeddedFileSources.cs",
                "src/DemaConsulting.PdfKit.Core/Document/PdfPortfolio.cs",
                "src/DemaConsulting.PdfKit.Core/Document/PdfEmbeddedFileBuilder.cs",
                "src/DemaConsulting.PdfKit.Core/Document/PdfEmbeddedFileOptions.cs",
                "src/DemaConsulting.PdfKit.Core/Document/PdfAssociatedFileRelationship.cs"
            );
            testFiles = (
                "test/DemaConsulting.PdfKit.Core.Tests/Document/PdfEmbeddedFilesTests.cs",
                "test/DemaConsulting.PdfKit.Core.Tests/Document/PdfEmbeddedFileBuilderTests.cs"
            );
            designFiles = ("docs/design/pdfkit-core/document/pdf-embedded-files.md");
            verificationFiles = ("docs/verification/pdfkit-core/document/pdf-embedded-files.md");
            requirementFiles = ("docs/reqstream/pdfkit-core/document/pdf-embedded-files.yaml");
        }
    }

    // Reads every pair of the embedded files name tree and resolves every entry tolerantly
    dependency PdfEmbeddedFiles to NameTreeReader;

    // Reads specification, collection, and parameter dictionaries, arrays, names, strings, numbers, and references, and decodes file streams
    dependency PdfEmbeddedFiles to PdfDictionary;
    dependency PdfEmbeddedFiles to PdfArray;
    dependency PdfEmbeddedFiles to PdfName;
    dependency PdfEmbeddedFiles to PdfString;
    dependency PdfEmbeddedFiles to PdfStream;
    dependency PdfEmbeddedFiles to PdfObject;

    // Skips entries that cannot be loaded
    dependency PdfEmbeddedFiles to PdfException;

    // Lists the pages' annotation entries and finds the annotation objects of file attachments
    dependency PdfEmbeddedFiles to PdfPage;
    dependency PdfEmbeddedFiles to PdfAnnotation;

    // Parses the creation and modification dates
    dependency PdfEmbeddedFiles to PdfDate;

    // Shares the tolerant, resolved entry read
    dependency PdfEmbeddedFiles to PdfForm;

    // Resolves references and lists pages (the document imports this unit, so the qualified name is used here)
    dependency PdfEmbeddedFiles to PdfKitCore_PdfDocument::PdfDocument;

    // Writes the embedded files name tree and reuses its node objects
    dependency PdfEmbeddedFiles to PdfKitCore_TreeWriter::TreeWriter;

    // Reports the defects and limits it meets as extraction issues (the unit owning the issue type; the qualified name avoids a cyclic import)
    dependency PdfEmbeddedFiles to PdfKitCore_PdfTextExtractor::PdfTextExtractor;
}
