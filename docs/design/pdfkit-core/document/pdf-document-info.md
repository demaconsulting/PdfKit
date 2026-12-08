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
dictionary itself for custom entries. It also keeps the resolver, an optional `ensureOpen` action that throws
`ObjectDisposedException` once the document is disposed, and an optional attach action, which is cleared once it has
succeeded. Invariant: each property equals what its entry reads as after a property set; direct changes to
`Dictionary` do not refresh the properties.

#### Key Methods

**PdfDocumentInfo(dictionary, resolver, attach, ensureOpen)**: for each text entry, resolves the value and, when it
is a `PdfString`, decodes it with `PdfString.ToText` (UTF-16BE, UTF-8, or PDFDocEncoding); for each date, parses the
decoded text with `PdfDate.TryParse`. `attach` is null when the dictionary is already an object of the document, and
otherwise adds it to the document as a new object named by the trailer: a new dictionary for a document without
information, or a dictionary held directly in the trailer, whose entries are kept. When `attach` is given, the
constructor installs `OnFirstChange` as the dictionary's internal `Changing` handler, so the first real change,
whether made through a property or directly to `Dictionary` (for example a custom entry), adds the dictionary first.

**OnFirstChange()** (private, the change handler): calls `ensureOpen`, then the attach action, and only after it
succeeds clears the action and the dictionary's handler; a failure refuses the change, and the next change retries.
Because the handler runs only for real changes, reads and changes that change nothing (such as setting an absent
entry to null) never add the dictionary.

**Text property setters**: call `ensureOpen` first, so a disposed document refuses the set before any change, then
remove the entry for null, or write `PdfString.FromText(value)` (PDFDocEncoding literal when every character is
representable, otherwise UTF-16BE with a byte order mark) and set the property to the entry's decoded text. Adding
the dictionary to the document is left to the change handler.

**Date property setters**: format the date with `PdfDate.Format`, write it like text, and set the property to the
parsed entry, which drops fractions of a second. No entry is stamped automatically.

#### Error Handling

An entry that is missing, not a string (after resolving references), or not a valid date reads as null; a dangling
reference resolves to the null object and so reads as null too. `ArgumentNullException` is thrown for null arguments,
and `PdfFormatException` propagates from the resolver when an indirect entry cannot be loaded.
`ObjectDisposedException` is thrown by the setters through `ensureOpen` when the document has been disposed, also for
an instance obtained before the disposal whose dictionary already is an object of the document, and by the change
handler for a direct change to a dictionary that is not yet attached; in both cases the dictionary is unchanged. The
instance is not thread-safe, like the document.

#### Dependencies

- **PdfDate** — date parsing and formatting.
- **PdfString**, **PdfDictionary**, **PdfName**, and **PdfObject** — the entries; `PdfString.FromText` encodes text,
  and the dictionary's internal `Changing` handler reports the first real change.

#### Callers

- **PdfDocument** — creates the instance on first access to `Info`, always with its disposal check as `ensureOpen`,
  and with an attach action when the document has no information dictionary or holds it directly in the trailer.
