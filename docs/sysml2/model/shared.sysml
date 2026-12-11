package SharedPackages {
    private import SoftwareItemMetadata::*;

    doc /* Shared Packages: software packages produced by other repositories of the same program and consumed by PdfKitTool as dependencies. */

    part def FileScope {
        doc /* Shared Package: DemaConsulting.FileScope, the file and path access of the pdfkit tool (a trusted scope over the working directory, whole-file reads, streaming atomic writes, a crash-safe log stream, non-throwing existence checks, real-path reporting, file identity, path joins, scratch workspaces with fixture helpers, native paths, link creation, and required links for the tests and the self-validation, and the exception contract). */

        metadata info : SoftwareInfo {
            designFiles = ("docs/design/shared/file-scope.md");
            verificationFiles = ("docs/verification/shared/file-scope.md");
            requirementFiles = ("docs/reqstream/shared/file-scope.yaml");
        }
    }
}
