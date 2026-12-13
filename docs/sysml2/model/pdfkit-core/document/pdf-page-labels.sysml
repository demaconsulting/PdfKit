package PdfKitCore_PdfPageLabels {
    private import SoftwareItemMetadata::*;
    private import PdfKitCore_PdfException::*;
    private import PdfKitCore_PdfObject::*;
    private import PdfKitCore_PdfName::*;
    private import PdfKitCore_PdfString::*;
    private import PdfKitCore_PdfDictionary::*;
    private import PdfKitCore_NameTreeReader::*;
    private import PdfKitCore_NumberTreeReader::*;
    private import PdfKitCore_PdfForm::*;
    private import PdfKitCore_PdfEmbeddedFiles::*;

    part def PdfPageLabels {
        doc /* Reads the page label number tree of a document into a snapshot of ranges ordered by start page, each with its numbering style (decimal, Roman, or letters), prefix, and first number, gives the label of each page (the decimal page number before the first range and without labels) and the first page that has a label, writes Roman and letter numerals within a fixed length bound, within fixed bounds of tree entries, ranges, and prefix length, and reports each defect and limit as an issue without throwing; and checks the ranges to write against the same rules and writes them as the catalog's page label number tree that reads back as equal ranges. */

        metadata info : SoftwareInfo {
            sourceFiles = (
                "src/DemaConsulting.PdfKit.Core/Document/PdfPageLabels.cs",
                "src/DemaConsulting.PdfKit.Core/Document/PdfPageLabels.Reader.cs",
                "src/DemaConsulting.PdfKit.Core/Document/PdfPageLabels.Writer.cs",
                "src/DemaConsulting.PdfKit.Core/Document/PdfPageLabelRange.cs",
                "src/DemaConsulting.PdfKit.Core/Document/PdfPageLabelStyle.cs"
            );
            testFiles = (
                "test/DemaConsulting.PdfKit.Core.Tests/Document/PdfPageLabelsTests.cs",
                "test/DemaConsulting.PdfKit.Core.Tests/Document/PdfPageLabelsWriterTests.cs"
            );
            designFiles = ("docs/design/pdfkit-core/document/pdf-page-labels.md");
            verificationFiles = ("docs/verification/pdfkit-core/document/pdf-page-labels.md");
            requirementFiles = ("docs/reqstream/pdfkit-core/document/pdf-page-labels.yaml");
        }
    }

    // Reads every pair of the page label number tree and resolves every entry tolerantly
    dependency PdfPageLabels to NumberTreeReader;
    dependency PdfPageLabels to NameTreeReader;

    // Reads range dictionaries, names, strings, and integers
    dependency PdfPageLabels to PdfDictionary;
    dependency PdfPageLabels to PdfName;
    dependency PdfPageLabels to PdfString;
    dependency PdfPageLabels to PdfObject;

    // Skips entries that cannot be loaded
    dependency PdfPageLabels to PdfException;

    // Shares the tolerant, resolved entry read and the text cut
    dependency PdfPageLabels to PdfForm;
    dependency PdfPageLabels to PdfEmbeddedFiles;

    // Resolves references and gives the page count (the document imports this unit, so the qualified name is used here)
    dependency PdfPageLabels to PdfKitCore_PdfDocument::PdfDocument;

    // Writes the number tree of the labels and reuses its node objects
    dependency PdfPageLabels to PdfKitCore_TreeWriter::TreeWriter;

    // Reports the defects and limits it meets as extraction issues (the unit owning the issue type; the qualified name avoids a cyclic import)
    dependency PdfPageLabels to PdfKitCore_PdfTextExtractor::PdfTextExtractor;
}
