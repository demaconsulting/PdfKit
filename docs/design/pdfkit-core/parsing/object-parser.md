### ObjectParser

![Parsing Structure](ParsingView.svg)

#### Purpose

The `ObjectParser` unit builds object-model values from the tokens of a `Lexer`. It parses direct objects, `n g R`
references, and indirect objects `n g obj … endobj`, and it delimits the data of stream objects. It is the single
place where PDF object syntax becomes `PdfObject` instances.

Source files: `src/DemaConsulting.PdfKit.Core/Parsing/ObjectParser.cs` and
`src/DemaConsulting.PdfKit.Core/Parsing/IndirectObject.cs`.

#### Data Model

- **ObjectParser** — holds the `Lexer` it reads from, an optional `IPdfObjectResolver` used only for indirect
  stream lengths, and the `ValueBudget` its values are charged to (shared when given, otherwise a private budget of
  `MaxParsedValues`). `MaxNestingDepth` (64) limits nested arrays and dictionaries; nesting is also refused when the
  stack space left on the calling thread runs low (`PdfFormatException.EnsureSufficientStack`, a refusal). An optional
  `OpenContainers` list, set by the content parser, receives the offset of each array and dictionary when it starts and
  loses it when it ends, so after a read has thrown it holds the containers that were open at the failure.
- **ObjectParser.ValueBudget** — a nested class counting parsed values in units of about 50 bytes of memory (measured:
  46 to 52 bytes of live objects per unit): `Limit`, `Used`, and `Remaining`; `Charge(count, offset)` throws
  `PdfFormatException` when the units do not fit, with a message that names the library's resource limit (a large
  valid document reaches it as well as a hostile one), `TryCharge(count)` reports it instead, and `Refund(count)`
  returns units when the objects are discarded. `IsExceeded` stays set once `Charge` has refused, so a caller that
  recovers from syntax errors (the content parser) can tell the budget's refusal, which it must pass on, from a syntax
  error. It is not thread-safe. `MaxParsedValues` (16 Mi units) is the default
  limit: roughly 0.8 to 0.9 GiB of parsed objects (about 800 to 870 MiB), comparable to the 512 MiB limits on decoded
  data, while about 300,000 typical objects (page and annotation dictionaries), or a million objects of 16 numbers
  each, still fit.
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
  `false`, and `null` are the keyword objects. Arrays and dictionaries recurse with the depth increased, after the
  depth limit and the stack check. A dictionary key followed directly by `>>` gets the null value, and a duplicated
  key keeps the last value.
- *Value budget*: every value is charged before it is built, by its approximate memory: a number, reference, boolean,
  null, array, or dictionary costs one unit (the object and its slot); a name three units plus one per eight bytes (its
  bytes and decoded text); a string two units plus one per 32 bytes (its byte copy); a dictionary key one unit more than
  the name, for its slot in the dictionary. The cost function `CostOf(token)` is internal, so the content parser charges
  the scalar operands it builds itself exactly the same. Without the budget, a Flate-compressed object stream of a few
  hundred kilobytes could decode to hundreds of megabytes of `0 0 0 …` and expand into gigabytes of objects.
- *Postconditions*: the lexer is after the object. A dictionary is never turned into a stream here.

**ParseIndirectObject(expectedNumber, lenientGeneration)**: parses `n g obj … endobj` at the lexer position.

