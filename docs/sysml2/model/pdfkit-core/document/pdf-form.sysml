package PdfKitCore_PdfForm {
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

    part def PdfForm {
        doc /* Reads the interactive form (AcroForm) of a document from the catalog's /AcroForm into a snapshot — the field tree walked iteratively with each node entered once, with names, types, flags, and the attributes the fields inherit, the values of text, choice (export and display values, multiple selection), and button fields (on-states and export values, including /Opt indexes), the widgets with their pages, rectangles, flags, and captions, and the form's own entries — within fixed bounds of depth, fields, widgets, entries, options, and value length, and reports each defect and limit as an issue without throwing. */

        metadata info : SoftwareInfo {
            sourceFiles = (
                "src/DemaConsulting.PdfKit.Core/Document/PdfForm.cs",
                "src/DemaConsulting.PdfKit.Core/Document/PdfForm.Reader.cs",
                "src/DemaConsulting.PdfKit.Core/Document/PdfFormField.cs",
                "src/DemaConsulting.PdfKit.Core/Document/PdfFormWidget.cs",
                "src/DemaConsulting.PdfKit.Core/Document/PdfFormChoiceOption.cs",
                "src/DemaConsulting.PdfKit.Core/Document/PdfFormFieldType.cs",
                "src/DemaConsulting.PdfKit.Core/Document/PdfFormFieldFlags.cs"
            );
            testFiles = ("test/DemaConsulting.PdfKit.Core.Tests/Document/PdfFormTests.cs");
            designFiles = ("docs/design/pdfkit-core/document/pdf-form.md");
            verificationFiles = ("docs/verification/pdfkit-core/document/pdf-form.md");
            requirementFiles = ("docs/reqstream/pdfkit-core/document/pdf-form.yaml");
        }
    }

    // Resolves every entry tolerantly
    dependency PdfForm to NameTreeReader;

    // Reads field, widget, and form dictionaries, arrays, names, strings, numbers, references, and value streams
    dependency PdfForm to PdfDictionary;
    dependency PdfForm to PdfArray;
    dependency PdfForm to PdfName;
    dependency PdfForm to PdfString;
    dependency PdfForm to PdfStream;
    dependency PdfForm to PdfObject;

    // Skips entries that cannot be loaded
    dependency PdfForm to PdfException;

    // Finds the page, the display transformation, and the annotation of a widget
    dependency PdfForm to PdfPage;
    dependency PdfForm to PdfAnnotation;

    // Resolves references and lists pages (the document imports this unit, so the qualified name is used here)
    dependency PdfForm to PdfKitCore_PdfDocument::PdfDocument;

    // Reports the defects and limits it meets as extraction issues (the unit owning the issue type; the qualified name avoids a cyclic import)
    dependency PdfForm to PdfKitCore_PdfTextExtractor::PdfTextExtractor;
}
