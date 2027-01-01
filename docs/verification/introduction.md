# Introduction

This document provides the verification design for PdfKit, the DEMA Consulting .NET library for
reading, writing, and signing PDF files, and its companion `pdfkit` command-line tool.

## Purpose

The purpose of this document is to serve as the verification design entry point and document how
requirements will be tested across all software items in the PdfKit systems. This documentation
enables formal review by mapping every requirement to named test scenarios, supports compliance
auditing by providing clear traceability from requirements through verification design to tests,
and ensures test completeness can be assessed without reading implementation code.

This document is intended for:

- Software developers implementing and maintaining tests
- Code reviewers validating test completeness against requirements
- Compliance auditors tracing requirements through verification design to tests
- Quality assurance teams validating test coverage and scenario adequacy

## Scope

This document covers the verification design for the five PdfKit systems and their constituent software items.
PdfKitCore reads, creates, edits, merges, and saves PDF documents, provides the 14 standard fonts and embedded TrueType
and OpenType fonts (subset to the glyphs shown) for encoding and measuring text, shows shaped glyph runs, creates images
from JPEG, PNG, and pixel data, builds page and form XObject content, parses and edits existing content, decodes the
fonts of existing documents, interprets content for application devices, extracts the text and images of pages, reads
and writes XMP metadata, reads annotations and links, and reads and writes the logical structure of tagged documents,
and these capabilities are verified here. PdfKitLayout groups the letters of a page into words, lines, and blocks,
detects columns, figures, and running headers, footers, and page numbers, and orders blocks and figures for reading,
from the tagged structure where it is usable and by geometry elsewhere, and is verified here too. PdfKitSigning signs
documents by incremental update (PAdES baseline and adbe.pkcs7.detached, visible or invisible, certification, field
locks, sequential signers, local or external signers, and signature and document timestamps) and verifies signatures and
timestamps, and is verified here as well. PdfKitCjk, the optional CJK data package, is verified here for the decoding of
the predefined CMaps it serves (text of CJK fonts without a ToUnicode map is extracted), the registration of its
provider with the PdfKitCore registry, and the behavior of PdfKitCore when the package or a map is unavailable. The
planned capabilities (long-term validation data) and the planned PDF commands of PdfKitTool are not yet verified.

Test projects and test fixtures are outside the scope of this document: they are the means of verification,
not software items, and have no verification design here.

