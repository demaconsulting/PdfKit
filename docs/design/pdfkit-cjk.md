# System Design

This document provides the system-level design for PdfKitCjk, the `DemaConsulting.PdfKit.CJK` package.

![PdfKitCjk Structure](PdfKitCjkView.svg)

## Architecture

PdfKitCjk is the optional CJK data package of PdfKit. It carries Adobe's open source CMap resources for the four CJK
character collections so that PdfKitCore can decode the text of Japanese, Chinese, and Korean CID-keyed fonts that name
a predefined CMap, or that belong to an Adobe collection, but carry no ToUnicode map. The data is not part of the Core
package: applications that never meet such documents carry none of it. The system contains no PDF logic of its own; it
supplies data through the provider contract of PdfKitCore (`IPdfPredefinedCMapProvider`) and consists of two units, both
directly under the system:

- **CjkCMapData**: the 59 predefined encoding CMaps and the five CID to Unicode maps, embedded as gzip-compressed
  copies of the unmodified Adobe files and served by name
- **CjkRegistration**: the public `PdfKitCjk` class (registration, the provider, the list of names) and the provider
  that serves the data to the Core registry

The flow from a document to text is almost entirely in PdfKitCore; the package is consulted for data only:

```mermaid
flowchart TD
    A[PdfKitCore: font names a predefined CMap, or an Adobe CJK collection without ToUnicode] --> B[PdfPredefinedCMaps: no provider has the name]
    B --> C[One-time discovery: Assembly.Load DemaConsulting.PdfKit.CJK, call PdfKitCjk.Register]
    C --> D[CjkRegistration: provider registered]
    B --> E[Provider asked for the name]
    D --> E
    E --> F[CjkCMapData: decompress the embedded Adobe file]
    F --> G[PdfKitCore parses once, shares: code to CID, CID to Unicode]
```

## External Interfaces

The system exposes the following public API (namespace `DemaConsulting.PdfKit.CJK`):

- **PdfKitCjk** (static class): `Register()` registers the package's provider with `PdfPredefinedCMaps` (idempotent),
  `Provider` is the single `IPdfPredefinedCMapProvider` instance, and `CMapNames` lists the names of the CMaps carried
  (a new list on every call)

The contract it implements and the registry it joins belong to PdfKitCore (`IPdfPredefinedCMapProvider`,
`PdfPredefinedCMaps`). Package contents (CMaps by name):

- **Japanese (Adobe-Japan1)**: `83pv-RKSJ-H`, `90ms-RKSJ-H/V`, `90msp-RKSJ-H/V`, `90pv-RKSJ-H`, `Add-RKSJ-H/V`,
  `EUC-H/V`, `Ext-RKSJ-H/V`, `H`, `V`, `UniJIS-UCS2-H/V`, `UniJIS-UCS2-HW-H/V`, `UniJIS-UTF16-H/V`
- **Simplified Chinese (Adobe-GB1)**: `GB-EUC-H/V`, `GBpc-EUC-H/V`, `GBK-EUC-H/V`, `GBKp-EUC-H/V`, `GBK2K-H/V`,
  `UniGB-UCS2-H/V`, `UniGB-UTF16-H/V`
- **Traditional Chinese (Adobe-CNS1)**: `B5pc-H/V`, `HKscs-B5-H/V`, `ETen-B5-H/V`, `ETenms-B5-H/V`, `CNS-EUC-H/V`,
  `UniCNS-UCS2-H/V`, `UniCNS-UTF16-H/V`
- **Korean (Adobe-Korea1)**: `KSC-EUC-H/V`, `KSCms-UHC-H/V`, `KSCms-UHC-HW-H/V`, `KSCpc-EUC-H`, `UniKS-UCS2-H/V`,
  `UniKS-UTF16-H/V`
- **CID to Unicode maps**: `Adobe-Japan1-UCS2`, `Adobe-GB1-UCS2`, `Adobe-CNS1-UCS2`, `Adobe-Korea1-UCS2`, and
  `Adobe-KR-UCS2`

## Dependencies

PdfKitCjk uses the public API of the PdfKitCore system of this repository: the `IPdfPredefinedCMapProvider` contract
and the `PdfPredefinedCMaps` registry, through a project reference that becomes a NuGet dependency on
`DemaConsulting.PdfKit.Core` of the same version. PdfKitCore is a sibling system, not an OTS item or a Shared Package;
the SysML2 model shows the units' use of it as dependencies, never as parts. PdfKitCore in turn has no reference to this
package: it finds the assembly by name at run time (see *Integration Patterns*), so a Core consumer without the package
carries no data and no dependency.

PdfKitCjk has no runtime OTS items and no Shared Packages. Its **third-party data** (the Adobe CMap resources) is not
software that runs: it is data imported unmodified into `src/DemaConsulting.PdfKit.CJK/thirdparty/`, the way Core
carries the Adobe font metrics and glyph lists, and is owned by the CjkCMapData unit. Its provenance is recorded in
`thirdparty/README.md`:

