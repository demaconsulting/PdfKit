# System Design

This document provides the system-level design for PdfKitCore, the `DemaConsulting.PdfKit.Core` library.

![PdfKitCore Structure](PdfKitCoreView.svg)

## Architecture

PdfKitCore is the foundational PdfKit library for reading, building, modifying, extracting content from, and
digitally signing PDF files. Today it reads PDF documents at the structure level; writing, content extraction, and
signing are planned. The system consists of five subsystems and one unit:

- **Document Subsystem**: Opens a document and presents its version, trailer, catalog, objects, revisions, pages, and
  document information; its internal object store loads, decrypts, and caches objects and repairs damaged files
- **Objects Subsystem**: The public PDF object model (null, boolean, numbers, strings, names, arrays, dictionaries,
  streams, references) through which all other parts exchange values
- **Parsing Subsystem**: Reads PDF syntax, cross-reference tables and streams, incremental updates, and object
  streams, records revisions, and rebuilds damaged cross-reference data by scanning
- **Filters Subsystem**: Decodes stream data through the standard non-image filters and predictors, stopping before
  image compression filters
- **Security Subsystem**: Authenticates passwords against the Standard security handler and decrypts strings and
  streams
- **PdfException Unit**: The exception types that report malformed input, wrong passwords, and unsupported features

The subsystems collaborate in layers. Applications call the `Document` subsystem. Its `ObjectStore` drives the
`Parsing` subsystem to locate and parse objects and the `Security` subsystem to decrypt them; streams are decoded by
the `Filters` subsystem when `PdfStream.Decode` is called. Every subsystem produces and consumes `Objects` types and
reports failures with `PdfException` types.

```mermaid
flowchart TD
    App[Application] --> Document
    Document --> Parsing
    Document --> Security
    Document --> Objects
    Parsing --> Filters
    Parsing --> Objects
    Security --> Objects
    Objects --> Filters
```

Namespaces: the consumer-facing types (`PdfDocument`, `PdfPage`, `PdfRectangle`, `PdfDocumentInfo`, `PdfDate`,
`PdfRevision`, and the exceptions) are in the root namespace `DemaConsulting.PdfKit`; the object model is in
`DemaConsulting.PdfKit.Objects`; the Parsing, Filters, and Security subsystems are internal, in
`DemaConsulting.PdfKit.Parsing`, `.Filters`, and `.Security`, so they can change without breaking consumers.

## External Interfaces

The system exposes the following public API to external consumers:

- **PdfDocument.Open**: Opens a document from a `Stream`, a file path, a `byte[]`, or `ReadOnlyMemory<byte>`, with an
  optional password
- **PdfDocument**: `HeaderVersion`, `Version`, `Trailer`, `Catalog`, `Info`, `Pages`, `PageCount`, `Revisions`,
  `IsEncrypted`, `IsRepaired`, `GetObject`, `Resolve`, `Resolve<T>`, and `Dispose`
- **PdfPage**: `Index`, `ObjectId`, `Dictionary`, `MediaBox`, `CropBox`, `Rotation`, `Resources`,
  `GetContentStreams()`, and `GetContentData()`
- **PdfDocumentInfo**, **PdfDate**, **PdfRectangle**, and **PdfRevision**: document information, date parsing,
  rectangles, and revisions
- **Object model**: `PdfObject` and its derived types, `PdfObjectId`, `IPdfObjectResolver`, `PdfStream.Decode`, and
  `PdfStreamDecodeResult`
- **Exceptions**: `PdfException`, `PdfFormatException`, `PdfPasswordException`, and `PdfUnsupportedFeatureException`

| Interface | Direction | Format | Constraints |
| --- | --- | --- | --- |
| `PdfDocument.Open(Stream, string?)` | Inbound | PDF bytes from the stream's position | Readable stream; left open |
| `PdfDocument.Open(string, string?)` | Inbound | PDF file on disk | Non-empty path; file closed on return |
| `PdfDocument.Open(byte[] / ReadOnlyMemory<byte>, string?)` | Inbound | PDF file bytes | Not copied; must not change |
| `PdfDocument` members | Outbound | Object model, pages, information, revisions | Not thread-safe; disposable |
| `PdfPage.GetContentData()` | Outbound | Decoded content bytes | Document not disposed |
| Exceptions | Outbound | `PdfException` hierarchy | Documented per member |

## Dependencies

PdfKitCore has no runtime OTS items and no Shared Packages: it is implemented exclusively against the .NET Base Class
Library (including `System.Security.Cryptography` for MD5, SHA-2, and AES), and its package references (analyzers,
SourceLink, and SBOM generation) are private build-time assets that do not flow to consumers. RC4 and the Flate
decoder are implemented in the library because the BCL either lacks them or does not report partial output of damaged
data. The OTS tools that build, test, and document the library never ship; they are the parts of the `Toolchain`
described in *OTS Integration Design* (`docs/design/ots.md`).

## Risk Control Measures

N/A - PdfKitCore is a general-purpose library with no safety-critical behavior requiring segregation for risk control
(IEC 62304 §5.3.3). Its security-relevant behavior is defensive reading of untrusted input: resource limits (nesting
depth 64, page tree depth 64, object load depth 32, a stack check at every level of every recursive walk, decoded
output 512 MiB per filter, joined page content 512 MiB, cached object streams 512 MiB, object stream decoding 4 GiB
per document, parsed values 16 Mi units per document, 8,388,608 entries per cross-reference section), visited sets for
every chain, a loading guard against self-referencing objects, and the rule that only documented exception types
escape. These are design measures within the library, not segregated items.

## Data Flow

**Opening path:**

1. **Input**: PDF file bytes from a stream, file, or memory, and an optional password
2. **Header**: the `%PDF-` header and version are found in the first 1024 bytes
3. **Cross-reference**: the sections are read from `startxref` back through `/Prev`; on failure, or when they lead to
   no catalog, the table is rebuilt by scanning the file
4. **Security**: an encryption dictionary named by the trailer is read and the password authenticated
5. **Output**: a `PdfDocument` with its versions, trailer, catalog, and revisions

**Object path:**

1. **Input**: an object identifier or a reference
2. **Lookup**: the cache, then the cross-reference table (free, missing, or stale entries give the null object)
3. **Parsing**: at the entry's offset (or where a scan finds it), or from the decoded object stream
4. **Decryption**: strings and streams of objects from the file body, with the object's key
5. **Output**: the cached object instance

**Page path:**

1. **Input**: the catalog's `/Pages` tree
2. **Walk**: kids in order, with inherited resources, media box, crop box, and rotation
3. **Output**: `PdfPage` instances; `GetContentData` loads, decodes, and joins the content streams on request

## Design Constraints

- **Robustness**: Untrusted input must never hang, exhaust memory or the stack, or raise undocumented exceptions
- **Tolerance**: Damage is recovered where the intent is clear; otherwise `PdfFormatException` is thrown
- **Compliance**: All functionality must be traceable to requirements
- **Quality**: Zero warnings, full test coverage, complete documentation
- **Portability**: Compatible across supported .NET platforms
- **Forward compatibility**: Object instances are stable and mutable, and revisions are recorded, so that the
  modification and signing steps can build on the reader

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