- **PdfKitCore (System)** — the `DemaConsulting.PdfKit.Core` library package
  - **PdfException (Unit)** — exception types for malformed input, wrong passwords, and unsupported
    features
  - **Document (Subsystem)** — opening or creating a document, presenting and editing its pages, information, and
    objects, and saving it
    - **PdfDocument (Unit)** — public entry point: open, create, versions, catalog, objects, revisions, pages, import,
      saving, XMP metadata, and the page and named destination lookups
    - **ObjectStore (Unit)** — internal engine: cross-reference loading, decryption, caching, repair
    - **ChangeTracker (Unit)** — added and replaced objects, number allocation, and detection of edited objects
    - **PageTree (Unit)** — page tree walk with inherited attributes and ancestry
    - **PdfPage (Unit)** — one page: settable geometry, resources, content, content operations, and content building;
      standard page sizes; page-space quadrilaterals; the display transformation and display-space rectangles
    - **PageEditor (Unit)** — page insertion, removal, and moves with count maintenance
    - **ObjectImporter (Unit)** — deep copy of pages and their objects from another document
    - **PageFeatureEditor (Unit)** — outline items, form fields, structure, and information that go with imported and
      removed pages
    - **PdfImportOptions (Unit)** — public choices of which features an import carries
    - **PdfDocumentInfo (Unit)** — document information dictionary as typed, settable properties
    - **PdfDate (Unit)** — PDF date string parsing and formatting
    - **PdfAnnotation (Unit)** — typed, read-only annotations of a page: links, text markup, popups, and others
    - **PdfOptionalContent (Unit)** — optional content (layers) of a document: groups, configurations, and the
      evaluation of whether content in a layer is visible
    - **PdfForm (Unit)** — interactive form (AcroForm) of a document: fields, values, button states, and widgets
    - **PdfEmbeddedFiles (Unit)** — files embedded in a document: attachments, file attachment annotations, associated
      files, and the portfolio description
    - **PdfPageLabels (Unit)** — page labels of a document: ranges, the label of each page, and the page of a label
    - **PdfOutline (Unit)** — outline (bookmarks) of a document: the tree of titled items with levels, destinations, and
      actions, read within bounds
    - **PdfFontInventory (Unit)** — the fonts the pages of a document use: name, kind, embedding, subset, and standard
      14 state of each, and the pages that use it
    - **PdfJavaScriptInventory (Unit)** — the JavaScript a document carries: location, trigger, page, field, and source
      of each script
    - **PdfLinearization (Unit)** — whether the file is linearized (fast web view): the recorded parameters and whether
      the linearization still holds
    - **PdfViewerPreferences (Unit)** — the viewer preferences, page layout, and page mode of a document, read and
      written, tolerant of damage
    - **PdfXmpInfo (Unit)** — typed XMP metadata of a document: Dublin Core, PDF/A and PDF/UA identification, tolerant
      of damage
    - **PdfXmpProperties (Unit)** — custom XMP properties in a caller-named namespace: read, set, and remove as text,
      with their PDF/A extension schema declaration
    - **PdfAOutput (Unit)** — PDF/A-3 output: identification, synchronized metadata, sRGB output intent with a profile
      generated in code, and associated files
    - **PdfAChecker (Unit)** — checker of common problems against the claimed or a named PDF/A level (PDF/A-1 to
      PDF/A-4)
    - **PdfAProfile (Unit)** — per-level data of the PDF/A rules and the mapping of a claimed identification to a
      profile
    - **PdfAction (Unit)** — link actions and destinations resolved to pages
    - **NameTreeReader (Unit)** — bounded, cycle-safe name tree lookup
    - **NumberTreeReader (Unit)** — bounded, cycle-safe read of a number tree's pairs
    - **TreeWriter (Unit)** — balanced number tree and name tree writing
  - **Objects (Subsystem)** — the public PDF object model
    - **PdfObject (Unit)** — object hierarchy root, scalars, identifiers, references, and resolver
    - **PdfName (Unit)** — name objects with byte-exact value semantics
    - **PdfString (Unit)** — string objects and text string decoding and encoding
    - **PdfArray (Unit)** — array objects
    - **PdfDictionary (Unit)** — dictionary objects with typed, reference-following lookups
    - **PdfStream (Unit)** — stream objects, creation from decoded data, and on-demand decoding
  - **Filters (Subsystem)** — stream decode filters, and the encoders used for writing
    - **FilterPipeline (Unit)** — applies the filters of a stream in order
    - **FlateFilter (Unit)** — tolerant `FlateDecode` decoding and encoding
    - **Predictor (Unit)** — PNG and TIFF predictors
    - **LzwFilter (Unit)** — `LZWDecode`
    - **AsciiHexFilter (Unit)** — `ASCIIHexDecode` decoding and encoding
    - **Ascii85Filter (Unit)** — `ASCII85Decode` decoding and encoding
    - **RunLengthFilter (Unit)** — `RunLengthDecode`
    - **BrotliFilter (Unit)** — `BrotliDecode` (decode only)
    - **DecodeOutput (Unit)** — bounded, pooled, chunked output buffer of the expanding decoders
  - **Parsing (Subsystem)** — PDF syntax and file structure
    - **Lexer (Unit)** — tokenizer
    - **ObjectParser (Unit)** — direct and indirect object parser
    - **CrossReferenceReader (Unit)** — cross-reference tables, streams, hybrid files, and updates
    - **ObjectStreamReader (Unit)** — objects stored in object streams
    - **CrossReferenceRepair (Unit)** — rebuilds damaged cross-reference data by scanning
  - **Security (Subsystem)** — decryption and encryption of documents
    - **StandardSecurityHandler (Unit)** — password authentication and decryption
    - **StandardKeyDerivation (Unit)** — key derivation and password algorithms
    - **StandardEncryptionWriter (Unit)** — the encryption dictionary and options of an encrypted save
    - **Rc4 (Unit)** — RC4 stream cipher
  - **Writing (Subsystem)** — serializing objects and writing PDF files
    - **ObjectSerializer (Unit)** — PDF syntax for every object type, and the positioned, hashed output
    - **CrossReferenceWriter (Unit)** — classic tables, cross-reference streams, and the end of a revision
    - **ObjectStreamWriter (Unit)** — packing objects into object streams
    - **TrailerBuilder (Unit)** — trailers and file identifiers
    - **DocumentWriter (Unit)** — full save: reachable objects renumbered into a complete new file
    - **IncrementalWriter (Unit)** — incremental update appended to the original file
    - **PdfSaveOptions (Unit)** — public save options
    - **PdfSaveResult (Unit)** — public report of what a save wrote
  - **Fonts (Subsystem)** — the standard 14 fonts, embedded TrueType and OpenType fonts, text encoding, text
    measurement, the font programs and font dictionaries documents embed, and the decoding of the fonts of existing
    documents
    - **PdfFont (Unit)** — public font abstraction: encoding, measurement, line height, and per-document resources
    - **PdfStandardFont (Unit)** — the 14 standard fonts with Adobe metrics, kerning, and font dictionaries
    - **AfmParser (Unit)** — Adobe Font Metrics file reader
    - **StandardEncodings (Unit)** — WinAnsiEncoding, StandardEncoding, MacRomanEncoding, MacExpertEncoding, the
      Symbol and ZapfDingbats encodings, and the embedded font data
    - **SfntReader (Unit)** — TrueType and OpenType font and collection reader: tables, metrics, names, and kerning,
      and the lenient table directory of embedded programs
    - **CmapTable (Unit)** — character map of a font face: Unicode lookup, exact subtables, and reverse lookup
    - **TrueTypeSubsetter (Unit)** — glyph data validation, TrueType subsets, whole-face font programs, and the sfnt
      writer
    - **CffSubsetter (Unit)** — CID-keyed CFF subsets with stable glyph IDs, the subroutine reachability walk, and the
      CFF structure writer
    - **ToUnicodeCMapWriter (Unit)** — ToUnicode CMaps that map glyph codes back to text
    - **PdfEmbeddedFont (Unit)** — public embedded TrueType or OpenType font: loading, embedding permissions, glyph ID
      codes, and the composite font completed with a subset when a document is saved
    - **PdfDocumentFont (Unit)** — public decoded font of an existing document: codes, Unicode text, CIDs, glyph IDs,
      widths, descriptor, Type 3 entries, and font program
    - **CMapParser (Unit)** — tolerant reader of embedded encoding and ToUnicode CMaps, and the Identity CMaps
    - **SimpleFontEncoding (Unit)** — simple-font encodings with differences, and glyph names to Unicode text
    - **Type1FontReader (Unit)** — font name, font matrix, and built-in encoding from a Type 1 program's cleartext
    - **CffFontReader (Unit)** — charset, built-in encoding, CID-keyed glyph mapping, and font matrix of a CFF program
  - **Images (Subsystem)** — images from JPEG, PNG, and pixel data, with their masks and image XObjects
    - **PdfImage (Unit)** — public image: factories, properties, and the image XObject added to a document
    - **JpegReader (Unit)** — JPEG frame header and Adobe marker reader for unchanged embedding
    - **PngReader (Unit)** — PNG chunk reader that passes gray, RGB, and palette image data through undecoded
    - **RawImageEncoder (Unit)** — pixel and alpha buffer checks, alpha separation, and sample compression
    - **ImageContainerMap (Unit)** — the mapping between image file containers and PDF image dictionaries, with the PNG
      and TIFF writers
  - **Content (Subsystem)** — content streams of pages and form XObjects, their resources, transparency, and glyph
    runs, and the parsing and writing of content operations
    - **PdfContentBuilder (Unit)** — public checked, fluent builder of content-stream operators, with colors and text
      items
    - **PdfMatrix (Unit)** — public transformation matrix
    - **ContentWriter (Unit)** — deterministic content-stream syntax for operands and operators
    - **ResourceRegistry (Unit)** — unique resource names per page or form, and per-document resource objects
    - **PdfExtGState (Unit)** — public opacity, blend mode, and soft mask parameter sets
    - **PdfSoftMaskDefinition (Unit)** — public alpha and luminosity soft masks drawn by a content callback, and the
      mask that clears them
    - **PdfShading (Unit)** — public axial and radial gradients with color stops and stop opacity
    - **PdfTilingPattern (Unit)** — public colored tiling patterns whose cell is drawn by a content callback
    - **PdfFormXObject (Unit)** — public form XObjects with optional transparency groups
    - **PdfGlyphRun (Unit)** — public shaped glyph runs with advances, offsets, and cluster text, and their layout
    - **PdfContentOperation (Unit)** — public content operation (operator and operands, or inline image) and the
      serializer of operation lists
    - **PdfContentParser (Unit)** — public tolerant parser of content into operations, with the issues it records
  - **Interpretation (Subsystem)** — execution of content operations with a device-independent graphics state, and
    the events it reports to devices
    - **PdfContentInterpreter (Unit)** — public interpreter of pages, form XObjects, and operation lists, with its
      options and operator table
    - **PdfContentDevice (Unit)** — public device base class, the event values, and the scope, location, and
      marked-content types they carry
    - **PdfGraphicsState (Unit)** — public immutable graphics state, with its color state and dash pattern
    - **PdfPath (Unit)** — public paths in page space and their segments, with the internal path builder
    - **TextPositioner (Unit)** — text matrices and the text arithmetic of ISO 32000-2 §9.4
  - **Extraction (Subsystem)** — text and image extraction devices run by the interpreter
    - **PdfTextExtractor (Unit)** — public text extraction device, its letters, page text result, and options
    - **PdfImageExtractor (Unit)** — public image listing device, its page images, and options
    - **ImageFileExporter (Unit)** — lossless export of an extracted image to a JPEG, JPEG 2000, PNG, or TIFF file
  - **Structure (Subsystem)** — reading the logical structure of tagged documents
    - **PdfStructureTree (Unit)** — public entry point: mark information, bounded tree walk, lookups, usability, and
      issues
    - **PdfStructureElement (Unit)** — public structure elements, marked-content references, and object references
    - **PdfStructureAttribute (Unit)** — public attribute objects, attribute classes, and standard attributes
    - **StructureRoleMap (Unit)** — role map and PDF 2.0 namespace resolution to standard types
    - **PdfStructureContent (Unit)** — public linking of the tree to one page's content, artifacts, and coverage
    - **PdfLogicalStructure (Unit)** — public logical reading order with element content, text, and usability
  - **StructureWriting (Subsystem)** — writing the logical structure of tagged documents
    - **PdfStructureBuilder (Unit)** — public structure builder of a document: elements, classes, save-time bookkeeping,
      appending to an existing tree, the untagged content guard, and PDF/UA identification
    - **PdfStructureElementBuilder (Unit)** — public element under construction: properties, attributes, classes, and
      annotations
    - **StructureBookkeeper (Unit)** — marked-content identifiers, parent tree keys, and the parent tree
    - **PdfUaChecker (Unit)** — PDF/UA identification metadata and the checker of common accessibility problems
