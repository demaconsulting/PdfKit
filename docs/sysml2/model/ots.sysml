package OtsDependencies {
    private import SoftwareItemMetadata::*;

    doc /* Off-the-shelf (OTS) runtime dependencies used by PdfKitTool and PdfKitSigning. */

    part def HelpCards {
        doc /* OTS: DemaConsulting.HelpCards. */

        metadata info : SoftwareInfo {
            designFiles = ("docs/design/ots/help-cards.md");
            verificationFiles = ("docs/verification/ots/help-cards.md");
            requirementFiles = ("docs/reqstream/ots/help-cards.yaml");
        }
    }

    part def TestResults {
        doc /* OTS: DemaConsulting.TestResults. */

        metadata info : SoftwareInfo {
            designFiles = ("docs/design/ots/test-results.md");
            verificationFiles = ("docs/verification/ots/test-results.md");
            requirementFiles = ("docs/reqstream/ots/test-results.yaml");
        }
    }

    part def CryptographyPkcs {
        doc /* OTS: System.Security.Cryptography.Pkcs. */

        metadata info : SoftwareInfo {
            designFiles = ("docs/design/ots/cryptography-pkcs.md");
            verificationFiles = ("docs/verification/ots/cryptography-pkcs.md");
            requirementFiles = ("docs/reqstream/ots/cryptography-pkcs.yaml");
        }
    }
}
