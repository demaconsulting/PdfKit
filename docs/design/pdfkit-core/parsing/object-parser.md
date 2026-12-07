### ObjectParser

![Parsing Structure](ParsingView.svg)

#### Purpose

The `ObjectParser` unit builds object-model values from the tokens of a `Lexer`. It parses direct objects, `n g R`
references, and indirect objects `n g obj … endobj`, and it delimits the data of stream objects. It is the single
place where PDF object syntax becomes `PdfObject` instances.

Source files: `src/DemaConsulting.PdfKit.Core/Parsing/ObjectParser.cs` and
`src/DemaConsulting.PdfKit.Core/Parsing/IndirectObject.cs`.

#### Data Model

- **ObjectParser** — holds the `Lexer` it reads from and an optional `IPdfObjectResolver` used only for indirect
  stream lengths. `MaxNestingDepth` (64) limits nested arrays and dictionaries.
- **IndirectObject** — an immutable record struct returned for an indirect object:
  - `Id` — the `PdfObjectId` from the header.
  - `Value` — the parsed value, exactly as written.
  - `Offset` — the offset of the header.
  - `EndOffset` — the offset after the object.
  - `IsStreamLengthRepaired` — whether stream data was found by searching for `endstream`.

#### Key Methods

**ParseObject()**: parses one direct object at the lexer position.

- *Algorithm*: dispatch on the first token. Integers look ahead two tokens for `n g R`; out-of-range numbers make
  the reference null. Reals, strings (with their literal or hexadecimal form), and names map directly; `true`,
  `false`, and `null` are the keyword objects. Arrays and dictionaries recurse with the depth increased. A
  dictionary key followed directly by `>>` gets the null value, and a duplicated key keeps the last value.
- *Postconditions*: the lexer is after the object. A dictionary is never turned into a stream here.

**ParseIndirectObject(expectedNumber)**: parses `n g obj … endobj` at the lexer position.

- *Algorithm*:
  1. Read the header: a non-negative object number, a generation from 0 to 65535, and `obj`. Check the number
     against `expectedNumber` before parsing the body.
  2. An `endobj` straight after the header makes the null object. Otherwise parse the body with `ParseObject`.
  3. A dictionary followed by `stream` becomes a stream. The data starts after the end-of-line marker; CR LF and
     LF are standard, while a lone CR and spaces before the marker are tolerated.
  4. Use `/Length` when it is a non-negative integer, read directly or through the resolver, and the data it gives
     ends just before `endstream` (after optional whitespace).
  5. Otherwise the data ends at the first `endstream` keyword, less one end-of-line marker. An unresolvable
     reference, a missing object, or a cycle all fall back this way.
  6. Consume `endobj` when present.
- *Postconditions*: stream data is a slice of the lexer memory; nothing is decrypted.

#### Error Handling

`PdfFormatException`, with the offset of the offending token or container, is thrown for:

- a missing or invalid header, or a header for another object;
- nesting beyond 64 levels;
- an unterminated array or dictionary;
- a non-name dictionary key;
- an unexpected keyword or delimiter;
- the end of data where an object is expected;
- stream data with no `endstream` keyword.

Lookahead errors only mean "not a reference" and are left to be reported when the token is read normally. Resolver
failures other than `PdfFormatException` propagate.

The search for `endstream` takes the first match. Stream data that happens to contain the keyword is cut short when
its length is also wrong; this residual ambiguity is inherent in PDF, and other readers share it.

#### Dependencies

- **Lexer** — tokens and keyword search.
- **PdfObject**, **PdfName**, **PdfString**, **PdfArray**, **PdfDictionary**, **PdfStream** — the values built.
- **PdfException** — `PdfFormatException`.

#### Callers

- **CrossReferenceReader** — trailers and cross-reference stream objects.
- **ObjectStreamReader** — objects inside object streams.
- **CrossReferenceRepair** — every object and trailer found by the scan.
- **ObjectStore** (Document subsystem, planned) — every indirect object loaded on demand.
