# Introduction

This document provides the detailed design for PdfKit, the DEMA Consulting .NET library for reading,
writing, and signing PDF files, and its companion `pdfkit` command-line tool.

## Purpose

The purpose of this document is to serve as the design entry point and provide detailed design
specifications for the PdfKit systems. This documentation enables formal code review by providing
implementation specifications, supports compliance auditing by maintaining clear traceability from
requirements through design to code, aids maintenance by documenting system structure and
interactions, and ensures quality assurance through detailed technical specifications.

This document is intended for:

- Software developers implementing and maintaining the systems
- Code reviewers validating implementation against design
- Compliance auditors tracing requirements through design to implementation
- Quality assurance teams validating system behavior

## Scope

This document covers the detailed design of the two PdfKit systems and their constituent software
items. The repository is at its scaffold stage: the PDF capabilities (reading, writing, modifying,
content extraction, and signing) are planned and not yet designed.

- **PdfKitCore (System)** — the `DemaConsulting.PdfKit.Core` library package
  - **Demo (Unit)** — temporary placeholder greeting class that demonstrates the library patterns
- **PdfKitTool (System)** — the `DemaConsulting.PdfKit.Tool` dotnet tool package (command `pdfkit`)
  - **Program (Unit)** — entry point and execution orchestrator
  - **Cli (Subsystem)** — command-line interface
    - **Context (Unit)** — command-line argument parser and I/O owner
    - **HelpCommand (Unit)** — built-in help command
  - **SelfTest (Subsystem)** — self-validation framework
    - **Validation (Unit)** — self-validation test runner
  - **Utilities (Subsystem)** — shared utilities
    - **PathHelpers (Unit)** — safe path combination and output-folder creation

The following OTS items are also covered. HelpCards and TestResults are runtime OTS items that ship
with the `pdfkit` tool; all the others are OTS tools that build, test, and document the library and
the tool but never ship (PdfKitCore has no runtime OTS items):

- **BuildMark** — build-notes documentation tool
- **CanvasNet** — Pandoc-filter diagram rendering tool
- **FileAssert** — document assertion tool
- **HelpCards** — built-in help library (runtime, PdfKitTool)
- **LintMark** — Markdown lint and auto-fix tool
- **Pandoc** — Markdown-to-HTML conversion tool
- **ReqStream** — requirements traceability tool
- **ReviewMark** — file review enforcement tool
- **SarifMark** — SARIF report conversion tool
- **SonarMark** — SonarCloud quality report tool
- **SonarScanner** — SonarCloud analysis submission tool
- **SysML2Tools** — architecture model lint and diagram rendering tool
- **TestResults** — test-results serialization library (runtime, PdfKitTool)
- **TextLint** — spell-checking tool
- **VersionMark** — tool-version documentation tool
- **WeasyPrint** — HTML-to-PDF conversion tool
- **xUnit** — unit-testing framework
- **YamlLint** — YAML lint and auto-fix tool

Version applicability: This design applies to all versions of PdfKit.

The following topics are explicitly excluded from this design documentation:

- External library internals and third-party OTS components; only their integration and usage
  design is documented
- Build pipeline configuration and CI/CD processes
- Deployment, packaging, and distribution mechanisms
- Infrastructure and hosting environment details
- Test projects and test infrastructure

## Software Structure

The software structure is modeled in SysML2 under `docs/sysml2/` and rendered to the
diagram below by SysML2Tools as part of the build pipeline. AI agents should query the
SysML2 model directly (see the `sysml2tools-query` skill) rather than parsing this
diagram or the prose below. The systems capture the shipped runtime composition only: their
subsystems, units, and the runtime OTS libraries HelpCards and TestResults
(`docs/sysml2/model/ots.sysml`). The other OTS items listed in Scope never ship, so they are the
parts of the `Toolchain` in `docs/sysml2/model/tools.sysml`, drawn in *OTS Integration Design*.

