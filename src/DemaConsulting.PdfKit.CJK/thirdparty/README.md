# Third-Party CMap Data

This folder holds the third-party data files that DemaConsulting.PdfKit.CJK embeds as resources: the predefined CMaps
of the Adobe CJK character collections. Every file is imported **unmodified**; never edit, reformat, re-wrap, or trim
them. If a file ever has to change, the change must be noted prominently inside the changed file and recorded in this
README.

The repository `.gitattributes` normalizes line endings to LF; the files below were imported with LF line endings (no
file contains a carriage return), so their content is byte-identical to the source copies listed. `SHA256SUMS` lists
the SHA-256 checksum of every file in this folder (the format of `sha256sum`, paths relative to this folder), and the
unit tests of the package compare the data the package serves with these files and checksums.

## adobe-cmap-resources

The encoding CMaps that PDF lists as predefined for CID-keyed fonts (ISO 32000-2 table 118), plus the CMaps they use
through `usecmap` (`H`, `Ext-RKSJ-H`, and the horizontal CMap of each vertical one). They map character codes to CIDs.

Source: `https://github.com/adobe-type-tools/cmap-resources`, release `20231115` (commit
`f5cf3bca7fdfeaceb77aa82847e974f2306c20b4`), the `CMap` folder of each character collection:

- `Adobe-Japan1-7`: `83pv-RKSJ-H`, `90ms-RKSJ-H`, `90ms-RKSJ-V`, `90msp-RKSJ-H`, `90msp-RKSJ-V`, `90pv-RKSJ-H`,
  `Add-RKSJ-H`, `Add-RKSJ-V`, `EUC-H`, `EUC-V`, `Ext-RKSJ-H`, `Ext-RKSJ-V`, `H`, `V`, `UniJIS-UCS2-H`,
  `UniJIS-UCS2-V`, `UniJIS-UCS2-HW-H`, `UniJIS-UCS2-HW-V`, `UniJIS-UTF16-H`, `UniJIS-UTF16-V`
- `Adobe-GB1-6`: `GB-EUC-H`, `GB-EUC-V`, `GBK-EUC-H`, `GBK-EUC-V`, `GBK2K-H`, `GBK2K-V`, `GBKp-EUC-H`, `GBKp-EUC-V`,
  `GBpc-EUC-H`, `GBpc-EUC-V`, `UniGB-UCS2-H`, `UniGB-UCS2-V`, `UniGB-UTF16-H`, `UniGB-UTF16-V`
- `Adobe-CNS1-7`: `B5pc-H`, `B5pc-V`, `CNS-EUC-H`, `CNS-EUC-V`, `ETen-B5-H`, `ETen-B5-V`, `ETenms-B5-H`,
  `ETenms-B5-V`, `HKscs-B5-H`, `HKscs-B5-V`, `UniCNS-UCS2-H`, `UniCNS-UCS2-V`, `UniCNS-UTF16-H`, `UniCNS-UTF16-V`
- `Adobe-Korea1-2`: `KSC-EUC-H`, `KSC-EUC-V`, `KSCms-UHC-H`, `KSCms-UHC-V`, `KSCms-UHC-HW-H`, `KSCms-UHC-HW-V`,
  `KSCpc-EUC-H`, `UniKS-UCS2-H`, `UniKS-UCS2-V`, `UniKS-UTF16-H`, `UniKS-UTF16-V`

`LICENSE.md` is the license file of the repository at that commit.

License: BSD-3-Clause, Copyright 1990-2023 Adobe. The full license text is retained in the header of each file and in
`LICENSE.md`.

## adobe-mapping-resources-pdf

The ToUnicode mapping resources for the Adobe collections. Each maps a CID of the collection to Unicode text (UTF-16BE
`bfrange` and `bfchar` entries), which is how text is recovered from a CJK font that carries no `/ToUnicode` map:
`Adobe-Japan1-UCS2`, `Adobe-GB1-UCS2`, `Adobe-CNS1-UCS2`, `Adobe-Korea1-UCS2`, and `Adobe-KR-UCS2`.

Source: `https://github.com/adobe-type-tools/mapping-resources-pdf`, release `20230118` (commit
`2dd5e53fb74a01718b9dfd448a0d1cce6fff2aa5`), the `pdf2unicode` folder. The `cmap-resources` repository describes the
CMaps that map codes to CIDs, but the CID to Unicode direction is published in this sibling Adobe repository.

`LICENSE.txt` is the license file of the repository at that commit.

License: BSD-3-Clause, Copyright 1990-2019 Adobe (the files carry the notice for 1990-2023). The full license text is
retained in the header of each file and in `LICENSE.txt`.

## How the data is packaged

The build embeds a gzip-compressed copy of each file (the CMaps and the ToUnicode mapping resources) and packs the
README, the license files, and `SHA256SUMS` uncompressed into the NuGet package, so the notices are visible in the
package. Compression is a lossless storage encoding: the package decompresses each copy to bytes identical to the file
here, so the data is not modified. The compressed data is about 1.3 MB for the 59 CMaps and 5 ToUnicode mapping resources (3.4 MB uncompressed).

To update the data, import the files from the pinned sources of a newer release without any change, update the
versions and commits above, regenerate `SHA256SUMS`, and run the unit tests.
