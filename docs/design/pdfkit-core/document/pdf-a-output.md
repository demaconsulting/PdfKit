### PdfAOutput

![Document Structure](DocumentView.svg)

#### Purpose

The `PdfAOutput` unit writes the document-level entries that PDF/A-3 (ISO 19005-3) requires, so that a program that
produces archival documents (for example reports that embed their sources) does not have to know them. The caller
chooses a conformance level with `PdfDocument.EnablePdfA(PdfAConformance)`, which follows the pattern of
`PdfStructureBuilder.EnablePdfUa`: the identification is written at once, and the entries that depend on later edits
(the synchronized metadata, the associated files) are written again whenever the document is saved. The unit generates
the sRGB profile that the output intent needs in code (`PdfIccProfiles.SRgb`), because shipping a profile file of
unclear license is not acceptable for a library that ships under the MIT license. It writes the identification and the
entries only; it does not make a document conform (fonts must be embedded, level A needs tags), and `PdfAChecker` and a
validator report what is wrong. PDF/A-3a can be combined with PDF/UA-1 in either order of calls. The unit is
additive: no member of an earlier release changes.

Source files (`src/DemaConsulting.PdfKit.Core/Document/`): `PdfAConformance.cs` (the public enumeration),
`PdfIccProfiles.cs` (the public profile access and the internal header check), `SRgbProfileBuilder.cs` (the generator),
`PdfAMetadata.cs` (the XMP writing), and `PdfDocument.PdfA.cs` (the document members and the output intent). The
associated-file completion is a member of `PdfEmbeddedFileBuilder` (`EnsureAssociated`), which belongs to the
`PdfEmbeddedFiles` unit; the call before every save is in `PdfDocument.Saving.cs`.

#### Data Model

- **PdfAConformance** (public enumeration): `A3a`, `A3b`, and `A3u` (the levels `EnablePdfA` writes; values 0 to 2),
  then `A1a`, `A1b`, `A2a`, `A2b`, `A2u`, `A4`, `A4e`, and `A4f` (values 3 to 10), which `PdfAChecker` can be asked to
  check and `EnablePdfA` refuses. The part and the letter of a level are in the name; the `pdfaid:conformance` value
  written is the last letter in upper case and the part written is always 3.
- **PdfDocument** state: the chosen level (`PdfDocument.PdfA`, null until `EnablePdfA` is called; always a PDF/A-3
  level).
- **PdfIccProfiles** (public static class): `SRgb` (read-only memory over one static array, built once at type
  initialization) and `SRgbName` (`sRGB IEC61966-2.1`); the internal `CheckHeader(profile, components, maxMajorVersion)`
  that the checker uses.
- **SRgbProfileBuilder** (internal static class): builds the profile bytes. The layout follows ICC.1:2001-04 and is
  described under *Key Methods*.
- **PdfAMetadata** (internal static class): the XMP writer, the finders of schemas without a description and of
  properties without a declaration, and the packet helpers (the namespaces, `GetOrAddRdf`, `AddDescription`,
  `NewPacket`, the schema description readers, and `IsManagedNamespace`) that the custom property editor of the
  `PdfXmpProperties` unit shares.

#### Key Methods

**EnablePdfA(conformance)**: refuses every value that is not `A3a`, `A3b`, or `A3u` (`ArgumentOutOfRangeException`) and
a disposed document, stores the level, and completes at once. **CompletePdfA** (private, called by `EnablePdfA` and from
`CompleteCatalogWriters` before every full save and incremental update; it does nothing without a level) then:

1. Sets the producer of the information dictionary to `DemaConsulting.PdfKit` when it has none, and the creation date to
   the current time and the modification date to the creation date when they are missing. Existing values are kept, so
   repeated calls change nothing.
2. Calls `PdfAMetadata.Write`: reads the existing XMP packet or creates one; removes, from every RDF description, as
   elements and as attributes, every property it manages (the identification and each information-derived property,
   whether or not the information has a value now, so a cleared value does not stay behind); adds `pdfaid:part` 3 and
   `pdfaid:conformance`, and a property for every information entry that is present, an empty one included, which is
   written as an empty property (`dc:title` and `dc:description` as
   language alternatives with `x-default`, `dc:creator` as a sequence, `pdf:Keywords`, `pdf:Producer`,
   `xmp:CreatorTool`, the dates `xmp:CreateDate` and `xmp:ModifyDate` as ISO 8601 with the offset, to the second,
   from the date as the information dictionary reads back, and `pdf:Trapped` as `True`, `False`, or `Unknown`, so that
   both agree); and, when any description uses the
   PDF/UA identification namespace and no complete extension schema description covers it, adds the extension schema
   description of `pdfuaid` (schema, namespace, the prefix the packet binds to the namespace, and the property `part` of
   type Integer) to the first `pdfaExtension:schemas` bag, creating it if needed. A description is complete when it is
   an `rdf:li` of such a bag with a schema name, a namespace, a prefix, and a property (for PDF/UA also the prefix the
   packet binds and the property `part`); an incomplete description of the namespace (for example a lone
   `pdfaSchema:namespaceURI`) is removed and replaced, so that the result is never left half described. PDF/A defines
   `pdfaid` but not `pdfuaid`, so PDF/A-3 with PDF/UA-1 needs the description. The extension schema is added before the
   properties, which are always appended last, so a rewrite of unchanged information produces an equal tree; the packet
   is written (`SetXmpMetadata`) only when the tree differs from what was read, so saving twice reuses the metadata
   stream. Every other property of the packet is kept, the custom properties written by `SetXmpProperty` and their
   extension schema descriptions among them (they are not managed properties, and the PDF/UA description is added to the
   first bag, which those descriptions share), so the order of `SetXmpProperty` and `EnablePdfA` does not matter. Custom
   entries of the information dictionary are not mirrored: ISO 19005-1 requires the equivalence of the standard entries
   only, ISO 19005-2 and 19005-3 have no such rule, and ISO 19005-4 allows only `/ModDate` in the dictionary.
