### PdfString

![Objects Structure](ObjectsView.svg)

#### Purpose

The `PdfString` unit represents PDF string objects and decodes them as PDF text strings. Its single responsibility is
to keep the exact bytes of a string, which may be binary data, and to turn them into text on request by the rules of
ISO 32000-2 §7.9.2.2.

Source files: `PdfString.cs`, `PdfStringFormat.cs`, and `PdfDocEncoding.cs` (internal) in
`src/DemaConsulting.PdfKit.Core/Objects/`.

#### Data Model

**Bytes**: `ReadOnlyMemory<byte>` — the decoded value of the string: escapes of a literal string and the digits of a
hexadecimal string are already resolved, and in an encrypted document the bytes are already decrypted. The memory is
not copied; the caller must not modify it afterwards.

**Format**: `PdfStringFormat` — `Literal` (`(text)`) or `Hexadecimal` (`<48656C6C6F>`); records the syntax for a
writer. Invariant: a defined enumeration value.

**PdfDocEncoding** (internal static class): two lookup tables — the eight spacing diacritics of codes `0x18`–`0x1F`,
and the 33 characters of codes `0x80`–`0xA0` — plus the undefined codes `0x7F`, `0x9F`, and `0xAD`.

Instances are immutable and thread-safe, provided the caller does not modify the memory passed to the constructor.

#### Key Methods

**PdfString(ReadOnlyMemory<byte> bytes, PdfStringFormat format = Literal)**: stores the bytes and the form.

**ToText()**: decodes the bytes as a text string.

- *Algorithm*:
  1. Bytes that start with `FE FF` are UTF-16BE: the bytes after the mark are decoded with an even length (a trailing
     odd byte is ignored), and language escape sequences — text between two U+001B characters — are removed. An
     unpaired U+001B is dropped on its own.
  2. Bytes that start with `EF BB BF` are UTF-8 (PDF 2.0); invalid sequences become U+FFFD.
  3. All other bytes are PDFDocEncoding, decoded one byte to one character by `PdfDocEncoding.Decode`.
- *Postconditions*: Never throws; an empty string or a bare byte order mark yields empty text.

**PdfDocEncoding.Decode(ReadOnlySpan<byte>)**: maps each byte: `0x18`–`0x1F` to the diacritics, `0x80`–`0xA0` to the
symbol table, `0x7F` and `0xAD` (and `0x9F`, through the symbol table) to U+FFFD, and every other byte to the
character with the same code. Control codes keep their values so that tab and line breaks survive. Strings of up to
256 bytes decode through a stack buffer.

**ToString()**: returns `ToText()`.

#### Error Handling

The constructor throws `ArgumentOutOfRangeException` for an undefined `PdfStringFormat`. Text decoding never throws;
damaged input decodes to the readable part plus replacement characters, because a damaged title must not prevent a
document from being read.

#### Dependencies

- **PdfObject** — base class.
- **.NET BCL** — `Encoding.BigEndianUnicode`, `Encoding.UTF8`, and `StringBuilder`.

#### Callers

- **Consumers** decode text entries such as document titles.
- **PdfDocEncoding** is internal to the unit.