- **59 predefined encoding CMaps**: `adobe-type-tools/cmap-resources`, release 20231115 (commit
  `f5cf3bca7fdfeaceb77aa82847e974f2306c20b4`), BSD-3-Clause, Adobe
- **5 CID to Unicode maps**: `adobe-type-tools/mapping-resources-pdf`, release 20230118 (commit
  `2dd5e53fb74a01718b9dfd448a0d1cce6fff2aa5`), BSD-3-Clause, Adobe

`thirdparty/SHA256SUMS` records the SHA-256 checksum of every imported file; the unit tests compare the served data with
the files and the checksums. The license files and the README are packed uncompressed into the NuGet package under
`licenses/thirdparty/`, and each CMap file carries the license text in its own header, so the notice is reproduced in
every binary distribution. The SBOM that SbomMark embeds in the package declares the two data sets as components of
the kind `data` with their BSD-3-Clause license (`sbom-decoration.yaml`), because the restore graph cannot show them.
Its other package references (analyzers, SourceLink, SBOM generation, and API
documentation) are private build-time assets.

## Risk Control Measures

N/A - PdfKitCjk is a data package with no safety-critical behavior requiring segregation for risk control (IEC 62304
§5.3.3). Its integrity measures are design measures: the data is Adobe's as published (recorded with SHA-256 checksums
and compared with the repository files by tests), names from documents are only ever used as keys into the embedded
data, and the data is parsed by PdfKitCore under the limits it applies to every CMap.

## Data Flow

1. **Request**: PdfKitCore asks the registered providers for a CMap by name (a predefined encoding CMap such as
   `UniJIS-UCS2-H`, a CMap that one of them uses, or `Adobe-{Ordering}-UCS2` for a CJK font without ToUnicode)
2. **Discovery** (first miss only): PdfKitCore loads this assembly and calls `PdfKitCjk.Register()`
3. **Lookup**: the provider checks the name against the embedded names and rejects anything else
4. **Decompression**: the embedded gzip copy is decompressed to the bytes of the original Adobe file
5. **Parsing and sharing**: PdfKitCore parses the file once and shares the result between documents and threads

## Design Constraints

- **Core stays dependency-free**: Core never references this package at compile time and works without it
- **Unmodified data**: The Adobe files are served byte for byte as published, with their license notices
- **Robustness**: Names come from untrusted documents and are only keys into the embedded data
- **Compliance**: All functionality must be traceable to requirements
- **Quality**: Zero warnings, full test coverage, complete documentation
- **Portability**: Compatible across supported .NET platforms

### Design Decisions

- **Separate package.** The 64 CMap files are 3.4 MB (1.3 MB compressed); most consumers never meet CJK documents with
  predefined CMaps, so Core carries none of it and this package is added where needed.
- **Raw Adobe files, parsed by Core.** The package stores the files as published and PdfKitCore reads them with the
  CMap parser it already has for embedded CMaps, with its limits. There is no second parser and no compiled format to
  keep in step with the sources, and the checksums and byte comparison prove the data is Adobe's. The cost is parsing a
  file (a few milliseconds for the largest) the first time a name is used in a process, after which it is shared.
- **Two Adobe repositories.** The encoding CMaps come from `cmap-resources`; the CID to Unicode maps (the ToUnicode
  resources of Adobe's PDF tools) are published separately in `mapping-resources-pdf`, because `cmap-resources` only
  maps in the other direction.
- **Automatic discovery.** Core loads this assembly by name on the first miss, and calls its `Register` method by
  reflection, so referencing the package is enough. Where assemblies can be trimmed away (trimmed or ahead-of-time
  compiled applications) nothing references the assembly statically, so `PdfKitCjk.Register()` is the supported
  explicit call.
- **Only the 59 CMaps PDF lists.** The UTF-8 and UTF-32 CMaps, JIS2004 variants, and other CMaps of the Adobe
  repositories are not predefined CMaps of PDF and are left out; fonts naming them are reported as not available.

### Limits

None of its own: the limits of the CMap parser in PdfKitCore apply to the data (at most 1,048,576 mappings per CMap),
and every file of the package is far below them (the unit tests parse each one without a defect).

### Platform Support

The package targets the following frameworks, covering the supported modern .NET runtimes:

| Target Framework | Runtime / Environment |
| --- | --- |
| `net10.0` | .NET 10 LTS |
| `net11.0` | .NET 11 |

The package is supported on Windows, Linux, and macOS. Portability is achieved by restricting the implementation to Base
Class Library APIs (embedded resources and `GZipStream`) and the public API of PdfKitCore.

### Integration Patterns

- **NuGet Packaging**: `DemaConsulting.PdfKit.CJK`, depending on `DemaConsulting.PdfKit.Core` of the same version; the
  data is embedded in the assembly, and the notices are packed under `licenses/thirdparty/`
- **Discovery**: referencing the package suffices; `PdfKitCjk.Register()` is the explicit, trimming-safe alternative
- **Thread Safety**: The provider is stateless and thread-safe
- **Requirements Traceability**: All features linked to passing tests
- **Review Management**: Systematic file review using ReviewMark patterns
