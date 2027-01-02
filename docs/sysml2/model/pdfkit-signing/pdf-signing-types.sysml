package PdfKitSigning_PdfSigningTypes {
    private import SoftwareItemMetadata::*;
    private import PdfKitCore_PdfException::*;

    part def PdfSigningTypes {
        doc /* The public types shared by the signing and verification units: the signing exception (a PdfKit exception for failures of a signing operation) and its timestamp subtype (the failure of a time-stamping authority, with the kind of failure, the HTTP status, and whether it is transient), the certification levels with their DocMDP permission values, and the field lock with its action, its rule for which fully qualified fields it protects (listed fields and their descendants, every field, or every field except the listed ones), and its comparison and validation. */

        metadata info : SoftwareInfo {
            sourceFiles = (
                "src/DemaConsulting.PdfKit.Signing/PdfSigningException.cs",
                "src/DemaConsulting.PdfKit.Signing/PdfTimestampException.cs",
                "src/DemaConsulting.PdfKit.Signing/PdfTimestampFailureKind.cs",
                "src/DemaConsulting.PdfKit.Signing/PdfCertificationLevel.cs",
                "src/DemaConsulting.PdfKit.Signing/PdfFieldLock.cs",
                "src/DemaConsulting.PdfKit.Signing/PdfFieldLockAction.cs"
            );
            testFiles = ("test/DemaConsulting.PdfKit.Signing.Tests/PdfSigningTypesTests.cs");
            designFiles = ("docs/design/pdfkit-signing/pdf-signing-types.md");
            verificationFiles = ("docs/verification/pdfkit-signing/pdf-signing-types.md");
            requirementFiles = ("docs/reqstream/pdfkit-signing/pdf-signing-types.yaml");
        }
    }

    // The signing exception derives from the PdfKit exception, so one handler catches every PdfKit failure
    dependency PdfSigningTypes to PdfException;
}
