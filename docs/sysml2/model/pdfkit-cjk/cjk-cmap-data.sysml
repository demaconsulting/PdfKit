package PdfKitCjk_CjkCMapData {
    private import SoftwareItemMetadata::*;

    part def CjkCMapData {
        doc /* The Adobe CMap data of the package: the 59 predefined encoding CMaps of the Japanese, Simplified Chinese, Traditional Chinese, and Korean collections and the five CID to Unicode maps, imported unmodified under thirdparty with their licenses, provenance, and SHA-256 checksums, embedded as gzip-compressed copies, and served by name as the exact bytes of the original files, and nothing for any other name. */

        metadata info : SoftwareInfo {
            sourceFiles = (
                "src/DemaConsulting.PdfKit.CJK/CjkCMapData.cs",
                "src/DemaConsulting.PdfKit.CJK/DemaConsulting.PdfKit.CJK.csproj"
            );
            testFiles = ("test/DemaConsulting.PdfKit.CJK.Tests/CjkCMapDataTests.cs");
            designFiles = ("docs/design/pdfkit-cjk/cjk-cmap-data.md");
            verificationFiles = ("docs/verification/pdfkit-cjk/cjk-cmap-data.md");
            requirementFiles = ("docs/reqstream/pdfkit-cjk/cjk-cmap-data.yaml");
        }
    }
}
