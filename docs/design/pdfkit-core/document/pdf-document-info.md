### PdfDocumentInfo

![Document Structure](DocumentView.svg)

#### Purpose

The `PdfDocumentInfo` unit presents the document information dictionary (ISO 32000-2 §14.3.3), named by the
trailer's `/Info` entry, as typed properties: the text entries decoded to .NET strings and the dates parsed. Setting
a property writes or removes its entry, so applications can describe the documents they create or edit. PDF 2.0
deprecates the dictionary in favor of XMP metadata, but most documents carry it. New in PdfKit.

Source file: `src/DemaConsulting.PdfKit.Core/Document/PdfDocumentInfo.cs`.

#### Data Model

A sealed class with an internal constructor. Its properties are read once, in the constructor, into private fields,
and updated by their setters: `Title`, `Author`, `Subject`, `Keywords`, `Creator`, and `Producer` (`string?`);
`CreationDate` and `ModificationDate` (`DateTimeOffset?`, from `/CreationDate` and `/ModDate`); and `Dictionary`, the
dictionary itself for custom entries. It also keeps the resolver and an optional attach action, which is cleared once
called. Invariant: each property equals what its entry reads as.

#### Key Methods

**PdfDocumentInfo(dictionary, resolver, attach)**: for each text entry, resolves the value and, when it is a
`PdfString`, decodes it with `PdfString.ToText` (UTF-16BE, UTF-8, or PDFDocEncoding); for each date, parses the
decoded text with `PdfDate.TryParse`. `attach` is null when the dictionary is already an object of the document, and
otherwise adds it to the document as a new object named by the trailer: a new dictionary for a document without
information, or a dictionary held directly in the trailer, whose entries are kept.

**Text property setters**: call the attach action once if present, then remove the entry for null, or write
`PdfString.FromText(value)` (PDFDocEncoding literal when every character is representable, otherwise UTF-16BE with a
byte order mark) and set the property to the entry's decoded text.

**Date property setters**: format the date with `PdfDate.Format`, write it like text, and set the property to the
parsed entry, which drops fractions of a second. No entry is stamped automatically.

#### Error Handling

An entry that is missing, not a string (after resolving references), or not a valid date reads as null; a dangling
reference resolves to the null object and so reads as null too. `ArgumentNullException` is thrown for null arguments,
and `PdfFormatException` propagates from the resolver when an indirect entry cannot be loaded.
`ObjectDisposedException` propagates from the attach action when the document has been disposed. The instance is not
thread-safe, like the document.

#### Dependencies

- **PdfDate** — date parsing and formatting.
- **PdfString**, **PdfDictionary**, **PdfName**, and **PdfObject** — the entries; `PdfString.FromText` encodes text.

#### Callers

- **PdfDocument** — creates the instance on first access to `Info`, with an attach action when the document has no
  information dictionary or holds it directly in the trailer.
