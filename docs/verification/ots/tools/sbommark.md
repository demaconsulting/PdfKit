## SbomMark Verification

This document provides the verification evidence for the `SbomMark` OTS software item.

### Required Functionality

SbomMark embeds a CycloneDX 1.6 and an SPDX 2.3 SBOM in each package during `dotnet pack`, and its `sbommark`
command verifies that the SBOMs describe the files of the package, checks them against a conformance profile,
and reports the shipped components of each package for the build notes.

### Verification Approach

SbomMark is verified by three complementary layers of evidence. First, the CI build job runs
`dotnet sbommark --validate --results artifacts/sbommark-self-validation-{os}.trx`, exercising SbomMark's
built-in self-validation suite and recording the results for ReqStream.

Second, after `dotnet pack` the CI build job loops over the packages in `packages/*.nupkg` and, for each
package it just built, runs `dotnet sbommark verify <package>` and
`dotnet sbommark check <package> --profile ntia-2021`. Either command exits with an error on any finding, so a
package whose SBOMs do not match its files, or that lacks an NTIA 2021 minimum element, fails the build.

Third, the CI build job runs `dotnet fileassert --results artifacts/fileassert-sbommark-{os}.trx sbommark`,
which asserts that each of the five packages contains exactly one CycloneDX 1.6 and one SPDX 2.3 SBOM at their
standard paths. The build-docs job then reports the shipped components of each package with
`dotnet sbommark report`, and the FileAssert checks of the build notes (`Pandoc_BuildNotesHtml` and
`WeasyPrint_BuildNotesPdf`) assert that the reports are present and list a shipped component.

### Test Scenarios

#### SbomMarkTool_GenerateBothFormats

**Scenario**: SbomMark self-validation generates the SBOMs of a package.

**Expected**: Writes both a CycloneDX and an SPDX document.

**Requirement coverage**: `PdfKit-OTS-SbomMark`.

#### SbomMarkTool_VerifyPackage

**Scenario**: SbomMark self-validation verifies a package against its embedded SBOMs.

**Expected**: Reports that the package matches its SBOMs.

**Requirement coverage**: `PdfKit-OTS-SbomMark`.

#### SbomMark_PackageSboms

**Scenario**: After `dotnet pack`, FileAssert checks the entries of the five packages.

**Expected**: Each package contains one `_manifest/cyclonedx_1.6/manifest.cdx.json` entry that names CycloneDX
and one `_manifest/spdx_2.3/manifest.spdx.json` entry that names SPDX-2.3.

**Requirement coverage**: `PdfKit-OTS-SbomMark`.

### Requirements Coverage

- **`PdfKit-OTS-SbomMark`**: SbomMarkTool_GenerateBothFormats, SbomMarkTool_VerifyPackage,
  SbomMark_PackageSboms
