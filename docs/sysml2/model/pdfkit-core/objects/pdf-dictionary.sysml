package PdfKitCore_PdfDictionary {
    private import SoftwareItemMetadata::*;
    private import PdfKitCore_PdfObject::*;
    private import PdfKitCore_PdfName::*;

    part def PdfDictionary {
        doc /* The mutable, insertion-ordered PDF dictionary object with typed entry access and a modification flag. */

        metadata info : SoftwareInfo {
            sourceFiles = ("src/DemaConsulting.PdfKit.Core/Objects/PdfDictionary.cs");
            testFiles = ("test/DemaConsulting.PdfKit.Core.Tests/Objects/PdfDictionaryTests.cs");
            designFiles = ("docs/design/pdfkit-core/objects/pdf-dictionary.md");
            verificationFiles = ("docs/verification/pdfkit-core/objects/pdf-dictionary.md");
            requirementFiles = ("docs/reqstream/pdfkit-core/objects/pdf-dictionary.yaml");
        }
    }

    // Holds PDF objects as values and follows references through the resolver interface
    dependency PdfDictionary to PdfObject;

    // Keys every entry by a name
    dependency PdfDictionary to PdfName;
}
