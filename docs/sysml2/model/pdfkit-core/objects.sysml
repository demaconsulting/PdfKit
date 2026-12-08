package PdfKitCore_ObjectsSubsystem {
    public import PdfKitCore_PdfObject::*;
    public import PdfKitCore_PdfName::*;
    public import PdfKitCore_PdfString::*;
    public import PdfKitCore_PdfArray::*;
    public import PdfKitCore_PdfDictionary::*;
    public import PdfKitCore_PdfStream::*;
    private import SoftwareItemMetadata::*;

    part def ObjectsSubsystem {
        doc /* The public PDF object model: null, boolean, number, string, name, array, dictionary, stream, references, and object identities, with modification tracking of containers and creation of values for writing. */

        metadata info : SoftwareInfo {
            testFiles = ("test/DemaConsulting.PdfKit.Core.Tests/Objects/ObjectsSubsystemTests.cs");
            designFiles = ("docs/design/pdfkit-core/objects.md");
            verificationFiles = ("docs/verification/pdfkit-core/objects.md");
            requirementFiles = ("docs/reqstream/pdfkit-core/objects.yaml");
        }

        part pdfObject : PdfObject;
        part pdfName : PdfName;
        part pdfString : PdfString;
        part pdfArray : PdfArray;
        part pdfDictionary : PdfDictionary;
        part pdfStream : PdfStream;
    }
}
