# PDF Test Fixtures

The PDF files in this folder are small synthetic documents that the PdfKitCore tests open as real files. The test
project embeds them as resources, so the tests do not depend on the working directory.

## Provenance and License

Every file except the four PdfKit-generated `encrypted-rc4-*.pdf`, `encrypted-aes128-*.pdf`, and
`encrypted-aes256-r5-*.pdf` files (see below) was copied byte for byte, without modification, from the `PdfFixtures`
folder of the CanvasNet test
project (`test/DemaConsulting.CanvasNet.Pdf.Tests/PdfFixtures/` in the `demaconsulting/CanvasNet` repository, commit
`dd3cc2ce1fe3966d03f5c628f569d8c43e6f12b7`). CanvasNet is owned by DEMA Consulting and published under the MIT
license, the same license as this repository.

- **Hand-authored files.** All files except the three `encrypted-aes256-r6-*.pdf` files were constructed byte by
  byte for CanvasNet. Their object structure, dictionaries, and content streams contain no third-party content.
- **Independently generated files.** The three `encrypted-aes256-r6-*.pdf` files were generated with Python `pypdf`
  (`PdfWriter.encrypt(user, owner, algorithm="AES-256")`, which writes `/V 5` and `/R 6`), independently of the
  CanvasNet and PdfKit code. They are therefore cross-implementation evidence for the decryption tests.
- **Files generated for PdfKit.** The four files `encrypted-rc4-40-r2-user-password.pdf`,
  `encrypted-rc4-128-r3-user-password.pdf`, `encrypted-aes128-r4-user-password.pdf`, and
  `encrypted-aes256-r5-user-password.pdf` were generated for PdfKit with Python pypdf 6.10.2 (using the
  `cryptography` package for AES), in the same way as the revision 6 files: a blank 100 by 100 point page from
  `PdfWriter.add_blank_page`, its `/Contents` set to an uncompressed stream holding the content below, then
  `PdfWriter.encrypt(user_password="user-secret", owner_password="owner-secret", algorithm=...)` with the algorithms
  `RC4-40` (`/V 1`, `/R 2`), `RC4-128` (`/V 2`, `/R 3`), `AES-128` (`/V 4`, `/R 4`, `/AESV2`), and `AES-256-R5`
  (`/V 5`, `/R 5`). pypdf itself verified that each file opens with both passwords. They are cross-implementation
  evidence for revisions 2 to 5 and contain no third-party content.

CanvasNet PDF fixtures that embed third-party fonts or real-world documents were **not** imported, and neither were
the fixtures that only exercise rendering. The two real font files under `Fonts/` are a deliberate exception; see
*Font Fixtures* below.

Because the cross-reference offsets in these files are exact byte positions, the repository marks `*.pdf` as binary
in `.gitattributes` so that line-ending normalization can never change them.

## Files

| File | Exercises |
| --- | --- |
| `classic-xref-single-page.pdf` | Classic `xref` table and `trailer` dictionary, one page |
| `xref-stream-single-page.pdf` | A `/Type /XRef` cross-reference stream and no classic table |
| `hybrid-xref.pdf` | Classic trailer with an `/XRefStm` link to a supplementary cross-reference stream |
| `object-stream.pdf` | A `/Type /ObjStm` object stream that holds the page dictionary |
| `object-stream-linear-scan-fallback.pdf` | Page dictionary in an object stream, with no cross-reference or trailer |
| `linear-scan-stream-noise.pdf` | A stray `<Z` byte pair that a raw byte scan must tolerate |
| `malformed-startxref.pdf` | No `startxref`, `xref`, or `trailer` at all, so the reader must rebuild the table |
| `cyclic-page-tree.pdf` | A `/Kids` entry that refers to an ancestor, forming a page-tree cycle |
| `no-contents-page.pdf` | A page with no `/Contents` entry |
| `contents-array-two-streams.pdf` | `/Contents` given as an array of two content streams |
| `multi-page-mixed-mediabox-rotate.pdf` | Three pages with different and inherited `/MediaBox` and `/Rotate` values |
| `content-stream-ascii85.pdf` | A content stream encoded with `ASCII85Decode` |
| `content-stream-asciihex.pdf` | A content stream encoded with `ASCIIHexDecode` |
| `content-stream-lzw.pdf` | A content stream compressed with `LZWDecode` |
| `content-stream-runlength.pdf` | A content stream compressed with `RunLengthDecode` |
| `encrypted-trailer.pdf` | An `/Encrypt` dictionary for the unsupported `/Adobe.PubSec` security handler |
| `encrypted-aes256-r6-empty-user-password.pdf` | AES-256 revision 6 with an empty user password |
| `encrypted-aes256-r6-user-password.pdf` | AES-256 revision 6 with a non-empty user password |
| `encrypted-aes256-r6-utf8-password.pdf` | AES-256 revision 6 with a non-ASCII user password |
| `encrypted-rc4-40-r2-user-password.pdf` | RC4 with a 40-bit key, revision 2 |
| `encrypted-rc4-128-r3-user-password.pdf` | RC4 with a 128-bit key, revision 3 |
| `encrypted-aes128-r4-user-password.pdf` | AES-128 (`/AESV2` crypt filter), revision 4 |
| `encrypted-aes256-r5-user-password.pdf` | AES-256, revision 5 (the deprecated Adobe extension) |

