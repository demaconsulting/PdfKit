# System Design

This document provides the system-level design for PdfKitCore, the `DemaConsulting.PdfKit.Core` library.

![PdfKitCore Structure](PdfKitCoreView.svg)

## Architecture

PdfKitCore is the foundational PdfKit library for reading, building, modifying, extracting content from, and
digitally signing PDF files. Those PDF capabilities are planned and not yet designed; at this scaffold stage the
system consists of:

- **Demo Unit**: Temporary placeholder greeting functionality that demonstrates the library patterns until the
  first PDF subsystem replaces it

There are no subsystems and no relationships between software items beyond the system exposing
the `Demo` unit directly through its public API; see *Demo Unit Design* for the unit's internal
collaboration (none — `Demo` is a self-contained leaf class).

## External Interfaces

The system exposes the following public API to external consumers:

- **Demo()**: Default constructor; initializes the instance with the default prefix `"Hello"`
- **Demo(string prefix)**: Custom-prefix constructor; initializes the instance with the specified
  prefix. Throws `ArgumentNullException` if `prefix` is null; throws `ArgumentException` if
  `prefix` is an empty string.
- **Demo.Prefix**: Read-only property that returns the greeting prefix configured at construction
- **Demo.DemoMethod(string name)**: Returns a greeting string in the format `{prefix}, {name}!`.
  Throws `ArgumentNullException` if `name` is null; throws `ArgumentException` if `name` is an
  empty string.

| Interface | Direction | Format | Constraints |
| --- | --- | --- | --- |
| `Demo()` | Inbound | Constructor call | None; always succeeds |
| `Demo(string prefix)` | Inbound | Constructor call | `prefix` non-null, non-empty |
| `Demo.Prefix` | Outbound | `string` property read | None; always succeeds |
| `Demo.DemoMethod(string name)` | Inbound/Outbound | Method call / `string` return | `name` non-null, non-empty |

## Dependencies

PdfKitCore has no runtime OTS items and no Shared Packages: it is implemented
exclusively against the .NET Base Class Library, and its package references (analyzers, SourceLink,
and SBOM generation) are private build-time assets that do not flow to consumers. The OTS
tools that build, test, and document the library never ship; they are the parts of the `Toolchain`
described in *OTS Integration Design* (`docs/design/ots.md`).

## Risk Control Measures

N/A - PdfKitCore currently provides only placeholder functionality with no safety-critical behavior
requiring risk control measures (IEC 62304 §5.3.3).

## Data Flow

**Construction path:**

1. **Input**: Constructor parameter `prefix` (optional; defaults to `"Hello"` when using `Demo()`)
2. **Validation**: `Demo(string prefix)` rejects null with `ArgumentNullException`; rejects empty
   string with `ArgumentException`
3. **Storage**: Valid prefix stored for use in subsequent greeting calls

**Method-call path:**

1. **Input**: Method parameter `name` (required, non-empty string)
2. **Validation**: `DemoMethod` rejects null with `ArgumentNullException`; rejects empty string
   with `ArgumentException`
3. **Processing**: Simple string formatting combining stored prefix and supplied name
4. **Output**: Formatted greeting string in the format `{prefix}, {name}!`

## Design Constraints

- **Simplicity**: Minimal placeholder functionality until the PDF capabilities are designed
- **Compliance**: All functionality must be traceable to requirements
- **Quality**: Zero warnings, full test coverage, complete documentation
- **Portability**: Compatible across supported .NET platforms

### Platform Support

The library targets the following frameworks, covering the supported modern .NET runtimes:

| Target Framework | Runtime / Environment |
| --- | --- |
| `net8.0` | .NET 8 LTS |
| `net9.0` | .NET 9 |
| `net10.0` | .NET 10 LTS |
| `net11.0` | .NET 11 |

The library is supported on the following operating systems:

- **Windows** — primary developer and CI platform
- **Linux** — CI/CD and containerized environments
- **macOS** — developer workstations using Apple platforms

Portability is achieved by restricting the implementation exclusively to Base Class Library (BCL)
APIs available across all target frameworks. No platform-specific native interop, OS-specific
APIs, or framework-version-specific features are used.

### Integration Patterns

- **NuGet Packaging**: Standard .NET library packaging and distribution
- **CI/CD Integration**: Automated build, test, and quality validation
- **Requirements Traceability**: All features linked to passing tests
- **Review Management**: Systematic file review using ReviewMark patterns
