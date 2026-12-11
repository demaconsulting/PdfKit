# Shared Package Integration Design

This document describes the overall Shared Package consumption strategy for the PdfKit repository.

## Overview

A Shared Package is a software package produced by a different repository of the same program and consumed here as a
dependency. This repository references a Shared Package by its advertised features, not by its internal design or
source; traceability to program-level requirements runs through the top-level project (the PdfKitTool system), not
directly between repositories. A Shared Package is part of the system that uses it in the SysML2 model
(`docs/sysml2/model/shared.sysml`), and each unit that uses it declares a dependency on it.

PdfKit has one Shared Package, used by PdfKitTool only. PdfKitCore, PdfKitLayout, and PdfKitSigning use none: they ship
as libraries for .NET 8 and later, while the Shared Package targets only .NET 10 and later, so the libraries stay free
of it.

| Shared Package | Used By | Purpose |
| --- | --- | --- |
| FileScope | PdfKitTool | Safe, consistent file and path access (see *file-scope.md*) |

FileScope is used by `Context`, `PdfFile`, `Validation`, and the commands through them.

## Consumption Strategy

- **Reference by features.** The requirements of a Shared Package (`docs/reqstream/shared/{package-name}.yaml`) name
  only the advertised features that the tool relies on, one requirement per feature, each with a justification. Each is
  a child of the PdfKitTool requirement that uses the feature, so the traceability from the system requirements to the
  tests passes through them.
- **Verify through the consumer.** A Shared Package has no test project here. Its requirements are verified by the tests
  of PdfKitTool that exercise the features end to end (see *Shared Package Verification Evidence*).
- **Enforce the integration.** The tool project bans the APIs that bypass the package (`BannedSymbols.txt`, checked by
  the BannedApiAnalyzers rule RS0030, an error in the build), so the features that the tool relies on cannot be
  silently skipped by new code. Any suppression is local, in a unit whose design documents the reason.
- **Prerelease dependencies.** A package that is a prerelease makes the dependent package a prerelease: a stable
  `DemaConsulting.PdfKit.Tool` would fail packing with NU5104. See *PdfKitTool*, Dependencies, and the release process
  in `CONTRIBUTING.md`.
- **Upgrades.** The package version is pinned in the project files of the tool and of the tool tests. Upgrading it
  requires updating both, re-running the tests of the tool, and a review of the design document of the package.
