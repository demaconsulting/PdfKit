# Shared Package Verification Evidence

This document describes the overall Shared Package verification strategy for the PdfKit repository.

## Overview

A Shared Package is produced and verified by another repository of the same program, so this repository does not repeat
that verification. It proves instead that the advertised features that the `pdfkit` tool relies on work as the tool
needs, through the tests of the tool that exercise them end to end. A Shared Package has no test project of its own.
Each requirement of a Shared Package (`docs/reqstream/shared/{package-name}.yaml`) is mapped to tests of
PdfKitTool in `test/DemaConsulting.PdfKit.Tool.Tests/`, and the ReqStream trace matrix records the mapping.

| Shared Package | Verification Approach |
| --- | --- |
| FileScope | Unit and system tests of PdfKitTool that read, write, link, and compare files through the tool |

Each Shared Package has an individual verification document (`docs/verification/shared/{package-name}.md`) that records
the approach and the named test scenarios. Link scenarios (symbolic links, junctions, and hard links) skip on platforms
or for users that cannot create the link, so every requirement is also mapped to at least one test that runs on every
platform. The test projects of the tool and of the Core library also use FileScope, for their scratch folders only.
