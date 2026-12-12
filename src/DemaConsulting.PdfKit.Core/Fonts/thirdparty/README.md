# Third-Party Font Data

This folder holds third-party data files that DemaConsulting.PdfKit.Core embeds as resources to provide the 14
standard PDF fonts. Every file is imported **unmodified**; never edit, reformat, re-wrap, or trim them (the AFM files
contain trailing spaces that must be kept). If a file ever has to change, the change must be noted prominently inside
the changed file, as the Adobe notice below requires, and recorded in this README.

The repository `.gitattributes` normalizes line endings to LF; the files below were imported with LF line endings, so
their content is byte-identical to the source copies listed.

## adobe-core14-afm

The Adobe Font Metrics (AFM 4.1, 1997) files for the 14 standard Type 1 fonts:

- `Courier.afm`, `Courier-Bold.afm`, `Courier-Oblique.afm`, `Courier-BoldOblique.afm`
- `Helvetica.afm`, `Helvetica-Bold.afm`, `Helvetica-Oblique.afm`, `Helvetica-BoldOblique.afm`
- `Times-Roman.afm`, `Times-Bold.afm`, `Times-Italic.afm`, `Times-BoldItalic.afm`
- `Symbol.afm`, `ZapfDingbats.afm`

Source: the Adobe Core14 AFM distribution, originally published at
`http://partners.adobe.com/public/developer/font/index.html`. The files were copied from the `pdfcorefonts` folder of
the matplotlib Python package (`matplotlib/mpl-data/fonts/pdfcorefonts/`), which redistributes the Adobe download
unchanged, and were verified to be content-identical (ignoring line endings) to the copies that Apache PDFBox
redistributes in `pdfbox/src/main/resources/org/apache/pdfbox/resources/afm/` (`apache/pdfbox`, branch `trunk`).

`MustRead.html` is Adobe's notice that must accompany the AFM files. It was copied verbatim from the same Apache
PDFBox folder (matplotlib's `readme.txt` carries the same paragraph but adds its own title, so it is not used).

License: the Adobe notice in `MustRead.html`:

> This file and the 14 PostScript(R) AFM files it accompanies may be used, copied, and distributed for any purpose and
> without charge, with or without modification, provided that all copyright notices are retained; that the AFM files
> are not distributed without this file; that all modifications to this file or any of the AFM files are prominently
> noted in the modified file(s); and that this paragraph is not modified. Adobe Systems has no responsibility or
> obligation to support the use of the AFM files.

The AFM files are embedded in the library together with `MustRead.html`, and `MustRead.html` is also packed into the
NuGet package, so the AFM files are never distributed without the notice. The build embeds gzip-compressed copies of
these files and of the glyph lists; compression is a lossless storage encoding, and the library decompresses each copy
to bytes identical to the file here (unit tests compare them with the checksums below), so the data is not modified.

## adobe-glyph-list

- `glyphlist.txt`: the Adobe Glyph List (AGL), mapping glyph names to Unicode scalar values.
- `zapfdingbats.txt`: the ITC Zapf Dingbats Glyph List, mapping the ZapfDingbats glyph names to Unicode.

Source: `https://github.com/adobe-type-tools/agl-aglfn`, commit `4036a9ca80a62f64f9de4f7321a9a045ad0ecfd6`, retrieved
in December 2026.

License: BSD-3-Clause, Copyright 2002-2019 Adobe. The full license text is retained in the header of each file.

The supplementary glyph names that `GlyphNames` also recognizes (Unicode space names such as `thinspace` that the AGL
lacks) are first party: they are listed in `GlyphNames.cs`, not in these files, and the files stay unmodified.

## SHA-256 Checksums

| File | SHA-256 |
| --- | --- |
| `adobe-core14-afm/Courier.afm` | `31D72ADAD79910126B22A5579EC9E179EEE86674ECEBE3FCFF6F76916193AF0E` |
| `adobe-core14-afm/Courier-Bold.afm` | `B080C323E07CD956770B4988FE61C5213099ECF567DFB00860CBF50AB1D7E2C1` |
| `adobe-core14-afm/Courier-BoldOblique.afm` | `CE0EB54286C3DD853D5017C25E6BE684135A14A9E8FB18FCB18D1BD91A607CBC` |
| `adobe-core14-afm/Courier-Oblique.afm` | `BD1426E63D6C4D4378862713D4F71567D3FD0D34D41E11337CF5EA514CD56611` |
| `adobe-core14-afm/Helvetica.afm` | `DB772F2830FB6D000907791D8D26A12524D96943A9A739E520EE855C6B25C96F` |
| `adobe-core14-afm/Helvetica-Bold.afm` | `8B697881C8EE617A177F6F2E2BBC88570B9FD2B9F0E89ECFC0F5507878F988FC` |
| `adobe-core14-afm/Helvetica-BoldOblique.afm` | `526E4EEAA2B5D435CBB7CBA3FF42285A473CE132AA1CADDB39B48A52CC10AAF6` |
| `adobe-core14-afm/Helvetica-Oblique.afm` | `8556038366F9DA4AAD6D5782CE68AFDB96D6D7261DA64652F8B5E519110DD91B` |
| `adobe-core14-afm/Symbol.afm` | `3F951AA17AF8CB4AA1E1288C6B9BAA8A30D3E990EBDBE8CF9A3D5ACABCB9F771` |
| `adobe-core14-afm/Times-Bold.afm` | `7104E6AF62C53F029013FB0641A81E31C98589C8F27B5EA6289B25B092C74321` |
| `adobe-core14-afm/Times-BoldItalic.afm` | `A7358E772726E91AA87015A001563926AD33DC5A7B2EEA9680B34CC78ABA385C` |
| `adobe-core14-afm/Times-Italic.afm` | `6CAE69B92329193FD85082F0C89AD7A318DF8FB5C939D7EFE5343F88AB09473C` |
| `adobe-core14-afm/Times-Roman.afm` | `86136B527A5ACEE0C3283D56A6B68FC6A3D60982EB3BB0FB6CC54E83ECC8D77A` |
| `adobe-core14-afm/ZapfDingbats.afm` | `66E3A6B7D19C2A87E374EABC92A84F86D00884EC242F6AD3253999C408C56A40` |
| `adobe-core14-afm/MustRead.html` | `B226BFC00E1B8B8A80C7B3CFBBC322D13B4B0401F94CDEAFDD93B2210AD802EB` |
| `adobe-glyph-list/glyphlist.txt` | `A3B2F61CED9F3644CC0D4ECDE5C59DF34CA286C689D9484A43A710A81C466789` |
| `adobe-glyph-list/zapfdingbats.txt` | `F6394E3CB8A447E84A1DAD75D4BAAF2AA7F45DC104FAF369F4720E1A774EF2DC` |
