## CjkCMapData

![PdfKitCjk Structure](PdfKitCjkView.svg)

### Purpose

The `CjkCMapData` unit holds the Adobe CMap data of the package and serves it by name. Its single responsibility is to
return, for the name of a predefined CMap or CID to Unicode map the package carries, exactly the bytes of the Adobe file
that was imported, and nothing for any other name.

Source file: `src/DemaConsulting.PdfKit.CJK/CjkCMapData.cs`. Data: `src/DemaConsulting.PdfKit.CJK/thirdparty/`
(`adobe-cmap-resources/` with 59 files, `adobe-mapping-resources-pdf/` with 5 files, their license files, `SHA256SUMS`,
and `README.md` with the provenance), embedded by `DemaConsulting.PdfKit.CJK.csproj`.

### Data Model

The unit is an internal static class. The imported files stay byte for byte as published in the repository. The build
compresses a gzip copy of each CMap file into the intermediate folder (an inline MSBuild task, `GZipStream`) and embeds
it with the logical name `DemaConsulting.PdfKit.CJK.Data.{CMap name}.gz`, so the name of a CMap is its file name. The
license files, `README.md`, and `SHA256SUMS` are not embedded; they are packed uncompressed into the NuGet package under
`licenses/thirdparty/`. `Names` is a lazily built, sorted (ordinal comparison) array of the CMap names read from the
manifest resource names.

### Key Methods

**GetNames()**: a copy of the sorted names (59 encoding CMaps and the five `Adobe-*-UCS2` maps).

**Contains(name)**: a binary search of the names.

**ReadBytes(name)**: null for a name that is not in the list (so that a name from a document can never address
anything else, whatever characters it holds); otherwise opens the manifest resource, decompresses it with `GZipStream`,
and returns the bytes as a new array, identical to the imported file.

### Error Handling

`ArgumentNullException` for a null name. An unknown name returns null. A corrupt embedded copy (a build defect) raises
`InvalidDataException` from the decompression; the unit tests read and compare every file.

### Dependencies

- **Base Class Library** only: manifest resources and `System.IO.Compression`.

### Callers

- **CjkRegistration** — the provider serves its bytes to the Core registry.
