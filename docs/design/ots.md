# OTS Integration Design

This document describes the overall Off-The-Shelf (OTS) integration strategy for the PdfKit
repository.

## Overview

OTS items fall into two categories:

- **Runtime OTS items** are linked into a shipped package. PdfKitCore has none: it is implemented exclusively against
  the .NET Base Class Library (including `System.Security.Cryptography` for MD5, SHA-2, and AES), and its package
  references (analyzers including the public-API analyzer, SourceLink, SBOM generation, and API documentation) are all
  private build-time assets that do not flow to consumers. PdfKitLayout has none either: it is built only on PdfKitCore
  (a sibling system of this
  repository, not an OTS item) and the .NET Base Class Library, with the same private build-time package references.
  PdfKitSigning is built on PdfKitCore and ships one runtime OTS item, CryptographyPkcs
  (System.Security.Cryptography.Pkcs), which is not part of the shared framework on any target framework. PdfKitTool
  references PdfKitSigning, so the tool package carries CryptographyPkcs too (the `verify` command and the
  self-validation use it through PdfKitSigning), and it ships the runtime OTS items listed below; its other package
  references (analyzers including the banned-API analyzer, SourceLink, SBOM generation, and Polyfill) are private
  build-time assets. The tool also depends on the DemaConsulting.FileScope package, which is not an OTS item: it is
  produced by another repository of the same program and is documented as a Shared Package (see *Shared Package
  Integration Design*).
- **OTS tools** build, test, document, and check the library and the tool but never ship. Each one
  provides a stage of the documentation, requirements-traceability, testing, linting, and
  quality-reporting pipeline invoked by `build.ps1`, `lint.ps1`, `fix.ps1`, and the
  `.github/workflows/build.yaml` CI workflow. They are the parts of the `Toolchain` in
  `docs/sysml2/model/tools.sysml`:

![OTS Tools](ToolchainView.svg)

## Runtime OTS Items

Runtime OTS items are linked into the `pdfkit` tool or the Signing library and ship with them. They are parts of the
PdfKitTool and PdfKitSigning systems in `docs/sysml2/model/ots.sysml`, and each unit that uses one declares a
dependency on it:

| Runtime OTS Item | Purpose |
| --- | --- |
| HelpCards | Built-in help library, used by `HelpCommand` (see *help-cards.md*) |
| TestResults | Test-results serialization library, used by `Validation` (see *test-results.md*) |
| CryptographyPkcs | CMS and RFC 3161 library, used by PdfKitSigning (see *cryptography-pkcs.md*) |

Each item's requirements and verification evidence are recorded in `docs/reqstream/ots/{ots-name}.yaml`
and `docs/verification/ots/{ots-name}.md` respectively.

## OTS Tools

| OTS Tool | Purpose |
| --- | --- |
| BuildMark | Generates build-notes documentation from GitHub Actions metadata |
| CanvasNet | Renders the diagrams and pictures of the documents through its Pandoc filter |
| FileAssert | Validates generated documents (HTML/PDF) against acceptance criteria |
| LintMark | Lints and auto-fixes Markdown files |
| Pandoc | Converts Markdown documentation to HTML |
| ReqStream | Enforces requirements-to-test traceability |
| ReviewMark | Plans and reports file review coverage and currency (enforcement is not enabled in CI) |
| SarifMark | Converts CodeQL SARIF results into a markdown report |
| SbomMark | Embeds, verifies, checks, and reports the CycloneDX and SPDX SBOMs of the packages |
| SonarMark | Generates a SonarCloud quality report |
| SonarScanner | Submits the static analysis and coverage of the build to SonarCloud |
| SysML2Tools | Validates the SysML2 architecture model and renders its views to SVG |
| TextLint | Spell-checks documentation, configuration, and source files |
| veraPDF | Validates the PDF/A and PDF/UA sample documents that PdfKit writes (Docker image; Ubuntu build leg only) |
| VersionMark | Captures and publishes tool-version information |
| WeasyPrint | Converts HTML documentation to PDF |
| xUnit | Discovers and executes unit and integration tests |
| YamlLint | Lints and auto-fixes YAML files |

Each tool's individual design document (`docs/design/ots/tools/{tool-name}.md`) records its
Purpose, Features Used, and Integration Pattern. Each tool's requirements and verification evidence
are recorded in `docs/reqstream/ots/tools/{tool-name}.yaml` and
`docs/verification/ots/tools/{tool-name}.md` respectively.
