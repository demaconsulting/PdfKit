package PdfKitCore_ObjectSerializer {
    private import SoftwareItemMetadata::*;
    private import PdfKitCore_PdfObject::*;
    private import PdfKitCore_PdfName::*;
    private import PdfKitCore_PdfString::*;
    private import PdfKitCore_PdfArray::*;
    private import PdfKitCore_PdfDictionary::*;
    private import PdfKitCore_PdfStream::*;
    private import PdfKitCore_FlateFilter::*;
    private import PdfKitCore_FilterPipeline::*;
    private import PdfKitCore_ObjectParser::*;
    private import PdfKitCore_StandardSecurityHandler::*;

    part def ObjectSerializer {
        doc /* Writes every PDF object type, indirect objects, and streams in PDF syntax to a positioned output that can hash what it writes, renumbering references, compressing streams on output, never writing stored crypt filters, encrypting the strings and stream data of each object when given a security handler (with the exemptions of the standard, and the identity crypt filter on metadata left in the clear), and recording the positions of tracked values. */

        metadata info : SoftwareInfo {
            sourceFiles = (
                "src/DemaConsulting.PdfKit.Core/Writing/ObjectSerializer.cs",
                "src/DemaConsulting.PdfKit.Core/Writing/PdfOutput.cs"
            );
            testFiles = ("test/DemaConsulting.PdfKit.Core.Tests/Writing/ObjectSerializerTests.cs");
            designFiles = ("docs/design/pdfkit-core/writing/object-serializer.md");
            verificationFiles = ("docs/verification/pdfkit-core/writing/object-serializer.md");
            requirementFiles = ("docs/reqstream/pdfkit-core/writing/object-serializer.yaml");
        }
    }

    // Writes the values of the object model
    dependency ObjectSerializer to PdfObject;
    dependency ObjectSerializer to PdfName;
    dependency ObjectSerializer to PdfString;
    dependency ObjectSerializer to PdfArray;
    dependency ObjectSerializer to PdfDictionary;
    dependency ObjectSerializer to PdfStream;

    // Compresses unfiltered streams on output
    dependency ObjectSerializer to FlateFilter;

    // Removes the crypt filters of every written stream, keeping the decode parameters aligned
    dependency ObjectSerializer to FilterPipeline;

    // Encrypts strings and stream data of an encrypted save with the handler of the document
    dependency ObjectSerializer to StandardSecurityHandler;

    // Never nests deeper than the parser accepts
    dependency ObjectSerializer to ObjectParser;
}