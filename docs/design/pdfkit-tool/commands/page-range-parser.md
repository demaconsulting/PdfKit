### PageRangeParser

![Commands Structure](CommandsView.svg)

#### Purpose

`PageRangeParser` parses and formats the page-range syntax shared by the PDF commands. Pages are
numbered from 1 in the syntax and from 0 in the parsed result. The parser holds no state and performs
no I/O.

#### Data Model

`PageRangeParser` holds no instance state. The class is `internal static`. **RotationAngles**:
`int[]` constant — the accepted rotation angles 90, 180, and 270 degrees clockwise.

A range list is a comma-separated list of items, each `N` (one page), `N-M` (the pages N to M), or
`N-` (page N to the last page). A rotation list is a comma-separated list of `angle:item` entries.

#### Key Methods

**Parse**: Parses a page-range list into zero-based page indexes.

- *Parameters*: `string spec` — the range list, such as `1-3,5,8-`; `int pageCount` — the number of
  pages of the document.
- *Returns*: `IReadOnlyList<int>` — the zero-based indexes, in the order given; pages may repeat.
- *Preconditions*: `spec` is not null.
- *Postconditions*: Every returned index is in `0..pageCount-1`.

Rejects an empty or blank list, then splits the list at commas and parses each trimmed item with
`ParseItem`.

**ParseRotations**: Parses a rotation list into page indexes with their angles.

- *Parameters*: `string spec` — the rotation list, such as `90:2-5,180:7`; `int pageCount`.
- *Returns*: `IReadOnlyList<(int PageIndex, int Degrees)>` — one entry per page and rotation entry,
  in the order given.
- *Preconditions*: `spec` is not null.
- *Postconditions*: Every angle is 90, 180, or 270 and every index is in range.

Rejects an empty or blank list, splits at commas, requires each entry to be `angle:item` with a
numeric angle, checks the angle against `RotationAngles`, and parses the item with `ParseItem`.

**LooksLikeRange**: Returns `true` when the text is not empty and consists only of ASCII digits,
commas, and hyphens. It lets a command tell a page range apart from a file name.

**Format**: Formats zero-based page indexes as a list of one-based pages.

- *Parameters*: `IEnumerable<int> pageIndexes`.
- *Returns*: `string` — the sorted list without duplicates, with consecutive pages collapsed into
  `N-M`, such as `1-3,5`; an empty string for no pages.
- *Preconditions*: `pageIndexes` is not null.

**ParseItem** (private): Parses one item (`N`, `N-M`, or `N-`). It rejects an item with more than one
hyphen or a non-numeric part, a first page below 1, a range that runs backwards (an open range never
does), and a page past `pageCount`. The message names the item and the problem.

#### Error Handling

`Parse` and `ParseRotations` throw `ArgumentNullException` for a null list and `ArgumentException`
for an empty list (`"A page range must not be empty"` or `"A rotation list must not be empty"`), a
malformed item (`"Invalid page range '{item}' in '{spec}'; use N, N-M, or N-"`), page 0 (`"... pages
are numbered from 1"`), a backwards range (`"... the range runs backwards"`), a page past the last
page (`"... is out of range: the document has {pageCount} page(s)"`), a malformed rotation entry
(`"Invalid rotation '{entry}' in '{spec}'; use angle:pages, such as 90:2-5"`), and an angle other than
90, 180, or 270 (`"Invalid rotation angle {degrees}; use 90, 180, or 270"`). `Format` throws
`ArgumentNullException` for a null list. The parser does not report errors itself; the
`CommandDispatcher` turns these exceptions into an `Error:` message and exit code 1.

#### Dependencies

- **.NET BCL** — `int.TryParse`, `Enumerable`, `StringBuilder`, and `ArgumentException` are the only
  dependencies. No other tool units or subsystems are used.

#### Callers

- **TextCommand** — calls `Parse` for the `--pages` option.
- **PagesCommand** — calls `Parse` for the select and delete lists and `ParseRotations` for the
  rotation list.
- **MergeCommand** — calls `Parse` for the page range of an input and `LooksLikeRange` to tell a page
  range suffix from part of a file name.
- **InfoCommand** — calls `Format` to report the pages of each group.
