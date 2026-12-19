package PdfKitCore_PdfAProfile {
    private import SoftwareItemMetadata::*;
    private import PdfKitCore_PdfAOutput::*;
    private import PdfKitCore_PdfXmpInfo::*;

    part def PdfAProfile {
        doc /* Describes each of the 11 PDF/A conformance levels as data — the part, the conformance letter, the tags, Unicode, and language it requires, the header version range and the highest ICC major version it allows, whether the extension schemas and the Info and XMP equivalence are required, which additional actions (and, for PDF/A-4, which additional action keys) it forbids and which action types it allows (an allow-list, as in veraPDF), whether it restricts the information dictionary (PDF/A-4), whether it forbids transparency, cross-reference and object streams, JPEG 2000, optional content, and embedded files (PDF/A-1), the annotation types it allows, and what it asks of embedded files (the names, a media type, a relationship, an association, whether one is required, and the parts an attachment may claim) — so that the checker has one rule set, and maps a claimed PDF/A identification to the profile of the level it names (or the base level of its part, with a problem, or nothing for a part that does not exist) and tells whether a claim satisfies a level. */

        metadata info : SoftwareInfo {
            sourceFiles = ("src/DemaConsulting.PdfKit.Core/Document/PdfAProfile.cs");
            testFiles = ("test/DemaConsulting.PdfKit.Core.Tests/Document/PdfAProfileTests.cs");
            designFiles = ("docs/design/pdfkit-core/document/pdf-a-profile.md");
            verificationFiles = ("docs/verification/pdfkit-core/document/pdf-a-profile.md");
            requirementFiles = ("docs/reqstream/pdfkit-core/document/pdf-a-profile.yaml");
        }
    }

    // Names the levels
    dependency PdfAProfile to PdfAOutput;

    // Maps the claim of the XMP metadata
    dependency PdfAProfile to PdfXmpInfo;
}
