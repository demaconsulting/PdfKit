### PdfAction

![Document Structure](DocumentView.svg)

#### Purpose

The `PdfAction` unit reads the targets of links: actions (ISO 32000-2 §12.6) and destinations (§12.3.2). URI actions
give their address, go-to actions and link destinations are resolved to a page index and a view, remote go-to and
launch actions are reported as written, named actions give their viewer command, and every other action is exposed
generically. It exists so that applications can turn PDF links into hyperlinks and cross-references without
interpreting action and destination syntax. New in PdfKit.

Source files (`src/DemaConsulting.PdfKit.Core/Document/`): `PdfAction.cs` (`PdfAction`, `PdfUriAction`, `PdfGoToAction`,
`PdfRemoteGoToAction`, `PdfLaunchAction`, `PdfNamedAction`), `PdfDestination.cs`, and `PdfDestinationKind.cs`.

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

#### Error Handling

Never throws for malformed data: every entry is resolved with `NameTreeReader.TryResolve`, and the lookups in the
document are guarded against `PdfException`; unresolvable destinations are reported through `IsResolved` and `Kind`.
`ObjectDisposedException` from the document propagates. The snapshots are immutable and thread-safe.

#### Dependencies

- **PdfDocument** — `FindPageIndex` and `FindNamedDestination`.
- **NameTreeReader** — tolerant resolution (and, through the document, the name tree lookup).
- **Objects subsystem** — `PdfDictionary`, `PdfArray`, `PdfName`, `PdfString`, `PdfNumber`, `PdfInteger`,
  `PdfBoolean`, `PdfNull`, `PdfReference`, `PdfObjectId`, `IPdfObjectResolver`; **PdfException** — tolerated damage.

#### Callers

- **PdfAnnotation** — `PdfLinkAnnotation` reads `/A` and `/Dest`.
- Applications — follow link targets.
