### PdfName

![Objects Structure](ObjectsView.svg)

#### Purpose

The `PdfName` unit represents PDF name objects (`/Type`), the atomic symbols that key every dictionary. Its single
responsibility is to give names byte-exact value semantics so that a name read from a file and a name written in
code compare equal whenever their bytes match.

Source files: `src/DemaConsulting.PdfKit.Core/Objects/PdfName.cs` and `PdfNames.cs` (the internal table of predefined
names).

#### Data Model

**_bytes**: `byte[]` — the name bytes without the leading slash and with `#xx` escapes decoded. Owned exclusively by
the instance (copied on creation), so it never changes.

**_hashCode**: `int` — the hash of `_bytes`, computed once because names are hashed on every dictionary lookup.

**Value**: `string` — the text presentation: UTF-8 decoding when the bytes are valid UTF-8, otherwise Latin-1 (each
byte becomes the character with the same code). Computed once from the bytes, so names built from text and from
bytes always present the same value.

**Bytes**: `ReadOnlyMemory<byte>` — a read-only view of `_bytes`.

**Predefined names** (`PdfNames`, an internal static class): read-only properties for the structural keys the library
reads and writes, for example
`Type`, `Pages`, `Kids`, `Length`, `Filter`, `DecodeParms`, `Root`, `Encrypt`, `XRefStm`, the document information
keys, the encodable filter names (`FlateDecode`, `ASCIIHexDecode`, `ASCII85Decode`), and the page and annotation keys
that page editing and import handle (`Annots`, `A`, `B`, `D`, `Dest`, `P`, `StructParent`, `StructParents`). They are
not part of the public API. `PdfNames.Find(text)` returns the predefined name with that text from a frozen
dictionary built from the same properties, or null.

Instances are immutable and thread-safe.

#### Key Methods

**PdfName(string value)**: encodes `value` as UTF-8 (the PDF 2.0 recommendation).

- *Preconditions*: `value` is not null; an empty name is allowed, as PDF allows it.
- *Postconditions*: `Bytes` holds the UTF-8 bytes.

**FromBytes(`ReadOnlySpan<byte>` bytes)**: creates a name from raw bytes, as a parser reads them, copying the bytes.

**Of(string value)**: creates the name of `value` like the constructor, and returns the shared instance when the text
is one of the predefined names (`PdfNames.Find`); any other text gives a new name and nothing is cached, so hostile
text cannot grow a cache. The result always equals `new PdfName(value)`. A null value throws `ArgumentNullException`.

**Equals(PdfName?)**, `==`, and `!=`: compare the byte sequences; the stored hash codes are compared first as a fast
rejection. `GetHashCode` returns the stored hash, so equal names hash alike.

**ToString()**: returns `/` followed by `Value`.

#### Error Handling

The text constructor throws `ArgumentNullException` for a null value. Decoding for `Value` never throws: invalid
UTF-8 falls back to Latin-1.

#### Dependencies

- **PdfObject** — base class.
- **.NET BCL** — `Encoding.UTF8`, `Encoding.Latin1`, `Utf8.IsValid`, and `HashCode`.

#### Callers

- **PdfDictionary** uses names as keys.
- **Consumers** create names for any key with `PdfName.Of` or the constructor.
