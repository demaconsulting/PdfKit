## SbomMark

### Purpose

SbomMark (`DemaConsulting.SbomMark.MSBuild` and `DemaConsulting.SbomMark.Tool`) is chosen to give every
PdfKit package its software bill of materials (SBOM): a CycloneDX 1.6 and an SPDX 2.3 document that
describe the package, the components it contains, and the files it ships. Consumers of the packages
can use them to inventory their dependencies and match them against vulnerability data. The SBOM of the
CJK package (and of the tool, which bundles it) also states the third-party Adobe CMap data that the
package embeds, so every consumer inherits its license through the embedded SBOM. Shipped third-party
packages carry concluded licenses (`SbomMarkConclude`) in the SBOMs.

### Features Used

- Generation of the SBOMs during `dotnet pack`, embedded in each package at
  `_manifest/cyclonedx_1.6/manifest.cdx.json` and `_manifest/spdx_2.3/manifest.spdx.json`
- Decoration files, which add the embedded third-party data as components with a supplier, version,
  license, and source, and conclude the license of the package as a whole
- Package verification (`sbommark verify`), which compares every file of the package with the files
  that the SBOM lists
- Conformance checking (`sbommark check --profile ntia-2021`), which evaluates the SBOM against the
  NTIA 2021 minimum elements
- Dependency reports (`sbommark report`), which list the shipped components of a package grouped by
  license
- Built-in self-validation suite (`--validate`)

### Integration Pattern

The MSBuild extension is a build-time package reference of every packable project (PdfKitCore,
PdfKitLayout, PdfKitSigning, PdfKitCjk, and PdfKitTool; `PrivateAssets="all"`), so it never becomes a
dependency of a package. The projects set no SBOM identity or supplier properties: the identity of each
SBOM comes from the nuspec of the package, and its supplier defaults to the package authors. Each project
sets `SbomMarkConformance` to `ntia-2021`, so that `dotnet pack` evaluates the same conformance profile as
the CI gate. A project that references a sibling project needs no further setting: the sibling is a
first-party component of the package, with the version of the release.

The projects that ship third-party packages also conclude their licenses with `SbomMarkConclude`, each grounded in the
MIT expression that the nuspec of the package declares (`Declared`) and valid only while the package still declares it;
an item has no `Version`, so it covers every resolved version of the package, and a version that stops declaring MIT is
reviewed again. PdfKitSigning concludes System.Security.Cryptography.Pkcs, and PdfKitTool concludes that package, the
DEMA Consulting packages FileScope, HelpCards, and TestResults, and the source-only Polyfill package. The warnings of a
stale conclusion (SBM3046 and SBM3049) stay visible warnings, so that a dependency bump does not fail the build.

The third-party content that no package of the restore graph describes is recorded in decoration files
that sit next to the projects (`sbom-decoration.yaml`, named by `SbomMarkDecorationFile`):

- PdfKitCjk embeds the Adobe CMap resources and the Adobe ToUnicode mapping resources as resources
  (components of the kind `data`, contained by the package). Both are BSD-3-Clause licensed, so the
  decoration concludes the license of the package as `MIT AND BSD-3-Clause`, while the nuspec keeps the
  declared MIT expression, which the package gallery accepts.
- PdfKitTool bundles every library, so it names the decoration of PdfKitCjk, followed by its own, which
  concludes the license of the tool as the same `AND` expression and credits the author of the
  source-only Polyfill package, whose nuspec names only the package as its author.

The `sbommark` command is also consumed as a dotnet tool restored from the tool manifest. The CI build job
runs `dotnet sbommark --validate --results artifacts/sbommark-self-validation-{os}.trx` before the build.
After all five packages are packed into `packages/` it loops over the packages in `packages/*.nupkg` and,
for each one, runs `dotnet sbommark verify <package>` and
`dotnet sbommark check <package> --profile ntia-2021`, which fail the build on any finding. The build job
also runs `dotnet fileassert --results artifacts/fileassert-sbommark-{os}.trx sbommark`, which asserts that
each package contains both SBOMs and stores the results as OTS evidence. The build-docs job downloads the
packages of the Windows build and runs `dotnet sbommark report` for each of the five packages; the reports
become one section per package in the build notes. Each invocation is a single process call with no
persistent state.
