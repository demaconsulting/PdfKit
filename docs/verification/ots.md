# OTS Verification Evidence

This document describes the overall Off-The-Shelf (OTS) verification strategy for the PdfKit
repository.

## Overview

Every OTS item used to build and verify this repository is verified through a combination of self-validation CLI flags
(where the tool provides a `--validate` or equivalent self-test mode), pipeline-evidence-based verification (where a
passing CI pipeline run, having produced and validated the expected output at each stage, constitutes proof that the
tool executed correctly), and, for the runtime OTS items that ship with the `pdfkit` tool and the Signing library,
integration tests in the repository-level `test/OtsSoftwareTests/` project, one test file per item. That project
references each package directly rather than through the tool or library, so the OTS evidence stays distinct from the
tests of PdfKitTool and PdfKitSigning. PdfKitCore and PdfKitLayout have no runtime OTS items. Each item's individual
verification document (`docs/verification/ots/{ots-name}.md` for runtime OTS items and
`docs/verification/ots/tools/{tool-name}.md` for OTS tools) records the detailed approach and named test scenarios.

## Runtime OTS Items

| Runtime OTS Item | Verification Approach |
| --- | --- |
| HelpCards | Integration tests in `test/OtsSoftwareTests/HelpCardsTests.cs` of help and test helpers |
| TestResults | Integration tests in `test/OtsSoftwareTests/TestResultsTests.cs` of TRX and JUnit output |
| CryptographyPkcs | Integration tests in `test/OtsSoftwareTests/CryptographyPkcsTests.cs` of CMS and RFC 3161 |

## OTS Tools

| OTS Tool | Verification Approach |
| --- | --- |
| BuildMark | Self-validation CLI suite plus pipeline evidence via build-notes document |
| CanvasNet | Self-validation CLI suite plus pipeline evidence via the Pandoc filter in every document |
| FileAssert | Self-validation CLI suite plus transitive evidence from document assertions |
| LintMark | Self-validation CLI suite plus pipeline evidence via `lint.ps1 -All` |
| Pandoc | Pipeline evidence: FileAssert assertions on each generated HTML document |
| ReqStream | Self-validation CLI suite plus pipeline evidence via --enforce traceability |
| ReviewMark | Self-validation CLI suite plus pipeline evidence via review plan/report |
| SarifMark | Self-validation CLI suite plus pipeline evidence via SARIF markdown report |
| SbomMark | Self-validation CLI suite plus pipeline evidence via package `verify` and `check` |
| SonarMark | Self-validation CLI suite plus pipeline evidence via SonarCloud report |
| SonarScanner | FileAssert assertion on the `report-task.txt` of the submitted analysis |
| SysML2Tools | Self-validation CLI suite plus pipeline evidence via lint and rendered SVGs |
| TextLint | Self-validation CLI suite plus pipeline evidence via `lint.ps1 -All` |
| veraPDF | FileAssert assertions on the veraPDF reports of the PDF/A and PDF/UA samples |
| VersionMark | Self-validation CLI suite plus pipeline evidence via version data |
| WeasyPrint | Pipeline evidence: FileAssert assertions on each generated PDF document |
| xUnit | Self-validation via discovery, execution, and TRX reporting of tests |
| YamlLint | Self-validation CLI suite plus pipeline evidence via `lint.ps1 -All` |
