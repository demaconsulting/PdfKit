package PdfKitCore_SimpleFontEncoding {
    private import SoftwareItemMetadata::*;
    private import PdfKitCore_StandardEncodings::*;
    private import PdfKitCore_PdfObject::*;
    private import PdfKitCore_PdfName::*;
    private import PdfKitCore_PdfArray::*;
    private import PdfKitCore_PdfDictionary::*;
    private import PdfKitCore_PdfString::*;
    private import PdfKitCore_PdfException::*;

    part def SimpleFontEncoding {
        doc /* The encoding of a simple font read from a document: the glyph name and Unicode text of each single-byte code from /Encoding (a base encoding name, or /BaseEncoding and /Differences) over a default base encoding, ignoring glyph names longer than 255 characters, with glyph names mapped to text by the Adobe Glyph List algorithm (suffixes, ligature components, uniXXXX, uXXXX) and optional producer conventions (gXX, cDD). */

        metadata info : SoftwareInfo {
            sourceFiles = (
                "src/DemaConsulting.PdfKit.Core/Fonts/SimpleFontEncoding.cs",
                "src/DemaConsulting.PdfKit.Core/Fonts/GlyphNames.cs"
            );
            testFiles = ("test/DemaConsulting.PdfKit.Core.Tests/Fonts/SimpleFontEncodingTests.cs");
            designFiles = ("docs/design/pdfkit-core/fonts/simple-font-encoding.md");
            verificationFiles = ("docs/verification/pdfkit-core/fonts/simple-font-encoding.md");
            requirementFiles = ("docs/reqstream/pdfkit-core/fonts/simple-font-encoding.yaml");
        }
    }

    // Takes the base encodings and the Adobe and Zapf Dingbats glyph lists
    dependency SimpleFontEncoding to StandardEncodings;

    // Reads the /Encoding name or dictionary and its /Differences array
    dependency SimpleFontEncoding to PdfObject;
    dependency SimpleFontEncoding to PdfName;
    dependency SimpleFontEncoding to PdfArray;
    dependency SimpleFontEncoding to PdfDictionary;

    // Builds PDFDocEncoding from the PDFDocEncoding decoder of the string unit
    dependency SimpleFontEncoding to PdfString;

    // Passes on the resolver's failures to read referenced objects
    dependency SimpleFontEncoding to PdfException;
}
