package PdfKitSigning_RevisionChangeAnalyzer {
    private import SoftwareItemMetadata::*;
    private import PdfKitSigning_SignatureFieldReader::*;
    private import PdfKitSigning_SignatureByteRange::*;
    private import PdfKitSigning_PdfSigningTypes::*;
    private import PdfKitCore_PdfDocument::*;
    private import PdfKitCore_PdfObject::*;
    private import PdfKitCore_PdfDictionary::*;
    private import PdfKitCore_PdfArray::*;
    private import PdfKitCore_PdfStream::*;

    part def RevisionChangeAnalyzer {
        doc /* Determines what each incremental update after a signature changed: opens the file at the two revision boundaries, compares every object the revision defines with its previous version structurally (ignoring identical rewrites and file structure), and classifies the changes by role (document security, signatures, form filling, annotations, other), letting added objects inherit the class of what refers to them and counting a signature only when its dictionary is new and its byte range ends with the revision (a copied or reused signature is another change) and added catalog permissions as signatures only for the first certification made by that revision (any other added, changed, or removed permissions are another change); bounded by revision and object limits; with the public change and modification level types. */

        metadata info : SoftwareInfo {
            sourceFiles = (
                "src/DemaConsulting.PdfKit.Signing/RevisionChangeAnalyzer.cs",
                "src/DemaConsulting.PdfKit.Signing/PdfRevisionChanges.cs",
                "src/DemaConsulting.PdfKit.Signing/PdfModificationLevel.cs"
            );
            testFiles = ("test/DemaConsulting.PdfKit.Signing.Tests/RevisionChangeAnalyzerTests.cs");
            designFiles = ("docs/design/pdfkit-signing/revision-change-analyzer.md");
            verificationFiles = ("docs/verification/pdfkit-signing/revision-change-analyzer.md");
            requirementFiles = ("docs/reqstream/pdfkit-signing/revision-change-analyzer.yaml");
        }
    }

    // Maps changed objects to the fields and widgets of the new revision
    dependency RevisionChangeAnalyzer to SignatureFieldReader;

    // Checks that an added signature's byte range ends with the revision that added it
    dependency RevisionChangeAnalyzer to SignatureByteRange;

    // Documents the modification levels against the certification levels
    dependency RevisionChangeAnalyzer to PdfSigningTypes;

    // Opens the revision boundaries and reads the objects each revision defines
    dependency RevisionChangeAnalyzer to PdfDocument;

    // Compares and walks the objects of the two revisions
    dependency RevisionChangeAnalyzer to PdfObject;
    dependency RevisionChangeAnalyzer to PdfDictionary;
    dependency RevisionChangeAnalyzer to PdfArray;
    dependency RevisionChangeAnalyzer to PdfStream;
}