# System Verification Design

This document describes the system-level verification strategy for PdfKitCjk, the `DemaConsulting.PdfKit.CJK` package.

## Verification Approach

The PdfKitCjk system is verified through system-level tests that exercise the package as a consumer uses it, together
with PdfKitCore, which does the decoding with the package's data. Each test builds a small PDF document in memory whose
page shows text with a Type 0 font that names a predefined CMap (or has an Adobe CJK collection with Identity-H) and has
no ToUnicode map and no embedded font program, encodes the text in the CMap's encoding with the operating system's code
page tables (Shift-JIS, EUC-JP, GB 2312, GBK, Big Five, KS C 5601, UHC) or as UTF-16, and extracts the text with
`PdfTextExtractor`. The expected result is the original Unicode text. The whole integrated system (both units, the
embedded data, the PdfKitCore registry and CMap parser, and the font decoding) runs as a real caller would use it; no
test doubles are used. The tests of the cases where the package is absent, and of the registry with test providers, are
in the PdfKitCore verification (the PdfKitCore test project does not reference this package).

System tests reside in the `DemaConsulting.PdfKit.CJK.Tests` project (`PdfKitCjkTests.cs`, and
`PdfKitCjkTests.PublicSurface.cs` for the public namespace); the document builder is in `CjkTestFile.cs`. Unit tests of
each unit reside in `{UnitName}Tests.cs` of the same project. All tests of the project run one after the other, because
they share the process-wide registry of providers and reset it to test discovery.

## Test Environment

The tests run on the standard xUnit test runner with no external services or configuration: documents are generated in
memory and the code pages come from the .NET shared framework. The unit tests read the imported data files from the
repository (found by walking up from the test output folder to `src/DemaConsulting.PdfKit.CJK/thirdparty`), so they run
from a repository checkout. They run on every target framework (`net10.0` and `net11.0`) and, in CI, on Windows, Linux,
and macOS.

## Acceptance Criteria

- All system tests pass with zero failures on every target framework and operating system.
- Japanese, Simplified Chinese, Traditional Chinese, and Korean text in each tested predefined CMap (both writing
  modes, CIDFontType0 and CIDFontType2) extracts as the original text with nothing unmapped.
- An Identity-H font of an Adobe collection extracts its text through the collection's CID to Unicode map, and a page
  of a font using the package reports no issue.
- Referencing the package suffices (discovery) and explicit registration works, in a registry in the state of a new
  process.
- A predefined CMap the package does not carry is reported as not available without suggesting the package.
- The data the package serves is byte for byte the imported Adobe files, as their recorded checksums say, with the
  licenses and provenance beside them; the packed package carries the data, the licenses, the provenance, and the
  checksums at their documented paths (opened by the build with FileAssert after `dotnet pack`).

## Test Scenarios

### Predefined Japanese CMaps

Japanese text with kanji, hiragana, katakana, Latin letters, and digits, in `90ms-RKSJ-H`, `90ms-RKSJ-V`,
`90msp-RKSJ-H`, `EUC-H`, `UniJIS-UCS2-H`, `UniJIS-UCS2-V`, `UniJIS-UTF16-H`, and `UniJIS-UTF16-V`, over CIDFontType0 and
CIDFontType2 fonts, extracts as the original text with no unmapped glyph. This scenario is tested by
`PdfKitCjk_ExtractText_Japanese_ExtractsUnicode`.

### Predefined Simplified Chinese CMaps

Simplified Chinese text in `GB-EUC-H`, `GBpc-EUC-H`, `GBK-EUC-H`, `GBKp-EUC-H`, `GBK2K-H`, `UniGB-UCS2-H`, and
`UniGB-UTF16-V` extracts as the original text. This scenario is tested by
`PdfKitCjk_ExtractText_SimplifiedChinese_ExtractsUnicode`.

### Predefined Traditional Chinese CMaps

