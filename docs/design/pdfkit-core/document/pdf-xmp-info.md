### PdfXmpInfo

![Document Structure](DocumentView.svg)

#### Purpose

The `PdfXmpInfo` unit gives a typed view of a document's XMP metadata: the Dublin Core, XMP Basic, and PDF schema
properties that PDF files carry, and the PDF/A and PDF/UA identification (ISO 16684-1 for XMP, ISO 19005 for PDF/A, and
ISO 14289 for PDF/UA). Archiving, accessibility, and cataloging tools ask which conformance a file claims, what its
title and authors are, and when it was made. The XML text and document members of `PdfDocument` leave that to every
caller, who must parse RDF written in several equivalent forms and survive damaged packets. The unit exists so that
every consumer shares one reading of the two RDF forms, one date parser, and one tolerance rule: reading never throws
and what could not be read is reported. The catalog language (`PdfDocument.Language`) belongs to the `PdfDocument` unit.
New in PdfKit after `0.1.0-beta.1`, and additive: nothing in the beta API changes.

Source files (`src/DemaConsulting.PdfKit.Core/Document/`): `PdfXmpInfo.cs` (the type, its properties, and the bounds),
`PdfXmpInfo.Reader.cs` (the reader of a parsed packet), `PdfAIdentification.cs` (the PDF/A record), and `XmpDate.cs`
(the date parser). `PdfDocument.Metadata.cs` (the `GetXmpInfo` method, which decodes and parses the stream with the
existing helpers) belongs to the `PdfDocument` unit. The issue kind `MetadataDefect`, its factory in
`ExtractionIssueMapper`, and the shared `ExtractionIssueLog` belong to the Extraction subsystem, which owns the issue
model.

#### Data Model

- **PdfXmpInfo** (public sealed partial class, private constructor, created by `Read` and `CreateUnreadable`): the
  properties `Title`, `Description`, `Rights`, `Creators`, `Subjects`, `Languages`, `Date`, `CreatorTool`, `CreateDate`,
  `ModifyDate`, `Producer`, `Keywords`, `PdfA`, `PdfUaPart`, and `PdfUaRevision`, with `IsWellFormed`, `IsTruncated`,
  and `Issues`. The properties have private setters that only the reader uses before the object is returned, so the
  object is immutable and thread-safe apart from the log.
- **PdfAIdentification** (public sealed record): `Part`, `Conformance`, `Revision`, and `Amendment`, with a `ToString`
  that gives the short name such as `PDF/A-2b`.
- **XmpDate** (internal static class): `TryParse` of the XMP date forms.
- Bounds (internal constants): 1,000 `rdf:Description` elements, 1,000 `rdf:li` items per property, 65,536 characters
  per value, and 100 defect issues (in `ExtractionIssueLog`). The decoded size of the stream is already limited by the
  stream decoder.

#### Key Methods

**GetXmpInfo** (in `PdfDocument.Metadata.cs`): returns null when the catalog's `/Metadata` entry is not a stream.
Otherwise it decodes the stream, decodes the text with the encoding rules of `GetXmpMetadata`, and parses it with the
same safe XML reader (document type definitions refused, no resolver); a `PdfException` (catalog, filters, or data) or
an `XmlException` becomes `PdfXmpInfo.CreateUnreadable`, an information with no properties, `IsWellFormed` false, and
one `MetadataDefect`. Each call reads afresh.

**Read(document)** (internal): collects every `rdf:Description` below every `rdf:RDF` element (the `x:xmpmeta` wrapper
is not required; more than 1,000 is a `LimitReached` issue named `XmpDescriptions`; none is a `MetadataDefect`), then
reads each property from the descriptions in order.

**ReadItems**: for a namespace and local name, each description contributes an attribute of that name as one value
without a language, and each child element of that name either its `rdf:li` items (the children of its first `rdf:Alt`,
`rdf:Seq`, or `rdf:Bag`, with the `xml:lang` of each, at most 1,000, the rest a `MetadataDefect`) or, when it has no
container and no child elements, its text. Each value is cut at 65,536 characters (reported). The first occurrence wins;
a property that occurs more than once is one `MetadataDefect`. Items that are empty or white space are dropped.

**Typed accessors**: a language alternative takes the item whose language is `x-default` (ignoring case) or else the
first; a text property its first item; a list property all its items in order; an integer property its first item parsed
with `int.TryParse` in invariant culture after trimming (a failure is a `MetadataDefect` and the property is null); a
date property its first item parsed by `XmpDate.TryParse` (a failure likewise). `PdfA` is built from `pdfaid:part` (a
value below 1 is a `MetadataDefect` and the property is null), `pdfaid:conformance` and `pdfaid:amd` trimmed (empty is
null), and `pdfaid:rev`. `PdfUaPart` and `PdfUaRevision` read `pdfuaid:part` and `pdfuaid:rev`.

**XmpDate.TryParse**: reads the digits of the year, optional month and day, optional `T` with hour and minute, optional
seconds, optional fraction (kept to 100-nanosecond ticks), and optional `Z` or `±hh:mm`, then builds the value with
`DateTimeOffset`; an absent field is the earliest value and an absent offset is UTC, as for `PdfDate`. Any other text,
or a field out of range (month 13, day 30 of February, second 60, an offset beyond 14 hours), is refused without an
exception, because the range errors of the constructor are caught.

#### Error Handling

Malformed data never throws: an undecodable stream, text that is not XML, and a document type definition give an
information that is not well-formed with one `MetadataDefect` (`GetXmpInfo`), and every other defect (a value that is
not an integer or date, a PDF/A part that is not positive, a repeated property, a cut value, too many items, a packet
without a description) is a `MetadataDefect` with the property read as absent. The description limit is reported as
`LimitReached` with the `LimitName` `XmpDescriptions` and `IsTruncated` set. `ObjectDisposedException` propagates from
`GetXmpInfo` once the document is disposed. Each distinct message is recorded once; at most 100 defects are kept,
followed by one that says later ones are not recorded, while limit issues are always kept. Messages that quote a value
cut it at 80 characters and replace control characters, because the value is untrusted.

**Security.** The XML is parsed with document type definitions prohibited and no resolver, so entities cannot expand and
no external resource is fetched. The traversal does not recurse over the packet, and every collection is bounded.

**Approximations (the contract).** Only the properties named above are read, and only from the two RDF forms (attributes
of a description and child elements); structured values, `rdf:parseType` resources, qualifiers, and language
alternatives other than the default or first item are not interpreted; the packet's `xpacket` wrapper and padding are
ignored; PDF/A and PDF/UA values are claims of the metadata and are not validated against the document; a `dc:date`
sequence gives only its first date.

#### Dependencies

- **PdfDocument** — decodes the metadata stream and parses it with its `DecodeXmpText` and `ParseXml` helpers.
- **PdfEmbeddedFiles** — the shared `Truncate` and `Shorten` text helpers.
- **System.Xml.Linq** (consumed, part of .NET) — `XDocument`, `XElement`, and `XNamespace`.
- **PdfException** — the damage it tolerates.
- **PdfExtractionIssue**, `PdfExtractionIssueKind`, `ExtractionIssueMapper`, and `ExtractionIssueLog` (Extraction
  subsystem, which owns the issue type, a deliberate exception to the usual direction of dependencies, as for `PdfForm`
  and `PdfEmbeddedFiles`).

#### Callers

- **PdfDocument** — `GetXmpInfo` creates it.
- Applications — read the typed metadata and the PDF/A and PDF/UA claims.
