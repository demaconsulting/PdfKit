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

CanvasNet PDF fixtures that embed real-world documents were **not** imported, and neither were the fixtures that only
exercise rendering. The two real font files under `Fonts/` and the three extraction fixtures that embed Open Sans are
deliberate exceptions; see *Font Fixtures* and *Extraction Fixtures* below.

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

## Extraction Fixtures

The `canvasnet/` folder holds ten further CanvasNet fixtures that the text and image extraction tests read as
documents written by another producer. They were copied byte for byte, without modification, from the same
`PdfFixtures` folder of the CanvasNet test project (`test/DemaConsulting.CanvasNet.Pdf.Tests/PdfFixtures/` in the
`demaconsulting/CanvasNet` repository, commit `d5a5353156eed5cbb326ea98c483945b15a1b785`), under the same MIT license.

- **Hand-authored files.** Every object structure, dictionary, and content stream was constructed byte by byte for
  CanvasNet. The font programs embedded in `text-embedded-type1-font.pdf` (a Type 1 program) and
  `text-composite-cff-cidfonttype0-identity-h.pdf` (a CFF program in an OpenType wrapper) are synthetic, built by the
  CanvasNet test font builder, and contain no third-party content.
- **Files embedding Open Sans.** `text-embedded-truetype-font.pdf`, `text-composite-truetype-identity-h.pdf`, and
  `combined-vector-text-image.pdf` embed the unmodified Open Sans Regular TrueType font (the same font as
  `Fonts/OpenSans-Regular.ttf`, compressed with `FlateDecode`) as a `/FontFile2` stream. Open Sans is licensed under
  the SIL Open Font License, Version 1.1; its license text is in `Fonts/OpenSans.LICENSE`. The rest of each file was
  hand-authored for CanvasNet.

The CanvasNet fixture `text-type1c-differences-agl-ligatures.pdf` was **not** imported: it is an excerpt of a
real-world document that embeds commercial fonts, which cannot be redistributed under this repository's license.

Each file is listed with what it exercises, its size in bytes, and its SHA-256 hash.

- `canvasnet/text-embedded-type1-font.pdf`: a simple Type 1 font with an embedded `/FontFile` program showing
  `(A) Tj`. 1026 bytes, `fa5133c21a6a9cefed3d935e4e1c1d184cdbd228e60f0d8eafdf52e3aefd68e5`.
- `canvasnet/text-composite-cff-cidfonttype0-identity-h.pdf`: a `/Type0` Identity-H font with a `/CIDFontType0` CFF
  descendant showing `<0001> Tj`. 1326 bytes, `9870a6c51a8ff4b7bbe9e72382c9eb5a5e4f0dd6fb469bcfc915234fdcfbf260`.
- `canvasnet/text-standard14-type1-no-fontfile.pdf`: a Type 1 `/Helvetica` font without a font program showing
  `(A) Tj` at 60 points. 701 bytes, `046ecf1c5c8e1372eb236cd95e8a26672ffd5318a19cb7adf0428fbefa2c2d00`.
- `canvasnet/standard14-font-fallback.pdf`: a TrueType `/Helvetica` font without a font program showing `(A) Tj` at
  60 points. 704 bytes, `c533f85bddba5746c7a58af3a844cb6f9dd63b5e7e19312e5ae347a002395e5f`.
- `canvasnet/text-embedded-truetype-font.pdf`: a simple TrueType font with Open Sans embedded showing `(HO) Tj`.
  80491 bytes, `36e6012dc1ebf614b55664d6088f7c9114022a1eaafddebbcf7cd929f45e3aea`.
- `canvasnet/text-composite-truetype-identity-h.pdf`: a `/Type0` Identity-H font with a `/CIDFontType2` descendant,
  a `/CIDToGIDMap`, and a `/ToUnicode` map. 81321 bytes,
  `bbd4fa4598319f8e049175e70318dcd228ec366fba5350c91f1c310ef9009ac1`.
- `canvasnet/combined-vector-text-image.pdf`: a rectangle, a line, an image XObject drawn inside `q`/`Q`, and Open
  Sans text. 80792 bytes, `c3b4d09bb4bbc96bfabce7da1320076be06f8cb82fcaad0a5dfd9fb9fd1175b1`.
- `canvasnet/image-xobject-devicergb-flate.pdf`: a 2 by 2 `/DeviceRGB` image XObject compressed with `FlateDecode`,
  placed by `cm` and `Do`. 686 bytes, `729f5f8ee3059207b502906ed33f3672a4a4de8e69eb18016d461b34ca7539c5`.
- `canvasnet/malformed-content-stream.pdf`: the `re` operator with two of its four operands. 425 bytes,
  `8f7d57115f586774adf33a0eab2467945e18de4f75084078375576bd116f1248`.
- `canvasnet/path-construction-rotated-page.pdf`: a page with `/Rotate 90` and a filled rectangle. 443 bytes,
  `cd8fa34a2f56a68e5b2639a9c269de06711025658263739704392c09c583e11f`.

## PrintMark Fixture

The `printmark/` folder holds one PDF that the content kind tests read as a document written by another producer, with
the inputs it was compiled from in `printmark/source/`. It is the work of this repository (no third-party content), MIT
license like the rest, compiled with the PrintMark tool version that the tool manifest (`.config/dotnet-tools.json`)
pins, `demaconsulting.printmark.tool` 0.1.10, from the `printmark/` folder:

```text
dotnet printmark source/printmark.yaml -o printmark-header-footer-watermark.pdf --strict
```

The sources are a project (`printmark.yaml`), a theme (`fixture.theme.yaml`), and the text (`fixture.md`), all ASCII
(so no `--system-fonts` is needed). The theme gives every page a running header (`Fixture Header`), a footer with the
page number (`Fixture Footer` and `Sheet 1`, `Sheet 2`), a text layer marked as an artifact (`Side Decoration`), and a
watermark layer (`DRAFT`). The body is three paragraphs on two pages. The PDF is not reproducible byte for byte (it
holds dates and identifiers), so the tests assert texts and kinds, never bytes.

- `printmark/printmark-header-footer-watermark.pdf`: two pages. Each page has the header `Fixture Header`, the footer
  `Fixture Footer` and `Sheet N` (both `/Artifact` with type `Pagination` and subtype `Header` or `Footer`), and the
  `Side Decoration` and `DRAFT` layers (`/Artifact` with type `Pagination` and subtype `Watermark`: PrintMark 0.1.10
  writes a text layer marked `artifact: true` with the watermark subtype, so the fixture has no text of the `Layout`
  kind). The body is `First body paragraph on page one.` and `Second body paragraph on page one.`, and then `Body
  paragraph on page two.` 13838 bytes, SHA-256
  `8b9ec56c481b5a458ec3de1e699923227cd0d6145bc16c94aaad37513b47442b`.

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
