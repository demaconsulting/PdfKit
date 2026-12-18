### PdfUaChecker

![StructureWriting Structure](StructureWritingView.svg)

#### Purpose

The `PdfUaChecker` unit looks for common structural problems that keep a document from being accessible and from
conforming to PDF/UA (ISO 14289-1): untagged content, figures without a description, a missing language or title,
table, list, and heading structure, fonts that are not embedded, annotations without a description, and annotations
outside the structure. It is a checker, not a validator: it reads the
document the way any consumer does, with `PdfStructureTree` and `PdfStructureContent`, and reports what those readers
can see. An empty result means that none of these problems was found, not that the document conforms; color
contrast, reading order, and many other PDF/UA requirements are not checked, so a PDF/UA validator such as veraPDF is
still needed for conformance. The checks were chosen by running PdfKit's output and deliberately flawed documents
through veraPDF 1.30 (PDF/UA-1): each reports what veraPDF fails and what the library cannot decide for the caller. The
unit also owns the PDF/UA identification that
`PdfStructureBuilder.EnablePdfUa` writes (the internal `PdfUaMetadata`). New in PdfKit.

Source files: `src/DemaConsulting.PdfKit.Core/StructureWriting/PdfUaChecker.cs`, `PdfUaIssue.cs`, `PdfUaIssueKind.cs`,
and `PdfUaMetadata.cs` (all in the same folder).

#### Data Model

`PdfUaChecker` is a static class without state. A problem is a `PdfUaIssue`: an immutable record of a `PdfUaIssueKind`,
a message, and the zero-based page index, or null for the document. The structure builder also uses `PdfUaIssue` for
content drawn outside any tag or artifact (`PdfStructureBuilder.UntaggedContentIssues`). The kinds are `NotTagged`,
`UntaggedContent`, `MissingAlternateDescription`, `MissingLanguage`, `MissingTitle`, `DisplayTitleNotSet`,
`MissingPdfUaIdentification`, `TableStructure`, `UnreferencedAnnotation`, `TabOrderNotStructure`,
`UnreliableStructure`, `ListStructure`, `HeadingStructure`, `FontNotEmbedded`, `NotdefGlyph`, and
`MissingAnnotationDescription`.

`PdfUaMetadata` is an internal static class that writes and reads the two properties PDF/UA-1 requires in the XMP
metadata: the identification `pdfuaid:part` = 1 (namespace `http://www.aiim.org/pdfua/ns/id/`) and the title
`dc:title`.

#### Key Methods

**Check(document)**: returns the problems in this order, document-level problems first and then in page order:

1. The document-level entries, each on its own: no `/Lang` in the catalog (`MissingLanguage`); no title in the
   information dictionary and none in the XMP metadata (`MissingTitle`; unreadable metadata and an unreadable
   information dictionary count as absent); `/DisplayDocTitle` not true in the viewer preferences
   (`DisplayTitleNotSet`, read through `document.ViewerPreferences.DisplayDocTitle is not true`, so an absent, false,
   or malformed value is reported, as it always was); no `pdfuaid:part` with the value 1 in the XMP metadata
   (`MissingPdfUaIdentification`; another part, or an empty one, is not PDF/UA-1).
2. The tree is read with `PdfStructureTree.Read`. A document that is not tagged adds `NotTagged` and ends the check, so
   no structural problems are reported for it. A tree marked as suspect, truncated, or with read issues adds
   `UnreliableStructure`.
3. The elements in tree order: a figure or formula with neither `/Alt` nor `/ActualText`
   (`MissingAlternateDescription`); a `TD` or `TH` outside a `TR`, a `TR` outside a table or table section, a table
   whose rows do not all span the same number of columns (an occupancy grid that counts column spans and the rows that
   row spans of earlier rows still occupy), and a table with `TH` cells without scope whose `TD` cells name no headers
   (every identifier in `/Headers` must resolve to a `TH`) (`TableStructure`); an `L` holding anything but `L`, `LI`,
   and `Caption`, and an `LI` holding anything but `Lbl` and `LBody` (`ListStructure`); and headings in tree order,
   where the first numbered heading must be `H1`, a numbered heading may not be more than one level deeper than the one
   before it, and plain `H` may not be mixed with numbered headings (`HeadingStructure`).
4. Each page: letters and images that are neither in the structure nor artifacts (`UntaggedContent`), annotations other
   than popups that the structure does not reference (`UnreferencedAnnotation`), the fonts of the page's letters (a
   font that is not a Type 3 font and has no embedded font program, once per font: `FontNotEmbedded`; a composite
   font that shows glyph 0, once per font: `NotdefGlyph`), visible annotations other than popups and widgets with
   neither `/Contents` nor an alternate description of their structure element (`MissingAnnotationDescription`), and a
   page with annotations whose `/Tabs` is not `S` (`TabOrderNotStructure`).

**PdfUaMetadata.Write(document, title)** (internal): adds `pdfuaid:part` and `dc:title` to the existing XMP metadata, or
to a new packet when there is none, replacing earlier values however they were written and keeping other properties,
and sets the title in the information dictionary so that the two agree. **HasIdentification(xmp)** and
**HasTitle(xmp)** find the properties as an attribute or an element of any description.

#### Error Handling

`Check` throws `ArgumentNullException` for a null document, `ObjectDisposedException` when the document has been
disposed, and `PdfFormatException` when the catalog or the page tree cannot be loaded. Damaged structure and unreadable
metadata never throw: they are reported as issues or counted as absent. The checker never changes the document and is
stateless and thread-safe for a document that is safe on the calling thread. `PdfUaMetadata.Write` throws
`PdfFormatException` for existing XMP metadata that cannot be read.

#### Dependencies

- **Structure subsystem** — `PdfStructureTree`, its elements, and `PdfStructureContent` (coverage and unreferenced
  annotations of a page).
- **Document subsystem** — `PdfDocument` (catalog, information dictionary, XMP metadata, pages), `PdfPage`,
  `PdfAnnotation`, `PdfViewerPreferences` (reached through `PdfDocument.ViewerPreferences`, for the title display
  setting), and `NameTreeReader` (tolerant resolution of a page's `/Tabs`).
- **Fonts subsystem** — `PdfDocumentFont` (the kind and embedded program of the font of a letter).
- **Objects subsystem** — `PdfDictionary`, `PdfName`, `PdfString`, and `PdfBoolean`.

#### Callers

- **PdfStructureBuilder** — `EnablePdfUa` writes the identification with `PdfUaMetadata.Write`, and the content guard
  records `PdfUaIssue` values.
- Callers of the library — `PdfUaChecker.Check` on a saved or opened document.
