package PdfKitCore_PdfXmpProperties {
    private import SoftwareItemMetadata::*;
    private import PdfKitCore_PdfDocument::*;
    private import PdfKitCore_PdfAOutput::*;
    private import PdfKitCore_PdfXmpInfo::*;
    private import PdfKitCore_PdfException::*;

    part def PdfXmpProperties {
        doc /* Reads, sets, and removes custom text properties of the XMP metadata of a document in a namespace the caller names: finds one property or lists every property of a namespace as the exact text stored, from attributes, simple elements, and the default or first item of alternatives, sequences, and bags, within a fixed bound of descriptions and without throwing for metadata that cannot be read; sets a property as one simple text element with a prefix that never changes the meaning of the packet and writes the packet only when it changed; declares every written property in a PDF/A extension schema description of its namespace (value type Text, category external, with a description) in the same bag as the PDF/UA schema description, repairing rather than duplicating an existing description; removes a property with its declaration; and refuses namespaces, prefixes, names, and values that PDF/A or XML cannot hold, without making any security decision from a namespace name. */

        metadata info : SoftwareInfo {
            sourceFiles = (
                "src/DemaConsulting.PdfKit.Core/Document/PdfDocument.XmpProperties.cs",
                "src/DemaConsulting.PdfKit.Core/Document/XmpPropertyEditor.cs"
            );
            testFiles = ("test/DemaConsulting.PdfKit.Core.Tests/Document/PdfXmpPropertiesTests.cs");
            designFiles = ("docs/design/pdfkit-core/document/pdf-xmp-properties.md");
            verificationFiles = ("docs/verification/pdfkit-core/document/pdf-xmp-properties.md");
            requirementFiles = ("docs/reqstream/pdfkit-core/document/pdf-xmp-properties.yaml");
        }
    }

    // Reads and writes the XMP metadata packet of the document
    dependency PdfXmpProperties to PdfDocument;

    // Shares the packet helpers, the namespaces, and the schema description readers of the PDF/A output
    dependency PdfXmpProperties to PdfAOutput;

    // Shares the bound on the descriptions it reads
    dependency PdfXmpProperties to PdfXmpInfo;

    // Tolerates the damage of the metadata stream it is given
    dependency PdfXmpProperties to PdfException;
}
