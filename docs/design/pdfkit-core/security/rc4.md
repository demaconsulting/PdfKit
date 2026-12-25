### Rc4

![Security Structure](SecurityView.svg)

#### Purpose

The `Rc4` unit implements the RC4 stream cipher. The Standard security handler mandates RC4 for the strings and
streams of revisions 2 to 4 and for the password values of Algorithms 3 to 7 (ISO 32000-2 §7.6.3 and §7.6.4). RC4 is
cryptographically broken and .NET does not provide it, but documents encrypted with it can only be read with it; the
cipher is dictated by the file format, not chosen by PdfKit. Ported from the CanvasNet reader (same owner, MIT).

Source file: `src/DemaConsulting.PdfKit.Core/Security/Rc4.cs`.

#### Data Model

The unit is a static class with no shared state. Each call holds a 256-byte state permutation on the stack and two
indexes. Constants: `MinKeyLength` (1) and `MaxKeyLength` (256).

#### Key Methods

**Transform(`ReadOnlySpan<byte>` key, `ReadOnlySpan<byte>` data)**: encrypts or decrypts data.

- *Algorithm*:
  1. Key scheduling: start from the identity permutation and swap entries under control of the key bytes, cycled.
  2. Pseudo-random generation: for each data byte, advance the indexes, swap two entries, and combine (exclusive or)
     the data byte with the entry the sum of the two selects.
- *Preconditions*: The key is 1 to 256 bytes.
- *Postconditions*: Returns a new array of the same length as the data. No key stream bytes are discarded, as the PDF
  format requires. RC4 is symmetric, so applying the transform twice with the same key restores the data.

#### Error Handling

`ArgumentException` is thrown for a key of length 0 or more than 256 bytes. These are caller errors: the security
handler only passes keys of 5 to 16 bytes.

#### Dependencies

None.

#### Callers

- **StandardKeyDerivation** — Algorithms 3, 4, 5, and 7 (owner and user values).
- **StandardSecurityHandler** — decryption with the RC4 crypt filter method.
