package PdfKitCjk {
    public import PdfKitCjk_CjkCMapData::*;
    public import PdfKitCjk_CjkRegistration::*;
    private import SoftwareItemMetadata::*;

    doc
    /*
     * PdfKitCjk is the DemaConsulting.PdfKit.CJK package, the optional CJK data package of PdfKit built on the public
     * API of PdfKitCore. It carries Adobe's open source CMap resources for the Japanese, Simplified Chinese,
     * Traditional Chinese, and Korean character collections (the predefined encoding CMaps that PDF lists for
     * CID-keyed fonts and the CID to Unicode maps of the collections), imported unmodified, and supplies them to the
     * predefined CMap registry of PdfKitCore, so that text of CJK fonts that name a predefined CMap or belong to an
     * Adobe collection but have no ToUnicode map is extracted. Referencing the package suffices, because PdfKitCore
     * finds it by name; explicit registration is available for trimmed applications.
     */

    part def PdfKitCjkSystem {
        doc /* The PdfKitCjk package system as a whole. */

        metadata info : SoftwareInfo {
            testFiles = (
                "test/DemaConsulting.PdfKit.CJK.Tests/PdfKitCjkTests.cs",
                "test/DemaConsulting.PdfKit.CJK.Tests/CjkTestFile.cs"
            );
            designFiles = ("docs/design/pdfkit-cjk.md");
            verificationFiles = ("docs/verification/pdfkit-cjk.md");
            requirementFiles = ("docs/reqstream/pdfkit-cjk.yaml");
        }

        part cMapData : CjkCMapData;
        part registration : CjkRegistration;
    }
}