- **PdfKitLayout (System)** — the `DemaConsulting.PdfKit.Layout` library package
  - **LayoutGeometry (Unit)** — glyph projection into text-direction frames, font styles, artifact sequences, robust
    statistics, the bounded neighbor grid, font statistics, and option checks
  - **WordGrouper (Unit)** — words from glyphs, with their public model and options
  - **LineGrouper (Unit)** — lines from words, with their public model and options
  - **BlockSegmenter (Unit)** — blocks, columns, block text, and the common item model
  - **FigureDetector (Unit)** — figures among the drawn images, with their public model and options
  - **ReadingOrderDetector (Unit)** — the reading order of blocks and figures, with its options
  - **HeaderFooterDetector (Unit)** — repeating headers, footers, page numbers, and artifacts as decorations
  - **StructureLayout (Unit)** — the layout of a page from the tagged structure
  - **PdfLayoutAnalyzer (Unit)** — public facade: path selection, extraction, options, and the result model
- **PdfKitSigning (System)** — the `DemaConsulting.PdfKit.Signing` library package
  - **PdfSigningTypes (Unit)** — the shared signing exception, certification levels, and field lock
  - **PdfCertificateSigner (Unit)** — the signer contract and the local-certificate signer, with the algorithms
  - **CmsSignatureBuilder (Unit)** — the detached CMS SignedData around an asynchronous signature value
  - **CmsSignatureReader (Unit)** — decoding and checking the CMS of a signature
  - **PdfHttpTimestampClient (Unit)** — the timestamp client contract, the RFC 3161 HTTP client, and token checks
  - **SignatureByteRange (Unit)** — byte range placeholders, patching, digests, and checks
  - **SignatureFieldReader (Unit)** — the bounded field walk, certification, and field locks
  - **SignatureFieldBuilder (Unit)** — signature fields and widgets, the form, and permission transforms
  - **SignatureAppearanceBuilder (Unit)** — the appearance of signature widgets, with its public options
  - **RevisionChangeAnalyzer (Unit)** — what later revisions changed, and its classification
  - **PdfSignatureVerifier (Unit)** — public verification facade, options, and result model
  - **PdfDocumentSigner (Unit)** — public signing facade, options, and result
