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

This document covers the detailed design of the five PdfKit systems and their constituent software items. PdfKitCore
reads, creates, edits, merges, and saves PDF documents, including incremental updates and merging pages with the outline
items, form fields, and tagged structure that belong to them (removing pages takes them away again), provides the 14
standard fonts and embedded TrueType and OpenType fonts (subset to the glyphs shown) for encoding and measuring text,
shows shaped glyph runs that callers produce with their own shaping engine, creates images from JPEG, PNG, and pixel
data, and builds page and form XObject content with checked operators and shared resources, parses existing content into
editable content operations that it writes back, decodes the fonts of existing documents, interprets content, reporting
the glyphs, paths, clips, images, shadings, and marked content it draws to an application-provided device, and extracts
the text of a page (positioned letters and plain text in content order) and the images it draws, reads and writes XMP
metadata, and reads the annotations of pages with their links, lists the fonts the pages use and whether each is
embedded, lists the JavaScript a document carries and where, reports whether a document is linearized and whether that
still holds, reads and writes the viewer preferences, page layout, and page mode of a document, and reads the logical
structure of tagged documents (the structure tree linked to the pages' content, in logical reading order, with a
usability verdict), and writes tagged PDF (the structure elements a caller describes, tagged page and form content,
artifacts, links, and the bookkeeping of a valid Tagged PDF, with PDF/UA identification and a checker; PdfKit lays
nothing out and infers no structure). PdfKitLayout, built on the public API of PdfKitCore, groups the letters of a page
into words, lines, and blocks, detects columns, figures, and running headers, footers, and page numbers, and orders
blocks and figures together for reading, laying out each page from the tagged structure where PdfKitCore reports it
usable and by geometry elsewhere. PdfKitSigning, built on the public API of PdfKitCore, signs documents by incremental
update (PAdES baseline and adbe.pkcs7.detached signatures, invisible or visible, certification and field locks,
sequential signers, local certificates or external asynchronous signers, and RFC 3161 signature and document timestamps)
and verifies the signatures and timestamps of a document (integrity, certificates, trust under a caller policy, covered
revision, and the changes made after each signature); long-term validation data is planned. PdfKitCjk, the optional CJK
data package built on the public API of PdfKitCore, carries Adobe's predefined CMaps of the Japanese, Chinese, and
Korean character collections so that text of CJK fonts without a ToUnicode map is extracted. PdfKit does not shape text
(no OpenType `GSUB`, contextual or mark `GPOS`, or bidirectional processing; only `GPOS` pair kerning is applied), does
not subset CFF outlines, does not decode image pixels or render pages, and does not include the data of the predefined
CJK character maps, which the optional PdfKitCjk package carries. PdfKitTool provides the PDF commands `info`, `text`,
`structure`, `merge`, `pages`, `metadata`, `decrypt`, `verify`, `check-ua`, and `check-pdfa`, its standard options,
built-in help, and self-validation; signing and image extraction with the tool are planned.

Test projects and test fixtures are outside the scope of this document: they are not software items and have no design
here.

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
      files, and the portfolio description, and the builder that embeds files
    - **PdfPageLabels (Unit)** — page labels of a document: ranges, the label of each page, and the page of a label, and
      the writing of the labels
    - **PdfOutline (Unit)** — outline (bookmarks) of a document: the tree of titled items with levels, destinations, and
      actions, read within bounds, and the builder that writes it
    - **PdfFontInventory (Unit)** — the fonts the pages of a document use: name, kind, embedding, subset, and standard
      14 state of each, and the pages that use it, read statically within bounds
    - **PdfJavaScriptInventory (Unit)** — the JavaScript a document carries: location, trigger, page, field, and source
      of each script, read statically within bounds and never run
    - **PdfLinearization (Unit)** — whether the file is linearized (fast web view): the recorded parameters and a
      validity verdict, read from the first object and the revisions
    - **PdfViewerPreferences (Unit)** — the viewer preferences, page layout, and page mode of a document: a live, typed,
      writable view of the catalog entries, tolerant of damage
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
    - **PdfAction (Unit)** — link actions and destinations resolved to pages, and the description of a destination to
      write
    - **PdfNamedDestinationBuilder (Unit)** — named destinations registered and written into the destinations name tree
    - **ReviewAnnotationWriter (Unit)** — review annotations (notes, free text, text markups) with replies, review
      states, popups, and generated appearance streams
    - **NameTreeReader (Unit)** — bounded, cycle-safe name tree lookup
    - **NumberTreeReader (Unit)** — bounded, cycle-safe read of a number tree's pairs
    - **TreeWriter (Unit)** — balanced number tree and name tree writing, and name tree editing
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
    - **PdfEncryptionInfo (Unit)** — public description of a document's encryption, permissions, and credential
    - **StandardKeyDerivation (Unit)** — key derivation and password algorithms
    - **StandardEncryptionWriter (Unit)** — the encryption dictionary and options of an encrypted save
    - **Rc4 (Unit)** — RC4 stream cipher
  - **Functions (Subsystem)** — PDF functions (sampled, exponential, stitching, and PostScript calculator), loaded and
    evaluated
    - **PdfFunction (Unit)** — public function model, its loader, and the sampled, exponential, and stitching functions
    - **PostScriptFunction (Unit)** — PostScript calculator function with its compiler and interpreter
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
    - **ImageContainerMap (Unit)** — the one mapping between image file containers and PDF image dictionaries shared by
      the lossless export and import, with the PNG and TIFF container writers
  - **Content (Subsystem)** — content streams of pages and form XObjects, their resources, transparency, and glyph
    runs, and the parsing and writing of content operations
    - **PdfContentBuilder (Unit)** — public checked, fluent builder of content-stream operators, with colors and text
      items
    - **PdfMatrix (Unit)** — public transformation matrix
    - **ContentWriter (Unit)** — deterministic content-stream syntax for operands and operators
    - **ResourceRegistry (Unit)** — unique resource names per page or form, per-document resource objects, and the
      content target of mask groups
    - **PdfExtGState (Unit)** — public opacity, blend mode, and soft mask parameter sets
    - **PdfSoftMaskDefinition (Unit)** — public alpha and luminosity soft masks drawn by a content callback, and the
      mask that clears them
    - **PdfShading (Unit)** — public axial and radial gradients with color stops and stop opacity
    - **PdfTilingPattern (Unit)** — public colored tiling patterns whose cell is drawn by a content callback
    - **PdfFormXObject (Unit)** — public form XObjects with optional transparency groups
    - **PdfGlyphRun (Unit)** — public shaped glyph runs with advances, offsets, and cluster text, and their layout
    - **PdfContentOperation (Unit)** — public content operation (operator and operands, or inline image) and the
      serializer of operation lists
    - **PdfContentParser (Unit)** — public tolerant parser of content into operations, with the issues it records, and
      an internal lean scan mode that reads only the operators of interest and their names (the device color scan)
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
  - **StructureLayout (Unit)** — the layout of a page from the tagged structure, with the table and list regions
  - **GeometricRegions (Unit)** — the opt-in detection of ruled and whitespace-aligned tables and of bullet and numbered
    lists on pages laid out by geometry, with a source and a confidence
  - **PdfLayoutAnalyzer (Unit)** — public facade: path selection, extraction, options, the result model, the opt-in
    annotation text items, and the text under regions and annotations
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
  - **Commands (Subsystem)** — PDF commands
    - **CommandDispatcher (Unit)** — dispatches the command named on the command line
    - **ArgumentReader (Unit)** — reads the arguments and options of a command
    - **PageRangeParser (Unit)** — parses and formats page-range lists
    - **PdfFile (Unit)** — opens, saves, and describes PDF files for the commands
    - **InfoCommand, TextCommand, StructureCommand (Units)** — the `info`, `text`, and `structure` commands
    - **MergeCommand, PagesCommand, MetadataCommand, DecryptCommand (Units)** — the `merge`, `pages`, `metadata`, and
      `decrypt` commands
    - **VerifyCommand, CheckUaCommand, CheckPdfACommand (Units)** — the `verify`, `check-ua`, and `check-pdfa` commands
  - **SelfTest (Subsystem)** — self-validation framework
    - **Validation (Unit)** — self-validation test runner