Traditional Chinese text in `B5pc-H`, `ETen-B5-H`, `ETenms-B5-V`, `HKscs-B5-H`, `UniCNS-UCS2-H`, and `UniCNS-UTF16-H`
extracts as the original text. This scenario is tested by `PdfKitCjk_ExtractText_TraditionalChinese_ExtractsUnicode`.

### Predefined Korean CMaps

Korean text in `KSC-EUC-H`, `KSCms-UHC-H`, `KSCms-UHC-HW-H`, `UniKS-UCS2-H`, and `UniKS-UTF16-V` extracts as the
original text. This scenario is tested by `PdfKitCjk_ExtractText_Korean_ExtractsUnicode`.

### Collection Text Without Predefined CMap

An Identity-H font of Adobe-Japan1 showing CIDs 843 and 845 extracts the hiragana A and I with nothing unmapped, and the
Japanese text through `UniJIS-UCS2-H` has no unmapped glyph, every letter has a CID, and the page has no issue. This
scenario is tested by `PdfKitCjk_ExtractText_IdentityEncodingInAdobeCollection_UsesCidToUnicodeMap` and
`PdfKitCjk_ExtractText_PackageReferenced_ReportsNothingUnmapped`.

### Registration and Discovery

With the registry reset to the state of a new process and the package registered explicitly, Korean text through
`KSCms-UHC-H` is extracted and the provider is registered; with nothing registered, Chinese text through `GBK-EUC-H` is
extracted because Core discovers and registers the package by itself. This scenario is tested by
`PdfKitCjk_Register_ExplicitRegistration_DecodesText` and
`PdfKitCjk_ExtractText_NoRegistration_PackageIsDiscovered`.

### Unavailable CMaps

A font naming `UniJIS2004-UTF16-H`, which the package does not carry, has two unmapped glyphs, and the reason names the
CMap and its collection as not available without suggesting the package. This scenario is tested by
`PdfKitCjk_ExtractText_UnknownPredefinedCMap_ReportsNotAvailable`.

### Adobe Data

Every CMap the package lists is served by its public provider byte for byte as the imported Adobe file, whose SHA-256
checksum is the one recorded in `SHA256SUMS`; the two license files of the sources, the provenance README, and the
checksum list are in the folder the data is imported from, and the checksum list covers both licenses. This scenario is
tested by `PdfKitCjk_Data_ServedCMaps_MatchRecordedChecksumsWithLicensesAccompanying`.

The packed archive is opened by the build, not by a unit test: after `dotnet pack`, a FileAssert test (the group
`cjk-package` of `.fileassert.yaml`) opens the produced `DemaConsulting.PdfKit.CJK` package and asserts that both
target-framework assemblies carry the embedded CMap resources and that the two license files, the provenance README,
and the `SHA256SUMS` list are present at `licenses/thirdparty/` with their expected content, so a pack item that is
dropped or misplaced fails the build. This scenario is tested by `PdfKitCjk_Package_ThirdPartyNoticesShipped`.

### Public Namespace: Every Public Type Is in the CJK Namespace

A scan of the exported types of the assembly finds no public type outside `DemaConsulting.PdfKit.CJK`. This scenario is
tested by `PdfKitCjk_PublicNamespaces_AllPublicTypes_InTheCjkNamespace`.

### No Experimental Tier: No Public Member Carries a Tier Mark

A scan of the exported types of the assembly and of their public members finds none that carries the experimental or the
obsolete attribute. This scenario is tested by `PdfKitCjk_PublicApi_NoExperimentalOrObsoleteTier_Found`.

### Platform Support

The discovery and explicit registration tests run on Windows, Linux, and macOS and on every target framework; their
results with source filters prove the platform requirements. This scenario is tested by
`PdfKitCjk_ExtractText_NoRegistration_PackageIsDiscovered` and `PdfKitCjk_Register_ExplicitRegistration_DecodesText`.