- **PdfKitCjk (System)** — the `DemaConsulting.PdfKit.CJK` package, the optional CJK CMap data of PdfKitCore
  - **CjkCMapData (Unit)** — the unmodified Adobe CMap files, embedded compressed and served by name
  - **CjkRegistration (Unit)** — `PdfKitCjk`, the registration of the provider with the PdfKitCore registry
- **PdfKitTool (System)** — the `DemaConsulting.PdfKit.Tool` dotnet tool package (command `pdfkit`)
  - **Program (Unit)** — entry point and execution orchestrator
  - **Cli (Subsystem)** — command-line interface
    - **Context (Unit)** — command-line argument parser and I/O owner
    - **HelpCommand (Unit)** — built-in help command
  - **SelfTest (Subsystem)** — self-validation framework
    - **Validation (Unit)** — self-validation test runner

The following OTS items are also covered. HelpCards and TestResults are runtime OTS items that ship
with the `pdfkit` tool, and CryptographyPkcs ships with the Signing library; all the others are OTS tools that build,
test, and document the libraries and the tool but never ship (PdfKitCore and PdfKitLayout have no runtime OTS items):

- **BuildMark** — build-notes documentation tool
- **CanvasNet** — README banner drawing and image comparison tool
- **CryptographyPkcs** — CMS and RFC 3161 timestamp library (runtime, PdfKitSigning)
- **FileAssert** — document assertion tool
- **HelpCards** — built-in help library (runtime, PdfKitTool)
- **LintMark** — Markdown lint and auto-fix tool
- **PrintMark** — Markdown-to-PDF document compilation tool
- **ReqStream** — requirements traceability tool
- **ReviewMark** — file review planning and reporting tool
- **SarifMark** — SARIF report conversion tool
- **SbomMark** — package SBOM generation and checking tool
- **SonarMark** — SonarCloud quality report tool
- **SonarScanner** — SonarCloud analysis submission tool
- **SysML2Tools** — architecture model lint and diagram rendering tool
- **TestResults** — test-results serialization library (runtime, PdfKitTool)
- **TextLint** — spell-checking tool
- **veraPDF** — PDF/A and PDF/UA validator for the sample documents
- **VersionMark** — tool-version documentation tool
- **xUnit** — unit-testing framework
- **YamlLint** — YAML lint and auto-fix tool