The following OTS items are also covered. HelpCards and TestResults are runtime OTS items that ship
with the `pdfkit` tool, and CryptographyPkcs ships with the Signing library and, through it, with the `pdfkit` tool; all
the others are OTS tools that build,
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

The following Shared Package is also covered. It is produced by another repository of the same program, is consumed by
the `pdfkit` tool as a dependency, and is described by its advertised features rather than its internal design:

- **FileScope** — safe, consistent file and path access (shared package, PdfKitTool)

Version applicability: This design applies to all versions of PdfKit.

The following topics are explicitly excluded from this design documentation:

- External library internals and third-party OTS components; only their integration and usage
  design is documented
- Build pipeline configuration and CI/CD processes
- Deployment, packaging, and distribution mechanisms
- Infrastructure and hosting environment details
- Test projects and test infrastructure

## Software Structure

The software structure is modeled in SysML2 under `docs/sysml2/` and rendered to the diagram below by SysML2Tools as
part of the build pipeline. AI agents should query the SysML2 model directly (see the `sysml2tools-query` skill) rather
than parsing this diagram or the prose below. The systems capture the shipped runtime composition only: their
subsystems, units, the runtime OTS libraries HelpCards, TestResults, and CryptographyPkcs
(`docs/sysml2/model/ots.sysml`), and the Shared Package FileScope (`docs/sysml2/model/shared.sysml`). The other OTS
items listed in Scope never ship, so they are the parts of the `Toolchain` in `docs/sysml2/model/tools.sysml`, drawn in
*OTS Integration Design*.

![Software Structure](SoftwareStructureView.svg)

PdfKitCore is structured as the `PdfException` unit plus the Document, Objects, Filters, Parsing, Security, Functions,
Writing, Fonts, Images, Content, Interpretation, Extraction, Structure, and StructureWriting subsystems. Applications
use the Document subsystem, the object model, the fonts, the images, the content builder and parser, the content
interpreter with their own devices, the text and image extractors, the PDF functions, and the structure reader and
writer; the Parsing, Filters, and Security subsystems are internal, and so is the Writing subsystem apart from its save
options and result types; they are reached through the Document subsystem (see *System Design*). The planned
capabilities will add further subsystems. PdfKitLayout is structured as ten units directly under the system: the public
`PdfLayoutAnalyzer` facade, `StructureLayout` for tagged pages, the opt-in `GeometricRegions` for the tables and lists
of untagged pages, and the geometric pipeline `LayoutGeometry`, `WordGrouper`, `LineGrouper`, `BlockSegmenter`,
`FigureDetector`, `ReadingOrderDetector`, and `HeaderFooterDetector`. It depends only on the public API of PdfKitCore;
its units name the PdfKitCore units they use as model dependencies, and PdfKitCore depends on nothing of PdfKitLayout.
PdfKitSigning is structured as twelve units directly under the system: the public `PdfDocumentSigner` and
`PdfSignatureVerifier` facades, the shared public types (`PdfSigningTypes`), the signer and timestamp contracts with
their implementations (`PdfCertificateSigner`, `PdfHttpTimestampClient`), the CMS units (`CmsSignatureBuilder`,
`CmsSignatureReader`), the PDF structure units (`SignatureByteRange`, `SignatureFieldReader`, `SignatureFieldBuilder`,
`SignatureAppearanceBuilder`), and `RevisionChangeAnalyzer`. It depends on the public API of PdfKitCore and on the
runtime OTS item CryptographyPkcs, a part of the system that its CMS and timestamp units depend on. PdfKitCjk is two
units directly under the system: `CjkCMapData` (the unmodified Adobe CMap files, embedded compressed) and
`CjkRegistration` (the public `PdfKitCjk` class and the provider); it depends only on the public provider contract and
registry of PdfKitCore, which in turn finds the package by name at run time and has no reference to it. PdfKitTool is
structured as the `Program` entry point plus the Cli, Commands, and SelfTest subsystems. The tool project references the
PdfKitCore, PdfKitLayout, PdfKitSigning, and PdfKitCjk projects so that the libraries ship inside the tool package, and
the model shows the dependency of PdfKitTool on the four systems; the runtime OTS item CryptographyPkcs reaches the tool
through PdfKitSigning and is modeled as a part of PdfKitTool too. Every file and path operation of the tool goes through
the Shared Package FileScope, also a part of PdfKitTool; the banned-API list that FileScope ships keeps the System.IO
file-system types out of the tool, with no exception and no suppression (the `--log` stream is opened with
`Scope.CreateOrReplace`; see *Shared Package Integration Design*). The Core, Layout, and Signing libraries do not use
FileScope, so they stay free of it.

