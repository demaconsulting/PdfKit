### PdfDocumentInfo

![Document Structure](DocumentView.svg)

#### Purpose

The `PdfDocumentInfo` unit presents the document information dictionary (ISO 32000-2 §14.3.3), named by the
trailer's `/Info` entry, as typed properties: the text entries decoded to .NET strings and the dates parsed. Setting
a property writes or removes its entry, so applications can describe the documents they create or edit. PDF 2.0
deprecates the dictionary in favor of XMP metadata, but most documents carry it. New in PdfKit.

Source file: `src/DemaConsulting.PdfKit.Core/Document/PdfDocumentInfo.cs`, and the enumeration of the `Trapped`
property in `src/DemaConsulting.PdfKit.Core/Document/PdfTrapped.cs`.

#### Data Model

A sealed class with an internal constructor. Its properties are read once, in the constructor, into private fields,
and updated by their setters: `Title`, `Author`, `Subject`, `Keywords`, `Creator`, and `Producer` (`string?`);
`CreationDate` and `ModificationDate` (`DateTimeOffset?`, from `/CreationDate` and `/ModDate`); `Trapped`
(`PdfTrapped?`, from the `/Trapped` name); and `Dictionary`, the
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

**Trapped property**: the constructor resolves `/Trapped` and reads the name `True`, `False`, or `Unknown`, and also,
for files from older writers, a boolean (`true` or `false`) or a text string with one of those words, in any case; any
other value reads as null (no failure). The setter calls `ensureOpen` first, rejects a value that is not a member of
`PdfTrapped` with `ArgumentOutOfRangeException`, then removes the entry for null or writes the member's name as a
`PdfName`, and sets the property to the value written (ISO 32000-2 §14.3.3). `PdfAMetadata` writes it to the XMP as
`pdf:Trapped` with the same word.

**FindText(key)**: resolves the entry and returns its decoded text, or null when it is absent or not a string; it is
the one way to get the text of a date as stored. It reads the dictionary on every call.

**GetCustomEntries()**: builds an `OrderedDictionary` snapshot of the entries whose key is not one of the nine
keys that have a property (including `Trapped`) and whose value resolves to a string, in dictionary order,
and returns it read-only.

**SetCustomEntry(key, value)**: refuses an empty key and a key that has a property (including `Trapped`, which is set
through its property) with `ArgumentException`, then writes or removes the entry exactly like a text property setter
(disposal check first, the change handler attaches the dictionary), so the properties never go out of step with the
dictionary. A custom entry has no counterpart in the XMP metadata: PDF/A-1 to PDF/A-3 do not require one (only the
standard entries must agree in PDF/A-1), the PDF/A output does not mirror it, and PDF/A-4 allows only `/ModDate` in the
dictionary; machine-read facts belong in XMP (`PdfDocument.SetXmpProperty`, the `PdfXmpProperties` unit). Custom entries
are written before signing like every property.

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
