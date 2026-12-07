### PdfDocumentInfo

![Document Structure](DocumentView.svg)

#### Purpose

The `PdfDocumentInfo` unit presents the document information dictionary (ISO 32000-2 §14.3.3), named by the
trailer's `/Info` entry, as typed properties: the text entries decoded to .NET strings and the dates parsed. PDF 2.0
deprecates the dictionary in favor of XMP metadata, but most documents carry it. New in PdfKit.

Source file: `src/DemaConsulting.PdfKit.Core/Document/PdfDocumentInfo.cs`.

#### Data Model

A sealed, immutable class with an internal constructor. Its properties are read once, in the constructor:
`Title`, `Author`, `Subject`, `Keywords`, `Creator`, and `Producer` (`string?`); `CreationDate` and
`ModificationDate` (`DateTimeOffset?`, from `/CreationDate` and `/ModDate`); and `Dictionary`, the dictionary itself
for custom entries.

#### Key Methods

**PdfDocumentInfo(dictionary, resolver)**: for each text entry, resolves the value and, when it is a `PdfString`,
decodes it with `PdfString.ToText` (UTF-16BE, UTF-8, or PDFDocEncoding); for each date, parses the decoded text with
`PdfDate.TryParse`.

#### Error Handling

An entry that is missing, not a string (after resolving references), or not a valid date reads as null; a dangling
reference resolves to the null object and so reads as null too. `ArgumentNullException` is thrown for null arguments,
and `PdfFormatException` propagates from the resolver when an indirect entry cannot be loaded. The instance is
thread-safe once created.

#### Dependencies

- **PdfDate** — date parsing.
- **PdfString**, **PdfDictionary**, **PdfName**, and **PdfObject** — the entries.

#### Callers

- **PdfDocument** — creates the instance on first access to `Info`.