The diagram below complements the structure view by showing the systems in their run-time context:
how an application calls the library, how a user or CI pipeline runs the `pdfkit` tool, and which
inputs, outputs, and dependencies they involve. The diagram shows only available capabilities.

![PdfKit architecture: an application calls the DemaConsulting.PdfKit.Layout library (words, lines, blocks, columns, figures, headers and footers, and reading order, using the tagged structure first), which is built on the DemaConsulting.PdfKit.Core library, or calls the Core library directly; the Core library reads PDF files (pages, document information, XMP metadata, annotations, objects, and streams, with repair and decryption), writes PDF files (creating documents, editing pages, merging, XMP metadata, saving, and incremental updates), builds page content (shapes, text, fonts, and images) and parses existing content into editable operations, interprets content (running it with decoded fonts and reporting what it draws to the application's own devices), extracts content (positioned letters, plain text, and images with their placement), reads tagged structure (the structure tree linked to the content, in logical reading order), writes tagged PDF (the structure tree, tagged content, artifacts, links, and PDF/UA identification), and is built on the .NET Base Class Library; an application also calls the DemaConsulting.PdfKit.Signing library (sign, certify, and timestamp documents; verify signatures and later changes; using System.Security.Cryptography.Pkcs), which is built on the Core library. A user or CI pipeline runs the pdfkit tool (Program, Cli, Commands, and SelfTest, using the HelpCards, TestResults, and FileScope libraries), whose commands (info, text, structure, merge, pages, metadata, decrypt, verify, check-ua, and check-pdfa) call the libraries to read and write PDF files and print text and reports, and which also outputs help, usage, and TRX or JUnit validation results](architecture.svg)

## Folder Layout

The source code folder structure mirrors the software structure organization, with file paths
and descriptions as follows:

```text
src/
├── DemaConsulting.PdfKit.Core/   — PdfKitCore library
│   ├── PdfException.cs           — PdfException unit (also PdfFormatException.cs, PdfPasswordException.cs,
│   │                               PdfUnsupportedFeatureException.cs, PdfFontLicenseException.cs, PdfErrorCodes.cs, IPdfIssue.cs,
│   │                               PdfReadResult.cs)
│   ├── Foundation/               — the foundation layer shared by every folder (PdfPoint.cs, PdfRectangle.cs,
│   │                               PdfDisplayRectangle.cs, PdfQuadrilateral.cs, PdfMatrix.cs, PdfColor.cs,
│   │                               PdfIssue.cs, PdfIssueKind.cs, PdfIssueSeverity.cs, IssueFactory.cs, IssueLog.cs,
│   │                               BudgetCounter.cs; the files belong to the unit that owns
│   │                               their purpose)
│   ├── Document/                 — Document subsystem (PdfDocument.cs, PdfDocument.Editing.cs,
│   │                               PdfDocument.Saving.cs, PdfDocument.Metadata.cs, PdfDocument.Destinations.cs,
│   │                               PdfDocument.Structure.cs, PdfDocument.Issues.cs, PdfOpenOptions.cs,
│   │                               PdfRevision.cs, ObjectStore.cs, ObjectStore.RootFallback.cs, ChangeTracker.cs,
│   │                               PageTree.cs, PdfPage.cs, PdfPage.Links.cs, PdfPageSize.cs,
│   │                               PageEditor.cs, PageContentTarget.cs, ObjectImporter.cs,
│   │                               PageFeatureEditor.cs, PageFeatureEditor.Forms.cs,
│   │                               PageFeatureEditor.Structure.cs, PageFeatureEditor.Removal.cs,
│   │                               PdfImportOptions.cs, PdfDocumentInfo.cs,
│   │                               PdfDate.cs, PdfAnnotation.cs, PdfLinkAnnotation.cs, PdfTextMarkupAnnotation.cs,
│   │                               PdfPopupAnnotation.cs, PdfTextAnnotation.cs, PdfFreeTextAnnotation.cs, PdfTextJustification.cs,
│   │                               PdfAnnotation.Review.cs, PdfAnnotationReviewState.cs,
│   │                               PdfAnnotationFlags.cs,
│   │                               PdfOptionalContent.cs, PdfOptionalContent.Reader.cs, PdfOptionalContentGroup.cs,
│   │                               PdfOptionalContentUsage.cs, PdfOptionalContentConfiguration.cs,
│   │                               PdfOptionalContentContext.cs, PdfOptionalContentOrderItem.cs,
│   │                               PdfOptionalContentAutoState.cs, PdfOptionalContentEvent.cs,
│   │                               PdfOptionalContentBaseState.cs, PdfDocument.OptionalContent.cs,
│   │                               PdfForm.cs, PdfForm.Reader.cs, PdfFormField.cs, PdfFormWidget.cs,
│   │                               PdfFormChoiceOption.cs, PdfFormFieldType.cs, PdfFormFieldFlags.cs,
│   │                               PdfDocument.Form.cs,
│   │                               PdfEmbeddedFiles.cs, PdfEmbeddedFiles.Reader.cs, PdfEmbeddedFile.cs,
│   │                               PdfEmbeddedFileSources.cs, PdfPortfolio.cs, PdfEmbeddedFileBuilder.cs,
│   │                               PdfEmbeddedFileOptions.cs, PdfAssociatedFileRelationship.cs,
│   │                               PdfDocument.EmbeddedFiles.cs,
│   │                               PdfPageLabels.cs, PdfPageLabels.Reader.cs, PdfPageLabels.Writer.cs,
│   │                               PdfPageLabelRange.cs,
│   │                               PdfPageLabelStyle.cs, PdfDocument.PageLabels.cs, PdfOutline.cs, PdfOutline.Reader.cs,
│   │                               PdfOutlineItem.cs, PdfOutlineItemStyles.cs, PdfOutlineBuilder.cs,
│   │                               PdfOutlineItemBuilder.cs, PdfDocument.Outline.cs, PdfXmpInfo.cs,
│   │                               PdfFontInventory.cs, PdfFontInventory.Reader.cs, PdfFontInventoryItem.cs,
│   │                               PdfFontInventoryOptions.cs,
│   │                               PdfJavaScriptInventory.cs, PdfJavaScriptInventory.Reader.cs, PdfJavaScript.cs,
│   │                               PdfJavaScriptLocation.cs, PdfJavaScriptInventoryOptions.cs,
│   │                               PdfLinearization.cs, PdfLinearization.Reader.cs, PdfDocument.Linearization.cs,
│   │                               PdfViewerPreferences.cs, PdfViewerPreferences.Entries.cs,
│   │                               PdfDocument.ViewerPreferences.cs, PdfPageLayout.cs, PdfPageMode.cs,
│   │                               PdfNonFullScreenPageMode.cs, PdfReadingDirection.cs, PdfPageBox.cs,
│   │                               PdfPrintScaling.cs, PdfDuplexMode.cs, PdfPageRange.cs,
│   │                               PdfXmpInfo.Reader.cs, PdfAIdentification.cs, XmpDate.cs,
│   │                               PdfDocument.XmpProperties.cs, XmpPropertyEditor.cs,
│   │                               PdfAConformance.cs, PdfIccProfiles.cs, SRgbProfileBuilder.cs, PdfAMetadata.cs,
│   │                               PdfDocument.PdfA.cs, PdfAChecker.cs, PdfAChecker.Parts.cs,
│   │                               PdfAChecker.EmbeddedFiles.cs, PdfAProfile.cs, PdfAObjectScan.cs, PdfAIssue.cs,
│   │                               PdfADeviceColors.cs, PdfAIssueKind.cs,
│   │                               PdfAction.cs, PdfDestination.cs, PdfDestinationKind.cs, PdfDestinationTarget.cs,
│   │                               PdfNamedDestinationBuilder.cs, NameTreeReader.cs, NumberTreeReader.cs,
│   │                               ReviewAnnotationWriter.cs, ReviewAppearance.cs, FreeTextAppearance.cs,
│   │                               PdfMarkupAnnotationOptions.cs, PdfTextAnnotationOptions.cs,
│   │                               PdfFreeTextAnnotationOptions.cs, PdfAnnotationReplyType.cs, PdfPage.Review.cs,
│   │                               TreeWriter.cs, TreeNodePool.cs, NameTreeEditor.cs)
│   ├── Objects/                  — Objects subsystem (PdfObject.cs and the scalar types, PdfName.cs, PdfNames.cs,
│   │                               PdfString.cs, PdfArray.cs, PdfDictionary.cs, PdfStream.cs, ...)
│   ├── Filters/                  — Filters subsystem (FilterPipeline.cs and one file per filter)
│   ├── Parsing/                  — Parsing subsystem (Lexer.cs, ObjectParser.cs, CrossReferenceReader.cs,
│   │                               ObjectStreamReader.cs, CrossReferenceRepair.cs, RepairReplacement.cs, and their
│   │                               data types)
│   ├── Security/                 — Security subsystem (StandardSecurityHandler.cs, StandardKeyDerivation.cs,
│   │                               StandardEncryptionWriter.cs, PdfEncryptionOptions.cs, Rc4.cs,
│   │                               PdfEncryptionInfo.cs, PdfEncryptionEnums.cs)
│   ├── Functions/                — Functions subsystem (PdfFunction.cs, FunctionLoader.cs, PdfSampledFunction.cs,
│   │                               PdfExponentialFunction.cs, PdfStitchingFunction.cs, PostScriptFunction.cs,
│   │                               PostScriptCompiler.cs, PostScriptInstruction.cs)
│   ├── Writing/                  — Writing subsystem (ObjectSerializer.cs, PdfOutput.cs, CrossReferenceWriter.cs,
│   │                               ObjectStreamWriter.cs, TrailerBuilder.cs, DocumentWriter.cs, FullSaveInput.cs,
│   │                               IncrementalWriter.cs, IncrementalSaveInput.cs, PdfSaveOptions.cs,
│   │                               PdfSaveResult.cs, PdfByteRange.cs)
│   ├── Fonts/                    — Fonts subsystem (PdfFont.cs, PdfFontMetrics.cs, PdfGlyph.cs, PdfFontResource.cs,
│   │   │                           PdfUnmappableCharacterHandling.cs, PdfStandardFont.cs, PdfStandardFontName.cs,
│   │   │                           AfmParser.cs, AfmFontMetrics.cs, StandardEncodings.cs, FontDataResources.cs,
│   │   │                           SfntReader.cs, SfntFace.cs, SfntKernTable.cs, SfntGposKerning.cs, CmapTable.cs,
│   │   │                           GlyfTable.cs,
│   │   │                           TrueTypeSubsetter.cs, SfntWriter.cs, CffSubsetter.cs, CffCharStringScanner.cs,
│   │   │                           CffWriter.cs, ToUnicodeCMapWriter.cs,
│   │   │                           PdfEmbeddedFont.cs, PdfFontOutlineFormat.cs, EmbeddedFontResource.cs,
│   │   │                           BaseEncodingTables.cs, PdfDocumentFont.cs and its .Simple, .Composite, .Type3,
│   │   │                           .Widths, and .Programs parts, PdfDocumentFontKind.cs, PdfFontDescriptor.cs,
│   │   │                           PdfFontProgram.cs, PdfFontProgramKind.cs, PdfCharacterCode.cs, CMapParser.cs,
│   │   │                           CMap.cs, CodespaceRange.cs, SimpleFontEncoding.cs, GlyphNames.cs,
│   │   │                           Type1FontReader.cs, CffFontReader.cs, CffStandardStrings.cs)
│   │   └── thirdparty/           — unmodified third-party font data: Adobe Core14 AFM files with Adobe's notice,
│   │                               and the Adobe glyph lists (embedded in the assembly; see its README)
│   ├── Images/                   — Images subsystem (PdfImage.cs, PdfPixelFormat.cs, PdfImageColorSpace.cs,
│   │                               JpegReader.cs, PngReader.cs, RawImageEncoder.cs, ImageContainerMap.cs,
│   │                               PngWriter.cs, TiffWriter.cs)
│   ├── Content/                  — Content subsystem (PdfContentBuilder.cs and its .Paths, .Text, .Glyphs,
│   │                               .XObjects, .Shading, and .Tagging parts, PdfMarkedContentScope.cs, PdfArtifactEnums.cs,
│   │                               IContentTarget.cs, PdfGraphicsEnums.cs,
│   │                               PdfTextItem.cs, PdfContentPlacement.cs, ContentWriter.cs,
│   │                               ResourceRegistry.cs, DocumentResourceCache.cs, StreamContentTarget.cs,
│   │                               PdfExtGState.cs, PdfBlendMode.cs, PdfSoftMaskDefinition.cs, PdfSoftMaskOptions.cs,
│   │                               PdfShading.cs, PdfGradientStop.cs, PdfShadingKind.cs, PdfShadingOptions.cs,
│   │                               PdfTilingPattern.cs, PdfTilingPatternOptions.cs,
│   │                               PdfFormXObject.cs, PdfTransparencyGroup.cs, PdfGlyphRun.cs,
│   │                               GlyphRunSegment.cs, PdfContentOperation.cs, PdfContentParser.cs and its
│   │                               .InlineImages and .Scan parts, PdfContentIssue.cs, PdfContentIssueKind.cs)
│   ├── Interpretation/           — Interpretation subsystem (PdfContentInterpreter.cs and its .GraphicsState, .Paths,
│   │                               .Text, .XObjects, .MarkedContent, and .OptionalContent parts, PdfInterpreterOptions.cs,
│   │                               PdfInterpreterCache.cs, PdfInterpreterBudget.cs, PdfRunStatistics.cs,
│   │                               OperatorTable.cs, ResourceLookup.cs, PdfContentDevice.cs, the event files
│   │                               PdfGlyphEvent.cs,
│   │                               PdfPathEvent.cs, PdfClipEvent.cs, PdfClipKind.cs, PdfImageEvent.cs,
│   │                               PdfShadingEvent.cs, PdfMarkedContentEvent.cs, PdfOperationEvent.cs,
│   │                               PdfStateEvent.cs, PdfStateEventCause.cs,
│   │                               PdfContentScopeEvent.cs, PdfContentScope.cs, PdfContentScopeKind.cs,
│   │                               PdfContentLocation.cs, PdfMarkedContent.cs, PdfGraphicsState.cs,
│   │                               PdfColorState.cs, PdfDashPattern.cs, PdfSoftMask.cs, PdfSoftMaskSubtype.cs,
│   │                               PdfPath.cs, PdfPathSegment.cs,
│   │                               PdfPathSegmentKind.cs, PathBuilder.cs, TextPositioner.cs)
│   ├── Extraction/               — Extraction subsystem (PdfTextExtractor.cs, PdfLetter.cs, PdfPageText.cs,
│   │                               PdfTextStatistics.cs, PdfTextExtractionOptions.cs, ExtractionIssueMapper.cs,
│   │                               ExtractionVisibility.cs, ColorConversions.cs,
│   │                               PdfHiddenReasons.cs, PdfHiddenTextHandling.cs, PdfOverlapRule.cs,
│   │                               PdfRegionGeometry.cs, PdfImageExtractor.cs,
│   │                               PdfPageImage.cs, PdfPageImageSource.cs, PdfImageExtractionOptions.cs,
│   │                               PdfPageImage.Export.cs, PdfExportedImage.cs, ImageFileExporter.cs)
│   ├── Structure/                — Structure subsystem (PdfStructureTree.cs, StructureTreeReader.cs,
│   │                               ContentOwnerKey.cs, PdfMarkInfo.cs, PdfStructureReadOptions.cs,
│   │                               StructureIssueKind.cs, StructureIssueMapper.cs, PdfStructureNode.cs,
│   │                               PdfStructureElement.cs, PdfMarkedContentReference.cs, PdfObjectReference.cs,
│   │                               PdfStructureAttribute.cs, StructureAttributeReader.cs, StructureRoleMap.cs,
│   │                               PdfStructureNamespace.cs, PdfStructureContent.cs, PdfStructureContentOptions.cs,
│   │                               PdfArtifact.cs, PdfStructureCoverage.cs, PdfLogicalStructure.cs,
│   │                               PdfLogicalElement.cs, PdfLogicalContent.cs, PdfLogicalContentKind.cs,
│   │                               PdfLogicalPage.cs, PdfLogicalReadingOptions.cs)
│   └── StructureWriting/         — StructureWriting subsystem (PdfStructureBuilder.cs,
│                                   PdfStructureBuilder.Import.cs,
│                                   PdfStandardStructureType.cs, PdfStructureWritingEnums.cs,
│                                   PdfStructureElementBuilder.cs, StructureBookkeeper.cs, PdfUaChecker.cs,
│                                   PdfUaIssue.cs, PdfUaIssueKind.cs, PdfUaMetadata.cs)
├── DemaConsulting.PdfKit.Layout/ — PdfKitLayout library (one folder; units by file)
│   ├── LayoutGeometry.cs         — LayoutGeometry unit (also LayoutGlyph.cs, TextFrame.cs, SpatialGrid.cs,
│   │                               PdfFontStatistics.cs)
│   ├── WordGrouper.cs            — WordGrouper unit (also PdfLayoutWord.cs, PdfBaselineShift.cs, PdfWordOptions.cs,
│   │                               WordTextRules.cs, WordTextPart.cs)
│   ├── LineGrouper.cs            — LineGrouper unit (also LineGrouper.Scripts.cs, PdfLayoutLine.cs, PdfLineOptions.cs)
│   ├── BlockSegmenter.cs         — BlockSegmenter unit (also BlockSegmenter.Columns.cs, LayoutContentKey.cs,
│   │                               PdfLayoutItem.cs, PdfLayoutItemKind.cs, PdfLayoutBlock.cs, PdfLayoutColumn.cs,
│   │                               PdfBlockOptions.cs, PdfBlockTextOptions.cs, HyphenatedBreak.cs, WordEvidence.cs,
│   │                               LayoutTextContext.cs)
│   ├── FigureDetector.cs         — FigureDetector unit (also FigureExclusion.cs, PdfLayoutFigure.cs,
│   │                               PdfFigureOptions.cs)
│   ├── ReadingOrderDetector.cs   — ReadingOrderDetector unit (also IntervalRelation.cs, IntervalRelations.cs,
│   │                               PdfReadingOrderOptions.cs)
│   ├── HeaderFooterDetector.cs   — HeaderFooterDetector unit (also HeaderFooterPage.cs, HeaderFooterResult.cs,
│   │                               PdfLayoutDecoration.cs, PdfLayoutDecorationKind.cs, PdfHeaderFooterOptions.cs)
│   ├── StructureLayout.cs        — StructureLayout unit (also StructureRegions.cs, PdfLayoutRegion.cs,
│   │                               PdfLayoutRegionKind.cs, PdfLayoutTable.cs, PdfLayoutTableRow.cs,
│   │                               PdfLayoutTableCell.cs, PdfLayoutList.cs, PdfLayoutListItem.cs, StructurePage.cs,
│   │                               LayoutSettings.cs)
│   ├── GeometricRegions.cs       — GeometricRegions unit (also RulingCollector.cs, RuledTableDetector.cs,
│   │                               WhitespaceTableDetector.cs, ListDetector.cs, RegionAssembly.cs, RegionPlans.cs,
│   │                               PdfGeometricRegionOptions.cs, PdfLayoutRegionDetection.cs)
│   └── PdfLayoutAnalyzer.cs      — PdfLayoutAnalyzer unit (also AnnotationLayout.cs, PdfLayoutAnnotationText.cs,
│                                   PdfLayoutAnnotationExtensions.cs, PdfLayoutOptions.cs, PdfLayoutMode.cs,
│                                   PdfLayoutSource.cs, PdfLayoutDocument.cs, PdfLayoutPage.cs, PdfLayoutPage.Text.cs)
├── DemaConsulting.PdfKit.Signing/ — PdfKitSigning library (one folder; units by file)
│   ├── PdfSigningException.cs    — PdfSigningTypes unit (also PdfCertificationLevel.cs, PdfFieldLock.cs,
│   │                               PdfFieldLockAction.cs)
│   ├── PdfCertificateSigner.cs   — PdfCertificateSigner unit (also IPdfSigner.cs, PdfSignatureAlgorithm.cs,
│   │                               PdfDigestAlgorithm.cs)
│   ├── CmsSignatureBuilder.cs    — CmsSignatureBuilder unit (also CmsObjectIdentifiers.cs)
│   ├── CmsSignatureReader.cs     — CmsSignatureReader unit
│   ├── PdfHttpTimestampClient.cs — PdfHttpTimestampClient unit (also IPdfTimestampClient.cs, TimestampToken.cs)
│   ├── SignatureByteRange.cs     — SignatureByteRange unit
│   ├── SignatureFieldReader.cs   — SignatureFieldReader unit
│   ├── SignatureFieldBuilder.cs  — SignatureFieldBuilder unit
│   ├── SignatureAppearanceBuilder.cs — SignatureAppearanceBuilder unit (also PdfSignatureAppearance.cs,
│   │                               PdfSignatureAppearanceContext.cs)
│   ├── RevisionChangeAnalyzer.cs — RevisionChangeAnalyzer unit (also PdfRevisionChanges.cs, PdfModificationLevel.cs)
│   ├── PdfSignatureVerifier.cs   — PdfSignatureVerifier unit (also PdfVerificationOptions.cs,
│   │                               PdfSignatureVerification.cs, PdfSignatureInfo.cs, PdfSignatureKind.cs,
│   │                               PdfTimestampInfo.cs, PdfChainValidation.cs, PdfSignatureIssue.cs)
│   └── PdfDocumentSigner.cs      — PdfDocumentSigner unit (also PdfSignatureOptions.cs,
│                                   PdfDocumentTimestampOptions.cs, PdfSubFilter.cs, PdfSigningResult.cs)
└── DemaConsulting.PdfKit.Tool/   — PdfKitTool dotnet tool (command pdfkit)
    ├── Program.cs                — entry point and execution orchestrator
    ├── Cli/                      — command-line interface subsystem (Context.cs, HelpCommand.cs)
    ├── Commands/                 — PDF commands subsystem (CommandDispatcher.cs, ArgumentReader.cs,
    │                               PageRangeParser.cs, PdfFile.cs, and one {Command}Command.cs per command)
    ├── Help/                     — built-in help cards (Markdown with front matter), embedded in the assembly
    └── SelfTest/                 — self-validation subsystem (Validation.cs)
```

Namespaces do not follow every folder. The consumer-facing types of the `Document/` folder, the save options and result
types of the `Writing/` folder, the font types of the `Fonts/` folder, the image types of the `Images/` folder, the
content types of the `Content/` folder, the interpretation types of the `Interpretation/` folder, the extraction types
of the `Extraction/` folder and `PdfFunction` of the `Functions/` folder (all of which are public), the public structure
types of the `Structure/` and `StructureWriting/` folders, and the exceptions are in the root namespace
`DemaConsulting.PdfKit`, and the object model is in `DemaConsulting.PdfKit.Objects`. The Parsing, Filters, and Security
subsystems and the other Writing, Fonts, Images, Content, Interpretation, Structure, and StructureWriting units are
`internal`, in `DemaConsulting.PdfKit.Parsing`, `.Filters`, `.Security`, `.Writing`, `.Fonts`, `.Images`, `.Content`,
`.Interpretation`, `.Structure`, and `.StructureWriting`, so they can change without breaking consumers. The shared
types of the `Foundation/` folder (public values such as `PdfPoint` and `PdfRectangle`, and internal helpers such as
`IssueFactory`) are in the root namespace, and the predefined names of `Objects/PdfNames.cs` are internal. As the
planned capabilities are added, the library gains further subsystem folders.

The source folders of PdfKitCore form layers, and a folder depends only on its own layer or a lower one: layer 0 is the
foundation (the files at the root of the project, `Foundation/`, `Objects/`, and `Filters/`), layer 1 is `Parsing/`,
`Security/`, `Functions/`, `Images/`, `Writing/`, and `Fonts/`, layer 2 is `Content/`, `Document/`,
`StructureWriting/`, and `Interpretation/`, and layer 3 is `Extraction/` and `Structure/`. Five upward dependencies are
accepted (`Document` to `Extraction` and to `Structure`, `Foundation` to `Interpretation`, `Interpretation` to
`Extraction`, and `StructureWriting` to `Structure`), and two cycles inside a layer (the root files, `Filters/`,
`Foundation/`, and `Objects/`; and `Content/`, `Document/`, `Interpretation/`, and `StructureWriting/`). A test of the
sources enforces the rule; see the PdfKitCore design.

Each public namespace has a `NamespaceDoc.cs` (an `internal static class NamespaceDoc` that carries only an XML
documentation comment: summary, remarks with a "How do I...?" task index, and compiling examples).
`DemaConsulting.PdfKit` has its file at the root of the project folder and `DemaConsulting.PdfKit.Objects` in
`Objects/`; they are not units, and have no behavior. The `DemaConsulting.ApiMark.MSBuild` build package turns the XML
documentation of each library into a Markdown API reference (`api/api.md` in the project folder, regenerated on every
build and not committed) and packs it into the NuGet package, so consumers and coding agents can read it from the NuGet
cache. The generator deletes the pages of members that were renamed or removed since an earlier build, so the package
never documents an API that no longer exists.

The public API of each library (Core, Layout, Signing, and CJK) is tracked by the
`Microsoft.CodeAnalysis.PublicApiAnalyzers` build package, a private build-time analyzer like the other analyzers. Each
library folder holds one `PublicAPI.Shipped.txt` (the released surface) and one `PublicAPI.Unshipped.txt` (changes since
the last release), which cover both target frameworks. The analyzer's undeclared-member and stale-entry rules are build
errors, so a public change that is not recorded in `PublicAPI.Unshipped.txt` does not compile, and the diff of that
file is the review of the change. The rules for the API itself are in the repository-local standard
`.github/standards/api-design.md`. The analyzer produces no compliance artifact of its own, because it is a build
check and not an OTS item with requirements.

PdfKitLayout is one folder in the namespace `DemaConsulting.PdfKit.Layout`. Its facade, options, and result model are
public; the algorithm units (`LayoutGeometry`, `WordGrouper`, `LineGrouper`, `BlockSegmenter`, `FigureDetector`,
`ReadingOrderDetector`, `HeaderFooterDetector`, `StructureLayout`, and `GeometricRegions`) are `internal`, so the
tunable algorithms can change without breaking consumers, and the test project reaches them through
`InternalsVisibleTo`. All its public types are in the one namespace, which a system test checks.

PdfKitSigning is one folder in the namespace `DemaConsulting.PdfKit.Signing`. Its facades, signer and timestamp
contracts and implementations, options, and result models are public; the CMS, byte range, field, appearance builder,
and change analysis units are `internal`, and the test project reaches them through `InternalsVisibleTo`. All its public
types are in the one namespace, which a system test checks.

## Document Conventions

Throughout this document:

- Class names, method names, property names, and file names appear in `monospace` font.
- The word **shall** denotes a design constraint that the implementation must satisfy.
- Section headings within each unit chapter follow a consistent structure: overview, data model,
  methods/algorithms, and interactions with other units.
- Text tables are used in preference to diagrams, which may not render in all PDF viewers.

## Companion Artifact Structure

Each local software item has corresponding artifacts in parallel directory trees:

- Requirements: `docs/reqstream/{system}/.../{item}.yaml` (kebab-case, `pdfkit-core`, `pdfkit-layout`,
  `pdfkit-signing`, `pdfkit-cjk`, or `pdfkit-tool`)
- Design docs: `docs/design/{system}/.../{item}.md` (kebab-case)
- Verification design: `docs/verification/{system}/.../{item}.md` (kebab-case)
- Source code: `src/DemaConsulting.PdfKit.{Core|Layout|Signing|CJK|Tool}/.../{Item}.cs` (PascalCase for C#)
- Tests: `test/DemaConsulting.PdfKit.{Core|Layout|Signing|CJK|Tool}.Tests/.../{Item}Tests.cs` (PascalCase for C#)
- SysML2 model: `docs/sysml2/model/{system}/.../{item}.sysml` (kebab-case)

OTS items have integration and usage documentation parallel to the system folders:

- Requirements: `docs/reqstream/ots/{ots-name}.yaml`
- Design: `docs/design/ots/{ots-name}.md`
- Verification: `docs/verification/ots/{ots-name}.md`
- Integration tests (runtime OTS items only): `test/OtsSoftwareTests/{OtsName}Tests.cs`
- OTS tools use the same paths under an `ots/tools/` subfolder

Shared Packages (packages of other repositories of the same program, referenced by their advertised features) have
integration and usage documentation in a `shared` folder parallel to the system and OTS folders:

- Requirements: `docs/reqstream/shared/{package-name}.yaml`
- Design: `docs/design/shared/{package-name}.md`
- Verification: `docs/verification/shared/{package-name}.md`
- SysML2 model: `docs/sysml2/model/shared.sysml`
- Verification is by the tests of the consuming system, which exercise the advertised features end to end

Review-sets: defined in `.reviewmark.yaml`

## References

- PdfKit User Guide — the compiled User Guide document for this repository.
- PdfKit Repository (<https://github.com/demaconsulting/PdfKit>) — the PdfKit source repository
  hosted on GitHub.
- ISO 32000-2:2020 — Document management — Portable document format — Part 2: PDF 2.0.
- Adobe Technical Note 5004 — Adobe Font Metrics File Format Specification.
- Adobe Glyph List and ITC Zapf Dingbats Glyph List (<https://github.com/adobe-type-tools/agl-aglfn>), with the
  Adobe Glyph List Specification that maps glyph names to Unicode.
- Adobe Technical Note 5014 — Adobe CMap and CIDFont Files Specification.
- ISO/IEC 14496-22 — Information technology — Coding of audio-visual objects — Part 22: Open Font Format (the
  OpenType specification, including the `cmap`, `glyf`, `kern`, `OS/2`, and `post` tables and font collections).
- Adobe Technical Note 5176 — The Compact Font Format Specification.
- Adobe Type 1 Font Format — the specification of Type 1 font programs, their cleartext font dictionary, and the PFB
  segment layout.
- Adobe Technical Note 5411 — ToUnicode Mapping File Tutorial.
- ISO/IEC 15948:2004 — Information technology — Computer graphics and image processing — Portable Network Graphics
  (PNG): Functional specification.
- ITU-T Recommendation T.81 — Information technology — Digital compression and coding of continuous-tone still images
  (JPEG).
- RFC 1950 — ZLIB Compressed Data Format Specification version 3.3.
- Klampfl, S., Granitzer, M., Jack, K., and Kern, R. (2014) — Unsupervised document structure analysis of digital
  scientific articles. International Journal on Digital Libraries 14(3–4), 83–99. The basis of the geometric layout
  analysis (words, lines, blocks, reading order, and headers and footers).
- Aiello, M., Monz, C., Todoran, L., and Worring, M. (2002) — Document understanding for a broad class of documents.
  International Journal on Document Analysis and Recognition 5(1), 1–16. The column-wise reading-order rule.
- Allen, J. F. (1983) — Maintaining knowledge about temporal intervals. Communications of the ACM 26(11), 832–843. The
  thirteen interval relations of the reading order.
- Breuel, T. M. (2003) — High performance document layout analysis. Proceedings of the Symposium on Document Image
  Understanding Technology. The separator constraint of the reading order.
- Déjean, H. and Meunier, J.-L. (2006) — A system for converting PDF documents into structured XML format. Document
  Analysis Systems VII, Lecture Notes in Computer Science 3872, 129–140. Header and footer detection by repetition.
- O'Gorman, L. (1993) — The document spectrum for page layout analysis. IEEE Transactions on Pattern Analysis and
  Machine Intelligence 15(11), 1162–1173. The Docstrum method, considered and not chosen for block segmentation.
- ETSI EN 319 142-1 — Electronic Signatures and Infrastructures (ESI); PAdES digital signatures; Part 1: Building blocks
  and PAdES baseline signatures.
- RFC 5652 — Cryptographic Message Syntax (CMS).
- RFC 5035 — Enhanced Security Services (ESS) Update: Adding CertID Algorithm Agility (signing-certificate-v2).
- RFC 3161 — Internet X.509 Public Key Infrastructure Time-Stamp Protocol (TSP).
- RFC 4055 and RFC 8017 — RSASSA-PKCS1-v1_5 and RSASSA-PSS signatures and their algorithm identifiers.
- RFC 5758 — Internet X.509 Public Key Infrastructure: Additional Algorithms and Identifiers for DSA and ECDSA.
- 21 CFR Part 11 — Electronic Records; Electronic Signatures (US Food and Drug Administration), in particular §11.50
  Signature manifestations.
