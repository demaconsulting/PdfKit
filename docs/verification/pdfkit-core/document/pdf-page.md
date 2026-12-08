### PdfPage

#### Verification Approach

The `PdfPage` unit is verified with unit tests in `Document/PdfPageTests.cs`. Pages are constructed directly, with
their content objects supplied by the `TestObjectResolver` double, so the content access is tested without the page
tree, the parser, or the object store; a private resolver double that refuses every request stands in for a disposed
document. `PdfStream` decoding and the filters are real. `PdfRectangle` is tested directly.

#### Test Environment

N/A - standard test environment.

#### Acceptance Criteria

- All unit tests pass with zero failures on every target framework.
- The page exposes the values it was created with.
- Content streams are returned in order for a single stream and an indirect array, skipping non-streams; a blank page
  has none.
- Content data is decoded and joined with a line feed between parts.
- Joined content is limited, separators and unfiltered parts included, and decoding stops at the limit.
- Content access fails with `ObjectDisposedException` when the document is disposed, while the geometry stays
  readable.
- Rectangles are normalized, reject non-finite coordinates, are read only from four numbers, and intersect correctly.

#### Test Scenarios

**PdfPage_Constructor_Values_AreExposed**: every property and the diagnostic text. This scenario is tested by
`PdfPage_Constructor_Values_AreExposed`.

**PdfPage_GetContentStreams_SingleStream_ReturnsStream**: an indirect single stream. This scenario is tested by
`PdfPage_GetContentStreams_SingleStream_ReturnsStream`.

**PdfPage_GetContentStreams_ArrayOfStreams_ReturnsStreamsInOrder**: an indirect array with two streams, a number, and a
dangling reference gives the two streams. This scenario is tested by
`PdfPage_GetContentStreams_ArrayOfStreams_ReturnsStreamsInOrder`.

**PdfPage_GetContentData_NoContents_ReturnsEmpty** (boundary): a page without `/Contents` has no streams and no data.
This scenario is tested by `PdfPage_GetContentData_NoContents_ReturnsEmpty`.

**PdfPage_GetContentData_SeveralStreams_DecodesAndJoinsParts**: a plain, an ASCIIHex-encoded, an empty, and a final
part are decoded and joined by line feeds. This scenario is tested by
`PdfPage_GetContentData_SeveralStreams_DecodesAndJoinsParts`.

**PdfPage_GetContentData_ContentBeyondLimit_ThrowsPdfFormatException** (boundary): a Flate stream of 1000 bytes named
ten times joins exactly at a limit of 10,009 bytes and is refused at 10,008; two plain parts join at 7 bytes and are
refused at 6; a part with an unknown filter after the limit is reached is never decoded, so `PdfFormatException` is
reported rather than `PdfUnsupportedFeatureException`; a negative limit is refused. The internal limit overload keeps
the test small. This scenario is tested by `PdfPage_GetContentData_ContentBeyondLimit_ThrowsPdfFormatException`.

**PdfPage_GetContentData_ResolverDisposed_ThrowsObjectDisposedException** (error path): both content methods throw
while the media box is still readable. This scenario is tested by
`PdfPage_GetContentData_ResolverDisposed_ThrowsObjectDisposedException`.

**PdfRectangle_Constructor_ReversedCorners_Normalizes**: reversed corners give ordered coordinates, positive size,
value equality, and the diagnostic text. This scenario is tested by
`PdfRectangle_Constructor_ReversedCorners_Normalizes`.

**PdfRectangle_Constructor_NonFiniteCoordinate_ThrowsArgumentOutOfRangeException** (error path): NaN and both
infinities are refused in every position. This scenario is tested by
`PdfRectangle_Constructor_NonFiniteCoordinate_ThrowsArgumentOutOfRangeException`.

**PdfRectangle_TryRead_Values_AcceptsOnlyFourNumbers**: an indirect array with an indirect real is read; three
numbers, a name, and null are rejected. This scenario is tested by `PdfRectangle_TryRead_Values_AcceptsOnlyFourNumbers`.

**PdfRectangle_Intersect_Rectangles_ReturnsOverlap** (boundary): an overlap is computed; touching and distant
rectangles have none. This scenario is tested by `PdfRectangle_Intersect_Rectangles_ReturnsOverlap`.