The four `content-stream-*.pdf` files all decode to the same content: a filled rectangle.

## Encrypted Fixture Passwords

Each pypdf-generated `encrypted-*-r*-*.pdf` file is a single 100 by 100 point page whose decrypted content stream is
`0 0 1 rg 20 20 60 60 re f` and whose document information `/Producer` decrypts to `pypdf`.

| File | User password | Owner password |
| --- | --- | --- |
| `encrypted-aes256-r6-empty-user-password.pdf` | empty | `owner-secret` |
| `encrypted-aes256-r6-user-password.pdf` | `user-secret` | `owner-secret` |
| `encrypted-aes256-r6-utf8-password.pdf` | `p\u00e4ssw\u00f6rd\u20ac` (C# escape) | `owner-secret` |
| `encrypted-rc4-40-r2-user-password.pdf` | `user-secret` | `owner-secret` |
| `encrypted-rc4-128-r3-user-password.pdf` | `user-secret` | `owner-secret` |
| `encrypted-aes128-r4-user-password.pdf` | `user-secret` | `owner-secret` |
| `encrypted-aes256-r5-user-password.pdf` | `user-secret` | `owner-secret` |

## Font Fixtures

The `Fonts/` folder holds two real, unmodified fonts that the font-embedding tests load as test data. They were copied
byte for byte from the `FontFixtures` folder of the CanvasNet test project
(`test/DemaConsulting.CanvasNet.Tests/FontFixtures/` in the `demaconsulting/CanvasNet` repository, commit
`d5a5353156eed5cbb326ea98c483945b15a1b785`), together with their license files.

- **`OpenSans-Regular.ttf`** is the production "Open Sans" Regular font with TrueType outlines, from the Open Sans
  project (`https://github.com/googlefonts/opensans`). Its license is in `OpenSans.LICENSE`.
- **`SourceSans3-Regular.otf`** is the production "Source Sans 3" Regular font with CFF outlines (`OTTO`), from
  Adobe's `source-sans` project (`https://github.com/adobe-fonts/source-sans`). Its license is in
  `SourceSans3.LICENSE`.

Both fonts are licensed under the SIL Open Font License, Version 1.1. The OFL permits bundling and redistributing a
font with software, provided the font is not sold by itself and a modified version does not use the original name.
The fonts are redistributed here unmodified, with the full license texts beside them, and are used only as test data.
The test project embeds them as resources, but it is not packable, so no font ships in any PdfKit package. The
two-face collection that the collection tests need is assembled from these two files at test time and is never
committed.

Because a font file holds checksums over its exact bytes, the repository marks `*.ttf`, `*.otf`, and `*.ttc` as
binary in `.gitattributes`.

| File | Size (bytes) | SHA-256 |
| --- | --- | --- |
| `Fonts/OpenSans-Regular.ttf` | 130832 | `33e93bec67d91c396876db50694213802a39e43a911bb5c22322f0dbdf4d5e43` |
| `Fonts/OpenSans.LICENSE` | 4391 | `b28650a24b6eb90541bdc8f49a5f4b523e73ca3e0aeb1344491ce25fc45c196e` |
| `Fonts/SourceSans3-Regular.otf` | 334924 | `08df266400933d3178d081a45f94a08814c3e55b4b7dd2e0ff69cb1329f13ab6` |
| `Fonts/SourceSans3.LICENSE` | 4486 | `56af9b9c6715597e458284a474dc118a50a4150e9d547c70f7b4a33c3e6a9328` |