3. Adds the output intent when the catalog has no `/OutputIntents` entry of the subtype `GTS_PDFA1`: a dictionary
   `/Type /OutputIntent /S /GTS_PDFA1` with `/OutputConditionIdentifier`, `/OutputCondition`, and `/Info` set to
   `sRGB IEC61966-2.1`, `/RegistryName` `http://www.color.org`, and `/DestOutputProfile`, a Flate-compressed stream of
   the generated profile with `/N 3`; it is appended to an existing array, or the array is created. An existing
   `GTS_PDFA1` intent is kept as it is.
4. Calls `PdfEmbeddedFileBuilder.EnsureAssociated`: for every file added through the builder, a specification without
   `/AFRelationship` gets `Unspecified` and is added to the catalog's `/AF` array, and its embedded file stream gets
   `/Subtype application/octet-stream` when it has no media type and a `/Params /ModDate` (the modification date of the
   information) when it has none.

The trailer identifier and the binary comment of the header are written by every full save (the `Writing` subsystem),
and the version of a created document is 1.7, the base of PDF/A-3.

**SRgbProfileBuilder.Build()**: writes a 128-byte header (size; version 2.1.0; class `mntr`; color space `RGB `;
connection space `XYZ `; the fixed creation date 2025-01-01; `acsp`; the D50 illuminant 0.9642, 1.0, 0.8249 as
s15Fixed16; the rest zero) followed by the tag table (a count and nine entries of signature, offset, and size) and the
tag data, each tag on a 4-byte boundary: `cprt` (`text`; states that the profile is generated by PdfKit and that no
copyright is claimed), `desc` (`textDescriptionType`), `wtpt` (D50), `rXYZ`, `gXYZ`, and `bXYZ` (the sRGB primaries
adapted to D50 with the Bradford transform: (0.43607, 0.22249, 0.01392), (0.38515, 0.71687, 0.09708), (0.14307, 0.06061,
0.71410)), and `rTRC`, `gTRC`, and `bTRC` as one `curv` table of 1,024 samples of the sRGB transfer function (the linear
segment below 0.04045 and the power 2.4 above) with the three entries sharing it. The result is deterministic.

**PdfIccProfiles.CheckHeader(profile, components, maxMajorVersion = 4)**: returns the first problem of a profile header
or null: shorter than 128 bytes, no `acsp` at offset 36, a size field smaller than the 128-byte header or larger than
the data, a major version other than 2 or 4 or above `maxMajorVersion` (2 for PDF/A-1, 4 for the other parts), a class
other than `mntr` or `prtr` (an output intent profile is a display or output profile; `scnr` and `spac` are refused), or
a color space whose component count (`GRAY` 1, `RGB ` 3, `CMYK` 4) differs from `/N`. It is a deliberately shallow check
of the header, not a validation of the tag table.

#### Error Handling

`EnablePdfA` throws `ArgumentOutOfRangeException` for any level that is not `A3a`, `A3b`, or `A3u` (the members of the
other parts are checked, not written, and an undefined value is refused too), leaving the enabled level unchanged,
`ObjectDisposedException` for a disposed
document, `PdfFormatException` when the existing XMP metadata cannot be read, and `InvalidOperationException` when no
object number is left. Saving throws the same for the same reasons. An encrypted document cannot be saved without
`PdfSaveOptions.RemoveEncryption`, which PDF/A requires anyway, so no further check is made; a decrypted copy carries
the entries. Standard fonts and missing tags are not refused: `PdfAChecker` reports them. The profile and the header
check are stateless and thread-safe; the document members are not thread-safe, like the document.

#### Dependencies

- **Document subsystem** — `PdfDocument` (catalog, information dictionary, XMP metadata read and write, saving) and
  `PdfEmbeddedFiles` (`PdfEmbeddedFileBuilder.EnsureAssociated`).
- **Objects subsystem** — `PdfDictionary`, `PdfArray`, `PdfStream` (Flate), `PdfName`, `PdfString`, and `PdfInteger` for
  the output intent.
- **Writing subsystem** — writes the file identifier and the binary header comment at every full save.