![Software Structure](SoftwareStructureView.svg)

PdfKitCore currently contains only the `Demo` placeholder unit directly under the system level;
the planned PDF capabilities will add subsystems that organize related units behind well-defined
interfaces. PdfKitTool is structured as the `Program` entry point plus the Cli, SelfTest, and
Utilities subsystems. The tool project references the PdfKitCore project so that the library ships
inside the tool package, but no tool unit uses a PdfKitCore type yet, so the model shows no
dependency between the systems.

The diagram below complements the structure view by showing the systems in their run-time context:
how an application calls the library, how a user or CI pipeline runs the `pdfkit` tool, and which
inputs, outputs, and dependencies they involve. Capabilities that are planned but not yet
implemented are drawn dashed and labeled as planned.

![PdfKit architecture: an application calls the DemaConsulting.PdfKit.Core library (today the Demo placeholder; PDF reading, writing, content, and signing planned), and a user or CI pipeline runs the pdfkit tool (Program, Cli, SelfTest, Utilities with the HelpCards and TestResults libraries), which bundles the library, prints help, and writes TRX or JUnit validation results; PDF files in and out are planned](architecture.svg)

## Folder Layout

The source code folder structure mirrors the software structure organization, with file paths
and descriptions as follows:

```text
src/
├── DemaConsulting.PdfKit.Core/   — PdfKitCore library
│   └── Demo.cs                   — placeholder greeting class
└── DemaConsulting.PdfKit.Tool/   — PdfKitTool dotnet tool (command pdfkit)
    ├── Program.cs                — entry point and execution orchestrator
    ├── Cli/                      — command-line interface subsystem (Context.cs, HelpCommand.cs)
    ├── Help/                     — built-in help cards (Markdown with front matter), embedded in the assembly
    ├── SelfTest/                 — self-validation subsystem (Validation.cs)
    └── Utilities/                — shared utilities subsystem (PathHelpers.cs)
```

As the planned PDF capabilities are added, the library folder will expand to mirror the software
architecture with subsystem-specific folders containing their respective units.

## Document Conventions

Throughout this document:

- Class names, method names, property names, and file names appear in `monospace` font.
- The word **shall** denotes a design constraint that the implementation must satisfy.
- Section headings within each unit chapter follow a consistent structure: overview, data model,
  methods/algorithms, and interactions with other units.
- Text tables are used in preference to diagrams, which may not render in all PDF viewers.

## Companion Artifact Structure

Each local software item has corresponding artifacts in parallel directory trees:

- Requirements: `docs/reqstream/{system}/.../{item}.yaml` (kebab-case, `pdfkit-core` or `pdfkit-tool`)
- Design docs: `docs/design/{system}/.../{item}.md` (kebab-case)
- Verification design: `docs/verification/{system}/.../{item}.md` (kebab-case)
- Source code: `src/DemaConsulting.PdfKit.{Core|Tool}/.../{Item}.cs` (PascalCase for C#)
- Tests: `test/DemaConsulting.PdfKit.{Core|Tool}.Tests/.../{Item}Tests.cs` (PascalCase for C#)
- SysML2 model: `docs/sysml2/model/{system}/.../{item}.sysml` (kebab-case)

OTS items have integration and usage documentation parallel to the system folders:

- Requirements: `docs/reqstream/ots/{ots-name}.yaml`
- Design: `docs/design/ots/{ots-name}.md`
- Verification: `docs/verification/ots/{ots-name}.md`
- Integration tests (runtime OTS items only): `test/OtsSoftwareTests/{OtsName}Tests.cs`
- OTS tools use the same paths under an `ots/tools/` subfolder

Review-sets: defined in `.reviewmark.yaml`

## References

- PdfKit User Guide — the compiled User Guide document for this repository.
- PdfKit Repository (<https://github.com/demaconsulting/PdfKit>) — the PdfKit source repository
  hosted on GitHub.
