package PdfKitCore_PdfObject {
    private import SoftwareItemMetadata::*;
    private import PdfKitCore_PdfException::*;

    part def PdfObject {
        doc /* Root of the object hierarchy with the scalar objects, object identities, indirect references, the resolver interface, and reference-chain resolution. */

        metadata info : SoftwareInfo {
            sourceFiles = (
                "src/DemaConsulting.PdfKit.Core/Objects/PdfObject.cs",
                "src/DemaConsulting.PdfKit.Core/Objects/PdfNull.cs",
                "src/DemaConsulting.PdfKit.Core/Objects/PdfBoolean.cs",
                "src/DemaConsulting.PdfKit.Core/Objects/PdfNumber.cs",
                "src/DemaConsulting.PdfKit.Core/Objects/PdfInteger.cs",
                "src/DemaConsulting.PdfKit.Core/Objects/PdfReal.cs",
                "src/DemaConsulting.PdfKit.Core/Objects/PdfObjectId.cs",
                "src/DemaConsulting.PdfKit.Core/Objects/PdfReference.cs",
                "src/DemaConsulting.PdfKit.Core/Objects/IPdfObjectResolver.cs"
            );
            testFiles = ("test/DemaConsulting.PdfKit.Core.Tests/Objects/PdfObjectTests.cs");
            designFiles = ("docs/design/pdfkit-core/objects/pdf-object.md");
            verificationFiles = ("docs/verification/pdfkit-core/objects/pdf-object.md");
            requirementFiles = ("docs/reqstream/pdfkit-core/objects/pdf-object.yaml");
        }
    }

    // Reports a reference cycle found while following a reference chain
    dependency PdfObject to PdfException;
}
