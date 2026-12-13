### PdfAction

![Document Structure](DocumentView.svg)

#### Purpose

The `PdfAction` unit reads the targets of links: actions (ISO 32000-2 §12.6) and destinations (§12.3.2). URI actions
give their address, go-to actions and link destinations are resolved to a page index and a view, remote go-to and
launch actions are reported as written, named actions give their viewer command, and every other action is exposed
generically. It exists so that applications can turn PDF links into hyperlinks and cross-references without
interpreting action and destination syntax. New in PdfKit.

The unit also writes destinations: `PdfDestinationTarget` describes a destination to write — a page with a view of any
kind, or a name — and is what the outline builder, the named destination builder, and the link methods of `PdfPage`
take. It is the counterpart of `PdfDestination`: the array it writes reads back with the same kind, page, and values.

Source files (`src/DemaConsulting.PdfKit.Core/Document/`): `PdfAction.cs` (`PdfAction`, `PdfUriAction`, `PdfGoToAction`,
`PdfRemoteGoToAction`, `PdfLaunchAction`, `PdfNamedAction`), `PdfDestination.cs`, `PdfDestinationKind.cs`, and
`PdfDestinationTarget.cs`.

#### Data Model

- **PdfAction** (public class, internal constructor): `Type` (`/S`, `PdfName?`), `Dictionary`, `ObjectId`.
- **PdfUriAction**: `Uri` (`string?`), `IsMap`.
- **PdfGoToAction**: `Destination` (`PdfDestination?`).
- **PdfRemoteGoToAction**: `FileSpecification` (`PdfObject?`: string or dictionary), `FileName`, `Destination` (the
  raw `/D` value, resolved from references), `NewWindow` (`bool?`).
- **PdfLaunchAction**: `FileSpecification`, `FileName`, `NewWindow`.
- **PdfNamedAction**: `Name` (`/N`, `PdfName?`).
- **PdfDestination** (sealed class, private constructor, init-only properties): `Name` (the named destination's name as
  text), `Kind` (`PdfDestinationKind`), `PageIndex` (`int?`), `PageObjectId` (`PdfObjectId?`), `Left`, `Top`, `Right`,
  `Bottom`, `Zoom` (`double?`), `ExplicitDestination` (`PdfArray?`), and `IsResolved` (`PageIndex` has a value).
- **PdfDestinationKind** (enum): `Unknown`, `XYZ`, `Fit`, `FitH`, `FitV`, `FitR`, `FitB`, `FitBH`, `FitBV`.
- **PdfDestinationTarget** (public sealed class, private constructor, created by static factories): `Page`
  (`PdfPage?`), `Kind` (`PdfDestinationKind`, `Unknown` for a named destination), `Name` (`string?`), `IsNamed`, `Left`,
  `Top`, `Right`, `Bottom`, `Zoom` (`double?`). Factories: `Fit`, `FitBoundingBox`, `Position` (XYZ), `FitWidth` (FitH),
  `FitHeight` (FitV), `FitBoundingBoxWidth` (FitBH), `FitBoundingBoxHeight` (FitBV), `FitRectangle` (FitR), and `Named`.
  Immutable.

All values are read when the instance is created; `Dictionary` and `ExplicitDestination` are the document's own objects.

#### Key Methods

**PdfAction.Read(value, resolver, document)** (internal): resolves the value tolerantly; anything but a dictionary is
no action. The `/S` name selects the class: `URI`, `GoTo`, `GoToR`, `Launch`, `Named`, otherwise the base class.

- *URI*: bytes that start with the UTF-16BE or UTF-8 byte order mark are decoded as a text string; otherwise a strict
  UTF-8 decoding is tried, falling back to the text string decoding (PDFDocEncoding) when the bytes are not UTF-8.
- *File specifications*: `/F` (for launch actions only, the `/F` of `/Win` when `/F` is absent; remote go-to actions
  never use `/Win`), accepted when it is a
  string or a dictionary; the file name is the string, or the dictionary's `/UF`, else `/F`.

**PdfDestination.Read(value, resolver, document)** (internal): absent or null gives no destination; a name or string
is a named destination; a dictionary with an array `/D`, or an array, is explicit; anything else gives an unresolved
destination of unknown kind.

- *Named*: `PdfDocument.FindNamedDestination` gives the value (a `PdfException` there leaves the name unresolved); a
  dictionary is replaced by its `/D`; an array is read as explicit with the name kept; otherwise the destination
  carries only the name.
- *Explicit*: element 1 names the kind; the parameters are read by position (`XYZ left top zoom`, `FitH`/`FitBH top`,
  `FitV`/`FitBV left`, `FitR left bottom right top`), a null or non-numeric parameter being absent. Element 0 is the
  page: a reference gives `PageObjectId`; a resolved dictionary is looked up with `PdfDocument.FindPageIndex`; an
  integer within the page count is taken as the page index (non-conforming but written by some producers). Without a
  document, or when the page tree cannot be read, the index stays unknown.

**PdfDestinationTarget factories and writing**: every factory checks its page (not null) and its numbers (finite; a
magnification of `Position` not negative) and keeps the position values by view type: `XYZ` left, top, zoom; `FitH` and
`FitBH` top; `FitV` and `FitBV` left; `FitR` left, bottom, right, top. `Named` checks the name (not null, 1 to 4,096
characters). `Validate(document)` (internal) requires an explicit destination's page to be an indirect page of the given
document. `ToArray(document)` writes `[page /Kind parameters…]` with a null parameter as the PDF null, and
`ToObject(document)` writes the array, or, for a named destination, the name as a text string (`PdfString.FromText`, the
encoding the reader decodes with `ToText`).

#### Error Handling

Never throws for malformed data: every entry is resolved with `NameTreeReader.TryResolve`, and the lookups in the
document are guarded against `PdfException`; unresolvable destinations are reported through `IsResolved` and `Kind`.
`ObjectDisposedException` from the document propagates. The snapshots are immutable and thread-safe. The destination
factories throw `ArgumentNullException` for a missing page or name, `ArgumentOutOfRangeException` for a number that is
not finite (or a negative magnification), and `ArgumentException` for an empty or too long name, and `Validate` throws
`ArgumentException` for a page of another document; `ToArray` throws `ArgumentException` for a named destination.

#### Dependencies

- **PdfDocument** — `FindPageIndex` and `FindNamedDestination`.
- **NameTreeReader** — tolerant resolution (and, through the document, the name tree lookup).
- **Objects subsystem** — `PdfDictionary`, `PdfArray`, `PdfName`, `PdfString`, `PdfNumber`, `PdfInteger`,
  `PdfBoolean`, `PdfNull`, `PdfReal`, `PdfReference`, `PdfObjectId`, `IPdfObjectResolver`; **PdfException** — tolerated
  damage. **PdfPage** — the page a destination target leads to (its identity and object).

#### Callers

- **PdfAnnotation** — `PdfLinkAnnotation` reads `/A` and `/Dest`.
- **PdfOutlineBuilder** — writes the destination of each item with `PdfDestinationTarget`.
- Applications — follow link targets and describe the targets they write.
