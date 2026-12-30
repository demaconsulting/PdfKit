# Shared Package Integration Design

This document describes the overall Shared Package consumption strategy for the PdfKit repository.

## Overview

A Shared Package is a software package produced by a different repository of the same program and consumed here as a
dependency. This repository references a Shared Package by its advertised features, not by its internal design or
source; traceability to program-level requirements runs through the top-level project (the PdfKitTool system), not
directly between repositories. A Shared Package is part of the system that uses it in the SysML2 model
(`docs/sysml2/model/shared.sysml`), and each unit that uses it declares a dependency on it.

PdfKit has one Shared Package, used by PdfKitTool only. PdfKitCore, PdfKitLayout, and PdfKitSigning use none: they ship
as libraries for .NET 10 and later, while the Shared Package targets only .NET 10 and later, so the libraries stay free
of it.

| Shared Package | Used By | Purpose |
| --- | --- | --- |
| FileScope | PdfKitTool | Safe, consistent file and path access (see *file-scope.md*) |

FileScope is used by `Context`, `PdfFile`, `Validation`, and the commands through them. The test projects of the
tool and
of the Core library also use it, for their scratch folders; the shipped libraries do not.

## Consumption Strategy

- **Reference by features.** The requirements of a Shared Package (`docs/reqstream/shared/{package-name}.yaml`) name
  only the advertised features that the tool relies on, one requirement per feature, each with a justification. Each is
  a child of the PdfKitTool requirement that uses the feature, so the traceability from the system requirements to the
  tests passes through them.
- **Verify through the consumer.** A Shared Package has no test project here. Its requirements are verified by the tests
  of PdfKitTool that exercise the features end to end (see *Shared Package Verification Evidence*).
- **Enforce the integration.** The tool project enables the banned-API list that FileScope ships
  (`<FileScopeBannedApis>true</FileScopeBannedApis>`, checked by the BannedApiAnalyzers rule RS0030, an error in the
  build), so the features that the tool relies on cannot be silently skipped by new code. The tool has no list of its
  own and no suppression: every file and path operation goes through a scope (see *FileScope*).
- **Stable dependencies.** A stable package version needs stable dependencies: packing a stable
  `DemaConsulting.PdfKit.Tool` that depends on a prerelease package fails with NU5104. The Shared Packages of the tool
  are stable releases, so every package of the repository can be released as a stable version.
- **Upgrades.** The package is a plain (minimum) version in the project files of the tool, of the tool tests, and of
  the Core tests, and Dependabot raises it. An upgrade keeps all three at the same version, is accepted only when the
  tests pass, and needs a review of the design document of the package.
