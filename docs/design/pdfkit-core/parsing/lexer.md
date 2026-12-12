### Lexer

![Parsing Structure](ParsingView.svg)

#### Purpose

The `Lexer` unit splits PDF bytes into lexical tokens according to ISO 32000-2 §7.2 and the token-level rules of
§7.3. It also finds keywords in raw bytes where tokenizing is impossible, for example across binary stream data. It
exists so that every other parsing unit works with tokens and never classifies bytes itself.

Source files: `src/DemaConsulting.PdfKit.Core/Parsing/Lexer.cs` and `src/DemaConsulting.PdfKit.Core/Parsing/Token.cs`.

#### Data Model

- **TokenKind** — the token kinds: end of input, integer, real, literal string, hexadecimal string, name, the four
  bracket delimiters, and keyword. The braces `{` and `}` are keywords, because they only occur in PostScript
  calculator functions.
- **Token** — an immutable struct holding the kind and the offset of the token's first byte. Depending on the kind
  it also holds an integer value (`long`), a real value (`double`), decoded bytes (strings and names, newly
  allocated), or keyword text.
- **Lexer** — a class over a `ReadOnlyMemory<byte>` holding the current position. The position can be read and set
  to look ahead and to start at a cross-reference offset. Setting it outside the data is a programming error
  (`ArgumentOutOfRangeException`).

#### Key Methods

**NextToken()**: reads the next token after skipping whitespace (NUL, HT, LF, FF, CR, and space) and comments (`%`
to the end of the line).

- *Algorithm*: dispatch on the first byte. `[ ] { }` are single-byte tokens. `<<` and `>>` are dictionary
  delimiters. `/` starts a name, `(` a literal string, and `<` a hexadecimal string. A sign, digit, or point starts a
  number. Any other regular byte starts a keyword.
- *Names*: run to the first non-regular byte. Each `#` followed by two hexadecimal digits becomes one byte; any other
  `#` is kept.
- *Keyword limit*: `MaxKeywordLength` (internal, init-only, default effectively unlimited). A keyword is always
  consumed to the end of its run of regular bytes, but its text is cut to `MaxKeywordLength + 1` characters, so a caller
  that rejects long keywords (the content parser, for operators over 64 bytes) never allocates a string as large as a
  hostile run of junk. The true length is the position after the token less the token offset.
- *Literal strings*: balanced parentheses are kept, and the escapes `\n \r \t \b \f \( \) \\` are decoded. One to
  three octal digits give a byte; a value above 255 keeps its low byte. A backslash before CR, LF, or CR LF continues
  the line. An unescaped CR or CR LF becomes LF. The backslash of any other escape is dropped.
- *Hexadecimal strings*: whitespace is ignored and an odd final digit is followed by 0.
- *Numbers*: a run of signs is negative when any sign is `-`. The run continues over digits and one point. Without a
  point the token is an integer; every integer from -2^63 to 2^63 - 1 stays an integer (the magnitude is accumulated
  against a limit that depends on the sign, so `long.MinValue` is an integer) and one outside that range becomes a
  real; no digits at all reads as 0.
- *Postconditions*: the position is just after the token.

**PeekToken()**: reads the next token and restores the position.

**IndexOfKeyword(data, keyword, start, requireLeadingBoundary)** and **LastIndexOfKeyword(data, keyword)**: find a
keyword with the vectorized span search, skipping matches followed by a regular byte and, when a leading boundary is
required, matches preceded by a regular byte or `/`.

#### Error Handling

`PdfFormatException`, carrying the offset, is thrown for:

- an unterminated literal or hexadecimal string;
- a byte in a hexadecimal string that is neither a digit nor whitespace;
- a stray `)` or `>`;
- a real number too large to represent.

Every other byte sequence produces some token, so the lexer never throws for other input. All loops move forward,
so the work is linear in the data size. There is no recursion.

#### Dependencies

- **PdfException** — `PdfFormatException`.

#### Callers

- **ObjectParser** — reads every object through the lexer.
- **CrossReferenceReader** — reads classic tables, finds `startxref` and `%%EOF`.
- **ObjectStreamReader** — reads the object stream header.
- **CrossReferenceRepair** — byte classes (whitespace, delimiter, regular).
- **PdfContentParser** (Content subsystem) — reads the tokens of content streams and checks inline image data.
- **PdfContentOperation** (Content subsystem) — checks operators against the regular byte class.
