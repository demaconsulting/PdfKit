package SharedPackages {
    private import SoftwareItemMetadata::*;

    doc /* Shared Packages: software packages produced by other repositories of the same program and consumed by PdfKitTool as dependencies. */

    part def FileScope {
        doc /* Shared Package: DemaConsulting.FileScope, the file and path access of the pdfkit tool (paths resolved against an explicit base folder, whole-file reads, atomic writes, exclusive creation, real-path reporting, path joins, and the exception contract). */

        metadata info : SoftwareInfo {
            designFiles = ("docs/design/shared/file-scope.md");
            verificationFiles = ("docs/verification/shared/file-scope.md");
            requirementFiles = ("docs/reqstream/shared/file-scope.yaml");
        }
    }
}
