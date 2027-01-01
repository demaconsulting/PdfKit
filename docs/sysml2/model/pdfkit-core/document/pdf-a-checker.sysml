package PdfKitCore_PdfAChecker {
    private import SoftwareItemMetadata::*;
    private import PdfKitCore_PdfAOutput::*;
    private import PdfKitCore_PdfAProfile::*;
    private import PdfKitCore_PdfStructureTree::*;
    private import PdfKitCore_PdfDocument::*;
    private import PdfKitCore_PdfDocumentInfo::*;
    private import PdfKitCore_PdfXmpInfo::*;
    private import PdfKitCore_PdfEmbeddedFiles::*;
    private import PdfKitCore_PdfDocumentFont::*;
    private import PdfKitCore_PdfException::*;
    private import PdfKitCore_PdfObject::*;
    private import PdfKitCore_PdfName::*;
    private import PdfKitCore_PdfString::*;
    private import PdfKitCore_PdfArray::*;
    private import PdfKitCore_PdfDictionary::*;
    private import PdfKitCore_PdfStream::*;
    private import PdfKitCore_PdfContentParser::*;
    private import PdfKitCore_PdfContentInterpreter::*;

    part def PdfAChecker {
        doc /* Looks for common problems that keep a document from conforming to the PDF/A level it claims or is checked against (PDF/A-1, PDF/A-2, PDF/A-3, and PDF/A-4 in this version), as a checker and not a validator, with the rules of the level read from its PdfAProfile: the pdfaid identification resolved from the claim or the requested level (a claim of a part that is not checked is reported as UnsupportedConformance alone, so that an empty result is never a document that was not checked); for level A the tags and, for PDF/A-3a, the language; the encryption, the information dictionary of PDF/A-4, the header version range, and the file identifier; the GTS_PDFA1 output intents and the header of their ICC profiles; the XMP schemas used without an extension schema description and the properties of a described schema that its description does not declare and, for a profile that requires it, the information entries that differ from the XMP metadata; the catalog and page entries PDF/A forbids; fonts whose program is not embedded and, for levels A and U, fonts without a Unicode mapping; LZW and crypt filters, external streams, action types outside the allow-list of the part (an unknown type and an action without /S included, found where an action can be), transfer functions, and annotation types outside the allow-list found by an iterative scan of the reachable objects; the DeviceRGB and DeviceCMYK color spaces that content uses (found by scanning the content of the pages, forms, pattern cells, glyph procedures, and appearance streams with the lean scan mode of the content parser, so that use and not presence counts: flat colors, shadings, pattern cells, images, group color spaces, annotation appearances, Type 3 glyphs) although the output intent has no color space of that kind and no default color space is in the resources of the content, with the page rules of PDF/A-4; and embedded files that lack the names, relationship, media type, or association the part needs or, for PDF/A-2 and the base level of PDF/A-4, are not PDF/A files of the allowed parts that pass their own check (checked to a bounded depth and a bounded total of decoded bytes and attachments, an attachment that is not examined being reported), or, for PDF/A-4f, whose name dictionary has no /EmbeddedFiles entry; and an embedded file list that is incomplete (cut short or with a file specification that could not be listed) being reported as well; for PDF/A-1 also each kind of transparency, optional content, embedded files, cross-reference streams, object streams, and JPEG 2000 images, and for PDF/A-4 the additional action keys it does not allow, each reported as a PdfAIssue of a PdfAIssueKind, without reporting transparency for PDF/A-2, PDF/A-3, and PDF/A-4, which allow it. */

        metadata info : SoftwareInfo {
            sourceFiles = (
                "src/DemaConsulting.PdfKit.Core/Document/PdfAChecker.cs",
                "src/DemaConsulting.PdfKit.Core/Document/PdfAChecker.Parts.cs",
                "src/DemaConsulting.PdfKit.Core/Document/PdfAChecker.EmbeddedFiles.cs",
                "src/DemaConsulting.PdfKit.Core/Document/PdfAObjectScan.cs",
                "src/DemaConsulting.PdfKit.Core/Document/PdfADeviceColors.cs",
                "src/DemaConsulting.PdfKit.Core/Document/PdfAIssue.cs",
                "src/DemaConsulting.PdfKit.Core/Document/PdfAIssueKind.cs"
            );
            testFiles = (
                "test/DemaConsulting.PdfKit.Core.Tests/Document/PdfACheckerTests.cs",
                "test/DemaConsulting.PdfKit.Core.Tests/Document/PdfACheckerPartsTests.cs",
                "test/DemaConsulting.PdfKit.Core.Tests/Document/PdfACheckerPart1Tests.cs",
                "test/DemaConsulting.PdfKit.Core.Tests/Document/PdfACheckerPart4Tests.cs",
                "test/DemaConsulting.PdfKit.Core.Tests/Document/PdfACheckerDeviceColorsTests.cs",
                "test/DemaConsulting.PdfKit.Core.Tests/Document/PdfACheckerDeviceColorsParityTests.cs",
                "test/DemaConsulting.PdfKit.Core.Tests/TestSupport/DeviceColorsOracle.cs",
                "test/DemaConsulting.PdfKit.Core.Tests/TestSupport/PdfATestDocuments.cs"
            );
            designFiles = ("docs/design/pdfkit-core/document/pdf-a-checker.md");
            verificationFiles = ("docs/verification/pdfkit-core/document/pdf-a-checker.md");
            requirementFiles = ("docs/reqstream/pdfkit-core/document/pdf-a-checker.yaml");
        }
    }

    // Finds schemas without descriptions and properties without declarations, and checks profile headers
    dependency PdfAChecker to PdfAOutput;

    // Reads the rules of the level that is checked
    dependency PdfAChecker to PdfAProfile;

    // Reads the catalog, trailer, information, XMP metadata, and embedded files
    dependency PdfAChecker to PdfDocument;
    dependency PdfAChecker to PdfDocumentInfo;
    dependency PdfAChecker to PdfXmpInfo;
    dependency PdfAChecker to PdfEmbeddedFiles;
    dependency PdfAChecker to PdfException;

    // Tells whether the document is tagged
    dependency PdfAChecker to PdfStructureTree;

    // Tells whether a font program is embedded
    dependency PdfAChecker to PdfDocumentFont;

    // Scans the content of the document with the lean scan mode of the parser (no interpretation) to find the device color
    // spaces that content uses
    dependency PdfAChecker to PdfContentParser;

    // Takes the limits of the scan, shared by a document and its attachments, from the interpreter budget (the interpreter
    // itself is not used)
    dependency PdfAChecker to PdfContentInterpreter;

    // Walks the object model
    dependency PdfAChecker to PdfDictionary;
    dependency PdfAChecker to PdfArray;
    dependency PdfAChecker to PdfStream;
    dependency PdfAChecker to PdfName;
    dependency PdfAChecker to PdfString;
    dependency PdfAChecker to PdfObject;
}