- *Algorithm*:
  1. Read the header: a non-negative object number, a generation from 0 to 65535, and `obj`. Check the number
     against `expectedNumber` before parsing the body. With `lenientGeneration` (default false, so the parser stays an
     exact reader), a generation token that is above 65535 and whose bytes are only ASCII digits, at most
     `MaxLenientGenerationDigits` (24) of them, is read as generation 0; the lexer reads an integer past the 64-bit
     range as a real, so the token's own bytes are checked (a sign, a decimal point, or more digits still fail). The
     result has `WrittenGeneration` (the digits as written, null when the generation was read as written), which
     `IsGenerationClamped` reports. A generation in range is never touched. `IsObjectHeaderAt`, which decides whether
     an `n g obj` header follows an `endstream`, accepts the same one to 24 digits.
  2. An `endobj` straight after the header makes the null object. Otherwise parse the body with `ParseObject`.
  3. A dictionary followed by `stream` becomes a stream. The data starts after the end-of-line marker; CR LF and
     LF are standard, while a lone CR and spaces before the marker are tolerated.
  4. Use `/Length` when it is a non-negative integer, read directly or through the resolver, and the data it gives
     ends just before `endstream`; whitespace and `%` comments may lie between the data and the keyword.
  5. Otherwise the data ends at the `endstream` keyword chosen by the search below, less one end-of-line marker. An
     unresolvable reference, a missing object, a cycle, and a direct length that does not end at `endstream` all fall
     back this way, by the same rule. The search takes the first `endstream` that starts a token (the byte before it is
     whitespace, a delimiter, or the start of the data, so the tail of a longer word is not taken) and is followed
     (after whitespace and comments, within 4,096 bytes) by `endobj` or the end of the data. An earlier `endstream`
     followed by `xref`, `trailer`, `startxref`, or an `n g obj` header is preferred only when the text between it and
     the chosen one reads as objects (`n g obj`, a value, an optional `endobj`) up to one whose dictionary is directly
     followed by `stream` and an end-of-line marker, which means that a following object has a stream of its own and the
     earlier stream lacks its `endobj` (the reading is limited to 65,536 value units and stops at text that is not an
     object, so a `stream` inside a string or other value never counts); otherwise the header after the earlier
     `endstream` is object text inside the data and does not start an object. When no `endstream` is followed by
     `endobj`, the first one followed by those other ends is taken (so a stream whose own `endobj` is missing does not
     swallow the next object); failing that, the first such candidate glued to the data (a malformed stream with no
     end-of-line before the keyword); failing that, the first `endstream`. A glued `endstream` followed by `endobj` is a
     candidate in the same way as an earlier `endstream` followed by an object header: the last one before the chosen
     `endstream` is taken when the text after it (an optional `endobj`, then objects) reaches an object that has a
     stream of its own before the chosen `endstream`, which keeps the real glued `endstream` of a stream whose data
     holds a false `endstream` from swallowing the next object. A glued one with no such stream after it is data.
  6. Consume `endobj` when present.
- *Postconditions*: stream data is a slice of the lexer memory; nothing is decrypted.

#### Error Handling

`PdfFormatException`, with the offset of the offending token or container, is thrown for:

- a missing or invalid header, or a header for another object;
- nesting beyond 64 levels, or (as a refusal) beyond what the stack space left on the calling thread allows;
- a value that would exceed the value budget;
- an unterminated array or dictionary;
- a non-name dictionary key;
- an unexpected keyword or delimiter;
- the end of data where an object is expected;
- stream data with no `endstream` keyword.

Lookahead errors only mean "not a reference" and are left to be reported when the token is read normally. Resolver
failures other than `PdfFormatException` propagate. A `PdfFormatException` from the resolver, including a refusal, is
caught and the `endstream` search runs after the handler has finished.

The search for `endstream` prefers a keyword that ends the object (see step 5), so stream data that happens to contain
the keyword, even followed by text that looks like an object, is kept whole when its length is also wrong. The residual
ambiguity (the data itself contains `endstream` directly followed by `endobj`, or by an object header and later a
`stream` keyword) is inherent in PDF, and other readers share it. Each candidate
is judged by a bounded look-ahead, so the search stays linear.

#### Dependencies

- **Lexer** — tokens and keyword search.
- **PdfObject**, **PdfName**, **PdfString**, **PdfArray**, **PdfDictionary**, **PdfStream** — the values built.
- **PdfException** — `PdfFormatException` and its stack check.

#### Callers

- **CrossReferenceReader** — trailers and cross-reference stream objects.
- **ObjectStreamReader** — objects inside object streams.
- **CrossReferenceRepair** — every object and trailer found by the scan.
- **ObjectStore** (Document subsystem) — every indirect object loaded on demand, with the document's shared value
  budget.
- **PdfContentParser** (Content subsystem) — array and dictionary operands of content operations, the cost of scalar
  operands, and a value budget per parse.
- **PdfContentOperation** (Content subsystem) — `MaxNestingDepth`, the depth to which it checks operands.