The following Shared Package is also covered. It is produced by another repository of the same program and consumed
by the `pdfkit` tool as a dependency, so it is verified through the tests of the tool that exercise its advertised
features, not by tests of its own:

- **FileScope** — safe, consistent file and path access (shared package, PdfKitTool) covers the same software items as
  the design documentation.

Version applicability: This verification design applies to all versions of PdfKit.

The following topics are explicitly excluded from this verification documentation:

- Build pipeline and CI/CD process testing
- Infrastructure and hosting environment testing

## Companion Artifact Structure

Each software item covered by this document has corresponding artifacts in parallel directory
trees. In-house items have artifacts in these parallel locations:

- Requirements: `docs/reqstream/{system}/.../{item}.yaml` (kebab-case, `pdfkit-core`, `pdfkit-layout`,
  `pdfkit-signing`, `pdfkit-cjk`, or `pdfkit-tool`)
- Design docs: `docs/design/{system}/.../{item}.md` (kebab-case)
- Verification design: `docs/verification/{system}/.../{item}.md` (kebab-case)
- Source code: `src/DemaConsulting.PdfKit.{Core|Layout|Signing|CJK|Tool}/.../{Item}.cs` (PascalCase for C#)
- Tests: `test/DemaConsulting.PdfKit.{Core|Layout|Signing|CJK|Tool}.Tests/.../{Item}Tests.cs` (PascalCase for C#)

Runtime OTS items have parallel artifacts in:

- Requirements: `docs/reqstream/ots/{ots-name}.yaml` (kebab-case)
- Verification: `docs/verification/ots/{ots-name}.md` (kebab-case)
- Integration tests: `test/OtsSoftwareTests/{OtsName}Tests.cs` (PascalCase for C#)
- SysML2 model: `docs/sysml2/model/ots.sysml`

OTS tools have parallel artifacts in:

- Requirements: `docs/reqstream/ots/tools/{tool-name}.yaml` (kebab-case)
- Verification: `docs/verification/ots/tools/{tool-name}.md` (kebab-case)
- SysML2 model: `docs/sysml2/model/tools.sysml` (one `part` of the `Toolchain` per tool)

Shared Packages have parallel artifacts in:

- Requirements: `docs/reqstream/shared/{package-name}.yaml` (kebab-case)
- Verification: `docs/verification/shared/{package-name}.md` (kebab-case)
- Tests: the tests of the consuming system (`test/DemaConsulting.PdfKit.Tool.Tests/`), which exercise the advertised
  features end to end; there is no test project per Shared Package
- SysML2 model: `docs/sysml2/model/shared.sysml`

Review-sets: defined in `.reviewmark.yaml`

## References

- PdfKit User Guide — the compiled User Guide document for this repository.
- PdfKit Repository (<https://github.com/demaconsulting/PdfKit>) — the PdfKit source repository
  hosted on GitHub.
